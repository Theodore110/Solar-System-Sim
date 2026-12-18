using System;
using SolarSystemSimulator.Physics;

namespace SolarSystemSimulator.Navigation
{
    /// <summary>
    /// The brain of the orbit camera: where it looks, how far away it stands, which way it is turned, and how it glides
    /// from one body to the next. It holds only numbers (double precision) and knows nothing about MonoGame, so the
    /// focus, zoom, pan and transition behaviour can be unit-tested. The renderer copies <see cref="Target"/>,
    /// <see cref="Distance"/>, <see cref="Yaw"/> and <see cref="Pitch"/> into its camera every frame.
    ///
    /// FOLLOWING. The camera looks at  (position of the focused body) + (pan offset). The caller passes the focused body's
    /// CURRENT drawn position to <see cref="Update"/> every frame, so a fast-moving moon is followed exactly, with no lag.
    ///
    /// TRANSITIONS. <see cref="FocusOn"/> does not jump. From the current view it glides to the new one over 0.8 to
    /// 2.2 seconds with a "smootherstep" easing (zero speed at both ends). With s the eased progress from 0 to 1:
    ///     target(s)   = start + (focusPosition - start) * s          the END point is the body's position NOW, so
    ///                                                                 a moving body is reached exactly, not chased
    ///     distance(s) = start * (goal / start)^s                      geometric, so zooming feels uniform at every scale
    /// After the transition the target equals the focus position exactly (no lag) and the distance follows the goal with
    /// a frame-rate-independent exponential approach.
    ///
    /// ZOOM changes the GOAL distance (a wheel notch multiplies it by 0.88), so zooming in the middle of a transition
    /// simply changes where the transition ends. The goal is always kept between <see cref="MinDistance"/> and
    /// <see cref="MaxDistance"/>, so the user can zoom closer or farther without losing the selected body.
    ///
    /// PAN moves the look-at point sideways, in the plane of the screen, by an amount that makes the scene follow the
    /// mouse exactly (the point under the cursor stays under the cursor). It is stored relative to the focused body so it
    /// travels with it, and is cleared by <see cref="FocusOn"/> and <see cref="Recentre"/>.
    ///
    /// Everything here is RENDER-space; it cannot affect the physics.
    /// </summary>
    public sealed class CameraRig
    {
        public const double DefaultYaw = 0.6;
        public const double DefaultPitch = 0.45;
        public const double MaxPitchRadians = Math.PI / 2.0 - 0.01;

        /// <summary>Zoom speed: the remaining gap (in log distance) shrinks by a factor e every 1/ZoomRate seconds.</summary>
        public const double ZoomRate = 12.0;

        private const double ZoomFactorPerNotch = 0.88;
        private const double MaxFrameSeconds = 0.1;
        // The scene is about 310 units wide around the origin; panning farther than this from the focused body would let the
        // renderer's far clipping plane (which assumes the target stays inside the scene) cut off parts of the picture.
        private const double MaxPanLength = 400.0;

        private double _yaw;
        private double _pitch;
        private double _distance;
        private double _goalDistance;
        private Vector3d _target;
        private Vector3d _pan;

        private bool _transitioning;
        private double _progress;
        private double _duration;
        private Vector3d _startTarget;
        private double _startDistance;
        private double _startYaw;
        private double _startPitch;
        private bool _resetOrientation;

        public CameraRig()
        {
            MinDistance = 0.02;
            MaxDistance = 1200.0;
            _yaw = DefaultYaw;
            _pitch = DefaultPitch;
            _distance = 90.0;
            _goalDistance = 90.0;
            _target = Vector3d.Zero;
            FocusIndex = 0;
        }

        /// <summary>Where the camera looks right now (render space, double precision).</summary>
        public Vector3d Target => _target;

        /// <summary>How far the camera stands from <see cref="Target"/> right now.</summary>
        public double Distance => _distance;

        /// <summary>The distance the camera is heading for.</summary>
        public double GoalDistance => _goalDistance;

