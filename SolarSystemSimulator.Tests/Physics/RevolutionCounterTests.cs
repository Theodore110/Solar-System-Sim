using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;
using Xunit;

namespace SolarSystemSimulator.Tests.Physics
{
    /// <summary>The period meter, and the tilted reference planes that moons are placed in.</summary>
    public class RevolutionCounterTests
    {
        private static Vector3d OnCircle(double radius, double angle)
        {
            // Counter-clockwise about +Y seen from above: angular momentum along +Y.
            return new Vector3d(radius * Math.Cos(angle), 0.0, -radius * Math.Sin(angle));
        }

        [Fact]
        public void MeasuresThePeriodOfUniformCircularMotion_FromSamplesThatDoNotDivideThePeriod()
        {
            double period = 1000.0;
            double omega = 2.0 * Math.PI / period;
            var counter = new RevolutionCounter(Vector3d.UnitY);
            counter.Start(0.0, OnCircle(5.0, 0.0));

            double dt = period / 37.0;
            int samples = 130; // 130 / 37 = 3.51 turns
            for (int i = 1; i <= samples; i++)
            {
                counter.Update(i * dt, OnCircle(5.0, omega * i * dt));
            }

            Assert.Equal(3, counter.Revolutions);
            Approx.Relative(period, counter.MeasuredPeriod, 1e-9, "measured period");
            Approx.Relative(omega * samples * dt, counter.SweptAngle, 1e-9, "swept angle");
        }

        [Fact]
        public void WorksForAnyOrbitOrientation_IncludingAPlaneStandingOnEdge()
        {
            // An orbit in the Y-Z plane (like a moon of Uranus seen from the ecliptic). The normal is +X.
            var counter = new RevolutionCounter(Vector3d.UnitX);
            double period = 600.0;
            double omega = 2.0 * Math.PI / period;
            counter.Start(0.0, new Vector3d(0.0, 1.0, 0.0));

            for (int i = 1; i <= 250; i++)
            {
                double angle = omega * i * 7.0;
                counter.Update(i * 7.0, new Vector3d(0.0, Math.Cos(angle), Math.Sin(angle))); // y toward z: counter-clockwise about +X
            }

            Assert.True(counter.Revolutions >= 2, "completed " + counter.Revolutions);
            Approx.Relative(period, counter.MeasuredPeriod, 1e-9, "measured period");
        }

        [Fact]
        public void MotionAgainstTheNormal_CountsNegativeAngle_AndNoRevolutions()
        {
            var counter = new RevolutionCounter(Vector3d.UnitY);
            counter.Start(0.0, OnCircle(1.0, 0.0));

            for (int i = 1; i <= 100; i++) counter.Update(i, OnCircle(1.0, -0.2 * i));

            Assert.Equal(0, counter.Revolutions);
            Assert.True(counter.SweptAngle < -19.0, "swept " + counter.SweptAngle);
            Assert.True(double.IsNaN(counter.MeasuredPeriod), "no period without a completed turn");
        }

        [Fact]
        public void FromState_TakesTheNormalFromAngularMomentum_SoRetrogradeOrbitsCountToo()
        {
            // Velocity opposite to the usual direction: the counter must follow the body's own sense of rotation.
            Vector3d position = new Vector3d(10.0, 0.0, 0.0);
            Vector3d velocity = new Vector3d(0.0, 0.0, 5.0); // r x v points along -Y
            RevolutionCounter counter = RevolutionCounter.FromState(position, velocity);
            counter.Start(0.0, position);

            double radius = 10.0;
            double omega = 0.05;
            for (int i = 1; i <= 300; i++)
            {
                counter.Update(i, new Vector3d(radius * Math.Cos(omega * i), 0.0, radius * Math.Sin(omega * i)));
            }

            Assert.True(counter.Revolutions >= 2, "completed " + counter.Revolutions);
            Approx.Relative(2.0 * Math.PI / omega, counter.MeasuredPeriod, 1e-9, "retrograde period");
        }

        [Fact]
        public void MeasuresFromTheStartTime_NotFromZero()
        {
            var counter = new RevolutionCounter(Vector3d.UnitY);
            counter.Start(5000.0, OnCircle(1.0, 0.0));
            double omega = 2.0 * Math.PI / 100.0;

            for (int i = 1; i <= 120; i++) counter.Update(5000.0 + i * 3.0, OnCircle(1.0, omega * i * 3.0));

            Approx.Relative(100.0, counter.MeasuredPeriod, 1e-9, "period independent of the start time");
        }

