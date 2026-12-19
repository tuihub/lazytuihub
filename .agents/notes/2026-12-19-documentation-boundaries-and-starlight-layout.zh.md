---
status: archived
category: repository
superseded_by:
  - 2026-12-19-documentation-docusaurus-site.zh.md
---
# 文档职责边界与 Starlight 兼容目录约定

[English](2026-12-19-documentation-boundaries-and-starlight-layout.en.md) | 中文

## 状态与范围

本 Note 部分接续[仓库初始化约定](2026-11-15-repository-initialization.zh.md)，更新 `docs/` 的双语目录排布以及 `.agents/notes/` 与 `docs/` 的职责边界。其余仓库初始化约定（包括 `.agents/notes/` 内的平铺 `.zh.md` / `.en.md` 配对、`docs/api/` 生成英文参考豁免、1 MiB 文件上限以及 Markdown 链接与静态检查规则）保持不变。

## Agent Notes 与 `docs/` 的隔离边界

`.agents/notes/` 与 `docs/` 面向不同读者，互相隔离但不冲突：

| 区域 | 服务对象与目标 | 演进方式与隔离纪律 |
| --- | --- | --- |
| `.agents/notes/` | 编码代理与核心维护者。以更轻量的方式保留项目演进历史与设计取舍，使 Agent 仅依靠最新有效 Notes 即可掌握迭代至今的脉络，无需在 Git 历史中翻查原因。 | 遵循状态机与冻结正文约束（`proposed`、`implemented`、`superseded`、`archived`、`rejected`）。Agent 绝不把 `docs/` 作为架构历史或内部设计依据。 |
| `docs/`（手写） | 最终用户与外部插件开发者。隐去复杂的内部机制与历史方案，面向公开抽象层清晰介绍接口、约定与用法。 | 随代码就地同步迭代，忠于同版本代码，不按版本号建目录树。严禁出现指向 `.agents/*` 或 `AGENTS.md` 的链接。 |
| `docs/api/`（生成） | 查询具体 HTTP/JSON 端点与 Proto 模型的开发者。 | 仅由 `mise -E development run generate:api` 从 `.proto` 派生，豁免双语配对。 |
| `examples/` | 与 `docs/` 指南配套的可运行参考示例插件（如 `LazyTuiHub.Plugin.Examples.DailyJournal`）。 | 仅面向公开 SDK 契约编译（无 `InternalsVisibleTo`），纳入 CI 静态检查与集成测试，不打入生产 `<BundledPlugin>` 发布包。 |

当公开插件接口、CLI 选项、配置项或 HTTP／Web 契约变化时，同步更新 `docs/` 使其忠于当前代码，同时避免把内部实现细节写入对外文档。

## 兼容 Starlight 的 `docs/` 排布与双语校验

`docs/` 下的手写文档当前保持纯 GFM Markdown，暂不引入文档站构建依赖，但目录与正文规范直接对齐未来基于 Astro Starlight 发布 GitHub Pages 的需求：

- **对称语言目录**：手写指南按 `docs/zh/` 与 `docs/en/` 镜像存放并使用普通 `.md` 文件名（如 `docs/zh/plugins/quickstart.md` 对应 `docs/en/plugins/quickstart.md`），使相对路径链接在 GitHub 代码库阅读与未来 Starlight 站点路由中原生一致，不带 `.zh.md` / `.en.md` 后缀。
- **代码库入口页**：`docs/README.md` 作为 GitHub 目录浏览的轻量双语分流页，在 [.remarkrc.json](../../.remarkrc.json) 中与 `/docs/api/` 一同豁免双语配对。
- **无序号语义文件名**：全部页面采用稳定的 kebab-case 语义名（如 `quickstart.md`、`storage-and-spaces.md`、`web-ui.md`），不在文件名上编序号，避免调整顺序时改名或破坏链接；阅读顺序由 `index.md` 导览与未来 Starlight `sidebar` 配置承载。
- **Starlight 元数据与标题层级**：`docs/{zh,en}/` 内每篇文档均使用最小 YAML frontmatter（`title` 与 `description`），正文小节从 `##`（`h2`）开始，避免 Starlight 自动将 `title` 渲染为 `<h1>` 时出现重复一级标题。
- **自动化结构校验**：[.agents/scripts/remark-bilingual-structure.mjs](../scripts/remark-bilingual-structure.mjs) 通过 `pairedTrees: [["docs/zh", "docs/en"]]` 校验两侧文件 1:1 存在、标题层级顺序及代码块语言数量一致，并拒绝在语言子目录内混用 `.zh.md` / `.en.md` 后缀。
