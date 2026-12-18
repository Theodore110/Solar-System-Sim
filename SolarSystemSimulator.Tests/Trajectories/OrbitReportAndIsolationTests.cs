using System;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Trajectories;
using Xunit;

namespace SolarSystemSimulator.Tests.Trajectories
{
    public class OrbitReportAndIsolationTests
    {
        private const double Day = 86400.0;

        [Fact]
        public void EarthsReport_AgreesWithTheKnownOrbit()
        {
            SolarSystem system = SolarSystemFactory.Create();
            using (var recorder = new TrailRecorder(system))
            {
                system.World.Advance(5.0 * Day);

                OrbitReport report = OrbitReport.Create(recorder.GetTrail(system.GetPlanet("Earth")));

                Assert.True(report.IsBound);
                Assert.Equal("Earth", report.Name);
                Assert.Equal("Sun", report.ParentName);
                Approx.Absolute(0.0167, report.Eccentricity, 0.002, "eccentricity");
                Approx.Relative(365.256 * Day, report.PredictedPeriodSeconds, 1e-2, "predicted period");
                Approx.Relative(365.256 * Day, report.ReferencePeriodSeconds, 1e-5, "reference period (published 365.2564 d)");
                Assert.True(double.IsNaN(report.MeasuredPeriodSeconds), "no full revolution yet");
                Assert.True(Math.Abs(report.PredictedPeriodError) < 1e-2, "predicted error " + report.PredictedPeriodError);
                Approx.Relative(0.9833 * 1.495978707e11, report.PeriapsisMetres, 5e-3, "periapsis");
                Approx.Relative(1.0167 * 1.495978707e11, report.ApoapsisMetres, 5e-3, "apoapsis");
            }
        }

        [Fact]
        public void TheMeasuredPeriod_AppearsAfterOneRevolution()
        {
            SolarSystem system = SolarSystemFactory.Create();
            using (var recorder = new TrailRecorder(system))
            {
                system.World.Advance(30.0 * Day);

                OrbitReport report = OrbitReport.Create(recorder.GetTrail(system.GetMoon("Io")));

                Assert.True(report.Revolutions >= 16);
                Assert.False(double.IsNaN(report.MeasuredPeriodSeconds));
                Assert.True(Math.Abs(report.MeasuredPeriodError) < 5e-3, "measured error " + report.MeasuredPeriodError);
            }
        }

        [Fact]
        public void TheReportLines_ShowTheThreePeriodsAndTheEccentricity()
        {
            SolarSystem system = SolarSystemFactory.Create();
            using (var recorder = new TrailRecorder(system))
            {
                system.World.Advance(3.0 * Day);
                string text = string.Join("\n", OrbitReport.Create(recorder.GetTrail(system.GetPlanet("Earth"))).ToLines());

                Assert.True(text.Contains("ORBIT OF EARTH AROUND SUN"), text);
                Assert.True(text.Contains("eccentricity 0.0"), text);
                Assert.True(text.Contains("predicted"), text);
                Assert.True(text.Contains("published 365.26 d"), text);
                Assert.True(text.Contains("measured --"), text);

                system.World.Advance(30.0 * Day);
                string moonText = string.Join("\n", OrbitReport.Create(recorder.GetTrail(system.GetMoon("Io"))).ToLines());
                Assert.True(moonText.Contains("measured 42."), moonText); // 1.77 days = 42.46 hours
                Assert.True(moonText.Contains("revolutions"), moonText);
                foreach (char c in text + moonText) Assert.True(c == '\n' || BitmapFontCheck(c), "the font cannot draw '" + c + "'");
            }
        }

        private static bool BitmapFontCheck(char c)
        {
            return SolarSystemSimulator.Visualization.BitmapFont.HasGlyph(c);
        }

        [Fact]
        public void Formatting_PicksSensibleUnits()
        {
            Assert.Equal("1.00 h", OrbitReport.FormatPeriod(3600.0));
            Assert.Equal("27.32 d", OrbitReport.FormatPeriod(27.3217 * Day));
            Assert.Equal("11.862 y", OrbitReport.FormatPeriod(11.862 * 365.25 * Day));
            Assert.Equal("--", OrbitReport.FormatPeriod(double.NaN));
            Assert.Equal("384,400 km", OrbitReport.FormatDistance(384400e3));
            Assert.Equal("1.000 AU", OrbitReport.FormatDistance(1.495978707e11));
            Assert.Equal("--", OrbitReport.FormatDistance(double.NaN));
            Assert.Throws<ArgumentNullException>(() => { OrbitReport.Create(null); });
        }

        [Fact]
        public void Isolating_ShowsOnlyOnePlanetItsMoonsAndTheSun()
        {
            SolarSystem system = SolarSystemFactory.Create();
            var filter = new IsolationFilter();

            Assert.False(filter.IsActive);
            foreach (CelestialBody body in system.World.Bodies) Assert.True(filter.IsVisible(body), body.Name + " visible by default");

            filter.Isolate(system.GetPlanet("Jupiter"));

            Assert.True(filter.IsActive);
            foreach (CelestialBody body in system.World.Bodies)
            {
                bool expected = body.Type == BodyType.Star || body.Name == "Jupiter" ||
                                (body is Moon moon && moon.ParentPlanet.Name == "Jupiter");
                Assert.Equal(expected, filter.IsVisible(body));
            }
        }

        [Fact]
        public void IsolatingAMoon_IsolatesItsPlanetsSystem_AndTheSunCannotBeIsolated()
        {
            SolarSystem system = SolarSystemFactory.Create();
            var filter = new IsolationFilter();

            filter.Isolate(system.GetMoon("Titan"));
            Assert.Same(system.GetPlanet("Saturn"), filter.Isolated);
            Assert.True(filter.IsVisible(system.GetMoon("Rhea")));
            Assert.False(filter.IsVisible(system.GetMoon("Io")));

            filter.Clear();
            Assert.False(filter.IsActive);
            Assert.True(filter.IsVisible(system.GetMoon("Io")));

            filter.Isolate(system.Sun);
            Assert.False(filter.IsActive);
            Assert.Throws<ArgumentNullException>(() => { filter.Isolate(null); });
            Assert.Throws<ArgumentNullException>(() => { filter.IsVisible(null); });
        }
    }
}
