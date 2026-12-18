using System;
using System.Collections.Generic;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Information;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Trajectories;
using Xunit;

namespace SolarSystemSimulator.Tests.Information
{
    public class BodyInfoBuilderTests
    {
        private static InfoRow Row(BodyInfo info, string label)
        {
            foreach (InfoRow row in info.Rows)
            {
                if (row.Label == label) return row;
            }

            throw new XunitExceptionForTests("No row labelled '" + label + "'. Rows: " + string.Join(", ", Labels(info)));
        }

        private static bool HasRow(BodyInfo info, string label)
        {
            foreach (InfoRow row in info.Rows)
            {
                if (row.Label == label) return true;
            }

            return false;
        }

        private static List<string> Labels(BodyInfo info)
        {
            var labels = new List<string>();
            foreach (InfoRow row in info.Rows) labels.Add(row.Label);
            return labels;
        }

        private sealed class XunitExceptionForTests : Exception
        {
            public XunitExceptionForTests(string message) : base(message) { }
        }

        [Fact]
        public void Earth_ShowsMeasuredData_AndSimulatedValues_WithTheirSources()
        {
            SolarSystem system = SolarSystemFactory.Create();
            Planet earth = system.GetPlanet("Earth");

            BodyInfo info = BodyInfoBuilder.Build(system, earth, null);

            Assert.Equal("EARTH", info.Title);
            Assert.Equal("Planet", Row(info, "Type").Value);

            Assert.Equal(InfoSource.Measured, Row(info, "Mass").Source);
            Assert.StartsWith("5.97", Row(info, "Mass").Value);
            Assert.Equal(InfoSource.Measured, Row(info, "Radius").Source);
            Assert.Equal(InfoSource.Measured, Row(info, "Rotation").Source);
            Assert.Equal(InfoSource.Measured, Row(info, "Axial tilt").Source);
            Assert.Equal(InfoSource.Measured, Row(info, "Period (pub.)").Source);
            Assert.Equal("365.26 d", Row(info, "Period (pub.)").Value);
            Assert.Equal(InfoSource.Measured, Row(info, "Eccent. (pub.)").Source);

            Assert.Equal(InfoSource.Simulated, Row(info, "Dist. to Sun").Source);
            Assert.Equal(InfoSource.Simulated, Row(info, "Speed vs Sun").Source);
            Assert.Equal(InfoSource.Simulated, Row(info, "Accel. total").Source);
            Assert.Equal(InfoSource.Simulated, Row(info, "Net force").Source);
            Assert.Equal(InfoSource.Simulated, Row(info, "Pull by Sun").Source);
            Assert.Equal("1", Row(info, "Moons modelled").Value);
            Assert.Equal(InfoSource.Simulated, Row(info, "Moons modelled").Source);

            Assert.Equal(InfoSource.Approximate, Row(info, "Period (now)").Source);
            Assert.Equal(InfoSource.Approximate, Row(info, "Eccent. (now)").Source);
        }

        [Fact]
        public void TheDistanceAndSpeed_AreTheCurrentSimulatedOnes()
        {
            SolarSystem system = SolarSystemFactory.Create();
            Planet earth = system.GetPlanet("Earth");

            BodyInfo info = BodyInfoBuilder.Build(system, earth, null);

            Assert.Equal(InfoFormat.Distance(earth.DistanceTo(system.Sun)), Row(info, "Dist. to Sun").Value);
            Assert.Equal(InfoFormat.Speed((earth.Velocity - system.Sun.Velocity).Length), Row(info, "Speed vs Sun").Value);
            Assert.StartsWith("0.98", Row(info, "Dist. to Sun").Value); // early January: near perihelion, 0.983 AU
        }

        [Fact]
        public void TheAcceleration_IsCorrectAtTimeZero_BeforeAnyStepHasStoredOne()
        {
            SolarSystem system = SolarSystemFactory.Create();
            Planet earth = system.GetPlanet("Earth");
            Assert.Equal(0.0, earth.Acceleration.Length); // nothing has been computed yet

            BodyInfo info = BodyInfoBuilder.Build(system, earth, null);

            int index = 0;
            while (!ReferenceEquals(system.World.Bodies[index], earth)) index++;
            double expected = system.World.Solver.ComputeAccelerationOn(system.World.Bodies, index).Length;
            Assert.Equal(InfoFormat.Acceleration(expected), Row(info, "Accel. total").Value);
            Assert.Equal(InfoFormat.Force(expected * earth.Mass), Row(info, "Net force").Value);
            Assert.True(expected > 5.0e-3 && expected < 7.0e-3, "Earth's acceleration toward the Sun is about 5.9e-3 m/s^2, got " + expected);
        }

