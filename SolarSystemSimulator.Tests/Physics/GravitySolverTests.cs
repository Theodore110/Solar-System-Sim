using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;
using Xunit;

namespace SolarSystemSimulator.Tests.Physics
{
    /// <summary>
    /// Stage 2 tests: Newton's law, force/acceleration direction and magnitude, momentum at the
    /// force level, and numerical protection. Reference numbers are written out as literals
    /// (not taken from the code under test) so a bug in the solver cannot hide itself.
    /// </summary>
    public class GravitySolverTests
    {
        private const double G = 6.67430e-11;
        private const double EarthMass = 5.972e24;
        private const double EarthRadius = 6.371e6;
        private const double MoonMass = 7.342e22;
        private const double EarthMoonDistance = 3.844e8;
        private const double SunMass = 1.98847e30;
        private const double AU = 1.495978707e11;

        // ---- 1. Newton's law of universal gravitation ------------------------------------------

        [Fact]
        public void ForceMagnitude_EarthAndMoon_MatchesNewtonsLaw()
        {
            var solver = new GravitySolver();

            double force = solver.ForceMagnitude(EarthMass, MoonMass, EarthMoonDistance);

            double expected = G * EarthMass * MoonMass / (EarthMoonDistance * EarthMoonDistance);
            Approx.Relative(expected, force, 1e-12, "F = G m1 m2 / r^2");
            // Textbook value for the Earth-Moon pull is about 1.98e20 N.
            Approx.Relative(1.98e20, force, 0.01, "Earth-Moon force");
        }

        [Fact]
        public void ForceMagnitude_FollowsInverseSquareLaw()
        {
            var solver = new GravitySolver();

            double near = solver.ForceMagnitude(1e20, 1e22, 1e8);
            double far = solver.ForceMagnitude(1e20, 1e22, 2e8);
            double tenTimesFar = solver.ForceMagnitude(1e20, 1e22, 1e9);

            Approx.Relative(near / 4.0, far, 1e-12, "doubling the distance quarters the force");
            Approx.Relative(near / 100.0, tenTimesFar, 1e-12, "ten times the distance gives 1/100 of the force");
        }

        [Fact]
        public void ForceMagnitude_IsProportionalToEachMass_AndSymmetric()
        {
            var solver = new GravitySolver();

            double baseline = solver.ForceMagnitude(1e20, 1e22, 1e8);

            Approx.Relative(baseline * 3.0, solver.ForceMagnitude(3e20, 1e22, 1e8), 1e-12, "3 x m1");
            Approx.Relative(baseline * 5.0, solver.ForceMagnitude(1e20, 5e22, 1e8), 1e-12, "5 x m2");
            Approx.Relative(baseline, solver.ForceMagnitude(1e22, 1e20, 1e8), 1e-12, "swapping the masses");
        }

