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

    private void InitializeCrateContents()
    {
        SubscribeLocalEvent<CargoOrderConsoleComponent, CargoConsoleCrateContentsRequestMessage>(OnCrateContentsRequest);
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(_ => _crateLines.Clear());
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

        if (fixedLines.Count < 2)
            return lines;

        // The whole crate as it comes: the crate itself and the expected value of everything in it, random parts included.
        var total = EstimateWithContents(crate, 0);
        if (total <= 0)
            return lines;

        foreach (var (id, amount) in fixedLines)
        {
            var value = _protoMan.TryIndex(id, out var proto) ? amount * EstimateWithContents(proto, 1) : 0;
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
        order.Price = Math.Max(0, product.Cost - order.RemovedContents.Sum(l => l.Discount));
        return true;
    }

    /// <summary>
    /// Deletes the left out contents from a freshly spawned crate.
    /// </summary>
    private void RemoveCrateContents(EntityUid crate, List<CargoCrateLine>? removed)
    {
        if (removed == null || !TryComp<ContainerManagerComponent>(crate, out var manager))
            return;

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
}
