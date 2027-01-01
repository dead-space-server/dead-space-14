# Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

gizmo-book-circuits =
    { "[" }bold]Gizmos for Beginners · 1[/bold]
    { "[" }bold]Integrated circuits. A pocket light[/bold]

    Take a battery module, microcontroller, button and LED. We will build a light that switches itself off after five seconds. The program is in volume two.

    { "[" }bold]1. Set up your bench[/bold]
    Pick up an eight-part board blank, a soldering iron, four units of solder and a handheld case. The robotics vendor carries the machines in flatpacks. Set one on each free tile, unfold it with a multitool and check the power.

    Put the blank and the four components in the workbench. Lay out the battery above the processor with the button to the left and the LED to the right. Leave room for traces. The processor has five signal pins marked io1 to io5.

    { "[" }bold]2. Route the traces[/bold]
    Connect the battery's positive terminal to each positive pin. Connect its negative terminal to the negative pins on the processor and LED. The button only has positive and signal pins.

    Keep the power rails apart. If two traces would cross, place a via on a free square and route one trace on the other side. You can run a trace under a part on the bottom layer. Use a second via to come back up.

    Connect the button's s pin to io1. Run a separate trace from the LED's s pin to io2. The button tells the processor about a press. The processor decides when to turn on the light.

    Check the warnings before saving your layout. If a part has no power, follow its power traces back to the battery. If it has no link, inspect its signal trace. Rotating a part moves its pins but leaves the traces where they were.

    { "[" }bold]3. Save and solder[/bold]
    Save the layout on the board. To reuse it, open GizmoHUB and save a schematic in your repository.

    Keep the board in place. Insert the iron and solder, then choose Start soldering. Hold the left mouse button on a pin. Right-click in the first green zone while holding the left button. Release the left button in the second green zone.

    Check the back of the board for missed joints before you finish. Each part uses one unit of solder regardless of its pin count. Examine the board to confirm it is soldered. Take it to the programming terminal with volume two.

    Alt-click the bench to take the board first. For repairs choose Reheat joints or desolder a single part and replace it. Desoldering frees the slot and leaves the traces in place. Choose Back to layout to add a part or change traces. A teal line marks installed parts. The bench only consumes new parts. Solder the unfinished joints. Load spare parts into the bench and select one for recycling to recover 70% of its materials. The bench keeps smaller amounts until it can dispense a whole sheet.

    Find a part by name or prefix. Use Lock parts to keep the layout in place and hover over a node to highlight its circuit.
    Publish your repository to share the schematic. Other HUB members can see all versions.

    Switch to Nets / checks and select a pin. Its traces light up. Type a label of up to 20 characters and press Enter. A layout keeps 64 labels. Use port("button1","s") to read one. A severe impact can damage a joint. The fault event carries the part name in value. Use port("arm1") for status and repair the joint at the bench.

    { "[" }bold]Connecting a station instrument[/bold]
    Print an air alarm interface. Wire + and - to the battery and s to a free processor input. Check that the input and s appear on the same net. Flash the board and insert it into a case. With Atmospherics access, hold the case and click the air alarm. Wait for confirmation before mounting a display nearby. For remote displays see volume six.

    Choose a schematic in GizmoHUB to preview its parts and traces even without a blank.

    { "[" }bold]Building a second copy[/bold]
    Place a suitable blank on the bench, select a board or schematic in HUB and load its layout. Edit before soldering.

    Bring your own parts, copper and solder. Load code and markup from HUB at a terminal.

gizmo-book-language =
    { "[" }bold]Gizmos for Beginners · 2[/bold]
    { "[" }bold]GizmoScript. From button to program[/bold]

    If typing moves the cursor, open volume 11 on Vim. Volume 10 explains how to save programs and schematics in GizmoHUB.

    Insert the soldered board from volume one. In sh, type pins and press Enter. Check the names of the button and LED. We use button1 and light1. Substitute the names on your board if they differ.

    Type edit, press Enter, then press i to type. Esc leaves insert mode. Use a colon to start an editor command and Enter to run it.

    { "[" }bold]A single press[/bold]

    { "[" }mono]on press button1
      out light1 1
    end[/mono]

    The first line tells the board when to act. A value of 1 switches the LED on. A value of 0 switches it off. The word end closes the handler.

    { "[" }bold]A timed light[/bold]
    Replace the first example with this program.

    { "[" }mono]on press button1
      out light1 1
      timer offlamp 5
    end

    on timer offlamp
      out light1 0
    end[/mono]

    We chose the name offlamp. The first handler starts a five-second timer. The second runs when it expires. Try changing 5 to 2.

    Press Esc. Run :board, then :make. Check the part names and quotes. Save in :hub and flash the board with :flash.

    Open disk from the shell and choose eject board. Fit the board in the handheld case. Activate the case in your hand. The light should stay on for five seconds.

    { "[" }bold]Turn it off yourself[/bold]
    Replace both handlers with this program.

    { "[" }mono]on start
      lit = 0
    end

    on press button1
      if lit == 0 then
        lit = 1
      else
        lit = 0
      end
      out light1 lit
    end[/mono]

    The variable lit remembers the current state. One equals sign assigns a value. Two compare values. The first end closes the condition. The second closes the handler. Restarting resets lit to zero.

    { "[" }bold]A greeting at the gate[/bold]
    Take a scanner gate and a board with a battery, processor and speaker. Wire the speaker signal to an io pin.

    { "[" }mono]on scan
      say speaker1 "Hello, " + scanned
    end[/mono]

    The gate supplies the scan event and the name in scanned. The plus sign joins two strings. The speaker needs two seconds between lines. Volume three shows how to count visits without waiting for the speaker.

    Leave the board inserted to resume a draft. Save in GizmoHUB before ejecting.

    Save function high(x) return x>1 end as helpers via To Nuggets. Open :nuggets, pick a version and click pull. Type include helpers at the top of your code. See :help nuggets and :help git.

    { "[" }bold]Wall clock[/bold]
    Connect shift1 to the processor. Bind two GizmoUI text rows to data and note. The second row switches from elapsed shift time to seconds left on the evacuation countdown.
    { "[" }mono]on tick
      data = read(shift1,"time")
      note = read(shift1,"duration")
      if read(shift1,"evac") then
        note = str(read(shift1,"shuttle")) + " s"
      end
    end[/mono]

    Use :help editor and :help functions. Tab after read(button1," lists button fields. Hover over variables after a step. :rename old new changes identifiers throughout the file, skipping strings and comments. Try :format, :unused, :fold, :fold all and :unfold. Check whether unused names are bound to your panel.
    :sim reset clears the scene. Add props with :sim add item 3 2, :sim add target 5 2 and :sim add wall 4 2. Run :sim, :sim press button1 and :sim tick. Escape closes the map. :sim remove 4 2 clears one cell. The simulator models simple movement and object handling. Test machinery in the world.
    Use on change gps1.x delta 1 cooldown 2 for a one-unit threshold with a two-second delay. listen("backup") enables watchdog fallback.

    { "[" }bold]Boards in GizmoHUB[/bold]
    Sign in to your SS14 account. Check the HUB window for any additional requirements. New repositories are private. Enter the commands separately and confirm each save in HUB.
    :board
    :w patrol
    :ui
    :w patrol_ui

    Use :w to open the save dialog. Copy inserted board stores its schematic, firmware and panel. Publishing shares all retained versions.

