using System;
using System.Collections.Generic;
using SolarSystemSimulator.Data;
using SolarSystemSimulator.Physics;

namespace SolarSystemSimulator.CelestialBodies
{
    /// <summary>
    /// Builds the Sun, the eight planets and (optionally) their moons from <see cref="SolarSystemData"/> with
    /// initial conditions for the J2000.0 epoch.
    ///
    /// How the initial conditions are made:
    ///  1. Each planet's published Kepler elements (a, e, i, node, perihelion, mean longitude) are converted
    ///     to a position and velocity relative to the centre of mass of everything inside its orbit (for
    ///     Mercury that is simply the Sun), using the vis-viva speed for that orbit.
    ///  2. Each moon is placed on its published orbit around its planet (around the centre of mass of the planet
    ///     and the moons inside it), in the planet's equatorial plane (the Moon: in the ecliptic). The planet and
    ///     its moons are then shifted together so that their common centre of mass sits exactly where the planet's
    ///     published orbit is. (For Earth this is the real convention: the JPL elements describe the Earth-Moon
    ///     barycentre, so the Earth itself ends up about 4,700 km from it.)
    ///  3. Everything is shifted so the whole system's centre of mass is at the origin and at rest, which gives the
    ///     Sun the small recoil velocity that really exists.
    ///
    /// From then on every position and velocity comes from the gravity engine. Nothing is animated.
    ///
    /// Initial values are approximate: published mean elements are not exact osculating elements, and
    /// planet-planet attraction soon perturbs orbits away from perfect ellipses, as in the real system.
    ///
    /// Body order in <see cref="SolarSystem.World"/>: the Sun, the eight planets, then all moons.
    /// </summary>
    public static class SolarSystemFactory
    {
        /// <summary>Longest step used for the planets alone; ample for orbits of years.</summary>
        public const double DefaultMaxTimeStep = 3600.0; // seconds

        /// <summary>Integration steps per orbit of the fastest moon that the default time step aims for.</summary>
        public const double RecommendedStepsPerOrbit = 500.0;

        /// <summary>
        /// Fewest steps per orbit of the fastest moon that the factory accepts. Fewer steps make the integration
        /// too coarse for that orbit, so the request is rejected rather than silently producing wrong moons.
        /// </summary>
        public const double MinimumStepsPerOrbit = 100.0;

        /// <summary>
        /// The longest time step that resolves the fastest orbit adequately: the shortest period divided by
        /// <see cref="RecommendedStepsPerOrbit"/> (about 55 s with Phobos, 7.65 hours), capped at
        /// <see cref="DefaultMaxTimeStep"/>. Planets alone need no such limit.
        /// </summary>
        public static double RecommendedMaxTimeStep(bool includeMoons)
        {
            if (!includeMoons) return DefaultMaxTimeStep;
            return Math.Min(DefaultMaxTimeStep, ShortestMoonPeriodSeconds() / RecommendedStepsPerOrbit);
        }

        /// <summary>
        /// The longest time step the factory accepts for a system with moons: the fastest moon's period divided by
        /// <see cref="MinimumStepsPerOrbit"/> (about 275 s with Phobos). Without moons any step is accepted, so the
        /// recommended step is returned.
        /// </summary>
        public static double LongestAcceptedTimeStep(bool includeMoons)
        {
            if (!includeMoons) return DefaultMaxTimeStep;
            return ShortestMoonPeriodSeconds() / MinimumStepsPerOrbit;
        }

        /// <param name="maxTimeStep">
        /// Longest integration step in seconds. Null (the default) chooses <see cref="RecommendedMaxTimeStep"/>.
        /// With moons included, steps longer than the fastest moon's period divided by
        /// <see cref="MinimumStepsPerOrbit"/> are rejected.
        /// </param>
        /// <param name="compensateForInnerPlanets">
        /// When true (recommended), each planet's orbit is set up around the centre of mass of everything inside
        /// it (the Sun and all closer planets), using the total of those masses. Seen from far away the inner
        /// system pulls as one body at its barycentre, and that barycentre moves (the Sun circles it at about
        /// 12 m/s because of Jupiter). Measuring from the Sun alone would make Saturn's year come out about
        /// 0.5% short; measuring from the interior barycentre brings it within about 0.05%.
        /// When false, every planet is placed around the Sun alone (simple two-body initial conditions).
        /// </param>
        /// <param name="includeMoons">
        /// Add the 18 moons (the Moon, Phobos, Deimos, the four Galilean moons, five Saturnian moons, five Uranian
        /// moons and Triton). This needs a short time step, so the default step then comes from the fastest orbit.
        /// </param>
        public static SolarSystem Create(
            double? maxTimeStep = null,
            bool compensateForInnerPlanets = true,
            GravitySolver solver = null,
            IIntegrator integrator = null,
            bool includeMoons = true)
        {
            double timeStep = maxTimeStep ?? RecommendedMaxTimeStep(includeMoons);
            if (includeMoons) ValidateMoonTimeStep(timeStep);

            var world = new PhysicsWorld(solver, integrator) { MaxTimeStep = timeStep };

            StarData sunData = SolarSystemData.Sun;
            var sun = new Star(
                sunData.Name, sunData.MassKg, sunData.MeanRadiusMetres, sunData.Color,
                sunData.LuminosityWatts, sunData.EffectiveTemperatureKelvin)
            {
                RotationPeriod = sunData.RotationPeriodSeconds,
                AxialTilt = DegreesToRadians(sunData.AxialTiltDegrees)
            };
            world.AddBody(sun);

            var planets = new List<Planet>();
            var referenceData = new Dictionary<string, PlanetData>(StringComparer.OrdinalIgnoreCase);
            var interior = new List<CelestialBody> { sun }; // the Sun plus every planet placed so far (all closer in)

            foreach (PlanetData data in SolarSystemData.Planets)
            {
                var planet = new Planet(data.Name, data.MassKg, data.MeanRadiusMetres, data.Color, sun)
                {
                    RotationPeriod = data.RotationPeriodSeconds,
                    AxialTilt = DegreesToRadians(data.AxialTiltDegrees)
                };

                KeplerElements elements = data.Orbit.ToKeplerElements();
                if (compensateForInnerPlanets)
                {
                    // A stand-in body at the interior barycentre: its mass is the whole interior mass and it
                    // moves with the interior centre of mass, so the planet gets the correct relative orbit.
                    var interiorCentre = new Planet("Interior barycentre", SystemMeasurements.TotalMass(interior), 1.0, BodyColor.White)
                    {
                        Position = SystemMeasurements.CenterOfMass(interior),
                        Velocity = SystemMeasurements.CenterOfMassVelocity(interior)
                    };
                    OrbitalMechanics.PlaceFromElements(planet, interiorCentre, elements);
                }
                else
                {
                    OrbitalMechanics.PlaceFromElements(planet, sun, elements);
                }

                interior.Add(planet);
                world.AddBody(planet);
                planets.Add(planet);
                referenceData.Add(data.Name, data);
            }

            var moons = new List<Moon>();
            var moonReferenceData = new Dictionary<string, MoonData>(StringComparer.OrdinalIgnoreCase);
            if (includeMoons)
            {
                foreach (Planet planet in planets)
                {
                    IReadOnlyList<MoonData> moonData = SolarSystemData.MoonsOf(planet.Name);
                    if (moonData.Count == 0) continue;

                    List<Moon> planetMoons = PlaceMoons(planet, moonData, moonReferenceData);
                    foreach (Moon moon in planetMoons)
                    {
                        world.AddBody(moon);
                        moons.Add(moon);
                    }
                }
            }

            OrbitalMechanics.CenterOnBarycenter(world.Bodies);
            world.SaveInitialState();

            return new SolarSystem(world, sun, sunData, planets, referenceData, SolarSystemData.Epoch, moons, moonReferenceData);
        }

