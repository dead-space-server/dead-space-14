// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.Popups;
using Content.Server.Stack;
using Content.Shared.Body.Organ;
using Content.Shared.Body.Part;
using Content.Shared.Body.Systems;
using Content.Shared.DeadSpace.Body.Limbs;
using Content.Shared.DeadSpace.Surgery;
using Content.Shared.DeadSpace.TheCircle.Obelisk;
using Content.Shared.DragDrop;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.NPC.Systems;
using Content.Shared.Stacks;
using Content.Shared.Storage;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.DeadSpace.TheCircle.Obelisk;

public sealed partial class CircleObeliskSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private CircleObeliskDropSystem _drop = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private NpcFactionSystem _faction = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedBodySystem _body = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private StackSystem _stack = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    private readonly HashSet<NetEntity> _busy = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CircleObeliskComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<CircleObeliskComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<CircleObeliskComponent, DragDropTargetEvent>(OnDragDrop);
        SubscribeLocalEvent<CircleObeliskComponent, ActivatableUIOpenAttemptEvent>(OnOpenAttempt);
        SubscribeLocalEvent<CircleObeliskComponent, BoundUIOpenedEvent>(OnOpened);

        Subs.BuiEvents<CircleObeliskComponent>(CircleObeliskUiKey.Key, subs =>
        {
            subs.Event<CircleObeliskCraftMessage>(OnCraft);
            subs.Event<CircleObeliskSmeltMessage>(OnSmelt);
        });
    }

    private void OnMapInit(Entity<CircleObeliskComponent> ent, ref MapInitEvent args)
    {
        if (!ent.Comp.AllOpen)
            return;

        foreach (var recipe in _prototype.EnumeratePrototypes<CircleObeliskRecipePrototype>())
        {
            ent.Comp.Made.Add(recipe.ID);
        }
    }

    private bool IsWelcome(Entity<CircleObeliskComponent> ent, EntityUid user)
    {
        return _faction.IsMember(user, ent.Comp.Faction);
    }

    private void OnOpenAttempt(Entity<CircleObeliskComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        if (args.Cancelled || IsWelcome(ent, args.User))
            return;

        args.Cancel();
        if (!args.Silent)
            _popup.PopupEntity(Loc.GetString("circle-obelisk-silent"), ent, args.User);
    }

    private void OnOpened(Entity<CircleObeliskComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateUi(ent);
    }

    private void UpdateUi(Entity<CircleObeliskComponent> ent)
    {
        _ui.SetUiState(ent.Owner, CircleObeliskUiKey.Key, new CircleObeliskState(
            new(ent.Comp.Stored),
            new(ent.Comp.Made),
            new(ent.Comp.Ordered),
            new(ent.Comp.Jobs)));
    }

    private void OnInteractUsing(Entity<CircleObeliskComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || !IsWelcome(ent, args.User))
            return;

        var fed = TryFeed(ent, args.Used);

        // A bag is emptied of everything the obelisk takes.
        if (!fed && TryComp<StorageComponent>(args.Used, out var storage))
        {
            foreach (var item in new List<EntityUid>(storage.Container.ContainedEntities))
            {
                fed |= TryFeed(ent, item);
            }
        }

        if (!fed)
            return;

        args.Handled = true;
        OnFed(ent, args.User);
    }

    private void OnDragDrop(Entity<CircleObeliskComponent> ent, ref DragDropTargetEvent args)
    {
        if (args.Handled || TerminatingOrDeleted(args.Dragged) || EntityManager.IsQueuedForDeletion(args.Dragged) ||
            !_drop.CanTake(args.Dragged))
            return;

        args.Handled = true;
        if (!IsWelcome(ent, args.User))
        {
            _popup.PopupEntity(Loc.GetString("circle-obelisk-silent"), ent, args.User);
            return;
        }

        if (!TryFeedBody(ent, args.Dragged))
        {
            _popup.PopupEntity(Loc.GetString("circle-obelisk-barren"), ent, args.User);
            return;
        }

        OnFed(ent, args.User);
    }

    private void OnFed(Entity<CircleObeliskComponent> ent, EntityUid user)
    {
        _audio.PlayPvs(ent.Comp.FeedSound, ent);
        _popup.PopupEntity(Loc.GetString("circle-obelisk-fed"), ent, user);
        UpdateUi(ent);
    }

    /// <summary>Takes every limb and organ the body still has. Its belongings are left beside the obelisk.</summary>
    private bool TryFeedBody(Entity<CircleObeliskComponent> ent, EntityUid body)
    {
        var fed = false;
        var head = false;
        foreach (var (partId, part) in _body.GetBodyChildren(body))
        {
            var taken = TakeFlesh(ent, partId, part);
            fed |= taken;
            head |= taken && part.PartType == BodyPartType.Head;
        }

        if (!fed)
            return false;

        if (head && TryComp<LimbBodyComponent>(body, out var limbs) && limbs.HasEars && !limbs.EarsGone)
            Add(ent, ent.Comp.Eardrums, _prototype.Index(ent.Comp.Eardrums).Amount);

        foreach (var item in new List<EntityUid>(_inventory.GetHandOrInventoryEntities(body)))
        {
            _transform.SetCoordinates(item, DropCoordinates(ent));
        }

        QueueDel(body);
        return true;
    }

    /// <summary>Counts one limb with the organs in it, but not the limbs attached to it.</summary>
    private bool TakeFlesh(Entity<CircleObeliskComponent> ent, EntityUid partId, BodyPartComponent part)
    {
        var taken = TryGetResource(ent, partId, out var resource);
        if (taken)
            Add(ent, resource, _prototype.Index(resource).Amount);

        foreach (var (organ, _) in _body.GetPartOrgans(partId, part))
        {
            if (!TryGetResource(ent, organ, out var inside))
                continue;

            Add(ent, inside, _prototype.Index(inside).Amount);
            taken = true;
        }

        return taken;
    }

    private bool TryFeed(Entity<CircleObeliskComponent> ent, EntityUid item)
    {
        // A deleted item stays until the end of the tick and must not be counted twice.
        if (TerminatingOrDeleted(item) || EntityManager.IsQueuedForDeletion(item))
            return false;

        if (!TryGetResource(ent, item, out var resource))
            return false;

        // The brain and the eyes come with the head, the hand with the arm.
        if (TryComp<BodyPartComponent>(item, out var limb))
        {
            foreach (var (partId, part) in _body.GetBodyPartChildren(item, limb))
            {
                TakeFlesh(ent, partId, part);
            }
        }
        else
        {
            Add(ent, resource, TryComp<StackComponent>(item, out var stack)
                ? _stack.GetCount((item, stack))
                : _prototype.Index(resource).Amount);
        }

        QueueDel(item);
        return true;
    }

    private static void Add(Entity<CircleObeliskComponent> ent, ProtoId<CircleObeliskResourcePrototype> resource, int amount)
    {
        ent.Comp.Stored[resource] = ent.Comp.Stored.GetValueOrDefault(resource) + amount;
    }

    private bool TryGetResource(
        Entity<CircleObeliskComponent> ent,
        EntityUid item,
        out ProtoId<CircleObeliskResourcePrototype> resource)
    {
        resource = default;
        var stack = CompOrNull<StackComponent>(item)?.StackTypeId;
        var part = CompOrNull<BodyPartComponent>(item)?.PartType;
        var organ = HasComp<OrganComponent>(item);
        if (stack == null && part == null && !organ)
            return false;

        if (stack == null && Prototype(item)?.ID is { } id)
        {
            foreach (var rejected in ent.Comp.RejectedFlesh)
            {
                if (id.Contains(rejected))
                    return false;
            }
        }

        foreach (var candidate in _prototype.EnumeratePrototypes<CircleObeliskResourcePrototype>())
        {
            if (candidate.Stack is { } wanted && stack == wanted ||
                candidate.Part is { } wantedPart && part == wantedPart ||
                candidate.Organ is { } wantedOrgan && organ &&
                SurgeryOrganKindComponent.Matches(EntityManager, item, wantedOrgan, false))
            {
                resource = candidate.ID;
                return true;
            }
        }

        return false;
    }

    private void OnCraft(Entity<CircleObeliskComponent> ent, ref CircleObeliskCraftMessage args)
    {
        if (!IsWelcome(ent, args.Actor) ||
            !_prototype.TryIndex(args.Recipe, out var recipe) ||
            !CircleObeliskRules.IsOpen(recipe.Requires, ent.Comp.Made) ||
            CircleObeliskRules.Left(recipe, ent.Comp.Ordered) == 0)
        {
            return;
        }

        var user = GetNetEntity(args.Actor);
        var queued = 0;
        foreach (var job in ent.Comp.Jobs)
        {
            if (job.User == user)
                queued++;
        }

        if (queued >= ent.Comp.MaxQueue || !CircleObeliskRules.TryPay(ent.Comp.Stored, recipe.Cost))
            return;

        if (recipe.Limit != null)
            ent.Comp.Ordered[recipe.ID] = ent.Comp.Ordered.GetValueOrDefault(recipe.ID) + 1;

        ent.Comp.Jobs.Add(new CircleObeliskJob(user, recipe.ID));
        UpdateUi(ent);
    }

    private void OnSmelt(Entity<CircleObeliskComponent> ent, ref CircleObeliskSmeltMessage args)
    {
        if (!IsWelcome(ent, args.Actor) ||
            !_prototype.TryIndex(args.Resource, out var resource) ||
            resource.Smelted is not { } smelted)
        {
            return;
        }

        var stored = ent.Comp.Stored.GetValueOrDefault(resource.ID);
        var amount = Math.Min(stored, ent.Comp.SmeltBatch);
        if (amount <= 0)
            return;

        ent.Comp.Stored[resource.ID] = stored - amount;
        _stack.SpawnMultipleAtPosition(smelted, amount, DropCoordinates(ent));
        _audio.PlayPvs(ent.Comp.FeedSound, ent);
        UpdateUi(ent);
    }

    private EntityCoordinates DropCoordinates(Entity<CircleObeliskComponent> ent)
    {
        return Transform(ent).Coordinates.Offset(ent.Comp.DropOffset);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<CircleObeliskComponent>();
        while (query.MoveNext(out var uid, out var obelisk))
        {
            if (obelisk.Jobs.Count > 0)
                UpdateJobs((uid, obelisk));
        }
    }

    private void UpdateJobs(Entity<CircleObeliskComponent> ent)
    {
        var changed = false;
        _busy.Clear();
        for (var i = 0; i < ent.Comp.Jobs.Count; i++)
        {
            // Only the first item of each user is being made.
            var job = ent.Comp.Jobs[i];
            if (!_busy.Add(job.User))
                continue;

            var recipe = _prototype.Index(job.Recipe);
            if (job.End is not { } end)
            {
                job.End = _timing.CurTime + recipe.Time;
                changed = true;
            }
            else if (_timing.CurTime >= end)
            {
                ent.Comp.Jobs.RemoveAt(i--);
                Finish(ent, recipe);
                changed = true;
            }
        }

        if (changed)
            UpdateUi(ent);
    }

    private void Finish(Entity<CircleObeliskComponent> ent, CircleObeliskRecipePrototype recipe)
    {
        ent.Comp.Made.Add(recipe.ID);
        for (var i = 0; i < recipe.Amount; i++)
        {
            Spawn(recipe.Product, DropCoordinates(ent));
        }

        _audio.PlayPvs(ent.Comp.FinishSound, ent);
    }
}
