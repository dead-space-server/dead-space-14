// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.DeadSpace.Changeling;
using Content.Shared.Actions.Components;
using Content.Shared.DeadSpace.Wizard.Runes;
using Robust.Shared.Prototypes;

namespace Content.Server.DeadSpace.Changeling;

[RegisterComponent]
public sealed partial class ChangelingGenomeComponent : Component
{
    public const int GeneCount = 7;
    public const int Capacity = 100;
    public const int RegrowCost = 80;
    public const int OccupyCost = 40;
    public ChangelingProfile Profile = new();
    public EntityUid? Origin;
    public EntityUid? Thrall;
    public int LastVoice { get => Profile.LastVoice; set => Profile.LastVoice = value; }
    public ChangelingForm? Primary { get => Profile.Primary; set => Profile.Primary = value; }
    public HashSet<ChangelingForm> Forms => Profile.Forms;
    public HashSet<ChangelingForm> Samples => Profile.Samples;
    public Dictionary<EntityUid, ChangelingForm> Donors => Profile.Donors;
    public Dictionary<EntityUid, EntityUid> DonorBodies => Profile.DonorBodies;
    public Dictionary<ChangelingForm, string> KnownDonors => Profile.KnownDonors;
    public Dictionary<EntProtoId, ActionCooldown> FormCooldowns => Profile.FormCooldowns;
    public HashSet<EntProtoId> Fauna => Profile.Fauna;
    public HashSet<ProtoId<RunePrototype>> Runes => Profile.Runes;
    public EntityUid? Clown { get => Profile.Clown; set => Profile.Clown = value; }
    public EntityUid? Mime { get => Profile.Mime; set => Profile.Mime = value; }
    public bool Dragon { get => Profile.Dragon; set => Profile.Dragon = value; }
    public int BeamMeals { get => Profile.BeamMeals; set => Profile.BeamMeals = value; }
    public TimeSpan UltimateReady { get => Profile.UltimateReady; set => Profile.UltimateReady = value; }
}

[RegisterComponent]
public sealed partial class ChangelingBodyGenomeComponent : Component
{
    public ChangelingProfile? Stored;
}

public sealed class ChangelingProfile
{
    public int LastVoice;
    public ChangelingForm? Primary;
    public readonly HashSet<ChangelingForm> Forms = new();
    public readonly HashSet<ChangelingForm> Samples = new();
    public readonly Dictionary<EntityUid, ChangelingForm> Donors = new();
    public readonly Dictionary<EntityUid, EntityUid> DonorBodies = new();
    public readonly Dictionary<ChangelingForm, string> KnownDonors = new();
    public readonly Dictionary<EntProtoId, ActionCooldown> FormCooldowns = new();
    public readonly HashSet<EntProtoId> Fauna = new();
    public readonly HashSet<ProtoId<RunePrototype>> Runes = new();
    public EntityUid? Clown;
    public EntityUid? Mime;
    public bool Dragon;
    public int BeamMeals;
    public TimeSpan BeamReady;
    public TimeSpan DragonReady;
    public TimeSpan UltimateReady;
    public ChangelingPair Pair;
    public EntityUid? Face;
    public TimeSpan NextFeast;
    public TimeSpan NextSiren;
}

[RegisterComponent]
public sealed partial class ChangelingGenomeObjectiveComponent : Component;

[RegisterComponent]
public sealed partial class ChangelingLocusDoseComponent : Component
{
    [DataField] public ChangelingForm[]? TestGenes;
    public readonly Dictionary<EntityUid, EntityUid> Origins = new();
    public readonly Dictionary<EntityUid, ChangelingForm> Loci = new();
}
