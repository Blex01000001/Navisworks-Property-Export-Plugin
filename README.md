# Navisworks Property Export Plugin

**English** | [繁體中文](README.zh-TW.md)

A Navisworks Manage / Simulate 2021–2023 add-in plus a single-file offline web viewer, built for Intergraph Smart 3D (SP3D) plant models such as LNG facilities.

- **Export** every property of the selected objects (and optionally their real triangle meshes, colors, model tree and selection sets) from Navisworks.
- **Review and revise** the exported model in any modern browser with `viewer/index.html`: rebuild the 3D model, inspect properties, adjust pipes, valves and insulation, and export DXF for AutoCAD.

Everything runs locally. The add-in is read-only, and neither the add-in nor the viewer contains any network code, so project data never leaves the computer.

> The full manual (install, troubleshooting, file formats, every viewer option) is in Traditional Chinese in [docs/manual.zh-TW.md](docs/manual.zh-TW.md). This page is an English overview of what the project can do.

## What you can do

### 1. Export properties from Navisworks

The **匯出屬性** (Export Properties) button on the Add-ins tab writes, for the current selection or any selection/search set:

| File | Content |
|---|---|
| `name.properties.json` | Every property category of every object (display + internal names, typed values), model path, bounding box, Navisworks color and transparency, GUID, source file, model tree, and selection-set membership. |
| `name.summary.csv` | A property-structure summary: each category/property, how often it occurs, and up to three sample values (opens directly in Excel). |
| `name.meshes.json` + `name.meshes.bin` | *(optional)* Real triangle meshes from the Navisworks COM API, with per-part colors (e.g. a valve handwheel colored differently from the body). |

Options:

- Scope: current selection, or any selection set / search set in the document; only the scope itself or all descendants.
- Filters: only nodes that carry SP3D properties; skip material, geometry-flag and TimeLiner categories.
- Also export selection-set and search-set members (the set list is currently hidden in the viewer).
- Safety: confirmation above 5,000 objects, cancel at any time, no partial files left behind, overwrite confirmation.

Typical use: find out which properties a Smart 3D model really contains, and feed the data to the viewer or to other tools.

### 2. Review the model in the offline web viewer

Open `viewer/index.html` in Chrome or Edge (WebGL2, no install, no internet), then import the files or drop the whole export folder onto the page. The model appears in seconds from bounding boxes and properties; real meshes load in the background.

**Display**

- Real meshes when exported; otherwise shapes are fitted from bounding boxes and SP3D properties: straight and sloped pipes, elbows, tees, reducers, flanges, valves, steel sections, handrails, stairs, ladders, pipe supports and simple equipment.
- Semi-transparent insulation: the viewer detects which triangles are the insulation shell (by distance from the pipe centerline, connected parts and other methods), keeps the pipe, valve body and flanges solid, and lets you set insulation opacity.
- Color by category (pipe, fitting, valve, control valve, safety valve, instrument, equipment, structure, support…) with per-category on/off, or switch to the original Navisworks colors.
- Tabbed ribbon toolbar (File / Home / Display), with the left column reserved for the selection tree.
- Selection tree like Navisworks (file › area › pipeline › component) and source-file filter (full-text search over names and property values is currently hidden).
- Wireframe, circle-segment quality, near/far clipping planes, a choice of orbit pivot, and a light/dark theme (or follow the system).

**Navigation and inspection**

- Orbit, pan (mouse or W/A/S/D), zoom that can fly through platforms, double-click to focus, auto-fit with outlier trimming.
- Click an object to see its parsed properties (pipe size, length, section, weight, location) and all raw properties.
- Ctrl+click to select several objects (3D view and tree), box select, measure the distance between two surface points (with ΔX/ΔY/ΔZ), and show/hide/isolate groups.
- Group statistics: counts per category, and number and total length of straight pipe per size.

### 3. Revise the model (what-if edits on screen)

Edits only change what you see in the viewer (and what you export from it); the Navisworks model is never touched.

