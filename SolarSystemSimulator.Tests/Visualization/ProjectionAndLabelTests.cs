using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Visualization;
using Xunit;

namespace SolarSystemSimulator.Tests.Visualization
{
    public class ProjectionAndLabelTests
    {
        private static ScreenProjector FrontCamera()
        {
            // Camera 10 units in front of the target along +Z, 90 degree field of view, 1000 x 500 screen (aspect 2).
            return new ScreenProjector(new Vector3d(0.0, 0.0, 10.0), Math.PI / 2.0, 2.0, 1000.0, 500.0);
        }

        [Fact]
        public void TheTarget_ProjectsToTheCentreOfTheScreen()
        {
            foreach (Vector3d offset in new[] { new Vector3d(0.0, 0.0, 10.0), new Vector3d(5.0, 3.0, 4.0), new Vector3d(-2.0, 8.0, -7.0), new Vector3d(0.0, 9.0, 0.0001) })
            {
                var projector = new ScreenProjector(offset, 0.8, 1.6, 1280.0, 800.0);

                Assert.True(projector.TryProject(Vector3d.Zero, out double x, out double y, out double depth));
                Approx.Absolute(640.0, x, 1e-6, "x");
                Approx.Absolute(400.0, y, 1e-6, "y");
                Approx.Relative(offset.Length, depth, 1e-12, "depth");
            }
        }

        [Fact]
        public void PointsToTheRightAndAbove_AppearToTheRightAndAbove_WithTheExpectedPixelDistances()
        {
            ScreenProjector projector = FrontCamera();

            projector.TryProject(new Vector3d(1.0, 0.0, 0.0), out double xr, out double yr, out _);
            projector.TryProject(new Vector3d(0.0, 1.0, 0.0), out double xu, out double yu, out _);

            Approx.Absolute(525.0, xr, 1e-9, "one unit right: u = 1 / (10 * tan45 * 2) = 0.05");
            Approx.Absolute(250.0, yr, 1e-9, "no vertical shift");
            Approx.Absolute(500.0, xu, 1e-9, "no horizontal shift");
            Approx.Absolute(225.0, yu, 1e-9, "one unit up: v = 0.1, pixel y = 0.45 x 500");
            Approx.Absolute(25.0, projector.PixelsPerUnit(10.0), 1e-9, "pixels per unit at the target distance");
        }

        [Fact]
        public void ClosePointsAreBiggerThanFarOnes_AndPointsBehindTheCameraAreRejected()
        {
            ScreenProjector projector = FrontCamera();

            projector.TryProject(new Vector3d(1.0, 0.0, 5.0), out double xNear, out _, out double nearDepth);
            projector.TryProject(new Vector3d(1.0, 0.0, -5.0), out double xFar, out _, out double farDepth);

            Approx.Absolute(5.0, nearDepth, 1e-12, "near depth");
            Approx.Absolute(15.0, farDepth, 1e-12, "far depth");
            Assert.True(xNear - 500.0 > xFar - 500.0, "the nearer point is shifted farther from the centre");
            Assert.False(projector.TryProject(new Vector3d(0.0, 0.0, 12.0), out _, out _, out _), "behind the camera");
            Assert.False(projector.TryProject(new Vector3d(0.0, 0.0, 10.0), out _, out _, out _), "at the camera");
            Assert.Equal(0.0, projector.PixelsPerUnit(-1.0));
        }

        [Fact]
        public void LookingDownFromAbove_UpOnTheScreenIsTowardsNegativeZ_AndStraightDownIsHandled()
        {
            // Camera above the target looking down, as in the default view with high pitch: screen-up is "away", -Z.
            var projector = new ScreenProjector(new Vector3d(0.0, 10.0, 0.0001), 0.8, 1.0, 1000.0, 1000.0);

            projector.TryProject(new Vector3d(0.0, 0.0, -1.0), out _, out double yAway, out _);
            projector.TryProject(new Vector3d(1.0, 0.0, 0.0), out double xRight, out _, out _);

            Assert.True(yAway < 500.0, "-Z appears above the centre");
            Assert.True(xRight > 500.0, "+X appears to the right of the centre");

            var exactlyAbove = new ScreenProjector(new Vector3d(0.0, 10.0, 0.0), 0.8, 1.0, 1000.0, 1000.0);
            Assert.True(exactlyAbove.TryProject(Vector3d.Zero, out double cx, out double cy, out _));
            Approx.Absolute(500.0, cx, 1e-6, "centre x");
            Approx.Absolute(500.0, cy, 1e-6, "centre y");
        }

