using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;
using Xunit;

namespace SolarSystemSimulator.Tests.Physics
{
    /// <summary>
    /// Stage 3 orbit tests: momentum, energy, angular momentum (items 4 and 5), stable two-body
    /// orbits (6) and a moon orbiting its parent planet (7). Expected values are the analytic Kepler
    /// results. The real solar system is a perturbed N-body system, so perfect Kepler orbits are only
    /// expected in the two-body tests; the N-body tests check conservation laws and sane behaviour instead.
    /// </summary>
    public class TwoBodyOrbitTests
    {
        private const double SunMass = TestSystems.SunMass;
        private const double EarthMass = TestSystems.EarthMass;
        private const double AU = TestSystems.AU;

        // ---- 6. Stable two-body orbits ----------------------------------------------------------

        [Fact]
        public void CircularOrbit_ClosesAfterOnePeriod_AndKeepsItsShape()
        {
            double period = KeplerPeriod(SunMass, EarthMass, AU);

            OrbitVerificationReport report = OrbitVerification.RunTwoBody(
                SunMass, EarthMass, AU, 0.0, 3600.0, 10);

            Approx.Relative(period * 10.0, report.ExpectedPeriod * 10.0, 1e-12, "expected period");
            Assert.True(report.PeriodRelativeError < 1e-5, "measured period error " + report.PeriodRelativeError.ToString("E2"));
            Assert.True(report.ReturnErrorFraction < 5e-5, "returns to its starting point after 10 orbits: " + report.ReturnErrorFraction.ToString("E2"));

            // What is left over is the scheme's second-order truncation error (a slight phase lag that
            // grows with every orbit), not a bug: halving the step must cut it by about 4.
            OrbitVerificationReport finer = OrbitVerification.RunTwoBody(
                SunMass, EarthMass, AU, 0.0, 1800.0, 10);
            double ratio = report.ReturnErrorFraction / finer.ReturnErrorFraction;
            Assert.True(ratio > 3.5 && ratio < 4.5, "return error should fall ~4x with half the step, got " + ratio.ToString("F2"));
            Assert.True(report.MaxSemiMajorAxisDeviation < 1e-6, "semi-major axis stays constant: " + report.MaxSemiMajorAxisDeviation.ToString("E2"));
            Assert.True(report.MaxEccentricityDeviation < 1e-5, "stays circular: " + report.MaxEccentricityDeviation.ToString("E2"));
        }

        [Fact]
        public void EccentricOrbit_FollowsTheKeplerEllipse()
        {
            OrbitVerificationReport report = OrbitVerification.RunTwoBody(
                SunMass, EarthMass, AU, 0.5, 1800.0, 3);

            Assert.True(report.PeriodRelativeError < 1e-4, "period error " + report.PeriodRelativeError.ToString("E2"));
            Assert.True(report.MaxSemiMajorAxisDeviation < 1e-5, "a drift " + report.MaxSemiMajorAxisDeviation.ToString("E2"));
            Assert.True(report.MaxEccentricityDeviation < 1e-4, "e drift " + report.MaxEccentricityDeviation.ToString("E2"));
            Assert.True(report.ReturnErrorFraction < 1e-3, "closes after 3 orbits: " + report.ReturnErrorFraction.ToString("E2"));
        }

        [Fact]
        public void KeplersThirdLaw_EmergesFromTheSimulation()
        {
            // Nothing here tells the planets how long a year is: T^2 / a^3 must come out constant
            // (and equal to 4 pi^2 / mu) for Mercury-, Earth- and Jupiter-sized orbits.
            double[] radiiInAU = { 0.387, 1.0, 5.2044 };
            double secondaryMass = 1.0e24;
            double expectedConstant = 4.0 * Math.PI * Math.PI / (PhysicsConstants.GravitationalConstant * (SunMass + secondaryMass));

            foreach (double radius in radiiInAU)
            {
                double a = radius * AU;
                double dt = KeplerPeriod(SunMass, secondaryMass, a) / 4000.0;

                OrbitVerificationReport report = OrbitVerification.RunTwoBody(SunMass, secondaryMass, a, 0.0, dt, 2);

                double constant = report.MeasuredPeriod * report.MeasuredPeriod / (a * a * a);
                Approx.Relative(expectedConstant, constant, 1e-5, "T^2/a^3 at " + radius + " AU");
            }
        }

        // ---- 4 and 5. Conservation laws ---------------------------------------------------------

