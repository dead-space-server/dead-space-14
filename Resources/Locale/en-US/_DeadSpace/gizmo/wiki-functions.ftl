# Мёртвый Космос, Licensed under custom terms with restrictions on public hosting and commercial use, full text: https://raw.githubusercontent.com/dead-space-server/space-station-14-fobos/master/LICENSE.TXT

gizmo-wiki-fn-x =
    Returns the horizontal position of a sprite.
    Pass the sprite name without quotes. Creating player at 70, 110 makes pos equal to 70.
    Sprite games only. Use names up to 24 characters. A missing sprite returns 0.
gizmo-wiki-fn-y =
    Returns the vertical position of a sprite.
    Pass a name without quotes. Coordinates increase downwards. The apple returns to the top once y exceeds 150.
    Sprite games only. Use names up to 24 characters. A missing sprite returns 0.
gizmo-wiki-fn-hit =
    Tests whether two visible sprites overlap. Returns 1 on overlap and 0 otherwise.
    Pass two names without quotes. When the player touches the apple the game awards a point and moves the apple to the top.
    Sprite games only. Tests 18 × 18 squares. Touching edges, hidden sprites or missing sprites give 0.
gizmo-wiki-fn-partat =
    Returns the object name in the cell or an empty string for an empty cell.
    Pass a column and row starting at 1. In on tap, selfx and selfy hold the tapped coordinates. Compare kind with a declared object name such as "drill".
    Only in :script on a top-down map. Coordinates are truncated to integers. Returns -1 outside the map.
gizmo-wiki-fn-cargoat =
    Returns the cargo code in a cell. Zero means no cargo.
    Pass a column and row starting at 1. In on tap, selfx and selfy hold the tapped coordinates. Check load before sending the next item.
    Only in :script on a top-down map. Coordinates are truncated to integers. Returns -1 outside the map.
gizmo-wiki-fn-turnat =
    Returns the orientation of a cell object as a number from 0 to 3.
    Pass a column and row starting at 1. In on tap, selfx and selfy hold the tapped coordinates. Compare facing with the direction set using turn.
    Only in :script on a top-down map. Coordinates are truncated to integers. Returns -1 outside the map.
gizmo-wiki-fn-floorat =
    Returns the terrain number under an object.
    Pass a column and row starting at 1. In on tap, selfx and selfy hold the tapped coordinates. Compare terrainid with the number set using terrain.
    Only in :script on a top-down map. Coordinates are truncated to integers. Returns -1 outside the map.
gizmo-wiki-fn-valueat =
    Reads the numeric value stored in a cell.
    Pass a column and row starting at 1. In on tap, selfx and selfy hold the tapped coordinates. After setvalue 3 2 73 the call valueat(3, 2) returns 73.
    Only in :script on a top-down map. Coordinates are truncated to integers. Returns -1 outside the map.
gizmo-wiki-fn-selectedat =
    Returns 1 if the cell is selected and 0 otherwise.
    Pass a column and row starting at 1. In on tap, selfx and selfy hold the tapped coordinates. Check chosen before issuing an order to a selected object.
    Only in :script on a top-down map. Coordinates are truncated to integers. Returns -1 outside the map.
gizmo-wiki-fn-pathstate =
    Reads movement status. Returns 0 with no target, 1 while moving, 2 on arrival and -1 when blocked.
    Pass a column and row starting at 1. In on tap, selfx and selfy hold the tapped coordinates. Assign a new destination once route == 2.
    Only in :script on a top-down map. Coordinates are truncated to integers. Returns -1 outside the map.
gizmo-wiki-fn-visibleat =
    Returns 1 for a currently visible cell or 0 for a hidden one.
    Pass a column and row starting at 1. In on tap, selfx and selfy hold the tapped coordinates. With fog disabled every cell is visible. Use seenat for previously explored cells.
    Only in :script on a top-down map. Coordinates are truncated to integers. Returns -1 outside the map.
gizmo-wiki-fn-seenat =
    Returns 1 for an explored cell or 0 for an unknown one.
    Pass a column and row starting at 1. In on tap, selfx and selfy hold the tapped coordinates. An explored cell may now be hidden. All cells count as explored when fog is disabled.
    Only in :script on a top-down map. Coordinates are truncated to integers. Returns -1 outside the map.
