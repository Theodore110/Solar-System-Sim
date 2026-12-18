using System;
using System.Collections.Generic;
using System.Text;

namespace SolarSystemSimulator.UserInterface
{
    /// <summary>Fitting text into a given number of characters per line. The on-screen font has a fixed character width, so a count of characters is a count of pixels.</summary>
    public static class TextWrap
    {
        /// <summary>
        /// Breaks <paramref name="text"/> into lines of at most <paramref name="maxChars"/> characters at spaces. A single word
        /// longer than a line is split. Blank text gives one empty line. Runs of spaces are collapsed to one.
        /// </summary>
        public static IReadOnlyList<string> Wrap(string text, int maxChars)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            if (maxChars < 1) throw new ArgumentOutOfRangeException(nameof(maxChars), maxChars, "A line must hold at least one character.");

            var lines = new List<string>();
            var current = new StringBuilder();
            string[] words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            foreach (string original in words)
            {
                string word = original;
                while (word.Length > maxChars)
                {
                    if (current.Length > 0)
                    {
                        lines.Add(current.ToString());
                        current.Length = 0;
                    }

                    lines.Add(word.Substring(0, maxChars));
                    word = word.Substring(maxChars);
                }

                if (current.Length == 0)
                {
                    current.Append(word);
                }
                else if (current.Length + 1 + word.Length <= maxChars)
                {
                    current.Append(' ').Append(word);
                }
                else
                {
                    lines.Add(current.ToString());
                    current.Length = 0;
                    current.Append(word);
                }
            }

            if (current.Length > 0 || lines.Count == 0) lines.Add(current.ToString());
            return lines;
        }

        /// <summary>Shortens text that is too long to <paramref name="maxChars"/> characters, ending in "..". Shorter text is returned unchanged.</summary>
        public static string Clip(string text, int maxChars)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            if (maxChars < 1) throw new ArgumentOutOfRangeException(nameof(maxChars), maxChars, "At least one character must fit.");

            if (text.Length <= maxChars) return text;
            if (maxChars <= 2) return text.Substring(0, maxChars);
            return text.Substring(0, maxChars - 2) + "..";
        }
    }
}
