using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using SolarSystemSimulator.Camera;
using SolarSystemSimulator.CelestialBodies;
using SolarSystemSimulator.Information;
using SolarSystemSimulator.Navigation;
using SolarSystemSimulator.Physics;
using SolarSystemSimulator.Rendering;
using SolarSystemSimulator.Simulation;
using SolarSystemSimulator.Trajectories;
using SolarSystemSimulator.UI;
using SolarSystemSimulator.UserInterface;
using SolarSystemSimulator.Visualization;

namespace SolarSystemSimulator
{
    /// <summary>
    /// Stage 9 host: the Stage 8 scene and camera, plus the simulation controls and the scientific information panel.
    ///
    /// Two separate rates: MonoGame calls <see cref="Update"/> 60 times a second (fixed step); the simulation advances by
    /// the simulated time the <see cref="SimulationController"/> asks for (speed, run state, step size and the CPU limit are
    /// all decided there); <see cref="Draw"/> only reads the results. The camera runs on REAL time, so it keeps responding
    /// while the simulation is paused.
    ///
    /// The simulation starts NOT STARTED at the J2000 initial conditions: press Start (or Space).
    ///
    /// Simulation controls (also on the panel at the bottom left):
    ///   Space                    Start, then Pause / Resume
    ///   .  (full stop)           step forward one physics step (pauses first)
    ///   Home                     Restart: back to the initial conditions and run
    ///   End                      Reset: back to the initial conditions and wait
    ///   + / -                    next faster / slower preset speed
    ///   S                        type a custom speed (Enter accepts, Esc cancels)
    ///
    /// Display switches:
    ///   T O V A                  trails, orbit curves, velocity arrows, gravity arrows
    ///   L / K                    planet names / moon names
    ///   H                        information panel     B  control panel     F1  key help
    ///
    /// Camera and selection (as in Stage 8):
    ///   wheel zoom | left-drag rotate | right- or middle-drag pan | click / double-click select
    ///   Tab, 0..8 choose a body | M N step through moons | P back to planet | F centre | R reset the VIEW
    ///   I                        show only the selected planet system
    ///   C                        clear trail history
    ///   Esc                      quit (or cancel typing)
    /// </summary>
    public class Game1 : Game
    {
        private struct HudLine
        {
            public string Text;
            public Color Color;
        }

        private static readonly Color OverlayColor = new Color(235, 240, 250, 255);
        private static readonly Color ErrorColor = new Color(255, 110, 110, 255);
        private static readonly Color HelpColor = new Color(170, 180, 200, 255);
        private static readonly Color AccentColor = new Color(255, 215, 110, 255);

        private static readonly Keys[] DigitKeys = { Keys.D0, Keys.D1, Keys.D2, Keys.D3, Keys.D4, Keys.D5, Keys.D6, Keys.D7, Keys.D8 };
        private static readonly Keys[] NumPadKeys = { Keys.NumPad0, Keys.NumPad1, Keys.NumPad2, Keys.NumPad3, Keys.NumPad4, Keys.NumPad5, Keys.NumPad6, Keys.NumPad7, Keys.NumPad8 };

        private static readonly string[] HelpText =
        {
            "KEYS  wheel zoom | left-drag rotate | right-drag pan",
            "click select | double-click focus | Tab 0-8 choose body",
            "M N moons | P planet | F centre | R reset the view",
            "Space start/pause | . step | + - speed | S custom speed",
            "Home restart | End reset (to the initial conditions)",
            "T trails | O orbits | V velocity | A gravity arrows",
            "L planet names | K moon names | I isolate | C clear",
            "H info panel | B buttons | F1 this help | Esc quit"
        };

        private readonly GraphicsDeviceManager _graphics;

        private SolarSystem _system;
        private VisualizationScale _scale;
        private LightingManager _lighting;
        private PlanetRenderer _planets;
        private StarfieldRenderer _stars;
        private SunGlowRenderer _sunGlow;
        private TrailRecorder _recorder;
        private IsolationFilter _isolation;
        private DetailPolicy _detail;
        private LineBatch _lines;
        private OrbitRenderer _orbits;
        private TextRenderer _text;
        private BodyLabelRenderer _labels;
        private SelectionIndicatorRenderer _indicators;
        private ControlPanelRenderer _controlPanel;
        private InfoPanelRenderer _infoPanel;
        private BodyNavigator _navigator;
        private Camera3D _camera;
        private CameraRig _rig;
        private CameraController _input;
        private SimulationController _controller;

