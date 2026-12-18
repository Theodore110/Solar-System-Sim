using System;
using System.Collections.Generic;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Navigation;
using SolarSystemSimulator.Trajectories;
using SolarSystemSimulator.Visualization;
using Xunit;

namespace SolarSystemSimulator.Tests.Navigation
{
    public class NavigatorFramingAndNoticeTests
    {
        [Fact]
        public void NumberKeys_SelectTheSunAndThePlanetsInOrder()
        {
            SolarSystem system = SolarSystemFactory.Create();
            var navigator = new BodyNavigator(system);

            Assert.Equal("Sun", navigator.GetBody(navigator.PlanetIndexByNumber(0)).Name);
            Assert.Equal("Mercury", navigator.GetBody(navigator.PlanetIndexByNumber(1)).Name);
            Assert.Equal("Earth", navigator.GetBody(navigator.PlanetIndexByNumber(3)).Name);
            Assert.Equal("Jupiter", navigator.GetBody(navigator.PlanetIndexByNumber(5)).Name);
            Assert.Equal("Neptune", navigator.GetBody(navigator.PlanetIndexByNumber(8)).Name);
            Assert.Equal(-1, navigator.PlanetIndexByNumber(9));
            Assert.Equal(-1, navigator.PlanetIndexByNumber(-1));
        }

        [Fact]
        public void TheParentPlanet_OfAMoonAPlanetAndTheSun()
        {
            SolarSystem system = SolarSystemFactory.Create();
            var navigator = new BodyNavigator(system);
            int earth = navigator.IndexOf(system.GetPlanet("Earth"));

            Assert.Equal(earth, navigator.ParentPlanetIndex(navigator.IndexOf(system.GetMoon("Moon"))));
            Assert.Equal(earth, navigator.ParentPlanetIndex(earth));
            Assert.Equal(-1, navigator.ParentPlanetIndex(navigator.IndexOf(system.Sun)));
            Assert.Throws<ArgumentOutOfRangeException>(() => { navigator.GetBody(navigator.Count); });
            Assert.Throws<ArgumentException>(() => { navigator.IndexOf(new Planet("Stranger", 1e24, 1e6, BodyColor.White)); });
        }

        [Fact]
        public void StepsThroughAPlanetSystem_VisitEveryMoonOnceAndReturnToThePlanet()
        {
            SolarSystem system = SolarSystemFactory.Create();
            var navigator = new BodyNavigator(system);
            Planet jupiter = system.GetPlanet("Jupiter");
            int start = navigator.IndexOf(jupiter);

            var seen = new List<string>();
            int index = start;
            for (int i = 0; i < 1 + jupiter.MoonCount; i++)
            {
                seen.Add(navigator.GetBody(index).Name);
                index = navigator.NextInSystem(index, 1);
            }

            Assert.Equal(start, index);
            Assert.Equal(1 + jupiter.MoonCount, new HashSet<string>(seen).Count);
            Assert.Equal("Jupiter", seen[0]);
            Assert.Equal(jupiter.Moons[0].Name, seen[1]);

            Assert.Equal(navigator.IndexOf(jupiter.Moons[jupiter.MoonCount - 1]), navigator.NextInSystem(start, -1));
            Assert.Equal(start, navigator.NextInSystem(navigator.IndexOf(jupiter.Moons[jupiter.MoonCount - 1]), 1));

            int mercury = navigator.IndexOf(system.GetPlanet("Mercury"));
            Assert.Equal(mercury, navigator.NextInSystem(mercury, 1)); // no moons
            int sun = navigator.IndexOf(system.Sun);
            Assert.Equal(sun, navigator.NextInSystem(sun, 1));
            int earth = navigator.IndexOf(system.GetPlanet("Earth"));
            Assert.Equal(navigator.IndexOf(system.GetMoon("Moon")), navigator.NextInSystem(earth, 1));
        }

        [Fact]
        public void Tab_CyclesThroughEveryBody_OrOnlyThroughTheVisibleOnesWhenIsolated()
        {
            SolarSystem system = SolarSystemFactory.Create();
            var navigator = new BodyNavigator(system);
            var isolation = new IsolationFilter();

            Assert.Equal(1, navigator.NextVisible(0, 1, isolation));
            Assert.Equal(0, navigator.NextVisible(navigator.Count - 1, 1, isolation));
            Assert.Equal(navigator.Count - 1, navigator.NextVisible(0, -1, isolation));

            isolation.Isolate(system.GetPlanet("Jupiter"));
            var visited = new HashSet<string>();
            int index = 0;
            for (int i = 0; i < 1 + 1 + 4 + 20; i++)
            {
                index = navigator.NextVisible(index, 1, isolation);
                visited.Add(navigator.GetBody(index).Name);
            }

            var expected = new HashSet<string> { "Sun", "Jupiter" };
            foreach (Moon moon in system.GetPlanet("Jupiter").Moons) expected.Add(moon.Name);
            Assert.True(visited.SetEquals(expected), "visited " + string.Join(",", visited));

            Assert.Throws<ArgumentNullException>(() => { navigator.NextVisible(0, 1, null); });
        }

