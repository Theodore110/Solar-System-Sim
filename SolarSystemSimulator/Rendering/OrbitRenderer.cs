using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using SolarSystemSimulator.Camera;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Trajectories;
using SolarSystemSimulator.Visualization;

namespace SolarSystemSimulator.Rendering
{
    /// <summary>
    /// Draws, for every planet and moon (as selected by the <see cref="IsolationFilter"/> and <see cref="DetailPolicy"/>):
    ///
    ///  * TRAIL: the recent path, joined from the positions the physics actually produced (see <see cref="TrailRecorder"/>).
    ///    It fades from invisible at the oldest point to opaque at the body, so a bounded history never shows a hard end.
    ///  * ORBIT CURVE: the ellipse the body would follow if only its parent's gravity acted, computed from the body's
    ///    CURRENT simulated position and velocity (<see cref="OrbitPath"/>). It is faint and shows the whole orbit at once,
    ///    including the part not travelled yet. Where the bright trail strays from it, the difference is real physics
    ///    (other planets, moons, the Sun's motion), because the trail comes from the simulation and the curve from a two-body formula.
    ///  * VELOCITY ARROW (green): the direction the body is moving relative to its parent.
    ///  * GRAVITY ARROW (orange): the direction of the parent's gravitational pull.
    ///
    /// Everything is stored and computed as an offset from the PARENT and drawn at the parent's current drawn position
    /// with the same distance mapping as the body itself (<see cref="VisualizationScale.RenderOffset"/>), so trails stay
    /// attached to a moving planet and moon orbits are drawn at the same compressed scale as the moons.
    ///
    /// Nothing here is allocated per frame; arrays are created in the constructor.
    /// </summary>
    public sealed class OrbitRenderer
    {
        private const int PlanetCurveSegments = 256;
        private const int MoonCurveSegments = 128;

        private static readonly Color VelocityColor = new Color(90, 255, 130, 255);
        private static readonly Color GravityColor = new Color(255, 150, 60, 255);

        // Moon orbits cycle through these so neighbouring moons of one planet are told apart.
        private static readonly Color[] MoonPalette =
        {
            new Color(90, 220, 255, 255), new Color(255, 170, 70, 255), new Color(170, 255, 110, 255),
            new Color(255, 110, 200, 255), new Color(255, 235, 90, 255), new Color(170, 140, 255, 255)
        };

        private readonly SolarSystem _system;
        private readonly VisualizationScale _scale;
        private readonly TrailRecorder _recorder;
        private readonly IsolationFilter _isolation;
        private readonly DetailPolicy _policy;
        private readonly LineBatch _lines;
        private readonly Vector3d[] _curve = new Vector3d[PlanetCurveSegments + 1];
        private readonly Color[] _colors;

        public OrbitRenderer(
            SolarSystem system,
            VisualizationScale scale,
            TrailRecorder recorder,
            IsolationFilter isolation,
            DetailPolicy policy,
            LineBatch lines)
        {
            _system = system ?? throw new ArgumentNullException(nameof(system));
            _scale = scale ?? throw new ArgumentNullException(nameof(scale));
            _recorder = recorder ?? throw new ArgumentNullException(nameof(recorder));
            _isolation = isolation ?? throw new ArgumentNullException(nameof(isolation));
            _policy = policy ?? throw new ArgumentNullException(nameof(policy));
            _lines = lines ?? throw new ArgumentNullException(nameof(lines));

            _colors = new Color[recorder.Trails.Count];
            for (int i = 0; i < _colors.Length; i++)
            {
                _colors[i] = ChooseColor(recorder.Trails[i].Body);
            }
        }

        public bool ShowTrails { get; set; } = true;
        public bool ShowOrbits { get; set; } = true;
        public bool ShowVelocity { get; set; } = true;
        public bool ShowGravity { get; set; }

        /// <summary>The colour used for a body's trail, curve and label marker.</summary>
        public Color GetColor(CelestialBody body)
        {
            Trail trail = _recorder.GetTrail(body);
            if (trail == null) return Color.White;

            IReadOnlyList<Trail> trails = _recorder.Trails;
            for (int i = 0; i < trails.Count; i++)
            {
                if (ReferenceEquals(trails[i], trail)) return _colors[i];
            }

            return Color.White;
        }

        public void Draw(Camera3D camera)
        {
            if (camera == null) throw new ArgumentNullException(nameof(camera));
            if (!ShowTrails && !ShowOrbits && !ShowVelocity && !ShowGravity) return;

            Vector3d cameraPosition = camera.Position;
            IReadOnlyList<Trail> trails = _recorder.Trails;

            _lines.Begin(camera);
            for (int t = 0; t < trails.Count; t++)
            {
                Trail trail = trails[t];
                CelestialBody body = trail.Body;
                if (!_isolation.IsVisible(body) || !_policy.IsDetailVisible(body, cameraPosition)) continue;

                Vector3d anchor = _scale.RenderAnchor(body);
                Color color = _colors[t];

                if (ShowOrbits) DrawCurve(camera, trail, anchor, color);
                if (ShowTrails) DrawTrail(camera, trail, anchor, color);
                if (ShowVelocity || ShowGravity) DrawArrows(camera, body);
            }

            _lines.End();
        }

