// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Buffers.Binary;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Content.Shared.Botany.Components;
using Content.Shared.Botany.Items.Components;
using Content.Shared.Botany.Systems;
using Content.Shared.Botany.Traits.Components;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.Interaction;

namespace Content.Server.DeadSpace.Genetics;

public sealed partial class GeneticsSystem
{
    [Dependency] private BotanySystem _geneticBotany = default!;

    // A round has one address map. Packets of the same species share their original sequence.
    private Guid _plantLayoutRound;
    private int[] _plantLines = [];

    private int[] PlantLines()
    {
        if (_plantLayoutRound != _roundSequenceSeed)
        {
            _plantLayoutRound = _roundSequenceSeed;
            _plantLines = Enumerable.Range(1, BotanySystem.GeneticLineCount)
                .OrderBy(line => Convert.ToHexString(SHA256.HashData(
                    Encoding.UTF8.GetBytes($"{_roundSequenceSeed:N}:plant:{line}"))), StringComparer.Ordinal).ToArray();
        }

        return _plantLines;
    }

    private int CropLine(SeedComponent seed) =>
        TryComp<GeneticCropComponent>(seed.PlantData, out var crop) ? crop.Line : 0;

    private PlantGenomeComponent PlantGenome(EntityUid packet, SeedComponent seed)
    {
        var genome = EnsureComp<PlantGenomeComponent>(packet);
        if (genome.Round == _roundSequenceSeed)
            return genome;

        var lines = PlantLines();
        var active = CropLine(seed);
        genome.Round = _roundSequenceSeed;
        genome.MatchedProbes = 0;
        genome.Probe = null;
        genome.Codes = new uint[lines.Length];
        genome.KnownLines = new int[lines.Length];
        for (var i = 0; i < lines.Length; i++)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{_roundSequenceSeed:N}:{seed.PlantProtoId.Id}:{lines[i]}"));
            genome.Codes[i] = BinaryPrimitives.ReadUInt32BigEndian(bytes) & 0x0FFFFFFFu;
            if (lines[i] != active)
                continue;

            genome.Codes[i] |= 0x80000000u;
            genome.KnownLines[i] = active;
        }

