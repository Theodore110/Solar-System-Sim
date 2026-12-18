using System;
using System.Collections.Generic;
using SolarSystemSimulator.Navigation;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Visualization;
using Xunit;

namespace SolarSystemSimulator.Tests.Navigation
{
    public class CameraRigTests
    {
        private const double Frame = 1.0 / 60.0;

        private static CameraRig Settled(Vector3d focus, double distance, double min = 0.1, double max = 1200.0)
        {
            var rig = new CameraRig();
            rig.FocusOn(1, distance, min, max);
            for (int i = 0; i < 300; i++) rig.Update(Frame, focus);
            Assert.False(rig.IsTransitioning);
            return rig;
        }

        [Fact]
        public void TheCamera_GlidesToAMovingBody_AndEndsExactlyOnIt()
        {
            var rig = new CameraRig();
            Func<double, Vector3d> focusAt = t => new Vector3d(10.0 + 3.0 * t, 0.5 * t, 5.0);
            rig.Update(Frame, focusAt(0.0));
            Vector3d start = rig.Target;

            rig.FocusOn(3, 2.0, 0.1, 1200.0);
            double time = 0.0;
            double previousDistance = rig.Distance;
            for (int frame = 0; frame < 300; frame++)
            {
                time += Frame;
                rig.Update(Frame, focusAt(time));
                Assert.True(rig.Distance <= previousDistance + 1e-12, "the distance never grows while zooming in (frame " + frame + ")");
                previousDistance = rig.Distance;
            }

            Assert.False(rig.IsTransitioning);
            Assert.Equal(3, rig.FocusIndex);
            Approx.Absolute(0.0, (rig.Target - focusAt(time)).Length, 1e-9, "no lag behind the moving body after the transition");
            Approx.Relative(2.0, rig.Distance, 1e-9, "final distance");
            Assert.True((rig.Target - start).Length > 10.0, "the camera really travelled");
        }

        [Fact]
        public void ATransition_StartsGently_AndTakesBetweenOneAndTwoPointTwoSeconds()
        {
            var rig = new CameraRig();
            rig.Update(Frame, Vector3d.Zero);
            rig.FocusOn(5, 2.0, 0.1, 1200.0);
            Vector3d focus = new Vector3d(30.0, 0.0, 0.0);

            rig.Update(Frame, focus);
            Assert.True(rig.Target.Length < 0.01, "the first frame hardly moves (smooth start), moved " + rig.Target.Length);
            Approx.Relative(90.0, rig.Distance, 0.01, "distance after one frame");

            double time = Frame;
            while (time < 0.7) { rig.Update(Frame, focus); time += Frame; }
            Assert.True(rig.IsTransitioning, "still gliding after 0.7 s");

            while (time < 2.3) { rig.Update(Frame, focus); time += Frame; }
            Assert.False(rig.IsTransitioning, "finished after 2.3 s even for the longest trip");
        }

        [Fact]
        public void ARefocusOnTheSameDistance_StillGlidesForAtLeastAboutEightTenthsOfASecond()
        {
            CameraRig rig = Settled(new Vector3d(1.0, 0.0, 0.0), 5.0);
            rig.FocusOn(2, 5.0, 0.1, 1200.0);

            double time = 0.0;
            while (time < 0.7) { rig.Update(Frame, new Vector3d(8.0, 0.0, 0.0)); time += Frame; }
            Assert.True(rig.IsTransitioning);

            while (time < 0.95) { rig.Update(Frame, new Vector3d(8.0, 0.0, 0.0)); time += Frame; }
            Assert.False(rig.IsTransitioning);
        }

