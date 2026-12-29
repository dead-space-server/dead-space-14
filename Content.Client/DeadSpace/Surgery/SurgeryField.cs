// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Surgery;
using Robust.Client.Graphics;
using Robust.Client.ResourceManagement;
using Robust.Shared.GameObjects;
using Robust.Shared.Graphics.RSI;
using Robust.Shared.IoC;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;

namespace Content.Client.DeadSpace.Surgery;

public sealed class SurgeryField
{
    private static readonly Vector2 Size = new(240f, 200f);
    private static readonly UIBox2 Area = new(Vector2.Zero, Size);
    private Matrix3x2 _projection;
    private Matrix3x2 _inverse;
    public bool Visible { get; private set; }

    internal static UIBox2 EyeArea(UIBox2 eyes, string part)
    {
        var single = part is "EyeLeft" or "EyeRight";
        var width = single ? MathF.Min(1.8f, eyes.Width * 0.5f) : eyes.Width;
        var center = eyes.Center;
        if (single)
            center.X = part == "EyeLeft" ? eyes.Right - width / 2f : eyes.Left + width / 2f;
        var size = new Vector2(width, Math.Min(eyes.Height, 2f));
        return UIBox2.FromDimensions(center - size / 2f, size);
    }

    public static UIBox2 Fit(LimbZone zone, UIBox2 part, bool machine = false)
    {
        var (width, height, y) = zone switch
        {
            LimbZone.Head when machine => (0.66f, 0.48f, 0.43f),
            LimbZone.Head => (0.58f, 0.34f, 0.23f),
            LimbZone.Torso => (0.60f, 0.46f, 0.31f),
            LimbZone.Groin => (0.56f, 0.28f, 0.69f),
            LimbZone.ArmLeft or LimbZone.ArmRight => (0.55f, 0.72f, 0.50f),
            LimbZone.HandLeft or LimbZone.HandRight => (0.70f, 0.72f, 0.50f),
            LimbZone.LegLeft or LimbZone.LegRight => (0.58f, 0.66f, 0.50f),
            LimbZone.FootLeft or LimbZone.FootRight => (0.72f, 0.64f, 0.50f),
            LimbZone.Eyes => (0.60f, 0.15f, 0.50f),
            LimbZone.Mouth => (0.42f, 0.18f, 0.79f),
            _ => (0.60f, 0.60f, 0.50f),
        };
        var size = new Vector2(width * part.Width, height * part.Height);
        return UIBox2.FromDimensions(part.TopLeft + new Vector2(part.Width / 2f, y * part.Height) - size / 2f, size);
    }

    public void Project(Vector2 topLeft, Vector2 topRight, Vector2 bottomLeft)
    {
        var right = (topRight - topLeft) / Size.X;
        var up = (topLeft - bottomLeft) / Size.Y;
        _projection = new Matrix3x2(right.X, right.Y, up.X, up.Y, topLeft.X, topLeft.Y);
        Visible = Matrix3x2.Invert(_projection, out _inverse);
    }

    public Vector2 Local(Vector2 world)
    {
        var local = Vector2.Transform(world, _inverse);
        return new Vector2(local.X, -local.Y);
    }

    public void Hide()
    {
        Visible = false;
        StopBleed();
        _hover = null;
        _lift = null;
        _lodgedBox = _shardBox = default;
    }

    public string Hover(string name)
    {
        if (!Visible)
            return "";

        if (Lodged != null && _lodgedBox.Contains(_mouse))
            return name;
        if (Shard != null && _shardBox.Contains(_mouse))
            return Loc.GetString("surgery-cavity-shard");
        return _hover is { } organ
            ? SurgerySpeciesPrototype.OrganName(IoCManager.Resolve<IPrototypeManager>(), _species, organ.ToString())
            : "";
    }

    public bool Contains(Vector2 world) => Visible && Area.Contains(Local(world));

    public void Draw(DrawingHandleWorld world)
    {
        if (!Visible)
            return;

        var prior = world.GetTransform();
        world.SetTransform(_projection);
        try
        {
            DrawTissue(new Brush(world));
        }
        finally
        {
            world.SetTransform(prior);
        }
    }

