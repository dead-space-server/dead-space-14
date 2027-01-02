job-name-tech-engineer = Roboticist
job-description-tech-engineer = Build robots and drones, solder boards and program gizmos. Fix broken machines and clean them of viruses.
JobTechEngineer = Roboticist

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
gizmo-stage-soldering = soldering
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
gizmo-tool-hint = { $rotate } - rotate   RMB - delete
gizmo-board-zoom-hint = Wheel - zoom   MMB - pan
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
gizmo-terminal-short = Short circuit. Check the power traces.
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
    help parts   help button1   help save   help git   help bench   help siren   help multitool
    :help editor   :help functions   :help examples   :help robots   :help radio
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
    write gps1 "grid:1" vector(12.5, 5.5) · :help gps
    write motor1 "seat" "bed" · :help seat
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
gizmo-board-stage-drawn = Layout saved. Choose Start soldering at the workbench.
gizmo-board-stage-soldering = Finish soldering at the workbench.
gizmo-board-stage-soldered = The parts are soldered.
gizmo-board-stage-burnt = [color=red]The board is burnt.[/color]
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
gizmo-pda-title = Gizmos
gizmo-pda-empty = No available apps within 10 tiles.
gizmo-pda-refresh = Refresh list
gizmo-pda-installed = The Gizmos app was installed on the PDA.
gizmo-pda-full = Could not install Gizmos. Check your PDA storage.
gizmo-pair-ok = { CAPITALIZE($device) } is now linked to { $target }.
gizmo-pair-clear = Unpair Wi-Fi
gizmo-pair-cleared = Wi-Fi link removed.
gizmo-pilot-help = Click to control · WASD · mouse · E Q F · 1-4 · space · Esc to leave
gizmo-camera-off = NO VIDEO
gizmo-pilot-off = CONTROL UNAVAILABLE
gizmo-pilot-idle = READY
gizmo-pilot-active = CONTROL ACTIVE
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
gizmo-open-controls = Open controls
gizmo-ui-maximize = Full screen
gizmo-ui-restore = Restore window
gizmo-ui-apply = Apply
gizmo-ui-reset = Reset
gizmo-reading-stale = readings are out of date
gizmo-dialog-ok = Apply
gizmo-dialog-cancel = Cancel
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

gizmo-os-booted = Shell ready. Commands: wiki, help, motd, hub, edit, blocks, play, disk.
gizmo-os-booting = Still booting.
gizmo-os-not-found = No such command.
gizmo-os-editor = Open :wiki for the Gizmos manual. Use i to type and Esc to exit. :hub opens projects, :nuggets opens libraries, :make checks your code.
gizmo-os-help = help   help parts   help save   help git   help bench   help siren   help robots   help functions   edit   hub   nuggets   blocks   play   disk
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
gizmo-case-arm-incompatible = The arm controller works on manipulators, robots and drones.
gizmo-over-budget = Board overload skipped { $count } events or operations.
gizmo-charge-armed = Charge armed!
gizmo-light-shared = All LEDs control a single light source.
gizmo-disasm-title = GZ-4 · Disassembler
gizmo-disasm-stage = Trace { $stage } / { $total }
gizmo-disasm-input = x - memory    0-9, A-F - R0    Enter - submit    q - exit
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

gizmo-bench-begin = Start soldering
gizmo-bench-edit = Back to layout
gizmo-bench-repair = Reheat joints
gizmo-bench-remove = Desolder part
gizmo-bench-strip = Desolder all
gizmo-bench-fixed = Desolder { $part } first. A teal line marks each installed part.
gizmo-bench-strip-first = Desolder the remaining parts before clearing the board.
gizmo-bench-recycle = Recycle part
gizmo-recycled = Recycled { $part }. The bench releases materials in whole sheets.
gizmo-schematic-name = Schematic name
gizmo-schematic-library = My schematics
gizmo-schematic-save = Save schematic
gizmo-schematic-load = Load
gizmo-schematic-limit = Enter a name of up to 40 characters. Reuse an existing name if all 16 slots are full.
gizmo-schematic-saved = Saved schematic "{ $name }".
gizmo-schematic-empty = Select a saved schematic or place parts on the board.

gizmo-block-function = Function
gizmo-block-call = Call
gizmo-block-return = Return
gizmo-block-hand = Hand
gizmo-block-slot = Slot number for take
gizmo-block-hint-args = Comma-separated arguments
gizmo-script-unknown-call = Unknown function { $name }.
gizmo-script-arity = { $name } expects { $count } arguments.
gizmo-script-call-depth = Too many nested calls. Check for recursion.

gizmo-target-item = nearest item
gizmo-target-door = nearest door
gizmo-target-machine = nearest machine
gizmo-target-object = nearest object
gizmo-target-nextobject = next object

gizmo-scope-title = Gizmo oscilloscope
gizmo-scope-code = Last executed line
gizmo-scope-vars = Variables
gizmo-scope-trace = Execution history
gizmo-scope-pins = Power and signals
gizmo-scope-pause = Pause
gizmo-scope-resume = Resume
gizmo-scope-step = Next event
gizmo-scope-empty = No program is running on this board.
gizmo-scope-locked = Check case access and disconnect any other oscilloscope.

gizmo-script-flow = Check the name, arguments and operation.
gizmo-script-wait = The action timed out after 30 seconds.
gizmo-script-limit = Collection or queue limit reached.

gizmo-config = Multitool settings. Enter name = value
gizmo-config-ok = Settings saved on the board.

