# Semantic icons

English | [中文](README.zh.md)

`SymbolIcon` selects `UniversalIcon.<UniversalSymbol>` from the installed design dictionary. Its foreground follows its container; Regular, Inline and Large select the dictionary's size resources. The view box stays fixed when the displayed size changes, preserving the artwork's internal spacing. Icons are decorative by default; the containing action or navigation item owns its accessible name and tooltip. Use Avalonia's `PathIcon` for a caller-owned geometry.

The dictionaries contain every semantic icon required by the UI PRD. Comments beside each geometry identify the source glyph. Existing `ActionIcon*`, search, dismiss and chevron keys remain aliases while existing framework consumers move to `SymbolIcon`.

| Design | Artwork source | View box | Regular / Inline / Large | License |
| - | - | - | - | - |
| Fluent | Microsoft Fluent UI System Icons, Regular 20, from the installed `@fluentui/react-icons` 2.0.346 package | 20 | 20 / 16 / 32 DIP | [MIT](Fluent-LICENSE.txt) |
| MacOS | Flutter Cupertino Icons 1.0.9, extracted from its official font and centered without changing outline proportions | 18 | 18 / 16 / 32 DIP | [MIT](Cupertino-LICENSE.txt) |
| Material | Google Material Symbols Outlined, optical size 24, weight 400, fill 0, grade 0 | 24 | 24 / 18 / 40 DIP | [Apache 2.0](Material-LICENSE.txt) |

Cupertino supplies Apple-style artwork rather than Apple's SF Symbols assets. Its `Unlink`, `FolderSearch`, `CloudSync` and `CloudOff` symbols combine original Cupertino outlines, with a smaller source glyph as a badge. `RssFeed`, `Storage` and `Terminal` use Cupertino's radiowave, tray and code glyphs. Material `FolderSearch` combines Google's folder and search outlines. These mappings preserve each source's drawing language without distributing proprietary symbols or substituting text characters.

Upstream sources: [Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons), [Cupertino Icons](https://github.com/flutter/cupertino_icons), and [Material Symbols](https://github.com/google/material-design-icons/tree/10ecc14790612ca8fd164e3f4ffe9c16fc50d5b7/symbols/web). Google SVG paths are transformed from their source view box into the 24 DIP canvas; Cupertino font coordinates are scaled and flipped into the 18 DIP canvas. Filled paths keep their source winding rule.
