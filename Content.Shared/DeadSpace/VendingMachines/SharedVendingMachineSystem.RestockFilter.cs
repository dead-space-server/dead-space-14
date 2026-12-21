// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.VendingMachines.Components;

namespace Content.Shared.VendingMachines;

public abstract partial class SharedVendingMachineSystem
{
    /// <summary>
    /// Restocks the machine from the box, bringing less of the goods the box was ordered without.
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

        if (!_prototypeManager.TryIndex(ent.Comp.PackPrototypeId, out VendingMachineInventoryPrototype? pack))
            return;

        foreach (var (id, amount) in before)
        {
            if (!ent.Comp.Inventory.TryGetValue(id, out var entry) || !pack.StartingInventory.TryGetValue(id, out var full))
                continue;

            var removed = filter.Removed[id];
            var brought = full > removed ? full - removed : 0;
            if (amount == null && brought == 0)
                ent.Comp.Inventory.Remove(id);
            else if (brought == 0)
                entry.Amount = amount ?? 0;
            else
                entry.Amount = Math.Min(entry.Amount, (amount ?? 0) + brought);
        }

        Dirty(ent);
    }
}
