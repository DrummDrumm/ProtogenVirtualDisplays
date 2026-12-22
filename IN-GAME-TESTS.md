# In-game tests: Protogen Systems - Virtual Displays

Use a fresh SDX2 creative test world (see the SDX2 test-world steps) with a skiff and the Echo (or a station of yours) near
it. Enable **Protogen Systems - Virtual Displays** in Pulsar; each section says which other plugins it needs.

## 1. On its own (only Virtual Displays enabled)

- [ ] **Loads:** the log has *Virtual Displays:* lines and no errors. `/vd` replies with the settings line.
- [ ] **Screens:** sit in the skiff in first person, Ctrl+Shift+D: three screens (Docking Assist, dock camera, target camera); without Docking Solutions the dock ones say *Docking Solutions plugin not loaded*. The seat's App list has *CAM - Target camera* and the camera blocks and groups, and those work. No HUD panels are listed; the only LCD scripts it adds are *Protogen POWER - Reactor*, *Protogen POWER - Reactor hologram*, *Protogen SHIP - Ship console*, *Protogen SHIP - Ship console (power history)*, *Protogen NAV - Approach tunnel*, *Protogen DRIVES - Drive status (green)*, *Protogen WEAPONS - Weapon status*, *Protogen WEAPONS - Railgun*, *Protogen NAV - Comms*, *Protogen DRIVES - Reaction monitor*, *Protogen SHIP - Hull console (orange)*, *Protogen POWER - Power distribution*, *Protogen POWER - Master control (cyan)*, *Protogen POWER - Master control, detailed reactor (cyan)*, *Protogen WEAPONS - Fire control*, *Protogen WEAPONS - Target scope*, *Protogen DRIVES - Feed control (grey)*, *Protogen DRIVES - Feed view (red)*, *Protogen SERVICES - Services panel*, *Protogen SERVICES - Air and doors*, *Protogen SERVICES - List*, *Protogen SERVICES - Tanks*, *Protogen AVIONICS - Flight*, *Protogen AVIONICS - Drives*, *Protogen AVIONICS - Sensors*, *Protogen AVIONICS - Systems* and *Protogen AVIONICS - All four*.
- [ ] **Settings file:** `VirtualDisplays.ini` is in `Storage\ProtogenVirtualDisplays`, with `Apps=dock.view,cam.dock,targetview.pip`.
- [ ] **Settings window (added 2026-11-26):** in the main menu, Pulsar → the plugin's **Config** button opens *Protogen Systems - Virtual Displays settings* with *Settings* and *Help* tabs. In game, Ctrl+Alt+V opens it (not while typing in chat). Hover a row: a tooltip explains it.
- [ ] **Settings apply at once:** sit in the skiff with the screens on, open the window. Drag *Distance in this seat* and *Background*: the screens move and fade behind the window as you drag. Set *Screen 1* to a camera block: it shows. Close, open the seat's terminal: the same values are there.
- [ ] **Seats not set yet:** *Change* → *Seats not set yet*: six screen rows; set Screen 4 to *CAM - Target camera*. Sit in a seat you've never set up and switch it on: screen 4 has the target camera. Standing up (no seat), *This seat* isn't offered.
- [ ] **Key capture:** click the on/off key, press Ctrl+Shift+K: it reads *Ctrl+Shift+K* and that key now switches the screens. Click it and press Esc: the key stays and the window stays open. Backspace: *None*. Pick a game key (e.g. G): an orange warning line appears.
- [ ] **Saved on close:** while the window is open, `VirtualDisplays.ini` doesn't change; close it: the file has the new values. **Defaults**: everything goes back (key Ctrl+Shift+D, 0.80 m, 0.42 m...) but the seat's own screens stay.
- [ ] **Help tab:** scrolls, the headings are amber, and it opens on the tab you left it on.
- [ ] **Old toolbar slots:** a cockpit toolbar slot with *Virtual Screens: on / off* from before the split still works, and a seat set up before keeps its apps.
- [ ] **Ship apps (added 2026-11-26):** the App list is grouped SHIP, POWER, DRIVES, WEAPONS, NAV, AVIONICS, COCKPIT, SERVICES, then CAM, DOCK, MAP and DMG; the plain cards (*SHIP - Status*, *Cargo*, *POWER - Power*, *DRIVES - Fuel*, *NAV - Flight*, *SERVICES - Life support*) end in *(simple)*. Put the six other than the reactor ones on screens in the skiff. Status: speed, mass, battery %, water %, oxygen %, cargo % and *All blocks fine*; grind a light a little: *1 damaged* (amber); grind it to broken: *1 not working* (red). Power: the load bar moves when you turn on the drills or lights; switch a battery to Recharge and *Charging* goes up. Fuel: water litres and % match the tanks' terminal info, *Full thrust burns* is not zero with a fusion drive, and empty tanks show red below 20%. Life support: suit oxygen and energy match the HUD; take your helmet off in the open and suit oxygen falls. Cargo: put 1000 stone in a container: Stone is listed with its weight. Flight: Forward / Back / Up... read about the same as the drive's force divided by the ship's mass; fly at 50 m/s: *Stop in* and *Stopping distance* show; in gravity *Up* says *CAN'T LIFT* on a ship that can't. The numbers change about once a second, and the frame rate doesn't drop with six ship screens.
- [ ] **Reactor screen (added 2026-11-27):** on a ship with a reactor, batteries and pellets loaded, put *POWER - Reactor* on a virtual screen, and pick *Protogen POWER - Reactor* in the script list of a wide LCD, a square LCD and a cockpit screen. Each shows three green tapered gauges (REACTOR, LOAD, BATTERY) with red readouts, and the red containment ring with a lamp on top for each reactor, the fuel arc on the left and battery arc on the right, and the core's dots flickering. *CORE n%* matches the reactors' output against their max; the REACTOR readout matches the reactors' terminal output. Turn on drills and lights: LOAD goes up and the ring's band lights further round. *FUEL 2 h 10 m* is about the reactors' terminal *Time Left*. Take most pellets out: fewer dots lit, the left arc drops; below 30 minutes the REACTOR gauge turns orange and the FUEL lamp and the alarm light blink. Switch one reactor off: its lamp goes dark and the strip says *1/2 ONLINE* in orange. Switch all off: *REACTORS OFF*, the ring goes dim. A grid with no reactor says *NO REACTORS*. Another player's LCD you can't use says *NO ACCESS*.
- [ ] **Reactor hologram (added 2026-11-27):** put *POWER - Reactor hologram* on a virtual screen and *Protogen POWER - Reactor hologram* on a wide LCD and a square one. A cyan wireframe sphere with panel rows, the octagonal belt below the middle, the hub and eight nozzles on top turns slowly over a projector, the core glowing in the middle, with OUTPUT, LOAD, FUEL and BATTERY in the corners (leader lines to the sphere on wide screens) and *CONFINEMENT STABLE* under it. Turn the load up: the sphere turns faster, the core grows and the nozzles' beams brighten. Take pellets out: the fill and its bright ring drop; under 30 minutes of fuel the hologram goes amber and says *FUEL LOW*. Switch the reactors off: dim, still, *REACTORS OFF*. One lamp per reactor above the hub. The frame rate holds with the hologram on two LCDs and a virtual screen.
- [ ] **Ship console (added 2026-11-27):**
  - Setup: put *SHIP - Ship console* on a virtual screen, and *Protogen SHIP - Ship console* on a wide LCD and on a square one.
  - Tanks: one capsule per tank, and the fill matches the terminal. A ship with more than five tanks shows *H2O xN* columns.
  - Systems: switch a gyro off and GYROS' *ON* switch goes orange. Grind an antenna a little and its *OK* switch goes orange.
  - Thrust triangles: thrust forward and FWD lights. Turn and the P/Y/R triangles light. A direction with no thrusters is dark.
  - Burn plan: fly at 200 m/s nose-first. *NOW*, *FLIP* (about 180°), *BURN* (time and g) and *STOP* (distance) show, and the amber dampener line is there. When stopped, it says *STATIONARY*.
  - Battery bars: one per battery.
  - Power history version: *Protogen SHIP - Ship console (power history)* draws the load graph. Turn the drills on and it rises within a few seconds; switch a reactor off and the step line drops.
