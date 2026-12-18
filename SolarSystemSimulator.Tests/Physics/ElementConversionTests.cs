using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;
using Xunit;

namespace SolarSystemSimulator.Tests.Physics
{
    /// <summary>
    /// Kepler elements to position/velocity (and back). Every check compares against an independent
    /// analytic fact: round trips, periapsis/apoapsis distances, the vis-viva speed, and the rate at
    /// which mean anomaly advances in a real simulation.
    /// </summary>
    public class ElementConversionTests
    {
        private const double AU = TestSystems.AU;
        private const double ToRadians = Math.PI / 180.0;

        private static KeplerElements Elements(
            double a, double e, double inclinationDegrees, double nodeDegrees, double argumentDegrees, double meanAnomalyDegrees)
        {
            return new KeplerElements(
                a, e, inclinationDegrees * ToRadians, nodeDegrees * ToRadians,
                argumentDegrees * ToRadians, meanAnomalyDegrees * ToRadians);
        }

        private static double AngleDifference(double a, double b)
        {
            double d = (a - b) % (2.0 * Math.PI);
            if (d > Math.PI) d -= 2.0 * Math.PI;
            if (d < -Math.PI) d += 2.0 * Math.PI;
            return Math.Abs(d);
        }

        private static (Star sun, Planet planet) NewPair()
        {
            var sun = new Star("Sun", TestSystems.SunMass, 6.957e8, BodyColor.White);
            var planet = new Planet("P", 1.0e24, 6.0e6, BodyColor.White, sun);
            return (sun, planet);
        }

        // ---- Frame conversion ---------------------------------------------------------------------

        [Fact]
        public void EclipticFrame_IsAProperRotation_WithEclipticNorthAsUp()
        {
            Assert.Equal(new Vector3d(1, 0, 0), EclipticFrame.ToSimulation(1, 0, 0));
            Assert.Equal(new Vector3d(0, 1, 0), EclipticFrame.ToSimulation(0, 0, 1)); // north is +Y
            Assert.Equal(new Vector3d(0, 0, -1), EclipticFrame.ToSimulation(0, 1, 0));

            // x cross y = z must survive the mapping (a mirror image would flip the sign).
            Vector3d crossInSimulation = Vector3d.Cross(EclipticFrame.ToSimulation(1, 0, 0), EclipticFrame.ToSimulation(0, 1, 0));
            Assert.Equal(EclipticFrame.ToSimulation(0, 0, 1), crossInSimulation);

            var v = new Vector3d(3.0, -4.0, 5.0);
            Assert.Equal(v, EclipticFrame.ToEcliptic(EclipticFrame.ToSimulation(v)));
        }

        [Fact]
        public void EclipticLongitude_IncreasesInTheDirectionPlanetsTravel()
        {
            Approx.Absolute(0.0, EclipticFrame.EclipticLongitude(new Vector3d(5, 0, 0)), 1e-12, "toward the equinox");
            Approx.Absolute(Math.PI / 2.0, EclipticFrame.EclipticLongitude(new Vector3d(0, 0, -5)), 1e-12, "90 degrees east");
            Approx.Absolute(Math.PI, EclipticFrame.EclipticLongitude(new Vector3d(-5, 0, 0)), 1e-12, "180 degrees");
            Approx.Absolute(1.5 * Math.PI, EclipticFrame.EclipticLongitude(new Vector3d(0, 0, 5)), 1e-12, "270 degrees");
        }

        // ---- Kepler's equation ----------------------------------------------------------------------

        [Fact]
        public void SolveKepler_SatisfiesKeplersEquation_ForAwkwardInputs()
        {
            double[,] cases =
            {
                { 0.0167, 1.0 }, { 0.2056, -2.0 }, { 0.9, 0.1 }, { 0.99, 3.0 },
                { 0.9, -3.1 }, { 0.5, 20.0 }, { 0.0, 2.0 }, { 0.8, 0.0 }, { 0.95, Math.PI },
            };

            for (int i = 0; i < cases.GetLength(0); i++)
            {
                double e = cases[i, 0];
                double m = cases[i, 1];

                double eccentricAnomaly = OrbitalMechanics.SolveKepler(m, e);

                double wrapped = m % (2.0 * Math.PI);
                if (wrapped > Math.PI) wrapped -= 2.0 * Math.PI;
                if (wrapped <= -Math.PI) wrapped += 2.0 * Math.PI;
                double residual = eccentricAnomaly - e * Math.Sin(eccentricAnomaly) - wrapped;
                Assert.True(Math.Abs(residual) < 1e-12, "e=" + e + " M=" + m + " residual " + residual.ToString("E2"));
            }
        }

