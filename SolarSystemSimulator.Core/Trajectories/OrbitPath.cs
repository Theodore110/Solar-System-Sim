using System;
using SolarSystemSimulator.Physics;

namespace SolarSystemSimulator.Trajectories
{
    /// <summary>
    /// The "osculating" orbit of a body: the exact Kepler ellipse it would follow for ever if, from this instant, only
    /// its parent attracted it. It is computed from the body's CURRENT simulated position and velocity, never from
    /// tabulated elements or an assumed circle, so it changes as the other planets perturb the real orbit, and the
    /// body always sits exactly on it. The difference between this curve and the recorded trail is a direct picture of
    /// those perturbations.
    ///
    /// Method (no angles or reference frame needed): from the relative position r and velocity v,
    ///   h = r x v                          (angular momentum, normal to the orbit plane)
    ///   e = (v x h) / mu - r / |r|         (eccentricity vector, pointing to the closest point)
    ///   a = -mu / (2 (v^2/2 - mu/|r|))     (from the energy, vis-viva)
    /// With P = e / |e| and Q = h / |h| x P the ellipse is  point(E) = a (cos E - |e|) P + b sin E Q,  b = a sqrt(1 - e^2),
    /// where E is the eccentric anomaly. E is found for the body's own position and then advanced in equal steps, so the
    /// polyline starts and ends exactly on the body and runs the way the body is moving.
    /// </summary>
    public static class OrbitPath
    {
        /// <summary>
        /// Writes <paramref name="segments"/> + 1 points of the closed orbit (offsets from the parent, metres) into
        /// <paramref name="output"/>, starting and ending at the body's own position. Returns the number of points
        /// written, or 0 when there is no ellipse to draw (not bound, or moving straight at/away from the parent).
        /// </summary>
        /// <param name="relativePosition">Body position minus parent position (m).</param>
        /// <param name="relativeVelocity">Body velocity minus parent velocity (m/s).</param>
        /// <param name="mu">G x (parent mass + body mass).</param>
        public static int Sample(Vector3d relativePosition, Vector3d relativeVelocity, double mu, int segments, Vector3d[] output)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));
            if (segments < 3) throw new ArgumentOutOfRangeException(nameof(segments), segments, "At least 3 segments are required.");
            if (output.Length < segments + 1) throw new ArgumentException("The output array must hold segments + 1 points.", nameof(output));
            if (!(mu > 0.0)) throw new ArgumentOutOfRangeException(nameof(mu), mu, "mu must be positive.");

            double r = relativePosition.Length;
            if (!(r > 0.0) || !relativePosition.IsFinite || !relativeVelocity.IsFinite) return 0;

            Vector3d h = Vector3d.Cross(relativePosition, relativeVelocity);
            double hLength = h.Length;
            if (!(hLength > 0.0)) return 0;

            double energy = 0.5 * relativeVelocity.LengthSquared - mu / r;
            if (!(energy < 0.0)) return 0; // parabolic or hyperbolic: not a closed curve

            double a = -mu / (2.0 * energy);
            Vector3d eccentricityVector = Vector3d.Cross(relativeVelocity, h) / mu - relativePosition / r;
            double e = eccentricityVector.Length;
            if (e >= 1.0) return 0;

            Vector3d p = e > 1e-9 ? eccentricityVector / e : relativePosition / r; // a circle has no preferred direction
            Vector3d q = Vector3d.Cross(h / hLength, p);
            double b = a * Math.Sqrt(1.0 - e * e);

            double e0 = Math.Atan2(Vector3d.Dot(relativePosition, q) / b, Vector3d.Dot(relativePosition, p) / a + e);
            for (int k = 0; k <= segments; k++)
            {
                double anomaly = e0 + 2.0 * Math.PI * k / segments;
                output[k] = p * (a * (Math.Cos(anomaly) - e)) + q * (b * Math.Sin(anomaly));
            }

            // Close the curve exactly on the starting point.
            output[segments] = output[0];
            return segments + 1;
        }
    }
}
