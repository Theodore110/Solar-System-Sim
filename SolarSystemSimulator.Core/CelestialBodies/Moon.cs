using System;

namespace SolarSystemSimulator.CelestialBodies
{
    /// <summary>
    /// A natural satellite. It is an ordinary gravitating body: nothing in the physics engine
    /// treats moons specially, so adding a moon never requires changing the engine.
    /// </summary>
    public sealed class Moon : CelestialBody
    {
        public Moon(string name, Planet parent, double mass, double radius, BodyColor color)
            : base(name, BodyType.Moon, mass, radius, color,
                   parent ?? throw new ArgumentNullException(nameof(parent)))
        {
            parent.AddMoon(this);
        }

        public Planet ParentPlanet => (Planet)Parent;
    }
}