gizmo-hat-remove = Remove headwear

gizmo-unclip = Unclip gizmo

gizmo-part-compactcpu = Compact processor
gizmo-part-industrialcpu = Industrial processor
gizmo-part-ecocpu = Low-power processor
gizmo-part-channelcpu = Multi-channel processor
gizmo-part-mathcpu = Math coprocessor
gizmo-part-graphicscpu = Display coprocessor
gizmo-part-lidar = Lidar
gizmo-part-mapper = Mapping unit
gizmo-part-scales = Scales
gizmo-part-proximity = Approach sensor
gizmo-part-randomizer = Random number generator
gizmo-part-watchdog = Watchdog timer
gizmo-part-energylink = Power transmitter
gizmo-part-backupcell = Backup cell
gizmo-part-networkscanner = Network scanner
gizmo-part-photo = Scene recorder
gizmo-part-clip = Item mount
gizmo-part-priority = Priority controller
gizmo-part-tooldrive = Tool drive
gizmo-part-pdalink = PDA interface
gizmo-part-tagwriter = Tag programmer
gizmo-role-automation = automation module

gizmo-parts-filter = Part name or prefix
gizmo-tool-lock = Lock parts
gizmo-tool-redo = Redo
gizmo-server-a = Module A
gizmo-server-b = Module B

gizmo-version-not-found = This board has no accessible version at that index.

gizmo-bench-export = To disk
gizmo-bench-import = From disk
gizmo-bench-disk-hand = Hold a data disk in your active hand.
gizmo-bench-exported = Schematic written to disk.

gizmo-import-error = Check the library { $name }, its dependencies and total program size.
gizmo-import-ok = Program and libraries checked.

gizmo-accept-item = Take offered item
gizmo-offer-item = The robot offers { $item }. Use its context menu within 10 seconds.

gizmo-part-animator = gesture drive

gizmo-part-magboot = magnetic feet

gizmo-part-guard = robot shield

gizmo-part-impactlog = impact recorder

gizmo-part-distress = distress beacon

gizmo-part-companion = personality core

gizmo-part-bumper = contact bumper

gizmo-part-pigment = color probe

gizmo-part-synth = tone generator

gizmo-part-raceclock = lap timer

gizmo-part-holostage = scene projector

gizmo-part-subboard = daughterboard socket

gizmo-access-kit = Configure gizmo with multitool
gizmo-access-help = Use deny=arm,move or allow=arm. Other options include radio, station, people, audio and weapons. Use zone=mark at two corners, then zone=on. Blocked
gizmo-access-pet = Pet
gizmo-access-hug = Hug

gizmo-net-map = Nets / checks
gizmo-net-line = Net { $id }
gizmo-contact-label = Label and Enter

gizmo-attach-board = Connect daughter gizmo
gizmo-detach-board = Remove daughter gizmo

gizmo-match-watch = Spectator. Cartridge record { $best }
gizmo-match-player = Player { $seat }. Cartridge record { $best }

gizmo-part-powerfeed = Power grid interface
gizmo-role-powerfeed = Power grid interface
gizmo-part-airfeed = Air alarm interface
gizmo-role-airfeed = Air alarm interface
gizmo-part-securityfeed = Security interface
gizmo-role-securityfeed = Security interface
gizmo-part-sciencefeed = Research interface
gizmo-role-sciencefeed = Research interface
gizmo-part-crewfeed = Crew manifest interface
gizmo-role-crewfeed = Crew manifest interface
gizmo-part-shiftclock = Station clock
gizmo-role-shiftclock = Station clock
gizmo-feed-linked = Now reading from { $source }.
gizmo-feed-denied = Access denied. Check your ID card and board permissions.

gizmo-schematic-size = The schematic file is full. Save the layout to a disk.

gizmo-guide-status = Connection
gizmo-guide-pins = Pins
gizmo-guide-parts = Board parts. Type help followed by a part name.
gizmo-guide-unknown = Part not found. Check the names on your board.
gizmo-guide-none = No available parts on the board.
gizmo-guide-alias = Use { $name } in your code.
gizmo-guide-commands = Commands and events
gizmo-guide-fields = Fields for read
gizmo-guide-feed = Hold the case and click the instrument with the required ID.
gizmo-guide-example = Example for this board
gizmo-guide-passive = Requires no separate command.
gizmo-guide-throw = The arm throws toward a target or forward. The puller throws forward.
gizmo-guide-throw-missing = Requires an arm or puller.
gizmo-guide-index = :help parts   :help button1   :help save   :help bench   :help siren   :help robots   :help multitool   :help radio   :help throw   :help editor   :help functions   :help events   :help ui   :help game   :help examples   :help errors
gizmo-guide-keys = Up, Down, PgUp, PgDn. Close with Esc or Q.

gizmo-reject-item = Decline item

gizmo-race-winner = { $robot } wins in { $time } s!

gizmo-guide-examples = Save your text first. An example loads a program and a panel. Only :flash writes to the board.
gizmo-guide-events = Specify an event after on. For sensors delta sets the change threshold and cooldown sets the delay in seconds.
gizmo-guide-functions = Arguments appear in parentheses. An ellipsis indicates an operation-specific argument list.
gizmo-guide-ui =
    GizmoUI
    Power the display and connect its signal pin to the processor. Flash the layout, then use the case in hand or select Open controls from its context menu. Only a wall display shows GizmoUI in the world.
    Look up a tag or attribute with :help ui slider or :help GizmoUI tiles.
    :ui   :preview   :board   :make   :flash
    screen page row column grid table scroll when
    style heading text icon lamp readout progress meter chart log
    button switch input slider select number stepper tabs list dpad keypad
    id value options name min max step equals unit lines
    theme color background size align gap cols weights height
    mode wall tiles glow marquee mount network limits
    :example dispatch   :example batch   :example pilot
    :example remote   :example video   :example pda
    Mount with the display in hand by clicking a wall. Remove with a wrench.
    Volume 9 covers all tags and example panels. Use :example air to load the program and layout.
