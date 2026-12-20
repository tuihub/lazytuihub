---
title: 快速开始
sidebar_position: 1
---

本指南带你从零创建、编译并在本地加载运行第一个 LazyTuiHub 插件。

开始前请确保本机已安装 **.NET 10 SDK**，并准备好 `LazyTuiHub` 可执行程序。

## 1. 创建插件项目

新建目录 `LazyTuiHub.Plugin.Example.Hello`，在其中创建项目文件 `LazyTuiHub.Plugin.Example.Hello.csproj`：

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <PluginId>lazytuihub.plugin.example.hello</PluginId>
    <Title>Hello World</Title>
    <PluginVersion>0.1.0</PluginVersion>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <EnableDynamicLoading>true</EnableDynamicLoading>
  </PropertyGroup>

  <ItemGroup>
    <PluginEntryPoint Include="Server" Type="LazyTuiHub.Plugin.Example.Hello.HelloPlugin" />
  </ItemGroup>

  <ItemGroup>
    <PackageReference Include="LazyTuiHub.Sdk" Version="1.0.0" />
  </ItemGroup>
</Project>
```

在同一目录下新建 `HelloPlugin.cs`，注册一个侧栏页面和一条 hello 命令：

```csharp
using LazyTuiHub.Sdk;

namespace LazyTuiHub.Plugin.Example.Hello;

internal sealed class HelloPlugin : IApplicationPlugin
{
    public void Configure(PluginRegistration registration)
    {
        registration.Pages.Add(new DeclaredPage(Id: "hello", Title: "Example Hello", Icon: "book"));
        registration.AddCapabilities<HelloCommands>("hello");
    }
}

internal sealed class HelloCommands
{
    [Capability("Print a greeting")]
    public object Greet(string name = "world") => new { message = $"Hello, {name}!" };
}

```

接着创建 `web/dist/index.js`，导出页面的挂载函数

```js
export function mount(container) {
  const box = document.createElement('div');
  box.style.padding = '24px';
  box.textContent = 'Hello, world!';
  container.replaceChildren(box);
  return () => container.replaceChildren();
}
```

## 2. 编译并放入插件目录

编译项目，并将生成的程序集放入 `plugins/<PluginId>/` 目录：

```sh
dotnet build -c Release

mkdir -p {lazytuihub_workspace}/plugins/lazytuihub.plugin.example.hello
cp bin/Release/net10.0/LazyTuiHub.Plugin.Example.Hello.dll \
   {lazytuihub_workspace}/plugins/lazytuihub.plugin.example.hello/
```

创建 `plugins/manifest.toml`，登记要加载的插件：

```toml
["lazytuihub.plugin.example.hello"]
```

## 3. 运行插件

### Web页面

正常启动服务，在浏览器打开页面，左侧边栏会出现 Example Hello

### 命令行

使用命令行，直接调用你注册的 `hello` 命令：

```sh
LazyTuiHub --command hello --action greet
```

终端输出如下结果即表示插件已成功加载运行：

```json
{
    "message":"Hello, world!"
}
```

## 4. 【示例】笔记插件

下面在已有项目的基础上将其扩展为一个可增删查的最小笔记插件。

### 后端

用内存存储 `NoteStore` 和笔记命令 `NoteCommands` 替换 `HelloPlugin.cs` 中的示例逻辑，并在 `Configure` 中注册服务、页面和命令：

```csharp
using System.Collections.Concurrent;
using LazyTuiHub.Sdk;
using Microsoft.Extensions.DependencyInjection;

namespace LazyTuiHub.Plugin.Example.Hello;

internal sealed class HelloPlugin : IApplicationPlugin
{
    public void Configure(PluginRegistration registration)
    {
        registration.Services.AddSingleton<NoteStore>();
        registration.Pages.Add(new DeclaredPage(Id: "notes", Title: "Notes", Icon: "book"));
        registration.AddCapabilities<NoteCommands>("notes");
    }
}

internal sealed record Note(string Id, string Title, string Body);

internal sealed class NoteStore
{
    private readonly ConcurrentDictionary<string, Note> notes = new(StringComparer.Ordinal);

    public IReadOnlyList<Note> List() => [.. notes.Values];

    public Note Add(string title, string body)
    {
        var note = new Note(Guid.NewGuid().ToString("N")[..8], title, body);
        notes[note.Id] = note;
        return note;
    }

    public bool Delete(string id) => notes.TryRemove(id, out _);
}

internal sealed class NoteCommands(NoteStore store)
{
    [Capability("List notes")]
    public IReadOnlyList<Note> List() => store.List();