- [ ] **Approach tunnel (added 2026-11-27):**
  - Setup: put *NAV - Approach tunnel* on a virtual screen and *Protogen NAV - Approach tunnel* on an LCD.
  - Stopped: still frames, a hollow ring marker and *HOLD*.
  - Flying forward: the frames fly toward you, faster with speed, and the marker drifts the way you slide.
  - Flying backwards: the frames run away and an amber cross shows.
  - Lamps and pills: DAMP follows the dampeners, DOCK blinks with a connector ready and stays on when locked, and GEAR follows landing gear locks. The speed and *STOP* distance pills update.
  - Performance: the frame rate holds.
- [ ] **Drive status (added 2026-11-27):**
  - Setup: put *DRIVES - Drive status (green)* on a tall virtual screen, and *Protogen DRIVES - Drive status (green)* on a tall LCD, a square LCD and a wide LCD. Tall gets the batteries; square drops them; wide puts the four drive panels in a row.
  - Drive panels: one per `sdx_drive`, titled DRIVE 01..04, with the make and model (e.g. *MCRN TACHI*) matching the block. With five or more drives, they group by model (*DRIVES 01-03*, *x3*).
  - Burn: at full forward thrust, THR reads about 100%, FRC matches the drive's force in MN, and BURN matches the SDX2 Tools sheet (e.g. Tachi 20 L/s). At 0 thrust: 0 L/s, and the injector rings stop pulsing.
  - States: turn a drive off: *OFF*, dim readouts, *OFFLINE* in the schematic. Grind one a little: *DAMAGED* and an amber INTG. Empty the water tanks: *FUEL FEED <DRY>* in amber.
  - Axis: a drive placed facing a different way from the main cockpit's forward shows *AXIS OFF <!!>* in amber.
  - Rings: PWR, REAC, H2O, O2, THR, INTG match the Status app's numbers.
  - Batteries: charge bars match the batteries' terminal %. Set one to Recharge: its flow circle goes right (green, +MW); a discharging one goes left (amber).
  - Core status: the gauge and the summary's *N OF M LIT* and G follow the drives; the G matches the Flight app's Forward reading at full burn.
  - Performance: the frame rate holds with the LCD on.
- [ ] **Weapons and railgun (added 2026-11-27):**
  - Setup: a ship with PDCs, a fixed railgun and a torpedo launcher, loaded with ammo. Put *WEAPONS - Weapon status* and *WEAPONS - Railgun* on virtual screens, and *Protogen WEAPONS - Weapon status* / *Protogen WEAPONS - Railgun* on a wide LCD and a tall LCD.
  - List: one row per gun with its terminal name, sorted PDCs, railguns, torpedoes. The fill follows rounds in the magazine (the railgun's follows its charge). Seven or more guns: the last row says *+N MORE*.
  - States: turn a PDC off: *OFF*. Empty its ammo: *RELOAD* while magazines are in it, *EMPTY* when none. Grind one: *DAMAGED*. Fire a PDC until hot: *OVERHEAT*.
  - Fire control: lock a target (WeaponCore): *LOCKED*, the blue arrow rises with the guns tracking, TARGET shows its name and range, and *TRACKING n*. The PDC/RAIL/TORP boxes count ready/total.
  - Railgun view: fire the railgun: while it charges, the weapons display's view turns into the railgun, with rings and rails lighting up, and goes back to the figures 10 s after.
  - Railgun screen: the same gun; *CHARGING* with the bar filling, then *READY TO FIRE* with the muzzle glow. ROUND, DRAW, HEAT and TARGET update. With two railguns it shows the one fired last.
  - Multiplayer (SDX2): check whether the charge fills while charging. If the bar jumps from 0 to 100% the server doesn't send the charge to this PC; note it.
  - No WeaponCore guns: *NO WEAPONS* / *NO RAILGUN*. Performance: the frame rate holds with both on.
- [ ] **Reaction monitor (added 2026-11-27):**
  - Setup: a ship with fusion drives, water tanks, oxygen tanks and a reactor. Put *DRIVES - Reaction monitor* on a virtual screen, and *Protogen DRIVES - Reaction monitor* on a tall LCD and a wide LCD.
  - Ladders: REACTION MASS matches the water tanks' fill and litres; BATTERY matches the batteries' total charge (% and MWh, as in the terminal). Drain the water below 10%: its cells and lamp turn amber and the strip blinks *WARNING: REACTION MASS LOW*. Batteries below 20%: their cells turn amber; below 10% *BATTERIES LOW*. No batteries: *NO BATTERIES*.
  - Reactor: the cells light with the reactor's output against its maximum (the Status app's REAC). Over 88%: LOAD lamp amber and *REACTOR LOAD HIGH*; no reactor: *NO REACTOR*.
  - Burn: thrust forward: the drive lamps light (*N OF M LIT*), BURN and FEED go cyan, the strip reads *STATUS: UNDER BURN*, and the band shows L/s and the time the water lasts. Empty the water with the drives on: *ALARM: FUEL FEED DRY* in blinking red.
  - Lamps: grind a drive a little: DRV blinks red and *DRIVE DAMAGED*. Grind any block: INTG amber.
  - Performance: the frame rate holds with the screen on.
