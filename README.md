# Protogen Systems - Virtual Displays

A Space Engineers client plugin (Pulsar) that hangs up to twelve **virtual screens** round you in a cockpit, seat or crash
couch, in first person. Each screen shows an app: a live **camera feed** from a camera block or camera group, the
**Target View** picture of your locked target, the **Docking Assist** and dock camera (with the Docking Solutions
plugin), what **scripts** put on the ship's blocks ([tags and Custom Data](#scripts-tags-and-custom-data)), or apps
that other plugins and mods add through its API.

![Virtual screens round a cockpit seat, with Docking Solutions' picture-in-picture window at the top left](docs/cockpit-screens.jpg)

![Ship consoles on the virtual screens](docs/cockpit-consoles.jpg)

It works alone, and with the other Protogen Systems plugins through their APIs (see
[Working with the other plugins](#working-with-the-other-plugins)).

Client-side only: the server needs nothing, and other players don't see your virtual screens. Two things do reach the
server, as they would from the game's own controls: the switches in the ship and cockpit apps (blocks on or off,
batteries, tanks, vents, doors, connectors, dampeners, lights, gear, antennas), and the choice of one of this plugin's
LCD scripts on a real LCD. Players without the plugin see that screen blank, and one who can use the screen (a faction
mate, say) switches it back to no script for everyone when they come near it: the game does that with any script it
doesn't know. Pick the script again afterwards, or keep these scripts to screens only you can use.

**Bugs, questions and feature requests:** join the [Protogen Systems Discord](https://discord.gg/7385kKGj8T), or open an
[issue on GitHub](https://github.com/DrummDrumm/ProtogenVirtualDisplays/issues). For a bug, say what you were doing and what happened, and
add a screenshot or your game log if you can (check the log for personal details before posting it).

## Install

Pulsar → Plugins → **Protogen Systems - Virtual Displays** → enable, restart the game. For a local build, run
`Deploy-LocalDev.ps1` (with the game closed), then enable it under Pulsar's local plugins.

The toolbar actions and terminal controls keep their old `Protogen_Desk*` IDs, so toolbar slots filled before still work.

## Using it

Sitting in a cockpit, seat or crash couch in first person, switch its virtual screens on with **Ctrl+Shift+D**, the cockpit toolbar action **Virtual Screens: on / off**, `/vd on|off`, or the **Virtual screens** On/Off switch in the seat's terminal. You get up to twelve screens hanging in the cockpit round you, fixed in place like real screens: they don't turn to follow your head. Hold **Alt** (free look) and look round to read them. The setting is saved per seat: while it's on, the screens come up whenever you sit there, and go when you stand up. Press the key again to switch them off. 

Each screen runs one app: the built-in ship apps, this plugin's camera feeds and Target View's target camera, the Docking Assist with the Docking Solutions plugin, the map app with the 3D Star Map, the route info app with its Route Planner, the hull and damage apps with Damage Control, or an app another plugin adds through the API. Each seat keeps its own screens (apps, layout, distance, background), so a desk and two cockpits can all differ. They're saved on this PC by the seat, and found again when the ship comes back from a server's hangar or a blueprint with new block IDs (by the ship's name, the seat's place and its block type). Set them up in the settings window (Ctrl+Alt+V, see below), or per cockpit or control seat in its terminal, under **Virtual Screens**, right after the game's own LCD settings. It works like the vanilla screens: highlight a screen in the list, set **Content**, then click the app.
- **Virtual screens:** On/Off for this seat (the same switch as the key and toolbar action).
- **Number of virtual screens:** 1 to 12 (new ones go wherever there's room; place them on the settings window's Screens tab).
- **Virtual screen layout:** puts the seat's screens in a ready-made layout. *Sides* keeps the forward view clear (screen 1 left, 2 right, 3 far left, 4 far right, 5 overhead, 6 low centre); *Centre* puts them in a row straight ahead, 36° apart, left to right (six make two rows of three, top row first).
- **Virtual screen distance:** how far the screens hang from your eyes in this seat, 0.7 to 1.5 m (seats you haven't set use the `/vd distance` value).
- **Virtual Screens** list: "Virtual Screen 1 (left)" and so on, one per screen in use (hover a screen to see its app).
- **Content:** *None* leaves the highlighted screen empty; *Apps* turns it on.
- **Virtual screen background:** 0–100%. 100% is opaque like a real screen; lower lets the cockpit show through; 0% drops the backgrounds so the panels float.
- **App:** the app on the highlighted screen: other plugins' apps (through the API), then *CAM - Target camera*: the Target View plugin's camera view of your locked target, shown on that screen while it's in view (and back in its usual spot when the desk is off). While you zoom it or aim in it, it's on your HUD as usual. Without Target View, or with nothing locked, that screen says so. Last come the live camera feeds: *CAM - Dock camera (connector view)* (with the Docking Solutions plugin: your connector's face, looking out, the same view and connector as its dock camera) and *CAM - Camera: <name>* for each camera block on this ship (and anything joined to it by rotors, pistons or connectors) that you're allowed to use, at that camera's own zoom, and *CAM - Group: <name> (n)* for each terminal group with cameras in it. A group screen shows one of its cameras at a time (the first by name to start with), with *GROUP 2/4: CAMERA NAME* in its corner: step through them with the cockpit toolbar actions *Virtual Screens: next camera in group* / *previous camera in group* (every group screen in that seat steps), or put a camera's own *Show on virtual screen* action on the toolbar to jump straight to it. Which camera a group screen shows is kept until you leave the game. *CAM - Camera groups* puts every group on one screen, with a **hotbar** along the bottom of the picture: a numbered slot per group with the shown one lit, and a pip above it for each of that group's cameras (with more groups than the screen's width holds, the ones around the shown one, with arrows). The cockpit toolbar actions *Virtual Screens: next camera group* / *previous camera group* step along it, *next* / *previous camera in group* step through the shown group (each group remembers its camera), and a camera's *Show on virtual screen* moves it to a group that has that camera. **Clicking:** hold **Ctrl+Alt** for the mouse cursor all the Protogen Systems plugins share and click a hotbar slot (or an arrow), a camera's pip above the bar, or the picture of any camera group screen (left click: next camera, right click: the one before). The **mouse wheel** over a camera screen (a group, the camera groups or a single camera) zooms the picture: up in, down out, within that camera's zoom range. The zoom is kept for each camera until you leave the game and doesn't change the camera block. The dock and target cameras don't zoom. Let go to return to the game. The cursor only comes up while a screen with something to click is showing. Change the held key with *Mouse cursor key* in the settings window (a side mouse button works; it changes it for all the Protogen plugins), or switch clicking off there. A camera that's off, gone or not yours says so on its screen. **Pictures are turned to your seat:** a camera block's or group's picture is rotated so that up in the seat you're in is up in the picture, however the camera is mounted (on its side, upside down, on a rotor or hinge, or with you in a seat that faces another way). A camera looking straight up has what's behind your seat at the top, one looking straight down what's ahead, as if you tipped your head. The dock camera was already upright to your seat. Switch it off with *Turn pictures to your seat* in the settings window or `/vd upright off`.

Built-in ship apps, for the ship you sit in (and anything joined to it by rotors and pistons; ships docked by connector aren't counted). They read what your game already has: the numbers about once a second, the block lists every 5 seconds.

**The cockpit console set** (COCKPIT) redraws one console from the show, screen by screen. On the virtual screens (not on LCDs) some of its keys can be clicked with the mouse cursor (hold **Ctrl+Alt**); the key under the mouse is outlined, and a click does what the game's own key does from your seat: **dampeners** (Z), **lights** (L: the headlights the game's key switches), **gear, docking clamps and connectors** (P: park), **antennas** (O: broadcasting). The other keys only show; reactors and power are left off the mouse on purpose.

- *COCKPIT - Overhead left:* The left overhead lamp bank: a key for each function aboard (lit on, dim off, red damaged), a toggle for each, the load and battery rings and level bars.
- *COCKPIT - Overhead right:* The right overhead bank: weapons, sensors and lights cautions, a lamp for each gun ready, the thrust each way as a keyboard, cargo, water and oxygen, speed.
- *COCKPIT - Thrust control:* Thruster control: the main drives and RCS groups as bars, the propellant and oxygen columns, the thrust wave and a column of figures for each thrust direction, pitch and yaw.
- *COCKPIT - Telemetry:* The candle chart of the power load (red while the batteries drain), the thrust history under it, and segment columns for water, oxygen, battery, cargo, hull, reactor and thrust.
- *COCKPIT - Docking box:* The docking box, drawn in glowing vector lines: steer it onto the centre cross. It follows the locked target, else your drift; the stripes are your closing speed; it turns green with a connector in range.
- *COCKPIT - Reticle:* The reticle: rings that roll with the ship, a marker toward the target or your sideways motion, speed, function keys and dampener, gear and dock keys.
- *COCKPIT - Propulsion board (green):* The green main propulsion controller: level ladders, sixteen system keys joined in pairs and the reactor, dampener, docking and fire control keys.
- *COCKPIT - Scanner station:* Active scanners: COM, FUS, SPL, RDL and LAN keys (cream while emitting), the half-life tables, sixteen system keys with how many are on, and four counters.
- *COCKPIT - Reserve columns:* Three tall columns for propellant, oxygen and battery (red when low), twelve system keys with how many are on, and a dial for the power load and thrust; for a tall screen.
- *COCKPIT - Whole console:* The whole console from the cockpit, all eight screens in their places with the switch strips, for a tall screen.

Put each on its own screen in the places they have on the console, or use *Whole console* on a tall one. Every lamp, bar and figure that can show something about your ship does; the half-life tables are decoration. On an LCD they're displays only; on the virtual screens a few keys can be clicked (above).

The App list groups them by what they show, the group first in the name:
- **SHIP:** the whole ship (status, cargo, the ship and hull consoles).
- **POWER:** reactors, batteries and the power grid.
- **DRIVES:** the main drives and their fuel.
- **WEAPONS:** guns, the railgun and targets.
- **NAV:** flight, approach and comms.
- **AVIONICS:** the green cockpit set.
- **COCKPIT:** the screens of one Expanse cockpit console, singly or all together.
- **SERVICES:** life support, air, doors and tanks.
- Then **CAM**, **DOCK**, **MAP** and **DMG** from the camera feeds and the other plugins.

*(simple)* marks the plain text cards; a colour in brackets marks the screens drawn in one look, such as *(cyan)* for Master control. The LCD scripts have the same names with *Protogen* in front.

The apps are drawn after SDX2's ships but work on any server. On SDX2 they read the fusion drives, water tanks and WeaponCore guns. Elsewhere they adapt:
- **Main drives:** the thrusters pushing the ship forward (to the cockpit's front, else the way with the most thrust).
- **Propellant:** whatever those drives burn, so hydrogen for hydrogen thrusters. Ion and atmospheric drives show the power they draw and the batteries instead.
- **Weapons:** vanilla turrets, gatlings, autocannons, launchers, artillery and railguns, with rounds in the magazine, the railgun's charge and the turret's target.
- **Jump drives:** their charge on Status and Fuel when the ship has any.
- **SDX2-only rows** such as the one-axis drive check show only on SDX2.
- *SHIP - Status (simple):* speed, mass, battery charge, the drives' propellant, oxygen, cargo, damaged and broken blocks, dampeners, gravity and docking.
- *POWER - Power (simple):* load against what the ship can make, battery charge, charging and discharging, time to full or empty, reactors, solar and other producers.
- *POWER - Reactor:* the reactor console from the show: three tapered green gauges (reactor output, the ship's load and battery charge) with red readouts and warning lamps for low fuel, overload and a flat battery, beside the red containment ring. The ring's band lights round with the reactors' output (*CORE n%* above it), the arc on its left shows the fuel in the reactors and the arc on its right the batteries, there's a lamp on top for each reactor (green working, orange on with no fuel, dark off), and the core's dots are the fuel aboard, flickering faster the harder the reactors run. Below it, how long the fuel lasts at the present output (the reactors' own *Time Left*, which counts SDX2's unburnt fuel as well as pellets). It is also an LCD script (see below).
- *POWER - Reactor hologram:* the same numbers round a hologram of the round part of an SDX2 military fusion reactor: its panelled sphere, the octagonal belt below the middle, the hub on top and the ring of injector nozzles, as a cyan wireframe turning above a projector. The core glows and pulses and the nozzles fire beams into it with the reactors' output, and the sphere turns faster the harder they run; it fills from the bottom with the fuel in the reactors, a bright ring marking the level. Output, load, fuel time and battery sit in the corners with leader lines to it, a lamp for each reactor above it and the state under it (*CONFINEMENT STABLE*, *FUEL LOW*, *OVERLOAD*, *IDLE*, *REACTORS OFF*). The whole hologram turns amber when the fuel runs low, and goes dim and still when the reactors are off.
- *SHIP - Ship console:* a wide ship console after the cockpit screens in The Expanse. It shows:
  - **Tanks:** each water, oxygen and hydrogen tank as a capsule filling from the bottom, piped to a cargo block that shows how full the cargo containers are. With more than five tanks, it shows one capsule per kind.
  - **Systems:** drives, RCS, reactors, batteries, antennas, gyros, connectors and dampeners. Each has an *ON* switch (cyan when all are on, orange when only some are) and an *OK* switch (orange when any are damaged).
  - **RCS triangles:** the thrust in use each way (forward, up and port above the bar, aft, down and starboard below it), and turning in pitch, yaw and roll. A triangle is dark when nothing can push that way.
  - **Burn plan to a full stop:** flip so the drives face the way you're going (the turn is estimated at half a radian a second), then burn the drives until you stop. It's drawn as the speed over that time under the phases' step lines, with the time, the g and the distance to stop. An amber line marks how long the dampeners would take as the ship points now.
  - **Battery cells:** one bar per battery, up to ten (with more batteries, they're shared out between the bars), red below 20%.
  - **Side gauges:** a thin gauge beside each panel shows water, load and battery.
- *SHIP - Ship console (power history):* the same console with a graph of the last two minutes of power load (cyan columns, orange near the limit) under a cream step line of what the ship can make, in place of the burn plan.
- *NAV - Approach tunnel:* your flight path as cream square frames flying past toward where you're heading. They move faster the faster you go, in a blue corridor with a ship marker. Flying backwards, the frames run the other way and an amber cross marks your retrograde. Under it are lamps for dampeners, docking (blinking when a connector is ready) and landing gear, plus pills for your speed and stopping distance.
- *DRIVES - Drive status (green):* the green engineering screen. Six ring gauges (power, reactor, water, oxygen, thrust, integrity); a panel for each main drive (SDX2 fusion drives, else the forward thrusters) with a schematic whose injectors pulse with thrust, and its thrust, force, burn (or power draw for electric drives), most force, integrity and type, a status log (fuel feed, whether it faces the ship's forward) and its state (*OPTIMAL*, *COLD*, *OFF*, *DAMAGED*); the batteries' charge and flow; and the drive core status with a thrust gauge, drives lit, the g they give and the water they burn. With more than four drives the panels group by model. Drive models and water burn come from the SDX2 Tools sheet; the game has no drive temperature, so it isn't shown.
- *WEAPONS - Weapon status:* the fire-control screen for the ship's guns: WeaponCore's (SDX2 PDCs, railguns, torpedo launchers and any other), or the vanilla ones where WeaponCore doesn't run them. A row for each gun with its rounds and state (*ARMED*, *TRACKING*, *RELOAD*, *CHARGE*, *EMPTY*, *OVERHEAT*, *OFF*, *DAMAGED*), a status column (guns tracking, magazines in the feed), the fire control (nearest target and range, guns ready, railgun charge or rounds loaded) and a turning wireframe of each gun model aboard (up to four, the most numerous first), drawn from the gun's own 3D model, vanilla or modded, with a turret's base and barrels where it is aiming; a drawn figure stands in while a model loads or when it can't be read. While a railgun charges, the wireframe becomes that railgun for 10 seconds.
- *WEAPONS - Railgun:* a hologram of the railgun last charging (else the first): coil rings and rails that light up with its charge, glowing and flaring at the muzzle when charged, with its round, power draw, heat, mount, target and integrity. Gun state is read from WeaponCore's own objects on this PC; nothing is aimed or fired.
- *DRIVES - Reaction monitor:* a tall drive monitor. A ladder for the reaction mass (water, % and litres) and one for the batteries' charge (% and MWh), each with markers at 75%, the level and the reserve (amber below 10% water / 20% charge); the reactor's output in 16 cells going from blue to yellow to red; a vertical strip that blinks the worst problem aboard (fuel feed dry, reactor overload, oxygen critical, reaction mass low, oxygen low, drive damaged, drive axis off, reactor load high, power load high, batteries low) or reads *STATUS: NOMINAL* / *UNDER BURN*; the water burn and how long the water lasts at it; status lamps (DRV, REA, BAT, MASS, O2, PWR, LOAD, BURN, INTG, AXIS, FEED: green fine, cyan active, amber warning, blinking red alarm); and a lamp per fusion drive, lit while it burns. Wide screens put the emblem and drives at the side.
- *NAV - Comms:* a comms console. Left: a key per transmitter (radio antennas R1.., laser antennas L1.., beacons B1..), lit while it broadcasts (a laser antenna while linked); a patch bay wiring the first four to their band (RAD, LAS, BCN, and RCV for antennas listening); a scan dial that sweeps while an antenna listens, its inner arc the share of hostile signals; the ship's ID on a keypad; and a broadcast-range ladder for up to three antennas and beacons. Centre: a terminal with the ship's comms state and a log of what changed (signals found and lost, transmitters switched on and off, laser links, docking, blocks lost, messages), and a pop-up for 10 s on a new incoming message or a hostile signal. Right: the chat traffic (from, time, message, channel; your own marked *>*; with *Show filtered chat on screens* on, also the messages a chat filter plugin hid from the game's chat; with the Docking Solutions plugin and its Docking Control on, its radio calls on a *DOCK* channel, cleared calls green and warnings amber, with the pop-up for each new one) and the signals in range (the other antennas, beacons and suits your antennas hear, by relation then distance). Nothing is switched or sent.
- *SHIP - Hull console (orange):* a wide console in an orange schematic look. Middle: the ship's picture from Protogen Systems Damage Control, recoloured orange, turned a quarter when that fills the screen better, with its damage marks in red and callouts for the damage (*DMG n*, at the worst mark), the reactor, the drives and Damage Control's own labels; under it hull integrity and reaction mass (water). Left: the first two drives (a thrust meter, feed, axis), reactor load and battery charge on dials, the first three antennas, laser antennas and beacons (range or link, status), and drive controls (thrust, force, *BURN*, *OK*, *OFF*, *AXIS*, *DMG*). Right: bars of the last half minute of reactor load, bus load, battery charge and thrust with their numbers, water and cargo dials, the three heaviest things in the cargo containers, and the first two guns (railguns first: rounds or charge, *READY*, *LOAD*, *CHRG*, *HOT*, *OFF*, *DMG*). Without Damage Control the middle says *NO SHIP PICTURE* and why.
- *POWER - Power distribution:* the orange power screen. The reactors' load and the batteries' charge as big rings; the main bus (*PRIMARY*, *OVERLOAD* above 90% load, *NO POWER*) and the batteries (*CHARGING*, *DISCHARGING*, *STANDBY*, with their Auto / Recharge / Discharge setting) as relays; four knobs for where the power goes: drives (`sdx_drive` thrusters), RCS (other thrusters and gyros), life support (vents, O2/H2 generators, tanks, medical rooms, oxygen farms) and the rest, with their MW; and Damage Control's picture with a bolt on each reactor, battery group, the biggest solar panel and the drives, labelled down both sides. Red is hot: a reactor above 88%, batteries under 10%, the bus overloaded.
- *POWER - Master control (cyan):* a cyan reactor control screen. Left: the reactor as a round wireframe, its twenty clamp modules lit green round the ring as far as the reactor load goes, the injector lattice pulsing faster under load, with output, maximum, load and how many reactors are on. Right: *REACTOR CYCLE / START UP [Y/N]:* and the state (*ONLINE*, *IDLE*, *HIGH LOAD* above 88% in yellow, *OVERLOAD* above 97% and *PENDING* when no reactor is on, both blinking red, *NO REACTOR*), over the last minute of reactor output, bus load, battery flow (yellow) and drive thrust. Bottom: *PRESSURE CONTROL*, the water and oxygen tanks as cell bars. Wide screens put the reactor beside the traces, tall ones above.
- *POWER - Master control, detailed reactor (cyan):* the same screen with a reactor drawn closer to the show: a glowing shell with a panelled band and a mesh fading into the dark core, hexagonal injector housings top and bottom (crossbars, spikes that light while it makes power, a port on a V bracket), side ports, a linked cage of T clamps with green pads between them lit as far as the load goes, and a mirrored field of injector pods pulsing outward. It dims when every reactor is off.
- *WEAPONS - Fire control:* a gold-on-dark weapons console after the Belter fire-control panel in the show, with the target scope in its notch. Left: *SYS* (any gun on) and *FIRE* (any gun tracking) toggles, the ammunition gauge (rounds in the loaded guns), the hardpoint list (railguns, torpedo launchers, PDCs, other guns, each with *READY*, *LOAD*, *CHRG*, *HOT*, *OFF*, *DMG*; the charging railgun or the first ready gun highlighted), the first two railguns' charge as white bars beside the heat gauge (the hottest gun). Middle: Damage Control's picture of the ship in gold with the guns marked (blue ready, red not), flaring yellow-green while the guns track or charge. Right: ready lamps for PDCs and railguns, the torpedo button, kind tabs, the target's name, range and bearing, and status lamps (*ON*, *RDY*, *TRK*, *LD*, *HOT*); tabs along the bottom count guns, ready, tracking, magazines and hot guns.
- *WEAPONS - Target scope:* the scope on its own: a navy pane with two rings and a band that turns slowly while nothing is locked and points at the target when something is; the target as a dot where it lies from the nose (the main cockpit, a seat in use or any seat), on the outer ring when it's behind; its name, range and bearing.
- *DRIVES - Feed control (grey):* the grey mass-feed slate after the one in the show, with its red view above it (beside it on a wide screen). The red view: Damage Control's picture of the ship in red with each drive boxed (white lit, red damaged), and how many drives are lit. The slate: the burn in L/s (yellow) and how long the water lasts at it (cyan); green columns for water, oxygen, thrust and hull integrity (yellow when low); a flow tree from *TANKS* through *FEED* to a lead per drive (the knob sits at its thrust; green lit, red damaged or off axis, dark off) and from *STORE* to a lead per water tank (the knob at its fill; amber when set to stockpile); markers for feed, low water and damage; lamps for lit drives, drives on, axis, damage, stockpiling tanks and low water.
- *DRIVES - Feed view (red):* the red view on its own.
- *SERVICES - Services panel:* the long yellow-on-navy ship-services panel from the galley: vent and door lamps, fill squares for oxygen, water (or hydrogen) and power, filling and draining arrows, module buttons, the services list, status dials, a card each for oxygen, water, ice and battery, the ship's name, and an attention list. Each block type is summed up; a block is named only when it needs attention (broken or damaged; switched off or unpowered for vents, tanks, batteries, generators, gravity and medical; leaks, thin air, open doors, tanks on stockpile or under 20%, batteries under 15%, generators with no ice). With nothing wrong the list says *ALL OK*.
- *SERVICES - Air and doors*, *SERVICES - List*, *SERVICES - Tanks:* the same look in three parts. Air and doors: the air slider, and the rooms and doors that need attention. List: the services list, status pies and what is filling or draining. Tanks: the store cards, a card for each tank that needs attention, and the totals under the ship's name.
- *AVIONICS - Flight*, *drives*, *sensors*, *systems*, *all four:* green cockpit avionics. Flight: toggles (dampeners, gravity, burn, docked, parked, alert), the speed and gravity gauges, an attitude ball (pitch and roll against the planet's gravity, or the ecliptic in space), altitude, vertical speed and sea level, a heading strip, water and battery tubes, a compass with the signals in range, and power and load scales. Drives: a column per fusion drive (up to four) with its thrust and integrity, water and battery, a power table and the last five minutes of power. Sensors: a tilted radar with the signals in range on stalks (above and below the ship), a hostile alert, antenna lamps, the WeaponCore lock and a contact list with range and closing speed. Systems: the five power sources, a power tree from the main bus to drives, RCS, life support and the rest, the ship's class, core and block count, alerts, pressure and load dials, oxygen, water, ice, fuel, cargo and ammunition bars, and the comms log. *All four* puts them side by side on one wide screen.
- *DRIVES - Fuel (simple):* the main drives' propellant (water in SDX2's `sdx_tankWater` tanks, hydrogen for hydrogen thrusters), their burn at full thrust and how long that lasts, the other water and hydrogen tanks, and jump drive charge. Electric drives show their power draw instead.
- *SERVICES - Life support (simple):* your suit's oxygen, energy and hydrogen, the seat's air, the rooms' air (vents), oxygen tanks and O2/H2 generators.
- *SHIP - Cargo (simple):* how full the cargo containers and all inventories are, and the most of what's aboard by weight.
- *NAV - Flight (simple):* speed, gravity, acceleration each way from the working thrusters, and how long and far it takes to stop.

Low values show red.

**Screen shapes:** the *(simple)* readouts rearrange themselves to the screen's shape, from square LCDs to corner strips. The other apps are fixed console designs that scale to fit: they stay on the screen, but their small lettering is hard to read on one screen. Use their panel apps for that.

**Panel apps:** each dense console is also split into apps that show one of its panels, filling the screen: the same art, only larger. They follow their console in the app list as *<console>: <panel>*, so put several on neighbouring screens to rebuild the console at a size you can read.

| Console | Panels |
| --- | --- |
| SHIP - Ship console | water, O2 and cargo; systems; RCS; burn plan; battery cells (the power history version: power history) |
| SHIP - Hull console | power; antennas and drives; water and levels; cargo and weapons; ship picture |
| POWER - Power distribution | reactor and battery; main bus; distribution |
| POWER - Master control | reactor; cycle and traces (the detailed version: reactor) |
| DRIVES - Drive status | drive 1 to drive 4; battery charge; battery flow; drive core |
| DRIVES - Reaction monitor | ladders; drive lamps |
| DRIVES - Feed control | levels; drive feed; tank feed |
| WEAPONS - Weapon status | hardpoints; fire control; wireframe |
| WEAPONS - Fire control | hardpoints; charge and heat; target; ship picture |
| WEAPONS - Railgun | readouts |
| NAV - Comms | channels; keypad; terminal; messages; signals |
| AVIONICS - Flight, Drives, Sensors, Systems | two or three halves each |
| COCKPIT - Propulsion board | levels; keys left; keys right |
| COCKPIT - Scanner station | emitters; systems |
| SERVICES - Services panel | lamps; levels; trends; modules; service list; status dials; tank cards; ship name; attention |
| SERVICES - Air and doors | rooms; doors |
| SERVICES - Tanks | cards; totals |

The avionics panels carry the most lettering: even split, they read best on large LCD panels rather than cockpit screens.

**Zooming and details** (virtual screens and HUD panels, not LCDs). Hold the cursor key (**Ctrl+Alt**) over a ship app:

- **Click a panel** of a console in the table above (or of the whole cockpit console, or the avionics strip) to fill that screen with it. The panel under the mouse is outlined and named. **< BACK** (or a right click) steps out; **MAIN** goes straight back to the console after zooming twice.
- **PANELS** lists the panels by name. Where a console rearranges itself for the screen's shape, pick its panels from that list.
- **PANELS** and **DETAILS** are buttons that show in the corner while the mouse is over the screen (DETAILS is in the top strip once you're zoomed in). A click anywhere else that isn't a button or a panel does nothing.
- **DETAILS** lists the blocks behind the app or panel, in tabs: each with its reading and an **ON / OFF** switch. Batteries also cycle auto / recharge / discharge, tanks stockpile, vents pressurize / depressurize, doors open / close, connectors and landing gear lock / unlock, antennas broadcasting. **ALL ON** and **ALL OFF** switch the whole list; ALL OFF asks for a second press, because a list can be all your reactors or drives. Blocks you have no access to only show. The mouse wheel turns its pages. The page is drawn in the style of the app it belongs to: its colours, key shapes and frame, with a level bar under tanks, batteries, drives and the like.
- **Keys and lists:** a key, lamp or tab that stands for a kind of block opens DETAILS at those blocks (the Dampeners, Lights, Gear, Connectors and Antennas keys still switch them, as before). The mouse wheel scrolls any list longer than its box: guns, tanks, rooms, doors, contacts, alerts, events, cargo. On the Avionics sensors screen **FILT** steps through all, hostile, neutral and friendly. The two whole consoles draw their screens small, so click into one first.
- **Comms:** click **GLOBAL**, **FACTION** or **PRIVATE** to list only those messages, and **FRIENDLY**, **NEUTRAL** or **HOSTILE** for the signals; click it again for all of them. The mouse wheel scrolls the messages (the last 200), the signals and the terminal log, whichever is under the mouse. Each screen keeps its own.

The zoom lasts while you play; the app chosen for the screen doesn't change.

**LCD scripts:** the screens, named short to fit the cockpit screens' App list: *PG* for Protogen, then the group (*SHIP*, *PWR* power, *DRV* drives, *WPN* weapons, *NAV*, *AVI* avionics, *CKPT* cockpit, *SVC* services) and the screen, such as *PG PWR Reactor*, *PG SHIP Console*, *PG NAV Comms* and *PG AVI Flight*, each followed by its single panels (*PG AVI Flight: attitude*), are added to every LCD's script list (LCD panels, cockpit and programmable block screens): pick one under the screen's *Content: Script*. Each draws its screen for the ship the screen is on (and anything joined to it by rotors and pistons); the console and tunnel take forward from the main cockpit, or a seat in use, or any seat. The reactor screens are laid out side by side on wide screens and stacked on square ones. It is drawn on this PC only, for players who can use that screen: other players, and players without the plugin, see the screen blank. Small screens get a sharper texture on this PC while a Protogen script is on them (up to 1024 pixels on the short side, at most 4 times bigger and 2048 on the long side); it goes back to the block's own size when another script is picked.

Overlays on the feeds: the dock camera feed carries the full-screen dock camera's guidance (crosshair on your connector's axis, brackets and range on the dock, the approach corridor, the readout strip and the next step), lined up with the picture. A camera block's feed gets frame corners, a centre crosshair, its name and its zoom (FOV); with the Camera Overlays plugin loaded it gets that plugin's overlay instead. The *DOCK - Docking Assist* app on a virtual screen shows the live dock camera picture in its view box, under its wireframes, approach tunnel and crosshair, with the scope, gauges and next step round it, so the Docking Assist and the dock camera are one screen (`/vd dockfeed off` brings back the drawn view, and saves the extra scene render).

These sit beside the game's "LCD Panels" list rather than inside it, because each entry there is a real screen whose picks are sent to the server.

Seats you haven't set show the default desk (*Seats not set yet* in the settings window): to start with, the Sides layout with Docking Assist, the dock camera and Target View's target camera. The choice is kept on this PC only; nothing is sent to the server, and other players see nothing.

`/vd distance 0.8` (metres from your eyes), `/vd key <key>` (or `none`), `/vd camfps 20` (camera feed pictures a second, 1-60), `/vd camres 540` (the largest feed picture height in pixels, 180-1080), `/vd dockfeed on|off` (the live picture in the Docking Assist's view).

How the camera feeds are drawn: the game draws its 3D scene once a frame, for your own view only, so a texture made for a feed is never filled (that's why a billboard or offscreen texture shows nothing). Instead, like the Target View plugin's picture-in-picture, this plugin has the game render its scene a second time on the render thread, straight after the main view, from the camera's spot and at the feed's size, and stretches that picture into the screen's place on the frame. The HUD is drawn after the scene, so the screen's frame and the camera's name go on top. Each feed picture costs a whole extra scene render, so feeds are kept cheap: one feed renders per frame (oldest first), at `camfps` pictures a second (default 20, shared by all camera screens), at a few fixed sizes up to `camres`, without flares, SSAO, bloom, new shadow maps, reflection-probe updates, LCD re-rendering or LOD changes; in between, the last picture is redrawn where the screen now is, so it stays put as your head turns. Nothing is sent: it shows only what your own client already has. In first person your own character has no head, so a camera looking back at the seat shows it headless.

How it's drawn: each screen is a flat panel in the cockpit, fixed to the seat at its place on the layout grid and facing your eyes from there. Every frame the screen's picture (this plugin's sprites and the app plugin's, which are moved there while it draws) goes into an offscreen texture of the screen's shape, and the panel is drawn in the scene with that texture, after the game's lighting so the colours are the app's own. So the screens stay put and are seen at an angle as you look round. The texture's sharpness follows the screen's size on your display. Because the panels are in the scene, a cockpit wall or window in front of one hides it: bring the distance in. Camera feeds, the dock camera and the Docking Assist's live picture are on their panels too: each feed is rendered into a texture of its own, copied (opaque) into the picture box on a second panel a few millimetres behind the screen, so the frame and overlay go on top. Target View's camera is on a panel too: that plugin renders its picture at the panel's size, and this plugin puts it there instead of letting it be pasted onto the display. While you zoom it or aim in it, it's left on your HUD.

## Scripts: tags and Custom Data

A virtual screen can show what your scripts put on the ship. The blocks must be on the ship you sit in (or on it by
rotors, pistons or connectors) and yours to use. Tagged screens and texts appear in the app list of that seat, read about
once a second. Nothing is written to the blocks or sent to the server.

**Mirror a screen:** put `[VD]` or `[VD:Title]` in the name of a block with screens (an LCD, a cockpit, a programmable
block), for example `LCD [VD:Fuel]`. *SCRIPT - Fuel* shows a copy of that screen: a script's sprites or text, an in-game
app, or the text and images set on it, in the screen's own colours and shape. Without a title (`Fuel LCD [VD]`) the
block's name is used. A block with several screens lists the first, and each other one whose **Content** isn't
*No Content*, as *SCRIPT - Fuel (screen 2)* and so on. The screen's Content must be set as the script expects
(*Text and images* for text, *Scripts* with no app picked for sprites).

**Show text from Custom Data:** in any block's Custom Data, a line `[VD:Title]` starts a text, shown as *TEXT - Title*
in a monospace font, sized to fit. It ends at `[/VD]`, at the next `[section]` line or at the end, so it sits beside a
script's own settings:

```
[VD:Status]
Reactor   OK
Water     62%
[/VD]
```

A programmable block script can write this to its own Custom Data, without needing an LCD:

```csharp
Me.CustomData = "[VD:Status]\nWater     " + percent + "%\n[/VD]";
```

That line replaces the block's whole Custom Data, so keep any settings the script has there. On a server every change to
Custom Data is sent to the players, so write it only when the text changes. Up to 60 lines of 120 characters are shown.

Screens are chosen by **title**, not by block, so another ship with the same tags shows the same desk. Two tagged blocks
with one title become *Title* and *Title 2*. A screen whose tag isn't on the ship says so.

In-game apps (clock, energy and the like) are drawn by the game itself only while it updates the real screen, so one far
away or out of view may show an old picture. What a programmable block script draws is copied wherever the block is.

## Settings window

![The settings window's layout preview](docs/layout-window.jpg)

Open it with Pulsar's **Config** button for the plugin, or **Ctrl+Alt+V** in game. Changes apply at once and are written
to the settings file when the window closes. It has four tabs, laid out like the other Protogen Systems windows:

- **General:** the on/off key (click it, then press the key; Backspace = none), the default distance from your eyes,
  hide with the game's HUD, show filtered chat on the Comms screen (off by default), and the camera feeds (pictures a second, sharpness, the live picture in the Docking Assist).
  **WORKS WITH** shows which of the other plugins it has found.
- **Screens:** **Seat** picks the seat you change: any cockpit, seat or remote control on your ship (and on anything
  joined to it by rotors, pistons or hinges), or *Seats not set yet*, the default desk every seat shows until you change
  it. Then its on/off and a preview of its screens on a grid round your eyes (3° a cell), with straight ahead and your
  view without turning your head marked. Click a screen to pick it, drag it to move it, drag its corner or turn the mouse
  wheel to resize it, arrow keys nudge it. Screens snap to the grid and stop against each other, so they can sit flush but
  never overlap. Under the preview, a tick box per screen shows or hides each one. For the picked screen: its app (camera
  blocks and groups included), its **Shape** (*Square 1:1* like the LCD Panel, *Wide 2:1* like the Wide LCD, *4:3* like the
  camera feeds, so apps and screen scripts made for those fit without stretching), Smaller / Bigger, **Remove** and **Add
  screen** (up to 12). **Layout:** the ready-made **Sides** and **Centre**, **Copy the HUD** (the HUD panels as screens,
  hung where they show when you look straight ahead), **Default desk** (forgets a seat's own screens), and the seat's
  distance and background. **Profiles:** type a name and **Save** to keep the seat's screens, **Load** to put a saved
  setup on any seat, **Delete** to forget one.
- **HUD:** laid out like the Screens tab, for apps drawn flat on your HUD, apart from the seats' virtual screens. They show whenever you sit in a seat, in
  first or third person, with or without the virtual screens, and the same panels show in every seat. A preview of your
  display: click a panel to pick it, drag it to move it, drag its corner or turn the mouse wheel to resize it, arrow keys nudge it. Under it,
  a tick box per panel shows or hides each one. **HUD panels on** switches them all, **Transparent panels** leaves out
  their dark backing and the apps' own dark boxes (only lines, text and bright marks stay), and **Frame** the thin edge round them: the theme's, none, or a
  colour (the Screens tab has its own Frame for the virtual screens). For the picked panel: its app, its shape, Smaller / Bigger and Remove. **Add panel** (up to 8), and **Copy the
  desk** replaces the panels with the virtual screens of the seat picked on the Screens tab, placed where
  they are when you look straight ahead. **Profiles:** type a name and **Save** to keep a setup, **Load** to put one back,
  **Delete** to forget one. The game's own HUD (toolbar, status plates, chat) shows in the preview in grey, and other
  plugins that share where they draw on the HUD in blue with their names, so you can keep your panels clear of them.
  Faint means hidden right now; dashed means it only comes up for a while (a picture-in-picture).
  Drag another plugin's outline, or its corner, to move or resize it from here, for plugins that allow it. In a seat,
  each panel in the preview shows its app as it looks on the HUD.
- **2nd Screen:** a window on another monitor with screens of its own (up to 8), laid out like the HUD tab. **Second
  screen on** opens it whenever you're in a world. It joins the Protogen second screen shared with the 3D Star Map,
  Damage Control, Docking Solutions and the Route Planner: each window is sized to fit the monitor and what
  it shows, with a row of buttons across the top to show or hide each plugin's window. With several
  monitors, each window has its own **Monitor** setting (Auto: with the others), the arrows above a window send it to another one, each monitor in use has its own row of
  buttons, and buttons above the preview pick which one it shows. Nothing opens on the monitor the game is on, and the
  list leaves it out. The preview is the monitor as laid out: the other plugins' windows in blue (click one to pick it and change its settings;
  the keys under **Windows** switch each one on and off), this window in amber with each screen's app drawn as it looks there. Drag a screen to
  move it, its corner or the wheel to resize it, arrows to nudge; **Add screen**, **Remove**, **Copy the HUD**, the
  monitor, **Fill its place** (off: a normal window; on a shared screen every window fills its place) and the **Frame**.
  Every window can also be placed by hand: drag a window's edge or corner in the preview to size it, inside it to move it
  (this window: off its screens), the wheel to scale another plugin's, right-click for its automatic place; **Reset
  layout** puts them all back. **Edit on 2nd screen** (or **Edit layout** on the second screen's own row of buttons) does
  the same on the second screen itself, also by touch: one finger moves a window, two fingers size it, and
  **Displays** switches windows on and off. Windows stand on a grid. On this window a tap
  clicks, a long press goes back and dragging up or down scrolls; touches never reach the game. The layout is shared, so Damage Control's 2nd Screen tab shows and changes it too. On the window, clicks and the wheel work on the
  screens as on the HUD. Its screens are drawn as plain shapes and text with Windows' own fonts: camera and Target View
  pictures, and images from files, show only in game. Its close button hides it (its button in the row brings it back). It needs a
  monitor besides the game's: without one it stays closed and the setting is kept, so it opens by itself once another is connected. Not on native Linux.
- **Help:** short instructions for getting started, every seat its own, the Screens and HUD tabs, the apps, distance and drawing,
  camera feeds and frame rate, the other plugins, the keys and commands, and what to check when something's wrong.

**Defaults** puts the General settings and the default desk back. Each seat's own screens, the HUD panels and the HUD
profiles are kept.

## Commands

`/vd` (or `/desk`) switches the screens on or off in this seat, and `/vd on|off` sets it.

| Command | What it does |
|---|---|
| `/vd distance 0.8` | how far the screens hang from your eyes, in metres (seats you haven't set) |
| `/vd key <key>` | the on/off key (default `Ctrl+Shift+D`), or `none` |
| `/vd camfps 20` | camera feed pictures a second, 1-60, shared by all feeds |
| `/vd camres 540` | the largest feed picture height in pixels, 180-1080 |
| `/vd dockfeed on\|off` | the live dock camera picture in the Docking Assist's view box |
| `/vd upright on\|off` | camera block pictures turned so the seat's up is up |
| `/vd hidehud on\|off` | hide the screens with the game HUD (Tab) |
| `/vd chat on\|off` | show chat that a chat filter plugin hid on the Comms screen |
| `/vd screen <n> on\|off` | show or hide one of this seat's virtual screens (without on/off: switch it) |
| `/vd profile <name>` | put a saved screens profile on this seat; `/vd profile save <name>` and `/vd profile delete <name>`, `/vd profiles` lists them |
| `/vd hud` | switch the HUD panels on or off (`/vd hud on\|off` sets it) |
| `/vd hud <profile>` | load a saved HUD profile; `/vd hud next` loads the next one, `/vd hud profiles` lists them |
| `/vd hud save <name>` | save the HUD panels as a profile (`/vd hud delete <name>` forgets one) |
| `/vd hud panel <n> on\|off` | show or hide one HUD panel (without on/off: switch it) |
| `/vd reload` | reread the settings file |

The settings window (Ctrl+Alt+V) has all of these too.

Settings are in `%AppData%\SpaceEngineers\Storage\ProtogenVirtualDisplays\VirtualDisplays.ini`. `Apps` there is the
default app list for seats you haven't set.

## Working with the other plugins

Every link is optional: whatever isn't loaded, the rest keeps working.

- **Other plugins and mods (API):** can add apps to the App list and draw them, and hand over a theme. A screen set
  to an app whose plugin isn't loaded says *Needs the plugin that provides it*.
- **Protogen Systems Docking Solutions:** adds *DOCK - Docking Assist* (with the live dock camera picture in its view
  box) and *CAM - Dock camera (connector view)* (with the dock camera's overlay). The screens and their feeds step
  aside while its full-screen dock camera is up. Without it those apps aren't offered, and a screen already set to one
  says *Docking Solutions plugin not loaded*.
- **Target View** (StarCpt, on PluginHub): *CAM - Target camera* shows its picture on that screen while it's in
  view, and Target View has its usual spot back when the screens go, and while you zoom it or aim in it. Its settings
  are read and set by reflection, and its draw method is patched to put the rendered picture on the screen's panel.
- **Protogen Systems Camera Overlays:** its overlay (the frame style, range to a locked target, the gun crosshair and
  the camera details, as set in its own settings) replaces the plain frame and crosshair on camera block and camera
  group screens. Its overlay is drawn every frame over the picture. Without it, the plain frame is drawn.
- **Protogen Star Map mod:** while its full-screen map is open, no virtual screens or HUD panels are drawn; while its
  small map beside Flip and Burn's list is up, any screen or panel that would cover it isn't drawn (or clicked). It
  listens for the mod's own messages on this client only; without the mod nothing changes.
- **3D Star Map:** adds *MAP - System map* (the map round your ship, following it). Outside an SDX2 world it
  says so; while the map is paused (admin mode) it says *Paused*.
- **SDX2 Route Planner** (the map's companion): adds *ROUTE - Route info* (destination, distance, time, top speed,
  flip point, water needed and the state). Screens set to the old map's *Route info* move to it, and ones set to its
  old *Route* view show the system map.
- **Protogen Systems Damage Control:** adds *DMG - Hull*, *DMG - Damage log* and *DMG - View 1-4*, as its LCD apps
  draw them, for the ship you sit in. The views' sides are set in Damage Control's own settings.

Of the plugins above, Damage Control and Camera Overlays aren't published yet.

## API (for other plugins and mods)

Copy `Api/VirtualDisplaysApi.cs` into your project. It talks to this plugin through a mod message (channel
`0x50524F544F564453`), the same way as the Docking Solutions API, so no assembly reference is needed.

```csharp
var vd = new VirtualDisplaysApi();
vd.Load(() => vd.AddApps("MyPlugin", Apps, Draw));   // runs each time Virtual Displays answers
...
vd.Unload();                                          // in UnloadData; also removes your apps
```

- `AddApps(name, apps, draw)`: `apps(seat)` lists your apps for that seat as (key, label, group) tuples.
  `draw(seat, key, slot, rect, opacity)` draws one of them into `rect` (x, y, width, height in screen pixels) and
  returns false if it isn't yours. `RemoveApps(name)` takes them out again.
- `Showing()`: the screens are up now (step your own HUD aside).
- `Open()`, `Command(args)`: switch the screens on, or run a `/vd` command and get its reply (not `chat`: showing
  filtered chat is the player's own choice).
- `SetTheme(dict)`: colours (`Main`, `Dim`, `Accent`, `Text`, `Background` as `Color`) and fonts (`Font`, `NumberFont`).
- `Describe()`: the settings line `/vd` shows.
- `CameraView(camera)`: the camera a camera block's picture is drawn with (rolled to the seat): place overlay marks with
  its `Right` and `Up`, not the block's.
- `SetCameraOverlay(name, draw)`: draws your overlay on the camera block and group screens instead of the plain
  frame. `draw(camera, caption, rect, fovRadians)` runs every frame a camera screen shows a picture and returns false
  to have the plain frame drawn. `null` takes yours away. Returns false on a Virtual Displays too old to have it.
- `SetShipPictures(name, pictures)`: hands over pictures of the ship for the screens that draw one (the hull console
  and power distribution; Protogen Systems Damage Control does this). `pictures(grid, aspect, cells)` gets the area's
  width / height and block cells (Min, Max pairs) and returns null or a dictionary: `Hud` (texture path), `Sprite`
  (LCD sprite id), `Aspect`, `Stamp`, `Content` (the box round the drawn ship), `Boxes` (where each cell pair falls),
  `Marks` with `MarkStates`, and `Callouts`; places are fractions of the picture. The screens tint the white line art.
- `SetAppWheel(name, wheel)`: the mouse wheel over your apps. With the mouse cursor up (hold the cursor key, Ctrl+Alt
  by default) and over a virtual screen showing one of your apps, `wheel(seat, key, slot, notches)` is called: `notches`
  is up +, one per click, may be fractional, at most 4 a frame. Return true when you used it (the screen redraws).
  `null` takes yours away. Returns false on a Virtual Displays too old to have it.
- `SetAppClick(name, click)`: clicks on your apps. With the mouse cursor up, a new left or right press on a virtual
  screen showing one of your apps calls `click(seat, key, slot, point, button)`: `point` is where on the screen, as
  fractions of its width and height from its top left (0 to 1), and `button` is 0 left, 1 right. Return true when you
  used it (the screen redraws). `null` takes yours away. Returns false on a Virtual Displays too old to have it.

Wheel and click handlers are asked in turn until one returns true, whichever plugin's app is under the cursor, so
return false for keys that aren't yours. Clicks on the ship apps and camera screens, and the wheel on camera screens,
stay theirs.

## Building

`dotnet build ClientPlugin -c Release` builds both runtimes (Legacy net48 and Interim net10.0). The game path comes
from `Directory.Build.props`, the same as the other Protogen Systems plugins.

## Changelog

- **1.1.1:**
  - Drive screen: each drive's last row shows its TYPE (FUSION on SDX2) where it showed SIG and a signature range, and
    the panel's footer shows the type where it showed the signal weight.
  - Offered on native Linux (Pulsar's Interim) and Proton too. On native Linux there is no second screen, which needs
    Windows; the rest is meant to work the same. Not yet tried on either: please report what you find.
  - **2nd Screen** tab: a second-screen window with its own screens, beside the 3D Star Map's, Damage Control's and
    Docking Solutions' on one monitor, and a preview that sets up all of their windows: places and sizes by hand, Reset
    layout, and Edit layout on the second screen itself, by mouse or touch (two fingers size a window). The windows and
    screens there have borders in one style (second-screen hub version 4).
  - Ship apps on virtual screens and HUD panels: a click on an empty part of a screen no longer opens DETAILS or PANELS;
    only their buttons do.
  - Comms screen: the GLOBAL / FACTION / PRIVATE and FRIENDLY / NEUTRAL / HOSTILE buttons filter their lists, and the
    mouse wheel scrolls the messages, the signals and the terminal log. The wheel also turns DETAILS pages.
  - The other ship apps too: keys, lamps and tabs open DETAILS at the blocks they stand for, the power grid's and
    systems screen's menus change the app, and the wheel scrolls every list that's longer than its box.
  - DETAILS and PANELS pages and the corner buttons take the look of the app they belong to.
- **1.1.0:**
  - HUD tab: **Transparent panels** (replaces the Background slider) drops the panels' backing and fades the apps' own
    dark boxes; a **Frame** option for HUD panels and virtual screens (the theme's, none, or a colour); a larger preview.
  - Screens and HUD panels hide while a game window has the focus (pause menu, dialogs, terminal, settings, the 3D Star
    Map's full map), and under the Star Map mod's maps. Chat, the shared cursor and this plugin's settings keep them up.
  - Comms screen: Docking Solutions' Docking Control calls on a DOCK channel.
  - Fixes: other plugins' patches (Drydock's backdrop) no longer lost to this plugin's Draw patch on .NET 10; the API
    client's message handler is let go when a world closes.
- **1.0.0:** first release on PluginHub.

## Disclaimer

Protogen Systems is an unofficial fan project. I made these plugins for my own personal use on the Sigma Draconis
Expanse 2 server; they are free, and anyone is welcome to use and enjoy them. The name is a nod to *The Expanse*.
This project is not affiliated with, endorsed by or sponsored by the creators or rights holders of *The Expanse*,
Keen Software House (Space Engineers), or the Sigma Draconis server. All trademarks belong to their respective owners.
