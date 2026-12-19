---
title: 第五步：添加 Web 页面与全局搜索
description: 用零依赖原生 TypeScript 为 DailyJournal 挂载侧栏页面、支持跨插件点击跳转并接入 Cmd/Ctrl+K 全局搜索。
---

最后一步，我们把 `DailyJournal` 放进 LazyTuiHub 的左侧导航栏，做出一个干净的两栏日记界面，让采集到的活动卡片可以一键跳回原日程或文章，并让所有日记内容都能从 `Cmd/Ctrl+K` 全局搜索直达。

## 在侧栏注册页面

先在 `DailyJournalPlugin.Configure` 里通过 `registration.Pages` 声明一个页面入口（包含中英文标题和图标）：

```csharp
registration.Pages.Add(
    new DeclaredPage(
        Id: "journal",
        Title: "Daily Journal",
        Icon: "book",
        RequiredReadResource: new SpaceResourceAccess(
            PluginProject.Id,
            DailyJournalStore.EntriesCollection,
            AccessMode.Read
        ),
        Order: 45,
        LocalizedTitles: new Dictionary<string, string>(StringComparer.Ordinal) { ["zh-CN"] = "每日总结" }
    )
);
```

接下来只要在插件目录下添加 `web/`，构建产出 `web/dist/index.js`（以及可选的 `web/dist/style.css`），编译 .NET 项目时 `LazyTuiHub.Sdk` 会自动把前端产物嵌入插件 DLL，并在侧栏打开 `/plugins/lazytuihub.plugin.examples.daily-journal/journal` 时加载它。

## 编写原生 TypeScript 挂载入口

插件前端与宿主之间不耦合任何 UI 框架。官方插件使用 React + Spectrum 2，而 `DailyJournal` 特意采用**零第三方运行时依赖的原生 TypeScript + CSS**（`web/package.json` 不声明任何 `dependencies`），演示插件前端可以自由选择原生 DOM、Vue、Svelte 或 React。

入口文件 `web/src/index.ts` 只需导出 `mount(container, context)`。宿主传入的 `context` 已经替你准备好了认证后的请求客户端、子路由导航、侧栏角标、通知 Toast 以及跨插件跳转函数：

```ts
import type { PluginMountContext, PluginMountHandle } from '@lazytuihub/plugin-contract';
import './style.css';

export function mount(container: HTMLElement, context: PluginMountContext): PluginMountHandle {
  const root = document.createElement('div');
  root.className = 'lth-journal-root';
  container.replaceChildren(root);

  const loadEntries = async () => {
    // 不以 "/" 开头的相对路径自动指向 /api/plugins/{pluginId}/，并自动附带鉴权与当前 Space
    const response = await context.api.fetchJson<{ entries: JournalEntryDto[] }>('entries');
    entries = response.entries;
    context.setPageBadge(entries.length > 0 ? entries.length : null);
    render();
  };

  const triggerGenerate = async (date: string) => {
    const generated = await context.api.fetchJson<JournalEntryDto>(
      `entries/${encodeURIComponent(date)}:generate`,
      { method: 'POST' },
    );
    context.navigation.navigate(`/entries/${generated.date}`);
    context.notify({ tone: 'positive', title: 'Daily journal updated', description: generated.title });
  };

  render();
  void loadEntries();

  return {
    update: render,
    unmount() {
      disposeListeners();
      container.replaceChildren();
    },
  };
}
```

还记得第三步我们保存在每条 `JournalActivityItem` 上的 `resourceUri` 吗？在渲染采集到的日程或文章卡片时，给点击事件加上一行 `context.openResource(...)`，用户就能直接跳到对应的日历事件或阅读器文章，无需了解对方插件的路由结构：

```ts
activityButton.addEventListener('click', () => {
  context.openResource(activity.resourceUri);
});
```

## 响应主题、多语言与服务端实时推送

当用户在设置里切换深浅色主题或中英文语言，或者后台定时任务刚刚生成了新日记（第四步中 `DailyJournalGenerator` 发布的 `journal.updated` 事件），宿主不会粗暴销毁重挂你的页面，而是通过订阅通知你平滑更新：

```ts
const cleanups: Array<() => void> = [
  context.theme.subscribe(() => {
    root.dataset.colorScheme = context.theme.get();
  }),
  context.locale.subscribe(render),
  context.navigation.subscribe(() => {
    const routeDate = parseRouteDate(context.navigation.path);
    if (routeDate) {
      activeDate = routeDate;
      render();
    }
  }),
  context.events.subscribe('journal.updated', () => {
    void loadEntries();
  }),
  context.shortcuts.register('Mod+Enter', (event) => {
    event.preventDefault();
    void triggerGenerate(activeDate);
  }),
];
```

在 `web/src/style.css` 中，把所有 CSS 自定义变量和样式规则限定在 `.lth-journal-root` 与 `.lth-journal-root[data-color-scheme='dark']` 下，既能自动贴合宿主亮暗外观，又不会向全局泄露任何样式。

## 接入全局搜索与深链跳转

现在把最后一块拼图补上：让用户按 `Cmd/Ctrl+K` 搜索关键词，或者在 `Calendar` 里点击第三步写入的「每日总结」里程碑时，都能直接打开对应日期的日记页面。

1. 在 `DailyJournalStore` 的初始迁移中加上一行 `SqliteFtsIndex.CreateTableSql(PluginProject.Id, "entries_search")`，并在 `Save` 的同一事务里调用 `searchIndex.Index(connection, transaction, space, draft.Date, searchText)` 维护全文索引。
2. 在 `DailyJournalPlugin.Configure` 中注册 `registration.ResourceLinks`（声明 `entries/{date}` 映射到页面子路由 `/entries/{date}`）和 `registration.Search`：

```csharp
var pluginKey = ResourceUri.PluginKey(PluginProject.Id);
registration.ResourceLinks.Add(new(pluginKey, "entries/{date}", "journal", "/entries/{date}"));
registration.ResourceLinks.Add(new(pluginKey, "entries", "journal", ""));

registration.Search = (services, query, _) =>
    ValueTask.FromResult(
        services.GetRequiredService<DailyJournalStore>().SearchWorkspaceHits(query.Text, query.Limit)
    );
```

到此整个闭环全部打通：从 `DailyJournal` 点击活动卡片可以跳进 `Calendar` 与 `Articles`，反过来从 `Calendar` 里程碑或 `Cmd/Ctrl+K` 全局搜索也能一键跳回 `/plugins/lazytuihub.plugin.examples.daily-journal/journal/entries/2026-12-19`。

## 教程小结与完整工程

你已经走完了一个完整 LazyTuiHub 插件的全部核心环节！可以对照仓库中的完整成品与端到端测试进一步查看细节：

- 完整示例源码：`examples/LazyTuiHub.Plugin.Examples.DailyJournal/`
- 端到端集成测试：`tests/LazyTuiHub.Tests/Plugins/DailyJournalExampleTests.cs`

当你的插件需要更多专门能力时，可按需查阅：

- [扩展官方领域库与认证授权](./extensions.md)：为游戏库、图库、音频库编写扩展插件，或实现自定义 `IAuthProvider` / `IPermissionProvider`。
- [核心契约与进阶参考](./reference.md)：查阅四象限边界、细粒度 `ReadScope` 过滤、幂等回执、流媒体 `?ticket=` 票据、远程 CLI 客户端与完整 `PluginMountContext` 列表。
