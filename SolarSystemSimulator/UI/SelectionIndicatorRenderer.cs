using System;
using Microsoft.Xna.Framework;
using SolarSystemSimulator.Camera;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Rendering;
using SolarSystemSimulator.Visualization;

namespace SolarSystemSimulator.UI
{
    /// <summary>
    /// Draws square corner brackets around the selected body (gold) and around the body under the mouse pointer (white,
    /// thinner), so it is always clear what is selected and what a click would select.
    ///
    /// The bracket box is the body's drawn disc plus a margin, and never smaller than 12 text-scale units, so a speck of a
    /// moon is still marked clearly. Like the labels it works in screen pixels via <see cref="ScreenProjector"/> and must
    /// be called between <see cref="TextRenderer.Begin"/> and <see cref="TextRenderer.End"/>.
    /// </summary>
    public sealed class SelectionIndicatorRenderer
    {
        private static readonly Color SelectedColor = new Color(255, 215, 110, 255);
        private static readonly Color HoverColor = new Color(255, 255, 255, 160);

        private readonly PlanetRenderer _planets;
        private readonly TextRenderer _text;

        public SelectionIndicatorRenderer(PlanetRenderer planets, TextRenderer text)
        {
            _planets = planets ?? throw new ArgumentNullException(nameof(planets));
            _text = text ?? throw new ArgumentNullException(nameof(text));
        }

        /// <param name="selectedIndex">Selected body (physics-world index), or -1.</param>
        /// <param name="hoverIndex">Body under the pointer, or -1.</param>
        public void Draw(Camera3D camera, ScreenProjector projector, int textScale, int selectedIndex, int hoverIndex)
        {
            if (camera == null) throw new ArgumentNullException(nameof(camera));
            if (projector == null) throw new ArgumentNullException(nameof(projector));

            if (hoverIndex >= 0 && hoverIndex != selectedIndex)
            {
                DrawBrackets(camera, projector, hoverIndex, textScale, HoverColor, 1);
            }

            if (selectedIndex >= 0)
            {
                DrawBrackets(camera, projector, selectedIndex, textScale, SelectedColor, 2);
            }
        }

        private void DrawBrackets(Camera3D camera, ScreenProjector projector, int index, int textScale, Color color, int thicknessUnits)
        {
            Vector3d relative = _planets.GetRenderPosition(index) - camera.Target;
            if (!projector.TryProject(relative, out double x, out double y, out double depth)) return;
            if (!projector.IsOnScreen(x, y, 200.0)) return;

            double radiusPixels = _planets.GetRenderRadius(index) * projector.PixelsPerUnit(depth);
            int half = (int)Math.Min(Math.Max(radiusPixels + 5.0 * textScale, 12.0 * textScale), 4000.0);
            int arm = Math.Max(3 * textScale, half / 2);

            _text.DrawBrackets((int)x, (int)y, half, arm, thicknessUnits * Math.Max(1, textScale / 2 + 1), color);
        }
    }
}