gizmo-book-reference =
    { "[" }bold]Gizmos for Beginners · 3[/bold]
    { "[" }bold]Technician's pocket reference[/bold]

    { "[" }bold]Opening and naming a case[/bold]
    Swipe an ID card with Research access on the case. A PDA with that card inside works too. Only the person who opened the case can remove the board or rename the device. Swipe again to close it.

    Hold the open case in your hand, right-click it and choose Rename case. Everyone can see the new name. Leave the field blank to restore the original name.

    { "[" }bold]Mounting a device[/bold]
    Use an 8-part or 16-part board in a wall case. Stand on the side of the wall you want to use and click a free spot with the case in hand. A wrench takes the case down with the board still inside. You can also use the wrench to bolt the case to the floor.

    { "[" }bold]Sharing your screen[/bold]
    Open the terminal first, then ask a colleague to open it too. Your title bar will say live. Theirs will say view. They can see your commands and edits before you save. Close your window to hand over control.

    { "[" }bold]Shell commands[/bold]
    help   List commands. Use help parts to find installed names, then try help button1.
    pins   List part names and connections.
    trace   Review recent board events.
    edit   Open the editor.
    blocks   Open the block editor.
    disk   Manage disks and eject the board.
    hub   Search, preview and save projects.
    nuggets   Browse published libraries.

    { "[" }bold]Editor commands after Esc[/bold]
    :board   Use board mode.
    :make   Check the program.
    :hub   Open GizmoHUB to save or load.
    :nuggets   Find a library and pick a version.
    :flash   Write to the board.
    :cmp   Compare the editor and board.
    :q   Leave the editor.

    { "[" }bold]PDA games[/bold]
    Print a Pixel game terminal machine board at a circuit imprinter. Assemble the terminal and open it without a cartridge. Choose a format and a starter or load an existing project.
    Draw the level under Maps. Edit the rules under Code and test your controls in the Interface preview. Try Snake or Sudoku for games without a map.
    Choose 2D and Orbit for a platformer. A and D move, W jumps, S drops through a platform, Space shoots. Shoot a barrel or use fx blast 5 4 for a visual explosion at cell 5, 4. See :help platform.
    Open Blackout and click ? for enemies, lamps, items and scripted walls.
    In Code, search for gun_ or fx_, select a sound, set the volume from 0 to 100 and press Listen. Insert adds a command such as sound gun_laser 65 to your handler. The default volume is 80.
    In Medibot IX, the boss changes tactics at half health. See on hit king for the HUD bar and on think king for alternating attacks.
    Separate stages with :next. Put stage lab in the second map rules and travel lab in the first script. Health, gear and score carry over. Add global coins to the first set of rules to keep your own counter.
    checkpoint sets a shared cartridge checkpoint on a display. Going to a new stage also saves the game. Rewriting the cartridge clears the checkpoint. On a PDA or in a test window the checkpoint lasts until you close it.
    Save in GizmoHUB. A game can contain 16 levels, 32000 characters and 1600 lines of 200 characters each.
    Insert a cartridge and build. Confirm a second time to replace an existing game. The original terminal still understands :game and :flashcart. Move the cartridge to your PDA. Play straight from the cartridge or choose Install and take it out. If the PDA still runs an older version, uninstall it and install the new one.
    See :help loadmap. Print cartridges from Memory and insert one in a wall display or PDA. In shooters, use the arrows to turn, WASD to move and Space to fire. V toggles graphics and P pauses.
    Open an empty file, type :snake or :sudoku and run :run. The cells widget shows numbers or sprites. A script updates its contents and receives clicks. See :help hud.
    Use :hud or :hud 2 for the second level. Save the game in HUB.
    Type :crew, choose a crew member and click Capture. Use the resulting ID in sprite or put. Clothing stays as captured. You can also choose a profession.
    Use GizmoHUB in the map editor to store a level. The button at the top of Pixel saves the whole game.
    In an empty editor, enter :mapedit. Approach the medical bot in the lab and press E. Check the route and place objects. Save the map through GizmoHUB inside the map editor. In Pixel, add a level and load its map through the HUB on the Maps tab.
    Use From scratch in :mapedit to draw sectors. Click to set corners, right click to undo a corner. Click the first point to close a room. Shared walls become passages. Draw a narrow door sector between two rooms.
    Place start in Objects. Angle 0 faces right and 90 faces up. Click Exit and choose an outer wall. Walk up to the switch and press E. Save stores unfinished plans too. See :help rooms.
    Select a version next to the file name to load it in the editor. Use the arrows to browse files and earlier versions.
    Enter :run 4 6 to start from a tile. Use :inspect to pause the test and read variables. See :help rules for items, events and enemy settings. Q selects items, X uses them and F toggles the torch.
    Enter :map in an empty file to make a level. Edit the castle grid with :map WL6 or change hangar enemies and supplies with :map E1M1. Read :help map, check with :make game, play with :run and write with :flashcart.
    Type sprites in sh or :sprites fox in the editor to find a fox. Click a name to insert it or click # to insert a full reference.
    Use sprite pet 60 80 fox inside a handheld game event. In a 3D game, set skin guard fox under :design. The guard keeps its behavior. Place plants with tile T decor plant 40 and mark the cells with T.
    Use Hangar in :mapedit or enter :mapedit directly if the hangar is already in your code. Select Vertices to drag a corner or Sector to edit floor, ceiling and light. Check original coordinates with :geo 40. Press V in the game to change the wall view.

    { "[" }bold]Events[/bold]
    on start   Run at startup.
    on tick   Run once a second.
    on press button1   Respond to a button.
    on timer bell   Respond when bell expires.
    on scan   Read the target name in scanned.
    on hear mic1   Read speech in heard.
    on signal radio1   Read the message in signal.
    Close each handler with end.

    { "[" }bold]Outputs[/bold]
    out light1 1   Switch on the LED. Use 0 for off.
    beep speaker1   Beep.
    say speaker1 "Come in"   Speak.
    show display1 scanned   Display a name.
    play snd1 "ding"   Play a chime.
    timer bell 3   Start a three-second timer.
    send radio1 "Ready"   Send a message.

    { "[" }bold]Reading data[/bold]
    read(gps1, "x") and read(gps1, "y") give coordinates.
    read(eye1) counts living creatures in sight within seven tiles. The result is a number. The "names" field lists up to 12 names separated by commas. If the list would exceed 256 characters, long names are shortened with an ellipsis. Use the target number to read a name separately. For the first 12 targets, use "name:1", "distance:1" and "crit:1", starting with the nearest creature.
    read(health1, "crit") checks for critical condition.
    read(probe1, "id") gives the type of a single item.
    write mem1 "visits" 3 stores a number. Use read(mem1, "visits") to retrieve it.

    { "[" }bold]Count visitors[/bold]
    Fit a battery, processor and display. Wire the display signal to io1 and use a gate case.

    { "[" }mono]on start
      visits = 0
      show display1 visits
    end

    on scan
      visits = visits + 1
      show display1 visits
    end[/mono]

    A round trip counts twice. The gate ignores repeat entries by the same person within two seconds. Animals can trigger it too.

    { "[" }bold]Screen equipment[/bold]
    Print a gate and a metal detector. Wire the battery, processor, detector and LED. Connect the two signal pins to separate io pins. Flash the board, install it and wrench the gate into place.

    { "[" }mono]on scan
      out light1 read(detector1, "weapon")
    end[/mono]

    The LED shows the last scan. Try crossing with a wrench, then again with a pistol after two seconds.

    { "[" }bold]Fields for detector1[/bold]
    gun   Ranged weapons.
    melee   Recognized melee weapons including knives, swords and batons.
    explosive   Grenades, mines and explosive devices.
    ammo   Loose ammunition and loaded magazines.
    weapon   A weapon or explosive. Ammo alone does not set this flag.
    count   Number of detected items, including ammunition. A loaded pistol counts once.

    The detector checks hands, pockets, belt, back and suit storage, including bags inside them. It cannot tell who has a permit.

    { "[" }bold]Pointing at a crate[/bold]
    Deploy the robot and point at a crate with the middle mouse button. The sensor listens to the person who deployed the robot. Both you and the crate must be within 15 tiles of it.
    In on point pointer1, pointed holds the object's name. Use target pointed to select the exact object, even if two crates share a name.
    read(pointer1, "storage") checks for entity storage. Use "pullable" to filter out anchored objects and objects already being pulled. Other fields include "name", "id" and "distance".
    In on hear mic1, check read(mic1, "operator") to accept voice commands only from the operator.

    { "[" }bold]Talking to the crew[/bold]
    radio1 connects gizmos to one another. For station radio, fit com1 and insert an encryption key into the active case. Remove keys with a screwdriver.
    read(com1, "channels") lists channels. Select one with write com1 "channel" "Engineering". Without the right key, read(com1, "ready") returns 0.
    send com1 "Delivery ready" transmits up to 200 characters once every two seconds per case. In on signal com1, signal holds the message and read(com1, "sender") gives the sender's name.

    { "[" }bold]Combat parts[/bold]
    Print a combat upgrade board at the security techfab and insert it into the gizmo 3D printer. Ejecting the board hides combat recipes again unless the printer has been emagged.

    { "[" }bold]Giving a robot a voice[/bold]
    Fit the speech synthesizer in place of a speaker. Connect power and a processor. Replace speaker1 with tts1 in your program. The robot starts with the station AI voice.
    { "[" }mono]on start
      write tts1 "voice" "male"
      say tts1 "Starting my shift!"
    end[/mono]
    Use female for the station AI, male for the security borg and robot for the standard borg. In the block editor, choose Write, tts1 and a voice from the menu. read(tts1, "voice") returns the current preset.
    Use write tts1 "whisper" 1 to whisper, or write tts1 "mute" 1 to keep only the text. Set either to 0 to turn it off. Local and radio speech share a cooldown. By default, the synthesizer speaks once every 5 seconds and reads up to 100 characters. Longer lines and lines sent during the cooldown appear as text only. Devices ignore automatic replies to other gizmos.
    Link the module to station radio with write com1 "tts" "tts1". You still need the right encryption key and channel. Speech playback depends on server and listener settings.

    { "[" }bold]Patrol routes[/bold]
    A robot can remember 16 waypoints. Fit a GPS, pointing sensor and motor. Deploy the robot and point at three clear floor tiles in order with the middle mouse button.
    { "[" }mono]on point pointer1
      n = read(gps1, "count") + 1
      if read(pointer1, "tile") and n <= 3 then
        write gps1 "point" n
        if n == 3 then
          drive motor1 patrol
        end
      end
    end[/mono]
    The robot visits each saved number in order, skips gaps and loops back to the first. Each arrival triggers on arrive motor1. An unreachable point triggers on lost motor1.
    write gps1 "save" 2 stores the current robot position in slot 2. Use write gps1 "select" 2 followed by drive motor1 beacon to visit it once. write gps1 "clear" 2 removes it. Use drive motor1 stop to stop patrolling.

    GPS routes by coordinates
    write gps1 "grid:1" vector(12.5, 5.5) stores waypoint 1 on the current grid. It moves with the station.
    write gps1 "map:2" vector(40, -7) stores waypoint 2 at a fixed map position.
    Use slots 1 to 16 and coordinates from -8192 to 8192. Check read(gps1, "result") after writing.
    read(gps1, "exists:1") checks the slot. Use grid:1 or map:1 for a vector, gridx:1, gridy:1, x:1 or y:1 for one coordinate.
    For a single trip use write gps1 "select" 1 followed by drive motor1 beacon.
    drive motor1 patrol visits waypoints in order and skips unreachable stops. Edit them in transit. write gps1 "clear" 2 deletes waypoint 2.
    read(gps1, "beacon") returns the selected number. read(gps1, "result") returns 1 if the last GPS command succeeded. Folding keeps waypoints on the board. Flashing erases them. Patrol skips inaccessible stops and halts after a full pass without reaching any stop.

    { "[" }bold]Copying a program[/bold]
    Copy an inserted board to GizmoHUB. Insert the new board, load firmware and UI and use :flash.

    { "[" }bold]Operation and service[/bold]
    Remove the door card and choose a nearby crew member in the robot menu to transfer control. Only the operator or research staff can fold the robot. Research access allows emergency stop and restart. Use a multitool to see status and errors. 0V marks missing power and a minus sign marks a missing CPU link.
    With charger1 installed, dock at a cyborg recharger. read(charger1) returns charge in percent and read(charger1, "docked") checks docking. Ground robots without this module do not drain charge. Drones have a built-in battery and charging port. Check their charge with read(motor1, "charge").
    Run cam in sh to list your robot cameras, then cam 1 to view the first. Close the window or run cam off to disconnect. The camera disconnects if the robot moves more than 15 tiles from the terminal.
    Use read(id1, "access:Research") to check a person's access. For doors, install a door controller, hold a loose ID and insert it through the robot menu. Use target pointed inside on point pointer1, then door open within reach of the door. The ID must have access.
    Label the remote buttons with write button1 "label" "Start" and give each its own on press handler. To share coordinates, fit GPS and a radio on both devices. Use write radio1 "gps" 1 and send radio1 "here". In on signal radio1 on the other device check the message and sender, then write gps1 "receive" 2. If read(gps1, "result") returns 1, use drive motor1 beacon.

    Fit a door controller and a valid ID for automatic door use. Turn it off with write doorctl1 "auto" 0. Use a handheld oscilloscope to see executed lines and variables.

    Check the ID card and multitool restrictions when a robot cannot use a machine. The robotics guide covers the arm, patient chair, trailer and tools. The sensor guide lists station calls.

    { "[" }bold]Station instruments and gates[/bold]
    The shift clock needs no pairing. Use read(sec1,"code") on the station for the public alert level. Other readings require pairing. Volumes five, six and seven cover parts, readings and connection errors.
    Pull the scanner gate onto a clear tile and wrench it down. Walls, tables and solid machines block installation. Walk through both ways to check the counter.

    Run :example to list the six built-in panel programs. Try :example grid, air, sec, sci, crew or shift. Compare inputs with :help parts and use :preview. :example! grid replaces both drafts. Only :flash writes to the board.
    GizmoUI styles support color, size, gap and align. For example, <style id="title" size="22" color="gold" align="center"/> and <text style="title">Power</text>. GraphicsCpu allows 192 nodes, 96 labels and 80 inputs within the same 24000 characters.

    { "[" }bold]Looking up a particular part[/bold]
    Enter help parts in the shell or press Esc and enter :help parts in the editor. Use the exact name you see. Try :help button1 for its connection, dimensions, pins and commands. Substitute the current part name if you renamed it. Use :help siren for the function and :help siren1 for the installed module.

    The shell splits long answers into pages. Enter help functions 2 to read the second page. In the editor, scroll through :help functions. Try :help save for files, :help bench for schematics and :help beacon-demo for both a program and a panel.

