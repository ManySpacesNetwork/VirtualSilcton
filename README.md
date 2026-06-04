# ManySpaces — Virtual Silcton (WebGL)

A multi-site online implementation of the Virtual Silcton spatial navigation experiment, built in Unity and deployed as a WebGL application. Part of the [ManySpaces](https://www.manyspacesproject.com) collaborative project.

## Overview

Participants navigate a series of virtual routes through the Silcton environment, then complete a pointing task to assess spatial knowledge. The experiment is designed to run in a web browser without any software installation.

### Task structure
1. **Path-following trials** — participants walk along a sequence of routes (main and connecting) guided by directional arrows
2. **Pointing trial** — participants indicate the direction to landmarks from memory

Route order is randomized per participant. The number and identity of routes is configured per site via a JSON settings file.

## Data collection

Data is saved via HTTP POST to a remote server. Files are organized as:

```
ExperimentName / SiteName / ParticipantID / [data files]
```

- **Participant ID** — entered by the researcher in the startup form
- **Site Name** — selected from a dropdown in the startup form (configured per site)

### Data files
| File | Contents |
|------|----------|
| `trial_results.csv` | Per-trial outcome data |
| `player_N.csv` | Frame-by-frame position and rotation for each route trial |
| `player_4_pointing.csv` | Pointing responses |
| `session_info/` | Session log, settings, participant details |

## Setup

### Requirements
- Unity 2022.3 LTS
- UXF (Unity Experiment Framework) — included in project

### Adding a new site
1. Copy an existing settings file in `Assets/StreamingAssets/` (e.g. `Silcton-Settings.json`)
2. Set `experiment_location` to your site name (this becomes the folder name on the server)
3. Add your site name to the **Site Name** dropdown in the UXF UI Controller (Inspector)
4. Rebuild

### Building
1. Open **Build Settings** → select **WebGL**
2. In **Player Settings → Resolution and Presentation**, select the **ManySpaces** WebGL template
3. Build to your deployment folder
4. Serve over HTTPS (required for fullscreen and microphone/sensor APIs)

### Local testing
Serve the build folder over a local HTTP server — do not open `index.html` directly from the file system (browsers block WebGL and StreamingAssets requests on `file://`):

```bash
# from the build output folder
python -m http.server 8000
# then open http://localhost:8000
```

## Project structure

```
Assets/
├── Scripts/
│   ├── GenerateSession.cs       # Builds UXF trial structure, manages scene sequencing
│   ├── NextTrial_PathArrows.cs  # End-of-route trigger → ends current trial
│   ├── PointingTracker.cs       # Records pointing responses
│   └── FullscreenPrompt.cs      # WebGL fullscreen handling
├── StreamingAssets/             # Per-site JSON settings files
├── WebGLTemplates/
│   └── ManySpaces/              # Custom WebGL template (canvas fills viewport)
└── UXF/                         # Unity Experiment Framework
```

## Contact

Steven Weisberg — University of Texas at Arlington