        // Picking scratch data (allocated once, refreshed every frame).
        private Vector3d[] _relativePositions;
        private double[] _radii;
        private bool[] _pickable;
        private ScreenProjector _projector;
        private int _hoverIndex = -1;
        private int _lastClickPick = -1;

        // User-interface state.
        private ButtonLayout _layout;
        private int _layoutWidth, _layoutHeight, _layoutScale;
        private UiRect _infoBounds;
        private readonly ControlPanelState _panelState = new ControlPanelState();
        private bool _showControls = true;
        private bool _showInfo = true;
        private bool _showHelp = true;

        // Custom speed entry. The text arrives through the window's TextInput event, which also reports Enter and Backspace.
        private readonly LineEditor _editor = new LineEditor();
        private bool _typing;
        private bool _enterPressed;
        private bool _cursorOn;
        private string _message;
        private bool _messageIsError;
        private double _messageSeconds;

        private KeyboardState _previousKeyboard;

        // Overlay content is rebuilt four times a second (or at once after a change), not every frame, so drawing it creates little garbage.
        private HudLine[] _hudLines = new HudLine[0];
        private string[] _noticeLines = new string[0];
        private BodyInfo _info;
        private double _secondsSinceOverlayRefresh = double.MaxValue;

        // Frame statistics shown in the window title.
        private readonly Stopwatch _fpsClock = Stopwatch.StartNew();
        private int _frameCounter;

        public Game1()
        {
            _graphics = new GraphicsDeviceManager(this)
            {
                PreferredBackBufferWidth = 1280,
                PreferredBackBufferHeight = 720,
                GraphicsProfile = GraphicsProfile.HiDef,
                PreferredDepthStencilFormat = DepthFormat.Depth24,
                PreferMultiSampling = true,
                SynchronizeWithVerticalRetrace = true
            };

            IsMouseVisible = true;
            Window.AllowUserResizing = true;
            Window.Title = "Solar System Simulator - Stage 9";
        }

        protected override void Initialize()
        {
            _camera = new Camera3D();
            _rig = new CameraRig();
            _input = new CameraController { IsPointerOverUi = IsOverUserInterface };
            Window.TextInput += OnTextInput;

            base.Initialize();
        }

        protected override void LoadContent()
        {
            // Physics world: the 27 bodies at their J2000 starting state.
            _system = SolarSystemFactory.Create();
            _controller = new SimulationController(_system);
            _controller.StateRestored += OnStateRestored;

            // Trail history must exist before the first physics step so that it records from the very start.
            _recorder = new TrailRecorder(_system);
            _isolation = new IsolationFilter();

            // Display scale, lighting and renderers.
            _scale = new VisualizationScale();
            var sunlight = new SunlightModel(_system.SunData.LuminosityWatts);
            _lighting = new LightingManager(sunlight, new Vector3(1.0f, 0.97f, 0.90f));
            _planets = new PlanetRenderer(GraphicsDevice, _system, _scale, _lighting) { Isolation = _isolation };
            _stars = new StarfieldRenderer(GraphicsDevice, StarfieldGenerator.Generate(4000, 20260601));
            _sunGlow = new SunGlowRenderer(GraphicsDevice);

            _detail = new DetailPolicy(_system, _scale, _isolation);
            _lines = new LineBatch(GraphicsDevice);
            _orbits = new OrbitRenderer(_system, _scale, _recorder, _isolation, _detail, _lines);
            _text = new TextRenderer(GraphicsDevice);
            _labels = new BodyLabelRenderer(_system, _planets, _isolation, _detail, _orbits, _text);
            _indicators = new SelectionIndicatorRenderer(_planets, _text);
            _controlPanel = new ControlPanelRenderer(_text);
            _infoPanel = new InfoPanelRenderer(_text);

            _navigator = new BodyNavigator(_system);
            int count = _planets.BodyCount;
            _relativePositions = new Vector3d[count];
            _radii = new double[count];
            _pickable = new bool[count];

            UpdateAspectRatio();
            EnsureLayout(GraphicsDevice.Viewport);
            ResetView(animate: false);
        }

