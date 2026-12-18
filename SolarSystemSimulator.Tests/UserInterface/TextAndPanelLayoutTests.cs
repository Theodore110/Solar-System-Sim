using System;
using System.Collections.Generic;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Information;
using SolarSystemSimulator.Simulation;
using SolarSystemSimulator.UserInterface;
using Xunit;

namespace SolarSystemSimulator.Tests.UserInterface
{
    public class TextWrapTests
    {
        [Fact]
        public void Text_IsBrokenAtSpaces_WithinTheLimit()
        {
            IReadOnlyList<string> lines = TextWrap.Wrap("distance from Earth is compressed: true 62.8 planet radii", 24);

            Assert.Equal(3, lines.Count);
            Assert.Equal("distance from Earth is", lines[0]);
            Assert.Equal("compressed: true 62.8", lines[1]);
            Assert.Equal("planet radii", lines[2]);
            foreach (string line in lines) Assert.True(line.Length <= 24);
        }

        [Fact]
        public void ShortTextAndBlankText_GiveOneLine()
        {
            Assert.Equal(1, TextWrap.Wrap("short", 20).Count);
            Assert.Equal("short", TextWrap.Wrap("short", 20)[0]);
            Assert.Equal(1, TextWrap.Wrap("", 20).Count);
            Assert.Equal("", TextWrap.Wrap("   ", 20)[0]);
        }

        [Fact]
        public void AWordLongerThanALine_IsSplit_AndNothingIsLost()
        {
            IReadOnlyList<string> lines = TextWrap.Wrap("aaaaaaaaaaaa bb", 5);

            Assert.Equal("aaaaa|aaaaa|aa bb", string.Join("|", lines));
        }

        [Fact]
        public void WrappingNeverLosesWords()
        {
            string text = "The simulation became numerically unstable: 'Earth' has a non-finite position or velocity. Reduce MaxTimeStep.";
            for (int width = 8; width <= 60; width += 7)
            {
                IReadOnlyList<string> lines = TextWrap.Wrap(text, width);
                string joined = string.Join(" ", lines);
                foreach (string line in lines) Assert.True(line.Length <= width, "line too long at width " + width);
                Assert.True(text.Replace(" ", "") == joined.Replace(" ", ""), "characters lost at width " + width + ": " + joined);
                if (width >= 12) Assert.True(text == joined, "width " + width + ": " + joined); // 12 holds the longest word, so nothing is split
            }
        }

        [Fact]
        public void Clip_ShortensWithTwoDots()
        {
            Assert.Equal("abc", TextWrap.Clip("abc", 5));
            Assert.Equal("abcde", TextWrap.Clip("abcde", 5));
            Assert.Equal("abc..", TextWrap.Clip("abcdefgh", 5));
            Assert.Equal("ab", TextWrap.Clip("abcdefgh", 2));
        }

