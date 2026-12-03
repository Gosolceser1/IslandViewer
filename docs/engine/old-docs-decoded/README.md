# Old-docs decodings — consolidated extraction

Every technical decoding found in the archived Anno 1800 / Anno 117 documents, one row per fact,
extracted document-by-document and deduplicated. Rules, plans, TODOs, status notes and prose were
dropped on purpose: this table holds decodings only.

## Files

| file | contents |
|---|---|
| `MASTER.tsv` | all 524 rows, sorted area → topic → source |
| `MASTER.jsonl` | the same 524 rows as JSON Lines |
| `<area>.tsv` | one table per area |
| `TOPICS.tsv` | area, topic, row count |
| `QA.tsv` | per-chunk parse results (rows kept / rejected) |

## Columns

| column | meaning |
|---|---|
| `area` | subsystem the decoding belongs to |
| `topic` | structure, function or feature the row is about |
| `fact` | the decoded fact, self-contained |
| `evidence` | addresses / instructions / offsets that establish it |
| `confidence` | PROVEN (instruction, bytes or measurement shown), MEASURED (live capture), INFERRED (reasoned) |
| `source` | document path (relative to the corpus root) and line |

## Provenance

- Corpus: a byte-identical copy of `C:/Users/vadim/Downloads/docs/docs` (Markdown only), kept at
  `work/extract/source/`; sizes and SHA-256 for every file: `work/extract/source-manifest.tsv`.
- Corpus read: 755 Markdown files, 13.6 MB, in 50 chunks of at most 320 KB.
- One reader agent per chunk read its documents in full and wrote `work/extract/rows/chunk-NN.jsonl`;
  `work/extract/merge_extract.py` folds exact duplicates (normalised `fact`) and prefers the
  non-superseded document when the same decoding appears in both.
- Rows: 524 (INFERRED 4, MEASURED 37, PROVEN 483);
  524 rows carry explicit evidence, 0 duplicate rows were folded.

## Reading a row

`source` points into the corpus copy and `evidence` carries the raw proof the document itself gives
(addresses, instructions, offsets, values). A row with empty `evidence` is a value the document states
without instruction-level proof: treat it as INFERRED.