        protected override void Update(GameTime gameTime)
        {
            KeyboardState keyboard = Keyboard.GetState();
            if (IsNewPress(keyboard, Keys.Escape))
            {
                if (_typing) StopTyping();
                else Exit();
            }

            UpdateAspectRatio();
            Viewport viewport = GraphicsDevice.Viewport;
            EnsureLayout(viewport);
            double realSeconds = gameTime.ElapsedGameTime.TotalSeconds;
            double totalSeconds = gameTime.TotalGameTime.TotalSeconds;
            _cursorOn = ((long)(totalSeconds * 2.0) & 1L) == 0L;

            _input.Update(IsActive, viewport, totalSeconds);

            if (IsActive)
            {
                if (_typing) HandleTypingKeys();
                else HandleKeys(keyboard);

                HandleInterfacePress();
                _rig.Rotate(_input.RotateYaw, _input.RotatePitch);
                _rig.PanByPixels(_input.PanDeltaX, _input.PanDeltaY, viewport.Height, _camera.FieldOfView);
                _rig.Zoom(_input.WheelNotches);
            }

            _previousKeyboard = keyboard;

            if (_message != null)
            {
                _messageSeconds -= realSeconds;
                if (_messageSeconds <= 0.0) _message = null;
            }

            _controller.Update(realSeconds);

            // Positions are computed once per frame, after the physics has moved the bodies; the camera then follows the
            // selected body's NEW position and the picking uses the camera exactly as it will be drawn.
            _planets.UpdatePositions();
            _rig.Update(realSeconds, _planets.GetRenderPosition(_rig.FocusIndex));
            ApplyRigToCamera();
            UpdatePicking(viewport);

            _secondsSinceOverlayRefresh += realSeconds;
            if (_secondsSinceOverlayRefresh >= 0.25)
            {
                RefreshOverlay(viewport);
                _secondsSinceOverlayRefresh = 0.0;
            }

            base.Update(gameTime);
        }

        protected override void Draw(GameTime gameTime)
        {
            GraphicsDevice.Clear(new Color(1, 1, 4));

            _stars.Draw(_camera);
            _planets.Draw(_camera);
            _orbits.Draw(_camera);
            _sunGlow.Draw(_camera, _camera.ToCameraRelative(_planets.GetRenderPosition(0)), _planets.GetRenderRadius(0));

            Viewport viewport = GraphicsDevice.Viewport;
            int scale = TextRenderer.ScaleFor(viewport.Height);
            _text.Begin();
            if (_projector != null)
            {
                _labels.Draw(_camera, _projector, viewport, _rig.FocusIndex);
                _indicators.Draw(_camera, _projector, scale, _rig.FocusIndex, _hoverIndex);
                DrawHoverTooltip(scale);
            }

            DrawHud(viewport, scale);
            DrawScaleNotice(viewport, scale);

            if (_showControls && _layout != null)
            {
                FillPanelState();
                _controlPanel.Draw(_layout, _panelState);
            }

            if (_showInfo && _info != null)
            {
                _infoPanel.Draw(_info, viewport, scale);
            }

            _text.End();

            base.Draw(gameTime);

            ReportFrameRate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Window.TextInput -= OnTextInput;
                if (_controller != null)
                {
                    _controller.StateRestored -= OnStateRestored;
                    _controller.Dispose();
                }

                _recorder?.Dispose();
                _planets?.Dispose();
                _stars?.Dispose();
                _sunGlow?.Dispose();
                _lines?.Dispose();
                _text?.Dispose();
            }

            base.Dispose(disposing);
        }

        // ------------------------------------------------------------------ simulation control

        /// <summary>The bodies are back at their initial conditions: the old trails belong to the previous run.</summary>
        private void OnStateRestored()
        {
            _recorder.Clear();
            _secondsSinceOverlayRefresh = double.MaxValue;
        }

