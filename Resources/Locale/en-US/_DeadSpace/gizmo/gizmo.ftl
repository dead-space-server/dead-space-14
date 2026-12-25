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
gizmo-workbench-status = Board  { $stage }     Iron  { $iron }     Solder  { $solder }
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
gizmo-tool-hint = { $rotate } — rotate   RMB — delete
gizmo-board-zoom-hint = Wheel — zoom   MMB — pan
gizmo-warn-rotated-wired-part = Wired pins on { $part } moved. The traces stayed in place. Check the connections.
gizmo-layer-top = Layer: top
gizmo-layer-bottom = Layer: bottom

gizmo-warnings = BOARD CHECK
gizmo-warn-unsaved = Layout not saved.
gizmo-warn-unpowered = { $part } has no power.
gizmo-warn-unlinked = { $part } is not connected to anything.
gizmo-warn-will-not-link = { $part } has no processor link.
gizmo-warn-no-battery = No battery.
gizmo-warn-no-processor = No processor: only direct links will work.
gizmo-warn-ok = The circuit looks fine.
gizmo-copper = Copper  { $used } / { $max }     Parts  { $parts } / { $maxParts }
gizmo-palette = PARTS
gizmo-palette-tip = { $name } · on board { $used }

gizmo-solder-start = Start soldering
gizmo-solder-strike = Solder!
gizmo-solder-finish = Finish soldering
gizmo-solder-info = LMB · heat pin
gizmo-solder-progress = { $done } / { $total }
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
    write part "field" value · out part "command" · on change part
    out arm1 "grab" / "drop" / "insert" / "take" · on grabbed / released / failed arm1
    out belt1 "forward" / "reverse" / "stop" · write mem1 "key" value · read(mem1, "key")
    Connect q to a or b. The multiplexer also has a sel input.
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
    write tts1 "voice" "female" · female|male|robot · say tts1 "OK"
    write gps1 "save" 1 · write gps1 "point" 2 · drive motor1 patrol
    show <display> value
    beep <speaker>
    timer <name> seconds
    drive <motor> stop|wander|follow|flee|home|selected|beacon|patrol|attack
    stop
    send, tune, pulse, play, point, pull, release, target, door, dispense, fire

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
gizmo-os-editor = Editor open. :help lists Vim commands. i types, Esc leaves insert, :w name saves, :e name loads, :make checks.
gizmo-os-help = help, motd, ls, edit, blocks, play, disk, load name, rm name. In the editor: :help :w :wq :e :make :make game :flash :flashcart :run :q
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

