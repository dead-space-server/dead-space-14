using Content.Client.DeadSpace.Genetics; // DS14
using Content.Shared.DeadSpace.Genetics; // DS14
using Content.Shared.GameTicking;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Robust.Client.Player;
using Robust.Shared.Player;

namespace Content.Client.Overlays;

/// <summary>
/// This is a base system to make it easier to enable or disabling UI elements based on whether or not the player has
/// some component, either on their controlled entity on some worn piece of equipment.
/// </summary>
public abstract partial class EquipmentHudSystem<T> : EntitySystem where T : IComponent
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private GeneticAnatomySystem _geneticAnatomy = default!; // DS14

    [ViewVariables]
    public bool IsActive { get; private set; }
    protected virtual SlotFlags TargetSlots => ~SlotFlags.POCKET;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<T, ComponentStartup>(OnStartup);
        SubscribeLocalEvent<T, ComponentRemove>(OnRemove);

        SubscribeLocalEvent<LocalPlayerAttachedEvent>(OnPlayerAttached);
        SubscribeLocalEvent<LocalPlayerDetachedEvent>(OnPlayerDetached);

        SubscribeLocalEvent<T, GotEquippedEvent>(OnCompEquip);
        SubscribeLocalEvent<T, GotUnequippedEvent>(OnCompUnequip);

        SubscribeLocalEvent<T, RefreshEquipmentHudEvent<T>>(OnRefreshComponentHud);
        SubscribeLocalEvent<T, InventoryRelayedEvent<RefreshEquipmentHudEvent<T>>>(OnRefreshEquipmentHud);

        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
        _geneticAnatomy.AnatomyChanged += OnAnatomyChanged; // DS14
    }

    // DS14-start
    public override void Shutdown()
    {
        _geneticAnatomy.AnatomyChanged -= OnAnatomyChanged;
        base.Shutdown();
    }
    // DS14-end

    private void Update(RefreshEquipmentHudEvent<T> ev)
    {
        IsActive = true;
        UpdateInternal(ev);
    }

    public void Deactivate()
    {
        if (!IsActive)
            return;

        IsActive = false;
        DeactivateInternal();
    }

    protected virtual void UpdateInternal(RefreshEquipmentHudEvent<T> args) { }

    protected virtual void DeactivateInternal() { }

    private void OnStartup(Entity<T> ent, ref ComponentStartup args)
    {
        RefreshOverlay();
    }

    private void OnRemove(Entity<T> ent, ref ComponentRemove args)
    {
        RefreshOverlay();
    }

    private void OnPlayerAttached(LocalPlayerAttachedEvent args)
    {
        RefreshOverlay();
    }

    private void OnPlayerDetached(LocalPlayerDetachedEvent args)
    {
        if (_player.LocalSession?.AttachedEntity is null)
            Deactivate();
    }

    private void OnCompEquip(Entity<T> ent, ref GotEquippedEvent args)
    {
        RefreshOverlay();
    }

    private void OnCompUnequip(Entity<T> ent, ref GotUnequippedEvent args)
    {
        RefreshOverlay();
    }

    private void OnRoundRestart(RoundRestartCleanupEvent args)
    {
        Deactivate();
    }

    // DS14-start
    private void OnAnatomyChanged(EntityUid body)
    {
        var local = _player.LocalSession?.AttachedEntity;
        if (local == body || CompOrNull<GeneticSecondaryHeadComponent>(local)?.Body == body)
            RefreshOverlay();
    }
    // DS14-end

    protected virtual void OnRefreshEquipmentHud(Entity<T> ent, ref InventoryRelayedEvent<RefreshEquipmentHudEvent<T>> args)
    {
        OnRefreshComponentHud(ent, ref args.Args);
    }

    protected virtual void OnRefreshComponentHud(Entity<T> ent, ref RefreshEquipmentHudEvent<T> args)
    {
        args.Active = true;
        args.Components.Add(ent.Comp);
    }

    protected void RefreshOverlay()
    {
        if (_player.LocalSession?.AttachedEntity is not { } entity)
            return;

        var ev = new RefreshEquipmentHudEvent<T>(TargetSlots);
        RaiseLocalEvent(entity, ref ev);

        // DS14-start
        var body = CompOrNull<GeneticSecondaryHeadComponent>(entity)?.Body ?? entity;
        if (TryComp<GeneticPhenotypeComponent>(body, out var phenotype))
        {
            if (body != entity)
                RaiseLocalEvent(body, ref ev);

            if (phenotype.PrimaryHead is { } primary && primary != entity && Exists(primary))
                RaiseLocalEvent(primary, ref ev);

            foreach (var head in phenotype.SecondaryHeads)
            {
                if (head != entity && Exists(head))
                    RaiseLocalEvent(head, ref ev);
            }
        }
        // DS14-end

        if (ev.Active)
            Update(ev);
        else
            Deactivate();
    }
}