    [Capability("Add a note")]
    public Note Add(string title, string body = "") => store.Add(title, body);
}
```

### API

接着在 `HelloPlugin.cs` 中补充 `MapEndpoints`，为前端暴露 HTTP 接口（`LazyTuiHub.Sdk` 已包含 ASP.NET Core 引用，无需额外安装 NuGet 包）：

```csharp
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
```

```csharp
// 在 HelloPlugin.Configure 中补充：
registration.MapEndpoints = MapEndpoints;

// 在 HelloPlugin 中添加路由映射：
private static void MapEndpoints(IEndpointRouteBuilder endpoints)
{
    endpoints.MapGet("/notes", (NoteStore store) => Results.Ok(store.List()));

    endpoints.MapPost("/notes", (CreateNoteRequest request, NoteStore store) =>
        string.IsNullOrWhiteSpace(request.Title)
            ? Results.BadRequest(new { error = "Title is required." })
            : Results.Ok(store.Add(request.Title.Trim(), request.Body ?? string.Empty))
    );

    endpoints.MapDelete("/notes/{id}", (string id, NoteStore store) =>
        store.Delete(id) ? Results.NoContent() : Results.NotFound()
    );
}

internal sealed record CreateNoteRequest(string Title, string? Body);
```

通过 `MapEndpoints` 注册的路由会自动挂载到 `/api/plugins/<PluginId>/` 命名空间下（本例即 `/api/plugins/lazytuihub.plugin.example.hello/notes`）。

### Web

更新 `web/dist/index.js`，通过 `mount(container, context)` 的 `context.api` 调用刚刚注册的后端接口：

```js
export function mount(container, context) {
  const root = document.createElement('div');
  root.style.cssText = 'padding:24px;max-width:640px;display:flex;flex-direction:column;gap:16px;';

  const form = document.createElement('form');
  form.style.cssText = 'display:flex;flex-direction:column;gap:8px;';

  const titleInput = document.createElement('input');
  titleInput.placeholder = '笔记标题';
  titleInput.required = true;

  const bodyInput = document.createElement('textarea');
  bodyInput.placeholder = '笔记内容';
  bodyInput.rows = 3;

  const submitBtn = document.createElement('button');
  submitBtn.type = 'submit';
  submitBtn.textContent = '添加笔记';

  const list = document.createElement('ul');
  list.style.cssText = 'list-style:none;padding:0;margin:0;display:flex;flex-direction:column;gap:8px;';

  form.append(titleInput, bodyInput, submitBtn);
  root.append(form, list);
  container.replaceChildren(root);

  async function refresh() {
    const notes = await context.api.fetchJson('notes');
    const items = notes.map((note) => {
      const li = document.createElement('li');
      li.style.cssText = 'display:flex;justify-content:space-between;align-items:start;gap:12px;padding:12px;border:1px solid #8884;border-radius:6px;';

      const content = document.createElement('div');
      const title = document.createElement('strong');
      title.textContent = note.title;
      const body = document.createElement('p');
      body.style.margin = '4px 0 0';
      body.textContent = note.body;
      content.append(title, body);

      const removeBtn = document.createElement('button');
      removeBtn.type = 'button';
      removeBtn.textContent = '删除';
      removeBtn.addEventListener('click', async () => {
        await context.api.fetchJson(`notes/${encodeURIComponent(note.id)}`, { method: 'DELETE' });
        await refresh();
      });

      li.append(content, removeBtn);
      return li;
    });
    list.replaceChildren(...items);
  }

  form.addEventListener('submit', async (event) => {
    event.preventDefault();
    await context.api.fetchJson('notes', {
      method: 'POST',
      body: JSON.stringify({ title: titleInput.value, body: bodyInput.value }),
    });
    titleInput.value = '';
    bodyInput.value = '';
    context.notify({ tone: 'positive', title: '已添加笔记' });
    await refresh();
  });

  void refresh();
  return () => container.replaceChildren();
}
```

- `context.api.fetchJson` 传入相对路径时会自动补全当前插件的 `/api/plugins/<PluginId>/` 前缀，并附带认证头与生命周期取消信号。
- 前端不限框架：你可以用 React、Vue、Svelte 或任意构建工具开发，只要产物输出到 `web/dist/index.js`（以及可选的 `web/dist/style.css`），`dotnet build` 就会将 `web/dist/` 下的文件一并嵌入插件 DLL。

重新执行 `dotnet build -c Release`，将新的 `LazyTuiHub.Plugin.Example.Hello.dll` 覆盖到插件目录并重启服务。打开侧栏的 **Notes** 页面即可添加和删除笔记，也可以通过命令行查看同一份数据：

```sh
LazyTuiHub --endpoint http://127.0.0.1:5170 --command notes --action list
```


