# Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

gizmo-arcade-hangar = DOOM • Hangar
gizmo-arcade-castle = Wolfenstein 3D • Castle
gizmo-arcade-health = HP {$hp}%   ARM {$armor}%   AMMO {$ammo}
gizmo-arcade-keys = WASD move  Arrows turn  E use  Space fire  V view  M map  P pause
gizmo-arcade-focus = Click the game to control it
gizmo-arcade-lift = Find the lift and press E inside.
gizmo-arcade-switch = Use the switch beyond EXIT.
gizmo-arcade-help = Enter a single loadmap line in an empty :game buffer. Check with :make game. Use :run to preview or :flashcart to write. The 3D printer also has ready-made cartridges.
gizmo-arcade-gun-0 = Fist
gizmo-arcade-gun-1 = Pistol
gizmo-arcade-gun-2 = Shotgun
gizmo-arcade-gun-3 = Automatic
gizmo-arcade-gun-4 = Launcher
gizmo-arcade-gun-5 = Multitool
gizmo-arcade-hint-1 = Face the target and step closer.
gizmo-arcade-hint-2 = Item collected
gizmo-arcade-hint-3 = Out of ammo
gizmo-arcade-hint-4 = Secret found
gizmo-arcade-status-1 = Level complete
gizmo-arcade-status-2 = Game over
gizmo-arcade-status-3 = Secret exit
gizmo-arcade-status-4 = Paused   P to resume
ent-GizmoGameCartridgeHangar = DOOM • Hangar
    .desc = Insert into a display or PDA. Press V to switch graphics.
ent-GizmoGameCartridgeCastle = Wolfenstein 3D • Castle
    .desc = Insert into a display or PDA. Press V to switch graphics.

gizmo-map-busy = Save your file, leave :ui and open an empty file. To replace the current text use :map! with the level name.
gizmo-map-error-size = Use up to 64 rows of equal width, up to 64 cells each. Check for empty rows.
gizmo-map-error-symbol = Unknown or duplicate map symbol. See :help map.
gizmo-map-error-number = Check the number and its range.
gizmo-map-error-format = Check map sections and arguments with :help map.
gizmo-map-error-start = Provide exactly one spawn point.
gizmo-map-error-budget = Limit exceeded. Use up to 32 doors, 24 enemies, 192 objects and 1024 edges.
gizmo-map-error-border = Close the perimeter with walls. You may place exit X in the wall.
gizmo-map-error-exit = Provide a route from spawn to the wall with exit X.
gizmo-map-error-door = Leave a floor cell between doors.
gizmo-map-error-position = Position outside a room, inside a door or too close to a wall.
gizmo-guide-map =
    Run :map in an empty buffer for a first person game.
    :map WL6 opens the full castle. :map E1M1 opens the hangar object list.
    :map! replaces the current text. Save your changes first.
    :make game checks, :run plays, :flashcart writes the cartridge.
    :design sets rules. Choose theme doom or theme wolf for art and weapons.
    After :map enter a 3×3 to 64×64 grid enclosed by walls.
    # wall, . floor, P spawn, X exit switch on a wall, E soldier, D door, S secret.
    W weapon, + health, A ammo. For doom use I imp, B barrel, ~ acid.
    For wolf use R dead guard, F elite, K dog, H medkit, L lift, Y and Z secrets. Place ! by a secret exit.
    Use 2..9 and a b c for castle walls. Lowercase d..v place scenery.
    In :design assign a symbol with a rule such as tile P spawn east
    tile # wall STARTAN3   tile D door BIGDOOR2   tile X exit SW1STRTN
    tile Z enemy imp 80   tile G item shotgun   tile T floor 16
    Write one rule per line. Use wall names W1..W12 for wolf.
    Doom floor heights range from -64 to 64. You can climb 24 units at once.
    For the original hangar keep base E1M1 and :objects. Set position and angle with start 1056 -3616 90.
    Coordinates use DOOM units. Add imp 1056 -3456 80 or move an existing enemy.
    To change a wall finish insert paint BROWN1 TEKWALL1 before :objects.
    Up to 32000 characters, 32 doors, 192 objects including 24 enemies and 1024 edges.
    Press V as the player to change the wall display. Each spectator can switch their own window independently.
    In :design use skin guard fox to change a soldier into a fox. Set tile T decor plant 40 and place T on the map.
    In theme doom, tile E enemy guard 30 48 sets 30 health on a floor at height 48. Shots cross open passages regardless of floor level.
    Put sector and vertex after base E1M1 and before :objects. Inspect the original sector with :geo 40.
    sector 40 0 96 200 sets the sector number, floor, ceiling and light. Doors and moving sectors 59 and 70 cannot be edited.
    vertex 1088 -3680 1096 -3680 moves a shared corner. Move up to 16 corners by up to 256 units each. Walls must not cross.
    Add decor 1056 -3540 plant in :objects. See :help sprites for details.

