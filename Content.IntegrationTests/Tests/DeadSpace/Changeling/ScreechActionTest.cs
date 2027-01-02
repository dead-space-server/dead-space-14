// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Collections.Generic;
using System.Linq;
using Content.Client.Effects;
using Content.Server.DeadSpace.Changeling;
using Content.Server.Mind;
using Content.Server.Chat.Systems;
using Content.Server.Atmos.EntitySystems;
using Content.Shared.Atmos;
using Content.Server.GameTicking;
using Content.Shared.Chat;
using Content.Client.UserInterface.Systems.Chat;
using Robust.Client.UserInterface;
using Robust.Shared.Enums;
using Content.Server.Roles;
using Content.Shared.Actions;
using Content.Shared.Actions.Components;
using Content.Shared.Changeling;
using Content.Shared.Changeling.Components;
using Content.Shared.DoAfter;
using Content.Shared.Mind;
using Content.Shared.Mobs;
using Content.Shared.Damage.Systems;
using Content.Shared.DeadSpace.Changeling;
using Content.Shared.Mobs.Systems;
using Content.Shared.Screech;
using Content.Shared.Store.Components;
using Content.Shared.VoiceMask;
using Content.Shared.Weapons.Hitscan.Components;
using Robust.Client.GameObjects;
using Robust.Client.ResourceManagement;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

using static Content.IntegrationTests.Tests.DeadSpace.Changeling.ChangelingTestReserve;

namespace Content.IntegrationTests.Tests.DeadSpace.Changeling;

[TestFixture]
[TestOf(typeof(ScreechShockWaveSystem))]
public sealed class ScreechActionTest
{
    private static readonly ResPath GenomeIcons = new("_DeadSpace/Changeling/actions.rsi");

    private static readonly EntProtoId[] ChangedActionPrototypes =
    [
        "ActionChangelingBiodegrade",
        "ActionChangelingDevour",
        "ActionChangelingTransform",
        "ActionChangelingStasis",
        "ActionChangelingStasisWeak",
        "ActionChangelingQuickForm",
        "ActionChangelingVoiceMimic",
        "ActionChangelingStingDna",
        "ActionChangelingStingBlind",
        "ActionChangelingStingCryogenic",
        "ActionChangelingStingLead",
        "ActionChangelingStingHallucinogenic",
        "ActionChangelingStingMute",
        "ActionChangelingLastResort",
        "ActionChangelingTakeOverCorpse",
        "ActionChangelingNightVision",
        "ActionChangelingScreech",
        "ActionChangelingFakeMindshieldToggle",
    ];

    [Test]
    public async Task ChangedActionsStartAndLoadIconsOnClient()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var client = pair.Client;
        var sprites = client.System<SpriteSystem>();

        await client.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                foreach (var prototype in ChangedActionPrototypes)
                {
                    var action = client.EntMan.Spawn(prototype);
                    var component = client.EntMan.GetComponent<ActionComponent>(action);

                    Assert.That(component.Icon, Is.Not.Null, $"{prototype} has no action icon.");
                    Assert.That(component.Icon, Is.TypeOf<SpriteSpecifier.Rsi>());
                    Assert.That(((SpriteSpecifier.Rsi) component.Icon).RsiPath, Is.EqualTo(GenomeIcons));
                    Assert.DoesNotThrow(() => sprites.Frame0(component.Icon!), $"{prototype} has an invalid action icon.");

                    if (component.IconOn is { } iconOn)
                    {
                        Assert.That(iconOn, Is.TypeOf<SpriteSpecifier.Rsi>());
                        Assert.That(((SpriteSpecifier.Rsi) iconOn).RsiPath, Is.EqualTo(GenomeIcons));
                        Assert.DoesNotThrow(() => sprites.Frame0(iconOn), $"{prototype} has an invalid toggled action icon.");
                    }

                    client.EntMan.DeleteEntity(action);
                }