gizmo-book-viruses =
    { "[" }bold]Gizmos for Beginners · 4[/bold]
    { "[" }bold]Viruses. Treating a machine[/bold]

    { "[" }bold]1. Check the symptoms[/bold]
    Examine the machine up close for odd screen stripes. Open its interface. A crawling spider calls for cure spider. Scrambled text calls for cure glitch. Pop-ups and ransom demands call for cure adware. Keep your credits. Check power and damage if the interface looks normal.

    { "[" }bold]2. Prepare a disk[/bold]
    Print a data disk for 50 units of plastic. Print three if you want to keep a full set of cures. Insert one into a working programming terminal. No board is required. Type disk in sh and press Enter. If it says no disk, make sure you used a data disk. Game cartridges have their own slot.

    { "[" }bold]3. Select a cure[/bold]
    Leave the disk in the terminal until the game ends.

    { "[" }bold]cure spider[/bold]
    Click the moving spider four times. It changes direction and speed after each hit. Wait for it to come to your cursor.

    { "[" }bold]cure glitch[/bold]
    Find the intact word in each round. Look for КАНАЛ, then ПИТАНИЕ, then СИГНАЛ. A wrong choice shuffles the buttons.

    { "[" }bold]cure adware[/bold]
    Close three pop-ups. The close button dodges your cursor. Click just after each jump, while it holds still.

    { "[" }bold]4. Check the disk[/bold]
    Winning writes the cure automatically. Look for spider cure, glitch cure or adware cure on the disk page. Click eject disk and take it. Examine it up close if you forget which one it is.

    { "[" }bold]5. Apply the cure[/bold]
    Use the disk on the affected machine. Keep it in hand and stand still for four seconds. Moving interrupts the process. A successful cure gives fifteen minutes of protection. You can reuse the disk on nearby machines.

    A wrong cure leaves the infection in place. Check the symptoms and try the matching disk. A clean machine also gets protection.

    To cure an infected programming terminal, use the matching antivirus disk on it and stand still until treatment finishes. A healthy terminal accepts the disk for writing as usual.

    Check powered equipment within ten tiles, even across walls. A newly infected machine waits at least three minutes. Each three-minute check gives each powered carrier a 20% chance to spread. Only one new machine per grid can be infected automatically on each check. Treatment protects a machine for fifteen minutes.

    Use deny=radio,station in the multitool menu while troubleshooting. This limits the current board. Nearby machines still need a separate virus scan. Check which events network("export",name) exposes and validate incoming values before using them.

    { "[" }bold]Who authorizes a display[/bold]
    The board checks the card of the person who paired the instrument. Losing the card or its access stops new readings. Your variables can still contain old values. Clear them on failure so a disconnected air alarm cannot keep displaying an all-clear.
    Set deny=station on the multitool to block all six readers. The people restriction blocks the manifest. The radio restriction blocks remote readings. Everyone passing a shared display can see its output.

    To update another safe board, use the same operator, grid, server and channel. Set firmware=senderAddress with a multitool on the receiving device. Within 30 seconds call network("flash","receiverAddress") from the sender. This is a one-use grant. Revoke it with firmware=off. An empty layout keeps the previous panel.
    network("watch","address") requests on event "offline". Check power, channel and server, then subscribe again. Read delivered and skipped. Confirm execution with a reply.

    { "[" }bold]Before inspecting another board[/bold]
    Save your working code and panel under separate names. An empty view on a locked terminal tells you nothing about the board. Obtain access, compare your code with the firmware using :cmp and check :preview before writing.

    Use a multitool to restrict actions, for example deny=audio,radio. Flashing preserves the restrictions. If the beacons light up without sound, check volume and sirensound too. See :help multitool for the available controls.

gizmo-book-parts =
    { "[" }bold]Robotics handbook · 5. Parts catalogue[/bold]
    Each entry gives a sample ID, part name, footprint and pin labels before rotation. Use pins to check the actual ID. Signal pins carry data. Connect power terminals separately.

    { "[" }bold]Power and controls[/bold]
    bat1 · Battery · 2×1 · + -
    cpu1 · Microcontroller · 3×3 · + - io1 io2 io3 io4 io5
    button1 · Button · 2×2 · + s
    sensor1 · Motion sensor · 3×1 · + - s
    mic1 · Microphone · 2×2 · + - s
    light1 · LED · 3×1 · s + -
    speaker1 · Speaker · 2×2 · + - s
    display1 · Display · 4×2 · + - s
    motor1 · Servo · 3×2 · + - s

    { "[" }bold]Restricted parts[/bold]
    shock1 · Shocker · 2×2 · + s -
    heat1 · Heater · 3×1 · + - s
    flash1 · Flasher · 2×2 · + - s
    charge1 · Charge · 2×2 · + s -

    { "[" }bold]Scanners, links and controls[/bold]
    gps1 · GPS · 2×2 · + - s
    health1 · Health analyzer · 3×1 · s + -
    atmos1 · Atmos sensor · 3×1 · + s -
    chem1 · Reagent scanner · 2×2 · + s -
    mat1 · Material scanner · 3×1 · + - s
    species1 · Biometrics · 2×2 · + - s
    id1 · ID reader · 3×2 · + - s
    dir1 · Direction finder · 2×2 · + s -
    eye1 · Optical sensor · 3×1 · s - +
    radio1 · Radio · 3×2 · + - s
    wifi1 · Wireless module · 2×2 · + - s
    kb1 · Keyboard · 4×1 · + - s
    link1 · Station port · 3×1 · + s -
    laser1 · Laser pointer · 3×1 · + - s
    snd1 · Sound synth · 2×2 · + s -
    rec1 · Sound recorder · 2×2 · + - s
    grab1 · Grabber · 3×2 · + - s
    cam1 · Camera · 2×2 · + - s
    mmi1 · MMI interface · 3×3 · + - s
    usb1 · USB port · 3×1 · s + -

    { "[" }bold]Sensors[/bold]
    lux1 · light meter · 3×1 · + - s
    noise1 · acoustic sensor · 3×1 · + - s
    accel1 · accelerometer · 3×1 · + - s
    gyro1 · gyroscope · 3×1 · + - s
    rad1 · dosimeter · 3×1 · + - s
    wet1 · liquid sensor · 3×1 · + - s
    emp1 · EMP sensor · 3×1 · + - s
    meter1 · power monitor · 3×1 · + - s
    floorprobe1 · surface sensor · 3×1 · + - s
    detector1 · metal detector · 3×1 · + - s
    probe1 · item scanner · 3×1 · + - s
    pad1 · touch pad · 3×1 · + - s
    range1 · rangefinder · 3×1 · + - s
    diag1 · machine diagnostics · 3×1 · + - s
    plate1 · pressure pad · 3×1 · + - s
    inventory1 · inventory scanner · 3×1 · + - s
    detect1 · presence detector · 3×1 · + - s

    { "[" }bold]Actuators and cargo[/bold]
    magnet1 · electromagnet · 3×1 · + - s
    arm1 · manipulator controller · 3×1 · + - s
    pump1 · peristaltic pump · 3×1 · + - s
    spray1 · sprayer · 3×1 · + - s
    dose1 · dispenser pump · 3×1 · + - s
    injector1 · autoinjector · 3×1 · + - s   Use an open beaker on the case. Hold the beaker and use the case menu to drain it.
    Unlock restricted modules before flashing. Select a creature or a suitable container. The people restriction applies to creatures.
    Use target holder or write injector1 "target" "seat" for a passenger. Then out injector1 5 delivers 5 units.
    One 30 unit tank per board. Doses of 0.1 to 15 units, 2 seconds apart. Read volume and status to check the supply and the last attempt.
    vacuum1 · vacuum collector · 3×1 · + - s
    piston1 · pusher · 3×1 · + - s
    lock1 · electronic lock · 3×1 · + - s
    relay1 · power relay · 3×1 · + - s
    turn1 · rotary servo · 3×1 · + - s
    print1 · thermal printer · 3×1 · + - s
    holo1 · hologram projector · 3×1 · + - s
    scoop1 · liquid collector · 3×1 · + - s
    fuse1 · circuit breaker · 3×1 · + - s
    port1 · item inlet · 3×1 · + - s
    eject1 · item outlet · 3×1 · + - s
    sort1 · item sorter · 3×1 · + - s
    stock1 · item counter · 3×1 · + - s
    reader1 · barcode reader · 3×1 · + - s
    mark1 · item labeller · 3×1 · + - s

    { "[" }bold]Memory and logic[/bold]
    mem1 · EEPROM · 3×1 · + - s
    ram1 · RAM · 3×1 · + - s
    clock1 · station clock · 3×1 · + - s
    log1 · event log · 3×1 · + - s
    drivecard1 · disk drive · 3×1 · + - s
    osc1 · pulse generator · 3×1 · + - s
    mux1 · multiplexer · 3×3 · + - a b sel q
    adc1 · threshold converter · 3×3 · + - a b q
    gateand1 · AND gate · 3×3 · + - a b q
    gateor1 · OR gate · 3×3 · + - a b q
    gatenot1 · NOT gate · 3×3 · + - a b q
    gatexor1 · XOR gate · 3×3 · + - a b q
    gatenand1 · NAND gate · 3×3 · + - a b q
    flip1 · flip-flop · 3×3 · + - a b q
    countpulse1 · pulse counter · 3×3 · + - a b q
    delay1 · delay line · 3×3 · + - a b q

    { "[" }bold]Equipment and links[/bold]
    doorctl1 · door controller · 3×1 · + - s
    belt1 · belt controller · 3×1 · + - s
    machine1 · machine interface · 3×1 · + - s
    splitstack1 · stack divider · 3×1 · + - s
    hud1 · HUD controller · 3×1 · + - s
    bus1 · peripheral controller · 3×1 · + - s
    pointer1 · Pointing sensor · 3×1 · + - s
    com1 · Station radio · 3×1 · + - s
    tts1 · Speech synthesizer · 2×2 · + - s
    charger1 · charging module · 3×1 · + - s

    { "[" }bold]Combat modules[/bold]
    mount1 · weapon mount · 3×1 · + - s
    trigger1 · trigger · 3×1 · + - s
    ammo1 · ammo · 3×1 · + - s
    servo1 · servo · 3×1 · + - s
    iff1 · iff · 3×1 · + - s
    safety1 · safety · 3×1 · + - s
    fancharge1 · fan charge · 3×1 · + - s

    mini1 · Compact processor · 2×2 · + - io1 io2
    pro1 · Industrial processor · 3×3 · + - io1 io2 io3 io4 io5
    eco1 · Low-power processor · 3×3 · + - io1 io2 io3 io4 io5
    multi1 · Multi-channel processor · 4×3 · + - io1 io2 io3 io4 io5 io6 io7 io8
    math1 · Math coprocessor · 3×1 · + - s
    gfx1 · Display coprocessor · 3×1 · + - s
    lidar1 · Lidar · 3×1 · + - s
    atlas1 · Mapping unit · 3×1 · + - s
    scales1 · Scales · 3×1 · + - s
    approach1 · Approach sensor · 3×1 · + - s
    random1 · Random number generator · 3×1 · + - s
    watchdog1 · Watchdog timer · 3×1 · + - s
    transfer1 · Power transmitter · 3×1 · + - s
    reserve1 · Backup cell · 3×1 · + - s
    peers1 · Network scanner · 3×1 · + - s
    photo1 · Scene recorder · 3×1 · + - s
    siren1 · Beacons · 3×1 · + - s   Call siren("security","medical",6) for security lights and medical sound. Call siren("off") to stop.
    clip1 · Item mount · 3×1 · + - s
    priority1 · Priority controller · 3×1 · + - s
    tool1 · Tool drive · 3×1 · + - s
    pda1 · PDA interface · 3×1 · + - s
    labeler1 · Tag programmer · 3×1 · + - s

    Connect positive, negative and signal pins. First device names follow.
    pose1 · gesture drive
    feet1 · magnetic feet
    guard1 · robot shield
    hit1 · impact recorder
    sos1 · distress beacon
    petbox1 · personality core
    bumper1 · contact bumper
    pigment1 · color probe
    synth1 · tone generator
    race1 · lap timer
    scene1 · scene projector
    sub1 · daughterboard socket

    { "[" }bold]Station interfaces[/bold]
    All six parts are available in the gizmo printer. Each takes 3×1 cells with +, - and s from left to right.
    grid1 · Power monitor console or APC.
    air1 · Air alarm or gas sensor.
    sec1 · Public alert level, door or fire alarm.
    sci1 · Research server, console or lab instrument.
    crew1 · Console with a crew manifest.
    shift1 · Station clock and evacuation countdown.

    The safe holds eight items. Fit a latch and control it with out. Mount the alarm on a wall and call alarm(1) or alarm(0). Power the sorter at a belt exit and enable its intake. On enter use divert("east"). Other directions are south, west and north. Retry blocked transfers later.
    Print a dock circuit board and assemble the charger. The operator can inspect or unload a docked robot and copy firmware from a safe board in hand. A board swap changes the mounted parts as well.

    { "[" }bold]Choosing a signal[/bold]
    A navigation beacon guides your robot. Flashing beacons warn people nearby. Wire +, - and s on siren1. The module works on all eight chassis, the scanner gate, programmable cart and alarm. Other cases cannot produce light or sound with this module.

    For a quiet cart, try siren("amber","silent",5). To set defaults without editing code, use a multitool to enter sirenlight=security and sirensound=medical separately. Call siren(1) from the program.

