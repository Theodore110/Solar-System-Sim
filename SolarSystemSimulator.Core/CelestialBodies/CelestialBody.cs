using System;
using SolarSystemSimulator.Physics;

namespace SolarSystemSimulator.CelestialBodies
{
    public enum BodyType
    {
        Star,
        Planet,
        Moon
    }

    /// <summary>
    /// Base class for every simulated body. All quantities are SI (kg, m, s, m/s, m/s^2).
    ///
    /// Dynamic state (<see cref="Position"/>, <see cref="Velocity"/>, <see cref="Acceleration"/>)
    /// is written by the physics engine. Everything else is configuration. Nothing in this
    /// class knows about rendering or visual scale.
    /// </summary>
    public abstract class CelestialBody
    {
        private double _rotationPeriod;
        private double _axialTilt;
        private Vector3d _rotationAxis = Vector3d.UnitY;
        private Vector3d _initialPosition;
        private Vector3d _initialVelocity;

        protected CelestialBody(
            string name, BodyType type, double mass, double radius, BodyColor color, CelestialBody parent)
        {
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("A celestial body needs a name.", nameof(name));
            if (!(mass > 0.0) || double.IsInfinity(mass))
                throw new ArgumentOutOfRangeException(nameof(mass), mass, "Mass must be a positive, finite number of kilograms.");
            if (!(radius > 0.0) || double.IsInfinity(radius))
                throw new ArgumentOutOfRangeException(nameof(radius), radius, "Radius must be a positive, finite number of metres.");

            Name = name;
            Type = type;
            Mass = mass;
            Radius = radius;
            Color = color;
            Parent = parent;
            ExertsGravity = true;
        }

        public string Name { get; }

        public BodyType Type { get; }

        /// <summary>Mass in kilograms.</summary>
        public double Mass { get; }

        /// <summary>Mean physical radius in metres (never a display-scaled value).</summary>
        public double Radius { get; }

        /// <summary>Base colour used by the renderer. Purely visual.</summary>
        public BodyColor Color { get; }

        /// <summary>The body this one orbits: the star for a planet, the planet for a moon, null for the star.</summary>
        public CelestialBody Parent { get; }

        // ---- Dynamic state, written by the physics engine -------------------------------------

        /// <summary>Position in metres. Origin and axes are defined by the system's creator (the factory in Stage 4).</summary>
        public Vector3d Position { get; set; }

        /// <summary>Velocity in m/s.</summary>
        public Vector3d Velocity { get; set; }

        /// <summary>Gravitational acceleration in m/s^2 from the most recent solver pass.</summary>
        public Vector3d Acceleration { get; set; }

        /// <summary>
        /// Whether this body pulls on others. A body with this set to false still FEELS gravity
        /// (it is a "test particle"). Used to switch off moon-on-planet forces for speed experiments,
        /// or to model a spacecraft. Defaults to true (full N-body).
        /// </summary>
        public bool ExertsGravity { get; set; }

        // ---- Gravitational properties ---------------------------------------------------------

        /// <summary>Standard gravitational parameter GM in m^3/s^2.</summary>
        public double Mu => PhysicsConstants.GravitationalConstant * Mass;

        /// <summary>Gravitational acceleration at the surface, GM / R^2, in m/s^2.</summary>
        public double SurfaceGravity => Mu / (Radius * Radius);

        /// <summary>Mean density in kg/m^3 assuming a sphere.</summary>
        public double MeanDensity => Mass / (4.0 / 3.0 * Math.PI * Radius * Radius * Radius);

        public double KineticEnergy => 0.5 * Mass * Velocity.LengthSquared;

        // ---- Rotation -------------------------------------------------------------------------

        /// <summary>
        /// Sidereal rotation period in seconds; 0 means "not rotating / unknown".
        /// Always positive: the spin DIRECTION comes from <see cref="RotationAxis"/>
        /// (right-hand rule), so Venus's retrograde spin is expressed by a tilt near 180 degrees.
        /// </summary>
        public double RotationPeriod
        {
            get => _rotationPeriod;
            set
            {
                if (!(value >= 0.0) || double.IsInfinity(value))
                    throw new ArgumentOutOfRangeException(nameof(value), value, "Rotation period must be a finite number of seconds, zero or greater.");
                _rotationPeriod = value;
            }
        }

        /// <summary>
        /// Axial tilt in radians, measured from the +Y axis (ecliptic north) toward +X.
        /// 0 = spin axis along +Y, PI/2 = lying in the ecliptic plane (Uranus is ~97.8 degrees).
        /// </summary>
        public double AxialTilt
        {
            get => _axialTilt;
            set
            {
                if (double.IsNaN(value) || double.IsInfinity(value))
                    throw new ArgumentOutOfRangeException(nameof(value), value, "Axial tilt must be finite.");
                _axialTilt = value;
                _rotationAxis = new Vector3d(Math.Sin(value), Math.Cos(value), 0.0);
            }
        }

        /// <summary>Unit vector along the spin axis (right-hand rule gives the spin direction).</summary>
        public Vector3d RotationAxis => _rotationAxis;

        /// <summary>Spin rate in rad/s (0 when the rotation period is unset).</summary>
        public double AngularVelocity => _rotationPeriod > 0.0 ? 2.0 * Math.PI / _rotationPeriod : 0.0;

        /// <summary>Current spin angle about <see cref="RotationAxis"/>, wrapped to [0, 2*PI).</summary>
        public double RotationAngle { get; private set; }

        /// <summary>
        /// Advances the spin angle. Rotation does not affect orbits here (bodies are treated
        /// as spheres), so it is kept outside the gravity integrator and used only for display.
        /// </summary>
        public void AdvanceRotation(double deltaSeconds)
        {
            double twoPi = 2.0 * Math.PI;
            double angle = (RotationAngle + AngularVelocity * deltaSeconds) % twoPi;
            if (angle < 0.0) angle += twoPi;
            RotationAngle = angle;
        }

        // ---- Initial conditions / reset -------------------------------------------------------

        /// <summary>
        /// Records the current position and velocity as the initial conditions used by
        /// <see cref="ResetToInitialState"/>. Call once after setting up the body.
        /// </summary>
        public void SaveInitialState()
        {
            _initialPosition = Position;
            _initialVelocity = Velocity;
        }

        /// <summary>Restores the saved initial position and velocity and clears acceleration and spin angle.</summary>
        public void ResetToInitialState()
        {
            Position = _initialPosition;
            Velocity = _initialVelocity;
            Acceleration = Vector3d.Zero;
            RotationAngle = 0.0;
        }

        public double DistanceTo(CelestialBody other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            return Vector3d.Distance(Position, other.Position);
        }

        public override string ToString()
        {
            return Name + " (" + Type + ")";
        }
    }
}
