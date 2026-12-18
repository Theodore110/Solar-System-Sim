using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SolarSystemSimulator.Camera;
using SolarSystemSimulator.Visualization;

namespace SolarSystemSimulator.Rendering
{
    /// <summary>
    /// The luminous halo around the Sun: two camera-facing quads (a wide orange one and a tight yellow-white one)
    /// textured with a soft disc and added to the picture. The quads lie in the plane through the Sun's centre, so the
    /// opaque Sun sphere in front of that plane hides the middle of the glow and only the halo around the disc shows.
    /// Planets that pass in front of the Sun hide the glow behind them, because the glow is depth-tested; the glow
    /// itself never writes depth.
    ///
    /// Vertex arrays are allocated once and reused, so drawing allocates nothing per frame.
    /// </summary>
    public sealed class SunGlowRenderer : IDisposable
    {
        private static readonly short[] Indices = { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 };

        private readonly GraphicsDevice _device;
        private readonly BasicEffect _effect;
        private readonly Texture2D _glow;
        private readonly VertexPositionColorTexture[] _vertices = new VertexPositionColorTexture[8];

        public SunGlowRenderer(GraphicsDevice device)
        {
            _device = device ?? throw new ArgumentNullException(nameof(device));

            _glow = TextureBuilder.CreateMipmapped(_device, GlowTextureGenerator.Generate(256, 2.4), 256, 256);
            _effect = new BasicEffect(_device)
            {
                TextureEnabled = true,
                VertexColorEnabled = true,
                LightingEnabled = false,
                World = Matrix.Identity,
                Texture = _glow
            };
        }

        /// <param name="sunRelative">Sun centre in camera-relative coordinates.</param>
        /// <param name="sunRadius">The Sun's drawn radius in render units.</param>
        public void Draw(Camera3D camera, Vector3 sunRelative, float sunRadius)
        {
            if (camera == null) throw new ArgumentNullException(nameof(camera));

            Matrix view = camera.View;
            Matrix inverse = Matrix.Invert(view);
            Vector3 right = inverse.Right;
            Vector3 up = inverse.Up;

            WriteQuad(0, sunRelative, right, up, sunRadius * 6.0f, new Color(255, 130, 40));
            WriteQuad(4, sunRelative, right, up, sunRadius * 2.4f, new Color(255, 215, 130));

            _effect.View = view;
            _effect.Projection = camera.Projection;

            _device.DepthStencilState = DepthStencilState.DepthRead;
            _device.RasterizerState = RasterizerState.CullNone;
            _device.BlendState = BlendStates.AdditivePremultiplied;
            _device.SamplerStates[0] = SamplerState.LinearClamp;

            foreach (EffectPass pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                _device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, _vertices, 0, 8, Indices, 0, 4);
            }
        }

        private void WriteQuad(int first, Vector3 centre, Vector3 right, Vector3 up, float halfSize, Color color)
        {
            Vector3 r = right * halfSize;
            Vector3 u = up * halfSize;
            _vertices[first + 0] = new VertexPositionColorTexture(centre - r - u, color, new Vector2(0f, 1f));
            _vertices[first + 1] = new VertexPositionColorTexture(centre + r - u, color, new Vector2(1f, 1f));
            _vertices[first + 2] = new VertexPositionColorTexture(centre + r + u, color, new Vector2(1f, 0f));
            _vertices[first + 3] = new VertexPositionColorTexture(centre - r + u, color, new Vector2(0f, 0f));
        }

        public void Dispose()
        {
            _effect.Dispose();
            _glow.Dispose();
        }
    }
}