gizmo-book-sensors =
    { "[" }bold]Robotics handbook · 6. Sensor readings[/bold]

    Use pins to check the part name. Pass it to read without quotes. Put the field in quotes. A flag is 1 for yes or 0 for no. Check the target before you interpret a zero.

    { "[" }bold]Finding a target[/bold]
    eye1 counts living and critical creatures. Try names, selected, name:1, distance:1 and crit:1. The objects field counts up to twelve nearby items, machines and doors within seven tiles. For the first object use object:name:1, object:id:1, object:kind:1, object:dx:1, object:dy:1 or object:distance:1.
    pointer1 remembers the operator's last point. Check tile for a floor location or name, id, distance, storage and pullable for an entity.
    dir1 reports the angle to a target. Use relative for the angle from the case and distance for the range. range1 checks up to eight tiles in front.
    gps1 gives map coordinates x and y, gridx and gridy, and the nearest enabled map label in room. For saved waypoints read count, beacon, distance and angle.

    { "[" }bold]Equipment[/bold]
    probe1 checks a held item first, then cargo, a nearby target or the item ahead. Use id, size, weight, tool, anchored, count, material, damage, charge and text. Weight is the item size category weight. Text reads paper.
    diag1 reports broken, damage, infected and virus for a linked machine. Without a machine it checks the device itself. doorctl1 reads state, bolted, powered, welded and access.
    machine1 reports name, busy, powered and full. Check power before moving material.

    { "[" }bold]People and atmosphere[/bold]
    health1 reads present, alive, crit, dead, blood, bleeding, temp, organs and damagedorgans. Temperatures are in kelvins. chem1 reads list, capacity, count, temp:1 and volume:1. mat1 reports material amounts for the entire stack.
    atmos1 reads pressure in kPa, temp in kelvins and delta since the previous sample. For gas percentages use oxygen, nitrogen, co2, plasma or another gas name such as WaterVapor.

    { "[" }mono]on tick
      if read(atmos1, "delta") < -5 then
        show display1 "Pressure falling"
      end
    end[/mono]

    { "[" }bold]New sensors[/bold]
    Use lidar("left") or lidar("forward") for up to eight free tiles. The mapper counts tiles visited on the current grid. read(atlas1, "tile") shows the latest tile. weigh() uses the held item first, then the selected object. The scales check up to 32 items inside a container. A positive approach1 reading means the target is getting closer. Use bearing for its angle in degrees.
    Call picture() to save the locations of up to 12 visible objects on the board. The scope shows their icons. Use read(photo1, "last") to read the caption. The next picture replaces it. Use picture("clear") to erase it. read(random1, "value") returns a number from 0 to 99. With the operator nearby, pda1 reads station, alert and light from the PDA in their ID slot. Use labeler1 to mark("repair") a loose item and tag() to read the mark. A mark proves no access rights.

    { "[" }bold]Boards on a server[/bold]
    An anchored server accepts two handheld units from the same operator. bus("a","check",1) sends 1 to on event "check" on the first unit. Read payload inside the handler. Use "b" for the second unit and "main" for the server board.
    For wireless communication set network("channel","cargo") on both boards. On the receiver set network("name","loader") and network("export","check"). A board from the same operator on the server grid can now call("loader","check",1). Read peers1 for device names. Use publish("shift","night") and fetch("shift") to share text on the same channel under one operator. Keep secrets out of shared messages.

    Read hit1 for damage before shielding and use "from" and "type" for direction and cause. The bump event comes from bumper1. Read pigment1 to check a bulb, crayon or robot paint.
    With a machine interface and a nearby target, use machine("queue"), machine("recipes",offset) or machine("print",id). For a mailing unit request "destinations" and use "mail" with the chosen address. Use "flush" on disposal units. For atmos devices use "pressure", "ratio", "gas", "rate", "open" or "enabled" with an atmos ID.
    With station link use station("shuttle") to read the countdown. At the matching console use station("orders") with cargo access or station("crew") with medical access. Engineers can use station("alarm") or lightgroup("on"). Select a door and call station("cycle","open",other) twice if the other door needs closing first. Check pressure separately.

    Two players on a wall display
    Mount the display by clicking a wall with it. Write a game with :game, flash it with :flashcart and insert the cartridge in the display. Player one uses left, right, up, down and act. Player two uses p2left, p2right, p2up, p2down and p2act. Six more viewers can watch. Finish with win or lose to store the top score. The display allows 20 sprites and 8 labels. Remove the cartridge to return to the panel.

    { "[" }bold]Station readings[/bold]
    Hold the assembled gizmo and click an anchored instrument. You need your own ID, permission to use the instrument and department access. Pairing again replaces the source for that type of module. For remote readings connect wifi1 and anchor a gizmo server with a board on the same grid.
    grid1 requires Engineering. A power console returns generation, load, balance and discharge in watts. apcs counts APCs, overload counts overloaded APCs and charge is their mean charge percentage. A single APC offers load, limit, charge, breaker, overload and tripped.
    air1 requires Engineering or Atmospherics. Read pressure in kPa, temperature in Celsius, oxygen and co2 in percent. sensors counts sensors. Alarms average pressure and temperature. alarm can be normal, warning, danger or unknown.
    sec1 reads code without pairing. With Security access, pair a door for state, open, bolted, welded and power or a fire alarm for alarm and danger.
    sci1 requires Research. Read mode, unlocked, recipes, last and tech:ID at a server or console. Data servers offer data, data:FieldEnergy and experiments. Point servers offer points.
    crew1 requires Command or Head of Personnel. total counts manifest entries. Use count:Science, vacant:Science, fill:Science and unlimited:Science. Ignore fill if recruitment is unlimited. Substitute Medical for Science to check medical staffing.
    shift1 gives time and duration as HH:MM:SS, plus hour, minute and second. shift and shuttle are seconds. When there is no countdown, evac is 0 and shuttle is -1.

    Read room, rooms, history and route from the mapper. The scope shows nearby tiles and up to 12 icons from the last photograph. The text lists up to eight names. Pigment samples liquids, spills, lights, crayons and painted pipes. Read side and impact from the bumper.
    Use machine("watch") on a mail tube. On arrival check recipient before forward. Fabricators expose jobs and materials. Use station("watch") on a cargo console to receive order updates. Crew data requires medical access.

    { "[" }bold]Reading beacon settings[/bold]
    Check read(siren1) first to see whether the module is active. Put read(siren1,"light") and read(siren1,"sound") on separate lines on the panel. You can combine medical lights with a security siren.

    If the lights are on but you hear nothing, check for silent mode, audio restrictions and a busy sound channel. Wait three seconds after stopping before you start again. See :help beacon-demo for panel markup.

