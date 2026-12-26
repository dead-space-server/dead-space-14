// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.Corvax.TTS;
using Content.Client.DeadSpace.Gizmo.UI;
using Content.Shared.DeadSpace.Psychiatry;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.IoC;
using Robust.Shared.Localization;
using Robust.Shared.Maths;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Psychiatry;

public sealed class InkblotBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private InkblotWindow? _window;
    internal InkblotView? View => _window?.View;

    protected override void Open()
    {
        base.Open();
        var card = EntMan.GetComponent<InkblotCardComponent>(Owner);
        _window ??= this.CreateWindow<InkblotWindow>();
        _window.Title = EntMan.GetComponent<MetaDataComponent>(Owner).EntityName;
        _window.SetPlate(card.Plate);
        _window.View.Reaction = reaction => SendMessage(new InkblotReactionMessage(reaction));
        if (card.Speaks)
            _window.View.RequestSpeech = token => SendMessage(new InkblotSpeechRequest(token));
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);
        if (message is InkblotSpeechMessage speech)
            _window?.View.ReceiveSpeech(speech);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _window?.View.StopSpeech();
            _window = null;
        }
    }
}

public sealed class InkblotWindow : GizmoLabWindow
{
    internal readonly InkblotView View = new();

    public InkblotWindow()
    {
        Resizable = false;
        MinSize = SetSize = new Vector2(600, 504);
        Contents.AddChild(View);
    }

    public void SetPlate(string plate) => View.SetPlate(plate);
}

internal sealed class InkblotView : Control
{
    private readonly PsychiatryClientSystem _psychiatry = IoCManager.Resolve<IEntityManager>().System<PsychiatryClientSystem>();
    private readonly IRobustRandom _random = IoCManager.Resolve<IRobustRandom>();
    private const int DriftEnd = 5;
    private const int Reveal = 16;
    private readonly IEntityManager _entities = IoCManager.Resolve<IEntityManager>();
    private VectorFont? _font;
    private float[] _ends = [];

    private RSI.State? _plate;
    private RSI.State? _rounded;
    private RSI.State? _open;
    private VisualResponse _mode;
    private float _remaining;
    private float _spoken;
    private float _duration;
    private string _name = string.Empty;
    private string _line = string.Empty;
    private EntityUid? _voice;
    private int? _request;
    private InkblotSpeechMessage? _pending;
    private bool _asked;

    internal bool ShowingSpeech { get; private set; }
    internal int Frame { get; private set; }
    internal Action<int>? RequestSpeech;
    internal Action<InkblotReaction>? Reaction;

    public void SetPlate(string name)
    {
        if (_name == name)
            return;

        _name = name;
        _plate = IoCManager.Resolve<IResourceCache>()
            .GetResource<RSIResource>("/Textures/_DeadSpace/Psychiatry/inkblots.rsi").RSI[name];
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        Advance(_psychiatry.LocalVisualResponse(false), args.DeltaSeconds);
    }

    internal void Advance(VisualResponse mode, float elapsed)
    {
        if (_plate == null)
            return;

        if (mode != _mode)
        {
            if (_mode == VisualResponse.Fright && Frame > 0)
                Reaction?.Invoke(InkblotReaction.Ended);
            StopSpeech();
            _mode = mode;
            Frame = 0;
            _asked = false;
            _remaining = _random.NextFloat(1.3f, 3.8f);
        }

        if (mode == VisualResponse.Still || mode == VisualResponse.Drift && Frame == DriftEnd)
            return;

        var previous = Frame;
        _remaining -= elapsed;
        while (_remaining <= 0)
        {
            if (++Frame == _plate.DelayCount)
                Frame = Reveal;

            if (mode == VisualResponse.Drift && Frame == DriftEnd)
                break;

            _remaining += _plate.GetDelay(Frame);
        }

        if (previous == 0 && Frame > 0)
            Reaction?.Invoke(InkblotReaction.Motion);
        if (previous < Reveal && Frame >= Reveal)
            Reaction?.Invoke(InkblotReaction.Apparition);

        if (mode != VisualResponse.Fright || Frame == 0)
            return;

        if (!_asked && RequestSpeech != null)
        {
            _asked = true;
            _request = _random.Next();
            RequestSpeech(_request.Value);
        }

        if (Frame >= Reveal && _pending is { } speech)
        {
            _pending = null;
            Speak(speech);
            return;
        }

        if (ShowingSpeech)
        {
            _spoken += elapsed;
            if (_spoken >= Math.Max(3.2f, _duration + 1.35f))
                StopSpeech();
        }
    }

