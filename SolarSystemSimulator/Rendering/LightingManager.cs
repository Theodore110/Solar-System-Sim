using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SolarSystemSimulator.Visualization;

namespace SolarSystemSimulator.Rendering
{
    /// <summary>
    /// Lights every body with the Sun.
    ///
    /// MonoGame's BasicEffect supports directional lights only, not point lights. The Sun is a point light, but
    /// every body is tiny compared with its distance from the Sun (Mercury is drawn 0.07 units wide at 3.9 units
    /// from it), so across one body the rays are parallel to within about a degree. Giving each body its OWN
    /// directional light, pointing from the Sun to that body, is therefore an excellent point-light stand-in, and it
    /// needs no custom shader. The result is a bright day side, a dark night side and a smooth terminator on every
    /// planet and moon, with the shading direction changing as bodies orbit.
    ///
    /// Brightness comes from <see cref="SunlightModel.VisualIntensity"/>; the physical flux (W/m^2) is available
    /// from <see cref="SunlightModel.TrueIrradiance"/> for the information panel.
    /// </summary>
    public sealed class LightingManager
    {
        private readonly SunlightModel _model;
        private readonly Vector3 _sunColor;
        private readonly Vector3 _ambient;

        /// <param name="ambient">Faint all-round light so the night side is dim, not pure black (0 to 1).</param>
        public LightingManager(SunlightModel model, Vector3 sunColor, float ambient = 0.045f)
        {
            _model = model ?? throw new ArgumentNullException(nameof(model));
            _sunColor = sunColor;
            _ambient = new Vector3(ambient);
        }

        public SunlightModel Model => _model;

        /// <summary>
        /// Prepares <paramref name="effect"/> to draw a body lit by the Sun.
        /// </summary>
        /// <param name="sunToBody">
        /// Vector from the Sun's centre to the body's centre in render space. It is computed in double precision by the
        /// caller (before any conversion to float), so the shading stays exact even when the camera is far from the
        /// origin. It is the direction the light TRAVELS, and need not be normalised.
        /// </param>
        /// <param name="distanceFromSunMetres">True distance from the Sun, which sets the brightness.</param>
        public void ApplySunlight(BasicEffect effect, Vector3 sunToBody, double distanceFromSunMetres)
        {
            if (effect == null) throw new ArgumentNullException(nameof(effect));

            Vector3 direction = sunToBody;
            if (direction.LengthSquared() < 1e-12f)
            {
                direction = new Vector3(0f, 0f, -1f);
            }
            else
            {
                direction.Normalize();
            }

            float intensity = (float)_model.VisualIntensity(distanceFromSunMetres);

            effect.LightingEnabled = true;
            effect.PreferPerPixelLighting = true;
            effect.AmbientLightColor = _ambient;
            effect.DiffuseColor = Vector3.One;     // the texture supplies the colour
            effect.EmissiveColor = Vector3.Zero;
            effect.SpecularColor = Vector3.Zero;

            effect.DirectionalLight0.Enabled = true;
            effect.DirectionalLight0.Direction = direction;
            effect.DirectionalLight0.DiffuseColor = _sunColor * intensity;
            effect.DirectionalLight0.SpecularColor = Vector3.Zero;
            effect.DirectionalLight1.Enabled = false;
            effect.DirectionalLight2.Enabled = false;
        }

        /// <summary>Prepares <paramref name="effect"/> to draw a self-luminous body (the Sun): no lighting at all.</summary>
        public void ApplyEmissive(BasicEffect effect)
        {
            if (effect == null) throw new ArgumentNullException(nameof(effect));

            effect.LightingEnabled = false;
            effect.DiffuseColor = Vector3.One;
            effect.EmissiveColor = Vector3.Zero;
            effect.SpecularColor = Vector3.Zero;
        }
    }
}
