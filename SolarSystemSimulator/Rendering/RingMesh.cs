using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace SolarSystemSimulator.Rendering
{
    /// <summary>
    /// A flat ring (an annulus) in the X-Z plane around the origin, for Saturn's rings. Radii are given in units of the
    /// planet's radius, so the mesh is scaled by the planet's drawn radius, and it is tilted with the planet's axis.
    ///
    /// Two layers of triangles share the same plane: an upper face with its normal along +Y, visible only from above,
    /// and a lower face with its normal along -Y, visible only from below. Each is lit by the Sun according to the
    /// side it faces, so the side of the rings turned away from the Sun is dim, as in reality. Triangles are clockwise
    /// when seen from the front, which is MonoGame's front-face rule.
    ///
    /// Texture coordinates: U runs from 0 at the inner edge to 1 at the outer edge, V runs once around the ring.
    /// </summary>
    public sealed class RingMesh : IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly VertexBuffer _vertexBuffer;
        private readonly IndexBuffer _indexBuffer;
        private readonly int _triangleCount;

        public RingMesh(GraphicsDevice device, float innerRadius, float outerRadius, int segments = 192)
        {
            _device = device ?? throw new ArgumentNullException(nameof(device));
            if (!(innerRadius > 0f) || !(outerRadius > innerRadius)) throw new ArgumentException("A ring needs 0 < inner radius < outer radius.");
            if (segments < 3) throw new ArgumentOutOfRangeException(nameof(segments), "At least 3 segments are required.");

            int perLayer = (segments + 1) * 2;
            var vertices = new VertexPositionNormalTexture[perLayer * 2];
            for (int layer = 0; layer < 2; layer++)
            {
                Vector3 normal = layer == 0 ? Vector3.Up : Vector3.Down;
                for (int i = 0; i <= segments; i++)
                {
                    float angle = MathHelper.TwoPi * i / segments;
                    float cos = (float)Math.Cos(angle);
                    float sin = (float)Math.Sin(angle);
                    float v = (float)i / segments;
                    int index = layer * perLayer + i * 2;

                    vertices[index] = new VertexPositionNormalTexture(
                        new Vector3(innerRadius * cos, 0f, innerRadius * sin), normal, new Vector2(0f, v));
                    vertices[index + 1] = new VertexPositionNormalTexture(
                        new Vector3(outerRadius * cos, 0f, outerRadius * sin), normal, new Vector2(1f, v));
                }
            }

            var indices = new short[segments * 6 * 2];
            int n = 0;
            for (int layer = 0; layer < 2; layer++)
            {
                for (int i = 0; i < segments; i++)
                {
                    int inner0 = layer * perLayer + i * 2;
                    int outer0 = inner0 + 1;
                    int inner1 = inner0 + 2;
                    int outer1 = inner0 + 3;

                    if (layer == 0)
                    {
                        // Clockwise seen from above (+Y): front face for a viewer above the ring plane.
                        indices[n++] = (short)inner0; indices[n++] = (short)outer0; indices[n++] = (short)inner1;
                        indices[n++] = (short)inner1; indices[n++] = (short)outer0; indices[n++] = (short)outer1;
                    }
                    else
                    {
                        // Reversed: clockwise seen from below (-Y).
                        indices[n++] = (short)outer0; indices[n++] = (short)inner0; indices[n++] = (short)inner1;
                        indices[n++] = (short)outer0; indices[n++] = (short)inner1; indices[n++] = (short)outer1;
                    }
                }
            }

            _triangleCount = indices.Length / 3;

            _vertexBuffer = new VertexBuffer(_device, VertexPositionNormalTexture.VertexDeclaration, vertices.Length, BufferUsage.WriteOnly);
            _vertexBuffer.SetData(vertices);
            _indexBuffer = new IndexBuffer(_device, IndexElementSize.SixteenBits, indices.Length, BufferUsage.WriteOnly);
            _indexBuffer.SetData(indices);
        }

        /// <summary>Draws the ring with whatever world matrix, texture and light the effect currently holds.</summary>
        public void Draw(Effect effect)
        {
            if (effect == null) throw new ArgumentNullException(nameof(effect));

            _device.SetVertexBuffer(_vertexBuffer);
            _device.Indices = _indexBuffer;

            foreach (EffectPass pass in effect.CurrentTechnique.Passes)
            {
                pass.Apply();
                _device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _triangleCount);
            }
        }

        public void Dispose()
        {
            _vertexBuffer.Dispose();
            _indexBuffer.Dispose();
        }
    }
}