        /// <summary>The faint ellipse computed from the body's present simulated state.</summary>
        private void DrawCurve(Camera3D camera, Trail trail, Vector3d anchor, Color color)
        {
            CelestialBody body = trail.Body;
            CelestialBody parent = trail.Parent;

            double mu = PhysicsConstants.GravitationalConstant * (parent.Mass + body.Mass);
            int segments = body.Type == BodyType.Moon ? MoonCurveSegments : PlanetCurveSegments;
            int count = OrbitPath.Sample(body.Position - parent.Position, body.Velocity - parent.Velocity, mu, segments, _curve);
            if (count < 2) return; // not on a closed orbit right now (nothing to draw)

            Color faint = LineBatch.Premultiply(color, 0.35f);
            Vector3 previous = ToCameraRelative(camera, body, anchor, _curve[0]);
            for (int i = 1; i < count; i++)
            {
                Vector3 current = ToCameraRelative(camera, body, anchor, _curve[i]);
                _lines.AddLine(previous, current, faint);
                previous = current;
            }
        }

        /// <summary>The bright path the body has actually followed, oldest point faded out.</summary>
        private void DrawTrail(Camera3D camera, Trail trail, Vector3d anchor, Color color)
        {
            CelestialBody body = trail.Body;
            TrailBuffer buffer = trail.Buffer;
            int count = buffer.Count;
            if (count < 1) return;

            float lastIndex = Math.Max(1, count - 1);
            Vector3 previous = ToCameraRelative(camera, body, anchor, buffer.GetOffset(0));
            Color previousColor = LineBatch.Premultiply(color, Fade(0f));

            for (int i = 1; i < count; i++)
            {
                Vector3 current = ToCameraRelative(camera, body, anchor, buffer.GetOffset(i));
                Color currentColor = LineBatch.Premultiply(color, Fade(i / lastIndex));
                _lines.AddLine(previous, current, previousColor, currentColor);
                previous = current;
                previousColor = currentColor;
            }

            // The newest sample can be up to one sampling interval old; finish the line at the body's present position.
            _lines.AddLine(previous, camera.ToCameraRelative(_scale.RenderPosition(body)), previousColor, LineBatch.Premultiply(color, 1f));
        }

        private static float Fade(float age01)
        {
            return 0.05f + 0.95f * age01;
        }

        private void DrawArrows(Camera3D camera, CelestialBody body)
        {
            Vector3 position = camera.ToCameraRelative(_scale.RenderPosition(body));
            Vector3 cameraOffset = camera.Offset;
            float radius = (float)_scale.RenderRadius(body);

            // Constant apparent size: about 7 % of the distance to the camera, but never shorter than the body's own radius.
            float depth = (position - cameraOffset).Length();
            float length = Math.Max(depth * 0.07f, radius * 0.9f);

            if (ShowVelocity)
            {
                DrawArrow(position, ToVector3(_scale.RenderVelocityDirection(body)), radius, length, cameraOffset, VelocityColor);
            }

            if (ShowGravity)
            {
                DrawArrow(position, ToVector3(_scale.RenderGravityDirection(body)), radius, length, cameraOffset, GravityColor);
            }
        }

        /// <summary>A line from the body's surface along <paramref name="direction"/> with a two-barb head that always faces the camera.</summary>
        private void DrawArrow(Vector3 bodyCentre, Vector3 direction, float bodyRadius, float length, Vector3 cameraOffset, Color color)
        {
            if (direction.LengthSquared() < 0.25f) return; // zero direction: nothing to show

            Vector3 start = bodyCentre + direction * (bodyRadius * 1.05f);
            Vector3 end = start + direction * length;

            Vector3 toBody = bodyCentre - cameraOffset;
            Vector3 side = Vector3.Cross(direction, toBody);
            if (side.LengthSquared() < 1e-12f)
            {
                side = Vector3.Cross(direction, Vector3.Up); // arrow points straight at or away from the camera
                if (side.LengthSquared() < 1e-12f) side = Vector3.Right;
            }

            side = Vector3.Normalize(side);
            float head = length * 0.22f;
            Vector3 back = end - direction * head;

            _lines.AddLine(start, end, color);
            _lines.AddLine(end, back + side * (head * 0.45f), color);
            _lines.AddLine(end, back - side * (head * 0.45f), color);
        }

        /// <summary>
        /// A stored offset from the parent (metres) to a camera-relative float position: map it to render space exactly as
        /// the body is mapped, put it on the parent's drawn position, subtract the camera target in double precision, and
        /// only then convert to float.
        /// </summary>
        private Vector3 ToCameraRelative(Camera3D camera, CelestialBody body, Vector3d anchor, Vector3d physicalOffset)
        {
            return camera.ToCameraRelative(anchor + _scale.RenderOffset(body, physicalOffset));
        }

        private static Vector3 ToVector3(Vector3d v)
        {
            return new Vector3((float)v.X, (float)v.Y, (float)v.Z);
        }

        private static Color ChooseColor(CelestialBody body)
        {
            if (body is Moon moon)
            {
                int index = 0;
                foreach (Moon sibling in moon.ParentPlanet.Moons)
                {
                    if (ReferenceEquals(sibling, moon)) break;
                    index++;
                }

                return MoonPalette[index % MoonPalette.Length];
            }

            // A planet keeps its own colour, brightened so that dark bodies stay visible against the black sky.
            float r = body.Color.R / 255f, g = body.Color.G / 255f, b = body.Color.B / 255f;
            float strongest = Math.Max(r, Math.Max(g, b));
            if (strongest < 0.01f)
            {
                r = g = b = 0.7f;
            }
            else if (strongest < 0.7f)
            {
                float lift = 0.7f / strongest;
                r *= lift;
                g *= lift;
                b *= lift;
            }

            const float towardsWhite = 0.15f;
            return new Color(
                r + (1f - r) * towardsWhite,
                g + (1f - g) * towardsWhite,
                b + (1f - b) * towardsWhite,
                1f);
        }
    }
}