        /// <summary>Carries out a click on a button of the control panel.</summary>
        private void ActivateControl(ControlId id)
        {
            if (id == ControlId.None) return;
            if (_typing && id != ControlId.CustomSpeed) StopTyping();

            if (ControlActions.Apply(id, _controller))
            {
                _secondsSinceOverlayRefresh = double.MaxValue;
                return;
            }

            switch (id)
            {
                case ControlId.CustomSpeed:
                    BeginTyping();
                    break;
                case ControlId.ToggleOrbits:
                    // One switch for both pictures of the orbit: the bright simulated trail and the faint predicted curve.
                    bool show = !(_orbits.ShowTrails || _orbits.ShowOrbits);
                    _orbits.ShowTrails = show;
                    _orbits.ShowOrbits = show;
                    break;
                case ControlId.ToggleMoonLabels:
                    _labels.ShowMoonLabels = !_labels.ShowMoonLabels;
                    break;
                case ControlId.TogglePlanetLabels:
                    _labels.ShowPlanetLabels = !_labels.ShowPlanetLabels;
                    break;
                case ControlId.ToggleVelocity:
                    _orbits.ShowVelocity = !_orbits.ShowVelocity;
                    break;
                case ControlId.ToggleForce:
                    _orbits.ShowGravity = !_orbits.ShowGravity;
                    break;
                case ControlId.ToggleInfo:
                    _showInfo = !_showInfo;
                    break;
            }

            _secondsSinceOverlayRefresh = double.MaxValue;
        }

        private void HandleInterfacePress()
        {
            if (!_input.UiPressed || !_showControls || _layout == null) return;
            ActivateControl(_layout.HitTest(_input.UiPressX, _input.UiPressY));
        }

        // ------------------------------------------------------------------ custom speed entry

        private void BeginTyping()
        {
            _typing = true;
            _enterPressed = false;
            _editor.Clear();
            _message = null;
        }

        private void StopTyping()
        {
            _typing = false;
            _enterPressed = false;
            _editor.Clear();
        }

        /// <summary>
        /// Receives typed characters. MonoGame also raises this event for Backspace and Enter, with the matching Key. While not
        /// typing, characters are ignored here and the ordinary key handling (which polls the keyboard) is the only reader.
        /// </summary>
        private void OnTextInput(object sender, TextInputEventArgs e)
        {
            if (!_typing) return;

            if (e.Key == Keys.Back || e.Character == '\b')
            {
                _editor.Backspace();
            }
            else if (e.Key == Keys.Enter || e.Character == '\r' || e.Character == '\n')
            {
                _enterPressed = true;
            }
            else
            {
                _editor.Append(e.Character); // control characters and anything the font cannot draw are refused here
            }
        }

        private void HandleTypingKeys()
        {
            if (!_enterPressed) return;
            _enterPressed = false;

            SpeedParseResult result = SpeedParser.Parse(_editor.Text);
            if (result.Success)
            {
                _controller.Clock.SecondsPerSecond = result.SecondsPerSecond;
                SetMessage("Speed set to " + SimulationClock.Describe(result.SecondsPerSecond), false);
                StopTyping();
            }
            else
            {
                SetMessage("Speed not set: " + result.Error, true); // stay in the text box so it can be corrected
            }

            _secondsSinceOverlayRefresh = double.MaxValue;
        }

        private void SetMessage(string text, bool isError)
        {
            _message = text;
            _messageIsError = isError;
            _messageSeconds = 6.0;
        }

        // ------------------------------------------------------------------ input

