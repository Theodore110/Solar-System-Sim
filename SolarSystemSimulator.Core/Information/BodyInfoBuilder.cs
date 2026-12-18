using System;
using System.Collections.Generic;
using System.Globalization;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Data;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Trajectories;

namespace SolarSystemSimulator.Information
{
    /// <summary>
    /// Builds the scientific information shown for the selected body, keeping three kinds of number apart:
    ///
    ///  [M] MEASURED   published reference data: mass, radius, rotation period, tilt, the published orbital period and
    ///                 eccentricity. These are what the simulation was started from (or is compared with); they do not change.
    ///  [S] SIMULATED  calculated from the current state of the simulated bodies: distances, speeds, accelerations, forces,
    ///                 the period timed over completed orbits, the number of moons in the model.
    ///  [~] APPROXIMATE derived with a stated simplification: the "now" period and eccentricity use the two-body (osculating)
    ///                 formulas on the present position and velocity; a moon's rotation is assumed tidally locked.
    ///
    /// Everything is recomputed from the bodies on each call, so the panel follows the simulation. Accelerations are
    /// recomputed from the positions rather than read from <see cref="CelestialBody.Acceleration"/>, which is zero until
    /// the first step has run, so the panel is correct at time zero and while paused.
    ///
    /// Labels are at most <see cref="BodyInfo.MaxLabelLength"/> characters and values at most <see cref="BodyInfo.MaxValueLength"/>.
    /// </summary>
    public static class BodyInfoBuilder
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        /// <param name="report">
        /// The orbit report for the body (it carries the period timed over completed revolutions), or null if there is none,
        /// for example for the Sun.
        /// </param>
        public static BodyInfo Build(SolarSystem system, CelestialBody body, OrbitReport? report)
        {
            if (system == null) throw new ArgumentNullException(nameof(system));
            if (body == null) throw new ArgumentNullException(nameof(body));

            var rows = new List<InfoRow>();
            if (body is Star star) AddStar(rows, system, star);
            else if (body is Planet planet) AddPlanet(rows, system, planet, report);
            else if (body is Moon moon) AddMoon(rows, system, moon, report);
            else throw new ArgumentException("'" + body.Name + "' is not a star, planet or moon of this system.", nameof(body));

            return new BodyInfo(body.Name.ToUpperInvariant(), rows);
        }

        private static void AddStar(List<InfoRow> rows, SolarSystem system, Star sun)
        {
            StarData data = system.SunData;
            rows.Add(new InfoRow("Type", "Star", InfoSource.Measured));
            AddPhysical(rows, sun);
            rows.Add(new InfoRow("Luminosity", InfoFormat.Scientific(sun.Luminosity, "W"), InfoSource.Measured));
            rows.Add(new InfoRow("Surface temp", sun.SurfaceTemperature.ToString("#,##0", Invariant) + " K", InfoSource.Measured));

            IReadOnlyList<CelestialBody> bodies = system.World.Bodies;
            Vector3d centre = SystemMeasurements.CenterOfMass(bodies);
            Vector3d centreVelocity = SystemMeasurements.CenterOfMassVelocity(bodies);
            rows.Add(new InfoRow("Speed vs centre", InfoFormat.Speed((sun.Velocity - centreVelocity).Length), InfoSource.Simulated));
            rows.Add(new InfoRow("Dist. to centre", InfoFormat.Distance((sun.Position - centre).Length), InfoSource.Simulated));
            AddDynamics(rows, system, sun);

            rows.Add(new InfoRow("Rotation", InfoFormat.Period(sun.RotationPeriod), InfoSource.Measured));
            rows.Add(new InfoRow("Axial tilt", data.AxialTiltDegrees.ToString("0.0", Invariant) + " deg", InfoSource.Measured));
            rows.Add(new InfoRow(
                "Bodies in model",
                system.Planets.Count + " planets, " + system.Moons.Count + " moons",
                InfoSource.Simulated));
        }

        private static void AddPlanet(List<InfoRow> rows, SolarSystem system, Planet planet, OrbitReport? report)
        {
            PlanetData data = system.GetReferenceData(planet);
            Star sun = system.Sun;

            rows.Add(new InfoRow("Type", "Planet", InfoSource.Measured));
            AddPhysical(rows, planet);
            rows.Add(new InfoRow("Dist. to Sun", InfoFormat.Distance(planet.DistanceTo(sun)), InfoSource.Simulated));
            rows.Add(new InfoRow("Speed vs Sun", InfoFormat.Speed((planet.Velocity - sun.Velocity).Length), InfoSource.Simulated));
            AddDynamics(rows, system, planet);
            AddPull(rows, system, planet, sun, "Pull by Sun");

            AddOrbit(rows, planet, sun, data.SiderealOrbitalPeriodDays * PhysicsConstants.SecondsPerDay, data.Eccentricity, report);

            rows.Add(new InfoRow("Rotation", InfoFormat.Period(planet.RotationPeriod), InfoSource.Measured));
            rows.Add(new InfoRow("Axial tilt", TiltText(data.AxialTiltDegrees), InfoSource.Measured));
            rows.Add(new InfoRow("Moons modelled", planet.MoonCount.ToString(Invariant), InfoSource.Simulated));
        }

