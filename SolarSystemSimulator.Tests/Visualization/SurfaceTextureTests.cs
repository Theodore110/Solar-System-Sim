using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Data;
using SolarSystemSimulator.Visualization;
using Xunit;

namespace SolarSystemSimulator.Tests.Visualization
{
    public class SurfaceTextureTests
    {
        private const int W = 128;
        private const int H = 64;

        private static double Luma(byte[] p, int x, int y)
        {
            int i = (y * W + x) * 4;
            return (0.299 * p[i] + 0.587 * p[i + 1] + 0.114 * p[i + 2]) / 255.0;
        }

        private static double MeanLuma(byte[] p)
        {
            double sum = 0.0;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    sum += Luma(p, x, y);
            return sum / (W * H);
        }

        [Fact]
        public void Noise_IsRepeatable_Smooth_AndInRange()
        {
            Assert.Equal(Noise.Value(1.3, 2.7, -0.4, 5), Noise.Value(1.3, 2.7, -0.4, 5));
            Assert.NotEqual(Noise.Value(1.3, 2.7, -0.4, 5), Noise.Value(1.3, 2.7, -0.4, 6));

            double previous = Noise.Value(0.0, 0.3, 0.7, 1);
            for (int i = 1; i <= 2000; i++)
            {
                double x = i * 0.001;
                double v = Noise.Value(x, 0.3, 0.7, 1);
                Assert.True(v >= 0.0 && v < 1.0, "range");
                Assert.True(Math.Abs(v - previous) < 0.02, "a 0.001 step changes the value smoothly");
                previous = v;
            }

            double sum = 0.0;
            for (int i = 0; i < 4000; i++) sum += Noise.Fbm(i * 0.37, i * 0.11, i * 0.53, 4, 9);
            Approx.Absolute(0.5, sum / 4000.0, 0.05, "mean of fractal noise");
            Assert.Throws<ArgumentOutOfRangeException>(() => { Noise.Fbm(0, 0, 0, 0, 1); });
        }

        [Fact]
        public void EveryStyle_MakesAFullyOpaqueTextureOfTheRequestedSize()
        {
            foreach (SurfaceStyle style in Enum.GetValues(typeof(SurfaceStyle)))
            {
                byte[] pixels = SurfaceTextureGenerator.Generate(style, new BodyColor(180, 160, 140), W, H, 1);

                Assert.Equal(W * H * 4, pixels.Length);
                for (int i = 3; i < pixels.Length; i += 4) Assert.Equal((byte)255, pixels[i]);

                double mean = MeanLuma(pixels);
                Assert.True(mean > 0.05 && mean < 0.98, style + " mean brightness " + mean.ToString("F3"));
            }
        }

        [Fact]
        public void Generation_IsRepeatable_AndTheSeedChangesTheLandscape()
        {
            var colour = new BodyColor(200, 180, 150);
            byte[] a = SurfaceTextureGenerator.Generate(SurfaceStyle.Rocky, colour, W, H, 4);
            byte[] b = SurfaceTextureGenerator.Generate(SurfaceStyle.Rocky, colour, W, H, 4);
            byte[] c = SurfaceTextureGenerator.Generate(SurfaceStyle.Rocky, colour, W, H, 5);

            Assert.Equal(a, b);
            Assert.False(a.AsSpan().SequenceEqual(c), "a different seed paints differently");
        }

        [Fact]
        public void EveryStyle_WrapsSeamlesslyAroundTheDateLine()
        {
            // The last and first columns are neighbours on the sphere. A seamless texture changes across that pair
            // no more than across the steepest ordinary pair of neighbouring columns; a hard seam would change far more.
            foreach (SurfaceStyle style in Enum.GetValues(typeof(SurfaceStyle)))
            {
                byte[] p = SurfaceTextureGenerator.Generate(style, new BodyColor(180, 160, 140), W, H, 2);

                double seam = 0.0, steepestInside = 0.0;
                for (int y = 4; y < H - 4; y++) seam += Math.Abs(Luma(p, 0, y) - Luma(p, W - 1, y));
                for (int x = 0; x < W - 1; x++)
                {
                    double column = 0.0;
                    for (int y = 4; y < H - 4; y++) column += Math.Abs(Luma(p, x, y) - Luma(p, x + 1, y));
                    steepestInside = Math.Max(steepestInside, column);
                }

                Assert.True(seam <= 1.3 * steepestInside + 0.1, style + ": seam difference " + seam.ToString("F3") + " against steepest ordinary " + steepestInside.ToString("F3"));
            }
        }