gizmo-guide-game = Use :game, add handlers, compile and run with :run. Use :flashcart to write the cartridge.
gizmo-guide-errors = Check the target, distance, free hand and selected compartment.
gizmo-guide-access = Check your ID, access and power. Check the event condition after a timeout.

gizmo-example-locked = Unlock the board first.
gizmo-example-busy = Save both buffers. Use :example! name to replace code and layout.

gizmo-editor-rewrite = Cannot edit. Check the name, collisions and program limits.

gizmo-preview-scheme = Preview and compare
gizmo-preview-cost = Parts cost
gizmo-preview-resources = Pins { $pins }, copper { $copper }
gizmo-preview-missing = No price for { $n } parts
gizmo-preview-diff = Changes from current board
gizmo-preview-traces = Traces +{ $add } / -{ $del }
gizmo-preview-vias = Vias +{ $add } / -{ $del }

gizmo-pda-prompt = Command for the gizmo. Up to 96 characters.

gizmo-dock-check = Run robot diagnostics
gizmo-dock-unload = Unload cargo
gizmo-dock-flash = Copy firmware from the board in hand
gizmo-dock-swap = Replace robot board

gizmo-part-siren = rotating beacon module

gizmo-guide-save =
    Use GizmoHUB or :hub. In the shell, enter hub. Sign in to your SS14 account. The server may also require a linked Discord account and time in Science jobs.
    You can assemble, program, flash and play without HUB access.
    Open Mine, create a private repository and enter a file name. Save below the preview.
    :w lamp opens the save dialog with the name lamp. Confirm the repository. Use :board for code, :ui for markup or :game for a game.
    Copy inserted board stores its layout, firmware, blocks and panel. Flash your changes first.
    Explore lists public projects. Top ranks by likes. A fork copies the latest files into a private repository.
    Pick a file and version. Check the preview and confirm replacement of your draft. Publishing a repository makes the full file history visible to HUB members.
    Publishing exposes all retained versions. Open games and maps in Pixel, schematics at a bench. See :help nuggets.
    Community contains work selected by admins. Open Learn or type :learn for built-in examples.
    In Stations choose a map, department and GPS slot. Copy the command into an event.

gizmo-guide-nuggets =
    Write a standalone function without event handlers.
    function bonus(n)
      return n * 2
    end
    Open :hub, create a project, choose Add file, enter points and select To Nuggets.
    Review all file versions before publishing via Manage.
    In another project open :nuggets, pick an author and version and click pull. The editor stays unchanged.
    Put include points at the top of your code. Call score = bonus(5) from an event.
    Use include points v3 for an exact version. Bundled functions count toward the code limit.
    On a different terminal open HUB or type libs in sh. Use drop points to remove your copy.

gizmo-guide-git =
    Use sh commands. Quote names containing spaces.
    init rover   Create a private repository. Use use rover to select an existing one.
    add main   Stage the current text as main. Repeat add after editing.
    add ui panel   Stage the open layout. Use add lib points for functions or add game race for games.
    status   List staged files. reset clears the list and keeps your draft.
    push   Save all staged files together. Use push! for public projects.
    pull code main   Load from the selected project. Use pull! code main to replace a draft.
    pull Astra/math points v3   Get a library. Type include points in your code.
    libs   Refresh installed libraries. See :help nuggets.
    Edit the description in the project view. Readers can file issues. The owner sets their status.

gizmo-guide-bench =
    Desolder a part to free space and return to routing. A mint stripe identifies soldered parts.
    Open GizmoHUB at the bench. Select a repository and save the schematic.
    Insert a suitable blank. Pick a schematic or board version. Review the traces, load the design and confirm the layout before soldering.
    Preview works without a blank. You still need materials, solder and parts for each copy.

gizmo-guide-siren =
    Beacon module   +  -  s
    Works on eight robot and drone chassis, scanner gate, cargo cart and alarm. Other cases cannot start the lights or sound.
    siren("medical","security",6)   medical lights with the security helmet sound for 6 seconds
    Lights   medical, security, amber. Sound   medical, security, silent.
    siren("amber","silent",5)   lights only
    Enter sirenlight=security and sirensound=medical separately with a multitool. Use siren(1) for these settings and a six second duration.
    siren("off") stops immediately. Duration is 1 to 10 seconds. Wait 3 seconds after stopping.
    Read light and sound for current modes. volume=0, deny=audio or a busy audio channel can leave lights running silently.
    Button and panel example   :help beacon-demo
    Only the near lamp is visible from the side. Colours swap at the back. The gate, cart and alarm use one view.

gizmo-guide-robots =
    Chassis and patient transport
    On a medic chassis write motor1 "seat" "bed" reclines even an empty seat. Use "chair" to sit up or "auto" to restore automatic operation.
    Critical or dead passengers always lie flat. read(motor1, "seat") returns the mode. Read occupied for a rider and reclined for the actual position.
    Install a motor to move. Drones fly. Insert an ID for doors. The arm holds one item.
    On a medic select a critical or dead patient. The arm supports strap() and unstrap().
    The hat hides while occupied. The seat folds flat across the chassis for critical or dead patients and rises when they recover.
    See help arm1, help dock, help eyes and help siren.