gizmo-sprite-search = Search names or RSI
gizmo-sprite-path = Insert reference
gizmo-sprite-empty = No matches
gizmo-sprite-file = Open :game first
gizmo-map-locked = Door or moving sector
gizmo-map-error-geometry = Check corners and heights. Use :geo with the sector number to see original coordinates.
gizmo-map-error-picture = Unknown sprite. Use :sprites to select an entry.
gizmo-guide-sprites =
    Run sprites in sh or :sprites in the editor. Add a search term, such as :sprites fox or :sprites tools.
    Use the arrows to change pages. Press a name to insert it. The # button inserts the quoted reference.
    Use sprite pet 60 80 fox in a :game event. Here is the full reference form.
    sprite pet 60 80 "Mobs/Animals/fox.rsi#fox"
    In :design, skin guard fox changes the soldier's appearance while keeping its health and behavior.
    Add tile T decor plant 40 and place T on the map. Height is 4 to 64. You can walk through decorations.
    In the hangar use decor 1056 -3540 plant under :objects. Choose up to 16 different pictures per map.
    Use only catalog names or exact case-sensitive references.

gizmo-studio-title = Gizmo   /   Map editor
gizmo-studio-pen = Pen
gizmo-studio-rect = Outline
gizmo-studio-fill = Fill
gizmo-studio-pick = Pick
gizmo-studio-pan = Pan
gizmo-studio-objects = Objects
gizmo-studio-undo = Undo
gizmo-studio-redo = Redo
gizmo-studio-tiles = Map tiles
gizmo-studio-wall = Wall
gizmo-studio-floor = Floor
gizmo-studio-door = Door
gizmo-studio-secret = Secret
gizmo-studio-spawn = Start
gizmo-studio-exit = Exit
gizmo-studio-enemy = Enemy
gizmo-studio-gun = Weapon
gizmo-studio-ammo = Ammo
gizmo-studio-health = Medkit
gizmo-studio-acid = Acid
gizmo-studio-barrel = Barrel
gizmo-studio-new = Size and theme
gizmo-studio-create = New map
gizmo-studio-validate = Check route
gizmo-studio-from = Start at cell
gizmo-studio-test = Pick start
gizmo-studio-play = Play
gizmo-studio-code = To code
gizmo-studio-art = Sprite or key
gizmo-studio-id = Unique object name
gizmo-studio-place = Place
gizmo-studio-hint = Left click to draw, right click to erase. Scroll to zoom. Cyan dots mark objects.
gizmo-studio-fromhint = Click a clear tile. The original spawn is preserved.
gizmo-studio-fields = Use a-z, digits and _ for names. For zone type width and height separated by a space. For door enter an optional key name. See :sprites for pictures.
gizmo-studio-size = Width and height must be between 3 and 64 tiles
gizmo-studio-valid = Map ready. Route length including doors
gizmo-studio-library = My maps
gizmo-studio-game = Game levels
gizmo-studio-mapname = Map name
gizmo-studio-gamename = Game name
gizmo-studio-save = Save
gizmo-studio-refresh = Refresh
gizmo-studio-load = Load
gizmo-studio-delete = Delete
gizmo-studio-link = Add selected map
gizmo-studio-up = Up
gizmo-studio-down = Down
gizmo-studio-remove = Remove
gizmo-studio-bind = Link
gizmo-studio-unlink = Unlink
gizmo-studio-assemble = Build game in editor
gizmo-studio-snapshot = Uses the saved maps. Run :flashcart and reissue the cartridge after edits.
gizmo-studio-empty = Select map
gizmo-studio-nogame = New game
gizmo-studio-choose = Select a saved map. A game can contain up to 16 levels.
gizmo-studio-levels = Order
gizmo-studio-name = Start with a letter. Use a-z, digits and _. Up to 24 characters.
gizmo-studio-savefirst = Save changes and link the level order to the game before building.
gizmo-studio-ok = Done
gizmo-studio-no-game = Run a map in the terminal first
gizmo-studio-busy = Wait half a second and try again
gizmo-studio-confirm = Click again to confirm
gizmo-studio-replace = The build replaces the game text. Build again to confirm.
gizmo-studio-single = Open a tile map, the hangar or a :rooms plan. Use :mapedit 2 for the second level.
gizmo-studio-linked = This map is in use. Remove it from the level list and link the game again.
gizmo-studio-missing = Map or game missing. Refresh the list.
gizmo-studio-storage = Library unavailable. Keep the draft open.
gizmo-studio-stale = Library changed. Review the refreshed list and try again.
gizmo-studio-limit = The game exceeds the project limits of 32,000 characters, 1,600 lines, 200 characters per line and 16 levels.

