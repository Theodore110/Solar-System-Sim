namespace SolarSystemSimulator.CelestialBodies
{
    /// <summary>A star: the luminous centre of the system.</summary>
    public sealed class Star : CelestialBody
    {
        public Star(
            string name, double mass, double radius, BodyColor color,
            double luminosity = 0.0, double surfaceTemperature = 0.0)
            : base(name, BodyType.Star, mass, radius, color, null)
        {
            Luminosity = luminosity;
            SurfaceTemperature = surfaceTemperature;
        }

        /// <summary>Radiated power in watts (the Sun: about 3.828e26 W).</summary>
        public double Luminosity { get; }

        /// <summary>Effective surface temperature in kelvin (the Sun: about 5772 K).</summary>
        public double SurfaceTemperature { get; }
    }
}
