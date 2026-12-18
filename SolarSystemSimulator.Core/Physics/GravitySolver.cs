using System;
using System.Collections.Generic;
using SolarSystemSimulator.CelestialBodies;

namespace SolarSystemSimulator.Physics
{
    /// <summary>
    /// Newtonian gravity for a set of bodies, computed directly (all pairs, O(n^2)).
    ///
    /// Law:        F = G m1 m2 / r^2, directed along the line joining the bodies, attractive.
    /// Vector form (acceleration of body i caused by body j):
    ///
    ///     a_i = G m_j (p_j - p_i) / (|p_j - p_i|^2 + eps^2)^(3/2)
    ///
    /// where eps is a tiny "softening length" (Plummer softening). For eps = 0 this is exactly
    /// Newton's law; the default eps of 1 m changes accelerations by about eps^2/r^2, which is
    /// below 1e-16 even for the closest realistic pair (Phobos at 9.4e6 m, about 1e-14), yet it
    /// stops the force from reaching infinity if two bodies ever coincide.
    /// The matching softened potential, -G m1 m2 / sqrt(r^2 + eps^2), is used for energy so that
    /// force and energy stay consistent.
    ///
    /// Cost: n(n-1)/2 pair evaluations per call. With the planned ~35 bodies that is about 600
    /// pairs, trivial compared with rendering. The loop allocates nothing on the heap.
    /// </summary>
    public sealed class GravitySolver
    {
        public const double DefaultSofteningLength = 1.0; // metres

        private double _gravitationalConstant;
        private double _softeningLength;
        private double _softeningSquared;

        public GravitySolver()
            : this(DefaultSofteningLength, PhysicsConstants.GravitationalConstant)
        {
        }

        public GravitySolver(double softeningLength)
            : this(softeningLength, PhysicsConstants.GravitationalConstant)
        {
        }

        /// <param name="softeningLength">Plummer softening length in metres (0 = pure Newton).</param>
        /// <param name="gravitationalConstant">
        /// G. Defaults to the SI value; a different value allows tests in normalised units.
        /// </param>
        public GravitySolver(double softeningLength, double gravitationalConstant)
        {
            SofteningLength = softeningLength;
            GravitationalConstant = gravitationalConstant;
        }

        /// <summary>Softening length in metres. Must be finite and zero or greater.</summary>
        public double SofteningLength
        {
            get => _softeningLength;
            set
            {
                if (!(value >= 0.0) || double.IsInfinity(value))
                    throw new ArgumentOutOfRangeException(nameof(value), value, "Softening length must be finite and zero or greater.");
                _softeningLength = value;
                _softeningSquared = value * value;
            }
        }

        public double GravitationalConstant
        {
            get => _gravitationalConstant;
            set
            {
                if (!(value > 0.0) || double.IsInfinity(value))
                    throw new ArgumentOutOfRangeException(nameof(value), value, "G must be positive and finite.");
                _gravitationalConstant = value;
            }
        }

        /// <summary>
        /// Newton's law of universal gravitation: the magnitude of the attractive force, in newtons,
        /// between two point masses separated by <paramref name="distance"/> metres.
        /// This is the exact, unsoftened law.
        /// </summary>
        public double ForceMagnitude(double mass1, double mass2, double distance)
        {
            if (!(mass1 >= 0.0) || double.IsInfinity(mass1))
                throw new ArgumentOutOfRangeException(nameof(mass1), mass1, "Mass must be finite and not negative.");
            if (!(mass2 >= 0.0) || double.IsInfinity(mass2))
                throw new ArgumentOutOfRangeException(nameof(mass2), mass2, "Mass must be finite and not negative.");
            if (!(distance > 0.0) || double.IsInfinity(distance))
                throw new ArgumentOutOfRangeException(nameof(distance), distance, "Distance must be positive and finite.");

            return _gravitationalConstant * mass1 * mass2 / (distance * distance);
        }

