---
title: Web 前端集成
description: 声明侧栏页面、实现框架无关的 mount(container, context) 挂载契约、用 Vite 打包内嵌资产并避开常见状态与样式陷阱。
sidebar_position: 2
---

宿主外壳与插件 UI **不耦合任何前端框架**。官方插件使用 React + Spectrum 2，第三方插件可自由选用原生 TypeScript、Vue、Svelte 或 React——只需输出单文件 ESM `web/dist/index.js`（及可选 `web/dist/style.css`）并导出 `mount(container, context)`。

## 注册侧栏页面

在 `Configure` 中声明 `DeclaredPage`，宿主依据 `RequiredReadResource` 自动控制侧栏可见性：

```csharp
registration.Pages.Add(
    new DeclaredPage(
        Id: "bookmarks",
        Title: "Bookmarks",
        Icon: "bookmark",
        RequiredReadResource: new SpaceResourceAccess(PluginProject.Id, "items", AccessMode.Read),
        Order: 50,
        LocalizedTitles: new Dictionary<string, string>(StringComparer.Ordinal) { ["zh-CN"] = "书签" }
    )
);
```

若前端会调用服务端目录选择器 `context.browseDirectory()`，同时将自身 `SpaceResourceAccess` 加入 `registration.FilesystemBrowsePermissions`。

## 实现 `mount(container, context)`

宿主打开 `/plugins/{pluginId}/{pageId}/*` 时动态导入 `/plugins/{pluginId}/assets/index.js` 并调用 `mount`。切换主题、语言或收到 SSE 事件时宿主不会重挂页面，而是通过订阅通知平滑更新：

```ts
import './style.css';

export function mount(container: HTMLElement, context: PluginMountContext): PluginMountHandle {
  const root = document.createElement('div');
  root.className = 'acme-bookmarks-root';
  root.dataset.colorScheme = context.theme.get();
  container.replaceChildren(root);

  const load = async () => {
    const data = await context.api.fetchJson<{ items: Array<{ id: string; title: string }> }>('items');
    context.setPageBadge(data.items.length || null);
    render(data.items);
  };

  const cleanups = [
    context.theme.subscribe(() => {
      root.dataset.colorScheme = context.theme.get();
    }),
    context.locale.subscribe(() => render()),
    context.navigation.subscribe(() => render()),
    context.events.subscribe('bookmark.created', () => void load()),
    context.shortcuts.register('Mod+R', (event) => {
      event.preventDefault();
      void load();
    }),
  ];

  void load();
  return {
    update: () => render(),
    unmount() {
      for (const dispose of cleanups) dispose();
      container.replaceChildren();
    },
  };
}
```

## 挂载上下文契约与非显式行为

`context` 保持整个挂载周期内的单一对象引用，核心成员如下：

```ts
export interface PluginMountContext {
  readonly pluginId: string;
  readonly pageId: string;
  readonly locale: SubscribableValue<string>;          // 'en-US' | 'zh-CN'
  readonly theme: SubscribableValue<'light' | 'dark'>;
  readonly reducedMotion: boolean;
  readonly accessEnabled: boolean;
  readonly session: PluginSessionSummary | null;
  readonly activePluginIds: readonly string[];
  readonly signal: AbortSignal;                        // 卸载、切换空间或注销时自动中止
  readonly storage: PluginScopedStorage;               // get / set / remove
  readonly navigation: PluginScopedNavigation;         // path / searchParams / navigate / subscribe
  readonly shortcuts: PluginShortcutRegistry;          // register(combo, handler)
  readonly events: PluginEventStream;                  // subscribe(type, fn) / subscribeAll(fn)
  readonly api: PluginApiClient;                       // fetch / fetchJson<T>
  readonly media: PluginMediaController;               // 跨页持久 <audio> 队列控制
  notify(notification: HostNotification): void;
  browseDirectory(initialPath?: string): Promise<string | null>;
  setPageBadge(count: number | null): void;
  openResource(uri: string): boolean;
}
```

仅靠类型签名看不出的几条宿主约定：

- **路径解析与中止联动**：`context.api` 中不带前导 `/` 的相对路径自动解析到 `/api/plugins/{pluginId}/`；带前导 `/` 的路径解析到宿主根（如访问其他插件 `/api/plugins/<otherId>/v1/...`）；所有请求自动附加鉴权与 Space 头，并随 `context.signal` 自动中止。
- **隔离存储与前台快捷键**：请使用 `context.storage`（按集群与插件 ID 自动加前缀）代替直接读写 `window.localStorage`；`context.shortcuts` 仅在当前页处于前台且无输入框、IME 或宿主弹窗激活时触发。
- **跨插件跳转**：把 `lazytuihub://` 深链传给 `context.openResource(uri)` 即可直接跳往目标插件页，无需了解对方前端路由。

## Vite 库模式构建

在插件根目录的 `web/` 下配置 Vite 输出单文件 ESM，再编译 .NET 项目（`LazyTuiHub.Sdk` 自动嵌入 `web/dist/**/*`）：

```js
import { resolve } from 'node:path';
import { defineConfig } from 'vite';

export default defineConfig({
  build: {
    outDir: 'dist',
    emptyOutDir: true,
    cssCodeSplit: false,
    lib: {
      entry: resolve(process.cwd(), 'src/index.ts'),
      formats: ['es'],
      fileName: () => 'index.js',
      cssFileName: 'style',
    },
  },
});
```

```sh
cd web && npm run build
cd .. && dotnet build -c Release -p:RequireWebAssets=true
```

## 常见陷阱

- **样式必须作用域化**：将全部规则与 CSS 变量限定在插件根选择器（如 `.acme-bookmarks-root` 与 `[data-color-scheme="dark"]`）下，禁止全局 reset 污染宿主外壳。
- **禁止在模块顶层缓存跨会话状态**：使用 React、Vue、TanStack Query、Zustand 或 Pinia 时，必须在每次 `mount()` 中新建实例并在 `unmount()` 中销毁，防止切换数据空间或登出后泄漏旧状态。
- **官方 Proto3 JSON 省略零值**：消费官方内置插件的 `/v1/*` 接口时，`false`、`0`、`""`、`[]`、`{}` 会被省略，前端读取时应补齐默认值。
