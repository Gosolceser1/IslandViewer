# tools/annore117 — Anno 117 Binary Ninja helper

`bn117.py` is a **standalone** MCP client for the Anno 117 analysis database. It exists so the Anno 117 work
can proceed without using (or disturbing) the Anno 1800 tooling in `tools/annore/`.

## Boundary contract

| rule | how it is enforced |
|---|---|
| never write into `tools/annore/`, `docs/anno1800/`, `docs/generated/`, `docs/evidence/` | the script has no code path that writes there; its only output is its own ledger |
| own ledger only | `%TEMP%\anno117\identified.tsv` by default, `--ledger PATH` to relocate |
| read-only analysis | only MCP read tools (`decompile`, `disasm`, `xrefs`, `callers`, `callees`, `strings`, `functions`, …) |
| never operate on the Anno 1800 DB | `guard` refuses when the active view's entryPoint is `0x159a40020` (exit 3) |
| active view is shared | `decompile`-style commands **refuse** when the 117 view is not active; `--switch` switches for one call and restores the previous view; `use` switches and leaves it (explicit only) |

## Usage

```bat
:: what is active right now, and is the 117 view available?
python tools\annore117\bn117.py status

:: list every open binary view
python tools\annore117\bn117.py views

:: make the 117 view active (only when you mean to)
python tools\annore117\bn117.py use view_3

:: read (refuses if the 117 view is not active)
python tools\annore117\bn117.py decompile 0x140001000 60
python tools\annore117\bn117.py callers 0x140001000
python tools\annore117\bn117.py strings "Ambient"
python tools\annore117\bn117.py functions "Session"

:: one-shot against 117 and restore the previous view afterwards
python tools\annore117\bn117.py decompile 0x140001000 --switch

:: record your own finding (never touches the 1800 ledgers)
python tools\annore117\bn117.py label 0x140001000 "session loader" structure "calls sub_140002000 with the session id"
```

## Notes

- The 117 view is identified by **entryPoint `0x14e28fbe0`**. If the DB is re-analysed and the entry changes,
  pass `--entry 0x…` or select the view explicitly with `use`.
- `status` prints the active view's entry point, symbol count and function count, so a half-analysed DB is
  visible before any conclusions are drawn.
- The script does not import `tools/annore/`; it carries its own MCP client, so changes on either side cannot
  break the other.
