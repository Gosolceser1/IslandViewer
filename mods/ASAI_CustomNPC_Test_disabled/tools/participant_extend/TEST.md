# Test plan — participant ids beyond the vanilla 20

The vanilla engine reserves `Mod1`…`Mod20` (table indices 149–168). These tests prove
that ids outside that block work.

## Setup

* Close Anno 1800.
* `test-id.ps1 -Id Mod21` (or `Mod500`, `Mod65534`) — rewrites the installed profile,
  roster and quest refs, saves the baseline to `%TEMP%\asai_assets_baseline.xml`, and
  starts the game through `run.ps1` (early DLL injection + the 87 late guards).
* `test-id.ps1 -Restore` returns the installed mod to `Mod1`.

## Matrix

| # | id | purpose |
|---|---|---|
| 1 | `Mod1` | control — the original PoC still works |
| 2 | `Mod21` | first id **beyond** the vanilla 20 |
| 3 | `Mod500` | arbitrary mid-range id |
| 4 | `Mod65534` | maximum usable id (`0xFFFF` is the none sentinel) |
| 5 | `Mod65535` | must be rejected by the script (sanity) |

## Per-id procedure

1. `test-id.ps1 -Id <id>`
2. **New Game → Single Player → ADVANCED (Normal)**. The roster already lists the id,
   so Ada must appear in the rival slots **without using the picker**.
3. Start the game. Check, in order:
   * her island banner (“Ada Sterling”),
   * the lighthouse (“Sterling's Lighthouse — Property of Ada Sterling”),
   * the diplomacy list (Bente 70, Hunt 0, Gravez 0, pirates 60 + trade),
   * the quest “The Nightmare's Toll” at the lighthouse,
   * save, reload, and confirm she is still there.
4. Read the logs:
   * `%TEMP%\asai_participant_patch.log` — `early done`, then `late-only done`
     (st2 logs `late done`);
   * `Documents\Anno 1800\log\mod-loader.log` — `Loading complete`, no warnings for the
     roster/quest ops.
5. `test-id.ps1 -Restore` when done.

## Result interpretation

* Ada **present** on `Mod21`/`Mod65534` → the extended table and creation guards work;
  the vanilla 20-slot cap is broken.
* Ada **absent**, but the roster lists the id → the setup/UI dropped an unknown id
  (the ToolOne/UI 169 validation is the remaining layer), not the engine table.
* Ada absent and the patch log lacks `early done` → injection did not land before the
  profile parse; rerun `run.ps1` (it injects every new `Anno1800` process for 40 s).

## Known constraints

* The engine namespace is 65,535 ids (`0`…`65,534`); `65,535`/`0xFFFF` is the sentinel.
* The DLL is build-specific (this exe `c323fd6b…`, v18.4.1412158.165273).
* Multiplayer is not covered.
