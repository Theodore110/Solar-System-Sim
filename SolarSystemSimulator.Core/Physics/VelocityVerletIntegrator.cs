using System;
using System.Collections.Generic;
using SolarSystemSimulator.CelestialBodies;

namespace SolarSystemSimulator.Physics
{
    /// <summary>
    /// Velocity Verlet (kick-drift-kick leapfrog):
    ///
    ///     x(t+dt) = x(t) + v(t) dt + 1/2 a(t) dt^2
    ///     a(t+dt) = a( x(t+dt) )
    ///     v(t+dt) = v(t) + 1/2 ( a(t) + a(t+dt) ) dt
    ///
    /// Why this scheme for orbits:
    ///  - Second-order accurate: halving dt cuts the error by about 4.
    ///  - Symplectic and time-reversible: energy does not drift steadily; it oscillates within a
    ///    small bounded band, so orbits stay closed over thousands of revolutions (explicit Euler
    ///    spirals outward instead).
    ///  - Angular momentum is conserved to rounding error for central forces, because the kick
    ///    changes velocity only along the line to the source and the drift keeps r x v unchanged.
    ///  - One force evaluation per step: the accelerations computed at the end of a step are
    ///    reused at the start of the next one.
    ///
    /// The cache means external changes to positions must be followed by <see cref="Invalidate"/>.
    /// </summary>
    public sealed class VelocityVerletIntegrator : IIntegrator
    {
        private Vector3d[] _previousAcceleration = new Vector3d[0];
        private bool _primed;
        private int _primedCount;

        public string Name => "Velocity Verlet";

        public void Invalidate()
        {
            _primed = false;
        }

        public void Step(IReadOnlyList<CelestialBody> bodies, GravitySolver solver, double timeStep)
        {
            IntegratorGuard.Validate(bodies, solver, timeStep);

            int count = bodies.Count;
            if (_previousAcceleration.Length != count)
            {
                _previousAcceleration = new Vector3d[count]; // only when the body count changes
            }

            if (!_primed || _primedCount != count)
            {
                solver.ComputeAccelerations(bodies);
                _primed = true;
                _primedCount = count;
            }

            double halfStepSquared = 0.5 * timeStep * timeStep;
            double halfStep = 0.5 * timeStep;

            for (int i = 0; i < count; i++)
            {
                CelestialBody body = bodies[i];
                _previousAcceleration[i] = body.Acceleration;
                body.Position = body.Position + body.Velocity * timeStep + body.Acceleration * halfStepSquared;
            }

            solver.ComputeAccelerations(bodies);

            for (int i = 0; i < count; i++)
            {
                CelestialBody body = bodies[i];
                body.Velocity = body.Velocity + (_previousAcceleration[i] + body.Acceleration) * halfStep;
            }
        }
    }
}