        /// <summary>
        /// Creates a planet's moons, nearest first, on their published orbits, then shifts the planet and its moons
        /// together so that their common centre of mass is exactly where the planet was (its published orbit).
        /// </summary>
        private static List<Moon> PlaceMoons(
            Planet planet, IReadOnlyList<MoonData> moonData, Dictionary<string, MoonData> moonReferenceData)
        {
            var moons = new List<Moon>();
            Vector3d targetPosition = planet.Position;
            Vector3d targetVelocity = planet.Velocity;
            var subsystem = new List<CelestialBody> { planet };

            foreach (MoonData data in moonData)
            {
                bool inEquatorialPlane = data.Plane == ReferencePlane.PlanetEquator;
                double planeTilt = inEquatorialPlane ? planet.AxialTilt : 0.0;

                // Spin axis along the orbit normal (approximately: the axis only has a tilt, no azimuth). A moon on a
                // retrograde orbit (Triton) has its orbit normal pointing the opposite way, so its axis is flipped
                // (tilt + 180 degrees): a tidally locked moon must spin the SAME way it orbits to keep one face
                // toward its planet.
                var moon = new Moon(data.Name, planet, data.MassKg, data.MeanRadiusMetres, data.Color)
                {
                    RotationPeriod = data.SiderealOrbitalPeriodSeconds, // tidally locked: one turn per orbit
                    AxialTilt = planeTilt + (data.IsRetrograde ? Math.PI : 0.0)
                };

                // Place the moon around the centre of mass of the planet and the moons already inside it.
                var centre = new Planet("Interior barycentre", SystemMeasurements.TotalMass(subsystem), 1.0, BodyColor.White)
                {
                    Position = SystemMeasurements.CenterOfMass(subsystem),
                    Velocity = SystemMeasurements.CenterOfMassVelocity(subsystem)
                };
                OrbitalMechanics.PlaceFromElements(moon, centre, data.Orbit.ToKeplerElements(), centre.Mass, planeTilt);

                subsystem.Add(moon);
                moons.Add(moon);
                moonReferenceData.Add(data.Name, data);
            }

            Vector3d positionShift = SystemMeasurements.CenterOfMass(subsystem) - targetPosition;
            Vector3d velocityShift = SystemMeasurements.CenterOfMassVelocity(subsystem) - targetVelocity;
            foreach (CelestialBody body in subsystem)
            {
                body.Position = body.Position - positionShift;
                body.Velocity = body.Velocity - velocityShift;
            }

            return moons;
        }

        private static double ShortestMoonPeriodSeconds()
        {
            double shortest = double.MaxValue;
            foreach (MoonData moon in SolarSystemData.Moons)
            {
                shortest = Math.Min(shortest, moon.SiderealOrbitalPeriodSeconds);
            }

            return shortest;
        }

        private static void ValidateMoonTimeStep(double timeStep)
        {
            double limit = ShortestMoonPeriodSeconds() / MinimumStepsPerOrbit;
            if (timeStep > limit)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(timeStep), timeStep,
                    "A time step of " + timeStep.ToString("F0") + " s is too long to integrate the fastest moon's orbit " +
                    "(the longest accepted step is " + limit.ToString("F0") + " s; the recommended one is " +
                    RecommendedMaxTimeStep(true).ToString("F0") + " s). Use a shorter step, or create the system without moons.");
            }
        }

        private static double DegreesToRadians(double degrees)
        {
            return degrees * Math.PI / 180.0;
        }
    }
}
