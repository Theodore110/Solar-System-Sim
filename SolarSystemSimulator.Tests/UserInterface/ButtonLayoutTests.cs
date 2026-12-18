using System;
using System.Collections.Generic;
using SolarSystemSimulator.UserInterface;
using SolarSystemSimulator.Visualization;
using Xunit;

namespace SolarSystemSimulator.Tests.UserInterface
{
    public class ButtonLayoutTests
    {
        private static readonly int[][] Windows =
        {
            new[] { 1280, 720, 2 },
            new[] { 1920, 1080, 3 },
            new[] { 800, 600, 1 },
            new[] { 1024, 768, 2 },
            new[] { 2560, 1440, 4 }
        };

        [Fact]
        public void EveryControl_HasExactlyOneButton()
        {
            var layout = new ButtonLayout(1280, 720, 2);
            var seen = new HashSet<ControlId>();

            foreach (ControlButton button in layout.Buttons)
            {
                Assert.True(seen.Add(button.Id), "button " + button.Id + " appears once");
            }

            foreach (ControlId id in Enum.GetValues(typeof(ControlId)))
            {
                if (id == ControlId.None) continue;
                Assert.True(seen.Contains(id), "button " + id + " exists");
            }
        }

        [Fact]
        public void TheButtons_FitInsideThePanel_AndThePanelInsideTheWindow_AtTheCommonSizes()
        {
            foreach (int[] w in Windows)
            {
                var layout = new ButtonLayout(w[0], w[1], w[2]);
                string size = w[0] + "x" + w[1] + " scale " + w[2];

                Assert.True(layout.Panel.X >= 0 && layout.Panel.Y >= 0, "panel starts inside the window at " + size);
                Assert.True(layout.Panel.Right <= w[0] && layout.Panel.Bottom <= w[1], "panel ends inside the window at " + size);

                foreach (ControlButton b in layout.Buttons)
                {
                    Assert.True(b.Bounds.X >= layout.Panel.X && b.Bounds.Y >= layout.Panel.Y, b.Id + " inside the panel (start) at " + size);
                    Assert.True(b.Bounds.Right <= layout.Panel.Right && b.Bounds.Bottom <= layout.Panel.Bottom, b.Id + " inside the panel (end) at " + size);
                }

                Assert.True(layout.EntryField.Right <= layout.Panel.Right && layout.EntryField.Bottom <= layout.Panel.Bottom, "entry field inside the panel at " + size);
            }
        }

        [Fact]
        public void NoTwoButtons_Overlap_AndNoneOverlapsTheEntryField()
        {
            foreach (int[] w in Windows)
            {
                var layout = new ButtonLayout(w[0], w[1], w[2]);
                IReadOnlyList<ControlButton> buttons = layout.Buttons;
                for (int i = 0; i < buttons.Count; i++)
                {
                    Assert.False(buttons[i].Bounds.Overlaps(layout.EntryField), buttons[i].Id + " overlaps the entry field");
                    for (int j = i + 1; j < buttons.Count; j++)
                    {
                        Assert.False(buttons[i].Bounds.Overlaps(buttons[j].Bounds), buttons[i].Id + " overlaps " + buttons[j].Id + " at " + w[0] + "x" + w[1]);
                    }
                }
            }
        }

        [Fact]
        public void EveryLabel_FitsItsButton_WithRoomForTheToggleIndicator()
        {
            foreach (int[] w in Windows)
            {
                var layout = new ButtonLayout(w[0], w[1], w[2]);
                int scale = w[2];
                foreach (ControlButton b in layout.Buttons)
                {
                    int textWidth = BitmapFont.MeasureWidth(b.Label, scale);
                    int needed = textWidth + 2 * 2 * scale + (b.IsToggle ? 4 * scale : 0);
                    Assert.True(needed <= b.Bounds.Width, b.Id + " '" + b.Label + "' needs " + needed + " px but the button is " + b.Bounds.Width + " px wide at scale " + scale);
                    Assert.True(BitmapFont.LineHeight(scale) <= b.Bounds.Height, b.Id + " tall enough");
                }
            }
        }

        [Fact]
        public void HitTest_FindsTheButtonUnderThePoint()
        {
            var layout = new ButtonLayout(1280, 720, 2);

            foreach (ControlButton b in layout.Buttons)
            {
                int cx = b.Bounds.X + b.Bounds.Width / 2;
                int cy = b.Bounds.Y + b.Bounds.Height / 2;
                Assert.Equal(b.Id, layout.HitTest(cx, cy));
                Assert.Equal(b.Id, layout.HitTest(b.Bounds.X, b.Bounds.Y));
                Assert.Equal(b.Id, layout.HitTest(b.Bounds.Right - 1, b.Bounds.Bottom - 1));
            }
        }

        [Fact]
        public void HitTest_IgnoresTheGapsAndTheOutsideOfThePanel()
        {
            var layout = new ButtonLayout(1280, 720, 2);
            ControlButton start = layout.Get(ControlId.Start);
            ControlButton pause = layout.Get(ControlId.Pause);

            int gapX = start.Bounds.Right + (pause.Bounds.X - start.Bounds.Right) / 2;
            Assert.Equal(ControlId.None, layout.HitTest(gapX, start.Bounds.Y + 2));
            Assert.True(layout.IsOverPanel(gapX, start.Bounds.Y + 2), "the gap is still on the panel");

            Assert.Equal(ControlId.None, layout.HitTest(640, 100));
            Assert.False(layout.IsOverPanel(640, 100));
            Assert.Equal(ControlId.None, layout.HitTest(-5, -5));
            Assert.Equal(ControlId.None, layout.HitTest(layout.Panel.Right, layout.Panel.Bottom));
        }

        [Fact]
        public void ThePanel_SitsInTheBottomLeftCorner_AndGrowsWithTheTextScale()
        {
            var small = new ButtonLayout(1280, 720, 2);
            var large = new ButtonLayout(1920, 1080, 3);

            Assert.True(small.Panel.X < 40 && 720 - small.Panel.Bottom < 40, "bottom-left at 1280x720");
            Assert.True(large.Panel.Width > small.Panel.Width && large.Panel.Height > small.Panel.Height, "larger text, larger panel");
            Assert.True(small.Panel.Width < 640 && small.Panel.Height < 360, "the panel leaves most of a 1280x720 window for the scene");
        }

        [Fact]
        public void ATinyWindow_DoesNotCrash_AndKeepsThePanelAtTheOrigin()
        {
            var layout = new ButtonLayout(100, 80, 2);

            Assert.True(layout.Panel.X >= 0 && layout.Panel.Y >= 0);
            Assert.Equal(ControlId.None, layout.HitTest(90000, 90000));
        }

        [Fact]
        public void InvalidArguments_AreRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => { new ButtonLayout(0, 720, 2); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new ButtonLayout(1280, 0, 2); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new ButtonLayout(1280, 720, 0); });
            Assert.Throws<ArgumentException>(() => { new ButtonLayout(1280, 720, 2).Get(ControlId.None); });
        }
    }
}
