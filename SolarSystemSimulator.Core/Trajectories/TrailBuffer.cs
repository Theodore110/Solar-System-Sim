using System;
using SolarSystemSimulator.Physics;

namespace SolarSystemSimulator.Trajectories
{
    /// <summary>
    /// A fixed-size memory of a body's recent path. When it is full the oldest point is overwritten, so the history is
    /// always bounded and adding a point never allocates. Points are offsets (metres) from the body's parent, stored
    /// with the simulated time they were taken at. Index 0 is the oldest point still remembered.
    /// </summary>
    public sealed class TrailBuffer
    {
        private readonly Vector3d[] _offsets;
        private readonly double[] _times;
        private int _start;
        private int _count;

        public TrailBuffer(int capacity)
        {
            if (capacity < 2) throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "A trail needs room for at least 2 points.");

            _offsets = new Vector3d[capacity];
            _times = new double[capacity];
        }

        public int Capacity => _offsets.Length;

        public int Count => _count;

        public bool IsFull => _count == _offsets.Length;

        public void Add(double time, Vector3d offset)
        {
            int slot;
            if (_count < _offsets.Length)
            {
                slot = (_start + _count) % _offsets.Length;
                _count++;
            }
            else
            {
                slot = _start; // overwrite the oldest point
                _start = (_start + 1) % _offsets.Length;
            }

            _offsets[slot] = offset;
            _times[slot] = time;
        }

        /// <summary>The i-th point counted from the oldest (0) to the newest (Count - 1).</summary>
        public Vector3d GetOffset(int index)
        {
            return _offsets[SlotOf(index)];
        }

        /// <summary>The simulated time (seconds) at which the i-th point was recorded.</summary>
        public double GetTime(int index)
        {
            return _times[SlotOf(index)];
        }

        public void Clear()
        {
            _start = 0;
            _count = 0;
        }

        private int SlotOf(int index)
        {
            if (index < 0 || index >= _count) throw new ArgumentOutOfRangeException(nameof(index), index, "The index must be between 0 and Count - 1.");
            return (_start + index) % _offsets.Length;
        }
    }
}
