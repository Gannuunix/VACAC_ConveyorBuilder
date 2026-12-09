# VACAC Conveyor Builder

**Graduate Software Engineer Take-Home Task 2026 — Sai Ganesh Aavula**

A modular conveyor system built in Unity from the provided VACAC conveyor models. You pick a conveyor from a palette, place it into the environment, snap conveyors together into continuous lines, and watch boxes and cans move along them in real time.

- **GitHub:** https://github.com/Gannuunix/VACAC_ConveyorBuilder
- **Video demo:** [Watch the 80 s demo](Media/VACAC_ConveyorBuilder_Demo.mp4) (captioned walkthrough, recorded in-engine with Unity Recorder)
- **Build:** `VACAC_ConveyorBuilder_Windows.zip` → unzip and run `VACAC_ConveyorBuilder.exe` (Windows 64-bit)

---

## Features

### Minimum requirements
| Requirement | How it is met |
|---|---|
| Runs on Windows | Standalone Windows 64-bit build (`VACAC → 2. Build Windows Player`) |
| Select a conveyor and place it | Palette buttons (or keys **1–3**) create a ghost preview that follows the mouse on a 0.25 m grid. **R** rotates it and **left click** places it |
| Snap conveyors into a continuous line | Every conveyor has an input and an output snap point on its belt surface. When the ghost's input is near an open output, or its output is near an open input, it snaps exactly into place and the floor marker turns green |
| Products moving along conveyors | Boxes and cans spawn at the start of every line, travel along each belt, transfer onto the next snapped belt (including up the incline) and fall off the end of the line |

### Extras
- **Automatic model calibration.** An editor tool probes each FBX's triangles to find the belt surface height at both ends, the direction of travel (inclines always run uphill), bounds and scale. Adding a new conveyor model needs no hand-placed snap points.
- **Product queuing.** Products keep a minimum gap and queue up if the next belt is full, so they never overlap.
- **Support legs.** Conveyors raised above the floor (for example after the incline) get steel legs automatically.
- **Physics hand-off.** At the end of a line, products switch from kinematic movement to a Rigidbody and fall naturally, keeping their belt velocity.
- **Simulation controls:** belt speed, spawn interval, product mix (mixed / boxes / cans), spawning on or off, pause and resume.
- **Live stats:** conveyor count, products in the scene, spawned, delivered and throughput per minute.
- **Layout tools:** demo line, clear, save and load (JSON), and **undo (Ctrl+Z)**.
- **Edit placed conveyors:** select, rotate 90° or delete them. Products on a deleted belt fall off.
- **Orbit camera:** WASD pan, Q/E rotate, middle-mouse orbit, scroll zoom, Shift to move faster.
- Works with **both** the new Input System and the legacy Input Manager.

## Controls
| Input | Action |
|---|---|
| 1 / 2 / 3 or palette buttons | Pick a conveyor to place |
| Left click | Place conveyor / select conveyor |
| R | Rotate ghost or selected conveyor |
| Delete | Delete selected conveyor |
| Right click / Esc | Cancel placement / deselect |
| Ctrl+Z | Undo |
| Space | Pause / resume |
| WASD, Q/E | Pan, rotate camera |
| Middle-mouse drag, scroll | Orbit, zoom |

## How it works

```
ConveyorCatalog      conveyor + product types and their measured calibration data
Conveyor             snap points, product queue, hand-off to the next belt, spawning
Product              kinematic while on a belt, physics once released
PlacementController  ghost preview, grid, snapping, select/rotate/delete, save/load, undo
SimulationManager    speed, spawn rate, product mix, pause, statistics
CameraController     orbit camera
ConveyorUI           IMGUI palette, controls and stats
InputBridge          wrapper over new/legacy input
Editor/VACACSetup    measures FBX models, builds the scene, makes the Windows build
```

**Design decisions**
- **Path-based movement instead of friction.** Each belt is a straight path from its input to its output, and products advance along it at belt speed. This is deterministic, frame-rate independent and works the same on the incline, where friction-based physics tends to slip or jitter.
- **Linked list of belts.** Placing, deleting or rotating a belt re-links every belt whose output meets another's input (same position, same direction). Products ask the next belt whether there's room before moving onto it, which gives natural queuing.
- **Root convention.** Each conveyor root sits at the bottom-centre of its model with +Z as the direction of travel. That keeps snapping maths to one line: `position = target - rotation * localSnapPoint`.
- **Triggers for selection.** Conveyor colliders are triggers, so mouse selection works without falling products being pushed around by large box colliders.

## Running the project
> The provided VACAC models (about 886 MB, with files over GitHub's 100 MB limit) are not committed to this repository. Import the provided `VACAC_Graduate_Software_Engineer_Take-Home_Technical_Task.unitypackage` (Assets → Import Package → Custom Package). Asset GUIDs are preserved, so the scene's references reconnect automatically. The zipped release build already contains everything and runs without this step.

1. Unity **6.6 (6000.6.12f1)** with the Universal Render Pipeline (Universal 3D template).
2. Open the project. The VACAC models are under `Assets/VACAC/BOUTIQUE`.
3. `VACAC → 1. Create Demo Scene`, then press **Play**.
4. `VACAC → 2. Build Windows Player` builds to `Builds/Windows/`.

## Development tools
- Unity 6.6 (6000.6.12f1), C#, Universal Render Pipeline
- Visual Studio Code
- Git and GitHub
- Claude (Anthropic AI assistant), used to help write and review code and this README

## Known limitations / next steps
- Only straight belts are provided, so lines are straight. Snapping to belts at other angles would need corner or turntable pieces.
- The provided FBX models are very high-poly (130–250 MB each), so large layouts with many products are GPU-heavy. LODs or decimated meshes would fix this.
- Next steps: diverters/sorters by product type, per-belt speed editing, and belt texture scrolling.