gizmo-guide-multitool =
    Enter one setting at a time in the multitool menu
    volume=35 caps volume. Zero mutes the device.
    deny=arm,weapons blocks the arm and weapons. allow=arm restores the arm.
    Other restrictions   move, station, people, audio, radio.
    sirenlight=amber and sirensound=silent set the defaults for siren(1).
    Use zone=mark at two opposite corners, then zone=on. Use zone=off to disable the boundary.
    For firmware updates see help network.

gizmo-guide-radio =
    Radio and acknowledgements
    On the receiver set write wifi1 "address" "dock". On the sender set write wifi1 "to" "dock", then send wifi1 "check".
    Broadcast recipients rotate. Under load some messages are skipped.
    Read delivered and skipped for the last send. For important actions wait for a reply with a timeout.
    network("flash","dock") requires a server, same operator and channel, and compatible board. On the receiver use firmware=name for 30 seconds or firmware=off to cancel.

gizmo-guide-editing =
    Files   :hub   :nuggets   :help git   :version 1   :errors
    Modes   :board   :ui   :game   :preview   :make   :flash   :flashcart
    Examples   :example   :example air   :example! air replaces the draft
    Hints   :help save   :help bench   :help multitool   :help siren

gizmo-guide-alarm =
    alarm(1) starts the built-in wall alarm. alarm(0) stops it. To select light and sound separately install the beacon module and see help siren.

gizmo-guide-photo =
    picture() stores icons and positions for up to 12 visible objects on the board. View the image on the scope. Read last for the caption. The next picture replaces it. Use picture("clear") to erase it.

gizmo-guide-eyes =
    eyes("blink") blinks once. eyes("off") restores the stock visor. Try emote("wave") and paint("number",42).

gizmo-guide-dock =
    dock(1,"unload") docks at low charge. dock("now","unload") docks immediately. Tools stay in their holder. The robot resumes its route if the target is still available.

gizmo-guide-arm =
    Select a knife and use grab arm1. Select bread and use apply arm1. Substitute your arm name. Select a target and use throw arm1 to throw the held item.

gizmo-guide-watchdog =
    Refresh the watchdog before 15 seconds pass. listen("backup") permits rollback to a saved safe version.

gizmo-guide-note =
    Sounds   ding, beep, boop, chime, click. Duration is 0.05 to 2 seconds. The volume setting caps loudness.

gizmo-guide-gps =
    GPS routes by coordinates
    write gps1 "grid:1" vector(12.5, 5.5) stores waypoint 1 on the current grid. It moves with the station.
    write gps1 "map:2" vector(40, -7) stores waypoint 2 at a fixed map position.
    Use slots 1 to 16 and coordinates from -8192 to 8192. Check read(gps1, "result") after writing.
    read(gps1, "exists:1") checks the slot. Use grid:1 or map:1 for a vector, gridx:1, gridy:1, x:1 or y:1 for one coordinate.
    For a single trip use write gps1 "select" 1 followed by drive motor1 beacon.
    drive motor1 patrol visits waypoints in order and skips unreachable stops. Edit them in transit. write gps1 "clear" 2 deletes waypoint 2.
gizmo-guide-seat =
    On a medic chassis write motor1 "seat" "bed" reclines even an empty seat. Use "chair" to sit up or "auto" to restore automatic operation.
    Critical or dead passengers always lie flat. read(motor1, "seat") returns the mode. Read occupied for a rider and reclined for the actual position.
gizmo-guide-motion =
    Pass an object, a position vector, or a direction and distance. Try move("forward",1).
    move(vector(x, y)) works within 15 tiles. Use GPS for longer trips. See :help gps.

gizmo-guide-machine =
    Use recipes, materials, queue or jobs for a lathe. Mail supports destinations, address, recipient, mail and forward. Disposal units expose pressure, count, ready. Subscribe with machine("watch").

gizmo-guide-station =
    Use station("watch") or station("unwatch"). Select a door, then call station("cycle","in",otherDoor,vent). Read cycleState or stop with cancelCycle.

gizmo-save-storage-failed = Changes are in memory. The server could not write the files. Try saving again.

gizmo-guide-ui-unknown = Unknown GizmoUI topic. Choose a name below.

gizmo-guide-ui-screen =
    screen   Root screen
    One root per file. Children stack vertically. Groups control layout. Screen attributes control the theme, viewers and wall output.
    <screen theme="medical" gap="6">
      <text>OK</text>
    </screen>
    :help ui theme   :help ui mode   :help ui wall   :help ui tiles

gizmo-guide-ui-page =
    page   Page
    Place directly in screen. The first page opens first. Items outside pages stay visible. In on click use ok = page("main"). Success returns 1.
    <page id="main"><text>OK</text></page>
    :help ui mode   :help ui id

gizmo-guide-ui-row =
    row   Row
    Places children left to right. Add two columns for two cards. Set gap on the row to change the space between them.
    <row gap="6"><text>A</text><text>B</text></row>
    :help ui column   :help ui gap

gizmo-guide-ui-column =
    column   Column
    Stacks children vertically. Inside a row it forms one column. The background groups a label and reading. Set text colors separately.
    <column background="blue">
      <text>O2</text>
      <text value="{ "{" }oxygen{ "}" }"/>
    </column>
    :help ui row   :help ui background

