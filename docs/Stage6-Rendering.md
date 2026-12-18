# Stage 6 - 3D renderer, planet meshes, lighting and starfield

## What is drawn, and where the code lives

| Thing | Core library (no MonoGame, unit-tested) | Main project (MonoGame) |
|---|---|---|
| Display scale | `Visualization/VisualizationScale.cs` | used by every renderer |
| Sunlight brightness | `Visualization/SunlightModel.cs` | `Rendering/LightingManager.cs` |
| Planet/moon/Sun surfaces | `Visualization/Noise.cs`, `SurfaceTextureGenerator.cs`, `TextureMips.cs` | `Rendering/PlanetRenderer.cs`, `TextureBuilder.cs`, `SphereMesh.cs` |
| Saturn's rings | `Data/RingSystemData.cs`, `Visualization/RingTextureGenerator.cs` | `Rendering/RingMesh.cs` (drawn by `PlanetRenderer`) |
| Sun glow | `Visualization/GlowTextureGenerator.cs` | `Rendering/SunGlowRenderer.cs` |
| Starfield | `Visualization/StarfieldGenerator.cs` | `Rendering/StarfieldRenderer.cs` |
| Time control | `Simulation/SimulationClock.cs` | `Game1.cs` |
| Camera-relative rendering | - | `Camera/Camera3D.cs` |

## The display scale (the only place picture and physics differ)

The simulation uses SI metres in double precision. The picture uses a documented scale; nothing in it feeds back
into the physics.

1. **Heliocentric positions are linear**: render = metres / 1 AU x 10. Orbit shapes, tilts and relative spacing are
   exact. Mercury is 3.9 units from the Sun, Earth 10, Jupiter 52, Neptune 301.
2. **Body radii use a square-root scale**: radius = 0.12 x sqrt(R / R_Earth), minimum 0.01. Size order is preserved
   (a test checks every pair). The Sun is 10x, not 109x, the Earth's radius. All bodies are drawn far larger than
   their true size relative to the distances; at true scale the Earth would be 0.0004 units across.
3. **Moon distances are compressed but directions are not**: the moon is drawn along its true direction from the
   planet at distance `R_planet_drawn x (1.5 + 0.8 x sqrt(d / R_planet))`. Order, orbit orientation, inclination and
   phase are exactly as simulated. Moons are always outside their planet, and Saturn's moons outside the rings.

Spin and tilt are never scaled; angles come straight from the simulation.

## Lighting

BasicEffect has directional lights only. Every body is tiny compared with its distance from the Sun, so rays are
parallel to within about a degree across one body. Each body therefore gets its own directional light pointing from
the Sun to that body. Result: bright day side, dark night side, correct terminator, direction changes as bodies orbit.

Two different brightness numbers are kept apart:

* **True irradiance** `L / (4 pi d^2)`: 1361 W/m^2 at 1 AU, 1/900 of that at Neptune (for the information panel).
* **Visual intensity** `(1 AU / d)^0.5`, clamped to [0.35, 1.6]: the number the renderer uses. A monitor cannot show a
  900:1 range, so the displayed falloff is gentler than the physical one. Documented, not hidden.

Not modelled: planet shadows on rings or moons (no eclipses), rings' shadow on Saturn, specular highlights.

## Float precision: camera-relative rendering

The scene is about 600 units wide but the camera must go 0.03 units from a moon. A float has ~7 digits, so a moon
300 units from the origin would jitter. The camera keeps its target in double precision and every object is drawn at
`(position - target)`, converted to float after the subtraction. `Camera3D.View` is the view matrix for that
camera-relative space. The near plane is 2% of the camera distance and the far plane follows the scene size, which
keeps depth precision good at every zoom.

## Textures

All surfaces are generated procedurally at start-up (about 0.5-1.5 s, depending on how many CPU cores are available). They are **artistic**, not photographs: Earth
has noise-made continents, Jupiter has bands and a red storm, the Moon has maria and craters, Iapetus is dark on one
side, and so on. Colours come from the body colours in `SolarSystemData`. Textures use mipmaps so distant bodies
do not flicker. Real maps can replace them later (the mesh's texture coordinates are standard equirectangular, east to
the right).

## Starfield

Procedural: 4,000 stars, about half concentrated in a band along the plane of the Milky Way (pole at ecliptic
longitude 180 deg, latitude 29.8 deg, i.e. the plane is tilted 60.2 deg from the ecliptic). It is NOT a star
catalogue; constellations are not real. Stars are at infinity: only the camera's viewing direction matters.

## Time

`SimulationClock` converts real time to simulated time (1 h/s up to 60 days/s). The window updates 60 times a
second; the physics world splits the requested simulated time into steps of at most 55 s (set by Phobos). A year
costs about 2 s of CPU, so 60 days/s uses roughly a third of one core. Stage 9 adds the real controls.

## Controls in this stage (temporary until Stages 8 and 9)

Tab / Shift+Tab focus next/previous body (Sun, planets, moons), Space pause, +/- speed, drag rotate, wheel zoom,
R reset to the Sun, Esc quit. The window title shows date, speed, focus and FPS.

## Debugging

* **Black window or crash at start-up**: the GPU must support the HiDef profile. If it does not, change
  `GraphicsProfile.HiDef` to `Reach` in `Game1.cs` (sphere meshes and textures still work; MSAA may be unavailable).
* **Planets look flat/unlit**: check that `LightingManager.ApplySunlight` is called (it is for every non-Sun body) and that
  the Sun is body index 0 in `SolarSystem.World.Bodies`.
* **Textures look mirrored or upside down**: `SphereMesh` flips U, and `SurfaceTextureGenerator` uses the matching
  mapping; if you replace either, change both.
* **Rings invisible from one side**: the ring mesh has two layers, one per side; check `RasterizerState.CullCounterClockwise`.
* **"The simulation became numerically unstable"** in the window title: the physics world detected a non-finite value
  and stopped; reduce `MaxTimeStep` or check initial conditions.
* **Slow start-up**: reduce the texture sizes in `PlanetRenderer.ChooseTextureSize`.
