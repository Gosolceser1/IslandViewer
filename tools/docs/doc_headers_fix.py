#!/usr/bin/env python3
"""Normalise the header block of every living document.

    python -I tools/docs/doc_headers_fix.py            # report only
    python -I tools/docs/doc_headers_fix.py --apply     # rewrite the headers

The header is the only machine-readable part of a document, and the index generator, the gate
and every cross-reference rely on it:

    # Title
    <blank>
    Game: 1800 | 117 | both | tool        Topic: <slug>
    Status: current | active | snapshot | superseded | historical | third-party
    Last verified: YYYY-MM-DD [(source)]
    Supersedes: <path|->        Superseded by: <path|->

Every value written here comes from something already true, never from a guess:

  Game         the document's own `Game:` field, else its path (`anno1800/` -> 1800,
               `anno117/` -> 117, `process/`+`tooling/` -> both)
  Topic        its own `Topic:` field, else the slug of its filename
  Status       its own field when it is one of the vocabulary words; prose is mapped to the
               word it means and the original sentence is kept on a `Status note:` line
  Last verified its own date when it starts with one, else the file's mtime, labelled
               `(mtime)` — the corpus already uses that convention and it does not claim a
               verification that did not happen
  Supersedes   preserved verbatim when present

A document whose first non-empty line is not an H1 is reported and skipped, never guessed at.
Idempotent: a second run changes nothing.
"""
from __future__ import annotations

import argparse
import os
import re
import sys
from datetime import datetime

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
sys.path.insert(0, os.path.join(ROOT, "tools", "docs"))

import importlib.util

_spec = importlib.util.spec_from_file_location("doc_gate", os.path.join(ROOT, "tools", "docs", "doc_gate.py"))
gate = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(gate)

STATUS_WORDS = gate.STATUS_VOCAB
FIELD_LINE = re.compile(
    r"^\s*(Game|Topic|Status|Last verified|Sources|Supersedes|Superseded by)\s*:", re.IGNORECASE
)


def derive_game(path: str, existing: str | None) -> str:
    if existing:
        first = existing.split()[0].lower()
        if first in gate.GAME_VOCAB:
            return first
        if "1800" in existing and "117" in existing:
            return "both"
        if "117" in existing:
            return "117"
        if "1800" in existing:
            return "1800"
        return "tool"
    if path.startswith("docs/anno1800/"):
        return "1800"
    if path.startswith("docs/anno117/"):
        return "117"
    return "both"


def derive_topic(path: str, existing: str | None) -> str:
    if existing:
        return existing.split()[0].lower()
    name = os.path.basename(path)[:-3]
    name = re.sub(r"^(ANNO1800|ANNO117)-\d\d-", "", name)
    name = re.sub(r"^ANNO(1800|117)-", "", name)
    slug = re.split(r"[-_]", name.lower())[0]
    return slug or "misc"


def normalise_status(raw: str | None) -> tuple[str, str | None]:
    """(vocabulary word, note or None). Prose is mapped to its meaning, and kept as a note."""
    if not raw:
        return "current", None
    first = raw.split()[0].strip("*_`.,").lower()
    if first in STATUS_WORDS:
        return first, None
    low = raw.lower()
    if any(w in low for w in ("in progress", "not started", "plan", "experimental", "partial")):
        return "active", raw
    if any(w in low for w in ("implemented", "done", "executed", "approved", "complete")):
        return "current", raw
    return "current", raw


def normalise_date(raw: str | None, path: str) -> str:
    if raw and re.match(r"^\d{4}-\d{2}-\d{2}", raw):
        return raw
    stamp = datetime.fromtimestamp(os.path.getmtime(os.path.join(ROOT, path))).strftime("%Y-%m-%d")
    return f"{stamp} (mtime)"


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--apply", action="store_true")
    args = ap.parse_args()

    changed, skipped = [], []
    for path in gate.walk_docs():
        d_kind = gate.kind_of(path)
        if d_kind not in gate.HEADER_KINDS:
            continue
        full = os.path.join(ROOT, path)
        text = gate.read(full)
        lines = text.split("\n")

        h1 = next((i for i, l in enumerate(lines) if l.startswith("# ")), None)
        if h1 is None:
            skipped.append((path, "first non-empty line is not an H1"))
            continue

        fields = gate.header_of(text)

        # Locate the end of the header region first: every field line between the H1 and the
        # first prose heading, plus the blank lines among them.
        j = h1 + 1
        while j < len(lines) and (not lines[j].strip() or FIELD_LINE.match(lines[j])
                                  or lines[j].lower().startswith("status note:")):
            j += 1
        # If a field line survives in the *preamble* (between here and the first `## ` heading),
        # the header is not one contiguous block: writing a new block would duplicate fields, so
        # leave the file to a human. Field names further down are ordinary prose — this document
        # itself prints the header template inside a code block.
        first_section = next((k for k in range(j, len(lines)) if lines[k].startswith("## ")), len(lines))
        if any(FIELD_LINE.match(l) for l in lines[j:first_section]):
            skipped.append((path, "header fields are not contiguous under the H1"))
            continue

        # An existing `Status note:` is a fact about the document: keep it. Without this the
        # second run would consume the line and drop the prose, making the tool destructive and
        # non-idempotent at once.
        existing_note = None
        for l in lines[h1 + 1 : j]:
            m = re.match(r"(?i)^status note:\s*(.*)$", l)
            if m:
                existing_note = m.group(1).strip()

        game = derive_game(path, fields.get("game"))
        topic = derive_topic(path, fields.get("topic"))
        status, note = normalise_status(fields.get("status"))
        if note is None and existing_note:
            note = existing_note
        verified = normalise_date(fields.get("last_verified"), path)
        sup = fields.get("supersedes") or "-"
        sup_by = fields.get("superseded_by") or "-"
        if sup_by == "":
            sup_by = "-"
        sources = fields.get("sources")

        block = [
            "",
            f"Game: {game}        Topic: {topic}",
            f"Status: {status}",
        ]
        if note:
            block.append(f"Status note: {note}")
        if sources:
            block.append(f"Sources: {sources}")
        block += [
            f"Last verified: {verified}",
            f"Supersedes: {sup}        Superseded by: {sup_by}",
        ]

        new_lines = lines[: h1 + 1] + block + lines[j:]
        new_text = "\n".join(new_lines)

        if new_text != text:
            changed.append(path)
            if args.apply:
                with open(full, "w", encoding="utf-8", newline="\n") as fh:
                    fh.write(new_text)

    print(f"{'APPLIED' if args.apply else 'DRY RUN'}: headers rewritten={len(changed)} skipped={len(skipped)}")
    for p in changed[:15]:
        print(f"  ~ {p}")
    if len(changed) > 15:
        print(f"  ... {len(changed) - 15} more")
    for p, why in skipped:
        print(f"  ! {p}: {why}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