        [Fact]
        public void TheSun_IsMuchBrighterThanAGreyMoon()
        {
            double sun = MeanLuma(SurfaceTextureGenerator.Generate(SurfaceStyle.Sun, new BodyColor(255, 214, 102), W, H, 1));
            double moon = MeanLuma(SurfaceTextureGenerator.Generate(SurfaceStyle.MoonLike, new BodyColor(176, 176, 172), W, H, 1));

            Console.WriteLine("mean brightness: Sun {0:F3}, Moon {1:F3}", sun, moon);
            Assert.True(sun > moon + 0.10, "Sun " + sun.ToString("F3") + " vs Moon " + moon.ToString("F3"));
        }

        [Fact]
        public void TheEarthMap_HasOceans_Land_Ice_AndClouds()
        {
            byte[] p = SurfaceTextureGenerator.Generate(SurfaceStyle.Earth, new BodyColor(64, 112, 204), 256, 128, 1);

            int ocean = 0, land = 0, white = 0;
            for (int i = 0; i < p.Length; i += 4)
            {
                int r = p[i], g = p[i + 1], b = p[i + 2];
                if (r > 215 && g > 215 && b > 215) white++;
                else if (b > r + 30 && b >= g) ocean++;
                else if (g > b && g >= r - 10) land++;
            }

            double pixels = p.Length / 4.0;
            Console.WriteLine("Earth map: ocean {0:P1}, green land {1:P1}, white {2:P1}", ocean / pixels, land / pixels, white / pixels);
            Assert.True(ocean / pixels > 0.35 && ocean / pixels < 0.85, "ocean fraction " + (ocean / pixels).ToString("P1"));
            Assert.True(land / pixels > 0.03, "land fraction " + (land / pixels).ToString("P1"));
            Assert.True(white / pixels > 0.02, "ice and cloud fraction " + (white / pixels).ToString("P1"));
        }

        [Fact]
        public void JupitersMap_IsBanded_VariesMoreWithLatitudeThanWithLongitude()
        {
            byte[] p = SurfaceTextureGenerator.Generate(SurfaceStyle.GasBanded, new BodyColor(212, 170, 128), W, H, 1);

            double vertical = 0.0, horizontal = 0.0;
            for (int y = 8; y < H - 8; y++)
            {
                for (int x = 0; x < W - 1; x++)
                {
                    horizontal += Math.Abs(Luma(p, x, y) - Luma(p, x + 1, y));
                    vertical += Math.Abs(Luma(p, x, y) - Luma(p, x, y + 1));
                }
            }

            Console.WriteLine("Jupiter banding: vertical change {0:F1}, horizontal change {1:F1}", vertical, horizontal);
            Assert.True(vertical > 1.5 * horizontal, "bands run along lines of latitude");
        }

        [Fact]
        public void EveryNamedBodyHasAStyle_AndUnknownBodiesAreDrawnAsRock()
        {
            Assert.Equal(SurfaceStyle.Sun, SurfaceStyles.For("Sun"));
            Assert.Equal(SurfaceStyle.Earth, SurfaceStyles.For("earth"));
            Assert.Equal(SurfaceStyle.GasBanded, SurfaceStyles.For("Jupiter"));
            Assert.Equal(SurfaceStyle.Volcanic, SurfaceStyles.For("Io"));
            Assert.Equal(SurfaceStyle.Hazy, SurfaceStyles.For("Titan"));
            Assert.Equal(SurfaceStyle.TwoTone, SurfaceStyles.For("Iapetus"));
            Assert.Equal(SurfaceStyle.Rocky, SurfaceStyles.For("Planet X"));
            Assert.Throws<ArgumentNullException>(() => { SurfaceStyles.For(null); });
        }

        [Fact]
        public void Generate_ValidatesItsArguments()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => { SurfaceTextureGenerator.Generate(SurfaceStyle.Rocky, BodyColor.White, 1, 8, 1); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { SurfaceTextureGenerator.Generate(SurfaceStyle.Rocky, BodyColor.White, 8, 1, 1); });
        }
    }
}
