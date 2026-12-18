using System;

namespace SolarSystemSimulator.Navigation
{
    /// <summary>
    /// Turns the raw state of one mouse button into "click", "double click" and "drag", so that pressing a button to
    /// rotate the view is not mistaken for selecting a planet.
    ///
    ///   * A CLICK is a press followed by a release that stayed within <see cref="MaxClickMovement"/> pixels of where the
    ///     press began.
    ///   * A DOUBLE CLICK is a click that follows an earlier click within <see cref="DoubleClickSeconds"/> and
    ///     <see cref="DoubleClickDistance"/> pixels. It also counts as a click. The next click after it starts afresh,
    ///     so three quick clicks are a double click followed by a single click, not two double clicks.
    ///   * A DRAG starts as soon as the pointer has moved farther than the click limit while the button is held; a drag never
    ///     becomes a click.
    ///
    /// Call <see cref="Update"/> once per frame. <see cref="Clicked"/> and <see cref="DoubleClicked"/> are true only
    /// for the single update in which the release happened.
    /// </summary>
    public sealed class ClickDetector
    {
        private bool _wasDown;
        private double _pressX;
        private double _pressY;
        private bool _movedTooFar;
        private bool _hasPreviousClick;
        private double _previousClickTime;
        private double _previousClickX;
        private double _previousClickY;

        public ClickDetector(double maxClickMovement = 4.0, double doubleClickSeconds = 0.4, double doubleClickDistance = 6.0)
        {
            if (!(maxClickMovement >= 0.0)) throw new ArgumentOutOfRangeException(nameof(maxClickMovement), "The movement limit cannot be negative.");
            if (!(doubleClickSeconds > 0.0)) throw new ArgumentOutOfRangeException(nameof(doubleClickSeconds), "The double-click time must be positive.");
            if (!(doubleClickDistance >= 0.0)) throw new ArgumentOutOfRangeException(nameof(doubleClickDistance), "The double-click distance cannot be negative.");

            MaxClickMovement = maxClickMovement;
            DoubleClickSeconds = doubleClickSeconds;
            DoubleClickDistance = doubleClickDistance;
        }

        public double MaxClickMovement { get; }
        public double DoubleClickSeconds { get; }
        public double DoubleClickDistance { get; }

        public bool Clicked { get; private set; }
        public bool DoubleClicked { get; private set; }

        /// <summary>True while the button is held and the pointer has moved too far for this to be a click.</summary>
        public bool IsDragging { get; private set; }

        /// <summary>Pointer position of the click reported by <see cref="Clicked"/> (where it was released).</summary>
        public double ClickX { get; private set; }

        public double ClickY { get; private set; }

        /// <param name="isDown">Whether the button is held down now.</param>
        /// <param name="x">Pointer position in pixels.</param>
        /// <param name="y">Pointer position in pixels.</param>
        /// <param name="timeSeconds">Any steadily increasing clock, in seconds.</param>
        public void Update(bool isDown, double x, double y, double timeSeconds)
        {
            Clicked = false;
            DoubleClicked = false;

            if (isDown && !_wasDown)
            {
                _pressX = x;
                _pressY = y;
                _movedTooFar = false;
                IsDragging = false;
            }
            else if (isDown)
            {
                if (!_movedTooFar)
                {
                    double dx = x - _pressX;
                    double dy = y - _pressY;
                    _movedTooFar = Math.Sqrt(dx * dx + dy * dy) > MaxClickMovement;
                }

                IsDragging = _movedTooFar;
            }
            else if (_wasDown)
            {
                if (!_movedTooFar)
                {
                    Clicked = true;
                    ClickX = x;
                    ClickY = y;

                    if (_hasPreviousClick &&
                        timeSeconds - _previousClickTime <= DoubleClickSeconds &&
                        Distance(x, y, _previousClickX, _previousClickY) <= DoubleClickDistance)
                    {
                        DoubleClicked = true;
                        _hasPreviousClick = false;
                    }
                    else
                    {
                        _hasPreviousClick = true;
                        _previousClickTime = timeSeconds;
                        _previousClickX = x;
                        _previousClickY = y;
                    }
                }

                IsDragging = false;
                _movedTooFar = false;
            }

            _wasDown = isDown;
        }

        /// <summary>Forgets a press in progress and any earlier click (for example when the window loses focus).</summary>
        public void Cancel()
        {
            _wasDown = false;
            _movedTooFar = false;
            _hasPreviousClick = false;
            IsDragging = false;
            Clicked = false;
            DoubleClicked = false;
        }

        private static double Distance(double x1, double y1, double x2, double y2)
        {
            double dx = x1 - x2;
            double dy = y1 - y2;
            return Math.Sqrt(dx * dx + dy * dy);
        }
    }
}
