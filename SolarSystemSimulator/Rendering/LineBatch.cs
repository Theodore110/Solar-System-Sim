using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SolarSystemSimulator.Camera;

namespace SolarSystemSimulator.Rendering
{
    /// <summary>
    /// Collects 3D line segments and draws them in as few GPU calls as possible.
    ///
    /// Usage each frame:  Begin(camera);  AddLine(...) many times;  End();
    ///
    /// All positions are CAMERA-RELATIVE (see <see cref="Camera3D"/>): subtract the camera target in double precision
    /// first, then convert to float. The vertex array is allocated once; lines are sent to the GPU whenever it fills
    /// up and once more in <see cref="End"/>, so drawing thousands of segments creates no garbage.
    ///
    /// Lines are always one pixel wide (the portable DesktopGL pipeline has no thick lines); multisampling smooths them.
    /// Colours must be PREMULTIPLIED by alpha (use <see cref="Premultiply"/>): MonoGame's AlphaBlend state expects
    /// that, and fading a line then means scaling all four channels together.
    /// Lines are depth-tested against the planets (a planet hides the orbit behind it) but do not write depth.
    /// </summary>
    public sealed class LineBatch : IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly BasicEffect _effect;
        private readonly VertexPositionColor[] _vertices;
        private int _count;

        /// <param name="capacityVertices">Vertices buffered before a draw call is issued; must be even and at least 2.</param>
        public LineBatch(GraphicsDevice device, int capacityVertices = 8192)
        {
            _device = device ?? throw new ArgumentNullException(nameof(device));
            if (capacityVertices < 2 || capacityVertices % 2 != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(capacityVertices), "The capacity must be an even number of at least 2.");
            }

            _vertices = new VertexPositionColor[capacityVertices];
            _effect = new BasicEffect(device)
            {
                VertexColorEnabled = true,
                TextureEnabled = false,
                LightingEnabled = false,
                World = Matrix.Identity
            };
        }

        /// <summary>Starts a batch for this camera and sets the device states the lines need.</summary>
        public void Begin(Camera3D camera)
        {
            if (camera == null) throw new ArgumentNullException(nameof(camera));

            _count = 0;
            _effect.View = camera.View;
            _effect.Projection = camera.Projection;

            _device.BlendState = BlendState.AlphaBlend;
            _device.DepthStencilState = DepthStencilState.DepthRead;
            _device.RasterizerState = RasterizerState.CullNone;
        }

        public void AddLine(Vector3 from, Vector3 to, Color color)
        {
            AddLine(from, to, color, color);
        }

        /// <summary>Adds one segment whose colour changes smoothly from <paramref name="fromColor"/> to <paramref name="toColor"/>.</summary>
        public void AddLine(Vector3 from, Vector3 to, Color fromColor, Color toColor)
        {
            // A single non-finite coordinate would stretch a line across the whole screen; skip such segments.
            if (!float.IsFinite(from.X + from.Y + from.Z + to.X + to.Y + to.Z)) return;

            if (_count + 2 > _vertices.Length) Flush();

            _vertices[_count++] = new VertexPositionColor(from, fromColor);
            _vertices[_count++] = new VertexPositionColor(to, toColor);
        }

        /// <summary>Draws whatever is still buffered.</summary>
        public void End()
        {
            Flush();
        }

        /// <summary>A colour whose red, green and blue are already multiplied by <paramref name="alpha"/> (0 transparent, 1 opaque).</summary>
        public static Color Premultiply(Color color, float alpha)
        {
            alpha = MathHelper.Clamp(alpha, 0f, 1f);
            return new Color(color.R * alpha / 255f, color.G * alpha / 255f, color.B * alpha / 255f, alpha);
        }

        private void Flush()
        {
            if (_count == 0) return;

            _effect.CurrentTechnique.Passes[0].Apply();
            _device.DrawUserPrimitives(PrimitiveType.LineList, _vertices, 0, _count / 2);
            _count = 0;
        }

        public void Dispose()
        {
            _effect.Dispose();
        }
    }
}