gizmo-wiki-fn-rand =
    Draws a random number.
    Pass two bounds in either order. The example uses floor to roll an integer from 1 to 6.
    The lower bound is inclusive and the upper bound exclusive. With fewer than two arguments the range is 0 to 1.
gizmo-wiki-fn-time =
    Returns elapsed seconds since program start.
    Subtract a saved start time from a later reading to measure a duration.
    Includes fractional seconds. Use a shift clock for station time.
gizmo-wiki-fn-abs =
    Returns the magnitude of a number.
    Pass a signed number or a difference. The example returns 7.
gizmo-wiki-fn-round =
    Rounds to the nearest integer.
    The example returns 2 and 4. Multiply by 10 before rounding and divide by 10 afterwards to keep one decimal place.
    Exact halves round to the nearest even integer.
gizmo-wiki-fn-min =
    Picks the smaller of two numbers.
    Use the second argument as an upper bound. The example caps 120 at 100.
    Nest calls for more than two numbers.
gizmo-wiki-fn-max =
    Picks the larger of two numbers.
    Use the second argument as a lower bound. The example keeps the remainder at or above zero.
    Combine with min to constrain both ends.
gizmo-wiki-fn-floor =
    Rounds down.
    Returns the greatest integer at or below the input. The examples return 2 and −3.
    Negative fractions round away from zero.
gizmo-wiki-fn-ceil =
    Rounds up.
    Returns the smallest integer at or above the input. Twelve items need three boxes of five.
    A value of −2.9 rounds to −2.
gizmo-wiki-fn-sqrt =
    Computes a square root.
    The example finds the length of a diagonal with sides 3 and 4. It returns 5.
    Negative input is treated as zero.
gizmo-wiki-fn-sin =
    Calculates the sine of an angle.
    Pass degrees. At 90 degrees the example's Y offset is 4.
    Result ranges from −1 to 1.
gizmo-wiki-fn-cos =
    Calculates the cosine of an angle.
    Pass degrees. At 0 degrees the example's X offset is 4.
    Result ranges from −1 to 1.
gizmo-wiki-fn-atan2 =
    Finds an angle from two offsets.
    Pass Y first and X second. Straight up gives 90 degrees.
    Returns −180 to 180 degrees. Zero points right.
gizmo-wiki-fn-len =
    Measures text or a collection.
    Returns UTF-16 code units, array cells or dictionary keys. The example returns 3.
    Strings hold 256 characters. Use count for comma-separated values.
gizmo-wiki-fn-upper =
    Converts letters to uppercase.
    Returns a copy. The example produces MED-2.
    Up to 256 characters.
gizmo-wiki-fn-lower =
    Converts letters to lowercase.
    Use it to normalize user commands. The example produces open.
    Up to 256 characters.
gizmo-wiki-fn-contains =
    Checks a substring or collection member.
    Pass a source and value. Both examples return 1 for a match, otherwise 0.
    Text matching ignores case and rejects an empty query. Set matching uses the entire value.
gizmo-wiki-fn-replace =
    Replaces every matching substring.
    Pass the original, search term and replacement. The example produces A/1/2.
    Case-sensitive. Output is capped at 256 characters.
gizmo-wiki-fn-sub =
    Extracts part of a string.
    Pass text, starting index and optional length. The example returns 42.
    Indices start at 0. Positions are clamped to the string.
gizmo-wiki-fn-num =
    Parses a number from text.
    The example converts 12.5 and adds 1 to obtain 13.5.
    Use a decimal point. Invalid input returns 0.
gizmo-wiki-fn-str =
    Converts a value to text.
    Pass a number or expression. The example produces ID 42.
    Up to 256 characters. Object references become the word object.
gizmo-wiki-fn-split =
    Extracts a field from delimited text.
    Pass the text, separator and field index. The example returns B.
    Indices start at 0. Out of range gives empty text. An empty delimiter means a space.
gizmo-wiki-fn-bin =
    Converts a number to binary text.
    The example converts 10 to 1010.
    Clamped to 0 through 2147483647. Fractions are discarded.
gizmo-wiki-fn-hex =
    Converts a number to hexadecimal text.
    The example converts 255 to FF without a prefix.
    Clamped to 0 through 2147483647. Fractions are discarded.
gizmo-wiki-fn-fromhex =
    Converts hexadecimal text to a number.
    Pass digits and letters A through F. FF returns 255.
    Omit the 0x prefix. Invalid text returns 0.
