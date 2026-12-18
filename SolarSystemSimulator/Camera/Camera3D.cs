using System;
using Microsoft.Xna.Framework;
using SolarSystemSimulator.Physics;

namespace SolarSystemSimulator.Camera
{
    /// <summary>
    /// An orbit camera: it sits on a sphere of radius <see cref="Distance"/> around
    /// <see cref="Target"/> and always looks at the target.
    ///
    /// Position on the sphere (right-handed, Y up, camera looks down -Z when yaw = 0):
    ///   offset = Distance * ( cos(pitch)*sin(yaw), sin(pitch), cos(pitch)*cos(yaw) )
    ///
    /// CAMERA-RELATIVE RENDERING. The scene is about 600 render units wide, yet the camera must be able to stand
    /// 0.03 units from a tiny moon. A 32-bit float has only about 7 significant digits, so a moon drawn 300 units
    /// from the origin would wobble visibly. Instead the camera keeps its target in DOUBLE precision
    /// (<see cref="Target"/>) and every renderer draws each object at (its position - Target), converted to float
    /// only after the subtraction, so the numbers the GPU sees are always small. <see cref="View"/> is therefore the
    /// view matrix for a scene whose origin is the target, and must only be combined with positions made that way.
    ///
    /// All values are RENDER-space values (see VisualizationScale in the core library); nothing here can affect
    /// the simulation.
    /// </summary>
    public sealed class Camera3D
    {
        // Pitch is clamped just short of straight up/down to avoid a degenerate view matrix.
        private const float MaxPitchRadians = MathHelper.PiOver2 - 0.01f;

        private float _yaw;
        private float _pitch;
        private float _distance;

        public Camera3D()
        {
            FieldOfView = MathHelper.ToRadians(45f);
            AspectRatio = 16f / 9f;
            MinDistance = 0.02f;
            MaxDistance = 1200f;
            SceneRadius = 400f;
            Reset();
        }

        /// <summary>Point the camera orbits around and looks at, in render space (double precision).</summary>
        public Vector3d Target { get; set; }

        /// <summary>Rotation around the vertical (Y) axis, in radians.</summary>
        public float Yaw
        {
            get => _yaw;
            set => _yaw = MathHelper.WrapAngle(value);
        }

        /// <summary>Elevation above the horizontal plane, in radians (clamped).</summary>
        public float Pitch
        {
            get => _pitch;
            set => _pitch = MathHelper.Clamp(value, -MaxPitchRadians, MaxPitchRadians);
        }

        /// <summary>Distance from the target (clamped between MinDistance and MaxDistance).</summary>
        public float Distance
        {
            get => _distance;
            set => _distance = MathHelper.Clamp(value, MinDistance, MaxDistance);
        }

        public float MinDistance { get; set; }
        public float MaxDistance { get; set; }

        public float FieldOfView { get; set; }
        public float AspectRatio { get; set; }

        /// <summary>Radius in render units of the region that contains everything drawn (Neptune is about 310 units out).</summary>
        public float SceneRadius { get; set; }

        /// <summary>
        /// Near clipping distance, always 2% of the distance to the target so that depth precision stays good whether
        /// the camera is 1,000 units away or 0.05 units from a moon.
        /// </summary>
        public float NearPlane => Math.Max(0.0004f, _distance * 0.02f);

        /// <summary>Far clipping distance: far enough to reach the far side of the scene from the camera.</summary>
        public float FarPlane => (_distance + 2f * SceneRadius) * 1.05f;

        /// <summary>Camera position relative to the target (the camera-relative position, in float).</summary>
        public Vector3 Offset
        {
            get
            {
                float cosPitch = (float)Math.Cos(_pitch);
                var direction = new Vector3(
                    cosPitch * (float)Math.Sin(_yaw),
                    (float)Math.Sin(_pitch),
                    cosPitch * (float)Math.Cos(_yaw));
                return direction * _distance;
            }
        }

        /// <summary>Camera position in render space (double precision).</summary>
        public Vector3d Position
        {
            get
            {
                Vector3 offset = Offset;
                return Target + new Vector3d(offset.X, offset.Y, offset.Z);
            }
        }

        /// <summary>View matrix for CAMERA-RELATIVE coordinates: the target is the origin (see the class summary).</summary>
        public Matrix View => Matrix.CreateLookAt(Offset, Vector3.Zero, Vector3.Up);

        public Matrix Projection =>
            Matrix.CreatePerspectiveFieldOfView(FieldOfView, AspectRatio, NearPlane, FarPlane);

        /// <summary>Converts a render-space position to the camera-relative float position the GPU uses.</summary>
        public Vector3 ToCameraRelative(Vector3d renderPosition)
        {
            Vector3d relative = renderPosition - Target;
            return new Vector3((float)relative.X, (float)relative.Y, (float)relative.Z);
        }

        /// <summary>Orbit around the target by the given angle deltas (radians).</summary>
        public void Rotate(float deltaYaw, float deltaPitch)
        {
            Yaw = _yaw + deltaYaw;
            Pitch = _pitch + deltaPitch;
        }

        /// <summary>Multiply the distance by <paramref name="factor"/> (&lt; 1 zooms in, &gt; 1 zooms out).</summary>
        public void Zoom(float factor)
        {
            Distance = _distance * factor;
        }

        /// <summary>Return to the default view: the Sun and the inner solar system from above and to the side.</summary>
        public void Reset()
        {
            Target = Vector3d.Zero;
            _yaw = 0.6f;
            _pitch = 0.45f;
            _distance = 90f;
        }
    }
}
