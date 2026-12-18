# Stage 9 - Simulation controls and the scientific information panel

## What is new, and where the code lives

| Thing | Core library (no MonoGame, unit-tested) | Main project (MonoGame) |
|---|---|---|
| Start, Pause, Resume, step, Reset, Restart, failure handling | `Simulation/SimulationController.cs` | `Game1.cs` calls it; `UI/ControlPanelRenderer.cs` draws the buttons |
| Speed: six presets, custom value, "faster / slower" | `Simulation/SimulationClock.cs` | - |
| Step size for each speed | `Simulation/StepPolicy.cs` | - |
| Limit on the work per frame, achieved speed | `Simulation/StepBudget.cs` (used by the controller) | - |
| Typed custom speed ("3 days", "0.5mo") | `Simulation/SpeedParser.cs`, `Simulation/LineEditor.cs` | `Game1.OnTextInput` (the window's `TextInput` event) |
| Simulated date, elapsed time | `Simulation/TimeFormat.cs`, `UserInterface/HudText.cs` | `Game1.DrawHud` |
| Where each button is, what a click hits | `UserInterface/ButtonLayout.cs` | `Camera/CameraController.cs` (sees clicks on panels) |
| Which buttons are enabled / highlighted, what they do | `UserInterface/ControlActions.cs` | `Game1.ActivateControl` |
| Information for the selected body | `Information/BodyInfoBuilder.cs`, `BodyInfo.cs`, `InfoFormat.cs` | `UI/InfoPanelRenderer.cs` |
| Where the information panel is | `UserInterface/InfoPanelLayout.cs` | - |
| Wrapping text to the room available | `UserInterface/TextWrap.cs` | - |
| Planet-name and moon-name switches | - | `UI/BodyLabelRenderer.cs` |

As in the earlier stages, every decision that can be tested lives in the Core library; the MonoGame files read the keyboard and
mouse, copy numbers to the screen and draw.

## Controls

The panel at the bottom left does everything below with the mouse; every action also has a key.

| Control | Button | Key | What it does |
|---|---|---|---|
| Start | Start | Space | Begin from the initial conditions (the program opens "NOT STARTED", paused at 2000-01-01 12:00 UTC) |
| Pause | Pause | Space | Stop time. Everything else (camera, selection, panels) keeps working |
| Resume | Resume | Space | Continue exactly where it stopped |
| Step | Step | `.` | Advance **one physics step** (see "The step" below) and stay paused. Works from "not started" and while running (it pauses first) |
| Reset | Reset | End | Put every body back at its initial conditions, time zero, and **wait** |
| Restart | Restart | Home | Reset, then **run immediately** |
| Faster / slower | Faster / Slower | `+` / `-` | Move to the next preset above / below the current speed |
| Presets | 1s 1min 1h 1d 1mo 1y | - | 1 second, 1 minute, 1 hour, 1 day, 1 month, 1 year of simulated time per real second |
| Custom speed | Custom... | S | Type a speed, Enter accepts, Esc cancels |
| Orbital trajectories | Orbits | O (predicted curves), T (simulated trails) | The button switches **both** the bright simulated trail and the faint predicted curve; the keys switch them one at a time |
| Planet names | Planet names | L | Names of the Sun and the planets |
| Moon names | Moon names | K | Names of the moons (still only shown when the camera is near, as in Stage 7) |
| Velocity vectors | Velocity | V | Green arrows |
| Gravitational force vectors | Gravity | A | Orange arrows (the pull of the parent body, as in Stage 7) |
| Astronomical information | Info panel | H | The scientific panel on the right |
| Control panel | - | B | Hide / show the buttons |
| Key help | - | F1 | Hide / show the key list under the status lines |

`R` still resets the **view** (camera) to the whole solar system, as in Stage 8; it does not touch the simulation. Reset and Restart do
not move the camera and do not change the speed. They clear the trails, because a trail belongs to one run.

Greyed-out buttons do nothing: Start only before the first start, Pause only while running, Resume only while paused, Reset
when already at time zero, Slower / Faster at the ends. Exactly one of Start, Pause and Resume is available at any time (tested). A mouse press that begins
on a panel never rotates, pans or selects in the 3D view, and the wheel does not zoom while the pointer is over a panel.

### Typing a custom speed

Press `S` or click **Custom...**, type, press Enter.

| You type | Speed |
|---|---|
| `3` | 3 days per second (a number alone means days) |
| `2 days`, `2d` | 2 days per second |
| `36h`, `36 hours` | 36 hours per second |
| `90 s`, `5 min` | seconds, minutes |
| `1.5 months`, `1.5mo` | months (one twelfth of a year) |
| `0.5y`, `1 year` | years |
| `2 weeks` | weeks |
| `2 days/s`, `1 hour per second` | the "per second" is accepted and ignored |

The allowed range is 0.1 second per second to 1 year per second. A bare `m` is refused because it could mean minute or month. If the text is
refused, the reason is shown in red under the status lines and the text box stays open so you can correct it. While you are typing, the letter
keys are not shortcuts. A custom speed is shown as "(custom)" and "Custom..." is highlighted.

## Simulation time, speed and the step

### The date and elapsed time

* **DATE** is the epoch (J2000.0: 2000-01-01 12:00:00 UTC) plus the elapsed simulated seconds, counted as plain 86,400-second days. Leap seconds and the
  difference between dynamical and civil time are ignored, so this is a model date, not an ephemeris date. After year 9999 (about 8000 simulated years)
  it says "beyond year 9999" instead of failing.
* **ELAPSED** is the simulated time since the last Reset or Restart as years (365.25 days), days, hours:minutes:seconds, e.g. `2 y 14 d 03:05:09`.

### The step (and the controlled substeps)

The physics never takes one big step. Every frame, the real time since the last frame (limited to 0.1 s, so a stall cannot make the simulation
lurch) is multiplied by the speed to get the simulated time to advance, and `PhysicsWorld.Advance` splits that time into equal substeps no longer than the
current maximum step. At 1 day per second one 60 Hz frame is 1,440 simulated seconds, which is 27 substeps of 53 s. At 1 year per second it is
525,960 s, which is 2,121 substeps of 248 s.

**Which maximum step?** The fastest orbit is Phobos (7.65 hours). The factory's recommended step, 55.1 s, resolves it with 500 steps. At 1 year per
second that would need 573,000 steps every real second, more than an ordinary processor can do, so `StepPolicy` lengthens the step smoothly at high speed,
but never past 90 % of the longest step the factory itself accepts (100 steps per Phobos orbit, 275.5 s):

| Speed | Maximum step | Steps needed per real second |
|---|---|---|
| 1 s, 1 min, 1 h, 1 day per second | 55.1 s (the fine step) | 0 to 1,568 |
| 1 month per second | 131.6 s | 19,980 |
| 1 year per second | 248.0 s | 127,256 |

Between 1 day and 1 year per second the step grows geometrically (`ln(step)` is linear in `ln(speed)`); it never shrinks when the speed rises. It depends **only on the speed you chose**, never on how fast your computer
is, so the same speed always produces the same simulation, and "Restart" replays the same motion (tested).

**What does the longer step cost in accuracy?** I measured it: two simulated years with the 248 s step against the 55.1 s step.

* every planet ends within 1e-5 of its orbit radius of where the fine step puts it (the test requires this; the measured differences in the Stage 9 investigation were about 1.5e-6 over five years);
* the Moon's direction from Earth differs by less than 1 degree (the test requires this; measured: negligible);
* energy drift stays below 1e-9 (the test requires it; the measured one-year drift is about 2e-12 with the fine step, and about 5e-9 over 20 years).

The honest limit: the **fast moons' phase** is approximate at the fastest speeds. In the five-year comparison Triton was off by 0.3 degrees, Io by 11 degrees and Phobos by about 108 degrees
(the moon is in the right orbit, but its position along it is not reliable). Planets, the Moon and the large outer moons are fine. If you want exact moon positions, use a
slower speed (1 day per second or below uses the 55.1 s step). Both runs are in `StepSizeAccuracyTests`.

### Keeping up: the CPU limit and "achieved speed"

Some computers cannot do 127,000 steps a second and still draw at 60 frames per second. `StepBudget` measures how many steps per second this machine really delivers (a moving
average), and limits each frame to the steps that fit in 10 ms. If the requested speed needs more, the simulation simply advances less time per frame; it does **not** use a longer
step (that would change the accuracy) and it never freezes the window. The status lines then say:

```
SPEED   1 year/s
        reaching 3.4 months/s (CPU limited)
```

On the development machine (2 cores) one year per second costs about 5 ms of each 60 Hz frame and was never limited. On a slower machine you will see the "reaching" line. The tests
use a fake clock to check both cases: a fast machine reports the full speed, a slow one reports less and says so, and the step size is identical in both.

### Failure

If a position or velocity ever becomes non-finite, the simulation pauses and the red line `STOPPED: ... Press Reset or Restart.` says why. Start, Resume and Step are disabled
until Reset or Restart clears it.

## The information panel

Press `H` (or the **Info panel** button) for the panel on the right. It follows the selected body (click it, Tab, 0 to 8, M, N) and is recomputed four times a second.
Every row ends in a tag that says where the number comes from:

| Tag | Meaning | Examples |
|---|---|---|
| `[M]` | **Measured**: published astronomical data. Never changes while the simulation runs | mass, radius, rotation period, axial tilt, published orbital period and eccentricity, luminosity |
| `[S]` | **Simulated**: calculated from the current positions and velocities of the simulated bodies. Changes as it runs | distances, speeds, acceleration, force, the period timed over completed orbits, orbits counted, number of modelled moons |
| `[~]` | **Approximate**: calculated with a stated simplification | "Period (now)" and "Eccent. (now)" (two-body formulas applied to the present state, so they wobble as other bodies perturb the orbit); a moon's rotation (assumed tidally locked, one turn per orbit) |

The same number can appear twice on purpose, once of each kind, so they can be compared: for Earth **Period (pub.)** `365.26 d` [M] against **Period (now)** [~] and **Period (timed)** [S].

Rows for a planet: type, mass, radius, distance from the Sun, speed relative to the Sun, total acceleration, net force, the pull of the Sun alone, published period,
current (osculating) period, timed period, orbits counted, published and current eccentricity, rotation period, axial tilt ("(retrograde)" above 90 degrees: Venus, Uranus), moons modelled.
A moon has distance and speed relative to its planet and to the Sun, and the pull of its planet and of the Sun separately (the Sun pulls the Moon harder than Earth does: 5.9e-3 against 2.7e-3 m/s^2;
it is the difference of the two that curves the Moon's path). The Sun shows luminosity, surface temperature, its speed relative to the system's centre of mass (about 12 m/s, from the planets'
pull), and "8 planets, 18 moons".

Details worth knowing:

* **Acceleration is recomputed from the positions** each time, not read from the value the integrator stored. That stored value is zero until the first step has run; recomputing means the panel is right at time zero and while paused (tested).
* **Net force** is mass times that acceleration; it is the force from every other body together.
* **Moons modelled** counts the moons in this simulation (18 in all), not every moon that is known. The panel says "Only the major moons are modelled" rather than quoting counts that change as new moons are discovered.
* "Period (timed)" shows "waiting for 1 orbit" until the simulated body has completed a revolution since the trail history was cleared; "Orbits counted" shows how many.
* A bound orbit becomes "not bound" if the body is moving faster than escape speed (tested by tripling Earth's velocity).

Layout: the panel is a fixed 42 characters wide (512 pixels with its padding at the 1280 x 720 default text scale of 2) so it does not jump around as numbers change. The status lines and the scale notice are wrapped to the room left of it.

## The scale notice

The notice from Stage 8 ("SCALE: Earth is drawn 282x larger than its true size ...") is now wrapped to the available width and sits just above the control panel.

## Tests (106 new, 7 old clock tests replaced, 379 in total)

| File | Tests | What it proves |
|---|---|---|
| `Simulation/SimulationClockTests.cs` | 9 | the six presets are exactly the specified speeds; faster/slower from a custom value; range limits; description text |
| `Simulation/StepPolicyAndBudgetTests.cs` | 13 | the step is monotonic, bounded, geometric, a pure function of speed, and inside the factory's accepted limit; the budget learns, ignores noise and stays within its floor and ceiling |
| `Simulation/SimulationControllerTests.cs` | 17 | Start / Pause / Resume / Step / Reset / Restart; time never moves unless running; Restart replays identically; a slow fake machine is reported as limited while a fast one is not; the step does not depend on the machine; failure pauses and Reset clears it |
| `Simulation/StepSizeAccuracyTests.cs` | 2 | two years at the longest step against the finest: planets, Moon direction, energy and angular momentum |
| `Simulation/SpeedParserTimeFormatAndEditorTests.cs` | 14 | units, defaults, tolerated suffixes, refusals with reasons, range limits; elapsed time and date text including the year-9999 edge; the text box |
| `Information/BodyInfoBuilderTests.cs` | 16 | every source tag is right; measured rows never change while simulated rows do; acceleration is correct at time zero; the timed period appears after an orbit; every one of the 27 bodies gives rows that fit and are drawable |
| `UserInterface/ButtonLayoutTests.cs` | 9 | every control has one button, nothing overlaps, everything fits at five window sizes, labels fit their buttons, hit-testing |
| `UserInterface/ControlActionsTests.cs` | 11 | which buttons are enabled in each state, what each does, presets highlighted, disabled buttons inert |
| `UserInterface/TextAndPanelLayoutTests.cs` | 15 | wrapping never loses text; the panels do not overlap at four window sizes; the status lines |

## Debugging guide

| Symptom | Likely cause and check |
|---|---|
| Nothing moves after starting the program | It starts NOT STARTED: press Start or Space. The STATE line says which state it is in |
| "reaching ... (CPU limited)" | The computer cannot do the steps the speed needs. Choose a slower speed; the limit is `StepBudget.SecondsPerFrame` (10 ms of each frame) |
| A fast moon (Phobos, Io) is in the wrong place at 1 month or 1 year per second | Expected: the step is longer at those speeds (see the accuracy section). Use 1 day per second or slower for exact moon phase |
| Typing a speed triggers camera keys | It should not: while the text box is open `HandleKeys` is skipped. If it happens, `_typing` was not set; check `BeginTyping` |
| Typed characters do not appear | The window's `TextInput` event is only raised while the window is focused. Click the window first |
| "Speed not set: ..." in red | The text was refused; the reason is given. Try `3 days` |
| A click on a button also rotates the view | `CameraController.IsPointerOverUi` is not set, or `Game1.IsOverUserInterface` uses an old layout |
| Buttons in the wrong place after resizing | `EnsureLayout` rebuilds the layout from the viewport size and text scale each frame it changes |
| Info panel row shows "--" | The value was NaN or infinite; check the body's state |
| Info panel overlaps the status lines | They are wrapped to the room left of the panel; at very narrow windows (under about 600 pixels) that room is small. Hide the panel with H |

## Build notes and honesty about verification

* New Core files: `Simulation/{StepPolicy,StepBudget,SimulationController,SpeedParser,LineEditor,TimeFormat}.cs`, `Information/{BodyInfo,InfoFormat,BodyInfoBuilder}.cs`, `UserInterface/{ButtonLayout,ControlActions,InfoPanelLayout,HudText,TextWrap}.cs`.
  Changed Core files: `Simulation/SimulationClock.cs` (new presets and custom speed; it no longer holds the paused flag, which moved to the controller) and `CelestialBodies/SolarSystemFactory.cs` (one new method, `LongestAcceptedTimeStep`).
* New main-project files: `UI/ControlPanelRenderer.cs`, `UI/InfoPanelRenderer.cs`. Changed: `Game1.cs`, `Camera/CameraController.cs`, `UI/BodyLabelRenderer.cs`, `UI/TextRenderer.cs` (outline helper).
* NuGet packages are unchanged (MonoGame.Framework.DesktopGL 3.8.*, and xunit for the tests).
* The Core code and all 379 tests were compiled and run here. The MonoGame project was compiled only against a hand-written stand-in for the MonoGame API,
  and was never run with a window, a GPU, a keyboard or a mouse. In particular the typing path depends on MonoGame's `Window.TextInput` event (`TextInputEventArgs.Character` and `.Key`, which I used from memory of the MonoGame 3.8 API; if the compiler objects, that is the first place to look), and the layout and feel of the panels at your screen size have not been seen by a person.
  The sizes are constants in `ButtonLayout` and `InfoPanelLayout`.

## Next stage

Stage 10: automated tests, performance and documentation (a final sweep: gaps in test coverage, measured performance, and the complete project documentation).
