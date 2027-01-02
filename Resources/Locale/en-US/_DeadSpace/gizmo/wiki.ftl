# Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

gizmo-wiki-window = Robotics handbook
gizmo-wiki-instruments = Link a station instrument
gizmo-wiki-instruments-info =
    Print an air alarm interface on the Gizmo 3D printer. Wire + and - to power and s to a free processor pin.
    Flash the board and install it in a case. With an atmospherics ID, use the case on an air alarm. Wait for confirmation and check ready on air1.
gizmo-wiki-service = Rename a case or replace a board
gizmo-wiki-service-info =
    Use a Research ID or a PDA holding one on the case. Rename the case or remove the board. Only you can service it while it is open.
    Use the ID again to close it. Check links and power after replacing the board.
gizmo-wiki-share = Show a teammate your code
gizmo-wiki-share-info =
    Open the terminal first. Ask a teammate to open it too. Your title shows live and theirs shows view. They see commands and edits as you type.
    Close your window to hand over control. Save your draft to GizmoHub before removing the board.
gizmo-wiki-selection = Search and select
gizmo-wiki-selection-info =
    Press Esc, type /timer and press Enter. Use n for the next match and N for the previous one. Search backwards with ?timer. Case matters.
    Type ggVG to select all lines. Press y to copy or d to delete. Undo a deletion with u.
gizmo-wiki-operator = Hand over a robot
gizmo-wiki-operator-info =
    Remove the door access card. Select a nearby crew member in the robot menu to hand over control. The operator or a researcher can fold the robot.
    Use a multitool to check the mode and last error. 0V means no power. An emergency stop and restart require a Research ID.
gizmo-wiki-radio = Radio and station channels
gizmo-wiki-radio-info =
    Use radio1 between Gizmos. To reach the crew, fit com1 and insert an encryption key in the powered case. Use a screwdriver to remove the key.
    Choose a channel from channels. Enable listen. The signal field reports reception over the last 15 seconds.
gizmo-wiki-transfer = Copy code and markup
gizmo-wiki-transfer-info =
    Insert the source board in a terminal. In your GizmoHub project enter a name and choose From board. Insert a second board, load the code and panel, check part names and run :flash.
    To save two open buffers together, return to sh with :q. Run init rover, add main, add ui panel and status in order. Review the list. Run push to save both files in the project.
