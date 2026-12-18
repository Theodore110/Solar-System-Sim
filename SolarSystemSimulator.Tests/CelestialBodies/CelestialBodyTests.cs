using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;
using Xunit;

namespace SolarSystemSimulator.Tests.CelestialBodies
{
    public class CelestialBodyTests
    {
        private static Planet MakeEarth()
        {
            return new Planet("Earth", 5.972e24, 6.371e6, new BodyColor(40, 90, 200));
        }

        [Fact]
        public void Constructor_RejectsInvalidNameMassAndRadius()
        {
            var color = BodyColor.White;
            Assert.Throws<ArgumentException>(() => { new Planet("", 1.0, 1.0, color); });
            Assert.Throws<ArgumentException>(() => { new Planet("  ", 1.0, 1.0, color); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new Planet("X", 0.0, 1.0, color); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new Planet("X", double.NaN, 1.0, color); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new Planet("X", 1.0, -1.0, color); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new Planet("X", 1.0, double.PositiveInfinity, color); });
        }

        [Fact]
        public void DerivedGravitationalProperties_MatchEarthValues()
        {
            Planet earth = MakeEarth();

            Approx.Relative(3.986e14, earth.Mu, 0.001, "GM of Earth");
            Approx.Relative(9.82, earth.SurfaceGravity, 0.005, "surface gravity");
            Approx.Relative(5514.0, earth.MeanDensity, 0.01, "mean density");
        }

        [Fact]
        public void KineticEnergy_IsHalfMassTimesSpeedSquared()
        {
            Planet body = MakeEarth();
            body.Velocity = new Vector3d(29780, 0, 0);

            Approx.Relative(0.5 * 5.972e24 * 29780.0 * 29780.0, body.KineticEnergy, 1e-12, "1/2 m v^2");
        }

        [Fact]
        public void DistanceTo_IsTheEuclideanDistance()
        {
            Planet a = MakeEarth();
            Planet b = new Planet("B", 1.0, 1.0, BodyColor.White);
            a.Position = Vector3d.Zero;
            b.Position = new Vector3d(3, 4, 12);

            Approx.Absolute(13.0, a.DistanceTo(b), 1e-12);
            Assert.Throws<ArgumentNullException>(() => { a.DistanceTo(null); });
        }

        [Fact]
        public void AxialTilt_RotatesTheSpinAxisAwayFromEclipticNorth()
        {
            Planet p = MakeEarth();

            p.AxialTilt = 0.0;
            Approx.Absolute(1.0, p.RotationAxis.Y, 1e-12, "no tilt: axis is +Y");

            p.AxialTilt = Math.PI / 2.0;
            Approx.Absolute(1.0, p.RotationAxis.X, 1e-12, "90 degrees: axis lies in the ecliptic");
            Approx.Absolute(0.0, p.RotationAxis.Y, 1e-12, "90 degrees: no Y component");

            p.AxialTilt = Math.PI; // upside down, e.g. Venus at 177 degrees spins retrograde
            Approx.Absolute(-1.0, p.RotationAxis.Y, 1e-12, "180 degrees: axis is -Y");

            p.AxialTilt = 0.4091; // Earth's ~23.44 degrees
            Approx.Absolute(1.0, p.RotationAxis.Length, 1e-12, "axis stays unit length");
        }

        [Fact]
        public void RotationPeriod_SetsAngularVelocity_AndRejectsNegativeValues()
        {
            Planet p = MakeEarth();
            Approx.Absolute(0.0, p.AngularVelocity, 0.0, "unset period means not rotating");

            p.RotationPeriod = 86400.0;
            Approx.Relative(2.0 * Math.PI / 86400.0, p.AngularVelocity, 1e-12, "omega = 2 pi / T");

            Assert.Throws<ArgumentOutOfRangeException>(() => { p.RotationPeriod = -1.0; });
            Assert.Throws<ArgumentOutOfRangeException>(() => { p.RotationPeriod = double.NaN; });
        }