    public static bool NeedsPicker(int organs, bool lodged, bool shard, bool stanch) =>
        stanch || organs + (lodged ? 1 : 0) + (shard ? 1 : 0) >= 2;

    public bool Stanching => _bleeds.Count > 0;
    public string Title { get; private set; } = "";

    public string Readout(string foreign)
    {
        if (Stanching)
        {
            var remaining = 0;
            foreach (var bleed in _bleeds)
                if (bleed.Left > 0f)
                    remaining++;
            return Loc.GetString("surgery-picker-vessels", ("left", remaining), ("total", _bleeds.Count));
        }

        var name = Hover(foreign);
        if (name.Length > 0)
            return name;
        if (_chosen != byte.MaxValue && Has((LimbOrgan) _chosen))
            return SurgerySpeciesPrototype.OrganName(IoCManager.Resolve<IPrototypeManager>(), _species, ((LimbOrgan) _chosen).ToString());
        return Loc.GetString(Insert ? "surgery-picker-insert" : "surgery-picker-select");
    }

    public void DrawPicker(DrawingHandleScreen screen) => DrawTissue(new Brush(null, screen));

    private readonly struct Brush(DrawingHandleWorld? world, DrawingHandleScreen? screen = null)
    {
        public bool Picker => screen != null;
        private static Box2 Bounds(UIBox2 rect) => new(rect.Left, -rect.Bottom, rect.Right, -rect.Top);

        public void DrawRect(UIBox2 rect, Color color)
        {
            if (world != null)
                world.DrawRect(Bounds(rect), color);
            else
                screen!.DrawRect(rect, color);
        }

        public void DrawTextureRect(Texture sprite, UIBox2 rect, Color? color = null)
        {
            if (world != null)
                world.DrawTextureRect(sprite, Bounds(rect), color);
            else
                screen!.DrawTextureRect(sprite, rect, color);
        }

        public void DrawTextureRectRegion(Texture sprite, UIBox2 rect, UIBox2 source, Color color)
        {
            if (world != null)
                world.DrawTextureRectRegion(sprite, Bounds(rect), color, source);
            else
                screen!.DrawTextureRectRegion(sprite, rect, source, color);
        }
    }

    public event Action<byte>? Picked;

    public bool Sever;
    public bool Insert;
    public bool Clamped;
    public bool PickerOnly;

    private readonly record struct Spot(LimbOrgan Organ, string State, int X, int Y, int W, int H, float Cx, float Cy, float Height);

    private readonly List<Spot> _spots = new();
    private byte[] _present = Array.Empty<byte>();
    private byte[] _missing = Array.Empty<byte>();
    private byte _chosen = 255;
    private LimbOrgan? _hover;
    private RSI? _organs;
    private const string HumanOrgans = "/Textures/Mobs/Species/Human/organs.rsi";
    private string _organsPath = HumanOrgans;
    private string _species = "";
    private LimbZone _shownZone;
    private bool _machine;

    internal static string Field(LimbZone zone, string species) => species switch
    {
        "SlimePerson" => zone is >= LimbZone.ArmLeft and <= LimbZone.FootRight ? "slime-limb" : "slime",
        "Diona" => zone is >= LimbZone.ArmLeft and <= LimbZone.FootRight ? "diona-limb" : "diona",
        "IPC" => zone is >= LimbZone.ArmLeft and <= LimbZone.FootRight ? "ipc-limb" : "ipc",
        "Xenomorph" => "xeno",
        "Arachnid" => "arachnid",
        _ => zone switch
        {
            LimbZone.Torso => "thorax",
            LimbZone.Groin => "abdomen",
            LimbZone.ArmLeft => "arm-mirror",
            LimbZone.ArmRight => "arm",
            LimbZone.HandLeft => "hand-mirror",
            LimbZone.HandRight => "hand",
            LimbZone.LegLeft => "leg",
            LimbZone.LegRight => "leg-mirror",
            LimbZone.FootLeft => "foot",
            LimbZone.FootRight => "foot-mirror",
            LimbZone.Eyes => "eyes",
            LimbZone.Mouth => "mouth",
            _ => "head",
        },
    };

