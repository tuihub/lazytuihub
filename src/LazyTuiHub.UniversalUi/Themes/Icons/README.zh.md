# 语义图标

[English](README.en.md) | 中文

`SymbolIcon` 从当前设计字典读取 `UniversalIcon.<UniversalSymbol>`。前景色跟随所在容器，Regular、Inline、Large 使用字典中的尺寸资源。显示尺寸变化时，绘制坐标系保持不变，保留原图内部留白。图标默认只作装饰；动作或导航项负责无障碍名称和提示。调用方自行提供矢量图时，直接使用 Avalonia `PathIcon`。

三个字典均覆盖 UI PRD 要求的全部语义图标。各段矢量旁的注释标明上游图形名称。现有框架组件迁入 `SymbolIcon` 期间，保留 `ActionIcon*`、搜索、清除与箭头资源的别名。

| 设计 | 图形来源 | 坐标系 | Regular / Inline / Large | 授权 |
| - | - | - | - | - |
| Fluent | Microsoft Fluent UI System Icons Regular 20，取自已安装的 `@fluentui/react-icons` 2.0.346 包 | 20 | 20 / 16 / 32 DIP | [MIT](Fluent-LICENSE.txt) |
| MacOS | Flutter Cupertino Icons 1.0.9，从官方字体提取，等比缩放并居中 | 18 | 18 / 16 / 32 DIP | [MIT](Cupertino-LICENSE.txt) |
| Material | Google Material Symbols Outlined，光学尺寸 24、字重 400、无填充、grade 0 | 24 | 24 / 18 / 40 DIP | [Apache 2.0](Material-LICENSE.txt) |

Cupertino 提供 Apple 风格图形，不使用 Apple 的 SF Symbols 资产。`Unlink`、`FolderSearch`、`CloudSync`、`CloudOff` 组合原版 Cupertino 轮廓，以缩小的原版图形作角标；`RssFeed`、`Storage`、`Terminal` 分别使用其无线电波、托盘、代码图形。Material `FolderSearch` 组合 Google 的文件夹与搜索轮廓。这些映射保留上游的绘制风格，不分发专有图形，也不使用文本字符替代图标。

上游来源：[Fluent UI System Icons](https://github.com/microsoft/fluentui-system-icons)、[Cupertino Icons](https://github.com/flutter/cupertino_icons)、[Material Symbols](https://github.com/google/material-design-icons/tree/10ecc14790612ca8fd164e3f4ffe9c16fc50d5b7/symbols/web)。Google SVG 路径从原始坐标转换到 24 DIP 画布；Cupertino 字体坐标缩放并翻转到 18 DIP 画布。实心路径保留原有绕向规则。