gizmo-solder-heat = Green · RMB to feed
gizmo-solder-feed = Green · lift LMB
gizmo-block-write = Write
gizmo-drive-selected = to target
gizmo-drive-beacon = to beacon
gizmo-target-critical = critical
gizmo-target-first = first
gizmo-target-next = next
gizmo-target-operator = operator
gizmo-slot-in = Inlet
gizmo-slot-out = Outlet
gizmo-slot-aux = Cassette
gizmo-event-change = change
gizmo-event-enter = enter
gizmo-event-leave = leave
gizmo-event-grabbed = grabbed
gizmo-event-released = released
gizmo-event-rotated = rotated
gizmo-event-failed = failed
gizmo-event-arrive = arrive
gizmo-event-lost = lost
gizmo-event-ready = ready
gizmo-event-pilot = pilot
gizmo-event-touch = touch
gizmo-part-illuminance = light meter
gizmo-role-illuminance = light meter
gizmo-part-acoustic = acoustic sensor
gizmo-role-acoustic = acoustic sensor
gizmo-part-accelerometer = accelerometer
gizmo-role-accelerometer = accelerometer
gizmo-part-gyroscope = gyroscope
gizmo-role-gyroscope = gyroscope
gizmo-part-dosimeter = dosimeter
gizmo-role-dosimeter = dosimeter
gizmo-part-liquidsensor = liquid sensor
gizmo-role-liquidsensor = liquid sensor
gizmo-part-empsensor = EMP sensor
gizmo-role-empsensor = EMP sensor
gizmo-part-energy = power monitor
gizmo-role-energy = power monitor
gizmo-part-floorsensor = surface sensor
gizmo-role-floorsensor = surface sensor
gizmo-part-metaldetector = metal detector
gizmo-role-metaldetector = metal detector
gizmo-part-itemscanner = item scanner
gizmo-role-itemscanner = item scanner
gizmo-part-touch = touch pad
gizmo-role-touch = touch pad
gizmo-part-rangefinder = rangefinder
gizmo-role-rangefinder = rangefinder
gizmo-part-diagnostics = machine diagnostics
gizmo-role-diagnostics = machine diagnostics
gizmo-part-pressureplate = pressure pad
gizmo-role-pressureplate = pressure pad
gizmo-part-contents = inventory scanner
gizmo-role-contents = inventory scanner
gizmo-part-presence = presence detector
gizmo-role-presence = presence detector
gizmo-part-magnet = electromagnet
gizmo-role-magnet = electromagnet
gizmo-part-arm = manipulator controller
gizmo-role-arm = manipulator controller
gizmo-part-pump = peristaltic pump
gizmo-role-pump = peristaltic pump
gizmo-part-sprinkler = sprayer
gizmo-role-sprinkler = sprayer
gizmo-part-doser = dispenser pump
gizmo-role-doser = dispenser pump
gizmo-part-vacuum = vacuum collector
gizmo-role-vacuum = vacuum collector
gizmo-part-pusher = pusher
gizmo-role-pusher = pusher
gizmo-part-latch = electronic lock
gizmo-role-latch = electronic lock
gizmo-part-relay = power relay
gizmo-role-relay = power relay
gizmo-part-rotor = rotary servo
gizmo-role-rotor = rotary servo
gizmo-part-printer = thermal printer
gizmo-role-printer = thermal printer
gizmo-part-projector = hologram projector
gizmo-role-projector = hologram projector
gizmo-part-collector = liquid collector
gizmo-role-collector = liquid collector
gizmo-part-fuse = circuit breaker
gizmo-role-fuse = circuit breaker
gizmo-part-intake = item inlet
gizmo-role-intake = item inlet
gizmo-part-ejector = item outlet
gizmo-role-ejector = item outlet
gizmo-part-sorter = item sorter
gizmo-role-sorter = item sorter
gizmo-part-counter = item counter
gizmo-role-counter = item counter
gizmo-part-barcode = barcode reader
gizmo-role-barcode = barcode reader
gizmo-part-marker = item labeller
gizmo-role-marker = item labeller
gizmo-part-eeprom = EEPROM
gizmo-role-eeprom = EEPROM
gizmo-part-ram = RAM
gizmo-role-ram = RAM
gizmo-part-clock = station clock
gizmo-role-clock = station clock
gizmo-part-logger = event log
gizmo-role-logger = event log
gizmo-part-disk = disk drive
gizmo-role-disk = disk drive
gizmo-part-oscillator = pulse generator
gizmo-role-oscillator = pulse generator
gizmo-part-mux = multiplexer
gizmo-role-mux = multiplexer
gizmo-part-adc = threshold converter
gizmo-role-adc = threshold converter
gizmo-part-andgate = AND gate
gizmo-role-andgate = AND gate
gizmo-part-orgate = OR gate
gizmo-role-orgate = OR gate
gizmo-part-notgate = NOT gate
gizmo-role-notgate = NOT gate
gizmo-part-xorgate = XOR gate
gizmo-role-xorgate = XOR gate
gizmo-part-nandgate = NAND gate
gizmo-role-nandgate = NAND gate
gizmo-part-flipflop = flip-flop
gizmo-role-flipflop = flip-flop
gizmo-part-pulsecounter = pulse counter
gizmo-role-pulsecounter = pulse counter
gizmo-part-delay = delay line
gizmo-role-delay = delay line
gizmo-part-doorcontrol = door controller
gizmo-role-doorcontrol = door controller
gizmo-part-conveyor = belt controller
gizmo-role-conveyor = belt controller
gizmo-part-machine = machine interface
gizmo-role-machine = machine interface
gizmo-part-stackcontrol = stack divider
gizmo-role-stackcontrol = stack divider
gizmo-part-hud = HUD controller
gizmo-role-hud = HUD controller
gizmo-part-peripheral = peripheral controller
gizmo-role-peripheral = peripheral controller
gizmo-channel-b = Channel B
gizmo-channel-c = Channel C
gizmo-channel-d = Channel D
gizmo-channel-forward = Channel Forward
gizmo-channel-reverse = Channel Reverse
gizmo-channel-off = Channel Off
gizmo-cargo-remove = Remove { $item }
gizmo-slot-control = Embedded controller
gizmo-block-throw = Throw
gizmo-block-replay = Play recording
gizmo-case-unpowered = Anchor the case and connect it to power.
gizmo-case-arm-incompatible = The arm controller requires a manipulator chassis.
gizmo-over-budget = Board overload skipped { $count } events or operations.
gizmo-charge-armed = Charge armed!
gizmo-light-shared = All LEDs control a single light source.
gizmo-disasm-title = GZ-4 · Disassembler
gizmo-disasm-stage = Trace { $stage } / { $total }
gizmo-disasm-input = x — memory    0–9, A–F — R0    Enter — submit    q — exit
gizmo-disasm-retry = Incorrect. Trace restarted.