gizmo-guide-ui-table =
    table   Table
    Use rows of 1 to 8 cells with equal cell counts and no row background or weights. Columns align. Other groups keep their individual rows.
    <table><row><text>A</text><text>B</text></row></table>
    :help ui row   :help ui gap

gizmo-guide-ui-scroll =
    scroll   Long list
    Scrolls a tall group independently. Keep permanent buttons outside scroll.
    <scroll height="96"><text>A</text><text>B</text></scroll>
    :help ui height   :help ui gap

gizmo-guide-ui-style =
    style   Named style
    Declare before use and close with />. Set size, color, align, gap and background. A style attribute selects one preset. Explicit attributes always win. Children do not inherit the style.
    <style id="big" size="24" color="gold"/>
    <text style="big">O2</text>
    :help ui size   :help ui color   :help ui background

gizmo-guide-ui-heading =
    heading   Heading
    Shows a caption or bound value. The default size matches text. The first heading or static label supplies the wall title.
    <heading size="22" align="center">O2</heading>
    :help ui text   :help ui size   :help ui wall

gizmo-guide-ui-text =
    text   Label
    Put a fixed caption between tags. Use value for a reading. Append the unit in the program or add a second label next to it.
    <text color="gold" value="{ "{" }count{ "}" }"/>
    :help ui value   :help ui align

gizmo-guide-ui-icon =
    icon   Icon
    Use name. Set color and alignment as needed. The wall uses the first icon. The client font sets the symbol size.
    <icon name="heart" color="red"/>
    :help ui name   :help ui color

gizmo-guide-ui-progress =
    progress   Progress bar
    Shows the fraction from zero to max. With used = 6 the bar fills to 60%. Values are clamped. Non-numeric text gives an empty bar in the window.
    <progress value="{ "{" }used{ "}" }" max="10" color="gold"/>
    :help ui max   :help ui meter

gizmo-guide-ui-meter =
    meter   Meter
    Works like progress. Supply a number without a percent sign. Add a text element with the same binding to show the exact reading.
    <meter value="{ "{" }charge{ "}" }" max="100" color="green"/>
    :help ui progress   :help ui value

gizmo-guide-ui-chart =
    chart   History
    Shows a bar and the last 48 samples. A sample is added on a view update. Rebuilding the page resets the history. It is local to the window.
    <chart value="{ "{" }level{ "}" }" max="100" color="blue"/>
    :help ui max   :help ui progress

gizmo-guide-ui-button =
    button   Button
    A press runs on click "go". The input() result is "1". Bind the caption with value. The id stays the same when the caption changes.
    <button id="go" color="green">OK</button>
    :help ui id   :help ui value

gizmo-guide-ui-switch =
    switch   Toggle
    In on click "lamp" save lit = input(). "1" means on and "0" off. Bind value to restore the state. The caption stays fixed.
    <switch id="lamp" value="{ "{" }lit{ "}" }">LED</switch>
    :help ui value   :help ui button

gizmo-guide-ui-input =
    input   Input field
    Type up to 80 characters and press Enter. In on click "note" save message = input(). The field id is its hint. Display the saved text with a label.
    <input id="note"/>
    :help ui id   :help ui text

gizmo-guide-ui-slider =
    slider   Slider
    Sends a rounded integer from 0 to max as text. Use level = num(input()) in on click "setpoint". Show the accepted value nearby. The slider does not read value.
    <slider id="setpoint" max="10"/>
    :help ui max   :help ui input

gizmo-guide-ui-select =
    select   Choice list
    In on click "where" save the selected text with dest = input(). Initialize the variable in on start. Opening the list does not submit a choice.
    <select id="where" options="Bar|Med|Cargo"/>
    :help ui options   :help ui input

gizmo-guide-ui-id =
    id   Element ID
    Required for styles, pages and controls. Start with a lowercase ASCII letter, then use lowercase letters, digits or _. Maximum 24 characters. Control IDs must be unique across pages.
    <button id="bay_2">OK</button>
    :help ui button   :help ui page

gizmo-guide-ui-value =
    value   Binding
    Use one name in braces. The window reads count. An explicit field set by ok = screen("count", 6) takes precedence. Used by text, heading, button, switch, progress, meter, chart, when, stepper, tabs, list, lamp, readout and log. Compute expressions in the program.
    <text value="{ "{" }count{ "}" }"/>
    :help ui text   :help ui switch

gizmo-guide-ui-max =
    max   Upper limit
    Integer from 1 to 1000000, default 100. Limits slider, number and stepper. Scales progress, meter and chart without changing the source variable.
    <meter value="{ "{" }used{ "}" }" max="10"/>
    :help ui slider   :help ui chart

gizmo-guide-ui-options =
    options   List entries
    Up to 10 choices separated by |. The entire attribute has room for 96 characters. Keep each choice within 80 for submission. Spaces around items are significant.
    <select id="side" options="A|B|C"/>
    :help ui select

gizmo-guide-ui-name =
    name   Icon names
    Only for icon. Choose ok, alert, power, robot, lock, heart or arrow. Use lowercase.
    <icon name="power"/>
    :help ui icon

gizmo-guide-ui-theme =
    theme   Theme
    The default station accent is mint. medical uses sky blue, mono white, engineering and industrial gold. Override individual labels with color.
    The skin setting styles the open window. Choose orbit, foundry or phosphor. The theme setting still controls the wall sign.
    <screen theme="medical" skin="orbit">
      <sprite source="GizmoRobotWalker" height="128"/>
      <meter value="{ "{" }charge{ "}" }"/>
    </screen>
    Set the sprite height from 64 to 192. Groups with a black background use the panel surface and buttons with color="green" use the accent.
    :help ui color   :help ui background