gizmo-wiki-fn-count =
    Counts list items or collection entries.
    The example counts three comma-separated items, including duplicates.
    Empty text gives 0. Use len for arrays.
gizmo-wiki-fn-item =
    Gets a collection member by index.
    Pass a list and a zero-based index. The example returns Med.
    An invalid string-list index gives empty text. Use brackets for arrays.
gizmo-wiki-fn-push =
    Appends an item to a comma-separated list.
    Assign the returned list back to the variable. The example produces A,B,C.
    Up to 64 items and 256 characters. Commas in the added value are stripped.
gizmo-wiki-fn-find =
    Finds an exact list entry.
    Returns the first zero-based position. B has index 1 in the example.
    Case-sensitive. Missing entries return −1.
gizmo-wiki-fn-array =
    Creates an array.
    One size creates a vector. Two sizes set rows and columns. The example has six cells.
    Up to 64 cells. Oversized dimensions are reduced. Indices start at 0.
gizmo-wiki-fn-rows =
    Returns the number of array rows.
    A 2 by 3 table has 2 rows. A one-dimensional array reports its length.
    Other types return 0.
gizmo-wiki-fn-cols =
    Returns the number of columns.
    A 2 by 3 table has 3 columns.
    A one-dimensional array returns 0.
gizmo-wiki-fn-rank =
    Counts array dimensions.
    A vector has rank 1 and a table rank 2.
    Other types return 0.
gizmo-wiki-fn-resize =
    Changes an existing array's dimensions.
    Pass the array and a length or two dimensions. The example grows to four cells.
    Up to 64 cells. Shrinking drops surplus values.
gizmo-wiki-fn-set =
    Builds a set of unique values.
    Pass separate values. The duplicate A leaves two distinct items.
    Up to 4 arguments per call. Use add to reach 64 entries. No nested collections.
gizmo-wiki-fn-dict =
    Creates an empty dictionary.
    Write and read a value using the same string key. The example returns 7.
    Up to 64 keys. Reusing a key replaces its value.
gizmo-wiki-fn-add =
    Inserts a value into a set.
    Returns 1 on insertion or 0 if the value is already present.
    Up to 64 entries. No nested arrays or collections.
gizmo-wiki-fn-remove =
    Deletes a member or dictionary key.
    Pass a collection and value or key. Returns 1 if removed, otherwise 0.
    Modifies the original collection.
gizmo-wiki-fn-union =
    Combines two sets.
    Returns a new set of all distinct values. The example contains 1, 2 and 3.
    At most 64 distinct results.
gizmo-wiki-fn-intersection =
    Finds shared values.
    Pass two sets. The example keeps only 2.
    At most 64 values.
gizmo-wiki-fn-difference =
    Removes the second set's values from the first.
    Returns a new set containing only 1 in this example.
    Argument order matters. At most 64 values.
gizmo-wiki-fn-sort =
    Orders collection entries.
    Default order is numeric then textual. An optional function selects the sort key. The example starts with 2.
    Returns up to 64 unique entries.
gizmo-wiki-fn-keys =
    Collects dictionary keys.
    Returns a set. The example contains the single key med.
    Up to 64 keys.
gizmo-wiki-fn-filter =
    Keeps entries matching a condition.
    Pass a set and predicate function. The example keeps 2 and 3. Use a field and value for object filtering.
    Up to 64 set members. Field filtering needs a view sensor and checks up to 32 objects every 0.1 seconds.
gizmo-wiki-fn-rotate =
    Rotates a point about a center.
    Pass point, degrees and center. The example maps (2, 0) to approximately (0, 2).
    Positive angles turn counterclockwise.
gizmo-wiki-fn-direction =
    Computes a unit direction between two points.
    Pass start and end. The example points right and returns (1, 0).
    Identical points give (0, 0).
gizmo-wiki-fn-normalize =
    Sets a vector's length to 1.
    Pass a vector. The example turns (0, 5) into (0, 1).
    A zero vector stays zero.
gizmo-wiki-fn-project =
    Finds the closest point on a segment.
    Pass the point and both endpoints. The example returns (2, 0).
    Beyond the segment, the nearest endpoint is used.
gizmo-wiki-fn-inside =
    Tests a point against a rectangle.
    Pass the point and opposite corners. Returns 1 inside or 0 outside.
    Edges are included. Sides follow the coordinate axes.
