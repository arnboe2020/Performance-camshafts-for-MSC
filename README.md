# Performance Camshafts for My Summer Car

> Disclaimer: About 80% of this mod was made using Google AI Studio.

Adds two purchasable aftermarket camshafts for the Satsuma to Fleetari's shop: **Stage 1 Street** and **Stage 2 Racing**.

Both parts use the stock camshaft model with custom finishes and hook into the game's normal camshaft mounting, 2x 5mm bolts, cam gear, timing chain, and save system.

## Parts

| Part | Price | Power | Torque | Rev Limiter |
| --- | --- | --- | --- | --- |
| **Stage 1 Street Camshaft** | 1,950 mk | +18% | +12% | 8,300 RPM |
| **Stage 2 Racing Camshaft** | 3,850 mk | +45% | +28% | 9,400 RPM |

Power gains stack on top of your existing carb, exhaust, and tuning setup.

## Requirements

- [MSCLoader](https://github.com/piotrulos/MSCModLoader)
- [MscModApi](https://github.com/MarvinBeym/MscModApi) (for Fleetari's shop catalog)

## Installation

1. Download the latest release (`PerformanceCamshafts.dll`).
2. Drop `PerformanceCamshafts.dll` into your `My Summer Car\Mods` folder.
3. Launch the game and check the MSCLoader console (`~`) to confirm `[PerformanceCamshafts] Check-In OK`.

## How to Use

1. Open Fleetari's shop catalog (`SHOP` on the counter) and buy either the **Stage 1** or **Stage 2** camshaft.
2. Pick up the new camshaft from the counter.
3. Remove the stock camshaft from the engine block, bring the new camshaft up to the block, and **Left-Click** when the install checkmark appears.
4. Tighten the **2x 5mm** camshaft bolts, then reinstall the camshaft gear (`10mm`), timing chain, and timing cover as usual.

> Note: Swapping the stock camshaft back in restores stock power and rev limits.

## Building from Source

The project targets `.NET Framework 3.5` (`C# 7.3`) and assumes default Steam install paths in `PerformanceCamshafts.csproj`:

- `C:\Program Files (x86)\Steam\steamapps\common\My Summer Car\mysummercar_Data\Managed`
- `C:\Program Files (x86)\Steam\steamapps\common\My Summer Car\Mods`

Open the folder in VS Code and press `Ctrl+Shift+B` (or run `dotnet build PerformanceCamshafts.csproj -c Release`). The compiled DLL is copied automatically to your `Mods` folder.