gizmo-wiki-starter = FIRST PROJECT   /   5 STEPS
gizmo-wiki-build = Build a flashlight
gizmo-wiki-start = Get started
gizmo-wiki-circuit = Circuit
gizmo-wiki-choose = What do you want to build?
gizmo-wiki-pick-controller = Set up a controller
gizmo-wiki-note-controller = Camera and WASD
gizmo-wiki-pick-panel = Make a panel
gizmo-wiki-note-panel = Buttons and readings
gizmo-wiki-pick-game = Create a game
gizmo-wiki-note-game = Maps and cartridges
gizmo-wiki-question-editor = How do I type in Vim?
gizmo-wiki-question-wifi = How do I link two boards over Wi-Fi?
gizmo-wiki-question-access = How do I grant department access?
gizmo-wiki-question-problems = Why is the board not working?
gizmo-wiki-step-first = Parts
gizmo-wiki-step-wiring = Traces
gizmo-wiki-step-solder = Solder
gizmo-wiki-step-delay = Code
gizmo-wiki-step-flash = Flash
gizmo-wiki-need-battery = Battery
gizmo-wiki-need-processor = Processor
gizmo-wiki-need-button = Button
gizmo-wiki-need-light = LED
gizmo-wiki-tools = You also need an eight-part board, a soldering iron, four units of solder and a handheld case.
gizmo-wiki-place = Insert the blank and the four parts into the workbench. Put the battery at the top, processor in the middle, button on the left and LED on the right. Leave space for traces.
gizmo-wiki-template = View the circuit in the GizmoHub lesson
gizmo-wiki-program = Program
gizmo-wiki-game-code = Game
gizmo-wiki-layout = Layout
gizmo-wiki-clear = Clear search
gizmo-wiki-save = Bookmark
gizmo-wiki-saved = Bookmarks
gizmo-wiki-remove = Remove bookmark
gizmo-wiki-session = Bookmarks last until you quit the game
gizmo-wiki-no-saved = Open an article and select Bookmark to keep it here until you quit the game.
gizmo-wiki-guides = GUIDES
gizmo-wiki-reference = REFERENCE
gizmo-wiki-all = All lessons
gizmo-wiki-enter = Enter opens the first result
gizmo-wiki-home = Home
gizmo-wiki-search = Search articles and code
gizmo-wiki-find = Search
gizmo-wiki-matches = Search results
gizmo-wiki-empty = No results. Try wifi1, :flash or camera.
gizmo-wiki-prev = Back
gizmo-wiki-next = Forward
gizmo-wiki-see = Related pages
gizmo-wiki-copy = Copy
gizmo-wiki-copied = Copied
gizmo-wiki-open = Open in GizmoHub
gizmo-wiki-path = Where to find it
gizmo-wiki-welcome = Getting started
gizmo-wiki-try = Common questions
gizmo-wiki-more = More results
gizmo-wiki-contents = Sections
gizmo-wiki-installed = On the board
gizmo-wiki-code = Example
gizmo-wiki-intro = A button turns the LED on for five seconds.
gizmo-wiki-hardware = Assembly and flashing
gizmo-wiki-terminal = Terminal
gizmo-wiki-vim = Vim
gizmo-wiki-script = GizmoScript
gizmo-wiki-ui = GizmoUI
gizmo-wiki-robots = Robots and machines
gizmo-wiki-network = Networking and access
gizmo-wiki-games = Games
gizmo-wiki-hub = GizmoHub
gizmo-wiki-parts = Parts
gizmo-wiki-widgets = GizmoUI elements
gizmo-wiki-functions = Functions
gizmo-wiki-samples = Code examples
gizmo-wiki-lessons = GizmoHub lessons
gizmo-wiki-hardware-info = From a blank board to a working device.
gizmo-wiki-terminal-info = Type shell commands without a leading colon.
gizmo-wiki-vim-info = Press Esc before typing a command that starts with a colon.
gizmo-wiki-script-info = A program consists of event handlers and functions.
gizmo-wiki-ui-info = Write markup in :ui and event handlers in :board.
gizmo-wiki-robots-info = Movement, handling items, charging and production.
gizmo-wiki-network-info = Controllers, Wi-Fi, PDAs and user permissions.
gizmo-wiki-games-info = Create a game in Pixel or in :game mode.
gizmo-wiki-hub-info = Open circuits at the workbench, programs at the terminal and games in Pixel.
gizmo-wiki-parts-info = Part numbers depend on the board. Check them with help parts.
gizmo-wiki-widgets-info = Select a tag or attribute. In Vim, use :help ui followed by its name.
gizmo-wiki-functions-info = Pick a group and open a function. To go straight to a function, search for its name with parentheses, such as round().
gizmo-wiki-purpose = What it does
gizmo-wiki-usage = How to use it
gizmo-wiki-connection = Pins
gizmo-wiki-example-ledger = Wrench   Ivan   12:05
gizmo-wiki-commands = Commands and events
gizmo-wiki-fields = Fields for read()
gizmo-wiki-details = More details
gizmo-wiki-syntax = Syntax
gizmo-wiki-arguments = Arguments and result
gizmo-wiki-limits-note = Limits and special cases
gizmo-wiki-preview = Preview
gizmo-wiki-world-preview = Open this page during a round to preview the element with game data.
gizmo-wiki-samples-info = Copy :board code and :ui markup separately. Check the part names on your board.
gizmo-wiki-lessons-info = Choose a lesson to view it in GizmoHub. Opening a lesson leaves your draft unchanged.
gizmo-wiki-first = First flashlight
gizmo-wiki-first-info =
    Get an eight-part board, battery module, microcontroller, button, LED, soldering iron, four units of solder and a handheld case.
    Insert the board and parts into the workbench. Open the flashlight lesson in GizmoHub or route the traces by hand.
    Solder the parts, move the board to the terminal and flash it. Insert it into the case and test the button.
gizmo-wiki-wiring = Power and signal
gizmo-wiki-wiring-info =
    Connect battery positive to the processor, button and LED. Connect negative to the processor and LED. The button only has + and s.
    Route button s to io5 and LED s to io2. Keep the two signals separate. Use a via to cross on another layer.
gizmo-wiki-solder = Soldering and copies
gizmo-wiki-solder-info =
    Insert the iron and solder, then start soldering. Hold the left mouse button on a pin. Right-click in the first green zone and release the left button in the second. Repeat for each pin.
    Check both sides of the board and finish soldering. A turquoise strip marks a soldered part. Desolder it before moving it.
    Open GizmoHub on the bench, select a circuit and version, insert a blank and confirm the layout. Each copy needs its own parts and solder.
