using System;
using System.Collections.Generic;
using SolarSystemSimulator.Simulation;
using SolarSystemSimulator.Visualization;

namespace SolarSystemSimulator.UserInterface
{
    /// <summary>Everything the control panel can do. The game turns a click on a button into the matching action.</summary>
    public enum ControlId
    {
        None,
        Start, Pause, Resume,
        Step, Reset, Restart,
        Slower, CustomSpeed, Faster,
        Preset1Second, Preset1Minute, Preset1Hour, Preset1Day, Preset1Month, Preset1Year,
        ToggleOrbits, ToggleMoonLabels, TogglePlanetLabels,
        ToggleVelocity, ToggleForce, ToggleInfo
    }

    /// <summary>A rectangle in window pixels (origin at the top-left corner of the window).</summary>
    public readonly struct UiRect
    {
        public UiRect(int x, int y, int width, int height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public int X { get; }
        public int Y { get; }
        public int Width { get; }
        public int Height { get; }
        public int Right => X + Width;
        public int Bottom => Y + Height;

        /// <summary>True when the point lies inside (left and top edges included, right and bottom excluded).</summary>
        public bool Contains(int px, int py)
        {
            return px >= X && px < X + Width && py >= Y && py < Y + Height;
        }

        public bool Overlaps(UiRect other)
        {
            return X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;
        }
    }

    /// <summary>One button of the control panel.</summary>
    public sealed class ControlButton
    {
        public ControlButton(ControlId id, string label, UiRect bounds, bool isToggle)
        {
            Id = id;
            Label = label;
            Bounds = bounds;
            IsToggle = isToggle;
        }

        public ControlId Id { get; }

        /// <summary>Text on the button. Fixed; the game may draw an indicator for toggles and may disable buttons that do not apply.</summary>
        public string Label { get; }

        public UiRect Bounds { get; }

        /// <summary>True for buttons that switch something on and off (they are drawn with a state indicator).</summary>
        public bool IsToggle { get; }
    }

    /// <summary>
    /// Where the buttons of the control panel are, for a window of a given size and text scale. Pure arithmetic with no
    /// drawing, so it can be tested, and so that the mouse code and the drawing code always agree about where a button is.
    ///
    /// Layout, from the top (bottom-left corner of the window):
    ///   speed entry line (shows what is being typed after "Custom speed")
    ///   Start | Pause | Resume
    ///   Step | Reset | Restart
    ///   Slower | Custom speed | Faster
    ///   1s | 1min | 1h | 1d | 1mo | 1y
    ///   Orbits | Moon names
    ///   Planet names | Velocity
    ///   Gravity | Info panel
    ///
    /// Sizes are multiples of the text scale (the built-in font is 6 x 8 pixels per character cell, times the scale), so
    /// the panel grows with the text. At 1280 x 720 (text scale 2) the panel is about 400 x 250 pixels.
    /// </summary>
    public sealed class ButtonLayout
    {
        private readonly List<ControlButton> _buttons = new List<ControlButton>();

        public ButtonLayout(int viewportWidth, int viewportHeight, int scale)
        {
            if (viewportWidth < 1) throw new ArgumentOutOfRangeException(nameof(viewportWidth), viewportWidth, "The window width must be at least 1.");
            if (viewportHeight < 1) throw new ArgumentOutOfRangeException(nameof(viewportHeight), viewportHeight, "The window height must be at least 1.");
            if (scale < 1) throw new ArgumentOutOfRangeException(nameof(scale), scale, "The text scale must be at least 1.");

            Scale = scale;
            int cell = BitmapFont.CellWidth * scale;
            int pad = 2 * scale;
            int gap = 2 * scale;
            int margin = 4 * scale;
            int buttonHeight = BitmapFont.LineHeight(scale) + 2 * pad;

            // Three equal columns, each wide enough for the longest three-button label ("Custom..." = 9 characters).
            int column3 = 10 * cell + 2 * pad;
            int innerWidth = 3 * column3 + 2 * gap;
            int panelWidth = innerWidth + 2 * pad;
            int rows = 8; // entry line + 7 button rows
            int panelHeight = rows * buttonHeight + (rows - 1) * gap + 2 * pad;

            int panelX = Math.Max(0, margin);
            int panelY = Math.Max(0, viewportHeight - margin - panelHeight);
            Panel = new UiRect(panelX, panelY, panelWidth, panelHeight);

            int left = panelX + pad;
            int y = panelY + pad;

            EntryField = new UiRect(left, y, innerWidth, buttonHeight);
            y += buttonHeight + gap;

            AddRow3(left, y, column3, gap, buttonHeight, ControlId.Start, "Start", ControlId.Pause, "Pause", ControlId.Resume, "Resume");
            y += buttonHeight + gap;
            AddRow3(left, y, column3, gap, buttonHeight, ControlId.Step, "Step", ControlId.Reset, "Reset", ControlId.Restart, "Restart");
            y += buttonHeight + gap;
            AddRow3(left, y, column3, gap, buttonHeight, ControlId.Slower, "Slower", ControlId.CustomSpeed, "Custom...", ControlId.Faster, "Faster");
            y += buttonHeight + gap;

            ControlId[] presetIds =
            {
                ControlId.Preset1Second, ControlId.Preset1Minute, ControlId.Preset1Hour,
                ControlId.Preset1Day, ControlId.Preset1Month, ControlId.Preset1Year
            };
            int presetWidth = (innerWidth - 5 * gap) / 6;
            for (int i = 0; i < 6; i++)
            {
                _buttons.Add(new ControlButton(presetIds[i], SimulationClock.PresetNames[i], new UiRect(left + i * (presetWidth + gap), y, presetWidth, buttonHeight), false));
            }

            y += buttonHeight + gap;

            int toggleWidth = (innerWidth - gap) / 2;
            AddRow2(left, y, toggleWidth, gap, buttonHeight, ControlId.ToggleOrbits, "Orbits", ControlId.ToggleMoonLabels, "Moon names");
            y += buttonHeight + gap;
            AddRow2(left, y, toggleWidth, gap, buttonHeight, ControlId.TogglePlanetLabels, "Planet names", ControlId.ToggleVelocity, "Velocity");
            y += buttonHeight + gap;
            AddRow2(left, y, toggleWidth, gap, buttonHeight, ControlId.ToggleForce, "Gravity", ControlId.ToggleInfo, "Info panel");
        }

        public int Scale { get; }

        /// <summary>The background rectangle behind all the buttons.</summary>
        public UiRect Panel { get; }

        /// <summary>Where the custom speed being typed is shown (the first line of the panel).</summary>
        public UiRect EntryField { get; }

        public IReadOnlyList<ControlButton> Buttons => _buttons;

        /// <summary>The button with this id.</summary>
        public ControlButton Get(ControlId id)
        {
            for (int i = 0; i < _buttons.Count; i++)
            {
                if (_buttons[i].Id == id) return _buttons[i];
            }

            throw new ArgumentException("There is no button '" + id + "'.", nameof(id));
        }

        /// <summary>The button under the point, or <see cref="ControlId.None"/>.</summary>
        public ControlId HitTest(int x, int y)
        {
            if (!Panel.Contains(x, y)) return ControlId.None;
            for (int i = 0; i < _buttons.Count; i++)
            {
                if (_buttons[i].Bounds.Contains(x, y)) return _buttons[i].Id;
            }

            return ControlId.None;
        }

        /// <summary>True when the point is anywhere on the panel (also between buttons), so that the 3D view ignores the mouse there.</summary>
        public bool IsOverPanel(int x, int y)
        {
            return Panel.Contains(x, y);
        }

        private void AddRow3(
            int left, int y, int width, int gap, int height,
            ControlId a, string labelA, ControlId b, string labelB, ControlId c, string labelC)
        {
            _buttons.Add(new ControlButton(a, labelA, new UiRect(left, y, width, height), false));
            _buttons.Add(new ControlButton(b, labelB, new UiRect(left + width + gap, y, width, height), false));
            _buttons.Add(new ControlButton(c, labelC, new UiRect(left + 2 * (width + gap), y, width, height), false));
        }

        private void AddRow2(
            int left, int y, int width, int gap, int height,
            ControlId a, string labelA, ControlId b, string labelB)
        {
            _buttons.Add(new ControlButton(a, labelA, new UiRect(left, y, width, height), true));
            _buttons.Add(new ControlButton(b, labelB, new UiRect(left + width + gap, y, width, height), true));
        }
    }
}
