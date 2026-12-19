---
status: archived
category: repository
superseded_by:
  - 2026-12-19-documentation-docusaurus-site.en.md
---
# Documentation boundaries and Starlight-ready layout

English | [中文](2026-12-19-documentation-boundaries-and-starlight-layout.zh.md)

## Status and scope

This Note partially supersedes [repository initialization](2026-11-15-repository-initialization.en.md) for the `docs/` bilingual file layout and the boundary between `.agents/notes/` and `docs/`. All other repository initialization rules—including flat `.zh.md` / `.en.md` pairing in `.agents/notes/`, the `docs/api/` generated English exception, 1 MiB file limits, and Markdown link/lint rules—remain unchanged.

## Separation of duties between Agent Notes and `docs/`

`.agents/notes/` and `docs/` serve distinct audiences and stay mutually isolated without conflicting:

| Area | Audience and purpose | Evolution and isolation rules |
| --- | --- | --- |
| `.agents/notes/` | Coding agents and core maintainers. Preserves project evolution, trade-offs, and constraints in a lightweight coverage graph so reading the active Notes alone explains how the project reached its current state without digging through Git history. | Lifecycle-governed (`proposed`, `implemented`, `superseded`, `archived`, `rejected`) with frozen bodies. Agents never read `docs/` as architectural or historical authority. |
| `docs/` (handwritten) | End-users and external plugin developers. Explains public interfaces, contracts, and conventions cleanly while hiding complex internal host mechanisms and historical alternatives. | Evolves in place alongside same-version code; never uses versioned directory trees. Must contain zero links to `.agents/*` or `AGENTS.md`. |
| `docs/api/` (generated) | Developers inspecting exact HTTP/JSON endpoints and Proto schemas. | Generated exclusively from `.proto` via `mise -E development run generate:api`; exempt from bilingual pairing. |
| `examples/` | Runnable reference plugins paired with `docs/` walkthroughs (for example `LazyTuiHub.Plugin.Examples.DailyJournal`). | Compiled with public SDK contracts only (no `InternalsVisibleTo`), linted and tested in CI, and excluded from production `<BundledPlugin>` releases. |

When public plugin APIs, CLI flags, configuration keys, or HTTP/Web contracts change, update `docs/` in the same workstream so it stays faithful to the current commit without duplicating internal implementation details.

## Starlight-ready `docs/` layout and bilingual linting

Handwritten documentation under `docs/` uses plain GitHub Flavored Markdown structured for both direct repository browsing and future Astro Starlight deployment to GitHub Pages (no documentation site generator dependency is installed until site publishing begins):

- **Mirrored locale directories**: Handwritten guides live under symmetric `docs/zh/` and `docs/en/` trees with plain `.md` filenames (`docs/zh/plugins/quickstart.md` paired with `docs/en/plugins/quickstart.md`), keeping relative Markdown links identical in GitHub browsing and Starlight routing without `.zh.md` / `.en.md` URL suffixes.
- **Repository gateway**: `docs/README.md` provides a concise bilingual entry point for GitHub folder browsing and is exempted in [.remarkrc.json](../../.remarkrc.json) alongside `/docs/api/`.
- **Semantic slugs without numeric prefixes**: Use stable kebab-case filenames (`quickstart.md`, `storage-and-spaces.md`, `web-ui.md`) rather than `01-`/`02-` prefixes so reordering or inserting topics never renames files or breaks links. Reading order lives in `index.md` guides and future Starlight `sidebar` configuration.
- **Starlight frontmatter and headings**: Every page under `docs/{zh,en}/` carries minimal YAML frontmatter (`title` and `description`) and begins body sections at `##` (`h2`), avoiding duplicate `<h1>` headings when Starlight renders `title` as the top-level heading.
- **Automated parity enforcement**: [.agents/scripts/remark-bilingual-structure.mjs](../scripts/remark-bilingual-structure.mjs) enforces 1:1 file presence, heading hierarchy parity, and fenced code-block language counts across `pairedTrees: [["docs/zh", "docs/en"]]`, while rejecting accidental `.zh.md`/`.en.md` suffixes inside paired locale trees.