    public void Show(byte[] organs, byte[] missing, byte chosen, bool sever, bool insert, LimbZone zone, string species = "")
    {
        _chosen = chosen;
        Sever = sever;
        Insert = insert;
        var field = Field(zone, species);
        if (_species == species && _shownZone == zone && _field == field && ReferenceEquals(_present, organs) && ReferenceEquals(_missing, missing))
            return;

        _present = organs;
        _missing = missing;
        _spots.Clear();
        _species = species;
        _shownZone = zone;
        _field = field;
        Title = Loc.GetString(zone switch
        {
            LimbZone.Torso => "surgery-picker-thorax",
            LimbZone.Groin => "surgery-picker-abdomen",
            _ => "limb-doll-short-" + zone.ToString().Replace("Left", "-left").Replace("Right", "-right").ToLowerInvariant(),
        }).ToUpperInvariant();
        var prototypes = IoCManager.Resolve<IPrototypeManager>();
        prototypes.TryIndex<SurgerySpeciesPrototype>(species, out var look);
        _machine = look is { Machine: true };
        var sprite = look != null && look.OrganSprite.Length > 0 ? look.OrganSprite : HumanOrgans;
        if (sprite != _organsPath)
        {
            _organsPath = sprite;
            _organs = null;
        }

        foreach (var organ in prototypes.EnumeratePrototypes<SurgeryOrganPrototype>())
        {
            if (!organ.InZone(zone, _machine) || !Enum.TryParse<LimbOrgan>(organ.ID, out var kind))
                continue;

            if (!Has(kind) && !Missing(kind))
                continue;

            var state = look != null && look.OrganStates.TryGetValue(organ.ID, out var own) ? own : null;
            var spots = look != null && look.OrganSpots.TryGetValue(organ.ID, out var placed) ? placed : organ.SpotsFor(_machine);
            foreach (var spot in spots)
                _spots.Add(new Spot(kind, state ?? spot.State, spot.X, spot.Y, spot.W, spot.H, spot.Cx, spot.Cy, spot.Height));
        }
    }

    public event Action? Stanched;

    private readonly List<(Vector2 At, float Left)> _bleeds = new();
    private bool _stanched;
    private Vector2 _mouse;
    private float _pulse;

    internal void Animate(float clock)
    {
        _pulse = clock;
    }

    internal Vector2 BleedCenter(int index) => _bleeds[index].At * Size;

    public void Bleed(int count)
    {
        if (_bleeds.Count > 0)
            return;

        _stanched = false;
        for (var i = 0; i < Math.Clamp(count, 1, 5); i++)
            _bleeds.Add((new Vector2(0.2f + Random.Shared.NextSingle() * 0.6f, 0.2f + Random.Shared.NextSingle() * 0.6f), 1f));
    }

    public void StopBleed()
    {
        _bleeds.Clear();
    }

    internal void StanchInPicker(Vector2? at, float delta)
    {
        if (at is not { } position || !Stanching)
            return;
        _mouse = position;
        Stanch(true, delta);
    }

    public bool Update(Vector2 world, bool down, bool pressed, bool picking, float delta, Vector2? picker = null)
    {
        if (!Visible)
            return false;

        _pulse += delta;
        if (_pulse >= _liftUntil)
            _lift = null;

        _mouse = picker ?? Local(world);
        _hover = Hit(_mouse);
        if (_bleeds.Count > 0)
        {
            Stanch(down, delta);
            return true;
        }

        if (!picking || PickerOnly && picker == null)
            return false;

        if (pressed && Area.Contains(_mouse))
        {
            var single = _present.Length + (Lodged != null ? 1 : 0) + (Shard != null ? 1 : 0) == 1;
            if (Lodged != null && !Insert && (single || _lodgedBox.Contains(_mouse)))
                TakeLodged?.Invoke();
            else if (Shard != null && !Insert && (single || _shardBox.Contains(_mouse)))
                TakeShard?.Invoke();
            else if (_hover is { } organ)
                Picked?.Invoke((byte) organ);
            else if (single && !Insert && _present.Length == 1)
                Picked?.Invoke(_present[0]);
        }

        return true;
    }