gizmo-guide-ui-color =
    color   Foreground
    Text, icons and bars support white, green, red, blue and gold. Only green highlights buttons and switches. Use background for groups.
    <text color="gold">O2</text>
    :help ui theme   :help ui background

gizmo-guide-ui-size =
    size   Font size
    Choose an integer from 10 to 32 for text and heading. Default 14. Does not resize buttons or wall lettering.
    <text size="24">12</text>
    :help ui heading   :help ui align

gizmo-guide-ui-align =
    align   Alignment
    For text, heading and icon. Use left, center or right. Default left. Aligns content inside its area without reordering columns.
    <text align="right">42</text>
    :help ui row   :help ui text

gizmo-guide-ui-gap =
    gap   Spacing
    From 0 to 24, default 8. Set on the parent. Controls horizontal spacing in a row and vertical spacing in other groups. It adds no outer margin.
    <row gap="12"><text>A</text><text>B</text></row>
    :help ui row   :help ui column

gizmo-guide-ui-background =
    background   Background
    Colors a row or column. Can be stored in a style. On screen this sets the wall background. Use black, blue, green, gold or red. Groups have no colored surface by default.
    <column background="blue"><text>OK</text></column>
    :help ui style   :help ui wall

gizmo-guide-ui-mode =
    mode   Viewer mode
    The default shared mode shares the page. In personal each viewer turns pages independently but shares data. exclusive admits one operator. In observe the first controls and the rest watch. Up to 8 viewers.
    <screen mode="personal"><text>OK</text></screen>
    :help ui page   :help ui wall

gizmo-guide-led =
    The wall display has an LED in its bottom frame. The main board controls one shared LED on a tiled screen.
    ok = led("green")   Turn the LED green. Use red, green, blue, amber, yellow, white or #RRGGBB.
    ok = led(1)   White light. Use led(0) to switch it off and led("auto") to restore the theme color.
    With wall="off" the LED works independently while window content stays hidden.
    Returns 1 on success and 0 for an invalid color or an unsupported device.

gizmo-guide-ui-wall =
    wall   Wall output
    Defaults to on. Wall output requires shared. With off the window remains available. The wall shows a heading, main reading, detail, icon and bar. Use controls in the window.
    <screen mode="shared" wall="on">
      <heading>O2</heading>
      <text value="{ "{" }oxygen{ "}" }"/>
    </screen>
    :help ui tiles   :help ui glow   :help ui marquee   :help led

gizmo-guide-ui-tiles =
    tiles   Tile size
    The default size is 1x1. Also accepts 2x1, 1x2, 2x2, 3x2 and 4x2. Mount adjacent panels. With north up, put a board in the top left and leave the rest empty. The display adapts to your view and keeps text upright as you rotate the camera. An incomplete array falls back to one tile.
    <screen tiles="2x1"><text>OK</text></screen>
    :help ui wall   :help ui mount

gizmo-guide-ui-glow =
    glow   Glow
    Controls the glow of the wall image. Default on. Set off to disable. The board still needs power.
    <screen glow="off"><text>OK</text></screen>
    :help ui wall

gizmo-guide-ui-marquee =
    marquee   Marquee
    Defaults to off. Use on for long scrolling text on the wall. Text in the window stays still.
    <screen marquee="on"><text>OK</text></screen>
    :help ui wall   :help ui tiles

gizmo-guide-ui-grid =
    grid   Grid
    Fills columns from left to right, then starts the next row. Put a group inside a cell to combine items.
    <grid cols="2"><text>A</text><text>B</text></grid>
    :help ui cols   :help ui gap

gizmo-guide-ui-when =
    when   Condition
    Shows children while value matches equals. The server checks all parent conditions on input. Hidden content is not private.
    <when value="{ "{" }alarm{ "}" }" equals="fire">
      <text color="red">SOS</text>
    </when>
    :help ui equals   :help ui value

gizmo-guide-ui-number =
    number   Number input
    Enter an integer between min and max and press Enter. In on click "temp" use t = num(input()). Fractions and out-of-range values are rejected.
    <number id="temp" min="-20" max="60"/>
    :help ui min   :help ui max

gizmo-guide-ui-stepper =
    stepper   Stepper
    Minus and plus adjust by step from min. In on click "set" save rate = num(input()) to share the new value with viewers.
    <stepper id="set" value="{ "{" }rate{ "}" }" max="60" step="5"/>
    :help ui min   :help ui max   :help ui step

gizmo-guide-ui-pilot =
    pilot   Keyboard and mouse
    <pilot id="drive" mode="robot" access="owner"/>
    Connect Wi-Fi to both devices and touch your motorized robot with the controller.
    Click to drive with WASD, turn with the mouse and press Esc to release.
    on click "drive" receives w:down, w:up and aim:90 through input(). Angles are counterclockwise from east.
    Keys include w a s d space e q f 1 2 3 4 mouse1 mouse2. The default mode="keys" only sends events.
    :example remote
gizmo-guide-ui-camera =
    camera   Robot video
    <camera/> shows a live feed. Shared wall screens also display it in the world.
    Touch the robot with a controller, then touch the display. Each device requires Wi-Fi.
    Wi-Fi reaches 10 tiles. A grid server extends video range to 15 tiles.
    Use <camera access="owner"/> for private viewing or wall="off" on screen to disable world output.
    :example video