- **Valves** (including control and safety valves): change face-to-face length, pipe size and position. Only the body stretches; stem, handwheel and actuator stay rigid. Socket-weld valves keep their socket length. Meshes are split into parts that can be resized and moved one by one.
- **Pipes and fittings** (straight pipe, elbows, flanges, blind flanges, tees): change pipe size (standard 0.25"–62" list), branch size of reducing tees, position, 90° elbow 1.5D/2.0D radius and center-to-end, flange length, blind flange thickness, tee face-to-face and branch length. The cross-section stays round and the insulation thickness stays the same.
- **Insulation thickness** for pipes, fittings, valves, reducers, caps, olets, instruments and more; 0 removes the insulation.
- **Batch edit** a whole group (tree node, source file, multi-selection or box selection), for example change every 2" pipe to 3", or set one insulation thickness for a pipeline.

### 4. Export for CAD and other tools

- **3D DXF** (R12, mm or m): real or fitted geometry *including your edits*, as polyface meshes; layers by category, source file or pipeline, with insulation on separate `-INSUL` layers; one block per object with all properties as hidden attributes. Open it in AutoCAD and save as DWG.
- **3D solids in AutoCAD**: load `tools/nw-mesh2solid.lsp` and run `NWSOLID` to convert each block's meshes to 3D solids (full AutoCAD 2015+).
- **2D DXF**: plan view, four elevations or the current view, drawn as pipe double lines plus centerlines (`CENTER` linetype), no insulation.
- **Pipe support sheet** (its own tab, prototype): pick any part of a support to lay out the whole assembly on an A3 sheet, previewed next to the 3D model, with a support title block, revision table, location sketch and notes: plan, front and right views (third angle) plus a 45° isometric, with hidden lines dashed, nearby pipes, cradles and steel inside an adjustable box in phantom lines, and main dimensions measured from the mesh; supports named VSH… or SPS… also get a material table with numbered balloons, with part codes, descriptions and remarks taken from a CSV you import; each view has its own scale and position, set for all sheets or a single one; visibility, line weight, style and colour can be set separately for the support, hidden lines, dimensions, other supports, civil structure and piping, and saved to a file; find supports by name prefix and keep them in a list to step through; print, or export the current sheet or the whole list as PDF (one file per sheet or one combined file) and DXF (1:1, true circles/ellipses and editable dimensions).
- **Nozzle & Platform** (Info tab): draws an upright tank or a horizontal vessel (e.g. a heat exchanger, or a condenser with a vertical dome) as a single A3 or A1 nozzle orientation and platform sheet. The plan is split into upper and lower levels at an elevation, elevations are selectable, and azimuths, elevations and platform angles are labelled (axial distances from a chosen saddle and end-view angles for horizontal vessels), with nozzle, platform and ladder tables. The split is shown on the model as a translucent box and the sheet previews live; print, save as PDF or download DXF.
- **Piping plan** (Plan tab, first version): plans a whole area or building at once: it finds the columns and floors, splits the building on column lines (adjustable by hand) or any area you define into a given number of sheets, and each volume becomes one A1 plan of the structure, equipment, piping and supports, with drawing numbers, adjoining and upper/lower drawing references and a key plan filled in. Each sheet has column grid and numbers, pipe runs listed once each outside the drawing with bottom-of-pipe elevation and spacing, equipment, instrument (circle) and (optional) support callouts, insulation outlines, and match lines. A separate **Volume Index** sheet per area shows the whole-site base plan with every volume frame and its (top level) drawing number. Print all sheets to one PDF or download all layered DXF files in one ZIP.
- **Volume master** (Plan tab): collects the piping plan volumes of every area in one `.boxes.json` file (title block and logos included), so a whole plant can be planned one area at a time. All volumes show in 3D even without a model, adjoining drawing numbers and the whole-plant key plan come from the coordinates, shared faces snap and move together, ranges can be split, merged, deleted and restored (undo) and grouped into areas that share drawing number and title rules (prefix, running number, suffix; automatic or manual), and a table lists sizes, neighbours and problems (CSV export). The volumes can be exported as an IFC file to append to the plant model in Navisworks.
- **Reconstruction parameters** (`reconstruction.json`): per-object kind, size, length, section, position and fitted cylinder/box parameters in meters, ready for a parametric model.