    private void Stanch(bool down, float delta)
    {
        if (_stanched)
            return;

        var left = false;
        for (var i = 0; i < _bleeds.Count; i++)
        {
            var (at, amount) = _bleeds[i];
            if (amount <= 0f)
                continue;

            if (down && (BleedCenter(i) - _mouse).Length() < 15f + 12f * amount)
                amount = MathF.Max(0f, amount - delta / 0.6f);

            _bleeds[i] = (at, amount);
            left |= amount > 0f;
        }

        if (left)
            return;

        _stanched = true;
        Stanched?.Invoke();
    }

    private static readonly Color Accent = Color.FromHex("#718092");
    private static readonly Color Take = Color.FromHex("#E5C27B");
    private static readonly Color Put = Color.FromHex("#7FDAC6");
    private Texture? _hemostat;
    private RSI? _tissue;
    private string _field = "thorax";
    public LimbBodyComponent? Vitals;
    public bool Alive;

    private void DrawTissue(Brush handle)
    {
        const float scale = 1f;
        var cavity = Area;
        _tissue ??= IoCManager.Resolve<IResourceCache>().GetResource<RSIResource>("/Textures/_DeadSpace/Mobs/Surgery/cavity.rsi").RSI;
        if (handle.Picker && _field is "thorax" or "abdomen")
            DrawCavity(handle, _field == "thorax");
        else if (_tissue.TryGetState(_field, out var tissue))
        {
            var frame = tissue.GetFrame(RsiDirection.South, 0);
            handle.DrawTextureRect(frame, cavity);
        }

        if (_field == "slime")
        {
            for (var i = 0; i < 7; i++)
            {
                var x = 10 + i * 19 % 40;
                var y = 41 - (int) ((_pulse * 4 + i * 11) % 32);
                var p = cavity.TopLeft + new Vector2(x, y) * 4f * scale;
                handle.DrawRect(UIBox2.FromDimensions(p, new Vector2(4 * scale)), Put.WithAlpha(0.65f));
            }
        }

        foreach (var spot in _spots)
        {
            if (!Sheet().TryGetState(spot.State, out var state)
                && (_machine || _species is "SlimePerson" or "Diona"
                    || !IoCManager.Resolve<IResourceCache>().GetResource<RSIResource>(HumanOrgans).RSI.TryGetState(spot.State, out state)))
                continue;

            var missing = Missing(spot.Organ);
            var rect = OrganRect(spot, cavity);
            var lit = _hover == spot.Organ || _chosen == (byte) spot.Organ && (Sever || missing && Insert);
            var condition = Vitals != null && (int) spot.Organ < Vitals.Organs.Count ? Vitals.Organs[(int) spot.Organ] : default;


            var ink = missing ? Color.White.WithAlpha(lit && Insert ? 0.75f : 0.21f)
                : Color.InterpolateBetween(Color.White, Color.FromHex("#735466"), Math.Clamp(condition.Damage / 100f, 0, 1));
            var frame = state.GetFrame(RsiDirection.South, 0);
            handle.DrawTextureRectRegion(frame, rect, UIBox2.FromDimensions(new Vector2(spot.X, spot.Y), new Vector2(spot.W, spot.H)), ink);
            if (!missing && condition.Ruptured)
                Tear(handle, rect, spot, condition.BleedStopped);
            if (!missing && Clamped && _chosen == (byte) spot.Organ && !_machine)
                Clamp(handle, rect.TopLeft + new Vector2(rect.Width * 0.6f, rect.Height * 0.28f));
            if (lit && (!missing || Insert))
                Corners(handle, Shrink(rect, -3f * scale), missing ? Put : Take, scale);
        }

        var item = _spots.Count == 0 ? 80f : 50f;
        var both = Lodged != null && Shard != null;
        _lodgedBox = Lodged == null ? default : ItemBox(handle, Lodged, cavity, item, both ? -0.75f : 0f, Take);
        _shardBox = Shard == null ? default : ItemBox(handle, Shard, cavity, item, both ? 0.75f : 0f, Color.FromHex("#A9C6FF"));
        if (_lift != null)
        {
            var fade = Math.Clamp((_liftUntil - _pulse) / 0.28f, 0f, 1f);
            var rise = new Vector2(0, MathF.Round(32f * (fade - 1f)) * scale);
            handle.DrawTextureRect(_lift, _liftBox.Translated(rise), Color.White.WithAlpha(fade));
        }

        DrawBleeds(handle);
    }