        /// <summary>
        /// Acceleration (m/s^2) of a point at <paramref name="targetPosition"/> caused by a mass
        /// <paramref name="sourceMass"/> located at <paramref name="sourcePosition"/>.
        /// Points from the target toward the source. Returns zero if the two coincide and no
        /// softening is set (instead of dividing by zero).
        /// </summary>
        public Vector3d AccelerationFromPoint(Vector3d targetPosition, Vector3d sourcePosition, double sourceMass)
        {
            Vector3d d = sourcePosition - targetPosition;
            double r2 = d.LengthSquared + _softeningSquared;
            if (r2 <= 0.0) return Vector3d.Zero;

            double invR3 = 1.0 / (r2 * Math.Sqrt(r2));
            return d * (_gravitationalConstant * sourceMass * invR3);
        }

        /// <summary>
        /// Gravitational force vector (newtons) acting ON <paramref name="target"/> BECAUSE OF
        /// <paramref name="source"/>. Zero if the source does not exert gravity.
        /// Used for the force-vector display and the information panel.
        /// </summary>
        public Vector3d ForceOn(CelestialBody target, CelestialBody source)
        {
            if (target == null) throw new ArgumentNullException(nameof(target));
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (!source.ExertsGravity) return Vector3d.Zero;

            return AccelerationFromPoint(target.Position, source.Position, source.Mass) * target.Mass;
        }

        /// <summary>
        /// Computes the acceleration of every body from every other body and stores it in
        /// <see cref="CelestialBody.Acceleration"/>. Previous values are overwritten, not accumulated.
        /// Each pair is evaluated once and applied to both bodies (Newton's third law), so the
        /// total of mass x acceleration over all bodies is zero up to rounding, i.e. momentum is conserved.
        /// </summary>
        public void ComputeAccelerations(IReadOnlyList<CelestialBody> bodies)
        {
            if (bodies == null) throw new ArgumentNullException(nameof(bodies));

            int count = bodies.Count;
            for (int i = 0; i < count; i++)
            {
                bodies[i].Acceleration = Vector3d.Zero;
            }

            for (int i = 0; i < count - 1; i++)
            {
                CelestialBody bi = bodies[i];
                for (int j = i + 1; j < count; j++)
                {
                    CelestialBody bj = bodies[j];

                    Vector3d d = bj.Position - bi.Position;
                    double r2 = d.LengthSquared + _softeningSquared;
                    if (r2 <= 0.0) continue; // coincident and unsoftened: no defined direction

                    double k = _gravitationalConstant / (r2 * Math.Sqrt(r2));

                    if (bj.ExertsGravity) bi.Acceleration += d * (k * bj.Mass);
                    if (bi.ExertsGravity) bj.Acceleration -= d * (k * bi.Mass);
                }
            }
        }

        /// <summary>
        /// Acceleration of one body caused by all the others, returned without modifying any body.
        /// </summary>
        public Vector3d ComputeAccelerationOn(IReadOnlyList<CelestialBody> bodies, int index)
        {
            if (bodies == null) throw new ArgumentNullException(nameof(bodies));
            if (index < 0 || index >= bodies.Count) throw new ArgumentOutOfRangeException(nameof(index));

            CelestialBody target = bodies[index];
            Vector3d total = Vector3d.Zero;
            for (int j = 0; j < bodies.Count; j++)
            {
                if (j == index) continue;
                CelestialBody source = bodies[j];
                if (!source.ExertsGravity) continue;
                total += AccelerationFromPoint(target.Position, source.Position, source.Mass);
            }

            return total;
        }

        /// <summary>
        /// Total gravitational potential energy (joules, negative) of the system, using the same
        /// softened potential as the force: U = -G m1 m2 / sqrt(r^2 + eps^2) summed over pairs.
        /// A pair contributes if at least one of its bodies exerts gravity.
        /// </summary>
        public double PotentialEnergy(IReadOnlyList<CelestialBody> bodies)
        {
            if (bodies == null) throw new ArgumentNullException(nameof(bodies));

            double energy = 0.0;
            int count = bodies.Count;
            for (int i = 0; i < count - 1; i++)
            {
                CelestialBody bi = bodies[i];
                for (int j = i + 1; j < count; j++)
                {
                    CelestialBody bj = bodies[j];
                    if (!bi.ExertsGravity && !bj.ExertsGravity) continue;

                    double r2 = (bj.Position - bi.Position).LengthSquared + _softeningSquared;
                    if (r2 <= 0.0) continue;

                    energy -= _gravitationalConstant * bi.Mass * bj.Mass / Math.Sqrt(r2);
                }
            }

            return energy;
        }
    }
}