        private void HandleKeys(KeyboardState keyboard)
        {
            // Simulation controls.
            if (IsNewPress(keyboard, Keys.Space)) _controller.TogglePause();
            if (IsNewPress(keyboard, Keys.OemPeriod)) _controller.StepOnce();
            if (IsNewPress(keyboard, Keys.Home)) _controller.Restart();
            if (IsNewPress(keyboard, Keys.End)) _controller.Reset();
            if (IsNewPress(keyboard, Keys.OemPlus) || IsNewPress(keyboard, Keys.Add)) _controller.Clock.Faster();
            if (IsNewPress(keyboard, Keys.OemMinus) || IsNewPress(keyboard, Keys.Subtract)) _controller.Clock.Slower();
            if (IsNewPress(keyboard, Keys.S)) BeginTyping();

            // Choosing a body: the keyboard always zooms to the body's framing distance.
            if (IsNewPress(keyboard, Keys.Tab))
            {
                bool backwards = keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift);
                SelectBody(_navigator.NextVisible(_rig.FocusIndex, backwards ? -1 : 1, _isolation), true);
            }

            for (int number = 0; number < DigitKeys.Length; number++)
            {
                if (IsNewPress(keyboard, DigitKeys[number]) || IsNewPress(keyboard, NumPadKeys[number]))
                {
                    int index = _navigator.PlanetIndexByNumber(number);
                    if (index >= 0) SelectBody(index, true);
                }
            }

            // Moon tracking and back.
            if (IsNewPress(keyboard, Keys.M)) SelectBody(_navigator.NextInSystem(_rig.FocusIndex, 1), true);
            if (IsNewPress(keyboard, Keys.N)) SelectBody(_navigator.NextInSystem(_rig.FocusIndex, -1), true);
            if (IsNewPress(keyboard, Keys.P))
            {
                int planet = _navigator.ParentPlanetIndex(_rig.FocusIndex);
                if (planet >= 0) SelectBody(planet, true);
            }

            if (IsNewPress(keyboard, Keys.F)) _rig.Recentre();
            if (IsNewPress(keyboard, Keys.R))
            {
                _isolation.Clear();
                ResetView(animate: true);
            }

            // Display switches.
            if (IsNewPress(keyboard, Keys.T)) _orbits.ShowTrails = !_orbits.ShowTrails;
            if (IsNewPress(keyboard, Keys.O)) _orbits.ShowOrbits = !_orbits.ShowOrbits;
            if (IsNewPress(keyboard, Keys.V)) _orbits.ShowVelocity = !_orbits.ShowVelocity;
            if (IsNewPress(keyboard, Keys.A)) _orbits.ShowGravity = !_orbits.ShowGravity;
            if (IsNewPress(keyboard, Keys.L)) _labels.ShowPlanetLabels = !_labels.ShowPlanetLabels;
            if (IsNewPress(keyboard, Keys.K)) _labels.ShowMoonLabels = !_labels.ShowMoonLabels;
            if (IsNewPress(keyboard, Keys.H)) _showInfo = !_showInfo;
            if (IsNewPress(keyboard, Keys.B)) _showControls = !_showControls;
            if (IsNewPress(keyboard, Keys.F1)) _showHelp = !_showHelp;
            if (IsNewPress(keyboard, Keys.C)) _recorder.Clear();