gizmo-book-functions =
    { "[" }bold]Robotics handbook · 7. GizmoScript functions[/bold]

    Define a function outside event handlers. Give it up to four arguments. The return statement ends the call and supplies its value. A function without a return value yields zero. Variables assigned inside a function stay local to that call. You can read globals by name.

    { "[" }mono]function average(a, b)
      total = a + b
      return total / 2
    end
    on start
      show display1 str(average(90, 100))
    end[/mono]

    Expect 95. In the block editor use Function, Call and Return. Separate arguments with commas.

    { "[" }bold]Numbers and input[/bold]
    in(button1) reads a signal. read(gps1, "x") asks for a field. time() gives elapsed seconds. rand() gives a number between zero and one. rand(a, b) sets the limits.
    abs(x) gives magnitude. round(x), floor(x) and ceil(x) round to the nearest integer, down and up. sqrt(x) gives a square root. min(a, b) and max(a, b) select the smaller and larger values.
    sin(a) and cos(a) take degrees. atan2(y, x) returns degrees. bin(10) gives "1010", hex(255) gives "FF" and fromhex("FF") returns 255.

    { "[" }bold]Text and arrays[/bold]
    str(x) makes text and num(s) reads a number. upper(s) and lower(s) change case. contains(s, part) ignores case. replace(s, old, new) changes exact matches. sub(s, start, length) takes a substring. Start counting at zero.
    split(s, separator, index) selects a piece of text. For comma-separated lists use count(s), item(s, index), push(s, value) and find(s, value). Save the result of push. A failed search returns -1.
    array(n) allocates a row, array(n, m) creates a table. len(a), rows(a), cols(a) and rank(a) report length, rows, columns and dimensions. resize(a, n, m) changes the shape.

    The editor accepts 8000 characters across 500 lines, up to 200 per line. A board has 80 variables. RAM adds 32. Calls share the 5000-operation budget. Nest at most 12 calls and run at most 64 iterations per loop.

    { "[" }bold]Keeping a working version[/bold]
    Type the start of a name in insert mode and press Tab. Type :help parts to find the names on your board. If you see button1, try :help button1. Check the connection and read the example. With a working light on the board, it turns the light on. Without one, it counts presses. Try :help arm1 for the arm and :help throw to find out which parts can throw an item. Press Esc to close help.

    Use :goto 35 to jump to a line. :nuggets searches Nuggets. Check the code and select a version before including it.

    { "[" }bold]Parameters and events[/bold]
    Declare config number limit = 3 before your handlers. Use a multitool as the operator or researcher. Edit or reset values and save them to the board. Compatible settings survive a flash. Use config text for labels, config bool for switches and const for fixed values.
    The first state runs on every tick until goto selects another state. Use switch and case to branch on values. emit "ready" runs on event "ready" after the handler. after "ready" 2 schedules it two seconds later. Scheduling the same name replaces the previous timer.
    Follow grab arm1 with await grabbed. The next line runs when the hand has the item. Use await arrived for motion. Only one handler may wait at a time. Waits time out after 30 seconds. Handle failed and lost separately.

    { "[" }bold]Working with sets[/bold]
    The second 2 is a duplicate. The loop skips 3, so total ends up at 3.
    { "[" }mono]on start
      total = 0
      for n in set(1,2,2,3)
        if n == 3 then
          continue
        end
        total = total + n
      end
    end[/mono]
    Use union for all values, intersection for shared values and difference to exclude the second set from the first. Use dict() for a dictionary. Write stock["wire"] = 2 to store a count. Each collection holds up to 64 values. Collections cannot be nested.

    { "[" }bold]A wall display in GizmoUI[/bold]
    Click a wall with a display in hand. Type :ui to see the sample, :preview to try the controls and :board to return to the program. The sample has a button called check and shows the value of status. Add this handler, then run :flash to write both tabs.
    { "[" }mono]on click "check"
      status = "OK"
    end[/mono]
    Check access(actor(), "Research") inside the handler before operating restricted equipment. Hiding a button is insufficient. Use row or column to arrange controls. Try text, progress, select, slider and input. Read the user entry with input(). Use theme and named GizmoUI styles. The icon widget uses built-in symbols such as alert and power.
    Set mode="personal" for independent pages. shared keeps everyone on the same page. exclusive admits one user. observe lets others watch. Set tiles="2x1", "1x2", "2x2", "3x2" or "4x2" on the top left panel. Mount panels without boards to the right and below it.
    Look at the wall with the window closed. In shared mode, the display shows the current heading, icon and first value. Large panels have room for another line. Use progress for a bar or chart for recent changes while you are nearby. Open the window to use buttons and input fields.
    Add marquee="on" to screen to scroll a long heading. Set background to blue, green, red, gold or black. Set glow="off" to disable backlighting or wall="off" to keep the contents in the window. The personal, exclusive and observe modes do not show pages on the wall. Never display passwords on a shared page.
    Insert a game cartridge into the top left panel to show the playfield and score while someone plays. A board in that panel sets the screen size. If a section is removed, the display fits on the main panel.

    Use try, raise("reason"), catch and end to recover from errors. Read error in catch. Group state nav.idle and state nav.work separately from state sensor.watch. They share the same operation budget. Use filter(values,keep) and sort(values,score) with a single argument function. For vectors use length, normalize, rotate, localpos and worldpos. GPS is required for coordinate transforms.
    On the same server and channel with the same operator, atomic("ticket",1) increments and returns the counter. compare("busy",0,1) claims a free slot. With sub1 fitted, connect a handheld gizmo via the context menu. child("ping",42) sends an event with payload. Nested sockets are not allowed.

    { "[" }bold]When readings stop[/bold]
    Check ready first. Replace old readings with status and clear the gauge on failure.
    { "[" }mono]on tick
      if read(air1,"ready") then
        level = round(read(air1,"oxygen"))
        data = str(round(read(air1,"pressure"))) + " kPa"
      else
        data = read(air1,"status")
        level = 0
      end
    end[/mono]
    ok means the source is ready. source returns its name. For unlinked, pair again. For denied, check the ID and multitool. For range, move closer or check wifi1 and the server. For offline, check power and the research link. For no_sensors, check alarm sensors. For busy, wait until the next tick. Reading a summary every two seconds is enough.
    Pair sci1 to an artifact analyzer for loaded and report, an anomaly generator for busy and cooldown in seconds, a vessel for linked, a point source for active and rate, or a reverse engineering machine for busy.

    Watch offline, order, fire and evac events. For a one-cell chamber select one door, call station("cycle","out",other,vent) and monitor cycleState. Use cancelCycle to abort.
    machine("cook",10) starts a loaded microwave. Check busy and count. For tool use, grab the tool, select the target and apply.
    note(0,"ding",0.3,60) takes semitones from -12 to 12, a sound, seconds and volume. Choose ding, beep, boop, chime or click. Set the hardware cap with volume=0 to 100.

    { "[" }bold]One button to start and stop[/bold]
    Connect a button and a beacon module. Press once for six seconds of medical lights with a security siren. Press again while active to stop. The tick handler updates two panel variables.
    { "[" }mono]on press button1
      if read(siren1) then
        ok = siren("off")
      else
        ok = siren("medical","security",6)
      end
    end

    on tick
      lamps = read(siren1,"light")
      sound = read(siren1,"sound")
    end[/mono]
    See :help beacon-demo for a panel using lamps and sound. Replace button1 and siren1 throughout if you renamed them.

