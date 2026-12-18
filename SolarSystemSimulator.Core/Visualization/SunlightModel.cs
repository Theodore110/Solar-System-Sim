using System;
using SolarSystemSimulator.Physics;

namespace SolarSystemSimulator.Visualization
{
    /// <summary>
    /// How brightly the Sun lights a body. There are two separate numbers, deliberately kept apart:
    ///
    ///  * <see cref="TrueIrradiance"/> is the physical solar flux, L / (4 pi d^2), in watts per square metre. At 1 AU
    ///    it is about 1361 W/m^2 (the "solar constant"). It falls with the square of the distance, so Neptune
    ///    receives only 1/900 of the Earth's sunlight. This is the number scientific displays should quote.
    ///
    ///  * <see cref="VisualIntensity"/> is the brightness multiplier used by the renderer. A true inverse-square
    ///    falloff would leave everything beyond Mars almost black on a monitor (a screen cannot reproduce a 900:1
    ///    range and the eye adapts), so the visual value falls only with d^-0.5 and is clamped between a floor and
    ///    a ceiling. It equals 1.0 at 1 AU.
    /// </summary>
    public sealed class SunlightModel
    {
        public SunlightModel(double luminosityWatts, double visualExponent = 0.5, double minimumIntensity = 0.35, double maximumIntensity = 1.6)
        {
            if (!(luminosityWatts > 0.0)) throw new ArgumentOutOfRangeException(nameof(luminosityWatts), "The luminosity must be positive.");
            if (!(visualExponent >= 0.0)) throw new ArgumentOutOfRangeException(nameof(visualExponent), "The exponent cannot be negative.");
            if (!(minimumIntensity > 0.0)) throw new ArgumentOutOfRangeException(nameof(minimumIntensity), "The minimum intensity must be positive.");
            if (!(maximumIntensity >= minimumIntensity)) throw new ArgumentOutOfRangeException(nameof(maximumIntensity), "The maximum cannot be below the minimum.");

            LuminosityWatts = luminosityWatts;
            VisualExponent = visualExponent;
            MinimumIntensity = minimumIntensity;
            MaximumIntensity = maximumIntensity;
        }

        public double LuminosityWatts { get; }

        /// <summary>Exponent of the visual falloff: 2 would be physically exact, 0.5 is the default compromise.</summary>
        public double VisualExponent { get; }

        public double MinimumIntensity { get; }

        public double MaximumIntensity { get; }

        /// <summary>Physical solar flux at the given distance from the Sun's centre, in W/m^2.</summary>
        public double TrueIrradiance(double distanceMetres)
        {
            if (!(distanceMetres > 0.0)) throw new ArgumentOutOfRangeException(nameof(distanceMetres), "The distance must be positive.");
            return LuminosityWatts / (4.0 * Math.PI * distanceMetres * distanceMetres);
        }

        /// <summary>Brightness multiplier for rendering (1.0 at 1 AU), limited to [minimum, maximum].</summary>
        public double VisualIntensity(double distanceMetres)
        {
            if (!(distanceMetres > 0.0)) throw new ArgumentOutOfRangeException(nameof(distanceMetres), "The distance must be positive.");

            double intensity = Math.Pow(PhysicsConstants.AstronomicalUnit / distanceMetres, VisualExponent);
            return Math.Max(MinimumIntensity, Math.Min(MaximumIntensity, intensity));
        }
    }
}
