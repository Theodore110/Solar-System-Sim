using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SolarSystemSimulator.Camera;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Data;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Trajectories;
using SolarSystemSimulator.Visualization;

namespace SolarSystemSimulator.Rendering
{
    /// <summary>
    /// Draws the Sun, the planets, the moons and Saturn's rings.
    ///
    /// Every body is the same unit sphere mesh with its own texture, size, position and orientation:
    ///   world = Scale(drawn radius) * RotationY(spin angle) * RotationZ(tilt) * Translation(camera-relative position)
    /// Reading right to left in the row-vector convention MonoGame uses: the sphere is spun about its own pole by the
    /// angle the simulation computed, the pole is tilted to the body's axis, and the result is moved to where the
    /// body is. Nothing about the motion or spin is invented here; it all comes from the physics world.
    ///
    /// Positions and sizes come from <see cref="VisualizationScale"/> (the documented display scale). Positions are
    /// refreshed by <see cref="UpdatePositions"/> once per frame, after the physics has advanced, and are drawn
    /// CAMERA-RELATIVE (see <see cref="Camera3D"/>).
    ///
    /// Surface textures are painted once at start-up by the core library's procedural generators. Texture arrays
    /// are generated on several threads; all GPU calls stay on the main thread.
    /// </summary>
    public sealed class PlanetRenderer : IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly SolarSystem _system;
        private readonly VisualizationScale _scale;
        private readonly LightingManager _lighting;
        private readonly IReadOnlyList<CelestialBody> _bodies;
        private readonly SphereMesh _sphere;
        private readonly BasicEffect _effect;
        private readonly Texture2D[] _surfaces;
        private readonly Vector3d[] _positions;
        private readonly float[] _radii;

        private readonly RingMesh _ringMesh;
        private readonly Texture2D _ringTexture;
        private readonly int _ringBodyIndex = -1;

        public PlanetRenderer(GraphicsDevice device, SolarSystem system, VisualizationScale scale, LightingManager lighting)
        {
            _device = device ?? throw new ArgumentNullException(nameof(device));
            _system = system ?? throw new ArgumentNullException(nameof(system));
            _scale = scale ?? throw new ArgumentNullException(nameof(scale));
            _lighting = lighting ?? throw new ArgumentNullException(nameof(lighting));
            _bodies = system.World.Bodies;

            int count = _bodies.Count;
            _positions = new Vector3d[count];
            _radii = new float[count];
            _surfaces = new Texture2D[count];

            // 1. Paint all surfaces (CPU, in parallel).
            var pixels = new byte[count][];
            var widths = new int[count];
            var heights = new int[count];
            for (int i = 0; i < count; i++)
            {
                CelestialBody body = _bodies[i];
                _radii[i] = (float)_scale.RenderRadius(body);
                ChooseTextureSize(body, out widths[i], out heights[i]);
            }

            Parallel.For(0, count, i =>
            {
                CelestialBody body = _bodies[i];
                pixels[i] = SurfaceTextureGenerator.Generate(
                    SurfaceStyles.For(body.Name), body.Color, widths[i], heights[i], 1000 + i);
            });

            // 2. Upload to the GPU (main thread).
            for (int i = 0; i < count; i++)
            {
                _surfaces[i] = TextureBuilder.CreateMipmapped(_device, pixels[i], widths[i], heights[i]);
            }

            _sphere = new SphereMesh(_device, stacks: 40, slices: 80);
            _effect = new BasicEffect(_device)
            {
                TextureEnabled = true,
                VertexColorEnabled = false,
                World = Matrix.Identity
            };

            // 3. Saturn's rings (any planet that has a ring system in the data).
            for (int i = 0; i < count; i++)
            {
                RingSystem rings = RingSystemData.For(_bodies[i].Name);
                if (rings == null) continue;

                float planetRadiusKm = (float)(_bodies[i].Radius / 1000.0);
                _ringMesh = new RingMesh(_device, (float)rings.InnerRadiusKm / planetRadiusKm, (float)rings.OuterRadiusKm / planetRadiusKm);
                byte[] strip = RingTextureGenerator.Generate(rings, 1024, 2, 7);
                _ringTexture = TextureBuilder.CreateMipmapped(_device, strip, 1024, 2);
                _ringBodyIndex = i;
                break;
            }

            UpdatePositions();
        }

        /// <summary>
        /// When set and active, only the Sun, the isolated planet and its moons are drawn (the physics still simulates
        /// every body; this only hides the others on screen).
        /// </summary>
        public IsolationFilter Isolation { get; set; }

        /// <summary>Number of bodies drawn (the Sun, planets and moons, in physics-world order).</summary>
        public int BodyCount => _bodies.Count;

        /// <summary>Where the body with this physics-world index is drawn, in render space (double precision).</summary>
        public Vector3d GetRenderPosition(int bodyIndex)
        {
            return _positions[bodyIndex];
        }

