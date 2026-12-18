using System.Collections.Generic;
using SolarSystemSimulator.CelestialBodies;

namespace SolarSystemSimulator.Physics
{
    /// <summary>
    /// Explicit (forward) Euler: x += v dt, v += a dt. First-order accurate and NOT symplectic:
    /// on a bound orbit it gains energy every step and the orbit spirals outward.
    ///
    /// It is included ONLY as a reference scheme for the orbit-verification mode and the tests,
    /// to show what numerical error looks like. Never use it for the simulation itself.
    /// </summary>
    public sealed class ExplicitEulerIntegrator : IIntegrator
    {
        public string Name => "Explicit Euler (reference only)";

        public void Invalidate()
        {
            // Stateless: accelerations are recomputed at the start of every step.
        }

        public void Step(IReadOnlyList<CelestialBody> bodies, GravitySolver solver, double timeStep)
        {
            IntegratorGuard.Validate(bodies, solver, timeStep);

            solver.ComputeAccelerations(bodies);

            for (int i = 0; i < bodies.Count; i++)
            {
                CelestialBody body = bodies[i];
                body.Position = body.Position + body.Velocity * timeStep;
                body.Velocity = body.Velocity + body.Acceleration * timeStep;
            }
        }
    }
}
