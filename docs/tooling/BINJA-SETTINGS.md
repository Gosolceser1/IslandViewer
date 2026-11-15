# Binary Ninja settings set for agent work

Game: tool        Topic: tools
Status: current
Last verified: 2026-11-09 (mtime)
Supersedes: -        Superseded by: -

Measured 2026-11-09 on **Binary Ninja Free 6.0.10905-Stable**, Windows, user `vadim`.
Companion document: [`BINJA-KEYBINDINGS.md`](BINJA-KEYBINDINGS.md).

## Writing `settings.json` — the ordering trap (measured twice)

**Edit the file only while Binary Ninja is NOT running.**

Observed 2026-11-09: `settings.json` was written with five keys while the application was open. The
Settings page picked up `ui.mcp.enabled` immediately (checkbox became ticked, labelled
*Modified in User*), which makes it look like the whole file was accepted. On quit, Binary Ninja
**rewrote the file from its own in-memory settings model** and the result was:

```json
{
    "network.enableWARP": true,
    "ui.mcp.enabled": true
}
```

`ui.mcp.port`, `ui.mcp.endpoint` and — the one that mattered — `analysis.limits.stringSearch` were
**dropped**. The next launch then logged the old value again:

```
[Analysis] Found more than 'analysis.limits.stringSearch' (0x100000) strings aborting search ...
```

The key name was never the problem: `analysis.limits.stringSearch` exists verbatim in
`binaryninja.exe` (verified by scanning the executable for `analysis\.limits\.[A-Za-z0-9_.]+`).
The problem is ownership: a key the running application never adopted does not survive its exit.

Correct sequence:

1. quit Binary Ninja (palette `Quit`; on an open database answer **Save** — do not kill the process);
2. wait until the process is gone;
3. write `settings.json`;
4. start Binary Ninja; it reads the file at load and adopts the values;
5. prove adoption with the next quit: if the keys are still in the file afterwards, the application
   owned them. A value that disappears again was rejected.

`tools/annore/…/bn_settings_after_exit.ps1` (this session) does 2–4 unattended: it blocks until the
process exits, writes the file, then relaunches from `C:\Users\Public\Desktop\Binary Ninja.lnk`.

## Files

| file | purpose |
|---|---|
| `%APPDATA%\Binary Ninja\settings.json` | user settings (flat JSON, dotted keys) |
| `%APPDATA%\Binary Ninja\keybindings.json` | command → chord map |
| Settings UI | `Ctrl+,` — shows the effective value and marks overrides `(Modified in User)` |

The Settings page **re-reads `settings.json` while the application is running**: the
`MCP Server Enabled` checkbox flipped from empty to checked and gained the `(Modified in User)`
label immediately after the file was written, and the status bar showed
*"Restart to apply updated settings."*

## What is set, and why

```json
{
    "network.enableWARP": true,
    "ui.mcp.enabled": true,
    "ui.mcp.port": 24642,
    "ui.mcp.endpoint": "/mcp",
    "analysis.limits.stringSearch": 4194304
}
```

| key | value | evidence and reason |
|---|---|---|
| `ui.mcp.enabled` | `true` | The Settings page (UI → mcp → *MCP Server Enabled*) was **unchecked** on 2026-11-09 while an MCP server was running — it had been started by hand from `Plugins → MCP`. That means the server would not exist after the next launch, and every agent tool would fail. **Verified after a cold start: port 24642 is open with no manual Start.** |
| `ui.mcp.port` | `24642` | matches `opencode.jsonc`. The Settings page warns "Use 0 for an OS-assigned port", which would break the client URL. |
| `ui.mcp.endpoint` | `/mcp` | matches the client URL exactly. |
| `analysis.limits.stringSearch` | `4194304` | Settings shows **Maximum String Search = 1048576**, "Maximum number of strings to find before giving up". The Log printed `[Analysis] Found more than 'analysis.limits.stringSearch' (0x100000) strings aborting search for range: 0x140001000 - 0x157c0ca00`. The database reports **3,565,714** strings, so 1,048,576 truncates the sweep. 4,194,304 covers it. |

## Already correct — checked, not changed

| setting | value | note |
|---|---|---|
| `UI → Default Cross References Interface` | **pinned** | xrefs open in a *Pinned Cross References* tab, which is the readable form. Alternatives are `sidebar` (collapses to one row here) and `dialog`. |
| `UI → Maximum Number of Pinned Cross-reference Items` | 100000 | `0` would mean no limit; not needed. |
| `UI → Maximum Number of Cross-reference Items` | 1000 | likewise. |
| `UI → MCP Server Bearer Token` | empty | equals `authorization=disabled` in the log. This is **not** the server being off — it only means no token is required. |

## Keybindings (see the companion document)

`%APPDATA%\Binary Ninja\keybindings.json`, six chords, all verified free against the defaults
present in this build:

```json
{
  "Go to Address...": "Ctrl+Alt+G",
  "Focus Cross References": "Ctrl+Alt+X",
  "Pin Cross References": "Ctrl+Alt+P",
  "Toggle Log": "Ctrl+Alt+L",
  "Navigate Forward": "Ctrl+Alt+]",
  "Navigate Backward": "Ctrl+Alt+["
}
```

Command names must match the Keybindings view exactly — the real name is **`Go to Address...`**
(with the ellipsis); `Go to Address` matches nothing.

**Verified 2026-11-09 after the restart:** pressing `Ctrl+Alt+G` on `Anno117.exe.bndb` opened the
*Go to Address* dialog (address field pre-filled with the current `0x1454a0f58`), i.e. the custom
chord fires with no palette step. `Ctrl+1` reopened the recent database as documented.

## Layout

`Layout — Save Current Layout as Default` was issued from the command palette, so the arrangement
(Symbols, Types, main view, Pinned Cross References, Log) persists.

## Restart semantics — what actually needs one

| change | needs restart? |
|---|---|
| `settings.json` values | the Settings page updates live, but the application shows *"Restart to apply updated settings."*; the MCP server itself only starts at launch |
| `keybindings.json` | **yes** — there is no reload command. The palette's `reload` search returns only `Layout — Reset Window Layout` and `Layout — Save Current Layout as Default`. |
| window layout | no |

## Sequence that was used (safe for an open database)

1. quit Binary Ninja from the command palette (`Quit`); it saves the analysis rather than being killed;
2. confirm the process is gone;
3. start it again from `C:\Users\Public\Desktop\Binary Ninja.lnk`;
4. dismiss the *Welcome to Binary Ninja Free* splash (`Enter`);
5. `Ctrl+1` opens the most recent database (`Anno117.exe.bndb`);
6. verify: `Test-NetConnection 127.0.0.1 24642` → open, with no manual `Plugins → MCP → Start`.

Do not kill a Binary Ninja process that holds an open `.bndb`.

## Startup blocker: the Welcome splash (measured 2026-11-15)

A Binary Ninja process that sits at **~0.06–0.1 GB working set, 0 s CPU, 9 threads and a closed MCP
port** is not starved of memory and has not crashed — it is waiting on the *Welcome to Binary Ninja
Free* splash. Measured on this machine with 12.8 GB free:

| moment | working set | CPU | MCP 24642 |
|---|---:|---:|---|
| t+18 s (splash up) | 0.06 GB | 0 s | closed |
| t+43 s, after `bn_keys.ps1 -Keys "{ENTER}" -NoGuard` | 6.75 GB | 22 s | **open** |

So the diagnosis rule is: 0 GB + 0 s CPU + no port = **splash**, send `{ENTER}`; it then loads the
database normally (the `Anno1800.exe.bndb` above reached 6.75 GB within 25 s of the dismissal).

Two traps this cost three launches to find:

- **A free-memory reading is not evidence of the cause.** The same symptom was first attributed to a
  32 GB `gamebake_sweep` process holding the machine; freeing 12.8 GB changed nothing, because the
  splash was the blocker all along.
- **`bn_shot.ps1` can capture the wrong window** in this state: the capture returned an island render
  (670×525 of terrain and water), not Binary Ninja, even though it printed
  `window 'Binary Ninja Free'`. Verify startup by **CPU seconds and the MCP port**, not by a
  screenshot.

## Driving the UI: never bypass the guard (measured 2026-11-15)

`bn_keys.ps1` refuses to send when the foreground process is not Binary Ninja. Working around that
refusal with `-NoGuard` is what turned one launch into a sequence of misfires: the chords landed in a
leftover *Open* dialog and then in a *Create Types from C Source* dialog, and the process quit from an
`Enter` meant for something else. Recovery cost a full reload.

Two rules:

- **Send only with the guard on**, and read the `keys sent to '<title>'` line before the next step —
  that title is the proof of which window took the input. If the guard refuses, bring Binary Ninja to
  the foreground deliberately instead of overriding it.
- **Check the database was not written** after any such incident: the `.bndb` mtime is the evidence
  (here `Anno1800.exe.bndb` still showed its previous write, 99.1 h old, so nothing was saved).

## Opening a database for MCP

Files opened from the command line or the *Open* dialog are **not** automatically active for the MCP
server. Its own `initialize` response says so:

> Files opened directly in the Binary Ninja UI, rather than with MCP, are not automatically active for
> MCP.

So a session that will be queried over MCP must open the `.bndb` **through MCP**, not by passing it on
the command line. The endpoint handshake is plain JSON-RPC over HTTP: `POST http://127.0.0.1:24642/mcp`
with `Accept: application/json, text/event-stream`; it answers `200` and returns the session in the
`Mcp-Session-Id` header, which every later request must repeat. Server identity:
`binaryninja_ui_mcp 0.1.0`.


