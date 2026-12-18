using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Data;
using SolarSystemSimulator.Physics;

namespace SolarSystemSimulator.Visualization
{
    /// <summary>
    /// The documented DISPLAY scale. It converts physical positions and sizes (SI metres, double) into render-space
    /// values and is the only place where the picture is allowed to differ from the physics. The simulation itself
    /// never sees any of these numbers.
    ///
    /// Why a scale is needed: at true scale the Sun is 0.0465 render units wide when Earth is 10 units from it, and
    /// the Earth would be a dot 0.0004 units across. Neptune is 77 times farther from the Sun than Mercury and the
    /// Moon is 0.26% of the way from Earth to the Sun, so nothing would be visible. The rules below keep every
    /// quantity that matters to understanding (order, direction, relative size, orbital shape) and compress the rest.
    ///
    /// RULE 1 - Heliocentric positions are LINEAR: render = physical / 1 AU * <see cref="RenderUnitsPerAU"/>.
    ///          Planet orbits therefore keep their true shape, eccentricity, tilt and relative spacing.
    ///          (Default 10 units per AU: Mercury 3.9, Earth 10, Jupiter 52, Neptune 301 units from the Sun.)
    ///
    /// RULE 2 - Body radii use a SQUARE-ROOT scale: radius = <see cref="EarthRenderRadius"/> * sqrt(R / R_Earth), never
    ///          less than <see cref="MinimumRenderRadius"/>. Size order is preserved (Jupiter &gt; Saturn &gt; Uranus &gt;
    ///          Neptune &gt; Earth &gt; Venus &gt; Mars &gt; Mercury &gt; Moon) but the Sun is 10 times, not 109 times, the Earth's
    ///          radius, so the whole system fits on screen. All bodies are enlarged compared with their distances.
    ///
    /// RULE 3 - Moons are placed around their planet with a COMPRESSED DISTANCE: the true direction from planet to
    ///          moon is kept and only its length is remapped,
    ///              d_render = R_planet_render * (gap + spread * sqrt(d / R_planet)),
    ///          where d / R_planet is the true orbit size in planet radii. This keeps moon order, orbit orientation,
    ///          inclination and orbital phase exactly as simulated, and keeps every moon outside its planet (and,
    ///          for Saturn, outside the rings).
    ///
    /// Orientation, rotation and tilt are never scaled. Spin angles come straight from the simulation.
    ///
    /// Everything here is double precision and free of MonoGame so it can be unit-tested; the renderer converts the
    /// results to float vectors at the last moment.
    /// </summary>
    public sealed class VisualizationScale
    {
        /// <summary>Mean radius of the Earth, the reference for the radius rule, in metres.</summary>
        public const double EarthRadiusMetres = 6.371e6;

        public VisualizationScale(
            double renderUnitsPerAU = 10.0,
            double earthRenderRadius = 0.12,
            double radiusExponent = 0.5,
            double minimumRenderRadius = 0.01,
            double moonInnerGap = 1.5,
            double moonSpread = 0.8,
            double moonDistanceExponent = 0.5)
        {
            if (!(renderUnitsPerAU > 0.0)) throw new ArgumentOutOfRangeException(nameof(renderUnitsPerAU), "The scale must be positive.");
            if (!(earthRenderRadius > 0.0)) throw new ArgumentOutOfRangeException(nameof(earthRenderRadius), "The radius must be positive.");
            if (!(radiusExponent > 0.0 && radiusExponent <= 1.0)) throw new ArgumentOutOfRangeException(nameof(radiusExponent), "The exponent must be in (0, 1].");
            if (!(minimumRenderRadius > 0.0)) throw new ArgumentOutOfRangeException(nameof(minimumRenderRadius), "The minimum radius must be positive.");
            if (!(moonInnerGap >= 1.0)) throw new ArgumentOutOfRangeException(nameof(moonInnerGap), "Moons must start outside the planet's surface (gap >= 1).");
            if (!(moonSpread >= 0.0)) throw new ArgumentOutOfRangeException(nameof(moonSpread), "The spread cannot be negative.");
            if (!(moonDistanceExponent > 0.0 && moonDistanceExponent <= 1.0)) throw new ArgumentOutOfRangeException(nameof(moonDistanceExponent), "The exponent must be in (0, 1].");

            RenderUnitsPerAU = renderUnitsPerAU;
            EarthRenderRadius = earthRenderRadius;
            RadiusExponent = radiusExponent;
            MinimumRenderRadius = minimumRenderRadius;
            MoonInnerGap = moonInnerGap;
            MoonSpread = moonSpread;
            MoonDistanceExponent = moonDistanceExponent;
        }