gizmo-wiki-fn-localpos =
    Converts map coordinates to device coordinates.
    With GPS, pass a world point. The device position becomes (0, 0).
    Uses two coordinates and the device's rotation.
gizmo-wiki-fn-worldpos =
    Converts device coordinates to map coordinates.
    With GPS, pass an offset. Orientation and device position determine the result.
    Pass a two-coordinate vector.
gizmo-wiki-fn-length =
    Measures vector magnitude.
    The vector (3, 4) has length 5.
    Invalid pairs are treated as zero.
gizmo-wiki-fn-position =
    Gets map coordinates.
    With GPS, omit the argument for the device position or supply an object.
    External objects must be visible within 7 tiles. Failure returns 0.
gizmo-wiki-fn-vector =
    Creates an X and Y pair.
    Pass X then Y. Read them at indices 0 and 1.
    The array always contains two cells.
gizmo-wiki-fn-distance =
    Measures the distance between points.
    The example returns 5 tiles between (0, 0) and (3, 4).
    Object references must be visible within 7 tiles. Failure returns 0.
gizmo-wiki-fn-eventitem =
    Returns the item associated with the event.
    Call inside insert or remove. The example counts items inserted into the device when the event supplies an item reference.
    Missing or deleted items give 0.
gizmo-wiki-fn-eventuser =
    Returns the event participant or panel user.
    Read the reference inside a handler and pass it to property().
    Returns 0 if unavailable or interaction with people is restricted.
gizmo-wiki-fn-actor =
    Identifies the current panel user.
    Call it inside on click. Pass the result to access() to check that user's ID.
    Outside a panel action it may return 0.
gizmo-wiki-fn-access =
    Checks the current panel user's access.
    Pass actor() and the exact access tag. The example only increments the count for a Medical ID.
    Requires the current user and an enabled card. Tag names are case-sensitive.
gizmo-wiki-fn-page =
    Switches the open panel page.
    Pass a declared page ID. Personal mode updates one viewer and shared mode updates everyone.
    Requires an open panel session. An unknown ID gives 0.
gizmo-wiki-fn-screen =
    Updates a GizmoUI binding.
    Pass the binding name without braces and its value. Add personal to update only the current viewer. Success returns 1.
    The layout must use the binding. Private updates require an open session and at most 96 plain characters.
gizmo-wiki-fn-led =
    Sets the wall display's status LED.
    Use red, green, blue, amber, white or #RRGGBB. Use 0 for off, 1 for white or auto to reset.
    Wall displays only. Invalid colors or extra arguments give 0.
gizmo-wiki-fn-input =
    Reads the latest panel input.
    Use it in on click to obtain text, a selection or a key event. Convert numbers with num().
    Text input holds 80 characters. Pass cancelled to check for cancellation.
gizmo-wiki-fn-picture =
    Records visible objects.
    Call without arguments to capture a caption or with clear to erase it. Read last to retrieve the result.
    Requires a photo module. Wait 2 seconds between captures.
gizmo-wiki-fn-pilot =
    Checks who is controlling a robot.
    Returns mmi, pai or empty text when no mind is in control.
    Requires an MMI interface. Use input() for controller keys.
gizmo-wiki-fn-in =
    Reads a part's numeric signal.
    Pass the unquoted board name. The example checks the button level.
    Check the assigned number and wiring with help parts.
gizmo-wiki-fn-read =
    Reads a part or one of its fields.
    Pass the unquoted part name and an optional field string. The example reads atmospheric pressure.
    Available fields depend on the part. Omitting the field reads its main value.
gizmo-wiki-fn-network =
    Configures Wi-Fi or discovers devices.
    Use name for the alias, channel for the network, export for a remote event and list for discovery.
    Names, channels and events up to 24 characters. Up to 12 exports, 8 watches and 24 listed addresses. Server queries once a second.
gizmo-wiki-fn-publish =
    Writes a shared server value.
    Pass a key and value. Devices with the same operator and channel can fetch the stored string. Success returns 1.
    Requires Wi-Fi and a grid server. Keys 1 to 32 characters, 64 server entries, 0.25 second interval.
gizmo-wiki-fn-fetch =
    Reads a shared value.
    Use the key passed to publish. Convert numeric text with num(). A missing key gives 0.
    Requires Wi-Fi, a server and matching operator and channel. Keys 1 to 32 characters. Wait 0.25 seconds.