        private static void AddMoon(List<InfoRow> rows, SolarSystem system, Moon moon, OrbitReport? report)
        {
            MoonData data = system.GetMoonData(moon);
            Planet parent = moon.ParentPlanet;
            Star sun = system.Sun;

            rows.Add(new InfoRow("Type", "Moon of " + parent.Name, InfoSource.Measured));
            AddPhysical(rows, moon);
            rows.Add(new InfoRow("Dist. to parent", InfoFormat.Distance(moon.DistanceTo(parent)), InfoSource.Simulated));
            rows.Add(new InfoRow("Dist. to Sun", InfoFormat.Distance(moon.DistanceTo(sun)), InfoSource.Simulated));
            rows.Add(new InfoRow("Speed vs parent", InfoFormat.Speed((moon.Velocity - parent.Velocity).Length), InfoSource.Simulated));
            rows.Add(new InfoRow("Speed vs Sun", InfoFormat.Speed((moon.Velocity - sun.Velocity).Length), InfoSource.Simulated));
            AddDynamics(rows, system, moon);
            AddPull(rows, system, moon, parent, "Pull by parent");
            AddPull(rows, system, moon, sun, "Pull by Sun");

            AddOrbit(rows, moon, parent, data.SiderealOrbitalPeriodSeconds, data.Eccentricity, report);

            // Moons are modelled as tidally locked (one turn per orbit), which is true of the large moons but is an assumption here.
            rows.Add(new InfoRow("Rotation", InfoFormat.Period(moon.RotationPeriod) + " (locked)", InfoSource.Approximate));
        }

        private static void AddPhysical(List<InfoRow> rows, CelestialBody body)
        {
            rows.Add(new InfoRow("Mass", InfoFormat.Mass(body.Mass), InfoSource.Measured));
            rows.Add(new InfoRow("Radius", InfoFormat.Radius(body.Radius), InfoSource.Measured));
        }

        /// <summary>Total acceleration and net force on the body, from all other bodies, recomputed from the current positions.</summary>
        private static void AddDynamics(List<InfoRow> rows, SolarSystem system, CelestialBody body)
        {
            IReadOnlyList<CelestialBody> bodies = system.World.Bodies;
            int index = IndexOf(bodies, body);
            double acceleration = system.World.Solver.ComputeAccelerationOn(bodies, index).Length;

            rows.Add(new InfoRow("Accel. total", InfoFormat.Acceleration(acceleration), InfoSource.Simulated));
            rows.Add(new InfoRow("Net force", InfoFormat.Force(acceleration * body.Mass), InfoSource.Simulated));
        }

        /// <summary>The acceleration that one particular body causes, which shows how much of the total it accounts for.</summary>
        private static void AddPull(List<InfoRow> rows, SolarSystem system, CelestialBody body, CelestialBody source, string label)
        {
            double acceleration = source.ExertsGravity
                ? system.World.Solver.AccelerationFromPoint(body.Position, source.Position, source.Mass).Length
                : 0.0;
            rows.Add(new InfoRow(label, InfoFormat.Acceleration(acceleration), InfoSource.Simulated));
        }

        private static void AddOrbit(
            List<InfoRow> rows, CelestialBody body, CelestialBody primary,
            double publishedPeriodSeconds, double publishedEccentricity, OrbitReport? report)
        {
            rows.Add(new InfoRow("Period (pub.)", InfoFormat.Period(publishedPeriodSeconds), InfoSource.Measured));

            OrbitalElements now = OrbitalMechanics.ComputeElements(body, primary);
            if (now.IsBound)
            {
                rows.Add(new InfoRow("Period (now)", InfoFormat.Period(now.Period), InfoSource.Approximate));
            }
            else
            {
                rows.Add(new InfoRow("Period (now)", "not bound", InfoSource.Approximate));
            }

            if (report.HasValue)
            {
                OrbitReport r = report.Value;
                bool measured = !double.IsNaN(r.MeasuredPeriodSeconds) && r.Revolutions >= 1;
                rows.Add(new InfoRow(
                    "Period (timed)",
                    measured ? InfoFormat.Period(r.MeasuredPeriodSeconds) : "waiting for 1 orbit",
                    InfoSource.Simulated));
                rows.Add(new InfoRow("Orbits counted", r.Revolutions.ToString(Invariant), InfoSource.Simulated));
            }

            rows.Add(new InfoRow("Eccent. (pub.)", InfoFormat.Eccentricity(publishedEccentricity), InfoSource.Measured));
            rows.Add(new InfoRow("Eccent. (now)", InfoFormat.Eccentricity(now.Eccentricity), InfoSource.Approximate));
        }

        private static string TiltText(double degrees)
        {
            string text = degrees.ToString("0.0", Invariant) + " deg";
            return degrees > 90.0 ? text + " (retrograde)" : text;
        }

        private static int IndexOf(IReadOnlyList<CelestialBody> bodies, CelestialBody body)
        {
            for (int i = 0; i < bodies.Count; i++)
            {
                if (ReferenceEquals(bodies[i], body)) return i;
            }

            throw new ArgumentException("'" + body.Name + "' is not in the simulated world.", nameof(body));
        }
    }
}