- [ ] **Hull console and power distribution (added 2026-11-27):**
  - Setup: Damage Control and Virtual Displays both loaded (both deployed together). A ship with fusion drives, a reactor, batteries, solar panels, water tanks, antennas, a cargo container with stone in it and a railgun. Put *SHIP - Hull console (orange)* and *POWER - Power distribution* on virtual screens, and *Protogen SHIP - Hull console (orange)* and *Protogen POWER - Power distribution* on a wide LCD and a square LCD.
  - Picture: once Damage Control has drawn the ship (its HUD panel shows it), the middle of both screens shows it in orange, filling the area; on the LCDs too (if the LCD stays empty while the virtual screen shows it, the LCD sprite isn't registered: note it). Set a static view on Damage Control's Pictures tab that fits better (a top view for the tall area): the screens switch to it within a second.
  - Turned: on a ship whose picture is wider than tall, it's turned a quarter. Check the marks land on the right blocks: the bolt on the reactor sits on the reactor, the drives callout at the drives (if they're mirrored, the turn direction is wrong).
  - Damage: grind a few blocks: red boxes on them and a *DMG n* callout; hull integrity drops.
  - Power: turn on the drives and burn: the DRV knob takes the biggest share, the reactor ring rises, the bus relay's load goes up. Set a battery to Recharge: *CHARGING*, *SET TO RECHARGE*; mix the settings: *MIXED SETTINGS*. Above 90% load: *OVERLOAD*, the busiest knob red.
  - Hull console sides: the antennas, drives, cargo (stone with its weight, its share) and the railgun (charge %, *CHRG*, *READY*) match the other screens. The history bars move once a second.
  - Without Damage Control (disable it): both say *NO SHIP PICTURE / NEEDS PROTOGEN DAMAGE CONTROL*, everything else works.
- [ ] **Master control (added 2026-11-27):**
  - Setup: a ship with a reactor, batteries, fusion drives and water and oxygen tanks. Put *POWER - Master control (cyan)* on a virtual screen, and *Protogen POWER - Master control (cyan)* on a wide LCD and a tall LCD (the tall one stacks the reactor over the traces).
  - Reactor: idle, the clamps are dark and the state is *IDLE*; burn the drives: the clamps light green round the ring with the load, the lattice pulses faster, the corner numbers match the power distribution screen. Turn every reactor off: *PENDING* blinks red, *0 OF n ON*. A grid with no reactor: *NO REACTOR*.
  - Traces: they fill from the right over a minute; battery flow goes below the dashed zero line when charging. Above 88% load *HIGH LOAD* (yellow), above 97% *OVERLOAD* (blinking red).
  - Pressure: the H2O and O2 bars match the tank fill (water in kL, oxygen in L).
  - Detailed reactor: put *POWER - Master control, detailed reactor (cyan)* and *Protogen POWER - Master control, detailed reactor (cyan)* up too. The green pads round the cage light up to the load, the spikes and inner bar ends light and the pods pulse while it makes power, and with every reactor off it dims and the pads go dark. On an LCD, check it doesn't lag the game (it draws several hundred sprites).
- [x] **No flashing with camera feeds (fixed 2026-11-28):** Docking Assist on a virtual screen with the live dock picture, plus a camera screen. Before the fix every feed render (about every 0.4 s) let the cockpit, screens and nearby block parts pick a level of detail for the far camera, then dither-fade back on the main view: a white halo round screens and details that faded in a few frames. It also happened with a camera shown on a normal block screen. Now the screens and cockpit stay steady, with no halo, no doubled text, and no copy of the screen inside its view box. Same with the Docking Solutions PiP and a Docking Assist LCD with its live picture.
- [ ] **Fire control and target scope (added 2026-11-28):**
  - Setup: a ship with two railguns, a torpedo launcher and a few PDCs (WeaponCore), ammunition loaded, Damage Control on. Put *WEAPONS - Fire control* and *WEAPONS - Target scope* on virtual screens, and *Protogen WEAPONS - Fire control*, *Protogen WEAPONS - Target scope*, *Protogen DRIVES - Feed control (grey)*, *Protogen DRIVES - Feed view (red)* and *Protogen SERVICES - Services panel* on a wide LCD and a small LCD.
  - Guns: the list shows every gun with the same state as *WEAPONS - Weapon status*; the counts in the tabs, the PDC and RAIL lamps and the torpedo button match. Turn a gun off: *OFF* in red, the *ON* lamp stays lit while any is on. Fire a railgun: its white bar drops and refills as it charges, *CHARGING*, the scan picture flares.
  - Picture: the ship appears in gold in the scan strip with a small box on each gun (blue ready, red not); check the boxes sit on the guns.
  - Target: lock a target (WeaponCore): its name and range in the readout, *FIRE* lit, the scope's band swings to it and the dot sits where it lies from the nose: turn the ship and watch the dot move the right way (right of the nose = right, above = up). Behind the ship: the dot is a ring on the outer ring. No lock: *NO LOCK*, the band turns slowly.
- [ ] **Screen shapes (changed 2026-11-28):**
  - Put *POWER*, *SHIP - Cargo (simple)* and *NAV - Flight (simple)* on a square LCD, a wide LCD, a corner LCD and a cockpit screen: no label runs into its value and nothing leaves the screen.
  - *SHIP - Ship console*: tank names sit under their own tanks. *COMMS*: long chat messages stop before the channel column. *DRIVES* status: a long drive name does not run into its state.