gizmo-guide-studio =
    Open ? on the Pixel machine for examples.
    Build a project in the Pixel game terminal
    In GizmoHUB save code, interface and levels as a single game
    Check the whole game, then run it. Insert a cartridge to write the build
    See :help platform for jumping, platforms and explosions
    For sectors, diagonal walls and the hangar, see :help rooms
    :mapedit opens the grid editor. Use :mapedit 2 for the second level
    Use GizmoHUB in the map editor to store one level
    Use GizmoHUB in the header to store a full game. Build writes a cartridge
    :run 3 2 tests from a cell. :inspect pauses and lists events and values
    X right, Y down. The top left cell is 1 1
    Add :rules after the grid. Examples use names, coordinates and pictures
    put red 3 2 key gold    door gate 5 2 red    zone room 6 2 3 4
    put doc 4 3 npc medibot    put panel 6 5 button terminal
    put wolf 8 3 guard bear    enemy wolf 50 2 4 330 12 guard
    Modes hunt guard flee passive. Each tile is 64 units across
    weapon 2 25 3 48 -   slot, damage, cooldown in ticks, ammo, picture
    anim panel use battery terminal   phases idle walk shot use dead
    :script supports on start, tick, timer, exit and named events
    on enter room, leave, pickup, interact, use, death. Finish each with end
    open close lock unlock for doors. spawn hide for objects
    give take heal damage armor ammo score light message win lose
    sound gun_laser 65. Select an effect in the sound atlas. Volume 0..100.
    :hud   :help hud   :crew   :sudoku   :snake
    Q select, X consume, F torch, E interact
    :next separates levels. Set goal script in :rules for a custom victory

gizmo-studio-keys = WASD walk   E interact   Q bag   X item   F light   V view   M map   P pause
gizmo-studio-locked = The door is locked

gizmo-settings-title = Gizmo  /  Board settings
gizmo-settings-parameters = Program parameters
gizmo-settings-enabled = Enabled
gizmo-settings-reset = Reset
gizmo-settings-defaults = Reset all
gizmo-settings-apply = Save to board
gizmo-settings-hardware = Separate hardware command
gizmo-settings-run = Run
gizmo-settings-field = Check field
gizmo-settings-denied = Disabled
gizmo-settings-stale = Open the settings with your multitool again
gizmo-settings-command = Check the command and module
gizmo-settings-busy = Wait and save again
gizmo-studio-project = Save project
gizmo-studio-order = Level count changed. Check the order in the map editor
gizmo-studio-duplicate = Two copies of the same map differ. Rename one of them
gizmo-studio-sudoku = Use :sudoku! or :snake! to replace the current text
gizmo-studio-hudhint = Open a game or enter :game followed by :hud
gizmo-studio-projectsave = Saved project
gizmo-studio-filename = Open :hub and enter a name

gizmo-crew-title = Gizmo  /  Characters
gizmo-crew-manifest = Station manifest
gizmo-crew-find = Name or job
gizmo-crew-refresh = Refresh
gizmo-crew-take = Capture
gizmo-crew-hint = Saves the current appearance and clothing
gizmo-crew-library = Professions and my snapshots
gizmo-crew-copy = Copy ID
gizmo-crew-copied = Paste this ID into the sprite field
gizmo-crew-insert = Insert into game
gizmo-crew-empty = No one found
gizmo-crew-absent = Refresh the list. Character or ID is unavailable
gizmo-crew-full = Library full (32 snapshots)
gizmo-crew-busy = Wait half a second and try again
gizmo-crew-storage = Unable to save snapshot
gizmo-crew-saved = Snapshot saved
gizmo-crew-crew_chief = Chief engineer
gizmo-crew-crew_engineer = Engineer
gizmo-crew-crew_doctor = Doctor
gizmo-crew-crew_clown = Clown
gizmo-crew-crew_security = Security officer
gizmo-crew-crew_chef = Chef
gizmo-crew-crew_botanist = Botanist

