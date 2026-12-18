using System;

namespace SolarSystemSimulator.Visualization
{
    /// <summary>
    /// A square image holding a soft white disc that fades smoothly to nothing at its edge. It is stretched over a
    /// small quad to make the glow around the Sun and the round dots of the background stars.
    /// Brightness at distance r from the centre (r = 0 centre, r = 1 edge) is (1 - r) ^ falloff, so a larger falloff
    /// gives a tighter, more concentrated glow. RGBA bytes with premultiplied alpha; it is drawn with additive blending.
    /// </summary>
    public static class GlowTextureGenerator
    {
        public static byte[] Generate(int size, double falloff)
        {
            if (size < 2) throw new ArgumentOutOfRangeException(nameof(size), "The image needs at least 2 pixels per side.");
            if (!(falloff > 0.0)) throw new ArgumentOutOfRangeException(nameof(falloff), "The falloff must be positive.");

            var pixels = new byte[size * size * 4];
            double half = size / 2.0;
            int i = 0;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    double dx = (x + 0.5 - half) / half;
                    double dy = (y + 0.5 - half) / half;
                    double r = Math.Sqrt(dx * dx + dy * dy);
                    double v = r >= 1.0 ? 0.0 : Math.Pow(1.0 - r, falloff);
                    byte b = (byte)(v * 255.0 + 0.5);

                    pixels[i++] = b;
                    pixels[i++] = b;
                    pixels[i++] = b;
                    pixels[i++] = b;
                }
            }

            return pixels;
        }
    }
}