- [ ] **Avionics (added 2026-11-28):**
  - Setup: a ship with two fusion drives, water, batteries, an antenna broadcasting, a main cockpit, and another ship or station with a beacon a few km away. Put the four *AVIONICS* screens and *AVIONICS - All four* on a wide one; the *Protogen AVIONICS -* scripts on LCDs.
  - Flight: pitch the nose up: the ball's horizon moves down and the pitch reads up; roll right: the horizon tilts the other way; yaw: the heading strip and compass turn the right way. Near a planet: altitude, sea level and vertical speed show and the ball levels against gravity; in space it says *ECLIPTIC*. DAMP, DOCK and PARK lamps follow the dampeners, a locked connector and locked gear.
  - Drives: a column per drive, thrust rises with the burn; grind one: its integrity bar drops and red. The power trace gets a point every 5 s.
  - Sensors: the other ship sits on the radar where it is (ahead = up, right = right, a stalk up when it's above); the list shows its range and closing speed when you fly at it. A hostile one: the red alert box. Lock with WeaponCore: *TRACK* lit and its range.
  - Systems: the power tree's numbers add up to the bus; the core shows its name on SDX2 (a ship core block), else *--*; open a door to space: *AIR LEAK* in the alerts; the log matches *NAV - Comms*.
  - Cost: with all four on LCDs and virtual screens, sim speed stays at 1.0.
- [ ] **Feed control and feed view (added 2026-11-28):**
  - Setup: a ship with two or three fusion drives, two or more water tanks and Damage Control on. Put *DRIVES - Feed control (grey)* on a tall and a wide virtual screen and *DRIVES - Feed view (red)* on another; *Protogen DRIVES - Feed control (grey)*, *Protogen DRIVES - Feed view (red)* and *Protogen SERVICES - Services panel* on LCDs.
  - Burn: thrust forward: the yellow block shows L/s, the cyan one the time left; it matches *DRIVES - Drive status (green)*. Let go: *IDLE*.
  - Drives: a lead per drive panel; the knob moves with thrust, green while lit. Turn one off: dark, *OFF*. Grind one a little: red *DMG nn%*, the DMG lamp and the third marker light.
  - Tanks: a lead per water tank with its fill; set one to stockpile: amber, *STOCK*, the STOCK lamp. Drain water below 10%: *LOW* lamp and the second marker blinks.
  - Picture: the ship in red with a box on each drive: white while it burns, red when damaged; check the boxes sit on the drives.
- [ ] **Comms (added 2026-11-27):**
  - Setup: a ship with two antennas, a laser antenna and a beacon. Put *NAV - Comms* on a virtual screen, and *Protogen NAV - Comms* on a wide LCD and a tall LCD.
  - Transmitters: keys R1, R2, L1, B1 in that order. Turn an antenna's broadcasting off: its key and switch go dark, its wire dims, and the log says *R2 ... silent* (amber); on again: *broadcasting, 50.0 km*. The range ladders follow each antenna's and beacon's radius slider.
  - Laser: link the laser antenna to another one: L1 lights, the terminal says *Laser link: linked - <grid>* and the log *L1 laser link up*; break it: *laser link lost*.
  - Signals: another grid with a broadcasting antenna or beacon in range is listed with its range and relation (yours or your faction's FRIENDLY, no faction or neutral NEUTRAL, at war HOSTILE). It is added to the log when it comes into range and *Signal lost* when it goes. A hostile one turns the SIGNALS chip red and shows the *SIGNAL ACQUIRED* pop-up. Turn off all your antennas: *RECEIVER OFF* and *NO RECEIVING ANTENNA*, and the scan dial stops.
  - Chat: send a message in global and faction chat: it is listed with *>* and the channel, and the chips count it. A message from another player shows the *INCOMING MESSAGE* pop-up for 10 s, wrapped on two lines. In multiplayer (SDX2) check that server messages are listed too.
  - Docking and damage: dock: *Docked to <grid>* in the log and terminal; undock. Grind a block off: *HULL DAMAGE: 1 block lost* in red.
  - Performance: the frame rate holds with the screen on, also with many signals in range.
- [ ] **WORKS WITH:** with only Virtual Displays loaded, Camera Overlays, 3D Star Map and Damage Control say *Not loaded*. Load each (sections 3-5): they say *Loaded* when you reopen the window. A seat with a MAP or DMG app shows *(not loaded)* beside it while that plugin is off.

## 3. With Camera Overlays (added 2026-11-26)

- [ ] **Overlay on camera screens:** put a camera block and a camera group on two screens. The plain corners and crosshair are gone; each picture has the Camera Overlays frame in its theme, the camera's name (*CAMS 2/3: CAM B* on the group screen), and *CAM*. Its overlay stays inside the picture as you look round.
- [ ] **Its settings apply:** in Camera Overlays' settings (Ctrl+Alt+O) change the camera overlay style and theme: the screens change. Turn *Camera view* off (or the plugin off): the plain VD frame comes back within a second.
- [ ] **Range and crosshair:** lock a target with the camera looking at it: the range shows. On a forward camera with railguns, the crosshair and gun marks show as on the full-screen camera view; *camera details* adds the zoom and gun lines.
- [ ] **Dock camera unchanged:** the dock camera screen still shows Docking Solutions' guidance, not the Camera Overlays frame.

## 4. With the 3D Star Map (added 2026-11-26)

- [ ] **Map apps:** the App list has *MAP - System map, MAP - Route, MAP - Route info*. Put them on three screens. System map: the map round your ship, the ship in the middle, following it as you fly. Route: with no route, the area round the ship from above; pick a destination in Flip and Burn's list (N): the whole route fits the screen, north up. Route info: destination, distance, time, top speed, flip point and *Water needed / aboard* (red if there isn't enough). Engage the autopilot: *Autopilot Flying 1/2*.
- [ ] **Paused:** in admin mode (Alt+F10 spectator / creative tools) the map screens say *Paused*; out of it they come back. In a world without SDX2 (a plain creative world) they say *Not an SDX2 world*.
- [ ] **Cost:** six screens with map apps keep the frame rate within a few fps of the map preview open.

## 5. With Damage Control (added 2026-11-26)

- [ ] **Damage apps:** the App list has *DMG - Hull, DMG - Damage log, DMG - View 1-4*. Hull: the ship picture with damage marks, fitted to the screen, the same as the Damage Control - Hull LCD app. Damage log: the log panel. View 1: only the ship's pictures, with the sides set for View 1 on Damage Control's LCD tab; change them there and the screen follows.
- [ ] **Damage shows:** grind a block: within a second or two the hull screen marks it and the log lists it. Switch Damage Control off (`/hull off`): the screens say *Damage Control is off*.

## 2. With Docking Solutions

Checks below that name HUD panels or LCD apps (Hull view, Radar, Cargo...) need an app plugin; skip them until the
rebuilt SDX2_Protogen provides apps again.

The log line for camera feeds is now *Virtual screen camera feeds ready.*

- [ ] **Virtual desk:** sit in a cockpit in first person and press Ctrl+Shift+D: screens appear round you (left, right, far left, far right, overhead, low centre) and the HUD panels go. Hold Alt and look round: the screens stay put in the cockpit as you turn your head, and fly with the ship. Each shows its app (the Docking Assist moves as you fly). Stand up: they go; sit down again: they're back without a key press. Press it again: they go and the HUD panels come back.
- [ ] **Every app:** the App list has the LCD apps, then HUD panels (Hull view, Radar, Ship card, Suit readout...), then CAM - Target camera. Put Hull view and Radar on two screens: both draw. Put CAM - Target camera on one and lock a target (Target View loaded): its picture sits inside that screen and stays there as you look round; look away and it doesn't pop up elsewhere; switch the desk off and it's back in its usual HUD spot.
- [ ] **Camera feeds (added 2026-11-13):** put a camera block on the skiff (name it `Cam Fwd`), sit, open the seat's terminal: the App list ends with *CAM - Dock camera (connector view)* and *CAM - Camera: Cam Fwd*. Put the camera on screen 1 and the dock camera on screen 2, switch the desk on: both screens show a live moving picture (stars, the Echo, your own hull) inside their frames, with the name in the top-left corner. Hold Alt and look round: the pictures stay inside their screens. Fly and turn: the camera picture turns with the ship and doesn't lag a frame behind (no jitter at speed). The dock feed matches what `/dock` shows for the same connector.
- [ ] **Camera feed states:** turn the camera block off: its screen says *Cam Fwd is off*; on: the picture is back. Grind it: *Camera not found*. A camera owned by someone else (not shared) isn't listed. Zoom the camera (sit in it via its terminal *View*, scroll, leave): the feed keeps that zoom.
- [ ] **Camera feed cost:** with F11 (or the Pulsar/Interim frame-time overlay) note the frame rate with the desk on and no camera screens, then with one camera screen, then two. Expect a drop with one feed, and about the same with two (they share `camfps`). `/vd camfps 10` and `/vd camres 360` should bring the frame rate back up; `/vd` shows the values. Switch the desk off: the frame rate returns to normal (no feeds are rendered).
- [ ] **Feeds go with their screens:** with camera screens up, turn the full-screen dock camera on (`/dock`): no camera pictures are left on screen over its view; turn it off: they come back on their screens. Same with the game HUD hidden (Tab, with "hide with game HUD" on) and with the desk switched off.
- [ ] **Camera groups (added 2026-11-13):** put three cameras on the skiff (`Cam A`, `Cam B`, `Cam C`) and group them as `Cams`. The seat's App list has *CAM - Group: Cams (3)*; put it on screen 1. It shows Cam A with *CAMS 1/3: CAM A* in the corner. Put *Virtual Screens: next camera in group* and *previous camera in group* on the cockpit toolbar: next -> *CAMS 2/3: CAM B* (a notification says so) and the picture switches at once; previous twice -> wraps to Cam C. Drag *Show on virtual screen* from Cam B (the cockpit's toolbar config, Cam B's actions) to the toolbar: pressing it shows Cam B. A camera not in the group says so. Rename the group with a space and a comma in it (`Bow, port`): the App list and the saved desk keep it; leave the seat and sit again: still there.
- [ ] **Feed overlays:** a camera block's feed has frame corners, a crosshair at the centre, its name top-left and *FOV nn°* bottom-right (zoom the camera and the number changes). The dock camera feed has the dock camera's guidance: REC, crosshair, brackets with the range on the target dock, corridor rings, readout strip and advice; fly at a station dock: the brackets sit on the dock's connector in the picture (within a few pixels) and move smoothly with it.
- [ ] **Dock camera offset (added 2026-11-13):** sit in the skiff, `/dock offset`: it names your connector and says 0 m. `/dock offset 0 1.5`: the virtual screen dock feed, the Docking Assist's live view and the full-screen dock camera all look from 1.5 m higher (the connector's face shows below the crosshair); the brackets still sit on the target dock in the picture, and RANGE / OFFSET read the same as before. `/dock next` to a second connector: it's back on its face (not moved); `next` back: 1.5 m up again. Restart the game: still saved. `offset reset`: back on the face.
- [ ] **Docking Assist with the live picture:** put *DOCK - Docking Assist* on a virtual screen. Its view box shows the live dock camera picture (title *DOCKING ASSIST - LIVE*) with the dock's face square, the approach tunnel and the target ship's outline drawn over the real dock and ship, lined up; the scope, gauges and next step round it stay solid. `/vd dockfeed off`: back to the drawn view on its dark background. The same app on a real LCD is unchanged (drawn view). Switch to the full-screen dock camera: the virtual screens go, and come back after.
- [ ] **Feeds with Target View:** with Target View loaded, put CAM - Target camera on one screen and a camera block on another, lock a target: both pictures show, neither shows inside the other, and the main view's brightness doesn't pulse. Check the game log has *Virtual screen camera feeds ready.* and no *desk camera feed failed* lines.
- [ ] **Background opacity:** set *Virtual screen background* to 50%: the cockpit shows through the screens; 0%: no backgrounds at all, just the panels' text and bars; 100%: solid again.
- [ ] **On/Off switch:** in the seat's terminal, *Virtual screens* shows On after the key press. Switch it Off: the screens go. Switch it On, close the terminal: they're up. The toolbar action *Virtual Screens: on / off* flips the same switch. A seat you've never switched on stays off.
- [ ] **With HUD On off:** turn "HUD On" off in the theme editor: the dock camera still shows its overlay, and the virtual desk still comes up; the HUD panels stay hidden.
- [ ] **Desk count and layout:** in a seat's terminal set *Number of virtual screens* to 3 and *Virtual screen layout* to Centre: three screens in a row, the middle one straight ahead. Switch to Sides: left, right and far left, the middle clear. Set 6 with Centre: two rows of three. Drag *Virtual screen distance* from 0.7 to 1.5 m: the screens move further off and look smaller (they keep their real size). A control seat has the same settings.
- [ ] **Desk apps:** in the seat's terminal, the *Virtual Screens* list sits just under the game's LCD settings. Highlight *Virtual Screen 1*, then click Cargo in *App*: screen 1 shows Cargo. Highlight screen 2 and set *Content* to None: it goes empty, and the App list shows None. Set Content back to Apps: it gets the first app. Another seat still has the default set. Try `/vd distance 0.6`: the screens come closer (they keep their angle, so they look the same size). `/vd size` says sizes are on the Layout tab.