        [Fact]
        public void Zooming_ChangesTheGoal_StaysWithinTheLimits_AndDoesNotDependOnTheFrameRate()
        {
            Vector3d focus = new Vector3d(2.0, 0.0, 0.0);
            CameraRig a = Settled(focus, 10.0, 0.5, 100.0);
            CameraRig b = Settled(focus, 10.0, 0.5, 100.0);

            a.Zoom(5.0);
            b.Zoom(5.0);
            Approx.Relative(10.0 * Math.Pow(0.88, 5.0), a.GoalDistance, 1e-12, "goal after five notches");

            for (int i = 0; i < 60; i++) a.Update(1.0 / 60.0, focus);
            for (int i = 0; i < 10; i++) b.Update(0.1, focus);
            Approx.Relative(a.Distance, b.Distance, 1e-9, "same distance after one second at 60 and at 10 frames per second");
            Assert.True(a.Distance < 6.0 && a.Distance > a.GoalDistance, "approaching but not yet at the goal");

            a.Zoom(1000.0);
            Assert.Equal(0.5, a.GoalDistance);
            a.Zoom(-1000.0);
            Assert.Equal(100.0, a.GoalDistance);
            a.Zoom(double.NaN);
            Assert.Equal(100.0, a.GoalDistance);

            for (int i = 0; i < 600; i++) a.Update(Frame, focus);
            Approx.Relative(100.0, a.Distance, 1e-6, "arrives at the goal");
        }

        [Fact]
        public void ZoomingDuringATransition_ChangesWhereItEnds()
        {
            var rig = new CameraRig();
            rig.Update(Frame, Vector3d.Zero);
            rig.FocusOn(1, 4.0, 0.1, 1200.0);
            for (int i = 0; i < 12; i++) rig.Update(Frame, new Vector3d(10.0, 0.0, 0.0));

            rig.Zoom(3.0);
            for (int i = 0; i < 300; i++) rig.Update(Frame, new Vector3d(10.0, 0.0, 0.0));

            Approx.Relative(4.0 * Math.Pow(0.88, 3.0), rig.Distance, 1e-9, "final distance");
        }

        [Fact]
        public void Rotation_WrapsTheYaw_AndKeepsThePitchJustShortOfStraightUpOrDown()
        {
            var rig = new CameraRig();

            rig.Rotate(4.0 * Math.PI + 0.25, 0.0);
            Approx.Absolute(CameraRig.DefaultYaw + 0.25, rig.Yaw, 1e-9, "yaw after two extra turns");
            Assert.True(rig.Yaw > -Math.PI && rig.Yaw <= Math.PI);

            rig.Rotate(0.0, 10.0);
            Assert.Equal(CameraRig.MaxPitchRadians, rig.Pitch);
            rig.Rotate(0.0, -20.0);
            Assert.Equal(-CameraRig.MaxPitchRadians, rig.Pitch);

            double yaw = rig.Yaw;
            rig.Rotate(double.NaN, 0.1);
            Assert.Equal(yaw, rig.Yaw);
        }

        [Fact]
        public void TheCameraOffset_FollowsYawAndPitch()
        {
            var rig = new CameraRig();
            rig.Rotate(-CameraRig.DefaultYaw, -CameraRig.DefaultPitch); // yaw 0, pitch 0

            Approx.Absolute(0.0, (rig.OffsetFromTarget - new Vector3d(0.0, 0.0, 90.0)).Length, 1e-9, "straight in front");

            rig.Rotate(Math.PI / 2.0, 0.0);
            Approx.Absolute(0.0, (rig.OffsetFromTarget - new Vector3d(90.0, 0.0, 0.0)).Length, 1e-9, "a quarter turn to +X");
        }

        [Fact]
        public void Panning_MovesTheSceneByExactlyTheMousePixels()
        {
            Vector3d focus = new Vector3d(3.0, 1.0, -2.0);
            CameraRig rig = Settled(focus, 10.0);
            double fov = 0.8, width = 1280.0, height = 800.0;

            rig.PanByPixels(100.0, 40.0, height, fov);
            rig.Update(Frame, focus);

            // Where is the point that used to be at the centre of the screen now?
            var projector = new ScreenProjector(rig.OffsetFromTarget, fov, width / height, width, height);
            Assert.True(projector.TryProject(focus - rig.Target, out double x, out double y, out _));
            Approx.Absolute(width / 2.0 + 100.0, x, 1e-6, "moved right with the mouse");
            Approx.Absolute(height / 2.0 + 40.0, y, 1e-6, "moved down with the mouse");

            // The pan is sideways only: the distance to the focused body is unchanged in depth terms.
            rig.GetScreenAxes(out Vector3d right, out Vector3d up);
            Approx.Absolute(0.0, Vector3d.Dot(rig.Pan, (-rig.OffsetFromTarget).Normalized()), 1e-9, "no movement along the view direction");
        }

