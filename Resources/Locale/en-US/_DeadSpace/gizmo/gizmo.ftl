job-name-tech-engineer = Tech Engineer
job-description-tech-engineer = Build gizmos: print boards, route traces, etch, solder and program them. Fix broken machines and clean them of viruses.
JobTechEngineer = Tech Engineer

stack-gizmo-solder = solder

gizmo-slot-board = Board
gizmo-slot-iron = Soldering iron
gizmo-slot-disk = Disk
gizmo-slot-game = Game cartridge

gizmo-part-battery = Battery
gizmo-part-processor = Microcontroller
gizmo-part-button = Button
gizmo-part-sensor = Motion sensor
gizmo-part-microphone = Microphone
gizmo-part-light = LED
gizmo-part-speaker = Speaker
gizmo-part-display = Display
gizmo-part-motor = Servo
gizmo-part-shocker = Shocker
gizmo-part-heater = Heater
gizmo-part-flasher = Flasher
gizmo-part-charge = Charge

gizmo-role-battery = power
gizmo-role-processor = processor
gizmo-role-button = button
gizmo-role-sensor = sensor
gizmo-role-microphone = microphone
gizmo-role-light = light
gizmo-role-speaker = speaker
gizmo-role-display = display
gizmo-role-motor = motor
gizmo-role-shocker = shocker
gizmo-role-heater = heater
gizmo-role-flasher = flasher
gizmo-role-charge = charge

gizmo-script-eof = end of program
gizmo-script-error-string = Unclosed string.
gizmo-script-error-symbol = Unknown symbol "{ $symbol }".
gizmo-script-error-too-long = The program is too long.
gizmo-script-error-expected = Expected "{ $expected }", found "{ $found }".
gizmo-script-error-name = Expected a name, found "{ $found }".
gizmo-script-error-no-part = Part "{ $part }" is not on the board or not linked to the processor.
gizmo-script-error-picture = Picture "{ $picture }" is not in the list.
gizmo-script-error-wrong-part = Part "{ $part }" can't do that.
gizmo-script-error-event = Unknown event "{ $found }".
gizmo-script-error-depth = Nesting is too deep.
gizmo-script-error-statement = Expected a command, found "{ $found }".
gizmo-script-error-drive = Unknown drive mode "{ $found }".
gizmo-script-error-expression = Expected a value, found "{ $found }".
gizmo-script-error-number = Bad number "{ $found }".
gizmo-script-error-function = Unknown function "{ $found }".
gizmo-script-error-budget = Processor overloaded: too many actions in one event.
gizmo-script-error-loop = Loop stopped after { $max } passes.
gizmo-script-error-break = break is outside a loop.
gizmo-script-error-variables = Out of variable memory.

machine-malfunction-blocked = The screen flickers and dies. The machine is broken.
machine-malfunction-examine = [color=orange]Sparks fly from the casing. It needs a multitool.[/color]
machine-malfunction-repaired = The machine works again.
station-event-machine-malfunction-announcement = Attention: a power surge has been detected. Some equipment has failed. Engineers and science technicians are required for repairs.

gizmo-workbench-title = Assembly bench
gizmo-workbench-full = The bench is full.
gizmo-workbench-stored = You put { $item } on the bench.
gizmo-workbench-saved = Layout saved to the board.
gizmo-workbench-no-iron = Insert a soldering iron.
gizmo-workbench-missing-part = Missing part: { $part }.
gizmo-workbench-no-solder = You need { $count } solder.
gizmo-workbench-soldered = All parts soldered.
gizmo-workbench-soldered-cold = Parts soldered, cold joints: { $count }.
gizmo-workbench-eject-board = Eject board
gizmo-workbench-eject-iron = Eject iron
gizmo-workbench-eject-parts = Unload parts
gizmo-workbench-save = Save layout
gizmo-workbench-wipe = Wipe layout
gizmo-workbench-no-board = Insert a blank board.
gizmo-workbench-status = Board: { $stage }. Iron: { $iron }. Solder: { $solder }.
gizmo-yes = yes
gizmo-no = no