gizmo-guide-ui-pda =
    PDA   Custom applications
    Connect a PDA link and save a program with GizmoUI.
    Touch your device with the PDA. Open Gizmos on the PDA in your hand or ID slot.
    Your apps within 10 tiles are listed by screen title.
    :example pda
gizmo-guide-ui-dpad =
    dpad   Direction pad
    Each press sends one of up, left, stop, right, down. Read input() in on click "drive". The program handles movement or sends the order.
    <dpad id="drive"/>
    :help ui network

gizmo-guide-ui-keypad =
    keypad   Keypad
    Each on click "key" sends one digit, clear for C or enter for OK. Build the number and limit its length in code. Do not enter secrets.
    <keypad id="key"/>
    :help ui number   :help ui input

gizmo-guide-ui-tabs =
    tabs   Mode tabs
    Provide 2 to 6 distinct options. In on click "pick" save mode = input(). The active option is disabled. Change the content with when or page().
    <tabs id="pick" options="A|B" value="{ "{" }mode{ "}" }"/>
    :help ui options   :help ui when

gizmo-guide-ui-list =
    list   Dynamic list
    Set jobs = "A|B|C". The first eight distinct nonempty trimmed entries become buttons. Read input() in on click "job". The server checks the current list.
    <list id="job" value="{ "{" }jobs{ "}" }"/>
    :help ui value   :help ui select

gizmo-guide-ui-lamp =
    lamp   Status lamp
    A match lights the colored dot. Otherwise a gray ring appears. Put a caption between tags. On the wall the caption has a plus or minus sign.
    <lamp value="{ "{" }power{ "}" }" color="green">AC</lamp>
    :help ui equals   :help ui color

gizmo-guide-ui-readout =
    readout   Reading with unit
    Adds a space and unit after a value. The same number can feed a bar. Round the number in code.
    <readout value="{ "{" }pressure{ "}" }" unit="kPa" size="22"/>
    :help ui unit   :help ui value

gizmo-guide-ui-log =
    log   Change log
    Keeps recent changes in the open window. Skips empty values and consecutive repeats. History resets on page changes or close. Changes between refreshes may be missed.
    <log value="{ "{" }entry{ "}" }" lines="4"/>
    :help ui lines   :help ui value

gizmo-guide-ui-cols =
    cols   Column count
    Use 1 to 6 columns in grid. Default 2. For aligned columns you can also use a table of matching rows.
    <grid cols="3"><text>1</text></grid>
    :help ui grid   :help ui table

gizmo-guide-ui-weights =
    weights   Row weights
    One integer per row child separated by commas. Up to 8 values between 1 and 12. With 2,1 the first child gets twice the space when available.
    <row weights="2,1"><text>A</text><text>B</text></row>
    :help ui row

gizmo-guide-ui-height =
    height   Scroll height
    The scroll viewport height ranges from 48 to 480. Default 160. The rest of the panel stays in place while the list scrolls.
    <scroll height="120"><text>A</text></scroll>
    :help ui scroll

gizmo-guide-ui-lines =
    lines   Log depth
    Keep 2 to 12 entries in log. Default 5. The oldest entry leaves first.
    <log lines="6" value="{ "{" }entry{ "}" }"/>
    :help ui log

gizmo-guide-ui-min =
    min   Lower limit
    For number and stepper the default min is 0. Use an integer between -1000000 and 1000000 strictly below max.
    <number id="n" min="-5" max="5"/>
    :help ui max   :help ui step

gizmo-guide-ui-step =
    step   Increment
    Use 1 to 1000000 up to the difference between max and min. Default 1. This example allows only 1, 4 and 7.
    <stepper id="n" min="1" step="3" max="9"/>
    :help ui stepper

gizmo-guide-ui-equals =
    equals   Comparison
    For when and lamp a case-sensitive match with a nonempty string. Default "1".
    <when value="{ "{" }status{ "}" }" equals="ok"><text>OK</text></when>
    :help ui when   :help ui lamp

gizmo-guide-ui-unit =
    unit   Unit
    Only for readout. Use up to 12 characters. A space before the unit is automatic. Omit unit for a plain value.
    <readout value="{ "{" }level{ "}" }" unit="%"/>
    :help ui readout

gizmo-guide-ui-mount =
    mount   Mounting
    Hold the display and click an empty wall section. Remove it with a wrench. Place a multi-tile board at top left.
    :help ui wall   :help ui tiles

gizmo-guide-ui-limits =
    limits   Limits
    Layout up to 24000 characters. Nodes, labels and controls up to 128, 64 and 64 or 192, 96 and 80 with graphics. Depth 8, pages 16. Captions and bound values up to 96 characters. Input up to 80. Leave 0.15 seconds between presses.
    :help ui id   :help ui value

gizmo-guide-ui-network =
    network   Networking
    Connect wifi1 on both boards. Set the same channel, different address fields and the destination to. Receive with on signal wifi1. Range 10 tiles or the whole grid with a powered anchored server. An address does not verify permissions.
    :help ui mount

lathe-category-gizmo-boards = Boards
lathe-category-gizmo-cases = Cases
lathe-category-gizmo-chassis = Chassis
lathe-category-gizmo-tools = Tools
lathe-category-gizmo-processors = Processors
lathe-category-gizmo-power = Power
lathe-category-gizmo-sensors = Sensors
lathe-category-gizmo-scanners = Scanners
lathe-category-gizmo-navigation = Navigation
lathe-category-gizmo-logic = Logic
lathe-category-gizmo-memory = Storage
lathe-category-gizmo-radio = Communications
lathe-category-gizmo-station = Station
lathe-category-gizmo-controls = Controls
lathe-category-gizmo-media = Light and sound
lathe-category-gizmo-drives = Mechanisms
lathe-category-gizmo-cargo = Cargo
lathe-category-gizmo-weapons = Weapons