gizmo-part-weaponmount = weapon mount
gizmo-role-weaponmount = weapon mount
gizmo-part-trigger = trigger
gizmo-role-trigger = trigger
gizmo-part-ammo = ammo
gizmo-role-ammo = ammo
gizmo-part-servo = servo
gizmo-role-servo = servo
gizmo-part-iff = iff
gizmo-role-iff = iff
gizmo-part-safety = safety
gizmo-role-safety = safety
gizmo-part-fancharge = fan charge
gizmo-role-fancharge = fan charge

gizmo-solder-station = SOLDER  /  JOINTS
gizmo-solder-guide = 1  Hold LMB on a pin
    2  Press RMB in the green zone
    3  Release LMB on second green
gizmo-etch-window = Remove the board in the green zone from { $low } to { $high } %
gizmo-etch-early = { $percent } %   /   Etching. Wait for the green zone.
gizmo-etch-lift = { $percent } %   /   Pull the board now!
gizmo-etch-late = { $percent } %   /   Overetched. Pull the board.

gizmo-solder-flip = Flip board
gizmo-solder-to-back = Front  →  Flip
gizmo-solder-to-front = Back  →  Flip
gizmo-solder-faces = Front  { $front } / { $top }
    Back  { $back } / { $bottom }
gizmo-palette-empty = No spare parts
gizmo-block-key = Field
gizmo-block-action = Action
gizmo-action-grab = Pick up
gizmo-action-take = Take out
gizmo-action-drop = Put down
gizmo-action-insert = Insert
gizmo-action-use = Use
gizmo-action-north = North
gizmo-action-east = East
gizmo-action-south = South
gizmo-action-west = West
gizmo-action-forward = Forward
gizmo-action-reverse = Reverse
gizmo-action-stop = Stop
gizmo-action-clear = Clear
gizmo-action-arm = Arm
gizmo-action-disarm = Disarm
gizmo-action-trigger = Trigger
gizmo-layout-error-invalidname = Use the part prefix and a positive number with no leading zeros.
gizmo-control-read-only = Read only. Check ID card access and the device lock to enable control.
gizmo-terminal-restore = Enter safety reset to restore the safety interlock.

