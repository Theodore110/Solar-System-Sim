using System;
using System.Globalization;
using System.Text;
using SolarSystemSimulator.CelestialBodies;

namespace SolarSystemSimulator.Physics
{
    /// <summary>Result of an <see cref="OrbitVerification"/> run: simulated behaviour versus the Kepler prediction.</summary>
    public sealed class OrbitVerificationReport
    {
        public string IntegratorName { get; init; }
        public double TimeStep { get; init; }
        public int Steps { get; init; }
        public int Orbits { get; init; }

        /// <summary>Kepler's third law prediction, T = 2 pi sqrt(a^3 / G(M+m)).</summary>
        public double ExpectedPeriod { get; init; }

        /// <summary>Period measured from the simulated motion (time to sweep 2 pi around the primary); NaN if no full turn completed.</summary>
        public double MeasuredPeriod { get; init; }

        public double PeriodRelativeError => Math.Abs(MeasuredPeriod - ExpectedPeriod) / ExpectedPeriod;

        /// <summary>Largest |a - a0| / a0 of the osculating semi-major axis during the run.</summary>
        public double MaxSemiMajorAxisDeviation { get; init; }

        /// <summary>Largest |e - e0| of the osculating eccentricity during the run.</summary>
        public double MaxEccentricityDeviation { get; init; }

        /// <summary>Distance between the final and initial relative position as a fraction of a (the run covers whole orbits, so this should be ~0).</summary>
        public double ReturnErrorFraction { get; init; }

        public double FinalEnergyDrift { get; init; }
        public double MaxAbsEnergyDrift { get; init; }
        public double AngularMomentumDrift { get; init; }
        public double MomentumDrift { get; init; }

        public override string ToString()
        {
            var text = new StringBuilder();
            CultureInfo c = CultureInfo.InvariantCulture;
            text.AppendLine(string.Format(c, "Integrator            : {0}", IntegratorName));
            text.AppendLine(string.Format(c, "Time step             : {0:G6} s  ({1} steps, {2} orbits)", TimeStep, Steps, Orbits));
            text.AppendLine(string.Format(c, "Period expected       : {0:F3} s", ExpectedPeriod));
            text.AppendLine(string.Format(c, "Period measured       : {0:F3} s  (error {1:E2})", MeasuredPeriod, PeriodRelativeError));
            text.AppendLine(string.Format(c, "Semi-major axis drift : {0:E2} (max, relative)", MaxSemiMajorAxisDeviation));
            text.AppendLine(string.Format(c, "Eccentricity drift    : {0:E2} (max, absolute)", MaxEccentricityDeviation));
            text.AppendLine(string.Format(c, "Return-to-start error : {0:E2} of a", ReturnErrorFraction));
            text.AppendLine(string.Format(c, "Energy drift          : {0:E2} final, {1:E2} max", FinalEnergyDrift, MaxAbsEnergyDrift));
            text.AppendLine(string.Format(c, "Angular momentum drift: {0:E2}", AngularMomentumDrift));
            text.Append(string.Format(c, "Momentum drift        : {0:E2}", MomentumDrift));
            return text.ToString();
        }
    }

    /// <summary>
    /// "Simulation mode" that compares a simulated two-body orbit with the exact Kepler solution, so
    /// numerical error is measured rather than guessed. It builds its own two bodies, runs the real
    /// solver and integrator for a whole number of orbits, and reports how far the results stray.
    ///
    /// The real solar system is a perturbed N-body system, so planets do not follow perfect Kepler
    /// ellipses. A two-body check isolates the numerical method: any deviation here is numerical error,
    /// not perturbation by other planets.
    /// </summary>
    public static class OrbitVerification
    {
        private const long MaxSteps = 50000000;

