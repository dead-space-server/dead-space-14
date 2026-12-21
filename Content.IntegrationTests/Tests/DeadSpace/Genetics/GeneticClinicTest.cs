// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Client.DeadSpace.Genetics;
using Content.Server.DeadSpace.Genetics;
using Content.Server.DeviceLinking.Systems;
using Content.Server.Power.Components;
using Content.Server.Station.Systems;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Events;
using Content.Shared.DeadSpace.Genetics;
using Content.Shared.DoAfter;
using Content.Shared.Fluids.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Access.Components;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Roles;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;
using SpriteComponent = Robust.Client.GameObjects.SpriteComponent;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests.DeadSpace.Genetics;

[TestFixture]
public sealed class GeneticClinicTest
{
    private static EntityUid Machine(IEntityManager em, MapCoordinates at, string prototype)
    {
        var uid = em.Spawn(prototype, at);
        em.RemoveComponent<ApcPowerReceiverComponent>(uid);
        Assert.That(em.System<SharedTransformSystem>().AnchorEntity(uid), Is.True);
        return uid;
    }

    [TestCase("MedicalDoctor", "MedicalPDA", "DoctorSpecialization", "DoctorTitleGeneticist")]
    [TestCase("Scientist", "SciencePDA", "ScientistSpecialization", "ScientistTitleGeneticist")]
    [TestCase("Botanist", "BotanistPDA", null, null)]
    [TestCase("MedicalDoctor", "MedicalPDA", null, null)]
    [TestCase("Scientist", "SciencePDA", null, null)]
    public async Task PlantStationChecksTheIssuedPdaOnOpenInsertAndEject(string jobId, string pda, string group, string title)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var at = map.MapCoords;
            var lab = Machine(em, at, "GeneticsPlantStation");
            var user = em.Spawn("MobHuman", at);
            var device = em.Spawn(pda, at);
            Assert.That(em.System<InventorySystem>().TryEquip(user, device, "id", silent: true, force: true), Is.True);
            var job = server.ResolveDependency<IPrototypeManager>().Index<JobPrototype>(jobId);
            var station = em.System<StationSpawningSystem>();
            var loadout = new RoleLoadout("Job" + jobId);
            if (title != null)
                loadout.SelectedLoadouts[group] = [new Loadout { Prototype = title }];
            station.SetPdaAndIdCardData(user, "Genetics", job, null, loadout);

            var opening = new ActivatableUIOpenAttemptEvent(user, true);
            em.EventBus.RaiseLocalEvent(lab, opening);
            Assert.That(opening.Cancelled, Is.EqualTo(title == null));
            var seeds = em.Spawn("TomatoSeeds", at);
            var hands = em.System<SharedHandsSystem>();
            Assert.That(hands.TryPickupAnyHand(user, seeds), Is.True);
            var insert = new InteractUsingEvent(user, seeds, lab, map.GridCoords);
            em.EventBus.RaiseLocalEvent(lab, insert);
            Assert.That(insert.Handled, Is.EqualTo(title != null));
            var container = em.System<SharedContainerSystem>().GetContainer(lab, GeneticsChamberComponent.Slot);
            if (title == null)
            {
                Assert.That(container.ContainedEntities, Is.Empty);
                return;
            }

            Assert.That(container.ContainedEntities, Does.Contain(seeds));
            var ui = em.System<UserInterfaceSystem>();
            Assert.That(ui.TryOpenUi(lab, GeneticsUiKey.Laboratory, user), Is.True);
            void Eject()
            {
                Assert.That(ui.TryGetUiState<GeneticsState>(lab, GeneticsUiKey.Laboratory, out var state), Is.True);
                em.EventBus.RaiseLocalEvent(lab, new GeneticsMessage(state.Revision, GeneticsAction.Eject)
                {
                    Actor = user,
                    UiKey = GeneticsUiKey.Laboratory,
                });
            }

