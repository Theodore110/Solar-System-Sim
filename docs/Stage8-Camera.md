# Stage 8 - Camera controls, selection, zoom and moon exploration

## What is new, and where the code lives

| Thing | Core library (no MonoGame, unit-tested) | Main project (MonoGame) |
|---|---|---|
| Where the camera looks, distance, angles, smooth glides, pan, zoom | `Navigation/CameraRig.cs` | `Game1.cs` copies the rig into `Camera/Camera3D.cs` every frame |
| Click, double-click and drag recognition | `Navigation/ClickDetector.cs` | `Camera/CameraController.cs` (reads the mouse) |
| Which body is under the pointer | `Navigation/BodyPicker.cs` (uses `Visualization/ScreenProjector.cs`) | `Game1.UpdatePicking` |
| Keyboard shortcuts: next body, 0-8, moon stepping, parent planet | `Navigation/BodyNavigator.cs` | `Game1.HandleKeys` |
| How far to stand to frame a body | `Navigation/FocusFraming.cs` | `Game1.SelectBody` |
| "This is enlarged / compressed" notice | `Visualization/ScaleNotice.cs` | overlay in `Game1.cs` |
| Selection and hover markers | - | `UI/SelectionIndicatorRenderer.cs`, `UI/TextRenderer.DrawBrackets` |

The decisions (what the camera does, what a click selects) live in the Core library so they can be tested; the MonoGame
files only read the mouse and keyboard and copy numbers to the renderer.

## Controls

| Input | Action |
|---|---|
| Mouse wheel | zoom in and out; the selected body stays centred |
| Left button, dragged | rotate the view around the selected body |
| Right or middle button, dragged | pan the view sideways (the scene follows the mouse exactly); **F** centres again |
| Click a body | select it; the camera glides to centre it, keeping your zoom |
| Double-click a body | select it and zoom to a good view of it |
| Tab / Shift+Tab | next / previous body (Sun, planets, then moons; hidden bodies are skipped while isolated) |
| 0 to 8 (also the number pad) | Sun, Mercury, Venus, Earth, Mars, Jupiter, Saturn, Uranus, Neptune |
| M / N | **moon tracking**: step to the next / previous moon of the current planet system |
| P | back to the **planet-centred** camera |
| F | centre on the selected body (clears any pan) |
| R | reset to the full solar system (also ends isolation) |
| Space, + / -, T, O, V, A, L, I, C | as in Stage 7 |

Hovering a body shows white corner brackets and a small tooltip; the selected body has gold brackets, a gold label, and
the top-left panel names it and the camera mode. Moons can be clicked only while their detail is shown (camera near the planet, or the
planet isolated), because from far away they would be hidden under their planet.

## The camera model