gizmo-book-robots =
    { "[" }bold]Robotics handbook · 8. Robots and drones[/bold]

    A standard robot carries six items. The walker carries ten at a slower pace. The spider carries four and moves its arm twice as fast. The wheel is a fast courier with three slots.
    A drone carries three items. The orb carries two and has a larger battery. The manta is fastest with one cargo slot. A held item is separate from cargo. Flight uses charge even while hovering. A powered motor lets the drone fly over tables and rails and steer in space.

    { "[" }bold]Navigation[/bold]
    Use drive motor1 follow, selected, home, beacon, patrol or stop. Read speed, arrived, charge, flying, capacity and error from motor1. Install a door controller and insert an ID with access. Use write doorctl1 "auto" 0 for manual control.

    { "[" }bold]Handling an item[/bold]
    Connect arm1, pointer1 and a display. Point at an item next to the robot.

    { "[" }mono]on point pointer1
      target pointed
      grab arm1
    end
    on grabbed arm1
      store arm1
    end
    on failed arm1
      show display1 read(arm1, "error")
    end[/mono]

    Wait for on grabbed before storing. Check busy, item, id, count, result and error. Remove this handler before using take arm1 1 or the robot will put the item back. drop arm1 drops it. give arm1 hands it to a person with a free hand.
    use arm1 uses the held item, apply arm1 uses it on a target and activate arm1 activates the target. throw arm1 throws the held item toward the selected target. throw grab1 throws a pulled object forward.
    Read inventory1 with count, free, capacity, list, slot:1 or find:Multitool. Slots start at one and shift after removal. With eye1 use target item, door, machine, object or nextobject.

    Use a multitool to check power and links. Attach the oscilloscope to see executed lines, variables and pin signals. Pause execution and choose Next event, then press a button or wait for a tick. Disconnecting resumes the program.

    { "[" }bold]Processors and batteries[/bold]
    Choose mini1 for small boards or multi1 for eight signal pins. The pro1 handles 7500 operations per cycle. math1 adds another 1000. eco1 uses 65 percent of normal power. gfx1 refreshes the display twice as often.
    reserve1 provides emergency power. Charge the robot at a station to replenish it. With transfer1, charge() sends up to 30 energy units to a nearby selected battery. dock(1) sends a robot to an available cyborg charger at 18 percent charge.
    Call listen("stop") at least once every 15 seconds to keep watchdog1 from stopping a stalled robot. listen("restart") runs the start handler again.

    { "[" }bold]Making deliveries[/bold]
    With GPS use beacon("base") to save a point and seek("base") to return. Try turn("right"), move forward 2 and speed(0.5). The vision sensor returns sets from scan("item"), scan("tool") and scan("mob"). Check valid(obj) before select(obj). Read property(obj,"name") for a label.
    Add up to 16 stops with queue(obj,5). With priority1 higher numbers go first. Ties use insertion order. Use reserve(obj) for a 20 second claim on the server and unreserve(obj) to release it.
    tool1 speeds up the hand when using a tool. openbox() opens an accessible locker, retrieve() takes an item from it and stow() places a held item in a closed unlocked locker.
    Use a handheld device fitted with clip1 on a loose item. Handlers on carrier "pickup", "drop" and "move" track the item. Detach it from the item menu.
    Click a deployed robot with a hat. Take it back from the robot menu. Hats leave the hand free. Try face("happy") for a smile or task("Delivery") for a job label.

    Select a knife and grab arm1. Select bread and apply arm1. Check "busy" and "error". Use cancel() to stop a long action. Try touch(), alternate(), actions() or verb(name). A recipient has ten seconds to accept offer(). bay("tools") selects a shared cargo compartment. equip("Wrench") exchanges the item in hand. With a puller, select a nearby closed cargo trailer and call hitch(). Use unhitch() to release it. The programmable cart takes a 32-part board and cannot be hitched. Select an incapacitated patient and use strap() to secure them in the medic chair. Select them again and call unstrap() to release them. pilot() identifies a pAI or MMI. magnet(1) anchors a ground robot. shield(1) halves speed and absorbs 60 percent of frontal damage up to 40 points.
    Hold a multitool to configure deny=arm,weapons or allow=arm. Other keys include move, people, station, radio and audio. Set zone=mark at two corners and zone=on to enable bounds. Use zone=off to clear enforcement.
    Try eyes("happy"), emote("wave"), paint("science"), stage("heart") or pet("feed"). Use mood() and react to pet, hug, hit, hat or pickup. Match clocks with rhythm(120) and sound a short note with note(0). For races select a nearby racer on a fixed judge and call finish("start"). At each checkpoint call finish("check",number). At the same starting post call finish("end",count) or finish("top").

    { "[" }bold]Guard post patrol[/bold]
    For the public alert code, fit sec1. To monitor a specific door, pair the case with a Security ID. Check wifi1 coverage when moving away. If ready is zero the door state is unknown. A zero in open alone is insufficient reason to issue an open command.
    Test the route through an anchored scanner gate. Leave a free tile beyond the gate for the robot to stop.

    The medic seat carries one patient. The arm can secure a critical or dead patient. Conscious passengers sit upright. If a patient is critical or dead, the seat folds flat across the centre of the chassis. The straps hold the patient in place. The seat comes back up when the patient recovers. The medic's hat is visible only with the seat empty.

    Beacons and sirens
    The eight robot and drone chassis, scanner gate, programmable cart and alarm support beacons. Other cases cannot turn on either the light or the sound. Connect the module to power and signal. Try siren("medical","security",6) for medical lights and the security helmet sound. The arguments select the lights, sound and duration in seconds.
    Use medical, security or amber for lights. For sound, use medical, security or silent. Try siren("amber","silent",5) for lights only. Call siren("off") to stop immediately.
    Enter sirenlight=security and sirensound=medical separately with a multitool. Then siren(1) uses those defaults for six seconds. Read the current modes with read(siren1,"light") and read(siren1,"sound"). Type :help siren1 for details.
    Duration is limited to 1 to 10 seconds. Wait three seconds after stopping. Repeated calls cannot keep a beacon running for over ten seconds. Setting volume=0 or deny=audio leaves the lights on without sound.
    dock(1,"unload") enables low-power docking and cargo unloading at a gizmo station. dock("now","unload") orders a visit. Tools stay aboard. The robot resumes a valid destination after charging. Listen for docked and undocked.
    Wear your PDA in the ID slot within ten tiles. Use pda("Arrived") for notifications. Reply through the PDA menu and read value in on event "pda".
    Use normal, left, right, happy, surprise, squint, alert, love, sad, angry, sleep, blink or off. eyes("blink") restores the previous expression. Try paint("panel","blue"), paint("number",42) and paint("badge","medical"). Use stage with an icon, slot, coordinates and angle.

    { "[" }bold]The medic in motion[/bold]
    The near light is visible from the side. The two colors swap sides when the medic turns around. Gates, carts and alarms have a single view. See :help siren and :help multitool for configuration.

    The hat stays hidden while the chair is occupied and returns when the rider gets off. If the patient enters critical condition or dies in transit, the chair reclines over the center of the chassis. Leave the patient strapped in. In auto mode the backrest comes up when the patient recovers. Try :help robots and :help dock.

    On a medic chassis write motor1 "seat" "bed" reclines even an empty seat. Use "chair" to sit up or "auto" to restore automatic operation.
    Critical or dead passengers always lie flat. read(motor1, "seat") returns the mode. Read occupied for a rider and reclined for the actual position.

