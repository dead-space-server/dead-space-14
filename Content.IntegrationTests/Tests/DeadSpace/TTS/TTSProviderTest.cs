// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Content.Shared.Corvax.TTS;
using Content.Shared.DeadSpace.TTS;
using Content.Shared.Humanoid;
using Content.Shared.Preferences;
using Content.Shared.VoiceMask;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.Manager;
using Robust.Shared.Serialization.Markdown.Mapping;
using Robust.UnitTesting;

namespace Content.IntegrationTests.Tests.DeadSpace.TTS;

[TestFixture]
public sealed class TTSProviderTest
{
    private static readonly ProtoId<TTSVoicePrototype> AlyxVoice = "NTTSAlyx";
    private static readonly ProtoId<TTSVoicePrototype>[] ReservedVoices =
        ["NTTSGlados", "NTTSAdjutant", "NTTSHermaeusMora", "NTTSVillager"];

    private const string MaxLengthVoice = "Ds14MaskVoiceId0123456789012345678901234567890123456789012345678";
    private const string OversizedVoice = MaxLengthVoice + "9";

    [TestPrototypes]
    private const string Prototypes = @"
- type: ttsVoice
  id: " + MaxLengthVoice + @"
  name: tts-voice-name-eugene
  sex: Unsexed
  speaker: ds14_mask_boundary

- type: ttsVoice
  id: " + OversizedVoice + @"
  name: tts-voice-name-eugene
  sex: Unsexed
  speaker: ds14_mask_oversized

- type: ttsVoice
  id: Ds14LegacyTestVoice
  name: tts-voice-name-eugene
  sex: Unsexed
  speaker: ds14_test_speaker

- type: ttsVoice
  id: NTTSDs14TestVoice
  provider: ntts
  name: tts-voice-name-eugene
  sex: Unsexed
  speaker: ds14_test_speaker

- type: ttsVoice
  id: NTTSDs14OtherTestVoice
  provider: ntts
  name: tts-voice-name-eugene
  sex: Unsexed
  speaker: ds14_other_test_speaker

- type: entity
  id: Ds14TtsVoiceOverrideTest
  parent: MobAdminToy
  components:
  - type: TTS
    voice: NTTSDs14TestVoice
    voices:
      silero: Ds14LegacyTestVoice
      ntts: NTTSDs14OtherTestVoice
";