        [Fact]
        public void AdvanceRotation_AccumulatesAndWrapsTheSpinAngle()
        {
            Planet p = MakeEarth();
            p.RotationPeriod = 86400.0;

            p.AdvanceRotation(43200.0); // half a day
            Approx.Absolute(Math.PI, p.RotationAngle, 1e-9, "half a turn");

            p.AdvanceRotation(86400.0 + 21600.0); // one full turn plus a quarter
            Approx.Absolute(Math.PI * 1.5, p.RotationAngle, 1e-9, "wrapped angle");
            Assert.True(p.RotationAngle >= 0.0 && p.RotationAngle < 2.0 * Math.PI, "stays within [0, 2 pi)");

            p.AdvanceRotation(-86400.0 * 2.0); // going backwards by whole turns changes nothing
            Approx.Absolute(Math.PI * 1.5, p.RotationAngle, 1e-6, "negative step wraps");
        }

        [Fact]
        public void ResetToInitialState_RestoresSavedPositionAndVelocity()
        {
            Planet p = MakeEarth();
            p.RotationPeriod = 86400.0;
            p.Position = new Vector3d(1.5e11, 0, 0);
            p.Velocity = new Vector3d(0, 0, 29780);
            p.SaveInitialState();

            p.Position = new Vector3d(9, 9, 9);
            p.Velocity = new Vector3d(8, 8, 8);
            p.Acceleration = new Vector3d(7, 7, 7);
            p.AdvanceRotation(1000.0);

            p.ResetToInitialState();

            Assert.Equal(new Vector3d(1.5e11, 0, 0), p.Position);
            Assert.Equal(new Vector3d(0, 0, 29780), p.Velocity);
            Assert.Equal(Vector3d.Zero, p.Acceleration);
            Approx.Absolute(0.0, p.RotationAngle, 0.0, "spin angle");
        }

        [Fact]
        public void Moon_RegistersWithItsParentPlanet()
        {
            var sun = new Star("Sun", 1.98847e30, 6.957e8, new BodyColor(255, 220, 120), 3.828e26, 5772.0);
            var earth = new Planet("Earth", 5.972e24, 6.371e6, new BodyColor(40, 90, 200), sun);
            var moon = new Moon("Moon", earth, 7.342e22, 1.7374e6, new BodyColor(170, 170, 170));

            Assert.Equal(1, earth.MoonCount);
            Assert.Same(moon, earth.Moons[0]);
            Assert.Same(earth, moon.ParentPlanet);
            Assert.Same(earth, moon.Parent);
            Assert.Same(sun, earth.Parent);
            Assert.Equal(BodyType.Moon, moon.Type);
            Assert.Equal(BodyType.Planet, earth.Type);
            Assert.Equal(BodyType.Star, sun.Type);
        }

        [Fact]
        public void Moon_RequiresAParentPlanet()
        {
            Assert.Throws<ArgumentNullException>(() => { new Moon("Orphan", null, 1.0, 1.0, BodyColor.White); });
        }

        [Fact]
        public void Planet_CanHostSeveralMoons_WithoutTouchingTheEngine()
        {
            var jupiter = new Planet("Jupiter", 1.8982e27, 6.9911e7, BodyColor.White);
            new Moon("Io", jupiter, 8.93e22, 1.8216e6, BodyColor.White);
            new Moon("Europa", jupiter, 4.8e22, 1.5608e6, BodyColor.White);
            new Moon("Ganymede", jupiter, 1.48e23, 2.6341e6, BodyColor.White);
            new Moon("Callisto", jupiter, 1.08e23, 2.4103e6, BodyColor.White);

            Assert.Equal(4, jupiter.MoonCount);
            Assert.Equal("Ganymede", jupiter.Moons[2].Name);
        }

        [Fact]
        public void Star_StoresLuminosityAndTemperature()
        {
            var sun = new Star("Sun", 1.98847e30, 6.957e8, BodyColor.White, 3.828e26, 5772.0);

            Approx.Relative(3.828e26, sun.Luminosity, 1e-12);
            Approx.Relative(5772.0, sun.SurfaceTemperature, 1e-12);
            Assert.True(sun.Parent == null, "a star has no parent");
        }
    }
}