        [Fact]
        public void IsOnScreen_AndConstructorValidation()
        {
            ScreenProjector projector = FrontCamera();

            Assert.True(projector.IsOnScreen(500.0, 250.0));
            Assert.False(projector.IsOnScreen(-5.0, 250.0));
            Assert.True(projector.IsOnScreen(-5.0, 250.0, 10.0));
            Assert.Throws<ArgumentException>(() => { new ScreenProjector(Vector3d.Zero, 1.0, 1.0, 100.0, 100.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new ScreenProjector(Vector3d.UnitZ, 0.0, 1.0, 100.0, 100.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new ScreenProjector(Vector3d.UnitZ, 1.0, 0.0, 100.0, 100.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new ScreenProjector(Vector3d.UnitZ, 1.0, 1.0, 0.0, 100.0); });
        }

        [Fact]
        public void Labels_HighestPriorityWins_WhenTheyOverlap()
        {
            var layout = new LabelLayout();
            int low = layout.Add(100.0, 100.0, 80.0, 16.0, 1.0);
            int high = layout.Add(120.0, 104.0, 80.0, 16.0, 5.0);   // overlaps "low"
            int apart = layout.Add(300.0, 300.0, 80.0, 16.0, 0.5);  // overlaps nothing

            layout.Resolve(1280.0, 720.0);

            Assert.True(layout.IsVisible(high));
            Assert.False(layout.IsVisible(low));
            Assert.True(layout.IsVisible(apart));
            Assert.Equal(3, layout.Count);
        }

        [Fact]
        public void Labels_ThatAreOffScreen_AreHidden_AndTouchingEdgesDoNotOverlap()
        {
            var layout = new LabelLayout();
            int off = layout.Add(-200.0, 50.0, 80.0, 16.0, 9.0);
            int partly = layout.Add(-40.0, 50.0, 80.0, 16.0, 8.0);
            int a = layout.Add(500.0, 500.0, 50.0, 16.0, 3.0);
            int b = layout.Add(550.0, 500.0, 50.0, 16.0, 2.0); // starts exactly where a ends

            layout.Resolve(1280.0, 720.0);

            Assert.False(layout.IsVisible(off));
            Assert.True(layout.IsVisible(partly));
            Assert.True(layout.IsVisible(a));
            Assert.True(layout.IsVisible(b));
        }

        [Fact]
        public void Labels_TiesGoToTheEarlierOne_AndTheLayoutCanBeReused()
        {
            var layout = new LabelLayout();
            int first = layout.Add(10.0, 10.0, 60.0, 16.0, 1.0);
            int second = layout.Add(20.0, 12.0, 60.0, 16.0, 1.0);
            layout.Resolve(1280.0, 720.0);
            Assert.True(layout.IsVisible(first));
            Assert.False(layout.IsVisible(second));

            layout.Clear();
            Assert.Equal(0, layout.Count);
            int again = layout.Add(10.0, 10.0, 60.0, 16.0, 1.0);
            layout.Resolve(1280.0, 720.0);
            Assert.True(layout.IsVisible(again));
            Assert.Throws<ArgumentOutOfRangeException>(() => { layout.Add(0.0, 0.0, 0.0, 10.0, 1.0); });
        }

        [Fact]
        public void BitmapFont_HasEveryPrintableCharacter_AllDifferent_AndFittingFiveColumns()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int code = BitmapFont.FirstCharacter; code <= BitmapFont.LastCharacter; code++)
            {
                byte[] glyph = BitmapFont.GetGlyph((char)code);
                Assert.Equal(BitmapFont.GlyphHeight, glyph.Length);
                int set = 0;
                foreach (byte row in glyph)
                {
                    Assert.True(row < 32, "'" + (char)code + "' uses more than 5 columns");
                    for (int bit = 0; bit < 5; bit++) if ((row & (1 << bit)) != 0) set++;
                }

                if (code != ' ') Assert.True(set > 0, "'" + (char)code + "' is blank");
                Assert.True(seen.Add(string.Join(",", glyph)), "'" + (char)code + "' looks the same as another character");
            }

            Assert.Equal(95, seen.Count);
        }

        [Fact]
        public void BitmapFont_AtlasMatchesTheGlyphs_AndUnknownCharactersBecomeQuestionMarks()
        {
            byte[] atlas = BitmapFont.CreateAtlas();
            Assert.Equal(BitmapFont.AtlasWidth * BitmapFont.AtlasHeight * 4, atlas.Length);

            // 'A' = 0E 11 11 1F 11 11 11: the top row has pixels in columns 1, 2, 3 only.
            BitmapFont.GetCellOrigin('A', out int x, out int y);
            int[] expectedTopRow = { 0, 1, 1, 1, 0 };
            for (int column = 0; column < 5; column++)
            {
                int i = (y * BitmapFont.AtlasWidth + x + column) * 4;
                Assert.Equal(expectedTopRow[column] == 1 ? (byte)255 : (byte)0, atlas[i + 3]);
            }

            // The spacing column and row of every cell stay transparent.
            for (int code = BitmapFont.FirstCharacter; code <= BitmapFont.LastCharacter; code++)
            {
                BitmapFont.GetCellOrigin((char)code, out int cx, out int cy);
                for (int k = 0; k < BitmapFont.CellHeight; k++) Assert.Equal((byte)0, atlas[((cy + k) * BitmapFont.AtlasWidth + cx + 5) * 4 + 3]);
                for (int k = 0; k < BitmapFont.CellWidth; k++) Assert.Equal((byte)0, atlas[((cy + 7) * BitmapFont.AtlasWidth + cx + k) * 4 + 3]);
            }

            Assert.False(BitmapFont.HasGlyph('é'));
            Assert.Equal(BitmapFont.GetGlyph('?'), BitmapFont.GetGlyph('é'));
            BitmapFont.GetCellOrigin('é', out int ux, out int uy);
            BitmapFont.GetCellOrigin('?', out int qx, out int qy);
            Assert.Equal(qx, ux);
            Assert.Equal(qy, uy);
        }

        [Fact]
        public void BitmapFont_Measuring_UsesSixPixelsPerCharacterWithoutTheTrailingSpace()
        {
            Assert.Equal(0, BitmapFont.MeasureWidth("", 2));
            Assert.Equal(5, BitmapFont.MeasureWidth("A", 1));
            Assert.Equal(11, BitmapFont.MeasureWidth("AB", 1));
            Assert.Equal(22, BitmapFont.MeasureWidth("AB", 2));
            Assert.Equal(16, BitmapFont.LineHeight(2));
            Assert.Throws<ArgumentNullException>(() => { BitmapFont.MeasureWidth(null, 1); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { BitmapFont.MeasureWidth("A", 0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { BitmapFont.LineHeight(0); });
        }

        [Fact]
        public void TheScale_GivesOffsetsAndAnchorsThatReproduceTheDrawnPositions()
        {
            var scale = new VisualizationScale();
            SolarSystem system = SolarSystemFactory.Create();

            foreach (CelestialBody body in system.World.Bodies)
            {
                Vector3d offset = body.Parent == null ? body.Position : body.Position - body.Parent.Position;
                Vector3d rebuilt = scale.RenderAnchor(body) + scale.RenderOffset(body, offset);

                Approx.Absolute(0.0, (rebuilt - scale.RenderPosition(body)).Length, 1e-9, body.Name + " drawn position");
            }

            Assert.Equal(Vector3d.Zero, scale.RenderAnchor(system.Sun));
        }

        [Fact]
        public void TheVelocityArrow_PointsTheWayTheBodyIsActuallyDrawnMoving()
        {
            // Advance a short time and compare the arrow with the real change of the body's drawn position relative to
            // its parent's drawn position. Works for planets (linear scale) and for moons (compressed distance).
            var scale = new VisualizationScale();
            SolarSystem system = SolarSystemFactory.Create();
            CelestialBody[] bodies = { system.GetPlanet("Earth"), system.GetPlanet("Mercury"), system.GetMoon("Moon"), system.GetMoon("Io"), system.GetMoon("Iapetus"), system.GetMoon("Triton") };

            var before = new Vector3d[bodies.Length];
            var arrow = new Vector3d[bodies.Length];
            for (int i = 0; i < bodies.Length; i++)
            {
                before[i] = scale.RenderPosition(bodies[i]) - scale.RenderPosition(bodies[i].Parent);
                arrow[i] = scale.RenderVelocityDirection(bodies[i]);
                Approx.Absolute(1.0, arrow[i].Length, 1e-9, bodies[i].Name + " arrow length");
            }

            system.World.Advance(600.0);

            for (int i = 0; i < bodies.Length; i++)
            {
                Vector3d moved = (scale.RenderPosition(bodies[i]) - scale.RenderPosition(bodies[i].Parent)) - before[i];
                double cosine = Vector3d.Dot(moved.Normalized(), arrow[i]);
                Assert.True(cosine > 0.9999, bodies[i].Name + ": arrow and motion agree only to cos = " + cosine.ToString("F6"));
            }

            Assert.Equal(Vector3d.Zero, scale.RenderVelocityDirection(new Planet("Still", 1e24, 1e6, BodyColor.White)));
        }

        [Fact]
        public void MoonDetail_AppearsOnlyWhenTheCameraIsCloseToThePlanet()
        {
            Assert.True(VisualizationScale.MoonDetailVisible(5.0, 1.0));
            Assert.True(VisualizationScale.MoonDetailVisible(7.9, 1.0));
            Assert.False(VisualizationScale.MoonDetailVisible(8.1, 1.0));
            Assert.False(VisualizationScale.MoonDetailVisible(1.0, 0.0)); // a planet without moons
        }
    }
}
