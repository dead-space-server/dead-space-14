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

    { "[" }bold]3. Etch[/bold]
    Save the layout and transfer the board to the etching bath. You need at least 20 units of sulfuric or fluorosulfuric acid. One cycle uses 10 units. Lower the board into the bath. Pull it out when the indicator enters the green zone, then eject it.

    Early removal leaves copper bridges. Waiting too long eats away traces. Watch the gauge because the two acids work at different speeds.

    { "[" }bold]4. Solder[/bold]
    Return the board to the workbench and add the iron and solder. Start soldering. Hold the left mouse button on a pin. Right-click in the first green zone while still holding the left button. Release the left button in the second green zone.

    Check the back of the board for missed joints before you finish. Each part uses one unit of solder regardless of its pin count. Examine the board to confirm it is soldered. Take it to the programming terminal with volume two.

gizmo-book-language =
    { "[" }bold]Gizmos for Beginners · 2[/bold]
    { "[" }bold]GizmoScript. From button to program[/bold]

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

    Press Esc. Run :board, then :make. Check the part names, quotes and closing end statements if you see an error. Save a copy with :w lamp. Run :flash to write the program to your board. Use :cmp to compare the two copies. Look for same.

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
    help   Show a quick guide.
    pins   List part names and connections.
    trace   Review recent board events.
    edit   Open the editor.
    blocks   Open the block editor.
    disk   Manage disks and eject the board.
    ls   List files.
    load lamp   Load the file lamp.

    { "[" }bold]Editor commands after Esc[/bold]
    :board   Use board mode.
    :make   Check the program.
    :w lamp   Save the file lamp.
    :e lamp   Open the file lamp.
    :flash   Write to the board.
    :cmp   Compare the editor and board.
    :q   Leave the editor.

    { "[" }bold]PDA games[/bold]
    Insert a game cartridge into the terminal. In the editor, press Esc and run :game, then :flashcart. Move the cartridge to your PDA. Play straight from the cartridge or choose Install and take it out. If the PDA still runs an older version, uninstall it and install the new one.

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
    Use write tts1 "whisper" 1 to whisper, or write tts1 "mute" 1 to keep only the text. Set either to 0 to turn it off. Leave two seconds between lines.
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
    read(gps1, "beacon") returns the selected number. read(gps1, "result") returns 1 if the last GPS command succeeded. Folding keeps waypoints on the board. Flashing erases them. Patrol skips inaccessible stops and halts after a full pass without reaching any stop.

    { "[" }bold]Copying a program[/bold]
    Insert a programmed board and disk. Run backup to overwrite the program on the disk. Swap in a compatible soldered board and run restore.

    { "[" }bold]Operation and service[/bold]
    Remove the door card and choose a nearby crew member in the robot menu to transfer control. Only the operator or research staff can fold the robot. Research access allows emergency stop and restart. Use a multitool to see status and errors. 0V marks missing power and a minus sign marks a missing CPU link.
    With charger1 installed, dock at a cyborg recharger. read(charger1) returns charge in percent and read(charger1, "docked") checks docking. Without this module, driving does not consume charge.
    Run cam in sh to list your robot cameras, then cam 1 to view the first. Close the window or run cam off to disconnect. The camera disconnects if the robot moves more than 15 tiles from the terminal.
    Use read(id1, "access:Research") to check a person's access. For doors, install a door controller, hold a loose ID and insert it through the robot menu. Use target pointed inside on point pointer1, then door open within reach of the door. The ID must have access.
    Label the remote buttons with write button1 "label" "Start" and give each its own on press handler. To share coordinates, fit GPS and a radio on both devices. Use write radio1 "gps" 1 and send radio1 "here". In on signal radio1 on the other device check the message and sender, then write gps1 "receive" 2. If read(gps1, "result") returns 1, use drive motor1 beacon.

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
    Use the disk on the affected machine. Keep it in hand and stand still for four seconds. Moving interrupts the process. A successful cure gives ten minutes of protection. You can reuse the disk on nearby machines.

    A wrong cure leaves the infection in place. Check the symptoms and try the matching disk. A clean machine also gets protection.

    To cure an infected programming terminal, use the matching antivirus disk on it and stand still until treatment finishes. A healthy terminal accepts the disk for writing as usual.