    [Test]
    public async Task VoiceMaskRejectsOversizedIdsEvenForRegisteredVoices()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            server.ResolveDependency<IConfigurationManager>().SetCVar(TTSProviderCVars.Provider, TTSVoices.Silero);
            var em = server.EntMan;
            var mask = em.SpawnAtPosition("ClothingMaskGasVoiceChameleon", map.GridCoords);
            var voices = em.GetComponent<VoiceMaskComponent>(mask).Voices;
            Assert.That(MaxLengthVoice.Length, Is.EqualTo(64));
            var valid = new VoiceMaskChangeVoiceMessage(MaxLengthVoice);
            em.EventBus.RaiseLocalEvent(mask, valid);
            Assert.That(voices[TTSVoices.Silero], Is.EqualTo(MaxLengthVoice));
            foreach (var id in new[] { OversizedVoice, string.Empty, "NTTSDs14TestVoice" })
            {
                var invalid = new VoiceMaskChangeVoiceMessage(id);
                em.EventBus.RaiseLocalEvent(mask, invalid);
                Assert.That(voices[TTSVoices.Silero], Is.EqualTo(MaxLengthVoice));
            }
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task LegacyExportAndBothSelectionsSurviveProviderChanges()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            Dirty = true,
        });
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var cfg = server.ResolveDependency<IConfigurationManager>();
            var prototypes = server.ResolveDependency<IPrototypeManager>();
            var appearance = server.System<SharedHumanoidAppearanceSystem>();
            var session = server.ResolveDependency<IPlayerManager>().Sessions.Single();
            var alyx = prototypes.Index(AlyxVoice);
            Assert.That(HumanoidCharacterProfile.CanHaveVoice(alyx, Sex.Male), Is.True);
            Assert.That(HumanoidCharacterProfile.CanHaveVoice(alyx, Sex.Female), Is.True);
            Assert.That(HumanoidCharacterProfile.CanHaveVoice(alyx, Sex.Unsexed), Is.True);
            Assert.That(TTSVoices.Resolve(prototypes, TTSVoices.Ntts, "Glados")!.ID, Is.EqualTo("NTTSGlados"));
            Assert.That(TTSVoices.Resolve(prototypes, TTSVoices.Ntts, "Ellie")!.ID, Is.EqualTo("NTTSCirilla"));
            var profile = new HumanoidCharacterProfile { Voice = "Ds14LegacyTestVoice" };
            var export = (MappingDataNode) appearance.ToDataNode(profile);
            ((MappingDataNode) export["profile"]).Remove("ttsVoices");
            using var writer = new StringWriter();
            export.Write(writer);

            cfg.SetCVar(TTSProviderCVars.Provider, TTSVoices.Ntts);
            using var legacyFile = new MemoryStream(Encoding.UTF8.GetBytes(writer.ToString()));
            var imported = appearance.FromStream(legacyFile, session, []);
            Assert.That(imported.Voice, Is.EqualTo("Ds14LegacyTestVoice"));
            Assert.That(imported.TtsVoices[TTSVoices.Ntts], Is.EqualTo("NTTSDs14TestVoice"));
            Assert.That(imported.GetVoice(TTSVoices.Ntts, prototypes), Is.EqualTo("NTTSDs14TestVoice"));

            imported = imported.WithTtsVoice(TTSVoices.Ntts, "NTTSKleiner");
            var serializer = server.ResolveDependency<ISerializationManager>();
            var roundTrip = serializer.Read<HumanoidProfileExport>(appearance.ToDataNode(imported));
            cfg.SetCVar(TTSProviderCVars.Provider, TTSVoices.Silero);
            roundTrip.Profile.EnsureValid(session, server.InstanceDependencyCollection, []);
            Assert.That(roundTrip.Profile.Voice, Is.EqualTo("Ds14LegacyTestVoice"));
            Assert.That(roundTrip.Profile.TtsVoices[TTSVoices.Ntts], Is.EqualTo("NTTSKleiner"));

            var fallback = new HumanoidCharacterProfile { Voice = "Eugene" }.WithSex(Sex.Male);
            fallback.EnsureValid(session, server.InstanceDependencyCollection, []);
            Assert.That(fallback.Voice, Is.EqualTo("Eugene"));
            Assert.That(fallback.GetVoice(TTSVoices.Ntts, prototypes), Is.EqualTo("NTTSBarni"));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ReservedNttsVoicesRemainForEntitiesAndAreRejectedForCharacters()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        await pair.Server.WaitAssertion(() =>
        {
            var server = pair.Server;
            var prototypes = server.ResolveDependency<IPrototypeManager>();
            var session = server.ResolveDependency<IPlayerManager>().Sessions.Single();
            foreach (var id in ReservedVoices)
            {
                var voice = prototypes.Index(id);
                Assert.That(voice.RoundStart, Is.False);
                foreach (var sex in new[] { Sex.Male, Sex.Female, Sex.Unsexed })
                    Assert.That(HumanoidCharacterProfile.CanHaveVoice(voice, sex), Is.False);
                var profile = new HumanoidCharacterProfile().WithSex(Sex.Female).WithVoice("Maiev").WithTtsVoice(TTSVoices.Ntts, id.Id);
                profile.EnsureValid(session, server.InstanceDependencyCollection, []);
                Assert.That(profile.TtsVoices[TTSVoices.Ntts], Is.EqualTo("NTTSCirilla"));
                Assert.That(profile.Voice, Is.EqualTo("Maiev"));
                Assert.That(TTSVoices.Resolve(prototypes, TTSVoices.Ntts, id.Id)!.ID, Is.EqualTo(id.Id));
            }
            Assert.That(TTSVoices.Resolve(prototypes, TTSVoices.Ntts, "Glados")!.ID, Is.EqualTo("NTTSGlados"));
            Assert.That(TTSVoices.Resolve(prototypes, TTSVoices.Ntts, "Adjutant")!.ID, Is.EqualTo("NTTSAdjutant"));
            Assert.That(TTSVoices.Resolve(prototypes, TTSVoices.Ntts, "Hermaeus")!.ID, Is.EqualTo("NTTSHermaeusMora"));
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("NTTSBiden")]
    [TestCase("NTTSObama")]
    [TestCase("NTTSTrump")]
    [TestCase("NTTSMitaghost")]
    public async Task RemovedVoiceFallsBackForExistingCharacters(string voiceId)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var prototypes = server.ResolveDependency<IPrototypeManager>();
            var session = server.ResolveDependency<IPlayerManager>().Sessions.Single();
            var profile = new HumanoidCharacterProfile().WithSex(Sex.Female).WithVoice("Maiev")
                .WithTtsVoice(TTSVoices.Ntts, voiceId);

            Assert.That(prototypes.TryIndex<TTSVoicePrototype>(voiceId, out _), Is.False);
            profile.EnsureValid(session, server.InstanceDependencyCollection, []);
            Assert.That(profile.GetVoice(TTSVoices.Ntts, prototypes), Is.EqualTo("NTTSCirilla"));
            Assert.That(profile.Voice, Is.EqualTo("Maiev"));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task NttsOnlyEntityVoiceFallsBackToSilero()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.ResolveDependency<IEntityManager>();
            var prototypes = server.ResolveDependency<IPrototypeManager>();
            var toy = entities.SpawnEntity("MobAdminToy", MapCoordinates.Nullspace);
            var tts = entities.EnsureComponent<TTSComponent>(toy);
            tts.Voices[TTSVoices.Ntts] = "NTTSDs14TestVoice";

            var fallbackVoice = TTSVoices.GetVoice(tts, TTSVoices.Silero);
            var resolvedVoice = TTSVoices.Resolve(prototypes, TTSVoices.Silero, fallbackVoice);
            Assert.That(resolvedVoice?.ID, Is.EqualTo("Ds14LegacyTestVoice"));
            Assert.That(tts.Voices.ContainsKey(TTSVoices.Silero), Is.False);

            entities.DeleteEntity(toy);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task ExplicitEntityVoiceOverridesProviderDefaultsAndCanBeRestored()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        await pair.Server.WaitAssertion(() =>
        {
            var entities = pair.Server.ResolveDependency<IEntityManager>();
            var prototypes = pair.Server.ResolveDependency<IPrototypeManager>();
            EntProtoId entityId = "Ds14TtsVoiceOverrideTest";
            var uid = entities.SpawnEntity(entityId, MapCoordinates.Nullspace);
            var tts = entities.GetComponent<TTSComponent>(uid);
            pair.Server.ResolveDependency<IConfigurationManager>().SetCVar(TTSProviderCVars.Provider, TTSVoices.Silero);
            var initial = TTSVoices.GetVoice(tts, TTSVoices.Ntts);
            Assert.That(tts.VoicePrototypeId, Is.EqualTo("Ds14LegacyTestVoice"));
            Assert.That(initial, Is.EqualTo("NTTSDs14TestVoice"));
            Assert.That(TTSVoices.Resolve(prototypes, TTSVoices.Silero, initial)!.ID,
                Is.EqualTo("Ds14LegacyTestVoice"));

            tts.VoicePrototypeId = "NTTSDs14OtherTestVoice";
            Assert.That(TTSVoices.GetVoice(tts, TTSVoices.Ntts), Is.EqualTo("NTTSDs14OtherTestVoice"));
            tts.VoicePrototypeId = null;
            Assert.That(TTSVoices.GetVoice(tts, TTSVoices.Ntts), Is.EqualTo("NTTSDs14OtherTestVoice"));
            Assert.That(TTSVoices.GetVoice(tts, TTSVoices.Silero), Is.EqualTo("Ds14LegacyTestVoice"));

            tts.VoicePrototypeId = initial;
            Assert.That(TTSVoices.GetVoice(tts, TTSVoices.Ntts), Is.EqualTo("NTTSDs14TestVoice"));
            entities.DeleteEntity(uid);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task PawnShowsProfileVoiceForCurrentProvider()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var entities = server.ResolveDependency<IEntityManager>();
            var config = server.ResolveDependency<IConfigurationManager>();
            var appearance = server.System<SharedHumanoidAppearanceSystem>();
            var pawn = entities.SpawnEntity("MobHuman", MapCoordinates.Nullspace);
            var profile = new HumanoidCharacterProfile().WithVoice("Ds14LegacyTestVoice")
                .WithTtsVoice(TTSVoices.Ntts, "NTTSDs14OtherTestVoice");

            config.SetCVar(TTSProviderCVars.Provider, TTSVoices.Ntts);
            appearance.LoadProfile(pawn, profile);
            var tts = entities.GetComponent<TTSComponent>(pawn);
            Assert.That(tts.VoicePrototypeId, Is.EqualTo("NTTSDs14OtherTestVoice"));

            config.SetCVar(TTSProviderCVars.Provider, TTSVoices.Silero);
            Assert.That(tts.VoicePrototypeId, Is.EqualTo("Ds14LegacyTestVoice"));

            config.SetCVar(TTSProviderCVars.Provider, TTSVoices.Ntts);
            tts.VoicePrototypeId = "Ds14LegacyTestVoice";
            Assert.That(tts.VoicePrototypeId, Is.EqualTo("NTTSDs14TestVoice"));

            tts.VoicePrototypeId = null;
            Assert.That(tts.VoicePrototypeId, Is.EqualTo("NTTSDs14OtherTestVoice"));
            entities.DeleteEntity(pawn);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task EntityVoiceAndCloneRetainBothProviders()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        await pair.Server.WaitAssertion(() =>
        {
            var entities = pair.Server.ResolveDependency<IEntityManager>();
            var appearance = pair.Server.System<SharedHumanoidAppearanceSystem>();
            var source = entities.SpawnEntity("MobHuman", MapCoordinates.Nullspace);
            var clone = entities.SpawnEntity("MobHuman", MapCoordinates.Nullspace);
            entities.GetComponent<TTSComponent>(source).VoicePrototypeId = "NTTSDs14TestVoice";
            entities.GetComponent<TTSComponent>(clone).VoicePrototypeId = "NTTSDs14TestVoice";
            var sourceAppearance = entities.GetComponent<HumanoidAppearanceComponent>(source);
            appearance.SetTTSVoice(source, "Eugene", sourceAppearance, new Dictionary<string, string> { [TTSVoices.Ntts] = "NTTSKleiner" });
            Assert.That(TTSVoices.GetVoice(entities.GetComponent<TTSComponent>(source), TTSVoices.Ntts),
                Is.EqualTo("NTTSKleiner"));
            appearance.CloneAppearance(source, clone);
            var tts = entities.GetComponent<TTSComponent>(clone);
            Assert.That(TTSVoices.GetVoice(tts, TTSVoices.Silero), Is.EqualTo("Eugene"));
            Assert.That(TTSVoices.GetVoice(tts, TTSVoices.Ntts), Is.EqualTo("NTTSKleiner"));
            entities.DeleteEntity(source);
            entities.DeleteEntity(clone);
        });
        await pair.CleanReturnAsync();
    }
}
