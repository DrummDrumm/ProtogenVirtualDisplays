namespace ProtogenVirtualDisplays;

/// <summary>The settings window's Help tab: short instructions and explanations, as (heading, text) pairs.</summary>
internal static class VdHelp
{
    public static readonly (string Heading, string Text)[] Topics =
    {
        ("GETTING STARTED",
            "1. Sit in a cockpit, seat or crash couch, in first person.\n" +
            "2. Press Ctrl+Shift+D, type /vd in chat, or put Virtual Screens: on / off on the cockpit toolbar (G menu, search \"Virtual\").\n" +
            "3. Screens hang in the cockpit round you, fixed in place like real screens: they don't turn to follow your head. Hold Alt (free look) and look round to read them.\n" +
            "4. It's saved per seat: while it's on, the screens come up whenever you sit there, and go when you stand up."),

        ("EVERY SEAT ITS OWN",
            "Each cockpit, seat and remote control keeps its own screens: the apps, the layout, the distance and the background. Desk 1, Cockpit 1 and Cockpit 2 can all differ.\n" +
            "- Seat (at the top of the Screens tab) picks the seat you change: any seat on your ship, and on anything joined to it by rotors, pistons or hinges. The one you sit in comes first.\n" +
            "- Seats not set yet (default): the desk every seat shows until you change something in it. Changing a seat copies the default desk to it first.\n" +
            "- Use the default desk forgets a seat's own screens, so it shows the default desk again.\n" +
            "- The seat's terminal has the same under Virtual Screens (after the game's LCD settings): highlight a screen, set Content to Apps, click the app."),

        ("PICKING WHAT EACH SCREEN SHOWS",
            "Screens tab: click a screen in the preview, then pick its App on the right. Distance and Background are under Layout.\n" +
            "- Background: 100% is solid like a real screen; lower lets the cockpit show through; 0% lets the apps float. It's the same on every screen: the console-style apps (Weapons, Comms, Drives, Reactor and the like) keep their own colour at that opacity. The apps' own dark boxes fade with it too. Frame (under Layout) sets the thin edge round every screen: the theme's, none, or a colour.\n" +
            "- Camera blocks and groups are listed for a seat on your ship, not for the default desk."),

        ("THE SCREENS TAB",
            "The preview shows the seat's screens on a grid round your eyes. The orange cross is straight ahead; the blue box is what you see without turning your head. It works like the HUD tab.\n" +
            "- Click a screen to pick it; its app, shape and size are on the right. The tick box beside each screen under the preview shows or hides it (its app and place are kept; /vd screen <n> on | off).\n" +
            "- Drag a screen to move it. It snaps to the grid and stops against other screens, so screens can sit flush but never overlap.\n" +
            "- Drag the picked screen's corner (the gold square), or turn the mouse wheel over the preview, to make it bigger or smaller. The arrow keys nudge it one cell.\n" +
            "- Shape: Square 1:1 (like the LCD Panel), Wide 2:1 (like the Wide LCD) or 4:3 (like the camera feeds). Apps and screen scripts made for those shapes fit without stretching.\n" +
            "- Add screen puts a new 4:3 screen wherever there's room, as near straight ahead as it can go (up to 12). Remove takes the picked one away.\n" +
            "- Copy the HUD replaces the screens with the HUD panels, hung where they show on your display when you look straight ahead.\n" +
            "- Profiles: type a name and Save to keep the seat's screens (places, apps, which are off, distance, background); Load puts a saved setup on any seat. /vd profile <name>.\n" +
            "- Sides and Centre are ready-made layouts. Sides: left, right, far left, far right, overhead, low centre, keeping the forward view clear. Centre: a row straight ahead (two rows of three for six).\n" +
            "- A grid cell is 3°, so a screen's size is the angle it covers: it looks the same size at any distance."),

        ("THE 2ND SCREEN TAB",
            "A window on another monitor with screens of its own, like HUD panels.\n" +
            "- Second screen on opens it whenever you're in a world. With the 3D Star Map's, Damage Control's, Docking Solutions' or the Route Planner's second screen on too, they share the monitor: each window is sized to fit the monitor and what it shows, and a row of buttons across the top shows or hides each one.\n" +
            "- Several monitors: each window has its own Monitor setting (Auto: with the others), the arrows above a window send it to the previous or next monitor, each monitor in use has its own row of buttons, and the buttons above the preview pick which one it shows. Nothing opens on the monitor with the game, and the list leaves it out.\n" +
            "- The preview is that monitor as laid out. The other plugins' windows are blue: click one to pick it and change its settings. The keys under WINDOWS switch each one on and off.\n" +
            "- This window is amber, with its screens drawn as they look there: click a screen to pick it, drag it to move it, its corner or the wheel to resize it, arrows to nudge. Add screen (up to 8), Remove, and Copy the HUD to start from the HUD panels.\n" +
            "- Every window can be placed by hand: drag its edge or corner in the preview to size it, inside it to move it (this window: off its screens), right-click for its automatic place. Reset layout puts them all back; Edit on 2nd screen, or Edit layout on the second screen's row of buttons, does it on the second screen itself (by touch: one finger moves a window, two fingers size it; Displays there switches windows on and off). Windows stand on a grid.\n" +
            "- By touch on this window: a tap clicks, a long press goes back, dragging up or down scrolls. Touches never reach the game.\n" +
            "- On the window, clicks and the wheel work on the screens as on the HUD. The screens read your ship from the seat you're in.\n" +
            "- Camera and Target View pictures and images from files show only in game; their frame and a note show on the second screen. It needs a monitor besides the game's: without one it stays closed, and opens by itself once another is connected. Not available on Linux."),

        ("THE HUD TAB",
            "HUD panels are apps drawn flat on your HUD, apart from the seat's virtual screens: they show whenever you sit in a seat, in first or third person, with or without the virtual screens.\n" +
            "- Laid out like the Screens tab. HUD panels on switches them all; the tick box beside each panel under the preview shows or hides that one.\n" +
            "- The preview is your display: click a panel to pick it, drag a panel to move it, drag its corner (the gold square) or turn the mouse wheel to resize it, arrow keys nudge it. Panels can sit anywhere, over each other too.\n" +
            "- Add panel puts a new 4:3 panel at the left edge (up to 8). Copy the desk replaces the panels with the virtual screens of the seat picked on the Screens tab, placed where they are when you look straight ahead.\n" +
            "- Profiles: type a name and Save to keep the panels as they are; Load puts a saved setup back. Saving with an existing name saves over it. /vd hud next steps through them.\n" +
            "- The game's own HUD (toolbar, status plates, chat) shows in the preview in grey, and other plugins' HUD parts in blue with their names, so you can keep your panels clear of them. Faint means hidden right now; dashed means it only comes up for a while (a picture-in-picture). Drag another plugin's outline, or its corner, to move or resize it there (for plugins that allow it); the game's own HUD can't be moved.\n" +
            "- In a seat, each panel in the preview shows its app as it looks on the HUD (camera pictures show only in game).\n" +
            "- The same panels show in every seat. Transparent panels leaves out their dark backing and the apps' own dark boxes (only lines, text and bright marks stay), and Frame, under Layout, the edge round them: the theme's, none, or a colour."),

        ("THE APPS",
            "- SHIP, POWER, DRIVES, WEAPONS, NAV, AVIONICS, COCKPIT, SERVICES: the built-in ship apps, grouped by what they show, for the ship you sit in (and anything on it by rotors and pistons). " +
            "(simple) marks the plain text cards; a colour marks a screen drawn in one look. " +
            "Fuel works out how long the main drives can burn at full thrust on what they use: water on SDX2, hydrogen for hydrogen thrusters, power for ion and atmospheric ones. " +
            "The apps read SDX2's drives, tanks and WeaponCore guns, or the vanilla ones on other servers. Red means low.\n" +
            "- CAM - Camera: <name>: a live feed from a camera block on this ship (and anything joined by rotors, pistons or connectors) at its own zoom.\n" +
            "- CAM - Group: <name>: one camera of a terminal group at a time. Step through them with the toolbar's Virtual Screens: next / previous camera, " +
            "or a camera's own Show on virtual screen action.\n" +
            "- CAM - Camera groups: every camera group on one screen, with a hotbar along the bottom. Step along it with the toolbar's Virtual Screens: " +
            "next / previous camera group; next / previous camera steps through the shown group.\n" +
            "- Ship apps, on the virtual screens and the HUD panels alike: with the mouse key held, click a console's panel to zoom into it (< BACK or right click returns), PANELS for a list of them, "+
            "DETAILS for the blocks behind it with their switches (ALL OFF takes a second press; the wheel turns the pages). The buttons show while the mouse is over the screen.\n" +
            "- Keys and lists on the ship apps: a key, lamp or tab that stands for blocks (GEN, BATT, DRV, a lamp) opens DETAILS at those blocks, and the mouse wheel scrolls any list longer than its box: guns, tanks, rooms, doors, contacts, alerts, cargo. On the two whole consoles, zoom into a screen first. FILT on the sensors screen steps through all, hostile, neutral and friendly.\n" +
            "- Comms: click GLOBAL, FACTION or PRIVATE to list only those messages (again for all), and FRIENDLY, NEUTRAL or HOSTILE for the signals. The mouse wheel scrolls the messages, the signals and the terminal log.\n" +
            "- Cockpit apps: with the mouse key held, click their dampener, light, gear or connector and antenna keys (as Z, L, P and O). The other keys open DETAILS at their blocks.\n" +
            "- Clicking: hold Ctrl+Alt (the cursor key all the Protogen plugins share; change it in the settings) for a mouse cursor, then click a hotbar slot, a camera's mark above it, or a group screen's picture " +
            "(left: next camera, right: the one before). The mouse wheel over a camera's screen zooms its picture (up: in). Let go to return to the game.\n" +
            "- CAM - Target camera: the Target View plugin's picture of your locked target, on this screen. It's on your HUD while you zoom it or aim in it.\n" +
            "- DOCK - Docking Assist and CAM - Dock camera: need the Docking Solutions plugin.\n" +
            "- MAP - System map: needs the 3D Star Map plugin. ROUTE - Route info: needs its Route Planner.\n" +
            "- DMG - Hull, Damage log, View 1-4: need the Damage Control plugin (it sets the views' sides in its own settings).\n" +
            "- Other plugins and mods can add their own apps. One that isn't loaded shows \"(not loaded)\" here and a note on its screen."),

        ("SCRIPTS: TAGS AND CUSTOM DATA",
            "- Tag a block's name with [VD] or [VD:Title] (an LCD, a cockpit, a programmable block): its screen shows up in the app list as SCRIPT - Title, " +
            "a copy of whatever a script, an in-game app or its own text puts on it.\n" +
            "- A block with several screens lists each one that has Content set: SCRIPT - Title (screen 2), and so on.\n" +
            "- Or put text in any block's Custom Data under a line [VD:Title]: it shows as TEXT - Title, in a monospace font, up to [/VD], the next [section] line or the end.\n" +
            "- Screens are chosen by title, so another ship with the same tags shows the same desk. The tags are read about once a second; " +
            "blocks must be on your ship (or on it by rotors, pistons or connectors) and yours to use.\n" +
            "- In-game apps (clock, power and the like) are drawn by the game only while it updates the real screen; scripts in a programmable block work anywhere on the ship."),

        ("DISTANCE AND HOW THEY'RE DRAWN",
            "- Distance from your eyes (General tab): for seats without their own distance. A seat's own (0.7-1.5 m) is on the Screens tab.\n" +
            "- The screens are flat panels in the cockpit, drawn after the game's lighting so their colours are their own. Cockpit walls or windows in front of a screen hide it: bring the distance in.\n" +
            "- Camera feeds, the dock camera and the Docking Assist's live picture hang on their panels too: the picture sits just behind the screen's frame and overlay. So is Target View's camera.\n" +
            "- Hide with the game's HUD: the screens go with Tab and the minimal HUD."),

        ("CAMERA FEEDS AND FRAME RATE",
            "Each camera picture is a second render of the scene, so feeds are kept cheap: one feed renders per frame, oldest first, " +
            "and in between the last picture is redrawn where the screen now is.\n" +
            "- Pictures a second: shared by all camera screens. Lower it if your frame rate drops.\n" +
            "- Picture sharpness: the largest picture height. Lower is softer and cheaper.\n" +
            "- Live picture in the Docking Assist: off draws the assist without the camera picture, saving its render."),

        ("WORKING WITH THE OTHER PLUGINS",
            "Every link is optional; whatever isn't loaded, the rest keeps working. WORKS WITH on the General tab shows what's found.\n" +
            "- Docking Solutions: the dock apps, and the screens step aside while its full-screen dock camera is up.\n" +
            "- Protogen Star Map mod: the screens and HUD panels step aside while its full-screen map is open, and any that would cover its small map beside Flip and Burn's list aren't drawn while that's up.\n" +
            "- Target View: its picture shows on the screen while it's in view, and is back in its usual spot when the screens go.\n" +
            "- Camera Overlays: its overlay (frame, range, crosshair and camera details, as set in its own settings) replaces the plain frame on camera screens.\n" +
            "- 3D Star Map: the system map app. Its Route Planner: the route info app.\n" +
            "- Damage Control: the hull, damage log and view apps.\n" +
            "- Other plugins: apps and a colour theme through the API."),

        ("SERVERS AND TRAFFIC",
            "The screens are drawn on your PC: the server needs nothing, and other players don't see your virtual screens. " +
            "Feeds only show what your own game already has loaded.\n" +
            "Two things do reach the server, as they would from the game's own controls:\n" +
            "- The switches in the ship and cockpit apps (blocks on / off, batteries, tanks, vents, doors, connectors, dampeners, lights, gear, antennas).\n" +
            "- Picking one of this plugin's LCD scripts on a real LCD: the choice is saved like any script, and players without the plugin see that screen blank. One of them who can use the screen (a faction mate, say) also switches it back to no script for everyone when they come near: the game does that with any script it doesn't know. Pick the script again, or use screens only you can use."),

        ("KEYS AND COMMANDS",
            "Ctrl+Alt+V: this window.   Ctrl+Shift+D (or your key): screens on / off in this seat.   Alt: free look.\n" +
            "/vd   /vd on | off   /vd key <key> | none   /vd distance <m>\n" +
            "/vd camfps <n>   /vd camres <px>   /vd dockfeed on | off   /vd hidehud on | off   /vd chat on | off   /vd reload\n" +
            "/vd screen <n> on | off   /vd profile <name> | save <name> | delete <name>   /vd profiles\n" +
            "/vd hud   /vd hud on | off   /vd hud next   /vd hud <profile>   /vd hud save | delete <name>   /vd hud profiles   /vd hud panel <n> on | off"),

        ("IF SOMETHING'S WRONG",
            "- Nothing shows: you're in third person, the seat is a cryo pod, or the screens are off for this seat (the key, or On in this seat on the Screens tab).\n" +
            "- \"None set for this seat\": every screen is set to None; pick apps on the Screens tab.\n" +
            "- A camera screen says off, gone or not yours: the camera block is off, removed or not shared with you.\n" +
            "- A screen is missing or cut off: a cockpit wall or window is in front of it. Lower the distance in this seat, or move it on the Screens tab.\n" +
            "- Frame rate drops with camera screens: lower Pictures a second or Picture sharpness.\n" +
            "- The settings file is Storage\\ProtogenVirtualDisplays\\VirtualDisplays.ini in the game's AppData folder."),

        ("BUGS, QUESTIONS AND REQUESTS",
            "- Join the Protogen Systems Discord with the Discord button below, or at discord.gg/7385kKGj8T.\n" +
            "- For a bug, say what you were doing and what happened. A screenshot or your game log helps; check the log for personal details before you post it."),
    };
}
