genetics-title = Morphogenetics laboratory
genetics-service = Service interface
genetics-library = Trait library
genetics-no-subject = No specimen · insert a living humanoid or an animal with a compatible form
genetics-subject = Specimen: { $name }
genetics-load-meter = Graft load { $load } / { $limit }
genetics-listed-known = { $name }
genetics-listed-unknown = ○ { $name }
genetics-listed-active = ● { $name }
genetics-trait-detail = { $detail } Graft load: { $load }.
genetics-express = Express
genetics-print = Print dose
genetics-eject = Eject
genetics-ready = Chamber ready.
genetics-unavailable = The chamber cannot perform that operation right now.
genetics-expressed = Composition administered.
genetics-print-cooling = Dose printer recharging.
genetics-dose-printed = Single-use dose printed. The printer is recharging.
genetics-dose-applied = The morphogenetic dose has been administered.
genetics-guide-sequence-applied = The reference DNA layout from the genetics guide has been applied.
genetics-dose-duplicate = This trait is already present in the recipient.
genetics-print-form-syringe = Form syringe
genetics-form-printed = Single-use syringe printed. The printer is recharging.
genetics-form-failed = The form gene could not be applied. The syringe is still full.
genetics-form-syringe-label = form syringe · { $donor }
genetics-labeled-dose = morphogenetics dose · loci { $codes }
genetics-appearance = Morphology and pigmentation
genetics-pigment = Apply color
genetics-shape = Remodel
genetics-pigment-invalid = Use a six-digit RGB color such as #A64F77 and choose a layer available on the subject.
genetics-no-hair = There is no hair on this specimen to recolor.
genetics-appearance-changed = Morphology or pigment updated.
genetics-shape-tall = Tall and slender
genetics-shape-broad = Short and broad
genetics-shape-compact = Compact
genetics-shape-heavy = Large build
genetics-layer-hair = Hair
genetics-layer-eyes = Eyes
genetics-layer-head = Head
genetics-layer-chest = Torso
genetics-layer-snout = Snout
genetics-layer-headtop = Ears / crest
genetics-layer-headside = Frills
genetics-layer-tail = Tail
genetics-layer-left-arm = Left arm
genetics-layer-right-arm = Right arm
genetics-layer-left-hand = Left hand
genetics-layer-right-hand = Right hand
genetics-layer-left-leg = Left leg
genetics-layer-right-leg = Right leg
genetics-layer-left-foot = Left foot
genetics-layer-right-foot = Right foot

job-title-scientist-geneticist = Geneticist

genetics-field-reference = [head=2]Morphogenetics field reference[/head]
    Place the patient in the chamber. In the DNA editor, select a segment, digit and step. A focused beam takes longer to aim. Clothing does not block the pulse.
    Inject a living monkey with a total of 100 units of unstable mutagen to transform it into a human. Watch for radiation damage between doses.
    { "[" }head=3]Tissues and compatibility[/head]
    Rerouting a gene from its native tissue costs 2 extra load. Each pair of active, customized genes with positive load in the same tissue adds 1 load. Default and insulated genes do not count toward pairs.
    Genes marked as requiring blood need a non-soft species that can bleed and has a bloodstream. No donor blood sample is needed.
    A red address beside the range points to the gene holding absorbed minds.
    { "[" }head=3]Activation[/head]
    Edit B and C on an enabled gene. The following hexadecimal examples use the native tissue route and neutral regulator.
    B selects the trigger. 00 is continuous, 01 injury, 02 hypoxia, 03 electric shock and 10 a manual action.
    Unlock other modes by hitting their source gene with a precise pulse. Use 11 for darkness (dark sight), 12 for vacuum (oxygen reserve), 13 for alcohol (living brewery), 20 for coffee (hunger), 21 for water (aquaphobia) and 22 for critical condition (pale repair).
    C sets event duration. Use 00 for 8 seconds, 04 for 20 or 08 for 45. Add 10 to conceal the gene until it triggers. B 01 and C 14 conceal a gene that activates for 20 seconds after injury. Scan for concealed genes in Patient status.
    { "[" }head=3]Transfers and treatment[/head]
    Save the genome to a slot. Changing species adds 8 temporary strain. Appearance costs 12 biomass and requires humanoids of the same species. A full transfer also costs biomass. Use a blank disk from the lab kit to store a slot. Apply it to the console to read it.
    A repeat dose within 20 minutes or a course of at least 20 minutes can become permanent. Mixing genes increases the risk of a harmful mutation.
    The morphogenic scaffold enables patient-specific limbs. Grow arms and legs for 10 biomass each, hands and feet separately for 7. Standard printing works without the scaffold.
    Apply fresh donor tissue to the console with the recipient in the chamber. Adaptation costs 2 biomass and prevents rejection for this recipient, including compatible cross-species grafts. Normal tissue restrictions apply.
    Fill the chamber with medicine. Enter 1 to 100 units in Patient status and press Inject.
    { "[" }head=3]Changelings[/head]
    When captive minds are present, pulse the red segment. Load infector extract from infected necromorph meat and select a mind. Extraction also works on dead changelings. Transferring a special gene carries a 25 to 50% chance of necromorph conversion.