            var oversized = new string('A', 129);
            Assert.That(ui.TryGetUiState<GeneticsState>(lab, GeneticsUiKey.Laboratory, out var current), Is.True);
            foreach (var command in new[]
            {
                new GeneticsMessage(current.Revision, GeneticsAction.Eject, trait: oversized)
                {
                    Actor = user,
                    UiKey = GeneticsUiKey.Laboratory,
                },
                new GeneticsMessage(current.Revision, GeneticsAction.Eject, tissue: new GeneticsTissue(oversized, default))
                {
                    Actor = user,
                    UiKey = GeneticsUiKey.Laboratory,
                },
            })
            {
                em.EventBus.RaiseLocalEvent(lab, command);
                Assert.That(container.ContainedEntities, Does.Contain(seeds));
            }
            station.SetPdaAndIdCardData(user, "Genetics", job, null);
            Eject();
            Assert.That(container.ContainedEntities, Does.Contain(seeds));
            station.SetPdaAndIdCardData(user, "Genetics", job, null, loadout);
            Eject();
            Assert.That(container.ContainedEntities, Is.Empty);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("CaptainIDCard", true)]
    [TestCase("HoPIDCard", true)]
    [TestCase("ResearchIDCard", false)]
    public async Task GeneticsAccessCanBeGrantedAndRevokedThroughIdConsole(string authority, bool allowed)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var grid = await pair.CreateTestMap();
        var em = server.EntMan;
        await server.WaitAssertion(() =>
        {
            EntityUid Spawn(string id) => em.SpawnAtPosition(id, grid.GridCoords);
            var terminal = Spawn("ComputerId");
            var user = Spawn("MobHuman");
            var scientist = Spawn("MobHuman");
            var lab = Machine(em, grid.MapCoords, "GeneticsPlantStation");
            var containers = server.System<SharedContainerSystem>();
            var slot = containers.GetContainer(terminal, IdCardConsoleComponent.TargetIdCardSlotId);
            var authSlot = containers.GetContainer(terminal, IdCardConsoleComponent.PrivilegedIdCardSlotId);
            var card = Spawn("ResearchIDCard");
            Assert.That(containers.Insert(Spawn(authority), authSlot), Is.True);
            Assert.That(containers.Insert(card, slot), Is.True);
            var access = server.System<Content.Shared.Access.Systems.SharedAccessSystem>();
            var tags = access.TryGetTags(card)!.ToList();
            Assert.That(tags.Any(tag => tag.Id == "Genetics"), Is.False);
            void Write(bool grant)
            {
                var message = new IdCardConsoleComponent.WriteToTargetIdMessage("Researcher", "Scientist",
                    grant ? [.. tags, "Genetics"] : tags, default)
                {
                    Actor = user,
                    UiKey = IdCardConsoleComponent.IdCardConsoleUiKey.Key,
                };
                em.EventBus.RaiseLocalEvent(terminal, message);
            }
            Write(true);
            Assert.That(containers.Remove(card, slot), Is.True);
            var hands = server.System<SharedHandsSystem>();
            Assert.That(hands.TryPickupAnyHand(scientist, card), Is.True);
            var open = new ActivatableUIOpenAttemptEvent(scientist, true);
            em.EventBus.RaiseLocalEvent(lab, open);
            Assert.That(open.Cancelled, Is.EqualTo(!allowed));
            Assert.That(containers.Insert(card, slot), Is.True);
            Write(false);
            Assert.That(access.TryGetTags(card), Is.EquivalentTo(tags));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SeedFragmentsReadRealLociAndRevealTheContractWithoutEditing()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var system = em.System<GeneticsSystem>();
            var strands = new HashSet<string>();
            for (uint code = 0; code < 1024; code++)
            {
                var layout = system.CreatePlantProbe(code, 1, 1);
                var choices = Enumerable.Range(0, 3).Select(layout.Fragment).ToArray();
                var partner = new string(layout.Strand.Select(value => "TAGC"["ATCG".IndexOf(value)]).ToArray());
                Assert.That(choices.Distinct().Count(), Is.EqualTo(3));
                Assert.That(choices.Count(choice => choice == partner), Is.EqualTo(1));
                Assert.That(layout.FirstMismatch(Array.IndexOf(choices, partner)), Is.EqualTo(-1));
                strands.Add(layout.Strand);
            }
            Assert.That(strands.Count, Is.EqualTo(1024));

            var at = map.MapCoords;
            var lab = Machine(em, at, "GeneticsPlantStation");
            var chamber = lab;
            var user = em.Spawn("MobHuman", at);
            var hands = em.System<SharedHandsSystem>();
            var card = em.Spawn("ResearchIDCard", at);
            Assert.That(hands.TryPickup(user, card), Is.True);
            var denied = new Content.Shared.UserInterface.ActivatableUIOpenAttemptEvent(user, true);
            em.EventBus.RaiseLocalEvent(lab, denied);
            Assert.That(denied.Cancelled, Is.True);
            em.GetComponent<Content.Shared.Access.Components.IdCardComponent>(card).JobIcon = "JobIconGeneticist";
            var cosmetic = new ActivatableUIOpenAttemptEvent(user, true);
            em.EventBus.RaiseLocalEvent(lab, cosmetic);
            Assert.That(cosmetic.Cancelled, Is.True);
            em.GetComponent<Content.Shared.Access.Components.IdCardComponent>(card).JobIcon = "JobIconScientist";
            var access = em.System<Content.Shared.Access.Systems.SharedAccessSystem>();
            Assert.That(access.TrySetTags(card, ["Genetics"]), Is.True);
            var allowed = new Content.Shared.UserInterface.ActivatableUIOpenAttemptEvent(user, true);
            em.EventBus.RaiseLocalEvent(lab, allowed);
            Assert.That(allowed.Cancelled, Is.False);
            var ui = em.System<UserInterfaceSystem>();
            Assert.That(ui.TryOpenUi(lab, GeneticsUiKey.Laboratory, user), Is.True);
            var packet = em.Spawn("TomatoSeeds", at);
            void Insert()
            {
                Assert.That(hands.TryPickupAnyHand(user, packet), Is.True);
                var use = new InteractUsingEvent(user, packet, chamber, new EntityCoordinates(chamber, Vector2.Zero));
                em.EventBus.RaiseLocalEvent(chamber, use);
                Assert.That(use.Handled, Is.True);
            }

            GeneticsState State()
            {
                Assert.That(ui.TryGetUiState<GeneticsState>(lab, GeneticsUiKey.Laboratory, out var state), Is.True);
                return state!;
            }

            void Choose(int address, int index, int? revision = null)
            {
                em.EventBus.RaiseLocalEvent(lab, new GeneticsMessage(revision ?? State().Revision,
                    GeneticsAction.PairPlantFragment, segment: address, digit: index)
                {
                    Actor = user,
                    UiKey = GeneticsUiKey.Laboratory,
                });
            }

            Insert();
            var initial = State();
            var probe = initial.Plant!.Value.Probe!.Value;
            var expected = system.CreatePlantProbe(Convert.ToUInt32(initial.Segments[probe.Address], 16), probe.Address, 1);
            Assert.That(probe.Strand, Is.EqualTo(expected.Strand));
            var right = Enumerable.Range(0, 3).Single(i => probe.FirstMismatch(i) == -1);
            Choose(probe.Address, -1);
            Choose(probe.Address, 3);
            Choose(-1, right);
            Choose(probe.Address, right, State().Revision - 1);
            Assert.That(State().Plant!.Value.Probe, Is.EqualTo(probe));
            var wrong = (right + 1) % 3;
            Choose(probe.Address, wrong);
            var attempt = State().Plant!.Value.Probe!.Value;
            Assert.That(attempt.Rejected, Is.EqualTo(1 << wrong));
            Assert.That(attempt.Mismatch, Is.EqualTo(probe.FirstMismatch(wrong)));
            Assert.That(State().Plant!.Value.KnownLines, Is.All.Zero);
            em.EventBus.RaiseLocalEvent(lab, new GeneticsMessage(State().Revision, GeneticsAction.Eject)
            {
                Actor = user,
                UiKey = GeneticsUiKey.Laboratory,
            });
            Assert.That(State().Plant, Is.Null);
            Insert();
            Assert.That(State().Plant!.Value.Probe, Is.EqualTo(attempt));
            Choose(probe.Address, right);
            Assert.That(State().Plant!.Value.KnownLines[probe.Address], Is.EqualTo(5));
            for (var n = 2; n <= 3; n++)
            {
                var next = State().Plant!.Value.Probe!.Value;
                Assert.That(next.Number, Is.EqualTo(n));
                Assert.That(State().Plant!.Value.KnownLines[next.Address], Is.Zero);
                Assert.That(next.Rejected, Is.Zero);
                Choose(next.Address, Enumerable.Range(0, 3).Single(i => next.FirstMismatch(i) == -1));
            }
            var done = State().Plant!.Value;
            Assert.That(done.Probe, Is.Null);
            Assert.That(done.KnownLines.Count(x => x > 0), Is.EqualTo(3));
            Assert.That(done.KnownLines, Does.Contain(5));
            Assert.That(done.ActiveLine, Is.Zero);
            Assert.That(State().Segments, Is.EqualTo(initial.Segments));
            Assert.That(State().PulseHeat, Is.Zero);
            Choose(probe.Address, right);
            Assert.That(State().Plant!.Value.KnownLines, Is.EqualTo(done.KnownLines));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task FragmentPuzzleRefinesOnlySelectedSampleAndRefreshesTheLiveImage()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var system = em.System<GeneticsSystem>();
            var at = map.MapCoords;
            var console = Machine(em, at, "GeneticsConsole");
            var pad = Machine(em, at, "GeneticsReconstructor");
            em.System<DeviceLinkSystem>().LinkDefaults(null, console, pad);
            var projector = em.GetComponent<GeneticReconstructorComponent>(pad);
            var lab = em.GetComponent<GeneticsWorkbenchComponent>(console);
            var scientist = em.Spawn("MobHuman", at);
            Assert.That(em.System<SharedHandsSystem>().TryPickup(scientist, em.Spawn("ResearchIDCard", at)), Is.True);
            var ui = em.System<UserInterfaceSystem>();
            Assert.That(ui.TryOpenUi(console, GeneticsUiKey.Laboratory, scientist), Is.True);
            var raw = new GeneticBloodData
            {
                Specimen = new GeneticSpecimen("Human", Sex.Female, Color.Red, Color.Blue, 0, true, false,
                    35, Color.Black, new Vector2(0.94f, 1.07f)),
                Source = Guid.NewGuid(),
            };
            var plain = system.AnalyzeBlood(raw, new Solution("Blood", 5), false)!.Value;
            var diluted = system.AnalyzeBlood(raw, new Solution("Water", 5), true)!.Value;
            system.StoreEvidence((console, lab), plain);
            system.StoreEvidence((console, lab), diluted);
            var first = lab.FirstSample;
            var before = lab.SecondSample!.Value;
            Assert.That(before.Image.Quality, Is.EqualTo(45));
            Assert.That(before.Image.Eyes, Is.EqualTo(Color.Gray));

            void Send(GeneticsAction action, int slot, int row = -1, bool left = false)
            {
                em.EventBus.RaiseLocalEvent(console, new GeneticsMessage(lab.Revision, action,
                    dose: slot, segment: row, reverse: left) { Actor = scientist, UiKey = GeneticsUiKey.Laboratory });
            }
            void Align(FragmentAlignment alignment, int slot)
            {
                for (var row = 0; row < 2; row++)
                {
                    var offset = row == 0 ? alignment.Top : alignment.Bottom;
                    var count = Math.Min(offset, FragmentAlignment.Columns - offset);
                    Assert.That(count, Is.InRange(1, 3));
                    for (var click = 0; click < count; click++)
                        Send(GeneticsAction.AlignFragment, slot, row, offset == count);
                }
            }

            Send(GeneticsAction.ProjectSample, 2);
            var expires = projector.Expires;
            Send(GeneticsAction.AlignFragment, 3, 0);
            Send(GeneticsAction.AlignFragment, 2, 2);
            Assert.That(lab.SecondSample, Is.EqualTo(before));
            Align(before.Alignment!.Value, 2);
            Assert.That(lab.SecondSample!.Value.Image, Is.EqualTo(before.Image));
            Assert.That(projector.Image, Is.EqualTo(before.Image));
            Send(GeneticsAction.AlignFragment, 2, 0);
            Assert.That(lab.SecondSample.Value.Alignment!.Value.Top, Is.EqualTo(1));
            Send(GeneticsAction.AlignFragment, 2, 0, true);
            Send(GeneticsAction.CheckAlignment, 2);
            Assert.That(lab.FirstSample, Is.EqualTo(first));
            var refined = lab.SecondSample!.Value;
            Assert.That(refined.Image.Refined, Is.True);
            Assert.That(refined.Image.Quality, Is.EqualTo(70));
            Assert.That(refined.Image.Eyes, Is.EqualTo(Color.Blue));
            Assert.That(refined.Image.Hair, Is.Null);
            Assert.That(projector.Image, Is.EqualTo(refined.Image));
            Assert.That(projector.Expires, Is.EqualTo(expires));
            Send(GeneticsAction.AlignFragment, 2, 0);
            Assert.That(lab.SecondSample, Is.EqualTo(refined));
            Assert.That(first!.Value.Image.AgeBand, Is.EqualTo(30));
            Align(first.Value.Alignment!.Value, 1);
            Send(GeneticsAction.CheckAlignment, 1);
            Assert.That(lab.FirstSample!.Value.Image.AgeBand, Is.EqualTo(35));
            Assert.That(lab.FirstSample.Value.Image.Proportions.Y, Is.EqualTo(1.07f).Within(0.001f));
            Assert.That(projector.Image, Is.EqualTo(refined.Image));
            var heated = system.AnalyzeBlood(raw, new Solution("Blood", 3) { Temperature = 390 }, false)!.Value;
            system.StoreEvidence((console, lab), heated);
            Align(lab.SecondSample!.Value.Alignment!.Value, 2);
            Send(GeneticsAction.CheckAlignment, 2);
            Assert.That(lab.SecondSample!.Value.Image.Quality, Is.EqualTo(45));
            Assert.That(GeneticsSystem.CommonSource(lab.FirstSample, lab.SecondSample), Is.Null);

            system.StoreEvidence((console, lab), plain);
            Send(GeneticsAction.ProjectSample, 2);
            var anchor = lab.FirstSample;
            foreach (var quality in new[] { 70, 45, 20, 10 })
            {
                Send(GeneticsAction.CheckAlignment, 2);
                var degraded = lab.SecondSample!.Value;
                Assert.That(degraded.Image.Quality, Is.EqualTo(quality));
                Assert.That(degraded.Image.Refined, Is.False);
                Assert.That(degraded.Alignment!.Value.Failed, Is.True);
                Assert.That(projector.Image, Is.EqualTo(degraded.Image));
                Assert.That(lab.FirstSample, Is.EqualTo(anchor));
                Send(GeneticsAction.CheckAlignment, 2);
                Assert.That(lab.SecondSample, Is.EqualTo(degraded));
                Send(GeneticsAction.AlignFragment, 2, 0);
                Assert.That(lab.SecondSample.Value.Alignment!.Value.Failed, Is.EqualTo(quality == 10));
            }
            Assert.That(lab.SecondSample!.Value.Image.Skin, Is.EqualTo(Color.Gray));
            Assert.That(GeneticsSystem.CommonSource(lab.FirstSample, lab.SecondSample), Is.Null);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RepeatedTrialsCauseWithdrawalAndTreatmentRequiresTheSamePatient()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var system = em.System<GeneticsSystem>();
            var console = Machine(em, map.MapCoords, "GeneticsConsole");
            var chamber = Machine(em, map.MapCoords, "GeneticsWorkbench");
            em.System<DeviceLinkSystem>().LinkDefaults(null, console, chamber);
            var lab = em.GetComponent<GeneticsWorkbenchComponent>(console);
            var patient = em.Spawn("MobHuman", map.MapCoords);
            var containers = em.System<SharedContainerSystem>();
            Assert.That(containers.TryGetContainer(chamber, GeneticsChamberComponent.Slot, out var slot), Is.True);
            Assert.That(containers.Insert(patient, slot!), Is.True);
            var genome = em.GetComponent<GenomeComponent>(patient);
            genome.Sensitivity = GeneticLineage.None;
            var now = server.ResolveDependency<IGameTiming>().CurTime;
            const string id = "GeneticsFastTwitch";
            var gene = server.ResolveDependency<IPrototypeManager>().Index<GeneticTraitPrototype>(id);

            void Trial(int seconds)
            {
                Assert.That(system.Introduce(patient, [gene]), Is.True);
                Assert.That(GeneticsSystem.TrialDuration(genome, id, 5), Is.EqualTo(TimeSpan.FromSeconds(seconds)));
                Assert.That(em.GetComponent<GeneticPhenotypeComponent>(patient).Sprint, Is.GreaterThan(1f));
                Assert.That(system.StartCorrection((console, lab), patient, id), Is.EqualTo("genetics-dep-unavailable"));
                genome.Temporary[id] = now;
                system.TickTrials(patient, genome, now);
            }

            Trial(300);
            var phenotype = em.GetComponent<GeneticPhenotypeComponent>(patient);
            Assert.That(phenotype.Sprint, Is.EqualTo(1f));
            Trial(270);
            Assert.That(phenotype.Sprint, Is.EqualTo(1f));
            Trial(240);
            Assert.That(phenotype.Sprint, Is.LessThan(1f));
            var history = genome.Boosts[id];
            Assert.That(history.Stage, Is.EqualTo(2));
            system.EaseWithdrawal(patient, true);
            Assert.That(phenotype.Sprint, Is.LessThan(1f));
            system.EaseWithdrawal(patient, false);
            Assert.That(phenotype.Sprint, Is.EqualTo(1f));
            system.TickDependence(patient, genome, now + TimeSpan.FromSeconds(61));
            Assert.That(phenotype.Sprint, Is.LessThan(1f));
            Assert.That(history.Stage, Is.EqualTo(2));
            Assert.That(system.StartCorrection((console, lab), patient, id), Is.EqualTo("genetics-dep-start"));
            Assert.That(containers.RemoveEntity(chamber, patient), Is.True);
            Assert.That(containers.Insert(patient, slot!), Is.True);
            system.TickDependence(patient, genome, now + TimeSpan.FromSeconds(46));
            Assert.That(history.Stage, Is.EqualTo(2));
            Assert.That(system.StartCorrection((console, lab), patient, id), Is.EqualTo("genetics-dep-start"));
            system.TickDependence(patient, genome, history.CorrectionEnds);
            Assert.That(history.Stage, Is.EqualTo(1));
            Assert.That(phenotype.Sprint, Is.EqualTo(1f));
            system.TickDependence(patient, genome, history.CorrectionEnds);
            Assert.That(genome.Boosts, Is.Empty);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task VisionWithdrawalIsPersonalAndFadesWithoutAnotherDose()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var system = em.System<GeneticsSystem>();
            var patient = em.Spawn("MobHuman", map.MapCoords);
            var other = em.Spawn("MobHuman", map.MapCoords);
            var prototypes = server.ResolveDependency<IPrototypeManager>();
            var trait = prototypes.Index<GeneticTraitPrototype>(new ProtoId<GeneticTraitPrototype>("GeneticsDarksight"));
            var drawback = prototypes.Index<GeneticTraitPrototype>(new ProtoId<GeneticTraitPrototype>("GeneticsHunger"));
            var now = server.ResolveDependency<IGameTiming>().CurTime;
            Assert.That(system.Introduce(patient, [drawback]), Is.True);
            var genome = em.GetComponent<GenomeComponent>(patient);
            Assert.That(genome.Boosts, Is.Empty);

            for (var index = 0; index < 5; index++)
            {
                Assert.That(system.Introduce(patient, [trait]), Is.True);
                Assert.That(genome.WithdrawalBlur, Is.Zero);
                genome.Temporary[trait.ID] = now;
                system.TickTrials(patient, genome, now);
            }
            Assert.That(genome.WithdrawalBlur, Is.Positive);
            Assert.That(genome.Boosts[trait.ID].Stage, Is.EqualTo(4));
            Assert.That(system.Introduce(other, [trait]), Is.True);
            Assert.That(em.GetComponent<GenomeComponent>(other).Boosts[trait.ID].Stage, Is.Zero);
            for (var index = 1; index <= 4; index++)
                system.TickDependence(patient, genome, now + TimeSpan.FromMinutes(4 * index));
            Assert.That(genome.Boosts, Is.Empty);
            Assert.That(genome.WithdrawalBlur, Is.Zero);
            Assert.That(genome.Active.Contains(drawback.ID), Is.True);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase("Vulpkanin", "VulpEar-vulp", "VulpSnout-snout", "VulpTailVulp-vulp")]
    [TestCase("Felinid", "FelinidEarsBasic-basic_outer", "FelinidTailBasic-basic_tail_tip")]
    public async Task ReconstructionRestoresDonorLayersOnlyAtFullQuality(string species, params string[] layers)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var map = await pair.CreateTestMap();
        GeneticSpecimen fresh = default;
        GeneticSpecimen faded = default;
        await pair.Server.WaitAssertion(() =>
        {
            var em = pair.Server.EntMan;
            var system = em.System<GeneticsSystem>();
            var donor = em.Spawn("Mob" + species, map.MapCoords);
            var blood = new GeneticBloodData { Specimen = system.DescribeSpecimen(donor) };
            fresh = system.AnalyzeBlood(blood, new Solution("Blood", 5), false)!.Value.Image;
            faded = system.AnalyzeBlood(blood, new Solution("Blood", 1), false)!.Value.Image;
            Assert.That(fresh.Features, Is.Not.Null);
            Assert.That(faded.Features, Is.Null);
            Assert.That(faded.Quality, Is.EqualTo(70));
        });
        await pair.Client.WaitAssertion(() =>
        {
            var em = pair.Client.EntMan;
            var system = em.System<GeneticReconstructionSystem>();
            var sprites = em.System<Robust.Client.GameObjects.SpriteSystem>();
            var model = em.Spawn("Mob" + species + "Dummy", MapCoordinates.Nullspace);
            var sprite = em.GetComponent<SpriteComponent>(model);
            void Check(GeneticSpecimen specimen, bool projected, bool expected)
            {
                Assert.That(system.ApplySpecimen(model, specimen, projected), Is.True);
                Assert.That(em.GetComponent<HumanoidAppearanceComponent>(model).Species.Id, Is.EqualTo(species));
                foreach (var layer in layers)
                {
                    var present = sprites.LayerMapTryGet((model, sprite), layer, out var index, false);
                    Assert.That(present, Is.EqualTo(expected), layer);
                    if (expected)
                        Assert.That(sprite[index].Visible, Is.True, layer);
                }
            }

            foreach (var projected in new[] { false, true })
            {
                Check(fresh, projected, true);
                var opacity = sprite.Color.A;
                Check(faded, projected, false);
                Assert.That(sprite.Color.A, Is.LessThan(opacity));
                Check(fresh with { Refined = true }, projected, true);
                Assert.That(sprite.Color.A, Is.EqualTo(opacity));
            }
            em.DeleteEntity(model);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task HologramIsLocalToTheClientAndDisappearsWhenCleared()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true });
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        EntityUid pad = default;
        EntityUid console = default;
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            console = Machine(em, map.MapCoords, "GeneticsConsole");
            pad = Machine(em, map.MapCoords, "GeneticsReconstructor");
            var parts = em.GetComponent<TransformComponent>(pad).ChildCount;
            em.System<DeviceLinkSystem>().LinkDefaults(null, console, pad);
            var lab = em.GetComponent<GeneticsWorkbenchComponent>(console);
            var system = em.System<GeneticsSystem>();
            system.StoreEvidence((console, lab), new ForensicSample(Guid.NewGuid(),
                new GeneticSpecimen("Human", Sex.Female, Color.FromHex("#DCB886"), Color.Blue, 0, true, false)));
            Assert.That(system.ProcessEvidence((console, lab), new GeneticsMessage(0, GeneticsAction.ProjectSample,
                dose: 1)), Is.EqualTo("genetics-evidence-on"));
            Assert.That(em.GetComponent<TransformComponent>(pad).ChildCount, Is.EqualTo(parts));
            var humanoids = em.EntityQueryEnumerator<HumanoidAppearanceComponent, TransformComponent>();
            while (humanoids.MoveNext(out _, out _, out var transform))
                Assert.That(transform.ParentUid, Is.Not.EqualTo(pad));
        });
        await pair.RunTicksSync(10);
        var clientPad = pair.ToClientUid(pad);
        EntityUid doll = default;
        await pair.Client.WaitAssertion(() =>
        {
            var em = pair.Client.EntMan;
            Assert.That(em.GetComponent<GeneticReconstructorComponent>(clientPad).Image?.Eyes, Is.EqualTo(Color.Blue));
            var query = em.EntityQueryEnumerator<HumanoidAppearanceComponent, TransformComponent>();
            while (query.MoveNext(out var uid, out var appearance, out var xform))
            {
                if (xform.ParentUid != clientPad)
                    continue;
                doll = uid;
                Assert.That(appearance.EyeColor, Is.EqualTo(Color.Blue));
                Assert.That(appearance.Sex, Is.EqualTo(Sex.Female));
                Assert.That(em.GetComponent<SpriteComponent>(uid).Color.A, Is.InRange(0.1f, 0.9f));
            }
            Assert.That(doll, Is.Not.EqualTo(default(EntityUid)));
        });
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var lab = em.GetComponent<GeneticsWorkbenchComponent>(console);
            em.System<GeneticsSystem>().ProcessEvidence((console, lab), new GeneticsMessage(0, GeneticsAction.ClearSamples));
        });
        await pair.RunTicksSync(10);
        await pair.Client.WaitAssertion(() => Assert.That(pair.Client.EntMan.EntityExists(doll), Is.False));
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task AgeWaterHeatAndMixedBloodLimitReconstruction()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var system = em.System<GeneticsSystem>();
            var console = Machine(em, map.MapCoords, "GeneticsConsole");
            var lab = em.GetComponent<GeneticsWorkbenchComponent>(console);
            var scientist = em.Spawn("MobHuman", map.MapCoords);
            var syringe = em.Spawn("Syringe", map.MapCoords);
            Assert.That(em.System<SharedHandsSystem>().TryPickup(scientist, syringe), Is.True);
            var solutions = em.System<SharedSolutionContainerSystem>();
            Assert.That(solutions.TryGetSolution(syringe, "injector", out var injector, out var blood), Is.True);
            var sample = new GeneticBloodData
            {
                Specimen = new GeneticSpecimen("Human", Sex.Female, Color.Red, Color.Blue, 0, false, false,
                    40, Color.Black, Vector2.One),
                Collected = server.ResolveDependency<IGameTiming>().CurTime - TimeSpan.FromMinutes(11),
                Source = Guid.NewGuid(),
                Spill = true,
                ReagentPrototype = "Blood",
            };
            var other = (GeneticBloodData) sample.Clone();
            other.Source = Guid.NewGuid();
            Assert.That(solutions.TryAddReagent(injector!.Value,
                "Blood", 3, data: [sample]), Is.True);
            var old = system.AnalyzeBlood(sample, blood!, false)!.Value.Image;
            Assert.That(old.Quality, Is.EqualTo(70));
            Assert.That(old.Hair, Is.Null);
            Assert.That(solutions.TryAddReagent(injector.Value,
                "Blood", 3, data: [other]), Is.True);
            Assert.That(solutions.TryAddReagent(injector.Value, "Water", 1), Is.True);
            var mixture = system.AnalyzeBlood(sample, blood, true)!.Value.Image;
            Assert.That(mixture.Quality, Is.EqualTo(45));
            Assert.That(mixture.AgeBand, Is.Zero);
            Assert.That(mixture.Eyes, Is.EqualTo(Color.Gray));
            var hot = new Solution("Blood", 3) { Temperature = 390 };
            var damaged = system.AnalyzeBlood(sample, hot, false)!.Value;
            Assert.That(damaged.Image.Quality, Is.EqualTo(20));
            Assert.That(GeneticsSystem.CommonSource(damaged, damaged), Is.Null);
            Assert.That(system.ProcessEvidence((console, lab), new GeneticsMessage(0, GeneticsAction.SeparateSamples)
                { Actor = scientist }), Is.EqualTo("genetics-evidence-processed"));
            Assert.That(blood.Volume.Float(), Is.Zero);
            Assert.That(GeneticsSystem.CommonSource(lab.FirstSample, lab.SecondSample), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task BloodFromFloorRetainsOriginalAppearanceAndProjectorFollowsLink()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var em = server.EntMan;
            var at = map.MapCoords;
            var console = Machine(em, at, "GeneticsConsole");
            var pad = Machine(em, at, "GeneticsReconstructor");
            var links = em.System<DeviceLinkSystem>();
            links.LinkDefaults(null, console, pad);
            var projector = em.GetComponent<GeneticReconstructorComponent>(pad);
            var lab = em.GetComponent<GeneticsWorkbenchComponent>(console);
            Assert.That(lab.Reconstructor, Is.EqualTo(pad));
            var scientist = em.Spawn("MobHuman", at);
            Assert.That(em.System<SharedHandsSystem>().TryPickup(scientist, em.Spawn("ResearchIDCard", at)), Is.True);
            var patient = em.Spawn("MobHuman", at);
            var system = em.System<GeneticsSystem>();
            Assert.That(system.DescribeSpecimen(em.Spawn("MobIPC", at)), Is.Null);
            var original = system.DescribeSpecimen(patient)!.Value;
            Assert.That(em.System<BloodstreamSystem>().TryBleedOut(patient, 15), Is.True);
            var puddles = em.EntityQueryEnumerator<PuddleComponent>();
            Assert.That(puddles.MoveNext(out var puddle, out _), Is.True);
            var solutions = em.System<SharedSolutionContainerSystem>();
            Assert.That(solutions.TryGetSolution(puddle, "puddle", out _, out var blood), Is.True);
            var sample = blood!.Contents.SelectMany(item => item.Reagent.Data ?? []).OfType<GeneticBloodData>().First();
            Assert.That(sample.Spill, Is.True);
            Assert.That(sample.Specimen, Is.EqualTo(original));
            Assert.That(sample.ChangelingCarrier, Is.Null);
            var eyes = original.Eyes == Color.Blue ? Color.Red : Color.Blue;
            em.GetComponent<HumanoidAppearanceComponent>(patient).EyeColor = eyes;
            void Deposit(EntityUid source)
            {
                var syringe = em.Spawn("Syringe", at);
                var draw = new InjectorDoAfterEvent();
                var args = new DoAfterArgs(em, scientist, 0, draw, syringe, target: source, used: syringe);
                Assert.That(em.System<SharedDoAfterSystem>().TryStartDoAfter(args), Is.True);
                Assert.That(draw.Handled, Is.True);
                var deposit = new InteractUsingEvent(scientist, syringe, console, new EntityCoordinates(console, Vector2.Zero));
                em.EventBus.RaiseLocalEvent(console, deposit);
                Assert.That(deposit.Handled, Is.True);
            }

            Deposit(puddle);
            Assert.That(lab.FirstSample?.Image.Eyes, Is.EqualTo(original.Eyes));
            Deposit(patient);
            Assert.That(lab.SecondSample?.Image.Eyes, Is.EqualTo(eyes));
            Assert.That(GeneticsSystem.CommonSource(lab.FirstSample, lab.SecondSample), Is.True);
            string Request(GeneticsAction action, int index = 0) =>
                system.ProcessEvidence((console, lab), new GeneticsMessage(lab.Revision, action, dose: index) { Actor = scientist });
            Assert.That(Request(GeneticsAction.ProjectSample, 3), Is.EqualTo("genetics-evidence-no-image"));
            Assert.That(Request(GeneticsAction.ProjectSample, 1), Is.EqualTo("genetics-evidence-on"));
            Assert.That(projector.Image?.Eyes, Is.EqualTo(original.Eyes));
            Assert.That(Request(GeneticsAction.ProjectSample, 2), Is.EqualTo("genetics-evidence-on"));
            Assert.That(projector.Image?.Eyes, Is.EqualTo(eyes));
            Assert.That(Request(GeneticsAction.CompareSamples), Is.EqualTo("genetics-evidence-printed"));
            Assert.That(Request(GeneticsAction.CompareSamples), Is.EqualTo("genetics-evidence-cooling"));
            Assert.That(links.ToggleLink(null, console, pad, GeneticsSystem.ForensicsSender.Id,
                GeneticsSystem.ForensicsReceiver.Id), Is.True);
            Assert.That(projector.Image, Is.Null);
            Assert.That(lab.Reconstructor, Is.Null);
            Assert.That(Request(GeneticsAction.ClearSamples), Is.EqualTo("genetics-evidence-cleared"));
            Assert.That(lab.FirstSample, Is.Null);
            Assert.That(lab.SecondSample, Is.Null);
            Assert.That(lab.LastSpecimen, Is.Null);
        });
        await pair.CleanReturnAsync();
    }
}