        [Fact]
        public void TheMoon_ShowsItsParent_BothPulls_AndAnApproximateLockedRotation()
        {
            SolarSystem system = SolarSystemFactory.Create();
            Moon moon = system.GetMoon("Moon");

            BodyInfo info = BodyInfoBuilder.Build(system, moon, null);

            Assert.Equal("MOON", info.Title);
            Assert.Equal("Moon of Earth", Row(info, "Type").Value);
            Assert.Equal(InfoFormat.Distance(moon.DistanceTo(system.GetPlanet("Earth"))), Row(info, "Dist. to parent").Value);
            Assert.True(HasRow(info, "Dist. to Sun"));
            Assert.True(HasRow(info, "Speed vs parent"));
            Assert.True(HasRow(info, "Pull by parent"));
            Assert.True(HasRow(info, "Pull by Sun"));
            Assert.Equal(InfoSource.Approximate, Row(info, "Rotation").Source);
            Assert.True(Row(info, "Rotation").Value.EndsWith("(locked)"), "rotation says it is assumed locked");
            Assert.False(HasRow(info, "Moons modelled"));
            Assert.Equal("27.32 d", Row(info, "Period (pub.)").Value);
        }

        [Fact]
        public void TheSun_ShowsStarData_AndTheSizeOfTheModel()
        {
            SolarSystem system = SolarSystemFactory.Create();

            BodyInfo info = BodyInfoBuilder.Build(system, system.Sun, null);

            Assert.Equal("Star", Row(info, "Type").Value);
            Assert.Equal(InfoSource.Measured, Row(info, "Luminosity").Source);
            Assert.Equal(InfoSource.Measured, Row(info, "Surface temp").Source);
            Assert.Equal("8 planets, 18 moons", Row(info, "Bodies in model").Value);
            Assert.False(HasRow(info, "Period (pub.)"));
            Assert.False(HasRow(info, "Dist. to Sun"));
            // The Sun recoils at about 12 m/s relative to the system's centre of mass.
            Assert.True(Row(info, "Speed vs centre").Value.EndsWith("m/s"), "recoil speed is in m/s: " + Row(info, "Speed vs centre").Value);
        }

        [Fact]
        public void MeasuredRows_NeverChange_WhileSimulatedRowsFollowTheSimulation()
        {
            SolarSystem system = SolarSystemFactory.Create();
            Planet mercury = system.GetPlanet("Mercury");
            BodyInfo before = BodyInfoBuilder.Build(system, mercury, null);

            system.World.Advance(30.0 * 86400.0);
            BodyInfo after = BodyInfoBuilder.Build(system, mercury, null);

            for (int i = 0; i < before.Rows.Count; i++)
            {
                InfoRow a = before.Rows[i];
                InfoRow b = after.Rows[i];
                Assert.Equal(a.Label, b.Label);
                if (a.Source == InfoSource.Measured)
                {
                    Assert.Equal(a.Value, b.Value);
                }
            }

            Assert.NotEqual(Row(before, "Dist. to Sun").Value, Row(after, "Dist. to Sun").Value);
            Assert.NotEqual(Row(before, "Speed vs Sun").Value, Row(after, "Speed vs Sun").Value);
        }

        [Fact]
        public void TheTimedPeriod_AppearsOnceAnOrbitIsComplete()
        {
            SolarSystem system = SolarSystemFactory.Create();
            using (var recorder = new TrailRecorder(system))
            {
                Planet mercury = system.GetPlanet("Mercury");
                OrbitReport beforeReport = OrbitReport.Create(recorder.GetTrail(mercury));
                BodyInfo waiting = BodyInfoBuilder.Build(system, mercury, beforeReport);
                Assert.Equal("waiting for 1 orbit", Row(waiting, "Period (timed)").Value);
                Assert.Equal(InfoSource.Simulated, Row(waiting, "Period (timed)").Source);
                Assert.Equal("0", Row(waiting, "Orbits counted").Value);

                system.World.Advance(100.0 * 86400.0); // Mercury's year is 88 days
                OrbitReport report = OrbitReport.Create(recorder.GetTrail(mercury));
                BodyInfo done = BodyInfoBuilder.Build(system, mercury, report);

                string value = Row(done, "Period (timed)").Value;
                Assert.True(value.StartsWith("87.9") || value.StartsWith("88."), "timed period near 87.97 days: " + value);
                Assert.Equal("1", Row(done, "Orbits counted").Value);
                Assert.Equal(InfoSource.Simulated, Row(done, "Orbits counted").Source);
            }

            Assert.False(HasRow(BodyInfoBuilder.Build(system, system.GetPlanet("Mercury"), null), "Period (timed)"));
        }

        [Fact]
        public void RetrogradeSpin_IsStatedForVenusAndUranus_ButNotForEarth()
        {
            SolarSystem system = SolarSystemFactory.Create();

            Assert.True(Row(BodyInfoBuilder.Build(system, system.GetPlanet("Venus"), null), "Axial tilt").Value.EndsWith("(retrograde)"));
            Assert.True(Row(BodyInfoBuilder.Build(system, system.GetPlanet("Uranus"), null), "Axial tilt").Value.EndsWith("(retrograde)"));
            Assert.False(Row(BodyInfoBuilder.Build(system, system.GetPlanet("Earth"), null), "Axial tilt").Value.Contains("retrograde"));
        }