genetics-manifest-regrowth = The edges of your wounds tighten under your skin.
genetics-manifest-letter = Your legs tense and your stride shortens without warning.
genetics-manifest-suture = A sharp pain spreads well beyond the edges of the wound.
genetics-manifest-false = Old injuries tighten and close. A deeper pain blooms underneath.

genetics-contour = Reshape region
genetics-projected-load = After expression: { $load } / { $limit }

genetics-lineage-none = none
genetics-lineage-motor = motor
genetics-lineage-dermal = dermal
genetics-lineage-visceral = visceral
genetics-lineage-fauna = faunal
genetics-lineage-necrotic = necrotic
genetics-archive-profile = Archive: { $donors } donors · Signatures: { $samples }
genetics-patient-profile = Compatible: { $affinity } · Sensitive: { $sensitivity } · Temporary strain: { $strain }
    Archive: { $donors } donors · Signatures: { $samples }
genetics-research-requirements = Required archive material: { $count } donors overall. Signatures: { $samples }.
genetics-need-samples = The station archive needs more samples to save this formula.
genetics-blood-missing = The console needs a donor blood sample.
genetics-blood-mixed = The sample contains blood from different donors or with conflicting genetic data.
genetics-blood-contaminated = The sample is contaminated. The console needs a pure sample from one donor.
genetics-duplicate-donor = This donor is already in the archive.
genetics-filed = The console has filed the sample in the station archive.
genetics-add-to-batch = Add to design
genetics-remove-from-batch = Remove from design
genetics-clear-batch = Clear
genetics-express-batch = Apply design
genetics-print-batch = Print design
genetics-batch-summary = Compound formulation: { $traits }
genetics-invalid-design = Choose two to six different unlocked traits from the library. A dose cannot duplicate a trait the subject already carries.
genetics-grow = Grow in incubator · 7 / 10 biomass
genetics-culture-invalid = Choose an arm, hand, leg or foot on an organic humanoid with a compatible body plan.
genetics-culture-ready = Order accepted by the nearby incubator. Allow up to 60 seconds.
genetics-signal-missing = The activator has no linked recipient.
genetics-signal-failed = The graft has been removed, is still arming or is beyond signal range.
genetics-signal-sent = Signal acknowledged.
genetics-manifest-pressure = After a breathless moment, a cold tremor spreads through your limbs.
genetics-manifest-echo = The shock passed, but the heat under your skin is still rising.
genetics-manifest-seal = Your limbs tighten all at once, as if pulled inward.


genetics-profile-height = Height
genetics-profile-build = Build
genetics-tab-sequence = Sequencing
genetics-tab-design = Assembly
genetics-tab-transfer = Transfer
genetics-console-design = Expression circuits
genetics-console-transfer = Genomic transfer
genetics-transfer-use = Genome application
genetics-field-driver = Expression switch
genetics-field-route = Receiving tissue
genetics-field-regulator = Regulator
genetics-field-dose = Copy level
genetics-field-decay = Expression duration
genetics-driver-continuous = Continuous
genetics-driver-trauma = Physical trauma
genetics-driver-hypoxia = Oxygen deprivation
genetics-driver-electrical = Electrical injury
genetics-native-tissue = Native tissue
genetics-regulator-neutral = Direct
genetics-regulator-buffer = Buffer
genetics-regulator-amplifier = Amplifier
genetics-regulator-insulator = Insulator
genetics-dose-level = Level { $dose }
genetics-decay-1 = Short
genetics-decay-2 = Medium
genetics-decay-3 = Long
genetics-place-circuit = Add or replace in design
genetics-draft-title = Assembled circuits
genetics-edit-circuit = Edit
genetics-drop-circuit = Remove
genetics-circuit-row = { $name } · Copies { $dose }
genetics-design-hint = Circuits { $count } / { $max }
genetics-unidentified = Locus { $index }
genetics-sample-barcode = Signature { $code }
genetics-scan-genome = Capture specimen
genetics-export-genome = Write to disk
genetics-clear-genome = Clear slot
genetics-rewrite-genome = Rewrite specimen
genetics-transfer-appearance = Appearance
genetics-transfer-identity = Identity
genetics-transfer-structural = Structural loci
genetics-transfer-full = Whole genome
genetics-record-detail = Donor: { $name } · Species: { $species }
    Structural loci: { $traits }
