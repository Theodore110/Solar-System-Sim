using System;
using System.Collections.Generic;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Data;

namespace SolarSystemSimulator.Visualization
{
    /// <summary>The look of a body's surface. Each style is painted by <see cref="SurfaceTextureGenerator"/>.</summary>
    public enum SurfaceStyle
    {
        Sun,
        Rocky,
        MoonLike,
        Venus,
        Earth,
        Mars,
        GasBanded,
        GasPale,
        IceGiantPale,
        IceGiantDeep,
        Icy,
        Dark,
        TwoTone,
        Volcanic,
        Hazy
    }

    /// <summary>Which surface style each named body uses (unknown bodies are drawn as plain rock).</summary>
    public static class SurfaceStyles
    {
        private static readonly Dictionary<string, SurfaceStyle> Styles =
            new Dictionary<string, SurfaceStyle>(StringComparer.OrdinalIgnoreCase)
            {
                { "Sun", SurfaceStyle.Sun },
                { "Mercury", SurfaceStyle.Rocky },
                { "Venus", SurfaceStyle.Venus },
                { "Earth", SurfaceStyle.Earth },
                { "Mars", SurfaceStyle.Mars },
                { "Jupiter", SurfaceStyle.GasBanded },
                { "Saturn", SurfaceStyle.GasPale },
                { "Uranus", SurfaceStyle.IceGiantPale },
                { "Neptune", SurfaceStyle.IceGiantDeep },
                { "Moon", SurfaceStyle.MoonLike },
                { "Phobos", SurfaceStyle.Dark },
                { "Deimos", SurfaceStyle.Dark },
                { "Io", SurfaceStyle.Volcanic },
                { "Europa", SurfaceStyle.Icy },
                { "Ganymede", SurfaceStyle.Icy },
                { "Callisto", SurfaceStyle.Dark },
                { "Enceladus", SurfaceStyle.Icy },
                { "Dione", SurfaceStyle.Dark },
                { "Rhea", SurfaceStyle.Dark },
                { "Titan", SurfaceStyle.Hazy },
                { "Iapetus", SurfaceStyle.TwoTone },
                { "Miranda", SurfaceStyle.Icy },
                { "Ariel", SurfaceStyle.Icy },
                { "Umbriel", SurfaceStyle.Dark },
                { "Titania", SurfaceStyle.Icy },
                { "Oberon", SurfaceStyle.Dark },
                { "Triton", SurfaceStyle.Icy },
            };

        public static SurfaceStyle For(string bodyName)
        {
            if (bodyName == null) throw new ArgumentNullException(nameof(bodyName));
            return Styles.TryGetValue(bodyName, out SurfaceStyle style) ? style : SurfaceStyle.Rocky;
        }
    }

    /// <summary>
    /// Paints equirectangular surface maps (longitude across, latitude down, north pole in the top row) with
    /// layered noise. They are ARTISTIC approximations - banded gas giants, cratered grey moons, an Earth with
    /// oceans, land, ice caps and clouds - not photographs, and the continents are not the real ones. The colours
    /// come from the body's colour in <see cref="SolarSystemData"/>.
    ///
    /// The pixel at column x, row y corresponds to the direction (sin(phi) cos(theta), cos(phi), sin(phi) sin(theta))
    /// with theta = 2 pi (1 - x / width) and phi = pi y / height, exactly the vertex layout of the renderer's sphere
    /// mesh, whose U coordinate is 1 - theta / (2 pi). Longitude therefore increases to the RIGHT as seen from outside
    /// (east to the right), so a real world map would not appear mirrored if it replaced these textures.
    /// Output is tightly packed RGBA bytes with full opacity.
    /// </summary>
    public static class SurfaceTextureGenerator
    {
        private struct Rgb
        {
            public double R, G, B;

            public Rgb(double r, double g, double b)
            {
                R = r;
                G = g;
                B = b;
            }

            public static Rgb From(BodyColor color)
            {
                return new Rgb(color.R / 255.0, color.G / 255.0, color.B / 255.0);
            }

