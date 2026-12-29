// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.DeadSpace.Gizmo.Arcade;
using Content.Client.DeadSpace.PdaArcade;
using Content.Shared.DeadSpace.Gizmo.Arcade;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Shared.Input;
using Robust.Shared.Maths;
using Key = Robust.Client.Input.Keyboard.Key;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed partial class GizmoGameBoard
{
    public EntityUid Panel;
    public bool ArcadeActive => _arcadeState != null;
    private GizmoArcadeFrame? _arcadeState;
    private GizmoArcadeGame? _localGame;
    private GizmoArcadeTexture? _arcadeScreen;
    private readonly HashSet<string> _arcadePressed = new();
    private bool _map;
    private bool _letters;
    private bool _mapKey;
    private bool _modeKey;

    private bool CaptureArcade(GUIBoundKeyEventArgs args)
    {
        if (args.Function == EngineKeyFunctions.UIClick || _arcadeState?.Top != null && args.Function == EngineKeyFunctions.UIRightClick)
            GrabKeyboardFocus();
        if (!HasKeyboardFocus())
            return false;
        args.Handle();
        return true;
    }

    protected override void ExitedTree()
    {
        _arcadeScreen?.Dispose();
        _arcadeScreen = null;
        base.ExitedTree();
    }

    private void UpdateArcade(float dt)
    {
        if (HasKeyboardFocus())
        {
            var input = IoCManager.Resolve<IInputManager>();
            bool Down(Key key) => input.IsKeyDown(key);
            void Send(string key, bool pressed)
            {
                if (pressed)
                {
                    if (!_held.Add(key))
                        return;
                    if (_localGame != null)
                        _arcadePressed.Add(key);
                }
                else if (!_held.Remove(key))
                    return;
                Controller?.Invoke(key, pressed);
            }
            var top = _arcadeState?.Top != null;
            if (top)
            {
                _map = false;
                TopPointer(input);
                Send("rotate", Down(Key.R));
            }
            if (!top && Down(Key.M) && !_mapKey)
                _map ^= true;
            if (Down(Key.V) && !_modeKey)
                _letters ^= true;
            Send("letters", Down(Key.V));
            _mapKey = Down(Key.M);
            _modeKey = Down(Key.V);
            Send("up", Down(Key.W) || Down(Key.Up));
            Send("down", Down(Key.S) || Down(Key.Down));
            Send("left", Down(Key.Left));
            Send("right", Down(Key.Right));
            Send("sl", Down(Key.A));
            Send("sr", Down(Key.D));
            Send("run", Down(Key.Shift));
            var inWorld = HasPoint(UserInterfaceManager.MousePositionScaled.Position - GlobalPosition) &&
                (_pane == null || !new UIBox2(_pane.GlobalPosition, _pane.GlobalPosition + _pane.Size).Contains(UserInterfaceManager.MousePositionScaled.Position));
            Send("act", Down(Key.Space) || !top && inWorld && Down(Key.MouseLeft));
            Send("use", Down(Key.E) || !top && inWorld && Down(Key.MouseRight));
            Send("pause", Down(Key.P));
            Send("torch", Down(Key.F));
            Send("inventory", Down(Key.Q));
            Send("consume", Down(Key.X));
            Send("gun1", Down(Key.Num1));
            Send("gun2", Down(Key.Num2));
            Send("gun3", Down(Key.Num3));
            Send("gun4", Down(Key.Num4));
            Send("gun5", Down(Key.Num5));
        }
        if (_localGame == null || _paused || _localGame.Ended || !HasKeyboardFocus())
            return;
        _tick += dt;
        if (_tick < 0.1f)
            return;
        _tick = MathF.Min(0.1f, _tick - 0.1f);
        foreach (var key in _held)
        {
            if (key is not ("use" or "pause" or "letters" or "torch" or "inventory" or "consume"))
                _arcadePressed.Add(key);
        }
        _localGame.Advance(_arcadePressed);
        if (_localGame.Save is { } save && _localCheckpoint != save)
        {
            _localCheckpoint = save;
            RefreshCampaign();
        }
        _arcadePressed.Clear();
        _arcadeState = _localGame.Snapshot();
    }

    public string InspectScenario() => _localGame?.Inspect() ?? Loc.GetString("gizmo-studio-no-game");

    public Control WithCampaignControls()
    {
        var root = new Robust.Client.UserInterface.Controls.BoxContainer
        {
            Orientation = Robust.Client.UserInterface.Controls.BoxContainer.LayoutOrientation.Vertical,
            VerticalExpand = true,
            HorizontalExpand = true,
        };
        var buttons = new Robust.Client.UserInterface.Controls.BoxContainer();
        var restart = new Robust.Client.UserInterface.Controls.Button { Text = Loc.GetString("gizmo-work-newgame") };
        var resume = new Robust.Client.UserInterface.Controls.Button { Text = Loc.GetString("gizmo-work-continue") };
        buttons.AddChild(restart);
        buttons.AddChild(resume);
        root.AddChild(buttons);
        root.AddChild(this);
        _campaignButtons = buttons;
        _continueButton = resume;
        restart.OnPressed += _ => RestartLocal(false);
        resume.OnPressed += _ => RestartLocal(true);
        RefreshCampaign();
        return root;
    }

    private Control? _campaignButtons;
    private Robust.Client.UserInterface.Controls.Button? _continueButton;
    private GizmoArcadeGame.Checkpoint? _localCheckpoint;

    private void RefreshCampaign()
    {
        if (_campaignButtons == null || _continueButton == null)
            return;
        _campaignButtons.Visible = _localGame != null && GizmoArcadeLevel.Editable(_running);
        _continueButton.Disabled = _localCheckpoint == null;
    }

    private void RestartLocal(bool resume)
    {
        if (_localGame == null || resume && _localCheckpoint == null)
            return;
        var checkpoint = _localCheckpoint;
        if (Play(_running) != "")
            return;
        _localCheckpoint = checkpoint;
        if (resume)
        {
            _localGame = checkpoint!.Resume(_localGame.Level);
            _arcadeState = _localGame.Snapshot();
        }
        RefreshCampaign();
    }

    public bool TestAt(int x, int y)
    {
        if (_localGame == null || !_localGame.TestAt(x, y))
            return false;
        _arcadeState = _localGame.Snapshot();
        return true;
    }

    private void DrawArcade(DrawingHandleScreen h, GizmoArcadeFrame f)
    {
        if (_arcadeScreen?.Level.Stage != f.Stage || _arcadeScreen.Level.Map != f.Map || _arcadeScreen.Revision != f.Revision)
        {
            _arcadeScreen?.Dispose();
            _arcadeScreen = IoCManager.Resolve<GizmoArcadeGraphics>()
                .Create(Panel, f, false, _localGame?.Level);
            if (_arcadeScreen == null)
                return;
        }
        var w = PixelSize.X;
        var height = PixelSize.Y;
        var tiny = w < 490 || height < 300;
        var font = PdaArcadeArt.Font(tiny || w < 750 ? 9 : 12);
        var line = font.GetLineHeight(1) + 2;
        var dock = _hud?.Layout.Dock;
        var custom = dock is "top" or "bottom" or "full";
        var bar = custom ? _pane?.PixelSize.Y ?? 0 : (tiny ? 2 : 3) * line + 4;
        if (height <= bar || w < 16)
            return;
        var span = MathF.Min(w, (height - bar) * 16f / 9);
        var mid = (height - bar) / 2f + (dock == "top" ? bar : 0);
        var screen = new UIBox2((w - span) / 2, mid - span * 9 / 32, (w + span) / 2, mid + span * 9 / 32);
        var accent = Color.FromHex("#ffbc70");
        if (f.Top != null)
        {
            _topRect = screen;
            h.DrawTextureRect(_arcadeScreen.Update(f, _letters), screen);
            DrawBoardCursor(h, f.Top, _arcadeScreen.Level.Top!);
        }
        else if (!_map)
        {
            h.DrawTextureRect(_arcadeScreen.Update(f, _letters), screen);
            var point = _arcadeScreen.Level.SideView ? new Vector2(-50) : new Vector2(w / 2f, mid);
            var aim = (f.Effect & 16) != 0 ? Color.Red : Color.White;
            h.DrawLine(point - Vector2.UnitX * 4, point + Vector2.UnitX * 4, aim);
            h.DrawLine(point - Vector2.UnitY * 4, point + Vector2.UnitY * 4, aim);
            if ((f.Effect & 2) != 0)
                h.DrawRect(screen, new Color(1f, 0f, 0f, 0.16f));
        }
        else
            DrawArcadeMap(h, _arcadeScreen.Level, f, height - bar);

        if (!custom && f.Top is { } board)
        {
            h.DrawString(font, new Vector2(5, height - bar), BoardStatus(board, _arcadeScreen.Level.Top!), accent);
            h.DrawString(font, new Vector2(5, height - bar + line), f.Scenario?.Message is { Length: > 0 } note
                ? note : Loc.GetString(_arcadeScreen.Level.Top!.Squad ? "gizmo-top-squadkeys" : "gizmo-top-keys"), Color.LightBlue);
        }
        else if (!custom)
        {
            var sideView = _arcadeScreen.Level.SideView;
            var status = Loc.GetString("gizmo-arcade-health", ("hp", f.Health), ("armor", f.Armor), ("ammo", f.Ammo));
            if (sideView)
                status += "   " + Loc.GetString("gizmo-side-score", ("score", f.Score));
            else if (!tiny)
            {
                var tool = Loc.GetString("gizmo-arcade-gun-" + f.Weapon);
                status += $"   {tool}   K {f.Kills}/{_arcadeScreen.Level.Enemies}   S {f.Secrets}/{_arcadeScreen.Level.Secrets}";
            }
            h.DrawString(font, new Vector2(5, height - bar), status, accent);
            var desc = f.Hint > 0 ? "gizmo-arcade-hint-" + f.Hint :
                sideView ? "gizmo-side-goal" :
                f.Map == GizmoArcadeMap.Castle ? "gizmo-arcade-lift" : "gizmo-arcade-switch";
            var message = f.Scenario?.Message;
            var hint = string.IsNullOrEmpty(message) ? Loc.GetString(desc) : message;
            if (f.Scenario is { Bag.Length: > 0 } scene)
                hint = scene.Bag + "  " + hint;
            h.DrawString(font, new Vector2(5, height - bar + line), hint, Color.White);
            if (!tiny)
            {
                var controls = Loc.GetString(sideView ? "gizmo-side-keys" : f.Scenario != null ? "gizmo-studio-keys" : "gizmo-arcade-keys");
                h.DrawString(font, new Vector2(5, height - bar + line * 2), controls, Color.LightBlue);
            }
        }
        if (f.Status > 0)
        {
            var banner = f.Ending.Length > 0 ? f.Ending : Loc.GetString("gizmo-arcade-status-" + f.Status);
            var pos = MathF.Max(4, (w - h.GetDimensions(font, banner, 1).X) / 2);
            h.DrawRect(new UIBox2(0, mid - line, w, mid + line), Color.Black);
            h.DrawString(font, new Vector2(pos, mid - line / 2f), banner, accent);
        }
    }

    private void DrawArcadeMap(DrawingHandleScreen h, GizmoArcadeLevel level, GizmoArcadeFrame state, float available)
    {
        var dims = level.High - level.Low;
        var scale = MathF.Min((PixelSize.X - 10) / dims.X, (available - 10) / dims.Y);
        var center = new Vector2(PixelSize.X, available) / 2;
        Vector2 Project(Vector2 p) => center + (p - (level.Low + level.High) / 2) * new Vector2(scale, -scale);
        foreach (var e in level.Edges)
        {
            if (e.B != null && e.Action == 0 && MathF.Abs(e.A.Floor - e.B.Floor) < 4)
                continue;
            var col = e.Action switch
            {
                11 => Color.LimeGreen,
                1 when e.B?.Hidden != true => Color.Orange,
                _ => Color.LightSlateGray,
            };
            h.DrawLine(Project(e.Start), Project(e.End), col);
            if (e.Action == 11)
                h.DrawCircle(Project((e.Start + e.End) / 2), 3f, col);
        }
        var font = PdaArcadeArt.Font(10);
        for (var i = 0; i < level.Props.Length; i++)
        {
            var prop = level.Props[i];
            if (prop.Task == "" || (state.Removed[i / 8] & (1 << (i % 8))) != 0)
                continue;
            var pt = Project(prop.Point);
            h.DrawString(font, pt - new Vector2(6, 8), prop.Task, Color.Gold);
        }
        var player = Project(new Vector2(state.X, state.Y));
        h.DrawCircle(player, 4, Color.White);
        h.DrawLine(player, player + new Vector2(MathF.Cos(state.Angle), -MathF.Sin(state.Angle)) * 14, Color.White);
    }
}