    internal void ReceiveSpeech(InkblotSpeechMessage speech)
    {
        if (_mode != VisualResponse.Fright || _request != speech.Token || speech.Variant is < 1 or > 3)
            return;

        _request = null;
        _pending = speech;
    }

    private void Speak(InkblotSpeechMessage speech)
    {
        var mouths = IoCManager.Resolve<IResourceCache>()
            .GetResource<RSIResource>("/Textures/_DeadSpace/Psychiatry/inkblot_speech.rsi").RSI;
        _rounded = mouths[$"{_name}-1"];
        _open = mouths[$"{_name}-2"];
        var line = Loc.GetString($"inkblot-{_name}-{speech.Variant}");
        ShowingSpeech = true;
        Reaction?.Invoke(InkblotReaction.Whisper);
        _spoken = 0;
        _voice = _entities.System<TTSSystem>().PlayPrivateWhisper(speech.Audio, out _duration);
        if (_duration <= 0)
            _duration = Math.Clamp(line.Length * 0.086f, 2.4f, 4.8f);
        PrepareLine(line);
    }

    internal void StopSpeech()
    {
        if (_voice is { } voice && _entities.EntityExists(voice))
            _entities.QueueDeleteEntity(voice);

        _voice = null;
        _request = null;
        _pending = null;
        ShowingSpeech = false;
    }

    private void PrepareLine(string line)
    {
        if (line.Length > 22)
        {
            var middle = line.Length / 2;
            var before = line.LastIndexOf(' ', middle);
            var after = line.IndexOf(' ', middle);
            var split = after < 0 || before >= 0 && middle - before <= after - middle ? before : after;
            if (split > 0)
                line = line[..split] + "\n" + line[(split + 1)..];
        }

        _line = line;
        _ends = new float[line.Length];
        var total = 0f;
        for (var i = 0; i < line.Length; i++)
        {
            var letter = char.ToLowerInvariant(line[i]);
            total += letter switch
            {
                '.' or '!' or '?' or '…' => 3.9f,
                ',' or '—' => 2.4f,
                ' ' or '\n' => 0.55f,
                'ь' or 'ъ' => 0.15f,
                _ => MouthShape(letter) > 0 ? 1.55f : 0.8f,
            };
            _ends[i] = total;
        }

        for (var i = 0; i < line.Length; i++)
            _ends[i] = _ends[i] / total * _duration;
    }

    private static int MouthShape(char c) => c switch
    {
        'а' or 'я' or 'э' or 'е' or 'a' or 'e' => 2,
        'о' or 'ё' or 'у' or 'ю' or 'ы' or 'и' or 'o' or 'u' or 'i' => 1,
        _ => 0,
    };

    internal int VisibleLetters
    {
        get
        {
            if (!ShowingSpeech)
                return 0;

            var count = 1;
            while (count < _ends.Length && _spoken >= _ends[count - 1])
                count++;
            return count;
        }
    }

    private RSI.State? Mouth()
    {
        if (!ShowingSpeech || _spoken >= _duration)
            return null;

        var index = VisibleLetters - 1;
        var shape = MouthShape(char.ToLowerInvariant(_line[index]));
        if (shape == 0 && _ends[index] - _spoken < 0.034f && index + 1 < _line.Length &&
            char.IsLetter(_line[index]) && MouthShape(char.ToLowerInvariant(_line[index + 1])) != 0)
            shape = 1;

        return shape switch
        {
            2 => _open,
            1 => _rounded,
            _ => null,
        };
    }

