# Binary Ninja keybindings — reference for this project

Game: tool        Topic: tools
Status: current
Last verified: 2026-11-09 (mtime)
Supersedes: -        Superseded by: -

Measured 2026-11-09 on **Binary Ninja Free 6.0.10905-Stable**, Windows.
Sources, in order of authority:

1. the installed application's **Keybindings** view (`Ctrl+Shift+B`, or command palette
   `Keybindings`), which lists every action with its current and default binding;
2. `docs.binary.ninja/guide/index.html` §"Default Hotkeys" and §"Cross-Reference Hotkeys";
3. observed behaviour in this installation (marked **verified** below).

**There is no `%APPDATA%\Binary Ninja\keybindings.json` on this machine**, so nothing has been
rebound: the current binding of every command equals its default. That is why the documentation
table can be used directly instead of reading each row out of the dialog.

---

## 1. Where bindings live and how to change them

| item | value |
|---|---|
| file | `%APPDATA%\Binary Ninja\keybindings.json` (user folder; created on first change) |
| open the editor | `Ctrl+Shift+B`, or `Edit → Keybindings…`, or palette `Keybindings` |
| search | the dialog filters as you type; click the `Keybinding` column header once to sort by binding and reveal overlaps |
| overlap warning | overlapping bindings are highlighted in the dialog |
| macOS naming | inside `keybindings.json` `Ctrl` means Command and `Meta` means Option |

Command palette itself: **`Ctrl+P`** (not `Ctrl+Shift+P`). Every action in the application is
reachable there, so a binding is a convenience, never a requirement.

---

## 2. Navigation — the ones that matter for this workflow

| key | action | status |
|---|---|---|
| `g` | Go to Address dialog (accepts expressions; numerics default to hex) | documented; needs the **main view focused** |
| `Ctrl+P` | command palette → `Go to Address` | **verified** — works whatever pane has focus, so it is the automation path |
| `Esc` | navigate backward | documented |
| `Ctrl+[` / `Ctrl+]` | navigate backward / forward (Windows) | documented |
| `Space` | toggle linear view / graph view | documented |
| `F5`, `Tab` | toggle Pseudo C / disassembly in the current view | documented |
| `i` | cycle disassembly → LLIL → MLIL → HLIL | documented |
| `h` | hex view | documented |
| `t` | type view | documented |
| middle-click | open the target in a split pane | documented |
| `Shift`+middle-click | open the target in a new tab | documented |

**Why the palette matters here.** `g` only works when the main view has focus. With the Symbols
panel focused, the keystroke lands in its filter (observed: the filter box showed `g:0x1404b6f30`).
The palette route (`Ctrl+P` → `Go to Address` → `Ctrl+A` → address → `Enter`) has neither problem and
never moves the mouse.

---

## 3. Cross references

| key | action |
|---|---|
| `x` | open/focus the cross-reference pane for the current selection (**verified**) |
| `X` | pin cross references into a new tab (configurable: `ui.defaultXrefInterface` = `pinned` / `sidebar` / `dialog`) |
| `Alt+X` / `Alt+Shift+X` | next / previous cross reference |
| `Ctrl+F` (pane focused) | filter dialog for the reference list |
| `Esc` (pane focused) | clear that filter |
| `Ctrl+A` (pane focused) | select all references |
| `↑` / `↓` (pane focused) | move the selection without navigating |
| `Enter` (pane focused) | navigate to the selected reference |

The reference pane is the only reliable xref oracle in this installation: `bn_data_xrefs_to` returns
**0 rows** and `bn_symbol_list_at` returns **no symbol** for `0x1454A0F58`, while the pane shows
`data_1454a0f58` and three references. Read the pane, not the API, when the API says "none".

---

## 4. Editing what you are looking at

| key | action |
|---|---|
| `n` | name a symbol |
| `;` | comment at the current address |
| `y` | change type of the selected element |
| `q` | forward-propagate the type of the selected function/variable |
| `p` | create a function |
| `u` | undefine the selected function / data variable / user symbol |
| `e` | edit the instruction (patches the bytes; x86/x64 only) |
| `a` | make the data an ASCII string |
| `Shift+A` | `wchar_t` string; `Ctrl+Shift+A` `wchar32_t` string |
| `1` `2` `4` `8` | retype the data variable to that width |
| `d` | cycle data widths |
| `f` | cycle floating-point widths |
| `r` | single ASCII character |
| `o` | pointer data type |
| `+` | merge variables used in an assignment |
| `=` | merge/split variables dialog |
| `Ctrl+Shift++` / `Ctrl+Shift+-` | graph zoom in / out |

---

## 5. Application-level

| key | action |
|---|---|
| `Ctrl+0`…`Ctrl+9` | open recent file N (**verified**: `Ctrl+1` reopened `Anno117.exe.bndb`) |
| `Ctrl+Alt+0`…`Ctrl+Alt+9` | set bookmark N; `Ctrl+0`…`Ctrl+9` navigate to it (see note) |
| `Ctrl+Shift+M` | extension manager |
| `Ctrl+,` | Settings |
| `Ctrl+L` | open a file from a URL |
| `F3` | add hardware breakpoint (debugger) |
| `Ctrl+Alt+A` | assemble |
| `Backspace` | backspace (editing contexts) |
| `` ` `` | Python console / scripting console — **unavailable**: Binary Ninja Free ships no Python |

Note on the bookmark vs recent-file overlap `Ctrl+0`…`Ctrl+9`: in this build `Ctrl+1` opens the
first recent file, which was verified on the running instance. Treat the bookmark claim as
context-dependent and check the Keybindings dialog before relying on it.

---

## 6. What this means for the agent

The stable, keyboard-only recipe used by `tools/annore/bn_visible.py goto`:

```
Ctrl+P → "Go to Address" → Enter → Ctrl+A → 0x<address> → Enter
```

- never needs the mouse, so the user's cursor is untouched;
- works regardless of which pane has focus;
- `Ctrl+A` is required: the popup is pre-filled with the current address and typing into an
  unselected field **appends** (`0x1454a0f58` + `0x1454a0f58` is invalid; observed landing at
  `0x1454a0f5d` before the select-all was added).

To read the result, capture the window (`tools/annore/bn_shot.ps1`) and confirm the address in the
header, or read bytes with `bn_memory_read` — the linear view may render a string as instructions, so
the bytes are the proof (`52 65 73 6f …` at `0x1454A0F58` is `Resource File V2.2`).