            public static Rgb Bytes(double r, double g, double b)
            {
                return new Rgb(r / 255.0, g / 255.0, b / 255.0);
            }

            public static Rgb operator *(Rgb c, double s)
            {
                return new Rgb(c.R * s, c.G * s, c.B * s);
            }

            public static Rgb Mix(Rgb a, Rgb b, double t)
            {
                t = Clamp01(t);
                return new Rgb(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);
            }
        }

        public static byte[] Generate(SurfaceStyle style, BodyColor baseColor, int width, int height, int seed)
        {
            if (width < 2) throw new ArgumentOutOfRangeException(nameof(width), "The texture needs at least 2 columns.");
            if (height < 2) throw new ArgumentOutOfRangeException(nameof(height), "The texture needs at least 2 rows.");

            var pixels = new byte[width * height * 4];
            Rgb baseRgb = Rgb.From(baseColor);
            int index = 0;

            for (int y = 0; y < height; y++)
            {
                double phi = Math.PI * (y + 0.5) / height;
                double sinPhi = Math.Sin(phi);
                double cosPhi = Math.Cos(phi);

                for (int x = 0; x < width; x++)
                {
                    double theta = 2.0 * Math.PI * (1.0 - (x + 0.5) / width);
                    double px = sinPhi * Math.Cos(theta);
                    double py = cosPhi;
                    double pz = sinPhi * Math.Sin(theta);

                    Rgb c = Shade(style, baseRgb, px, py, pz, theta, seed);

                    pixels[index++] = ToByte(c.R);
                    pixels[index++] = ToByte(c.G);
                    pixels[index++] = ToByte(c.B);
                    pixels[index++] = 255;
                }
            }

            return pixels;
        }

        private static Rgb Shade(SurfaceStyle style, Rgb baseRgb, double x, double y, double z, double theta, int seed)
        {
            switch (style)
            {
                case SurfaceStyle.Sun: return ShadeSun(x, y, z, seed);
                case SurfaceStyle.MoonLike: return ShadeMoonLike(baseRgb, x, y, z, seed);
                case SurfaceStyle.Venus: return ShadeVenus(baseRgb, x, y, z, seed);
                case SurfaceStyle.Earth: return ShadeEarth(x, y, z, seed);
                case SurfaceStyle.Mars: return ShadeMars(baseRgb, x, y, z, seed);
                case SurfaceStyle.GasBanded: return ShadeGas(baseRgb, x, y, z, theta, seed, 0.40, 16.0, true);
                case SurfaceStyle.GasPale: return ShadeGas(baseRgb, x, y, z, theta, seed, 0.17, 13.0, false);
                case SurfaceStyle.IceGiantPale: return ShadeGas(baseRgb, x, y, z, theta, seed, 0.07, 9.0, false);
                case SurfaceStyle.IceGiantDeep: return ShadeNeptune(baseRgb, x, y, z, theta, seed);
                case SurfaceStyle.Icy: return ShadeIcy(baseRgb, x, y, z, seed);
                case SurfaceStyle.Dark: return ShadeCratered(baseRgb, x, y, z, seed);
                case SurfaceStyle.TwoTone: return ShadeTwoTone(baseRgb, x, y, z, theta, seed);
                case SurfaceStyle.Volcanic: return ShadeVolcanic(baseRgb, x, y, z, seed);
                case SurfaceStyle.Hazy: return ShadeHazy(baseRgb, x, y, z, seed);
                default: return ShadeRocky(baseRgb, x, y, z, seed);
            }
        }

        // ---- individual styles ------------------------------------------------------------------------------------

