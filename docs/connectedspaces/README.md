# ConnectedSpaces change: experimenter-assigned participant codes and run numbers

**For:** whoever maintains ConnectedSpaces (written against ConnectedSpaces v5).
**Patch:** [`participant-code.patch`](participant-code.patch), which changes `portal_v2.py` and `portal.html`.

## Why

ConnectedSpaces sends a task only its own participant UUID. Data saved under that UUID can be
traced to a person only through the ConnectedSpaces database. If that database is lost or
migrated, nobody can tell whose data a folder holds. Researchers need an **experimenter-assigned
participant code** (for example `UTA-017`) that travels with the data and can be recreated from
lab records.

Repeat runs of a task by the same participant also need distinct identifiers inside the task's own
data. Otherwise a task that saves by participant ID (UXF saves to `<experiment>/<ppid>/S001/`)
writes every run to the same folder.

## What the patch does

### Participant code on each enrollment
- New columns on `cs_enrollments`: `participant_code` (default `''`), `participant_code_set_by`,
  `participant_code_set_at`. They are added automatically at startup to existing databases.
  Existing records are kept, and enrollments made before the change show "no code".
- Unique within **study + site**: `UTA-017` can exist once per study at UTA, and separately at UA.
- Format: 1–40 letters, digits, `-` or `_`, starting with a letter or digit. This is safe as a
  folder name on every platform.
- **Set by staff only.** Admins and experimenters can set codes, and experimenters only for
  enrollments at their own sites. Participants cannot set a code.
- A code can be **assigned at any time**, but **not changed once a task run exists** for that
  enrollment, because those runs' data are already saved under it.

### API
`POST /api/v2/enrollment/code` with `{"enrollment_id": "...", "participant_code": "UTA-017"}`
returns `{"ok": true, "participant_code": "UTA-017"}`. Errors: 400 for an invalid, duplicate or
locked code; 403 for an enrollment outside the user's sites, or for a participant.

`POST /api/v2/task/start` now also returns `participant_code`.

### Launch URL
`portal.html` adds two parameters to the `player.html` link:

```
player.html?module=…&participant_id=<UUID>&participant_code=UTA-017&run=2&study_id=…&site_id=…&session_id=run-…&task=…
```

`run` is the existing `repeat_index` (1, 2, …). Tasks that don't know these parameters ignore them.

### Portal UI
The Participants and study tables show each enrollment's code as a pill, or an amber "no code".
For staff they add a **Set code / Change code** button, which uses a browser prompt.

### Exports
- `manifest.csv`, `manifest.json` (files and run index): new `participant_code` field.
- Analysis-ready CSVs: new first column `cs_participant_code`, before `cs_participant_uuid`.
  It's also added to `CS_COLUMNS` in `column_definitions`.

## How Virtual Silcton uses it

| Launch parameter | Silcton |
|---|---|
| `participant_code` | UXF participant ID, so data go to `Silcton/UTA-017/…`. If it's missing, the UUID is used and the splash screen warns the experimenter. |
| `run` | UXF session number, so run 2 goes to `Silcton/UTA-017/S002/…`. |
| `participant_id` | Saved as `participant_uuid` in `participant_details.csv`. |

## Applying the patch

From the ConnectedSpaces folder (stop the server first and back up `local_data/`):

```
git apply path/to/participant-code.patch
```

No manual database step is needed: the columns and index are created at the next startup.

## Tested

Tested against ConnectedSpaces v5 running locally on a scratch copy, starting from a database
created by the **unpatched** v5:

- Migration: the existing study and enrollment are kept, and the old enrollment shows "no code".
- Experimenter assigns a code, including after a run has started when no code existed yet.
- Rejected: an invalid code, a duplicate code at the same site, a change after a run exists,
  staff from another site, and a participant.
- Allowed: changing a code before any run, and the same code at a different site.
- `task/start` returns the code; a repeat run returns `repeat_index` 2.
- A simulated UXF upload for run 2 is saved as `Silcton/UTA-017/S002/trial_results.csv`. The ZIP
  export's `manifest.csv`, run index and analysis-ready CSV all carry `UTA-017`.
- Portal UI: codes, "no code" and the Set / Change code buttons render for a UTA experimenter.
  The browser prompt itself was not clicked through.

## Open decision

The patch **does not block** a task from starting when no code is assigned. Silcton falls back to
the UUID and warns on its splash screen. If every run must have a code, add this check to
`/api/v2/task/start` before a run is created:

```python
if not e.get('participant_code'):
    raise ValueError('Your experimenter has not assigned your participant code yet')
```
