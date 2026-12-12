# Web UI 验证指南

[English](desktop-ui-review.en.md) | 中文

在消费者使用的抽象层验证各项 Web 能力：插件产物必须干净遵守原生 DOM `mount(container, context)` 契约，交付的工作区流程必须让用户在真实浏览器与输入法环境中完成业务任务。[框架可用性](../../.agents/notes/2026-12-07-framework-usability.zh.md) · [MVP Web 前端](../../.agents/notes/2026-12-11-mvp-web-frontend.zh.md)

## 自动化验证

```sh
mise run check:web
mise run build
mise run test
mise run check
```

自动化检查覆盖：

- **静态检查、格式化、类型与打包（`check:web`）**：Biome 校验 `.agents/web`、`src/LazyTuiHub.Web/web/src` 与 `plugins/*/web/src`；`tsc --noEmit` 对照 `.agents/web/plugin-contract.d.ts` 校验全部 TypeScript 源码；`build:web` 生成 `src/LazyTuiHub.Web/web/dist/` 及各插件的 `web/dist/{index.js,style.css}`。
- **产物洁净度**：确认宿主与插件输出均不含 `@font-face` 或 `use.typekit.net` 引用，各插件 `dist/index.js` 不含未解析的裸模块导入且可作为独立 ESM 干净导出 `{ mount }`。
- **宿主嵌入与 HTTP 契约（`test`）**：`tests/LazyTuiHub.Tests/Web/` 验证内嵌宿主外壳托管、仅限已激活插件的 `/plugins/{pluginId}/ui/*` 访问（停用返回 `404`）、强 ETag／304 协商、工作节点模式排除 Web UI、`Access:Enabled=true` 下的 HTTPS 与 Bearer 鉴权、`/api/web/*` 控制面接口以及 `/api/plugins/lazytuihub.plugin.tuihub.games/*` 业务流程。

自动化通过只证明构建、类型与 API 契约一致，不代表真实浏览器布局、中文输入法组合或读屏体验已经验收。

## 真实浏览器产品流程

通过 `mise run run`（或启用 `Access:Enabled=true` 的 HTTPS 宿主）启动工作区，在真实浏览器打开开发者工具并逐项核对：

- **认证、主题与外壳**：核对本地单账户直连与 `Access:Enabled=true` HTTPS 登录（`/api/web/status` -> `POST /v1/sessions:authenticateUser`）、账户头切换、会话过期恢复、退出登录（`POST /v1/sessions:revokeSession`）、实时 SSE 状态指示、侧栏折叠、明暗与减弱动效即时切换，并确认 Network 面板中对 `use.typekit.net` 请求为零。
- **节点与集群（`/nodes`）**：核对主协调节点的身份、资源与操作，以及各工作节点卡片／表格中的在线／离线状态灯、广告资源、导出操作、不可达诊断与手动刷新。
- **工作流画布（`/workflows`）**：核对 `@xyflow/react` 按需加载、从已注册描述符添加节点、拖拽节点、连接与删除类型化端口、编辑 JSON 参数（`nodrag nowheel`）时不触发节点拖动、缺失插件与不可达节点诊断、保存定义及执行并查看输出。
- **操作面板（`Cmd/Ctrl+K` 与 `/operations`）**：核对全局 `Cmd/Ctrl+K` 打开可搜索弹窗、打开时抑制插件快捷键、按类型渲染参数（`text`、`number`、`boolean`、`enum`、`secret`）与 `dataLossNotice` 提示、遮盖密钥并展示 `{ ok, result, outputs, notifications }`。
- **设置（`/settings`）**：核对 Appearance 持久化、Account & Grants URI 授权表、Plugins 无损启停与重启提示、JSON 配置编辑、Cleanup／Uninstall 确认弹窗，以及 Storage & DAO 保留策略的暂停／恢复／立即清理。
- **Reader（`Articles` + 可选 `RSS`）**：核对宽／中／窄三栏响应、Unread／Today／All 计数同步到宿主侧栏角标、新建／重命名／刷新／退订流程（含首次抓取失败保留订阅并可重试、退订保留已收集文章）、RSS 停用时的降级提示、未读视图标读后保持当前文章继续可读的显式已读语义、安全 HTML 渲染（不执行脚本／样式）与安全外链，以及在输入／IME 组合期间正确避让的快捷键（`M`、`j`/`k`、`Mod+F`、`Escape`）。
- **Games**：核对范围／来源导航与 `needsMatch` 侧栏角标、Sources & Folders 操作、混排长标题与缺图时的 2:3 海报同行对齐、Spectrum `TableView` 右对齐 `tabular-nums` 时长、防过期异步覆写的右侧检查器与逐字段来源／一键恢复，以及全部六个弹窗（新增游戏、连接账户含掩码令牌及 `202 pending` Steam OpenID 轮询、经宿主 `/api/web/fs` 扫描本地目录、识别匹配目录、失败保留草稿的元数据编辑、观察记录迁移／拆分）。
- **明暗主题、输入法与无障碍**：同时检查明暗两种配色、键盘焦点流转与弹窗焦点约束、真实中／日文输入法组合（候选回车不得误触发搜索或快捷键）以及读屏导航。

汇报验收时明确记录实际使用的浏览器、操作系统、配色模式和覆盖流程，以及任何失败或局部复跑范围；不将构建通过或局部检查充作完整实机验收。

## 退役的审阅流程

原有的 Avalonia `test:desktop`、`gallery:ui`、`review:desktop` 像素报告及字形中心／像素噪声断言已随 Avalonia 桌面端退役（[Web UI 工具链](../../.agents/notes/2026-12-11-web-ui-tooling.zh.md)），不再重新引入与渲染器耦合的像素评分。独立的[设计基线](../../.agents/prototypes/design-baselines/README.zh.md)与[框架对照](ui-comparison.zh.md)仍作为历史参考保留在产品解决方案与默认 CI 之外。
