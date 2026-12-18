using System;
using System.Collections.Generic;
using SolarSystemSimulator.CelestialBodies;

namespace SolarSystemSimulator.Physics
{
    /// <summary>
    /// Osculating (instantaneous two-body) orbital elements computed from a relative state.
    /// In a real N-body system these drift slowly because of perturbations from other bodies,
    /// so they describe "the Kepler orbit this body would follow right now".
    /// </summary>
    public readonly struct OrbitalElements
    {
        public OrbitalElements(
            double semiMajorAxis, double eccentricity, double period, double inclination,
            double longitudeOfAscendingNode, double argumentOfPeriapsis,
            double specificEnergy, Vector3d specificAngularMomentum, double periapsis, double apoapsis)
        {
            SemiMajorAxis = semiMajorAxis;
            Eccentricity = eccentricity;
            Period = period;
            Inclination = inclination;
            LongitudeOfAscendingNode = longitudeOfAscendingNode;
            ArgumentOfPeriapsis = argumentOfPeriapsis;
            SpecificEnergy = specificEnergy;
            SpecificAngularMomentum = specificAngularMomentum;
            Periapsis = periapsis;
            Apoapsis = apoapsis;
        }

        /// <summary>Semi-major axis in metres. Negative for a hyperbolic path, infinite for a parabolic one.</summary>
        public readonly double SemiMajorAxis;

        public readonly double Eccentricity;

        /// <summary>Orbital period in seconds, or NaN if the orbit is not bound.</summary>
        public readonly double Period;

        /// <summary>Angle between the orbit normal and ecliptic north (+Y), in radians. 0 = prograde in the ecliptic plane.</summary>
        public readonly double Inclination;

        /// <summary>
        /// Longitude of the ascending node in the standard ecliptic frame, radians in [0, 2 pi).
        /// Zero when the orbit lies in the ecliptic (the node is then undefined).
        /// </summary>
        public readonly double LongitudeOfAscendingNode;

        /// <summary>
        /// Argument of periapsis, radians in [0, 2 pi). For an orbit in the ecliptic plane this is the
        /// longitude of periapsis; zero for an exactly circular orbit (periapsis is then undefined).
        /// </summary>
        public readonly double ArgumentOfPeriapsis;

        /// <summary>Orbital energy per unit mass, v^2/2 - mu/r, in J/kg. Negative when bound.</summary>
        public readonly double SpecificEnergy;

        /// <summary>r x v in m^2/s. Points along +Y for a counter-clockwise orbit seen from ecliptic north.</summary>
        public readonly Vector3d SpecificAngularMomentum;

        /// <summary>Closest approach distance in metres.</summary>
        public readonly double Periapsis;

        /// <summary>Farthest distance in metres (infinite when not bound).</summary>
        public readonly double Apoapsis;

        public bool IsBound => SpecificEnergy < 0.0;
    }

    /// <summary>
    /// Closed-form two-body (Kepler) relations. The simulation does not use any of this to move
    /// bodies: it is used to set up initial conditions and to check the numerical results against
    /// analytic expectations.
    /// </summary>
    public static class OrbitalMechanics
    {
        /// <summary>
        /// Gravitational parameter of the relative motion of two bodies, G (M + m). Using the sum of
        /// both masses (rather than just the primary's) is what makes the period exact for comparable
        /// masses such as Earth and the Moon.
        /// </summary>
        public static double TwoBodyMu(CelestialBody primary, CelestialBody secondary)
        {
            if (primary == null) throw new ArgumentNullException(nameof(primary));
            if (secondary == null) throw new ArgumentNullException(nameof(secondary));
            return PhysicsConstants.GravitationalConstant * (primary.Mass + secondary.Mass);
        }

        /// <summary>Speed of a circular orbit of the given radius: sqrt(mu / r).</summary>
        public static double CircularSpeed(double mu, double radius)
        {
            return Math.Sqrt(mu / radius);
        }

        /// <summary>Kepler's third law: T = 2 pi sqrt(a^3 / mu).</summary>
        public static double Period(double mu, double semiMajorAxis)
        {
            return 2.0 * Math.PI * Math.Sqrt(semiMajorAxis * semiMajorAxis * semiMajorAxis / mu);
        }

        /// <summary>Vis-viva equation: speed at distance r on an orbit of semi-major axis a.</summary>
        public static double VisViva(double mu, double radius, double semiMajorAxis)
        {
            return Math.Sqrt(mu * (2.0 / radius - 1.0 / semiMajorAxis));
        }

