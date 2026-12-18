using System;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using SolarSystemSimulator.Navigation;

namespace SolarSystemSimulator.Camera
{
    /// <summary>
    /// Reads the mouse and reports what the user did this frame. It does not move the camera: the decisions (rotate,
    /// pan, zoom, select) are made by the game using the tested <see cref="CameraRig"/>, <see cref="BodyPicker"/>
    /// and <see cref="ClickDetector"/>.
    ///
    ///   left button, dragged          rotate the view          (<see cref="RotateYaw"/>, <see cref="RotatePitch"/>)
    ///   left button, pressed + released in place   a click       (<see cref="Clicked"/>); twice quickly: <see cref="DoubleClicked"/>
    ///   right or middle button, dragged            pan          (<see cref="PanDeltaX"/>, <see cref="PanDeltaY"/>, in pixels)
    ///   wheel                                      zoom         (<see cref="WheelNotches"/>, positive = zoom in)
    ///
    /// All outputs describe the CURRENT frame only. Nothing is reported while the window is not active, a press that
    /// starts outside the window is ignored, and the wheel is ignored while the pointer is outside.
    ///
    /// User-interface panels. <see cref="IsPointerOverUi"/> tells the controller where the panels are. A mouse press that
    /// BEGINS over a panel belongs to the panel until every button is released: it is reported as <see cref="UiPressed"/>
    /// (once, at the moment of the press) and never rotates, pans or selects anything in the 3D view. The wheel does not zoom
    /// while the pointer is over a panel, and <see cref="MouseOverUi"/> lets the game suppress hover highlighting there.
    /// A drag that began in the 3D view carries on normally if the pointer crosses a panel.
    /// </summary>
    public sealed class CameraController
    {
        private const double RotateRadiansPerPixel = 0.005;
        private const double WheelUnitsPerNotch = 120.0;

        private readonly ClickDetector _left = new ClickDetector();
        private MouseState _previous;
        private bool _pressBelongsToUi;

        public CameraController()
        {
            _previous = Mouse.GetState();
        }

        /// <summary>
        /// Asked with a pixel position: is there a user-interface panel there? Set by the game; when null, nothing is a panel.
        /// </summary>
        public Func<int, int, bool> IsPointerOverUi { get; set; }

        public int MouseX { get; private set; }
        public int MouseY { get; private set; }

        /// <summary>True while the pointer is over a user-interface panel.</summary>
        public bool MouseOverUi { get; private set; }

        /// <summary>True for the one frame in which the left button went down over a panel.</summary>
        public bool UiPressed { get; private set; }

        public int UiPressX { get; private set; }
        public int UiPressY { get; private set; }

        /// <summary>Whether the pointer is inside the drawing area of the window.</summary>
        public bool MouseInside { get; private set; }

        /// <summary>Change of yaw (radians) requested by a left-button drag this frame.</summary>
        public double RotateYaw { get; private set; }

        /// <summary>Change of pitch (radians) requested by a left-button drag this frame.</summary>
        public double RotatePitch { get; private set; }

        /// <summary>Pointer movement in pixels this frame while the right or middle button is held.</summary>
        public double PanDeltaX { get; private set; }

        public double PanDeltaY { get; private set; }

        /// <summary>Wheel notches this frame; positive means zoom in.</summary>
        public double WheelNotches { get; private set; }

        public bool Clicked { get; private set; }
        public bool DoubleClicked { get; private set; }
        public int ClickX { get; private set; }
        public int ClickY { get; private set; }

        /// <summary>True while a rotate or pan drag is in progress (used to stop hover highlighting).</summary>
        public bool IsDragging { get; private set; }

        /// <param name="isWindowActive">False while the window is unfocused, so stray input is ignored.</param>
        /// <param name="viewport">The drawing area, to tell whether the pointer is inside it.</param>
        /// <param name="timeSeconds">A steadily increasing clock (used to recognise double clicks).</param>
        public void Update(bool isWindowActive, Viewport viewport, double timeSeconds)
        {
            MouseState mouse = Mouse.GetState();

            RotateYaw = 0.0;
            RotatePitch = 0.0;
            PanDeltaX = 0.0;
            PanDeltaY = 0.0;
            WheelNotches = 0.0;
            Clicked = false;
            DoubleClicked = false;
            IsDragging = false;
            UiPressed = false;

            MouseX = mouse.X;
            MouseY = mouse.Y;
            MouseInside = mouse.X >= 0 && mouse.Y >= 0 && mouse.X < viewport.Width && mouse.Y < viewport.Height;
            MouseOverUi = MouseInside && IsPointerOverUi != null && IsPointerOverUi(mouse.X, mouse.Y);

            if (!isWindowActive)
            {
                _left.Cancel();
                _pressBelongsToUi = false;
                _previous = mouse;
                return;
            }

            // Who owns a press is decided at the moment it begins and lasts until all buttons are up.
            bool anyPrevious = _previous.LeftButton == ButtonState.Pressed || _previous.RightButton == ButtonState.Pressed || _previous.MiddleButton == ButtonState.Pressed;
            bool anyNow = mouse.LeftButton == ButtonState.Pressed || mouse.RightButton == ButtonState.Pressed || mouse.MiddleButton == ButtonState.Pressed;
            if (!anyPrevious && anyNow) _pressBelongsToUi = MouseOverUi;
            if (!anyNow) _pressBelongsToUi = false;

            if (_pressBelongsToUi && mouse.LeftButton == ButtonState.Pressed && _previous.LeftButton == ButtonState.Released)
            {
                UiPressed = true;
                UiPressX = mouse.X;
                UiPressY = mouse.Y;
            }

            double dx = mouse.X - _previous.X;
            double dy = mouse.Y - _previous.Y;

            // Left button: rotate when dragged, select when clicked. A press only counts if it began inside the window
            // (or was already in progress).
            bool previousLeft = _previous.LeftButton == ButtonState.Pressed;
            bool leftDown = !_pressBelongsToUi && mouse.LeftButton == ButtonState.Pressed && (MouseInside || previousLeft);
            _left.Update(leftDown, mouse.X, mouse.Y, timeSeconds);

            if (_left.IsDragging && previousLeft)
            {
                RotateYaw = -dx * RotateRadiansPerPixel;
                RotatePitch = dy * RotateRadiansPerPixel;
            }

            Clicked = _left.Clicked;
            DoubleClicked = _left.DoubleClicked;
            ClickX = (int)_left.ClickX;
            ClickY = (int)_left.ClickY;

            // Right or middle button: pan.
            bool previousPan = _previous.RightButton == ButtonState.Pressed || _previous.MiddleButton == ButtonState.Pressed;
            bool panDown = !_pressBelongsToUi && (mouse.RightButton == ButtonState.Pressed || mouse.MiddleButton == ButtonState.Pressed) && (MouseInside || previousPan);
            if (panDown && previousPan)
            {
                PanDeltaX = dx;
                PanDeltaY = dy;
            }

            IsDragging = _left.IsDragging || panDown;

            if (MouseInside && !MouseOverUi)
            {
                WheelNotches = (mouse.ScrollWheelValue - _previous.ScrollWheelValue) / WheelUnitsPerNotch;
            }

            _previous = mouse;
        }
    }
}