        [Fact]
        public void ForceMagnitude_RejectsInvalidInput()
        {
            var solver = new GravitySolver();

            Assert.Throws<ArgumentOutOfRangeException>(() => { solver.ForceMagnitude(1.0, 1.0, 0.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { solver.ForceMagnitude(1.0, 1.0, -5.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { solver.ForceMagnitude(1.0, 1.0, double.NaN); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { solver.ForceMagnitude(-1.0, 1.0, 1.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { solver.ForceMagnitude(1.0, double.PositiveInfinity, 1.0); });
        }

        // ---- 2. Direction of gravitational acceleration ----------------------------------------

        [Fact]
        public void Acceleration_PointsFromTargetTowardSource()
        {
            var solver = new GravitySolver();

            Vector3d toTheRight = solver.AccelerationFromPoint(Vector3d.Zero, new Vector3d(1e7, 0, 0), 1e24);
            Vector3d toTheLeft = solver.AccelerationFromPoint(new Vector3d(1e7, 0, 0), Vector3d.Zero, 1e24);

            Assert.True(toTheRight.X > 0.0, "target at origin is pulled toward +X");
            Approx.Absolute(0.0, toTheRight.Y, 0.0, "Y component");
            Approx.Absolute(0.0, toTheRight.Z, 0.0, "Z component");
            Assert.True(toTheLeft.X < 0.0, "target at +X is pulled toward the origin");
        }

        [Fact]
        public void Acceleration_InThreeDimensions_PointsAlongTheLineOfSight()
        {
            var solver = new GravitySolver();
            // (3, 4, 12) has length exactly 13, so the direction is (3/13, 4/13, 12/13).
            var source = new Vector3d(3e6, 4e6, 12e6);

            Vector3d a = solver.AccelerationFromPoint(Vector3d.Zero, source, 1e24);
            Vector3d direction = a.Normalized();

            Approx.Absolute(3.0 / 13.0, direction.X, 1e-12, "X direction cosine");
            Approx.Absolute(4.0 / 13.0, direction.Y, 1e-12, "Y direction cosine");
            Approx.Absolute(12.0 / 13.0, direction.Z, 1e-12, "Z direction cosine");
        }

        [Fact]
        public void TwoBodies_AttractEachOther_WithOppositeForces()
        {
            var solver = new GravitySolver();
            Planet a = TestBodies.At("A", 5e24, new Vector3d(-1e8, 2e7, 0));
            Planet b = TestBodies.At("B", 2e23, new Vector3d(3e7, -4e7, 5e7));

            solver.ComputeAccelerations(new CelestialBody[] { a, b });

            Vector3d towardB = (b.Position - a.Position).Normalized();
            Approx.Absolute(1.0, Vector3d.Dot(a.Acceleration.Normalized(), towardB), 1e-12, "A accelerates toward B");
            Approx.Absolute(-1.0, Vector3d.Dot(b.Acceleration.Normalized(), towardB), 1e-12, "B accelerates toward A");
        }

        // ---- 3. Magnitude of gravitational acceleration ----------------------------------------

        [Fact]
        public void Acceleration_AtEarthSurface_IsAbout9point82()
        {
            var solver = new GravitySolver();

            Vector3d a = solver.AccelerationFromPoint(new Vector3d(EarthRadius, 0, 0), Vector3d.Zero, EarthMass);

            Approx.Relative(9.82, a.Length, 0.005, "surface gravity from G M / R^2");
        }

        [Fact]
        public void Acceleration_FromSunAtOneAU_IsAbout5point93Millimetres()
        {
            var solver = new GravitySolver();

            Vector3d a = solver.AccelerationFromPoint(new Vector3d(AU, 0, 0), Vector3d.Zero, SunMass);

            Approx.Relative(5.93e-3, a.Length, 0.002, "Sun's pull at Earth's distance");
        }

        [Fact]
        public void Acceleration_MagnitudeEqualsGMOverRSquared_WithoutSoftening()
        {
            var solver = new GravitySolver(0.0);
            double r = 7.5e8;

            Vector3d a = solver.AccelerationFromPoint(Vector3d.Zero, new Vector3d(0, r, 0), 3e26);

            Approx.Relative(G * 3e26 / (r * r), a.Length, 1e-12, "G M / r^2");
        }

        [Fact]
        public void Accelerations_Superpose_AndCancelAtTheMidpointOfEqualMasses()
        {
            var solver = new GravitySolver();
            var left = new Vector3d(-1e8, 0, 0);
            var right = new Vector3d(1e8, 0, 0);

            Vector3d atMidpoint =
                solver.AccelerationFromPoint(Vector3d.Zero, left, 1e24) +
                solver.AccelerationFromPoint(Vector3d.Zero, right, 1e24);
            Approx.Absolute(0.0, atMidpoint.Length, 1e-15, "net acceleration at the midpoint");

            // Away from the midpoint the net result is exactly the vector sum of the two pulls.
            Planet probe = TestBodies.At("probe", 1.0, new Vector3d(3e7, 4e7, -2e7));
            Planet s1 = TestBodies.At("s1", 1e24, left);
            Planet s2 = TestBodies.At("s2", 4e24, right);
            var bodies = new CelestialBody[] { probe, s1, s2 };

            Vector3d net = solver.ComputeAccelerationOn(bodies, 0);
            Vector3d manual =
                solver.AccelerationFromPoint(probe.Position, s1.Position, s1.Mass) +
                solver.AccelerationFromPoint(probe.Position, s2.Position, s2.Mass);

            Approx.Absolute(0.0, (net - manual).Length / manual.Length, 1e-12, "superposition");
        }

        // ---- Momentum at the force level (Newton's third law) ----------------------------------

        [Fact]
        public void TotalMassTimesAcceleration_IsZero_ForAnIsolatedSystem()
        {
            var solver = new GravitySolver();
            var bodies = new CelestialBody[]
            {
                TestBodies.At("a", 2.0e30, new Vector3d(0, 0, 0)),
                TestBodies.At("b", 6.0e24, new Vector3d(1.5e11, 2e9, -3e9)),
                TestBodies.At("c", 1.9e27, new Vector3d(-7.8e11, 1e10, 4e11)),
                TestBodies.At("d", 7.3e22, new Vector3d(1.5e11 + 3.8e8, 2e9, -3e9)),
                TestBodies.At("e", 1.0e23, new Vector3d(4.5e12, -6e11, 2e12)),
            };

            solver.ComputeAccelerations(bodies);

            Vector3d net = Vector3d.Zero;
            double largest = 0.0;
            foreach (CelestialBody body in bodies)
            {
                Vector3d force = body.Acceleration * body.Mass;
                net += force;
                largest = Math.Max(largest, force.Length);
            }

            Assert.True(net.Length / largest < 1e-12,
                "sum of forces should cancel; residual " + net.Length.ToString("E3") + " N vs largest " + largest.ToString("E3") + " N");
        }

        [Fact]
        public void PairForces_AreEqualAndOpposite_ForUnequalMasses()
        {
            var solver = new GravitySolver();
            Planet heavy = TestBodies.At("heavy", 1.0e28, Vector3d.Zero);
            Planet light = TestBodies.At("light", 3.0e20, new Vector3d(4e9, -1e9, 2e9));

            solver.ComputeAccelerations(new CelestialBody[] { heavy, light });

            Vector3d forceOnHeavy = heavy.Acceleration * heavy.Mass;
            Vector3d forceOnLight = light.Acceleration * light.Mass;
            Approx.Absolute(0.0, (forceOnHeavy + forceOnLight).Length / forceOnLight.Length, 1e-12, "F_12 = -F_21");
            Assert.True(light.Acceleration.Length > heavy.Acceleration.Length * 1e6, "the light body accelerates far more");
        }

        // ---- Solver behaviour ------------------------------------------------------------------

        [Fact]
        public void ComputeAccelerations_OverwritesInsteadOfAccumulating()
        {
            var solver = new GravitySolver();
            Planet a = TestBodies.At("a", 1e24, Vector3d.Zero);
            Planet b = TestBodies.At("b", 1e22, new Vector3d(1e8, 0, 0));
            a.Acceleration = new Vector3d(99, 99, 99); // stale data from an earlier pass
            var bodies = new CelestialBody[] { a, b };

            solver.ComputeAccelerations(bodies);
            Vector3d first = a.Acceleration;
            solver.ComputeAccelerations(bodies);

            Assert.Equal(first, a.Acceleration);
            Assert.True(first.X > 0.0 && Math.Abs(first.X) < 1.0, "stale value must be gone");
        }

        [Fact]
        public void ComputeAccelerationOn_AgreesWithComputeAccelerations()
        {
            var solver = new GravitySolver();
            var bodies = new CelestialBody[]
            {
                TestBodies.At("sun", 1.989e30, Vector3d.Zero),
                TestBodies.At("earth", 5.972e24, new Vector3d(AU, 0, 0)),
                TestBodies.At("moon", 7.342e22, new Vector3d(AU + EarthMoonDistance, 0, 1e6)),
            };

            solver.ComputeAccelerations(bodies);

            for (int i = 0; i < bodies.Length; i++)
            {
                Vector3d single = solver.ComputeAccelerationOn(bodies, i);
                Approx.Absolute(0.0, (single - bodies[i].Acceleration).Length / single.Length, 1e-12, "body " + i);
            }
        }

        [Fact]
        public void ForceOn_EqualsMassTimesAcceleration_AndMatchesNewtonsMagnitude()
        {
            var solver = new GravitySolver(0.0);
            Planet earth = TestBodies.At("earth", EarthMass, Vector3d.Zero);
            Planet moon = TestBodies.At("moon", MoonMass, new Vector3d(EarthMoonDistance, 0, 0));

            Vector3d forceOnMoon = solver.ForceOn(moon, earth);

            Approx.Relative(solver.ForceMagnitude(EarthMass, MoonMass, EarthMoonDistance), forceOnMoon.Length, 1e-12, "|F|");
            Assert.True(forceOnMoon.X < 0.0, "the Moon is pulled back toward Earth");

            Vector3d viaAcceleration = solver.AccelerationFromPoint(moon.Position, earth.Position, EarthMass) * MoonMass;
            Assert.Equal(viaAcceleration, forceOnMoon);
        }

        [Fact]
        public void TestParticle_FeelsGravityButExertsNone()
        {
            var solver = new GravitySolver();
            Planet sun = TestBodies.At("sun", SunMass, Vector3d.Zero);
            Planet probe = TestBodies.At("probe", 1000.0, new Vector3d(AU, 0, 0));
            probe.ExertsGravity = false;

            solver.ComputeAccelerations(new CelestialBody[] { sun, probe });

            Assert.Equal(Vector3d.Zero, sun.Acceleration);
            Approx.Relative(5.93e-3, probe.Acceleration.Length, 0.002, "probe acceleration");
            Assert.Equal(Vector3d.Zero, solver.ForceOn(sun, probe));
        }

        // ---- Numerical protection --------------------------------------------------------------

        [Fact]
        public void CoincidentBodies_GiveZeroAcceleration_NotNaN()
        {
            foreach (double softening in new[] { 0.0, GravitySolver.DefaultSofteningLength })
            {
                var solver = new GravitySolver(softening);
                Planet a = TestBodies.At("a", 1e24, new Vector3d(5, 5, 5));
                Planet b = TestBodies.At("b", 1e24, new Vector3d(5, 5, 5));

                solver.ComputeAccelerations(new CelestialBody[] { a, b });

                Assert.True(a.Acceleration.IsFinite && b.Acceleration.IsFinite, "finite for softening " + softening);
                Assert.Equal(Vector3d.Zero, a.Acceleration);
            }
        }

        [Fact]
        public void Softening_KeepsAccelerationBoundedAtVerySmallSeparation()
        {
            double softening = 1000.0;
            double mass = 1e24;
            var solver = new GravitySolver(softening);
            Planet a = TestBodies.At("a", mass, Vector3d.Zero);
            Planet b = TestBodies.At("b", mass, new Vector3d(1.0, 0, 0)); // 1 m apart: unsoftened would be 6.7e13 m/s^2

            solver.ComputeAccelerations(new CelestialBody[] { a, b });

            double ceiling = G * mass / (softening * softening); // the true maximum is about 0.385 of this
            Assert.True(a.Acceleration.IsFinite, "finite");
            Assert.True(a.Acceleration.Length <= ceiling, "bounded by G m / eps^2");
        }

        [Fact]
        public void DefaultSoftening_DoesNotChangePlanetaryAccelerations()
        {
            var exact = new GravitySolver(0.0);
            var softened = new GravitySolver();

            double[] distances = { 9.376e6 /* Phobos */, EarthMoonDistance, AU, 4.5e12 /* Neptune */ };
            foreach (double r in distances)
            {
                Vector3d a0 = exact.AccelerationFromPoint(Vector3d.Zero, new Vector3d(r, 0, 0), 1e24);
                Vector3d a1 = softened.AccelerationFromPoint(Vector3d.Zero, new Vector3d(r, 0, 0), 1e24);
                Approx.Relative(a0.Length, a1.Length, 1e-12, "distance " + r.ToString("E2"));
            }
        }

        [Fact]
        public void Solver_RejectsInvalidSettingsAndNullInput()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => { new GravitySolver(-1.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new GravitySolver(double.NaN); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new GravitySolver(1.0, 0.0); });
            Assert.Throws<ArgumentNullException>(() => { new GravitySolver().ComputeAccelerations(null); });
            Assert.Throws<ArgumentOutOfRangeException>(
                () => { new GravitySolver().ComputeAccelerationOn(new CelestialBody[0], 0); });
        }

        // ---- Potential energy (used for conservation monitoring in Stage 3) ---------------------

        [Fact]
        public void PotentialEnergy_OfTwoBodies_IsMinusGm1m2OverR()
        {
            var solver = new GravitySolver(0.0);
            Planet earth = TestBodies.At("earth", EarthMass, Vector3d.Zero);
            Planet moon = TestBodies.At("moon", MoonMass, new Vector3d(EarthMoonDistance, 0, 0));

            double energy = solver.PotentialEnergy(new CelestialBody[] { earth, moon });

            Approx.Relative(-G * EarthMass * MoonMass / EarthMoonDistance, energy, 1e-12, "U = -G m1 m2 / r");
        }

        [Fact]
        public void Force_IsTheNegativeGradientOfPotentialEnergy()
        {
            // F = -dU/dr, checked by central finite difference. This ties the force law and the
            // energy used for conservation checks together, so they cannot silently disagree.
            var solver = new GravitySolver(); // default softening, as used in the simulation
            double r = 3.844e8;
            double h = 1.0e3;
            Planet earth = TestBodies.At("earth", EarthMass, Vector3d.Zero);
            Planet moon = TestBodies.At("moon", MoonMass, new Vector3d(r, 0, 0));
            var bodies = new CelestialBody[] { earth, moon };

            moon.Position = new Vector3d(r + h, 0, 0);
            double uPlus = solver.PotentialEnergy(bodies);
            moon.Position = new Vector3d(r - h, 0, 0);
            double uMinus = solver.PotentialEnergy(bodies);
            moon.Position = new Vector3d(r, 0, 0);

            double forceFromEnergy = -(uPlus - uMinus) / (2.0 * h); // negative: toward Earth
            Vector3d forceFromSolver = solver.ForceOn(moon, earth);

            Approx.Relative(forceFromSolver.X, forceFromEnergy, 1e-6, "force vs -dU/dr");
        }
    }
}