gizmo-part-injector = autoinjector
gizmo-role-injector = autoinjector
ent-GizmoPartInjector = autoinjector module
    .desc = Delivers a programmed dose of the mixture in the board's reservoir.
ent-GizmoInjectorReservoir = gizmo autoinjector reservoir
gizmo-injector-level = Autoinjector reservoir holds { $amount } of { $capacity } units.
gizmo-injector-access = Only the operator or the person servicing the case can fill it. Check the lock and wiring.
gizmo-injector-source = Use an open container with reagents.
gizmo-injector-drain = Drain a dose from the autoinjector
gizmo-injector-prick = { CAPITALIZE($device) } injects you.
gizmo-guide-injector =
    Autoinjector   +  -  s
    Connect power and wire s to the processor. Use an open beaker on the case to transfer one measure.
    To drain a measure, hold a beaker and use the case menu. Filling and draining require operator or service access.
    All injectors on a board share a 30 unit reservoir and a 2 second cooldown. Moving the board preserves the mixture.
    Unlock restricted modules before flashing. Select a person, an animal or an item that accepts injections. The people restriction on the case blocks injections into creatures.
    out injector1 5   inject the nearby selected target once. Use 0.1 to 15 units with up to two decimals. The dose must fit in full.
    on press button1
      target holder
      out injector1 5
    end
    write injector1 "target" "seat"   passenger only. An empty seat cancels the injection.
    Use holder for the carrier or selected to follow the target command.
    read(injector1,"volume")   remaining units. capacity gives the tank size and reagents lists up to eight components.
    result is 1 on success. last gives the delivered dose. status reports the outcome.
    idle, ok, empty, dose, cooldown, no_target, range, denied, blocked.

gizmo-guide-ui-access =
    access   Permissions
    Use owner, passenger or an access ID. Child controls inherit this rule. The server checks each press. Use personal mode for input.
    <row access="Engineering"><button id="fix">Service</button></row>

gizmo-guide-ui-verb =
    verb   Context menu action
    Put it inside when to check a condition. Selecting the action triggers on click "status".
    <verb id="status" icon="display">Check</verb>

gizmo-guide-ui-action =
    action   Quick action
    Quick actions appear while holding the device or riding it. Handle presses with on click.
    <action id="brake" icon="motor" access="passenger">Stop</action>

gizmo-guide-ui-inspect =
    inspect   Examination
    Show a hint or a reading with units when examining the device. Update the value in your program.
    <inspect value="{ "{" }level{ "}" }" unit="%">Charge</inspect>

gizmo-guide-ui-component =
    component   Reusable controls
    Insert a template with use. The prefix replaces $id and the caption replaces $label. Templates cannot nest.
    <component id="key"><button id="$id">$label</button></component>
    <use component="key" prefix="go" label="Go"/>

gizmo-guide-ui-sprite =
    sprite   Item image
    Specify a prototype ID or an available slot. Use slot to transfer items.
    <sprite source="Wrench"/>

gizmo-guide-ui-portrait =
    portrait   Portrait
    Choose self for the user, passenger for the rider or target for the visible target.
    <portrait source="self"/>

gizmo-guide-ui-map =
    map   Map
    Drag to pan. A click supplies local x,y coordinates through input(). Use 3,2|5,7 for two markers.
    <map id="where" value="{ "{" }points{ "}" }"/>

gizmo-guide-ui-drag =
    drag   Drag and drop
    Move a drag control onto a drop target. Read the source ID with input() in on click "dst".
    <drag id="src">Key</drag><drop id="dst" options="src">Target</drop>

gizmo-guide-ui-dialog =
    dialog   Dialog
    Use options to offer a choice. Omit options for text input. Cancelling sets input("cancelled") to 1.
    <dialog id="pick" options="A|B">Select a sector</dialog>

gizmo-guide-ui-palette =
    palette   Colour picker
    Preview locally. Confirm to read a #RRGGBB colour with input().
    <palette id="tone" value="{ "{" }tint{ "}" }"/>

gizmo-guide-ui-slot =
    slot   Item slot
    Click to transfer an item between your hand and gizmo_in, gizmo_out, gizmo_aux or gizmo_disk. Safes support bay1 through bay8.
    <slot id="inlet" source="gizmo_in">Transfer</slot>

gizmo-guide-ui-ledger =
    ledger   Tool log
    Shows your own loans and returns. The board installer and quartermaster see the full log. Try :example locker.
    <ledger/>

gizmo-guide-ui-notice =
    notice   Message
    Appears when the value changes. To reply to one user, call screen("msg", text, "personal") in on click.
    <notice value="{ "{" }msg{ "}" }"/>

gizmo-guide-ui-effect =
    effect   Animation
    Use blink to flash, fade to appear gradually or smooth for a gradual change in a reading.
    <progress value="{ "{" }qty{ "}" }" max="100" effect="smooth"/>

gizmo-guide-ui-tip =
    tip   Hint and confirmation
    Use tip for a hint. Set confirm on a button or slot to require a second click.
    <button id="halt" tip="Stop the motor" confirm="Confirm">Stop</button>
