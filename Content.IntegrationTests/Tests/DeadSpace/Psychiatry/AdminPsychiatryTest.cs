// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System;
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Tests.Interaction;
using Content.Server.DeadSpace.Body.Neurology;
using Content.Server.DeadSpace.Psychiatry;
using Content.Server.Radio.EntitySystems;
using Content.Shared.Administration.Systems;
using Content.Shared.DeadSpace.Body.Neurology;
using Content.Shared.DeadSpace.Psychiatry;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Radio.Components;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.Mindshield.Components;
using Content.Shared.Storage;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests.DeadSpace.Psychiatry;

public sealed class AdminPsychiatryTest : InteractionTest
{
    protected override string PlayerPrototype => "MobHuman";

    [Test]
    public async Task RadioHallucinationsRequireEquippedAndEnabledCommonHeadset()
    {
        await Server.WaitAssertion(() =>
        {
            var inventory = SEntMan.System<InventorySystem>();
            var psych = SEntMan.System<PsychiatrySystem>();
            var headsets = SEntMan.System<HeadsetSystem>();
            var where = SEntMan.GetCoordinates(PlayerCoords);
            var headset = SEntMan.SpawnAtPosition("ClothingHeadsetMedical", where);
            var pack = SEntMan.SpawnAtPosition("ClothingBackpackMedical", where);
            Assert.That(psych.CanHearRadioWhisper(SPlayer), Is.False);
            Assert.That(inventory.TryEquip(SPlayer, headset, "ears", silent: true), Is.True);
            Assert.That(psych.CanHearRadioWhisper(SPlayer), Is.True);
            headsets.SetEnabled(headset, false);
            Assert.That(psych.CanHearRadioWhisper(SPlayer), Is.False);
            headsets.SetEnabled(headset, true);
            Assert.That(psych.CanHearRadioWhisper(SPlayer), Is.True);
            SEntMan.GetComponent<ActiveRadioComponent>(headset).Channels.Clear();
            Assert.That(psych.CanHearRadioWhisper(SPlayer), Is.False);
            Assert.That(inventory.TryUnequip(SPlayer, "ears", silent: true), Is.True);
            Assert.That(psych.CanHearRadioWhisper(SPlayer), Is.False);
            Assert.That(inventory.TryEquip(SPlayer, pack, "back", silent: true), Is.True);
            Assert.That(SEntMan.System<SharedStorageSystem>().Insert(pack, headset, out _), Is.True);
            Assert.That(psych.CanHearRadioWhisper(SPlayer), Is.False);
        });
    }

    [Test]
    public async Task DebugHealPreventsSuppressedTraumaFromReturning()
    {
        await Server.WaitAssertion(() =>
        {
            SEntMan.AddComponent<MindShieldComponent>(SPlayer);
            SEntMan.AddComponent<PsychiatryHeadTraumaComponent>(SPlayer);
            Assert.That(SEntMan.GetComponent<PsychiatryHeadTraumaComponent>(SPlayer).Suppressed, Is.True);
            SEntMan.System<RejuvenateSystem>().PerformRejuvenate(SPlayer);
            SEntMan.RemoveComponent<MindShieldComponent>(SPlayer);
        });
        await RunSeconds(2f);
        await Server.WaitAssertion(() => Assert.That(SEntMan.HasComponent<SchizophreniaComponent>(SPlayer), Is.False));
    }

