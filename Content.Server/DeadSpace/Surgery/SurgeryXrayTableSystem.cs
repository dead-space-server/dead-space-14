// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Verbs;
using Content.Shared.Buckle;
using Content.Shared.Buckle.Components;
using Content.Shared.DeadSpace.Surgery;

namespace Content.Server.DeadSpace.Surgery;

public sealed partial class SurgeryXrayTableSystem : EntitySystem
{
    [Dependency] private SharedBuckleSystem _buckle = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SurgeryXrayTableComponent, GetVerbsEvent<AlternativeVerb>>(OnVerbs);
        SubscribeLocalEvent<SurgeryXrayTableComponent, StrappedEvent>(OnStrapped);
        SubscribeLocalEvent<SurgeryXrayTableComponent, UnstrappedEvent>(OnUnstrapped);
    }

    private void OnVerbs(Entity<SurgeryXrayTableComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !CanTilt(ent.Owner))
            return;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString(ent.Comp.Raised ? "neuro-recline" : "neuro-raise"),
            Act = () =>
            {
                if (!CanTilt(ent.Owner))
                    return;
                ent.Comp.Raised = !ent.Comp.Raised;
                Dirty(ent);
                _buckle.SetSurgeryPosition(ent.Owner, ent.Comp.Raised);
            },
        });
    }

    private bool CanTilt(EntityUid table)
    {
        if (Patient(table) is not { } patient)
            return true;
        if (HasComp<SurgeryProneComponent>(patient))
            return false;
        if (TryComp<SurgerySiteComponent>(patient, out var site) && !site.Done)
        {
            foreach (var layer in site.Layers)
            {
                if (layer.Retracted || layer.Integrity < 1f)
                    return false;
            }
        }
        return true;
    }

    private void OnStrapped(Entity<SurgeryXrayTableComponent> ent, ref StrappedEvent args)
    {
        if (ent.Comp.Raised)
            _buckle.SetSurgeryPosition(ent.Owner, true);
        ent.Comp.Lit = true;
        Dirty(ent);
    }

    private void OnUnstrapped(Entity<SurgeryXrayTableComponent> ent, ref UnstrappedEvent args)
    {
        ent.Comp.Lit = Patient(ent.Owner) != null;
        Dirty(ent);
    }

    private EntityUid? Patient(EntityUid table)
    {
        var query = EntityQueryEnumerator<BuckleComponent>();
        while (query.MoveNext(out var uid, out var buckle))
        {
            if (buckle.BuckledTo == table)
                return uid;
        }

        return null;
    }
}
