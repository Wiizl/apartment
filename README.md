# apartment

A mobile game for Android, running .net10 and monogame. Landscape mode.
On-screen d-pad on left, interact (initially) on right, maybe later there will be more buttons.
Make assests yourself (like in raccoon project in other Cloude project), later they will be replaced with actual GLB (maybe others also) 3d objects.
The main part is apartment with plan/dimensions as shown in docs/plan.png file. Keep room proportions.
Other apartment doors cant be onened, nothing is inside.
Once structure is done I will provide which props go where.
Apartment is on 6th floor in 9 floor soviet-style apartment building.

## Current state: the level

The 6th floor is built from [docs/plan.png](docs/plan.png) at 145 plan pixels = 1 plan meter. At that scale every area printed
on the plan comes out right (kitchen 7.4, bathroom 2.9, toilet 1.4, hall 6.4, living room 13 m²), so the rooms keep the plan's
proportions. All the measurements live in one file, [FloorPlan.cs](Apartment.Core/World/FloorPlan.cs).

**Scale:** the world is the plan stretched by `FloorPlan.Scale` (1.44) across and by `FloorPlan.HeightScale` (0.96) up, so
rooms are 44% wider and deeper than the plan, with 2.45 m ceilings and 2.69 m from floor to floor. Each flight has 11 treads. The character is drawn at `Player.ModelScale` (0.8), about 1.38 m tall. Both are single settings.

- **Apartment:** kitchen, bathroom, toilet, hall, living room and balcony, with walls 2.55 m high, windows, and doors that
  open with the interact button. The bathroom and toilet doors open out into the hall, and the front door opens out onto the landing.
- **Stairwell:** a U-shaped stair, generated floor by floor. One flight goes up to the upper half-landing. The other goes down
  to the lower half-landing, where the lift stops, between floors as in these buildings. The flights on to floors 5 and 7 are
  visible but blocked off with barriers. The stairs run from `StairsFromFloor` to `StairsToFloor` (5 to 7 now), and the player
  may walk between `WalkMinY` and `WalkMaxY`. To open the whole stairwell later, widen those to floors 1 and 9.
- **Floor 7:** the apartment's outer walls and windows, the balcony parapets and the neighbours' solid blocks repeat on floor 7,
  so the building goes on up above you. The flat above is not modeled, and its front door is locked.
- **Out of bounds:** the three neighbours' doors are locked, and the lift is out of order. The rest of floor 6 is solid,
  and floors 1 to 5 and the yard below are scenery seen from the balcony.
- Everything is placeholder geometry made in code (toon shaded with outlines, as in the raccoon project), ready to be
  swapped for GLB models. There are no props yet.

As in the raccoon project, the game is drawn in real 3D, and NPC thinking runs on a flat 2D grid behind the scenes.

**Camera:** a third-person view from behind the player at about head height, as in the raccoon project. Walls and doors
between the camera and the player fade out (a cutaway), and so does a wall right next to the camera. In a tight spot the
camera moves in and rises to look down, since the rooms have no ceilings. Flights and landings above the player's head fade out too.

**NPC grid** ([NavGrid.cs](Apartment.Core/World/NavGrid.cs)): a 5 cm grid over the main apartment only (rooms, balcony and inside
doorways). The front door, the stairwell and the stairs are for the player alone. Cells keep NPCs 25 cm off the walls, which still
fits through the 0.62 m bathroom and toilet doors. A* pathfinding returns smoothed paths. Closed doors block a path unless the NPC
is allowed to open them, and furniture is added with `AddObstacle`.

![The floor from above (--plan)](docs/screenshot-plan.png)
![NPC grid: green is where NPCs can stand (--nav)](docs/screenshot-nav-grid.png)
![Living room](docs/screenshot-living-room.png)
![Walls between the camera and the player fade out](docs/screenshot-cutaway.png)
![Lower half-landing with the lift](docs/screenshot-lift.png)
![Balcony, with floor 7's walls above](docs/screenshot-balcony.png)

## Workflow

Changes are made in the local working copy (C:\Projects\apartment) without pull requests. The owner builds and runs them,
and says when to commit and push to origin.

## Projects

| Project | What it is |
| --- | --- |
| `Apartment.Core` | All game code, shared by both platforms. |
| `Apartment.Android` | The Android app (`net10.0-android`, landscape). Set it as the startup project to deploy to a phone or emulator. |
| `Apartment.DesktopGL` | The same game in a desktop window, for quick testing on a PC. A mouse drag works like a finger. |
| `Apartment.Tests` | Fast checks without graphics: room areas and proportions match the plan, every room can be reached, closed doors block, other floors are out of bounds, NPC paths stay in the apartment and off the walls. |

## Running

1. Install Visual Studio 2026 (or 2022 17.14+) with the **.NET Multi-platform App UI / Android** workload.
2. Open `Apartment.sln`, set **Apartment.Android** as the startup project, pick a device, and press F5.
   To try it on the PC, run **Apartment.DesktopGL**.

```
dotnet build Apartment.Android -t:Run                       # build, install and start on a connected device
dotnet run --project Apartment.DesktopGL                    # desktop window
dotnet run --project Apartment.DesktopGL -- --plan          # the whole floor from above, to compare with docs/plan.png
dotnet run --project Apartment.DesktopGL -- --room midlanding --capture shot.png   # start somewhere, save a screenshot
dotnet test Apartment.Tests
```

`--room` takes kitchen, bathroom, toilet, hall, living, balcony, landing, midlanding or upperlanding.
`--spawn x z [yaw]` starts at a point in world meters (plan meters × 1.44), `--open-doors` opens all the apartment doors, and `--nav`
shows the NPC grid over the plan view.

## Controls

| Touch | Desktop |
| --- | --- |
| D-pad (bottom left): walk in 8 directions, up is away from the camera | WASD / arrows |
| Interact (bottom right): lights up next to a door and shows what it does (OPEN, CLOSE, CALL) | E or Space |
| Drag on the right half of the screen to turn the camera | Drag, or Q / R |

## Code layout

| Folder | What is there |
| --- | --- |
| `World/FloorPlan.cs` | The plan as data: rooms, walls with door and window openings, doors, stairs, walkable floors. |
| `World/LevelBuilder.cs` | Turns the plan into geometry: floors, walls, windows, stairs and railings, lift, rest of the building, yard. |
| `World/WalkMap.cs` | Where you can stand: only on floor, at about your own height (so stairs work), and not in a closed doorway. |
| `World/NavGrid.cs` | The NPC grid and A* pathfinding, for the main apartment only. |
| `World/Door.cs`, `World/Interaction.cs` | Swinging doors, and finding the door in front of the player. |
| `Actors/` | The player's movement and placeholder model. |
| `Core/` | The game loop, camera, and touch controls. |
| `Rendering/` | Toon-shaded meshes, lighting, HUD, and a tiny pixel font. |
