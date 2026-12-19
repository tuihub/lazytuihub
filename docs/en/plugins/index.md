---
title: Plugin Developer Guide
description: A step-by-step tutorial for building your first LazyTuiHub plugin, plus on-demand guides for domain extensions and advanced contracts.
---

A LazyTuiHub plugin is a standard .NET 10 class library (with an optional frontend bundle). You register your features during startup, and the host takes care of account and data-space isolation, route authentication, static asset serving, and lossless enable/disable.

## Step-by-Step Tutorial: Build "Daily Journal"

If you are new to LazyTuiHub plugins, follow these five short steps to build a working **Daily Journal** plugin from ~25 lines of C#. Along the way it will save entries to SQLite, pull today's schedule and articles from official plugins, summarize them with OpenRouter on a daily schedule, and render a Web UI in the sidebar.

The complete runnable project lives at `examples/LazyTuiHub.Plugin.Examples.DailyJournal/`; each step below grows toward that finished code:

1. **[Step 1: Your First Plugin](./quickstart.md)**: Create a minimal `.csproj` and entry class, expose one CLI command and one HTTP route, and load it locally.
2. **[Step 2: Saving Journal Data](./storage-and-spaces.md)**: Add SQLite migrations and transactional reads/writes isolated per data space, plus Markdown exports and cleanup hooks.
3. **[Step 3: Collecting Activity Across Plugins](./peer-plugins.md)**: Optionally read today's events and articles from `Calendar` and `Articles`, and write a daily milestone back to `Calendar`.
4. **[Step 4: OpenRouter Summarization & Daily Schedule](./workflows.md)**: Store an API key safely, call OpenRouter through a 3-stage workflow (with a keyless fallback), and schedule automatic daily runs.
5. **[Step 5: Adding a Web Page & Global Search](./web-ui.md)**: Mount a zero-dependency Vanilla TypeScript page in the sidebar with live theme/locale updates, cross-plugin jumps, and `Cmd/Ctrl+K` search.

## On-Demand Guides & Contract Reference

Not every plugin needs its own database or UI. Once you finish Step 1, jump directly to these focused guides whenever you need them:

- **[Extending Domain Libraries & Auth SPIs](./extensions.md)**: Add platform probes, metadata catalogs, or account sync to Games, Gallery, or Audio—or plug custom SSO authentication and authorization policies into the host.
- **[Core Contracts & Advanced Reference](./reference.md)**: Look up four-quadrant URLs, process modes, remote CLI clients, fine-grained collection read scopes, idempotency receipts, signed `?ticket=` media URLs, and the full `PluginMountContext` dictionary.
