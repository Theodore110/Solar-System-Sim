# Performance and numerical stability

All timings were measured with `SolarSystemSimulator.Benchmarks` (Release build, .NET 8) in a **2-core cloud sandbox**, not on a desktop PC. Run-to-run variation on that machine was
about +-8%, so figures are rounded. A modern desktop core is typically faster; **run the benchmark yourself** to get numbers for your computer:

```
dotnet run --configuration Release --project SolarSystemSimulator.Benchmarks
```

The raw output of the run used below is in [benchmark-results.txt](benchmark-results.txt).

## How the specification's requirements are met

| Requirement | How | Where |
|---|---|---|
| Fixed / controlled physics time steps | `PhysicsWorld.Advance` splits time into equal sub-steps no longer than `MaxTimeStep`; the step size comes from `StepPolicy` and depends only on the speed | `Physics/PhysicsWorld.cs`, `Simulation/StepPolicy.cs` |
| Separate rendering update rate | Frame time x speed = simulated time; physics and drawing never share a step | `Simulation/SimulationClock.cs`, `SimulationController.Update` |
| Efficient gravity | Each *pair* is evaluated once (351 pairs, not 702 directed interactions) with one square root per pair and applied to both bodies; no allocation | `Physics/GravitySolver.cs` |
| Efficient mesh rendering | One 40 x 80 sphere mesh (static vertex and index buffers) shared by every body, one ring mesh per ringed planet, one `BasicEffect` per renderer; `DetailPolicy` stops moon labels, trails and arrows being processed when they would only clutter the view | `Rendering/` |
| Reusable rendering resources | Textures, meshes, vertex buffers and the line batch are created once and reused every frame | `Rendering/`, `UI/TextRenderer.cs` |
| Bounded trajectory history | `TrailBuffer` is a fixed-size ring buffer; old points are overwritten, never accumulated | `Trajectories/TrailBuffer.cs` |
| Proper disposal | `Game1.Dispose` releases the GPU resources and the recorder and controller; the controller and recorder unsubscribe from the world's `StepCompleted` event | `Game1.cs`, `PerformanceAndLargeValueTests` |
| Stable handling of large values | `double` physics, camera-relative rendering, clean zero for absurd distances, numerical-failure detection | `Physics`, `Camera/Camera3D.cs` |
| Configurable precision and speed | Softening length, time-step ceiling, integrator and speed are settable; six presets plus a custom speed | `GravitySolver`, `PhysicsWorld`, `SimulationClock` |

## Measured results (sandbox, Release)

### Speed of the physics

| Configuration | Bodies | Pairs | Integration steps per second |
|---|---|---|---|
| Sun, planets and 18 moons (as shipped) | 27 | 351 | about 385,000 (about 2.6 microseconds per step) |
| Sun and planets only | 9 | 36 | about 3,500,000 |

### What each speed preset costs per 60 Hz frame (27 bodies)

| Preset | Step used | Steps per frame | CPU time per frame | Share of a 16.7 ms frame |
|---|---|---|---|---|
| 1 s/s, 1 min/s | 55.1 s | under 1 | about 0 | 0% |
| 1 h/s | 55.1 s | 1.1 | 0.003 ms | 0% |
| 1 d/s | 55.1 s | 26 | 0.07 ms | 0.4% |
| 1 month/s | 131.6 s | 333 | 0.9 ms | 5% |
| 1 year/s | 248.0 s | 2,121 | 5.5 ms | 33% |

So the physics fits comfortably in a frame at every preset on this machine. On a slower computer `StepBudget` limits the work per frame to what was measured to fit in 10 ms; the status
lines then report the **achieved** speed ("reaching 3.4 months/s (CPU limited)"). It reduces the simulated time per frame; it never lengthens the step and never freezes the window.

### Scaling with the number of bodies

Direct summation (every pair) is O(n²). Measured time for one gravity evaluation, synthetic bodies:

| Bodies | Pairs | Time per evaluation | Time per pair |
|---|---|---|---|
| 10 | 45 | 0.27 us | 6.1 ns |
| 27 (this program) | 351 | 2.0 us | 5.8 ns |
| 100 | 4,950 | 28 us | 5.7 ns |
| 400 | 79,800 | 0.47 ms | 5.9 ns |
| 1,600 | 1,279,200 | 7.3 ms | 5.7 ns |

