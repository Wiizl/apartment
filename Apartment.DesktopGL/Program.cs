// Desktop entry point. Optional arguments for automated checks:
//   --capture <file.png>  render, save a screenshot, then exit
//   --capture-frame <n>   which frame to capture (default 90)
//   --spawn <x> <z> [yaw] start at this point in meters (plan coordinates, see FloorPlan.cs), facing yaw degrees (0 = south)
//   --room <name>         start in the middle of a room: kitchen, bathroom, toilet, hall, living, balcony, landing, midlanding, upperlanding
//   --plan                camera straight above the whole floor (orthographic), to check the layout against docs/plan.png
//   --open-doors          start with every door of the apartment open
//   --nav                 the plan view with the NPC grid shown (green = where NPCs can stand)
string? capture = null;
int frame = 90;
float? x = null, z = null, yaw = null;
string? room = null;
bool plan = false, openDoors = false, nav = false;
var inv = System.Globalization.CultureInfo.InvariantCulture;
for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--capture" && i + 1 < args.Length) capture = args[++i];
    else if (args[i] == "--capture-frame" && i + 1 < args.Length) frame = int.Parse(args[++i]);
    else if (args[i] == "--spawn" && i + 2 < args.Length)
    {
        x = float.Parse(args[++i], inv);
        z = float.Parse(args[++i], inv);
        if (i + 1 < args.Length && float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, inv, out var y)) { yaw = y; i++; }
    }
    else if (args[i] == "--room" && i + 1 < args.Length) room = args[++i];
    else if (args[i] == "--plan") plan = true;
    else if (args[i] == "--open-doors") openDoors = true;
    else if (args[i] == "--nav") { nav = true; plan = true; }
}

using var game = new Apartment.ApartmentGame
{
    CapturePath = capture, CaptureFrame = frame, PlanView = plan, OpenAllDoors = openDoors, ShowNav = nav,
    SpawnRoom = room, SpawnX = x, SpawnZ = z, SpawnYawDegrees = yaw,
};
game.Run();