    [TestCase("MobHuman")]
    [TestCase("MobDiona")]
    [TestCase("MobIPC")]
    public async Task RejuvenationClearsAllStagesAndRepairsTheSameBrain(string prototype)
    {
        var patient = SPlayer;
        EntityUid organ = default;
        BrainFunction[] original = [];
        await Server.WaitAssertion(() =>
        {
            if (prototype != "MobHuman")
                patient = SEntMan.SpawnAtPosition(prototype, SEntMan.GetCoordinates(PlayerCoords));
            var psych = SEntMan.System<PsychiatrySystem>();
            var neuro = SEntMan.System<NeurologySystem>();
            var ipc = prototype == "MobIPC";
            var brain = neuro.Tissue(patient);
            organ = neuro.Organ(patient).Value;
            original = brain.Functions.ToArray();
            foreach (var stage in new[] { SchizophreniaStage.Incipient, SchizophreniaStage.Latent,
                         SchizophreniaStage.Simple, SchizophreniaStage.Acute })
            {
                psych.ApplyNew(patient, stage, true, "test",
                    ipc ? PsychiatryIllnessKind.Cyberpsychosis : PsychiatryIllnessKind.Schizophrenia);
                Assert.That(SEntMan.GetComponent<SchizophreniaComponent>(patient).Foci, Is.Not.Zero);
                SEntMan.EnsureComponent<PsychogenDoseComponent>(patient).Units = 4;
                var head = SEntMan.EnsureComponent<CranialComponent>(patient);
                neuro.Injure(brain, 0, BrainMap.Destroyed);
                neuro.Injure(brain, 1, 2);
                if (ipc)
                {
                    brain.EmptySockets = BrainMap.Bit(0);
                    brain.Hot = BrainMap.Bit(1);
                    brain.Heat[1] = 90;
                }
                else
                {
                    head.Bleeding = BrainMap.Bit(1);
                    head.Blood[1] = 70;
                    head.Swelling[1] = 25;
                }
                neuro.Refresh(patient, head, brain);
                Assert.That(SEntMan.HasComponent<NeurologicalComponent>(patient), Is.True);
                SEntMan.System<RejuvenateSystem>().PerformRejuvenate(patient);
                Assert.That(SEntMan.HasComponent<SchizophreniaComponent>(patient), Is.False);
                Assert.That(SEntMan.HasComponent<PsychogenDoseComponent>(patient), Is.False);
                Assert.That(SEntMan.HasComponent<CranialComponent>(patient), Is.False);
                Assert.That(SEntMan.HasComponent<NeurologicalComponent>(patient), Is.False);
                Assert.That(brain.Damage.All(value => value == 0), Is.True);
                Assert.That(brain.Heat.All(value => value == 0), Is.True);
                Assert.That(brain.EmptySockets | brain.Shorts | brain.Hot | brain.Legs, Is.Zero);
            }
        });
        await RunSeconds(2f);
        await Server.WaitAssertion(() =>
        {
            var neuro = SEntMan.System<NeurologySystem>();
            Assert.That(neuro.Organ(patient), Is.EqualTo(organ));
            Assert.That(neuro.Tissue(patient).Functions, Is.EqualTo(original));
            Assert.That(SEntMan.HasComponent<SchizophreniaComponent>(patient), Is.False);
            Assert.That(SEntMan.HasComponent<NeurologicalComponent>(patient), Is.False);
            Assert.That(SEntMan.HasComponent<CranialComponent>(patient), Is.False);
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task UseAllSamplesFromBox(bool ipc)
    {
        var patient = SPlayer;
        var samples = new Dictionary<string, EntityUid>();
        var id = ipc ? "AdminPsychiatryChip" : "AdminPsychiatryPill";
        await Server.WaitAssertion(() =>
        {
            var where = SEntMan.GetCoordinates(PlayerCoords);
            var box = SEntMan.SpawnAtPosition("BoxAdminPsychiatry", where);
            var storage = SEntMan.GetComponent<StorageComponent>(box);
            Assert.That(storage.StoredItems, Has.Count.EqualTo(32));
            foreach (var item in storage.StoredItems.Keys)
            {
                var sample = SEntMan.GetComponent<AdminPsychiatrySampleComponent>(item);
                if (sample.Positronic != ipc)
                    continue;
                var proto = SEntMan.GetComponent<MetaDataComponent>(item).EntityPrototype.ID;
                Assert.That(proto, Does.StartWith(id));
                samples.Add(proto[id.Length..], item);
            }
            Assert.That(samples, Has.Count.EqualTo(16));
            if (ipc)
                patient = SEntMan.SpawnAtPosition("MobIPC", where);
        });

        async Task Use(string name)
        {
            var item = samples[name];
            await Server.WaitAssertion(() =>
            {
                var hands = SEntMan.System<SharedHandsSystem>();
                Assert.That(hands.TryPickup(patient, item), Is.True, name);
                Assert.That(SEntMan.System<SharedInteractionSystem>().UseInHandInteraction(patient, item), Is.True, name);
            });
            await RunSeconds(ipc ? 0.2f : 1f);
            await Server.WaitAssertion(() => Assert.That(SEntMan.EntityExists(item), Is.False, name));
        }

        foreach (var stage in new[] { SchizophreniaStage.Incipient, SchizophreniaStage.Latent,
                     SchizophreniaStage.Simple, SchizophreniaStage.Acute })
        {
            await Use(stage.ToString());
            await Server.WaitAssertion(() =>
            {
                var illness = SEntMan.GetComponent<SchizophreniaComponent>(patient);
                Assert.That(illness.Stage, Is.EqualTo(stage));
                Assert.That(illness.Kind, Is.EqualTo(ipc ? PsychiatryIllnessKind.Cyberpsychosis : PsychiatryIllnessKind.Schizophrenia));
                Assert.That(illness.Episode, Is.EqualTo(stage == SchizophreniaStage.Acute));
                Assert.That(illness.Foci, Is.Not.Zero);
            });
        }

        foreach (var function in Enum.GetValues<BrainFunction>())
        {
            await Use(function.ToString());
            await Server.WaitAssertion(() =>
            {
                var illness = SEntMan.GetComponent<SchizophreniaComponent>(patient);
                Assert.That(illness.Stage, Is.EqualTo(SchizophreniaStage.Acute));
                Assert.That(illness.Symptoms, Is.EqualTo(BrainMap.Bit((int) function)));
                var index = Enumerable.Range(0, BrainMap.Count).Single(i => (illness.Foci & BrainMap.Bit(i)) != 0);
                var brain = SEntMan.System<NeurologySystem>().Tissue(patient);
                Assert.That(brain.Functions[index % BrainMap.Half], Is.EqualTo(function));
            });
        }

        await Use("All");
        await Server.WaitAssertion(() =>
        {
            var illness = SEntMan.GetComponent<SchizophreniaComponent>(patient);
            Assert.That(illness.Symptoms, Is.EqualTo((1 << BrainMap.Half) - 1));
            Assert.That(illness.VisualEpisode && illness.Auditory && illness.Garble, Is.True);
        });
        await Use(ipc ? "ShortCircuit" : "Hematoma");
        await Use(ipc ? "Overheat" : "Edema");
        await Use(ipc ? "Burnout" : "Necrosis");
        await Server.WaitAssertion(() => Assert.That(SEntMan.HasComponent<SchizophreniaComponent>(patient), Is.True));
        await Use("Clear");
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<SchizophreniaComponent>(patient), Is.False);
            var brain = SEntMan.System<NeurologySystem>().Tissue(patient);
            var head = SEntMan.GetComponent<CranialComponent>(patient);
            if (ipc)
            {
                Assert.That(brain.Shorts, Is.EqualTo(BrainMap.Bit(5) | BrainMap.Bit(6)));
                Assert.That(brain.Hot, Is.EqualTo(BrainMap.Bit(6)));
                Assert.That(brain.Damage[4], Is.EqualTo(BrainMap.Destroyed));
            }
            else
            {
                Assert.That(head.Bleeding, Is.EqualTo(BrainMap.Bit(1)));
                Assert.That(head.Blood[1], Is.GreaterThanOrEqualTo(45));
                Assert.That(head.Swelling[4], Is.GreaterThan(0));
                Assert.That(head.Pressure, Is.GreaterThan(0));
                Assert.That(brain.Damage[8], Is.EqualTo(BrainMap.Destroyed));
            }
        });
    }

