using Microsoft.Xna.Framework.Graphics;

namespace SolarSystemSimulator.Rendering
{
    /// <summary>Blend states shared by the renderers (created once, never per frame).</summary>
    public static class BlendStates
    {
        /// <summary>
        /// Adds the source colour to what is already on screen: result = source + destination. Unlike MonoGame's
        /// built-in <see cref="BlendState.Additive"/> it does NOT multiply the source by its alpha first, which suits
        /// the glow and star sprites whose colours are already premultiplied.
        /// </summary>
        public static readonly BlendState AdditivePremultiplied = new BlendState
        {
            ColorSourceBlend = Blend.One,
            AlphaSourceBlend = Blend.One,
            ColorDestinationBlend = Blend.One,
            AlphaDestinationBlend = Blend.One
        };
    }
}