genetics-buffer-label = Slot { $index } · { $label }
genetics-buffer-empty = empty
genetics-buffer-filled = recorded
genetics-transfer-import-help = Each floppy stores a complete slot. The laboratory crate includes blank floppies. Research disks also work.
genetics-lineage-present = Acquired hereditary signature present. Full transfer in the service interface can express it.
genetics-record-unavailable = Genome transfer is unavailable for this specimen.
genetics-record-species = Change the recipient’s species first. Appearance can only be transferred between humanoids of the same species.
genetics-record-empty = No genome in the selected slot.
genetics-record-full = All genome slots are occupied.
genetics-record-captured = Donor genome captured.
genetics-record-cleared = Genome slot cleared.
genetics-record-exported = Genome cassette printed.
genetics-record-imported = Genome copied from cassette.
genetics-record-rewritten = Genome transferred to the specimen.
genetics-cassette-label = genome cassette ({ $donor })
genetics-dna = DNA
genetics-visual-locus = Scan · locus { $index }
genetics-visual-sample = Patient DNA
genetics-visual-idle = Awaiting specimen
genetics-visual-record = DNA record · { $name }
genetics-visual-draft = RNA draft · circuits { $count }
genetics-visual-copy = Transfer cassette
genetics-visual-expression = Expression recorded
genetics-visual-standby = Awaiting signal
genetics-visual-signal = { $measured } / { $target } units

genetics-tab-formulas = Formulas
genetics-formulas-title = Station library
genetics-library-help = Saved formulas { $count }. In the DNA editor, activate a gene with a pulse or hit an active segment while keeping the gene enabled.
genetics-library-service = Private formulas on this console { $count }. In the DNA editor, pulse the first digit of the desired segment with step 8. A covert gene is only applied by injection.
genetics-known-locus = Locus { $index }
genetics-formula-saved = { $locus } · formula saved
genetics-formula-known = This formula is already in the library.
genetics-print-graft = Fill syringe
genetics-disk-count = Disks { $count }
genetics-syringe-count = Syringes { $count }
genetics-slots = Memory slots
genetics-storage-empty = Choose a slot and save the patient’s genome.
genetics-apply-layer = Transfer to patient · { $layer }
genetics-syringe-contents = Syringe contents · { $layer }
    Insert an empty syringe to restock.
genetics-restocked = Syringes { $syringes }     Disks { $disks }
genetics-no-syringe = Insert an empty syringe into the console.
genetics-no-disk = Insert a blank genome floppy or research disk.
genetics-trait-found = Trait found · { $trait }
genetics-isolated = Gene found · { $trait }. You can save it separately.
genetics-save-isolated = Save gene only · { $trait }
genetics-blood-chemicals = Drugs in bloodstream
genetics-blood-empty = No drugs detected
genetics-reservoir = Chamber mixture · { $amount } of 100 oz
genetics-reservoir-empty = Pour or inject medicine into the chamber.
genetics-reagent-amount = { $name } - { $amount } oz
genetics-injection-dose = Dose, oz
genetics-inject = Inject
genetics-inject-failed = Injection failed. Check the patient and available volume.
genetics-injected = Dose injected.
genetics-incubator-print-button = Grow
genetics-incubator-printed = Transplant ready - {$name}.
genetics-incubator-started = Growth started.
genetics-transfer-species = Species
genetics-mode-species = Changes species without copying the donor’s appearance. Adds 8 temporary strain on a species change.
genetics-mode-appearance = Copies appearance within the same species. Costs 12 biomass in a linked incubator.
genetics-mode-structural = Transfers genes and anatomy. Extra organs cost biomass.
genetics-mode-full = Transfers species, appearance and genome. Appearance and extra anatomy costs add up.
genetics-lock = Lock
genetics-unlock = Unlock
genetics-locked = Chamber locked. Power loss releases the lock.
genetics-unlocked = Chamber unlocked.
ent-BoxGeneticsDisks = box of blank genome floppies
    .desc = Six blank floppies for the morphogenetics console.