        // ---- Elements to state ----------------------------------------------------------------------

        [Fact]
        public void PlaceFromElements_ThenComputeElements_ReturnsTheSameOrbit()
        {
            // Mars-like: inclined, eccentric, with an argument of periapsis that needs wrapping.
            (Star sun, Planet planet) = NewPair();
            KeplerElements input = Elements(1.52371034 * AU, 0.0933941, 1.84969142, 49.55953891, -73.50316850, 19.39019754);

            OrbitalMechanics.PlaceFromElements(planet, sun, input);
            OrbitalElements output = OrbitalMechanics.ComputeElements(planet, sun);

            Approx.Relative(input.SemiMajorAxis, output.SemiMajorAxis, 1e-9, "semi-major axis");
            Approx.Absolute(input.Eccentricity, output.Eccentricity, 1e-9, "eccentricity");
            Approx.Absolute(input.Inclination, output.Inclination, 1e-9, "inclination");
            Approx.Absolute(0.0, AngleDifference(input.LongitudeOfAscendingNode, output.LongitudeOfAscendingNode), 1e-9, "longitude of node");
            Approx.Absolute(0.0, AngleDifference(input.ArgumentOfPeriapsis, output.ArgumentOfPeriapsis), 1e-9, "argument of periapsis");
            Assert.True(output.SpecificAngularMomentum.Y > 0.0, "prograde");
        }

        [Fact]
        public void PlaceFromElements_PutsPeriapsisAndApoapsisAtTheRightDistances()
        {
            (Star sun, Planet planet) = NewPair();
            double a = 2.0 * AU;
            double e = 0.4;

            OrbitalMechanics.PlaceFromElements(planet, sun, Elements(a, e, 20.0, 80.0, 30.0, 0.0));
            Approx.Relative(a * (1.0 - e), (planet.Position - sun.Position).Length, 1e-12, "mean anomaly 0 = periapsis");

            OrbitalMechanics.PlaceFromElements(planet, sun, Elements(a, e, 20.0, 80.0, 30.0, 180.0));
            Approx.Relative(a * (1.0 + e), (planet.Position - sun.Position).Length, 1e-12, "mean anomaly 180 = apoapsis");
        }

        [Fact]
        public void PlaceFromElements_GivesTheVisVivaSpeed_EvenForAVeryEccentricOrbit()
        {
            (Star sun, Planet planet) = NewPair();
            double a = 3.0 * AU;
            double e = 0.9;
            double mu = OrbitalMechanics.TwoBodyMu(sun, planet);

            OrbitalMechanics.PlaceFromElements(planet, sun, Elements(a, e, 10.0, 200.0, 100.0, 57.0));

            double r = (planet.Position - sun.Position).Length;
            Approx.Relative(OrbitalMechanics.VisViva(mu, r, a), (planet.Velocity - sun.Velocity).Length, 1e-12, "vis-viva speed");
        }

        [Fact]
        public void PlaceFromElements_IsRelativeToTheMovingPrimary()
        {
            (Star sun, Planet planet) = NewPair();
            (Star referenceSun, Planet referencePlanet) = NewPair();
            KeplerElements input = Elements(AU, 0.1, 5.0, 60.0, 40.0, 100.0);
            sun.Position = new Vector3d(1e9, -2e9, 3e9);
            sun.Velocity = new Vector3d(10.0, 20.0, -30.0);

            OrbitalMechanics.PlaceFromElements(planet, sun, input);
            OrbitalMechanics.PlaceFromElements(referencePlanet, referenceSun, input);

            Approx.Absolute(0.0, ((planet.Position - sun.Position) - (referencePlanet.Position - referenceSun.Position)).Length, 1e-3, "relative position (m)");
            Approx.Absolute(0.0, ((planet.Velocity - sun.Velocity) - (referencePlanet.Velocity - referenceSun.Velocity)).Length, 1e-9, "relative velocity (m/s)");
        }

