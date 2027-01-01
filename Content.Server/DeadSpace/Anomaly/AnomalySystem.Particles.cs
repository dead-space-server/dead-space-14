// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using System.Numerics;
using Content.Server.Anomaly.Components;
using Content.Server.DeadSpace.Anomaly;
using Content.Server.DeadSpace.Research;
using Content.Server.DeadSpace.Research.Components;
using Content.Server.Physics.Controllers;
using Content.Server.Power.EntitySystems;
using Content.Server.Research.Systems;
using Content.Shared.Anomaly;
using Content.Shared.Anomaly.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Database;
using Content.Shared.DeadSpace.Anomaly;
using Content.Shared.DeadSpace.Research;
using Content.Shared.Popups;
using Content.Shared.Radiation.Components;
using Content.Shared.RepulseAttract;
using Content.Shared.Sprite;
using Content.Shared.Stealth;
using Content.Shared.Stealth.Components;
using Robust.Server.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server.Anomaly;

/// <summary>
/// Спектр из двадцати частиц и меню сосуда. Часть системы аномалий, потому что меняет её закрытые поля.
/// </summary>
public sealed partial class AnomalySystem
{
    [Dependency] private AnomalyScannerSystem _scanner = default!;
    [Dependency] private AnomalyResonanceSystem _resonance = default!;
    [Dependency] private ChaoticJumpSystem _jump = default!;
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private RepulseAttractSystem _repulse = default!;
    [Dependency] private ResearchDataSystem _researchData = default!;
    [Dependency] private ResearchSystem _research = default!;
    [Dependency] private SharedResearchMosaicSystem _mosaic = default!;
    [Dependency] private SharedScaleVisualsSystem _scale = default!;
    [Dependency] private SharedStealthSystem _stealth = default!;
    [Dependency] private TransformSystem _xform = default!;

    private static readonly TimeSpan PulseShift = TimeSpan.FromSeconds(30);
    private static readonly Vector2 ScaleLimits = new(0.5f, 2f);
    private const string GeneratorCoreSlot = "core_slot";
    private const float ScaleStep = 1.2f;
    private const int MaxObserved = 5;
    private const float RadiationStep = 0.5f;
    private const float ShockwaveSpeed = 8f;
    private const float ShockwaveRange = 4f;

    private void InitializeParticles()
    {
        SubscribeLocalEvent<AnomalyParticleProfileComponent, MapInitEvent>(OnProfileMapInit);
        SubscribeLocalEvent<AnomalyParticleProfileComponent, ComponentShutdown>(OnProfileShutdown);
        SubscribeLocalEvent<AnomalyParticleProfileComponent, AnomalyPulseEvent>(OnProfilePulse);
        Subs.BuiEvents<AnomalyVesselControlComponent>(AnomalyVesselUiKey.Key,
            subs =>
            {
                subs.Event<BoundUIOpenedEvent>(OnVesselUiOpened);
                subs.Event<AnomalyVesselMatchMessage>(OnVesselMatch);
                subs.Event<AnomalyVesselExtractMessage>(OnVesselExtract);
            });
    }

    #region Particles

    private void OnProfileMapInit(Entity<AnomalyParticleProfileComponent> ent, ref MapInitEvent args)
    {
        RandomizeProfile(ent.Comp);
    }

    private void OnProfilePulse(Entity<AnomalyParticleProfileComponent> ent, ref AnomalyPulseEvent args)
    {
        ent.Comp.Spent.Clear();
    }

    /// <summary>
    /// Опасность, таймер импульса, излучение, здоровье и размер меняются частицами по одному разу за импульс.
    /// Смена поведения тоже повышает опасность, поэтому тратит её попытку.
    /// Противоположные последствия расходуют общую попытку.
    /// </summary>
    private static AnomalyParticleEffect? GetPulseLimit(AnomalyParticleEffect effect)
    {
        return effect switch
        {
            AnomalyParticleEffect.SeverityUp or AnomalyParticleEffect.SeverityDown or AnomalyParticleEffect.Behavior
                => AnomalyParticleEffect.SeverityUp,
            AnomalyParticleEffect.SizeUp or AnomalyParticleEffect.SizeDown => AnomalyParticleEffect.SizeUp,
            AnomalyParticleEffect.PulseDelay or AnomalyParticleEffect.PulseHasten => AnomalyParticleEffect.PulseDelay,
            AnomalyParticleEffect.RadiationUp or AnomalyParticleEffect.RadiationDown => AnomalyParticleEffect.RadiationUp,
            AnomalyParticleEffect.HealthUp or AnomalyParticleEffect.HealthDown => AnomalyParticleEffect.HealthUp,
            _ => null,
        };
    }