gizmo-book-ui =
    { "[" }bold]Robotics handbook · 9. GizmoUI panels and styles[/bold]

    Type edit, press Esc, run :ui and press i to enter one layout. Write the program in :board. Press Esc before commands. For examples use :help ui name or help ui name in the shell.

    1. Layout   2. Readings   3. Controls   4. Data   5. Dimensions   6. Wall   7. Examples

    Use lowercase tags. Separate attributes by spaces, as in size="16". Do not repeat attributes. Close each pair or use />.

    { "[" }bold]1. Screen and layout[/bold]
    • [bold]screen[/bold]   One root per file. Children stack vertically. Groups control layout. Screen attributes control the theme, viewers and wall output.
    • [bold]page[/bold]   Place directly in screen. The first page opens first. Items outside pages stay visible. In on click use ok = page("main"). Success returns 1.
    • [bold]row[/bold]   Places children left to right.
    • [bold]column[/bold]   Stacks children vertically.
    • [bold]grid[/bold]   Fills columns from left to right, then starts the next row. Put a group inside a cell to combine items.
    • [bold]table[/bold]   Use rows of 1 to 8 cells with equal cell counts and no row background or weights.
    • [bold]scroll[/bold]   Scrolls a tall group independently.
    • [bold]when[/bold]   Shows children while value matches equals. The server checks all parent conditions on input. Hidden content is not private.

    { "[" }bold]2. Appearance and readings[/bold]
    • [bold]style[/bold]   Declare before use and close with />. Set size, color, align, gap and background. A style attribute selects one preset. Explicit attributes always win. Children do not inherit the style.
    • [bold]heading[/bold]   Shows a caption or bound value.
    • [bold]text[/bold]   Put a fixed caption between tags.
    • [bold]icon[/bold]   Use name.
    • [bold]lamp[/bold]   A match lights the colored dot.
    • [bold]readout[/bold]   Adds a space and unit after a value.
    • [bold]progress[/bold]   Shows the fraction from zero to max. With used = 6 the bar fills to 60%. Values are clamped. Non-numeric text gives an empty bar in the window.
    • [bold]meter[/bold]   Works like progress. Supply a number without a percent sign. Add a text element with the same binding to show the exact reading.
    • [bold]chart[/bold]   Shows a bar and the last 48 samples.
    • [bold]log[/bold]   Keeps recent changes in the open window. Skips empty values and consecutive repeats. History resets on page changes or close. Changes between refreshes may be missed.

    { "[" }bold]3. Controls[/bold]
    • [bold]button[/bold]   A press runs on click "go". The input() result is "1". Bind the caption with value. The id stays the same when the caption changes.
    • [bold]switch[/bold]   In on click "lamp" save lit = input(). "1" means on and "0" off. Bind value to restore the state. The caption stays fixed.
    • [bold]input[/bold]   Type up to 80 characters and press Enter.
    • [bold]slider[/bold]   Sends a rounded integer from 0 to max as text. Use level = num(input()) in on click "setpoint". Show the accepted value nearby. The slider does not read value.
    • [bold]select[/bold]   In on click "where" save the selected text with dest = input(). Initialize the variable in on start. Opening the list does not submit a choice.
    • [bold]number[/bold]   Enter an integer between min and max and press Enter.
    • [bold]stepper[/bold]   Minus and plus adjust by step from min. In on click "set" save rate = num(input()) to share the new value with viewers.
    • [bold]tabs[/bold]   Provide 2 to 6 distinct options. In on click "pick" save mode = input(). The active option is disabled. Change the content with when or page().
    • [bold]list[/bold]   Set jobs = "A|B|C".
    • [bold]dpad[/bold]   Each press sends one of up, left, stop, right, down. Read input() in on click "drive". The program handles movement or sends the order.
    • [bold]keypad[/bold]   Each on click "key" sends one digit, clear for C or enter for OK. Build the number and limit its length in code. Do not enter secrets.

    { "[" }bold]4. Data and input limits[/bold]
    • [bold]id[/bold]   Required for styles, pages and controls. Start with a lowercase ASCII letter, then use lowercase letters, digits or _. Maximum 24 characters. Control IDs must be unique across pages.
    • [bold]value[/bold]   Use one name in braces. The window reads count. An explicit field set by ok = screen("count", 6) takes precedence. Used by text, heading, button, switch, progress, meter, chart, when, stepper, tabs, list, lamp, readout and log. Compute expressions in the program.
    • [bold]options[/bold]   Up to 10 choices separated by |. The entire attribute has room for 96 characters. Keep each choice within 80 for submission. Spaces around items are significant.
    • [bold]name[/bold]   Only for icon. Choose ok, alert, power, robot, lock, heart or arrow. Use lowercase.
    • [bold]min[/bold]   For number and stepper the default min is 0. Use an integer between -1000000 and 1000000 strictly below max.
    • [bold]max[/bold]   Integer from 1 to 1000000, default 100. Limits slider, number and stepper. Scales progress, meter and chart without changing the source variable.
    • [bold]step[/bold]   Use 1 to 1000000 up to the difference between max and min. Default 1. This example allows only 1, 4 and 7.
    • [bold]equals[/bold]   For when and lamp a case-sensitive match with a nonempty string. Default "1".
    • [bold]unit[/bold]   Only for readout. Use up to 12 characters. A space before the unit is automatic. Omit unit for a plain value.
    • [bold]lines[/bold]   Keep 2 to 12 entries in log. Default 5. The oldest entry leaves first.

    { "[" }bold]5. Colors and dimensions[/bold]
    • [bold]theme[/bold]   The default station accent is mint. medical uses sky blue, mono white, engineering and industrial gold. Override individual labels with color.
    • [bold]color[/bold]   Text, icons and bars support white, green, red, blue and gold. Only green highlights buttons and switches. Use background for groups.
    • [bold]background[/bold]   Colors a row or column. Can be stored in a style. On screen this sets the wall background. Use black, blue, green, gold or red. Groups have no colored surface by default.
    • [bold]size[/bold]   Choose an integer from 10 to 32 for text and heading. Default 14. Does not resize buttons or wall lettering.
    • [bold]align[/bold]   For text, heading and icon. Use left, center or right. Default left. Aligns content inside its area without reordering columns.
    • [bold]gap[/bold]   From 0 to 24, default 8.
    • [bold]cols[/bold]   Use 1 to 6 columns in grid. Default 2. For aligned columns you can also use a table of matching rows.
    • [bold]weights[/bold]   One integer per row child separated by commas.
    • [bold]height[/bold]   The scroll viewport height ranges from 48 to 480.

    { "[" }bold]6. Viewers, wall and network[/bold]
    • [bold]mode[/bold]   The default shared mode shares the page. In personal each viewer turns pages independently but shares data. exclusive admits one operator. In observe the first controls and the rest watch. Up to 8 viewers.
    • [bold]wall[/bold]   Defaults to on. Wall output requires shared. With off the window remains available. The wall shows a heading, main reading, detail, icon and bar. Use controls in the window.
    • [bold]tiles[/bold]   The default size is 1x1. Also accepts 2x1, 1x2, 2x2, 3x2 and 4x2. Mount adjacent panels. With north up, put a board in the top left and leave the rest empty. The display adapts to your view and keeps text upright as you rotate the camera. An incomplete array falls back to one tile.
    • [bold]glow[/bold]   Controls the glow of the wall image. Default on. Set off to disable. The board still needs power.
    • [bold]marquee[/bold]   Defaults to off.
    • [bold]mount[/bold]   Hold the display and click an empty wall section. Remove it with a wrench. Place a multi-tile board at top left.
    • [bold]network[/bold]   Connect wifi1 on both boards. Set the same channel, different address fields and the destination to. Receive with on signal wifi1. Range 10 tiles or the whole grid with a powered anchored server. An address does not verify permissions.
    • [bold]limits[/bold]   Layout up to 24000 characters. Nodes, labels and controls up to 128, 64 and 64 or 192, 96 and 80 with graphics. Depth 8, pages 16. Captions and bound values up to 96 characters. Input up to 80. Leave 0.15 seconds between presses.

    Read input() during on click. A keypad costs 12 controls, dpad 5, list 8, stepper 2 and tabs one per option. Avoid double spaces, controls and block graphics.

    { "[" }bold]7. Worked examples[/bold]
    Save :board with :w cargo and :ui with :w cargo_ui. Use :e cargo and :e cargo_ui to load them. Check :preview. In :board use :make and :flash.

    { "[" }bold]Medical sign   :ui[/bold]
    { "[" }mono]<screen theme="medical" gap="12">
      <style id="title" size="24" color="white"/>
      <style id="line" size="16" color="green"/>
      <style id="room" background="black" gap="6"/>
      <row background="blue">
        <heading style="title">Medical</heading>
        <text style="line" align="right">Reception open</text>
      </row>
      <row gap="10">
        <column style="room">
          <text>DESK 01</text>
          <text style="line">Check-in</text>
          <text color="white">At the entrance</text>
        </column>
        <column style="room">
          <text>DESK 02</text>
          <text style="line" color="gold">Examination</text>
          <text color="white">On the right</text>
        </column>
      </row>
      <column background="red">
        <heading color="red" size="18">Urgent care</heading>
        <text color="white">Keep the medic lane clear.</text>
      </column>
      <text align="center">Routine care in order of arrival</text>
    </screen>[/mono]

    { "[" }bold]Crate counter   :ui[/bold]
    { "[" }mono]<screen theme="engineering" gap="12">
      <style id="big" color="white" size="27"/>
      <style id="tile" gap="4" background="black"/>
      <row background="gold">
        <heading size="21">Cargo bay</heading>
        <text align="right" color="white">STORE 04</text>
      </row>
      <row gap="10">
        <column style="tile">
          <text>CRATES</text>
          <text style="big" value="{ "{" }count{ "}" }"/>
        </column>
        <column style="tile" background="green">
          <text color="green">AVAILABLE</text>
          <text style="big" value="{ "{" }free{ "}" }"/>
        </column>
        <column style="tile" background="blue">
          <text color="blue">CAPACITY</text>
          <text style="big">10</text>
        </column>
      </row>
      <progress color="gold" value="{ "{" }count{ "}" }" max="10"/>
      <text size="16" color="white" value="{ "{" }status{ "}" }"/>
      <row>
        <button id="take">Taken</button>
        <button id="add" color="green">Received</button>
      </row>
    </screen>[/mono]

    { "[" }bold]:board[/bold]
    { "[" }mono]on start
      count = 0
      free = 10
      status = "Shift start"
    end

    on click "add"
      count = min(10, count + 1)
      free = 10 - count
      status = "Receiving"
    end

    on click "take"
      count = max(0, count - 1)
      free = 10 - count
      status = "Dispatch"
    end[/mono]

    { "[" }bold]Delivery draft   :ui[/bold]
    { "[" }mono]<screen theme="station" gap="12">
      <style id="answer" color="white" size="18"/>
      <row background="green">
        <heading size="21">Delivery</heading>
        <text align="right">REQUEST / DRAFT</text>
      </row>
      <row>
        <column gap="6">
          <text>DESTINATION</text>
          <select id="where" options="Bar|Medical|Cargo"/>
        </column>
        <column gap="6">
          <text>CONTENTS</text>
          <input id="note"/>
        </column>
      </row>
      <column background="blue">
        <text color="blue">RECIPIENT</text>
        <text style="answer" value="{ "{" }dest{ "}" }"/>
        <text color="blue">GOODS</text>
        <text style="answer" value="{ "{" }message{ "}" }"/>
      </column>
      <text color="gold">Press Enter to confirm the note</text>
    </screen>[/mono]

    { "[" }bold]:board[/bold]
    { "[" }mono]on start
      dest = "Choose a department"
      message = "Add a note"
    end

    on click "where"
      dest = input()
    end

    on click "note"
      message = input()
    end[/mono]

    { "[" }bold]Two pages   :ui[/bold]
    { "[" }mono]<screen mode="personal" theme="mono">
      <style id="title" color="gold" size="21"/>
      <style id="step" background="black" gap="4"/>
      <page id="main" gap="12">
        <heading style="title">Shift guide</heading>
        <column background="blue">
          <text color="blue">CARGO / RECEIVING</text>
          <text>Check labels before unloading.</text>
        </column>
        <button id="more" color="green">Delivering cargo</button>
      </page>
      <page id="cargo" gap="12">
        <row background="gold">
          <heading style="title">Receiving cargo</heading>
          <text align="right">02 / 02</text>
        </row>
        <column style="step">
          <text color="blue">01 / UNLOADING</text>
          <text size="17">Leave the crates by the desk.</text>
        </column>
        <column style="step" background="green">
          <text color="green">02 / SIGNATURE</text>
          <text size="17">Give the form to a cargo technician.</text>
        </column>
        <button id="back">Back</button>
      </page>
    </screen>[/mono]

    { "[" }bold]:board[/bold]
    { "[" }mono]on click "more"
      ok = page("cargo")
    end

    on click "back"
      ok = page("main")
    end[/mono]

    { "[" }bold]Store. Keep the counter layout   :board[/bold]
    { "[" }mono]on start
      write wifi1 "channel" "cargo"
      write wifi1 "address" "store"
      write wifi1 "to" "hall"
      count = 0
      free = 10
      status = "Shift start"
    end

    on click "add"
      count = min(10, count + 1)
      free = 10 - count
      status = "Receiving"
    end

    on click "take"
      count = max(0, count - 1)
      free = 10 - count
      status = "Dispatch"
    end

    on signal wifi1
      if signal == "check" then
        send wifi1 str(count)
      end
    end[/mono]

    { "[" }bold]Hall. Two adjacent panels   :ui[/bold]
    { "[" }mono]<screen mode="shared" tiles="2x1" wall="on" gap="12">
      <style id="value" size="28" color="white"/>
      <row background="blue">
        <heading size="21" color="white">Cargo</heading>
        <text align="right" color="blue">CHANNEL / cargo</text>
      </row>
      <row>
        <column background="green">
          <text>CRATES IN STOCK</text>
          <text style="value" value="{ "{" }count{ "}" }"/>
        </column>
        <column background="black">
          <text color="gold">SOURCE</text>
          <text style="value">store</text>
        </column>
      </row>
      <meter color="green" max="10" value="{ "{" }count{ "}" }"/>
      <text color="gold" value="{ "{" }status{ "}" }"/>
      <button id="refresh" color="green">Request count</button>
    </screen>[/mono]

    { "[" }bold]:board[/bold]
    { "[" }mono]on start
      write wifi1 "channel" "cargo"
      write wifi1 "address" "hall"
      write wifi1 "to" "store"
      count = "?"
      status = "No data"
    end

    on click "refresh"
      status = "Waiting for reply"
      send wifi1 "check"
    end

    on signal wifi1
      if read(wifi1,"sender") == "store" then
        count = min(10, max(0, num(signal)))
        status = "Warehouse replied"
      end
    end[/mono]

    Connect wifi1 on both boards. Press Received six times at the warehouse. Press Request count in the hallway to see 6. Repeat to refresh.

    Try :example dispatch for jobs, :example batch for quantities or :example pilot to send commands via wifi1. Save both files first.

