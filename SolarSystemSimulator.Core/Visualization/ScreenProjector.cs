using System;
using SolarSystemSimulator.Physics;

namespace SolarSystemSimulator.Visualization
{
    /// <summary>
    /// Maps points of the (camera-relative) scene to pixel positions on the screen, in double precision. It follows the
    /// same convention as the renderer's look-at and perspective matrices: the camera stands at
    /// <c>cameraOffset</c> from the target, looks at the target, with ecliptic north (+Y) as "up".
    ///
    /// For a point P the camera's right/up/forward unit vectors give its position in the camera's own frame:
    ///   x = (P - C) . right,  y = (P - C) . up,  z = (P - C) . forward   (z is the distance in front of the camera)
    /// and with t = tan(fieldOfView / 2) the screen position is
    ///   u = x / (z t aspect),  v = y / (z t)                    (both -1 .. 1 across the screen)
    ///   pixelX = (u + 1) / 2 x width,   pixelY = (1 - v) / 2 x height       (pixel Y grows downwards)
    /// A point at or behind the camera (z &lt;= 0) has no screen position.
    /// </summary>
    public sealed class ScreenProjector
    {
        private readonly Vector3d _camera;
        private readonly Vector3d _right;
        private readonly Vector3d _up;
        private readonly Vector3d _forward;
        private readonly double _tanHalfFov;
        private readonly double _aspect;

        public ScreenProjector(Vector3d cameraOffsetFromTarget, double fieldOfViewRadians, double aspectRatio, double widthPixels, double heightPixels)
        {
            if (!cameraOffsetFromTarget.IsFinite || !(cameraOffsetFromTarget.Length > 0.0))
                throw new ArgumentException("The camera must be away from its target.", nameof(cameraOffsetFromTarget));
            if (!(fieldOfViewRadians > 0.0 && fieldOfViewRadians < Math.PI)) throw new ArgumentOutOfRangeException(nameof(fieldOfViewRadians), "The field of view must be between 0 and 180 degrees.");
            if (!(aspectRatio > 0.0)) throw new ArgumentOutOfRangeException(nameof(aspectRatio), "The aspect ratio must be positive.");
            if (!(widthPixels > 0.0) || !(heightPixels > 0.0)) throw new ArgumentOutOfRangeException(nameof(widthPixels), "The screen needs a positive size.");

            _camera = cameraOffsetFromTarget;
            _forward = (-cameraOffsetFromTarget).Normalized();
            Vector3d right = Vector3d.Cross(_forward, Vector3d.UnitY);
            if (right.Length < 1e-9) right = Vector3d.UnitX; // looking straight up or down
            _right = right.Normalized();
            _up = Vector3d.Cross(_right, _forward);
            _tanHalfFov = Math.Tan(fieldOfViewRadians / 2.0);
            _aspect = aspectRatio;
            Width = widthPixels;
            Height = heightPixels;
        }

        public double Width { get; }

        public double Height { get; }

        /// <summary>
        /// Pixel position and distance in front of the camera of a point given relative to the camera's TARGET.
        /// Returns false if the point is at or behind the camera. The result may lie outside the screen.
        /// </summary>
        public bool TryProject(Vector3d pointRelativeToTarget, out double pixelX, out double pixelY, out double depth)
        {
            Vector3d v = pointRelativeToTarget - _camera;
            depth = Vector3d.Dot(v, _forward);
            pixelX = 0.0;
            pixelY = 0.0;
            if (!(depth > 1e-12)) return false;

            double u = Vector3d.Dot(v, _right) / (depth * _tanHalfFov * _aspect);
            double w = Vector3d.Dot(v, _up) / (depth * _tanHalfFov);
            pixelX = (u + 1.0) * 0.5 * Width;
            pixelY = (1.0 - w) * 0.5 * Height;
            return true;
        }

        /// <summary>How many pixels a length of one render unit spans at the given distance in front of the camera.</summary>
        public double PixelsPerUnit(double depth)
        {
            if (!(depth > 0.0)) return 0.0;
            return Height / (2.0 * depth * _tanHalfFov);
        }

        /// <summary>Whether a pixel position is on the screen, with an optional margin (pixels) that widens it.</summary>
        public bool IsOnScreen(double pixelX, double pixelY, double margin = 0.0)
        {
            return pixelX >= -margin && pixelX <= Width + margin && pixelY >= -margin && pixelY <= Height + margin;
        }
    }
}
