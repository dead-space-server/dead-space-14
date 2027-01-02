using Content.Server.DeadSpace.Research; // DS14
using Content.Server.DeadSpace.Research.Components; // DS14
using Content.Server.Research.Systems;
using Content.Server.Xenoarchaeology.Artifact;
using Content.Shared.DeadSpace.Research; // DS14
using Content.Shared.DeadSpace.Research.Components; // DS14
using Content.Shared.DeadSpace.Research.Prototypes; // DS14
using Content.Shared.Popups;
using Content.Shared.Xenoarchaeology.Artifact.Components; // DS14
using Content.Shared.Xenoarchaeology.Equipment;
using Content.Shared.Xenoarchaeology.Equipment.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Prototypes; // DS14

namespace Content.Server.Xenoarchaeology.Equipment;

/// <inheritdoc />
public sealed partial class ArtifactAnalyzerSystem : SharedArtifactAnalyzerSystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private ResearchSystem _research = default!;
    [Dependency] private XenoArtifactSystem _xenoArtifact = default!;
    [Dependency] private ResearchDataSystem _data = default!; // DS14
    [Dependency] private SharedResearchMosaicSystem _mosaic = default!; // DS14

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AnalysisConsoleComponent, AnalysisConsoleExtractButtonPressedMessage>(OnExtractButtonPressed);
    }

    private void OnExtractButtonPressed(Entity<AnalysisConsoleComponent> ent, ref AnalysisConsoleExtractButtonPressedMessage args)
    {
        if (!TryGetArtifactFromConsole(ent, out var artifact))
            return;

        if (!_research.TryGetClientServer(ent, out var server, out var serverComponent))
            return;

        // DS14-start
        if (HasComp<ResearchDataStorageComponent>(server))
        {
            ExtractData(ent, artifact.Value, server.Value);
            return;
        }
        // DS14-end

        var sumResearch = 0;
        foreach (var node in _xenoArtifact.GetAllNodes(artifact.Value))
        {
            var research = _xenoArtifact.GetResearchValue(node);
            _xenoArtifact.SetConsumedResearchValue(node, node.Comp.ConsumedResearchValue + research);
            sumResearch += research;
        }

        // 4-16-25: It's a sad day when a scientist makes negative 5k research
        if (sumResearch <= 0)
            return;

        _research.ModifyServerPoints(server.Value, sumResearch, serverComponent);
        _audio.PlayPvs(ent.Comp.ExtractSound, artifact.Value);
        _popup.PopupEntity(Loc.GetString("analyzer-artifact-extract-popup"), artifact.Value, PopupType.Large);
    }

    // DS14-start
    private void ExtractData(Entity<AnalysisConsoleComponent> ent, Entity<XenoArtifactComponent> artifact, EntityUid server)
    {
        var total = new Dictionary<ProtoId<ResearchFieldPrototype>, int>();
        var nodes = new List<(Entity<XenoArtifactNodeComponent> Node, int Research)>();
        foreach (var node in _xenoArtifact.GetAllNodes(artifact))
        {
            var research = _xenoArtifact.GetResearchValue(node);
            if (research <= 0 || !TryComp<ResearchFieldYieldComponent>(node, out var yield))
                continue;

            var data = _mosaic.SplitArtifactPoints(yield.Fields, research);
            if (data.Count == 0)
                continue;

            nodes.Add((node, research));
            foreach (var (field, amount) in data)
            {
                total[field] = total.GetValueOrDefault(field) + amount;
            }
        }

        if (nodes.Count == 0)
            return;

        // Проверка до списания: данные с узлов извлекаются только один раз.
        if (!_data.HasRoom(server, total.Keys))
        {
            _popup.PopupEntity(Loc.GetString("research-disks-full"), ent, PopupType.Medium);
            return;
        }

        foreach (var (node, research) in nodes)
        {
            _xenoArtifact.SetConsumedResearchValue(node, node.Comp.ConsumedResearchValue + research);
        }

        _data.AddData(server, total);
        _audio.PlayPvs(ent.Comp.ExtractSound, artifact);
        _popup.PopupEntity(Loc.GetString("analyzer-artifact-extract-popup"), artifact, PopupType.Large);
    }
    // DS14-end
}

