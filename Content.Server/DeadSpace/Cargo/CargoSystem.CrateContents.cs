// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.Storage.EntitySystems;
using Content.Shared.Cargo;
using Content.Shared.Cargo.Components;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Containers;
using Content.Shared.EntityTable;
using Content.Shared.EntityTable.EntitySelectors;
using Content.Shared.EntityTable.ValueSelector;
using Content.Shared.Item;
using Content.Shared.Storage.Components;
using Content.Shared.VendingMachines;
using Content.Shared.VendingMachines.Components;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;

namespace Content.Server.Cargo.Systems;

/// <summary>
/// Supply crates whose fixed contents can be ordered in other amounts, each line changing the cost by its share.
/// </summary>
public sealed partial class CargoSystem
{
    [Dependency] private EntityTableSystem _crateTables = default!;
    [Dependency] private EntityStorageSystem _crateStorage = default!;

    // Nested fills deeper than this are not priced.
    private const int CrateContentsDepth = 3;

    // The most items an ordered crate can be asked to hold.
    private const int CrateMaxItems = 30;

    // Weight of goods that are not items, that of the largest item size.
    private const int CrateBulkyWeight = 32;

    private readonly Dictionary<string, (List<CargoCrateLine> Lines, int MaxItems)> _crateLines = new();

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

