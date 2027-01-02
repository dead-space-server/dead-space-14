# Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

gizmo-wiki-part-bat =
    Powers the board.
    Wire + and − to the corresponding pins of each powered part.
gizmo-wiki-part-cpu =
    Runs the board program and handles signals.
    Connect power and route signal wires to io1 through io5. Use :flash to write the program.
gizmo-wiki-part-mini =
    Runs a small circuit on a compact board.
    Connect power and up to two signal lines, for example a button and an LED.
gizmo-wiki-part-pro =
    Increases the execution budget.
    Replace the standard CPU to allow up to 7500 operations per cycle.
gizmo-wiki-part-eco =
    Reduces drive power use.
    Install this processor to cut the motor's energy cost by 35%.
gizmo-wiki-part-multi =
    Provides more independent signal connections.
    Replace the standard processor and route signals to its eight pins.
gizmo-wiki-part-math =
    Accelerates numeric operations.
    Add it alongside the processor for 1000 extra operations per cycle and cheaper math calls.
gizmo-wiki-part-gfx =
    Refreshes wall panels faster and supports larger layouts.
    Connect it to the board to allow 192 nodes, 96 labels and 80 controls.
gizmo-wiki-part-button =
    Signals a button press.
    Connect + and s. Use on press for a single action or in() to check the current level.
gizmo-wiki-part-sensor =
    Detects living creatures nearby.
    Handle on sense and read count to check how many are nearby.
gizmo-wiki-part-mic =
    Detects nearby speech.
    Handle on hear. Check operator and passenger to identify the source.
gizmo-wiki-part-light =
    Lights up the case.
    Send 1 with out to switch it on or 0 to switch it off. Adjust color and brightness separately.
gizmo-wiki-part-speaker =
    Speaks a line or plays a beep.
    Use say for speech and beep for a short signal.
gizmo-wiki-part-display =
    Shows a message and opens a GizmoUI window.
    Wire power and s. Set text with show. Write a layout with :ui and press E to open it. This part only renders the panel in a window.
gizmo-wiki-part-motor =
    Drives a robot chassis.
    Install the board in a robot. Use drive to set a mode or move() to give a destination. Read arrived to check progress.
gizmo-wiki-part-shock =
    Shocks the holder or a nearby target.
    Responds to an output signal. Standard safety protocols block the discharge.
gizmo-wiki-part-heat =
    Heats the device.
    The processor controls heating. Safety protocols block activation.
gizmo-wiki-part-flash =
    Produces a blinding flash.
    Responds to the board's output. Standard safety protocols block the flash.
gizmo-wiki-part-charge =
    Destroys the device when triggered.
    Check armed, ready and cooldown. Safety protocols apply.
gizmo-wiki-part-gps =
    Reports coordinates and stores waypoints.
    Read x and y for map coordinates or gridx and gridy for the station grid. Use beacon() to save a waypoint.
gizmo-wiki-part-health =
    Checks the selected creature's condition.
    Check present first. Read temp, blood and bleeding for individual readings.
gizmo-wiki-part-atmos =
    Measures the gas around the device.
    Read pressure, temperature or a gas such as oxygen, nitrogen, co2 or plasma.
gizmo-wiki-part-chem =
    Analyzes a liquid container.
    Select the container. Read list for its contents, temp for temperature and capacity for volume limits.
gizmo-wiki-part-mat =
    Identifies materials in an item.
    Select the item, check present and pass the material name to read().
gizmo-wiki-part-species =
    Identifies a creature's species.
    Select a living target and read name.
gizmo-wiki-part-id =
    Reads an ID card.
    Request name, job or a permission such as access:Engineering. Use access() for a panel user.
gizmo-wiki-part-dir =
    Locates the target relative to the device.
    Check present and read distance and relative.
gizmo-wiki-part-eye =
    Detects visible creatures and items.
    Find objects with scan(), pick one with select() and read its properties.