        /// <summary>Render units that represent one astronomical unit (Rule 1).</summary>
        public double RenderUnitsPerAU { get; }

        /// <summary>Render radius of a body the size of the Earth (Rule 2).</summary>
        public double EarthRenderRadius { get; }

        /// <summary>Exponent of the size compression: 1 = true proportions, 0.5 = square root.</summary>
        public double RadiusExponent { get; }

        /// <summary>Smallest radius any body is drawn with, so the tiniest moons stay visible.</summary>
        public double MinimumRenderRadius { get; }

        /// <summary>Distance of the nearest possible moon from its planet's centre, in planet render radii (Rule 3).</summary>
        public double MoonInnerGap { get; }

        /// <summary>How quickly moon orbits grow with true orbit size, in planet render radii (Rule 3).</summary>
        public double MoonSpread { get; }

        /// <summary>Exponent of the moon distance compression.</summary>
        public double MoonDistanceExponent { get; }

        /// <summary>Converts a physical length in metres to render units using the heliocentric scale (Rule 1).</summary>
        public double ToRenderLength(double metres)
        {
            return metres / PhysicsConstants.AstronomicalUnit * RenderUnitsPerAU;
        }

        /// <summary>Converts a physical position (metres, barycentric) to render space using the linear scale (Rule 1).</summary>
        public Vector3d ToRenderPosition(Vector3d physicalPosition)
        {
            return physicalPosition * (RenderUnitsPerAU / PhysicsConstants.AstronomicalUnit);
        }

        /// <summary>The radius a sphere of the given physical radius is drawn with (Rule 2).</summary>
        public double RenderRadius(double physicalRadiusMetres)
        {
            if (!(physicalRadiusMetres > 0.0)) throw new ArgumentOutOfRangeException(nameof(physicalRadiusMetres), "The radius must be positive.");

            double radius = EarthRenderRadius * Math.Pow(physicalRadiusMetres / EarthRadiusMetres, RadiusExponent);
            return Math.Max(radius, MinimumRenderRadius);
        }

        /// <summary>The radius a body is drawn with (Rule 2).</summary>
        public double RenderRadius(CelestialBody body)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            return RenderRadius(body.Radius);
        }

        /// <summary>
        /// Render-space distance between a planet's centre and a moon that is truly
        /// <paramref name="distanceMetres"/> away (Rule 3).
        /// </summary>
        public double MoonRenderDistance(double planetRadiusMetres, double distanceMetres)
        {
            if (!(planetRadiusMetres > 0.0)) throw new ArgumentOutOfRangeException(nameof(planetRadiusMetres), "The radius must be positive.");
            if (double.IsNaN(distanceMetres) || distanceMetres < 0.0) throw new ArgumentOutOfRangeException(nameof(distanceMetres), "The distance cannot be negative.");

            double planetRender = RenderRadius(planetRadiusMetres);
            double orbitRadii = distanceMetres / planetRadiusMetres;
            return planetRender * (MoonInnerGap + MoonSpread * Math.Pow(orbitRadii, MoonDistanceExponent));
        }

        /// <summary>
        /// Render-space radius of the region a planet's moons are drawn in: the drawn distance of its farthest
        /// possible moon position (its published apoapsis) plus that moon's drawn radius. Zero if it has no moons.
        /// Used to choose how far the camera should stand to see the planet together with its moons.
        /// </summary>
        public double MoonSystemRenderRadius(Planet planet, SolarSystem system)
        {
            if (planet == null) throw new ArgumentNullException(nameof(planet));
            if (system == null) throw new ArgumentNullException(nameof(system));

            double largest = 0.0;
            foreach (Moon moon in planet.Moons)
            {
                MoonOrbitData orbit = system.GetMoonData(moon).Orbit;
                double apoapsis = orbit.SemiMajorAxisMetres * (1.0 + orbit.Eccentricity);
                largest = Math.Max(largest, MoonRenderDistance(planet.Radius, apoapsis) + RenderRadius(moon));
            }

            return largest;
        }

