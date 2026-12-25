// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using System.Text;
using Content.Shared.DeadSpace.Gizmo.Components;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Client.Input;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Gizmo.UI;

public sealed class GizmoAntivirusWindow : DefaultWindow
{
    private readonly Action _won;
    private bool _done;

    public GizmoAntivirusWindow(GizmoDiskKind virus, Action won)
    {
        _won = won;
        Title = Loc.GetString("gizmo-antivirus-title");
        MinSize = SetSize = new Vector2(480, 360);

        Control game = virus switch
        {
            GizmoDiskKind.VirusGlitch => new GlitchGame(Finish),
            GizmoDiskKind.VirusAdware => new AdwareGame(Finish),
            _ => new SpiderGame(Finish),
        };
        Contents.AddChild(game);
    }

    private void Finish()
    {
        if (_done)
            return;
        _done = true;
        _won();
        Close();
    }

    private sealed class SpiderGame : LayoutContainer
    {
        private readonly Action _won;
        private readonly Random _rng = new();
        private readonly Button _bug;
        private readonly Label _info;
        private Vector2 _pos = new(80, 80);
        private Vector2 _vel = new(90, 40);
        private int _left = 4;

        public SpiderGame(Action won)
        {
            _won = won;
            VerticalExpand = true;
            HorizontalExpand = true;
            _info = new Label
            {
                Text = Loc.GetString("gizmo-antivirus-spider", ("left", _left)),
                Margin = new Thickness(8),
            };
            AddChild(_info);
            _bug = new Button { Text = Loc.GetString("gizmo-antivirus-spider-bug"), MinSize = new Vector2(64, 36) };
            _bug.OnPressed += _ =>
            {
                _left--;
                _info.Text = Loc.GetString("gizmo-antivirus-spider", ("left", _left));
                _vel = new Vector2((_rng.NextSingle() - 0.5f) * 280f, (_rng.NextSingle() - 0.5f) * 220f);
                if (_left <= 0)
                    _won();
            };
            AddChild(_bug);
        }

        protected override void FrameUpdate(FrameEventArgs args)
        {
            base.FrameUpdate(args);
            if (Size.X < 80)
                return;
            _pos += _vel * args.DeltaSeconds;
            if (_pos.X < 8 || _pos.X > Size.X - 72)
                _vel.X = -_vel.X;
            if (_pos.Y < 28 || _pos.Y > Size.Y - 44)
                _vel.Y = -_vel.Y;
            _pos = Vector2.Clamp(_pos, new Vector2(8, 28), new Vector2(Size.X - 72, Size.Y - 44));
            LayoutContainer.SetPosition(_bug, _pos);
        }
    }

    private sealed class GlitchGame : BoxContainer
    {
        private static readonly string[] Words = ["КАНАЛ", "ПИТАНИЕ", "СИГНАЛ"];
        private const string Junk = "#$%&@!?01ЖЩЫЪ";

        private readonly Action _won;
        private readonly Random _rng = new();
        private readonly Label _info;
        private readonly BoxContainer _buttons;
        private int _round;

        public GlitchGame(Action won)
        {
            _won = won;
            Orientation = LayoutOrientation.Vertical;
            Margin = new Thickness(12);
            SeparationOverride = 8;
            _info = new Label { Text = Loc.GetString("gizmo-antivirus-glitch") };
            AddChild(_info);
            _buttons = new BoxContainer { Orientation = LayoutOrientation.Vertical, SeparationOverride = 6 };
            AddChild(_buttons);
            Deal();
        }

        private void Deal()
        {
            _buttons.RemoveAllChildren();
            if (_round >= Words.Length)
            {
                _won();
                return;
            }

            var word = Words[_round];
            var choices = new List<string> { word, Scramble(word), Scramble(word) };
            for (var i = choices.Count - 1; i > 0; i--)
            {
                var j = _rng.Next(i + 1);
                (choices[i], choices[j]) = (choices[j], choices[i]);
            }

            foreach (var choice in choices)
            {
                var button = new Button { Text = choice, MinWidth = 220 };
                var captured = choice;
                button.OnPressed += _ =>
                {
                    if (captured != word)
                    {
                        Deal();
                        return;
                    }

                    _round++;
                    Deal();
                };
                _buttons.AddChild(button);
            }
        }

        private string Scramble(string word)
        {
            var builder = new StringBuilder(word);
            for (var i = 0; i < builder.Length; i++)
            {
                if (_rng.NextDouble() < 0.55)
                    builder[i] = Junk[_rng.Next(Junk.Length)];
            }

            return builder.ToString() == word ? Junk[..word.Length] : builder.ToString();
        }
    }

    private sealed class AdwareGame : LayoutContainer
    {
        private readonly Action _won;
        private readonly Random _rng = new();
        private readonly IInputManager _input;
        private readonly Label _info;
        private readonly PanelContainer _popup;
        private readonly Button _close;
        private int _left = 3;
        private float _settle = 0.55f;

        public AdwareGame(Action won)
        {
            _won = won;
            _input = IoCManager.Resolve<IInputManager>();
            VerticalExpand = true;
            HorizontalExpand = true;
            _info = new Label
            {
                Text = Loc.GetString("gizmo-antivirus-adware", ("left", _left)),
                Margin = new Thickness(8),
            };
            AddChild(_info);

            _popup = new PanelContainer
            {
                PanelOverride = new StyleBoxFlat
                {
                    BackgroundColor = Color.FromHex("#f2f2f2"),
                    BorderColor = Color.FromHex("#b30000"),
                    BorderThickness = new Thickness(2),
                },
                MouseFilter = MouseFilterMode.Stop,
                MinSize = new Vector2(240, 90),
            };
            var box = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical };
            var bar = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Horizontal };
            bar.AddChild(new Label
            {
                Text = Loc.GetString("gizmo-adware-ransom-title"),
                FontColorOverride = Color.White,
                HorizontalExpand = true,
                Margin = new Thickness(4, 0),
            });
            _close = new Button { Text = "✕", MinWidth = 28 };
            _close.OnPressed += _ =>
            {
                _left--;
                _info.Text = Loc.GetString("gizmo-antivirus-adware", ("left", _left));
                if (_left <= 0)
                {
                    _won();
                    return;
                }

                Jump();
            };
            bar.AddChild(_close);
            var title = new PanelContainer { PanelOverride = new StyleBoxFlat(Color.FromHex("#b30000")) };
            title.AddChild(bar);
            box.AddChild(title);
            box.AddChild(new Label
            {
                Text = Loc.GetString("gizmo-antivirus-adware-text"),
                FontColorOverride = Color.Black,
                Margin = new Thickness(6),
            });
            _popup.AddChild(box);
            AddChild(_popup);
            LayoutContainer.SetPosition(_popup, new Vector2(80, 70));
        }

        protected override void FrameUpdate(FrameEventArgs args)
        {
            base.FrameUpdate(args);
            _settle = MathF.Max(0f, _settle - args.DeltaSeconds);
            if (_settle > 0 || _left <= 0)
                return;

            var mouse = _input.MouseScreenPosition;
            if (!mouse.IsValid)
                return;

            var center = _close.GlobalPixelPosition + _close.PixelSize / 2f;
            if ((mouse.Position - center).Length() < 54f)
                Jump();
        }

        private void Jump()
        {
            var x = 8f + _rng.NextSingle() * MathF.Max(20f, Size.X - 260f);
            var y = 32f + _rng.NextSingle() * MathF.Max(20f, Size.Y - 140f);
            LayoutContainer.SetPosition(_popup, new Vector2(x, y));
            _settle = 0.45f;
        }
    }
}
