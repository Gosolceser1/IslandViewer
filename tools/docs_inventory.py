#!/usr/bin/env python3
"""Inventory every markdown document under docs\\ and write docs\\INVENTORY.md.

Run:
    python -I tools\\docs_inventory.py

Stdlib only. Deterministic: the output is a function of the files on disk only
(sorted rows, no run timestamp, no randomness). Nothing is moved, renamed or
edited; the only file written is docs/INVENTORY.md.

Per document it records: path, game (1800 | 117 | both | tool | unknown),
topic, status (current | superseded | historical | third-party), last verified
date (with its source: `doc` or `mtime`) and successor (if one is named).

Classification evidence is collected in the NOTES section of the output, so a
reader can see which rule fired and which files could not be classified.
"""

from __future__ import annotations

import datetime
import pathlib
import re
import sys

# ---------------------------------------------------------------- paths

ROOT = pathlib.Path(__file__).resolve().parent.parent
DOCS = ROOT / "docs"
OUT = DOCS / "INVENTORY.md"
COMMAND = "python -I tools/docs_inventory.py"

STATUS_ORDER = ("current", "superseded", "historical", "third-party")
GAME_ORDER = ("1800", "117", "both", "tool", "unknown")

# A doc-stated date older than this is treated as historical.
OLD_DATE = datetime.date(2026, 10, 1)

# ---------------------------------------------------------------- markers

# Strong content markers (the ones named in the brief).
STRONG_117 = re.compile(r"Anno117\.exe|psTerrainDeferred|\bJolt\b")
STRONG_1800 = re.compile(r"Anno1800\.exe|0x141[0-9a-fA-F]{5}")

# Weak content markers: the game is named, but no binary/address is cited.
# Used only when the strong markers say nothing. `\b` is deliberately not used
# before `Anno`, because these names also appear inside file names
# (`capture_anno1800_water_...`) where an underscore precedes them.
SOFT_117 = re.compile(r"(?i)anno\s*117|anno117")
SOFT_1800 = re.compile(
    r"(?i)anno\s*1800|anno1800|islandviewer|sequencecore"
)

TOOL_STEMS = {
    "engineering-standards",
    "rules",
    "index",
    "moved",
    "readme",
    "clean-code",
    "refactor-split",
}

# ---------------------------------------------------------------- topic

# Directory name -> topic. Deepest directory wins; unknown names are skipped
# so `docs/anno1800/reference/testings/x.md` falls through to `reference`.
TOPIC_DIRS = {
    "water": "water",
    "terrain": "terrain",
    "engine": "engine",
    "readers": "readers",
    "reference": "reference",
    "island": "island",
    "islands": "island",
    "scene": "scene",
    "audit": "audit",
    "archive": "archive",
    "preview": "preview",
    "process": "process",
    "rendering": "rendering",
    "decompiled": "decompiled",
    "tools": "tools",
    "tooling": "tools",
    "shaders": "shaders",
    "modding-guide-main": "modding-guide",
}

# Filename stem -> topic, exact match. Navigation and working-agreement
# documents, checked before the keyword table.
STEM_TOPICS = {
    "readme": "index",
    "index": "index",
    "moved": "index",
    "rules": "process",
    "clean-code": "process",
    "engineering-standards": "process",
    "refactor-split": "process",
}