gizmo-wiki-flash = Flash a board
gizmo-wiki-flash-info =
    Open the board in the terminal with edit and :board. If you already pasted your code, press Esc. Add markup in :ui for devices with a panel.
    Run :make. Use :errors to find and fix the first error. Check the code again.
    Run :flash and wait for it to finish. Move the board to the case. Test that the flashlight turns off five seconds after pressing its button.
gizmo-wiki-problems = Troubleshoot a board
gizmo-wiki-problems-info =
    Run help parts. Check processor power, solder joints and signal traces. Match program names to the parts on your board.
    Check the event. on start fires at launch, on press button1 waits for a press. Repeat :make and :flash after edits.
gizmo-wiki-shell = The sh shell
gizmo-wiki-shell-info =
    Use help to list commands, help parts to list board parts and help wifi1 to inspect a module.
    Use edit for Vim, blocks for blocks, play for games, disk for storage and set for settings.
    Type wiki for the index or wiki wifi1 for a module. Use learn for GizmoHub lessons.
gizmo-wiki-blocks = Block programs
gizmo-wiki-blocks-info =
    Run blocks. Start with an event, add an action and select a part. Give the button and LED separate signal lines.
    Open Learn in GizmoHub and select a basic device to see a working program. Save your draft before replacing it.
gizmo-wiki-sim = Test before flashing
gizmo-wiki-sim-info =
    In Vim run :sim. Use :sim press button1 to press the button and :sim tick to advance time. Use :mock atmos1 pressure 90 to test a sensor.
    Add an item with :sim add item 3 2 and a wall with :sim add wall 4 2. Run :sim reset to clear the scene.
gizmo-wiki-antivirus = Antivirus disk
gizmo-wiki-antivirus-info =
    Insert a disk in a working terminal and type disk in sh. No board is needed. Choose a cure that matches the symptoms and leave the disk inside until the minigame ends.
    For cure spider click the spider four times. For cure glitch select the intact words for channel, power and signal in that order.
    Use the finished disk on the machine. A successful cure provides 15 minutes of protection. The disk is reusable.
gizmo-wiki-safety = Check an unfamiliar board
gizmo-wiki-safety-info =
    Review the parts and program before installation. Check startup actions and incoming network commands.
    If behaviour changes, remove the board. Compare its program to a saved version. Flash a known version to restore it.
gizmo-wiki-editor = Getting started in Vim
gizmo-wiki-editor-info =
    Run edit in the terminal. Press i, enter text and press Esc. Type commands with a leading colon and press Enter to run them.
    Use :w lamp to open the save dialog for lamp. Confirm in GizmoHub. Use :q to return to the shell.
gizmo-wiki-keys = Navigation and editing
gizmo-wiki-keys-info =
    In normal mode use h j k l to move, gg and G for the first and last lines, or :12 for line 12.
    Use $ to reach the end of a line, r0 to replace a character with 0 and u to undo. Use dd to delete a line, yy to copy it and p to paste.
    Clear the buffer with :clear. Undo with u.
gizmo-wiki-modes = Code, markup and games
gizmo-wiki-modes-info =
    Switch to :board for a board program, :ui for GizmoUI and :game for a game. Check a panel with :preview.
    Save your work before loading examples. Use :example air for an atmospheric display with code and markup. The command :example! air replaces the draft.
gizmo-wiki-errors = Find an error
gizmo-wiki-errors-info =
    Run :make and :errors. Jump to the line by number. Check quotes, part names and the closing end.
    Use :step to advance one step. Rename with :rename old new and check unused names with :unused.
gizmo-wiki-events = Events
gizmo-wiki-events-info =
    Start a handler with on and finish it with end. Use on start at launch and on tick for repeated work.
    Use on press button1 for a physical button or on click "check" for a panel button. Match the part name to the board and the id to the markup.
gizmo-wiki-triggers = Sensors and thresholds
gizmo-wiki-triggers-info =
    Read pressure with read(atmos1, "pressure"). Use on below atmos1.pressure 90 or on above atmos1.pressure 120 to react to a threshold.
    In on change gps1.x delta 1 cooldown 2, delta sets the minimum change and cooldown sets the delay in seconds.
gizmo-wiki-variables = Variables and conditions
gizmo-wiki-variables-info =
    Set the initial value in on start. Use visits = visits + 1 to count one more visit. Use == to compare.
    The branch if lit == 0 then runs for zero. The else branch handles other values. End the condition and handler with separate end lines.