        [Fact]
        public void TheFramingDistance_KeepsEveryBodyOutsideTheCamera_AndShowsWholeMoonSystems()
        {
            SolarSystem system = SolarSystemFactory.Create();
            var scale = new VisualizationScale();
            double tanHalf = Math.Tan(Math.PI / 8.0); // the camera's 45 degree field of view

            Assert.Equal(90.0, FocusFraming.GoalDistance(system.Sun, scale, system));

            foreach (CelestialBody body in system.World.Bodies)
            {
                double goal = FocusFraming.GoalDistance(body, scale, system);
                double min = FocusFraming.MinDistance(body, scale);

                Assert.True(goal >= min, body.Name + ": the framing distance " + goal + " is inside the minimum " + min);
                Assert.True(goal <= FocusFraming.MaxCameraDistance, body.Name + " framing is beyond the maximum distance");
                Assert.True(goal > scale.RenderRadius(body) * 1.5, body.Name + ": the camera would be too close to see it");
            }

            foreach (Planet planet in system.Planets)
            {
                if (planet.MoonCount == 0) continue;
                double goal = FocusFraming.GoalDistance(planet, scale, system);
                Assert.True(goal * tanHalf >= scale.MoonSystemRenderRadius(planet, system), planet.Name + ": the vertical view does not contain all moon orbits");
            }

            Moon moon = system.GetMoon("Io");
            double drawn = scale.RenderOffset(moon, moon.Position - moon.ParentPlanet.Position).Length;
            Assert.True(FocusFraming.GoalDistance(moon, scale, system) >= 1.15 * drawn, "the planet is not in sight when tracking Io");
            Assert.Throws<ArgumentNullException>(() => { FocusFraming.GoalDistance(null, scale, system); });
        }

        [Fact]
        public void TheScaleNotice_ForEarthAndTheMoon_UsesTheNumbersOfTheDrawing()
        {
            SolarSystem system = SolarSystemFactory.Create();
            var scale = new VisualizationScale();
            Planet earth = system.GetPlanet("Earth");
            Moon moon = system.GetMoon("Moon");

            double expected = scale.RenderRadius(earth) / (earth.Radius / 1.495978707e11 * scale.RenderUnitsPerAU);
            Approx.Relative(expected, ScaleNotice.SizeEnlargement(earth, scale), 1e-9, "Earth enlargement");
            Assert.True(ScaleNotice.SizeEnlargement(earth, scale) > 200.0 && ScaleNotice.SizeEnlargement(earth, scale) < 400.0);

            string earthText = string.Join("\n", ScaleNotice.Lines(earth, scale));
            Assert.True(earthText.Contains("Earth is drawn " + Math.Round(expected).ToString("F0") + "x larger"), earthText);
            Assert.True(earthText.Contains("to scale"), earthText);

            string moonText = string.Join("\n", ScaleNotice.Lines(moon, scale));
            double trueRadii = (moon.Position - earth.Position).Length / earth.Radius;
            double drawnRadii = scale.RenderOffset(moon, moon.Position - earth.Position).Length / scale.RenderRadius(earth);
            Assert.True(moonText.Contains("compressed"), moonText);
            Assert.True(moonText.Contains("true " + trueRadii.ToString("F1")), moonText);
            Assert.True(moonText.Contains("drawn " + drawnRadii.ToString("F1") + " radii"), moonText);
            Assert.True(moonText.Contains("km)"), moonText);
            Assert.True(drawnRadii < trueRadii, "the drawing really compresses the distance");

            foreach (char c in earthText + moonText) Assert.True(c == '\n' || BitmapFont.HasGlyph(c), "the font cannot draw '" + c + "'");
        }

        [Fact]
        public void EveryBodyIsDrawnLargerThanTrueSize_SoTheNoticeIsAlwaysAccurate()
        {
            SolarSystem system = SolarSystemFactory.Create();
            var scale = new VisualizationScale();

            foreach (CelestialBody body in system.World.Bodies)
            {
                Assert.True(ScaleNotice.SizeEnlargement(body, scale) > 1.0, body.Name + " is not enlarged, yet the notice would say so");
                Assert.True(ScaleNotice.Lines(body, scale).Count >= 2);
            }

            Assert.Throws<ArgumentNullException>(() => { ScaleNotice.Lines(null, scale); });
        }
    }
}