gizmo-guide-game-ui =
    :hud opens the game UI. :hud 2 opens the second level layout.
    Start with :sudoku or :snake in an empty editor.
    In :game put :hud after the code. No map required.
    <screen dock="bottom"><readout value="{ "{" }health{ "}" }" unit="HP"/></screen>
    top and bottom replace the status bar. overlay keeps the original.
    full fills the window. cells grids go up to 16 by 16.
    <cells id="area" cols="3" rows="2" value="{ "{" }field{ "}" }" tiles="mint,apple"/>
    field = "12...." draws a block and apple. Omit tiles for digits.
    <dpad id="pad" up="W" left="A" stop="Pause" right="D" down="S"/>
    layout="line" arranges buttons in one row. Values stay up, left, stop, right, down.
    on click area sets zero-based uicell, one-based uix and uiy, text uivalue.
    FPS fields include health, armor, ammo, kills, gun, level, message.
    :crew captures an outfit from the manifest. Use its ID in sprite or put.
    sprite doc 60 80 crew_doctor   /   put doc 3 2 npc crew_doctor
    Use :hub to pick a repository. Enter a name and click Save game.
gizmo-guide-settings =
    Before the first on declare config number low = 10
    config bool and config text are also available.
    Use a multitool to edit fields and save them to the board.
    Reset a field or the whole form, then save.
    Hardware commands use a separate line.

gizmo-map-error-rooms = Draw a closed room first
gizmo-map-error-overlap = Walls intersect or rooms overlap

gizmo-studio-normal = Normal
gizmo-studio-rooms = Rooms
gizmo-studio-select = Sector
gizmo-studio-vertex = Vertices
gizmo-studio-room = Room
gizmo-studio-close = Close loop
gizmo-studio-plans = Sector maps
gizmo-studio-blank = From scratch
gizmo-studio-example = Room example
gizmo-studio-base = Hangar
gizmo-studio-grid = Tile map
gizmo-studio-snap = Snap
gizmo-studio-ceiling = Ceiling
gizmo-studio-light = Light
gizmo-studio-apply = Apply
gizmo-studio-drop = Delete sector
gizmo-studio-restore = Reset sector
gizmo-studio-newroom = New room
gizmo-studio-verify = Validate
gizmo-studio-at = Play here
gizmo-studio-sectors = Sectors
gizmo-studio-values = Floor from -256 to 256, ceiling up to 512. Leave at least 56 units of clearance. Light from 0 to 255.
gizmo-studio-extra = Enter start angle from -360 to 360, enemy health from 1 to 500, or a :sprites name for decor.
gizmo-studio-vertices = Use 3 to 16 different corners. Click the first point to close the loop.
gizmo-studio-near = Drag a wall endpoint. Scroll to zoom in.
gizmo-studio-outer = Choose an outer wall of a regular room for the exit.
gizmo-studio-tool-select = Pick a sector, set heights and light on the left and press Apply. Right drag to pan, scroll to zoom.
gizmo-studio-tool-vertex = Drag a corner to move all attached walls. Scroll to zoom at the cursor.
gizmo-studio-tool-room = Click to add corners, right click to undo a point. Click the first point to close. Shared walls become passages.
gizmo-studio-tool-exit = Click an outer wall to toggle an exit switch.
gizmo-studio-tool-objects = Click to place, drag to move, right click to remove. Set start angle, health or sprite name on the right.
gizmo-studio-tool-pan = Drag to pan. Scroll to zoom, press 1:1 to fit the level.
gizmo-studio-tool-test = Click a clear spot inside a room. Testing keeps the original spawn point.

