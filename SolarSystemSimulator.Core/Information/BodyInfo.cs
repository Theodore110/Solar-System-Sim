using System;
using System.Collections.Generic;

namespace SolarSystemSimulator.Information
{
    /// <summary>Where a number on the information panel comes from. The panel tags every row so that data and calculation are never confused.</summary>
    public enum InfoSource
    {
        /// <summary>Published astronomical data (reference values the simulation starts from, or classification). Never changes while the simulation runs.</summary>
        Measured,

        /// <summary>Calculated by the simulation from the current positions and velocities of the bodies. Changes as the simulation runs.</summary>
        Simulated,

        /// <summary>Calculated with a simplification that is stated next to it, for example the two-body orbit formulas applied to the present state.</summary>
        Approximate
    }

    /// <summary>One line of the information panel: a label, a value and the source of the value.</summary>
    public readonly struct InfoRow
    {
        public InfoRow(string label, string value, InfoSource source)
        {
            Label = label ?? throw new ArgumentNullException(nameof(label));
            Value = value ?? throw new ArgumentNullException(nameof(value));
            Source = source;
        }

        public string Label { get; }

        public string Value { get; }

        public InfoSource Source { get; }

        /// <summary>The short tag drawn after the value: "[M]", "[S]" or "[~]" (ASCII, so the built-in font can draw it).</summary>
        public string Tag => TagFor(Source);

        public static string TagFor(InfoSource source)
        {
            switch (source)
            {
                case InfoSource.Measured: return "[M]";
                case InfoSource.Simulated: return "[S]";
                default: return "[~]";
            }
        }
    }

    /// <summary>The content of the information panel for one body.</summary>
    public sealed class BodyInfo
    {
        /// <summary>Longest label, in characters, that the panel layout provides room for.</summary>
        public const int MaxLabelLength = 15;

        /// <summary>Longest value, in characters, that the panel layout provides room for.</summary>
        public const int MaxValueLength = 22;

        private readonly string _heading;

        public BodyInfo(string title, IReadOnlyList<InfoRow> rows)
        {
            Title = title ?? throw new ArgumentNullException(nameof(title));
            Rows = rows ?? throw new ArgumentNullException(nameof(rows));
            _heading = title + " - INFORMATION";
        }

        public string Title { get; }

        /// <summary>The heading drawn at the top of the panel: the title and the word INFORMATION. Built once, so drawing allocates nothing.</summary>
        public string Heading => _heading;

        public IReadOnlyList<InfoRow> Rows { get; }

        /// <summary>The key to the tags, shown at the bottom of the panel (ASCII, each line short enough for the panel).</summary>
        public static IReadOnlyList<string> Legend { get; } = new[]
        {
            "[M] measured: published data",
            "[S] simulated: from current state",
            "[~] approximate: see label"
        };

        /// <summary>The first three characters of each legend line: the tag it explains.</summary>
        public static IReadOnlyList<string> LegendTags { get; } = new[] { Legend[0].Substring(0, 3), Legend[1].Substring(0, 3), Legend[2].Substring(0, 3) };

        /// <summary>The rest of each legend line after the tag, so drawing the legend allocates nothing.</summary>
        public static IReadOnlyList<string> LegendTexts { get; } = new[] { Legend[0].Substring(3), Legend[1].Substring(3), Legend[2].Substring(3) };

        /// <summary>The note shown under the legend about the extent of the model.</summary>
        public static IReadOnlyList<string> ModelNotes { get; } = new[]
        {
            "Only the major moons are modelled.",
            "Osculating = two-body orbit that",
            "fits the present position+velocity."
        };
    }
}