The camera orbits a **look-at point**. Following a body means: look-at point = (the body's position) + (pan offset).

### Smooth transitions (`CameraRig.FocusOn`)

The camera never jumps. From the current view it glides to the new one over `0.8 s + 0.5 s per factor of ten of zoom
change`, at most 2.2 s. With the eased progress `s` going from 0 to 1 (smootherstep, `6t^5 - 15t^4 + 10t^3`, so the speed is
zero at both ends):

```
look-at(s) = start + (body position NOW - start) * s
distance(s) = start * (goal / start)^s            (geometric: each part of the zoom feels equally fast)
```

The end of the glide is the body's position at the current moment, not where it was when you clicked, so a fast moon is
reached exactly instead of being chased. When the glide ends the look-at point equals the body's position exactly, with no
lag, however fast the simulation runs (a test follows a moving body and checks the final error is below 1e-9).
The camera runs on real time, so it responds while the simulation is paused.

### Zoom

A wheel notch multiplies the GOAL distance by 0.88 (zoom in) or 1/0.88 (zoom out). The goal is limited between a minimum
(1.6 body radii, so the camera never enters the body) and 1200 render units. The shown distance approaches the goal with
`ln(d) = ln(goal) + (ln(d) - ln(goal)) * e^(-12 dt)`: the same distance after one second at 60 or at 10 frames per second (tested).
Zooming during a glide changes where the glide ends.

### Pan

Moving the mouse by (dx, dy) pixels moves the scene by exactly (dx, dy) pixels on the plane through the look-at point. One pixel is
`2 tan(fov/2) * distance / window height` render units. The look-at point moves the opposite way:

```
pan = pan + (up * dy - right * dx) * unitsPerPixel        right = forward x Up,  up = right x forward
```

A test projects the old look-at point with the independent `ScreenProjector` and checks it lands exactly dx, dy pixels from the
screen centre. The pan is stored relative to the focused body, so it travels with it, is limited to 400 units (the scene is
about 310 units wide), and is removed by `F`, by choosing another body and by `R`.

### Choosing the framing distance (`FocusFraming`)

| Body | Goal distance (render units) |
|---|---|
| Sun | 90 (the inner solar system) |
| planet with moons | 2.6 x the radius of its moon system, so the vertical view (+/- 0.414 x distance) holds every moon orbit |
| planet without moons | 6 planet radii |
| moon | 8 moon radii, but at least 1.15 x the drawn distance to its planet, so the planet stays in view |

A test checks that for every body the goal is outside the minimum distance, and that every moon system fits the view.

### Planet-centred versus moon-tracking camera

Both are the same camera following a different body. Pressing **M** on Earth glides to the Moon and follows it
(`CAMERA tracking moon Moon of Earth`); **M** and **N** step through that planet's moons, and **P** returns to the planet.
You can still rotate, zoom and pan while tracking. On Jupiter the key presses go to Io, Europa, Ganymede and Callisto, then back to Jupiter. The physics is untouched: the camera only reads the simulated positions.

## Picking (`BodyPicker`)

Each pickable body is projected to the screen and its drawn radius converted to pixels. The pointer hits a body when it is
within that radius, or within a minimum of 12 pixels so that small moons can be clicked. If several are hit:

1. a body whose actual drawn disc contains the pointer beats one reached only through the 12 px margin;
2. among actual hits, the one nearest the camera wins;
3. among margin hits, the one whose centre is nearest the pointer wins.

Bodies hidden by isolation, and moons whose detail is not shown, are not pickable.

### Click, double-click and drag (`ClickDetector`)

* **Click**: press and release within 4 pixels of where the press began. Reported once.
* **Double-click**: a second click within 0.4 s and 6 pixels of the first. It also counts as a click. A third quick click starts again.
* **Drag**: the pointer moved farther than 4 pixels while held. A drag rotates (left) or pans (right/middle) and never becomes a click,
  even if the pointer returns to where it started.

Because the first click of a double-click already starts a glide, the body may have drifted from under the pointer by the time
of the second click. The game therefore falls back to the body the first click picked.

## Handling scale honestly

The overlay shows, for the selected body, how the drawing differs from reality (`ScaleNotice`, computed from the same
`VisualizationScale` that draws the picture):

```
SCALE: Earth is drawn 282x larger than its true size
distances between the Sun and planets are to scale
```
and for a moon
```
SCALE: Moon is drawn 540x larger than its true size
distance from Earth is compressed: true 62.8 planet radii (400,080 km), drawn 7.8 radii
direction, orbit shape and speed are as simulated
```
(These are the values at the start date; the distances change as the Moon moves along its orbit.) A test checks every body really is drawn larger than true size, so the first line is
never untrue. Camera scale never changes physics: positions, velocities and trajectories are exactly those of the simulation.

## Tests (29 new, 280 in total)

`Tests/Navigation/CameraRigTests.cs`: glide ends exactly on a moving body and distance never grows while zooming in; gentle start, duration between
0.8 and 2.2 s; zoom limits, frame-rate independence and zoom during a glide; yaw wrap and pitch limits; camera offset geometry;
pan moves the scene exactly the mouse pixels (checked with `ScreenProjector`), travels with the body, scales with distance and is cleared;
orientation reset takes the short way round the +/-pi seam; bad input rejected or ignored; a long frame hitch does not teleport the camera.
`PickingAndClickTests.cs`: nearest body wins, rear body reached where it sticks out, tiny bodies and the minimum radius, real hits beat padded hits,
unpickable and behind-camera bodies ignored; click, drag (also when the pointer returns), double-click, slow or distant clicks, `Cancel`.
`NavigatorFramingAndNoticeTests.cs`: number keys, parent planet, stepping through a moon system, Tab with and without isolation,
framing distances, scale notice numbers and drawable characters.

## Debugging guide

| Symptom | Likely cause and check |
|---|---|
| A click does nothing | The pointer was not within a body's drawn disc (or 12 px of it), or the body is a moon whose detail is hidden: zoom in or press I. Hover first: brackets mean "clickable". |
| Camera jerks when following a moon | The look-at point must use the body's drawn position from THIS frame: call `_planets.UpdatePositions()` before `_rig.Update`. |
| Zoom stops short | The minimum distance is 1.6 body radii; larger goals are limited to 1200 units. |
| Pan seems to fight the glide | A pan during a glide is kept and added to the end point; `FocusOn` clears it. |
| Rotation happens when clicking | The click detector allows 4 pixels of movement; a larger jitter counts as a drag. |
| Mouse ignored | The window is not active, or the press began outside it. |
| Selection brackets in the wrong place | The projector must be built from the camera AFTER the rig was applied (done in `Game1.UpdatePicking`). |

## Build notes and honesty about verification

* New files: Core `Navigation/*.cs` (5 files) and `Visualization/ScaleNotice.cs`; main project `UI/SelectionIndicatorRenderer.cs`; changed:
  `Camera/CameraController.cs` (now only reports the mouse), `UI/TextRenderer.cs` (brackets), `UI/BodyLabelRenderer.cs`
  (takes a shared `ScreenProjector`), `Game1.cs`. `Camera3D` is unchanged and still produces the matrices.
* Core code and 280 tests were compiled and run. The MonoGame project was compiled against a hand-written stand-in for the MonoGame API and
  never run on a GPU or with a real mouse, so the feel of the controls (glide speed, wheel step, pan sensitivity) is untested by a human.
  The constants are in `CameraRig` (`ZoomRate`, duration formula) and `CameraController` (`RotateRadiansPerPixel`) if you want to tune them.

## Next stage

Stage 9: simulation controls (a proper panel for speed, pause, step, reset) and the scientific information panel for the selected body.
