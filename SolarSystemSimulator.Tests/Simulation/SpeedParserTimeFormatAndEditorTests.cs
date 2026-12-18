using System;
using SolarSystemSimulator.Simulation;
using Xunit;

namespace SolarSystemSimulator.Tests.Simulation
{
    public class SpeedParserTests
    {
        private static double Speed(string text)
        {
            SpeedParseResult result = SpeedParser.Parse(text);
            Assert.True(result.Success, "'" + text + "' should parse, but: " + result.Error);
            return result.SecondsPerSecond;
        }

        private static void Rejected(string text)
        {
            SpeedParseResult result = SpeedParser.Parse(text);
            Assert.False(result.Success, "'" + text + "' should be rejected");
            Assert.True(result.Error.Length > 0, "a reason is given for '" + text + "'");
            Assert.Equal(0.0, result.SecondsPerSecond);
        }

        [Fact]
        public void Units_AreUnderstood()
        {
            Assert.Equal(90.0, Speed("90 s"));
            Assert.Equal(90.0, Speed("90 seconds"));
            Assert.Equal(300.0, Speed("5 min"));
            Assert.Equal(300.0, Speed("5 minutes"));
            Assert.Equal(36.0 * 3600.0, Speed("36h"));
            Assert.Equal(2.0 * 86400.0, Speed("2 days"));
            Assert.Equal(2.0 * 86400.0, Speed("2d"));
            Assert.Equal(14.0 * 86400.0, Speed("2 weeks"));
            Approx.Relative(1.5 * SimulationClock.Month, Speed("1.5 months"), 1e-12, "1.5 months");
            Approx.Relative(SimulationClock.Month, Speed("1mo"), 1e-12, "1mo");
            Approx.Relative(0.5 * SimulationClock.Year, Speed("0.5y"), 1e-12, "half a year");
            Approx.Relative(SimulationClock.Year, Speed("1 year"), 1e-12, "1 year");
        }

        [Fact]
        public void ANumberAlone_MeansDays()
        {
            Assert.Equal(3.0 * 86400.0, Speed("3"));
            Assert.Equal(0.5 * 86400.0, Speed("0.5"));
        }

        [Fact]
        public void CaseSpacesAndPerSecondSuffix_AreTolerated()
        {
            Assert.Equal(2.0 * 86400.0, Speed("  2 DAYS  "));
            Assert.Equal(2.0 * 86400.0, Speed("2 days/s"));
            Assert.Equal(3600.0, Speed("1 hour per second"));
            Assert.Equal(3600.0, Speed("1h/sec"));
            Assert.Equal(300.0, Speed("5 mins"));
        }

        [Fact]
        public void UnclearOrInvalidText_IsRejectedWithAReason()
        {
            Rejected("");
            Rejected("   ");
            Rejected("abc");
            Rejected("days");
            Rejected("-3 days");
            Rejected("0");
            Rejected("5 m");        // minute or month?
            Rejected("5 parsecs");
            Rejected("1.2.3 d");
            Rejected("1e3");
        }

        [Fact]
        public void SpeedsOutsideTheAllowedRange_AreRejected()
        {
            Rejected("2 years");
            Rejected("0.01 s");
            Rejected("99999999999999999999999 y");
            Assert.True(SpeedParser.Parse("2 years").Error.Contains("Fastest"), "names the limit");
            Assert.True(SpeedParser.Parse("0.01 s").Error.Contains("Slowest"), "names the limit");
        }

        [Fact]
        public void TheLimitsThemselves_AreAccepted()
        {
            Approx.Relative(SimulationClock.MaximumSpeed, Speed("1 year"), 1e-12, "maximum");
            Approx.Relative(SimulationClock.MinimumSpeed, Speed("0.1 s"), 1e-12, "minimum");
        }

        [Fact]
        public void EveryPresetName_ParsesToItsPreset()
        {
            // The preset buttons and the typed text agree. ("1min" must not be read as one month.)
            for (int i = 0; i < SimulationClock.SpeedLadder.Length; i++)
            {
                Approx.Relative(SimulationClock.SpeedLadder[i], Speed(SimulationClock.PresetNames[i]), 1e-12, SimulationClock.PresetNames[i]);
            }
        }
    }

    public class TimeFormatTests
    {
        [Fact]
        public void ElapsedTime_IsShownAsYearsDaysAndClock()
        {
            Assert.Equal("0 d 00:00:00", TimeFormat.Elapsed(0.0));
            Assert.Equal("0 d 00:00:59", TimeFormat.Elapsed(59.9));
            Assert.Equal("1 d 01:01:01", TimeFormat.Elapsed(90061.0));
            Assert.Equal("364 d 23:59:59", TimeFormat.Elapsed(SimulationClock.Year - 1.0 - 21600.0));
            Assert.Equal("1 y 0 d 00:00:00", TimeFormat.Elapsed(SimulationClock.Year));
            double twoYears = 2.0 * SimulationClock.Year + 14.0 * 86400.0 + 3.0 * 3600.0 + 5.0 * 60.0 + 9.0;
            Assert.Equal("2 y 14 d 03:05:09", TimeFormat.Elapsed(twoYears));
        }

        [Fact]
        public void ElapsedTime_CopesWithBadValues()
        {
            Assert.Equal("0 d 00:00:00", TimeFormat.Elapsed(-5.0));
            Assert.Equal("?", TimeFormat.Elapsed(double.NaN));
            Assert.Equal("?", TimeFormat.Elapsed(double.PositiveInfinity));
        }

        [Fact]
        public void TheDate_FollowsTheEpoch()
        {
            var epoch = new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc);

            Assert.Equal("2000-01-01 12:00:00 UTC", TimeFormat.Date(epoch, 0.0));
            Assert.Equal("2000-01-02 12:00:00 UTC", TimeFormat.Date(epoch, 86400.0));
            Assert.Equal("2001-01-01 12:00:00 UTC", TimeFormat.Date(epoch, 366.0 * 86400.0)); // 2000 was a leap year
        }

        [Fact]
        public void ADateBeyondTheCalendar_IsSaidSoInsteadOfFailing()
        {
            var epoch = new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc);

            Assert.Equal("beyond year 9999", TimeFormat.Date(epoch, 1.0e12));
            Assert.Equal("?", TimeFormat.Date(epoch, double.NaN));
        }
    }

    public class LineEditorTests
    {
        [Fact]
        public void TypingAndBackspace_BuildTheText()
        {
            var editor = new LineEditor();

            foreach (char c in "2 days") Assert.True(editor.Append(c));
            Assert.Equal("2 days", editor.Text);
            Assert.True(editor.Backspace());
            Assert.Equal("2 day", editor.Text);
            editor.Clear();
            Assert.Equal("", editor.Text);
            Assert.False(editor.Backspace());
        }

        [Fact]
        public void OnlyPrintableAscii_IsAccepted()
        {
            var editor = new LineEditor();

            Assert.False(editor.Append('\n'));
            Assert.False(editor.Append('\t'));
            Assert.False(editor.Append('é'));
            Assert.True(editor.Append('~'));
            Assert.True(editor.Append(' '));
            Assert.Equal(2, editor.Length);
        }

        [Fact]
        public void TheLength_IsLimited()
        {
            var editor = new LineEditor(3);

            Assert.True(editor.Append('a'));
            Assert.True(editor.Append('b'));
            Assert.True(editor.Append('c'));
            Assert.False(editor.Append('d'));
            Assert.Equal("abc", editor.Text);
            Assert.Throws<ArgumentOutOfRangeException>(() => { new LineEditor(0); });
        }
    }
}
