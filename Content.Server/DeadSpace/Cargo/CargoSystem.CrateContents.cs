// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Shared.Cargo;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Containers;
using Content.Shared.EntityTable;
using Content.Shared.EntityTable.EntitySelectors;
using Content.Shared.EntityTable.ValueSelector;
using Content.Shared.Storage.Components;
using Content.Shared.VendingMachines;
using Content.Shared.VendingMachines.Components;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server.Cargo.Systems;

/// <summary>
/// Supply crates whose fixed contents can be left out of an order, each line taking its share off the cost.
/// </summary>
public sealed partial class CargoSystem
{
    [Dependency] private EntityTableSystem _crateTables = default!;

    // Nested fills deeper than this are not priced.
    private const int CrateContentsDepth = 3;

    private readonly Dictionary<string, List<CargoCrateLine>> _crateLines = new();

    // Products whose lines are the goods of a vending machine restock box.
    private readonly HashSet<string> _restockProducts = new();

    private void InitializeCrateContents()
    {
        SubscribeLocalEvent<CargoOrderConsoleComponent, CargoConsoleCrateContentsRequestMessage>(OnCrateContentsRequest);
        SubscribeLocalEvent<VendingRestockFilterComponent, PriceCalculationEvent>(OnFilteredRestockPrice);
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(_ =>
        {
            _crateLines.Clear();
            _restockProducts.Clear();
        });
    }

    private void OnCrateContentsRequest(Entity<CargoOrderConsoleComponent> ent, ref CargoConsoleCrateContentsRequestMessage args)
    {
        if (!_protoMan.TryIndex<CargoProductPrototype>(args.ProductId, out var product) ||
            !GetAvailableProducts(ent).Contains(args.ProductId))
            return;

        _uiSystem.ServerSendUiMessage(ent.Owner, args.UiKey, new CargoConsoleCrateContentsMessage(product.ID, GetCrateLines(product)), args.Actor);
    }

    /// <summary>
    /// Lines of the product's crate that can be left out. Empty if the crate has less than two.
    /// </summary>
    public List<CargoCrateLine> GetCrateLines(CargoProductPrototype product)
    {
        if (_crateLines.TryGetValue(product.ID, out var cached))
            return cached;

        var lines = new List<CargoCrateLine>();
        _crateLines[product.ID] = lines;

        if (!_protoMan.TryIndex(product.Product, out var crate))
            return lines;

        var fixedLines = new List<(EntProtoId Id, int Amount)>();
        if (crate.TryGetComponent<StorageFillComponent>(out var fill, Factory))
        {
            foreach (var entry in fill.Contents)
            {
                if (entry.PrototypeId is { } id && entry.SpawnProbability >= 1f && entry.GroupId == null && entry.MaxAmount <= entry.Amount && entry.Amount > 0)
                    AddCrateLine(fixedLines, id, entry.Amount);
            }
        }

        if (crate.TryGetComponent<EntityTableContainerFillComponent>(out var tables, Factory))
        {
            foreach (var table in tables.Containers.Values)
            {
                CollectFixedLines(table, fixedLines);
            }
        }

        // A crate holding just restock boxes of one kind: the lines are the goods all of them bring.
        EntityPrototype? restockProto = null;
        var boxes = 1;
        if (crate.TryGetComponent<VendingMachineRestockComponent>(out _, Factory))
            restockProto = crate;
        else if (fixedLines is [var only]
                 && _protoMan.TryIndex(only.Id, out EntityPrototype? box)
                 && box.TryGetComponent<VendingMachineRestockComponent>(out _, Factory))
        {
            restockProto = box;
            boxes = only.Amount;
        }

        var restockMode = false;
        if (restockProto != null &&
            restockProto.TryGetComponent<VendingMachineRestockComponent>(out var restock, Factory) &&
            RestockPack(restock) is { } pack)
        {
            restockMode = true;
            fixedLines.Clear();
            foreach (var (id, amount) in pack.StartingInventory)
            {
                if (amount > 0 && _protoMan.HasIndex<EntityPrototype>(id))
                    AddCrateLine(fixedLines, id, (int) amount * boxes);
            }
        }

        if (fixedLines.Count < 2)
            return lines;

        if (restockMode)
            _restockProducts.Add(product.ID);

        // The whole crate as it comes: the crate itself and the expected value of everything in it, random parts included.
        var total = EstimateWithContents(crate, 0);
        if (total <= 0)
            return lines;

        var values = new List<double>();
        foreach (var (id, _) in fixedLines)
        {
            // Restock goods are priced the way the box itself is: by their own estimate, without contents.
            values.Add(!_protoMan.TryIndex(id, out var proto) ? 0
                : restockMode ? _pricing.GetEstimatedPrice(proto)
                : EstimateWithContents(proto, 1));
        }

        // Goods without a price count as average ones. Together they never weigh more than the markup of the crate,
        // or leaving them out would make the order cheaper than what the rest sells for.
        var unpriced = 0;
        var priced = 0;
        var pricedValue = 0.0;
        for (var i = 0; i < fixedLines.Count; i++)
        {
            if (values[i] > 0)
            {
                priced += fixedLines[i].Amount;
                pricedValue += values[i] * fixedLines[i].Amount;
            }
            else
                unpriced += fixedLines[i].Amount;
        }

        var fallback = 0.0;
        if (unpriced > 0)
        {
            fallback = Math.Max(0, product.Cost - total) / unpriced;
            if (priced > 0)
                fallback = Math.Min(fallback, pricedValue / priced);
        }

        total += fallback * unpriced;
        for (var i = 0; i < fixedLines.Count; i++)
        {
            var (id, amount) = fixedLines[i];
            var value = amount * (values[i] > 0 ? values[i] : fallback);
            lines.Add(new CargoCrateLine(id, amount, (int) Math.Floor(product.Cost * Math.Min(1, value / total))));
        }

        return lines;
    }