                var forms = client.ResolveDependency<IPrototypeManager>().EnumeratePrototypes<ChangelingFormPrototype>();
                var icons = new HashSet<string>();
                var cache = client.ResolveDependency<IResourceCache>();
                var rsi = cache.GetResource<RSIResource>(new ResPath("/Textures") / GenomeIcons).RSI;
                var custom = forms.SelectMany(form => form.Actions)
                    .Concat(new EntProtoId[]
                    {
                        "ActionChangelingGenome",
                        "ActionChangelingEscape",
                        "ActionChangelingWormBite",
                        "ActionChangelingOccupy",
                        "ActionChangelingMonsterBite",
                        "ActionChangelingMonsterGrasp",
                        "ActionChangelingMonsterSweep",
                    })
                    .Distinct();

                foreach (var prototype in custom)
                {
                    var action = client.EntMan.Spawn(prototype);
                    var component = client.EntMan.GetComponent<ActionComponent>(action);
                    Assert.That(component.Icon, Is.TypeOf<SpriteSpecifier.Rsi>());
                    var icon = (SpriteSpecifier.Rsi) component.Icon;
                    if (prototype.Id == "ActionRetractableItemArmBlade")
                    {
                        Assert.That(icon.RsiPath, Is.EqualTo(new ResPath("Interface/Actions/changeling.rsi")));
                        Assert.That(icon.RsiState, Is.EqualTo("armblade"));
                        var original = cache.GetResource<RSIResource>(new ResPath("/Textures") / icon.RsiPath).RSI;
                        Assert.That(original.TryGetState(icon.RsiState, out _), Is.True);
                    }
                    else
                    {
                        Assert.That(icon.RsiPath, Is.EqualTo(GenomeIcons));
                        Assert.That(rsi.TryGetState(icon.RsiState, out _), Is.True, $"{prototype} references a missing RSI state.");
                    }

                    Assert.That(icons.Add(icon.RsiState), Is.True, $"{prototype} reuses a changeling icon.");
                    Assert.DoesNotThrow(() => sprites.Frame0(icon));
                    client.EntMan.DeleteEntity(action);
                }
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ScreechEffectStartsOnClient()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var client = pair.Client;

