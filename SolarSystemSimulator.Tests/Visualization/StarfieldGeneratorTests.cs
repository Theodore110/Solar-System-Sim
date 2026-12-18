using System;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Visualization;
using Xunit;

namespace SolarSystemSimulator.Tests.Visualization
{
    public class StarfieldGeneratorTests
    {
        [Fact]
        public void Generate_ReturnsTheRequestedNumberOfUnitDirections()
        {
            BackgroundStar[] stars = StarfieldGenerator.Generate(2500, 42);

            Assert.Equal(2500, stars.Length);
            foreach (BackgroundStar star in stars)
            {
                Approx.Absolute(1.0, star.Direction.Length, 1e-9, "unit direction");
                Assert.True(star.Brightness >= 0.12 - 1e-12 && star.Brightness <= 1.0 + 1e-12, "brightness " + star.Brightness);
                Assert.True(star.AngularRadius > 0.0005 && star.AngularRadius < 0.004, "angular radius " + star.AngularRadius);
            }

            Assert.Equal(0, StarfieldGenerator.Generate(0, 1).Length);
        }

        [Fact]
        public void Generate_IsRepeatableForASeed_AndDiffersBetweenSeeds()
        {
            BackgroundStar[] a = StarfieldGenerator.Generate(100, 7);
            BackgroundStar[] b = StarfieldGenerator.Generate(100, 7);
            BackgroundStar[] c = StarfieldGenerator.Generate(100, 8);

            bool differsFromC = false;
            for (int i = 0; i < a.Length; i++)
            {
                Assert.Equal(a[i].Direction, b[i].Direction);
                Assert.Equal(a[i].Brightness, b[i].Brightness);
                if (a[i].Direction != c[i].Direction) differsFromC = true;
            }

            Assert.True(differsFromC, "a different seed gives a different sky");
        }

        [Fact]
        public void MostStarsAreFaint_AndAFewAreBright()
        {
            BackgroundStar[] stars = StarfieldGenerator.Generate(5000, 3);
            int faint = 0, bright = 0;
            foreach (BackgroundStar star in stars)
            {
                if (star.Brightness < 0.3) faint++;
                if (star.Brightness > 0.7) bright++;
            }

            Assert.True(faint > 0.65 * stars.Length, "faint stars: " + faint);
            Assert.True(bright > 0 && bright < 0.12 * stars.Length, "bright stars: " + bright);
        }

        [Fact]
        public void TheGalacticPole_IsTiltedAboutSixtyDegreesFromEclipticNorth()
        {
            Vector3d pole = StarfieldGenerator.GalacticPole;

            Approx.Absolute(1.0, pole.Length, 1e-12, "unit vector");
            double angle = Math.Acos(Vector3d.Dot(pole, Vector3d.UnitY)) * 180.0 / Math.PI;
            Approx.Absolute(60.2, angle, 1e-9, "tilt of the Milky Way plane from the ecliptic (degrees)");
        }

        [Fact]
        public void HalfTheStars_ConcentrateAlongTheMilkyWay()
        {
            BackgroundStar[] stars = StarfieldGenerator.Generate(8000, 11);
            Vector3d pole = StarfieldGenerator.GalacticPole;
            double sin15 = Math.Sin(15.0 * Math.PI / 180.0);

            int nearPlane = 0;
            foreach (BackgroundStar star in stars)
            {
                if (Math.Abs(Vector3d.Dot(star.Direction, pole)) < sin15) nearPlane++;
            }

            double fraction = nearPlane / (double)stars.Length;
            // A uniform sky would put 25.9% of stars within 15 degrees of any great circle.
            Assert.True(fraction > 0.50 && fraction < 0.70, "fraction within 15 degrees of the galactic plane: " + fraction.ToString("F3"));

            BackgroundStar[] uniform = StarfieldGenerator.Generate(8000, 11, milkyWayFraction: 0.0);
            int uniformNear = 0;
            foreach (BackgroundStar star in uniform)
            {
                if (Math.Abs(Vector3d.Dot(star.Direction, pole)) < sin15) uniformNear++;
            }

            Approx.Absolute(sin15, uniformNear / (double)uniform.Length, 0.02, "uniform sky has no band");
        }

        [Fact]
        public void Arguments_AreValidated()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => { StarfieldGenerator.Generate(-1, 1); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { StarfieldGenerator.Generate(10, 1, 1.5); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { StarfieldGenerator.Generate(10, 1, -0.1); });
        }
    }
}