gizmo-wiki-part-radio =
    Sends signals to devices on the same map.
    Tune both boards to the same frequency. Receive messages with on signal and check sender.
gizmo-wiki-part-wifi =
    Links devices by address and carries commands and data.
    Set a common channel, unique addresses and a recipient in to. Range is 10 tiles. A working server extends coverage to its grid. Touch a controller to a device to pair it.
gizmo-wiki-part-kb =
    Requests text from a user.
    Activate the device and type a line. Handle on type and check status.
gizmo-wiki-part-link =
    Links the board to station buttons, doors and signalers.
    Pair the hardware with a multitool. Handle on signal or send an output.
gizmo-wiki-part-laser =
    Marks a target with a red dot.
    Select the target and use point with the part name.
gizmo-wiki-part-snd =
    Plays built-in sounds.
    Pass a sound name to play or tone(). Use notify() for rate-limited alerts.
gizmo-wiki-part-rec =
    Stores the last phrase heard.
    Handle on hear and use play to repeat the recording.
gizmo-wiki-part-grab =
    Lets a robot pull an object or creature.
    Pick a nearby target. Start with pull and stop with release.
gizmo-wiki-part-cam =
    Streams the view from the device.
    For a remote or wall panel, connect Wi-Fi, pair the devices and add camera to the layout. Research monitors can also display the feed.
gizmo-wiki-part-mmi =
    Lets a brain control the robot.
    Fit the interface and insert an MMI. Call pilot() to check who controls the chassis.
gizmo-wiki-part-usb =
    Switches connected equipment on or off.
    Connect the machine, check name and broken and send 1 or 0 with out.
gizmo-wiki-part-mount =
    Reports the mounted weapon.
    Read name to check what is installed. The trigger reports readiness.
gizmo-wiki-part-trigger =
    Reports trigger readiness and receives the fire signal.
    Check ready and the safety state before requesting an action.
gizmo-wiki-part-ammo =
    Counts ammunition.
    Read count for loaded ammunition and spare for reserves. An output requests a reload.
gizmo-wiki-part-servo =
    Turns a mount.
    Send a compass direction with out and read direction to verify it.
gizmo-wiki-part-iff =
    Checks whether a target is friendly.
    Select the target and check friendly before acting.
gizmo-wiki-part-safety =
    Reports the mount's safety state.
    Check armed before acting. Board safety protocols still apply.
gizmo-wiki-part-fancharge =
    Produces a directional discharge.
    Use ready and cooldown to check its state. Safety protocols apply.
gizmo-wiki-part-lux =
    Measures nearby light.
    Read the intensity and compare it to a threshold to control a lamp.
gizmo-wiki-part-noise =
    Detects sounds and their direction.
    Read the level, then request kind and angle.
gizmo-wiki-part-accel =
    Measures speed, acceleration and impacts.
    Read acceleration, impact or thrown to detect changes in motion.
gizmo-wiki-part-gyro =
    Reports the case angle.
    Read angle before and after a turn to check orientation.
gizmo-wiki-part-rad =
    Measures radiation and accumulated exposure.
    Read the current level and request dose for the total.
gizmo-wiki-part-wet =
    Detects liquid on the floor.
    Check the volume and read list to identify the liquid.
gizmo-wiki-part-emp =
    Detects electromagnetic pulses.
    Read pulse strength and check count for the number of pulses.
gizmo-wiki-part-meter =
    Reports power consumption.
    Read charge and load. Compare charge with your return threshold.
gizmo-wiki-part-floorprobe =
    Identifies the floor under the device.
    Check space, grille and damage before moving.
gizmo-wiki-part-detector =
    Scans items carried through a gate.
    In on scan, read count or a category such as weapon or ammo.
gizmo-wiki-part-probe =
    Identifies a selected item.
    Read id, size, material or count for the corresponding property.
gizmo-wiki-part-pad =
    Detects an item touching the device.
    Read item and id in the event handler.
