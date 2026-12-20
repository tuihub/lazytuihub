---
title: 权限与资源树
sidebar_position: 3
---

LazyTuiHub 的权限围绕统一资源树构建，树节点具有唯一的 URI（`lazytuihub://...`，遵循 RFC 3986）。

## 基础权限控制

以一个笔记插件为例。框架会自动拦截未登录请求并控制入口是否可见，但插件的接口和命令（`[Capability]`）需要主动接入权限控制。

框架在 `Configure(PluginRegistration registration)` 中为插件提供资源根节点：`registration.SpaceNode`（按当前数据空间隔离）和 `registration.GlobalNode`（跨空间全局）。把 `SpaceNode` 传给插件服务，在读写入口调用 `Require` 并按 `CurrentSpace` 隔离数据，即可完成基础权限控制：

```csharp
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

internal sealed class NotesPlugin : IApplicationPlugin
{
    public void Configure(PluginRegistration registration)
    {
        registration.Services.AddSingleton(new NoteService(registration.SpaceNode));
    }
}

internal sealed class NoteService(ResourceNode root)
{
    public void Save(string id, string title)
    {
        root.Require(AccessMode.Write);
        var space = root.CurrentSpace;
        // 按 space 写入数据
    }

    public IReadOnlyList<Note> List()
    {
        root.Require(AccessMode.Read);
        var space = root.CurrentSpace;
        // 按 space 读取数据
        return [];
    }
}

internal sealed record Note(string Id, string Title);
```

- `Require` 支持常用操作模式（`AccessMode.Read`、`AccessMode.Write`、`AccessMode.Manage`），校验未通过时会直接中断请求，并在 HTTP 端点自动返回 `401` 或 `403`；在本地单用户模式下则自动放行，同一套代码无需区分部署模式。
- 不属于特定数据空间的全局配置类资源，改用 `registration.GlobalNode` 校验即可。

## ACL

只使用根节点时，插件权限只能整体授予或收回——用户要么能访问全部笔记，要么一条也看不到。通过 `.Child(...)` 在根节点下划分父子层级，就能借助资源树解决更细粒度的访问控制问题。

### 按层级与条目控制

权限沿父子节点自然继承：拥有父节点权限即可访问下级资源，也可以只对某本笔记本、某条笔记单独授权，或从父级权限中排除特定条目。动态条目无需提前注册，使用时继续调用 `.Child(...)` 即可。

在 `Configure` 中传入 `registration.SpaceNode.Child("notebooks")`：

```csharp
using LazyTuiHub.Sdk;

internal sealed class NoteService(ResourceNode notebooks)
{
    public void Save(string notebookId, string noteId, string title)
    {
        var note = notebooks.Child(notebookId, "notes", noteId);
        note.Require(AccessMode.Write);
        // 按 note.CurrentSpace 写入数据
    }

    public Note? Get(string notebookId, string noteId)
    {
        var note = notebooks.Child(notebookId, "notes", noteId);
        if (!note.Allows(AccessMode.Read))
            return null;
        // 按 note.CurrentSpace 读取数据
        return new(noteId, "Example");
    }

    public IReadOnlyList<Note> List(string notebookId)
    {
        var notes = notebooks.Child(notebookId, "notes");
        var scope = notes.ReadScope();
        if (scope.IsEmpty)
            return [];
        // 按 scope.IncludedIds / scope.ExcludedIds 与 notes.CurrentSpace 过滤查询
        return [];
    }
}
```

- 单对象查询建议使用 `Allows` 而非 `Require`，无权时直接返回空结果或 `404`，避免暴露条目是否存在；列表查询在集合父节点上调用 `ReadScope()` 获取当前可见范围。
- 使用 `LazyTuiHub.Sdk.Sqlite` 时，可直接配合带 `ResourceNode` 参数的 `db.Open` / `db.Transaction` 与 `ReadScope` 辅助方法（详见 [数据持久化](./data-persistence.md)）。

### 跨插件开放子树

当插件需要向其他插件开放扩展点时，不必暴露自身根节点——只需在对外业务接口中返回对应的子 `ResourceNode`（例如 `providers.Child(key)`），扩展插件即可直接挂接到资源树的该层级下，权限继承与隔离一并生效。

### 前端界面控制

后端可通过 `node.ResolveUri()` 将节点 URI 返回给前端，插件前端调用 `context.access.allows(resourceUri, mode)` 根据当前会话权限控制按钮或区域显隐（仅作界面提示，服务端仍须校验）。

## 发起授权

当业务操作需要主动申请或授予某个节点的权限时，调用 `InitiateAuthorizationAsync` 发起异步授权流程：

```csharp
var flow = await note.InitiateAuthorizationAsync(
    AccessMode.Write,
    reason: "Edit shared note",
    cancellationToken: cancellationToken
);
```

在插件前端中，也可以通过 `context.access.initiateAuthorization` 发起授权请求：

```ts
const flow = await context.access.initiateAuthorization({
  resourceUri: note.resourceUri,
  mode: 'write',
  reason: 'Edit shared note',
});
```

请求可能直接通过（`approved`）、进入审批（`pending`）或被拒绝（`denied`），业务侧按返回的 `flow.status` 展示相应状态即可。需要对任意 URI 发起或查询授权流程时，可从 DI 注入 `IAuthorizationFlowService`。

## 更多场景

- **工作流与资源深链**：工作流节点可通过 `NodeDescriptor.DataAccess = new NodeDataAccess(node, AccessMode.Write)` 声明所需权限；通过 `registration.ResourceLinks.Add(new DeclaredResourceLink(notebooks, pageId: "notes", subPathTemplate: "/notebooks/{id}", relativePattern: "{id}"))` 可将资源 URI 映射到插件页面。
- **媒体访问票据**：需要提供受保护媒体文件的直链地址时，从 DI 注入 `IMediaTicketService`，调用 `SignPath(path, itemNode.ResolveUri())` 为路径附加短期签名票据。