        private static Rgb ShadeSun(double x, double y, double z, int seed)
        {
            // Granulation: bright cells separated by darker lanes, plus a few cooler dark sunspots.
            double cells = Noise.Fbm(x * 14.0 + 3.1, y * 14.0, z * 14.0, 4, seed);
            double large = Noise.Fbm(x * 3.0, y * 3.0 + 9.7, z * 3.0, 3, seed + 7);
            Rgb hot = Rgb.Bytes(255, 238, 165);
            Rgb cool = Rgb.Bytes(236, 118, 24);
            Rgb c = Rgb.Mix(cool, hot, SmoothStep(0.15, 0.55, cells * 0.8 + large * 0.35));

            double spot = SmoothStep(0.74, 0.82, Noise.Fbm(x * 2.2 + 40.0, y * 2.2, z * 2.2, 3, seed + 31)) * SmoothStep(0.15, 0.55, 1.0 - Math.Abs(y) * 1.6);
            return Rgb.Mix(c, Rgb.Bytes(110, 40, 10), spot * 0.8);
        }

        private static Rgb ShadeRocky(Rgb baseRgb, double x, double y, double z, int seed)
        {
            double broad = Noise.Fbm(x * 2.0, y * 2.0, z * 2.0, 5, seed);
            double fine = Noise.Fbm(x * 9.0, y * 9.0, z * 9.0, 4, seed + 11);
            double crater = SmoothStep(0.76, 0.88, Noise.Fbm(x * 12.0, y * 12.0, z * 12.0, 2, seed + 23));
            double shade = 0.62 + 0.55 * broad + 0.25 * (fine - 0.5) + 0.22 * crater;
            return baseRgb * shade;
        }

        private static Rgb ShadeMoonLike(Rgb baseRgb, double x, double y, double z, int seed)
        {
            // Dark "seas" on a bright cratered highland.
            double sea = SmoothStep(0.50, 0.62, Noise.Fbm(x * 1.7, y * 1.7, z * 1.7, 4, seed));
            double fine = Noise.Fbm(x * 10.0, y * 10.0, z * 10.0, 4, seed + 5);
            double crater = SmoothStep(0.74, 0.86, Noise.Fbm(x * 15.0, y * 15.0, z * 15.0, 2, seed + 17));
            double shade = (1.10 - 0.55 * sea) * (0.85 + 0.30 * fine) + 0.22 * crater;
            return baseRgb * shade;
        }

        private static Rgb ShadeVenus(Rgb baseRgb, double x, double y, double z, int seed)
        {
            // Cloud swirls stretched along the lines of latitude.
            double n = Noise.Fbm(x * 1.6, y * 5.5, z * 1.6, 5, seed);
            double streak = Noise.Fbm(x * 3.0 + 5.0, y * 11.0, z * 3.0, 3, seed + 3);
            Rgb light = Rgb.Mix(baseRgb, Rgb.Bytes(255, 244, 205), 0.55);
            Rgb dark = baseRgb * 0.82;
            return Rgb.Mix(dark, light, SmoothStep(0.25, 0.75, n * 0.75 + streak * 0.35));
        }

        private static Rgb ShadeEarth(double x, double y, double z, int seed)
        {
            double height = Noise.Fbm(x * 1.8 + 2.0, y * 1.8, z * 1.8, 6, seed);
            const double SeaLevel = 0.55;
            Rgb colour;

            if (height < SeaLevel)
            {
                double depth = (SeaLevel - height) / SeaLevel;
                colour = Rgb.Mix(Rgb.Bytes(44, 120, 178), Rgb.Bytes(8, 32, 92), depth * 2.4);
            }
            else
            {
                double altitude = (height - SeaLevel) / (1.0 - SeaLevel);
                double dryness = 1.0 - Noise.Fbm(x * 3.1 + 8.0, y * 3.1, z * 3.1, 4, seed + 13);
                double polar = Math.Abs(y);
                colour = Rgb.Mix(Rgb.Bytes(48, 122, 54), Rgb.Bytes(168, 146, 92), SmoothStep(0.45, 0.8, dryness + 0.25 * (0.3 - polar)));
                colour = Rgb.Mix(colour, Rgb.Bytes(112, 102, 92), SmoothStep(0.45, 0.9, altitude));
            }

            double ice = SmoothStep(0.92, 0.96, Math.Abs(y) + 0.04 * (Noise.Fbm(x * 6.0, y * 6.0, z * 6.0, 3, seed + 29) - 0.5));
            colour = Rgb.Mix(colour, Rgb.Bytes(240, 245, 250), ice);

            double cloud = SmoothStep(0.60, 0.78, Noise.Fbm(x * 3.6 + 20.0, y * 3.6, z * 3.6, 5, seed + 43));
            return Rgb.Mix(colour, Rgb.Bytes(246, 249, 252), cloud * 0.8);
        }

