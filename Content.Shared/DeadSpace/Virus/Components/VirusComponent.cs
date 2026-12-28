// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using Content.Shared.Chemistry.Reagent;
using Robust.Shared.Prototypes;
using Content.Shared.DeadSpace.Virus.Symptoms;
using Content.Shared.Whitelist;
using System.Linq;
using Robust.Shared.Serialization;
using Content.Shared.DeadSpace.Virus.Prototypes;
using Content.Shared.DeadSpace.TimeWindow;
using Content.Shared.Body.Prototypes;
using Content.Shared.Mobs;
using Robust.Shared.GameStates;
using Content.Shared.StatusIcon;
using Content.Shared.DeadSpace.Virus;

namespace Content.Shared.DeadSpace.Virus.Components;

[RegisterComponent, NetworkedComponent]
public sealed partial class VirusComponent : Component
{
    /// <summary>
    ///     Состояние носителя инфекции.
    /// </summary>
    [DataField]
    [ViewVariables(VVAccess.ReadOnly)]
    public MobState PatientState = new();

    /// <summary>
    ///     Данные об вирусе.
    /// </summary>
    [DataField]
    public VirusData Data = new();

    /// <summary>
    ///     Список активных симптомов для этого инфицированного тела.
    /// </summary>
    [DataField]
    [ViewVariables(VVAccess.ReadOnly)]
    public List<IVirusSymptom> ActiveSymptomInstances = new();

    /// <summary>
    ///     Окно времени обновления вируса.
    /// </summary>
    [DataField]
    [ViewVariables(VVAccess.ReadOnly)]
    public TimedWindow VirusUpdateWindow = new TimedWindow(TimeSpan.FromSeconds(1f), TimeSpan.FromSeconds(1f));

    public VirusComponent(VirusData data)
    {
        Data = data;
    }

    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public ProtoId<FactionIconPrototype> StatusIcon { get; set; } = "VirusFaction";

    [DataField]
    [ViewVariables(VVAccess.ReadOnly)]
    public BedRegenerationType RegenerationType = BedRegenerationType.None;
}


/// <summary>
///     Класс содержит данные об вирусе.
/// </summary>
[ImplicitDataDefinitionForInheritors, Serializable, NetSerializable]
public sealed partial class VirusData : ReagentData
{
    /// <summary>
    ///     ID штамма.
    /// </summary>
    [DataField]
    [ViewVariables(VVAccess.ReadOnly)]
    public string StrainId = string.Empty;

    /// <summary>
    ///     Очки мутации.
    /// </summary>
    [DataField]
    [ViewVariables(VVAccess.ReadOnly)]
    public int MutationPoints = 0;

    /// <summary>
    ///     Модификатор стоимости удаления симптома.
    /// </summary>
    [DataField]
    [ViewVariables(VVAccess.ReadOnly)]
    public int MultiPriceDeleteSymptom = 1;

    /// <summary>
    ///     Урон вирусу, если организм носителя мёртв.
    /// </summary>
    [DataField]
    [ViewVariables(VVAccess.ReadOnly)]
    public float DamageWhenDead = 5;

    /// <summary>
    ///     Регенерация вируса.
    /// </summary>
    [DataField]
    [ViewVariables(VVAccess.ReadOnly)]
    public float RegenThreshold = 1;

    /// <summary>
    ///     Регенерация очков мутации.
    /// </summary>
    [DataField]
    [ViewVariables(VVAccess.ReadOnly)]
    public int RegenMutationPoints = 1;

    /// <summary>
    ///     Список симптомов которые должны быть при инициализации.
    /// </summary>
    [DataField]
    [ViewVariables(VVAccess.ReadOnly)]
    public List<ProtoId<VirusSymptomPrototype>> ActiveSymptom = new();

    /// <summary>
    ///     Живучесть вируса. Если <= 0, организм считается вылеченным.
    /// </summary>
    [DataField]
    [ViewVariables(VVAccess.ReadOnly)]
    public float Threshold = 100f;

    /// <summary>
    ///     Максимальное количествоочков живучести.
    /// </summary>
    [DataField]
    [ViewVariables(VVAccess.ReadOnly)]
    public float MaxThreshold = 100f;

    /// <summary>
    ///     Стандартное значение сопротивления медикаментам (антибиотикам).
    /// </summary>
    [DataField]
    [ViewVariables(VVAccess.ReadOnly)]
    public float DefaultMedicineResistance = 0f;

    /// <summary>
    ///     Сопротивление медикаментам, модификатор урона.
    /// </summary>
    [DataField]
    [ViewVariables(VVAccess.ReadOnly)]
    public Dictionary<ProtoId<ReagentPrototype>, float> MedicineResistance = new();

    /// <summary>
    ///     Показатель заразности вируса от 0 до 1.
    /// </summary>
    [DataField]
    [ViewVariables(VVAccess.ReadOnly)]
    public float Infectivity = 0f;

    /// <summary>
    ///     Допустимые к заражению сущности.
    /// </summary>
    [DataField]
    public EntityWhitelist? EntityWhitelist = new();

    /// <summary>
    ///     Допустимые к заражению расы.
    /// </summary>
    [DataField]
    public List<ProtoId<BodyPrototype>> BodyWhitelist = new();

    public VirusData()
    {
        InitializeWhitelist();
    }

    public VirusData(string strainId)
    {
        InitializeWhitelist();
        StrainId = strainId;
    }

    private void InitializeWhitelist()
    {
        EntityWhitelist ??= new EntityWhitelist();

        EntityWhitelist.Components = BaseVirusSettings.DefaultWhitelistComponents.ToArray();
        EntityWhitelist.RequireAll = true;
    }