        [Fact]
        public void RevolutionCounter_RejectsInvalidUse()
        {
            Assert.Throws<ArgumentException>(() => { new RevolutionCounter(Vector3d.Zero); });
            var counter = new RevolutionCounter(Vector3d.UnitY);
            Assert.Throws<InvalidOperationException>(() => { counter.Update(1.0, Vector3d.UnitX); });
        }

        // ---- Tilted reference planes ----------------------------------------------------------------

        [Fact]
        public void RotateAboutSimulationZ_CarriesEclipticNorthOntoTheTiltedSpinAxis()
        {
            foreach (double tiltDegrees in new[] { 0.0, 23.44, 97.77, 177.36 })
            {
                double tilt = tiltDegrees * Math.PI / 180.0;
                var planet = new Planet("P", 1e24, 1e6, BodyColor.White) { AxialTilt = tilt };

                Vector3d rotated = EclipticFrame.RotateAboutSimulationZ(Vector3d.UnitY, -tilt);

                Approx.Absolute(0.0, (rotated - planet.RotationAxis).Length, 1e-12, "tilt " + tiltDegrees);
            }
        }

        [Fact]
        public void PlaceFromElements_InAPlanetsEquatorialPlane_PutsTheOrbitNormalOnItsSpinAxis()
        {
            var primary = new Planet("Uranus", 8.68e25, 2.5e7, BodyColor.White) { AxialTilt = 97.77 * Math.PI / 180.0 };
            var moon = new Planet("Moon", 1e21, 1e5, BodyColor.White);
            double mass = primary.Mass;

            // Inclination 0 in the equatorial frame: the orbit normal IS the planet's spin axis.
            var flat = new KeplerElements(4.0e8, 0.01, 0.0, 0.0, 0.0, 1.0);
            OrbitalMechanics.PlaceFromElements(moon, primary, flat, mass, primary.AxialTilt);
            Vector3d normal = OrbitalMechanics.ComputeElements(moon, primary).SpecificAngularMomentum.Normalized();
            Approx.Absolute(0.0, (normal - primary.RotationAxis).Length, 1e-9, "orbit normal vs spin axis");

            // Inclination i in that frame: the normal is tilted by exactly i from the spin axis.
            foreach (double inclinationDegrees in new[] { 4.34, 14.72, 90.0, 157.345 })
            {
                var tilted = new KeplerElements(4.0e8, 0.01, inclinationDegrees * Math.PI / 180.0, 0.7, 1.1, 2.0);
                OrbitalMechanics.PlaceFromElements(moon, primary, tilted, mass, primary.AxialTilt);
                Vector3d h = OrbitalMechanics.ComputeElements(moon, primary).SpecificAngularMomentum.Normalized();
                double angle = Math.Acos(Math.Max(-1.0, Math.Min(1.0, Vector3d.Dot(h, primary.RotationAxis)))) * 180.0 / Math.PI;
                Approx.Absolute(inclinationDegrees, angle, 1e-6, "inclination " + inclinationDegrees);
            }
        }

        [Fact]
        public void PlaceFromElements_WithoutATilt_StillMeansTheEcliptic()
        {
            var primary = new Planet("Earth", 5.97e24, 6.4e6, BodyColor.White) { AxialTilt = 0.4091 };
            var moon = new Planet("Moon", 7.3e22, 1.7e6, BodyColor.White);
            var elements = new KeplerElements(3.844e8, 0.0554, 5.16 * Math.PI / 180.0, 2.18, 5.55, 2.36);

            OrbitalMechanics.PlaceFromElements(moon, primary, elements);
            Vector3d h = OrbitalMechanics.ComputeElements(moon, primary).SpecificAngularMomentum.Normalized();

            double angleFromNorth = Math.Acos(Vector3d.Dot(h, Vector3d.UnitY)) * 180.0 / Math.PI;
            Approx.Absolute(5.16, angleFromNorth, 1e-6, "tilt from ecliptic north, in degrees");
            Assert.Throws<ArgumentOutOfRangeException>(() =>
            {
                OrbitalMechanics.PlaceFromElements(moon, primary, elements, primary.Mass, double.NaN);
            });
        }
    }
}
