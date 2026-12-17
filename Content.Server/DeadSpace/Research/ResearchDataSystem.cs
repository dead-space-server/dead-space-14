// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.DeadSpace.Research.Components;
using Content.Server.Power.EntitySystems;
using Content.Server.Research.Systems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.DeadSpace.Research;
using Content.Shared.DeadSpace.Research.Components;
using Content.Shared.DeadSpace.Research.Prototypes;
using Content.Shared.Research.Components;
using Content.Shared.Research.Prototypes;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server.DeadSpace.Research;

/// <summary>Данные, эксперименты или открытые технологии сервера изменились. Приходит его клиентам.</summary>
[ByRefEvent]
public readonly record struct ResearchDataChangedEvent(EntityUid Server);

/// <summary>
/// Данные по областям на дисках сервера НИО, эксперименты и доступность технологий.
/// </summary>
public sealed partial class ResearchDataSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private MatrixGeneratorSystem _generator = default!;
    [Dependency] private ResearchSystem _research = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<ResearchDataStorageComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<ResearchDataStorageComponent, EntInsertedIntoContainerMessage>(OnDiskInserted);
        SubscribeLocalEvent<ResearchDataStorageComponent, EntRemovedFromContainerMessage>(OnDiskRemoved);
    }

    public override void Update(float frameTime)
    {
        var query = EntityQueryEnumerator<ResearchDataStorageComponent>();
        while (query.MoveNext(out var uid, out var storage))
        {
            if (_timing.CurTime < storage.NextPassive)
                continue;

            storage.NextPassive = _timing.CurTime + storage.PassiveInterval;
            if (this.IsPowered(uid, EntityManager))
                AddData(uid, storage.PassiveData);
        }
    }

    private void OnMapInit(Entity<ResearchDataStorageComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.NextPassive = _timing.CurTime + ent.Comp.PassiveInterval;
    }

    private void OnDiskInserted(Entity<ResearchDataStorageComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        NotifyClients(ent);
    }

    private void OnDiskRemoved(Entity<ResearchDataStorageComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        NotifyClients(ent);
    }

    private void NotifyClients(EntityUid server)
    {
        if (!TryComp<ResearchServerComponent>(server, out var comp))
            return;

        var ev = new ResearchDataChangedEvent(server);
        foreach (var client in comp.Clients)
        {
            RaiseLocalEvent(client, ref ev);
        }
    }

    /// <summary>Сервер, к которому подключено устройство, если он копит данные, а не очки.</summary>
    public bool TryGetDataServer(EntityUid client, out Entity<ResearchDataStorageComponent> server)
    {
        server = default;
        if (!_research.TryGetClientServer(client, out var uid, out _) ||
            !TryComp<ResearchDataStorageComponent>(uid, out var storage))
        {
            return false;
        }

        server = (uid.Value, storage);
        return true;
    }

    #region Data

    private IEnumerable<Entity<ResearchDataDiskComponent>> GetDisks(EntityUid server)
    {
        if (!TryComp<ItemSlotsComponent>(server, out var slots))
            yield break;

        foreach (var slot in slots.Slots.Values)
        {
            if (slot.Item is { } item && TryComp<ResearchDataDiskComponent>(item, out var comp))
                yield return (item, comp);
        }
    }

    public Dictionary<ProtoId<ResearchFieldPrototype>, int> GetAvailable(EntityUid server)
    {
        var result = new Dictionary<ProtoId<ResearchFieldPrototype>, int>();
        foreach (var disk in GetDisks(server))
        {
            foreach (var (field, amount) in disk.Comp.Data)
            {
                result[field] = result.GetValueOrDefault(field) + amount;
            }
        }

        return result;
    }

    /// <summary>Хватит ли на дисках места под все эти области сразу.</summary>
    public bool HasRoom(EntityUid server, IEnumerable<ProtoId<ResearchFieldPrototype>> fields)
    {
        var disks = GetDisks(server).ToList();
        var missing = fields.Count(field => !disks.Any(disk => disk.Comp.Data.ContainsKey(field)));
        return missing <= disks.Sum(disk => Math.Max(disk.Comp.MaxFields - disk.Comp.Data.Count, 0));
    }

    public bool AddData(EntityUid server, ProtoId<ResearchFieldPrototype> field, int amount)
    {
        if (!TryAddData(server, field, amount))
            return false;

        NotifyClients(server);
        return true;
    }

    /// <returns>Записано ли хоть что-то.</returns>
    public bool AddData(EntityUid server, Dictionary<ProtoId<ResearchFieldPrototype>, int> data)
    {
        var added = false;
        foreach (var (field, amount) in data)
        {
            added |= TryAddData(server, field, amount);
        }

        if (added)
            NotifyClients(server);

        return added;
    }

    private bool TryAddData(EntityUid server, ProtoId<ResearchFieldPrototype> field, int amount)
    {
        if (amount <= 0)
            return false;

        Entity<ResearchDataDiskComponent>? target = null;
        foreach (var disk in GetDisks(server))
        {
            if (disk.Comp.Data.ContainsKey(field))
            {
                target = disk;
                break;
            }

            if (target == null && disk.Comp.Data.Count < disk.Comp.MaxFields)
                target = disk;
        }

        if (target is not { } found)
            return false;

        found.Comp.Data[field] = found.Comp.Data.GetValueOrDefault(field) + amount;
        Dirty(found);
        return true;
    }

    public bool TrySpend(EntityUid server, ProtoId<ResearchFieldPrototype> field, int amount)
    {
        if (amount <= 0 || GetAvailable(server).GetValueOrDefault(field) < amount)
            return false;

        foreach (var disk in GetDisks(server))
        {
            if (!disk.Comp.Data.TryGetValue(field, out var have))
                continue;

            var take = Math.Min(have, amount);
            if (have > take)
                disk.Comp.Data[field] = have - take;
            else
                disk.Comp.Data.Remove(field);

            Dirty(disk);
            amount -= take;
            if (amount <= 0)
                break;
        }

        NotifyClients(server);
        return true;
    }

    /// <summary>
    /// Источники, которые умеют давать только очки (диски исследований из лута), превращаются
    /// в данные случайных фундаментальных областей.
    /// </summary>
    public void AddPoints(EntityUid server, int points)
    {
        var fields = _proto.EnumeratePrototypes<ResearchFieldPrototype>().Where(f => f.IsBase).ToList();
        var left = points / SharedResearchMosaicSystem.PointsPerData;
        var data = new Dictionary<ProtoId<ResearchFieldPrototype>, int>();
        _random.Shuffle(fields);
        for (var i = 0; i < fields.Count; i++)
        {
            var part = left / (fields.Count - i);
            left -= part;
            data[fields[i].ID] = part;
        }

        AddData(server, data);
    }

    #endregion

    #region Technologies

    public bool IsAvailable(Entity<ResearchDataStorageComponent> server, TechnologyDatabaseComponent database, TechnologyPrototype tech)
    {
        if (tech.Hidden && !server.Comp.Revealed.Contains(tech.ID))
            return false;

        var disciplines = database.SupportedDisciplines;
        var unlocked = database.UnlockedTechnologies;
        return disciplines.Contains(tech.Discipline)
               && !unlocked.Contains(tech.ID)
               && tech.TechnologyPrerequisites.All(unlocked.Contains)
               && tech.Experiments.All(experiment => IsCompleted(server, experiment));
    }

    public MosaicBoard GetBoard(Entity<ResearchDataStorageComponent> server, TechnologyPrototype tech)
    {
        if (!server.Comp.Boards.TryGetValue(tech.ID, out var board))
        {
            board = _generator.Generate(tech);
            server.Comp.Boards[tech.ID] = board;
        }

        return board;
    }

    /// <returns>Была ли технология закрыта до этого.</returns>
    public bool Reveal(Entity<ResearchDataStorageComponent> server, ProtoId<TechnologyPrototype> tech)
    {
        if (!server.Comp.Revealed.Add(tech))
            return false;

        NotifyClients(server);
        return true;
    }

    #endregion

    #region Experiments

    public int GetProgress(Entity<ResearchDataStorageComponent> server, ProtoId<ResearchExperimentPrototype> experiment)
    {
        return server.Comp.Experiments.TryGetValue(experiment, out var scanned) ? scanned.Count : 0;
    }

    public bool IsCompleted(Entity<ResearchDataStorageComponent> server, ProtoId<ResearchExperimentPrototype> experiment)
    {
        return GetProgress(server, experiment) >= _proto.Index(experiment).Count;
    }

    /// <summary>Засчитывает образец. Повторный скан того же образца ничего не даёт.</summary>
    public bool AddSample(Entity<ResearchDataStorageComponent> server, ResearchExperimentPrototype experiment, string sample)
    {
        if (IsCompleted(server, experiment.ID) || !server.Comp.Experiments.GetOrNew(experiment.ID).Add(sample))
            return false;

        if (IsCompleted(server, experiment.ID))
            AddData(server, experiment.Reward);

        NotifyClients(server);
        return true;
    }

    #endregion
}