    /// <summary>Заражённый излечился: его тело возвращается в прежний вид.</summary>
    private void OnProfileShutdown(Entity<AnomalyParticleProfileComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        if (ent.Comp.OriginalScale is { } scale)
            _scale.SetSpriteScale(ent, scale);

        if (ent.Comp.AddedStealth)
            RemCompDeferred<StealthComponent>(ent);

        if (ent.Comp.AddedRadiation)
            RemCompDeferred<RadiationSourceComponent>(ent);
    }

    /// <summary>
    /// Новая аномалия сразу нестабильна: растёт или распадается.
    /// Заражённых это не касается, профиль приходит к ним позже: постоянный рост разорвал бы носителя.
    /// </summary>
    private void InitializeProfile(Entity<AnomalyComponent> anomaly)
    {
        if (!TryComp<AnomalyParticleProfileComponent>(anomaly, out var profile))
            return;

        var target = _random.Prob(profile.DecayChance)
            ? anomaly.Comp.DecayThreshold * 0.5f
            : anomaly.Comp.GrowthThreshold + 0.1f;
        ChangeAnomalyStability(anomaly, target - anomaly.Comp.Stability, anomaly.Comp);
    }

    private void RandomizeProfile(AnomalyParticleProfileComponent profile)
    {
        var effects = AnomalyParticles.Effects.ToList();
        _random.Shuffle(effects);
        for (var i = 0; i < AnomalyParticles.Types.Length; i++)
        {
            profile.Effects[AnomalyParticles.Types[i]] = effects[i];
        }
    }

    /// <summary>
    /// Непостоянные аномалии меняют местами две частицы. Полная перетасовка обнуляла бы всю работу учёных.
    /// </summary>
    private void SwapParticles(AnomalyParticleProfileComponent profile)
    {
        if (profile.Effects.Count == 0)
            return;

        var first = _random.Pick(AnomalyParticles.Types);
        var second = _random.Pick(AnomalyParticles.Types);
        (profile.Effects[first], profile.Effects[second]) = (profile.Effects[second], profile.Effects[first]);
    }