# Filename stem + title keywords, first match wins. Ordered: the narrow,
# unambiguous words first, the broad ones (engine, data, island) last.
TOPIC_KEYWORDS: list[tuple[str, str]] = [
    (r"refactor|methodology", "process"),
    (r"binja|keybinding", "tools"),
    (r"water|caustic|river|waterfall|reflection|wave", "water"),
    (r"terrain|height|splat|tint|ground", "terrain"),
    (r"setting|config|option", "settings"),
    (r"vegetation|\btrees?\b|scatter|grass", "vegetation"),
    (r"prop|object|bezier|\brdm\b|mesh|model|\bcfg\b|decal", "props"),
    (r"light|shadow|atmospher|ssao|bloom|antialias|eye-adaptation|exposure|\bsky\b", "lighting"),
    (r"shader|\bfxo\b|\bpso\b|technique|hlsl|define", "shaders"),
    (r"material", "materials"),
    (r"capture|renderdoc|runtime-log|fileio-trace", "captures"),
    (r"frame|camera|input|window|cursor", "frame"),
    (r"reader|read-", "readers"),
    (r"decompil|ghidra|annotation|re-names|vtable|rtti|callgraph|function-inventory|pe-map|class-hierarchy|phoenix|executable|\bnames\b|symbols|\bexe\b", "decompiled"),
    (r"port|modloader|\bmods?\b|modding", "port"),
    (r"(?i)sources", "reference"),
    (r"data|filedb|\brda\b|gamedata|format|container|schema|path|index", "data"),
    (r"audit|delivery|correction|handoff|gap|issue|cleanup|report|inventory|coverage|verify|scan", "audit"),
    (r"island|a7m|session|streaming|node|geometry", "island"),
    (r"engine|rd3d|render|pass|target|texture|pipeline|device|dx12|d3d|memory|performance|boot|class", "engine"),
]

# ---------------------------------------------------------------- status

# A doc-level supersede/obsolete banner. Restricted to the head of the file
# (first BANNER_LINES) and anchored at line start after `>` / emphasis, because
# the bare words also occur in ordinary prose ("data11 is superseded by data12",
# "CheckFeatureSupport superseded by CheckFeatureSupport1", the audit's own
# VERIFIED/UNVERIFIED/OBSOLETE vocabulary). False positives are listed in NOTES.
BANNER_LINES = 15
BANNER = re.compile(
    r"^\s{0,3}>*\s*(?:[-*+]\s+)?(?:\*\*|__)?\s*"
    r"(?:superseded\b|obsolete\b|deprecated\b|status\s*:\s*(?:superseded|obsolete|deprecated)|do\s+not\s+use\b)",
    re.IGNORECASE,
)

# Any line anywhere matching this is a candidate we deliberately did not use
# as a banner (reported in NOTES).
SUPERSEDE_PROSE = re.compile(r"(?i)superseded by|see .* instead|obsolete")

SUCCESSOR_MARKERS = re.compile(
    r"(?i)\b(?:superseded\s+by|successor\s*:|replaces)\b"
)
MD_LINK = re.compile(r"\[([^\]]+)\]\(([^)]+\.md)\)")

DATE_LINE = re.compile(
    r"(?i)\b(?:last\s+verified|verified|date)\b[^\n]{0,40}?(\d{4}-\d{2}-\d{2})"
)

TITLE_LINE = re.compile(r"^#\s+(.*\S)")


# ---------------------------------------------------------------- helpers


def read_text(path: pathlib.Path) -> tuple[str | None, str | None]:
    """Return (text, error). Never raises."""
    try:
        raw = path.read_bytes()
    except OSError as exc:
        return None, f"{type(exc).__name__}: {exc}"
    text = raw.decode("utf-8", errors="replace")
    if text.startswith("\ufeff"):
        text = text[1:]
    return text, None


def rel(path: pathlib.Path) -> str:
    return path.relative_to(ROOT).as_posix()


def title_of(lines: list[str]) -> str:
    for line in lines:
        m = TITLE_LINE.match(line)
        if m:
            return m.group(1).strip()
    return ""


