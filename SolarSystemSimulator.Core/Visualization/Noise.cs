using System;

namespace SolarSystemSimulator.Visualization
{
    /// <summary>
    /// Smooth, repeatable 3D "value noise" used to paint planet surfaces. Because the noise is a function of a point
    /// in 3D space (not of 2D texture coordinates), sampling it at points on a sphere gives a texture with no seam at
    /// the date line and no pinching at the poles.
    /// </summary>
    public static class Noise
    {
        /// <summary>Pseudo-random value in [0, 1) for an integer lattice point. Same inputs always give the same output.</summary>
        public static double Lattice(int x, int y, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)z * 2147483629u + (uint)seed * 1274126177u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                h *= 2246822519u;
                h ^= h >> 13;
                return h / 4294967296.0;
            }
        }

        /// <summary>Smoothly interpolated noise in [0, 1) at a point in space.</summary>
        public static double Value(double x, double y, double z, int seed)
        {
            double fx = Math.Floor(x);
            double fy = Math.Floor(y);
            double fz = Math.Floor(z);
            int ix = (int)fx, iy = (int)fy, iz = (int)fz;

            double tx = Fade(x - fx);
            double ty = Fade(y - fy);
            double tz = Fade(z - fz);

            double c000 = Lattice(ix, iy, iz, seed);
            double c100 = Lattice(ix + 1, iy, iz, seed);
            double c010 = Lattice(ix, iy + 1, iz, seed);
            double c110 = Lattice(ix + 1, iy + 1, iz, seed);
            double c001 = Lattice(ix, iy, iz + 1, seed);
            double c101 = Lattice(ix + 1, iy, iz + 1, seed);
            double c011 = Lattice(ix, iy + 1, iz + 1, seed);
            double c111 = Lattice(ix + 1, iy + 1, iz + 1, seed);

            double x00 = c000 + (c100 - c000) * tx;
            double x10 = c010 + (c110 - c010) * tx;
            double x01 = c001 + (c101 - c001) * tx;
            double x11 = c011 + (c111 - c011) * tx;

            double y0 = x00 + (x10 - x00) * ty;
            double y1 = x01 + (x11 - x01) * ty;

            return y0 + (y1 - y0) * tz;
        }

        /// <summary>
        /// Fractal noise: several layers of <see cref="Value"/>, each twice as fine and half as strong as the last.
        /// The result is normalised to [0, 1) with a mean near 0.5.
        /// </summary>
        public static double Fbm(double x, double y, double z, int octaves, int seed)
        {
            if (octaves < 1) throw new ArgumentOutOfRangeException(nameof(octaves), "At least one octave is required.");

            double sum = 0.0;
            double amplitude = 1.0;
            double total = 0.0;
            double frequency = 1.0;
            for (int i = 0; i < octaves; i++)
            {
                sum += amplitude * Value(x * frequency, y * frequency, z * frequency, seed + i * 101);
                total += amplitude;
                amplitude *= 0.5;
                frequency *= 2.0;
            }

            return sum / total;
        }

        private static double Fade(double t)
        {
            return t * t * (3.0 - 2.0 * t);
        }
    }
}