gizmo-wiki-part-range =
    Measures the distance to an obstacle.
    Aim the sensor and call read(range1). Maximum range is 8 tiles.
gizmo-wiki-part-diag =
    Reports damage and faults.
    Check broken, damage, charge and infected.
gizmo-wiki-part-plate =
    Detects occupants of its tile.
    Read the signal for occupancy and count for the number of objects.
gizmo-wiki-part-inventory =
    Lists stored items.
    Read list, capacity and free for the contents and available space.
gizmo-wiki-part-detect =
    Detects nearby occupants.
    Read count and then name and direction for a detected target.
gizmo-wiki-part-magnet =
    Pulls a steel item towards the case.
    Send 1 to attract one loose steel item within 1.5 tiles.
gizmo-wiki-part-arm =
    Handles items and tools.
    Select a reachable target, check busy and holding and read error after a failure.
gizmo-wiki-part-pump =
    Moves liquid between containers.
    Fit both containers and send a volume of 0.1 to 30. A partial transfer is possible.
gizmo-wiki-part-spray =
    Spills liquid on the tile in front.
    Fit an inlet container and request 0.1 to 10 units. Keep the front tile clear.
gizmo-wiki-part-dose =
    Transfers an exact amount of liquid.
    Request 0.1 to 30 units. The transfer is skipped if the source or destination cannot handle the entire dose.
gizmo-wiki-part-vacuum =
    Picks up a loose item.
    Send 1 to store one reachable item within 1.5 tiles. Leave space in the bin.
gizmo-wiki-part-piston =
    Pushes an item forward one tile.
    Place the item on the device tile and send 1 with a clear path ahead.
gizmo-wiki-part-lock =
    Locks a bin or a linked machine.
    Send 1 to lock or 0 to unlock. The operator needs access and must be near an external lock.
gizmo-wiki-part-relay =
    Switches a linked machine.
    Pair it with the case and send 1 for on or 0 for off.
gizmo-wiki-part-turn =
    Changes the direction of the case.
    Send a direction index from 0 to 3. The rangefinder, pusher and outlets use it.
gizmo-wiki-part-print =
    Prints text on paper.
    Put a sheet in the cargo bin and send text with out. The device releases the sheet.
gizmo-wiki-part-holo =
    Displays a message above the device.
    Send text with out at most once per second.
gizmo-wiki-part-scoop =
    Collects spilled liquid.
    Place the device over a puddle, insert an outlet container and request 0.1 to 30 units.
gizmo-wiki-part-fuse =
    Stops the device and switches off its light.
    Send 1 to trip the circuit and 0 to the same fuse to reset it.
gizmo-wiki-part-port =
    Controls the case intake.
    Send 1 to open or 0 to close it. Set filter to restrict incoming items.
gizmo-wiki-part-eject =
    Releases an item from the active bin.
    Unlock the bin, clear the front tile and send 1.
gizmo-wiki-part-sort =
    Releases a matching item from the bin.
    Send its prototype ID. Unlock the bin and clear the space in front.
gizmo-wiki-part-stock =
    Counts stored items.
    Read the total and compare it with capacity or request free.
gizmo-wiki-part-reader =
    Reads an item label.
    Read the code or select a marked item and call tag() to read a field.
gizmo-wiki-part-mark =
    Labels an item in the cargo bin.
    Store the item and send a code with out. Use a reader to check it.
gizmo-wiki-part-mem =
    Stores named values.
    Use write with a key and value. Pass the same key to read().
gizmo-wiki-part-ram =
    Adds working memory.
    Fit the part to gain 32 additional cells automatically.
gizmo-wiki-part-clock =
    Provides a time reference.
    Call schedule() for the second of the daily cycle or read shift for shift time.
gizmo-wiki-part-log =
    Records program messages.
    Send text or a value with out from the appropriate handler.
gizmo-wiki-part-drivecard =
    Stores data on a removable medium.
    Write a value under a key and read it back with the same key.