        [Fact]
        public void IsolatedTwoBodySystem_ConservesMomentum_Energy_AndAngularMomentum()
        {
            OrbitVerificationReport report = OrbitVerification.RunTwoBody(
                SunMass, EarthMass, AU, 0.0167, 3600.0, 5);

            Assert.True(report.MomentumDrift < 1e-12, "momentum drift " + report.MomentumDrift.ToString("E2"));
            Assert.True(report.AngularMomentumDrift < 1e-10, "angular momentum drift " + report.AngularMomentumDrift.ToString("E2"));
            Assert.True(report.MaxAbsEnergyDrift < 1e-5, "energy drift (bounded oscillation) " + report.MaxAbsEnergyDrift.ToString("E2"));
        }

        [Fact]
        public void EnergyError_ShrinksAsTheTimeStepShrinks()
        {
            double period = KeplerPeriod(SunMass, EarthMass, AU);

            double coarse = OrbitVerification.RunTwoBody(SunMass, EarthMass, AU, 0.3, period / 200.0, 2).MaxAbsEnergyDrift;
            double fine = OrbitVerification.RunTwoBody(SunMass, EarthMass, AU, 0.3, period / 400.0, 2).MaxAbsEnergyDrift;

            Assert.True(coarse > 3.0 * fine, "halving dt should cut the energy error by ~4: " + coarse.ToString("E2") + " -> " + fine.ToString("E2"));
        }

        [Fact]
        public void IsolatedTwoBodySystem_KeepsItsCentreOfMassAtRest()
        {
            PhysicsWorld world = TestSystems.SunEarth(0.0167);

            world.Advance(365.25 * 86400.0);

            Vector3d centre = SystemMeasurements.CenterOfMass(world.Bodies);
            Assert.True(centre.Length < 1.0, "centre of mass moved " + centre.Length.ToString("E2") + " m in a year");
            Approx.Absolute(
                0.0,
                SystemMeasurements.TotalMomentum(world.Bodies).Length / SystemMeasurements.MomentumScale(world.Bodies),
                1e-12, "momentum fraction");
        }

        // ---- 7. A moon orbits its parent planet --------------------------------------------------

        [Fact]
        public void Moon_OrbitsEarth_ForOneSiderealMonth_AndReturnsToItsStart()
        {
            PhysicsWorld world = TestSystems.EarthMoon();
            CelestialBody earth = world.Bodies[0];
            CelestialBody moon = world.Bodies[1];
            double mu = OrbitalMechanics.TwoBodyMu(earth, moon);
            double period = OrbitalMechanics.Period(mu, TestSystems.EarthMoonDistance);
            Vector3d startRelative = moon.Position - earth.Position;

            double minDistance = double.MaxValue, maxDistance = 0.0;
            for (int day = 0; day < 27; day++)
            {
                world.Advance(86400.0);
                double d = (moon.Position - earth.Position).Length;
                minDistance = Math.Min(minDistance, d);
                maxDistance = Math.Max(maxDistance, d);
            }

            world.Advance(period - world.ElapsedSeconds);
            double returnError = ((moon.Position - earth.Position) - startRelative).Length / TestSystems.EarthMoonDistance;

            Approx.Relative(27.32 * 86400.0, period, 0.005, "sidereal month");
            Assert.True(returnError < 1e-5, "Moon is back at its start after one period: " + returnError.ToString("E2"));
            Approx.Relative(TestSystems.EarthMoonDistance, minDistance, 1e-6, "closest distance of a circular orbit");
            Approx.Relative(TestSystems.EarthMoonDistance, maxDistance, 1e-6, "farthest distance of a circular orbit");
        }

        [Fact]
        public void Earth_WobblesAroundTheEarthMoonBarycentre_ByAboutFourAndAHalfThousandKilometres()
        {
            // Both bodies orbit their common centre of mass, which lies 4.67e6 m from Earth's centre
            // (inside Earth, whose radius is 6.37e6 m): a(m / (M + m)).
            PhysicsWorld world = TestSystems.EarthMoon();
            double expected = TestSystems.EarthMoonDistance * TestSystems.MoonMass / (TestSystems.EarthMass + TestSystems.MoonMass);

            for (int day = 0; day < 28; day++)
            {
                world.Advance(86400.0);
                Approx.Relative(expected, world.Bodies[0].Position.Length, 1e-3, "Earth's distance from the barycentre on day " + (day + 1));
            }
        }