        /// <summary>
        /// Where a body is drawn. The Sun and planets use the linear heliocentric scale (Rule 1). A moon is drawn
        /// at its planet's drawn position plus its true direction from the planet at a compressed distance (Rule 3).
        /// </summary>
        public Vector3d RenderPosition(CelestialBody body)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));

            if (body.Type == BodyType.Moon && body.Parent != null)
            {
                CelestialBody planet = body.Parent;
                return ToRenderPosition(planet.Position) + RenderOffset(body, body.Position - planet.Position);
            }

            return ToRenderPosition(body.Position);
        }

        /// <summary>
        /// Converts a physical offset from a body's PARENT (metres; the Sun for a planet, the planet for a moon) to the
        /// render-space offset it is drawn with. Planets use the linear scale (Rule 1); a moon keeps its direction and
        /// has its length remapped (Rule 3). Trails and orbit curves are stored as offsets from the parent and drawn
        /// with this function, so they use exactly the same mapping as the body itself and stay attached to the parent
        /// as it moves. Bodies without a parent use the linear scale.
        /// </summary>
        public Vector3d RenderOffset(CelestialBody body, Vector3d physicalOffsetFromParent)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));

            if (body.Type == BodyType.Moon && body.Parent != null)
            {
                double distance = physicalOffsetFromParent.Length;
                if (distance <= 0.0) return Vector3d.Zero;
                return physicalOffsetFromParent * (MoonRenderDistance(body.Parent.Radius, distance) / distance);
            }

            return physicalOffsetFromParent * (RenderUnitsPerAU / PhysicsConstants.AstronomicalUnit);
        }

        /// <summary>Where a body's trail is anchored: the drawn position of its parent (the origin for the Sun, which has none).</summary>
        public Vector3d RenderAnchor(CelestialBody body)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            return body.Parent == null ? Vector3d.Zero : RenderPosition(body.Parent);
        }

        /// <summary>
        /// The unit vector along which the body appears to move across the screen right now, measured relative to its
        /// parent (the Sun for a planet, the planet for a moon). For planets this is the direction of the velocity
        /// itself, because the scale is linear. For a moon the distance remapping bends the path, so the direction is
        /// found by moving the body a very short way along its velocity and measuring how its DRAWN position changes.
        /// Returns <see cref="Vector3d.Zero"/> if the body is not moving relative to its parent.
        /// </summary>
        public Vector3d RenderVelocityDirection(CelestialBody body)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));

            Vector3d velocity = body.Parent == null ? body.Velocity : body.Velocity - body.Parent.Velocity;
            return RenderDirection(body, velocity);
        }

        /// <summary>
        /// The unit vector along which the gravitational PULL OF THE PARENT (the Sun's pull on a planet, a planet's pull on
        /// its moon) appears to point in the drawing. Newton's law of gravitation says this force points from the body
        /// straight at the parent, so the physical direction is parent.Position - body.Position; for a moon it is
        /// converted to the drawing with <see cref="RenderDirection"/>. The bodies' TOTAL acceleration is deliberately
        /// not used: a planet with a heavy moon swings around their common centre of mass (Neptune is pulled harder by
        /// Triton, 1.1e-5 m/s^2, than by the Sun, 6.5e-6 m/s^2), so its total acceleration rotates every few days and
        /// would not show the force that holds it in its orbit. Returns <see cref="Vector3d.Zero"/> for the Sun.
        /// </summary>
        public Vector3d RenderGravityDirection(CelestialBody body)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            if (body.Parent == null) return Vector3d.Zero;

            return RenderDirection(body, body.Parent.Position - body.Position);
        }

        /// <summary>
        /// Converts a PHYSICAL direction at a body (a velocity or acceleration relative to its parent) into the unit
        /// vector it has in the drawing. The scale is linear for the Sun and planets, so the direction is unchanged. For
        /// a moon the distance remapping bends directions, so the body is moved a very short way along the vector and
        /// the change of its DRAWN offset is measured. Returns <see cref="Vector3d.Zero"/> for a zero or non-finite vector.
        /// </summary>
        public Vector3d RenderDirection(CelestialBody body, Vector3d physicalVector)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));

            double magnitude = physicalVector.Length;
            if (!(magnitude > 0.0) || double.IsInfinity(magnitude)) return Vector3d.Zero;

            if (body.Type != BodyType.Moon || body.Parent == null) return physicalVector / magnitude;

            Vector3d offset = body.Position - body.Parent.Position;
            double step = 1e-3 * offset.Length / magnitude; // moves the body by 0.1 % of its distance from the parent
            Vector3d change = RenderOffset(body, offset + physicalVector * step) - RenderOffset(body, offset);
            double length = change.Length;
            return length > 0.0 ? change / length : Vector3d.Zero;
        }

        /// <summary>
        /// Whether a planet's moons (their labels, trails, orbit curves and arrows) are shown, given the camera's distance
        /// from the planet in render units. They appear once the camera is within 8 times the size of the planet's moon
        /// system; farther away they would pile up into an unreadable cluster on top of the planet.
        /// </summary>
        public static bool MoonDetailVisible(double cameraDistanceToPlanet, double moonSystemRenderRadius)
        {
            return moonSystemRenderRadius > 0.0 && cameraDistanceToPlanet < 8.0 * moonSystemRenderRadius;
        }
    }
}