        /// <summary>Rotation about the vertical axis, radians in (-pi, pi].</summary>
        public double Yaw => _yaw;

        /// <summary>Elevation above the ecliptic plane, radians, kept just short of straight up or down.</summary>
        public double Pitch => _pitch;

        /// <summary>The body (index in the physics world) the camera follows.</summary>
        public int FocusIndex { get; private set; }

        /// <summary>Sideways offset of the look-at point from the focused body, render space.</summary>
        public Vector3d Pan => _pan;

        public bool IsTransitioning => _transitioning;

        public double MinDistance { get; private set; }

        public double MaxDistance { get; private set; }

        /// <summary>
        /// Starts gliding to a body. <paramref name="goalDistance"/> is the distance to end at; the distance limits are set
        /// for this body so the camera cannot be zoomed into it. Any pan is cleared. With
        /// <paramref name="resetOrientation"/> the viewing angle also glides back to the default one.
        /// </summary>
        public void FocusOn(int bodyIndex, double goalDistance, double minDistance, double maxDistance, bool resetOrientation = false)
        {
            if (bodyIndex < 0) throw new ArgumentOutOfRangeException(nameof(bodyIndex), "A body index cannot be negative.");
            if (!(minDistance > 0.0)) throw new ArgumentOutOfRangeException(nameof(minDistance), "The minimum distance must be positive.");
            if (!(maxDistance > minDistance)) throw new ArgumentOutOfRangeException(nameof(maxDistance), "The maximum distance must be larger than the minimum.");
            if (!(goalDistance > 0.0) || double.IsInfinity(goalDistance)) throw new ArgumentOutOfRangeException(nameof(goalDistance), "The distance must be positive and finite.");

            FocusIndex = bodyIndex;
            MinDistance = minDistance;
            MaxDistance = maxDistance;
            _goalDistance = Clamp(goalDistance, MinDistance, MaxDistance);
            _distance = Clamp(_distance, MinDistance, MaxDistance);
            _pan = Vector3d.Zero;
            _resetOrientation = resetOrientation;

            BeginTransition();
        }

        /// <summary>Glides back to the middle of the focused body, removing any pan; the distance stays as it is.</summary>
        public void Recentre()
        {
            _pan = Vector3d.Zero;
            _resetOrientation = false;
            BeginTransition();
        }

        /// <summary>Advances the camera by <paramref name="seconds"/> of REAL time (not simulated time).</summary>
        /// <param name="focusPosition">Where the focused body is drawn right now, render space.</param>
        public void Update(double seconds, Vector3d focusPosition)
        {
            if (!focusPosition.IsFinite) return;
            if (!(seconds > 0.0)) seconds = 0.0;
            seconds = Math.Min(seconds, MaxFrameSeconds);

            if (_transitioning)
            {
                _progress += seconds / _duration;
                if (_progress >= 1.0)
                {
                    _progress = 1.0;
                    _transitioning = false;
                }

                double s = Smootherstep(_progress);
                _target = _startTarget + ((focusPosition + _pan) - _startTarget) * s;
                _distance = Clamp(Math.Exp(Math.Log(_startDistance) + (Math.Log(_goalDistance) - Math.Log(_startDistance)) * s), MinDistance, MaxDistance);

                if (_resetOrientation)
                {
                    _yaw = WrapAngle(_startYaw + ShortestAngle(_startYaw, DefaultYaw) * s);
                    _pitch = _startPitch + (DefaultPitch - _startPitch) * s;
                }

                if (!_transitioning) _distance = _goalDistance;
                return;
            }

            _target = focusPosition + _pan;

            double gap = Math.Log(_distance) - Math.Log(_goalDistance);
            _distance = Clamp(Math.Exp(Math.Log(_goalDistance) + gap * Math.Exp(-ZoomRate * seconds)), MinDistance, MaxDistance);
        }

