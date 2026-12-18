using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace SolarSystemSimulator.Rendering
{
    /// <summary>
    /// A unit-radius UV sphere stored once in GPU buffers and reused for every body
    /// (the Sun, planets and moons differ only by world matrix and material).
    ///
    /// Vertex layout: position, normal, texture coordinate. For a unit sphere centred on the
    /// origin the normal equals the position, which gives smooth shading. Texture coordinates are
    /// equirectangular: V = 0 at the north pole (+Y) and 1 at the south pole; U = 1 - theta / (2 pi),
    /// where theta is the angle around Y measured from +X toward +Z.
    ///
    /// Winding: MonoGame treats clockwise triangles as front faces (default cull mode is
    /// CullCounterClockwise). Triangles are emitted clockwise when viewed from outside.
    /// </summary>
    public sealed class SphereMesh : IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly VertexBuffer _vertexBuffer;
        private readonly IndexBuffer _indexBuffer;
        private readonly int _triangleCount;

        public SphereMesh(GraphicsDevice device, int stacks = 32, int slices = 64)
        {
            _device = device ?? throw new ArgumentNullException(nameof(device));
            if (stacks < 2) throw new ArgumentOutOfRangeException(nameof(stacks), "At least 2 stacks are required.");
            if (slices < 3) throw new ArgumentOutOfRangeException(nameof(slices), "At least 3 slices are required.");

            int vertexCount = (stacks + 1) * (slices + 1);
            if (vertexCount > short.MaxValue)
                throw new ArgumentException("Mesh too dense for 16-bit indices. Reduce stacks or slices.");

            VertexPositionNormalTexture[] vertices;
            short[] indices;
            Generate(stacks, slices, out vertices, out indices);

            _triangleCount = indices.Length / 3;

            _vertexBuffer = new VertexBuffer(
                _device, VertexPositionNormalTexture.VertexDeclaration, vertices.Length, BufferUsage.WriteOnly);
            _vertexBuffer.SetData(vertices);

            _indexBuffer = new IndexBuffer(
                _device, IndexElementSize.SixteenBits, indices.Length, BufferUsage.WriteOnly);
            _indexBuffer.SetData(indices);
        }

        public int TriangleCount => _triangleCount;

        /// <summary>
        /// Builds the CPU-side geometry. Kept public and static so it can be unit-tested
        /// without a graphics device.
        /// </summary>
        public static void Generate(
            int stacks, int slices,
            out VertexPositionNormalTexture[] vertices, out short[] indices)
        {
            vertices = new VertexPositionNormalTexture[(stacks + 1) * (slices + 1)];

            int v = 0;
            for (int i = 0; i <= stacks; i++)
            {
                float phi = MathHelper.Pi * i / stacks;          // 0 at the north pole, PI at the south pole
                float sinPhi = (float)Math.Sin(phi);
                float cosPhi = (float)Math.Cos(phi);

                for (int j = 0; j <= slices; j++)
                {
                    float theta = MathHelper.TwoPi * j / slices;
                    var position = new Vector3(
                        sinPhi * (float)Math.Cos(theta),
                        cosPhi,
                        sinPhi * (float)Math.Sin(theta));

                    // U runs from 1 down to 0 as theta grows, so that longitude increases to the right (east) as seen
                    // from outside the sphere. Without the flip a world map would appear mirrored.
                    vertices[v++] = new VertexPositionNormalTexture(
                        position,
                        position, // unit sphere: normal == position
                        new Vector2(1f - (float)j / slices, (float)i / stacks));
                }
            }

            indices = new short[stacks * slices * 6];
            int n = 0;
            for (int i = 0; i < stacks; i++)
            {
                for (int j = 0; j < slices; j++)
                {
                    int a = i * (slices + 1) + j;   // current ring
                    int b = a + slices + 1;         // ring below

                    indices[n++] = (short)a;
                    indices[n++] = (short)b;
                    indices[n++] = (short)(a + 1);

                    indices[n++] = (short)(a + 1);
                    indices[n++] = (short)b;
                    indices[n++] = (short)(b + 1);
                }
            }
        }

        /// <summary>Draws the sphere with whatever world matrix/material the effect currently holds.</summary>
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
