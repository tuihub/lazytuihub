---
title: Introduction to Plugins
description: Understand the role of plugins in LazyTuiHub, choose the right archetype, and locate runnable reference code.
sidebar_position: 1
---

The LazyTuiHub host keeps only a thin identity, authorization, and execution kernel. Reading, games, gallery, audio, calendar, and third-party platform integrations all ship as plugins. To a developer, a plugin is a standard .NET 10 class library (optionally embedding a frontend bundle); the host handles data-space isolation, route auth, asset serving, and lossless enable/disable.

## Choosing a Plugin Archetype

Match your plugin scope to the minimum surface you actually need:

| Archetype | When to Choose | Starting Point |
| --- | --- | --- |
| **Standalone Full-Stack** | Build a new personal domain (journal, bookmarks, ledger) with its own tables, endpoints, and sidebar UI | [Create & Run a Plugin](./building-plugins/create-a-plugin.md) → [Web Frontend Integration](./building-plugins/frontend.md) |
| **Headless Automation** | Scheduled sync, external API pipelines, multi-node failover, or CLI automation without UI | [Create & Run a Plugin](./building-plugins/create-a-plugin.md) → [Workflows & Background Tasks](./core-services/workflows-and-tasks.md) |
| **Domain Extension** | Add a metadata catalog, account sync, or local scanner to `Games`, `Gallery`, or `Audio` | [Extending Domain Libraries](./extending/domain-providers.md) |
| **Auth / Permission SPI** | Integrate external SSO, reverse-proxy trust headers, or custom authorization policies | [Extending Auth & Permissions](./extending/auth-and-permissions.md) |

## Runnable References

These docs focus on contracts and design trade-offs rather than narrating source code line by line. For complete working projects, inspect the repository directly:

- **End-to-end third-party example**: `examples/LazyTuiHub.Plugin.Examples.DailyJournal` (with `tests/LazyTuiHub.Tests/Plugins/DailyJournalExampleTests.cs`)—built strictly on public SDK contracts, combining SQLite, peer plugin APIs, an OpenRouter workflow, a scheduled task, and a zero-dependency Vanilla TypeScript UI.
- **Official domain extensions**: `Vndb`, `Danbooru`, and `MusicBrainz` for single-domain catalogs; `Steam`, `Gog`, and `Bangumi` for multi-domain extensions across Games, Gallery, and Audio.
- **Official domain modules**: `Rss` and `Articles` for scheduled ingestion; `Calendar` for the read-only plugin ledger.