    private static void AddCrateLine(List<(EntProtoId Id, int Amount)> lines, EntProtoId id, int amount)
    {
        var index = lines.FindIndex(l => l.Id == id);
        if (index < 0)
            lines.Add((id, amount));
        else
            lines[index] = (id, lines[index].Amount + amount);
    }

    /// <summary>
    /// Entities a table always spawns in the same number, reached through selectors that always pick everything.
    /// </summary>
    private static void CollectFixedLines(EntityTableSelector selector, List<(EntProtoId Id, int Amount)> lines)
    {
        if (selector.Prob < 1 || selector.Conditions.Count > 0 || selector.Rolls is not ConstantNumberSelector { Value: 1 })
            return;

        switch (selector)
        {
            case AllSelector all:
                foreach (var child in all.Children)
                {
                    CollectFixedLines(child, lines);
                }
                break;
            case EntSelector { Amount: ConstantNumberSelector { Value: > 0 } amount } ent:
                AddCrateLine(lines, ent.Id, amount.Value);
                break;
        }
    }

    /// <summary>
    /// Estimated sell price of a prototype together with the expected contents of its fills.
    /// </summary>
    private double EstimateWithContents(EntityPrototype proto, int depth)
    {
        var price = _pricing.GetEstimatedPrice(proto);
        // A restock box sells for its most valuable pack, see VendingMachineSystem.
        if (proto.TryGetComponent<VendingMachineRestockComponent>(out var restock, Factory) && RestockPack(restock) is { } pack)
            price += PackValue(pack);

        if (depth >= CrateContentsDepth)
            return price;

        if (proto.TryGetComponent<StorageFillComponent>(out var fill, Factory))
        {
            foreach (var entry in fill.Contents)
            {
                if (entry.PrototypeId is not { } id || !_protoMan.TryIndex(id, out var child))
                    continue;

                var amount = entry.MaxAmount > entry.Amount ? (entry.Amount + entry.MaxAmount) / 2.0 : entry.Amount;
                price += Math.Min(1, entry.SpawnProbability) * amount * EstimateWithContents(child, depth + 1);
            }
        }

        if (proto.TryGetComponent<EntityTableContainerFillComponent>(out var tables, Factory))
        {
            foreach (var table in tables.Containers.Values)
            {
                foreach (var (id, amount) in _crateTables.AverageSpawns(table))
                {
                    if (_protoMan.TryIndex(id, out var child))
                        price += amount * EstimateWithContents(child, depth + 1);
                }
            }
        }

        return price;
    }

