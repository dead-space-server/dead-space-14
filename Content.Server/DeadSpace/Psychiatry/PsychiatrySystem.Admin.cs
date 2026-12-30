// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Server.DeadSpace.Body.Neurology;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Body.Neurology;
using Content.Shared.DeadSpace.Psychiatry;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Nutrition;

namespace Content.Server.DeadSpace.Psychiatry;

public enum AdminBrainInjury : byte
{
    None,
    Hematoma,
    Edema,
    Necrosis,
    ShortCircuit,
    Overheat,
    Burnout,
}

[RegisterComponent]
public sealed partial class AdminPsychiatrySampleComponent : Component
{
    [DataField] public bool Positronic;
    [DataField] public SchizophreniaStage Stage;
    [DataField] public BrainFunction[] Functions = [];
    [DataField] public AdminBrainInjury Injury;
}

public sealed partial class PsychiatrySystem
{
    private void InitializeAdminSamples()
    {
        SubscribeLocalEvent<AdminPsychiatrySampleComponent, IngestedEvent>(OnAdminPill);
        SubscribeLocalEvent<AdminPsychiatrySampleComponent, UseInHandEvent>(OnAdminChip);
        SubscribeLocalEvent<AdminPsychiatrySampleComponent, AfterInteractEvent>(OnAdminChipInteract);
    }

    private void OnAdminPill(Entity<AdminPsychiatrySampleComponent> ent, ref IngestedEvent args)
    {
        if (!ent.Comp.Positronic)
            ApplySample(ent, args.Target, args.User);
    }

    private void OnAdminChip(Entity<AdminPsychiatrySampleComponent> ent, ref UseInHandEvent args)
    {
        if (!ent.Comp.Positronic || args.Handled)
            return;

        args.Handled = true;
        UseAdminChip(ent, args.User);
    }

    private void OnAdminChipInteract(Entity<AdminPsychiatrySampleComponent> ent, ref AfterInteractEvent args)
    {
        if (!ent.Comp.Positronic || args.Handled || !args.CanReach || args.Target != args.User)
            return;

        args.Handled = true;
        UseAdminChip(ent, args.User);
    }

    private void UseAdminChip(Entity<AdminPsychiatrySampleComponent> ent, EntityUid user)
    {
        if (!TerminatingOrDeleted(ent.Owner) && !EntityManager.IsQueuedForDeletion(ent.Owner) &&
            ApplySample(ent, user, user))
            QueueDel(ent.Owner);
    }

    private bool ApplySample(Entity<AdminPsychiatrySampleComponent> ent, EntityUid target, EntityUid user)
    {
        var sample = ent.Comp;
        if (IsDead(target) || sample.Positronic != IsPositronic(target) ||
            _neurology.Tissue(target) is not { } brain ||
            sample.Positronic != (brain.Shape == BrainShape.Processor))
        {
            _popup.PopupEntity(Loc.GetString(sample.Positronic ? "psy-admin-needs-ipc" : "psy-admin-needs-brain"), user, user);
            return false;
        }

        if (sample.Injury != AdminBrainInjury.None)
        {
            ApplySampleInjury(target, brain, sample.Injury);
            _adminLog.Add(LogType.Damaged, LogImpact.High,
                $"{ToPrettyString(user):player} applied {sample.Injury} to {ToPrettyString(target):target} with {ToPrettyString(ent.Owner):item}");
            return true;
        }

        if (sample.Stage == SchizophreniaStage.None)
        {
            ClearIllness(target, "admin-sample");
            return true;
        }

        if (!sample.Positronic && IsMindShielded(target))
        {
            _popup.PopupEntity(Loc.GetString("psy-admin-shielded"), user, user);
            return false;
        }

        var foci = 0;
        foreach (var function in sample.Functions)
        {
            var index = Array.IndexOf(brain.Functions, function);
            if (index < 0)
                return false;
            foci |= BrainMap.Bit(index + ((int) function % 2) * BrainMap.Half);
        }

        var illness = EnsureComp<SchizophreniaComponent>(target);
        illness.Foci = foci;
        ClearPhantom((target, illness));
        illness.NextPhantom = TimeSpan.Zero;
        illness.NextUnrealSound = TimeSpan.Zero;
        var kind = sample.Positronic ? PsychiatryIllnessKind.Cyberpsychosis : PsychiatryIllnessKind.Schizophrenia;
        ApplyNew(target, sample.Stage, true, MetaData(ent.Owner).EntityPrototype!.ID, kind);
        return true;
    }

    private void ApplySampleInjury(EntityUid target, BrainTissueComponent brain, AdminBrainInjury injury)
    {
        var head = EnsureComp<CranialComponent>(target);
        switch (injury)
        {
            case AdminBrainInjury.Hematoma:
                head.Bleeding |= BrainMap.Bit(1);
                head.Blood[1] = Math.Max(head.Blood[1], (byte) 45);
                break;
            case AdminBrainInjury.Edema:
                head.Swelling[4] = Math.Max(head.Swelling[4], (byte) 35);
                break;
            case AdminBrainInjury.Necrosis:
                _neurology.Injure(brain, 8, BrainMap.Destroyed);
                break;
            case AdminBrainInjury.ShortCircuit:
                _neurology.Injure(brain, 5, 1);
                break;
            case AdminBrainInjury.Overheat:
                _neurology.Injure(brain, 6, 1);
                brain.Heat[6] = Math.Max(brain.Heat[6], BrainMap.Overheated);
                brain.Hot |= BrainMap.Bit(6);
                break;
            case AdminBrainInjury.Burnout:
                _neurology.Injure(brain, 4, BrainMap.Destroyed);
                break;
        }

        _neurology.Refresh(target, head, brain);
        if (brain.Shape == BrainShape.Processor)
        {
            var changed = new ProcessorFaultChangedEvent();
            RaiseLocalEvent(target, ref changed);
        }
    }
}
