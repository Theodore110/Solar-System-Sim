using System;

namespace SolarSystemSimulator.Visualization
{
    /// <summary>
    /// Builds the chain of progressively smaller copies ("mipmaps") of an RGBA image. Without them a planet seen
    /// from far away is a few pixels wide but samples a 512-pixel texture, which makes it flicker as it rotates;
    /// with them the GPU picks a copy of matching size. Each level is made by averaging 2 x 2 blocks of the level above.
    /// </summary>
    public static class TextureMips
    {
        /// <summary>Number of levels, counting the full-size image: 1 + floor(log2(max(width, height))).</summary>
        public static int LevelCount(int width, int height)
        {
            if (width < 1) throw new ArgumentOutOfRangeException(nameof(width), "The width must be at least 1.");
            if (height < 1) throw new ArgumentOutOfRangeException(nameof(height), "The height must be at least 1.");

            int largest = Math.Max(width, height);
            int levels = 1;
            while (largest > 1)
            {
                largest >>= 1;
                levels++;
            }

            return levels;
        }

        /// <summary>Width and height of a level (level 0 is the original image).</summary>
        public static void LevelSize(int level, int width, int height, out int levelWidth, out int levelHeight)
        {
            if (level < 0) throw new ArgumentOutOfRangeException(nameof(level), "The level cannot be negative.");

            levelWidth = Math.Max(1, width >> level);
            levelHeight = Math.Max(1, height >> level);
        }

        /// <summary>
        /// Returns every level, largest first; element 0 is the original <paramref name="rgba"/> array itself.
        /// </summary>
        public static byte[][] Build(byte[] rgba, int width, int height)
        {
            if (rgba == null) throw new ArgumentNullException(nameof(rgba));
            if (width < 1 || height < 1) throw new ArgumentOutOfRangeException(nameof(width), "The image needs a positive size.");
            if (rgba.Length != width * height * 4) throw new ArgumentException("The array does not hold width * height RGBA pixels.", nameof(rgba));

            int levels = LevelCount(width, height);
            var chain = new byte[levels][];
            chain[0] = rgba;

            int w = width, h = height;
            for (int level = 1; level < levels; level++)
            {
                int nw = Math.Max(1, w >> 1);
                int nh = Math.Max(1, h >> 1);
                var next = new byte[nw * nh * 4];
                byte[] source = chain[level - 1];

                for (int y = 0; y < nh; y++)
                {
                    int y0 = Math.Min(h - 1, 2 * y);
                    int y1 = Math.Min(h - 1, 2 * y + 1);
                    for (int x = 0; x < nw; x++)
                    {
                        int x0 = Math.Min(w - 1, 2 * x);
                        int x1 = Math.Min(w - 1, 2 * x + 1);
                        int a = (y0 * w + x0) * 4, b = (y0 * w + x1) * 4, c = (y1 * w + x0) * 4, d = (y1 * w + x1) * 4;
                        int o = (y * nw + x) * 4;
                        for (int k = 0; k < 4; k++)
                        {
                            next[o + k] = (byte)((source[a + k] + source[b + k] + source[c + k] + source[d + k] + 2) / 4);
                        }
                    }
                }

                chain[level] = next;
                w = nw;
                h = nh;
            }

            return chain;
        }
    }
}
