using System;
using System.Text;

namespace SolarSystemSimulator.Simulation
{
    /// <summary>
    /// A one-line text box without any user-interface code: the typed characters, Backspace, Clear. Used for the custom
    /// speed field. Only printable ASCII (32 to 126) is accepted, because that is all the on-screen font can draw, and the
    /// length is limited so the text always fits its box.
    /// </summary>
    public sealed class LineEditor
    {
        private readonly StringBuilder _text = new StringBuilder();

        public LineEditor(int maxLength = 24)
        {
            if (maxLength < 1) throw new ArgumentOutOfRangeException(nameof(maxLength), maxLength, "The maximum length must be at least 1.");
            MaxLength = maxLength;
        }

        public int MaxLength { get; }

        public string Text => _text.ToString();

        public int Length => _text.Length;

        /// <summary>Adds a character at the end. Returns false (and changes nothing) for a non-printable character or when full.</summary>
        public bool Append(char c)
        {
            if (c < 32 || c > 126) return false;
            if (_text.Length >= MaxLength) return false;
            _text.Append(c);
            return true;
        }

        /// <summary>Removes the last character. Returns false if the text was already empty.</summary>
        public bool Backspace()
        {
            if (_text.Length == 0) return false;
            _text.Length--;
            return true;
        }

        public void Clear()
        {
            _text.Length = 0;
        }
    }
}
