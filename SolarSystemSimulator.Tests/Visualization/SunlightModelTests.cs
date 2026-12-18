using System;
using SolarSystemSimulator.Data;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Visualization;
using Xunit;

namespace SolarSystemSimulator.Tests.Visualization
{
    public class SunlightModelTests
    {
        private const double AU = PhysicsConstants.AstronomicalUnit;

        [Fact]
        public void TrueIrradiance_AtOneAU_IsTheSolarConstant()
        {
            var model = new SunlightModel(SolarSystemData.Sun.LuminosityWatts);

            Approx.Relative(1361.0, model.TrueIrradiance(AU), 5e-3, "solar constant in W/m^2");
        }

        [Fact]
        public void TrueIrradiance_FallsWithTheSquareOfTheDistance()
        {
            var model = new SunlightModel(SolarSystemData.Sun.LuminosityWatts);

            Approx.Relative(model.TrueIrradiance(AU) / 4.0, model.TrueIrradiance(2.0 * AU), 1e-12, "twice as far, a quarter as bright");
            Approx.Relative(1.0 / 900.0, model.TrueIrradiance(30.0 * AU) / model.TrueIrradiance(AU), 1e-9, "Neptune gets 1/900");
        }

        [Fact]
        public void VisualIntensity_IsOneAtOneAU_AndFallsGentlyWithDistance()
        {
            var model = new SunlightModel(SolarSystemData.Sun.LuminosityWatts);

            Approx.Absolute(1.0, model.VisualIntensity(AU), 1e-12, "1 AU");
            Approx.Relative(1.0 / Math.Sqrt(2.0), model.VisualIntensity(2.0 * AU), 1e-12, "2 AU");

            double previous = double.MaxValue;
            foreach (double au in new[] { 0.3, 0.5, 1.0, 1.5, 3.0, 5.0, 10.0, 20.0, 30.0 })
            {
                double intensity = model.VisualIntensity(au * AU);
                Assert.True(intensity <= previous + 1e-12, "never brighter farther out (" + au + " AU)");
                Assert.True(intensity >= model.MinimumIntensity - 1e-12 && intensity <= model.MaximumIntensity + 1e-12, "within limits at " + au + " AU");
                previous = intensity;
            }
        }

        [Fact]
        public void VisualIntensity_IsClamped_SoNeptuneStaysVisibleAndMercuryDoesNotBlowOut()
        {
            var model = new SunlightModel(SolarSystemData.Sun.LuminosityWatts);

            Approx.Absolute(model.MinimumIntensity, model.VisualIntensity(30.0 * AU), 1e-12, "Neptune hits the floor");
            Approx.Absolute(model.MaximumIntensity, model.VisualIntensity(0.1 * AU), 1e-12, "very close hits the ceiling");
        }

        [Fact]
        public void Arguments_AreValidated()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => { new SunlightModel(0.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new SunlightModel(1e26, visualExponent: -1.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new SunlightModel(1e26, minimumIntensity: 0.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new SunlightModel(1e26, minimumIntensity: 1.0, maximumIntensity: 0.5); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new SunlightModel(1e26).TrueIrradiance(0.0); });
            Assert.Throws<ArgumentOutOfRangeException>(() => { new SunlightModel(1e26).VisualIntensity(-1.0); });
        }
    }
}