ent-BoxGizmoBooks = Gizmos for Beginners box set
    .desc = Eleven books for the research workshop. Start with the green volume to build a light. The black book with an orange bookmark covers GizmoHUB. The turquoise book with a question mark covers Vim.
ent-BookGizmoHub = Gizmos for Beginners, Vol. 10. Saving and sharing with GizmoHUB
    .desc = Schematics, boards, games and libraries. From your first save to publication and feedback.
ent-BookGizmoVim = Gizmos for Beginners, Vol. 11. Vim, from typing to quitting
    .desc = Open here if the cursor moves when you try to type. Includes a practice exercise and a quick reference.

gizmo-book-hub =
    { "[" }bold]Gizmos for Beginners · 10[/bold]
    { "[" }bold]Saving and sharing with GizmoHUB[/bold]

    You just built a pocket light. Tomorrow somebody will want another one. Save the wiring while you still remember where that yellow trace goes.

    { "[" }bold]I just want to save my work[/bold]
    1. Press GizmoHUB on your machine, type hub in sh, or press Esc in the editor and enter :hub.
    2. Open Mine, then New repository. Call it Workshop and click Create private. Think of a repository as a folder with a history of your changes.
    3. Open Workshop. Choose Add file if needed, enter a name and pick what to save. On the assembly table choose Save schematic.
    4. Open the saved version. Can you see the button and the LED in the right places? You can take the board off the table now.

    HUB uses the same SS14 account you signed into in the launcher. If you need more time in Science jobs or a linked Discord account, the HUB window will tell you. You can still build, program, flash boards and play games without access. Saving to the HUB and getting projects from it require access.

    Saved something on this server before HUB arrived? Look for Archive under My repositories. It holds your old programs, games, panels and schematics. Only you can see this archive until you share it.

    { "[" }bold]Schematic or board?[/bold]
    A schematic shows the parts, traces, vias and pin labels. You can preview it even with an empty table. To build a copy, put a suitable blank board on the table, load the schematic and confirm the layout. Bring your own parts, copper and solder.

    Want to share the program as well? Insert the soldered board into a terminal. Run :make, then :flash. Open GizmoHUB and save from the board. The snapshot contains the schematic, firmware, blocks and panel. If you skip :flash, your latest edits will still be in the editor.

    Your partner can get the schematic from that version on the assembly table. After soldering, insert the new board into the terminal and load the code and UI from the same version. Check the part names and run :make followed by :flash.

    { "[" }bold]All I need is the panel[/bold]
    Open Explore and pick GizmoUI. The preview uses sample data. After loading, use :preview and compare the button IDs with the on click handlers in your own program.

    To share just your panel, open :ui and choose Save UI in the HUB. For the program use :board and Save code. The command :w lamp opens the save window with lamp as the name. Pick a repository and confirm the save.

    { "[" }bold]Pixel has two HUB buttons[/bold]
    The top button saves the game with all levels, code and UI. The button inside the map editor saves a single map for use in another level. Check the whole game and build to the cartridge when you want to update the playable copy.

    { "[" }bold]Going back to the version that worked[/bold]
    Open Mine. Choose a repository, file and version. Check the preview. If loading would replace your draft, save anything you want to keep under a separate name before confirming.

    Did your light stop working after a change? Open its history, load a working version and save it again to make it the latest. Deleting a file removes its entire history.

    { "[" }bold]Saving code and UI together[/bold]
    Prepare the program and panel in the editor. Return to sh with :q. Enter these commands one at a time.

    init rover
    add code main
    add ui panel
    status
    push

    If rover already exists, type use rover instead of init rover. Each add takes a snapshot of the text. If you make another edit, repeat add. Check the list with status. Use reset to clear the list and keep the editor text.

    On another terminal enter use rover, then pull code main and pull ui panel. Check any draft before you confirm a replacement with pull! code main.

    { "[" }bold]Nuggets to go[/bold]
    If two devices need the same function, give them a library. Type these lines in a blank program.

    { "[" }mono]function bonus(n)
      return n * 2
    end[/mono]

    Open your repository, choose Add file, name it points and save it to Nuggets. Keep handlers such as on start in the main program.

    In the other project open :nuggets, choose the author and version and click pull. The library appears in My Nuggets. Put include points at the very top of your program, without a colon. Inside an event handler, amount = bonus(5) gives 10.

    To use version 3, pull it first and write include points v3. After an update, pull again and run :make and :flash. In sh, libs lists your copies and drop points removes your copy.

    { "[" }bold]Sharing a working project[/bold]
    Write down the case, the parts and a quick test. For instance, “Handheld case, battery, processor, button and LED. Press once to switch the light on, then again to switch it off.”

    Check all the versions before publishing. Other members will be able to see the file history and issues. Choose Publish in the project controls and confirm. Use status and push! for later changes to public projects in sh.

    Found a bug? Open Issues and select New issue. Give the author something to reproduce. “Version 3. The light stays on after the second press.” The author can close, reject or reopen an issue.

    { "[" }bold]Where to look next[/bold]
    Liked takes you back to work you liked. Fork gives you a copy to experiment with. Top sorts by likes. Community contains copies of specific versions picked by administrators, with the original authors credited.

    Open Learn or enter :learn to explore the pocket light, panels and games. In Stations, choose a map, find a department, pick a GPS slot and copy the code into a handler. The marker points to a beacon. Check that the spot is accessible before sending a robot there.

    Try :help save, :help git or :help nuggets. If you need a hand with the editor, look for the turquoise book, volume 11.

gizmo-book-vim =
    { "[" }bold]Gizmos for Beginners · 11[/bold]
    { "[" }bold]Vim. From typing to quitting[/bold]

    { "[" }bold]Help, I am stuck[/bold]
    To type, click the code, press Esc and then lowercase i. Look for INSERT at the bottom.
    To leave, press Esc, type :q and press Enter. That takes you back to sh.
    Deleted a line by mistake? Press Esc and then u. To redo, enter :redo and press Enter.
    To clear everything, press Esc and enter :clear. Undo with u while you still have the same document open.
    To save, press Ctrl+S or press Esc and enter :w lamp. Pick your repository and confirm in GizmoHUB.
    To put your program on the board, enter :make and then :flash. Press Enter after each command.

    { "[" }bold]Why does typing move my cursor?[/bold]
    The word at the bottom tells you what the editor expects.
    NORMAL. Keys move the cursor and edit the text. Try the arrows.
    INSERT. You can type. Enter starts a new line.
    VISUAL. Select text one character at a time.
    V-LINE. Select whole lines.

    Press Esc whenever you lose track. You are back in NORMAL. An uppercase G means Shift+G. To type gg, tap lowercase g twice, with no space or Enter between the letters.

    { "[" }bold]Practice on a pocket light[/bold]
    Insert a soldered board into a terminal. In sh enter pins. Look for the button and LED. In this example their names are button1 and light1. Substitute your own names if needed.

    In sh enter edit. If you see somebody else's program, use a board of your own for practice. In an empty editor press i and type these lines.

    { "[" }mono]on press button1
      out light1 1
    end[/mono]

    Press Esc, type :make and press Enter. Once the check passes, run :flash. Put the board into a case and press the button to switch the light on.

    If :make appeared inside the program, you were in INSERT. Backspace over the extra text, press Esc and try again. If you see sh, open edit first.

    { "[" }bold]Change one digit[/bold]
    Press Esc, type :2 and press Enter. On the second line press $ to reach the last character. Press r and then 0. Check that the line now ends in zero. Press u to restore the one.

    Press uppercase A to append text to the line. Lowercase o creates a line below and uppercase O creates one above. You can start typing right away. Press Esc when done.

    { "[" }bold]Select everything and delete it[/bold]
    Use :clear for a quick reset. To see the selection before deleting, try this instead.
    1. Press Esc and type gg to reach the first line.
    2. Press uppercase V to select the entire first line.
    3. Press uppercase G to extend the selection to the end.
    4. Press d to delete, y to copy or Esc to cancel.

    The complete sequence is ggVGd. Try it on your light program and immediately press u. All three lines should come back.

    { "[" }bold]Moving two lines[/bold]
    Put the cursor on the first of the two lines. Press uppercase V and the down arrow. Press d to cut. Move to the line you want the pair to follow and press p. Uppercase P puts the lines above the cursor.

    Use yy and p to duplicate a line. Undo with u. Use dd to cut one line or 3dd to cut three. The most recent cut goes into the editor's register.

    To change one word, put the cursor on it, type ciw and enter the new word. Press Esc to finish. Use x to remove one character under the cursor.

    { "[" }bold]Where did I put that timer?[/bold]
    Press Esc, type /timer and press Enter. Press n for the next match or uppercase N for the previous one. Use ?timer to search backwards. Searches are case sensitive.

    With the cursor on a word, press * to find it again. The 0 key takes you to the start of the line and $ to the end. Use :27 to go to line 27. Use w and b to move between words.

    { "[" }bold]Renaming a variable[/bold]
    In :board, enter :rename lamp hall. This changes identifiers but leaves quoted strings and comments alone. Run :make to check the result.

    For a simple replacement on this line enter :s/red/green/. To replace every match in the entire document, enter :%s/red/green/g. This also changes parts of words. Undo with u if needed.

    { "[" }bold]Where did my work go?[/bold]
    Your draft stays in the terminal while the same board is inserted. Leaving with :q does not save it.
    Open :hub to save a project. See the black book, volume 10, for version history and libraries.
    The :flash command writes the board. Use :cmp to compare the text with the firmware.

    { "[" }bold]When a check fails[/bold]
    Enter :errors to see the list again. Start with the first error. Check the line number and the end at the bottom of the handler. Use :format to tidy the indentation in a board program.
    Use :help parts for the part list and :help button1 for that particular button. Scroll with the arrows or Page Down. Press Esc to go back.
    Open :ui to edit the panel. Check it with :preview. Return to :board, run :make and then :flash.
