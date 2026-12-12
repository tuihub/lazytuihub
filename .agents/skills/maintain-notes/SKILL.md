---
name: maintain-notes
description: Create, edit, review, reject, partially supersede, or fully archive this repository's decision Notes while preserving frozen content and checking semantic coverage.
---

# Maintain decision Notes

Use this skill for decisions recorded in `.agents/notes/`. Ordinary document editing and generic frontmatter filtering do not require the Note lifecycle.

## Authority and layout

Read the [metadata schema](../../schemas/note-metadata.yaml), relevant existing Notes, and the current code, configuration, or tests establishing the decision's facts. The schema is the single authority for metadata fields, values, and reference-array bounds; do not duplicate it into another template. Add a category to its enum only when a real decision needs it.

Keep Notes flat as `YYYY-MM-DD-topic.zh.md` and `.en.md` pairs using the first-proposed date. Do not create an index, sidecar snapshot, or per-change log. Preserve bilingual heading and code-block structure without imposing cross-language metadata equality.

## Lifecycle and frozen content

Create new Notes as `proposed` (no separate commit for the proposed stage is required). Valid transitions:

```text
new -> proposed
proposed -> implemented | rejected
implemented -> superseded | archived
superseded -> archived
```

No state returns to `proposed`. Enforce these editing boundaries:

| Current state | Allowed changes |
| --- | --- |
| `proposed` | Edit content and metadata; move to `implemented` or `rejected` when justified. |
| `implemented` | Leave unchanged, or move to `superseded` or `archived` by editing only `status` and `superseded_by`. |
| `superseded` | Maintain `superseded_by` or move to `archived`; preserve body and all other metadata. |
| `rejected` or `archived` | Leave the entire file unchanged, including reference order. |

`superseded` means partially covered; `archived` means fully covered. Keep `superseded_by` as an array of 1–12 Note filenames in `.agents/notes/`, finalized on archive. Never edit a frozen body to make a check pass.

Graph rules: multiple and shared targets, cross-language targets, and non-monotonic dates are valid; self-references, missing targets, and cycles are invalid. For a `superseded` source, each direct target must be `implemented` or `archived` (never `superseded`). For an `archived` source, each direct target may be `implemented`, `superseded`, or `archived`. Restrictions apply per direct edge without propagating through archived successors (e.g., `A superseded -> B archived -> C superseded -> D implemented` is valid).

## Semantic coverage and historical links

- **Before implementing**: Confirm maturity and match against actual code; separate implemented behavior, prerequisites, exceptions, and open goals.
- **Before rejecting**: Record the genuine reason while still `proposed`; once rejected, the body freezes.
- **Before partial supersession**: Verify which claims the targets implement and confirm uncovered claims in the old Note stay accurate. Follow archived targets to their effective successors.
- **Before archiving**: Confirm the referenced Notes **collectively cover every fact, decision, constraint, exception, and described behavior in the whole body**, including coverage inherited from older archived ancestors. Valid metadata alone does not prove semantic coverage.
- **Correcting frozen inaccuracy**: Never rewrite a frozen body or Git history; create a successor Note and apply the proper transition.
- **Historical source links**: Frozen `archived` and `rejected` Notes may keep relative links to removed non-Note, non-image files outside `.agents/notes/` (`remark-note-links.mjs` treats only those as historical). Links to `.agents/notes/*`, images, existing targets/anchors, and all links in `proposed`, `implemented`, and `superseded` Notes remain strictly validated. Link fixed Git revisions in complete successors when readers need withdrawn code.

## Query and verify

```sh
mise run notes --where status=implemented --json
mise run check:markdown
mise run check:notes
```

`check:markdown` validates schema, filenames, reference graph (`remark-note-metadata.mjs`), bilingual structure (`remark-bilingual-structure.mjs`), and links (`remark-note-links.mjs`). `check:notes` (`check-note-history.mjs`) compares working-tree Notes against `HEAD` (or `--base <commit>` explicitly; never hide violations by shifting the baseline). Automated checks verify syntax, graph rules, and frozen-content immutability, not implementation maturity or semantic completeness. Do not automatically commit Notes.