    private void ApplyParticle(
        Entity<AnomalyComponent> anomaly,
        AnomalyParticleProfileComponent profile,
        AnomalousParticleComponent particle,
        AnomalyParticleEffect effect,
        Func<float, float> vary)
    {
        var (uid, comp) = anomaly;

        // Повторная реакция на ту же комбинацию заменяет прежнюю запись.
        profile.Observed.RemoveAll(entry => entry.Particle == particle.ParticleType);
        if (profile.Observed.Count >= MaxObserved)
            profile.Observed.RemoveAt(0);

        var spent = GetPulseLimit(effect) is { } limit && !profile.Spent.Add(limit);
        profile.Observed.Add((particle.ParticleType, effect, spent));
        if (spent)
        {
            _scanner.UpdateScannersOf(uid);
            return;
        }

        switch (effect)
        {
            case AnomalyParticleEffect.SeverityUp:
                ChangeAnomalySeverity(uid, vary(particle.SeverityPerSeverityHit), comp);
                break;
            case AnomalyParticleEffect.SeverityDown:
                ChangeAnomalySeverity(uid, -vary(particle.SeverityPerSeverityHit), comp);
                break;
            case AnomalyParticleEffect.Growth:
                ChangeAnomalyStability(uid, vary(particle.StabilityPerDestabilizingHit), comp);
                break;
            case AnomalyParticleEffect.Decay:
                ChangeAnomalyStability(uid, vary(particle.StabilityPerWeakeningeHit), comp);
                break;
            case AnomalyParticleEffect.Stabilize:
                // Шаг к середине между распадом и ростом: накопленное приходится отрабатывать теми же попаданиями.
                var middle = (comp.DecayThreshold + comp.GrowthThreshold) / 2f;
                var step = Math.Abs(vary(particle.StabilityPerWeakeningeHit));
                ChangeAnomalyStability(uid, Math.Clamp(middle - comp.Stability, -step, step), comp);
                break;
            case AnomalyParticleEffect.HealthUp:
                ChangeAnomalyHealth(uid, Math.Abs(vary(particle.HealthPerWeakeningeHit)), comp);
                break;
            case AnomalyParticleEffect.HealthDown:
                ChangeAnomalyHealth(uid, -Math.Abs(vary(particle.HealthPerWeakeningeHit)), comp);
                break;
            case AnomalyParticleEffect.SizeUp:
                ScaleAnomaly(uid, profile, ScaleStep);
                break;
            case AnomalyParticleEffect.SizeDown:
                ScaleAnomaly(uid, profile, 1f / ScaleStep);
                break;
            case AnomalyParticleEffect.Invisible:
                if (!EnsureComp<StealthComponent>(uid, out var stealth))
                    profile.AddedStealth = true;

                _stealth.SetEnabled(uid, true, stealth);
                _stealth.SetVisibility(uid, profile.HiddenVisibility, stealth);
                break;
            case AnomalyParticleEffect.Visible:
                if (TryComp<StealthComponent>(uid, out var visible))
                    _stealth.SetEnabled(uid, false, visible);
                break;
            case AnomalyParticleEffect.RadiationUp:
                ChangeRadiation(uid, profile, RadiationStep);
                break;
            case AnomalyParticleEffect.RadiationDown:
                ChangeRadiation(uid, profile, -RadiationStep);
                break;
            case AnomalyParticleEffect.PulseDelay:
                comp.NextPulseTime += PulseShift;
                Dirty(anomaly);
                break;
            case AnomalyParticleEffect.PulseHasten:
                comp.NextPulseTime -= PulseShift;
                Dirty(anomaly);
                break;
            case AnomalyParticleEffect.PulseTrigger:
                ChangeAnomalySeverity(uid, profile.PulseTriggerSeverity, comp);
                // Импульс случится в ближайшем обновлении, а не посреди обработки столкновения.
                comp.NextPulseTime = Timing.CurTime;
                Dirty(anomaly);
                break;
            case AnomalyParticleEffect.Behavior:
                SetBehavior(anomaly, GetRandomBehavior());
                ChangeAnomalySeverity(uid, vary(particle.SeverityPerSeverityHit), comp);
                break;
            case AnomalyParticleEffect.Teleport:
                _jump.Jump(uid, 2f, 5f);
                break;
            case AnomalyParticleEffect.Resonance:
                _resonance.Toggle(uid);
                break;
            case AnomalyParticleEffect.Shockwave:
                _repulse.TryRepulseAttract(_xform.GetMapCoordinates(uid), null, ShockwaveSpeed, ShockwaveRange);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(effect), effect, null);
        }

