# User guide

## Starting

Run the program. It opens **paused** ("NOT STARTED") at the epoch 2000-01-01 12:00 UTC with the whole solar system in view. Press **Space** or click **Start**.

## The screen

* **Top left**: the status lines: simulated date, elapsed time, speed (and the *achieved* speed if the computer cannot keep up), the selected body and camera mode.
* **Bottom left**: the control panel (buttons). **B** hides it.
* **Right**: the information panel for the selected body. **H** hides it.
* **Notice line**: whenever sizes or distances are displayed at a scale different from reality, a notice says so for the bodies in view.

## Controls

| Input | Action |
|---|---|
| Space | Start / Pause / Resume (whichever applies) |
| `.` | Advance exactly one physics step and stay paused |
| End | Reset to the initial conditions and wait |
| Home | Restart: reset and run |
| `+` / `-` | Next faster / slower speed preset |
| Buttons 1s 1min 1h 1d 1mo 1y | Speed presets (simulated time per real second) |
| S or **Custom...** | Type a speed: `3` (days), `36h`, `2 weeks`, `0.5y`, ... Enter accepts, Esc cancels |
| Mouse wheel | Zoom |
| Left-drag | Rotate around the selected body |
| Right or middle drag | Pan; **F** centres again |
| Click / double-click | Select / select and zoom to a good view |
| Tab, Shift+Tab | Next / previous body |
| 0 to 8 | Sun, Mercury ... Neptune |
| M / N | Next / previous moon of the current planet system |
| P | Back to the planet-centred view |
| R | Reset the view to the whole solar system (the simulation is not touched) |
| I | Show only the selected planet's system |
| T / O | Simulated trails / predicted orbit curves (the **Orbits** button toggles both) |
| V / A | Velocity arrows / gravitational-pull arrows |
| L / K | Planet names / moon names |
| C | Clear the trails |
| H / B / F1 | Info panel / buttons / key help |
| Esc | Cancel typing, otherwise quit |

Details and the reasoning behind each are in [Stage8-Camera.md](Stage8-Camera.md) and [Stage9-Controls.md](Stage9-Controls.md).

## Reading the information panel

Every row ends in a tag:

| Tag | Meaning |
|---|---|
| **[M]** | **Measured**: a published value (mass, radius, rotation period, orbital elements) |
| **[S]** | **Simulated**: a result of this simulation (current position, speed, distance from the Sun, orbits completed, the orbital period as the simulation produced it) |
| **[~]** | **Approximate**: rests on an assumption (for example a moon's rotation is assumed tidally locked) |

When a simulated value differs a little from the measured one (for example Mars' simulated year against its published year), that is the effect of the other bodies' gravity and of
numerical error, not a mistake in either number. See [Physics.md](Physics.md).

## Speed

The speed is **simulated time per real second**. If your computer cannot calculate that much physics per frame, the status lines show the speed actually reached
("reaching 3.4 months/s (CPU limited)"). The simulation then runs slower than requested; it is never less accurate for that reason. At **1 month/s** and **1 year/s** the fastest moons
(Phobos, Io) are only approximately in the right place along their orbits; use 1 day/s or slower to follow moons. See [Performance.md](Performance.md).

## Troubleshooting

| Symptom | Cause and fix |
|---|---|
| Visual Studio: "package MonoGame.Framework.DesktopGL not found" | Restore NuGet packages (right-click the solution) and check that nuget.org is enabled as a package source. |
| Window opens, black screen | Update the graphics driver (OpenGL 3.x is needed). On laptops with two GPUs, run on the dedicated GPU. |
| Everything is tiny or huge | Press **R** to reset the view; use the wheel to zoom; double-click a body to frame it. |
| The planets look like dots | Normal from the whole-system view: sizes are drawn at a minimum visible size. Select a planet to zoom to it. |
| No moons visible | Moon detail appears when the camera is near the planet. Zoom in, or press **I** to isolate the planet. |
| Status says "CPU limited" | The computer cannot keep up with the requested speed. Choose a slower preset. |
| Status says the simulation stopped with an error | A numerical failure was detected and the simulation paused instead of drawing garbage. Press **End** (Reset). If it recurs, report the message shown. |
| Keys do nothing | While you type a custom speed the letter keys are not shortcuts; press Esc. |
| Tests do not appear in Test Explorer | Build the solution first; restore NuGet packages (xUnit). |
| Benchmarks look very slow | Run them in Release configuration; Debug timings are meaningless. |
