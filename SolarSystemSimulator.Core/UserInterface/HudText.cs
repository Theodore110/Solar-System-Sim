using System;
using System.Collections.Generic;
using SolarSystemSimulator.Simulation;

namespace SolarSystemSimulator.UserInterface
{
    /// <summary>The status lines at the top-left of the screen: the simulated date, the elapsed time, the run state, the speed and the physics step.</summary>
    public static class HudText
    {
        public static IReadOnlyList<string> StatusLines(SimulationController controller)
        {
            if (controller == null) throw new ArgumentNullException(nameof(controller));

            var lines = new List<string>(6);
            lines.Add("DATE    " + TimeFormat.Date(controller.System.Epoch, controller.ElapsedSeconds));
            lines.Add("ELAPSED " + TimeFormat.Elapsed(controller.ElapsedSeconds));

            switch (controller.State)
            {
                case RunState.NotStarted:
                    lines.Add("STATE   NOT STARTED (Start or Space)");
                    break;
                case RunState.Running:
                    lines.Add("STATE   RUNNING");
                    break;
                default:
                    lines.Add("STATE   PAUSED");
                    break;
            }

            lines.Add("SPEED   " + SimulationClock.Describe(controller.RequestedSpeed) + (controller.Clock.IsCustomSpeed ? " (custom)" : string.Empty));
            if (controller.IsSpeedLimited)
            {
                lines.Add("        reaching " + SimulationClock.Describe(controller.AchievedSpeed) + " (CPU limited)");
            }

            lines.Add("STEP    " + controller.CurrentStepSeconds.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " s per physics step");
            return lines;
        }
    }
}