gizmo-wiki-fn-call =
    Sends a remote program event.
    Pass an address, event and payload. The receiver must handle and export that event.
    Requires Wi-Fi, a server and the same operator. Wait 0.25 seconds. Up to 16 record fields, no objects or nested collections.
gizmo-wiki-fn-reply =
    Replies to the last signal sender.
    Pass a message in on signal. The previous recipient setting is restored afterwards.
    Requires Wi-Fi. An unknown sender gives 0.
gizmo-wiki-fn-pda =
    Sends a notification to the operator's PDA.
    Pass the message and wear the paired PDA in the ID slot. Success returns 1.
    1 to 96 plain characters without square brackets. Wait 5 seconds.
gizmo-wiki-fn-remember =
    Stores a reference to a visible object.
    Pass a key and object. The example saves the current panel user for recall().
    16 references, keys up to 24 characters. Visibility range is 7 tiles.
gizmo-wiki-fn-recall =
    Retrieves a saved reference.
    Pass a key and check the returned object with valid().
    Missing keys or deleted objects give 0. A saved object may no longer be visible.
gizmo-wiki-fn-tag =
    Reads a selected item's label.
    Omit the key for the code or supply a field name. Requires a label reader or writer.
    Select a reachable marked item. Missing fields give empty text.
gizmo-wiki-fn-bus =
    Sends an event between server slots.
    Pass a, b or main, the event name and a value. Both boards need the anchored server's operator.
    Event name 1 to 24 characters. Wait 0.2 seconds. Only numbers and text.
gizmo-wiki-fn-wire =
    Transmits over a wired link.
    Connect a peripheral interface. A receiving board can handle the value in on signal.
    Returns 0 without an interface.
gizmo-wiki-fn-atomic =
    Updates a shared counter in one operation.
    Pass a key and a positive or negative increment. Returns the new counter.
    Wi-Fi and server required. Keys 1 to 32 characters. 64 entries. Wait 0.25 seconds. Result between −1000000 and 1000000.
gizmo-wiki-fn-compare =
    Replaces a shared value if it matches.
    Pass the key, expected value and replacement. Success returns 1. Only one robot can claim a free dock.
    Text comparison. Wi-Fi and server required. Keys 1 to 32 characters. 64 entries. Wait 0.25 seconds.
gizmo-wiki-fn-move =
    Sets a robot's destination.
    Pass an object, coordinates or a direction and distance. The example backs up two tiles. A result of 1 means the command was accepted.
    Requires a motor. Relative distance −12 to 12 tiles, point within 15 tiles, visible object within 7 tiles.
gizmo-wiki-fn-turn =
    Turns a robot relative to its heading.
    Pass degrees, left for 90 or right for −90. Success returns 1.
    Requires a motor and a robot without a mind pilot. Wait 0.15 seconds.
gizmo-wiki-fn-speed =
    Sets a robot's movement speed.
    Pass a fraction of normal speed. The example selects half speed. Returns the applied factor.
    Requires a robot and motor. Range 0.1 to 1. Wait 0.5 seconds.
gizmo-wiki-fn-dock =
    Sets automatic docking or requests an immediate return.
    Pass 1 to enable, 0 to disable or now for an immediate return. Add unload to empty the bins.
    Requires a motor and compatible station. Unlock the bins to unload. Tools on the rack remain.
gizmo-wiki-fn-lidar =
    Counts clear tiles in one direction.
    Pass forward, back, left or right. The example checks the path ahead.
    Requires lidar. Up to 8 tiles. Wait 0.2 seconds per direction or the call returns 0.
gizmo-wiki-fn-charge =
    Transfers energy to another battery.
    Select a nearby battery. Returns the amount actually accepted.
    Requires an energy link. Up to 30 units per second. The target must be another battery.
gizmo-wiki-fn-hitch =
    Couples a trailer to the robot.
    Select a nearby GizmoTrailer. A result of 1 confirms towing.
    Requires a puller. Coupling and release share a 0.6 second cooldown.
gizmo-wiki-fn-unhitch =
    Releases a trailer.
    Call without arguments. Returns 1 when no object is being towed.
    Requires a puller. Wait 0.6 seconds after coupling.
gizmo-wiki-fn-strap =
    Secures a passenger on the robot.
    Select a nearby passenger and use a robot with a seat. Returns 1 on success.
    Requires an available arm and permission to handle people. An already secured passenger cannot be seated.
