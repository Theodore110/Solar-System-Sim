using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SolarSystemSimulator.Camera;
using SolarSystemSimulator.Visualization;

namespace SolarSystemSimulator.Rendering
{
    /// <summary>
    /// Draws the distant stars. Each star is a small round dot (a quad textured with a soft disc) placed on a sphere
    /// of radius 100 centred on the VIEWER, so the stars never get closer or farther as the camera moves: they are
    /// effectively infinitely far away and only the camera's viewing direction changes what is seen.
    ///
    /// All quads are built once at start-up and live in a static GPU buffer. Each quad lies in the tangent plane of
    /// the star sphere, so it faces the viewer from the sphere's centre. Every frame only the sky view matrix is
    /// recomputed: the camera's orientation with its position removed.
    ///
    /// The stars are drawn first, with depth testing off, using additive blending, then everything else is drawn on
    /// top.
    /// </summary>
    public sealed class StarfieldRenderer : IDisposable
    {
        private const float SkyRadius = 100f;

        private readonly GraphicsDevice _device;
        private readonly VertexBuffer _vertexBuffer;
        private readonly IndexBuffer _indexBuffer;
        private readonly BasicEffect _effect;
        private readonly Texture2D _dot;
        private readonly int _triangleCount;

        public StarfieldRenderer(GraphicsDevice device, BackgroundStar[] stars)
        {
            _device = device ?? throw new ArgumentNullException(nameof(device));
            if (stars == null) throw new ArgumentNullException(nameof(stars));
            if (stars.Length * 4 > short.MaxValue) throw new ArgumentException("At most " + (short.MaxValue / 4) + " stars fit in 16-bit indices.", nameof(stars));

            var vertices = new VertexPositionColorTexture[stars.Length * 4];
            var indices = new short[stars.Length * 6];

            for (int i = 0; i < stars.Length; i++)
            {
                BackgroundStar star = stars[i];
                var direction = new Vector3((float)star.Direction.X, (float)star.Direction.Y, (float)star.Direction.Z);

                // Two directions perpendicular to the star's direction span the quad.
                Vector3 helper = Math.Abs(direction.Y) < 0.9f ? Vector3.Up : Vector3.Right;
                Vector3 u = Vector3.Normalize(Vector3.Cross(direction, helper));
                Vector3 v = Vector3.Cross(direction, u);
                float half = (float)star.AngularRadius * SkyRadius;
                Vector3 centre = direction * SkyRadius;

                float b = (float)star.Brightness;
                var color = new Color(
                    (byte)Math.Min(255f, star.Tint.R * b),
                    (byte)Math.Min(255f, star.Tint.G * b),
                    (byte)Math.Min(255f, star.Tint.B * b),
                    (byte)255);

                int o = i * 4;
                vertices[o + 0] = new VertexPositionColorTexture(centre - u * half - v * half, color, new Vector2(0f, 0f));
                vertices[o + 1] = new VertexPositionColorTexture(centre + u * half - v * half, color, new Vector2(1f, 0f));
                vertices[o + 2] = new VertexPositionColorTexture(centre + u * half + v * half, color, new Vector2(1f, 1f));
                vertices[o + 3] = new VertexPositionColorTexture(centre - u * half + v * half, color, new Vector2(0f, 1f));

                int n = i * 6;
                indices[n + 0] = (short)(o + 0); indices[n + 1] = (short)(o + 1); indices[n + 2] = (short)(o + 2);
                indices[n + 3] = (short)(o + 0); indices[n + 4] = (short)(o + 2); indices[n + 5] = (short)(o + 3);
            }

            _triangleCount = stars.Length * 2;

            _vertexBuffer = new VertexBuffer(_device, VertexPositionColorTexture.VertexDeclaration, Math.Max(1, vertices.Length), BufferUsage.WriteOnly);
            _indexBuffer = new IndexBuffer(_device, IndexElementSize.SixteenBits, Math.Max(1, indices.Length), BufferUsage.WriteOnly);
            if (stars.Length > 0)
            {
                _vertexBuffer.SetData(vertices);
                _indexBuffer.SetData(indices);
            }

            _dot = TextureBuilder.CreateMipmapped(_device, GlowTextureGenerator.Generate(32, 1.2), 32, 32);
            _effect = new BasicEffect(_device)
            {
                TextureEnabled = true,
                VertexColorEnabled = true,
                LightingEnabled = false,
                World = Matrix.Identity,
                Texture = _dot
            };
        }

        public void Draw(Camera3D camera)
        {
            if (camera == null) throw new ArgumentNullException(nameof(camera));
            if (_triangleCount == 0) return;

            // Same viewing direction as the camera, but standing at the origin.
            _effect.View = Matrix.CreateLookAt(Vector3.Zero, -camera.Offset, Vector3.Up);
            _effect.Projection = Matrix.CreatePerspectiveFieldOfView(camera.FieldOfView, camera.AspectRatio, 1f, 1000f);

            _device.DepthStencilState = DepthStencilState.None;
            _device.RasterizerState = RasterizerState.CullNone;
            _device.BlendState = BlendStates.AdditivePremultiplied;
            _device.SamplerStates[0] = SamplerState.LinearClamp;

            _device.SetVertexBuffer(_vertexBuffer);
            _device.Indices = _indexBuffer;
            foreach (EffectPass pass in _effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _triangleCount);
            }
        }

        public void Dispose()
        {
            _vertexBuffer.Dispose();
            _indexBuffer.Dispose();
            _effect.Dispose();
            _dot.Dispose();
        }
    }
}