        /// <summary>The drawn radius of the body with this physics-world index, in render units.</summary>
        public float GetRenderRadius(int bodyIndex)
        {
            return _radii[bodyIndex];
        }

        /// <summary>Recomputes every body's drawn position from the physics state. Call once per frame after advancing the physics.</summary>
        public void UpdatePositions()
        {
            for (int i = 0; i < _bodies.Count; i++)
            {
                _positions[i] = _scale.RenderPosition(_bodies[i]);
            }
        }

        public void Draw(Camera3D camera)
        {
            if (camera == null) throw new ArgumentNullException(nameof(camera));

            _device.DepthStencilState = DepthStencilState.Default;
            _device.RasterizerState = RasterizerState.CullCounterClockwise;
            _device.BlendState = BlendState.Opaque;
            _device.SamplerStates[0] = SamplerState.LinearWrap;

            _effect.View = camera.View;
            _effect.Projection = camera.Projection;

            Vector3d sunPosition = _positions[0];
            CelestialBody sun = _bodies[0];

            for (int i = 0; i < _bodies.Count; i++)
            {
                CelestialBody body = _bodies[i];
                if (Isolation != null && !Isolation.IsVisible(body)) continue;

                Vector3 relative = camera.ToCameraRelative(_positions[i]);

                Matrix world =
                    Matrix.CreateScale(_radii[i]) *
                    Matrix.CreateRotationY((float)body.RotationAngle) *
                    Matrix.CreateRotationZ(AxisRotation(body)) *
                    Matrix.CreateTranslation(relative);

                _effect.World = world;
                _effect.Texture = _surfaces[i];

                if (i == 0)
                {
                    _lighting.ApplyEmissive(_effect);
                }
                else
                {
                    Vector3d sunToBody = _positions[i] - sunPosition;
                    _lighting.ApplySunlight(
                        _effect,
                        new Vector3((float)sunToBody.X, (float)sunToBody.Y, (float)sunToBody.Z),
                        body.DistanceTo(sun));
                }

                _sphere.Draw(_effect);
            }

            DrawRings(camera, sunPosition, sun);
        }

        /// <summary>
        /// Rotation about +Z that carries the sphere's pole (+Y) onto the body's spin axis. The core library defines every
        /// axis by a tilt away from ecliptic north in the X-Y plane, axis = (sin t, cos t, 0), so the angle is found
        /// from the axis itself and works for tilts beyond 90 degrees (Venus, Uranus, Pluto-like cases) as well.
        /// </summary>
        private static float AxisRotation(CelestialBody body)
        {
            Vector3d axis = body.RotationAxis;
            return (float)Math.Atan2(-axis.X, axis.Y);
        }

        private void DrawRings(Camera3D camera, Vector3d sunPosition, CelestialBody sun)
        {
            if (_ringMesh == null) return;

            CelestialBody planet = _bodies[_ringBodyIndex];
            if (Isolation != null && !Isolation.IsVisible(planet)) return;

            Vector3 relative = camera.ToCameraRelative(_positions[_ringBodyIndex]);

            _effect.World =
                Matrix.CreateScale(_radii[_ringBodyIndex]) *
                Matrix.CreateRotationZ(AxisRotation(planet)) *
                Matrix.CreateTranslation(relative);
            _effect.Texture = _ringTexture;

            Vector3d sunToBody = _positions[_ringBodyIndex] - sunPosition;
            _lighting.ApplySunlight(
                _effect,
                new Vector3((float)sunToBody.X, (float)sunToBody.Y, (float)sunToBody.Z),
                planet.DistanceTo(sun));

            // The rings are translucent: blend them over what is behind, test against the planet's depth (so the
            // planet hides the part of the rings behind it) but do not write depth (so they never hide anything).
            _device.BlendState = BlendState.AlphaBlend;
            _device.DepthStencilState = DepthStencilState.DepthRead;
            _device.SamplerStates[0] = SamplerState.LinearClamp;

            _ringMesh.Draw(_effect);
        }

        /// <summary>Bigger bodies get finer textures: the Sun and gas giants 1024x512, other planets and large moons 512x256, small moons 256x128.</summary>
        private static void ChooseTextureSize(CelestialBody body, out int width, out int height)
        {
            if (body.Radius > 5e7)
            {
                width = 1024;
                height = 512;
            }
            else if (body.Radius > 2e6)
            {
                width = 512;
                height = 256;
            }
            else
            {
                width = 256;
                height = 128;
            }
        }

        public void Dispose()
        {
            _sphere.Dispose();
            _effect.Dispose();
            foreach (Texture2D texture in _surfaces) texture?.Dispose();
            _ringMesh?.Dispose();
            _ringTexture?.Dispose();
        }
    }
}
