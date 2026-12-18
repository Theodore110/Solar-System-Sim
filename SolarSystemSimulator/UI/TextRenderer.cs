using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SolarSystemSimulator.Visualization;

namespace SolarSystemSimulator.UI
{
    /// <summary>
    /// Draws 2D text and rectangles on top of the 3D scene.
    ///
    /// The letters come from the core library's built-in 5x7 pixel font (<see cref="BitmapFont"/>), which is uploaded once as
    /// a 96x48 texture. That avoids the MonoGame Content Pipeline (no .spritefont files, no extra build step) and keeps
    /// the text crisp at whole-number scales (point sampling, never blurred). Only printable ASCII is supported; any
    /// other character is drawn as '?'.
    ///
    /// Usage each frame:  Begin();  DrawText / FillRect ...;  End();
    /// Positions are in pixels from the top-left corner of the window.
    /// </summary>
    public sealed class TextRenderer : IDisposable
    {
        private readonly SpriteBatch _batch;
        private readonly Texture2D _atlas;
        private readonly Texture2D _pixel;

        public TextRenderer(GraphicsDevice device)
        {
            if (device == null) throw new ArgumentNullException(nameof(device));

            _batch = new SpriteBatch(device);

            _atlas = new Texture2D(device, BitmapFont.AtlasWidth, BitmapFont.AtlasHeight, false, SurfaceFormat.Color);
            _atlas.SetData(BitmapFont.CreateAtlas());

            _pixel = new Texture2D(device, 1, 1, false, SurfaceFormat.Color);
            _pixel.SetData(new[] { Color.White });
        }

        /// <summary>The whole-number text scale that suits a window of this height (1 up to 359 px, 2 up to 719 px, 3 from 1080 px ...).</summary>
        public static int ScaleFor(int windowHeight)
        {
            return Math.Max(1, windowHeight / 360);
        }

        public void Begin()
        {
            _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullCounterClockwise);
        }

        public void End()
        {
            _batch.End();
        }

        /// <summary>Draws one line of text; the top-left corner of the first letter is at (x, y). A dark shadow keeps it readable on any background.</summary>
        public void DrawText(string text, int x, int y, Color color, int scale, bool shadow = true)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            if (scale < 1) throw new ArgumentOutOfRangeException(nameof(scale), "The scale must be at least 1.");

            if (shadow) DrawGlyphs(text, x + scale, y + scale, Color.Black * 0.75f, scale);
            DrawGlyphs(text, x, y, color, scale);
        }

        /// <summary>Draws several lines one under the other and returns the y coordinate below the last one.</summary>
        public int DrawLines(IReadOnlyList<string> lines, int x, int y, Color color, int scale)
        {
            if (lines == null) throw new ArgumentNullException(nameof(lines));

            int lineHeight = BitmapFont.LineHeight(scale);
            for (int i = 0; i < lines.Count; i++)
            {
                DrawText(lines[i], x, y, color, scale);
                y += lineHeight;
            }

            return y;
        }

        public void FillRect(int x, int y, int width, int height, Color color)
        {
            if (width <= 0 || height <= 0) return;
            _batch.Draw(_pixel, new Rectangle(x, y, width, height), color);
        }

        /// <summary>Draws the outline of a rectangle, <paramref name="thickness"/> pixels wide, inside the given bounds.</summary>
        public void DrawOutline(int x, int y, int width, int height, int thickness, Color color)
        {
            if (width <= 0 || height <= 0) return;
            thickness = Math.Min(thickness, Math.Min(width, height) / 2);
            if (thickness < 1) return;

            FillRect(x, y, width, thickness, color);                             // top
            FillRect(x, y + height - thickness, width, thickness, color);        // bottom
            FillRect(x, y + thickness, thickness, height - 2 * thickness, color);                 // left
            FillRect(x + width - thickness, y + thickness, thickness, height - 2 * thickness, color); // right
        }

        /// <summary>
        /// Draws the four corners of a square (corner brackets) centred on a point: <paramref name="half"/> is half the
        /// side, <paramref name="arm"/> the length of each bracket arm, <paramref name="thickness"/> its width, all in pixels.
        /// </summary>
        public void DrawBrackets(int centreX, int centreY, int half, int arm, int thickness, Color color)
        {
            int left = centreX - half;
            int right = centreX + half;
            int top = centreY - half;
            int bottom = centreY + half;

            FillRect(left, top, arm, thickness, color);                       // top-left
            FillRect(left, top, thickness, arm, color);
            FillRect(right - arm, top, arm, thickness, color);                // top-right
            FillRect(right - thickness, top, thickness, arm, color);
            FillRect(left, bottom - thickness, arm, thickness, color);        // bottom-left
            FillRect(left, bottom - arm, thickness, arm, color);
            FillRect(right - arm, bottom - thickness, arm, thickness, color); // bottom-right
            FillRect(right - thickness, bottom - arm, thickness, arm, color);
        }

        private void DrawGlyphs(string text, int x, int y, Color color, int scale)
        {
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c != ' ')
                {
                    BitmapFont.GetCellOrigin(c, out int cellX, out int cellY);
                    _batch.Draw(
                        _atlas,
                        new Rectangle(x + i * BitmapFont.CellWidth * scale, y, BitmapFont.GlyphWidth * scale, BitmapFont.GlyphHeight * scale),
                        new Rectangle(cellX, cellY, BitmapFont.GlyphWidth, BitmapFont.GlyphHeight),
                        color);
                }
            }
        }

        public void Dispose()
        {
            _batch.Dispose();
            _atlas.Dispose();
            _pixel.Dispose();
        }
    }
}