gizmo-wiki-fn-unstrap =
    Releases the robot's passenger.
    Select a passenger on this chassis. Returns 1 on release.
    Requires an arm. Cannot release a passenger from another seat.
gizmo-wiki-fn-magnet =
    Anchors or releases the robot chassis.
    Pass 1 to anchor or 0 to release. Success returns 1.
    Requires a robot with magnetic feet and a valid anchoring position. Wait 1 second.
gizmo-wiki-fn-shield =
    Switches the robot's defensive guard.
    Pass 1 to enable or 0 to disable. Protection slows the robot.
    Requires a guard and remaining armor. Wait 1 second.
gizmo-wiki-fn-attach =
    Returns the item carrying the device.
    Clip a handheld device to an item. Call without arguments to get its reference.
    Only reads the attachment. No carrier gives 0.
gizmo-wiki-fn-beacon =
    Saves the current position as a waypoint.
    Use GPS and pass a name. Repeating the name updates that point.
    Up to 16 waypoints. Names from 1 to 24 characters.
gizmo-wiki-fn-seek =
    Navigates to a stored waypoint.
    Pass a name saved with beacon(). Returns 1 if accepted.
    Requires a motor and a reachable saved point.
gizmo-wiki-fn-task =
    Sets the current task description.
    Pass a short label. Returns 1 after setting it. Issue movement separately.
    Only the first 48 characters are stored.
gizmo-wiki-fn-schedule =
    Returns the second of the daily cycle.
    Fit a clock. Divide by 3600 and round down to get the hour.
    Integer from 0 to 86399, repeated every 24 game hours.
gizmo-wiki-fn-offer =
    Offers a held item to a player.
    Select a nearby recipient. A result of 1 means the offer was sent. The recipient chooses whether to accept.
    The offer lasts 10 seconds. Wait 3 seconds between offers. The recipient needs hands.
gizmo-wiki-fn-equip =
    Moves a stored item to the working hand.
    Pass the exact prototype ID. The example requests a wrench. Returns 1 on success.
    Requires an arm and an unlocked bin containing the item. The tool rack requires a tool drive.
gizmo-wiki-fn-cancel =
    Cancels ongoing arm work.
    Call without arguments. Returns 1 after cancellation or 0 if idle.
    Completed actions cannot be undone.
gizmo-wiki-fn-touch =
    Uses the robot's empty hand on the selected item.
    Select a reachable target and call without arguments to interact.
    Requires an empty hand. Arm cooldown is at least 0.35 seconds.
gizmo-wiki-fn-alternate =
    Performs an alternate interaction.
    Select a nearby target. The function requests the alternate action and returns 0 if denied.
    Requires arm access. Wait at least 0.35 seconds.
gizmo-wiki-fn-actions =
    Lists available interactions on the selected object.
    Call near the target to get an array of action names. Use one with verb() after a pause.
    Up to 16 names of 60 characters each. Wait 0.2 seconds. Confirmation actions are hidden. Empty results give 0.
gizmo-wiki-fn-verb =
    Performs a named interaction.
    Pass an exact action name. The example stores the list and executes the first entry on a later click.
    Target must remain nearby. No confirmation actions. Arm delay is at least 0.35 seconds.
gizmo-wiki-fn-scan =
    Finds visible objects of a given kind.
    Pass item, tool, mob, human or a prototype ID. Use object for all items. Returns a set.
    Requires a view sensor. Up to 32 candidates within 7 tiles. Wait 0.1 seconds.
gizmo-wiki-fn-reserve =
    Claims an item for this device.
    Pass a visible item. Returns 1 on success or 0 if another device holds the reservation.
    Requires Wi-Fi and a grid server. Reservations last 20 seconds. Up to 512 records in total.
gizmo-wiki-fn-unreserve =
    Releases a reserved item.
    Pass the reference used with reserve(). Returns 1 if removed.
    Requires Wi-Fi, a server and visibility. Another device's active reservation cannot be removed.
gizmo-wiki-fn-select =
    Sets the current target.
    Pass an object from a scan, memory or event. Returns 1 on success. Subsequent arm and inspect calls use the selection.
    Requires visibility within 7 tiles. Selecting clears the previous destination.
gizmo-wiki-fn-valid =
    Checks whether a reference is usable now.
    Pass a stored reference. Returns 1 for an existing visible object and 0 otherwise.
    Range 7 tiles. Contained items are hidden. Arm actions may require closer range.
