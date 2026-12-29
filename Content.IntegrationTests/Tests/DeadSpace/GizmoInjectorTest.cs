// Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

using System.Linq;
using Content.Server.DeadSpace.Gizmo;
using Content.Shared.Buckle;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.DeadSpace.Chemistry.Components;
using Content.Shared.DeadSpace.Gizmo;
using Content.Shared.DeadSpace.Gizmo.Components;
using Content.Shared.DeadSpace.Gizmo.Script;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Verbs;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests.DeadSpace;

public sealed partial class GizmoAssemblyTest
{
    [Test]
    public void InjectorPanelExampleParses()
    {
        const string program = """
            on tick
              stock = read(injector1,"volume")
            end

            on press button1
              write injector1 "target" "seat"
              out injector1 5
              reply = read(injector1,"status")
            end
            """;
        const string markup = """
            <screen theme="medical" gap="8">
              <heading>Автоинъектор</heading>
              <readout value="{stock}" unit="ед."/>
              <progress value="{stock}" max="30" color="gold"/>
              <when value="{reply}" equals="no_target">
                <text>Нет пассажира</text>
              </when>
              <when value="{reply}" equals="empty">
                <text>Не хватает смеси</text>
              </when>
              <text value="{reply}"/>
            </screen>
            """;
        var parts = new System.Collections.Generic.Dictionary<string, GizmoPartRole>
        {
            ["button1"] = GizmoPartRole.Button,
            ["injector1"] = GizmoPartRole.Injector,
        };
        GizmoParser.Parse(program, parts, parts.ToDictionary(p => p.Key, _ => false), out var issues);
        Assert.That(issues, Is.Empty);
        Assert.That(GizmoLayout.TryParse(markup, out _, out var line), Is.True, $"Line {line}");
    }