gizmo-guide-rooms =
    :mapedit edits the current level. For the hangar use :map E1M1 and :mapedit
    Choose From scratch or Room example. Snap sets the grid spacing
    Room. Click to place corners, right click to undo the last one
    Click the first point to close. A shared wall becomes a passage
    Draw a narrow room between halls and use door or secret for a door
    Sector. Set floor, ceiling and light and press Apply
    Steps up to 24, room height at least 56, passages wider than 24
    Vertices. Drag a corner. In the hangar move up to 16 vertices by 256 units each
    Objects. Set start angle. 0 east, 90 north. Right click removes objects
    Exit. Click an outer wall. Walk up to the switch and press E
    Validate, Play, To code. Save also stores unfinished maps
    Up to 48 rooms, 192 corners total, 3 to 16 per room. X east, Y north
    :design
    theme doom
    :rooms
    room normal 0 128 200 STARTAN3 0,0 !256,0 256,-192 0,-192
    Numbers set floor, ceiling and light. ! marks the next wall as an exit
    Add scripts and HUD after :objects. See :help rules and :help hud

gizmo-studio-unfinished = Close the loop or right click to remove the remaining points first.

gizmo-studio-platforms = Platformer
gizmo-studio-ledge = Platform
gizmo-studio-spring = Spring
gizmo-studio-gold = Gold
gizmo-studio-sidevalid = Map compiled. Test the jumps with Play.
gizmo-side-score = SCORE { $score }
gizmo-side-goal = Reach the exit. Shoot barrels from a safe distance.
gizmo-side-keys = A D move   W jump   S drop   Shift run   Space fire   E use

gizmo-guide-platform =
    Choose Platformer in :mapedit. For an empty level select theme side
    Use A D or arrows to move, W to jump and S to drop through a platform
    Shift runs, Space fires, E opens doors. Reach X to finish
    Jump through = from below. ^ launches you. $ awards 25 points. ~ hurts
    Shoot barrels B or stomp enemies E
    Use skin player crew_doctor or skin guard medibot after theme side
    In :script use fx blast 5 4 to show a harmless explosion in cell 5 4
    Types are blast, sparks, stars, dust, smoke. Up to 8 effects at a time
    See :help rules and :help hud

gizmo-work-title = Pixel   /   Game studio
gizmo-work-new = Create a game
gizmo-work-load = Load a project
gizmo-work-fps = 3D
gizmo-work-side = 2D
gizmo-work-ui = No map
gizmo-work-read = Read
gizmo-work-eject = Eject
gizmo-work-create = Create project
gizmo-work-open = Open
gizmo-work-refresh = Refresh
gizmo-work-delete = Delete
gizmo-work-personal = Projects are saved to your account
gizmo-work-limits = 32,000 characters and 1,600 lines per project
gizmo-work-home = Projects
gizmo-work-capacity = Up to 16 levels per game
gizmo-work-name = Project name
gizmo-work-save = Save
gizmo-work-check = Check whole game
gizmo-work-run = Play
gizmo-work-build = Build cartridge
gizmo-work-code = Code
gizmo-work-markup = Interface
gizmo-work-maps = Maps
gizmo-work-choose = Pick a format and a starter or open a saved project. A cartridge is optional.
gizmo-work-rooms = Rooms with height
gizmo-work-hangar = Hangar
gizmo-work-castle = Castle
gizmo-work-maze = Keycard lab
gizmo-work-blank3 = Empty sector plan
gizmo-work-jump = Orbit   /   Platformer
gizmo-work-blankside = Empty platformer
gizmo-work-snake = Snake
gizmo-work-sudoku = Sudoku
gizmo-work-hamster = Hamster and apples
gizmo-work-rescue = Rescue Ian
gizmo-work-rescue-hint = Bring the medkit to the doctor. Press E near the doctor and then near Ian.
gizmo-work-picnic = Space picnic
gizmo-work-picnic-hint = Collect three fruits and reach the chef. Move with A and D, jump with W.
gizmo-work-pairs = Animal pairs
gizmo-work-pairs-hint = Memorize the animals, then hide them. Match all 18 pairs in as few tries as possible.
gizmo-work-blankui = Button counter
gizmo-work-demo0 = 3D     /     First person
gizmo-work-demo1 = 2D     /     Side view
gizmo-work-demo2 = UI     /     No map
gizmo-work-summary0 = Draw rooms, open doors and adjust sector heights.
gizmo-work-summary1 = Build platforms, place springs and blow up barrels.
gizmo-work-summary2 = The script drives the rules. Markup defines the board and controls.
gizmo-work-draw = Example room. Your new plan will start empty.
gizmo-work-editing = Write the code, lay out the interface and test before writing.
gizmo-work-discard = Unsaved changes. Press again to discard.
gizmo-work-limit = Up to 32,000 characters, 1,600 lines of 200 characters and 16 levels. Add levels below.
gizmo-work-sprites = Find a sprite
gizmo-work-insert = Insert
gizmo-work-crew = Crew
gizmo-work-panel = Dashboard
gizmo-work-replacehud = Press again to replace the layout with a dashboard.
gizmo-work-label = Text
gizmo-work-progress = Bar
gizmo-work-button = Button
gizmo-work-placeholder = Enter markup or click Dashboard
gizmo-work-restart = Reload
gizmo-work-step = Step
gizmo-work-hint = Click to control the game. Play opens a larger window.
gizmo-work-addlevel = Add level
gizmo-work-copy = Duplicate
gizmo-work-earlier = Earlier
gizmo-work-later = Later
gizmo-work-cut = Delete level
gizmo-work-instructions = Reference
gizmo-work-level = Level
gizmo-work-preview = Preview
gizmo-work-updated = Preview updated
gizmo-work-fix = Project error
gizmo-work-layout = Interface   /   GizmoUI
gizmo-work-program = Level code   /   GizmoScript
gizmo-work-layouthelp = Insert elements inside screen. See changes on the right.
gizmo-work-codehelp = Code and map stay in sync. Markup is in Interface.
gizmo-work-badmap = Check geometry in Code and reopen Maps.
gizmo-work-nomap = This game has no map. Edit its board and controls under Interface.
gizmo-work-cutask = Click again to delete this level.
gizmo-work-play = Pixel   /   Playtest
gizmo-work-checked = Code, maps and interface passed. Levels
gizmo-work-nocart = No cartridge
gizmo-work-empty = Blank cartridge
gizmo-work-recorded = Written cartridge
gizmo-work-written = Cartridge written
gizmo-work-changed = Cartridge changed. Check its contents before writing.
gizmo-work-occupied = Terminal is in use
gizmo-work-project = Project
gizmo-work-legacy = Game
gizmo-work-map = Map
gizmo-work-nosaves = Nothing saved yet
gizmo-work-saved = Saved project
gizmo-work-deleted = Deleted project
gizmo-work-trashask = Click again to delete the selected project.
gizmo-work-sync = Refreshing the list. Save again in a second.
gizmo-work-overwrite = Name in use. Save again to replace this project.
gizmo-work-rewrite = Cartridge contains a game. Click Build cartridge again to replace it.
gizmo-work-writing = Writing cartridge
gizmo-studio-worklimit = Up to 16 levels and 32000 characters per project
gizmo-studio-quick = Controls
gizmo-studio-pickhint = Left click   Pick or draw
gizmo-studio-draghelp = Right click   Erase or pan
gizmo-studio-mousehelp = Wheel   Zoom at cursor
gizmo-studio-lettershelp = ABC   Map labels

