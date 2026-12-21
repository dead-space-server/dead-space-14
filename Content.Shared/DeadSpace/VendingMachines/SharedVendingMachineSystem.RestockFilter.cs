// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.VendingMachines.Components;

namespace Content.Shared.VendingMachines;

public abstract partial class SharedVendingMachineSystem
{
    /// <summary>
    /// Restocks the machine from the box, leaving the goods the box was ordered without as they were.
    /// </summary>
    private void RestockFiltered(Entity<VendingMachineComponent> ent, EntityUid box)
    {
        if (!TryComp<VendingRestockFilterComponent>(box, out var filter) || filter.Removed.Count == 0)
        {
            TryRestockInventory(ent, ent.Comp);
            return;
        }

        var before = new Dictionary<string, uint?>();
        foreach (var id in filter.Removed.Keys)
        {
            before[id] = ent.Comp.Inventory.TryGetValue(id, out var entry) ? entry.Amount : null;
        }

        TryRestockInventory(ent, ent.Comp);

        foreach (var (id, amount) in before)
        {
            if (!ent.Comp.Inventory.TryGetValue(id, out var entry))
                continue;

            if (amount is { } kept)
                entry.Amount = kept;
            else
                ent.Comp.Inventory.Remove(id);
        }

        Dirty(ent);
    }
}
