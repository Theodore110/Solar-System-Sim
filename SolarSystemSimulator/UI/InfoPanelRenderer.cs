using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SolarSystemSimulator.Information;
using SolarSystemSimulator.UserInterface;
using SolarSystemSimulator.Visualization;

namespace SolarSystemSimulator.UI
{
    /// <summary>
    /// Draws the scientific information panel for the selected body in the top-right corner. Each row shows a label, a value and a
    /// tag that says where the value comes from: [M] measured, [S] simulated, [~] approximate (blue, amber, rose, but the letter
    /// carries the meaning, not the colour). The legend at the bottom explains the tags. The content comes from the tested
    /// <see cref="BodyInfoBuilder"/> and the position from <see cref="InfoPanelLayout"/>.
    ///
    /// Must be called between <see cref="TextRenderer.Begin"/> and <see cref="TextRenderer.End"/>.
    /// </summary>
    public sealed class InfoPanelRenderer
    {
        private static readonly Color PanelColor = new Color(10, 14, 26, 255) * 0.80f;
        private static readonly Color TitleColor = new Color(255, 215, 110, 255);
        private static readonly Color LabelColor = new Color(160, 172, 196, 255);
        private static readonly Color ValueColor = new Color(238, 242, 250, 255);
        private static readonly Color MeasuredColor = new Color(120, 200, 255, 255);
        private static readonly Color SimulatedColor = new Color(255, 200, 90, 255);
        private static readonly Color ApproximateColor = new Color(255, 150, 150, 255);
        private static readonly Color NoteColor = new Color(130, 142, 166, 255);

        private readonly TextRenderer _text;

        public InfoPanelRenderer(TextRenderer text)
        {
            _text = text ?? throw new ArgumentNullException(nameof(text));
        }

        public static Color ColorOf(InfoSource source)
        {
            switch (source)
            {
                case InfoSource.Measured: return MeasuredColor;
                case InfoSource.Simulated: return SimulatedColor;
                default: return ApproximateColor;
            }
        }

        public void Draw(BodyInfo info, Viewport viewport, int scale)
        {
            if (info == null) throw new ArgumentNullException(nameof(info));
            if (viewport.Width < 1 || viewport.Height < 1) return;

            UiRect bounds = InfoPanelLayout.Bounds(viewport.Width, viewport.Height, scale, info.Rows.Count);
            int pad = InfoPanelLayout.Padding(scale);
            int cell = BitmapFont.CellWidth * scale;
            int lineHeight = BitmapFont.LineHeight(scale);

            _text.FillRect(bounds.X, bounds.Y, bounds.Width, bounds.Height, PanelColor);
            _text.DrawOutline(bounds.X, bounds.Y, bounds.Width, bounds.Height, Math.Max(1, scale / 2), new Color(70, 84, 120, 255));

            int x = bounds.X + pad;
            int y = bounds.Y + pad;
            int valueX = x + (InfoPanelLayout.LabelChars + 1) * cell;
            int tagX = valueX + (InfoPanelLayout.ValueChars + 1) * cell;

            _text.DrawText(info.Heading, x, y, TitleColor, scale);
            y += lineHeight;

            for (int i = 0; i < info.Rows.Count; i++)
            {
                InfoRow row = info.Rows[i];
                _text.DrawText(TextWrap.Clip(row.Label, InfoPanelLayout.LabelChars), x, y, LabelColor, scale);
                _text.DrawText(TextWrap.Clip(row.Value, InfoPanelLayout.ValueChars), valueX, y, ValueColor, scale);
                _text.DrawText(row.Tag, tagX, y, ColorOf(row.Source), scale);
                y += lineHeight;
            }

            y += lineHeight; // blank line

            DrawLegendLine(0, InfoSource.Measured, x, y, scale);
            DrawLegendLine(1, InfoSource.Simulated, x, y + lineHeight, scale);
            DrawLegendLine(2, InfoSource.Approximate, x, y + 2 * lineHeight, scale);
            y += BodyInfo.Legend.Count * lineHeight;

            y += lineHeight; // blank line
            for (int i = 0; i < BodyInfo.ModelNotes.Count; i++)
            {
                _text.DrawText(BodyInfo.ModelNotes[i], x, y + i * lineHeight, NoteColor, scale);
            }
        }

        /// <summary>A legend line: its tag in the tag's colour, the rest in the note colour. The two parts are prepared once in <see cref="BodyInfo"/>.</summary>
        private void DrawLegendLine(int index, InfoSource source, int x, int y, int scale)
        {
            int cell = BitmapFont.CellWidth * scale;
            _text.DrawText(BodyInfo.LegendTags[index], x, y, ColorOf(source), scale);
            _text.DrawText(BodyInfo.LegendTexts[index], x + 3 * cell, y, NoteColor, scale);
        }
    }
}
