namespace SolarSystemSimulator.CelestialBodies
{
    /// <summary>
    /// A simple 8-bit RGB colour. The core library must not depend on MonoGame, so bodies
    /// carry this neutral type and the renderer (Stage 6) converts it to a MonoGame Color.
    /// </summary>
    public readonly struct BodyColor
    {
        public readonly byte R;
        public readonly byte G;
        public readonly byte B;

        public BodyColor(byte r, byte g, byte b)
        {
            R = r;
            G = g;
            B = b;
        }

        public static readonly BodyColor White = new BodyColor(255, 255, 255);
    }
}