The cost per pair stays about 6 ns while the pair count grows with n², so doubling the bodies roughly **quadruples** the time (the ratios measured between rows are 3.3 to 4.3).
For this program's 27 bodies the all-pairs method is the right choice: a tree method (Barnes-Hut) has overhead that only pays off above a few thousand bodies, and it would add
approximation error to a system whose accuracy is the point.

### The performance implication of including every gravitational interaction

The specification permits direct N-body summation and asks for the cost of including every interaction to be documented.

* **Force count.** With all 27 bodies interacting there are 351 pairs (702 directed forces). Without the 18 moons there would be 36 pairs: moons multiply the pair count by about 10.
  One gravity evaluation takes about 2.0 us with moons and 0.2 us without (about 10x).
* **Turning interactions off barely helps the direct method.** Setting `ExertsGravity = false` on everything except the Sun (a "Sun-only" model) still visits all 351 pairs; it only skips
  the multiplications, and the measured evaluation took about 0.7x as long, not 0.07x. A real saving needs a different loop (for example skipping moon-moon pairs of different planets),
  and that would remove physical effects. This program keeps all interactions, because the perturbations (Jupiter on Earth, the Moon on Earth) are the point.
* **The bigger cost is the time step, not the force count.** A moon system needs a step small enough to resolve its orbit: Phobos orbits in 7.65 hours, so the step with moons is
  55 s instead of the 3,600 s that planets alone can use. A simulated year therefore needs 572,000 steps with moons (at the fine step) instead of about 8,800, a factor of about 65.
  Together with the 10x pair count, **including every moon costs roughly 600x more arithmetic per simulated year** than planets alone. That is why `StepPolicy` lengthens the step at the two
  fastest speeds and why the trade-off below exists.

### The accuracy price of the longer step at 1 month/s and 1 year/s

Measured against the fine 55.1 s step over several simulated years (tested in `StepSizeAccuracyTests`):

* planets: within about 10^-5 of their orbit radius;
* the Moon: direction from Earth within 1 degree;
* energy drift: below 10^-9 (relative);
* fast moons: **phase is approximate** (Phobos about 108 degrees, Io about 11 degrees, Triton 0.3 degrees after five years); the moons stay in the right orbits.

For exact moon positions use 1 day per second or slower.

### Memory and the garbage collector

Measured and enforced by tests (`PerformanceAndLargeValueTests`):

| Operation | Bytes allocated |
|---|---|
| 100,000 integration steps | 0 |
| 1,000 steps with the trail recorder attached | 0 |
| 2,000 gravity evaluations | 0 |
| 300 controller frames at 1 s/s, 1 d/s, 1 y/s | 0 |
| garbage collections during 100,000 steps | 0 |

What still allocates, deliberately, once per frame or less: a small `ScreenProjector` object during picking (`Game1.UpdatePicking`), strings for the on-screen text when they change
(the information panel is rebuilt four times per second, not every frame), and the typed-speed line while you type. None of these is in the integration loop.

### Large values and failure

* 10^150 m separation: the force law would compute (10^150)³ = 10^450, which overflows a `double`; the solver returns zero acceleration, not NaN (tested).
* Neptune's orbit (4.5 x 10^12 m) closes after one year within 0.1% of its radius with energy drift below 10^-8 (tested).
* A body given an absurd velocity makes the world throw `InvalidOperationException` instead of continuing with infinities; the controller pauses and reports (tested).

## How to check performance yourself

1. Run the benchmark (command above) in **Release**; Debug timings are meaningless (the program warns you).
2. In the simulator, select 1 year/s: if the status lines show "CPU limited", your processor delivers fewer steps per second than the benchmark's figure needs (about 127,000 per second at that speed).
3. If the window itself is slow rather than the physics (low frame rate at 1 s/s, when the physics costs nothing), the limit is graphics: update the graphics driver and make sure the program is not running on an integrated GPU by mistake.
