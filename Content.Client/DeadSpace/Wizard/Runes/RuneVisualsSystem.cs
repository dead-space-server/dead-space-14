// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Shared.DeadSpace.Wizard.Runes;
using Content.Shared.Ghost;
using Content.Shared.StatusIcon.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Wizard.Runes;

public sealed class UltimateHover
{
    public float Lift;
    public Color Color;
}

public sealed class RuneImpact
{
    public MapCoordinates At;
    public string Element = string.Empty;
    public string? Second;
    public float Radius;
    public bool Strong;
    public float Start;
    public int Seed;
}

public sealed class RuneAim
{
    public EntityUid Caster;
    public float Range;
    public RuneTargeting Targeting;
    public Color Color;
    public MapCoordinates Point;
    public float CasterArea;
    public float PointArea;
    public readonly List<EntityUid> Targets = new();
    public readonly List<(Vector2 Center, Angle Rotation, bool Blocked)> Ghost = new();
    public bool InRange;
    public bool Valid;
    public string Problem = "rune-cast-no-target";
}

public sealed class RuneSigilTrack
{
    public TimeSpan Started;
    public readonly List<float> Appeared = new();
    public EntityUid? Light;
}

public sealed class RuneStone
{
    public ShaderInstance Shader = default!;
    public readonly Dictionary<SpriteComponent.Layer, (ShaderInstance? Shader, ProtoId<ShaderPrototype>? Prototype, bool Animated)> Layers = new();
}

