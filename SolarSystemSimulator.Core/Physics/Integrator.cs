using System;
using System.Collections.Generic;
using SolarSystemSimulator.CelestialBodies;

namespace SolarSystemSimulator.Physics
{
    /// <summary>
    /// A time-stepping scheme that advances positions and velocities under the forces supplied
    /// by a <see cref="GravitySolver"/>. Integrators are interchangeable so a simulation can be
    /// compared against a reference scheme to expose numerical error.
    /// </summary>
    public interface IIntegrator
    {
        string Name { get; }

        /// <summary>
        /// Advances every body by <paramref name="timeStep"/> seconds. A negative step runs time backwards.
        /// </summary>
        void Step(IReadOnlyList<CelestialBody> bodies, GravitySolver solver, double timeStep);

        /// <summary>
        /// Discards any cached accelerations. Call after changing body positions, the body list or
        /// the solver settings from outside the integrator (reset, teleport, new softening).
        /// </summary>
        void Invalidate();
    }

    internal static class IntegratorGuard
    {
        public static void Validate(IReadOnlyList<CelestialBody> bodies, GravitySolver solver, double timeStep)
        {
            if (bodies == null) throw new ArgumentNullException(nameof(bodies));
            if (solver == null) throw new ArgumentNullException(nameof(solver));
            if (double.IsNaN(timeStep) || double.IsInfinity(timeStep) || timeStep == 0.0)
                throw new ArgumentOutOfRangeException(nameof(timeStep), timeStep, "Time step must be finite and non-zero.");
        }
    }
}