        /// <summary>Escape speed from distance r: sqrt(2 mu / r).</summary>
        public static double EscapeSpeed(double mu, double radius)
        {
            return Math.Sqrt(2.0 * mu / radius);
        }

        /// <summary>
        /// Orbital elements of <paramref name="body"/> relative to <paramref name="primary"/>, from their
        /// current positions and velocities, using mu = G (M + m).
        /// </summary>
        public static OrbitalElements ComputeElements(CelestialBody body, CelestialBody primary)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            if (primary == null) throw new ArgumentNullException(nameof(primary));

            return ComputeElements(
                body.Position - primary.Position,
                body.Velocity - primary.Velocity,
                TwoBodyMu(primary, body));
        }

        /// <summary>Orbital elements from a relative position (m), relative velocity (m/s) and mu (m^3/s^2).</summary>
        public static OrbitalElements ComputeElements(Vector3d relativePosition, Vector3d relativeVelocity, double mu)
        {
            double r = relativePosition.Length;
            double v2 = relativeVelocity.LengthSquared;
            double specificEnergy = 0.5 * v2 - mu / r;

            Vector3d h = Vector3d.Cross(relativePosition, relativeVelocity);
            double hLength = h.Length;

            // Eccentricity vector: points at periapsis, its length is the eccentricity.
            Vector3d eVector = Vector3d.Cross(relativeVelocity, h) / mu - relativePosition / r;
            double e = eVector.Length;

            double semiMajorAxis = specificEnergy == 0.0 ? double.PositiveInfinity : -mu / (2.0 * specificEnergy);
            double period = specificEnergy < 0.0 ? Period(mu, semiMajorAxis) : double.NaN;
            double inclination = hLength > 0.0 ? Math.Acos(Math.Max(-1.0, Math.Min(1.0, h.Y / hLength))) : double.NaN;

            double semiLatusRectum = hLength * hLength / mu;
            double periapsis = semiLatusRectum / (1.0 + e);
            double apoapsis = e < 1.0 ? semiLatusRectum / (1.0 - e) : double.PositiveInfinity;

            // Node and periapsis angles are defined in the standard ecliptic frame (z north).
            Vector3d hEcliptic = EclipticFrame.ToEcliptic(h);
            Vector3d eEcliptic = EclipticFrame.ToEcliptic(eVector);
            double nodeLongitude = 0.0;
            double periapsisArgument = 0.0;
            double nodeLength = Math.Sqrt(hEcliptic.X * hEcliptic.X + hEcliptic.Y * hEcliptic.Y); // |h| sin(i)
            if (hLength > 0.0 && nodeLength > 1e-10 * hLength)
            {
                double nx = -hEcliptic.Y; // node vector n = z x h points at the ascending node
                double ny = hEcliptic.X;
                nodeLongitude = EclipticFrame.NormalizeAngle(Math.Atan2(ny, nx));
                if (e > 1e-11)
                {
                    double cosArgument = (nx * eEcliptic.X + ny * eEcliptic.Y) / (nodeLength * e);
                    periapsisArgument = Math.Acos(Math.Max(-1.0, Math.Min(1.0, cosArgument)));
                    if (eEcliptic.Z < 0.0) periapsisArgument = 2.0 * Math.PI - periapsisArgument;
                }
            }
            else if (e > 1e-11)
            {
                // The orbit lies in the ecliptic, so there is no node: report the longitude of periapsis.
                periapsisArgument = EclipticFrame.NormalizeAngle(Math.Atan2(eEcliptic.Y, eEcliptic.X));
                if (hEcliptic.Z < 0.0) periapsisArgument = EclipticFrame.NormalizeAngle(-periapsisArgument);
            }

            return new OrbitalElements(
                semiMajorAxis, e, period, inclination, nodeLongitude, periapsisArgument,
                specificEnergy, h, periapsis, apoapsis);
        }