    /// <summary>
    /// Takes the left out lines off the order's price. False if the selection is not valid for the product.
    /// </summary>
    private bool TryApplyCrateRemovals(CargoProductPrototype product, List<int>? removed, CargoOrderData order)
    {
        if (removed is not { Count: > 0 })
            return true;

        var lines = GetCrateLines(product);
        if (removed.Count > lines.Count)
            return false;

        var picked = new HashSet<int>(removed);
        // Something has to stay in the crate.
        if (picked.Count >= lines.Count || picked.Any(i => i < 0 || i >= lines.Count))
            return false;

        order.RemovedContents = picked.Order().Select(i => lines[i]).ToList();
        order.RemovedFromRestock = _restockProducts.Contains(product.ID);
        order.Price = Math.Max(0, product.Cost - order.RemovedContents.Sum(l => l.Discount));
        return true;
    }

    /// <summary>
    /// Deletes the left out contents from a freshly spawned crate.
    /// </summary>
    private void RemoveCrateContents(EntityUid crate, CargoOrderData order)
    {
        if (order.RemovedContents is not { } removed || !TryComp<ContainerManagerComponent>(crate, out var manager))
            return;

        if (order.RemovedFromRestock)
        {
            var boxes = FindRestockBoxes(crate, manager);
            foreach (var box in boxes)
            {
                var filter = EnsureComp<VendingRestockFilterComponent>(box);
                foreach (var line in removed)
                {
                    filter.Removed[line.Id] = (uint) (line.Amount / boxes.Count);
                }

                Dirty(box, filter);
            }

            return;
        }

        foreach (var line in removed)
        {
            var left = line.Amount;
            foreach (var container in manager.Containers.Values)
            {
                foreach (var item in container.ContainedEntities.ToArray())
                {
                    if (left <= 0)
                        break;

                    if (MetaData(item).EntityPrototype?.ID != line.Id.Id)
                        continue;

                    Del(item);
                    left--;
                }
            }
        }
    }

    private List<EntityUid> FindRestockBoxes(EntityUid crate, ContainerManagerComponent manager)
    {
        if (HasComp<VendingMachineRestockComponent>(crate))
            return [crate];

        var boxes = new List<EntityUid>();
        foreach (var container in manager.Containers.Values)
        {
            foreach (var item in container.ContainedEntities)
            {
                if (HasComp<VendingMachineRestockComponent>(item))
                    boxes.Add(item);
            }
        }

        return boxes;
    }

    /// <summary>
    /// The pack a restock box is priced by: its most valuable one.
    /// </summary>
    private VendingMachineInventoryPrototype? RestockPack(VendingMachineRestockComponent restock)
    {
        VendingMachineInventoryPrototype? best = null;
        var bestValue = double.MinValue;
        foreach (var id in restock.CanRestock)
        {
            if (!_protoMan.TryIndex<VendingMachineInventoryPrototype>(id, out var pack))
                continue;

            var value = PackValue(pack);
            if (value > bestValue)
            {
                best = pack;
                bestValue = value;
            }
        }

        return best;
    }

    private double PackValue(VendingMachineInventoryPrototype pack)
    {
        var value = 0.0;
        foreach (var (id, amount) in pack.StartingInventory)
        {
            if (_protoMan.TryIndex<EntityPrototype>(id, out var proto))
                value += _pricing.GetEstimatedPrice(proto) * amount;
        }

        return value;
    }

    /// <summary>
    /// A box ordered without some goods sells for that much less.
    /// </summary>
    private void OnFilteredRestockPrice(Entity<VendingRestockFilterComponent> ent, ref PriceCalculationEvent args)
    {
        foreach (var (id, amount) in ent.Comp.Removed)
        {
            if (_protoMan.TryIndex<EntityPrototype>(id, out var proto))
                args.Price -= _pricing.GetEstimatedPrice(proto) * amount;
        }
    }
}