        _scanner.UpdateScannersOf(uid);
    }

    /// <summary>Расходует ядро, вставленное в генератор, и возвращает аномалию, от которой оно осталось.</summary>
    private EntProtoId? TakeCoreAnomaly(EntityUid generator)
    {
        if (_itemSlots.GetItemOrNull(generator, GeneratorCoreSlot) is not { } core || Prototype(core)?.ID is not { } id)
            return null;

        var options = new List<EntProtoId>();
        foreach (var proto in _prototype.EnumeratePrototypes<EntityPrototype>())
        {
            if (proto.TryGetComponent<AnomalyParticleProfileComponent>(out _, Factory) &&
                proto.TryGetComponent<AnomalyComponent>(out var anomaly, Factory) &&
                (anomaly.CorePrototype?.Id == id || anomaly.CoreInertPrototype?.Id == id))
            {
                options.Add(proto.ID);
            }
        }

        if (options.Count == 0)
            return null;

        Del(core);
        return _random.Pick(options);
    }

    private void ScaleAnomaly(EntityUid uid, AnomalyParticleProfileComponent profile, float factor)
    {
        // Множитель поверх собственного роста: дворф, кобольд и фелинид сохраняют свои пропорции.
        var original = profile.OriginalScale ??= _scale.GetSpriteScale(uid);
        profile.ScaleFactor = Math.Clamp(profile.ScaleFactor * factor, ScaleLimits.X, ScaleLimits.Y);
        _scale.SetSpriteScale(uid, original * profile.ScaleFactor);
    }

    private void ChangeRadiation(EntityUid uid, AnomalyParticleProfileComponent profile, float change)
    {
        if (!TryComp<RadiationSourceComponent>(uid, out var source))
        {
            if (change < 0f)
                return;

            source = AddComp<RadiationSourceComponent>(uid);
            source.Intensity = 0f;
            profile.AddedRadiation = true;
        }

        var previous = source.Intensity;
        source.Intensity = Math.Clamp(previous + change, 0f, Math.Max(previous, profile.MaxRadiation));
        profile.RadiationChange += source.Intensity - previous;
        _radiation.SetSourceEnabled((uid, source), source.Intensity > 0f);
    }

    /// <summary>Излучение, добавленное частицами, понемногу греет воздух вокруг аномалии.</summary>
    private void UpdateRadiationHeat(float frameTime)
    {
        var query = EntityQueryEnumerator<AnomalyParticleProfileComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var profile, out var xform))
        {
            if (profile.RadiationChange <= 0f)
                continue;

            var tile = _xform.GetGridTilePositionOrDefault((uid, xform));
            if (_atmosphere.GetTileMixture(xform.GridUid, xform.MapUid, tile, true) is not { } air ||
                air.Temperature >= profile.MaxRadiationHeat)
            {
                continue;
            }

            air.Temperature = Math.Min(profile.MaxRadiationHeat,
                air.Temperature + profile.HeatPerRadiation * profile.RadiationChange * frameTime);
        }
    }

    /// <summary>
    /// Сканер показывает только грубую вероятность коллапса и заметки с сосуда.
    /// Административный сканер видит настоящие последствия частиц.
    /// </summary>
    private FormattedMessage GetProfileMessage(
        Entity<AnomalyComponent, AnomalyParticleProfileComponent> anomaly,
        SecretDataAnomalyComponent? secret,
        bool ignoreSecret)
    {
        var msg = new FormattedMessage();
        var chance = anomaly.Comp1.Severity switch
        {
            < 0.4f => "low",
            < 0.7f => "medium",
            < 0.9f => "high",
            _ => "extreme",
        };
        if (!ignoreSecret && secret != null && secret.Secret.Contains(AnomalySecretData.Severity))
            chance = "unknown";

        msg.AddMarkupOrThrow(Loc.GetString($"anomaly-scanner-collapse-{chance}"));

        if (TryComp<AnomalyResonanceComponent>(anomaly, out var resonance))
        {
            msg.PushNewline();
            msg.AddMarkupOrThrow(Loc.GetString("anomaly-scanner-resonance",
                ("effect", Loc.GetString(resonance.Description)),
                ("active", resonance.Active ? "yes" : "no")));
        }

        msg.PushNewline();
        msg.PushNewline();
        AddBehaviorInfo(msg, anomaly.Comp1, secret, ignoreSecret);

        if (anomaly.Comp2.Observed.Count > 0)
        {
            msg.PushNewline();
            msg.PushNewline();
            msg.AddMarkupOrThrow(Loc.GetString("anomaly-scanner-observed-title"));
            for (var i = anomaly.Comp2.Observed.Count - 1; i >= 0; i--)
            {
                var (particle, observed, spent) = anomaly.Comp2.Observed[i];
                msg.PushNewline();
                msg.AddMarkupOrThrow(Loc.GetString(spent ? "anomaly-scanner-note-spent" : "anomaly-scanner-note",
                    ("particle", AnomalyParticles.GetName(particle)),
                    ("effect", Loc.GetString($"{AnomalyParticles.GetLocKey(observed)}-observed"))));
            }

            msg.PushNewline();
        }

        var notes = anomaly.Comp2.Effects;
        if (!ignoreSecret)
        {
            if (!TryComp<AnomalyVesselControlComponent>(anomaly.Comp1.ConnectedVessel, out var vessel))
            {
                msg.PushNewline();
                msg.AddMarkupOrThrow(Loc.GetString("anomaly-scanner-no-vessel"));
                return msg;
            }

            notes = vessel.Matches;
        }

        msg.PushNewline();
        msg.PushNewline();
        msg.AddMarkupOrThrow(Loc.GetString("anomaly-scanner-notes-title", ("count", notes.Count), ("total", AnomalyParticles.Types.Length)));
        foreach (var type in AnomalyParticles.Types)
        {
            if (!notes.TryGetValue(type, out var effect))
                continue;

            msg.PushNewline();
            msg.AddMarkupOrThrow(Loc.GetString("anomaly-scanner-note",
                ("particle", AnomalyParticles.GetName(type)),
                ("effect", Loc.GetString(AnomalyParticles.GetLocKey(effect)))));
        }

        return msg;
    }

    #endregion

    #region Vessel

    private void UpdateVesselUi(EntityUid uid)
    {
        if (!TryComp<AnomalyVesselControlComponent>(uid, out var control) || !TryComp<AnomalyVesselComponent>(uid, out var vessel))
            return;

        _ui.SetUiState(uid, AnomalyVesselUiKey.Key, new AnomalyVesselBuiState(vessel.Anomaly != null, new(control.Matches)));
    }

    /// <summary>К сосуду привязали другую аномалию или старая исчезла.</summary>
    private void ResetVesselMatches(EntityUid uid)
    {
        if (TryComp<AnomalyVesselControlComponent>(uid, out var control))
            control.Matches.Clear();

        UpdateVesselUi(uid);
    }

    private void OnVesselUiOpened(Entity<AnomalyVesselControlComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateVesselUi(ent);
    }

    private void OnVesselMatch(Entity<AnomalyVesselControlComponent> ent, ref AnomalyVesselMatchMessage args)
    {
        if (!this.IsPowered(ent, EntityManager) ||
            !TryComp<AnomalyVesselComponent>(ent, out var vessel) ||
            vessel.Anomaly is not { } anomaly ||
            !AnomalyParticles.Types.Contains(args.Particle))
        {
            return;
        }

        var matches = ent.Comp.Matches;
        if (args.Effect is not { } effect)
        {
            matches.Remove(args.Particle);
        }
        else
        {
            if (!AnomalyParticles.Effects.Contains(effect))
                return;

            // Соответствие один к одному: последствие переходит от прежней частицы к новой.
            foreach (var (particle, other) in matches)
            {
                if (other == effect)
                    matches.Remove(particle);
            }

            matches[args.Particle] = effect;
        }

        UpdateVesselUi(ent);
        _scanner.UpdateScannersOf(anomaly);
    }

    private void OnVesselExtract(Entity<AnomalyVesselControlComponent> ent, ref AnomalyVesselExtractMessage args)
    {
        if (!this.IsPowered(ent, EntityManager) ||
            !TryComp<AnomalyVesselComponent>(ent, out var vessel) ||
            vessel.Anomaly is not { } uid ||
            !TryComp<AnomalyComponent>(uid, out var anomaly) ||
            !TryComp<AnomalyParticleProfileComponent>(uid, out var profile))
        {
            return;
        }

        if (HasComp<AnomalySupercriticalComponent>(uid))
        {
            Popup.PopupEntity(Loc.GetString("anomaly-vessel-extract-supercritical"), ent, args.Actor, PopupType.MediumCaution);
            return;
        }

        if (!_research.TryGetClientServer(ent, out var server, out var serverComp))
        {
            Popup.PopupEntity(Loc.GetString("anomaly-vessel-extract-no-server"), ent, args.Actor);
            return;
        }

        var correct = ent.Comp.Matches.Count(match => profile.Effects.GetValueOrDefault(match.Key) == match.Value);
        var points = ent.Comp.Reward * correct / AnomalyParticles.Types.Length * (0.5f + anomaly.Severity) * vessel.PointMultiplier;
        if (anomaly.CurrentBehavior is { } behavior)
            points *= _prototype.Index(behavior).EarnPointModifier;

        points *= profile.RewardMultiplier;
        if (correct > 0)
            points += profile.RewardBonus;

        if (HasComp<ResearchDataStorageComponent>(server))
        {
            var data = TryComp<AnomalyResearchFieldComponent>(uid, out var fields)
                ? _mosaic.SplitPoints(fields.Fields, points)
                : new();

            // Аномалия уничтожается, поэтому место под данные проверяется заранее.
            if (!_researchData.HasRoom(server.Value, data.Keys))
            {
                Popup.PopupEntity(Loc.GetString("research-disks-full"), ent, args.Actor, PopupType.Medium);
                return;
            }

            _researchData.AddData(server.Value, data);
        }
        else
        {
            _research.ModifyServerPoints(server.Value, (int) points, serverComp);
        }

        AdminLog.Add(LogType.Anomaly,
            LogImpact.Medium,
            $"{ToPrettyString(args.Actor):user} extracted {ToPrettyString(uid)} with {correct} correct particle matches.");
        Popup.PopupEntity(Loc.GetString("anomaly-vessel-extract-result", ("correct", correct), ("total", AnomalyParticles.Types.Length)),
            ent,
            PopupType.Large);
        EndAnomaly(uid, anomaly, logged: true);
    }

    #endregion
}