        /// <summary>
        /// Solves Kepler's equation E - e sin E = M for the eccentric anomaly E by Newton's method.
        /// </summary>
        /// <param name="meanAnomaly">Mean anomaly in radians (any value; it is wrapped).</param>
        /// <param name="eccentricity">Eccentricity in [0, 1).</param>
        public static double SolveKepler(double meanAnomaly, double eccentricity)
        {
            if (!(eccentricity >= 0.0 && eccentricity < 1.0))
                throw new ArgumentOutOfRangeException(nameof(eccentricity), eccentricity, "Eccentricity must be in [0, 1).");
            if (double.IsNaN(meanAnomaly) || double.IsInfinity(meanAnomaly))
                throw new ArgumentOutOfRangeException(nameof(meanAnomaly), meanAnomaly, "Mean anomaly must be finite.");

            double m = EclipticFrame.NormalizeAngle(meanAnomaly);
            if (m > Math.PI) m -= 2.0 * Math.PI; // work in (-pi, pi]

            double e = eccentricity;
            double eccentricAnomaly = e < 0.8 ? m + e * Math.Sin(m) : Math.PI * Math.Sign(m == 0.0 ? 1.0 : m);
            for (int iteration = 0; iteration < 50; iteration++)
            {
                double f = eccentricAnomaly - e * Math.Sin(eccentricAnomaly) - m;
                double step = f / (1.0 - e * Math.Cos(eccentricAnomaly));
                eccentricAnomaly -= step;
                if (Math.Abs(step) < 1e-14) return eccentricAnomaly;
            }

            throw new InvalidOperationException(
                "Kepler's equation did not converge for M = " + meanAnomaly + ", e = " + eccentricity + ".");
        }

        /// <summary>
        /// Sets position and velocity of <paramref name="body"/> from classical Kepler elements, relative to
        /// <paramref name="primary"/>'s current state, using the attracting mass of the primary alone
        /// (mu = G (M + m)).
        /// </summary>
        public static void PlaceFromElements(CelestialBody body, CelestialBody primary, KeplerElements elements)
        {
            if (primary == null) throw new ArgumentNullException(nameof(primary));
            PlaceFromElements(body, primary, elements, primary.Mass);
        }

        /// <summary>
        /// Sets position and velocity of <paramref name="body"/> from classical Kepler elements, relative to
        /// <paramref name="primary"/>'s current state, with mu = G (<paramref name="centralMass"/> + m).
        ///
        /// A planet far from the Sun is attracted by the Sun PLUS the inner planets (which sit close to the
        /// Sun as seen from far away), so passing that larger interior mass as <paramref name="centralMass"/>
        /// gives the planet the speed that matches its real, published orbital period.
        ///
        /// This only creates INITIAL CONDITIONS. After this the body moves purely under gravity.
        /// </summary>
        /// <param name="referenceTilt">
        /// Tilt of the reference plane (the plane the inclination and node are measured from) away from the
        /// ecliptic, in radians. 0 (the default) means the ecliptic. A planet's equatorial plane is selected by
        /// passing its <see cref="CelestialBody.AxialTilt"/>: the orbit normal for inclination 0 then equals the
        /// planet's <see cref="CelestialBody.RotationAxis"/>, so moons orbit in the planet's equatorial plane.
        /// </param>
        public static void PlaceFromElements(
            CelestialBody body, CelestialBody primary, KeplerElements elements, double centralMass,
            double referenceTilt = 0.0)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            if (primary == null) throw new ArgumentNullException(nameof(primary));
            if (!(centralMass > 0.0) || double.IsInfinity(centralMass))
                throw new ArgumentOutOfRangeException(nameof(centralMass), centralMass, "Central mass must be positive and finite.");

            double a = elements.SemiMajorAxis;
            double e = elements.Eccentricity;
            if (!(a > 0.0) || double.IsInfinity(a))
                throw new ArgumentOutOfRangeException(nameof(elements), a, "Semi-major axis must be positive and finite.");
            if (!(e >= 0.0 && e < 1.0))
                throw new ArgumentOutOfRangeException(nameof(elements), e, "Eccentricity must be in [0, 1) for a bound orbit.");

            double mu = PhysicsConstants.GravitationalConstant * (centralMass + body.Mass);

            // Position and velocity in the orbit's own plane (x toward periapsis).
            double eccentricAnomaly = SolveKepler(elements.MeanAnomaly, e);
            double cosE = Math.Cos(eccentricAnomaly);
            double sinE = Math.Sin(eccentricAnomaly);
            double sqrtOneMinusESquared = Math.Sqrt(1.0 - e * e);
            double r = a * (1.0 - e * cosE);
            double xOrbit = a * (cosE - e);
            double yOrbit = a * sqrtOneMinusESquared * sinE;
            double speedFactor = Math.Sqrt(mu * a) / r;
            double vxOrbit = -speedFactor * sinE;
            double vyOrbit = speedFactor * sqrtOneMinusESquared * cosE;

            // Rotate from the orbit plane into the ecliptic: Rz(node) Rx(inclination) Rz(argument of periapsis).
            double cosNode = Math.Cos(elements.LongitudeOfAscendingNode);
            double sinNode = Math.Sin(elements.LongitudeOfAscendingNode);
            double cosArg = Math.Cos(elements.ArgumentOfPeriapsis);
            double sinArg = Math.Sin(elements.ArgumentOfPeriapsis);
            double cosInc = Math.Cos(elements.Inclination);
            double sinInc = Math.Sin(elements.Inclination);