    private void DrawBubble(DrawingHandleScreen handle, Vector2 origin, float scale)
    {
        var count = VisibleLetters;
        if (count == 0)
            return;

        _font ??= new VectorFont(IoCManager.Resolve<IResourceCache>()
            .GetResource<FontResource>("/EngineFonts/NotoSans/NotoSans-Regular.ttf"), 13);
        var text = _line.AsSpan(0, count);
        var fontScale = scale / 4f;
        var size = handle.GetDimensions(_font, text, fontScale);
        var bounds = handle.GetDimensions(_font, _line, fontScale);
        var pixel = MathF.Max(1f, MathF.Round(scale / 2f));
        var fullWidth = MathF.Ceiling(bounds.X / pixel) * pixel + 12 * pixel;
        var width = MathF.Max(MathF.Ceiling(fullWidth * 0.6f / pixel) * pixel, MathF.Ceiling(size.X / pixel) * pixel + 12 * pixel);
        var height = MathF.Ceiling((_name == "xvi" ? bounds.Y : size.Y) / pixel) * pixel + 8 * pixel;
        var (lipX, lipY, anchorX, anchorY) = _name switch
        {
            "xi" => (79, 73, 96, 88),
            "xii" => (77, 67, 94, 84),
            "xiii" => (49, 60, 72, 76),
            "xv" => (77, 43, 95, 61),
            _ => (82, 29, 96, 21),
        };

        var phase = Frame - Reveal;
        if (_name == "xii")
        {
            var lift = Math.Clamp(Math.Min((phase - 9) / 10f, (48 - phase) / 9f), 0f, 1f);
            lipX = 73 + (int) MathF.Round(5 * lift);
            lipY = 69 - (int) MathF.Round(6 * lift);
        }
        else if (_name == "xv")
        {
            lipX = 75;
            lipY = phase is >= 17 and <= 42 ? 44 : 41;
        }

        var inverted = _name == "xvi";
        var edge = origin.Y + anchorY * scale;
        var x = MathF.Round(origin.X + anchorX * scale - fullWidth / 2f);
        var y = MathF.Round(inverted ? edge - height : edge);
        x = Math.Clamp(x, origin.X + scale, origin.X + MathF.Max(scale, 143 * scale - width));
        var ink = Color.FromHex("#261822");
        var fill = Color.FromHex("#f4e3c5");

        void Bar(float left, float top, float w, float h, Color color)
        {
            handle.DrawRect(UIBox2.FromDimensions(new Vector2(left, top), new Vector2(w, h)), color);
        }

        void Box(float left, float top, float w, float h, float step, Color color)
        {
            Bar(left + 2 * step, top, w - 4 * step, h, color);
            Bar(left + step, top + step, w - 2 * step, h - 2 * step, color);
            Bar(left, top + 2 * step, w, h - 4 * step, color);
        }

        void Tail(int fromX, int knot)
        {
            var tip = origin.X + fromX * scale;
            var start = origin.Y + lipY * scale;
            var end = Math.Clamp(origin.X + knot * scale, x + 7 * pixel, x + width - 7 * pixel);
            var steps = (int) MathF.Ceiling(MathF.Abs(edge - start) / pixel);
            for (var j = 0; j <= steps; j++)
            {
                var t = (float) j / steps;
                var mid = tip + MathF.Round((end - tip) * t / pixel) * pixel;
                var top = inverted ? edge + (steps - j - 1) * pixel : edge - (steps - j) * pixel;
                var half = MathF.Floor(5 * t) * pixel;
                Bar(mid - half - pixel, top, 2 * half + 2 * pixel, pixel, ink);
                if (half > 0)
                    Bar(mid - half, top, 2 * half, pixel, fill);
            }
        }

        Box(x + pixel, y + pixel * 2, width, height, pixel * 2, Color.FromHex("#432634"));
        Box(x, y, width, height, pixel * 2, ink);
        Box(x + pixel, y + pixel, width - 2 * pixel, height - 2 * pixel, pixel * 2, fill);
        Tail(lipX, _name == "xiii" ? 61 : anchorX - 6);
        if (_name == "xiii")
            Tail(95, 83);

        handle.DrawString(_font, new Vector2(x + 6 * pixel, y + 4 * pixel), text, fontScale, ink);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        if (_plate == null)
            return;

        var mouth = Mouth();
        var texture = (mouth ?? _plate).GetFrame(RsiDirection.South, mouth == null ? Frame : Frame - Reveal);
        var size = new Vector2(texture.Width, texture.Height);
        var scale = Math.Max(1f, MathF.Floor(MathF.Min(PixelSize.X / size.X, PixelSize.Y / size.Y)));
        var offset = ((Vector2) PixelSize - size * scale) / 2f;
        var origin = new Vector2(MathF.Floor(offset.X), MathF.Floor(offset.Y));
        handle.DrawTextureRect(texture, UIBox2.FromDimensions(origin, size * scale));
        DrawBubble(handle, origin, scale);
    }
}
