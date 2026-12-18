# Testing

## Running the tests

Visual Studio: **Test > Run All Tests** (Test Explorer), or from this folder's parent:

```
dotnet test
```

The test project (`SolarSystemSimulator.Tests`) uses xUnit and references only the Core library, so no graphics device is needed and the whole suite runs in seconds.
It currently holds **387 tests**.

> **Disclosure.** The suite was developed in an environment without access to NuGet, so it was executed through a small stand-in for xUnit's `Assert` and `[Fact]` (the same test code,
> run by a hand-written runner): 387 passed, 0 failed. The real xUnit packages, the MonoGame project and the window have **not** been compiled or run by me; the MonoGame
> files were only compiled against a hand-written stub of the MonoGame types. If Visual Studio reports a compile error in `SolarSystemSimulator/`, it is most likely a MonoGame API detail:
> please send the message and the file name.

## Traceability: the specification's required tests

| # | Required test | Test class: tests |
|---|---|---|
| 1 | Newton's law of gravitation | `GravitySolverTests`: `ForceMagnitude_EarthAndMoon_MatchesNewtonsLaw`, `ForceMagnitude_FollowsInverseSquareLaw`, `ForceMagnitude_IsProportionalToEachMass_AndSymmetric`, `Acceleration_AtEarthSurface_IsAbout9point82`, `Acceleration_FromSunAtOneAU_IsAbout5point93Millimetres` |
| 2 | Acceleration direction | `GravitySolverTests`: `Acceleration_PointsFromTargetTowardSource`, `Acceleration_InThreeDimensions_PointsAlongTheLineOfSight`, `TwoBodies_AttractEachOther_WithOppositeForces` |
| 3 | Acceleration magnitude | `GravitySolverTests`: `Acceleration_MagnitudeEqualsGMOverRSquared_WithoutSoftening`, `ForceOn_EqualsMassTimesAcceleration_AndMatchesNewtonsMagnitude`, `Accelerations_Superpose_AndCancelAtTheMidpointOfEqualMasses` |
| 4 | Momentum conservation, isolated two-body system | `GravitySolverTests.TotalMassTimesAcceleration_IsZero_ForAnIsolatedSystem`; `TwoBodyOrbitTests.IsolatedTwoBodySystem_ConservesMomentum_Energy_AndAngularMomentum`, `IsolatedTwoBodySystem_KeepsItsCentreOfMassAtRest`; `ThreeBodySystem_ConservesEnergy_Momentum_AndAngularMomentum_OverTenYears` |
| 5 | Approximate orbital energy conservation | `TwoBodyOrbitTests.IsolatedTwoBodySystem_ConservesMomentum_Energy_AndAngularMomentum`, `EnergyError_ShrinksAsTheTimeStepShrinks`; `MoonSimulationTests.ConservedQuantities_StayConstant_WithAllMoonsIncluded`; `ConservationMonitorTests`; `PerformanceAndLargeValueTests.NeptunesOrbit_ClosesAfterOneYear_...` |
| 6 | Stable two-body orbit | `TwoBodyOrbitTests`: `CircularOrbit_ClosesAfterOnePeriod_AndKeepsItsShape`, `EccentricOrbit_FollowsTheKeplerEllipse`, `KeplersThirdLaw_EmergesFromTheSimulation` |
| 7 | A moon orbiting its parent planet | `TwoBodyOrbitTests`: `Moon_OrbitsEarth_ForOneSiderealMonth_AndReturnsToItsStart`, `Moon_StaysBoundToEarth_WhileEarthOrbitsTheSun_ForAYear`; `MoonSimulationTests`: `EveryMoonsSimulatedPeriod_MatchesItsPublishedSiderealPeriod`, `TheGalileanMoons_ObeyKeplersThirdLaw_WithOneCommonConstant`, `EveryMoonStaysBoundToItsPlanet_ForAYear` |
| 8 | Correct numerical integration | `IntegratorTests`: `FreeParticle_MovesInAStraightLineAtConstantVelocity`, `VelocityVerlet_IsSecondOrderAccurate`, `VelocityVerlet_IsTimeReversible`, `ExplicitEuler_DriftsFarMoreThanVelocityVerlet_OnTheSameOrbit`; `PhysicsWorldTests` (equal sub-steps, remainder handling, work limit, reset and replay) |
| 9 | Pause and resume | `SimulationControllerTests`: `StartPauseResume_ControlWhetherTimeAdvances`, `TheSimulationNeverAdvances_WhenItIsNotRunning`, `TogglePause_WalksThroughTheStates`, `Reset_RestoresTheInitialConditions_AndWaits`, `Restart_ReplaysTheSameMotion_AndRunsAtOnce`; `ControlActionsTests` (exactly one of Start / Pause / Resume available) |
| 10 | Camera focus and selection logic | `CameraRigTests` (glide ends exactly on a moving body, zoom limits, rotation, pan); `PickingAndClickTests` (nearest body, tiny bodies, click vs drag vs double-click); `NavigatorFramingAndNoticeTests` (number keys, moon stepping, Tab order, framing distance) |
| 11 | Time-step and speed control | `SimulationClockTests` (six presets, real time x speed, stall cap, custom speeds); `StepPolicyAndBudgetTests`; `SimulationControllerTests.OneFrame_AdvancesTheSpeedTimesTheRealTime`, `TheStepSize_DoesNotDependOnTheComputer`, `WhenTheComputerIsTooSlow_TheSpeedIsLimited_AndReportedHonestly`; `StepSizeAccuracyTests`; `SpeedParserTimeFormatAndEditorTests` |

