using System;
using SolarSystemSimulator.Data;

namespace SolarSystemSimulator.Visualization
{
    /// <summary>
    /// Paints a ring system as a one-dimensional strip: column 0 is the ring's inner edge and the last column its
    /// outer edge. The renderer wraps this strip around an annulus. Colour and opacity follow the real bands (the
    /// faint C ring, the bright B ring, the nearly empty Cassini Division, the A ring and the thin Encke Gap) with
    /// fine concentric "ringlets" added by noise.
    ///
    /// The output is RGBA bytes with PREMULTIPLIED alpha (colour already multiplied by opacity), which is what
    /// MonoGame's <c>BlendState.AlphaBlend</c> expects.
    /// </summary>
    public static class RingTextureGenerator
    {
        /// <param name="rows">Number of identical rows (the strip is 1D; a couple of rows keeps every GPU happy).</param>
        public static byte[] Generate(RingSystem ring, int width, int rows, int seed)
        {
            if (ring == null) throw new ArgumentNullException(nameof(ring));
            if (width < 8) throw new ArgumentOutOfRangeException(nameof(width), "The strip needs at least 8 columns.");
            if (rows < 1) throw new ArgumentOutOfRangeException(nameof(rows), "At least one row is required.");

            var strip = new byte[width * 4];
            double inner = ring.InnerRadiusKm;
            double span = ring.OuterRadiusKm - inner;

            for (int x = 0; x < width; x++)
            {
                double radiusKm = inner + span * (x + 0.5) / width;
                RingBand band = ring.BandAt(radiusKm);

                double opacity = 0.0;
                double brightness = 0.8;
                if (band != null)
                {
                    // Fine concentric ringlets: noise that depends only on the radius.
                    double ringlets = Noise.Fbm(radiusKm / 220.0, 0.5, 0.5, 4, seed);
                    double coarse = Noise.Fbm(radiusKm / 2500.0, 3.5, 1.5, 3, seed + 3);
                    opacity = Clamp01(band.Opacity * (0.70 + 0.60 * ringlets));
                    // Never above 1: with premultiplied alpha the colour must not exceed the opacity.
                    brightness = Math.Min(1.0, BrightnessOf(band) * (0.85 + 0.30 * coarse));
                }

                strip[x * 4 + 0] = ToByte(0.95 * brightness * opacity);
                strip[x * 4 + 1] = ToByte(0.86 * brightness * opacity);
                strip[x * 4 + 2] = ToByte(0.70 * brightness * opacity);
                strip[x * 4 + 3] = ToByte(opacity);
            }

            var pixels = new byte[width * rows * 4];
            for (int r = 0; r < rows; r++)
            {
                Array.Copy(strip, 0, pixels, r * width * 4, width * 4);
            }

            return pixels;
        }

        private static double BrightnessOf(RingBand band)
        {
            if (band.Name.StartsWith("B", StringComparison.Ordinal)) return 0.9;
            if (band.Name.StartsWith("A", StringComparison.Ordinal)) return 0.88;
            if (band.Name.StartsWith("C", StringComparison.Ordinal) && !band.Name.StartsWith("Ca", StringComparison.Ordinal)) return 0.62;
            return 0.70;
        }

        private static double Clamp01(double v)
        {
            return v < 0.0 ? 0.0 : (v > 1.0 ? 1.0 : v);
        }

        private static byte ToByte(double value)
        {
            return (byte)(Clamp01(value) * 255.0 + 0.5);
        }
    }
}