            var towardPeriapsis = new Vector3d(
                cosNode * cosArg - sinNode * sinArg * cosInc,
                sinNode * cosArg + cosNode * sinArg * cosInc,
                sinArg * sinInc);
            var perpendicularInPlane = new Vector3d(
                -cosNode * sinArg - sinNode * cosArg * cosInc,
                -sinNode * sinArg + cosNode * cosArg * cosInc,
                cosArg * sinInc);

            Vector3d positionEcliptic = towardPeriapsis * xOrbit + perpendicularInPlane * yOrbit;
            Vector3d velocityEcliptic = towardPeriapsis * vxOrbit + perpendicularInPlane * vyOrbit;

            Vector3d relativePosition = EclipticFrame.ToSimulation(positionEcliptic);
            Vector3d relativeVelocity = EclipticFrame.ToSimulation(velocityEcliptic);
            if (referenceTilt != 0.0)
            {
                if (double.IsNaN(referenceTilt) || double.IsInfinity(referenceTilt))
                    throw new ArgumentOutOfRangeException(nameof(referenceTilt), referenceTilt, "Reference tilt must be finite.");
                relativePosition = EclipticFrame.RotateAboutSimulationZ(relativePosition, -referenceTilt);
                relativeVelocity = EclipticFrame.RotateAboutSimulationZ(relativeVelocity, -referenceTilt);
            }

            body.Position = primary.Position + relativePosition;
            body.Velocity = primary.Velocity + relativeVelocity;
        }

        /// <summary>
        /// Places <paramref name="body"/> at the closest point (periapsis) of a prograde Kepler orbit around
        /// <paramref name="primary"/>, in the ecliptic (X-Z) plane, with the speed from the vis-viva equation.
        /// Position and velocity are set relative to the primary's current position and velocity.
        /// The orbit is counter-clockwise seen from ecliptic north (+Y).
        ///
        /// This only sets INITIAL CONDITIONS. After this the body moves purely under gravity.
        /// </summary>
        /// <param name="semiMajorAxis">Semi-major axis in metres (the radius, for a circular orbit).</param>
        /// <param name="eccentricity">0 = circular; must be below 1 (a bound orbit).</param>
        /// <param name="periapsisAngle">Direction of periapsis in the X-Z plane, radians from +X toward +Z.</param>
        public static void PlaceAtPeriapsis(
            CelestialBody body, CelestialBody primary,
            double semiMajorAxis, double eccentricity, double periapsisAngle = 0.0)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            if (primary == null) throw new ArgumentNullException(nameof(primary));
            if (!(semiMajorAxis > 0.0) || double.IsInfinity(semiMajorAxis))
                throw new ArgumentOutOfRangeException(nameof(semiMajorAxis), semiMajorAxis, "Semi-major axis must be positive and finite.");
            if (!(eccentricity >= 0.0 && eccentricity < 1.0))
                throw new ArgumentOutOfRangeException(nameof(eccentricity), eccentricity, "Eccentricity must be in [0, 1) for a bound orbit.");

            double mu = TwoBodyMu(primary, body);
            double periapsisDistance = semiMajorAxis * (1.0 - eccentricity);
            double periapsisSpeed = Math.Sqrt(mu * (1.0 + eccentricity) / periapsisDistance);

            var radial = new Vector3d(Math.Cos(periapsisAngle), 0.0, Math.Sin(periapsisAngle));
            Vector3d tangential = Vector3d.Cross(Vector3d.UnitY, radial); // gives angular momentum along +Y

            body.Position = primary.Position + radial * periapsisDistance;
            body.Velocity = primary.Velocity + tangential * periapsisSpeed;
        }

        /// <summary>
        /// Shifts all bodies so that the centre of mass sits at the origin and is at rest (total momentum
        /// zero). Relative positions and velocities are untouched, so every orbit keeps its shape.
        /// Call this after placing bodies and before <see cref="PhysicsWorld.SaveInitialState"/>.
        /// </summary>
        public static void CenterOnBarycenter(IReadOnlyList<CelestialBody> bodies)
        {
            if (bodies == null) throw new ArgumentNullException(nameof(bodies));

            Vector3d centre = SystemMeasurements.CenterOfMass(bodies);
            Vector3d drift = SystemMeasurements.CenterOfMassVelocity(bodies);
            for (int i = 0; i < bodies.Count; i++)
            {
                bodies[i].Position = bodies[i].Position - centre;
                bodies[i].Velocity = bodies[i].Velocity - drift;
            }
        }
    }
}