gizmo-wiki-procedures = Writing functions
gizmo-wiki-procedures-info =
    Declare a function outside event handlers. List parameters in parentheses. Use return to send back a value. Close the function with end.
    Calling average(10, 20) passes 10 to a and 20 to b. The function returns 15 and the handler stores it in result.
    Use 0 to 4 distinct parameters. Pass exactly that many arguments. Without return the result is 0. Calls can nest up to 12 levels deep.
    Choose a unique name. Avoid part names, structures and built-in functions.
gizmo-wiki-messages = Custom events
gizmo-wiki-messages-info =
    Use emit to pass data to another handler in the same program. In the example, an order contains a name and quantity. The delivery handler receives both.
    For separate boards, fit a Wi-Fi module to each.
gizmo-wiki-panel = First panel
gizmo-wiki-panel-info =
    Open :ui. Put text and a button inside screen. Bind a label to a program variable with value. Set the button name with id.
    Handle on click in :board. Read the field with input(). Use :preview, then :make and :flash.
gizmo-wiki-display = On-board display
gizmo-wiki-display-info =
    Wire + and - to power and s to the processor. For a short message use show display1 "OK". For a panel, add markup in :ui.
    Use the case in hand or open its controls from the menu. The panel only appears in a window. Use a wall display for a public readout.
gizmo-wiki-wall = Wall displays and LED
gizmo-wiki-wall-info =
    Set mode="shared" and wall="on" on screen for a public readout. Press E on any section to open the full window. Use wall="off" for the window alone.
    For tiles="2x1", hang two displays side by side. With north up, place the board on the left. Leave the other section empty.
    Use ok = led("green") in the program. Use 0 for off and "auto" to restore the usual colour.
gizmo-wiki-style = Layout and style
gizmo-wiki-style-info =
    Use row and column to position elements. Set spacing with gap. Put shared colours and sizes in style, then refer to its name on each element.
    Try skin="orbit" and accent="#66E5CE" on screen for a dark panel. Check long captions in :preview.
gizmo-wiki-navigation = Pages and viewers
gizmo-wiki-navigation-info =
    Put each page inside page. Call ok = page("cargo") in a button handler. Match the page name.
    In shared mode everyone sees the same page. In personal each viewer navigates separately but data stays shared. Exclusive admits one user. In observe the first viewer controls the panel.
gizmo-wiki-motion = Drive and GPS
gizmo-wiki-motion-info =
    Fit a motor and GPS. Use move("back", 4) to reverse four tiles. The medic keeps its heading and lights the floor behind it.
    Use write gps1 "map:2" vector(40, -7) to save a map point. Check read(gps1, "result"). Find department coordinates under Stations in GizmoHub.
gizmo-wiki-manipulator = Manipulator
gizmo-wiki-manipulator-info =
    Pick a target. Use grab arm1 to pick up an item, store arm1 to put it away and apply arm1 to use it on the target.
    Wait for on grabbed arm1 before storing. On failed arm1 read read(arm1, "error"). Check the distance and available space.
gizmo-wiki-dock = Charging and unloading
gizmo-wiki-dock-info =
    Leave a clear path to the charging station. Call dock("now","unload") to return immediately or dock(1,"unload") to return at low charge.
    Tools stay in the cassette. After charging the robot resumes its target if available.
gizmo-wiki-factory = Production line
gizmo-wiki-factory-info =
    Link each machine interface to its machine. Use one operator, the ore channel and an anchored Gizmo server on the same grid.
    Test sorting and transfer first. Supply iron and coal to the processor. Move steel to the autolathe, request a wrench and clear the output.
gizmo-wiki-cases = Cases and embedded controllers
gizmo-wiki-cases-info =
    For a flashlight or medkit, fit usb1 to the board and put it in an embedded controller. Install the controller in the item.
    Anchor a safe before use. Link a door controller to a specific airlock. Check access separately for each action.
gizmo-wiki-wifi = Wi-Fi and addresses
gizmo-wiki-wifi-info =
    Fit wifi1 on both boards. Set the same channel and distinct address values. Set to to the recipient address. The store board answers hall on the cargo channel.
    Normal range is 10 tiles. A Gizmo server extends coverage to the same grid. Check delivered and skipped after sending.
