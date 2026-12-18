using System;

namespace SolarSystemSimulator.Physics
{
    /// <summary>
    /// Measures an orbital period from simulated motion: it accumulates the angle swept by the position of a
    /// body around its parent (measured about the orbit's normal) and records, by linear interpolation, the
    /// moment each full 2 pi turn is completed.
    ///
    /// Works for any orbit orientation (including retrograde and steeply tilted ones such as Uranus's moons),
    /// because angles are measured about the orbit normal rather than a fixed plane. Feed it samples that are
    /// less than half an orbit apart.
    /// </summary>
    public sealed class RevolutionCounter
    {
        private readonly Vector3d _normal;
        private Vector3d _previous;
        private double _previousTime;
        private double _startTime;
        private double _swept;
        private double _nextTarget = 2.0 * Math.PI;
        private double _lastCrossingTime;
        private bool _started;

        /// <param name="orbitNormal">Direction about which the body circulates counter-clockwise (need not be unit length).</param>
        public RevolutionCounter(Vector3d orbitNormal)
        {
            _normal = orbitNormal.Normalized();
            if (_normal.LengthSquared == 0.0)
                throw new ArgumentException("The orbit normal must not be the zero vector.", nameof(orbitNormal));
        }

        /// <summary>Creates a counter whose normal is the angular momentum direction r x v of the given relative state.</summary>
        public static RevolutionCounter FromState(Vector3d relativePosition, Vector3d relativeVelocity)
        {
            return new RevolutionCounter(Vector3d.Cross(relativePosition, relativeVelocity));
        }

        /// <summary>Number of full turns completed since <see cref="Start"/>.</summary>
        public int Revolutions { get; private set; }

        /// <summary>Total angle swept so far in radians (negative if moving against the normal).</summary>
        public double SweptAngle => _swept;

        /// <summary>Time of the most recently completed turn, in the caller's time units.</summary>
        public double LastCompletionTime => _lastCrossingTime;

        /// <summary>
        /// Average period in the caller's time units: the time of the last completed turn divided by the number of
        /// turns, or NaN if no turn has been completed.
        /// </summary>
        public double MeasuredPeriod => Revolutions > 0 ? (_lastCrossingTime - _startTime) / Revolutions : double.NaN;

        public void Start(double time, Vector3d relativePosition)
        {
            _previous = relativePosition;
            _previousTime = time;
            _startTime = time;
            _swept = 0.0;
            _nextTarget = 2.0 * Math.PI;
            Revolutions = 0;
            _lastCrossingTime = time;
            _started = true;
        }

        public void Update(double time, Vector3d relativePosition)
        {
            if (!_started) throw new InvalidOperationException("Call Start() before Update().");

            double cross = Vector3d.Dot(_normal, Vector3d.Cross(_previous, relativePosition));
            double dot = Vector3d.Dot(_previous, relativePosition);
            double delta = Math.Atan2(cross, dot);

            double sweptBefore = _swept;
            _swept += delta;
            while (delta > 0.0 && _swept >= _nextTarget)
            {
                double fraction = (_nextTarget - sweptBefore) / delta;
                _lastCrossingTime = _previousTime + fraction * (time - _previousTime);
                Revolutions++;
                _nextTarget += 2.0 * Math.PI;
            }

            _previous = relativePosition;
            _previousTime = time;
        }
    }
}
