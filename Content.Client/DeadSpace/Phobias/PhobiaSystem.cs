// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Client.Examine;
using Content.Shared.Bed.Sleep;
using Content.Shared.Clothing.Components;
using Content.Shared.DeadSpace.Phobias;
using Content.Shared.Eye.Blinding.Components;
using Content.Shared.GameTicking;
using Content.Shared.Ghost;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Spider;
using Content.Shared.Stealth;
using Content.Shared.Stealth.Components;
using Content.Shared.Tag;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Client.ResourceManagement;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Client.DeadSpace.Phobias;

public sealed partial class PhobiaSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IEyeManager _eyes = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IResourceCache _resources = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedStealthSystem _stealth = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private TagSystem _tags = default!;
    [Dependency] private MobStateSystem _mobs = default!;
    [Dependency] private ExamineSystem _examine = default!;

    internal static readonly ProtoId<PhobiaEffectPrototype> Coulrophobia = "Coulrophobia";
    internal static readonly ProtoId<PhobiaEffectPrototype> Thanatophobia = "Thanatophobia";
    internal static readonly ProtoId<PhobiaEffectPrototype> Arachnophobia = "Arachnophobia";
    private static readonly ProtoId<TagPrototype> ClownMask = "ClownMask";
    private static readonly ProtoId<TagPrototype> MimeMask = "MimeMask";
    private static readonly ProtoId<SpeciesPrototype> Arachnid = "Arachnid";

    private readonly HashSet<Entity<MobStateComponent>> _nearby = new();
    private readonly HashSet<Entity<ClothingComponent>> _clothing = new();
    private TimeSpan _nextMildReaction;
    private readonly Dictionary<string, TimeSpan> _cooldowns = new();
    private readonly List<LocId> _remainingWhispers = new();
    private LocId? _lastWhisper;
    private TimeSpan _nextScan;
    private PhobiaOverlay? _active;
    private EntityUid? _sound;
    private EntityUid? _secondSound;
    private bool _secondPlayed;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<LocalPlayerDetachedEvent>(_ => Reset());
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ => Reset());
    }

    public override void Shutdown()
    {
        Reset();
        base.Shutdown();
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        if (!_timing.IsFirstTimePredicted || _player.LocalEntity is not { } viewer)
            return;

        var now = _timing.CurTime;
        if (_active is { } active)
        {
            if (active.Viewer != viewer || active.Elapsed >= active.Duration ||
                !CanSee(viewer) || !HasTrait(viewer, active.Effect.ID) ||
                GetVariant(active.Target, active.Effect.ID) != active.Variant ||
                !Visible(viewer, active.Target, active.Effect.Range))
            {
                Stop();
                return;
            }

            if (active.Effect.ID == Thanatophobia.Id)
                UpdateHeadTurn(active);

            if (!active.Mild && !_secondPlayed && active.Elapsed >= PhobiaOverlay.SecondCue &&
                active.Effect.SecondarySound is { } sound)
            {
                _secondPlayed = true;
                _secondSound = _audio.PlayGlobal(sound, Filter.Local(), false)?.Entity;
            }
            return;
        }

        if (now < _nextScan)
            return;

        _nextScan = now + TimeSpan.FromSeconds(0.4);
        var clown = Available(viewer, Coulrophobia);
        var body = Available(viewer, Thanatophobia);
        var spider = Available(viewer, Arachnophobia);
        var radius = MathF.Max(clown?.Range ?? 0, MathF.Max(body?.Range ?? 0, spider?.Range ?? 0));
        if (radius <= 0 || !CanSee(viewer))
            return;

        var center = _transform.GetMapCoordinates(viewer);
        PhobiaEffectPrototype? selected = null;
        var variant = PhobiaVariant.Standard;
        var nearest = float.PositiveInfinity;
        var target = EntityUid.Invalid;

        _lookup.GetEntitiesInRange(center, radius, _nearby, LookupFlags.Uncontained);
        foreach (var (uid, mob) in _nearby)
        {
            if (uid == viewer)
                continue;

            Consider(uid, _mobs.IsDead(uid, mob) ? body : clown);
            Consider(uid, spider);
        }
        _nearby.Clear();

        if (clown != null)
        {
            _lookup.GetEntitiesInRange(center, clown.Range, _clothing, LookupFlags.Uncontained);
            foreach (var (uid, _) in _clothing)
                Consider(uid, clown);

            _clothing.Clear();
        }

        void Consider(EntityUid uid, PhobiaEffectPrototype? effect)
        {
            if (effect == null || GetVariant(uid, effect.ID) is not { } candidate)
                return;

            var mild = candidate == PhobiaVariant.Mild;
            if (mild && (now < _nextMildReaction || selected != null && variant != PhobiaVariant.Mild))
                return;

            var distance = Vector2.DistanceSquared(center.Position, _transform.GetWorldPosition(uid));
            if (mild == (variant == PhobiaVariant.Mild) && distance >= nearest)
                return;

            if (!Visible(viewer, uid, effect.Range))
                return;

            selected = effect;
            variant = candidate;
            nearest = distance;
            target = uid;
        }

        if (selected == null)
            return;

        var firstLine = "";
        var secondLine = "";
        if (selected.ID == Coulrophobia.Id)
            firstLine = Loc.GetString("phobia-clown-laugh");
        else if (selected.ID == Thanatophobia.Id)
        {
            var name = MetaData(viewer).EntityName.Split(' ', 2)[0];
            firstLine = Loc.GetString("phobia-whisper-name", ("name", name));
            if (selected.Phrases.Count > 0)
                secondLine = Loc.GetString(NextWhisper(selected.Phrases));
        }

        _active = new PhobiaOverlay(viewer, target, selected, variant, firstLine, secondLine, EntityManager,
            _transform, _timing, _resources);
        _overlays.AddOverlay(_active);
        var cooldown = now + TimeSpan.FromSeconds(selected.Cooldown);
        if (_active.Mild)
        {
            _nextMildReaction = cooldown;
            if (selected.SecondarySound is { } rustle)
                _sound = _audio.PlayGlobal(rustle, Filter.Local(), false, rustle.Params.AddVolume(-7f))?.Entity;
            return;
        }

        _cooldowns[selected.ID] = cooldown;
        _sound = _audio.PlayGlobal(selected.Sound, Filter.Local(), false)?.Entity;
    }

    internal LocId NextWhisper(IReadOnlyList<LocId> phrases)
    {
        if (_remainingWhispers.Count == 0)
            _remainingWhispers.AddRange(phrases);

        var next = _random.PickAndTake(_remainingWhispers);
        if (next == _lastWhisper && _remainingWhispers.Count > 0)
        {
            var alternative = _random.PickAndTake(_remainingWhispers);
            _remainingWhispers.Add(next);
            next = alternative;
        }

        _lastWhisper = next;
        return next;
    }

    private PhobiaEffectPrototype? Available(EntityUid viewer, ProtoId<PhobiaEffectPrototype> id)
    {
        return HasTrait(viewer, id.Id) && _timing.CurTime >= _cooldowns.GetValueOrDefault(id.Id)
            ? _prototypes.Index(id)
            : null;
    }

    private bool HasTrait(EntityUid viewer, string id)
    {
        return id == Coulrophobia.Id && HasComp<CoulrophobiaComponent>(viewer)
            || id == Thanatophobia.Id && HasComp<ThanatophobiaComponent>(viewer)
            || id == Arachnophobia.Id && HasComp<ArachnophobiaComponent>(viewer);
    }

    private bool CanSee(EntityUid viewer)
    {
        return _mobs.IsAlive(viewer) && !HasComp<GhostComponent>(viewer) && !HasComp<SleepingComponent>(viewer)
            && !_containers.IsEntityInContainer(viewer)
            && CompOrNull<BlindableComponent>(viewer)?.IsBlind == false
            && CompOrNull<EyeClosingComponent>(viewer)?.EyesClosed != true;
    }

    private PhobiaVariant? GetVariant(EntityUid uid, string id)
    {
        if (id == Thanatophobia.Id)
        {
            return _mobs.IsDead(uid) && HasComp<HumanoidAppearanceComponent>(uid) && HasVisibleHead(uid)
                ? PhobiaVariant.Standard : null;
        }

        if (id == Coulrophobia.Id)
        {
            if (HasComp<ClothingComponent>(uid))
                return IsMask(uid) ? PhobiaVariant.LooseMask : null;

            return _mobs.IsAlive(uid) && HasComp<HumanoidAppearanceComponent>(uid)
                && _inventory.TryGetSlotEntity(uid, "mask", out var mask) && IsMask(mask.Value)
                ? PhobiaVariant.Standard : null;
        }

        if (TryComp<HumanoidAppearanceComponent>(uid, out var humanoid))
            return humanoid.Species == Arachnid && _mobs.IsAlive(uid) ? PhobiaVariant.Mild : null;

        if (!HasComp<SpiderComponent>(uid) && !HasComp<IgnoreSpiderWebComponent>(uid))
            return null;

        if (_mobs.IsDead(uid))
            return PhobiaVariant.Mild;

        return _mobs.IsAlive(uid) ? PhobiaVariant.Standard : null;
    }

    private bool IsMask(EntityUid uid)
    {
        return _tags.HasTag(uid, ClownMask) || _tags.HasTag(uid, MimeMask);
    }

    private bool Visible(EntityUid viewer, EntityUid target, float range)
    {
        if (!TryComp<SpriteComponent>(target, out var sprite) || !sprite.AddToTree || sprite.Color.A < 0.1f
            || _containers.IsEntityInContainer(target)
            || TryComp<StealthComponent>(target, out var stealth) && _stealth.GetVisibility(target, stealth) < 0.9f)
            return false;

        if (_eyes.MainViewport != null)
        {
            var bounds = _eyes.GetWorldViewbounds();
            if (!bounds.Box.IsEmpty() && (!bounds.Contains(_transform.GetWorldPosition(target))
                || !TryComp<EyeComponent>(viewer, out var eye) || eye.Eye != _eyes.CurrentEye))
                return false;
        }

        return _examine.InRangeUnOccluded(viewer, target, range);
    }

    private void Stop()
    {
        if (_active == null)
            return;

        RestoreHead();
        _overlays.RemoveOverlay(_active);
        _active = null;
        _sound = _audio.Stop(_sound);
        _secondSound = _audio.Stop(_secondSound);
        _secondPlayed = false;
    }

    private void Reset()
    {
        Stop();
        _cooldowns.Clear();
        _remainingWhispers.Clear();
        _lastWhisper = null;
        _nearby.Clear();
        _clothing.Clear();
        _nextMildReaction = TimeSpan.Zero;
        _nextScan = TimeSpan.Zero;
    }
}
