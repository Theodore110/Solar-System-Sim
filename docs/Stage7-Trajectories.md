# Stage 7 - Orbital trajectories, orbit analysis and labels

## What is new, and where the code lives

| Thing | Core library (no MonoGame, unit-tested) | Main project (MonoGame) |
|---|---|---|
| Recording the path of every planet and moon | `Trajectories/TrailBuffer.cs`, `TrailRecorder.cs`; `Physics/PhysicsWorld.cs` raises `StepCompleted` | - |
| Orbit predicted from the current state | `Trajectories/OrbitPath.cs` | drawn by `Rendering/OrbitRenderer.cs` |
| Eccentricity, closest/farthest point, period comparison | `Trajectories/OrbitReport.cs` | shown by `Game1.cs` (overlay) |
| Isolating one planet and its moons | `Trajectories/IsolationFilter.cs` | `PlanetRenderer.Isolation`, `OrbitRenderer`, `BodyLabelRenderer` |
| Direction arrows | `VisualizationScale.RenderDirection / RenderVelocityDirection / RenderGravityDirection` | `OrbitRenderer` |
| Parent-relative drawing of trails | `VisualizationScale.RenderOffset / RenderAnchor` | `OrbitRenderer` |
| When moon detail is shown | `Visualization/DetailPolicy.cs` | `OrbitRenderer`, `BodyLabelRenderer` |
| Labels | `Visualization/ScreenProjector.cs`, `LabelLayout.cs` | `UI/BodyLabelRenderer.cs` |
| Text on screen | `Visualization/BitmapFont.cs` (built-in 5x7 font) | `UI/TextRenderer.cs` |
| Lines on screen | - | `Rendering/LineBatch.cs` |

## Controls (temporary, replaced by the final control scheme in Stage 9)

| Key | Action |
|---|---|
| T | trails on/off |
| O | predicted orbit curves on/off |
| V | velocity arrows on/off |
| A | gravity arrows on/off (off by default) |
| L | labels on/off |
| I | show only the focused body's planet system (press again to show everything) |
| C | clear all trail history and restart the period measurements |
| Tab / Shift+Tab | focus next / previous body (hidden bodies are skipped while isolated) |
| Space, + / - | pause, speed (unchanged) |
| R | reset the view (also ends isolation) |

## What the picture shows

* **Bright line (trail)**: the path the body really took. Its points are the body's simulated positions, recorded after
  physics steps. Nothing in it is a pre-drawn circle. It fades out toward the oldest point.
* **Faint line (orbit curve)**: the ellipse the body would follow if only its parent's gravity acted, computed from the
  body's current simulated position and velocity. It shows the whole orbit, including the part not travelled yet, so
  something is visible immediately after start-up. It is a prediction derived from the simulated state, not stored
  data. Where the bright line wanders away from it, that difference is real physics (other planets, moons, the Sun's
  motion), because the bright line comes from the simulation and the faint one from a two-body formula.
* **Green arrow**: direction of the velocity relative to the parent body.
* **Orange arrow** (key A): direction of the parent's gravitational pull.
* Arrows have a constant apparent size (about 7 % of the distance to the camera). They show direction only; the
  numbers are in the overlay and in Stage 9's panel.

## The maths

### Orbit curve from a state (`OrbitPath.Sample`)

Given the body's position **r** and velocity **v** relative to its parent, and mu = G (M_parent + m_body):

```
h = r x v                                   angular momentum (its direction is the orbit normal)
E = v^2 / 2 - mu / |r|                      specific energy
a = -mu / (2 E)                             semi-major axis (E < 0 means a closed orbit)
e = (v x h) / mu - r / |r|                  eccentricity vector, points to the closest point, length = eccentricity
P = e / |e|    Q = (h / |h|) x P            axes of the orbit in its plane (any perpendicular pair if e = 0)
b = a sqrt(1 - e^2)                         semi-minor axis
point(E') = a (cos E' - |e|) P + b sin E' Q    E' = eccentric anomaly, stepped in equal angles
```

The starting eccentric anomaly is `atan2((r.Q)/b, (r.P)/a + |e|)`, so the first and last points are exactly the body's
current position and the curve is traced in the direction the body moves. Unbound (E >= 0), straight-line (h = 0) and
non-finite states return 0 points. These are the osculating elements: the orbit the body would have if all other
forces vanished this instant. They change slowly as the real orbit is perturbed.

### Sampling the trail (`TrailRecorder`)