gizmo-wiki-controller = Robot controller
gizmo-wiki-controller-info =
    Fit Wi-Fi on the controller and robot. Give the robot a motor and camera. Touch the controller to your robot. An explicit to address takes priority.
    Open the controller and click the video. Move with WASD and steer with the mouse. Space sends action in the example. Press Esc to release controls.
    Set mode="keys" on pilot for custom input. The handler receives w:down, w:up or aim:90.
gizmo-wiki-video = Camera on a wall

gizmo-wiki-settings = Constants and settings
gizmo-wiki-settings-info =
    Use const for a fixed value and config for a board setting. Settings support number, text and bool.
    In this example the switch enables a step of 2. The min function caps the result at limit. Disable enabled to leave the result at 0.
    Text declarations accept up to 80 characters. Put settings and constants before handlers.
gizmo-wiki-loops = Loops and branches
gizmo-wiki-loops-info =
    Use repeat for a known number of iterations, while to check a condition before each step and for n in scores to visit a collection. Use continue to skip a step and break to exit.
    Loops allow up to 64 steps. A larger repeat count is capped at 64. If a while condition is still true after 64 steps, the program reports an error.
    The example adds 2 three times. The switch chooses case 6 and sets result to 1. The else branch runs when no value matches.
gizmo-wiki-statemachine = Operating modes with state
gizmo-wiki-statemachine-info =
    An enum gives names to numbers. A state block contains commands. The active block runs every tick, starting with the first declared state.
    On the first tick idle writes 1 and selects ready with goto. Starting on the next tick ready writes 2. The remaining lines of a block still run after goto.
    Use dotted names like lamp.off and lamp.onlight for independent state groups. A program can have up to 16 state blocks.
gizmo-wiki-waiting = Delayed events and waiting
gizmo-wiki-waiting-info =
    Use after wake 5 to trigger on event wake in 5 seconds while the program keeps running. In the example result changes from 0 to 1.
    Delays range from 0.1 to 3600 seconds. Schedule up to 16 distinct events. Using after again with the same name replaces the deadline.
    Use await press inside a handler to resume on the next button press. Only one wait can be active, for up to 30 seconds. Functions cannot use await.
gizmo-wiki-schematic = Board layout
gizmo-wiki-copper = Copper
gizmo-wiki-highlight = Highlight a net
gizmo-wiki-positive = +  Power
gizmo-wiki-negative = −  Ground
gizmo-wiki-back-layer = −  Ground on back
gizmo-wiki-open-nuggets = Open Nuggets
gizmo-wiki-scope = Local variables
gizmo-wiki-scope-info =
    A function looks for parameters and local variables first. If it finds no match, it reads a global variable.
    Assigning total inside nextvalue creates a local variable. The function reads the global step and returns 12. Outside the function total is still 10.
    To save the new number, assign the result in the handler. For example, total = nextvalue(total).
gizmo-wiki-oop = OOP in GizmoScript
gizmo-wiki-oop-info =
    Store data in a structure and write separate functions for actions. GizmoScript has no classes, inheritance or methods such as first.advance().
    Create two counters with different steps. Pass the first one to advance(first). The function changes its value field.
    After the call first.value and result are both 2. The second counter still has second.value equal to 10.
gizmo-wiki-records = Structures and references
gizmo-wiki-records-info =
    List the fields after the structure name. Supply values in the same order. In lampstate(1), lit is 1 and the omitted level defaults to 0.
    Assigning alias = lamp gives the same structure another name. Writing alias.lit = 0 changes lamp.lit too. Call lampstate again for an independent lamp.
    A program can define up to 16 structures with 1 to 16 fields each. Supply up to 4 values at creation. Use dot notation for the rest. You cannot add new fields later.
gizmo-wiki-states = Enumerations and states
gizmo-wiki-states-info =
    Name states with enum. Numbering starts at 0 and increases by one. Here phase.idle is 0, phase.ready is 1 and phase.sent is 2.
    Store the current state in a variable. Compare it with == and assign a new state with =. Each enumeration holds 1 to 16 names.
gizmo-wiki-callbacks = Passing a function
gizmo-wiki-callbacks-info =
    Pass the function name to filter without parentheses. For each item filter calls high with one argument.
    Both 2 and 3 pass the n > 1 check. The scores set keeps those two numbers and result is 2. Calling high(3) directly would test just one number.
gizmo-wiki-nuggets = Create a Nugget
gizmo-wiki-nuggets-info =
    A Nugget stores functions for other programs. Open :board in Vim and put the example in a separate file. Include at least one function. Remove event handlers and lines starting with a colon.
    Enter :hub. In Mine create or open your project. Choose Add file, enter points and select To Nuggets.
    Start the name with a letter. Use up to 16 characters from a-z, digits and underscores. Code is limited to 8000 characters and 500 lines with up to 200 characters each.
    Here points is the library name and bonus is the function. Open Use a Nugget for the calling program.