ent-GizmoArcadeTerminal = Pixel game studio
    .desc = Create games, preview the interface and build cartridges.
ent-GizmoArcadeTerminalMachineCircuitboard = Pixel game studio (machine board)
    .desc = A circuit board for building a game studio.

gizmo-work-help = ?

gizmo-studio-layers = Map layers
gizmo-studio-zones = Zones
gizmo-work-blackout = Blackout   /   Power puzzle
gizmo-work-logic = Logic
gizmo-work-actors = Objects
gizmo-work-terrain = Plan
gizmo-work-source = Full code
gizmo-work-logictitle = Events and actions   /   :script
gizmo-work-actorstitle = Objects and settings   /   :rules
gizmo-work-terraintitle = Geometry   /   :design
gizmo-work-sourcetitle = Level source without the HUD
gizmo-work-logictip = Choose an event or write a handler. See ? for details.
gizmo-work-actorstip = enemy   id   health   speed   damage   range   delay   mode
gizmo-work-terraintip = Draw on the Maps tab. Use S for a wall.
gizmo-work-sourcetip = Full level. The HUD is on the Interface tab.
gizmo-work-logicempty = Choose an event above. Place objects on the map to add their behaviour.
gizmo-work-addexample = Insert example
gizmo-work-newenemy = Enemy and stats
gizmo-work-newitem = Inventory item
gizmo-work-newpanel = Panel for the E key
gizmo-work-newwall = Wall on an S cell
gizmo-work-newlamp = Colored lamp
gizmo-work-newzone = Trigger zone
gizmo-work-newtimer = Timer
gizmo-work-cookbook =
    TOP DOWN
    In 2D open Copper line. Place a right-facing belt in the gap before the furnace. Deliver 12 batches.
    WASD pans the camera, Shift speeds it up. Scroll to zoom. Q/E cycle, R rotates, left builds and right dismantles.
    In Maps select ground, structures or cargo. Pan lets you drag the view. Start camera saves the current view.
    Maps use 1,1 at the upper left and hold up to 64 by 64 cells and 256 structures.
    In Geometry put goods ore rods before :map to register cargo 1 and 2.
    part forge processor autolathe 12 6 1 2    Name, role, sprite, cost, period in ticks, input, output.
    Roles are miner, source, belt, split, processor, depot, actor and decor. Input 0 accepts any cargo.
    Miners require ore. Splitters alternate left and right. Blocked cargo waits.
    Up to 24 types and 8 goods. floor 4 plant changes the grass sprite. Use sprite atlas IDs.
    Under :units use forge 7 8 0. Rotation 0 right, 1 down, 2 left, 3 up.
    on built and on sold receive selfx, selfy, selfdir and kind. on delivery receives batch and product.
    on tap and on untap override left and right actions. Read selfx and selfy.
    on work drone overrides a unit. Read selfdir, selfvalue and load. Up to 8 callbacks run per tick in rotation.
    Read cells with partat(x,y), floorat(x,y), cargoat(x,y), turnat(x,y) and valueat(x,y). Outside returns -1.
    construct belt 7 8 0, demolish 7 8 and turn 7 8 1 place, remove and rotate.
    terrain 3 2 1 sets ground. Types are 0 floor, 1 ore, 2 water, 3 rock, 4 grass, 5 road.
    putcargo 3 2 1 sets goods. sendcargo 3 2 0 transfers to the right. Cargo 0 clears the cell.
    moveunit 5 6 0 moves right. setvalue 5 6 8 stores a number. focus 8 5 moves the camera.
    funds 20 adds credits. choose belt selects a belt. HUD fields include cash, delivered, buildings, tool, price and rotation.
    SQUAD AND RECON
    Try Quiet Valley in 2D. Click or drag to select, hold Shift to add, right-click to move.
    After part definitions put squad scout medic before :map. Only list actor types controlled by the player.
    Add construction on to build while holding B. Construction needs visibility. Without squad normal clicks apply.
    fog 4 sets sight range (1 to 8). Rocks block vision. Add vision mast to give mast structures sight.
    pathto 2 3 15 7 sends an actor from (2,3) to (15,7). halt 2 3 cancels a route. The part period controls step time.
    pathstate(x,y) is 0 idle, 1 walking, 2 arrived or -1 unreachable. Units stop beside occupied destinations.
    selectedat(x,y), visibleat(x,y), seenat(x,y) check selection, vision and discovery. Outside the map they return -1.
    on select provides squadsize. on order provides orderx and ordery. The HUD can display squadsize.
    SOUNDS
    In Code, type part of a name, choose a volume, then use Listen and Insert.
    sound gun_laser 65    Volume 0 to 100. Default 80. Use sound gun_laser (gain) for a variable.
    Search fx_ for effects, gun_ for shots or animal_ for animals. File paths are rejected.
    CAMPAIGN
    Under Objects, put stage lab and title Laboratory on separate lines. Use global coins to carry a counter.
    In Logic, win advances one stage. travel lab skips ahead to a later stage named lab.
    checkpoint stores the current state. Each new stage has an automatic checkpoint.
    Continue on a display loads the shared cartridge checkpoint. Rebuilding the cartridge clears it.
    Use ending "Escaped!" to finish immediately. Use if to choose an ending.
    2D OBJECTS
    object king 12 6 boss medibot 180    Name, cell, role, sprite and scale from 25 to 400 percent.
    enemy king 440 3 10 54 12 hunt    Health, speed, damage, range, cooldown in ticks and behavior.
    Roles include boss, flier, trap, platform, pet, vehicle, turret and actor. Press E to enter or leave a vehicle.
    Read selfhp, distance, sees and ticks in on think king. Set hp = selfhp in on hit king to drive a HUD bar.
    steer king 5 6 sets a target cell. jump king 8 sets jump strength. dash king 20 4 sets speed and duration in ticks.
    attack king beam 400 20    Type, range and damage. Also projectile, blast and shockwave. Ten ticks per second.
    shield king 2 protects for two seconds. summon drone brings back an existing actor. destroy drone removes it.
    on touch king runs on contact, on interact king when pressing E. See Medibot IX for two endings.
    PROGRAMMING A LEVEL
    Declare names and positions in Objects. In Logic select an event and insert a sample.
    Grid coordinates start at 1 in the top left. Rooms use world coordinates. A cell is 64 units.
    put bot 4 3 guard crew_security    Place the guard in cell 4, 3. Last word is the sprite.
    enemy bot 100 4 7 260 12 hunt    Health, speed, damage, range, cooldown in ticks and mode.
    Health 1..500, speed 0..12, damage 0..100, range 1..900, delay 1..100.
    on think bot    Each tick has selfhp, sees, distance, selfx, selfy, playerx and playery.
    behave bot hunt    Chase. Other modes are guard, passive, flee and patrol.
    steer bot 6 3    Walk directly toward a point. Side view enemies stay on their platform.
    speed bot 4    Set speed. Use power for damage, reach for range and delay for cooldown.
    on hit bot runs on a hit. on death bot runs on death. End each handler with end.
    put cell 3 3 item battery    Use on pickup cell and on use cell. Use take cell to consume it.
    put panel 5 3 button terminal    Press E nearby for on interact panel.
    wall seal 7 3    Place on S or D or use a point inside a door sector in a room.
    on hit seal and on interact seal handle shots and E. Use open seal and close seal to control passage.
    lamp desk 4 3 192 85 mint    Position, radius 16..512, power 0..100, mint, red, blue, amber or white.
    light desk 40    Set brightness. light all 20 sets ambient light. Up to 6 lamps per level.
    In Blackout, pick up a battery, use the panel and shoot the wall in front of it.
    Logic supports functions, structs, enums, dictionaries, sets, for, state, goto, emit, after, try and catch.
    Write import tactics and put functions under :lib tactics. End the library with :endlib.
    Up to 12 libraries per script. Maximum import depth is 5. Imports never open account files.
    on press right reacts once. The expression held right checks the current input. Maps also accept act, use, sl, sr, run and torch.
