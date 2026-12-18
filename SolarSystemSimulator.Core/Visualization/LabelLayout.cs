using System;
using System.Collections.Generic;

namespace SolarSystemSimulator.Visualization
{
    /// <summary>
    /// Decides which labels to show when there are too many for the screen. Candidates are added with a rectangle and
    /// a priority; <see cref="Resolve"/> then accepts them from the highest priority down and rejects any label that
    /// would overlap one already accepted or lies entirely off the screen. The focused body therefore always keeps its
    /// label, planets win against moons, and nothing is drawn on top of anything else.
    ///
    /// Buffers are reused between frames, so a layout pass allocates nothing once warmed up.
    /// </summary>
    public sealed class LabelLayout
    {
        private struct Candidate
        {
            public double X, Y, Width, Height, Priority;
            public bool Accepted;
        }

        private readonly List<Candidate> _candidates = new List<Candidate>();
        private readonly List<int> _order = new List<int>();

        /// <summary>Number of candidates added since the last <see cref="Clear"/>.</summary>
        public int Count => _candidates.Count;

        public void Clear()
        {
            _candidates.Clear();
            _order.Clear();
        }

        /// <summary>Adds a label rectangle (top-left corner and size, in pixels) and returns its index.</summary>
        public int Add(double x, double y, double width, double height, double priority)
        {
            if (!(width > 0.0) || !(height > 0.0)) throw new ArgumentOutOfRangeException(nameof(width), "A label needs a positive size.");

            _candidates.Add(new Candidate { X = x, Y = y, Width = width, Height = height, Priority = priority });
            return _candidates.Count - 1;
        }

        public void Resolve(double screenWidth, double screenHeight)
        {
            _order.Clear();
            for (int i = 0; i < _candidates.Count; i++) _order.Add(i);

            // Highest priority first; earlier additions win ties so the result is stable from frame to frame.
            _order.Sort((a, b) =>
            {
                int byPriority = _candidates[b].Priority.CompareTo(_candidates[a].Priority);
                return byPriority != 0 ? byPriority : a.CompareTo(b);
            });

            for (int n = 0; n < _order.Count; n++)
            {
                int i = _order[n];
                Candidate c = _candidates[i];

                bool onScreen = c.X + c.Width > 0.0 && c.X < screenWidth && c.Y + c.Height > 0.0 && c.Y < screenHeight;
                bool free = onScreen;
                for (int m = 0; free && m < n; m++)
                {
                    Candidate other = _candidates[_order[m]];
                    if (!other.Accepted) continue;
                    if (c.X < other.X + other.Width && other.X < c.X + c.Width && c.Y < other.Y + other.Height && other.Y < c.Y + c.Height) free = false;
                }

                c.Accepted = free;
                _candidates[i] = c;
            }
        }

        /// <summary>Whether the label with this index was accepted by <see cref="Resolve"/>.</summary>
        public bool IsVisible(int index)
        {
            return _candidates[index].Accepted;
        }
    }
}