`PhysicsWorld.Advance` splits a requested time into equal substeps no longer than `MaxTimeStep` (about 55 s). After
each substep it raises `StepCompleted(time)`. The recorder takes one sample per trail on a fixed time grid:

```
sample interval = published period x 1.1 / 720          history = 720 points = 1.1 orbits
```

Examples: Mercury about 3.2 hours, Earth 13.4 hours, Neptune 92 days, the Moon 1.0 hour, Io 3.9 minutes. Because
samples are taken on a grid of times, an individual gap can differ by up to one physics step, but the grid never drifts
(a test checks the average gap). Each point is stored as an OFFSET FROM THE PARENT (planets: from the Sun, moons: from
their planet), so a moon's history is a closed shape around its planet instead of a corkscrew following the planet
around the Sun. The buffer holds a fixed 720 points per body (about 23 KB; 26 trails use 0.6 MB) and overwrites the
oldest, so memory never grows however long the simulation runs. If simulated time ever goes backwards (the world was
reset) the history restarts by itself. Non-finite offsets are ignored.

### Drawing a stored offset (`VisualizationScale.RenderOffset`)

A stored offset (metres) is drawn at: `parent's drawn position + RenderOffset(body, offset)`. For planets
`RenderOffset` is the linear scale; for moons it is the same direction-preserving distance remapping used to place the
moon. Using the same function for the body, its trail and its orbit curve guarantees that they line up exactly. The
sum is formed in double precision, the camera target is subtracted, and only then is the result converted to float.

### Arrow directions (`RenderDirection`)

A planet's drawn offset is a plain multiple of its physical offset, so physical directions stay valid. A moon's
distance is remapped non-linearly, which bends directions. The code moves the moon by 0.1 % of its distance along the
physical vector and measures the change of its DRAWN offset; the direction of that change is the arrow. A test checks
the velocity arrow against the real change of the drawn position over 600 s for planets and moons, and the gravity
arrow against the drawn direction to the parent (cosine above 0.9999 in both cases).

**Why the arrow shows the parent's pull and not the total acceleration.** A planet with a heavy moon swings around
their common centre of mass. Triton pulls Neptune with 1.1e-5 m/s^2, harder than the Sun does (6.5e-6 m/s^2), so
Neptune's total acceleration rotates every 5.9 days and does not point at the Sun. The force that holds a body in its
orbit is its parent's pull, so that is what is drawn (a test records the Triton-versus-Sun numbers).

### Period comparison (`OrbitReport`)

Three numbers are shown for the focused body:

1. **predicted**: `2 pi sqrt(a^3 / mu)` using the osculating semi-major axis, from the current simulated state.
2. **published**: the reference value from the data tables (Earth 365.256 d, Moon 27.32 d, ...).
3. **measured**: the mean time between full revolutions actually completed in the simulation, found from interpolated
   crossings of the angle 2 pi around the orbit normal (the Stage 3 `RevolutionCounter`, now fed from trail samples).
   It shows `--` until one revolution has been completed (Neptune needs 165 simulated years, Earth 1 year).

Differences between the three are expected and informative. The predicted period moves with the osculating elements
(the Moon's differs from its mean period by up to about one percent because of the Sun's pull); the measured period is an average and
agrees best with the published one; the published values are themselves mean values.

### Labels (`ScreenProjector`, `LabelLayout`)

`ScreenProjector` projects a camera-relative point to window pixels using the same maths as the view and projection
matrices (right = forward x up, `x = w/2 (1 + X / (depth tan(fov/2) aspect))`, `y = h/2 (1 - Y / (depth tan(fov/2)))`,
and a point behind the camera is rejected). Each label is placed beside the body's drawn edge. `LabelLayout` is a greedy
placement: labels are sorted by priority (focused body 100, Sun 90, planets 50, moons 10; ties keep their order) and
each one is accepted only if it is on the screen and overlaps no accepted label. Bodies under 2 pixels across also get a
small square marker in the orbit colour, so tiny moons can be found.

### Moon detail and isolation (`DetailPolicy`, `IsolationFilter`)

From far away the 18 moons would sit on top of their planets and bury the picture in labels and curves. Moon labels,
trails, curves and arrows therefore appear only when the camera is within 8 times the radius of the planet's moon
system (the moon bodies themselves are always drawn). Pressing I isolates the focused planet's system: all other
planets and moons (their bodies, rings, trails, curves, arrows and labels) are hidden, the Sun stays, and that
system's moon detail is shown at any zoom. The physics still simulates everything; only the picture changes.

### Text without the Content Pipeline