    internal void DrawBleeds(DrawingHandleScreen handle) => DrawBleeds(new Brush(null, handle));

    private void DrawBleeds(Brush handle)
    {
        const float scale = 1f;
        for (var i = 0; i < _bleeds.Count; i++)
        {
            var left = _bleeds[i].Left;
            var center = BleedCenter(i);
            var width = (2f + MathF.Round(3f * left)) * scale;
            var color = left > 0 ? Color.FromHex("#A8202E") : Color.FromHex("#7A413A");
            handle.DrawRect(UIBox2.FromDimensions(center - new Vector2(width * 2, width), new Vector2(width * 4, width * 2)), color);
            handle.DrawRect(UIBox2.FromDimensions(center - new Vector2(width, width * 2), new Vector2(width * 2, width * 4)), color);
            if (left > 0)
                Drop(handle, center, width, Color.FromHex("#EB777A"));
            else
                Clamp(handle, center);
        }

    }

    private static void DrawCavity(Brush handle, bool ribs)
    {
        void Block(int x, int y, int w, int h, Color color, bool mirror = false)
        {
            handle.DrawRect(new UIBox2(x * 4, y * 4, (x + w) * 4, (y + h) * 4), color);
            if (mirror)
                handle.DrawRect(new UIBox2((60 - x - w) * 4, y * 4, (60 - x) * 4, (y + h) * 4), color);
        }

        var pit = Color.FromHex("#2B0A15");
        var rim = Color.FromHex("#49111D");
        var wall = Color.FromHex("#832532");
        var muscle = Color.FromHex("#BD5B5D");
        var shade = Color.FromHex("#AE7667");
        var bone = Color.FromHex("#F3DBBA");
        Block(0, 0, 60, 50, rim);
        Block(2, 9, 56, 30, wall);
        Block(4, 5, 52, 38, wall);
        Block(9, 3, 42, 43, wall);
        Block(14, 1, 32, 47, wall);
        Block(4, 12, 3, 20, muscle, true);
        Block(6, 8, 5, 4, muscle, true);
        Block(10, 6, 5, 3, muscle, true);
        Block(14, 5, 8, 2, muscle, true);
        Block(6, 33, 6, 6, muscle, true);
        Block(10, 39, 4, 3, muscle, true);
        Block(7, 13, 46, 21, rim);
        Block(10, 10, 40, 27, rim);
        Block(13, 8, 34, 32, rim);
        Block(18, 6, 24, 37, rim);
        Block(22, 4, 16, 40, rim);
        Block(10, 16, 40, 16, pit);
        Block(13, 13, 34, 23, pit);
        Block(16, 10, 28, 29, pit);
        Block(22, 8, 16, 33, pit);
        Block(27, 4, 6, 37, rim);
        Block(29, 3, 3, 10, wall);
        Block(29, 4, 1, 5, muscle);
        Block(31, 8, 3, 3, wall);
        Block(33, 10, 5, 2, wall);
        Block(34, 10, 2, 1, muscle);
        Block(25, 9, 3, 3, wall);
        Block(22, 11, 4, 2, wall);
        Block(28, 26, 2, 13, wall);
        Block(26, 38, 3, 3, wall);
        Block(24, 40, 3, 2, wall);
        if (!ribs)
        {
            Block(29, 10, 2, 24, wall);
            Block(30, 13, 1, 9, muscle);
            Block(25, 19, 4, 2, wall);
            Block(22, 18, 4, 2, wall);
            Block(31, 22, 4, 2, wall);
            Block(34, 21, 4, 2, wall);
            Block(11, 24, 2, 7, wall, true);
            Block(12, 30, 3, 4, wall, true);
            Block(14, 33, 5, 2, wall, true);
            Block(16, 35, 4, 2, wall, true);
            return;
        }

        Block(6, 12, 4, 4, shade, true);
        Block(9, 10, 5, 4, shade, true);
        Block(6, 12, 4, 2, bone, true);
        Block(9, 10, 5, 2, bone, true);
        Block(5, 18, 6, 4, shade, true);
        Block(5, 18, 6, 2, bone, true);
        Block(5, 24, 7, 4, shade, true);
        Block(5, 24, 7, 2, bone, true);
        Block(7, 30, 4, 4, shade, true);
        Block(10, 31, 3, 4, shade, true);
        Block(7, 30, 4, 2, bone, true);
        Block(10, 31, 3, 2, bone, true);
    }