    public override bool Equals(ReagentData? other)
    {
        if (other is not VirusData o)
            return false;

        if (StrainId != o.StrainId)
            return false;

        if (MutationPoints != o.MutationPoints)
            return false;

        if (MultiPriceDeleteSymptom != o.MultiPriceDeleteSymptom)
            return false;

        if (!MathHelper.CloseTo(DamageWhenDead, o.DamageWhenDead))
            return false;

        if (!MathHelper.CloseTo(RegenThreshold, o.RegenThreshold))
            return false;

        if (!MathHelper.CloseTo(Threshold, o.Threshold))
            return false;

        if (!MathHelper.CloseTo(MaxThreshold, o.MaxThreshold))
            return false;

        if (RegenMutationPoints != o.RegenMutationPoints)
            return false;

        if (!MathHelper.CloseTo(DefaultMedicineResistance, o.DefaultMedicineResistance))
            return false;

        if (!MathHelper.CloseTo(Infectivity, o.Infectivity))
            return false;

        if (!BodyWhitelist.SequenceEqual(o.BodyWhitelist))
            return false;

        if (MedicineResistance.Count != o.MedicineResistance.Count ||
            MedicineResistance.Except(o.MedicineResistance).Any())
            return false;

        if (!ActiveSymptom.SequenceEqual(o.ActiveSymptom))
            return false;

        return EntityWhitelistsEqual(EntityWhitelist, o.EntityWhitelist);
    }

    private static bool EntityWhitelistsEqual(EntityWhitelist? first, EntityWhitelist? second)
    {
        if (first is null && second is null)
            return true;

        if (first is null || second is null)
            return false;

        return first.RequireAll == second.RequireAll &&
            NullableSequenceEqual(first.Components, second.Components) &&
            NullableSequenceEqual(first.Sizes, second.Sizes) &&
            NullableSequenceEqual(first.Tags, second.Tags);
    }

    private static bool NullableSequenceEqual<T>(IEnumerable<T>? first, IEnumerable<T>? second)
    {
        if (first is null && second is null)
            return true;

        if (first is null || second is null)
            return false;

        return first.SequenceEqual(second);
    }

    public override ReagentData Clone()
    {
        return new VirusData
        {
            StrainId = StrainId,
            MutationPoints = MutationPoints,
            MultiPriceDeleteSymptom = MultiPriceDeleteSymptom,
            DamageWhenDead = DamageWhenDead,
            RegenThreshold = RegenThreshold,
            Threshold = Threshold,
            MaxThreshold = MaxThreshold,
            RegenMutationPoints = RegenMutationPoints,
            DefaultMedicineResistance = DefaultMedicineResistance,
            Infectivity = Infectivity,

            ActiveSymptom = ActiveSymptom.ToList(),
            BodyWhitelist = BodyWhitelist.ToList(),

            MedicineResistance = MedicineResistance
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value),

            EntityWhitelist = EntityWhitelist is null
                ? null
                : new EntityWhitelist
                {
                    Components = EntityWhitelist.Components?.ToArray(),
                    Sizes = EntityWhitelist.Sizes?.ToList(),
                    Tags = EntityWhitelist.Tags?.ToList(),
                    RequireAll = EntityWhitelist.RequireAll
                }
        };
    }

    /// <summary>
    ///     Использовать этот метод для заражения, иначе атрибуты будут стакаться при RefreshSymptoms.
    /// </summary>
    public ReagentData CloneForInfection()
    {
        return new VirusData
        {
            StrainId = StrainId,
            ActiveSymptom = ActiveSymptom.ToList(),
            BodyWhitelist = BodyWhitelist.ToList(),

            MedicineResistance = MedicineResistance
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value),

            EntityWhitelist = EntityWhitelist is null
                ? null
                : new EntityWhitelist
                {
                    Components = EntityWhitelist.Components?.ToArray(),
                    Sizes = EntityWhitelist.Sizes?.ToList(),
                    Tags = EntityWhitelist.Tags?.ToList(),
                    RequireAll = EntityWhitelist.RequireAll
                }
        };
    }

    /// <summary>
    ///     Копирует симптомы, тела и EntityWhitelist из другого источника VirusData.
    /// </summary>
    public void ApplyInfectionData(VirusData source)
    {
        ActiveSymptom = source.ActiveSymptom.ToList();
        BodyWhitelist = source.BodyWhitelist.ToList();

        EntityWhitelist = source.EntityWhitelist is null
            ? null
            : new EntityWhitelist
            {
                Components = source.EntityWhitelist.Components?.ToArray(),
                Sizes = source.EntityWhitelist.Sizes?.ToList(),
                Tags = source.EntityWhitelist.Tags?.ToList(),
                RequireAll = source.EntityWhitelist.RequireAll
            };
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();

        hash.Add(StrainId);
        hash.Add(MutationPoints);
        hash.Add(MultiPriceDeleteSymptom);
        hash.Add(RegenMutationPoints);

        var resistanceHash = 0;
        foreach (var (reagent, resistance) in MedicineResistance)
            resistanceHash ^= HashCode.Combine(reagent, resistance);

        hash.Add(MedicineResistance.Count);
        hash.Add(resistanceHash);

        foreach (var s in BodyWhitelist)
            hash.Add(s);

        foreach (var symptom in ActiveSymptom)
            hash.Add(symptom);

        if (EntityWhitelist != null)
        {
            if (EntityWhitelist.Components != null)
                foreach (var c in EntityWhitelist.Components)
                    hash.Add(c);

            if (EntityWhitelist.Sizes != null)
                foreach (var s in EntityWhitelist.Sizes)
                    hash.Add(s);

            if (EntityWhitelist.Tags != null)
                foreach (var t in EntityWhitelist.Tags)
                    hash.Add(t);

            hash.Add(EntityWhitelist.RequireAll);
        }

        return hash.ToHashCode();
    }

}