gizmo-wiki-include = Use a Nugget
gizmo-wiki-include-info =
    Enter :nuggets in Vim. Find points, check the author and version and select pull. A copy will appear in My Nuggets.
    Put include points before the handlers in your board program. You can now call bonus from the library. In this example result becomes 10.
    Check the program with :make. If the library is missing, compare the name after include with My Nuggets. Open Local libraries to try the example without installing it.
gizmo-wiki-versions = Library versions
gizmo-wiki-versions-info =
    The directive include points uses the installed copy. To update it, select a version in Nuggets and pull again. Confirm when replacing a copy with the same name.
    Use include points v3 to pin a revision. Install revision 3 first. Other revisions will not match.
    Building includes the library code in the program. Count it towards the board size limits.
gizmo-wiki-libraries = Local libraries
gizmo-wiki-libraries-info =
    Paste the whole example into :board. The import points directive loads the block between :lib points and :endlib at the bottom of the file. Try bonus(5) without GizmoHub. The result is 10.
    For libraries downloaded with pull, use include to bundle the installed code. The import directive alone does not bundle it.
    Use up to 12 libraries with dependencies up to 5 levels deep. Avoid dependency cycles and duplicate function names.
gizmo-wiki-gamekeys = Game keys and score
gizmo-wiki-gamekeys-info =
    In sprite games check held left inside on tick. While the player holds left the sprite moves 3 units left on each tick.
    Read the current score with score. Use score 1 to add one point. Both work without parentheses. Award points as shown in hit() to win at 5.
gizmo-wiki-gamequeries = Game functions
gizmo-wiki-gamequeries-info = Sprite games support x, y and hit. The remaining functions read cells on a top-down map. Use them in the :script section of the map. The top left cell is at 1, 1.
gizmo-wiki-video-info =
    Fit Wi-Fi to the wall display. Touch it with a controller paired to a robot. The controller can be removed afterwards.
    Add camera to a shared panel. Enable wall="on" for a public feed. Maximum camera range is 15 tiles.
gizmo-wiki-access = Department access
gizmo-wiki-access-info =
    Use access="Medical" on a button for medical staff. In the click handler check access(actor(), "Medical") before performing the action.
    To keep the display public, restrict just the controls. Try two different ID cards.
gizmo-wiki-pda = PDA app
gizmo-wiki-pda-info =
    Install a PDA link module and touch your PDA to your Gizmo. Hold the PDA or wear it in the ID slot. Refresh the list in the Gizmos app and open the panel.
    Set the title on screen. Range is 10 tiles. Item slots are available on the device itself.
gizmo-wiki-game = First game
gizmo-wiki-game-info =
    In Pixel open Learn in GizmoHub and select a game. Load the sample, check the whole game and run it.
    In Vim open :game. In an empty file use :snake, :make game and :run. Pause with :pause.
gizmo-wiki-maps = Maps and rooms
gizmo-wiki-maps-info =
    In an empty file use :map and :mapedit. Use :mapedit 2 for level two. In room mode left-click to place corners and right-click to undo the last one.
    Cells start at 1, 1 at the top left. X increases right and Y down. Use :run 3 2 to test from cell 3, 2. Use :inspect to see the event and variables.
gizmo-wiki-platforms = Platform game
gizmo-wiki-platforms-info =
    Choose Platformer in :mapedit. Set theme side for a blank map. Place platforms from the start to exit X.
    Use A and D to move, W to jump and S to drop through a platform. Shift speeds up and E opens a door.
gizmo-wiki-topdown = Top-down games
gizmo-wiki-topdown-info =
    In Pixel select 2D and the factory lesson. Put a right-facing belt in the gap before the furnace. Use Q and E to choose a building and R to rotate.
    The map has terrain, building and cargo layers. Read batch and product in on delivery when cargo arrives.
gizmo-wiki-hud = Game interface
gizmo-wiki-hud-info =
    Open :hud or use :hud 2 for level two. In a game file, :hud follows the code. A map is optional.
    Use dock on screen to set the position. Use top or bottom to replace the standard panel, overlay to draw over the game or full for the entire window. Use cells for a grid.
