using System;
using System.Collections.Generic;
using SolarSystemSimulator.CelestialBodies;

namespace SolarSystemSimulator.Physics
{
    /// <summary>Aggregate measurements of a whole system of bodies (SI units).</summary>
    public static class SystemMeasurements
    {
        public static double TotalMass(IReadOnlyList<CelestialBody> bodies)
        {
            double total = 0.0;
            for (int i = 0; i < bodies.Count; i++) total += bodies[i].Mass;
            return total;
        }

        public static Vector3d CenterOfMass(IReadOnlyList<CelestialBody> bodies)
        {
            Vector3d sum = Vector3d.Zero;
            double mass = 0.0;
            for (int i = 0; i < bodies.Count; i++)
            {
                sum += bodies[i].Position * bodies[i].Mass;
                mass += bodies[i].Mass;
            }

            return mass > 0.0 ? sum / mass : Vector3d.Zero;
        }

        public static Vector3d CenterOfMassVelocity(IReadOnlyList<CelestialBody> bodies)
        {
            Vector3d momentum = TotalMomentum(bodies);
            double mass = TotalMass(bodies);
            return mass > 0.0 ? momentum / mass : Vector3d.Zero;
        }

        /// <summary>Total linear momentum, the sum of m v.</summary>
        public static Vector3d TotalMomentum(IReadOnlyList<CelestialBody> bodies)
        {
            Vector3d sum = Vector3d.Zero;
            for (int i = 0; i < bodies.Count; i++) sum += bodies[i].Velocity * bodies[i].Mass;
            return sum;
        }

        /// <summary>Sum of m |v|: the natural yardstick for judging how far total momentum has drifted.</summary>
        public static double MomentumScale(IReadOnlyList<CelestialBody> bodies)
        {
            double sum = 0.0;
            for (int i = 0; i < bodies.Count; i++) sum += bodies[i].Mass * bodies[i].Velocity.Length;
            return sum;
        }

        /// <summary>Total angular momentum about the coordinate origin, the sum of m (r x v).</summary>
        public static Vector3d TotalAngularMomentum(IReadOnlyList<CelestialBody> bodies)
        {
            Vector3d sum = Vector3d.Zero;
            for (int i = 0; i < bodies.Count; i++)
            {
                sum += Vector3d.Cross(bodies[i].Position, bodies[i].Velocity) * bodies[i].Mass;
            }

            return sum;
        }

        public static double TotalKineticEnergy(IReadOnlyList<CelestialBody> bodies)
        {
            double sum = 0.0;
            for (int i = 0; i < bodies.Count; i++) sum += bodies[i].KineticEnergy;
            return sum;
        }
    }

    /// <summary>A snapshot of the quantities that an isolated gravitating system conserves.</summary>
    public readonly struct ConservationSnapshot
    {
        public ConservationSnapshot(
            double kineticEnergy, double potentialEnergy, Vector3d momentum, Vector3d angularMomentum, double momentumScale)
        {
            KineticEnergy = kineticEnergy;
            PotentialEnergy = potentialEnergy;
            Momentum = momentum;
            AngularMomentum = angularMomentum;
            MomentumScale = momentumScale;
        }

        public readonly double KineticEnergy;
        public readonly double PotentialEnergy;
        public readonly Vector3d Momentum;
        public readonly Vector3d AngularMomentum;
        public readonly double MomentumScale;

        public double TotalEnergy => KineticEnergy + PotentialEnergy;
    }

    /// <summary>
    /// Watches total energy, linear momentum and angular momentum against a baseline.
    /// In an isolated N-body system all three are exactly constant, so any drift measures numerical
    /// error (time step too large, bad integrator, softening too big) rather than physics.
    ///
    /// Drifts are relative, so 1e-6 means "one part per million":
    ///  - energy:           (E - E0) / |E0|
    ///  - angular momentum: |L - L0| / |L0|
    ///  - momentum:         |P - P0| / (sum of m|v| at the baseline)
    /// </summary>
    public sealed class ConservationMonitor
    {
        private readonly GravitySolver _solver;

        public ConservationMonitor(GravitySolver solver)
        {
            _solver = solver ?? throw new ArgumentNullException(nameof(solver));
        }

        public bool HasBaseline { get; private set; }

        public ConservationSnapshot Baseline { get; private set; }

        public ConservationSnapshot Current { get; private set; }

        /// <summary>Largest |energy drift| seen since the baseline was taken.</summary>
        public double MaxAbsEnergyDrift { get; private set; }

        /// <summary>Largest angular-momentum drift seen since the baseline was taken.</summary>
        public double MaxAbsAngularMomentumDrift { get; private set; }

        /// <summary>Takes the baseline from the bodies' present state and clears the running maxima.</summary>
        public void Reset(IReadOnlyList<CelestialBody> bodies)
        {
            Baseline = Measure(bodies);
            Current = Baseline;
            HasBaseline = true;
            MaxAbsEnergyDrift = 0.0;
            MaxAbsAngularMomentumDrift = 0.0;
        }

        /// <summary>Measures the present state and updates the running maxima.</summary>
        public void Update(IReadOnlyList<CelestialBody> bodies)
        {
            if (!HasBaseline) throw new InvalidOperationException("Call Reset() to take a baseline first.");

            Current = Measure(bodies);
            MaxAbsEnergyDrift = Math.Max(MaxAbsEnergyDrift, Math.Abs(EnergyDrift));
            MaxAbsAngularMomentumDrift = Math.Max(MaxAbsAngularMomentumDrift, AngularMomentumDrift);
        }

        /// <summary>Signed relative change in total energy since the baseline.</summary>
        public double EnergyDrift
        {
            get
            {
                double e0 = Baseline.TotalEnergy;
                double change = Current.TotalEnergy - e0;
                return e0 != 0.0 ? change / Math.Abs(e0) : change;
            }
        }

        /// <summary>Relative change in the angular-momentum vector since the baseline (absolute if the baseline is zero).</summary>
        public double AngularMomentumDrift
        {
            get
            {
                double l0 = Baseline.AngularMomentum.Length;
                double change = (Current.AngularMomentum - Baseline.AngularMomentum).Length;
                return l0 > 0.0 ? change / l0 : change;
            }
        }

        /// <summary>Change in total momentum since the baseline, relative to the sum of m|v| at the baseline.</summary>
        public double MomentumDrift
        {
            get
            {
                double change = (Current.Momentum - Baseline.Momentum).Length;
                return Baseline.MomentumScale > 0.0 ? change / Baseline.MomentumScale : change;
            }
        }

        private ConservationSnapshot Measure(IReadOnlyList<CelestialBody> bodies)
        {
            if (bodies == null) throw new ArgumentNullException(nameof(bodies));

            return new ConservationSnapshot(
                SystemMeasurements.TotalKineticEnergy(bodies),
                _solver.PotentialEnergy(bodies),
                SystemMeasurements.TotalMomentum(bodies),
                SystemMeasurements.TotalAngularMomentum(bodies),
                SystemMeasurements.MomentumScale(bodies));
        }
    }
}