        var (lines, maxItems) = GetCrateLines(product);
        _uiSystem.ServerSendUiMessage(ent.Owner, args.UiKey, new CargoConsoleCrateContentsMessage(product.ID, lines, maxItems), args.Actor);
    }

    /// <summary>
    /// Lines of the product's crate that can be changed, and the most items they can have together.
    /// Empty if there is nothing to change.
    /// </summary>
    public (List<CargoCrateLine> Lines, int MaxItems) GetCrateLines(CargoProductPrototype product)
    {
        if (_crateLines.TryGetValue(product.ID, out var cached))
            return cached;

        return _crateLines[product.ID] = BuildCrateLines(product);
    }

    private (List<CargoCrateLine> Lines, int MaxItems) BuildCrateLines(CargoProductPrototype product)
    {
        var lines = new List<CargoCrateLine>();
        if (!_protoMan.TryIndex(product.Product, out var crate))
            return (lines, 0);

        // Everything that can come in the crate, random parts included.
        var spawns = 0.0;

        var fixedLines = new List<(EntProtoId Id, int Amount)>();
        if (crate.TryGetComponent<StorageFillComponent>(out var fill, Factory))
        {
            foreach (var entry in fill.Contents)
            {
                spawns += Math.Max(entry.Amount, entry.MaxAmount);
                if (entry.PrototypeId is { } id && entry.SpawnProbability >= 1f && entry.GroupId == null && entry.MaxAmount <= entry.Amount && entry.Amount > 0 && _protoMan.HasIndex<EntityPrototype>(id))
                    AddCrateLine(fixedLines, id, entry.Amount);
            }
        }

        if (crate.TryGetComponent<EntityTableContainerFillComponent>(out var tables, Factory))
        {
            foreach (var table in tables.Containers.Values)
            {
                CollectFixedLines(table, fixedLines);
                spawns += _crateTables.AverageSpawns(table).Sum(e => e.Item2);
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

        if (fixedLines.Count == 0)
            return (lines, 0);

        // Only what lies in the crate itself can be added to: goods of a restock box are not items yet.
        var items = fixedLines.Sum(l => l.Amount);
        var maxItems = items;
        if (!restockMode && crate.TryGetComponent<EntityStorageComponent>(out var storage, Factory))
        {
            var random = (int) Math.Ceiling(spawns - items);
            maxItems = Math.Max(items, Math.Min(CrateMaxItems, storage.Capacity) - random);
        }

        // The crate itself and the expected value of everything in it, random parts included.
        var total = EstimateWithContents(crate, 0);
        if (maxItems < 2 || total <= 0)
            return (lines, 0);

        if (restockMode)
            _restockProducts.Add(product.ID);

        var values = new List<double>();
        var weights = new List<int>();
        double pricedValue = 0, pricedWeight = 0, unpricedWeight = 0;
        foreach (var (id, amount) in fixedLines)
        {
            var proto = _protoMan.Index(id);
            // Restock goods are priced the way the box itself is: by their own estimate, without contents.
            var value = restockMode ? _pricing.GetEstimatedPrice(proto) : EstimateWithContents(proto, 1);
            var weight = proto.TryGetComponent<ItemComponent>(out var item, Factory) && _protoMan.TryIndex(item.Size, out var size)
                ? Math.Max(1, size.Weight)
                : CrateBulkyWeight;

            values.Add(value);
            weights.Add(weight);
            if (value > 0)
            {
                pricedValue += value * amount;
                pricedWeight += weight * amount;
            }
            else
                unpricedWeight += weight * amount;
        }

        // Goods without a price are valued by their size, at the rate of the goods that have one.
        var extraRate = pricedWeight > 0 ? pricedValue / pricedWeight : 1;
        // When they are left out, all of them never take off more than the markup of the crate,
        // or the order would get cheaper than what the rest sells for.
        var discountRate = 0.0;
        if (unpricedWeight > 0)
        {
            discountRate = Math.Max(0, product.Cost - total) / unpricedWeight;
            if (pricedWeight > 0)
                discountRate = Math.Min(discountRate, extraRate);
        }

        var discountTotal = total + discountRate * unpricedWeight;
        // The crate and its random parts don't count here: twice the contents have to cost at least twice as much.
        var extraTotal = pricedValue + extraRate * unpricedWeight;

        for (var i = 0; i < fixedLines.Count; i++)
        {
            var (id, amount) = fixedLines[i];
            var priced = values[i] > 0;
            var discount = product.Cost * Math.Min(1.0 / amount, (priced ? values[i] : weights[i] * discountRate) / discountTotal);
            var extra = product.Cost * (priced ? values[i] : weights[i] * extraRate) / extraTotal;
            lines.Add(new CargoCrateLine(
                id,
                amount,
                maxItems > items ? maxItems : amount,
                discount,
                (int) Math.Ceiling(Math.Max(1, Math.Max(extra, values[i])))));
        }

        return (lines, maxItems);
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
    /// Changes the order's contents and price to the asked amounts. False if they are not valid for the product.
    /// </summary>
    private bool TryApplyCrateAmounts(CargoProductPrototype product, List<int>? amounts, CargoOrderData order)
    {
        if (amounts == null)
            return true;

        var (lines, maxItems) = GetCrateLines(product);
        if (amounts.Count != lines.Count)
            return false;

        var items = 0;
        var price = product.Cost;
        var changes = new List<CargoCrateChange>();
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (amounts[i] < 0 || amounts[i] > line.Max)
                return false;

            items += amounts[i];
            price += line.CostChange(amounts[i]);
            if (amounts[i] != line.Amount)
                changes.Add(new CargoCrateChange(line.Id, amounts[i] - line.Amount));
        }

        // Something has to stay in the crate.
        if (items < 1 || items > maxItems)
            return false;

        if (changes.Count == 0)
            return true;

        order.CrateChanges = changes;
        order.ChangesRestock = _restockProducts.Contains(product.ID);
        order.Price = Math.Max(0, price);
        return true;
    }

    /// <summary>
    /// Brings the contents of a freshly spawned crate to what was ordered.
    /// </summary>
    private void ApplyCrateChanges(EntityUid crate, CargoOrderData order)
    {
        if (order.CrateChanges is not { } changes || !TryComp<ContainerManagerComponent>(crate, out var manager))
            return;

        if (order.ChangesRestock)
        {
            var boxes = FindRestockBoxes(crate, manager);
            for (var i = 0; i < boxes.Count; i++)
            {
                var filter = EnsureComp<VendingRestockFilterComponent>(boxes[i]);
                foreach (var change in changes)
                {
                    // Split evenly, the first boxes take the remainder.
                    var missing = -change.Delta / boxes.Count + (i < -change.Delta % boxes.Count ? 1 : 0);
                    if (missing > 0)
                        filter.Removed[change.Id] = (uint) missing;
                }

                Dirty(boxes[i], filter);
            }

            return;
        }

        // Removals first, they make room for the rest.
        foreach (var change in changes.OrderBy(c => c.Delta))
        {
            for (var i = 0; i < change.Delta; i++)
            {
                _crateStorage.Insert(Spawn(change.Id, Transform(crate).Coordinates), crate);
            }

            var left = -change.Delta;
            foreach (var container in manager.Containers.Values)
            {
                foreach (var item in container.ContainedEntities.ToArray())
                {
                    if (left <= 0)
                        break;

                    if (MetaData(item).EntityPrototype?.ID != change.Id.Id)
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