        private static Rgb ShadeMars(Rgb baseRgb, double x, double y, double z, int seed)
        {
            double broad = Noise.Fbm(x * 2.3, y * 2.3, z * 2.3, 5, seed);
            double fine = Noise.Fbm(x * 8.0, y * 8.0, z * 8.0, 4, seed + 9);
            Rgb rust = baseRgb * (0.78 + 0.45 * fine);
            Rgb c = Rgb.Mix(rust, Rgb.Bytes(88, 52, 42), SmoothStep(0.55, 0.70, broad) * 0.8);
            double cap = SmoothStep(0.92, 0.96, Math.Abs(y) + 0.02 * (fine - 0.5));
            return Rgb.Mix(c, Rgb.Bytes(245, 240, 235), cap);
        }

        /// <summary>Latitude bands (Jupiter, Saturn, and with low contrast Uranus) warped by turbulence.</summary>
        private static Rgb ShadeGas(Rgb baseRgb, double x, double y, double z, double theta, int seed, double contrast, double bandFrequency, bool stormSpot)
        {
            double warp = (Noise.Fbm(x * 2.0, y * 6.0, z * 2.0, 4, seed) - 0.5) * 0.35;
            double band = 0.5 + 0.5 * Math.Sin((y + warp) * bandFrequency);
            double fine = Noise.Fbm(x * 8.0, y * 26.0, z * 8.0, 3, seed + 19);

            Rgb light = Rgb.Mix(baseRgb, Rgb.Bytes(255, 250, 238), 0.35);
            Rgb dark = baseRgb * (1.0 - 0.45 * contrast / 0.40);
            Rgb c = Rgb.Mix(dark, light, Clamp01(0.5 + (band - 0.5) * (contrast / 0.40) * 1.2));
            c = c * (0.92 + 0.16 * fine);

            if (stormSpot)
            {
                // An oval storm in the southern hemisphere, in the manner of Jupiter's Great Red Spot.
                double latitude = Math.Asin(Math.Max(-1.0, Math.Min(1.0, y)));
                double dLon = WrapAngle(theta - 1.2) * Math.Cos(latitude);
                double dLat = latitude + 0.38;
                double d = (dLon * dLon) / (0.26 * 0.26) + (dLat * dLat) / (0.12 * 0.12);
                double spot = 1.0 - SmoothStep(0.6, 1.0, d);
                c = Rgb.Mix(c, Rgb.Bytes(176, 84, 52), spot * 0.85);
            }

            return c;
        }

        private static Rgb ShadeNeptune(Rgb baseRgb, double x, double y, double z, double theta, int seed)
        {
            Rgb c = ShadeGas(baseRgb, x, y, z, theta, seed, 0.20, 11.0, false);

            double streak = SmoothStep(0.70, 0.80, Noise.Fbm(x * 6.0, y * 20.0, z * 6.0, 3, seed + 61));
            c = Rgb.Mix(c, Rgb.Bytes(210, 225, 255), streak * 0.4);

            double latitude = Math.Asin(Math.Max(-1.0, Math.Min(1.0, y)));
            double dLon = WrapAngle(theta - 3.6) * Math.Cos(latitude);
            double dLat = latitude + 0.35;
            double d = (dLon * dLon) / (0.30 * 0.30) + (dLat * dLat) / (0.13 * 0.13);
            return Rgb.Mix(c, baseRgb * 0.45, (1.0 - SmoothStep(0.6, 1.0, d)) * 0.7);
        }

