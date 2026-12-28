using Content.Shared.Atmos.Components;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.Atmos.Consoles;

public abstract class SharedAtmosMonitoringConsoleSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AtmosMonitoringConsoleComponent, ComponentGetState>(OnGetState);
    }

    private void OnGetState(EntityUid uid, AtmosMonitoringConsoleComponent component, ref ComponentGetState args)
    {
        Dictionary<Vector2i, Dictionary<AtmosMonitoringConsoleSubnet, ulong>> chunks;

        // Should this be a full component state or a delta-state?
        if (args.FromTick <= component.CreationTick || args.FromTick <= component.ForceFullUpdateTick) // DS14
        {
            // component.ForceFullUpdate = false; // DS14: generating state must not consume other recipients' full update.

            // Full state
            chunks = new(component.AtmosPipeChunks.Count);

            foreach (var (origin, chunk) in component.AtmosPipeChunks)
            {
                chunks.Add(origin, new(chunk.AtmosPipeData)); // DS14: states outlive this tick, do not share live data.
            }

            args.State = new AtmosMonitoringConsoleState(chunks, new(component.AtmosDevices)); // DS14

            return;
        }

        chunks = new();

        foreach (var (origin, chunk) in component.AtmosPipeChunks)
        {
            if (chunk.LastUpdate < args.FromTick)
                continue;

            chunks.Add(origin, new(chunk.AtmosPipeData)); // DS14
        }

        args.State = new AtmosMonitoringConsoleDeltaState(chunks, new(component.AtmosDevices), new(component.AtmosPipeChunks.Keys)); // DS14
    }

    #region: System messages

    [Serializable, NetSerializable]
    protected sealed class AtmosMonitoringConsoleState(
        Dictionary<Vector2i, Dictionary<AtmosMonitoringConsoleSubnet, ulong>> chunks,
        Dictionary<NetEntity, AtmosDeviceNavMapData> atmosDevices)
        : ComponentState
    {
        public Dictionary<Vector2i, Dictionary<AtmosMonitoringConsoleSubnet, ulong>> Chunks = chunks;
        public Dictionary<NetEntity, AtmosDeviceNavMapData> AtmosDevices = atmosDevices;
    }

    [Serializable, NetSerializable]
    protected sealed class AtmosMonitoringConsoleDeltaState(
        Dictionary<Vector2i, Dictionary<AtmosMonitoringConsoleSubnet, ulong>> modifiedChunks,
        Dictionary<NetEntity, AtmosDeviceNavMapData> atmosDevices,
        HashSet<Vector2i> allChunks)
        : ComponentState, IComponentDeltaState<AtmosMonitoringConsoleState>
    {
        public Dictionary<Vector2i, Dictionary<AtmosMonitoringConsoleSubnet, ulong>> ModifiedChunks = modifiedChunks;
        public Dictionary<NetEntity, AtmosDeviceNavMapData> AtmosDevices = atmosDevices;
        public HashSet<Vector2i> AllChunks = allChunks;

        public void ApplyToFullState(AtmosMonitoringConsoleState state)
        {
            foreach (var key in state.Chunks.Keys)
            {
                if (!AllChunks!.Contains(key))
                    state.Chunks.Remove(key);
            }

            foreach (var (index, data) in ModifiedChunks)
            {
                state.Chunks[index] = new Dictionary<AtmosMonitoringConsoleSubnet, ulong>(data);
            }

            state.AtmosDevices.Clear();
            foreach (var (nuid, atmosDevice) in AtmosDevices)
            {
                state.AtmosDevices.Add(nuid, atmosDevice);
            }
        }

        public AtmosMonitoringConsoleState CreateNewFullState(AtmosMonitoringConsoleState state)
        {
            var chunks = new Dictionary<Vector2i, Dictionary<AtmosMonitoringConsoleSubnet, ulong>>(state.Chunks.Count);

            // DS14-start: chunks that only exist in the delta were lost.
            foreach (var index in AllChunks)
            {
                if (ModifiedChunks.TryGetValue(index, out var data) || state.Chunks.TryGetValue(index, out data))
                    chunks[index] = new Dictionary<AtmosMonitoringConsoleSubnet, ulong>(data);
            }
            // DS14-end

            return new AtmosMonitoringConsoleState(chunks, new(AtmosDevices));
        }
    }

    #endregion
}