        if (active == 0 && _geneticBotany.CanEditSeed(seed))
            PreparePlantProbe(genome, seed, packet);
        return genome;
    }

    internal void RefreshDonorProbe(EntityUid packet, SeedComponent seed)
    {
        if (TryComp<PlantGenomeComponent>(packet, out var genome) && genome.Round == _roundSequenceSeed)
            PreparePlantProbe(genome, seed, packet);
    }

    private void PreparePlantProbe(PlantGenomeComponent genome, SeedComponent seed, EntityUid packet)
    {
        genome.Probe = null;
        if (genome.MatchedProbes >= PlantProbe.Limit)
            return;
        var hidden = Enumerable.Range(0, genome.KnownLines.Length).Where(i => genome.KnownLines[i] == 0).ToArray();
        if (hidden.Length == 0)
            return;

        var priority = seed.PlantProtoId.Id switch
        {
            "TomatoPlants" => 5,
            "WheatPlants" => 1,
            "ChanterellePlants" or "FlyAmanitaPlants" or "LingzhiPlants" => 7,
            _ => 0,
        };
        var survey = _geneticBotany.InspectSeed(packet, seed);
        if (survey.Donor != 0)
            priority = survey.Donor;
        var address = Array.IndexOf(PlantLines(), priority);
        if (!hidden.Contains(address))
        {
            var ready = hidden.Where(i => survey.Qualifies(PlantLines()[i])).ToArray();
            var candidates = ready.Length > 0 ? ready : hidden;
            address = candidates[_random.Next(candidates.Length)];
        }
        genome.Probe = CreatePlantProbe(genome.Codes[address], address, genome.MatchedProbes + 1);
    }

    internal PlantProbe CreatePlantProbe(uint code, int address, int number)
    {
        var strand = new char[PlantProbe.Length];
        for (var i = 0; i < strand.Length; i++)
            strand[i] = PlantProbe.Bases[(int) (code >> (2 * (strand.Length - 1 - i)) & 3)];

        var complement = strand.Select(PlantProbe.Partner).ToArray();
        string Substitute(int index)
        {
            var copy = (char[]) complement.Clone();
            var value = PlantProbe.Bases.IndexOf(copy[index]);
            copy[index] = PlantProbe.Bases[(value + _random.Next(1, 4)) % 4];
            return new string(copy);
        }

        var different = _random.Next(strand.Length);
        var other = (different + _random.Next(1, strand.Length)) % strand.Length;
        var options = new[] { Substitute(different), Substitute(other), new string(complement) };
        var slot = _random.Next(options.Length);
        (options[slot], options[2]) = (options[2], options[slot]);
        return new PlantProbe(address, number, new string(strand), options[0], options[1], options[2]);
    }

    private void PairPlantFragment(Entity<GeneticsWorkbenchComponent> lab, EntityUid packet,
        SeedComponent seed, int address, int choice)
    {
        if ((uint) choice >= 3 || !_geneticBotany.CanEditSeed(seed) || CropLine(seed) != 0)
            return;

        var genome = PlantGenome(packet, seed);
        if (genome.Probe is not { } probe || probe.Address != address ||
            (probe.Rejected & (1 << choice)) != 0 || genome.KnownLines[address] != 0)
            return;

        var mismatch = probe.FirstMismatch(choice);
        if (mismatch != -1)
        {
            genome.Probe = probe with { Rejected = probe.Rejected | (1 << choice), Mismatch = mismatch };
            lab.Comp.Public.Status = "genetics-probe-rejected";
        }
        else
        {
            genome.KnownLines[address] = PlantLines()[address];
            genome.MatchedProbes++;
            PreparePlantProbe(genome, seed, packet);
            lab.Comp.Public.Status = "genetics-probe-found";
        }

        Refresh(lab);
    }

    private string PulsePlant(Entity<GeneticsWorkbenchComponent> lab, EntityUid packet, SeedComponent seed,
        GeneticsMessage pulse)
    {
        if (pulse.UiKey is not GeneticsUiKey.Laboratory || pulse.Resonance ||
            (uint) pulse.Segment >= BotanySystem.GeneticLineCount || !_geneticBotany.CanEditSeed(seed))
            return "genetics-seed-incompatible";

        var genome = PlantGenome(packet, seed);
        var address = pulse.Segment;
        var line = PlantLines()[address];
        var (code, missed, offCenter, hit, contacts) = ApplyBeam(lab, pulse, genome.Codes[address]);
        // A stray hit on the first digit cannot spend the packet's only modification.
        var activate = pulse.Digit == 0 && !missed && (code & 0x80000000u) != 0;
        if (activate)
        {
            if (_timing.CurTime < lab.Comp.NextPrint)
                return "genetics-seed-cooling";
            if (!_geneticBotany.InspectSeed(packet, seed).Qualifies(line))
            {
                genome.KnownLines[address] = line;
                if (genome.Probe?.Address == address)
                    PreparePlantProbe(genome, seed, packet);
                lab.Comp.Public.Pulse = new GeneticsPulseFeedback(pulse.PulseRequest, false, hit, contacts);
                return "genetics-seed-requirements";
            }
            if (!_geneticBotany.EditSeed((packet, seed), line))
                return "genetics-seed-incompatible";

            lab.Comp.NextPrint = _timing.CurTime + TimeSpan.FromSeconds(15);
            _logs.Add(LogType.Action, LogImpact.Medium,
                $"{ToPrettyString(pulse.Actor)} activated plant locus {address:X2} (line {line}) on {ToPrettyString(packet)}");
        }

        genome.Codes[address] = activate ? code : code & 0x7FFFFFFFu;
        if (!missed)
            genome.KnownLines[address] = line;
        if (activate)
            genome.Probe = null;
        else if (genome.Probe?.Address == address)
            PreparePlantProbe(genome, seed, packet);

        lab.Comp.Public.Pulse = new GeneticsPulseFeedback(pulse.PulseRequest, false, hit, contacts);
        if (activate)
            return "genetics-seed-ready";

        return missed ? "genetics-sequence-missed" : offCenter ? "genetics-sequence-scatter" : "genetics-seed-found";
    }

    private string DeliverCrop(Entity<GeneticsWorkbenchComponent> lab, EntityUid user)
    {
        if (!_hands.TryGetActiveItem((user, null), out var held) || EntityManager.IsQueuedForDeletion(held.Value) ||
            !TryComp<ProduceComponent>(held, out var product) ||
            !TryComp<GeneticCropComponent>(product.PlantData, out var crop) || _dietRotting.IsRotten(held.Value))
            return "genetics-contract-invalid";

        if (!_geneticBotany.MeetsContract(product, crop))
            return "genetics-contract-invalid";

        var (index, required) = (product.PlantProtoId?.Id, crop.Line) switch
        {
            ("TomatoPlants", 5) => (0, 6),
            ("WheatPlants", 1) => (1, 5),
            ("ChanterellePlants" or "FlyAmanitaPlants" or "LingzhiPlants", 7) => (2, 4),
            _ => (-1, 0),
        };

        var progress = Archive(lab).Deliveries;
        if (index < 0 || progress[index] >= required)
            return "genetics-contract-invalid";

        QueueDel(held.Value);
        var done = ++progress[index] == required;
        if (done)
        {
            SpawnAtPosition("SpaceCash500", Transform(lab).Coordinates);
            if (progress[0] == 6 && progress[1] == 5 && progress[2] == 4)
                AwardResearch(lab, "crops");
        }
        _logs.Add(LogType.Action, LogImpact.Medium, $"{ToPrettyString(user)} delivered crop contract {index} ({progress[index]}/{required})");
        RefreshOtherLabs(lab);
        return done ? "genetics-contract-paid" : "genetics-contract-accepted";
    }

    private bool TryUpgrade(Entity<GeneticsWorkbenchComponent> lab, ref InteractUsingEvent args)
    {
        if (args.Handled || EntityManager.IsQueuedForDeletion(args.Used) ||
            !CanOperate(lab, GeneticsUiKey.Laboratory, args.User))
            return false;
        var bit = MetaData(args.Used).EntityPrototype?.ID switch
        {
            "GeneticsCoolingModule" => 1,
            "GeneticsFabricationModule" => 2,
            "GeneticsOpticsModule" => 4,
            _ => 0,
        };
        if (bit == 0 || (lab.Comp.Upgrades & bit) != 0)
            return false;

        lab.Comp.Upgrades |= bit;
        args.Handled = true;
        QueueDel(args.Used);
        lab.Comp.Public.Status = "genetics-module-installed";
        Refresh(lab);
        return true;
    }
}