        [Fact]
        public void ThePan_TravelsWithTheFocusedBody_AndIsClearedByFocusingOrRecentring()
        {
            Vector3d focus = new Vector3d(3.0, 1.0, -2.0);
            CameraRig rig = Settled(focus, 10.0);
            rig.PanByPixels(60.0, -30.0, 800.0, 0.8);
            rig.Update(Frame, focus);
            Vector3d offset = rig.Target - focus;
            Assert.True(offset.Length > 0.1);

            Vector3d moved = focus + new Vector3d(5.0, 0.0, 0.0);
            rig.Update(Frame, moved);
            Approx.Absolute(0.0, (rig.Target - moved - offset).Length, 1e-12, "same sideways offset from the moved body");

            rig.Recentre();
            for (int i = 0; i < 100; i++) rig.Update(Frame, moved);
            Assert.Equal(Vector3d.Zero, rig.Pan);
            Approx.Absolute(0.0, (rig.Target - moved).Length, 1e-9, "centred on the body again");
            Approx.Relative(10.0, rig.Distance, 1e-9, "distance unchanged by recentring");

            rig.PanByPixels(10.0, 10.0, 800.0, 0.8);
            rig.FocusOn(4, 3.0, 0.1, 1200.0);
            Assert.Equal(Vector3d.Zero, rig.Pan);
        }

        [Fact]
        public void APanScaledByDistance_ReachesTheSamePixelShiftWhenZoomedFarOut()
        {
            Vector3d focus = Vector3d.Zero;
            CameraRig near = Settled(focus, 2.0);
            CameraRig far = Settled(focus, 500.0);

            near.PanByPixels(50.0, 0.0, 720.0, 0.785);
            far.PanByPixels(50.0, 0.0, 720.0, 0.785);

            Approx.Relative(250.0, far.Pan.Length / near.Pan.Length, 1e-9, "world movement is proportional to distance");
        }

        [Fact]
        public void ResettingTheOrientation_GlidesTheShortWayRound()
        {
            var rig = new CameraRig();
            rig.Rotate(-3.0 - CameraRig.DefaultYaw, -1.0 - CameraRig.DefaultPitch); // yaw -3, pitch -1
            Approx.Absolute(-3.0, rig.Yaw, 1e-9, "starting yaw");

            rig.FocusOn(0, 90.0, 0.1, 1200.0, resetOrientation: true);
            double previousYaw = rig.Yaw;
            bool crossedTheSeam = false;
            for (int i = 0; i < 300; i++)
            {
                rig.Update(Frame, Vector3d.Zero);
                if (rig.Yaw > 0.0 && previousYaw < -1.0) crossedTheSeam = true;
                previousYaw = rig.Yaw;
            }

            Approx.Absolute(CameraRig.DefaultYaw, rig.Yaw, 1e-9, "final yaw");
            Approx.Absolute(CameraRig.DefaultPitch, rig.Pitch, 1e-9, "final pitch");
            Assert.True(crossedTheSeam, "from -3 rad to 0.6 rad the short way goes through +/-pi, not through 0");
        }

        [Fact]
        public void ABadInputIsIgnoredOrRejected_AndTheCurrentLimitsApply()
        {
            var rig = new CameraRig();

            Assert.Throws<ArgumentOutOfRangeException>(() => { rig.FocusOn(-1, 5.0, 0.1, 100.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { rig.FocusOn(1, 5.0, 0.0, 100.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { rig.FocusOn(1, 5.0, 10.0, 10.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { rig.FocusOn(1, double.PositiveInfinity, 0.1, 100.0); });

            Vector3d before = rig.Target;
            rig.Update(Frame, new Vector3d(double.NaN, 0.0, 0.0));
            Assert.Equal(before, rig.Target);

            rig.FocusOn(1, 1.0, 5.0, 100.0); // goal below the minimum is raised to it
            Assert.Equal(5.0, rig.GoalDistance);

            rig.PanByPixels(double.NaN, 1.0, 800.0, 0.8);
            rig.PanByPixels(1.0, 1.0, 0.0, 0.8);
            Assert.Equal(Vector3d.Zero, rig.Pan);

            rig.Update(10.0, Vector3d.Zero); // a long stall counts as at most 0.1 s
            Assert.True(rig.IsTransitioning, "a frame hitch does not teleport the camera");
        }
    }
}