    private void Tear(Brush handle, UIBox2 rect, Spot spot, bool clamped)
    {
        var unit = MathF.Max(1f, MathF.Round(rect.Height / Math.Max(spot.H, 1)));
        var side = spot.Cx > 0.5f ? -1 : 1;
        var at = rect.Center + new Vector2(side * unit, spot.Organ is LimbOrgan.Liver or LimbOrgan.Heart ? -unit : unit);
        var cut = _machine ? Color.FromHex("#131824") : Color.FromHex("#34080C");
        var edge = _field switch
        {
            "diona" => Color.FromHex("#C49A5E"),
            "slime" => Color.FromHex("#96ECFA"),
            "xeno" => Color.FromHex("#62AC1E"),
            "ipc" => Color.FromHex("#E5C27B"),
            _ => Color.FromHex("#D69691"),
        };
        void Pixel(int x, int y, Color color) =>
            handle.DrawRect(UIBox2.FromDimensions(at + new Vector2(x * side, y) * unit, new Vector2(unit, unit)), color);
        Pixel(-1, -1, cut);
        Pixel(0, -1, edge);
        Pixel(0, 0, cut);
        Pixel(1, 0, cut);
        Pixel(0, 1, clamped ? Accent : cut);
        if (clamped)
            Clamp(handle, at);
        else if (!_machine)
            Drop(handle, at, unit, edge);
    }

    private void Clamp(Brush handle, Vector2 at)
    {
        if (_hemostat == null)
        {
            var tools = IoCManager.Resolve<IResourceCache>().GetResource<RSIResource>("/Textures/Objects/Specific/Medical/Surgery/scissors.rsi").RSI;
            if (!tools.TryGetState("hemostat", out var state))
                return;
            _hemostat = state.GetFrame(RsiDirection.South, 0);
        }

        handle.DrawTextureRect(_hemostat, UIBox2.FromDimensions(at - new Vector2(4, 16), new Vector2(32)));
    }

    private void Drop(Brush handle, Vector2 at, float unit, Color edge)
    {
        var y = MathF.Floor(_pulse % 1f * 5);
        var p = at + new Vector2(0, unit * y);
        handle.DrawRect(UIBox2.FromDimensions(p, new Vector2(unit, 2 * unit)), Color.FromHex("#78141C"));
        handle.DrawRect(UIBox2.FromDimensions(p + new Vector2(0, unit), new Vector2(unit)), edge);
    }

    private static void Corners(Brush handle, UIBox2 box, Color color, float scale)
    {
        foreach (var x in new[] { box.Left, box.Right - 2 * scale })
        foreach (var y in new[] { box.Top, box.Bottom - 2 * scale })
        {
            var pos = new Vector2(x, y);
            handle.DrawRect(UIBox2.FromDimensions(pos - new Vector2(x == box.Left ? 0 : 5 * scale, 0), new Vector2(7, 2) * scale), color);
            handle.DrawRect(UIBox2.FromDimensions(pos - new Vector2(0, y == box.Top ? 0 : 5 * scale), new Vector2(2, 7) * scale), color);
        }
    }