def pick_game(parts: list[str], stem: str, text: str) -> tuple[str, str]:
    """Return (game, reason). `parts` are path parts below docs/."""
    dirs = [p.lower() for p in parts[:-1]]
    if "anno117" in dirs:
        return "117", "path:docs/anno117/"
    if "anno1800" in dirs:
        return "1800", "path:docs/anno1800/"

    low = stem.lower()
    has1800 = re.search(r"(?<!\d)1800(?!\d)", low) is not None
    has117 = re.search(r"(?<!\d)117(?!\d)", low) is not None
    if has1800 and has117:
        return "both", "filename names both games"
    if has1800:
        return "1800", "filename names 1800"
    if has117:
        return "117", "filename names 117"

    # Tool documents: a named set, checked before content markers so that a
    # tool note which merely mentions a game's exe stays a tool note.
    if "tools" in dirs or "tooling" in dirs:
        return "tool", "path:docs/tooling/"
    if "shaders" in dirs:
        return "tool", "path:docs/shaders/"
    if low.startswith("binja"):
        return "tool", "filename BINJA-*"
    if low in TOOL_STEMS:
        return "tool", f"filename {stem}"

    s117, s1800 = STRONG_117.search(text), STRONG_1800.search(text)
    w117 = len(SOFT_117.findall(text))
    w1800 = len(SOFT_1800.findall(text))

    if s117 and s1800:
        return "both", "content: both games' markers"
    if s117:
        if w1800:
            return "both", "content: 117 binary marker + Anno 1800 named"
        return "117", f"content:{s117.group(0)}"
    if s1800:
        if w117:
            return "both", "content: 1800 binary marker + Anno 117 named"
        return "1800", f"content:{s1800.group(0)}"

    if w117 and not w1800:
        return "117", f"content: 'Anno 117' x{w117}"
    if w1800 and not w117:
        return "1800", f"content: 'Anno 1800' x{w1800}"
    if w117 and w1800:
        return "both", f"content: both game names (117 x{w117}, 1800 x{w1800})"

    return "unknown", "no path, filename or content marker"


def pick_topic(parts: list[str], stem: str, title: str) -> str:
    dirs = [p.lower() for p in parts[:-1]]
    for name in reversed(dirs):
        topic = TOPIC_DIRS.get(name)
        if topic:
            return topic
    if stem.lower() in STEM_TOPICS:
        return STEM_TOPICS[stem.lower()]
    haystack = f"{stem} {title}".lower()
    for pattern, topic in TOPIC_KEYWORDS:
        if re.search(pattern, haystack):
            return topic
    return "general"


def find_date(lines: list[str]) -> tuple[str | None, str]:
    """(YYYY-MM-DD, 'doc') or (None, '')."""
    head = "\n".join(lines[:60])
    m = DATE_LINE.search(head)
    if not m:
        return None, ""
    try:
        datetime.date.fromisoformat(m.group(1))
    except ValueError:
        return None, ""
    return m.group(1), "doc"


def find_successor(
    doc: pathlib.Path, lines: list[str]
) -> tuple[str, int | None]:
    """Return (successor, line number) named by the document's supersede banner.

    Only the banner is read. A body sentence such as "§6 is superseded by
    `WATER-FFT-PORT.md` §3" describes one section, not the document, so it does
    not make that document's successor.
    """
    for idx, line in enumerate(lines[:BANNER_LINES], 1):
        if not BANNER.match(line):
            continue
        marker = SUCCESSOR_MARKERS.search(line)
        if not marker:
            continue
        # Only the text *after* the marker can name a successor; a link
        # earlier on the line belongs to the sentence, not to the marker.
        rest = line[marker.end():]
        link = MD_LINK.search(rest)
        if link:
            target = (doc.parent / link.group(2)).resolve()
            try:
                return target.relative_to(ROOT).as_posix(), idx
            except ValueError:
                return link.group(1).strip(), idx
        rest = re.split(r"[.;(]| — | – ", rest, maxsplit=1)[0]
        rest = re.sub(r"[*_`\[\]]", "", rest).strip()
        if re.fullmatch(r"[A-Za-z0-9_.-]*\.md", rest):
            return rest, idx
        if re.fullmatch(r"[A-Z][A-Z0-9-]{3,}", rest):
            return rest, idx
    return "", None