        private static Rgb ShadeIcy(Rgb baseRgb, double x, double y, double z, int seed)
        {
            // Bright ice criss-crossed by long, thin fractures (Europa, Enceladus, Ariel, ...).
            double mottle = Noise.Fbm(x * 4.0, y * 4.0, z * 4.0, 5, seed);
            Rgb c = baseRgb * (0.86 + 0.26 * mottle);

            double line = 1.0 - Math.Abs(2.0 * Noise.Fbm(x * 5.5, y * 5.5, z * 5.5, 3, seed + 37) - 1.0);
            double crack = SmoothStep(0.965, 0.995, line);
            Rgb crackColour = Rgb.Mix(baseRgb * 0.6, Rgb.Bytes(150, 100, 70), 0.4);
            return Rgb.Mix(c, crackColour, crack * 0.55);
        }

        private static Rgb ShadeCratered(Rgb baseRgb, double x, double y, double z, int seed)
        {
            double mottle = Noise.Fbm(x * 5.0, y * 5.0, z * 5.0, 5, seed);
            double crater = SmoothStep(0.80, 0.90, Noise.Fbm(x * 16.0, y * 16.0, z * 16.0, 2, seed + 71));
            Rgb c = baseRgb * (0.72 + 0.40 * mottle);
            return Rgb.Mix(c, Rgb.Mix(baseRgb, Rgb.Bytes(255, 255, 255), 0.5), crater * 0.6);
        }

        private static Rgb ShadeTwoTone(Rgb baseRgb, double x, double y, double z, double theta, int seed)
        {
            // Iapetus: one hemisphere almost black, the other bright.
            Rgb c = ShadeCratered(baseRgb, x, y, z, seed);
            double leading = SmoothStep(-0.25, 0.25, Math.Cos(theta - 1.6));
            return c * (1.15 - 0.80 * leading);
        }

        private static Rgb ShadeVolcanic(Rgb baseRgb, double x, double y, double z, int seed)
        {
            Rgb c = baseRgb * (0.85 + 0.25 * Noise.Fbm(x * 6.0, y * 6.0, z * 6.0, 4, seed));
            c = Rgb.Mix(c, Rgb.Bytes(214, 112, 38), SmoothStep(0.55, 0.70, Noise.Fbm(x * 4.0 + 6.0, y * 4.0, z * 4.0, 4, seed + 5)) * 0.8);
            c = Rgb.Mix(c, Rgb.Bytes(245, 240, 200), SmoothStep(0.70, 0.80, Noise.Fbm(x * 2.5 + 15.0, y * 2.5, z * 2.5, 3, seed + 9)) * 0.45);
            return Rgb.Mix(c, Rgb.Bytes(34, 26, 22), SmoothStep(0.82, 0.90, Noise.Fbm(x * 11.0, y * 11.0, z * 11.0, 3, seed + 15)));
        }

        private static Rgb ShadeHazy(Rgb baseRgb, double x, double y, double z, int seed)
        {
            // Titan: a thick orange haze with very little contrast, slightly darker toward the poles.
            double haze = Noise.Fbm(x * 2.0, y * 2.0, z * 2.0, 3, seed);
            double polar = 1.0 - 0.15 * Math.Pow(Math.Abs(y), 3.0);
            return baseRgb * ((0.90 + 0.15 * haze) * polar);
        }

        // ---- helpers ----------------------------------------------------------------------------------------------

        private static double Clamp01(double v)
        {
            return v < 0.0 ? 0.0 : (v > 1.0 ? 1.0 : v);
        }

        private static double SmoothStep(double edge0, double edge1, double v)
        {
            double t = Clamp01((v - edge0) / (edge1 - edge0));
            return t * t * (3.0 - 2.0 * t);
        }

        private static double WrapAngle(double angle)
        {
            angle %= 2.0 * Math.PI;
            if (angle > Math.PI) angle -= 2.0 * Math.PI;
            if (angle < -Math.PI) angle += 2.0 * Math.PI;
            return angle;
        }

        private static byte ToByte(double value)
        {
            return (byte)(Clamp01(value) * 255.0 + 0.5);
        }
    }
}