Direct DWG output is not provided because writing DWG requires a paid library (ODA Drawings SDK or Autodesk RealDWG); DXF opens in AutoCAD and can be saved as DWG with the same result.

## Quick start

1. **Build and install** (Windows, Navisworks closed): edit `NAVIS_ROOT` in `build.bat` if needed, then run
   ```
   build.bat install
   ```
   It compiles with the .NET Framework's built-in `csc.exe` (no NuGet, no Visual Studio) and installs a per-user bundle to `%APPDATA%\Autodesk\ApplicationPlugins\NavisPropertyExport.bundle`.
2. **Export**: restart Navisworks, select objects (or pick a set), click **Add-ins › 匯出屬性** (Export Properties), choose the options and a file name.
3. **View**: open `viewer/index.html` and import the exported files or folder.
4. **Update** later: double-click `update.bat` (pulls `main`, reinstalls the add-in only when the source changed and Navisworks is not running, then opens the viewer).

Supported: Navisworks Manage / Simulate 2021, 2022 and 2023. Each release needs its own DLL, so `build.bat` builds one for every release whose API DLLs it finds. To give the add-in to people without Git, run `build.bat package` and send them `dist\NavisPropertyExport.zip` (see [docs/manual.zh-TW.md](docs/manual.zh-TW.md#2-安裝), section 2).

## Troubleshooting

The full table is in [docs/manual.zh-TW.md, section 5](docs/manual.zh-TW.md#5-常見錯誤與排除). The most common cases:

- `csc.exe` or `Autodesk.Navisworks.Api.dll` not found: fix `CSC` / `NAVIS_ROOT` at the top of `build.bat`, or copy the API DLLs into `api\<year>\`.
- `CS1061` (API member name mismatch): run `powershell -ExecutionPolicy Bypass -File tools\dump-api.ps1` and send `tools\api-members.txt` to the developer.
- The button does not appear: install with `build.bat install` (the `%APPDATA%\Autodesk Navisworks Manage 2023\Plugins` folder is not scanned), restart Navisworks, and look in the Add-ins tab or its External Tools drop-down.
- Copying the DLL fails: close Navisworks first, it locks the DLL.

## Repository layout

| Path | Purpose |
|---|---|
| `src/` | Add-in source (C# 5): command and dialogs, property reading, JSON/CSV writers, model tree, selection sets, mesh export through the COM API. |
| `build.bat`, `bundle/` | Build script and Autodesk ApplicationPlugins bundle manifest. |
| `update.bat` | One-click update from GitHub. |
| `viewer/index.html` | The offline WebGL2 viewer (single file). |
| `tools/nw-mesh2solid.lsp` | AutoLISP command `NWSOLID` for converting exported meshes to 3D solids. |
| `tools/dump-api.ps1` | Dumps Navisworks API member names to help fix compile errors. |
| `meshtest/` | Small standalone add-in for testing mesh access on a new machine. |
| `docs/manual.zh-TW.md` | Full user manual (Traditional Chinese). |
| `docs/TODO.md` | Current status, to-do list and known limitations. |

## Limitations

- The add-in and viewer UI are in Traditional Chinese.
- Developed against Navisworks Manage 2023; the 2021 and 2022 builds compile but have not been run there yet; the viewer has been tested in Chromium, and some add-in features still await on-site verification (see `docs/TODO.md`).
- Without meshes, shapes are inferred from bounding boxes and properties, so rotated or unusual parts may fall back to boxes.
- In older exports without colour data, insulation is not detected on a few parts (couplings, blind flanges, some 1" elbows and small valves).
- Viewer edits are not saved between sessions yet; export DXF or reconstruction parameters to keep them.
- 2D DXF has no hidden-line removal.