gizmo-wiki-part-osc =
    Sends periodic pulses.
    Set the period from 0.2 to 60 seconds with out. Send 0 to stop.
gizmo-wiki-part-mux =
    Chooses one of two inputs.
    A zero select signal passes A. A nonzero signal passes B.
gizmo-wiki-part-adc =
    Compares two signal levels.
    Connect a reading to A and a threshold to B. The output is 1 when A is at least B.
gizmo-wiki-part-gateand =
    Checks that both conditions hold.
    The output is 1 when A and B are both nonzero.
gizmo-wiki-part-gateor =
    Checks that at least one condition holds.
    The output is 1 when either A or B is nonzero.
gizmo-wiki-part-gatenot =
    Inverts an input.
    A zero signal on A gives 1. Any nonzero value gives 0.
gizmo-wiki-part-gatexor =
    Checks that the inputs differ in truth value.
    The output is 1 when exactly one input is active.
gizmo-wiki-part-gatenand =
    Turns off when both inputs are active.
    Two active inputs give 0. All other combinations give 1.
gizmo-wiki-part-flip =
    Stores a toggle state.
    A rising edge on A toggles the output. B resets it.
gizmo-wiki-part-countpulse =
    Counts rising edges.
    Each rising edge on A adds one up to 1000000. B resets the counter.
gizmo-wiki-part-delay =
    Delays a signal.
    Set the delay with out and connect the input and output to your circuit.
gizmo-wiki-part-doorctl =
    Controls a connected door.
    Link the door, check powered, bolted and welded, then use door to select a mode.
gizmo-wiki-part-belt =
    Controls a conveyor.
    Pass forward, reverse or stop to out.
gizmo-wiki-part-machine =
    Links the program to station equipment.
    Bind the machine and check ready and powered before calling machine().
gizmo-wiki-part-splitstack =
    Dispenses a portion of a stack.
    Send a whole number up to the stack count. Read issued and result to check the transfer.
gizmo-wiki-part-hud =
    Displays status text.
    Send text with out and set the color field to change the display color.
gizmo-wiki-part-bus =
    Transfers data over a peripheral line.
    Connect the line, send with wire() and handle on signal.
gizmo-wiki-part-pointer =
    Receives a target from the operator.
    Middle-click the target and use target pointed in the on point handler.
gizmo-wiki-part-com =
    Sends and receives station radio messages.
    Insert a key, check channels and pick a channel. Read sender and message for the last transmission.
gizmo-wiki-part-tts =
    Speaks in a robot voice.
    Use say as with a speaker. The selected preset determines the voice.
gizmo-wiki-part-charger =
    Allows charging at a cyborg station.
    Install it in the robot and park on the station. For a Gizmo dock, use dock().
gizmo-wiki-part-lidar =
    Counts clear tiles before an obstacle.
    Pass a direction to lidar(). Range is 8 tiles. Wait 0.2 seconds between readings in the same direction.
gizmo-wiki-part-atlas =
    Records visited tiles and the route.
    Read tile and history. Stores up to 512 unique tiles and 128 recent steps.
gizmo-wiki-part-scales =
    Weighs an item and its contents.
    Call weigh(). The held item takes precedence over the selected target.
gizmo-wiki-part-approach =
    Measures how quickly a target is approaching.
    Select a moving object and call read(). Request bearing for the angle.
gizmo-wiki-part-random =
    Produces a random integer.
    Each read returns a value from 0 to 99. Use rand() for other ranges.
gizmo-wiki-part-watchdog =
    Detects an unresponsive program.
    Reset the timer with listen(). The watchdog event fires after 15 seconds without a reset.
gizmo-wiki-part-transfer =
    Transfers device energy to another battery.
    Select a nearby battery and call charge(). Up to 30 units can be sent each second.
gizmo-wiki-part-reserve =
    Provides emergency power.
    Adds 60 units when the main battery runs out. Recharging restores the reserve.
