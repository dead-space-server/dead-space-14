genetics-synthesize-current = Current genome
genetics-synthesize-genome = Synthesize into buffer
genetics-print-genome-graft = Print graft for selected transfer
genetics-genome-synthesized = Synthesized genome saved to the buffer.
genetics-genome-graft-ready = Genome graft ready.
genetics-genome-graft-name = genome graft · { $donor }
genetics-morphogenic-label = Locus { $index } · { $name }
genetics-morphogenic-warning = Transfer carries a 25-50% risk of necromorph conversion. Only one such gene can be present at a time.
genetics-morphogenic-dose-risk = 25-50% risk of necromorph conversion
genetics-morphogenic-blade = Arm blade
genetics-morphogenic-blade-desc = Turn a free hand into an organic blade. Use again to retract it.
genetics-morphogenic-carapace = Carbon plate
genetics-morphogenic-carapace-desc = Grow a frontal carapace for 12 seconds at the cost of movement speed.
ent-ActionGeneticsCarapace = { genetics-morphogenic-carapace }
    .desc = { genetics-morphogenic-carapace-desc }
genetics-morphogenic-thread = Tendon thread
genetics-morphogenic-thread-desc = Entangle a target in a strand of sinew to slow them for four seconds.
genetics-morphogenic-stomp = Stomp
genetics-morphogenic-stomp-desc = Slow creatures within 4 tiles by 52% for 3 seconds. Those within 2 tiles are also stunned for 1.2 seconds. Walls block the shock.
genetics-morphogenic-screech = Piercing screech
genetics-morphogenic-screech-desc = Emit a piercing screech to stun nearby creatures.
genetics-living-brewery = Living brewery
genetics-living-brewery-desc = You are always drunk. Hold a lit item in either hand to breathe fire.
genetics-plant-communion = Plant communion
genetics-plant-communion-desc = Examine a hydroponics tray to sense what the plant needs.
genetics-ash-pheromones = Fauna pheromones
genetics-ash-pheromones-desc = Ordinary Lavaland fauna no longer sees the carrier as prey. Bosses remain hostile.
genetics-spirit-sense = Spirit sense
genetics-spirit-sense-desc = Feel nearby ghosts. Revenants and heralds leave a stronger impression.
genetics-sharp-eye = Sharp eye
genetics-sharp-eye-desc = With a firearm or laser in your active hand, hold secondary use in combat mode to see farther toward your cursor.
ent-StatusEffectGeneticBrewery = { ent-StatusEffectDrunk }
genetics-fire-source-needed = Hold a lit item first.
genetics-plant-quiet = The plant is silent.
genetics-plant-sense = You sense what { $plant } needs.
    { $water ->
        [1] It needs water.
       *[0] It has enough water.
    } { $nutrient ->
        [1] It needs nutrients.
       *[0] It has enough nutrients.
    } { $pest ->
        [1] Pests or weeds are disturbing it.
       *[0] Its neighbours do not bother it.
    } { $toxin ->
        [1] The soil is poisoning it.
       *[0] The soil is not harming it.
    }
genetics-spirit-near = A fleeting chill suggests that a spirit is nearby.
genetics-spirit-strong = You feel a heavy presence moving through the astral plane.
