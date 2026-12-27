# Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

ent-NeuroElectrode = cortical electrode
    .desc = Place on an exposed region. Remove with microforceps before closing.
ent-NeuroForceps = microforceps
    .desc = Remove a single cortical electrode at the tip.
ent-NeuroProbe = neural probe
    .desc = Touch exposed tissue to stimulate the selected region for two seconds. Ask the patient what they felt.
ent-NeuroPulse = focal pulse corrector
    .desc = Treats one focus. A miss can injure healthy tissue.
ent-NeuroSeal = microcoagulator
    .desc = Seals a leaking vessel at the tip.
ent-NeuroDrain = neural aspirator
    .desc = Relieves local compression. Active bleeding can refill the cavity.
ent-NeuroRepair = neural gel
    .desc = A tube holds 10 doses. Each successful application repairs one grade of tissue damage.

neuro-raise = Raise backrest
neuro-recline = Lower backrest
neuro-left = on the left
neuro-right = on the right
neuro-cpu = IPC oscilloscope
ent-HandheldOscilloscope = handheld oscilloscope
    .desc = Reads signals through the IPC service port. Attach test clips to the module when the chassis is open.
neuro-signal-send = Send signal
neuro-signal-help = Compare all six cells from left to right. One peak is short or long, two or three are double or triple. A flat line is a gap. Note mismatches and responses in optics, memory and protection.
neuro-signal-in = IPC service port · Incoming signal
neuro-signal-report = Describe the pulses to the examiner from left to right.
neuro-port = Service port
neuro-no-port = No IPC service port detected.
neuro-no-signal = No brain signal detected.
neuro-needs-scope = Connect an oscilloscope to the IPC service port.
neuro-needs-electrode = The brain is exposed. Place a cortical electrode on the region to monitor.
neuro-needs-clip = The chassis is open. Attach a test clip to the module.
neuro-sweep = 2 s/div
neuro-traces = Signals
neuro-circuit = Module
neuro-heat-clips = Probe heat
neuro-connection = Connection
neuro-mode-mesh = Neuro-mesh
neuro-leads = Electrodes × { $count }
neuro-coverage = Regions in contact
neuro-pressure-short = ICP
neuro-pressure = Intracranial pressure
neuro-recording = RECORDING
neuro-channels = Channels
neuro-level = Peak
neuro-map = Activity map
neuro-operator = Examiner speech
neuro-patient = Patient speech
neuro-now = Now
neuro-ago = −{ $time } s
neuro-digital = Circuit heat

ent-PaperPsychiatryIntake = psychiatric assessment form
    .desc = Record symptoms, test results and a treatment plan.
neuro-intake-text = [head=2]Psychiatry  /  Intake[/head]
    Patient ____________________   Time ______
    What changed and when? Any impact, fall or gas exposure? What did others notice?
    _______________________________________

    1. [bold]Resting baseline[/bold]
    Connect the oscilloscope to the service port for IPCs. For other patients use the neuro-mesh and the encephalograph. Record at least 16 seconds in a quiet room. Ask the patient to report anything they hear or see.
    _______________________________________

    2. [bold]Speech test[/bold]
    Name three objects. Ask for them in reverse order. Compare peaks with speech markers and movement. Repeat after a pause. Note the side and shape of any region that fires on its own.
    _______________________________________

    3. [bold]Memory[/bold]
    Pick any cards from the folder. Specify a return order. Record the cards given and returned. Which card and side produced a repeated peak?
    _______________________________________

    4. [bold]Plan and follow-up[/bold]
    Repeat the recording after treatment. Relief at stage III can be temporary. If pressure rises, refer urgently to surgery and send your notes.
    _______________________________________
    Examiner _________________   Time ______
neuro-remove-first = Remove the electrodes with microforceps before closing.
neuro-crowded = Not enough room for a contact.
neuro-attached = Contact attached.
neuro-removed = Contact removed.
neuro-missed = The tip missed.
neuro-treated = Site treated.
neuro-probe = Test pulse delivered.
neuro-pulse = Pulse delivered. Check the response.
neuro-stimulus-hearing = A brief ring { $side }.
neuro-stimulus-vision = Your vision darkens { $side }.
neuro-stimulus-voice = Your tongue feels heavy.
neuro-stimulus-movement = A limb { $side } feels numb.
neuro-stimulus-fear = A wave of dread passes through you.
neuro-stimulus-memory = For a moment you forget where you are.
neuro-stimulus-arousal = You suddenly feel weak.
neuro-unknown = stranger
neuro-routine-1 = Can you hear me now?
neuro-routine-2 = Has anyone seen an empty crate?
neuro-routine-3 = Yes, already here.
neuro-routine-4 = On my way, give me a minute.
neuro-routine-5 = Leave it at the counter for me.
neuro-routine-6 = Who has the key?
neuro-routine-7 = Can you repeat that last bit?
neuro-routine-8 = All sorted, thanks.
neuro-routine-9 = I think the hallway light is flickering again.
neuro-routine-10 = Anyone got a spare battery?
neuro-routine-11 = Okay, I will pass it on.
neuro-routine-12 = Is the door working yet?
neuro-routine-13 = Any paper left in the printer?
neuro-routine-14 = Anyone there?
neuro-routine-15 = Check again, please.
neuro-routine-16 = Where does the box go?
neuro-routine-17 = Where is the vendor now?
neuro-routine-18 = No, the second one was empty.
neuro-routine-19 = You are breaking up.
neuro-routine-20 = Who left gloves on the table?