        [Fact]
        public void AnOrbitThatIsNoLongerBound_IsReportedAsSuch()
        {
            SolarSystem system = SolarSystemFactory.Create();
            Planet earth = system.GetPlanet("Earth");
            earth.Velocity = earth.Velocity * 3.0; // far above the Sun's escape speed

            BodyInfo info = BodyInfoBuilder.Build(system, earth, null);

            Assert.Equal("not bound", Row(info, "Period (now)").Value);
        }

        [Fact]
        public void EveryBody_GivesRowsThatFitThePanel_NowAndAfterTenDays()
        {
            SolarSystem system = SolarSystemFactory.Create();

            for (int pass = 0; pass < 2; pass++)
            {
                foreach (CelestialBody body in system.World.Bodies)
                {
                    BodyInfo info = BodyInfoBuilder.Build(system, body, null);
                    Assert.True(info.Rows.Count >= 8, body.Name + " has rows");
                    foreach (InfoRow row in info.Rows)
                    {
                        Assert.True(row.Label.Length > 0 && row.Label.Length <= BodyInfo.MaxLabelLength, body.Name + " label '" + row.Label + "' length");
                        Assert.True(row.Value.Length > 0 && row.Value.Length <= BodyInfo.MaxValueLength, body.Name + " / " + row.Label + " value '" + row.Value + "' length");
                        foreach (char c in row.Label + row.Value)
                        {
                            Assert.True(c >= 32 && c <= 126, body.Name + " / " + row.Label + " has a character the font cannot draw");
                        }

                        Assert.False(row.Value.Contains("NaN") || row.Value.Contains("Infinity"), body.Name + " / " + row.Label + " value is '" + row.Value + "'");
                    }
                }

                system.World.Advance(10.0 * 86400.0);
            }
        }

        [Fact]
        public void TheLegend_ExplainsEveryTag_AndFitsThePanel()
        {
            string legend = string.Join("\n", BodyInfo.Legend);
            Assert.True(legend.Contains(InfoRow.TagFor(InfoSource.Measured)));
            Assert.True(legend.Contains(InfoRow.TagFor(InfoSource.Simulated)));
            Assert.True(legend.Contains(InfoRow.TagFor(InfoSource.Approximate)));
            foreach (string line in BodyInfo.Legend) Assert.True(line.Length <= 36, "legend line '" + line + "'");
            foreach (string line in BodyInfo.ModelNotes) Assert.True(line.Length <= 36, "note line '" + line + "'");
        }

        [Fact]
        public void InvalidArguments_AreRejected()
        {
            SolarSystem system = SolarSystemFactory.Create();
            SolarSystem other = SolarSystemFactory.Create();

            Assert.Throws<ArgumentNullException>(() => { BodyInfoBuilder.Build(null, system.Sun, null); });
            Assert.Throws<ArgumentNullException>(() => { BodyInfoBuilder.Build(system, null, null); });
            Assert.Throws<ArgumentException>(() => { BodyInfoBuilder.Build(system, other.GetPlanet("Earth"), null); });
        }
    }

    public class InfoFormatTests
    {
        [Fact]
        public void Distances_UseKilometresNearby_AndAuWithMillionsOfKilometresFarAway()
        {
            Assert.Equal("384,400 km", InfoFormat.Distance(3.844e8));
            Assert.Equal("1.000 AU (149.6 M km)", InfoFormat.Distance(PhysicsConstants.AstronomicalUnit));
            Assert.Equal("30.07 AU (4498 M km)", InfoFormat.Distance(30.07 * PhysicsConstants.AstronomicalUnit));
            Assert.Equal("--", InfoFormat.Distance(double.NaN));
        }

        [Fact]
        public void Speeds_UseMetresPerSecondBelowOneKilometre()
        {
            Assert.Equal("12.0 m/s", InfoFormat.Speed(12.0));
            Assert.Equal("29.78 km/s", InfoFormat.Speed(29780.0));
        }

        [Fact]
        public void ScientificNotation_IsCompact_AndCultureIndependent()
        {
            Assert.Equal("5.972e+24 kg", InfoFormat.Mass(5.972e24));
            Assert.Equal("5.930e-03 m/s^2", InfoFormat.Acceleration(5.93e-3));
            Assert.Equal("3.540e+22 N", InfoFormat.Force(3.54e22));
        }

        [Fact]
        public void Radii_AreInKilometres()
        {
            Assert.Equal("6,371 km", InfoFormat.Radius(6.371e6));
            Assert.Equal("11.1 km", InfoFormat.Radius(1.11e4));
        }
    }
}