gizmo-wiki-fn-property =
    Reads a property without changing targets.
    Pass an object and field. Use name for its label, id or type for the prototype and kind for the category.
    Visibility range is 7 tiles. Unavailable targets give 0.
gizmo-wiki-fn-queue =
    Adds a visible target to the job queue.
    Pass an object and a priority. Returns queue length. Higher priorities run first with the priority module.
    Up to 16 jobs. Priorities −100 to 100. Visibility within 7 tiles.
gizmo-wiki-fn-weigh =
    Weighs an item and its contents.
    Fit scales. A held item takes precedence over the selected target.
    Missing scales or target give 0.
gizmo-wiki-fn-inspect =
    Reads a field on the current target.
    Select an item and pass the field name. The example gets its name.
    The target must remain in reach. A lost target gives 0.
gizmo-wiki-fn-openbox =
    Opens selected storage.
    Pick a nearby locker or crate. Success returns 1.
    Requires an arm and permission to open the lock. Wait 0.5 seconds.
gizmo-wiki-fn-stow =
    Stores a held item in the selected container.
    Approach a closed locker with the item and select the locker. Returns 1 on success.
    Storage must be closed, accessible and have room for the item.
gizmo-wiki-fn-retrieve =
    Picks up the first available item from storage.
    Select a closed locker. The function opens it and picks up an item. Returns 1 on success.
    Requires an empty hand, access and a reachable loose item.
gizmo-wiki-fn-station =
    Queries station data and controls linked equipment.
    With a station link, pass evac for the evacuation phase, shuttle for seconds left or −1, or cycleState for the cycle status.
    Shares a 0.25 second delay with machine and lightgroup. Equipment operations require pairing and access.
gizmo-wiki-fn-machine =
    Reads a linked machine or submits a job.
    Use the machine interface. Try recipes, materials or jobs to query the relevant machine data.
    Requires power, a link and access. Shared equipment delay is 0.25 seconds.
gizmo-wiki-fn-lightgroup =
    Controls a group of station lights.
    Bind a switch or light. Use on, off, color with #RRGGBB, or brightness with a number.
    Engineering access required. Up to 16 lights. Wait 2 seconds. Brightness 0.1 to 3.
gizmo-wiki-fn-zone =
    Checks the configured operating area.
    Without arguments returns whether the fence is on. Pass an object to test its position. Inside gives 1.
    Set boundaries on the case. Deleted targets fail the check.
gizmo-wiki-fn-finish =
    Records race stages and reads results.
    With a race clock, call start, check with a checkpoint number, then end. The example queries top for the best result.
    Start the run before recording checkpoints.
gizmo-wiki-fn-stage =
    Displays a hologram in a slot.
    Pass the shape, slot and X and Y offsets. The example displays a star. Use off to clear it.
    Requires a holographic stage. Slots 1 to 4, X −24 to 24, Y −12 to 24. Lasts 5 seconds. Wait 0.2 seconds per slot.
gizmo-wiki-fn-bay =
    Creates or selects a cargo bin.
    Pass a name and capacity. Without arguments returns the active bin name. An empty name selects the main bin.
    Requires an arm. Up to 4 bins. Names up to 20 letters, digits or underscores. Capacity depends on the case.
gizmo-wiki-fn-port =
    Checks a part or one of its pins.
    Pass the quoted part name. Returns ok, off, fault or broken. Add health for condition or a pin name for its connection.
    Use the exact board name and pin.
gizmo-wiki-fn-child =
    Sends an event between the main board and daughterboard.
    Omit arguments to check the link. Pass an event and value to invoke a remote handler. Success returns 1.
    Same operator required. Event up to 24 characters. Wait 0.25 seconds. Text or numbers only.
gizmo-wiki-fn-divert =
    Routes a sorter item to one side.
    Pass south, west, north or east. Returns 1 on release to a clear tile.
    Requires a powered, anchored sorter with an intake and unlocked bin. Wait 0.4 seconds.
gizmo-wiki-fn-alarm =
    Controls a stationary alarm.
    Pass 1 for an alert or 0 to switch off the light. Sound depends on volume. Success returns 1.
    Requires an anchored alarm case. Light interval 0.5 seconds, sound interval 3 seconds.
gizmo-wiki-fn-mark =
    Writes an item code or field.
    Select a nearby loose item. One argument sets its code. Two set a key and value. Read with tag().
    Requires a marker or label writer. Up to 8 fields. Keys up to 16 characters, codes and values up to 64.
