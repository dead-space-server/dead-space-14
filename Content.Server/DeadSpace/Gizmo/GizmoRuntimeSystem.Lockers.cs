// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Robust.Shared.Containers;
using Device = Robust.Shared.GameObjects.Entity<Content.Server.DeadSpace.Gizmo.GizmoRuntimeComponent>;

namespace Content.Server.DeadSpace.Gizmo;

[RegisterComponent]
public sealed partial class GizmoLedgerComponent : Component
{
    internal sealed record Entry(EntityUid Item, NetEntity Number, EntityUid User, string Tool, string Recipient, TimeSpan Issued,
        TimeSpan? Returned = null);
    internal readonly List<Entry> Loans = new();
}

public sealed partial class GizmoRuntimeSystem
{
    private static bool ManagedBay(GizmoRuntimeComponent r, string name) =>
        GizmoWidget.IsBay(name) && r.Layout?.Elements.Any(n => n.Kind == "slot" && n.Source == name) == true;

    private EntityUid? BayItem(Device dev, string name) =>
        _container.TryGetContainer(dev, BinPrefix + name, out var bin) && bin.ContainedEntities.Count > 0
            ? bin.ContainedEntities[0] : null;

    private bool TransferBay(Device dev, EntityUid user, string name)
    {
        if (MetaData(dev).EntityPrototype?.ID != "GizmoCaseSafe" || !ManagedBay(dev.Comp, name) ||
            !TryComp<GizmoCaseComponent>(dev, out var body) || body.Locked || Restricted(dev, "people"))
            return false;
        var ledger = EnsureComp<GizmoLedgerComponent>(dev);
        var now = _timing.CurTime;
        if (BayItem(dev, name) is { } item)
        {
            if (ledger.Loans.Count >= 64)
            {
                var old = ledger.Loans.FindIndex(x => x.Returned != null || TerminatingOrDeleted(x.Item));
                if (old < 0)
                    return false;
                ledger.Loans.RemoveAt(old);
            }
            if (!_hands.TryPickupAnyHand(user, item))
                return false;
            ledger.Loans.Add(new(item, GetNetEntity(item), user, Name(item), Name(user), now));
            Interaction(dev, "issue", user, item, name);
        }
        else
        {
            if (!_hands.TryGetActiveItem(user, out var active) || active is not { } held || !Loose(held) ||
                HasComp<GizmoBoardComponent>(held) || HasComp<GizmoDiskComponent>(held))
                return false;
            body.Compartments[name] = 1;
            var bin = _container.EnsureContainer<Container>(dev.Owner, BinPrefix + name);
            if (!FitsBin(dev, held, bin) || !_hands.TryDropIntoContainer(user, held, bin))
                return false;
            var index = ledger.Loans.FindLastIndex(x => x.Returned == null && x.Item == held);
            if (index >= 0)
                ledger.Loans[index] = ledger.Loans[index] with { Returned = now };
            Interaction(dev, index >= 0 ? "return" : "stock", user, held, name);
        }
        body.Loaded = Compartments(dev).Any(b => b.ContainedEntities.Count != 0);
        Dirty(dev, body);
        return true;
    }

    internal string Ledger(Device dev, EntityUid user)
    {
        if (TerminatingOrDeleted(user) || Restricted(dev, "people") || !TryComp<GizmoLedgerComponent>(dev, out var ledger))
            return "";
        var all = dev.Comp.Operator == user || Permitted(dev, user, "Quartermaster");
        return string.Join("\n", ledger.Loans.Where(l => all || l.User == user)
            .OrderBy(l => l.Returned != null).ThenByDescending(l => l.Issued).Take(64)
            .Select(l => $"{l.Issued:hh\\:mm\\:ss}  {GizmoLabel(l.Tool)} #{l.Number}  {GizmoLabel(l.Recipient)}  " +
                (l.Returned is { } time ? $"✓ {time:hh\\:mm\\:ss}" : "…")));
    }

    private static string GizmoLabel(string text) => new(text.Where(c => !char.IsControl(c)).Take(32).ToArray());
}