    [TestCase("locked", "denied")]
    [TestCase("beaker", "ok")]
    [TestCase("full", "blocked")]
    [TestCase("animal", "ok")]
    [TestCase("seat", "ok")]
    [TestCase("empty-seat", "no_target")]
    [TestCase("protected", "blocked")]
    [TestCase("restricted", "denied")]
    [TestCase("distant", "range")]
    [TestCase("holder", "ok")]
    public async Task GizmoInjectorUsesRealMixture(string scenario, string expected)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = false, Dirty = true });
        var server = pair.Server;
        var entities = server.EntMan;
        var map = await pair.CreateTestMap();
        await server.WaitAssertion(() =>
        {
            var at = new EntityCoordinates(map.Grid.Owner, 0.5f, 0.5f);
            var user = entities.SpawnAtPosition("MobHuman", at);
            var container = scenario is "beaker" or "full";
            var patient = scenario switch
            {
                "holder" => user,
                "animal" => entities.SpawnAtPosition("MobMouse", at),
                "beaker" or "full" => entities.SpawnAtPosition("Beaker", at),
                _ => entities.SpawnAtPosition("MobHuman", at),
            };
            var shell = entities.SpawnAtPosition(scenario == "holder" ? "GizmoCaseHandheld" : "GizmoRobotMedic", at);
            var board = Board(entities, at, """
                on click "seat"
                  write injector1 "target" "seat"
                end
                on click "holder"
                  target holder
                end
                on click "bad"
                  out injector1 16
                  invalid = read(injector1,"status")
                  out injector1 15
                  shortage = read(injector1,"status")
                end
                on click "dose"
                  amount = 2.5
                  out injector1 amount
                  state = read(injector1,"status")
                  left = read(injector1,"volume")
                  spent = read(injector1,"last")
                  success = read(injector1,"result")
                  mixture = read(injector1,"reagents")
                end
                """, ("Injector", "injector1"));
            var chip = entities.GetComponent<GizmoBoardComponent>(board);
            chip.Harmful = scenario != "locked";
            Assert.That(server.System<ItemSlotsSystem>().TryInsert(shell, "gizmo_board", board, user), Is.True);
            var runtime = entities.GetComponent<GizmoRuntimeComponent>(shell);
            Assert.That(runtime.Net.Protos[runtime.Parts["injector1"]].Harmful, Is.True);
            if (scenario == "locked")
            {
                Assert.That(runtime.Unlocked, Is.False);
                Assert.That(runtime.Vm, Is.Null);
                return;
            }
            var vm = runtime.Vm;
            Assert.That(vm, Is.Not.Null, runtime.LastError);
            void Click(string id) => Assert.That(vm.Fire(GizmoEventKind.Click, id), Is.Null);

            var chemistry = server.System<SharedSolutionContainerSystem>();
            var hands = server.System<SharedHandsSystem>();
            var beaker = entities.SpawnAtPosition("Beaker", at);
            Assert.That(hands.TryPickupAnyHand(user, beaker), Is.True);
            Assert.That(chemistry.TryGetDrainableSolution(beaker, out var source, out var liquid), Is.True);
            Assert.That(chemistry.TryAddReagent(source.Value, "Water", 40), Is.True);
            var measure = entities.GetComponent<SolutionTransferComponent>(beaker);
            measure.TransferAmount = 10;
            void Fill() => entities.EventBus.RaiseLocalEvent(shell, new InteractUsingEvent(user, beaker, shell, at));
            var body = entities.GetComponent<GizmoCaseComponent>(shell);
            body.Locked = true;
            Fill();
            Assert.That(liquid.Volume, Is.EqualTo(FixedPoint2.New(40)));
            body.Locked = false;
            Fill();
            Assert.That(liquid.Volume, Is.EqualTo(FixedPoint2.New(30)));
            Click("bad");
            Assert.That(vm.Variables["invalid"].Text, Is.EqualTo("dose"));
            Assert.That(vm.Variables["shortage"].Text, Is.EqualTo("empty"));
            for (var i = 0; i < 3; i++)
                Fill();
            Assert.That(liquid.Volume, Is.EqualTo(FixedPoint2.New(10)));
            var verbs = new GetVerbsEvent<AlternativeVerb>(user, shell, null, null, true, true, true, new());
            entities.EventBus.RaiseLocalEvent(shell, verbs);
            verbs.Verbs.Single(v => v.Text == Loc.GetString("gizmo-injector-drain")).Act();
            Assert.That(liquid.Volume, Is.EqualTo(FixedPoint2.New(20)));

            runtime.Target = patient;
            switch (scenario)
            {
                case "holder":
                    Assert.That(hands.TryPickupAnyHand(user, shell), Is.True);
                    runtime.Target = null;
                    Click("holder");
                    break;
                case "seat":
                    Assert.That(server.System<SharedBuckleSystem>().TryBuckle(patient, user, shell, popup: false), Is.True);
                    runtime.Target = user;
                    Click("seat");
                    break;
                case "empty-seat":
                    Click("seat");
                    break;
                case "protected":
                    entities.EnsureComponent<InjectionBlockerComponent>(patient);
                    break;
                case "beaker":
                case "full":
                case "restricted":
                    entities.GetComponent<GizmoCaseComponent>(shell).Denied.Add("people");
                    break;
                case "distant":
                    server.System<SharedTransformSystem>().SetCoordinates(patient, new EntityCoordinates(map.Grid.Owner, 6, 6));
                    break;
            }

            var found = chemistry.TryGetInjectableSolution(patient, out var target, out var blood);
            if (container && !found)
                found = chemistry.TryGetRefillableSolution(patient, out target, out blood);
            Assert.That(found, Is.True);
            if (scenario == "full")
                Assert.That(chemistry.TryAddReagent(target.Value, "Water", blood.AvailableVolume - 1), Is.True);
            var before = blood.Volume;
            Click("dose");
            var given = expected == "ok" ? 2.5 : 0;
            Assert.That(vm.Variables["state"].Text, Is.EqualTo(expected));
            Assert.That(vm.Variables["success"].Truthy, Is.EqualTo(given > 0));
            Assert.That(vm.Variables["left"].AsNumber(), Is.EqualTo(20 - given));
            Assert.That(vm.Variables["spent"].AsNumber(), Is.EqualTo(given));
            Assert.That(vm.Variables["mixture"].Text, Does.Contain("Water"));
            Assert.That(blood.Volume - before, Is.EqualTo(FixedPoint2.New(given)));
            if (given == 0)
                return;
            Click("dose");
            Assert.That(vm.Variables["state"].Text, Is.EqualTo("cooldown"));
            Assert.That(blood.Volume - before, Is.EqualTo(FixedPoint2.New(given)));
            if (scenario != "holder")
                return;

            var slots = server.System<ItemSlotsSystem>();
            var card = entities.SpawnAtPosition("ResearchIDCard", at);
            entities.EventBus.RaiseLocalEvent(shell, new InteractUsingEvent(user, card, shell, at));
            Assert.That(slots.TryEject(shell, "gizmo_board", user, out _), Is.True);
            var other = entities.SpawnAtPosition("GizmoCaseHandheld", at);
            Assert.That(slots.TryInsert(other, "gizmo_board", board, user), Is.True);
            vm = entities.GetComponent<GizmoRuntimeComponent>(other).Vm;
            Click("dose");
            Assert.That(vm.Variables["left"].AsNumber(), Is.EqualTo(17.5));
            Assert.That(vm.Variables["state"].Text, Is.EqualTo("cooldown"));
        });
        await pair.CleanReturnAsync();
    }
}