        await client.WaitAssertion(() =>
        {
            var effect = client.EntMan.Spawn("EffectScreech");
            Assert.That(client.EntMan.HasComponent<ScreechShockWaveComponent>(effect));
            client.EntMan.DeleteEntity(effect);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SelectingEnvyGrantsVoiceMimicWithoutAStore()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var changeling = server.EntMan.SpawnAtPosition("MobLing", testMap.GridCoords);
            var minds = server.System<MindSystem>();
            var mind = minds.CreateMind(null, "ling");
            minds.TransferTo(mind, changeling);
            var select = new ChangelingGenomeMessage(ChangelingGenomeCommand.Select, ChangelingForm.Envy)
            {
                Actor = changeling,
                UiKey = ChangelingEvolutionUi.Key,
            };
            server.EntMan.EventBus.RaiseLocalEvent(changeling, select);
            var genome = server.EntMan.GetComponent<ChangelingGenomeComponent>(mind);

            Assert.Multiple(() =>
            {
                Assert.That(server.EntMan.HasComponent<VoiceMaskComponent>(changeling),
                    "Envy did not add VoiceMaskComponent.");
                Assert.That(server.EntMan.GetComponent<VoiceMaskComponent>(changeling).Active, Is.False);
                Assert.That(server.System<SharedUserInterfaceSystem>().HasUi(changeling, VoiceMaskUIKey.Key),
                    "Voice mimicry has no bound UI.");
                Assert.That(server.System<SharedActionsSystem>()
                        .GetActions(changeling)
                        .Any(action => server.EntMan.GetComponent<MetaDataComponent>(action).EntityPrototype?.ID == "ActionChangelingVoiceMimic"),
                    "Envy did not grant voice mimicry.");
                Assert.That(server.EntMan.HasComponent<StoreComponent>(changeling), Is.False);
                Assert.That(server.ResolveDependency<IPrototypeManager>().EnumeratePrototypes<EntityPrototype>()
                    .Any(prototype => prototype.ID == "ActionChangelingStore"), Is.False);
                Assert.That(genome.Forms, Is.EquivalentTo(new[] { ChangelingForm.Envy }));
            });

            server.EntMan.DeleteEntity(changeling);
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task EachGenomeAddsDistinctFormActions()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var minds = server.System<MindSystem>();
            var actions = server.System<SharedActionsSystem>();
            foreach (var form in System.Enum.GetValues<ChangelingForm>())
            {
                var body = server.EntMan.SpawnAtPosition("MobLing", map.GridCoords);
                var mind = minds.CreateMind(null, form.ToString());
                var genome = server.EntMan.EnsureComponent<ChangelingGenomeComponent>(mind.Owner);
                genome.Primary = form;
                genome.Forms.Add(form);
                minds.TransferTo(mind, body);

                var granted = actions.GetActions(body).Select(action =>
                        server.EntMan.GetComponent<MetaDataComponent>(action).EntityPrototype?.ID)
                    .Where(action => action is not ("ActionChangelingGenome" or "ActionChangelingEscape" or "ActionChangelingQuickForm") &&
                        action != null && (action.StartsWith("ActionChangeling") || action == "ActionRetractableItemArmBlade"))
                    .ToArray();
                var drain = form is not (ChangelingForm.Envy or ChangelingForm.Hunger);
                Assert.That(granted.Contains("ActionChangelingDrainGenome"), Is.EqualTo(drain));
                var expected = form is ChangelingForm.Pride or ChangelingForm.Lust ? 9 : 8;
                Assert.That(granted.Contains("ActionChangelingLendFace"), Is.EqualTo(form == ChangelingForm.Envy));
                Assert.That(granted.Distinct().Count(), Is.EqualTo(expected), form.ToString());
                Assert.That(granted, Has.Length.EqualTo(expected), $"{form} grants a duplicate action.");
                server.EntMan.DeleteEntity(body);
            }
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(true, false, false)]
    [TestCase(false, false, false)]
    [TestCase(true, true, false)]
    [TestCase(true, false, true)]
    [TestCase(false, false, true)]
    public async Task HungerDevourUsesTheInitialLifeState(bool living, bool interrupt, bool switchState)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var em = server.EntMan;
        var map = await pair.CreateTestMap();
        var ticks = server.ResolveDependency<Robust.Shared.Configuration.IConfigurationManager>()
            .GetCVar(Robust.Shared.CVars.NetTickrate);
        var target = EntityUid.Invalid;
        var host = EntityUid.Invalid;
        var guest = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            var atmosphere = new float[Atmospherics.AdjustedNumberOfGases];
            atmosphere[(int) Gas.Oxygen] = 21.824779f;
            atmosphere[(int) Gas.Nitrogen] = 82.10312f;
            server.System<AtmosphereSystem>().SetMapAtmosphere(map.MapUid, false, new GasMixture(atmosphere, Atmospherics.T20C));
            host = em.SpawnAtPosition("MobLing", map.GridCoords);
            target = em.SpawnAtPosition("MobHuman", map.GridCoords.Offset(new System.Numerics.Vector2(0.8f, 0)));
            var minds = server.System<MindSystem>();
            var owner = minds.CreateMind(null, "ling");
            minds.TransferTo(owner, host);
            guest = minds.CreateMind(null, "guest");
            minds.TransferTo(guest, target);
            em.EventBus.RaiseLocalEvent(host, new ChangelingGenomeMessage(ChangelingGenomeCommand.Select, ChangelingForm.Hunger)
            {
                Actor = host,
                UiKey = ChangelingEvolutionUi.Key,
            });
            if (!living)
                server.System<MobStateSystem>().ChangeMobState(target, MobState.Dead);
            SetReserve(em, host, 40);
            var start = new ChangelingDevourActionEvent { Performer = host, Target = target };
            em.EventBus.RaiseLocalEvent(host, start);
            Assert.That(start.Handled, Is.True);
            Assert.That(em.HasComponent<ActiveDoAfterComponent>(host), Is.True, "windup");
        });
        await server.WaitRunTicks(ticks * (living ? 7 : 3));
        await server.WaitAssertion(() =>
        {
            Assert.That(em.HasComponent<ActiveDoAfterComponent>(host), Is.True, "consume");
        });
        await server.WaitRunTicks(ticks * (living ? 28 : 8));
        await server.WaitAssertion(() =>
        {
            Assert.That(em.GetComponent<MindComponent>(guest).OwnedEntity, Is.EqualTo(target));
            Assert.That(em.HasComponent<ActiveDoAfterComponent>(host), Is.True, "still consuming");
            if (switchState)
                server.System<MobStateSystem>().ChangeMobState(target, living ? MobState.Dead : MobState.Alive);
            if (interrupt)
                server.System<SharedTransformSystem>().SetCoordinates(target,
                    new Robust.Shared.Map.EntityCoordinates(map.Grid.Owner, 4, 0));
        });
        await server.WaitRunTicks(ticks * 2);
        await server.WaitAssertion(() =>
        {
            var current = em.GetComponent<MindComponent>(guest).OwnedEntity;
            var completed = !interrupt && (living || !switchState);
            Assert.That(em.HasComponent<AbsorbedVoiceComponent>(current), Is.EqualTo(completed));
            Assert.That(em.EntityExists(target), Is.EqualTo(!completed));
            if (completed)
            {
                Assert.That(em.GetComponent<AbsorbedVoiceComponent>(current!.Value).Watching, Is.EqualTo(host));
                Assert.That(server.System<MindSystem>().TryGetMind(host, out var owner, out _));
                Assert.That(Reserve(em, host), Is.EqualTo(64f + (living ? 37 : 13) * 0.5f).Within(0.1));
                Assert.That(server.System<Content.Shared.Actions.SharedActionsSystem>().GetActions(host)
                    .Count(id => em.GetComponent<MetaDataComponent>(id).EntityPrototype?.ID == "ActionChangelingDevour"), Is.EqualTo(1));
            }
            else
                Assert.That(current, Is.EqualTo(target));
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("host")]
    [TestCase("voice")]
    [TestCase("witness")]
    [TestCase("other")]
    public async Task AbsorbedLocalChatReachesOnlyTheHost(string listener)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true });
        var server = pair.Server;
        var client = pair.Client;
        var map = await pair.CreateTestMap();
        var player = pair.Player!;
        var host = EntityUid.Invalid;
        var proxy = EntityUid.Invalid;
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var minds = server.System<MindSystem>();
            server.PlayerMan.SetStatus(player, SessionStatus.InGame);
            server.System<GameTicker>().PlayerJoinGame(player, silent: true);
            host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var victim = em.SpawnAtPosition("MobHuman", map.GridCoords);
            var witness = em.SpawnAtPosition("MobHuman", map.GridCoords);
            var captor = minds.CreateMind(listener == "host" ? player.UserId : null, "captor");
            var guest = minds.CreateMind(listener == "voice" ? player.UserId : null, "voice");
            minds.TransferTo(captor, host);
            minds.TransferTo(guest, victim);
            if (listener == "witness")
                minds.TransferTo(minds.CreateMind(player.UserId, "witness"), witness);
            server.System<MobStateSystem>().ChangeMobState(victim, Content.Shared.Mobs.MobState.Dead);
            var genome = em.EnsureComponent<ChangelingGenomeComponent>(captor);
            server.System<AbsorbedVoiceSystem>().Remember(captor, genome, victim);
            proxy = guest.Comp.OwnedEntity!.Value;
            if (listener == "other")
            {
                minds.TransferTo(minds.CreateMind(player.UserId, "another voice"), witness);
                server.System<MobStateSystem>().ChangeMobState(witness, Content.Shared.Mobs.MobState.Dead);
                server.System<AbsorbedVoiceSystem>().Remember(captor, genome, witness);
                em.DeleteEntity(witness);
            }

            var actionIds = server.System<SharedActionsSystem>().GetActions(proxy)
                .Select(id => em.GetComponent<MetaDataComponent>(id).EntityPrototype?.ID).ToArray();
            Assert.That(actionIds, Is.EquivalentTo(new[] { "ActionLeaveAbsorbedVoice" }));
            em.DeleteEntity(victim);
        });
        await pair.RunTicksSync(16);
        // The pool can reuse a client's chat history across listeners.
        var secret = "Secretpine" + listener;
        var quiet = "Quietcedar" + listener;
        var aloud = "Localoak" + listener;
        var privateWhisper = "Willow" + listener;
        await server.WaitAssertion(() =>
        {
            var chat = server.System<ChatSystem>();
            chat.TrySendInGameICMessage(proxy, secret, InGameICChatType.Speak, ChatTransmitRange.Normal);
            chat.TrySendInGameICMessage(host, aloud, InGameICChatType.Speak, ChatTransmitRange.Normal);
            chat.TrySendInGameICMessage(host, quiet, InGameICChatType.Whisper, ChatTransmitRange.Normal);
        });
        await pair.RunTicksSync(80);
        await server.WaitAssertion(() =>
        {
            server.System<ChatSystem>().TrySendInGameICMessage(proxy, privateWhisper, InGameICChatType.Whisper,
                ChatTransmitRange.Normal);
        });
        await pair.RunTicksSync(18);
        await client.WaitAssertion(() =>
        {
            var history = client.ResolveDependency<IUserInterfaceManager>().GetUIController<ChatUIController>().History;
            var expected = listener == "host" ? 1 : 0;
            Assert.That(history.Count(x => x.Msg.Message.Contains(secret)), Is.EqualTo(expected));
            Assert.That(history.Count(x => x.Msg.Message.Contains(privateWhisper)), Is.EqualTo(expected));
            Assert.That(history.Any(x => x.Msg.Channel == ChatChannel.Local && x.Msg.Message.Contains(aloud)), Is.True);
            Assert.That(history.Any(x => x.Msg.Channel == ChatChannel.Whisper && x.Msg.Message.Contains(quiet)), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task AbsorbedVoicesSurviveTheMealAndCanLeaveIndependently()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var minds = server.System<MindSystem>();
            var voices = server.System<AbsorbedVoiceSystem>();
            var states = server.System<MobStateSystem>();
            var host = em.SpawnAtPosition("MobLing", map.GridCoords);
            var first = em.SpawnAtPosition("MobHuman", map.GridCoords);
            var second = em.SpawnAtPosition("MobHuman", map.GridCoords);
            var owner = minds.CreateMind(null, "ling");
            minds.TransferTo(owner, host);
            var firstMind = minds.CreateMind(null, "first");
            var secondMind = minds.CreateMind(null, "second");
            minds.TransferTo(firstMind, first);
            minds.TransferTo(secondMind, second);
            var genome = em.EnsureComponent<ChangelingGenomeComponent>(owner);
            genome.Primary = ChangelingForm.Hunger;
            genome.Forms.Add(ChangelingForm.Hunger);
            void Devour(EntityUid target)
            {
                var ev = new ChangelingDevouredEvent(host, target, true, true, true);
                em.EventBus.RaiseLocalEvent(host, ref ev, true);
            }
            Devour(first);
            Assert.That(firstMind.Comp.OwnedEntity, Is.EqualTo(first));
            states.ChangeMobState(first, Content.Shared.Mobs.MobState.Dead);
            states.ChangeMobState(second, Content.Shared.Mobs.MobState.Dead);
            SetReserve(em, host, 0);
            Devour(first);
            Assert.That(Reserve(em, host), Is.EqualTo(24));
            Devour(first);
            Assert.That(Reserve(em, host), Is.EqualTo(48));
            Devour(second);
            Assert.That(Reserve(em, host), Is.EqualTo(72));
            var proxy = firstMind.Comp.OwnedEntity!.Value;
            var other = secondMind.Comp.OwnedEntity!.Value;
            Assert.That(proxy, Is.Not.EqualTo(first));
            var a = em.GetComponent<AbsorbedVoiceComponent>(proxy);
            var b = em.GetComponent<AbsorbedVoiceComponent>(other);
            Assert.That(a.Number, Is.EqualTo(1));
            Assert.That(b.Number, Is.EqualTo(2));
            Assert.That(voices.Host(proxy, a), Is.EqualTo(host));
            Assert.That(voices.Host(proxy, b), Is.Null);
            Assert.That(a.Watching, Is.EqualTo(host));
            em.DeleteEntity(first);
            em.DeleteEntity(second);
            Assert.That(voices.Host(other, b), Is.EqualTo(host));
            var leave = new LeaveAbsorbedVoiceEvent { Performer = proxy };
            em.EventBus.RaiseLocalEvent(proxy, leave);
            Assert.That(leave.Handled, Is.True);
            Assert.That(voices.Host(proxy, a), Is.Null);
            Assert.That(em.HasComponent<Content.Shared.Ghost.GhostComponent>(firstMind.Comp.OwnedEntity), Is.True);
            Assert.That(voices.Host(other, b), Is.EqualTo(host));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ConsumingClownAndMimeUnlocksHonkWithoutChangingTheCoreGenes()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var ling = server.EntMan.SpawnAtPosition("MobLing", map.GridCoords);
            var clown = server.EntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            var mime = server.EntMan.SpawnAtPosition("MobHuman", map.GridCoords);
            var minds = server.System<MindSystem>();
            var roles = server.System<RoleSystem>();
            var lingMind = minds.CreateMind(null, "ling");
            var clownMind = minds.CreateMind(null, "clown");
            var mimeMind = minds.CreateMind(null, "mime");
            minds.TransferTo(lingMind, ling);
            minds.TransferTo(clownMind, clown);
            minds.TransferTo(mimeMind, mime);
            roles.MindAddJobRole(clownMind.Owner, clownMind.Comp, true, "Clown");
            roles.MindAddJobRole(mimeMind.Owner, mimeMind.Comp, true, "Mime");

            var select = new ChangelingGenomeMessage(ChangelingGenomeCommand.Select, ChangelingForm.Hunger)
            {
                Actor = ling,
                UiKey = ChangelingEvolutionUi.Key,
            };
            server.EntMan.EventBus.RaiseLocalEvent(ling, select);
            var genome = server.EntMan.GetComponent<ChangelingGenomeComponent>(lingMind);

            SetReserve(server.EntMan, ling, 40);
            var absorbedClown = new ChangelingDevouredEvent(ling, clown, true, true, true);
            server.EntMan.EventBus.RaiseLocalEvent(ling, ref absorbedClown, broadcast: true);
            Assert.That(Reserve(server.EntMan, ling), Is.EqualTo(64));
            server.EntMan.EventBus.RaiseLocalEvent(ling, ref absorbedClown, broadcast: true);
            Assert.That(Reserve(server.EntMan, ling), Is.EqualTo(88));
            Assert.That(genome.Forms, Is.EquivalentTo(new[] { ChangelingForm.Hunger }));

            var absorbedMime = new ChangelingDevouredEvent(ling, mime, true, true, true);
            server.EntMan.EventBus.RaiseLocalEvent(ling, ref absorbedMime, broadcast: true);
            Assert.Multiple(() =>
            {
                Assert.That(genome.Forms, Is.EquivalentTo(new[] { ChangelingForm.Hunger, ChangelingForm.Honk }));
                Assert.That(genome.Primary, Is.EqualTo(ChangelingForm.Hunger));
                Assert.That(Reserve(server.EntMan, ling), Is.EqualTo(ChangelingGenomeComponent.Capacity));
            });
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task LastResortTransfersTheMindAndKeepsItsGenome()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var ling = server.EntMan.SpawnAtPosition("MobLing", map.GridCoords);
            var minds = server.System<MindSystem>();
            var mind = minds.CreateMind(null, "ling");
            minds.TransferTo(mind, ling);
            var select = new ChangelingGenomeMessage(ChangelingGenomeCommand.Select, ChangelingForm.Wrath)
            {
                Actor = ling,
                UiKey = ChangelingEvolutionUi.Key,
            };
            server.EntMan.EventBus.RaiseLocalEvent(ling, select);
            var escape = new ChangelingEscapeActionEvent { Performer = ling };
            server.EntMan.EventBus.RaiseLocalEvent(ling, escape);
            Assert.That(mind.Comp.OwnedEntity, Is.Not.Null.And.Not.EqualTo(ling));
            var worm = mind.Comp.OwnedEntity.Value;
            Assert.Multiple(() =>
            {
                Assert.That(server.EntMan.GetComponent<MetaDataComponent>(worm).EntityPrototype?.ID, Is.EqualTo("MobChangelingWorm"));
                Assert.That(server.EntMan.GetComponent<ChangelingEvolutionComponent>(worm).Worm, Is.True);
                Assert.That(server.EntMan.HasComponent<Content.Server.Body.Components.RespiratorComponent>(worm), Is.False);
                Assert.That(server.System<Content.Shared.Tag.TagSystem>().HasTag(worm, new ProtoId<Content.Shared.Tag.TagPrototype>("DoorBumpOpener")), Is.False);
                Assert.That(server.EntMan.GetComponent<Content.Shared.DeadSpace.Languages.Components.LanguageComponent>(worm)
                    .KnownLanguages.Any(language => language.Id == "GeneralLanguage"), Is.True);
                Assert.That(server.EntMan.GetComponent<ChangelingGenomeComponent>(mind).Forms, Does.Contain(ChangelingForm.Wrath));
            });
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task MonsterSurvivesAStandardMagazineAndDrainsOnlyAtIntervals()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var ling = server.EntMan.SpawnAtPosition("MobLing", map.GridCoords);
            var minds = server.System<MindSystem>();
            var mind = minds.CreateMind(null, "ling");
            minds.TransferTo(mind, ling);
            var select = new ChangelingGenomeMessage(ChangelingGenomeCommand.Select, ChangelingForm.Envy)
            {
                Actor = ling,
                UiKey = ChangelingEvolutionUi.Key,
            };
            server.EntMan.EventBus.RaiseLocalEvent(ling, select);
            var genome = server.EntMan.GetComponent<ChangelingGenomeComponent>(mind);
            SetReserve(server.EntMan, ling, 100);
            var morph = new ChangelingInstantPowerEvent { Performer = ling, Power = ChangelingPower.Monster };
            server.EntMan.EventBus.RaiseLocalEvent(ling, morph);
            Assert.That(morph.Handled, Is.True);

            var body = mind.Comp.OwnedEntity.Value;
            var shell = server.EntMan.GetComponent<ChangelingMonstrosityComponent>(body);
            var now = server.ResolveDependency<IGameTiming>().CurTime;
            var system = server.System<ChangelingEvolutionSystem>();
            system.Update(0f);
            Assert.Multiple(() =>
            {
                Assert.That(Reserve(server.EntMan, body), Is.EqualTo(68));
                Assert.That(shell.NextDrain, Is.EqualTo(now + ChangelingMonstrosityComponent.GracePeriod));
            });

            shell.NextDrain = now;
            system.Update(0f);
            Assert.That(Reserve(server.EntMan, body), Is.EqualTo(65));

            var ammo = server.ResolveDependency<IPrototypeManager>().Index<EntityPrototype>(new ProtoId<EntityPrototype>("BulletLightRifleTrace"));
            Assert.That(ammo.TryComp<HitscanBasicDamageComponent>(out var shot, server.ResolveDependency<IComponentFactory>()), Is.True);
            var damage = server.System<DamageableSystem>();
            for (var i = 0; i < 30; i++)
                damage.TryChangeDamage(body, shot.Damage);

            system.Update(0f);
            Assert.Multiple(() =>
            {
                Assert.That(server.System<MobStateSystem>().IsAlive(body), Is.True);
                Assert.That(Reserve(server.EntMan, body), Is.EqualTo(65), "Hits must not drain biomass individually.");
                Assert.That(shell.CurrentDrain, Is.EqualTo(ChangelingMonstrosityComponent.PressureCost));
            });

            shell.NextDrain = now;
            system.Update(0f);
            Assert.That(Reserve(server.EntMan, body), Is.EqualTo(60));

            SetReserve(server.EntMan, body, 1);
            shell.NextDrain = now;
            system.Update(0f);
            Assert.Multiple(() =>
            {
                Assert.That(Reserve(server.EntMan, ling), Is.Zero);
                Assert.That(mind.Comp.OwnedEntity, Is.EqualTo(ling));
            });
        });
        await pair.CleanReturnAsync();
    }
}