    private UIBox2 ItemBox(Brush handle, Texture icon, UIBox2 cavity, float box, float shift, Color color)
    {
        var y = _spots.Count == 0 ? cavity.Center.Y - box / 2f : cavity.Bottom - box * 1.18f;
        var rect = UIBox2.FromDimensions(new Vector2(cavity.Center.X - box / 2f + shift * box, y), new Vector2(box, box));
        handle.DrawTextureRect(icon, rect);
        Corners(handle, rect, color, 1f);
        return rect;
    }

    private static UIBox2 Shrink(UIBox2 box, float by)
    {
        return new UIBox2(box.Left + by, box.Top + by, box.Right - by, box.Bottom - by);
    }

    private NetEntity _owner;
    private LimbZone _zone;
    private float _liftUntil;
    private Texture? _lift;
    private UIBox2 _liftBox;

    public void Foreign(NetEntity owner, LimbZone zone, Texture? lodged, Texture? shard)
    {
        if (owner != _owner || zone != _zone)
        {
            _lift = null;
            _lodgedBox = _shardBox = default;
            StopBleed();
        }
        else if (Lodged != null && lodged == null || Shard != null && shard == null)
        {
            var removingItem = Lodged != null && lodged == null;
            _lift = removingItem ? Lodged : Shard;
            _liftBox = removingItem ? _lodgedBox : _shardBox;
            _liftUntil = _pulse + 0.28f;
        }

        _owner = owner;
        _zone = zone;
        Lodged = lodged;
        Shard = shard;
    }

    public event Action? TakeLodged;
    private Texture? Lodged;
    private UIBox2 _lodgedBox;

    public event Action? TakeShard;
    private Texture? Shard;
    private UIBox2 _shardBox;

    private UIBox2 OrganRect(Spot spot, UIBox2 cavity)
    {
        var height = cavity.Height * spot.Height;
        var width = height * spot.W / Math.Max(spot.H, 1);
        var center = cavity.TopLeft + new Vector2(cavity.Width * spot.Cx, cavity.Height * spot.Cy);
        var rect = UIBox2.FromDimensions(center - new Vector2(width, height) / 2f, new Vector2(width, height));
        var missing = Missing(spot.Organ);
        var condition = Vitals != null && (int) spot.Organ < Vitals.Organs.Count ? Vitals.Organs[(int) spot.Organ] : default;
        var pulse = _pulse % 0.88f;
        if (Alive && !missing && !_machine && condition.Damage < 100f)
        {
            if (spot.Organ == LimbOrgan.Heart && (pulse < 0.09f || pulse is > 0.19f and < 0.25f))
                rect = Shrink(rect, -2f);
            if (spot.Organ == LimbOrgan.Lungs)
                rect = new UIBox2(rect.Left, rect.Top - MathF.Round(1.5f + MathF.Sin(_pulse * 1.8f) * 1.5f), rect.Right, rect.Bottom);
            if (spot.Organ == LimbOrgan.Core)
                rect = rect.Translated(new Vector2(0, MathF.Round(MathF.Sin(_pulse * 2f) * 3f)));
        }
        return rect;
    }

    internal bool Has(LimbOrgan organ)
    {
        foreach (var item in _present)
        {
            if (item == (byte) organ)
                return true;
        }

        return false;
    }

    private bool Missing(LimbOrgan organ)
    {
        foreach (var item in _missing)
        {
            if (item == (byte) organ)
                return true;
        }

        return false;
    }

    private LimbOrgan? Hit(Vector2 point)
    {
        var cavity = Area;
        for (var i = _spots.Count - 1; i >= 0; i--)
        {
            var spot = _spots[i];
            if (!OrganRect(spot, cavity).Contains(point))
                continue;

            if (Insert)
            {
                if (Missing(spot.Organ))
                    return spot.Organ;

                continue;
            }

            if (Has(spot.Organ))
                return spot.Organ;
        }

        return null;
    }

    private RSI Sheet()
    {
        return _organs ??= IoCManager.Resolve<IResourceCache>().GetResource<RSIResource>(_organsPath).RSI;
    }
}
