# RuntimeInspector

RuntimeInspector is a BepInEx mod that adds an in-game object inspection overlay.

This is something I built for quick debugging and analysis of scene objects, components, and UI elements without needing to attach an external debugger or use log statements. It lets you hover over objects in the world or UI while holding a modifier key to see their hierarchy, components, and member values in an on-screen panel. You can also export snapshots of the inspected data for offline analysis.

## Goal

Its goal is to let mod developers inspect scene objects, components, UI hierarchy, and member values directly inside the running game, then export snapshots for debugging.

## Usage

- Load into the game scene you want to inspect.
- Press `F8` by default to toggle the on-screen inspector overlay.
- Hold `Left Alt` and left-click an object to inspect the object under the cursor.
- Use the overlay to browse hierarchy and component data.
- Check the configured export paths under the BepInEx folder for saved snapshots.

## Main Areas

- cursor-based object inspection
- UI and world raycast selection
- overlay rendering for hierarchy and members
- snapshot export for analysis outside the game

## Build And Deployment

- Build with `C:\Windows\Microsoft.NET\Framework\v4.0.30319\MSBuild.exe RuntimeInspector\RuntimeInspector.sln /p:Configuration=Release`
- Release output is written to `RuntimeInspector\src\bin\dist`
- The project includes an optional post-build deploy step when `GamePluginsPath` or `WOTS_GAME_PLUGINS_PATH` is set