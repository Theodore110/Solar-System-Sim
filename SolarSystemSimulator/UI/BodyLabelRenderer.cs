using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SolarSystemSimulator.Camera;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Rendering;
using SolarSystemSimulator.Trajectories;
using SolarSystemSimulator.Visualization;

namespace SolarSystemSimulator.UI
{
    /// <summary>
    /// Writes each body's name next to it on the screen.
    ///
    /// The 3D position of each body is projected to pixels with <see cref="ScreenProjector"/> (the same maths as the camera's
    /// view and projection matrices). Labels are placed to the right of the body's drawn edge; where two would overlap,
    /// <see cref="LabelLayout"/> keeps the more important one: the focused body first, then the Sun, then planets, then
    /// moons. Bodies that are smaller than 2 pixels also get a small square marker so that they can be found at all.
    /// The planet names (and the Sun's) and the moon names are separate switches, <see cref="ShowPlanetLabels"/> and
    /// <see cref="ShowMoonLabels"/>; a body whose switch is off gets neither a name nor a marker.
    /// Moon labels appear only when <see cref="DetailPolicy"/> allows (camera near the planet, or that planet isolated),
    /// and nothing is drawn for bodies hidden by the <see cref="IsolationFilter"/>.
    ///
    /// <see cref="Draw"/> must be called between <see cref="TextRenderer.Begin"/> and <see cref="TextRenderer.End"/>.
    /// </summary>
    public sealed class BodyLabelRenderer
    {
        private static readonly Color LabelColor = new Color(225, 232, 245, 255);
        private static readonly Color FocusColor = new Color(255, 215, 110, 255);

        private readonly IReadOnlyList<CelestialBody> _bodies;
        private readonly PlanetRenderer _planets;
        private readonly IsolationFilter _isolation;
        private readonly DetailPolicy _policy;
        private readonly OrbitRenderer _orbits;
        private readonly TextRenderer _text;
        private readonly LabelLayout _layout = new LabelLayout();

        // Per-body scratch values for one frame (allocated once).
        private readonly int[] _slot;
        private readonly int[] _labelX;
        private readonly int[] _labelY;
        private readonly int[] _markerX;
        private readonly int[] _markerY;
        private readonly bool[] _needsMarker;

        public BodyLabelRenderer(
            SolarSystem system,
            PlanetRenderer planets,
            IsolationFilter isolation,
            DetailPolicy policy,
            OrbitRenderer orbits,
            TextRenderer text)
        {
            if (system == null) throw new ArgumentNullException(nameof(system));
            _bodies = system.World.Bodies;
            _planets = planets ?? throw new ArgumentNullException(nameof(planets));
            _isolation = isolation ?? throw new ArgumentNullException(nameof(isolation));
            _policy = policy ?? throw new ArgumentNullException(nameof(policy));
            _orbits = orbits ?? throw new ArgumentNullException(nameof(orbits));
            _text = text ?? throw new ArgumentNullException(nameof(text));

            int count = _bodies.Count;
            _slot = new int[count];
            _labelX = new int[count];
            _labelY = new int[count];
            _markerX = new int[count];
            _markerY = new int[count];
            _needsMarker = new bool[count];
        }

        /// <summary>Whether the names of the Sun and the planets are drawn.</summary>
        public bool ShowPlanetLabels { get; set; } = true;

        /// <summary>Whether the names of the moons are drawn.</summary>
        public bool ShowMoonLabels { get; set; } = true;

        /// <param name="projector">Projection for the current camera, shared with picking and the selection indicators.</param>
        public void Draw(Camera3D camera, ScreenProjector projector, Viewport viewport, int focusIndex)
        {
            if (camera == null) throw new ArgumentNullException(nameof(camera));
            if (projector == null) throw new ArgumentNullException(nameof(projector));
            if (viewport.Width < 1 || viewport.Height < 1) return; // minimised window

            int scale = TextRenderer.ScaleFor(viewport.Height);
            int lineHeight = BitmapFont.LineHeight(scale);
            Vector3d cameraPosition = camera.Position;

            _layout.Clear();
            for (int i = 0; i < _bodies.Count; i++)
            {
                _slot[i] = -1;
                _needsMarker[i] = false;

                CelestialBody body = _bodies[i];
                if (body.Type == BodyType.Moon ? !ShowMoonLabels : !ShowPlanetLabels) continue;
                if (!_isolation.IsVisible(body) || !_policy.IsDetailVisible(body, cameraPosition)) continue;

                Vector3d relative = _planets.GetRenderPosition(i) - camera.Target;
                if (!projector.TryProject(relative, out double x, out double y, out double depth)) continue;
                if (!projector.IsOnScreen(x, y, 300.0)) continue;

                double radiusPixels = _planets.GetRenderRadius(i) * projector.PixelsPerUnit(depth);
                double reach = Math.Max(radiusPixels, 2.0 * scale);

                _labelX[i] = (int)(x + reach + 4.0 * scale);
                _labelY[i] = (int)(y - lineHeight / 2.0);
                _markerX[i] = (int)x;
                _markerY[i] = (int)y;
                _needsMarker[i] = radiusPixels < 2.0;

                _slot[i] = _layout.Add(
                    _labelX[i],
                    _labelY[i],
                    BitmapFont.MeasureWidth(body.Name, scale),
                    lineHeight,
                    Priority(i, body, focusIndex));
            }

            _layout.Resolve(viewport.Width, viewport.Height);

            int markerSize = Math.Max(2, scale + 1);
            for (int i = 0; i < _bodies.Count; i++)
            {
                if (_slot[i] < 0) continue;

                Color color = i == focusIndex ? FocusColor : LabelColor;

                if (_needsMarker[i])
                {
                    _text.FillRect(_markerX[i] - markerSize / 2, _markerY[i] - markerSize / 2, markerSize, markerSize, _orbits.GetColor(_bodies[i]));
                }

                if (_layout.IsVisible(_slot[i]))
                {
                    _text.DrawText(_bodies[i].Name, _labelX[i], _labelY[i], color, scale);
                }
            }
        }

        private static double Priority(int index, CelestialBody body, int focusIndex)
        {
            if (index == focusIndex) return 100.0;
            if (body.Type == BodyType.Star) return 90.0;
            if (body.Type == BodyType.Moon) return 10.0 - index * 0.001;
            return 50.0 - index * 0.01;
        }
    }
}
