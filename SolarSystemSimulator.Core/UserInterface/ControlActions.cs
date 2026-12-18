using System;
using SolarSystemSimulator.Simulation;

namespace SolarSystemSimulator.UserInterface
{
    /// <summary>
    /// Which buttons of the control panel apply right now, and what the simulation-related ones do. All of the decisions are
    /// here, with no drawing code, so they can be tested; the MonoGame project only draws greyed buttons and calls
    /// <see cref="Apply"/>.
    /// </summary>
    public static class ControlActions
    {
        /// <summary>
        /// Whether a button can be used now. Disabled buttons are drawn greyed and ignore clicks.
        ///   Start    only before the first start (and with no failure)
        ///   Pause    only while running
        ///   Resume   only while paused (and with no failure)
        ///   Step     unless a failure is showing
        ///   Reset    unless the simulation is already at time zero and waiting
        ///   Slower / Faster   unless already at the end of the ladder
        /// Everything else (restart, presets, custom speed, the switches) is always available.
        /// </summary>
        public static bool IsEnabled(ControlId id, SimulationController controller)
        {
            if (controller == null) throw new ArgumentNullException(nameof(controller));

            switch (id)
            {
                case ControlId.Start: return controller.State == RunState.NotStarted && controller.CanAdvance;
                case ControlId.Pause: return controller.State == RunState.Running;
                case ControlId.Resume: return controller.State == RunState.Paused && controller.CanAdvance;
                case ControlId.Step: return controller.CanAdvance;
                case ControlId.Reset: return controller.State != RunState.NotStarted;
                case ControlId.Slower: return !controller.Clock.IsAtMinimumSpeed;
                case ControlId.Faster: return !controller.Clock.IsAtMaximumSpeed;
                case ControlId.None: return false;
                default: return true;
            }
        }

        /// <summary>
        /// Whether a button should be drawn as "selected": the preset that equals the current speed, or the custom-speed button
        /// while a custom value is in use or being typed.
        /// </summary>
        public static bool IsHighlighted(ControlId id, SimulationController controller, bool isTypingSpeed)
        {
            if (controller == null) throw new ArgumentNullException(nameof(controller));

            int preset = PresetIndexOf(id);
            if (preset >= 0) return controller.Clock.PresetIndex == preset;
            if (id == ControlId.CustomSpeed) return isTypingSpeed || controller.Clock.IsCustomSpeed;
            return false;
        }

        /// <summary>
        /// Carries out the buttons that act on the simulation. Returns true if <paramref name="id"/> was one of them (even if it
        /// was disabled and therefore did nothing), false for the custom-speed button and the display switches, which the game handles.
        /// </summary>
        public static bool Apply(ControlId id, SimulationController controller)
        {
            if (controller == null) throw new ArgumentNullException(nameof(controller));

            bool simulationControl = id != ControlId.None && id != ControlId.CustomSpeed && id < ControlId.ToggleOrbits;
            if (!simulationControl) return false;
            if (!IsEnabled(id, controller)) return true; // a disabled button does nothing

            int preset = PresetIndexOf(id);
            if (preset >= 0)
            {
                controller.Clock.SetPreset(preset);
                return true;
            }

            switch (id)
            {
                case ControlId.Start: controller.Start(); return true;
                case ControlId.Pause: controller.Pause(); return true;
                case ControlId.Resume: controller.Resume(); return true;
                case ControlId.Step: controller.StepOnce(); return true;
                case ControlId.Reset: controller.Reset(); return true;
                case ControlId.Restart: controller.Restart(); return true;
                case ControlId.Slower: controller.Clock.Slower(); return true;
                case ControlId.Faster: controller.Clock.Faster(); return true;
                default: return false;
            }
        }

        /// <summary>The index into <see cref="SimulationClock.SpeedLadder"/> that a preset button selects, or -1 for other buttons.</summary>
        public static int PresetIndexOf(ControlId id)
        {
            switch (id)
            {
                case ControlId.Preset1Second: return 0;
                case ControlId.Preset1Minute: return 1;
                case ControlId.Preset1Hour: return 2;
                case ControlId.Preset1Day: return 3;
                case ControlId.Preset1Month: return 4;
                case ControlId.Preset1Year: return 5;
                default: return -1;
            }
        }
    }
}