gizmo-mount-occupied = Something is already mounted here.
gizmo-case-rename = Rename case
gizmo-case-rename-prompt = Enter up to 40 characters. Leave the field blank to restore the original name.
gizmo-case-invalid-name = Use up to 40 characters without square brackets or control characters.

gizmo-template-title = Gizmo board templates
gizmo-template-hint = Hold a fully soldered board in your active hand to save it.
gizmo-template-name = Template name
gizmo-template-save = Save
gizmo-template-print = Print
gizmo-template-count = Parts: { $count }
gizmo-template-empty = No templates saved yet.
gizmo-template-denied = Only admins can use this terminal.
gizmo-template-name-error = Choose an unused name of up to 40 characters without square brackets.
gizmo-template-board-error = Hold a fully soldered board in your active hand.
gizmo-template-full = The template directory has reached its limit of { $limit } entries. You can still print saved boards.
gizmo-template-too-large = This template is too large. Shorten the program or simplify the circuit.
gizmo-template-io-error = Could not access the stored templates. Check the server log.
gizmo-template-saved = Saved template "{ $name }".
gizmo-template-printed = Printed board "{ $name }".

gizmo-case-service-closed = Swipe an ID card with Research access to remove the board or rename the case. You can also use a PDA with that card inside.
gizmo-case-service-open = You opened the case. Swipe your ID again to close it.
gizmo-case-service-denied = This card lacks Research access.
gizmo-case-service-unlocked = You opened the case. You can now remove the board or rename the device.
gizmo-case-service-locked = You closed the case.

ent-GizmoAdminTerminal = gizmo admin terminal
    .desc = Saves templates of soldered boards and prints copies. Only admins can use it.

gizmo-part-pointer = Pointing sensor
gizmo-role-pointer = pointing sensor
gizmo-part-stationradio = Station radio
gizmo-role-stationradio = station radio
gizmo-event-point = operator pointed at an object
gizmo-target-pointed = indicated object
gizmo-slot-combat = Combat upgrade board
ent-GizmoPartPointer = pointing sensor
    .desc = Detects the operator's pointing gesture. Use on point pointer1 and target pointed.
ent-GizmoPartStationRadio = station radio module
    .desc = Insert an encryption key into the case. Use read(com1, "channels") to list available channels.
ent-GizmoCombatUpgrade = combat upgrade board
    .desc = Insert this board into a gizmo 3D printer to print combat parts.

gizmo-part-speechsynthesizer = Speech synthesizer
gizmo-role-speechsynthesizer = speech synthesizer
gizmo-voice-preset = Voice
gizmo-voice-female = Female (station AI)
gizmo-voice-male = Male (security borg)
gizmo-voice-robot = Standard borg
gizmo-drive-patrol = patrol beacons
ent-GizmoPartSpeechSynthesizer = speech synthesizer
    .desc = Replaces a speaker. In a robot it can speak like the station AI, a security borg or a standard borg. Use write tts1 "voice" "male" to choose a voice.
gizmo-robot-halt = Emergency stop
gizmo-robot-resume = Resume robot
gizmo-robot-load-id = Insert door ID card
gizmo-robot-eject-id = Eject door ID card
gizmo-robot-transfer = Transfer control to { $name }
gizmo-robot-control = You now control this robot.
gizmo-robot-camera = Robot camera
gizmo-robot-report =
    Mode { $mode } · charge { $charge } · waypoint { $point }
    Operator { $owner } · target { $target }
    Modules { $parts }
    Last error { $error }
gizmo-control-buttons = Open the controller menu and pick a button.
gizmo-part-charger = charging module
gizmo-role-charger = charger
ent-GizmoPartCharger = robot charging module
    .desc = Robots fitted with this module use charge while driving. Recharge at a cyborg charging station.
ent-GizmoCaseController = multi-button gizmo remote
    .desc = Fit multiple buttons and press each one separately through the remote's menu.
gizmo-robot-stopped = Emergency stop is active.
gizmo-robot-flat = Battery depleted. Place the robot in a cyborg charger.