        [Fact]
        public void Moon_StaysBoundToEarth_WhileEarthOrbitsTheSun_ForAYear()
        {
            // Full three-body problem: the Sun perturbs the lunar orbit, so it is no longer a perfect
            // circle, but the Moon must stay bound, keep a sensible distance and circle Earth ~13 times.
            PhysicsWorld world = TestSystems.SunEarthMoon();
            CelestialBody sun = world.Bodies[0];
            CelestialBody earth = world.Bodies[1];
            CelestialBody moon = world.Bodies[2];

            double minDistance = double.MaxValue, maxDistance = 0.0;
            double minSunDistance = double.MaxValue, maxSunDistance = 0.0;
            double previousAngle = Math.Atan2(-(moon.Position - earth.Position).Z, (moon.Position - earth.Position).X);
            double swept = 0.0;

            for (int day = 0; day < 365; day++)
            {
                world.Advance(86400.0);

                Vector3d rel = moon.Position - earth.Position;
                double distance = rel.Length;
                minDistance = Math.Min(minDistance, distance);
                maxDistance = Math.Max(maxDistance, distance);

                double sunDistance = (earth.Position - sun.Position).Length;
                minSunDistance = Math.Min(minSunDistance, sunDistance);
                maxSunDistance = Math.Max(maxSunDistance, sunDistance);

                double angle = Math.Atan2(-rel.Z, rel.X);
                double delta = angle - previousAngle;
                if (delta > Math.PI) delta -= 2.0 * Math.PI;
                else if (delta <= -Math.PI) delta += 2.0 * Math.PI;
                swept += delta;
                previousAngle = angle;
            }

            double revolutions = swept / (2.0 * Math.PI);
            Assert.True(minDistance > 3.2e8 && maxDistance < 4.5e8,
                "Earth-Moon distance stayed within 3.2e8..4.5e8 m, saw " + minDistance.ToString("E3") + ".." + maxDistance.ToString("E3"));
            Assert.True(revolutions > 13.0 && revolutions < 13.8, "Moon circled Earth " + revolutions.ToString("F2") + " times in a year");
            Assert.True(minSunDistance > 0.98 * AU && maxSunDistance < 1.02 * AU, "Earth stayed near 1 AU from the Sun");
        }

        // ---- N-body behaviour ---------------------------------------------------------------------

        [Fact]
        public void ThreeBodySystem_ConservesEnergy_Momentum_AndAngularMomentum_OverTenYears()
        {
            PhysicsWorld world = TestSystems.SunEarthJupiter(includeJupiter: true);
            var monitor = new ConservationMonitor(world.Solver);
            monitor.Reset(world.Bodies);

            for (int month = 0; month < 120; month++)
            {
                world.Advance(30.4375 * 86400.0);
                monitor.Update(world.Bodies);
            }

            Assert.True(monitor.MaxAbsEnergyDrift < 1e-7, "energy drift " + monitor.MaxAbsEnergyDrift.ToString("E2"));
            Assert.True(monitor.MaxAbsAngularMomentumDrift < 1e-10, "angular momentum drift " + monitor.MaxAbsAngularMomentumDrift.ToString("E2"));
            Assert.True(monitor.MomentumDrift < 1e-12, "momentum drift " + monitor.MomentumDrift.ToString("E2"));
        }

        [Fact]
        public void Jupiter_PerturbsEarthsOrbit_SoPlanetsInteractGravitationally()
        {
            // The same Earth with and without Jupiter present: any difference in Earth's path relative
            // to the Sun comes purely from the planet-planet attraction, because nothing is scripted.
            PhysicsWorld alone = TestSystems.SunEarthJupiter(includeJupiter: false);
            PhysicsWorld withJupiter = TestSystems.SunEarthJupiter(includeJupiter: true);

            alone.Advance(365.25 * 86400.0);
            withJupiter.Advance(365.25 * 86400.0);

            Vector3d earthFromSunAlone = alone.Bodies[1].Position - alone.Bodies[0].Position;
            Vector3d earthFromSunWith = withJupiter.Bodies[1].Position - withJupiter.Bodies[0].Position;
            double difference = (earthFromSunWith - earthFromSunAlone).Length;

            Assert.True(difference > 1e4, "Jupiter measurably changed Earth's path: " + difference.ToString("E2") + " m");
            Assert.True(difference < 1e10, "but only slightly (well under 0.1 AU): " + difference.ToString("E2") + " m");
        }

        private static double KeplerPeriod(double primaryMass, double secondaryMass, double semiMajorAxis)
        {
            return OrbitalMechanics.Period(PhysicsConstants.GravitationalConstant * (primaryMass + secondaryMass), semiMajorAxis);
        }
    }
}