gizmo-layout-error-none = All good.
gizmo-layout-error-outofbounds = Something is off the board.
gizmo-layout-error-partoverlap = Parts overlap.
gizmo-layout-error-unknownpart = Unknown part.
gizmo-layout-error-duplicatename = Part names repeat.
gizmo-layout-error-tracetoolong = A trace must connect neighbouring points.
gizmo-layout-error-tracethroughpart = Top layer traces can't pass under a part.
gizmo-layout-error-tracecrossing = Traces cross each other.
gizmo-layout-error-copperbudget = The board is out of copper.
gizmo-layout-error-toomanyparts = Too many parts for this board.
gizmo-layout-error-invalidrotation = Invalid part rotation.

gizmo-stage-blank = blank
gizmo-stage-drawn = routed
gizmo-stage-etched = etched
gizmo-stage-soldered = soldered
gizmo-stage-burnt = burnt

gizmo-tool-trace = Trace
gizmo-tool-via = Via
gizmo-tool-erase = Erase
gizmo-tool-place = Part
gizmo-tool-move = Move
gizmo-tool-rotate = Rotate
gizmo-tool-undo = Undo
gizmo-tool-clear = Clear
gizmo-tool-hint = { $rotate }: rotate part or preview. RMB: delete. Keep + and − apart.
gizmo-board-zoom-hint = Scroll to zoom. Middle-drag to pan.
gizmo-warn-rotated-wired-part = Wired pins on { $part } moved. The traces stayed in place. Check the connections.
gizmo-layer-top = Layer: top
gizmo-layer-bottom = Layer: bottom

gizmo-legend-plus = Plus (power)
gizmo-legend-minus = Minus (ground)
gizmo-legend-signal = Signal
gizmo-legend-short = Short circuit
gizmo-warnings = Circuit check:
gizmo-warn-unsaved = Layout not saved.
gizmo-warn-short = Plus and minus are joined! The board will burn.
gizmo-warn-unpowered = { $part } has no power.
gizmo-warn-unlinked = { $part } is not connected to anything.
gizmo-warn-will-not-link = { $part } is not wired to the processor. Traces cannot be fixed after etching.
gizmo-warn-no-battery = No battery.
gizmo-warn-no-processor = No processor: only direct links will work.
gizmo-warn-ok = The circuit looks fine.
gizmo-copper = Copper: { $used } / { $max }. Parts: { $parts } / { $maxParts }.
gizmo-palette = Parts (on the bench):
gizmo-palette-entry = { $name } ({ $stored })
gizmo-palette-tip = Pins: { $pins }. On board: { $used }.

gizmo-solder-start = Start soldering
gizmo-solder-strike = Solder!
gizmo-solder-finish = Finish soldering
gizmo-solder-info = Click a pin on the board. Each pin is soldered on its own, with no timer.
gizmo-solder-progress = Soldered { $done } / { $total }. Click a pin that is still open.
gizmo-solder-perfect = Perfect!
gizmo-solder-good = Not bad
gizmo-solder-cold = Cold joint
gizmo-solder-hot = Overheated

gizmo-etch-title = Etching bath
gizmo-etch-start = Lower into acid
gizmo-etch-pull = Pull out!
gizmo-etch-eject = Take board
gizmo-etch-no-board = Acid: { $acid }u (need { $need }). Insert a routed board.
gizmo-etch-status = Board: { $stage }. Acid: { $acid }u (need { $need }).
gizmo-etch-last = Etch quality: { $quality }%.
gizmo-etch-not-drawn = Route the traces on the assembly bench first.
gizmo-etch-no-acid = You need at least { $need }u of sulfuric or fluorosulfuric acid.
gizmo-etch-under = Under-etched: { $count } copper bridges left.
gizmo-etch-over = Over-etched: the acid ate { $count } trace segments.
gizmo-etch-perfect = Perfect etch!
gizmo-etch-unlinked-header = The terminal will not see these parts after etching:

gizmo-terminal-title = Programming terminal
gizmo-terminal-hacked-banner = ⚠ SAFETY PROTOCOLS DISABLED ⚠
gizmo-terminal-eject-board = Eject board
gizmo-terminal-parts = Board parts:
gizmo-terminal-part = { $name } - { $role } ({ $linked })
gizmo-terminal-linked = linked
gizmo-terminal-unlinked = not linked
gizmo-terminal-link-ok = linked
gizmo-terminal-link-cold = cold joint
gizmo-terminal-link-short = short circuit
gizmo-terminal-link-unpowered = no power
gizmo-terminal-link-missing = no trace to the processor
gizmo-terminal-short = Positive and negative met. That happens when the board leaves the acid too early.
gizmo-terminal-errors = Errors:
gizmo-terminal-tab-blocks = Blocks
gizmo-terminal-tab-code = Code
gizmo-terminal-tab-disks = Disks
gizmo-terminal-upload-blocks = Flash blocks
gizmo-terminal-upload-code = Flash code
gizmo-terminal-from-blocks = Code from blocks
gizmo-terminal-code-locked = The code editor is locked. Open the service panel with a screwdriver.
gizmo-terminal-no-board = Insert a soldered board.
gizmo-terminal-status = Board: { $stage }. Panel: { $panel }.
gizmo-terminal-panel-state-open = open
gizmo-terminal-panel-state-closed = closed
gizmo-terminal-panel-open = You open the terminal's service panel.
gizmo-terminal-panel-closed = You close the service panel.
gizmo-terminal-examine-panel = The service panel is off.
gizmo-terminal-no-processor = The board has no powered processor.
gizmo-terminal-safety = Safety protocol: the program drives a dangerous part.
gizmo-terminal-uploaded = Firmware flashed.
gizmo-terminal-failed = Flashing failed.
gizmo-terminal-no-disk = No disk.
gizmo-terminal-disk = Disk contains: { $kind }.
gizmo-terminal-write-antivirus = Write antivirus
gizmo-terminal-write-anti-virusspider = Build spider antivirus
gizmo-terminal-write-anti-virusglitch = Build glitch antivirus
gizmo-terminal-write-anti-virusadware = Build locker antivirus
gizmo-terminal-write-virusspider = Write "Spider" virus
gizmo-terminal-write-virusglitch = Write "Glitch" virus
gizmo-terminal-write-virusadware = Write "Locker" virus
gizmo-terminal-eject-disk = Eject disk