gizmo-wiki-campaign = Game logic and levels
gizmo-wiki-campaign-info =
    In Objects put stage lab and title Laboratory on separate lines. Add global coins to carry the counter across levels.
    Use win for the next level or travel lab for a later level named lab. Use checkpoint to save progress.
    In Code choose a sound by name. Preview it, then insert it.
gizmo-wiki-cartridge = Cartridge and console
gizmo-wiki-cartridge-info =
    Insert a cartridge. Run :make game and :flashcart in Vim or build the checked game in Pixel.
    Put the cartridge in a controller and activate it in hand. The game takes priority until you remove the cartridge.
gizmo-wiki-learn = Find an example
gizmo-wiki-learn-info =
    Enter learn in the shell or :learn in Vim. Select Learn in GizmoHub.
    Basic devices have circuits and blocks. Programs and GizmoUI has code and markup. Games has levels and game interfaces.
    Choose a lesson in the Wiki and open it in GizmoHub. Use Pixel to load a game or the workbench for a circuit.
gizmo-wiki-projects = Save and version files
gizmo-wiki-projects-info =
    Open hub in the shell or :hub in Vim. Create a private project under Mine. Name and save it. To load a file, choose a version and check the preview first.
    From board reads the installed firmware. Flash editor changes with :flash first. Publishing a project makes its history visible to other users.
gizmo-wiki-git = Project commands in sh
gizmo-wiki-git-info =
    Use init rover for a new private project or use rover for an existing one. The command add main stages the current text as main.
    Review changes before sending. Use help git for a command list. Quote names containing spaces.
