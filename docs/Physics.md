# Physics

## Units and coordinates

* All internal quantities are **SI**: kilograms, metres, seconds, m/s, m/s². Nothing in `SolarSystemSimulator.Core/Physics` knows about pixels or
  display scale. Display scaling lives in `Visualization/VisualizationScale.cs` and is applied only when drawing.
* Values are `double` (about 15-16 significant digits). A position of 4.5 x 10^12 m (Neptune) is resolved to about a millimetre.
* Axes: right-handed, **Y up = ecliptic north**, X toward the vernal equinox of J2000. Orbital elements are converted into this frame by
  `Physics/EclipticFrame.cs`.
* Constants (`Physics/PhysicsConstants.cs`): G = 6.67430 x 10^-11 m³ kg⁻¹ s⁻², 1 au = 1.495978707 x 10^11 m.

## Newton's law of gravitation

The force on body *i* from body *j*, with **d** = **r**ⱼ − **r**ᵢ:

```
F_ij = G * m_i * m_j / |d|^2        directed from i toward j
a_i  = sum over j != i of  G * m_j * d / |d|^3
```

The mass of the body being accelerated cancels, so the acceleration depends only on the *other* bodies' masses.

`GravitySolver.ComputeAccelerations` evaluates each pair once and applies the result to both bodies with opposite signs (Newton's third law).
Consequently the sum of mass x acceleration over all bodies is zero up to rounding, which is why **total momentum is conserved** (tested).

**Softening.** The denominator uses `|d|^2 + eps^2` with eps = 1 m. This only prevents a division by zero if two bodies are ever placed on the same
point; for planetary distances (10^6 m and above) it changes the acceleration by less than one part in 10^12 (tested in
`DefaultSoftening_DoesNotChangePlanetaryAccelerations`).

**Which bodies interact.** *Every* body pulls *every other* body: the Sun, planets and all 18 moons (27 bodies, 351 pairs). That is why
Jupiter perturbs Earth, and why the Moon makes Earth wobble about the Earth-Moon barycentre by about 4,700 km. A body with `ExertsGravity = false`
still feels gravity but pulls nothing (used for test particles).

## Integration: velocity Verlet

Each step of length h:

```
x(t+h)   = x(t) + v(t) h + 1/2 a(t) h^2
a(t+h)   = acceleration at the NEW positions
v(t+h)   = v(t) + 1/2 (a(t) + a(t+h)) h
```

Velocity Verlet is **second-order accurate** (error per orbit shrinks 4x when h is halved; tested), **time-reversible**, and **symplectic**: it does not
make the energy of an orbit grow or shrink steadily, it only makes it oscillate by a tiny amount. Explicit Euler, kept in the code for comparison, spirals
outward and is shown to drift far more (`ExplicitEuler_DriftsFarMoreThanVelocityVerlet_OnTheSameOrbit`).

One acceleration evaluation per step is reused as the start of the next step, so a step costs one pass over all 351 pairs.

## Time steps and speed

The window may draw at any frame rate; the physics advances by *simulated* time. Each frame:

```
simulated seconds = min(real seconds since last frame, 0.1) x speed
```

`PhysicsWorld.Advance` splits that into equal sub-steps no longer than the maximum step. The maximum step is chosen only from the speed (never from the computer's
speed), so a given speed always produces the same simulation. See [Performance.md](Performance.md) and [Stage9-Controls.md](Stage9-Controls.md) for the step table.

## Initial conditions: measured versus simulated

* **Measured [M]**: published values typed into `Data/SolarSystemData.cs` and `Data/MoonData.cs`: masses, radii, rotation periods, axial tilts and the orbital elements
  (Standish, JPL "Keplerian Elements for Approximate Positions of the Major Planets", epoch J2000.0).
* **Simulated [S]**: everything after the first instant: positions, velocities, accelerations, energies, the period the simulation actually produces. These are results of
  the integration, not data.
* **Approximate [~]**: values that rest on an assumption, for example moons' rotation (assumed tidally locked).

At the start, each planet's position and velocity are computed from its tabulated elements (`OrbitalMechanics.PlaceFromElements`) around the centre of mass of everything
closer to the Sun, so that the outer planets orbit the right mass (the Sun and inner planets together). After that **nothing is scripted**: the motion
emerges from the gravity calculation. The tabulated *rates of change* of the elements are deliberately not used; the simulation computes the perturbations itself.

## What to expect, and what not to expect

The real solar system is a **perturbed N-body system**, not a set of independent two-body problems. Therefore:

* Perfect Keplerian orbits are **not** expected. Planet orbits slowly precess, exchange small amounts of energy and angular momentum, and an orbit's measured period
  differs a little from the textbook value (Saturn's year within about 0.05% when set up from the interior centre of mass; it would be 0.5% off if measured from the Sun alone).
* Exact Kepler results *are* expected, and tested, where the problem really is two bodies: an isolated two-body orbit must close, follow the Kepler ellipse, satisfy
  T² = 4π²a³/G(M+m) and conserve energy, momentum and angular momentum.
* In the full system the tests check what *must* hold instead: total momentum, total energy and angular momentum are conserved to a tight tolerance, planets stay within
  a small fraction of their orbit radius over years, and each moon stays bound to its planet.
* The model leaves out everything that is not point-mass gravity: general relativity (Mercury's perihelion precession is about 43 arcseconds per century too small), planetary oblateness,
  tides, radiation pressure, asteroids, comets and the other 300+ known moons.
* Numerical error is real: over many orbits the position error grows. Energy drift is below 10^-9 relative in the tested runs, and the effect of the longer fast-speed step is
  quantified in [Performance.md](Performance.md).

## Large and small values

* `double` handles the range from a moon's 10^6 m radius to 10^13 m distances without special treatment.
* Pair distances of 10^150 m would overflow when cubed; the solver then returns a clean **zero** attraction rather than NaN (tested).
* If a body's state ever becomes NaN or infinite, `PhysicsWorld` throws; `SimulationController` catches it, pauses, shows the message, and disables Start/Resume/Step until
  Reset (tested).
* The camera works relative to the focused body so single-precision rendering coordinates stay small.