gizmo-terminal-help =
    ▸ [bold]GizmoScript[/bold]
    A program is a set of event handlers:
    ▸ [color=#9cffb0]on press button1[/color] ... [color=#9cffb0]end[/color]

    ▸ [bold]Events[/bold]
    start, tick, press <button>, sense <sensor>, hear <mic> (text in heard), timer <name>
    scan (scanned), signal <radio|wireless|port> (signal), type <keyboard> (typed), money (amount)

    ▸ [bold]Commands[/bold]
    x = expression
    if cond then ... elif ... then ... else ... end
    while cond ... end, repeat count ... end, break. A loop stops after 64 passes.
    out <part> value
    say <speaker> "text"
    show <display> value
    beep <speaker>
    timer <name> seconds
    drive <motor> stop|wander|follow|flee|home|attack
    stop
    send, tune, pulse, play, point, pull, release, target, door, dispense, pay, fire

    ▸ [bold]Expressions[/bold]
    + - * / %, == != < > <= >=, and or not
    in(part), rand(1, 6), time(), abs(), round(), min(), max()
    read(part) and read(part, "field"), floor, ceil, sqrt, sin, cos, atan2
    len, upper, lower, contains, replace, sub, num, str, split, count, item, push, find, bin, hex, fromhex
    # starts a comment

gizmo-block-event = When
gizmo-block-set = Set
gizmo-block-add = Add
gizmo-block-if = If
gizmo-block-else = Else
gizmo-block-out = Output
gizmo-block-toggle = Toggle
gizmo-block-say = Say
gizmo-block-show = Show
gizmo-block-beep = Beep
gizmo-block-timer = Timer
gizmo-block-drive = Drive
gizmo-block-stop = Stop
gizmo-block-then = then
gizmo-block-preview = Generated code:
gizmo-block-default-text = Hello!
gizmo-block-hint-name = name
gizmo-block-hint-operand = 1, x, "text", in(part)
gizmo-block-hint-text = text
gizmo-block-hint-seconds = seconds

gizmo-event-start = power on
gizmo-event-tick = every second
gizmo-event-press = press
gizmo-event-sense = motion nearby
gizmo-event-hear = heard speech
gizmo-event-timer = timer

gizmo-drive-stop = stand
gizmo-drive-wander = wander
gizmo-drive-follow = follow
gizmo-drive-flee = flee
gizmo-drive-home = home
gizmo-drive-attack = attack

gizmo-template-pick = Templates…
gizmo-template-flashlight = Flashlight
gizmo-template-alarm = Alarm clock
gizmo-template-guard = Guard
gizmo-template-companion = Companion robot
gizmo-template-alarm-set = Set for a minute
gizmo-template-alarm-ring = Wake up!

gizmo-short-circuit = A pop, sparks and smoke! A short circuit burned the board.
gizmo-case-no-board = The chassis has no board.
gizmo-case-fits = Boards up to { $max } parts.
gizmo-case-board-big = A { $board }-part board does not fit. This case takes up to { $max }.
gizmo-case-display = The display reads: [color=#9cffb0]{ $text }[/color]
gizmo-case-deploy-hint = Insert a board and use it in hand to deploy the robot.
gizmo-case-empty = The case is empty.
gizmo-case-dead = A board is inside, but the gizmo shows no sign of life.
gizmo-case-running = The gizmo is running.
gizmo-case-no-program = The gizmo is on, but the processor is not flashed.
gizmo-robot-fold = Fold robot
gizmo-robot-attack = The robot hits { $target }!
gizmo-press = Click.
gizmo-press-nothing = Nothing to press.
gizmo-runtime-error = Error on line { $line }: { $message }
gizmo-runtime-halted = The processor froze.

gizmo-board-stage-blank = The board is blank.
gizmo-board-stage-drawn = Traces are drawn. Time to etch.
gizmo-board-stage-etched = The board is etched, ready for soldering.
gizmo-board-stage-soldered = The parts are soldered.
gizmo-board-stage-burnt = [color=red]The board is burnt.[/color]
gizmo-board-etch-quality = Etch quality: { $quality }%.
gizmo-board-programmed = The processor is flashed.
gizmo-board-unlocked = [color=red]The firmware has no safety protocols.[/color]

gizmo-disk-empty = The disk is empty.
gizmo-disk-kind-empty = empty
gizmo-disk-kind-antivirus = antivirus
gizmo-disk-kind-antivirusspider = spider antivirus
gizmo-disk-kind-antivirusglitch = glitch antivirus
gizmo-disk-kind-antivirusadware = locker antivirus
gizmo-disk-kind-virusspider = "Spider" virus
gizmo-disk-kind-virusglitch = "Glitch" virus
gizmo-disk-kind-virusadware = "Locker" virus
gizmo-antivirus-cured = The antivirus cleaned the infection.
gizmo-antivirus-clean = No viruses found. Protection installed.
gizmo-antivirus-wrong = This antivirus fights a different virus.
gizmo-antivirus-title = Antivirus build
gizmo-antivirus-spider = Catch the spider { $left } more times.
gizmo-antivirus-spider-bug = spider
gizmo-antivirus-glitch = Press the button whose text is intact.
gizmo-antivirus-adware = Close the windows. The mark runs away. Left: { $left }.
gizmo-antivirus-adware-text = The signature is almost ready. Do not let the window escape.
gizmo-virus-installed = Virus installed.
gizmo-virus-blocked = The protection blocked the install.
gizmo-virus-examine = [color=#ff2fd2]Strange stripes run across the screen.[/color]

gizmo-adware-ransom-title = YOUR FILES ARE ENCRYPTED
gizmo-adware-ransom-text = Send 500 credits to account "NT_NOT_A_VIRUS".
    Or the station protocols will be deleted.
gizmo-adware-title-1 = YOU WON!
gizmo-adware-text-1 = You are the millionth terminal user!
    Click to claim your prize.
gizmo-adware-title-2 = System update
gizmo-adware-text-2 = Installing update 1 of 9999...
    Do not turn off the machine.
gizmo-adware-title-3 = Hot unathi nearby
gizmo-adware-text-3 = They are already in your department.
    Just 3 tiles away!
gizmo-adware-title-4 = NT Antivirus
gizmo-adware-text-4 = 413 threats found!
    Buy the full version.
gizmo-adware-title-5 = Urgent!
gizmo-adware-text-5 = Your hardsuit is outdated.
    Upgrade your blood to version 2.0.
gizmo-adware-title-6 = Space casino
gizmo-adware-text-6 = Double your salary in one spin!
    The captain is already playing.

## Extension: sensors, comms, actions, cases

gizmo-part-gps = GPS
gizmo-part-health-scanner = Health analyzer
gizmo-part-atmos-sensor = Atmos sensor
gizmo-part-reagent-scanner = Reagent scanner
gizmo-part-material-scanner = Material scanner
gizmo-part-species-scanner = Biometrics
gizmo-part-id-reader = ID reader
gizmo-part-direction = Direction finder
gizmo-part-view-sensor = Optical sensor
gizmo-part-radio = Radio
gizmo-part-wireless = Wireless module
gizmo-part-keyboard = Keyboard
gizmo-part-station-link = Station port
gizmo-part-laser-pointer = Laser pointer
gizmo-part-sound-bank = Sound synth
gizmo-part-puller = Grabber
gizmo-part-recorder = Sound recorder
gizmo-part-remote-camera = Camera
gizmo-part-mmi = MMI interface
gizmo-part-usb = USB port

gizmo-role-gps = coordinates
gizmo-role-healthscanner = health
gizmo-role-atmossensor = atmos
gizmo-role-reagentscanner = reagents
gizmo-role-materialscanner = materials
gizmo-role-speciesscanner = species
gizmo-role-idreader = ID card
gizmo-role-direction = direction
gizmo-role-viewsensor = view
gizmo-role-radio = radio
gizmo-role-wireless = wireless
gizmo-role-keyboard = keyboard
gizmo-role-stationlink = station port
gizmo-role-laserpointer = pointer
gizmo-role-soundbank = sounds
gizmo-role-puller = grabber
gizmo-role-remotecamera = camera
gizmo-role-mmi = MMI
gizmo-role-usb = USB

gizmo-script-error-word = Expected one of: { $options }, found "{ $found }".

gizmo-event-scan = target scanned
gizmo-event-signal = signal received
gizmo-event-type = keyboard input
gizmo-event-money = money deposited

gizmo-block-send = Send
gizmo-block-tune = Frequency
gizmo-block-pulse = Pulse
gizmo-block-play = Sound
gizmo-block-point = Point
gizmo-block-pull = Pull
gizmo-block-release = Release
gizmo-block-target = Target
gizmo-block-door = Door
gizmo-block-dispense = Dispense
gizmo-block-pay = Pay
gizmo-block-fire = Fire
gizmo-block-hint-frequency = 1000-1600

gizmo-sound-beep = beep
gizmo-sound-ding = ding
gizmo-sound-buzz = buzz
gizmo-sound-alarm = alarm
gizmo-sound-honk = honk
gizmo-sound-chime = chime
gizmo-sound-click = click
gizmo-sound-boop = boop

gizmo-door-open = open
gizmo-door-close = close
gizmo-door-toggle = toggle
gizmo-door-bolt = bolt
gizmo-door-unbolt = unbolt

gizmo-target-nearest = nearest
gizmo-target-holder = holder
gizmo-target-none = clear

gizmo-slot-mmi = MMI
gizmo-mmi-no-interface = The board has no powered MMI interface.
gizmo-airlock-linked = Module linked to { $door }.
gizmo-scanner-scanned = Scanned: { $target }.
gizmo-bank-deposit = Deposited { $amount } spesos. Balance: { $balance }.
gizmo-keyboard-title = Gizmo keyboard
gizmo-keyboard-prompt = Text
gizmo-laser-dot = A red dot dances on { $target }.
gizmo-press-verb = Press { $button }
gizmo-belt-press = Press

signal-port-name-gizmo-pulse = Gizmo pulse
signal-port-description-gizmo-pulse = Fires on the pulse command.
signal-port-name-gizmo-trigger = Gizmo input
signal-port-description-gizmo-trigger = Raises the signal event on the station port.

gizmo-terminal-tab-game = Game
gizmo-game-program-name = Gizmo game
gizmo-game-test = Test
gizmo-game-write = Write to cartridge
gizmo-game-eject = Eject cartridge
gizmo-game-no-cart = Insert a gizmo game cartridge.
gizmo-game-ready = Cartridge is in the terminal. Test it, then write it.
gizmo-game-running = Game is running. Arrows move, left click acts.
gizmo-game-written = Game written to the cartridge.
gizmo-game-too-long = Program is longer than { $max } characters.
gizmo-game-win = You win
gizmo-game-lose = Game over
gizmo-game-help = Field is 160 by 160. Pictures come from the buttons on the right. on start, on tick, on press left. sprite name x y picture. move, place, hide, reveal, label, score, beep, win, lose. if held left then ... end. while and repeat stop after 64 passes. hit(a, b), x(name), y(name).
gizmo-game-sprite-apple = Apple
gizmo-game-sprite-banana = Banana
gizmo-game-sprite-orange = Orange
gizmo-game-sprite-lemon = Lemon
gizmo-game-sprite-melon = Melon
gizmo-game-sprite-tomato = Tomato
gizmo-game-sprite-berries = Berries
gizmo-game-sprite-hamster = Hamster
gizmo-game-sprite-pipe = Pipe

gizmo-os-booted = Shell ready. Commands: help, motd, ls, edit, blocks, play, disk.
gizmo-os-booting = Still booting.
gizmo-os-not-found = No such command.
gizmo-os-accepted = Accepted { $step }/{ $total }.
gizmo-os-open = Access open. edit starts the editor.
gizmo-os-denied = The editor is locked.
gizmo-os-editor = Editor open. i types, Esc leaves insert, :w name saves, :e name loads, :make checks.
gizmo-os-help = help, motd, ls, edit, blocks, play, disk, load name, rm name. In the editor: :w :e :make :make game :flash :flashcart :run :q
gizmo-os-launched = Started { $name }. A tag only switches to something already open.
gizmo-os-tag-empty = Tag { $tag } is empty. From the shell, type { $name }.
gizmo-os-empty = No files.
gizmo-os-saved = Saved { $name }.
gizmo-os-loaded = Loaded { $name }.
gizmo-os-missing = No file { $name }.
gizmo-os-removed = Removed { $name }.
gizmo-os-full = Only eight files fit.
gizmo-os-bad-name = The name or the text was rejected.
gizmo-os-clean = No errors.
gizmo-os-auth-open = auth open
gizmo-os-auth-step = auth { $step }/{ $total }
gizmo-os-hint-0 = Heat first, then the latch, seal last.
gizmo-os-hint-1 = Vent first, then prime, then seal.
gizmo-os-hint-2 = Latch, vent, commit.
gizmo-os-hint-3 = Probe, then heat, then commit.
gizmo-os-hint-4 = Prime, probe, latch.
gizmo-os-hint-5 = Seal, vent, heat.
gizmo-os-hint-6 = Commit, prime, probe.
gizmo-os-hint-7 = Heat, vent, latch.
gizmo-os-hint-8 = Probe, seal, prime.
gizmo-os-hint-9 = Latch, commit, vent.