gizmo-wiki-lamp = Switch on an LED
gizmo-wiki-lamp-info = Button button1 turns on light1. It stays on.
gizmo-wiki-delay = Five-second flashlight
gizmo-wiki-delay-info = Insert the board in the terminal. Type edit, press Esc and enter :board. Click Copy. Press i in the empty editor, then Ctrl+V. The offlamp timer turns the light off after five seconds.
gizmo-wiki-toggle = Toggle an LED
gizmo-wiki-toggle-info = Each press switches lit between 0 and 1. The LED follows its value.
gizmo-wiki-greet = Greeting
gizmo-wiki-greet-info = Connect a scanner and speaker1. The speaker greets the scanned person.
gizmo-wiki-order = Order event
gizmo-wiki-order-info = Declare an order structure and pass its fields with emit. The first line lists the fields.
gizmo-wiki-shift = Shift clock
gizmo-wiki-shift-info = Fit shift1. During evacuation the shuttle time replaces the shift duration.
gizmo-wiki-visits = Visitor counter
gizmo-wiki-visits-info = Each scan triggers on scan and increases the count on display1.
gizmo-wiki-weapon = Detector light
gizmo-wiki-weapon-info = Connect detector1 and light1. A weapon detection turns the light on.
gizmo-wiki-voice = Speech synthesis
gizmo-wiki-voice-info = Fit tts1. At startup the board selects a voice and speaks.
gizmo-wiki-patrol = Waypoints
gizmo-wiki-patrol-info = Point at tiles with pointer1. Check that gps1 records three points.
gizmo-wiki-pressure = Pressure drop
gizmo-wiki-pressure-info = Use atmos1 and display1 to warn about a sudden pressure drop.
gizmo-wiki-average = Two-reading average
gizmo-wiki-average-info = The function returns the mean of two atmos1 readings.
gizmo-wiki-loop = Loop over a set
gizmo-wiki-loop-info = The set removes the duplicate 2. The continue statement skips 3.
gizmo-wiki-click = Panel click
gizmo-wiki-click-info = Add a button with id="check". Pressing it sets status to OK.
gizmo-wiki-catch = Handle an error
gizmo-wiki-catch-info = Calling raise transfers control to catch. The error message stays in reason.
gizmo-wiki-air = Atmospheric data
gizmo-wiki-air-info = Check ready on air1 before reading oxygen and pressure.
gizmo-wiki-siren = Warning lights
gizmo-wiki-siren-info = Fit button1 and siren1. Press the button to toggle lights and sound.
gizmo-wiki-storeitem = Pick up an item
gizmo-wiki-storeitem-info = Point with pointer1 and wait for arm1 to grab the item. Check storage and read errors on display1.
gizmo-wiki-apply = Use a tool
gizmo-wiki-apply-info = Select a tool and press button1. Select the target and press again.
gizmo-wiki-med = Medical directory
gizmo-wiki-med-info = Paste into :ui. The text is part of the markup. Edit the names and use :preview.
gizmo-wiki-counter = Capacity counter
gizmo-wiki-counter-info = Paste code into :board and markup into :ui. Buttons update occupied and free slots.
gizmo-wiki-delivery = Delivery form
gizmo-wiki-delivery-info = Select a department and enter a note. Both handlers read their field with input().
gizmo-wiki-pages = Two pages
gizmo-wiki-pages-info = Buttons change the page for the user who clicked. Open with two viewers to test.
gizmo-wiki-warehouse = Wireless store
gizmo-wiki-warehouse-info = Fit wifi1 and flash the store board with the code and markup below. Use the hall display example on the other board.
gizmo-wiki-hall = Hall display
gizmo-wiki-hall-info = Fit wifi1. Flash the store program on the other board. Press refresh on the display to request a count.
gizmo-wiki-bonus = The points library
gizmo-wiki-bonus-info = Save the function as points in Nuggets. Once included, bonus(5) returns 10.
gizmo-wiki-math = Numbers and time
gizmo-wiki-math-info = Round with round. Limit values with min and max.
gizmo-wiki-strings = Strings
gizmo-wiki-strings-info = Convert numbers with str. Check for a substring with contains.
gizmo-wiki-collections = Collections
gizmo-wiki-collections-info = Lists keep order and sets discard duplicates. Use a dictionary to look up a key.
gizmo-wiki-vectors = Coordinates
gizmo-wiki-vectors-info = Create a point with vector and measure distance with distance.
gizmo-wiki-users = Users and screens
gizmo-wiki-users-info = Check permissions with access. Use input() for the control value.
gizmo-wiki-signals = Signals and data
gizmo-wiki-signals-info = Use the network or a bus to pass data. Read a part by name and field.
gizmo-wiki-robotics = Robot control
gizmo-wiki-robotics-info = Check the route first. Set the speed with speed.
gizmo-wiki-items = Targets and items
gizmo-wiki-items-info = Select an item first. Use valid to recheck the target before acting.
gizmo-wiki-devices = Station and equipment
gizmo-wiki-devices-info = Use a linked machine interface. Check machine power.
gizmo-wiki-effects = Sound, light and expressions
gizmo-wiki-effects-info = Check the required part for each action. Use siren for a warning light.
gizmo-wiki-control = Program control
gizmo-wiki-control-info = Use sleep to wait for an event. Catch errors from raise with catch.
gizmo-hub-title-plotva = Plotva
gizmo-hub-lesson-plotva = Fit GPS, microphone, motor, speech synthesis, beacons and face drive to the medic. Choose a destination and check the map coordinates.
gizmo-hub-title-locker = Department safe
gizmo-hub-lesson-locker = Anchor the safe. Check Engineering and Medical slots. Click with an item to deposit or with an empty hand to withdraw.
gizmo-hub-title-flashlight = Embedded flashlight controller
gizmo-hub-lesson-embedded = Install a controller with usb1 in a flashlight. Pick it up and drop it to test the light.
gizmo-hub-title-kit = Smart medkit
gizmo-hub-lesson-kit = Install a controller with usb1 in a medkit. Examine it to check the item count and supplies.
gizmo-hub-title-gate = Airlock control
gizmo-hub-lesson-gate = Link doorctl1 to an airlock. Test opening and closing with engineering access.
gizmo-hub-title-lamp = Directional light
gizmo-hub-lesson-lamp = Connect light1. Set colour, brightness, transition time and beam angle.
gizmo-hub-title-fill = Tank filling
gizmo-hub-lesson-fill = Install a machine interface and an Atmospherics ID. Select a canister with a tank. The target pressure is 300 kPa.
gizmo-hub-title-route = Ore sorting
gizmo-hub-lesson-route = Fit port1 and Wi-Fi. Iron ore and coal go north. Other items go east.
gizmo-hub-title-transfer = Machine transfer
gizmo-hub-lesson-transfer = Fit arm1. Place the source to the west and receiver to the east. Clear the output before starting.
gizmo-hub-title-forge = Steel smelting
gizmo-hub-lesson-forge = Link the machine interface to an ore processor. Fit Wi-Fi and supply iron and coal.
gizmo-hub-title-line = Autolathe queue
gizmo-hub-lesson-line = Link a machine interface to an autolathe and install Wi-Fi. Supply steel and order a wrench.
gizmo-hub-title-ship = Cargo dispatch
gizmo-hub-lesson-ship = Link the machine interface to a disposal unit and add Wi-Fi. The counter tracks dispatch starts.
