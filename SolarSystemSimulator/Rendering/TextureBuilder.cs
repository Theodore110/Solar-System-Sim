using System;
using Microsoft.Xna.Framework.Graphics;
using SolarSystemSimulator.Visualization;

namespace SolarSystemSimulator.Rendering
{
    /// <summary>
    /// Turns the RGBA pixel arrays made by the core library into GPU textures. Pixels are tightly packed bytes in
    /// R, G, B, A order, which is exactly the memory layout of <see cref="SurfaceFormat.Color"/>.
    /// </summary>
    public static class TextureBuilder
    {
        /// <summary>A texture with a single level (no mipmaps).</summary>
        public static Texture2D Create(GraphicsDevice device, byte[] rgba, int width, int height)
        {
            Validate(device, rgba, width, height);

            var texture = new Texture2D(device, width, height, false, SurfaceFormat.Color);
            texture.SetData(rgba);
            return texture;
        }

        /// <summary>
        /// A texture with a full chain of mipmaps, so a planet that is only a few pixels wide is sampled from a
        /// matching small copy instead of flickering as it rotates.
        /// </summary>
        public static Texture2D CreateMipmapped(GraphicsDevice device, byte[] rgba, int width, int height)
        {
            Validate(device, rgba, width, height);

            byte[][] chain = TextureMips.Build(rgba, width, height);
            var texture = new Texture2D(device, width, height, true, SurfaceFormat.Color);
            for (int level = 0; level < chain.Length; level++)
            {
                texture.SetData(level, null, chain[level], 0, chain[level].Length);
            }

            return texture;
        }

        private static void Validate(GraphicsDevice device, byte[] rgba, int width, int height)
        {
            if (device == null) throw new ArgumentNullException(nameof(device));
            if (rgba == null) throw new ArgumentNullException(nameof(rgba));
            if (width < 1 || height < 1) throw new ArgumentOutOfRangeException(nameof(width), "The texture needs a positive size.");
            if (rgba.Length != width * height * 4) throw new ArgumentException("The array does not hold width * height RGBA pixels.", nameof(rgba));
        }
    }
}
