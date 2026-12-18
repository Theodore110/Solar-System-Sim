using System;
using SolarSystemSimulator.Data;
using SolarSystemSimulator.Visualization;
using Xunit;

namespace SolarSystemSimulator.Tests.Visualization
{
    public class RingTests
    {
        [Fact]
        public void SaturnsRings_FollowThePublishedBoundaries_InOrderWithoutOverlap()
        {
            RingSystem saturn = RingSystemData.Saturn;

            Assert.Equal(74658.0, saturn.InnerRadiusKm);
            Assert.Equal(136775.0, saturn.OuterRadiusKm);
            Assert.Equal("C Ring", saturn.BandAt(80000.0).Name);
            Assert.Equal("B Ring", saturn.BandAt(100000.0).Name);
            Assert.Equal("Cassini Division", saturn.BandAt(120000.0).Name);
            Assert.StartsWith("A Ring", saturn.BandAt(130000.0).Name);
            Assert.Equal("Encke Gap", saturn.BandAt(133589.0).Name);
            Assert.Null(saturn.BandAt(70000.0));
            Assert.Null(saturn.BandAt(140000.0));

            for (int i = 1; i < saturn.Bands.Count; i++)
            {
                Assert.True(saturn.Bands[i].InnerRadiusKm >= saturn.Bands[i - 1].OuterRadiusKm, saturn.Bands[i].Name);
            }
        }

        [Fact]
        public void TheBRing_IsTheMostOpaque_AndTheGapsAreNearlyClear()
        {
            RingSystem saturn = RingSystemData.Saturn;

            Assert.True(saturn.OpacityAt(100000.0) > saturn.OpacityAt(130000.0), "B denser than A");
            Assert.True(saturn.OpacityAt(130000.0) > saturn.OpacityAt(80000.0), "A denser than C");
            Assert.True(saturn.OpacityAt(120000.0) < 0.15, "Cassini Division is nearly empty");
            Assert.True(saturn.OpacityAt(133589.0) < 0.1, "Encke Gap is nearly empty");
            Assert.Equal(0.0, saturn.OpacityAt(50000.0));
        }

        [Fact]
        public void OnlySaturnHasRings()
        {
            Assert.Same(RingSystemData.Saturn, RingSystemData.For("saturn"));
            Assert.Null(RingSystemData.For("Jupiter"));
            Assert.Null(RingSystemData.For("Earth"));
            Assert.Throws<ArgumentNullException>(() => { RingSystemData.For(null); });
        }

        [Fact]
        public void BadRingDefinitions_AreRejected()
        {
            Assert.Throws<ArgumentException>(() => { new RingBand("", 1.0, 2.0, 0.5); });
            Assert.Throws<ArgumentException>(() => { new RingBand("X", 2.0, 1.0, 0.5); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new RingBand("X", 1.0, 2.0, 1.5); });
            Assert.Throws<ArgumentException>(() => { new RingSystem("P", new RingBand[0]); });
            Assert.Throws<ArgumentException>(() =>
            {
                new RingSystem("P", new[] { new RingBand("a", 1.0, 3.0, 0.5), new RingBand("b", 2.0, 4.0, 0.5) });
            });
        }

        [Fact]
        public void TheRingStrip_IsPremultiplied_AndMatchesTheBands()
        {
            RingSystem saturn = RingSystemData.Saturn;
            int width = 1024;
            byte[] pixels = RingTextureGenerator.Generate(saturn, width, 2, 1);

            Assert.Equal(width * 2 * 4, pixels.Length);

            double MeanAlpha(double fromKm, double toKm)
            {
                double span = saturn.OuterRadiusKm - saturn.InnerRadiusKm;
                int from = (int)((fromKm - saturn.InnerRadiusKm) / span * width);
                int to = (int)((toKm - saturn.InnerRadiusKm) / span * width);
                double sum = 0.0;
                for (int x = from; x < to; x++) sum += pixels[x * 4 + 3];
                return sum / (to - from) / 255.0;
            }

            for (int i = 0; i < width; i++)
            {
                int alpha = pixels[i * 4 + 3];
                Assert.True(pixels[i * 4] <= alpha && pixels[i * 4 + 1] <= alpha && pixels[i * 4 + 2] <= alpha, "colour must not exceed alpha at column " + i);
            }

            Assert.True(MeanAlpha(95000.0, 115000.0) > MeanAlpha(125000.0, 132000.0), "B ring more opaque than A ring");
            Assert.True(MeanAlpha(125000.0, 132000.0) > MeanAlpha(76000.0, 90000.0), "A ring more opaque than C ring");
            Assert.True(MeanAlpha(118500.0, 121500.0) < 0.2, "Cassini Division is nearly transparent");

            byte[] again = RingTextureGenerator.Generate(saturn, width, 2, 1);
            Assert.Equal(pixels, again);
            Assert.Equal(pixels[0], pixels[width * 4]); // the second row repeats the first
        }

        [Fact]
        public void RingTextureGenerator_ValidatesItsArguments()
        {
            Assert.Throws<ArgumentNullException>(() => { RingTextureGenerator.Generate(null, 64, 1, 1); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { RingTextureGenerator.Generate(RingSystemData.Saturn, 4, 1, 1); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { RingTextureGenerator.Generate(RingSystemData.Saturn, 64, 0, 1); });
        }
    }
}
