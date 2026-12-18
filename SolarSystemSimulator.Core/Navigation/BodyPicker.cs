using System;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Visualization;

namespace SolarSystemSimulator.Navigation
{
    /// <summary>
    /// Finds which body the mouse is pointing at.
    ///
    /// Each candidate is projected to the screen (<see cref="ScreenProjector"/>) and its drawn radius converted to pixels.
    /// A body is hit when the pointer is within that radius, but never less than <c>minimumPickRadiusPixels</c>, so a
    /// moon that is only two pixels across can still be clicked. When several bodies are hit:
    ///   1. a body whose real drawn disc contains the pointer beats one that was only reached through the minimum radius;
    ///   2. among the real hits, the one nearest the camera wins (it is in front);
    ///   3. among the padded hits, the one whose centre is nearest the pointer wins.
    /// Bodies marked not pickable (hidden by isolation, or moons whose detail is not shown) are ignored.
    /// </summary>
    public static class BodyPicker
    {
        public const double DefaultMinimumPickRadiusPixels = 12.0;

        /// <param name="projector">Projection for the current camera.</param>
        /// <param name="relativePositions">Drawn position of each body relative to the camera target (render space).</param>
        /// <param name="radii">Drawn radius of each body (render units).</param>
        /// <param name="pickable">Which bodies may be picked.</param>
        /// <returns>The index of the picked body, or -1 if the pointer is over none.</returns>
        public static int Pick(
            ScreenProjector projector,
            Vector3d[] relativePositions,
            double[] radii,
            bool[] pickable,
            double pixelX,
            double pixelY,
            double minimumPickRadiusPixels = DefaultMinimumPickRadiusPixels)
        {
            if (projector == null) throw new ArgumentNullException(nameof(projector));
            if (relativePositions == null) throw new ArgumentNullException(nameof(relativePositions));
            if (radii == null) throw new ArgumentNullException(nameof(radii));
            if (pickable == null) throw new ArgumentNullException(nameof(pickable));
            if (radii.Length != relativePositions.Length || pickable.Length != relativePositions.Length)
                throw new ArgumentException("The position, radius and pickable arrays must have the same length.");
            if (!(minimumPickRadiusPixels >= 0.0)) throw new ArgumentOutOfRangeException(nameof(minimumPickRadiusPixels), "The pick radius cannot be negative.");

            int best = -1;
            bool bestIsRealHit = false;
            double bestKey = double.MaxValue;

            for (int i = 0; i < relativePositions.Length; i++)
            {
                if (!pickable[i]) continue;
                if (!projector.TryProject(relativePositions[i], out double x, out double y, out double depth)) continue;

                double dx = pixelX - x;
                double dy = pixelY - y;
                double distance = Math.Sqrt(dx * dx + dy * dy);
                double radiusPixels = radii[i] * projector.PixelsPerUnit(depth);
                double reach = Math.Max(radiusPixels, minimumPickRadiusPixels);
                if (distance > reach) continue;

                bool realHit = distance <= radiusPixels;
                double key = realHit ? depth : distance;

                bool better = best < 0 ||
                              (realHit && !bestIsRealHit) ||
                              (realHit == bestIsRealHit && key < bestKey);
                if (better)
                {
                    best = i;
                    bestIsRealHit = realHit;
                    bestKey = key;
                }
            }

            return best;
        }
    }
}
