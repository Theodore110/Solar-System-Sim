using System;
using Microsoft.Xna.Framework;
using SolarSystemSimulator.Simulation;
using SolarSystemSimulator.UserInterface;
using SolarSystemSimulator.Visualization;

namespace SolarSystemSimulator.UI
{
    /// <summary>What the control panel needs to know to draw itself. The game fills it in each frame.</summary>
    public sealed class ControlPanelState
    {
        public SimulationController Controller;

        /// <summary>True while the custom speed is being typed.</summary>
        public bool IsTyping;

        /// <summary>The text typed so far.</summary>
        public string TypedText = string.Empty;

        /// <summary>True during the half of each second in which the typing cursor is visible.</summary>
        public bool CursorVisible;

        public bool OrbitsOn;
        public bool MoonNamesOn;
        public bool PlanetNamesOn;
        public bool VelocityOn;
        public bool ForceOn;
        public bool InfoOn;

        /// <summary>The button under the mouse pointer (for the hover colour), or None.</summary>
        public ControlId Hover;

        public bool IsOn(ControlId id)
        {
            switch (id)
            {
                case ControlId.ToggleOrbits: return OrbitsOn;
                case ControlId.ToggleMoonLabels: return MoonNamesOn;
                case ControlId.TogglePlanetLabels: return PlanetNamesOn;
                case ControlId.ToggleVelocity: return VelocityOn;
                case ControlId.ToggleForce: return ForceOn;
                case ControlId.ToggleInfo: return InfoOn;
                default: return false;
            }
        }
    }

    /// <summary>
    /// Draws the control panel described by a <see cref="ButtonLayout"/>. Which buttons are greyed out, which are highlighted
    /// and what each does is decided in the tested <see cref="ControlActions"/>; this class only chooses colours and draws.
    /// Disabled buttons are greyed AND have dimmer text, and switches show a square that is filled and green when on, so the
    /// state never depends on colour alone.
    ///
    /// Must be called between <see cref="TextRenderer.Begin"/> and <see cref="TextRenderer.End"/>.
    /// </summary>
    public sealed class ControlPanelRenderer
    {
        private static readonly Color PanelColor = new Color(10, 14, 26, 255) * 0.80f;
        private static readonly Color ButtonColor = new Color(38, 50, 82, 255);
        private static readonly Color HoverColor = new Color(66, 88, 136, 255);
        private static readonly Color DisabledColor = new Color(26, 30, 42, 255);
        private static readonly Color TextColor = new Color(235, 240, 250, 255);
        private static readonly Color DisabledTextColor = new Color(104, 112, 130, 255);
        private static readonly Color HighlightColor = new Color(255, 215, 110, 255);
        private static readonly Color OnColor = new Color(110, 225, 140, 255);
        private static readonly Color OffColor = new Color(70, 78, 98, 255);
        private static readonly Color FieldColor = new Color(4, 6, 14, 255);
        private static readonly Color HintColor = new Color(150, 160, 182, 255);

        private readonly TextRenderer _text;

        public ControlPanelRenderer(TextRenderer text)
        {
            _text = text ?? throw new ArgumentNullException(nameof(text));
        }

        public void Draw(ButtonLayout layout, ControlPanelState state)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (state.Controller == null) throw new ArgumentException("The panel state needs a controller.", nameof(state));

            int scale = layout.Scale;
            int lineHeight = BitmapFont.LineHeight(scale);
            int cell = BitmapFont.CellWidth * scale;

            UiRect panel = layout.Panel;
            _text.FillRect(panel.X, panel.Y, panel.Width, panel.Height, PanelColor);
            _text.DrawOutline(panel.X, panel.Y, panel.Width, panel.Height, Math.Max(1, scale / 2), new Color(70, 84, 120, 255));

            DrawEntryField(layout.EntryField, state, scale, lineHeight, cell);

            foreach (ControlButton button in layout.Buttons)
            {
                bool enabled = ControlActions.IsEnabled(button.Id, state.Controller);
                bool highlighted = ControlActions.IsHighlighted(button.Id, state.Controller, state.IsTyping);
                bool hover = enabled && state.Hover == button.Id;
                UiRect r = button.Bounds;

                Color fill = !enabled ? DisabledColor : (hover ? HoverColor : ButtonColor);
                _text.FillRect(r.X, r.Y, r.Width, r.Height, fill);
                if (highlighted)
                {
                    _text.DrawOutline(r.X, r.Y, r.Width, r.Height, Math.Max(1, scale / 2), HighlightColor);
                }

                Color textColor = !enabled ? DisabledTextColor : (highlighted ? HighlightColor : TextColor);
                int textWidth = BitmapFont.MeasureWidth(button.Label, scale);
                int textY = r.Y + (r.Height - BitmapFont.GlyphHeight * scale) / 2;

                if (button.IsToggle)
                {
                    // Indicator square on the left, label to its right.
                    int box = BitmapFont.GlyphHeight * scale - 2 * scale;
                    int boxX = r.X + 2 * scale;
                    int boxY = r.Y + (r.Height - box) / 2;
                    bool on = state.IsOn(button.Id);
                    _text.DrawOutline(boxX, boxY, box, box, Math.Max(1, scale / 2), on ? OnColor : OffColor);
                    if (on) _text.FillRect(boxX + scale, boxY + scale, box - 2 * scale, box - 2 * scale, OnColor);
                    _text.DrawText(button.Label, boxX + box + 2 * scale, textY, textColor, scale, shadow: false);
                }
                else
                {
                    _text.DrawText(button.Label, r.X + (r.Width - textWidth) / 2, textY, textColor, scale, shadow: false);
                }
            }
        }

        private void DrawEntryField(UiRect field, ControlPanelState state, int scale, int lineHeight, int cell)
        {
            _text.FillRect(field.X, field.Y, field.Width, field.Height, FieldColor);
            int maxChars = Math.Max(1, (field.Width - 4 * scale) / cell);
            int textY = field.Y + (field.Height - BitmapFont.GlyphHeight * scale) / 2;

            if (state.IsTyping)
            {
                _text.DrawOutline(field.X, field.Y, field.Width, field.Height, Math.Max(1, scale / 2), HighlightColor);

                string prompt = "Speed: ";
                string typed = state.TypedText ?? string.Empty;
                string shown = typed.Length == 0 ? "e.g. 3 days, 2h, 0.5mo" : typed;
                string line = prompt + shown + (state.CursorVisible && typed.Length > 0 ? "_" : string.Empty);
                _text.DrawText(TextWrap.Clip(line, maxChars), field.X + 2 * scale, textY, typed.Length == 0 ? HintColor : TextColor, scale, shadow: false);
            }
            else
            {
                _text.DrawText(TextWrap.Clip("Custom speed: S or button", maxChars), field.X + 2 * scale, textY, HintColor, scale, shadow: false);
            }
        }
    }
}