## 6. Layout editor, per-seat settings and fixed panels (added 2026-11-27)

- [ ] **Tabs:** Ctrl+Alt+V shows General, Screens, Layout and Help across the top, the picked one underlined in gold, Defaults and Close at the bottom. Help scrolls and has THE LAYOUT TAB and EVERY SEAT ITS OWN.
- [ ] **Fixed in space:** with the screens on, hold Alt and look round slowly: each screen stays where it is in the cockpit and is seen at an angle from the side (it doesn't turn to face you). Text stays sharp as you lean in. A camera screen, the dock camera and the Docking Assist's live picture stay put the same way, picture inside the frame with the overlay on top. Only the Target View screen stays flat to your view.
- [ ] **Seat picker:** build a test grid with a desk and two cockpits. Sit in Cockpit 1: Seat lists *Seats not set yet (default)*, *Cockpit 1 (you're here)*, then the desk and Cockpit 2 marked *(default)*. Pick Cockpit 2 and set screen 1 to Cargo; pick the desk and set screen 1 to Power. Sit in each: each shows its own. A fresh seat shows the default desk. *Use the default desk* on Cockpit 2 puts it back.
- [ ] **Layout preview:** on Layout, the preview shows the grid, the orange straight-ahead cross and the blue view box, with each screen numbered and its app named. Drag screen 2 onto screen 1: it stops flush against it and never overlaps. Drag the gold corner: it grows in whole steps, and stops at a neighbour. Mouse wheel over the preview resizes; arrow keys nudge a cell. Leave the window and sit: the screens are where the preview put them.
- [ ] **Shapes:** set screen 1 to Square, screen 2 to Wide, screen 3 to 4:3 with a Damage Control view, the map and a camera: each fills its screen without stretching. A shape that doesn't fit says *No room for that shape here*.
- [ ] **Add and remove:** Add screen until 12 (then it says up to 12); Remove screen takes the picked one away and the later ones move up a number with their apps. Sides and Centre put the screens back in the ready-made layouts.
- [ ] **Hidden by the cockpit:** in a cockpit whose frame sits close in front of you, a screen behind the frame is hidden by it; lowering *Distance in this seat* brings it in front.
- [ ] **Old settings:** a seat set with the previous build keeps its apps and gets the Sides or Centre layout it had, with the same number of screens.

## 7. Vanilla and modded ships (added 2026-11-28)

- [ ] **SDX2 unchanged:** in the SDX2 creative world, on a ship with fusion drives, water tanks and WeaponCore guns, every app reads as before: Drive status shows FUSION drives with SIG rows, Fuel says *N fusion* with water, Weapons lists the WeaponCore guns.
- [ ] **Hydrogen ship:** in a vanilla creative world (no SDX2 mods), sit in a ship with hydrogen thrusters and hydrogen tanks. Drive status shows a panel per forward hydrogen thruster with a TYPE row, rings and log say H2. Fuel says *N hydrogen*, a Hydrogen bar, the burn at full thrust and how long it lasts. Status, Hull, Feed, Master control and Avionics label the propellant H2.
- [ ] **Ion ship:** a ship with only ion thrusters: Drive status shows DRAW instead of BURN and the log POWER FEED; Fuel shows *Full thrust draws* in MW; Reaction monitor's left ladder says BATTERY; Avionics shows DRIVE DRAW and POWER FEED OK.
- [ ] **No cockpit forward:** sit in a seat facing sideways on a ship whose big thrusters push one way: those thrusters are the main drives.
- [ ] **Vanilla guns:** fit a gatling turret, a missile turret, a fixed gatling, a rocket launcher and a railgun. Weapons lists each with its rounds and magazine; the turrets show TRACKING and the target's name and range when they lock on an NPC; the railgun shows CHARGE while it charges and the Railgun app draws it. Empty one gun: EMPTY, then RELOAD when a magazine is in its inventory.
- [ ] **Jump drives:** add a jump drive: Status and Fuel show a *Jump* bar with charge and *charging*, then *ready* once full. Remove it: the rows go.
- [ ] **Services on hydrogen:** with hydrogen tanks and no water tanks, Services shows HYDROGEN STORE and H2 in the tank labels.

## 8. App names (added 2026-11-28)

- [ ] **Grouped list:** in a seat's terminal and on the Screens tab, the App list runs SHIP, POWER, DRIVES, WEAPONS, NAV, AVIONICS, COCKPIT, SERVICES, then the CAM, DOCK, MAP and DMG apps; no two names look alike.
- [ ] **LCD scripts:** an LCD's Script list shows *Protogen POWER - Reactor*, *Protogen DRIVES - Drive status (green)* and the rest under the same groups.
- [ ] **Old settings:** a seat and an LCD set up with the previous build keep their apps (the saved keys didn't change, only the names).
- [ ] **Gun wireframes:** on a ship with gatling turrets, missile turrets and a fixed railgun, the Weapons view shows one turning wireframe per gun model, shaped like that block, named under it with its count and READY. A turret that locks on a target is drawn aiming the same way. On SDX2 the PDCs, railguns and torpedo launchers show their own models. The frame rate doesn't drop with the Weapons app on screen.
- [ ] **Services back to the original look (changed 2026-11-28):**
  - [ ] The long panel, Air and doors, List and Tanks look as they did before the summary tiles.
  - [ ] Open a door and switch off a vent and a tank: each is named in the attention list or its part; closing and switching back on clears it.
  - [ ] Its panel apps (lamps, levels, trends, modules, service list, status dials, tank cards, ship name, attention; rooms, doors; cards, totals) fill their screens.
- [ ] **Target lock at the screen's edge (crash fix, 2026-11-28):**
  - [ ] Put CAM - Target camera on the leftmost screen and lock a target with that screen half off the display: no crash; the picture fills the part on screen.
  - [ ] Look round slowly and quickly past all four edges with the target locked: no crash, and the picture comes back when the screen does. Zoom Target View too.
  - [ ] Switch the screens off: Target View's picture is back at its own spot and size.
- [ ] **Camera groups app and hotbar (added 2026-11-28):**
  - [ ] With two or more terminal groups of cameras, put CAM - Camera groups on a screen: the first group's picture, its slot lit, a pip per camera.
  - [ ] On the toolbar, *next / previous camera group* moves along the hotbar; *next / previous camera* moves the pip; going back to a group shows the camera you left it on.
  - [ ] A camera's *Show on virtual screen* switches to its group. With Camera Overlays on, the hotbar is still on top and its readouts can still be read.
  - [ ] A ship with no camera groups: the screen says *No camera groups on this ship*.
- [ ] **Clicking the screens (added 2026-11-28):**
  - [ ] With CAM - Camera groups on a screen, look at it and hold Ctrl+Alt: the cursor appears and your view stays where it was. Let go: back to the game.
  - [ ] Click each hotbar slot, the arrows and the pips: the slot under the cursor is lit, and what you click is what changes (try a screen seen at an angle).
  - [ ] Left and right click the picture of a hub and of a *CAM - Group* screen: next and previous camera. No weapon fires or tool runs from the clicks.
  - [ ] With the Suit HUD showing too: one cursor, and both its switches and your screens can be clicked.
  - [ ] With no camera group screen showing, Ctrl+Alt brings up no cursor from Virtual Displays. The settings window's checkbox switches clicking off.
- [ ] **Panel apps (added 2026-11-28):**
  - [ ] Each console's panels follow it in the app list, on virtual screens and in an LCD's script list.
  - [ ] A few on cockpit screens and LCD panels (drive 1, hardpoints, ship console systems): the panel fills the screen with nothing cut off or bleeding in from its neighbours.
  - [ ] Two or three on virtual screens side by side: readable, and the backdrop follows the Background setting.
  - [ ] The docking box is its old shape, now in glowing lines.
- [ ] **Gun outlines (changed 2026-11-28):** the figures are fewer, bolder lines with the far side hidden: each gun is recognisable, barrels show, nothing flickers badly as it turns, and the frame rate holds with the Weapons view open.

## 9. Cockpit console set (added 2026-11-28)

- [ ] **The nine apps:** each COCKPIT app draws on a seat screen and as a *Protogen COCKPIT - ...* LCD script; *Whole console* fits a tall screen without overlaps.
- [ ] **Live:** switch the lights, an antenna and the dampeners off: their keys and toggles change on the overhead banks, the green board and the scanner. Grind a door: its keys turn red.
- [ ] **Flying:** the thrust bars and figures follow your thrusters, the chart scrolls, the docking box (glowing vector lines) drifts with sideways motion and turns green near a connector, the reticle rolls with the ship.
- [ ] **Frame rate:** no drop with *Whole console* on screen.
- [ ] **Reserve columns:** on a tall screen and an LCD, the three columns match the tank and battery levels (red under 15%) and the keys follow their systems.

## Camera screens: overlay on top, pictures turned to your seat (2026-11-28)

- [ ] **Overlay shows on panels (fixed):** the camera picture covered everything drawn over it on cockpit screens. Now a camera screen shows the Camera Overlays frame (or, without it, the corners, crosshair, name and zoom), and the dock camera screen shows its guidance.
- [ ] **Rolled cameras:** cameras mounted upright, on their side and upside down, all looking forward, on screens from a cockpit: all are the same way up as your view.
- [ ] **Other seats and directions:** a seat turned or tipped differently: the same cameras turn to match it. Looking straight up shows behind you at the top; straight down shows ahead at the top.
- [ ] **Rotor / hinge camera:** turning it keeps the seat's up on top.
- [ ] **Overlay follows:** with Camera Overlays, a sideways-mounted forward camera has its railgun crosshair and gun marks on the right spot of the turned picture.
- [ ] **Switch:** `/vd upright off` (or the settings checkbox) gives each camera its own way up again; `on` turns them back.

## Shared mouse cursor and clickable cockpit keys (added 2026-11-28)

- [ ] **Camera groups:** hold Ctrl+Alt, click hotbar slots, pips and the picture as before. The view stays still while the cursor is up.
- [ ] **Rebind:** settings window, *Mouse cursor key*: bind a side mouse button. It now brings up the cursor here, on the map and on the HUD panels; Delete puts Ctrl+Alt back.
- [ ] **Cockpit keys:** put *COCKPIT - Reticle*, *Overhead left* and *Propulsion board* on screens in a ship. With the key held, the dampener, light, gear/connector and antenna keys outline under the mouse; a click does what Z, L, P and O do, and the lamp follows (gear and connector lamps show the block on, not locked: watch the DOCK keys and the HUD's park sign).
- [ ] **Other keys:** reactor, battery, drive and door keys don't outline and do nothing.
- [ ] **Panels and curved layout:** the same on a single-panel version of a cockpit app, and with the screens flat and hung round you: the outline sits on the key you point at.

## Zoom, panel list and details (added 2026-11-28)

- [ ] **Zoom:** *SHIP - Ship console*, *SHIP - Hull console* and *DRIVES - Drive status* on screens. With Ctrl+Alt held, panels outline and name themselves where they're drawn; a click fills the screen with that one. < BACK and right click return.
- [ ] **Whole cockpit and avionics strip:** click into a screen, then a panel inside it; MAIN goes straight back.
- [ ] **Narrow screens:** a console on a near-square screen: a click on the picture does nothing; the PANELS button opens the list, and the list's buttons fit.
- [ ] **Details:** DETAILS on a few apps: the tabs make sense for the panel, readings match the terminal, pages turn, and the text is readable at your screen size (flat and curved).
- [ ] **Switches:** ON/OFF, battery mode, tank stockpile, vent, door, connector, gear and antenna change the block. ALL OFF asks "SURE? OFF" first. On a server, blocks that aren't yours don't switch.
- [ ] **After leaving the seat** and coming back, and after changing a screen's app, the screen shows the right thing.

## Clicks and the wheel on ship apps (added 2026-12-19)

Do each on a virtual screen (curved and flat) and on a HUD panel (Transparent panels on and off, first and third person).

- [ ] **Empty clicks:** on an app with no panels (*PWR - Reactor*, *Fuel*), a click on the picture does nothing and nothing is outlined; DETAILS in the corner opens the details.
- [ ] **Comms buttons:** GLOBAL, FACTION and PRIVATE outline under the mouse; a click lists only those messages and frames the button, another click shows all. FRIENDLY, NEUTRAL and HOSTILE do the same for the signals. A click elsewhere on the messages still zooms into that panel, and the filter stays.
- [ ] **Comms wheel:** over the messages, down goes to older ones and up to newer, and the bar on the right moves. Over the signals and the terminal, those scroll. While scrolled back, a new message doesn't move the list.
- [ ] **Two Comms screens** keep their own filter and scroll; a Comms LCD shows everything.
- [ ] **Details wheel:** the wheel turns the pages of a long list.
- [ ] **Corner buttons:** PANELS and DETAILS don't cover the Comms buttons, on wide and tall screens. On an app with keys all round (*Cockpit - Scanner*), they still can be read and clicked.
- [ ] **Keys open their blocks:** on Services (GEN / VENT / GRAV / MED, the dials, the bottom boxes), Reaction, Power Grid's left rail, Feed's lamps, Fire Control's tabs, Avionics' top row and the Cockpit keys: each outlines under the mouse and opens DETAILS at the right list; right click goes back.
- [ ] **Switching keys:** Avionics' DAMP and PARK switch the dampeners and the gear or connector, like the Z and P keys. Nothing else on an app's picture switches a block.
- [ ] **Menus:** Power Grid's SHIP / DRIVES / CARGO / COMMS / SENSORS and the systems screen's NAV / COMMS / PWR show that app; < BACK returns.
- [ ] **Lists:** on a ship with more than fit, the wheel scrolls Services' attention list, vents, doors and tanks, the rooms and open doors, Weapons' and Fire Control's guns, Feed's drives and tanks, Avionics' contacts, alerts and events, and Cargo's items. Two screens scroll apart.
- [ ] **Sensors filter:** FILT steps ALL, HOS, UNK, FRD and both the plane and the list follow.
- [ ] **Zoomed panels:** the same keys and lists work inside a panel zoomed into.
- [ ] **Page looks:** DETAILS and PANELS from each kind of app take its colours, key shape and frame; every name, reading and key can be read, also on a HUD panel with Transparent panels on.

## Second screen (added 2026-12-21)

Needs two monitors. Do it with Virtual Displays alone, then with the 3D Star Map, Damage Control and Docking Solutions second screens on.

- [ ] **On its own:** 2nd Screen tab, Second screen on: a window fills the other monitor; with no screens it says how to add them. Add screen, pick an app: it shows in the preview and on the window within a second.
- [ ] **Hidden on its own:** with no other second screen on, the row of buttons is still there; the window's close button or its button in the row hides it, and its button brings it back (Fill its place on and off).
- [ ] **One monitor:** with Second screen on, no window and no row of buttons open, and the tab says "Needs a second monitor" for this window and for the other plugins' that are on; Edit on 2nd screen only says it needs one. Connect a second monitor: the window opens by itself within a second or two. Unplug it in play: the window closes, the setting stays on.
- [ ] **Three monitors:** the Monitor lists (this window's and the other plugins') show Auto and the two monitors without the game. Put this window on one and the map on the other: each has its own row of buttons with only its own windows, and Virtual Displays' row works. The tab shows a button for each monitor and its layout; picking a plugin shows its monitor. Next screen in Edit layout moves a window across, at once.
- [ ] **The game's monitor:** move the game to another monitor: the windows leave it within a second or two, and the settings stay as they were. Unplug a window's monitor: it joins the others; plugged in again: it goes back.
- [ ] **Panels from other plugins:** with one loaded, it is in Plugins on it, with Turn on / off, Hide / Show, Share and Monitor working.
- [ ] **Editing:** drag, resize (corner and wheel), arrows and Remove change the window at once; Copy the HUD brings the HUD panels over; tick boxes hide one screen.
- [ ] **Apps:** ship apps, Comms, Route info and the map's app read right on the window (text lines up, nothing spills out of its screen); camera screens show their frame and "The picture shows in game only".
- [ ] **Clicks:** on the window, a ship app's keys open DETAILS, right click goes back, the wheel scrolls Comms; a click on another plugin's app reaches it.
- [ ] **Out of a seat:** the screens' outlines and "Sit in a cockpit or seat"; back in a seat they fill again.
- [ ] **Shared monitor:** with the map on, this window sits in the column beside the map with the others; Share changes its width; the row of buttons at the top hides and shows it, and the tab's Show it brings it back.
- [ ] **Managing the others:** in the preview, click the map, Damage Control and Docking: Turn off / on, Hide / Show, Share and (map) Others' side change them and their own settings show the same after a restart.
- [ ] **Placing by hand:** in the preview drag each window's edge, corner and middle (Virtual Displays' off its screens): the windows on the second screen follow when the mouse comes up; edges snap to each other. Right-click: back in its automatic place. Reset layout: all back. Damage Control's 2nd Screen tab shows the same boxes.
- [ ] **Edit layout on the second screen:** its button at the right of the row (and Edit on 2nd screen in the tab) puts boxes over the monitor; drag and size them there; Done or Esc ends it; the game keeps running.
- [ ] **Touch in Edit layout:** seated and flying, drag a window with one finger: it follows without jumping and the ship doesn't turn. Two fingers on a window: it widens and heightens as they spread. A double tap: its automatic place.
- [ ] **Touch on the windows:** tap, long press and drag on Virtual Displays' screens (click, back, scroll), and touch the button row and the other plugins' windows: the ship never turns and the game keeps the focus.
- [ ] **Borders:** each window has a thin border with corner brackets, each Virtual Displays screen one in its Frame colour (none with Frame off); nothing important is cut off at the edges.
- [ ] **Docking hidden until needed** (its setting, or Hide until needed in the tab): its button says AUTO and the others use its space; near a connector the window opens by itself, and goes a few seconds after leaving.
- [ ] **Shared means filling:** with Fill its place off in Virtual Displays and Damage Control, turn the map on: both windows fill their places (no floating windows); map off again: back to normal windows.
- [ ] **Fill its place** off: a normal window you move; on again: back in its place. Dragged onto the monitor with the game, it goes back to its own once let go.
- [ ] **Leaving the world** closes the window; the next world opens it again. The game's frame rate stays as it was with the window up.

## Script screens: tags and Custom Data (added 2026-11-28)

- [ ] **LCD tag:** name an LCD `LCD [VD:Status]`, set Content to Text and images and type something with a coloured font and an image: *SCRIPT - Status* is in the app list and looks like the LCD (colours, size, alignment), on a curved and a flat layout.
- [ ] **Script sprites:** a programmable block script that draws sprites (bars, icons, clip rects) to a tagged LCD: the virtual screen matches it and keeps up. The same on the PB's own screen and on a cockpit screen (*screen 2* and so on).
- [ ] **In-game app:** set a tagged LCD to Scripts and pick Clock or Energy. Note whether it draws when the real LCD is far away or behind you.
- [ ] **Shapes:** a wide LCD and a square one on 4:3 screens are fitted with their own shape, not stretched, and nothing spills outside.
- [ ] **Custom Data:** put `[VD:Notes]` and a few lines in any block's Custom Data: *TEXT - Notes* shows them with columns lined up; editing updates it; `[/VD]` ends it.
- [ ] **Missing:** remove the tag, turn the block off, set Content to No Content: the screen says why.
- [ ] **Another ship:** the same tags on a second ship show on the same desk.
- [ ] **On a server:** a tagged screen driven by a script there updates; blocks that aren't yours aren't listed.

## Mouse wheel zoom on camera screens (added 2026-11-28)

- [ ] With Ctrl+Alt held over a camera group screen, wheel up zooms in and down out; the FOV readout follows; clicks still cycle.
- [ ] Each camera keeps its own zoom as you cycle. A single-camera screen zooms too.
- [ ] At the widest and closest zoom, the first notch back answers at once.
- [ ] The camera block's own view is unchanged, and the wheel doesn't change the toolbar while the cursor is up.

## Other plugins' apps: wheel and clicks (added 2026-12-06)

- [ ] With the 3D Star Map on a virtual screen (*MAP - System map*), hold Ctrl+Alt over it: the wheel zooms the map, and the ship doesn't turn or change toolbar.
- [ ] A plugin that calls `SetAppClick` (the 3D Star Map does): left and right clicks on its app reach it, the screen redraws when it answers, and the ship's controls don't take the click.
- [ ] Clicks on ship apps (keys, DETAILS) and camera screens (next / previous camera, hotbar) work as before, with the map loaded.
- [ ] Unload a world and load another: the wheel and clicks still reach the map's apps (the game log says *takes the mouse wheel* and *takes clicks* once per load).
