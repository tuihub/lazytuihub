---
title: 创建并运行插件
description: 建立最小 .NET 10 插件项目，配置 SDK 清单，放入宿主插件目录并通过 CLI 与 HTTP 验证激活。
sidebar_position: 1
---

本页演示一个独立插件从创建项目到在宿主中激活运行的最小路径。

## 1. 创建项目文件

新建面向 `net10.0` 的类库 `LazyTuiHub.Plugin.Acme.Hello.csproj`：

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <PluginId>lazytuihub.plugin.acme.hello</PluginId>
    <Title>Acme Hello</Title>
    <PluginVersion>1.0.0</PluginVersion>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <EnableDynamicLoading>true</EnableDynamicLoading>
  </PropertyGroup>

  <ItemGroup>
    <PluginEntryPoint Include="Server" Type="$(RootNamespace).HelloPlugin" />
  </ItemGroup>

  <ItemGroup>
    <!-- 独立仓外项目：引用 LazyTuiHub.Sdk NuGet 包 -->
    <PackageReference Include="LazyTuiHub.Sdk" Version="1.0.0" />
    <!-- 若直接基于 LazyTuiHub 源码仓开发，可改为：
    <ProjectReference Include="<lazytuihub-repo>/src/LazyTuiHub.Sdk/LazyTuiHub.Sdk.csproj" />
    -->
  </ItemGroup>
</Project>
```

构建时 `LazyTuiHub.Sdk` 会自动完成三件事：根据上述属性生成并嵌入 `LazyTuiHub.plugin.json` 清单（无需手写）、生成编译期常量 `PluginProject.Id`，并在存在 `web/dist/` 时将前端产物嵌入 DLL。`<EnableDynamicLoading>true</EnableDynamicLoading>` 确保输出供宿主解析私有依赖的 `.deps.json`。

## 2. 编写入口类

入口类可以是 `internal`，只需提供无参构造函数：

```csharp
using LazyTuiHub.Interaction;
using LazyTuiHub.Sdk;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace LazyTuiHub.Plugin.Acme.Hello;

internal sealed class HelloPlugin : IApplicationPlugin
{
    public void Configure(PluginRegistration registration)
    {
        registration.AddCapabilities<HelloOperations>("hello");
        registration.MapEndpoints = endpoints =>
        {
            endpoints.MapGet("/ping", () => Results.Ok(new { plugin = PluginProject.Id, status = "ready" }));
        };
    }
}

internal sealed class HelloOperations
{
    [Capability("Return a greeting from the hello plugin")]
    public object Greet(string name = "world") => new { message = $"Hello, {name}!" };
}
```

> **提示**：可在 `Configure` 中通过 `registration.Settings`（持久化插件 JSON 设置）与 `registration.Configuration`（宿主启动参数与环境变量，例如 `worker` 标志）读取配置。

## 3. 部署到插件目录并验证

编译后，在宿主插件目录（默认是 `LazyTuiHub` 可执行文件旁的 `plugins/`，或通过 `--plugin-directory` 指定）中按 `PluginId` 建立同名子目录：

```text
plugins/
├── plugins.json
└── lazytuihub.plugin.acme.hello/
    ├── LazyTuiHub.Plugin.Acme.Hello.dll
    └── LazyTuiHub.Plugin.Acme.Hello.deps.json
```

在 `plugins/plugins.json` 数组中追加一条分发索引记录：

```json
{
  "id": "lazytuihub.plugin.acme.hello",
  "assembly": "LazyTuiHub.Plugin.Acme.Hello.dll",
  "required": false
}
```

用独立 `--database` 启动本地验证：

```sh
dotnet build -c Release

# 确认已发现且 activation 为 active
LazyTuiHub --database ./dev.db --plugin-directory ./plugins --cli --command plugins --action list

# 调用注册的 [Capability] 命令
LazyTuiHub --database ./dev.db --plugin-directory ./plugins --cli --command hello --action greet --name LazyTuiHub

# 启动宿主（默认监听 http://127.0.0.1:5170）并访问插件路由
LazyTuiHub --database ./dev.db --plugin-directory ./plugins
curl http://127.0.0.1:5170/api/plugins/lazytuihub.plugin.acme.hello/ping
```
