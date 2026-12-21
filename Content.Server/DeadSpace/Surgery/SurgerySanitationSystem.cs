// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Numerics;
using Content.Server.Decals;
using Content.Shared.Actions;
using Content.Shared.Body.Organ;
using Content.Shared.Body.Part;
using Content.Shared.Buckle.Components;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.Decals;
using Content.Shared.Fluids.Components;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Item;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Overlays;
using Content.Shared.Tag;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using static Content.Shared.DeadSpace.Surgery.SurgerySanitationViewComponent;

namespace Content.Server.DeadSpace.Surgery;

[RegisterComponent]
public sealed partial class SurgerySanitationSensorComponent : Component
{
    public EntityUid? Action;
}

[RegisterComponent]
public sealed partial class SurgerySanitationSampleComponent : Component
{
    public TimeSpan Expires;
    public EntityCoordinates CenterPoint;
    public byte[] Levels = [];
    public float Total;
    public Dictionary<EntityUid, float> People = new();
}

public sealed partial class SurgerySanitationSystem : EntitySystem
{
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private DecalSystem _decals = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private TagSystem _tags = default!;
    [Dependency] private MobStateSystem _mobs = default!;

    private static readonly ProtoId<SurgerySterilePrototype> Default = "Default";
    private static readonly ProtoId<TagPrototype> Trash = "Trash";
    private static readonly ProtoId<TagPrototype> Glass = "GlassShard";
    private static readonly ProtoId<TagPrototype> Surgical = "SurgeryTool";
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);
    private readonly HashSet<EntityUid> _nearby = new();
    private readonly HashSet<Entity<SurgerySurfaceComponent>> _tables = new();
    private readonly float[] _heat = new float[Width * Width];
    private TimeSpan _next;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<ShowHealthIconsComponent, GetItemActionsEvent>(OnActions);
        SubscribeLocalEvent<ShowHealthIconsComponent, ToggleSurgerySanitationEvent>(OnToggle);
        SubscribeLocalEvent<ShowHealthIconsComponent, GotUnequippedEvent>(OnRemove);
    }

    private void OnActions(Entity<ShowHealthIconsComponent> ent, ref GetItemActionsEvent args)
    {
        if (args.SlotFlags != SlotFlags.EYES)
            return;

        var sensor = EnsureComp<SurgerySanitationSensorComponent>(ent);
        args.AddAction(ref sensor.Action, "ActionSurgerySanitation");
        SetEnabled(ent, args.User, true);
    }

    private void OnRemove(Entity<ShowHealthIconsComponent> ent, ref GotUnequippedEvent args)
    {
        if (args.Slot == "eyes")
            SetEnabled(ent, args.Equipee, false);
    }

    private void OnToggle(Entity<ShowHealthIconsComponent> ent, ref ToggleSurgerySanitationEvent args)
    {
        if (args.Handled || !_inventory.TryGetSlotEntity(args.Performer, "eyes", out var glasses) || glasses != ent.Owner)
            return;

        args.Handled = true;
        SetEnabled(ent, args.Performer, !HasComp<SurgerySanitationViewComponent>(args.Performer));
    }

    private void SetEnabled(EntityUid item, EntityUid user, bool enabled)
    {
        if (enabled)
            EnsureComp<SurgerySanitationViewComponent>(user).Glasses = item;
        else if (TryComp<SurgerySanitationViewComponent>(user, out var view) && view.Glasses == item)
            RemComp<SurgerySanitationViewComponent>(user);

        if (TryComp<SurgerySanitationSensorComponent>(item, out var sensor))
            _actions.SetToggled(sensor.Action, enabled);
    }

    public override void Update(float frameTime)
    {
        if (_timing.CurTime < _next)
            return;
        _next = _timing.CurTime + Interval;
        var viewers = EntityQueryEnumerator<SurgerySanitationViewComponent, ActorComponent>();
        while (viewers.MoveNext(out var user, out var view, out _))
        {
            if (!_inventory.TryGetSlotEntity(user, "eyes", out var item) || item != view.Glasses)
            {
                RemComp<SurgerySanitationViewComponent>(user);
                continue;
            }

            RefreshView(user, view);
        }
    }

    internal void RefreshView(EntityUid user, SurgerySanitationViewComponent view)
    {
        var transform = Transform(user);
        if (transform.MapUid == null)
            return;

        var origin = user;
        var closest = 16f;
        _tables.Clear();
        _lookup.GetEntitiesInRange(transform.Coordinates, 4f, _tables, LookupFlags.Uncontained);
        var position = _transform.GetWorldPosition(user);
        foreach (var table in _tables)
        {
            var distance = Vector2.DistanceSquared(position, _transform.GetWorldPosition(table.Owner));
            if (distance > closest || !_interaction.InRangeUnobstructed(user, table.Owner, range: 4f))
                continue;

            origin = table.Owner;
            closest = distance;
        }

        var sample = Sample(origin, _prototypes.Index(Default));
        var total = Level(sample.Total);
        var center = sample.CenterPoint;
        if (view.Grid == center.EntityId && view.Position == center.Position && total == view.Total
            && view.Levels.AsSpan().SequenceEqual(sample.Levels))
            return;

        view.Grid = center.EntityId;
        view.Position = center.Position;
        view.Total = total;
        view.Levels = sample.Levels;
        Dirty(user, view);
    }

    public float Exposure(EntityUid user, EntityUid patient, SurgerySterilePrototype rules, EntityUid? tool)
    {
        var table = TryComp<BuckleComponent>(patient, out var buckle)
            && buckle.BuckledTo is { } strap && HasComp<SurgerySurfaceComponent>(strap) ? strap : (EntityUid?) null;
        var sample = Sample(table ?? patient, rules);
        var total = sample.Total - sample.People.GetValueOrDefault(user) - sample.People.GetValueOrDefault(patient);
        var risk = Clothing(user, rules) + Math.Clamp(total, 0f, 25f);
        if (table == null)
            risk += rules.OffTable;
        if (tool is { } held && TryComp<SurgeryToolComponent>(held, out var instrument)
            && !HasComp<SurgeryOmnitoolComponent>(held) && (instrument.Improvised || !_tags.HasTag(held, Surgical)))
            risk += rules.Improvised;

        return risk;
    }

    private static byte Level(float amount) => (byte) Math.Clamp(MathF.Round(amount * 4f), 0f, 100f);

    internal SurgerySanitationSampleComponent Sample(EntityUid origin, SurgerySterilePrototype rules)
    {
        var sample = EnsureComp<SurgerySanitationSampleComponent>(origin);
        if (_timing.CurTime < sample.Expires)
            return sample;

        sample.Expires = _timing.CurTime + Interval;
        sample.Total = 0f;
        sample.People.Clear();
        Array.Clear(_heat);
        var levels = new byte[Width * Width];
        var center = _transform.GetMapCoordinates(origin);
        var transform = Transform(origin);
        var grid = transform.GridUid ?? transform.MapUid;
        sample.CenterPoint = grid is { } parent ? _transform.ToCoordinates(parent, center) : transform.Coordinates;
        var angle = grid is { } frame ? _transform.GetWorldRotation(frame) : Angle.Zero;
        for (var y = -Radius; y <= Radius; y++)
        for (var x = -Radius; x <= Radius; x++)
        {
            var target = new MapCoordinates(center.Position + angle.RotateVec(new Vector2(x, y)), center.MapId);
            if (x * x + y * y > Radius * Radius || !_interaction.InRangeUnobstructed(center, target, range: Radius + 0.1f))
                levels[Center + y * Width + x] = byte.MaxValue;
        }

        _nearby.Clear();
        _lookup.GetEntitiesInRange(origin, Radius + 0.5f, _nearby, LookupFlags.Uncontained);
        foreach (var uid in _nearby)
        {
            if (uid == origin || TerminatingOrDeleted(uid))
                continue;

            var delta = (-angle).RotateVec(_transform.GetWorldPosition(uid) - center.Position);
            var x = (int) MathF.Round(delta.X);
            var y = (int) MathF.Round(delta.Y);
            if (Math.Abs(x) > Radius || Math.Abs(y) > Radius || levels[Center + y * Width + x] == byte.MaxValue)
                continue;

            var source = Dirt(uid, origin, rules);
            if (source <= 0f)
                continue;

            var risk = AddDirt(sample, x, y, source);
            if (HasComp<MobStateComponent>(uid))
                sample.People[uid] = risk;
        }

        if (transform.GridUid is { } floor && TryComp<DecalGridComponent>(floor, out var decals))
            SampleFloor(floor, decals, sample, levels, rules);

        for (var i = 0; i < levels.Length; i++)
        {
            if (levels[i] != byte.MaxValue)
                levels[i] = Level(_heat[i]);
        }

        sample.Levels = levels;
        return sample;
    }

    private void SampleFloor(EntityUid grid, DecalGridComponent decals, SurgerySanitationSampleComponent sample,
        byte[] levels, SurgerySterilePrototype rules)
    {
        var center = sample.CenterPoint.Position - new Vector2(0.5f);
        var bounds = Box2.CenteredAround(center, new Vector2(Width));
        Span<bool> counted = stackalloc bool[Width * Width];
        counted.Clear();
        foreach (var (_, decal) in _decals.GetDecalsIntersecting(grid, bounds, decals))
        {
            if (!decal.Cleanable || !_prototypes.TryIndex<DecalPrototype>(decal.Id, out var prototype)
                || !prototype.Tags.Contains("dirty"))
                continue;

            var delta = decal.Coordinates - center;
            var x = (int) MathF.Round(delta.X);
            var y = (int) MathF.Round(delta.Y);
            if (Math.Abs(x) > Radius || Math.Abs(y) > Radius)
                continue;

            var index = Center + y * Width + x;
            if (levels[index] == byte.MaxValue || counted[index])
                continue;

            counted[index] = true;
            AddDirt(sample, x, y, rules.Trash);
        }
    }

    private float AddDirt(SurgerySanitationSampleComponent sample, int x, int y, float source)
    {
        var risk = source * (1f - 0.2f * MathF.Sqrt(x * x + y * y));
        sample.Total += risk;
        for (var dy = Math.Max(-Radius, y - 1); dy <= Math.Min(Radius, y + 1); dy++)
        for (var dx = Math.Max(-Radius, x - 1); dx <= Math.Min(Radius, x + 1); dx++)
            _heat[Center + dy * Width + dx] += dx == x && dy == y ? source * 2f : source * 0.5f;
        return risk;
    }

    private float Dirt(EntityUid uid, EntityUid origin, SurgerySterilePrototype rules)
    {
        if (HasComp<PuddleComponent>(uid))
            return rules.Puddle;
        if (HasComp<MobStateComponent>(uid))
        {
            if (TryComp<BuckleComponent>(uid, out var buckle) && buckle.BuckledTo == origin)
                return 0f;
            if (_mobs.IsDead(uid))
                return rules.BioWaste;
            return HasComp<LimbBodyComponent>(uid) ? Clothing(uid, rules) * rules.Bystander : rules.Animal;
        }
        if (HasComp<OrganComponent>(uid) || HasComp<BodyPartComponent>(uid))
            return rules.BioWaste;
        if (_tags.HasTag(uid, Trash) || _tags.HasTag(uid, Glass))
            return rules.Trash;
        if (!HasComp<ItemComponent>(uid) || Transform(uid).Anchored || HasComp<SurgerySupportLineComponent>(uid))
            return 0f;
        if (_tags.HasTag(uid, Surgical) && (!TryComp<SurgeryToolComponent>(uid, out var tool) || !tool.Improvised))
            return 0f;
        return rules.Clutter;
    }

    private float Clothing(EntityUid uid, SurgerySterilePrototype rules)
    {
        return (Wears(uid, "gloves", rules.Gloves) ? 0f : rules.NoGloves)
             + (Wears(uid, "mask", rules.Mask) ? 0f : rules.NoMask)
             + (Wears(uid, "head", rules.Head) ? 0f : rules.NoHead);
    }

    private bool Wears(EntityUid uid, string slot, List<string> allowed)
    {
        return _inventory.TryGetSlotEntity(uid, slot, out var worn)
            && (allowed.Count == 0 || MetaData(worn.Value).EntityPrototype is { } proto && allowed.Contains(proto.ID));
    }
}