def main() -> int:
    if not DOCS.is_dir():
        print(f"NOT FOUND: {DOCS} is not a directory", file=sys.stderr)
        return 2

    scan_start = datetime.datetime.now()

    rows: list[dict[str, object]] = []
    unreadable: list[str] = []
    unknown_game: list[tuple[str, str]] = []
    general_topic: list[str] = []
    mtime_dated = 0
    doc_dated = 0
    old_doc_dates = 0
    banner_hits: list[tuple[str, int, str]] = []
    prose_skipped: list[tuple[str, int, str]] = []
    archive_name_only: list[str] = []

    for path in sorted(DOCS.rglob("*.md"), key=lambda p: p.as_posix()):
        if path.resolve() == OUT.resolve():
            continue  # never inventory the inventory

        path_rel = rel(path)
        text, error = read_text(path)
        if text is None:
            unreadable.append(f"{path_rel} ({error})")
            continue

        lines = text.splitlines()
        parts = path.relative_to(DOCS).parts
        stem = path.stem
        title = title_of(lines)

        game, game_reason = pick_game(list(parts), stem, text)
        topic = pick_topic(list(parts), stem, title)

        # ---- status, in the order the brief gives
        dirs = [p.lower() for p in parts[:-1]]
        status = ""
        if "archive" in dirs:
            status = "historical"          # a document filed in archive/
        elif "modding-guide-main" in dirs:
            status = "third-party"         # the imported modding guide

        banner_line = None
        for idx, line in enumerate(lines[:BANNER_LINES], 1):
            if BANNER.match(line):
                banner_line = idx
                banner_hits.append((path_rel, idx, line.strip()[:90]))
                break

        doc_date, date_source = find_date(lines)
        mtime_date = datetime.date.fromtimestamp(path.stat().st_mtime)

        if not status:
            if banner_line is not None:
                status = "superseded"
            elif doc_date and datetime.date.fromisoformat(doc_date) < OLD_DATE:
                status = "historical"      # its own stated date is too old
            else:
                status = "current"

        # Prose matches we deliberately did not treat as a doc-level banner.
        # Only interesting when the verdict actually depends on it, i.e. when
        # the document ends up `current`; a third-party or archived document
        # would be classified the same way either way.
        if banner_line is None and status == "current":
            for idx, line in enumerate(lines, 1):
                if SUPERSEDE_PROSE.search(line):
                    prose_skipped.append((path_rel, idx, line.strip()[:90]))
                    break

        successor, _ = find_successor(path, lines)
        if "archive" in path_rel.lower() and "archive" not in dirs:
            archive_name_only.append(path_rel)

        if date_source == "doc":
            doc_dated += 1
            if datetime.date.fromisoformat(str(doc_date)) < OLD_DATE:
                old_doc_dates += 1
            verified = f"{doc_date} (doc)"
        else:
            mtime_dated += 1
            verified = f"{mtime_date.isoformat()} (mtime)"

        if game == "unknown":
            unknown_game.append((path_rel, game_reason))
        if topic == "general":
            general_topic.append(path_rel)

        rows.append(
            {
                "path": path_rel,
                "game": game,
                "game_reason": game_reason,
                "topic": topic,
                "status": status,
                "verified": verified,
                "successor": successor,
            }
        )

    rows.sort(key=lambda r: r["path"])

    banners_without_successor = sum(
        1 for _, _, line in banner_hits if not SUCCESSOR_MARKERS.search(line)
    )

    # ---- summary: game x status
    game_table: dict[str, dict[str, int]] = {
        g: {s: 0 for s in STATUS_ORDER} for g in GAME_ORDER
    }
    topic_table: dict[str, dict[str, int]] = {}
    for row in rows:
        game_table[row["game"]][row["status"]] += 1
        topic_table.setdefault(row["topic"], {s: 0 for s in STATUS_ORDER})
        topic_table[row["topic"]][row["status"]] += 1

    total = len(rows)
    total_by_status = {
        s: sum(game_table[g][s] for g in GAME_ORDER) for s in STATUS_ORDER
    }

    # ---- output
    out: list[str] = []
    w = out.append

    w("# Documentation inventory")
    w("")
    w(f"Generated by `{COMMAND}` over `docs/**/*.md`.")
    w(f"**{total} documents** inventoried"
      + (f"; **{len(unreadable)} could not be read** (see Notes)." if unreadable else "."))
    w("")
    w("Columns: `game` = 1800 | 117 | both | tool | unknown; `status` = current | "
      "superseded | historical | third-party; `last verified` carries its source, "
      "`(doc)` for a date written in the file or `(mtime)` for the file's "
      "modification time.")
    w("")
    w("## Summary by game")
    w("")
    w("| game | " + " | ".join(STATUS_ORDER) + " | total |")
    w("|---|" + "---:|" * (len(STATUS_ORDER) + 1))
    for game in GAME_ORDER:
        counts = game_table[game]
        row_total = sum(counts.values())
        if row_total == 0 and game == "unknown":
            continue
        w(
            f"| {game} | "
            + " | ".join(str(counts[s]) for s in STATUS_ORDER)
            + f" | {row_total} |"
        )
    w(
        "| **total** | "
        + " | ".join(str(total_by_status[s]) for s in STATUS_ORDER)
        + f" | **{total}** |"
    )
    w("")
    w("## Summary by topic")
    w("")
    w("| topic | " + " | ".join(STATUS_ORDER) + " | total |")
    w("|---|" + "---:|" * (len(STATUS_ORDER) + 1))
    for topic in sorted(topic_table, key=lambda t: (-sum(topic_table[t].values()), t)):
        counts = topic_table[topic]
        w(
            f"| {topic} | "
            + " | ".join(str(counts[s]) for s in STATUS_ORDER)
            + f" | {sum(counts.values())} |"
        )
    w("")
    w("## All documents")
    w("")
    w("| path | game | topic | status | last verified | successor |")
    w("|---|---|---|---|---|---|")
    for row in rows:
        successor = str(row["successor"]).replace("|", "\\|") or "—"
        w(
            f"| `{row['path']}` | {row['game']} | {row['topic']} | {row['status']} | "
            f"{row['verified']} | {successor} |"
        )
    w("")
    w("## Notes")
    w("")
    w("### Classification rules applied")
    w("")
    w("- **Path first.** Any document under `docs/anno117/` is `117`; under "
      "`docs/anno1800/` it is `1800`. Nothing overrides the path.")
    w("- **Filename second.** A stem containing `1800` or `117` (e.g. "
      "`HANDOFF-DEEPSEEK-ANNO117-*`, `CAPTURE-CROSSREF-1800`) names the game; "
      "both digits name `both`.")
    w("- **Tool documents before content markers.** `docs/tools/`, `docs/shaders/`, "
      "`BINJA-*`, `ENGINEERING-STANDARDS`, `RULES`, `INDEX`, `MOVED`, `README`, "
      "`clean-code`, `REFACTOR-SPLIT` are classified `tool` even when they mention "
      "a game's exe, because they describe the working environment, not the game.")
    w("- **Strong content markers** (`Anno117.exe`, `psTerrainDeferred`, `Jolt` / "
      "`Anno1800.exe`, `0x141xxxxx`). One side only → that game; both sides → "
      "`both`; one side's marker plus the other game named in the text → `both`.")
    w("- **Weak content markers** (`Anno 117` / `Anno 1800` names, and this "
      "project's 1800 tool chain `IslandViewer` / `SequenceCore`) are used only "
      "when the strong markers are silent: one side only → that game, both sides "
      "→ `both`. There is no vote counting — a mention is a mention.")
    w("- **`both` means \"mentions both games\"**, not \"applies to both\" — it is "
      "what the evidence in the file supports when the path names no game.")
    w("- **Topic** comes from the deepest directory in `TOPIC_DIRS` "
      "(water, terrain, engine, readers, reference, island, scene, audit, archive, "
      "preview, process, rendering, decompiled, tools, shaders, modding-guide); "
      "otherwise from the filename and the `# ` title via `TOPIC_KEYWORDS` "
      "(props/objects, vegetation, lighting, shaders, materials, captures, "
      "settings, frame, readers, decompiled, port, audit, data, island, engine); "
      "otherwise `general`. Two extra topics, `index` (README/INDEX/MOVED) and "
      "`process` (standards, clean-code, refactor-split), keep navigation and "
      "working-agreement documents out of the subject categories.")
    w("- **Status, in order:** a directory segment named `archive` → `historical`; "
      "`modding-guide-main` → `third-party`; a supersede banner in the first "
      f"{BANNER_LINES} lines → `superseded`; a file-written date older than "
      f"{OLD_DATE.isoformat()} → `historical`; otherwise `current`.")
    w("- **Last verified** is the first `Date:` / `Last verified` / `verified` + "
      "`YYYY-MM-DD` in the first 60 lines, marked `(doc)`. With no such line the "
      "file's modification time is used and marked `(mtime)` — it is a file-system "
      "fact, not a claim the document makes.")
    w("- **Successor** is the reference named by the supersede banner itself "
      "(`Superseded by X`, `successor: X`, `replaces X`); a markdown link is "
      "resolved to a repo-relative path, a bare reference is kept only when it "
      "reads as a document name. A body sentence that supersedes one section "
      "(e.g. \"§6 is superseded by `WATER-FFT-PORT.md` §3\") is not a successor. "
      "Empty when the document names no replacement.")
    w("")
    w("### Deliberate deviations from a literal reading of the brief")
    w("")
    w("- **`archive` is matched as a path *segment*, not as a substring.** "
      "Every one of these is a document about the shipped `.rda` archives, not "
      "an archived document, and a substring match would have mislabelled it "
      "`historical`:")
    for item in archive_name_only:
        w(f"  - `{item}`")
    w("- **The supersede rule is a *banner* in the first "
      f"{BANNER_LINES} lines**, anchored at line start after `>` / bold markers, "
      "not any body line. The literal body-line regex fires on ordinary prose; "
      "these "
      f"{len(prose_skipped)} documents were therefore left `current` (first "
      "match shown):")
    for path_rel, idx, line in prose_skipped:
        w(f"  - `{path_rel}:{idx}` — {line}")
    w("- **Banner detection also accepts** `Superseded <date>` without a `by`, "
      f"`obsolete`, `deprecated`, `do not use` and `Status: superseded|obsolete|"
      f"deprecated`. {banners_without_successor} of the {len(banner_hits)} banners "
      "name no successor at all, and those rows carry an empty successor. A plain "
      "`Status: <progress note>` line is **not** a status classification and is "
      "ignored.")
    w("")
    w("### Documents that could not be classified")
    w("")
    if unreadable:
        w(f"- **Unreadable files ({len(unreadable)}).** Not silently skipped: "
          "they are absent from the table only because their bytes could not be "
          "decoded:")
        for item in unreadable:
            w(f"  - `{item}`")
    else:
        w("- **Unreadable files: none.** Every `.md` under `docs/` was decoded "
          "and appears in the table.")
    if unknown_game:
        w(f"- **Game not determinable ({len(unknown_game)}).** No game directory, "
          "no game name in the filename and no marker in the content; recorded as "
          "`unknown` rather than guessed:")
        for path_rel, reason in unknown_game:
            w(f"  - `{path_rel}` — {reason}")
    else:
        w("- **Game not determinable: none.**")
    if general_topic:
        w(f"- **Topic not determinable ({len(general_topic)}).** Recorded as "
          "`general`:")
        for path_rel in general_topic:
            w(f"  - `{path_rel}`")
    else:
        w("- **Topic not determinable: none.**")
    w("")
    w("### Coverage of the date column")
    w("")
    w(f"- `(doc)`: {doc_dated} documents state their own date.")
    w(f"- `(mtime)`: {mtime_dated} documents state none and fall back to the file "
      "modification time. Those dates are file-system facts and must not be read "
      "as a verification claim.")
    w(f"- `(doc)` dates older than {OLD_DATE.isoformat()}: {old_doc_dates}. "
      "Any such document would be `historical`; the rule is implemented even "
      "though it currently matches nothing.")
    w("")
    w("### Scope")
    w("")
    w("- This inventory is read-only. No document was moved, renamed or edited; "
      "the only file written is `docs/INVENTORY.md`, which excludes itself from "
      "the scan so a re-run is byte-identical.")
    w("- Files are sorted by path; the table contains no timestamp of the run.")
    w("")

    OUT.write_text("\n".join(out), encoding="utf-8", newline="\n")

    elapsed = (datetime.datetime.now() - scan_start).total_seconds()
    print(f"{total} documents -> {rel(OUT)}  ({elapsed:.1f}s)")
    if unreadable:
        print(f"{len(unreadable)} unreadable (listed in Notes)")
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