        [Fact]
        public void InvalidArguments_AreRejected()
        {
            Assert.Throws<ArgumentNullException>(() => { TextWrap.Wrap(null, 10); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { TextWrap.Wrap("x", 0); });
            Assert.Throws<ArgumentNullException>(() => { TextWrap.Clip(null, 10); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { TextWrap.Clip("x", 0); });
        }
    }

    public class InfoPanelLayoutTests
    {
        [Fact]
        public void ThePanel_SitsInTheTopRightCorner_AndIsAFixedWidth()
        {
            UiRect a = InfoPanelLayout.Bounds(1280, 720, 2, 10);
            UiRect b = InfoPanelLayout.Bounds(1280, 720, 2, 19);

            Assert.Equal(a.Width, b.Width);
            Assert.True(b.Height > a.Height);
            Assert.True(1280 - a.Right < 20 && a.Y < 20, "top-right corner");
            Assert.Equal(42 * 12 + 2 * 4, a.Width); // 42 characters of 12 pixels, plus padding
        }

        [Fact]
        public void TheLargestPanel_FitsTheCommonWindows_AndLeavesRoomForTheScene()
        {
            int[][] windows = { new[] { 1280, 720, 2 }, new[] { 1920, 1080, 3 }, new[] { 1024, 768, 2 }, new[] { 800, 600, 1 } };
            foreach (int[] w in windows)
            {
                UiRect r = InfoPanelLayout.Bounds(w[0], w[1], w[2], 19);
                Assert.True(r.X >= 0 && r.Right <= w[0] && r.Bottom <= w[1], "fits " + w[0] + "x" + w[1]);
                Assert.True(r.Width < w[0] * 0.55, "leaves almost half of the window at " + w[0] + "x" + w[1]);
            }
        }

        [Fact]
        public void EveryBodysRows_FitTheLargestPanelAssumed()
        {
            SolarSystem system = SolarSystemFactory.Create();
            int most = 0;
            foreach (CelestialBody body in system.World.Bodies)
            {
                most = Math.Max(most, BodyInfoBuilder.Build(system, body, null).Rows.Count + 2); // + the two orbit-report rows
            }

            Assert.True(most <= 19, "a body has " + most + " rows; the layout checks above assume at most 19");
        }

        [Fact]
        public void ThePanelAndButtonPanel_DoNotOverlap_AtTheCommonWindows()
        {
            int[][] windows = { new[] { 1280, 720, 2 }, new[] { 1920, 1080, 3 }, new[] { 1024, 768, 2 }, new[] { 800, 600, 1 } };
            foreach (int[] w in windows)
            {
                UiRect info = InfoPanelLayout.Bounds(w[0], w[1], w[2], 19);
                var buttons = new ButtonLayout(w[0], w[1], w[2]);
                Assert.False(info.Overlaps(buttons.Panel), "panels overlap at " + w[0] + "x" + w[1]);
            }
        }

        [Fact]
        public void LineCount_CoversTitleRowsLegendAndNotes()
        {
            Assert.Equal(1 + 12 + 1 + 3 + 1 + 3, InfoPanelLayout.LineCount(12));
            Assert.Throws<ArgumentOutOfRangeException>(() => { InfoPanelLayout.LineCount(-1); });
        }
    }

    public class HudTextTests
    {
        private static SimulationController Create(double tick = 1.0e-6)
        {
            double now = 0.0;
            return new SimulationController(SolarSystemFactory.Create(), null, null, () => now += tick);
        }

        [Fact]
        public void AtTheStart_TheHudShowsJ2000_ZeroElapsedTime_AndNotStarted()
        {
            SimulationController c = Create();

            string text = string.Join("\n", HudText.StatusLines(c));

            Assert.True(text.Contains("2000-01-01 12:00:00 UTC"));
            Assert.True(text.Contains("ELAPSED 0 d 00:00:00"));
            Assert.True(text.Contains("NOT STARTED"));
            Assert.True(text.Contains("1 day/s"));
            Assert.True(text.Contains("s per physics step"));
        }

        [Fact]
        public void TheHud_FollowsTheSimulation()
        {
            SimulationController c = Create();
            c.Start();
            for (int i = 0; i < 60; i++) c.Update(1.0 / 60.0);

            string text = string.Join("\n", HudText.StatusLines(c));

            Assert.True(text.Contains("RUNNING"));
            Assert.True(text.Contains("2000-01-02 12:00:00 UTC"), "one simulated day later: " + text);
            Assert.True(text.Contains("ELAPSED 1 d 00:00:00") || text.Contains("ELAPSED 0 d 23:59:5"), "elapsed one day: " + text);

            c.Pause();
            Assert.True(string.Join("\n", HudText.StatusLines(c)).Contains("PAUSED"));
        }

        [Fact]
        public void ACustomSpeed_IsLabelled_AndALimitedSpeedIsReported()
        {
            SimulationController slow = Create(0.05);
            slow.Clock.SecondsPerSecond = 3.0 * 86400.0;
            Assert.True(string.Join("\n", HudText.StatusLines(slow)).Contains("3 days/s (custom)"));

            slow.Clock.SetPreset(5);
            slow.Start();
            for (int i = 0; i < 240; i++) slow.Update(1.0 / 60.0);
            string text = string.Join("\n", HudText.StatusLines(slow));
            Assert.True(text.Contains("1 year/s"), text);
            Assert.True(text.Contains("CPU limited"), text);

            SimulationController fast = Create();
            fast.Clock.SetPreset(5);
            fast.Start();
            for (int i = 0; i < 240; i++) fast.Update(1.0 / 60.0);
            Assert.False(string.Join("\n", HudText.StatusLines(fast)).Contains("CPU limited"));
        }

        [Fact]
        public void NullIsRejected()
        {
            Assert.Throws<ArgumentNullException>(() => { HudText.StatusLines(null); });
        }
    }
}
