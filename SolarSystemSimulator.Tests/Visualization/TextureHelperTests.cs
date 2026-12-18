using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Visualization;
using Xunit;

namespace SolarSystemSimulator.Tests.Visualization
{
    public class TextureHelperTests
    {
        [Fact]
        public void LevelCount_IsOnePlusLogTwoOfTheLargerSide()
        {
            Assert.Equal(10, TextureMips.LevelCount(512, 256));
            Assert.Equal(9, TextureMips.LevelCount(256, 128));
            Assert.Equal(11, TextureMips.LevelCount(1024, 1));
            Assert.Equal(1, TextureMips.LevelCount(1, 1));
            Assert.Equal(6, TextureMips.LevelCount(33, 8));
            Assert.Throws<ArgumentOutOfRangeException>(() => { TextureMips.LevelCount(0, 4); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { TextureMips.LevelCount(4, 0); });
        }

        [Fact]
        public void Build_HalvesEachLevel_AndKeepsTheOriginalAsLevelZero()
        {
            byte[] image = SurfaceTextureGenerator.Generate(SurfaceStyle.Rocky, new BodyColor(180, 160, 140), 64, 32, 1);
            byte[][] chain = TextureMips.Build(image, 64, 32);

            Assert.Equal(TextureMips.LevelCount(64, 32), chain.Length);
            Assert.Same(image, chain[0]);
            for (int level = 0; level < chain.Length; level++)
            {
                TextureMips.LevelSize(level, 64, 32, out int w, out int h);
                Assert.Equal(w * h * 4, chain[level].Length);
            }

            Assert.Equal(4, chain[chain.Length - 1].Length); // the last level is a single pixel
        }

        [Fact]
        public void Build_AveragesBlocks_SoTheMeanColourIsPreserved()
        {
            byte[] image = SurfaceTextureGenerator.Generate(SurfaceStyle.GasBanded, new BodyColor(212, 170, 128), 64, 32, 1);
            byte[][] chain = TextureMips.Build(image, 64, 32);

            double MeanRed(byte[] level)
            {
                double sum = 0.0;
                for (int i = 0; i < level.Length; i += 4) sum += level[i];
                return sum / (level.Length / 4);
            }

            double original = MeanRed(chain[0]);
            for (int level = 1; level < chain.Length; level++)
            {
                Approx.Absolute(original, MeanRed(chain[level]), 2.0, "mean red at level " + level);
            }
        }

        [Fact]
        public void Build_AveragesTwoByTwoBlocks_Exactly()
        {
            // Four pixels: 0, 100, 200, 40 in every channel average to 85.
            byte[] image =
            {
                0, 0, 0, 0,        100, 100, 100, 100,
                200, 200, 200, 200, 40, 40, 40, 40
            };

            byte[][] chain = TextureMips.Build(image, 2, 2);

            Assert.Equal(2, chain.Length);
            Assert.Equal(new byte[] { 85, 85, 85, 85 }, chain[1]);
        }

        [Fact]
        public void Build_HandlesOneRowStrips_AndValidatesItsInput()
        {
            byte[] strip = new byte[16 * 4];
            for (int i = 0; i < strip.Length; i++) strip[i] = (byte)(i % 200);

            byte[][] chain = TextureMips.Build(strip, 16, 1);

            Assert.Equal(5, chain.Length);
            Assert.Equal(4, chain[4].Length);
            Assert.Throws<ArgumentNullException>(() => { TextureMips.Build(null, 2, 2); });
            Assert.Throws<ArgumentException>(() => { TextureMips.Build(new byte[10], 2, 2); });
        }

        [Fact]
        public void TheGlowDisc_IsBrightestInTheMiddle_AndFadesToNothingAtTheEdge()
        {
            int size = 64;
            byte[] glow = GlowTextureGenerator.Generate(size, 2.0);

            Assert.Equal(size * size * 4, glow.Length);
            int centre = ((size / 2) * size + size / 2) * 4;
            int edge = (size / 2 * size) * 4;
            int corner = 0;

            Assert.True(glow[centre] > 240, "centre " + glow[centre]);
            Assert.True(glow[edge] < 10, "edge " + glow[edge]);
            Assert.Equal((byte)0, glow[corner]);

            // Premultiplied: all four channels equal; brightness falls steadily outwards along a row.
            int previous = 256;
            for (int x = size / 2; x < size; x++)
            {
                int i = ((size / 2) * size + x) * 4;
                Assert.Equal(glow[i], glow[i + 3]);
                Assert.True(glow[i] <= previous, "monotonic at column " + x);
                previous = glow[i];
            }

            byte[] tighter = GlowTextureGenerator.Generate(size, 4.0);
            Assert.True(tighter[((size / 2) * size + size * 3 / 4) * 4] < glow[((size / 2) * size + size * 3 / 4) * 4], "a larger falloff concentrates the glow");
            Assert.Throws<ArgumentOutOfRangeException>(() => { GlowTextureGenerator.Generate(1, 2.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { GlowTextureGenerator.Generate(8, 0.0); });
        }

        [Fact]
        public void MoonSystemRenderRadius_CoversTheOutermostMoon_AndIsZeroWithoutMoons()
        {
            var scale = new VisualizationScale();
            SolarSystem system = SolarSystemFactory.Create();

            foreach (Planet planet in system.Planets)
            {
                double radius = scale.MoonSystemRenderRadius(planet, system);
                if (planet.MoonCount == 0)
                {
                    Assert.Equal(0.0, radius);
                    continue;
                }

                foreach (Moon moon in planet.Moons)
                {
                    double distance = (scale.RenderPosition(moon) - scale.RenderPosition(planet)).Length;
                    Assert.True(radius >= distance, planet.Name + ": " + moon.Name + " lies outside the moon system radius");
                }
            }

            Assert.True(scale.MoonSystemRenderRadius(system.GetPlanet("Saturn"), system) > scale.MoonSystemRenderRadius(system.GetPlanet("Mars"), system));
            Assert.Throws<ArgumentNullException>(() => { scale.MoonSystemRenderRadius(null, system); });
            Assert.Throws<ArgumentNullException>(() => { scale.MoonSystemRenderRadius(system.GetPlanet("Earth"), null); });
        }
    }
}