gizmo-wiki-part-peers =
    Lists devices on the same channel.
    Set the channel and request network("list") for device names and addresses.
gizmo-wiki-part-photo =
    Records visible objects.
    Call picture() and read last. Wait 2 seconds between snapshots.
gizmo-wiki-part-clip =
    Attaches a handheld Gizmo to an item.
    Clip it to an object. Call attach() to retrieve the carrier reference.
gizmo-wiki-part-priority =
    Reorders robot jobs.
    Pass a priority from −100 to 100 to queue(). Higher values run first.
gizmo-wiki-part-tool =
    Lets the robot perform timed tool actions.
    Equip a tool, use it on the target and wait for completion before the next action.
gizmo-wiki-part-pda =
    Connects a Gizmo to the operator's PDA.
    Touch the PDA to the device. Open Gizmos within 10 tiles. Use pda() for notifications.
gizmo-wiki-part-labeler =
    Stores codes and named fields on an item.
    Select an item, write with mark() and read up to eight fields with tag().
gizmo-wiki-part-pose =
    Changes the robot's eyes, gestures and markings.
    Call eyes(), emote() or paint() with the desired setting.
gizmo-wiki-part-feet =
    Secures the robot to the hull.
    Call magnet(1) to anchor and magnet(0) to release.
gizmo-wiki-part-guard =
    Absorbs damage using the robot's armor.
    Enable with shield(1). The robot slows down. Check active for the current state.
gizmo-wiki-part-hit =
    Records the last impact.
    Read the impact strength, from for direction and type for the damage type.
gizmo-wiki-part-sos =
    Signals distress and remains after destruction.
    Call beaconalert(). Wait 10 seconds between alerts.
gizmo-wiki-part-petbox =
    Tracks a companion's needs and mood.
    Check hunger, fatigue and loneliness. Call pet() to feed, rest or play.
gizmo-wiki-part-bumper =
    Detects collisions.
    In on event "bump", read side and impact and choose a new route.
gizmo-wiki-part-pigment =
    Reads the color of a target or its lighting.
    Select a target and call read() to get the color value.
gizmo-wiki-part-synth =
    Plays individual tones and sequences.
    Use note() for pitch and duration and rhythm() for tempo.
gizmo-wiki-part-race =
    Times checkpoints and races.
    Use finish() to start, check and end a run. Request top for the best result.
gizmo-wiki-part-scene =
    Displays holographic figures.
    Pass the figure and slot to stage(). Set its offsets or use off to clear it.
gizmo-wiki-part-sub =
    Exchanges events with a daughterboard.
    Install a second board and call child() with an event name and value.
gizmo-wiki-part-grid =
    Reports grid generation, load and charge.
    Link a power monitor or APC with a suitable ID. Check ready and read load.
gizmo-wiki-part-air =
    Reads pressure, temperature and alerts from an air alarm.
    Use an authorized ID to pair it. Check ready and read pressure or alarm.
gizmo-wiki-part-sec =
    Reports the alert level and security equipment state.
    Pair an airlock or fire alarm with security access. Check ready, open, bolted and alarm.
gizmo-wiki-part-sci =
    Reports research progress and lab equipment state.
    Pair a research server or instrument. Check mode, points, recipes or busy.
gizmo-wiki-part-crew =
    Counts department staff and vacancies.
    Use command access to bind a manifest console. Read count:Science or vacant:Science for research.
gizmo-wiki-part-shift =
    Shows station time, shift duration and evacuation status.
    No pairing is required. Read hour, minute, evac or shuttle.
gizmo-wiki-part-siren =
    Operates a light and sound beacon.
    Use a compatible case. Pass light mode, sound and duration to siren() or send "off" to stop.
gizmo-wiki-part-injector =
    Dispenses a mixture from the board reservoir.
    Check volume, set target and request a dose with out. Read result and status afterwards.
