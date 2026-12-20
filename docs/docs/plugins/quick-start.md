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
        registration.Pages.Add(
            new DeclaredPage(
                Id: "hello",
                Title: "Example Hello",
                Icon: "book",
                RequiredReadResource: new SpaceResourceAccess(PluginProject.Id, "hello", AccessMode.Read)
            )
        );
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

## 4. 修改与重新加载

插件在宿主每次启动时加载。试着将 `HelloPlugin.cs` 中的 `"Hello, {name}!"` 改为 `"Hi, {name}!"`，重新执行 `dotnet build -c Release` 并复制覆盖 `LazyTuiHub.Plugin.Example.Hello.dll`，再次运行上面的命令（若以常驻 Web 服务模式运行，则重启 `LazyTuiHub` 进程），即可看到修改生效。