## Additional tests

* **Performance and stability** (`PerformanceAndLargeValueTests`): the integration loop, the gravity solver and the controller's frame update allocate no memory; a disposed controller can be
  garbage-collected; 10^150 m separations give zero, not NaN; Neptune-scale orbits close; overflow is detected rather than drawn.
* **Data** (`SolarSystemDataTests`, `MoonDataTests`): published values are plausible and consistent (Kepler's third law holds for the tabulated planets).
* **Trajectories** (`TrailTests`, `OrbitPathTests`, `OrbitReportAndIsolationTests`): bounded history, no growth, correct sampling, disposal.
* **Information panel** (`BodyInfoBuilderTests`): every row carries the right measured / simulated / approximate tag; text fits its column.
* **Visualization** (`Visualization/` tests): scaling is one-way and never changes the physics, projection, label layout, texture and starfield generators.

## Analytical references used

The tests compare against closed-form results rather than against the program's own output:

* Newton's law: F = G m1 m2 / r²; surface gravity of Earth 9.82 m/s²; the Sun's pull at 1 au 5.93 mm/s².
* Circular orbit: v = sqrt(G M / r), T = 2π sqrt(r³ / G M); total energy E = -G M m / 2r.
* Kepler ellipse: r = a (1 - e²) / (1 + e cos ν); T² = 4π² a³ / G (M + m); angular momentum L = m sqrt(G M a (1 - e²)).
* Two-body centre of mass moves in a straight line at constant velocity; Earth's wobble about the Earth-Moon barycentre is a / (1 + M_earth / M_moon) = about 4,670 km.

## What the tests do not and cannot show

* They do **not** prove the real solar system behaves like this; they show the simulation does what its physics model says, and that the model reproduces known results where known
  results exist (two-body orbits, published sidereal periods within the documented tolerances).
* In the full N-body system there is **no closed-form answer**, so tests check conserved quantities and boundedness instead of exact positions. Perfect Kepler orbits are not expected
  there (see [Physics.md](Physics.md)).
* Rendering and input (the MonoGame project) are checked by running the program, not by automated tests. Everything those files *decide* is in Core and tested.
* Timing is measured by the benchmark program, not asserted in tests, because timing assertions fail randomly on busy machines.