`BitmapFont` stores a 5x7 pixel font (printable ASCII) as data, builds a 96 x 48 texture from it at start-up and
`TextRenderer` draws letters with a `SpriteBatch`, point-sampled and at whole-number scales (1 x up to 359 px window
height, 2 x up to 719 px, 3 x from 1080 px) so they stay sharp. There are no `.spritefont` files and no
`Content.mgcb`. Characters outside ASCII appear as `?`. Stage 9 can replace this with a nicer font if wanted.

## Performance

* No allocation inside per-point loops: the trail ring buffers, the curve array, the vertex array (8192 vertices,
  flushed when full) and the label scratch arrays are all created once.
* The overlay text is rebuilt four times a second, not every frame. One small `ScreenProjector` object is created per
  frame for labels.
* Worst case per frame (everything visible): 8 planet trails of 720 points plus 8 curves of 256 points, about 8000
  line segments, a few draw calls. Moon trails and curves appear only near a planet.
* Rendering and physics keep separate rates: `StepCompleted` records during `Advance`; drawing only reads.

## Tests (42 new, 251 in total)

`Tests/Trajectories/TrailTests.cs`: a step event per physics step with correct times; ring-buffer order, wrap and
bounds; 8 + 18 trails and their intervals; recorded points are EXACTLY the simulated positions at the times
recorded; bounded history spanning 1.1 orbits; Clear; automatic restart after a world reset; Dispose stops recording;
measured moon periods against published ones.
`OrbitPathTests.cs`: curve passes through the body and runs in its direction of motion; simulated positions of an
e = 0.5 orbit stay within 6e-4 a of the curve over a full year; Kepler's first law (sum of distances to the two foci is
constant); circles; unbound and radial states; argument checks; Earth's closest/farthest distance.
`OrbitReportAndIsolationTests.cs`: Earth's eccentricity, periapsis and apoapsis; measured period appears after one
revolution; report text; period and distance formatting; isolation of a planet or (through its moon) its system.
`Tests/Visualization/ProjectionAndLabelTests.cs`: projection of the target, right and up, depth, behind-camera rejection,
looking straight down; label priority, off-screen, touching, ties and reuse; the font (95 glyphs, none blank, none
equal, atlas pixels, '?' fallback, widths); anchors plus offsets reproduce drawn positions; velocity arrows against
actual drawn motion; `DetailPolicyTests.cs`: moon detail rules, isolation exception, every body name is drawable, gravity arrow direction.

## Debugging guide

| Symptom | Likely cause and check |
|---|---|
| No lines at all | All four switches off (see the overlay line), or the camera is inside the near plane of everything. Press R. |
| Trails are very short | Normal at the start: history grows from time zero. Increase speed (+). `C` clears it on purpose. |
| Faint curve missing for one body | The body is currently on an unbound path (check the orbit report and the physics for non-finite values). |
| Moon lines missing | The camera is farther than 8 moon-system radii; zoom in, or isolate the planet with I. |
| Trail and curve disagree a lot | Real perturbation or a very large time step; compare the three periods in the overlay and check the energy monitor from Stage 3. |
| Labels overlap | Only a lower-priority label should be dropped; if two draw on top of each other, check `LabelLayout.Resolve` is called after all `Add` calls. |
| Text shows `?` | A non-ASCII character in a string. |
| Lines flicker as the camera nears a moon | A position was converted to float before subtracting the camera target. Always use `camera.ToCameraRelative(double position)`. |
| Crash in `OrbitPath.Sample` about the array | The output array is shorter than segments + 1. |

## Build notes and honesty about verification

* Core library and tests: no NuGet packages beyond Stage 1-6.
* In the main project, new files: `Rendering/LineBatch.cs`, `Rendering/OrbitRenderer.cs`, `UI/TextRenderer.cs`,
  `UI/BodyLabelRenderer.cs`; changed: `Game1.cs`, `Rendering/PlanetRenderer.cs`. The `UI` folder is new.
* All Core code and 251 tests were compiled and run (3 failures during development were test tolerances, fixed with
  reasons). The MonoGame project cannot be built where this was written (no NuGet access), so it was compiled against a
  hand-written stand-in for the MonoGame API signatures it uses, and the tests were run with a stand-in for xunit. The
  geometry of trails, curves and arrows was checked by plotting real simulation output. Nothing was run on a GPU, so
  the first run in Visual Studio is the real test of the drawing code; if a compile error appears, it will be in an
  API call, and the fix is a one-line signature change.

## Next stage

Stage 8: camera controls, picking a planet with the mouse, smooth zoom and planet-focused moon exploration.
