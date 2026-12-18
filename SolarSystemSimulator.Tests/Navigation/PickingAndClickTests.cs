using System;
using SolarSystemSimulator.Navigation;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Visualization;
using Xunit;

namespace SolarSystemSimulator.Tests.Navigation
{
    public class PickingAndClickTests
    {
        // Camera 10 units in front of the target, 90 degree field of view, 1000 x 500 pixels: 25 pixels per unit at the target.
        private static ScreenProjector Front()
        {
            return new ScreenProjector(new Vector3d(0.0, 0.0, 10.0), Math.PI / 2.0, 2.0, 1000.0, 500.0);
        }

        private static int Pick(Vector3d[] positions, double[] radii, bool[] pickable, double x, double y)
        {
            return BodyPicker.Pick(Front(), positions, radii, pickable, x, y);
        }

        private static bool[] All(int n)
        {
            var result = new bool[n];
            for (int i = 0; i < n; i++) result[i] = true;
            return result;
        }

        [Fact]
        public void TheNearestBodyUnderThePointerIsPicked_AndOneBehindItIsReachedWhereItSticksOut()
        {
            Vector3d[] positions = { new Vector3d(0.0, 0.0, 0.0), new Vector3d(0.0, 0.0, -5.0) };
            double[] radii = { 1.0, 2.0 }; // 25 px and 33 px on screen

            Assert.Equal(0, Pick(positions, radii, All(2), 500.0, 250.0));
            Assert.Equal(0, Pick(positions, radii, All(2), 520.0, 250.0)); // inside both: the nearer wins
            Assert.Equal(1, Pick(positions, radii, All(2), 530.0, 250.0)); // outside the front body, inside the rear one
            Assert.Equal(-1, Pick(positions, radii, All(2), 600.0, 250.0));
        }

        [Fact]
        public void ATinyBody_CanStillBeClicked_ButOnlyWithinTheMinimumRadius()
        {
            Vector3d[] positions = { new Vector3d(3.0, 0.0, 0.0) }; // at pixel (575, 250), radius 0.25 px
            double[] radii = { 0.01 };

            Assert.Equal(0, Pick(positions, radii, All(1), 585.0, 250.0));
            Assert.Equal(-1, Pick(positions, radii, All(1), 595.0, 250.0));
            Assert.Equal(0, BodyPicker.Pick(Front(), positions, radii, All(1), 595.0, 250.0, 25.0));
        }

        [Fact]
        public void AnActualHit_BeatsABodyThatWasOnlyReachedThroughThePadding()
        {
            Vector3d[] positions = { new Vector3d(0.0, 0.0, 0.0), new Vector3d(1.2, 0.0, 0.0) };
            double[] radii = { 1.0, 0.01 }; // the second is a speck at pixel x = 530

            // At x = 520 the pointer is inside the big body and 10 px from the speck: the real hit wins.
            Assert.Equal(0, Pick(positions, radii, All(2), 520.0, 250.0));
            // At x = 538 the big body (reach 25) is missed and the speck is 8 px away.
            Assert.Equal(1, Pick(positions, radii, All(2), 538.0, 250.0));
        }

        [Fact]
        public void BodiesThatAreNotPickableOrBehindTheCamera_AreIgnored()
        {
            Vector3d[] positions = { new Vector3d(0.0, 0.0, 0.0), new Vector3d(0.0, 0.0, 12.0) };
            double[] radii = { 1.0, 5.0 };

            Assert.Equal(0, Pick(positions, radii, new[] { true, true }, 500.0, 250.0)); // the body behind the camera cannot be hit
            Assert.Equal(-1, Pick(positions, radii, new[] { false, true }, 500.0, 250.0));
        }

        [Fact]
        public void PickingChecksItsArguments()
        {
            Vector3d[] positions = { Vector3d.Zero };
            Assert.Throws<ArgumentNullException>(() => { BodyPicker.Pick(null, positions, new[] { 1.0 }, new[] { true }, 0.0, 0.0); });
            Assert.Throws<ArgumentNullException>(() => { BodyPicker.Pick(Front(), null, new[] { 1.0 }, new[] { true }, 0.0, 0.0); });
            Assert.Throws<ArgumentException>(() => { BodyPicker.Pick(Front(), positions, new[] { 1.0, 2.0 }, new[] { true }, 0.0, 0.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { BodyPicker.Pick(Front(), positions, new[] { 1.0 }, new[] { true }, 0.0, 0.0, -1.0); });
        }

        // ---- ClickDetector: frames are (isDown, x, y, time) ----

        [Fact]
        public void APressAndReleaseInPlace_IsAClick_ReportedOnce()
        {
            var detector = new ClickDetector();

            detector.Update(false, 100.0, 100.0, 0.0);
            detector.Update(true, 100.0, 100.0, 0.1);
            Assert.False(detector.Clicked);
            detector.Update(true, 102.0, 101.0, 0.2); // within the 4 px limit
            Assert.False(detector.IsDragging);
            detector.Update(false, 102.0, 101.0, 0.3);

            Assert.True(detector.Clicked);
            Assert.False(detector.DoubleClicked);
            Assert.Equal(102.0, detector.ClickX);
            Assert.Equal(101.0, detector.ClickY);

            detector.Update(false, 102.0, 101.0, 0.4);
            Assert.False(detector.Clicked);
        }

        [Fact]
        public void MovingFarWhileHeld_IsADrag_AndNeverBecomesAClick_EvenIfThePointerComesBack()
        {
            var detector = new ClickDetector();
            detector.Update(true, 100.0, 100.0, 0.0);
            detector.Update(true, 130.0, 100.0, 0.1);
            Assert.True(detector.IsDragging);
            detector.Update(true, 100.0, 100.0, 0.2); // back at the start
            Assert.True(detector.IsDragging);
            detector.Update(false, 100.0, 100.0, 0.3);

            Assert.False(detector.Clicked);
            Assert.False(detector.IsDragging);
        }

        [Fact]
        public void TwoQuickClicksNearEachOther_AreADoubleClick_ThenTheCountStartsAgain()
        {
            var detector = new ClickDetector();
            Action<double, double, double> click = (x, y, t) => { detector.Update(true, x, y, t); detector.Update(false, x, y, t + 0.05); };

            click(200.0, 200.0, 0.0);
            Assert.False(detector.DoubleClicked);

            click(203.0, 201.0, 0.2);
            Assert.True(detector.Clicked);
            Assert.True(detector.DoubleClicked);

            click(203.0, 201.0, 0.3); // a third click is a new first click
            Assert.True(detector.Clicked);
            Assert.False(detector.DoubleClicked);
        }

        [Fact]
        public void ClicksThatAreTooSlowOrTooFarApart_AreSeparateClicks()
        {
            var detector = new ClickDetector();
            Action<double, double, double> click = (x, y, t) => { detector.Update(true, x, y, t); detector.Update(false, x, y, t + 0.05); };

            click(200.0, 200.0, 0.0);
            click(200.0, 200.0, 1.0);
            Assert.False(detector.DoubleClicked); // 1 second later

            click(300.0, 200.0, 1.1);
            Assert.False(detector.DoubleClicked); // 100 px away

            detector.Cancel();
            click(300.0, 200.0, 1.2);
            Assert.False(detector.DoubleClicked); // the earlier click was forgotten
        }

        [Fact]
        public void ClickDetectorChecksItsSettings()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => { new ClickDetector(-1.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new ClickDetector(4.0, 0.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new ClickDetector(4.0, 0.4, -2.0); });
        }
    }
}