gizmo-work-badlib = Check the library name, body, import and :endlib
gizmo-work-newlib = Library with a function

gizmo-campaign-route = Enter the number or name of a later stage
gizmo-audio-invalid = Choose a sound ID from the atlas
gizmo-work-sounds = Sounds
gizmo-work-gain = Volume from 0 to 100
gizmo-work-listen = Listen
gizmo-work-noaudio = No sounds
gizmo-work-newgame = New game
gizmo-work-continue = Continue

gizmo-work-king = Medibot IX
gizmo-work-king-hint = Two stages and two endings. Move right, jump over waves and shoot with Space.

gizmo-work-scouts = Quiet Valley   /   Recon
gizmo-work-scouts-hint = Drag to select your engineers and right-click the generator. Rocks block line of sight.
gizmo-top-selected = Selected units { $count }
gizmo-top-squadkeys = Left select   Shift add   Right move   WASD pan
gizmo-top-no-path = No route
gizmo-work-factory = Copper line   /   Factory
gizmo-work-factory-hint = Top down. Place the missing belt before the furnace. Rotate with R, pan with WASD, right-click to remove.
gizmo-work-topblank = Top down   /   New map
gizmo-work-topblank-hint = Three layers, camera and construction. Edit the building rules in Code.
gizmo-work-ground = Ground
gizmo-work-structures = Structures
gizmo-work-cargo = Cargo
gizmo-work-rotate = Rotate
gizmo-work-pan = Pan
gizmo-work-isolate = Isolate
gizmo-work-floor0 = Floor
gizmo-work-floor1 = Ore
gizmo-work-floor2 = Water
gizmo-work-floor3 = Rock
gizmo-work-floor4 = Grass
gizmo-work-floor5 = Road
gizmo-work-resize = Resize
gizmo-work-backstep = Undo
gizmo-work-forwardstep = Redo
gizmo-work-minus = -
gizmo-work-plus = +
gizmo-work-camstart = Start camera
gizmo-work-topbad = Check size 3..64 and layer. Drills require ore. Clear the edges before shrinking.
gizmo-work-tophint = Left draws, right erases. Scroll to zoom. Enable Pan to drag the map.
gizmo-arcade-top = Top down
gizmo-top-poor = Not enough credits
gizmo-top-blocked = Cannot build here
gizmo-top-keys = WASD pan   R rotate   Q/E select   Left build   Right remove

gizmo-work-topcode = Change part and goods in Geometry. Add on work and on delivery in Logic.