gizmo-wiki-fn-notify =
    Plays a sound with a repeat delay.
    Pass sound, delay in seconds and volume. The example plays chime at 60 and blocks repeats for 5 seconds.
    Requires a sound bank. Delay 0.5 to 120 seconds, volume 0 to 100. Zero silences it.
gizmo-wiki-fn-music =
    Controls a synthesizer sequence.
    Pass an array of pitches, repeat flag, volume and instrument. No arguments checks playback. The example stops a running sequence.
    Pitch −12 to 12. Arrays up to 64 cells. Volume 0 to 100. Wait 0.5 seconds between starts.
gizmo-wiki-fn-emote =
    Plays a robot gesture.
    Pass a gesture name to the animation module. The example waves. Returns 1 on success.
    Gestures last 1 second. Wait 1 second between gestures.
gizmo-wiki-fn-eyes =
    Changes a robot's eye expression.
    Pass a name, blink for a short blink or off to hide the eyes. Returns 1 on success.
    Requires a robot and animation module. A blink lasts 0.18 seconds. Unknown names return 0.
gizmo-wiki-fn-mood =
    Reads or sets a companion's mood.
    One argument selects a trait. A second sets it. No arguments returns joy.
    Requires a companion module. Values 0 to 100.
gizmo-wiki-fn-pet =
    Handles companion needs.
    Use play for boredom, rest for fatigue, attention for loneliness or feed for hunger. Returns hunger.
    Names up to 20 characters. Feeding delay 15 seconds, other care actions 10 seconds.
gizmo-wiki-fn-note =
    Plays one synthesizer tone.
    Pass pitch in semitones, instrument, duration and volume. Instruments include beep, ding, click, chime and boop.
    Pitch −12 to 12. Duration 0.05 to 2 seconds. Volume 0 to 100. Wait 0.25 seconds. Interrupts a sequence.
gizmo-wiki-fn-siren =
    Operates a light and sound beacon.
    Use 1 for case defaults or pass lights, sound and duration. Lights accept medical, security or amber. Sounds accept medical, security or silent. Use off to stop.
    Requires a siren. Default 6 seconds, range 1 to 10 seconds. Repeated calls cannot exceed 10 continuous seconds.
gizmo-wiki-fn-rhythm =
    Returns the current beat number.
    Pass beats per minute or omit the argument to keep the current tempo. Compare consecutive readings to detect a new beat.
    Requires a synthesizer. Range 40 to 200 BPM.
gizmo-wiki-fn-beaconalert =
    Sounds a distress alert and raises the sos event.
    Call without arguments with a distress beacon installed. Returns 1 on success. Volume uses the case setting.
    Wait 10 seconds. Audio restrictions apply.
gizmo-wiki-fn-paint =
    Changes the robot's colors, number or badge.
    Pass a part and setting. Use panel, stripe, badge or number.
    Requires animation hardware. Numbers 0 to 99. Use off to remove a badge or number.
gizmo-wiki-fn-face =
    Shows a text expression over the robot.
    Pass an expression name. The example shows a smile. Success returns 1.
    Robots only. Popups appear at most once every 3 seconds.
gizmo-wiki-fn-tone =
    Queues a built-in sound.
    Pass a sound name to the sound bank. Returns 1 when queued or 0 for an unknown sound or full queue.
    Up to 8 queued sounds. Audio restrictions apply.
gizmo-wiki-fn-sleep =
    Waits for selected device events.
    Pass comma-separated names. The example waits for a click or press. Use off to cancel sleep.
    Up to 12 names of 24 characters each. Cannot wait only for tick or start. Stop motion, arm work and playback first.
gizmo-wiki-fn-raise =
    Throws a program error.
    Pass an error message. The catch block receives it in error. The example stores empty in reason.
    An unhandled error stops execution. There is no ordinary return value.
gizmo-wiki-fn-listen =
    Resets the watchdog timer.
    Select restart, stop or backup for the failure response. A successful reset returns 1.
    Requires a watchdog. Reset it before 15 seconds elapse. The example only starts the timer.
gizmo-wiki-fn-profile =
    Selects a program state or queries a subsystem.
    Pass a declared state to switch to it. A subsystem name returns its state. An unknown name leaves the active state unchanged.
    Only declared global states can be selected. A dotted name cannot switch the main state.
