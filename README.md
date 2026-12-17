# ManySpaces — Virtual Silcton (WebGL)

A multi-site online implementation of the Virtual Silcton spatial navigation experiment, built in Unity and deployed as a WebGL application. Part of the [ManySpaces](https://www.manyspacesproject.com) collaborative project.

## Overview

Participants navigate a series of virtual routes through the Silcton environment, then complete a pointing task and a model-building task to assess spatial knowledge. The experiment runs in a web browser without any software installation.

### Task structure
1. **Path-following trials** — participants walk along a sequence of routes (main and connecting) guided by directional arrows
2. **Pointing trial** — participants indicate the direction to landmarks from memory
3. **Model-building trial** — participants drag pictures of the eight buildings into a square to make a map of the town (see below)

Route order is randomized per participant. The routes are configured per build in `Assets/StreamingAssets/Silcton-Settings.json`.

## Launching from ConnectedSpaces (ManySpaces website)

The task is launched by the ConnectedSpaces portal, which loads the WebGL build inside its `player.html` page:

```
player.html?module=<task>&participant_id=<UUID>&participant_code=<code>&run=<n>&study_id=<id>&site_id=<id>&session_id=run-<id>&task=<task>
```

`ConnectedSpacesLauncher` reads these values from the page URL at startup. Nothing is typed in Unity: the UXF startup form is never shown. Instead a splash screen confirms

- the program name and version
- whether the task was launched from the ManySpaces study website, or **TESTING**
- the participant code, ConnectedSpaces ID, site and run
- the control scheme (with key/mouse instructions) and movement speeds

and the participant clicks **Start** (or presses Enter/Space).

| Launch | Participant ID used by UXF |
|--------|-----------|
| `participant_id` + `participant_code` | The experimenter-assigned code (e.g. `UTA-017`). |
| `participant_id` only | The ConnectedSpaces UUID; the splash screen warns that no code was assigned. |
| No `participant_id` (Unity Editor, local builds, ConnectedSpaces QA preview) | `TESTING_<timestamp>`; the splash screen says TESTING and `launch_source` is `testing` in participant details. |

`run` (the ConnectedSpaces run number) becomes the UXF session number, so repeat runs save to `S001`, `S002`, … . The participant code, UUID, run, study, site and session are always saved in `participant_details.csv`.

`participant_code` and `run` need a small ConnectedSpaces change (experimenters assign codes per enrollment): see [docs/connectedspaces/](docs/connectedspaces/README.md). Until it is applied, ConnectedSpaces launches use the UUID and run 1.

The build also reports to ConnectedSpaces through `window.ConnectedSpacesBridge` (`Assets/Plugins/WebGL/ConnectedSpaces.jslib`): a `task_status` event with the movement settings and route order when the session starts, and `task_complete` when it ends.

### Importing the build into ConnectedSpaces
Every WebGL build also writes **`<build folder>.zip`** next to the build folder (e.g. `ConnectedSpaces_Silcton.zip`): upload that one. It holds the folder's **contents**, so `Build/` and `StreamingAssets/` are at the top level of the ZIP, where ConnectedSpaces looks for `StreamingAssets`. A ZIP of the folder itself still starts, but without the settings file and language files: default speeds and controls, English only, and no language picker on the splash screen. Brotli-compressed builds are supported.

After editing files in a finished build's `StreamingAssets/`, remake the ZIP with **Silcton → Build → Make upload ZIP from a WebGL build folder…**.

## Movement settings (researcher-set)

Control scheme, walking speed and turning speed are set by the researcher, never by the participant. Each value is resolved independently, highest priority first:

1. **Launch-URL parameters** — `&controls=…&move_speed=…&turn_speed=…` (requires ConnectedSpaces to add them to the launch link)
2. **`Assets/StreamingAssets/Silcton-Settings.json`** — per-build defaults; edit the file in the built `StreamingAssets/` folder and remake the upload ZIP (see above), no rebuild needed
3. **Built-in defaults** — `mouse_keyboard`, `5`, `0.1`

| Setting | Values |
|---------|--------|
| `controls` | `mouse_keyboard` — WASD to walk/strafe, mouse to look (default)<br>`keyboard` — Up/W and Down/S walk, Left/A and Right/D turn, no mouse; Space/Enter also answers in the pointing task |
| `move_speed` | Walking speed in Unity units (≈ metres) per second, `0 < x ≤ 20` (default 5) |
| `turn_speed` | `mouse_keyboard`: mouse sensitivity, degrees per unit of pointer movement, `0 < x ≤ 2` (default 0.1)<br>`keyboard`: degrees per second, `0 < x ≤ 360` (default 90) |

Invalid or out-of-range values are ignored (with a warning) and the next source is used. Because `turn_speed` means different things per scheme, a file `turn_speed` is not reused if the URL switches scheme.

### Where the settings are recorded
- `session_info/settings.json` — `control_scheme`, `move_speed`, `turn_speed`, `turn_speed_units`, the source of each (`launch_url` / `settings_file` / `default`), and any warnings
- `trial_results.csv` — `control_scheme`, `move_speed`, `turn_speed`, `language` columns on every trial
- ConnectedSpaces event log — `task_status` event at session start

## Language (researcher-set)

Participant-facing text can be shown in another language: the building names (on the signs and in the pointing task), the on-screen messages, and the controls and Start button on the splash screen. Experimenter details on the splash screen stay in English.

**Building names.** The eight landmarks have names that work in any language: a made-up name, the same everywhere, plus a translated building type that matches the building ("Pami Church", "Iglesia Pami", "Pami-Kirche", "パミ教会"). The original Silcton names (Batty House, Lynch Station, …) remain the internal IDs; the data record building indices, and each session lists the names it showed. See [docs/building-names.md](docs/building-names.md) for the full table, including the originals.

**Languages included:** English, Spanish, French, German, Italian, Portuguese (Brazil), Russian, Turkish, Simplified Chinese and Japanese. English is final; the other nine are drafts written with Claude, marked as such in their `_note`. Have a native speaker check each before use. 

**Choose the language** with `"language": "es"` in `Silcton-Settings.json`, or `&lang=es` on the launch link (the link wins). The default is `en`. The splash screen then offers every available language as a button (or Left / Right arrows), so it can also be changed just before Start; that choice is recorded with `language_source` = `splash`.

**Add a language:** copy `Assets/StreamingAssets/Silcton-Strings/en.json` to `<code>.json` (e.g. `es.json`) and translate every value. The splash screen's list, `Silcton-Strings/languages.json`, is rewritten at every build (or via **Silcton → Languages → Update language list**). To add a language to a finished build, put the file in the build's `StreamingAssets/Silcton-Strings/` folder, add `{ "code": "es", "name": "Español" }` to its `languages.json`, and remake the upload ZIP; no rebuild is needed.
- `point_to` replaces the pointing task's "Point to …"; keep `{0}`, which becomes the building name (e.g. `"Señale: {0}"`).
- Sign text is shown in capitals; Turkish (and Azerbaijani) use their own rule for i → İ.
- Don't change the keys or building IDs. The data record building *indices*, so results from different languages line up.
- Any missing text falls back to English, and the splash screen lists what's missing.
- Fonts: accented Latin, Greek and Cyrillic work as is. The splash screen and on-screen messages use Liberation Sans (`Assets/Resources/Fonts/SilctonUI.ttf`, SIL Open Font License) because Unity's built-in WebGL font has no Cyrillic. Chinese and Japanese use Noto Sans SC / JP (`Assets/Resources/Fonts/`, SIL Open Font License), chosen automatically by language for the splash, messages and signs; together they add about 13 MB to the build. Korean, Arabic or Hebrew would need another font (and right-to-left handling for Arabic and Hebrew).

**Recorded** in `session_info/settings.json` (`language`, `language_source`, `language_name`, `strings_file_loaded`, `strings_warnings`, `building_names`, `building_original_names`) and as a `language` column in `trial_results.csv`.

### Building-name signs

The original signs are black 3D letters inside the town model, so they can't change language. Each is covered by a live-text sign (`BuildingSign`, under *Translated Building Signs* in every route scene and the pointing scene) at the same position, facing, tilt (the boards lean back 31°) and letter height, fitted to the original lettering's width; longer names shrink to fit. Like the originals, the letters are raised 6 cm: while the task runs, `BuildingSign` stacks copies of the text behind the face (`depth`, `sideColor` in the Inspector), so they look solid from an angle. In the editor's Scene view the text is flat. The original letters are hidden only while the task runs, and the sign boards and their arrows are unchanged.

The signs were placed automatically with **Silcton → Signs → Place building signs automatically (all scenes)**, which finds the original letter meshes (`BATTY_HOUSE1`, …), measures them and saves every scene that has them. Run it again if the town model changes. To adjust a sign by hand, move it in one scene and use **Silcton → Signs → Copy building signs to the other Silcton scenes**.

## Model building

After pointing, `Silcton_ModelBuilding_Standalone` shows a blank square and a picture card for each building (its photo and translated name, in a random order). Participants drag the cards into the square to where the buildings are in the town as seen from above, and can move them until they press **Done**, which is available once all eight are placed. Clicking a building and then a spot in the square also places it (easier on a touchpad). A keyboard alternative is shown on screen: Tab selects a building, the arrow keys move it (Shift for bigger steps), and Enter finishes. This follows the online Virtual Silcton model-building task (Weisberg et al., 2014).

Nothing is scored and no results are shown. The task stores where each building was placed: positions are 0–1 in the square, x to the right and y up.

- `trial_results.csv` (model-building trial): `mb_<id>_x`, `mb_<id>_y` for each building (e.g. `mb_batty_house_x`; ids as in [docs/building-names.md](docs/building-names.md)), plus `mb_duration_s` and `mb_input` (mouse, keyboard or both).
- `othertrialdata/model_building_T###.csv`: one row per building with its index, id, original and shown names, route, `placed_x`, `placed_y`, the building's true position in the town (`true_x`, `true_z`, its pointing diamond in metres, for later analysis), placement order, time of first placement and number of moves.

**To try it on its own,** open `Silcton_ModelBuilding_Standalone` and press Play. Without a UXF session nothing is saved; after Done a *Try again* button appears. Set *Test Language* on the *Model Building* object (e.g. `de`), or leave it empty for the settings file's language.

To leave the task out, set `"model_building_scene": "none"` in the settings file. Each session records `model_building_scene` (the scene used, or `none`).

## Data collection

UXF sends data via HTTP POST to `https://manyspaces.psych.gatech.edu/api/live-collection/dataProxy`. Inside ConnectedSpaces, `player.html` intercepts these requests and stores the original files against the study / site / participant / run. Files are organized as:

```
Silcton / ParticipantCode / S00<run> / [data files]
```

### Data files
| File | Contents |
|------|----------|
| `trial_results.csv` | Per-trial outcome data, including the movement settings |
| `trackers/player_N_movement_T00X.csv` | Frame-by-frame position and rotation for each route trial |
| `trackers/player_N_angles_T00X.csv` | Pointing responses (pointing trial) |
| `othertrialdata/model_building_T00X.csv` | Model-building placements (model-building trial) |
| `participant_details.csv` | Participant code, ConnectedSpaces UUID, run, study, site, session |
| `session_info/` | Session log, settings, participant details |

## Setup

### Requirements
- Unity 2022.3 LTS (project: 2022.3.62f3)
- UXF (Unity Experiment Framework) 2.4.5 — included in project
- Git LFS (images, models, audio and fonts are stored in LFS; see `.gitattributes`)

### Configuring a build
Edit `Assets/StreamingAssets/Silcton-Settings.json` (or the copy in a built `StreamingAssets/` folder):

```json
{
    "main_routes": ["Silcton_A_Arrows_Standalone", "Silcton_B_Arrows_Standalone"],
    "connecting_routes": ["Silcton_C1_Arrows_Standalone", "Silcton_C2_Arrows_Standalone"],
    "pointing_scene": "Silcton_Pointing_Standalone",
    "model_building_scene": "Silcton_ModelBuilding_Standalone",
    "randomize_main_routes": true,
    "randomize_connecting_routes": true,
    "controls": "mouse_keyboard",
    "move_speed": 5,
    "turn_speed": 0.1
}
```

Route scenes must be in Build Settings; unknown scene names fall back to the values on `GenerateSession` in the Inspector. Sites are identified by ConnectedSpaces (`site_id`), not by the build.

### Building
1. Open **Build Settings** → select **WebGL**
2. In **Player Settings → Resolution and Presentation**, select the **ManySpaces** WebGL template (used only when the build is hosted on its own; ConnectedSpaces uses its own page)
3. Build; upload the `<build folder>.zip` made next to it to ConnectedSpaces (see above)

### Local testing
- **In ConnectedSpaces:** import the ZIP in the Task Library, add Silcton to a study, and start it for a test participant. Check the "Local UXF uploads" counter.
- **In the Editor:** open `Silcton_A_Arrows_Standalone` (the first scene in Build Settings; it holds the UXF rig) and press Play. The splash screen shows TESTING.
- **Stand-alone WebGL:** serve the build folder over HTTP (browsers block WebGL on `file://`) and add `?participant_id=test&controls=keyboard` etc. to the URL. **Outside ConnectedSpaces nothing intercepts the uploads: they go to the real `dataProxy` endpoint** (or fail on CORS), so prefer ConnectedSpaces for test runs.

```bash
# from the build output folder
python -m http.server 8000
# then open http://localhost:8000/?participant_id=test-001
```

## Project structure

```
Assets/
├── Scripts/
│   ├── ConnectedSpacesLauncher.cs  # Reads the launch URL, splash screen, starts the UXF session
│   ├── ConnectedSpacesBridge.cs    # Events to the ConnectedSpaces page
│   ├── SilctonSettings.cs          # Researcher-set movement, language + route settings
│   ├── SilctonStrings.cs           # Participant-facing text per language
│   ├── BuildingSign.cs             # Translatable building-name sign
│   ├── GenerateSession.cs          # Builds UXF trial structure, manages scene sequencing
│   ├── NextTrial_PathArrows.cs     # End-of-route trigger → ends current trial
│   ├── PointingScript_Standalone.cs # Pointing task
│   ├── ModelBuildingTask.cs        # Model-building task
│   └── PointingTracker.cs          # Records pointing responses
├── Standard Assets/Characters/FirstPersonCharacter/Scripts/
│   └── FirstPersonController.cs    # Movement (mouse_keyboard / keyboard schemes)
├── Plugins/WebGL/
│   └── ConnectedSpaces.jslib       # Unity → window.ConnectedSpacesBridge
├── StreamingAssets/
│   ├── Silcton-Settings.json       # Per-build settings
│   └── Silcton-Strings/            # Text per language (en.json = template)
├── Editor/
│   ├── SilctonSignAutoPlace.cs     # Silcton → Signs → place signs automatically
│   ├── SilctonSignTools.cs         # Silcton → Signs menu (add / copy signs by hand)
│   ├── SilctonLanguageIndex.cs     # Writes languages.json before each build
│   └── SilctonUploadZip.cs         # Writes the ConnectedSpaces upload ZIP after each WebGL build
├── WebGLTemplates/
│   └── ManySpaces/                 # Custom WebGL template (stand-alone hosting)
└── UXF/                            # Unity Experiment Framework
```

## Contact

Steven Weisberg — University of Texas at Arlington
