using System;
using System.Collections.Generic;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;

namespace SolarSystemSimulator.Visualization
{
    /// <summary>One star of the backdrop: a direction on the sky, how bright it looks and how big its dot is.</summary>
    public readonly struct BackgroundStar
    {
        public BackgroundStar(Vector3d direction, double brightness, double angularRadius, BodyColor tint)
        {
            Direction = direction;
            Brightness = brightness;
            AngularRadius = angularRadius;
            Tint = tint;
        }

        /// <summary>Unit vector from the viewer to the star, in the simulation's ecliptic frame (Y = ecliptic north).</summary>
        public Vector3d Direction { get; }

        /// <summary>Apparent brightness from 0 (barely visible) to 1 (brightest).</summary>
        public double Brightness { get; }

        /// <summary>Radius of the star's dot as an angle in radians (so it looks the same whatever the screen size).</summary>
        public double AngularRadius { get; }

        public BodyColor Tint { get; }
    }

    /// <summary>
    /// Makes the starry backdrop. The stars are PROCEDURAL (random but repeatable from a seed), not a real star
    /// catalogue. Only one real fact is used: roughly half of them are concentrated in a band along the plane of the
    /// Milky Way, whose pole lies at ecliptic longitude 180 degrees, latitude +29.8 degrees (the plane is tilted
    /// 60.2 degrees from the ecliptic). The stars are infinitely far away, so only their directions matter and the
    /// backdrop never changes as the camera moves.
    /// </summary>
    public static class StarfieldGenerator
    {
        /// <summary>Unit vector of the galactic north pole in the simulation frame.</summary>
        public static Vector3d GalacticPole
        {
            get
            {
                // Ecliptic (x, y, z) = (cos b cos l, cos b sin l, sin b) with l = 180 deg, b = 29.8 deg.
                // The simulation maps ecliptic (x, y, z) to (X = x, Y = z, Z = -y).
                double b = 29.8 * Math.PI / 180.0;
                return new Vector3d(-Math.Cos(b), Math.Sin(b), 0.0);
            }
        }

        public static BackgroundStar[] Generate(int count, int seed, double milkyWayFraction = 0.5)
        {
            if (count < 0) throw new ArgumentOutOfRangeException(nameof(count), "The star count cannot be negative.");
            if (!(milkyWayFraction >= 0.0 && milkyWayFraction <= 1.0)) throw new ArgumentOutOfRangeException(nameof(milkyWayFraction), "The fraction must be between 0 and 1.");

            var random = new Random(seed);
            var stars = new BackgroundStar[count];

            Vector3d pole = GalacticPole;
            Vector3d helper = Math.Abs(pole.Y) < 0.9 ? Vector3d.UnitY : Vector3d.UnitX;
            Vector3d e1 = Vector3d.Cross(pole, helper).Normalized();
            Vector3d e2 = Vector3d.Cross(pole, e1);

            for (int i = 0; i < count; i++)
            {
                Vector3d direction;
                if (random.NextDouble() < milkyWayFraction)
                {
                    // Along the galactic plane, with a bell-shaped spread of about 9 degrees above and below it.
                    double around = 2.0 * Math.PI * random.NextDouble();
                    double latitude = NextGaussian(random) * 9.0 * Math.PI / 180.0;
                    double cosLat = Math.Cos(latitude);
                    direction = (e1 * (cosLat * Math.Cos(around)) + e2 * (cosLat * Math.Sin(around)) + pole * Math.Sin(latitude)).Normalized();
                }
                else
                {
                    // Uniform over the whole sky: uniform in height (Y) and in angle around the Y axis.
                    double y = 2.0 * random.NextDouble() - 1.0;
                    double around = 2.0 * Math.PI * random.NextDouble();
                    double ring = Math.Sqrt(Math.Max(0.0, 1.0 - y * y));
                    direction = new Vector3d(ring * Math.Cos(around), y, ring * Math.Sin(around));
                }

                // Many faint stars, few bright ones.
                double brightness = 0.12 + 0.88 * Math.Pow(random.NextDouble(), 5.0);
                double angularRadius = 0.0012 + 0.0018 * brightness; // about 1 to 2.6 pixels on a 720p window
                stars[i] = new BackgroundStar(direction, brightness, angularRadius, PickTint(random));
            }

            return stars;
        }

        private static BodyColor PickTint(Random random)
        {
            double t = random.NextDouble();
            double jitter = random.NextDouble();
            if (t < 0.15) return new BodyColor(ClampByte(165 + 20 * jitter), ClampByte(185 + 20 * jitter), 255);   // hot, blue-white
            if (t < 0.65) return new BodyColor(255, 255, ClampByte(235 + 20 * jitter));                              // white
            if (t < 0.90) return new BodyColor(255, ClampByte(235 + 15 * jitter), ClampByte(190 + 25 * jitter));    // yellow
            return new BodyColor(255, ClampByte(190 + 25 * jitter), ClampByte(150 + 25 * jitter));                   // orange
        }

        private static byte ClampByte(double value)
        {
            return (byte)Math.Max(0.0, Math.Min(255.0, value));
        }

        private static double NextGaussian(Random random)
        {
            double u1 = 1.0 - random.NextDouble(); // (0, 1]
            double u2 = random.NextDouble();
            return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
        }
    }
}