            if (IsNewPress(keyboard, Keys.I))
            {
                if (_isolation.IsActive)
                {
                    _isolation.Clear();
                }
                else
                {
                    _isolation.Isolate(_system.World.Bodies[_rig.FocusIndex]); // the Sun cannot be isolated: nothing happens
                }
            }

        }

        /// <summary>True when the key went down in this frame. Any such press also makes the on-screen text refresh at once.</summary>
        private bool IsNewPress(KeyboardState keyboard, Keys key)
        {
            bool pressed = keyboard.IsKeyDown(key) && _previousKeyboard.IsKeyUp(key);
            if (pressed) _secondsSinceOverlayRefresh = double.MaxValue;
            return pressed;
        }

        /// <summary>Tells the mouse reader where the panels are, so a click on a panel does not also rotate or select in the 3D view.</summary>
        private bool IsOverUserInterface(int x, int y)
        {
            if (_showControls && _layout != null && _layout.IsOverPanel(x, y)) return true;
            if (_showInfo && _infoBounds.Width > 0 && _infoBounds.Contains(x, y)) return true;
            return false;
        }

        /// <summary>Rebuilds the button layout when the window size changes, and the information panel's rectangle.</summary>
        private void EnsureLayout(Viewport viewport)
        {
            if (viewport.Width < 1 || viewport.Height < 1) return;

            int scale = TextRenderer.ScaleFor(viewport.Height);
            if (_layout == null || viewport.Width != _layoutWidth || viewport.Height != _layoutHeight || scale != _layoutScale)
            {
                _layout = new ButtonLayout(viewport.Width, viewport.Height, scale);
                _layoutWidth = viewport.Width;
                _layoutHeight = viewport.Height;
                _layoutScale = scale;
                _secondsSinceOverlayRefresh = double.MaxValue;
            }

            int rows = _info != null ? _info.Rows.Count : 19;
            _infoBounds = InfoPanelLayout.Bounds(viewport.Width, viewport.Height, scale, rows);
        }

        /// <summary>Hover highlighting and click / double-click selection, using the camera exactly as drawn this frame.</summary>
        private void UpdatePicking(Viewport viewport)
        {
            _hoverIndex = -1;
            if (viewport.Width < 1 || viewport.Height < 1) return;

            Vector3 offset = _camera.Offset;
            _projector = new ScreenProjector(
                new Vector3d(offset.X, offset.Y, offset.Z),
                _camera.FieldOfView,
                _camera.AspectRatio,
                viewport.Width,
                viewport.Height);

            Vector3d cameraPosition = _camera.Position;
            IReadOnlyList<CelestialBody> bodies = _system.World.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                _relativePositions[i] = _planets.GetRenderPosition(i) - _camera.Target;
                _radii[i] = _planets.GetRenderRadius(i);
                _pickable[i] = _isolation.IsVisible(bodies[i]) && _detail.IsDetailVisible(bodies[i], cameraPosition);
            }

            if (_input.MouseInside && !_input.IsDragging && !_input.MouseOverUi)
            {
                _hoverIndex = BodyPicker.Pick(_projector, _relativePositions, _radii, _pickable, _input.MouseX, _input.MouseY);
            }

            if (_input.Clicked)
            {
                int picked = BodyPicker.Pick(_projector, _relativePositions, _radii, _pickable, _input.ClickX, _input.ClickY);

                if (_input.DoubleClicked)
                {
                    // The camera has already started gliding after the first click, so the body may have moved on the
                    // screen; fall back to what the first click picked.
                    int target = picked >= 0 ? picked : _lastClickPick;
                    if (target >= 0) SelectBody(target, true);
                    _lastClickPick = -1;
                }
                else
                {
                    if (picked >= 0) SelectBody(picked, false);
                    _lastClickPick = picked;
                }
            }
        }

        // ------------------------------------------------------------------ camera

        /// <summary>
        /// Selects a body and makes the camera glide to it. With <paramref name="frame"/> the camera also zooms to the
        /// body's framing distance; without it the current zoom is kept (only limited so the camera cannot end up inside the body).
        /// </summary>
        private void SelectBody(int index, bool frame)
        {
            if (index < 0 || index >= _navigator.Count) return;

            CelestialBody body = _navigator.GetBody(index);
            if (!_isolation.IsVisible(body)) return;

            double min = FocusFraming.MinDistance(body, _scale);
            double goal = frame ? FocusFraming.GoalDistance(body, _scale, _system) : Math.Max(_rig.GoalDistance, min);

            _rig.FocusOn(index, goal, min, FocusFraming.MaxCameraDistance);
            _secondsSinceOverlayRefresh = double.MaxValue;
        }

        /// <summary>Back to the whole solar system: the Sun in the middle, default viewing angle, nothing isolated.</summary>
        private void ResetView(bool animate)
        {
            CelestialBody sun = _system.World.Bodies[0];
            double min = FocusFraming.MinDistance(sun, _scale);

            _rig.FocusOn(0, FocusFraming.OverviewDistance, min, FocusFraming.MaxCameraDistance, resetOrientation: true);
            if (!animate)
            {
                // First frame: start at the destination instead of gliding to it.
                for (int i = 0; i < 200; i++) _rig.Update(0.1, _planets.GetRenderPosition(0));
            }

            ApplyRigToCamera();
        }

        private void ApplyRigToCamera()
        {
            _camera.MinDistance = (float)_rig.MinDistance;
            _camera.MaxDistance = (float)_rig.MaxDistance;
            _camera.Yaw = (float)_rig.Yaw;
            _camera.Pitch = (float)_rig.Pitch;
            _camera.Distance = (float)_rig.Distance;
            _camera.Target = _rig.Target;
        }

        /// <summary>Uses the size of the back buffer actually being drawn to, which is what the 2D text is positioned in too.</summary>
        private void UpdateAspectRatio()
        {
            Viewport viewport = GraphicsDevice.Viewport;
            if (viewport.Height > 0)
            {
                _camera.AspectRatio = viewport.Width / (float)viewport.Height;
            }
        }

        // ------------------------------------------------------------------ text

        /// <summary>
        /// Rebuilds the text shown on screen: the status lines, the selection and camera mode, messages, the key help, the
        /// scale notice and the information panel's content. Lines are wrapped to the room that is left of the information panel.
        /// </summary>
        private void RefreshOverlay(Viewport viewport)
        {
            if (viewport.Width < 1 || viewport.Height < 1) return;

            int scale = TextRenderer.ScaleFor(viewport.Height);
            int cell = BitmapFont.CellWidth * scale;
            int margin = 8 * scale;
            int rightLimit = _showInfo ? _infoBounds.X : viewport.Width;
            int maxChars = Math.Max(20, (rightLimit - 2 * margin) / cell);

            CelestialBody focus = _system.World.Bodies[_rig.FocusIndex];
            var lines = new List<HudLine>(24);

            foreach (string line in HudText.StatusLines(_controller))
            {
                AddWrapped(lines, line, OverlayColor, maxChars);
            }

            string selected = "SELECTED " + focus.Name;
            if (_isolation.IsActive)
            {
                selected += "   (ONLY " + _isolation.Isolated.Name + " SYSTEM SHOWN)";
            }

            AddWrapped(lines, selected, AccentColor, maxChars);
            AddWrapped(lines, CameraModeText(focus), OverlayColor, maxChars);

            if (_message != null)
            {
                AddWrapped(lines, _message, _messageIsError ? ErrorColor : AccentColor, maxChars);
            }

            if (_controller.ErrorMessage != null)
            {
                AddWrapped(lines, "STOPPED: " + _controller.ErrorMessage + "  Press Reset or Restart.", ErrorColor, maxChars);
            }

            if (_showHelp)
            {
                lines.Add(new HudLine { Text = string.Empty, Color = HelpColor });
                for (int i = 0; i < HelpText.Length; i++)
                {
                    AddWrapped(lines, HelpText[i], HelpColor, maxChars);
                }
            }

            _hudLines = lines.ToArray();

            // Scale notice (how the picture differs from reality), wrapped.
            var notice = new List<string>(8);
            foreach (string line in ScaleNotice.Lines(focus, _scale))
            {
                notice.AddRange(TextWrap.Wrap(line, maxChars));
            }

            _noticeLines = notice.ToArray();

            // Information panel content.
            Trail trail = _recorder.GetTrail(focus);
            _info = BodyInfoBuilder.Build(_system, focus, trail != null ? OrbitReport.Create(trail) : (OrbitReport?)null);
            _infoBounds = InfoPanelLayout.Bounds(viewport.Width, viewport.Height, scale, _info.Rows.Count);
        }

        private static void AddWrapped(List<HudLine> lines, string text, Color color, int maxChars)
        {
            foreach (string part in TextWrap.Wrap(text, maxChars))
            {
                lines.Add(new HudLine { Text = part, Color = color });
            }
        }

        private string CameraModeText(CelestialBody focus)
        {
            if (_rig.Pan.Length > 1e-6)
            {
                return "CAMERA free (panned); F centres on " + focus.Name;
            }

            if (focus is Moon moon)
            {
                return "CAMERA tracking moon " + moon.Name + " of " + moon.ParentPlanet.Name + "; P = back to " + moon.ParentPlanet.Name;
            }

            string text = "CAMERA centred on " + focus.Name;
            if (focus is Planet planet && planet.MoonCount > 0)
            {
                text += "; M = track a moon";
            }

            return text;
        }

        private void FillPanelState()
        {
            _panelState.Controller = _controller;
            _panelState.IsTyping = _typing;
            _panelState.TypedText = _typing ? _editor.Text : string.Empty; // the text is copied only while typing
            _panelState.CursorVisible = _cursorOn;
            _panelState.OrbitsOn = _orbits.ShowTrails || _orbits.ShowOrbits;
            _panelState.MoonNamesOn = _labels.ShowMoonLabels;
            _panelState.PlanetNamesOn = _labels.ShowPlanetLabels;
            _panelState.VelocityOn = _orbits.ShowVelocity;
            _panelState.ForceOn = _orbits.ShowGravity;
            _panelState.InfoOn = _showInfo;
            _panelState.Hover = _input.MouseInside && _layout != null ? _layout.HitTest(_input.MouseX, _input.MouseY) : ControlId.None;
        }

        private void DrawHoverTooltip(int scale)
        {
            if (_hoverIndex < 0 || _hoverIndex == _rig.FocusIndex || !_input.MouseInside || _input.MouseOverUi) return;

            CelestialBody body = _system.World.Bodies[_hoverIndex];
            string text = body.Name;
            if (body is Moon moon) text += "  (moon of " + moon.ParentPlanet.Name + ")";
            text += "  - click to select";

            int lineHeight = BitmapFont.LineHeight(scale);
            int width = BitmapFont.MeasureWidth(text, scale);
            int x = _input.MouseX + 14 * scale;
            int y = _input.MouseY + 10 * scale;
            _text.FillRect(x - 3 * scale, y - 2 * scale, width + 6 * scale, lineHeight + 4 * scale, Color.Black * 0.6f);
            _text.DrawText(text, x, y, OverlayColor, scale, shadow: false);
        }

        /// <summary>The status lines, selection, camera mode, messages and key help, top left.</summary>
        private void DrawHud(Viewport viewport, int scale)
        {
            if (viewport.Width < 1 || viewport.Height < 1) return;

            int margin = 8 * scale;
            int lineHeight = BitmapFont.LineHeight(scale);

            int widest = 0;
            for (int i = 0; i < _hudLines.Length; i++)
            {
                widest = Math.Max(widest, BitmapFont.MeasureWidth(_hudLines[i].Text, scale));
            }

            _text.FillRect(margin / 2, margin / 2, widest + margin, _hudLines.Length * lineHeight + margin, Color.Black * 0.55f);
            for (int i = 0; i < _hudLines.Length; i++)
            {
                _text.DrawText(_hudLines[i].Text, margin, margin + i * lineHeight, _hudLines[i].Color, scale);
            }
        }

        /// <summary>How the picture differs from reality for the selected body, bottom left, just above the control panel.</summary>
        private void DrawScaleNotice(Viewport viewport, int scale)
        {
            if (_noticeLines.Length == 0) return;

            int margin = 8 * scale;
            int lineHeight = BitmapFont.LineHeight(scale);
            int bottom = _showControls && _layout != null ? _layout.Panel.Y - margin / 2 : viewport.Height - margin;

            int widest = 0;
            for (int i = 0; i < _noticeLines.Length; i++)
            {
                widest = Math.Max(widest, BitmapFont.MeasureWidth(_noticeLines[i], scale));
            }

            int top = bottom - _noticeLines.Length * lineHeight;
            _text.FillRect(margin / 2, top - margin / 2, widest + margin, _noticeLines.Length * lineHeight + margin, Color.Black * 0.55f);
            for (int i = 0; i < _noticeLines.Length; i++)
            {
                _text.DrawText(_noticeLines[i], margin, top + i * lineHeight, HelpColor, scale);
            }
        }

        private void ReportFrameRate()
        {
            _frameCounter++;
            double seconds = _fpsClock.Elapsed.TotalSeconds;
            if (seconds >= 0.5)
            {
                double fps = _frameCounter / seconds;
                Window.Title = string.Format(CultureInfo.InvariantCulture, "Solar System Simulator - Stage 9 | {0:F0} FPS", fps);
                _frameCounter = 0;
                _fpsClock.Restart();
            }
        }
    }
}
