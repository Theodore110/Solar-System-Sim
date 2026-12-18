using System;
using SolarSystemSimulator.Information;
using SolarSystemSimulator.Visualization;

namespace SolarSystemSimulator.UserInterface
{
    /// <summary>
    /// Where the information panel goes and how big it is. It is a fixed number of characters wide (so it does not change
    /// width as the numbers change) and sits in the top-right corner. The mouse code uses the same rectangle to know when the
    /// pointer is over the panel, so it and the drawing cannot disagree.
    ///
    /// Lines from the top: the title, one line per row, a blank, the three legend lines, a blank, the three note lines.
    /// Columns: label (15 characters), a space, value (22), a space, tag (3).
    /// </summary>
    public static class InfoPanelLayout
    {
        public const int LabelChars = BodyInfo.MaxLabelLength;
        public const int ValueChars = BodyInfo.MaxValueLength;
        public const int TagChars = 3;

        /// <summary>Total characters per line: label, space, value, space, tag.</summary>
        public const int WidthChars = LabelChars + 1 + ValueChars + 1 + TagChars;

        /// <summary>Lines in the panel for a given number of rows (the title, the rows, and the fixed legend and notes).</summary>
        public static int LineCount(int rowCount)
        {
            if (rowCount < 0) throw new ArgumentOutOfRangeException(nameof(rowCount), rowCount, "The row count cannot be negative.");
            return 1 + rowCount + 1 + BodyInfo.Legend.Count + 1 + BodyInfo.ModelNotes.Count;
        }

        /// <summary>Distance in pixels from the panel's edge to its text.</summary>
        public static int Padding(int scale)
        {
            return 2 * scale;
        }

        public static UiRect Bounds(int viewportWidth, int viewportHeight, int scale, int rowCount)
        {
            if (viewportWidth < 1) throw new ArgumentOutOfRangeException(nameof(viewportWidth), viewportWidth, "The window width must be at least 1.");
            if (viewportHeight < 1) throw new ArgumentOutOfRangeException(nameof(viewportHeight), viewportHeight, "The window height must be at least 1.");
            if (scale < 1) throw new ArgumentOutOfRangeException(nameof(scale), scale, "The text scale must be at least 1.");

            int margin = 4 * scale;
            int pad = Padding(scale);
            int width = WidthChars * BitmapFont.CellWidth * scale + 2 * pad;
            int height = LineCount(rowCount) * BitmapFont.LineHeight(scale) + 2 * pad;
            int x = Math.Max(0, viewportWidth - margin - width);
            return new UiRect(x, margin, width, height);
        }
    }
}
