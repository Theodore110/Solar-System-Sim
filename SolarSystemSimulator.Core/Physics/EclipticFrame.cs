using System;

namespace SolarSystemSimulator.Physics
{
    /// <summary>
    /// Converts between the standard astronomical ecliptic frame and the simulation frame.
    ///
    /// Standard ecliptic frame (what published orbital elements use): x toward the J2000 vernal
    /// equinox, y 90 degrees east along the ecliptic, z toward ecliptic north.
    ///
    /// Simulation frame (what the renderer and physics use): Y is "up" (ecliptic north), and the
    /// ecliptic plane is X-Z. The mapping is a proper rotation (no mirroring):
    ///
    ///     X = x,   Y = z,   Z = -y
    ///
    /// so a counter-clockwise orbit seen from ecliptic north keeps its angular momentum along +Y.
    /// </summary>
    public static class EclipticFrame
    {
        public static Vector3d ToSimulation(double x, double y, double z)
        {
            return new Vector3d(x, z, -y);
        }

        public static Vector3d ToSimulation(Vector3d ecliptic)
        {
            return new Vector3d(ecliptic.X, ecliptic.Z, -ecliptic.Y);
        }

        public static Vector3d ToEcliptic(Vector3d simulation)
        {
            return new Vector3d(simulation.X, -simulation.Z, simulation.Y);
        }

        /// <summary>
        /// Ecliptic longitude, in radians in [0, 2 pi), of a position offset given in simulation
        /// coordinates. It increases in the direction planets travel.
        /// </summary>
        public static double EclipticLongitude(Vector3d simulationOffset)
        {
            return NormalizeAngle(Math.Atan2(-simulationOffset.Z, simulationOffset.X));
        }

        /// <summary>
        /// Rotates a simulation-frame vector about the +Z axis by <paramref name="angleRadians"/> (right-handed).
        /// Used to tilt a reference plane: rotating by -t carries the +Y axis onto (sin t, cos t, 0), which is how
        /// <see cref="SolarSystemSimulator.CelestialBodies.CelestialBody.RotationAxis"/> is defined for a tilt t.
        /// </summary>
        public static Vector3d RotateAboutSimulationZ(Vector3d v, double angleRadians)
        {
            double c = Math.Cos(angleRadians);
            double s = Math.Sin(angleRadians);
            return new Vector3d(v.X * c - v.Y * s, v.X * s + v.Y * c, v.Z);
        }

        /// <summary>Wraps an angle into [0, 2 pi).</summary>
        public static double NormalizeAngle(double radians)
        {
            double twoPi = 2.0 * Math.PI;
            double wrapped = radians % twoPi;
            if (wrapped < 0.0) wrapped += twoPi;
            return wrapped;
        }
    }
}