neuro-cpu-hearing = Audio input
neuro-cpu-voice = Synthesizer
neuro-cpu-vision = Optics
neuro-cpu-arousal = Load
neuro-cpu-fear = Protection
neuro-cpu-movement = Motors
neuro-cpu-memory = Memory bank
neuro-field = Brain
neuro-field-cpu = Positronic module
neuro-field-tool = Pick up an instrument

ent-NeuroClip = positronic test clip
    .desc = Reads one contact on a positronic module. Disconnect with wire cutters.
ent-NeuroDebugger = positronic diagnostic probe
    .desc = Corrects one faulty signal path. Check the recording before use. A miss may short the circuit.
neuro-incompatible = This tool is incompatible with the module.
neuro-clips = Clips × { $count }
neuro-unclip-first = Disconnect the test clips with wire cutters first.
neuro-clip-crowded = The contacts are too close together.
neuro-clip-attached = Test clip connected.
neuro-clip-removed = Test clip disconnected.
neuro-live = Live circuit. Isolate it with a multitool.
neuro-isolated = Circuit isolated. Let the component cool before soldering.
neuro-hot = Component overheated. Wait for the orange corners to fade.
neuro-need-chip = Fit a microcontroller in the empty socket.
neuro-chip-installed = Microcontroller installed. Solder the pins.
neuro-unsoldered = Burnt component removed. Fit a new microcontroller.
neuro-soldered = Joint soldered.
neuro-need-solder = Hold a spool of solder in your other hand.
neuro-tested = Test signal sent.
neuro-silent = No response.
neuro-repair-first = Repair the circuit first.
neuro-debugged = Probe cycle complete. Compare the response to the recording.
neuro-test-hearing = The audio channel on the { $side } clicks.
neuro-test-voice = Your voice synthesizer skips a beat.
neuro-test-vision = A scatter of dead pixels crosses your display.
neuro-test-movement = An actuator on the { $side } stalls briefly.
neuro-test-fear = Your protection circuit sounds a brief alarm.
neuro-test-memory = Memory bank access briefly fails.
neuro-test-arousal = Your processor load spikes.
neuro-solder-start = Hold LMB, press RMB in the green zone, then release LMB in the next green zone.
neuro-solder-bad = Failed joint. Check the trace for damage.

ent-BaseMemoryCard = memory card
    .desc = Inspect the picture. Hand the card back in the order specified by the examiner.
ent-MemoryCardSet = memory card folder
    .desc = Sixteen cards with pictures of objects. Select any cards and ask the patient to return them in the specified order.

ent-NeurosurgeryKit = neurosurgery kit
    .desc = A case for cortical electrodes, an encephalograph and instruments for brain surgery.
ent-NeurosurgeryKitFilled = { ent-NeurosurgeryKit }
    .desc = { ent-NeurosurgeryKit.desc }
    .suffix = Filled

neuro-print = Print
neuro-print-help = Print readings and peaks for the last 16 seconds.
neuro-print-busy = The printer is still busy.
neuro-print-eeg = Electroencephalogram
neuro-print-scope = Positronic module oscillogram
neuro-print-subject = Patient — { $name }
neuro-print-unit = IPC — { $name }
neuro-print-window = Recording over { $seconds } s. Peaks in 2 s intervals, oldest first.
neuro-print-level = { $channel } — current { $now }%, peak { $peak }%
neuro-print-off = { $channel } — no contact
neuro-print-note = Match peaks to the timing of the tests. Record observations below.
neuro-cautery = Cautery
neuro-trace = Hold LMB and trace the marks
neuro-hold = Release LMB in the green zone
neuro-release = Release LMB
neuro-gel-retry = No gel applied. Try again.
neuro-gel-empty = The neural gel tube is empty.
neuro-tissue-slip = The instrument slipped and damaged the tissue.
neuro-circuit-slip = Damaged trace. Check the contact with a multitool.