    [Test]
    public async Task VisionPillUsesThePatientsOwnAnatomy()
    {
        var patients = new Dictionary<string, EntityUid>();
        await Server.WaitAssertion(() =>
        {
            var where = SEntMan.GetCoordinates(PlayerCoords);
            var hands = SEntMan.System<SharedHandsSystem>();
            var actions = SEntMan.System<SharedInteractionSystem>();
            foreach (var species in new[] { "MobHuman", "MobDwarf", "MobFelinid", "MobTajaran", "MobReptilian",
                         "MobKobolt", "MobVox", "MobPlaf", "MobVulpkanin", "MobMoth", "MobArachnid", "MobDiona",
                         "MobDemon", "MobXenomorph" })
            {
                var patient = SEntMan.SpawnAtPosition(species, where);
                patients.Add(species, patient);
                var pill = SEntMan.SpawnAtPosition("AdminPsychiatryPillVision", where);
                Assert.That(hands.TryPickup(patient, pill), Is.True, species);
                Assert.That(actions.UseInHandInteraction(patient, pill), Is.True, species);
            }
        });

        await RunSeconds(1.5f);
        await Server.WaitAssertion(() =>
        {
            foreach (var (species, patient) in patients)
            {
                Assert.That(SEntMan.TryGetComponent<SchizophreniaComponent>(patient, out var illness), Is.True, species);
                var brain = SEntMan.System<NeurologySystem>().Tissue(patient);
                var index = Enumerable.Range(0, BrainMap.Count).Single(i => (illness.Foci & BrainMap.Bit(i)) != 0);
                Assert.That(brain.Functions[index % BrainMap.Half], Is.EqualTo(BrainFunction.Vision), species);
                Assert.That(illness.VisualEpisode, Is.True, species);
                Assert.That(illness.Auditory, Is.False, species);
            }
        });
    }

    [Test]
    public async Task IpcCanApplyChipByClickingOnItself()
    {
        await Server.WaitAssertion(() =>
        {
            var where = SEntMan.GetCoordinates(PlayerCoords);
            var patient = SEntMan.SpawnAtPosition("MobIPC", where);
            var chip = SEntMan.SpawnAtPosition("AdminPsychiatryChipLatent", where);
            Assert.That(SEntMan.System<SharedHandsSystem>().TryPickup(patient, chip), Is.True);
            SEntMan.System<SharedInteractionSystem>().UserInteraction(patient, where, patient);
            var illness = SEntMan.GetComponent<SchizophreniaComponent>(patient);
            Assert.That(illness.Kind, Is.EqualTo(PsychiatryIllnessKind.Cyberpsychosis));
            Assert.That(illness.Stage, Is.EqualTo(SchizophreniaStage.Latent));
            Assert.That(SEntMan.IsQueuedForDeletion(chip), Is.True);
        });
    }

    [Test]
    public async Task ChipCannotBeConsumedByOrganicUser()
    {
        var chip = await PlaceInHands("AdminPsychiatryChipAcute");
        await UseInHand();
        await RunTicks(3);
        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(ToServer(chip)), Is.True);
            Assert.That(SEntMan.HasComponent<SchizophreniaComponent>(SPlayer), Is.False);
        });
    }
}