        /// <summary>Wheel zoom: positive notches move the camera closer (each notch multiplies the distance by 0.88).</summary>
        public void Zoom(double notches)
        {
            if (double.IsNaN(notches) || double.IsInfinity(notches)) return;
            _goalDistance = Clamp(_goalDistance * Math.Pow(ZoomFactorPerNotch, notches), MinDistance, MaxDistance);
        }

        /// <summary>Turns the view around the target. Pitch is limited to just under +/-90 degrees.</summary>
        public void Rotate(double deltaYaw, double deltaPitch)
        {
            if (!IsFinite(deltaYaw) || !IsFinite(deltaPitch)) return;
            _yaw = WrapAngle(_yaw + deltaYaw);
            _pitch = Clamp(_pitch + deltaPitch, -MaxPitchRadians, MaxPitchRadians);
        }

        /// <summary>
        /// Drags the scene with the mouse: moving the mouse <paramref name="deltaPixelsX"/> to the right and
        /// <paramref name="deltaPixelsY"/> down (pixel coordinates) moves the scene by the same number of pixels on the
        /// plane through the target, so the point under the cursor stays under the cursor.
        /// </summary>
        public void PanByPixels(double deltaPixelsX, double deltaPixelsY, double viewportHeightPixels, double fieldOfViewRadians)
        {
            if (!IsFinite(deltaPixelsX) || !IsFinite(deltaPixelsY)) return;
            if (!(viewportHeightPixels > 0.0) || !(fieldOfViewRadians > 0.0 && fieldOfViewRadians < Math.PI)) return;

            double unitsPerPixel = 2.0 * Math.Tan(fieldOfViewRadians / 2.0) * _distance / viewportHeightPixels;
            GetScreenAxes(out Vector3d right, out Vector3d up);

            // The scene follows the mouse, so the look-at point moves the opposite way.
            _pan = _pan + (up * deltaPixelsY - right * deltaPixelsX) * unitsPerPixel;
            if (_pan.Length > MaxPanLength) _pan = _pan.Normalized() * MaxPanLength;
        }

        /// <summary>The camera's position relative to its target (render space).</summary>
        public Vector3d OffsetFromTarget
        {
            get
            {
                double cosPitch = Math.Cos(_pitch);
                return new Vector3d(cosPitch * Math.Sin(_yaw), Math.Sin(_pitch), cosPitch * Math.Cos(_yaw)) * _distance;
            }
        }

        /// <summary>The camera's right and up directions as seen on the screen (unit vectors, render space).</summary>
        public void GetScreenAxes(out Vector3d right, out Vector3d up)
        {
            Vector3d forward = (-OffsetFromTarget).Normalized();
            Vector3d r = Vector3d.Cross(forward, Vector3d.UnitY);
            if (r.Length < 1e-9) r = Vector3d.UnitX;
            right = r.Normalized();
            up = Vector3d.Cross(right, forward);
        }

        private void BeginTransition()
        {
            _transitioning = true;
            _progress = 0.0;
            _startTarget = _target;
            _startDistance = _distance;
            _startYaw = _yaw;
            _startPitch = _pitch;

            // Longer trips (in zoom) take a little longer: 0.8 s plus 0.5 s per factor of ten, at most 2.2 s.
            double decades = Math.Abs(Math.Log10(_goalDistance / _startDistance));
            _duration = Math.Min(2.2, 0.8 + 0.5 * decades);
        }

        private static double Smootherstep(double t)
        {
            t = Clamp(t, 0.0, 1.0);
            return t * t * t * (t * (t * 6.0 - 15.0) + 10.0);
        }

        private static double WrapAngle(double angle)
        {
            while (angle > Math.PI) angle -= 2.0 * Math.PI;
            while (angle <= -Math.PI) angle += 2.0 * Math.PI;
            return angle;
        }

        private static double ShortestAngle(double from, double to)
        {
            return WrapAngle(to - from);
        }

        private static double Clamp(double value, double min, double max)
        {
            return value < min ? min : (value > max ? max : value);
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