        public static OrbitVerificationReport RunTwoBody(
            double primaryMass, double secondaryMass, double semiMajorAxis, double eccentricity,
            double timeStep, int orbits, IIntegrator integrator = null)
        {
            if (orbits < 1) throw new ArgumentOutOfRangeException(nameof(orbits), orbits, "At least one orbit is required.");
            if (!(timeStep > 0.0) || double.IsInfinity(timeStep))
                throw new ArgumentOutOfRangeException(nameof(timeStep), timeStep, "Time step must be positive and finite.");

            var primary = new Planet("Primary", primaryMass, 1.0, BodyColor.White);
            var secondary = new Planet("Secondary", secondaryMass, 1.0, BodyColor.White);
            OrbitalMechanics.PlaceAtPeriapsis(secondary, primary, semiMajorAxis, eccentricity);
            var bodies = new CelestialBody[] { primary, secondary };
            OrbitalMechanics.CenterOnBarycenter(bodies);

            var solver = new GravitySolver();
            integrator = integrator ?? new VelocityVerletIntegrator();

            double mu = OrbitalMechanics.TwoBodyMu(primary, secondary);
            double expectedPeriod = OrbitalMechanics.Period(mu, semiMajorAxis);
            double totalTime = orbits * expectedPeriod;

            double stepsNeeded = Math.Ceiling(totalTime / timeStep);
            if (stepsNeeded > MaxSteps)
                throw new ArgumentException("Time step is too small: this run would need " + stepsNeeded.ToString("E2") + " steps.", nameof(timeStep));
            int steps = (int)stepsNeeded;
            double dt = totalTime / steps; // land exactly on the end of the last orbit

            OrbitalElements initial = OrbitalMechanics.ComputeElements(secondary, primary);
            Vector3d startRelative = secondary.Position - primary.Position;

            var monitor = new ConservationMonitor(solver);
            monitor.Reset(bodies);

            double maxADeviation = 0.0;
            double maxEDeviation = 0.0;

            // Period measurement: accumulate the swept angle around the primary and interpolate the
            // moment each full turn (2 pi) is completed.
            double previousAngle = SweptAngle(startRelative);
            double accumulated = 0.0;
            double nextTarget = 2.0 * Math.PI;
            int completedTurns = 0;
            double lastCrossingTime = 0.0;

            for (int step = 1; step <= steps; step++)
            {
                integrator.Step(bodies, solver, dt);

                OrbitalElements now = OrbitalMechanics.ComputeElements(secondary, primary);
                maxADeviation = Math.Max(maxADeviation, Math.Abs(now.SemiMajorAxis - initial.SemiMajorAxis) / initial.SemiMajorAxis);
                maxEDeviation = Math.Max(maxEDeviation, Math.Abs(now.Eccentricity - initial.Eccentricity));
                monitor.Update(bodies);

                double angle = SweptAngle(secondary.Position - primary.Position);
                double delta = angle - previousAngle;
                if (delta > Math.PI) delta -= 2.0 * Math.PI;
                else if (delta <= -Math.PI) delta += 2.0 * Math.PI;
                previousAngle = angle;

                double accumulatedBefore = accumulated;
                accumulated += delta;
                while (accumulated >= nextTarget && delta > 0.0)
                {
                    double fraction = (nextTarget - accumulatedBefore) / delta;
                    lastCrossingTime = (step - 1) * dt + fraction * dt;
                    completedTurns++;
                    nextTarget += 2.0 * Math.PI;
                }
            }

            double measuredPeriod = completedTurns > 0 ? lastCrossingTime / completedTurns : double.NaN;
            Vector3d endRelative = secondary.Position - primary.Position;

            return new OrbitVerificationReport
            {
                IntegratorName = integrator.Name,
                TimeStep = dt,
                Steps = steps,
                Orbits = orbits,
                ExpectedPeriod = expectedPeriod,
                MeasuredPeriod = measuredPeriod,
                MaxSemiMajorAxisDeviation = maxADeviation,
                MaxEccentricityDeviation = maxEDeviation,
                ReturnErrorFraction = (endRelative - startRelative).Length / semiMajorAxis,
                FinalEnergyDrift = monitor.EnergyDrift,
                MaxAbsEnergyDrift = monitor.MaxAbsEnergyDrift,
                AngularMomentumDrift = monitor.AngularMomentumDrift,
                MomentumDrift = monitor.MomentumDrift
            };
        }

        /// <summary>Angle in the X-Z plane that increases for a prograde (angular momentum +Y) orbit.</summary>
        private static double SweptAngle(Vector3d relativePosition)
        {
            return Math.Atan2(-relativePosition.Z, relativePosition.X);
        }
    }
}