        [Fact]
        public void Inclination_TiltsTheOrbitPlane()
        {
            (Star sun, Planet planet) = NewPair();

            OrbitalMechanics.PlaceFromElements(planet, sun, Elements(AU, 0.05, 0.0, 0.0, 0.0, 50.0));
            Assert.True(OrbitalMechanics.ComputeElements(planet, sun).SpecificAngularMomentum.Normalized().Y > 1.0 - 1e-12, "zero inclination: normal is +Y");

            OrbitalMechanics.PlaceFromElements(planet, sun, Elements(AU, 0.05, 180.0, 0.0, 0.0, 50.0));
            Assert.True(OrbitalMechanics.ComputeElements(planet, sun).SpecificAngularMomentum.Normalized().Y < -1.0 + 1e-12, "180 degrees: retrograde, normal is -Y");

            OrbitalMechanics.PlaceFromElements(planet, sun, Elements(AU, 0.05, 30.0, 70.0, 20.0, 50.0));
            Approx.Absolute(30.0 * ToRadians, OrbitalMechanics.ComputeElements(planet, sun).Inclination, 1e-9, "30 degrees");

            // The planet must leave the ecliptic plane by no more than a sin(i).
            double maxHeight = 0.0;
            for (double m = 0.0; m < 360.0; m += 5.0)
            {
                OrbitalMechanics.PlaceFromElements(planet, sun, Elements(AU, 0.0, 30.0, 70.0, 0.0, m));
                maxHeight = Math.Max(maxHeight, Math.Abs(planet.Position.Y));
            }

            Approx.Relative(AU * Math.Sin(30.0 * ToRadians), maxHeight, 1e-3, "highest point above the ecliptic");
        }

        [Fact]
        public void MeanAnomaly_AdvancesLinearlyInTime_InARealSimulation()
        {
            // Place a body at mean anomaly M0 and let gravity carry it for a quarter period. It must
            // arrive exactly where the elements say mean anomaly M0 + 90 degrees is. This ties the
            // element conversion to the integrator through Kepler's equation.
            KeplerElements start = Elements(AU, 0.3, 30.0, 40.0, 70.0, 40.0);
            KeplerElements quarterLater = Elements(AU, 0.3, 30.0, 40.0, 70.0, 130.0);

            var world = new PhysicsWorld();
            var sun = new Star("Sun", TestSystems.SunMass, 6.957e8, BodyColor.White);
            var planet = new Planet("P", 1.0e24, 6.0e6, BodyColor.White, sun);
            OrbitalMechanics.PlaceFromElements(planet, sun, start);
            world.AddBody(sun);
            world.AddBody(planet);
            OrbitalMechanics.CenterOnBarycenter(world.Bodies);

            double period = OrbitalMechanics.Period(OrbitalMechanics.TwoBodyMu(sun, planet), AU);
            world.MaxTimeStep = period / 20000.0;
            world.Advance(period / 4.0);

            (Star referenceSun, Planet referencePlanet) = NewPair();
            OrbitalMechanics.PlaceFromElements(referencePlanet, referenceSun, quarterLater);

            Vector3d simulated = planet.Position - sun.Position;
            Vector3d predicted = referencePlanet.Position - referenceSun.Position;
            Assert.True((simulated - predicted).Length < 1e-4 * AU, "position error " + ((simulated - predicted).Length / AU).ToString("E2") + " AU");
        }

        [Fact]
        public void PlaceFromElements_RejectsInvalidInput()
        {
            (Star sun, Planet planet) = NewPair();

            Assert.Throws<ArgumentOutOfRangeException>(() => { OrbitalMechanics.PlaceFromElements(planet, sun, Elements(0.0, 0.1, 0, 0, 0, 0)); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { OrbitalMechanics.PlaceFromElements(planet, sun, Elements(AU, 1.0, 0, 0, 0, 0)); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { OrbitalMechanics.PlaceFromElements(planet, sun, Elements(AU, -0.1, 0, 0, 0, 0)); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { OrbitalMechanics.PlaceFromElements(planet, sun, Elements(AU, 0.1, 0, 0, 0, 0), 0.0); });
            Assert.Throws<ArgumentNullException>(() => { OrbitalMechanics.PlaceFromElements(null, sun, Elements(AU, 0.1, 0, 0, 0, 0)); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { OrbitalMechanics.SolveKepler(1.0, 1.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { OrbitalMechanics.SolveKepler(double.NaN, 0.5); });
        }
    }
}