public sealed partial class RuneVisualsSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedPointLightSystem _lights = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    public const float ImpactLength = 0.9f;
    private const string FormLayer = "rune-form";
    private const string ElementLayer = "rune-element";
    private const float FlashLength = 0.5f;

    public readonly List<RuneImpact> Impacts = new();
    public readonly Dictionary<EntityUid, UltimateHover> UltimateHovers = new();
    private readonly Dictionary<EntityUid, Vector2> _hoverBase = new();
    private readonly Dictionary<EntityUid, float> _hoverLift = new();
    private const float UltimateRise = 0.42f;
    private static readonly Color TimeStopGold = Color.FromHex("#ffd76a");
    public RuneAim? Aim;
    public readonly Dictionary<EntityUid, RuneSigilTrack> Tracks = new();
    private readonly List<(EntityUid Light, float Start, float Energy)> _flashes = new();
    private readonly List<EntityUid> _gone = new();
    private readonly Dictionary<RuneMark, ProtoId<RuneMarkIconPrototype>> _icons = new();
    private readonly Dictionary<EntityUid, RuneStone> _stones = new();
    private static readonly ProtoId<ShaderPrototype> PetrifyShader = "RunePetrify";
    private static readonly ProtoId<ShaderPrototype> UnshadedShader = "unshaded";
    private int _seed;

    public float Now => (float) _timing.RealTime.TotalSeconds;

    public override void Initialize()
    {
        base.Initialize();
        for (var mark = RuneMark.Burning; mark <= RuneMark.Displaced; mark++)
            _icons[mark] = "RuneMarkIcon" + mark;

        SubscribeLocalEvent<RuneMarkComponent, GetStatusIconsEvent>(OnMarkIcons);
        SubscribeLocalEvent<RuneScrollComponent, ComponentStartup>((uid, comp, _) => UpdateScroll(uid, comp));
        SubscribeLocalEvent<RuneScrollComponent, AfterAutoHandleStateEvent>((uid, comp, _) => UpdateScroll(uid, comp));
        SubscribeLocalEvent<RuneTintComponent, ComponentStartup>((uid, comp, _) => UpdateTint(uid, comp));
        SubscribeLocalEvent<RuneTintComponent, AfterAutoHandleStateEvent>((uid, comp, _) => UpdateTint(uid, comp));
        SubscribeLocalEvent<RuneTintComponent, ComponentShutdown>((uid, _, _) => ClearTint(uid));
        SubscribeLocalEvent<RuneSigilComponent, ComponentShutdown>(OnSigilShutdown);
        SubscribeNetworkEvent<RuneImpactEvent>(OnImpact);
        _overlays.AddOverlay(new RuneSigilOverlay(this));
        _overlays.AddOverlay(new RuneScreenFlashOverlay());
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _overlays.RemoveOverlay<RuneSigilOverlay>();
        _overlays.RemoveOverlay<RuneScreenFlashOverlay>();
        foreach (var track in Tracks.Values)
        {
            if (track.Light is { } light)
                QueueDel(light);
        }

        Tracks.Clear();
        Impacts.Clear();
    }

    private void OnMarkIcons(Entity<RuneMarkComponent> ent, ref GetStatusIconsEvent args)
    {
        if (ent.Comp.Mark == RuneMark.None || ent.Comp.End <= _timing.CurTime)
            return;

        var viewer = _player.LocalEntity;
        if (!HasComp<RuneCasterComponent>(viewer) && !HasComp<GhostComponent>(viewer))
            return;

        if (_icons.TryGetValue(ent.Comp.Mark, out var id) && _proto.TryIndex(id, out var icon))
            args.StatusIcons.Add(icon);
    }

    private void UpdateScroll(EntityUid uid, RuneScrollComponent comp)
    {
        if (!TryComp<SpriteComponent>(uid, out var sprite))
            return;

        SetGlyph((uid, sprite), FormLayer, "form-", comp.Runes.Count > 0 ? comp.Runes[0] : (ProtoId<RunePrototype>?) null);
        SetGlyph((uid, sprite), ElementLayer, "element-", comp.Runes.Count > 1 ? comp.Runes[1] : (ProtoId<RunePrototype>?) null);
    }

    private void SetGlyph(Entity<SpriteComponent> sprite, string map, string prefix, ProtoId<RunePrototype>? rune)
    {
        if (!_sprite.LayerMapTryGet(sprite.AsNullable(), map, out var layer, false))
            return;

        if (rune is not { } id || !_proto.TryIndex(id, out var proto))
        {
            _sprite.LayerSetVisible(sprite.AsNullable(), layer, false);
            return;
        }

        _sprite.LayerSetRsiState(sprite.AsNullable(), layer, prefix + id.Id);
        _sprite.LayerSetColor(sprite.AsNullable(), layer, proto.Color);
        _sprite.LayerSetVisible(sprite.AsNullable(), layer, true);
    }

    private void UpdateTint(EntityUid uid, RuneTintComponent tint)
    {
        if (!TryComp<SpriteComponent>(uid, out var sprite))
            return;

        if (!tint.Stone)
        {
            DropStone(uid, sprite);
            _sprite.SetColor((uid, sprite), tint.Color == Color.White ? Color.White : Color.InterpolateBetween(Color.White, tint.Color, tint.Strength));
            return;
        }

        _sprite.SetColor((uid, sprite), Color.White);
        if (!_stones.TryGetValue(uid, out var stone))
        {
            stone = new RuneStone { Shader = _proto.Index(PetrifyShader).InstanceUnique() };
            _stones[uid] = stone;
        }

        stone.Shader.SetParameter("tint", new Vector3(tint.Color.R, tint.Color.G, tint.Color.B));
        Petrify(sprite, stone);
    }

    private void Petrify(SpriteComponent sprite, RuneStone stone)
    {
        var index = 0;
        foreach (var layer in sprite.AllLayers)
        {
            if (layer is SpriteComponent.Layer real && real.Shader != stone.Shader)
            {
                if (!stone.Layers.ContainsKey(real))
                    stone.Layers[real] = (real.Shader, real.ShaderPrototype, real.AutoAnimated);

                sprite.LayerSetShader(index, stone.Shader);
                _sprite.LayerSetAutoAnimated(real, false);
            }

            index++;
        }
    }

    private void ClearTint(EntityUid uid)
    {
        if (!TryComp<SpriteComponent>(uid, out var sprite))
        {
            _stones.Remove(uid);
            return;
        }

        DropStone(uid, sprite);
        _sprite.SetColor((uid, sprite), Color.White);
    }

    private void DropStone(EntityUid uid, SpriteComponent sprite)
    {
        if (!_stones.Remove(uid, out var stone))
            return;

        var index = 0;
        foreach (var layer in sprite.AllLayers)
        {
            if (layer is SpriteComponent.Layer real && stone.Layers.TryGetValue(real, out var saved))
            {
                if (saved.Prototype == UnshadedShader)
                    sprite.LayerSetShader(index, UnshadedShader.Id);
                else
                    sprite.LayerSetShader(index, saved.Shader, saved.Prototype);

                _sprite.LayerSetAutoAnimated(real, saved.Animated);
            }

            index++;
        }
    }

    private void KeepStones()
    {
        _gone.Clear();
        foreach (var (uid, stone) in _stones)
        {
            if (!TryComp<SpriteComponent>(uid, out var sprite))
            {
                _gone.Add(uid);
                continue;
            }

            Petrify(sprite, stone);
        }

        foreach (var uid in _gone)
            _stones.Remove(uid);
    }

    private void OnSigilShutdown(Entity<RuneSigilComponent> ent, ref ComponentShutdown args)
    {
        if (!Tracks.Remove(ent, out var track) || track.Light is not { } light)
            return;

        QueueDel(light);
    }

    private void OnImpact(RuneImpactEvent ev)
    {
        var at = _transform.ToMapCoordinates(GetCoordinates(ev.Point));
        if (at.MapId == MapId.Nullspace)
            return;

        Impacts.Add(new RuneImpact
        {
            At = at,
            Element = ev.Element,
            Second = ev.Second,
            Radius = ev.Radius,
            Strong = ev.Strong,
            Start = Now,
            Seed = ++_seed,
        });

        if (!_proto.TryIndex<RunePrototype>(ev.Element, out var element))
            return;

        var flash = Spawn(null, at);
        var light = _lights.EnsureLight(flash);
        var energy = ev.Strong ? 4f : 2.6f;
        _lights.SetColor(flash, element.Color, light);
        _lights.SetRadius(flash, MathF.Max(2.5f, ev.Radius * 2.2f), light);
        _lights.SetEnergy(flash, energy, light);
        _lights.SetCastShadows(flash, false, light);
        _flashes.Add((flash, Now, energy));
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);
        var now = Now;

        Impacts.RemoveAll(i => now - i.Start > ImpactLength);
        KeepStones();
        UpdateUltimateHover(frameTime, now);

        for (var i = _flashes.Count - 1; i >= 0; i--)
        {
            var (light, start, energy) = _flashes[i];
            var t = (now - start) / FlashLength;
            if (t >= 1f || TerminatingOrDeleted(light))
            {
                QueueDel(light);
                _flashes.RemoveAt(i);
                continue;
            }

            _lights.SetEnergy(light, energy * (1f - t) * (1f - t));
        }

        _gone.Clear();
        foreach (var uid in Tracks.Keys)
        {
            if (!HasComp<RuneSigilComponent>(uid))
                _gone.Add(uid);
        }

        foreach (var uid in _gone)
        {
            if (Tracks.Remove(uid, out var stale) && stale.Light is { } light)
                QueueDel(light);
        }

        var query = EntityQueryEnumerator<RuneSigilComponent>();
        while (query.MoveNext(out var uid, out var sigil))
        {
            if (!Tracks.TryGetValue(uid, out var track))
            {
                track = new RuneSigilTrack { Started = sigil.Started };
                Tracks[uid] = track;
            }

            if (track.Started != sigil.Started)
            {
                track.Started = sigil.Started;
                track.Appeared.Clear();
            }

            while (track.Appeared.Count > sigil.Chain.Count)
                track.Appeared.RemoveAt(track.Appeared.Count - 1);
            while (track.Appeared.Count < sigil.Chain.Count)
                track.Appeared.Add(now);

            UpdateGlow(uid, sigil, track);
        }
    }

    private void UpdateGlow(EntityUid uid, RuneSigilComponent sigil, RuneSigilTrack track)
    {
        if (track.Light == null || TerminatingOrDeleted(track.Light.Value))
        {
            var spawned = Spawn(null, new EntityCoordinates(uid, Vector2.Zero));
            var comp = _lights.EnsureLight(spawned);
            _lights.SetCastShadows(spawned, false, comp);
            _lights.SetSoftness(spawned, 1.5f, comp);
            track.Light = spawned;
        }

        var light = track.Light.Value;
        var color = SigilColor(sigil);
        var age = (float) (_timing.CurTime - sigil.Changed).TotalSeconds;
        var energy = 0.6f + 0.25f * sigil.Chain.Count;
        switch (sigil.State)
        {
            case RuneSigilState.Cast:
                energy *= 2.2f * MathF.Max(0f, 1f - age / 0.7f);
                break;
            case RuneSigilState.Fizzle:
                color = Color.FromHex("#ff3b4a");
                energy *= 1.5f * MathF.Max(0f, 1f - age / 0.9f);
                break;
            case RuneSigilState.Fade:
                energy *= MathF.Max(0f, 1f - age / 0.6f);
                break;
        }

        _lights.SetColor(light, color);
        _lights.SetEnergy(light, energy);
        _lights.SetRadius(light, 1.6f + 0.3f * sigil.Chain.Count);
    }

    private void UpdateUltimateHover(float frameTime, float now)
    {
        var keep = new HashSet<EntityUid>();
        var rise = 1f - MathF.Exp(-7f * frameTime);
        var query = EntityQueryEnumerator<RuneSigilComponent, SpriteComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var sigil, out var sprite, out var xform))
        {
            if (!TryUltimateAura(sigil, out var color))
                continue;

            keep.Add(uid);
            if (!_hoverBase.ContainsKey(uid))
                _hoverBase[uid] = sprite.Offset;

            var lift = _hoverLift.GetValueOrDefault(uid);
            var bob = 0.035f * MathF.Sin(now * 3f + uid.Id * 0.2f);
            lift += (UltimateRise + bob - lift) * rise;
            _hoverLift[uid] = lift;
            _sprite.SetOffset((uid, sprite), _hoverBase[uid] + Raised(sprite, xform, lift));
            if (!UltimateHovers.TryGetValue(uid, out var hover))
                UltimateHovers[uid] = hover = new UltimateHover();

            hover.Lift = lift;
            hover.Color = color;
        }

        var land = new List<EntityUid>();
        foreach (var (uid, lift) in _hoverLift)
        {
            if (keep.Contains(uid))
                continue;

            if (TerminatingOrDeleted(uid) || !TryComp<SpriteComponent>(uid, out var sprite))
            {
                land.Add(uid);
                continue;
            }

            var next = lift * MathF.Exp(-8f * frameTime);
            if (next < 0.01f)
            {
                if (_hoverBase.TryGetValue(uid, out var basis))
                    _sprite.SetOffset((uid, sprite), basis);

                land.Add(uid);
                continue;
            }

            _hoverLift[uid] = next;
            if (TryComp(uid, out TransformComponent? xform))
                _sprite.SetOffset((uid, sprite), _hoverBase.GetValueOrDefault(uid) + Raised(sprite, xform, next));

            if (UltimateHovers.TryGetValue(uid, out var hover))
                hover.Lift = next;
        }

        foreach (var uid in land)
        {
            _hoverLift.Remove(uid);
            _hoverBase.Remove(uid);
            UltimateHovers.Remove(uid);
        }
    }

    private bool TryUltimateAura(RuneSigilComponent sigil, out Color color)
    {
        color = default;
        if (sigil.State != RuneSigilState.Drawing || sigil.Chain.Count < 2)
            return false;

        if (!_proto.TryIndex<RunePrototype>(sigil.Chain[0], out var form) || !form.Ultimate)
            return false;

        if (!_proto.TryIndex<RunePrototype>(sigil.Chain[1], out var element) || element.Kind != RuneKind.Element)
            return false;

        if (sigil.Chain.Count >= 4 &&
            sigil.Chain[2] == "RuneModifierFusion" &&
            _proto.TryIndex<RunePrototype>(sigil.Chain[3], out var second) &&
            second.Kind == RuneKind.Element &&
            (element.ID == "RuneElementLife" && second.ID == "RuneElementDeath" ||
             element.ID == "RuneElementDeath" && second.ID == "RuneElementLife"))
        {
            color = TimeStopGold;
            return true;
        }

        color = element.Color;
        return true;
    }

    private Vector2 Raised(SpriteComponent sprite, TransformComponent xform, float lift)
    {
        var up = new Vector2(0f, lift);
        if (sprite.NoRotation)
            return up;

        return (-_transform.GetWorldRotation(xform)).RotateVec(up);
    }

    public Color SigilColor(RuneSigilComponent sigil)
    {
        if (sigil.Chain.Count > 1 && _proto.TryIndex<RunePrototype>(sigil.Chain[1], out var element))
            return element.Color;

        if (sigil.Chain.Count > 0 && _proto.TryIndex<RunePrototype>(sigil.Chain[0], out var form))
            return form.Color;

        return Color.FromHex("#b89cff");
    }
}
