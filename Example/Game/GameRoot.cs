using System;
using System.Collections.Generic;
using Apos.Input;
using Apos.Shapes;
using Apos.Tablet;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace GameProject {
    public class GameRoot : Game {
        /// <param name="openTablet">Opens the tablet from `Window.Handle`. Each platform has its own
        /// way to do it, in its Program.cs.</param>
        public GameRoot(Func<nint, TabletApi, ITablet?> openTablet) {
            _openTablet = openTablet;
            _graphics = new GraphicsDeviceManager(this) {
                GraphicsProfile = GraphicsProfile.HiDef,
                PreferredBackBufferWidth = 1200,
                PreferredBackBufferHeight = 800
            };
            IsMouseVisible = true;
            Window.AllowUserResizing = true;
            Window.Title = "Apos.Tablet";
            Content.RootDirectory = "Content";
        }

        /// <summary>How many pixels there are in one unit of the tablet's positions.</summary>
        public Func<float> PixelScale { get; init; } = () => 1f;

        protected override void LoadContent() {
            _sb = new ShapeBatch(GraphicsDevice);
            using var ttf = TitleContainer.OpenStream($"{Content.RootDirectory}/source-code-pro-medium.ttf");
            _font = new ShapeFont(ttf);

            InputHelper.Setup(this);

            _log = new TabletLog();
            OpenTablet(TabletApi.Auto);
        }

        protected override void UnloadContent() {
            _tablet?.Dispose();
            _log.Dispose();
        }

        protected override void Update(GameTime gameTime) {
            InputHelper.UpdateSetup(gameTime);

            if (!OperatingSystem.IsBrowser() && _quit.Pressed()) Exit();
            if (_clear.Pressed()) _lines.Clear();
            if (OperatingSystem.IsWindows()) {
                if (_auto.Pressed()) OpenTablet(TabletApi.Auto);
                if (_wintab.Pressed()) OpenTablet(TabletApi.Wintab);
                if (_windowsInk.Pressed()) OpenTablet(TabletApi.WindowsInk);
            }

            _scale = PixelScale();
            _mouse = InputHelper.NewMouse.Position.ToVector2();

            if (_tablet is not null) {
                _tablet.Update();
                LogTablet(_tablet, gameTime.TotalGameTime.TotalMilliseconds);
                CountReadings(_tablet, gameTime.TotalGameTime.TotalMilliseconds);
                AddPenLines(_tablet);
            }
            AddMouseLines();
            if (_lines.Count > MaxLines) _lines.RemoveRange(0, MaxLines / 4);

            InputHelper.UpdateCleanup();
            base.Update(gameTime);
        }

        protected override void Draw(GameTime gameTime) {
            GraphicsDevice.Clear(_background);

            _sb.Begin();
            foreach (Line line in _lines) _sb.FillLine(line.A, line.B, line.Radius, line.Color);

            _sb.BorderCircle(_mouse, 9f * _scale, _gray, 1.5f * _scale);
            if (_tablet is { IsConnected: true }) {
                TabletPacket state = _tablet.State;
                Vector2 pen = new Vector2(state.X, state.Y) * _scale;
                _sb.FillCircle(pen, 3f * _scale, state.IsEraser ? _red : _blue);
                _sb.FillLine(pen, pen + new Vector2(state.TiltX, state.TiltY) * _scale, 1f * _scale, _blue);
            }
            DrawInfo();
            _sb.End();

            base.Draw(gameTime);
        }

        private void OpenTablet(TabletApi api) {
            _tablet?.Dispose();
            _tablet = _openTablet(Window.Handle, api);

            _requestedApi = api;
            _status = "";
            _lastPen = null;
            _log.Write($"Asked for {api}, got {_tablet?.Api.ToString() ?? "nothing"}");
        }

        private void AddPenLines(ITablet tablet) {
            foreach (TabletPacket packet in tablet.Packets) {
                if (packet.Pressure == 0f) {
                    _lastPen = null;
                    continue;
                }

                Vector2 position = new Vector2(packet.X, packet.Y) * _scale;
                Vector2 start = _lastPen ?? position;
                float radius = packet.Pressure * 12f * _scale;

                if (packet.IsEraser) _lines.Add(new Line(start, position, radius * 3f, _background));
                else _lines.Add(new Line(start, position, radius, _white));

                _lastPen = position;
            }
        }

        private void AddMouseLines() {
            bool wasDrawing = _isMouseDrawing;

            if (_draw.Pressed()) {
                _isMouseDrawing = true;
                _lastMouse = _mouse;
            }
            // The system also clicks with the mouse when the pen touches.
            if (_draw.Released() || IsPenClicking()) _isMouseDrawing = false;

            if (!_isMouseDrawing) return;

            if (!wasDrawing) _log.Write("The mouse draws");
            _lines.Add(new Line(_lastMouse, _mouse, 4f * _scale, _gray));
            _lastMouse = _mouse;
        }

        private bool IsPenClicking() {
            if (_tablet is null) return false;

            // On macOS, a side button can click while the pen hovers.
            if (_tablet.Api == TabletApi.AppKit && _tablet.State.Buttons != TabletButtons.None) return true;

            // A quick tap can start and end in the same frame, so the state alone would miss it.
            foreach (TabletPacket packet in _tablet.Packets) {
                if (packet.Buttons.HasFlag(TabletButtons.Tip)) return true;
            }
            return _tablet.State.Buttons.HasFlag(TabletButtons.Tip);
        }

        private void LogTablet(ITablet tablet, double time) {
            string status = $"{tablet.Api}, {tablet.Name}, {(tablet.IsConnected ? "connected" : "not connected")}";
            if (status != _status) {
                _status = status;
                _log.Write(status);
            }

            foreach (TabletPacket packet in tablet.Packets) _log.Write(time, packet);
        }

        private void CountReadings(ITablet tablet, double time) {
            _readings += tablet.Packets.Length;
            if (time - _readingsStart < 1000.0) return;

            _readingsPerSecond = _readings;
            _readings = 0;
            _readingsStart = time;
        }

        private void DrawInfo() {
            _rowY = 16f;
            if (_tablet is null) {
                DrawRow("Tablet", $"{_requestedApi} isn't available");
            } else {
                TabletPacket state = _tablet.State;
                DrawRow("API", $"{_tablet.Api}{(_requestedApi == TabletApi.Auto ? " (auto)" : "")}");
                DrawRow("Name", _tablet.Name);
                DrawRow("Connected", _tablet.IsConnected ? "Yes" : "No, bring the pen over the window");
                DrawRow("Position", FormattableString.Invariant($"{state.X:0.0}, {state.Y:0.0}"));
                DrawRow("Pressure", FormattableString.Invariant($"{state.Pressure:0.000}"));
                DrawRow("Tilt", FormattableString.Invariant($"{state.TiltX:0}, {state.TiltY:0}"));
                DrawRow("Buttons", state.Buttons.ToString());
                DrawRow("Eraser", state.IsEraser ? "Yes" : "No");
                DrawRow("Readings", $"{_readingsPerSecond} per second");
            }

            _rowY += 12f;
            DrawRow("White", "Drawn by the pen");
            DrawRow("Gray", "Drawn by the mouse");
            DrawRow("C", "Clear");
            if (OperatingSystem.IsWindows()) DrawRow("1 2 3", "Auto, Wintab, Windows Ink");
            if (_log.Path is not null) {
                _rowY += 12f;
                DrawRow("Log", _log.Path);
            }
        }

        private void DrawRow(string label, string value) {
            _sb.DrawString(_font, label, new Vector2(16f, _rowY) * _scale, 15f * _scale, _gray);
            _sb.DrawString(_font, value, new Vector2(116f, _rowY) * _scale, 15f * _scale, _white);
            _rowY += 21f;
        }

        private readonly record struct Line(Vector2 A, Vector2 B, float Radius, Color Color);

        private readonly GraphicsDeviceManager _graphics;
        private ShapeBatch _sb = null!;
        private ShapeFont _font = null!;
        private TabletLog _log = null!;

        private readonly Func<nint, TabletApi, ITablet?> _openTablet;
        private ITablet? _tablet;
        private TabletApi _requestedApi;
        private string _status = "";

        private readonly List<Line> _lines = [];
        private Vector2? _lastPen;
        private bool _isMouseDrawing;
        private Vector2 _mouse;
        private Vector2 _lastMouse;
        private float _scale = 1f;

        private int _readings;
        private int _readingsPerSecond;
        private double _readingsStart;
        private float _rowY;

        private readonly ICondition _draw = new MouseCondition(MouseButton.LeftButton);
        private readonly ICondition _quit = new KeyboardCondition(Keys.Escape);
        private readonly ICondition _clear = new KeyboardCondition(Keys.C);
        private readonly ICondition _auto = new KeyboardCondition(Keys.D1);
        private readonly ICondition _wintab = new KeyboardCondition(Keys.D2);
        private readonly ICondition _windowsInk = new KeyboardCondition(Keys.D3);

        private static readonly Color _background = new(30, 30, 30);
        private static readonly Color _white = new(240, 240, 240);
        private static readonly Color _gray = new(140, 140, 140);
        private static readonly Color _blue = new(96, 165, 250);
        private static readonly Color _red = new(248, 113, 113);

        private const int MaxLines = 40000;
    }
}
