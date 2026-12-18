using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;
using Xunit;

namespace SolarSystemSimulator.Tests.Physics
{
    /// <summary>Closed-form Kepler relations, checked against well-known astronomical values.</summary>
    public class OrbitalMechanicsTests
    {
        private const double SunMass = TestSystems.SunMass;
        private const double EarthMass = TestSystems.EarthMass;
        private const double AU = TestSystems.AU;

        [Fact]
        public void EarthsOrbitalSpeed_IsAbout29point78KilometresPerSecond()
        {
            double mu = PhysicsConstants.GravitationalConstant * (SunMass + EarthMass);

            Approx.Relative(29780.0, OrbitalMechanics.CircularSpeed(mu, AU), 0.002, "circular speed at 1 AU");
        }

        [Fact]
        public void KeplersThirdLaw_GivesAYearForEarthAndAMonthForTheMoon()
        {
            double muSun = PhysicsConstants.GravitationalConstant * (SunMass + EarthMass);
            double muEarth = PhysicsConstants.GravitationalConstant * (EarthMass + TestSystems.MoonMass);

            Approx.Relative(365.25 * 86400.0, OrbitalMechanics.Period(muSun, AU), 0.001, "Earth's period");
            Approx.Relative(27.32 * 86400.0, OrbitalMechanics.Period(muEarth, TestSystems.EarthMoonDistance), 0.005, "Moon's sidereal period");
        }

        [Fact]
        public void VisViva_ReproducesCircularAndEscapeSpeeds()
        {
            double mu = 3.986e14;
            double r = 7.0e6;

            Approx.Relative(OrbitalMechanics.CircularSpeed(mu, r), OrbitalMechanics.VisViva(mu, r, r), 1e-12, "vis-viva with a = r");
            Approx.Relative(Math.Sqrt(2.0) * OrbitalMechanics.CircularSpeed(mu, r), OrbitalMechanics.EscapeSpeed(mu, r), 1e-12, "escape = sqrt(2) x circular");
        }

        [Fact]
        public void PlaceAtPeriapsis_ProducesTheRequestedOrbit()
        {
            var sun = new Star("Sun", SunMass, 6.957e8, BodyColor.White);
            var planet = new Planet("P", EarthMass, 6.371e6, BodyColor.White, sun);

            OrbitalMechanics.PlaceAtPeriapsis(planet, sun, AU, 0.0167);
            OrbitalElements elements = OrbitalMechanics.ComputeElements(planet, sun);

            Approx.Relative(AU, elements.SemiMajorAxis, 1e-9, "semi-major axis");
            Approx.Absolute(0.0167, elements.Eccentricity, 1e-9, "eccentricity");
            Approx.Relative(AU * (1.0 - 0.0167), elements.Periapsis, 1e-9, "periapsis a(1-e)");
            Approx.Relative(AU * (1.0 + 0.0167), elements.Apoapsis, 1e-9, "apoapsis a(1+e)");
            Approx.Relative(AU * (1.0 - 0.0167), (planet.Position - sun.Position).Length, 1e-12, "starts at periapsis");
            Assert.True(elements.IsBound, "bound orbit");
            Assert.True(elements.SpecificAngularMomentum.Y > 0.0, "prograde: angular momentum along +Y");
            Approx.Absolute(0.0, elements.Inclination, 1e-6, "in the ecliptic plane");
        }

        [Fact]
        public void CircularOrbit_HasZeroEccentricity()
        {
            var sun = new Star("Sun", SunMass, 6.957e8, BodyColor.White);
            var planet = new Planet("P", EarthMass, 6.371e6, BodyColor.White, sun);

            OrbitalMechanics.PlaceAtPeriapsis(planet, sun, AU, 0.0, 1.234);

            Approx.Absolute(0.0, OrbitalMechanics.ComputeElements(planet, sun).Eccentricity, 1e-9, "eccentricity");
        }

        [Fact]
        public void FasterThanEscapeSpeed_IsHyperbolic()
        {
            double mu = PhysicsConstants.GravitationalConstant * SunMass;
            Vector3d position = new Vector3d(AU, 0, 0);
            Vector3d velocity = new Vector3d(0, 0, -1.5 * OrbitalMechanics.EscapeSpeed(mu, AU));

            OrbitalElements elements = OrbitalMechanics.ComputeElements(position, velocity, mu);

            Assert.True(elements.Eccentricity > 1.0, "eccentricity above 1");
            Assert.False(elements.IsBound, "not bound");
            Assert.True(double.IsNaN(elements.Period), "no period for an unbound path");
            Assert.True(elements.SemiMajorAxis < 0.0, "negative semi-major axis for a hyperbola");
        }

        [Fact]
        public void PlaceAtPeriapsis_RejectsInvalidOrbits()
        {
            var sun = new Star("Sun", SunMass, 6.957e8, BodyColor.White);
            var planet = new Planet("P", EarthMass, 6.371e6, BodyColor.White, sun);

            Assert.Throws<ArgumentOutOfRangeException>(() => { OrbitalMechanics.PlaceAtPeriapsis(planet, sun, 0.0, 0.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { OrbitalMechanics.PlaceAtPeriapsis(planet, sun, AU, 1.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { OrbitalMechanics.PlaceAtPeriapsis(planet, sun, AU, -0.1); });
            Assert.Throws<ArgumentNullException>(() => { OrbitalMechanics.PlaceAtPeriapsis(null, sun, AU, 0.0); });
        }

        [Fact]
        public void CenterOnBarycenter_ZeroesMomentumAndCentreOfMass_ButKeepsTheOrbit()
        {
            var sun = new Star("Sun", SunMass, 6.957e8, BodyColor.White);
            var planet = new Planet("P", EarthMass, 6.371e6, BodyColor.White, sun);
            sun.Position = new Vector3d(5e9, 1e9, -2e9);
            sun.Velocity = new Vector3d(10.0, 5.0, 3.0);
            OrbitalMechanics.PlaceAtPeriapsis(planet, sun, AU, 0.1);
            var bodies = new CelestialBody[] { sun, planet };
            OrbitalElements before = OrbitalMechanics.ComputeElements(planet, sun);

            OrbitalMechanics.CenterOnBarycenter(bodies);

            Approx.Absolute(0.0, SystemMeasurements.CenterOfMass(bodies).Length, 1.0, "centre of mass (m)");
            Approx.Absolute(0.0, SystemMeasurements.TotalMomentum(bodies).Length / SystemMeasurements.MomentumScale(bodies), 1e-12, "momentum fraction");
            OrbitalElements after = OrbitalMechanics.ComputeElements(planet, sun);
            Approx.Relative(before.SemiMajorAxis, after.SemiMajorAxis, 1e-12, "semi-major axis unchanged");
            Approx.Absolute(before.Eccentricity, after.Eccentricity, 1e-12, "eccentricity unchanged");
        }
    }
}
