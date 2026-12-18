using System;
using System.Collections.Generic;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;
using Xunit;

namespace SolarSystemSimulator.Tests
{
    /// <summary>Floating-point comparisons with explicit tolerances and readable failure messages.</summary>
    internal static class Approx
    {
        public static void Relative(double expected, double actual, double relativeTolerance, string what = "value")
        {
            double error = Math.Abs(actual - expected) / Math.Abs(expected);
            Assert.True(
                error <= relativeTolerance,
                what + ": expected " + expected.ToString("R") + ", got " + actual.ToString("R") +
                " (relative error " + error.ToString("E3") + ", allowed " + relativeTolerance.ToString("E3") + ")");
        }

        public static void Absolute(double expected, double actual, double tolerance, string what = "value")
        {
            double error = Math.Abs(actual - expected);
            Assert.True(
                error <= tolerance,
                what + ": expected " + expected.ToString("R") + ", got " + actual.ToString("R") +
                " (absolute error " + error.ToString("E3") + ", allowed " + tolerance.ToString("E3") + ")");
        }
    }

    internal static class TestBodies
    {
        /// <summary>A point-like test body at a given position (radius is irrelevant to gravity).</summary>
        public static Planet At(string name, double mass, Vector3d position)
        {
            return new Planet(name, mass, 1.0, BodyColor.White) { Position = position };
        }
    }

    /// <summary>Ready-made systems for the integration and orbit tests. All start with the barycentre at rest at the origin.</summary>
    internal static class TestSystems
    {
        public const double SunMass = 1.98847e30;
        public const double EarthMass = 5.972e24;
        public const double MoonMass = 7.342e22;
        public const double JupiterMass = 1.8982e27;
        public const double AU = 1.495978707e11;
        public const double EarthMoonDistance = 3.844e8;

        /// <summary>Sun and Earth on a Kepler orbit of semi-major axis 1 AU (bodies index 0 = Sun, 1 = Earth).</summary>
        public static PhysicsWorld SunEarth(double eccentricity, IIntegrator integrator = null, double maxTimeStep = 3600.0)
        {
            var world = new PhysicsWorld(null, integrator) { MaxTimeStep = maxTimeStep };
            var sun = new Star("Sun", SunMass, 6.957e8, BodyColor.White);
            var earth = new Planet("Earth", EarthMass, 6.371e6, BodyColor.White, sun);
            OrbitalMechanics.PlaceAtPeriapsis(earth, sun, AU, eccentricity);
            world.AddBody(sun);
            world.AddBody(earth);
            OrbitalMechanics.CenterOnBarycenter(world.Bodies);
            world.SaveInitialState();
            return world;
        }

        /// <summary>Earth and Moon alone on a circular orbit (index 0 = Earth, 1 = Moon).</summary>
        public static PhysicsWorld EarthMoon(double maxTimeStep = 300.0)
        {
            var world = new PhysicsWorld { MaxTimeStep = maxTimeStep };
            var earth = new Planet("Earth", EarthMass, 6.371e6, BodyColor.White);
            var moon = new Moon("Moon", earth, MoonMass, 1.7374e6, BodyColor.White);
            OrbitalMechanics.PlaceAtPeriapsis(moon, earth, EarthMoonDistance, 0.0);
            world.AddBody(earth);
            world.AddBody(moon);
            OrbitalMechanics.CenterOnBarycenter(world.Bodies);
            world.SaveInitialState();
            return world;
        }

        /// <summary>Sun, Earth and Moon (index 0, 1, 2). The Moon starts on a circular orbit around Earth.</summary>
        public static PhysicsWorld SunEarthMoon(double maxTimeStep = 300.0)
        {
            var world = new PhysicsWorld { MaxTimeStep = maxTimeStep };
            var sun = new Star("Sun", SunMass, 6.957e8, BodyColor.White);
            var earth = new Planet("Earth", EarthMass, 6.371e6, BodyColor.White, sun);
            var moon = new Moon("Moon", earth, MoonMass, 1.7374e6, BodyColor.White);
            OrbitalMechanics.PlaceAtPeriapsis(earth, sun, AU, 0.0);
            OrbitalMechanics.PlaceAtPeriapsis(moon, earth, EarthMoonDistance, 0.0);
            world.AddBody(sun);
            world.AddBody(earth);
            world.AddBody(moon);
            OrbitalMechanics.CenterOnBarycenter(world.Bodies);
            world.SaveInitialState();
            return world;
        }

        /// <summary>Sun, Earth and Jupiter on circular orbits, Jupiter a quarter turn ahead (index 0, 1, 2).</summary>
        public static PhysicsWorld SunEarthJupiter(bool includeJupiter, double maxTimeStep = 3600.0)
        {
            var world = new PhysicsWorld { MaxTimeStep = maxTimeStep };
            var sun = new Star("Sun", SunMass, 6.957e8, BodyColor.White);
            var earth = new Planet("Earth", EarthMass, 6.371e6, BodyColor.White, sun);
            OrbitalMechanics.PlaceAtPeriapsis(earth, sun, AU, 0.0);
            world.AddBody(sun);
            world.AddBody(earth);
            if (includeJupiter)
            {
                var jupiter = new Planet("Jupiter", JupiterMass, 6.9911e7, BodyColor.White, sun);
                OrbitalMechanics.PlaceAtPeriapsis(jupiter, sun, 5.2044 * AU, 0.0, Math.PI / 2.0);
                world.AddBody(jupiter);
            }

            OrbitalMechanics.CenterOnBarycenter(world.Bodies);
            world.SaveInitialState();
            return world;
        }

        /// <summary>Copies position and velocity from one body list to another of the same length.</summary>
        public static void CopyState(IReadOnlyList<CelestialBody> from, IReadOnlyList<CelestialBody> to)
        {
            for (int i = 0; i < from.Count; i++)
            {
                to[i].Position = from[i].Position;
                to[i].Velocity = from[i].Velocity;
            }
        }
    }
}
