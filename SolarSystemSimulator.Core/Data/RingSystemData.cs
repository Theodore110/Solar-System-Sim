using System;
using System.Collections.Generic;

namespace SolarSystemSimulator.Data
{
    /// <summary>One region of a ring system: where it lies and how opaque it is.</summary>
    public sealed class RingBand
    {
        public RingBand(string name, double innerRadiusKm, double outerRadiusKm, double opacity)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("A band needs a name.", nameof(name));
            if (!(innerRadiusKm > 0.0) || !(outerRadiusKm > innerRadiusKm))
                throw new ArgumentException("A band needs 0 < inner radius < outer radius.");
            if (!(opacity >= 0.0 && opacity <= 1.0)) throw new ArgumentOutOfRangeException(nameof(opacity), "Opacity must be between 0 and 1.");

            Name = name;
            InnerRadiusKm = innerRadiusKm;
            OuterRadiusKm = outerRadiusKm;
            Opacity = opacity;
        }

        public string Name { get; }

        /// <summary>Distance of the band's inner edge from the planet's centre, in km.</summary>
        public double InnerRadiusKm { get; }

        /// <summary>Distance of the band's outer edge from the planet's centre, in km.</summary>
        public double OuterRadiusKm { get; }

        /// <summary>How much light the band blocks when seen face-on, 0 (clear) to 1 (opaque). Display value.</summary>
        public double Opacity { get; }
    }

    /// <summary>The bands of a ring system, ordered from the planet outwards.</summary>
    public sealed class RingSystem
    {
        private readonly RingBand[] _bands;

        public RingSystem(string planetName, IEnumerable<RingBand> bands)
        {
            if (string.IsNullOrWhiteSpace(planetName)) throw new ArgumentException("A ring system needs a planet name.", nameof(planetName));
            if (bands == null) throw new ArgumentNullException(nameof(bands));

            _bands = new List<RingBand>(bands).ToArray();
            if (_bands.Length == 0) throw new ArgumentException("A ring system needs at least one band.", nameof(bands));
            for (int i = 1; i < _bands.Length; i++)
            {
                if (_bands[i].InnerRadiusKm < _bands[i - 1].OuterRadiusKm - 1e-9)
                    throw new ArgumentException("Bands must be ordered outwards and must not overlap (" + _bands[i].Name + ").", nameof(bands));
            }

            PlanetName = planetName;
        }

        public string PlanetName { get; }

        public IReadOnlyList<RingBand> Bands => _bands;

        public double InnerRadiusKm => _bands[0].InnerRadiusKm;

        public double OuterRadiusKm => _bands[_bands.Length - 1].OuterRadiusKm;

        /// <summary>The band that contains the given radius, or null for empty space between bands.</summary>
        public RingBand BandAt(double radiusKm)
        {
            for (int i = 0; i < _bands.Length; i++)
            {
                if (radiusKm >= _bands[i].InnerRadiusKm && radiusKm < _bands[i].OuterRadiusKm) return _bands[i];
            }

            return null;
        }

        /// <summary>Display opacity at a radius (0 outside the system and in uncovered gaps).</summary>
        public double OpacityAt(double radiusKm)
        {
            RingBand band = BandAt(radiusKm);
            return band == null ? 0.0 : band.Opacity;
        }
    }

    /// <summary>
    /// Published ring boundaries (NASA/JPL ring tables, distances from the planet's centre). Opacities are DISPLAY
    /// values chosen to follow the real optical depths (C ring 0.05-0.12, B ring 0.4 to more than 5, A ring 0.4-0.9,
    /// Cassini Division a faint haze); the rings are drawn as a flat translucent sheet, not as particles.
    /// </summary>
    public static class RingSystemData
    {
        public static RingSystem Saturn { get; } = new RingSystem("Saturn", new[]
        {
            new RingBand("C Ring", 74658.0, 92000.0, 0.28),
            new RingBand("B Ring", 92000.0, 117580.0, 0.92),
            new RingBand("Cassini Division", 117580.0, 122170.0, 0.10),
            new RingBand("A Ring (inner)", 122170.0, 133427.0, 0.68),
            new RingBand("Encke Gap", 133427.0, 133752.0, 0.05),
            new RingBand("A Ring (outer)", 133752.0, 136775.0, 0.62),
        });

        /// <summary>The ring system of a planet, or null if it is drawn without rings.</summary>
        public static RingSystem For(string planetName)
        {
            if (planetName == null) throw new ArgumentNullException(nameof(planetName));
            return string.Equals(planetName, "Saturn", StringComparison.OrdinalIgnoreCase) ? Saturn : null;
        }
    }
}
