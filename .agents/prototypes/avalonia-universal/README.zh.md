# Avalonia 组合对照试验

本独立试验比较 A「普通 Avalonia 控件与通用布局」和 B「同一业务模型与命令、设计专属组合」，两者都使用所选主题。原型不进入产品 solution 或默认 CI；`Sdk/UiPage` 是对照夹具，不是完整公共控件框架。

## 设计与宿主分开

`--design fluent|material|macos` 选择外观与组件组合，独立于真实操作系统。原型默认 `fluent`，这不是产品的 `Auto` 默认设计政策。选择器请求切换展示层并保留模型，但热切换存在下文记录的生命周期缺陷；新控件替换旧展示层，不保留焦点、编辑器内部选区或打开的弹窗。

宿主提供平台服务与标准控件行为。应用自管的确认快捷键默认采用实际 OS；可选 `--host macos|windows|linux` **仅模拟这一应用快捷键政策**，当前包括 Command-period 取消别名。它不改变 Avalonia 后端、标准 TextBox 快捷键、原生菜单、IME、辅助功能或运行兼容性。报告分别记录 `hostOs`、`interactionHost`、`simulatedHost`、`simulatedScope`。选择 `macos` 设计不等于要求模拟 macOS 输入。

## 运行与复现

在仓库根目录打开交互样例：

```sh
mise exec -- dotnet run --project .agents/prototypes/avalonia-universal/Host/Host.csproj -- --design fluent --mode semantic
```

`--mode direct` 选择 A，`--mode semantic` 选择 B；窗口也可切换设计、组合和消费者。搜索、token、选择项与草稿保留在原视图模型中。

构建后运行单个设计／模式的 headless 矩阵：

```sh
mise exec -- dotnet .agents/prototypes/avalonia-universal/Host/bin/Debug/net10.0/AvaloniaUniversal.Host.dll --verify --design material --mode semantic --output .local/avalonia-universal/review
```

覆盖 1040／430 DIP 及明暗。`--theme light --width 430` 可缩小诊断范围；改用其他设计／模式分别对照。PNG、同名控件／数据 JSON、输入轨迹及 `measurement.json` 写入 `<output>/<design>/<mode>-<theme>-<width>/`，失败结果保留并使进程返回非零。

其他探针使用同一个 DLL 命令，并显式指定本地输出目录：

| 参数 | 范围 | `--output` 下的路径 |
| --- | --- | --- |
| `--verify --composition` | 实际设计选择、独立导出设置消费者与返回导航 | `composition/` |
| `--verify --deletion-target --design material --mode semantic` | 确认期间选择变化仍操作原目标，原目标移除后跳过执行 | `material-semantic/` |
| `--verify --host-keys --design fluent --mode semantic` | 检查初始设计的应用取消政策，可用 `--host windows` 模拟另一政策 | `host-keys/<design>/<mode>-host-<host>-runtime\|simulated/` |
| `--verify --host-axes` | 固定宿主政策复现同窗设计切换；当前会暴露已知 transition 异常 | `host-axes/` |
| `--design macos --mode semantic --native-probe .local/avalonia-universal/native-review`（不加 `--verify`） | 正常后端窗口中的程序化 owner／模态／取消观察 | `--native-probe` 指定的目录 |

需要保留的证据使用不同输出目录。例如运行 `--verify --host-keys --design macos --mode semantic --host windows --output .local/avalonia-universal/host-review`，可固定设计并模拟应用政策。报告区分模拟宿主和实际宿主，模拟不等于 Windows／Linux 实机运行。

## 代码与证据

独立初始进程的 `--host-keys` 已通过真实 macOS 下三个 B 设计与 Fluent A，以及 macOS 设计加模拟 Windows 政策的场景。它们不证明热切换可靠：打开并关闭 Material 确认后，同窗切到 macOS 设计，当前会在 Avalonia transition 中崩溃。`--host-axes` 保留复现入口，`.local/avalonia-universal/host-axes-lifetime-attempt/run-failure.log` 记录未解决的失败。之前组合探针的 49 项只覆盖其特定路径，不覆盖所有热切换状态。这是展示层生命周期缺陷，不是操作系统支持决策。

`Sample` 使用普通属性通知、可观察集合和命令；`Consumers` 声明业务含义及标准 Avalonia 绑定／模板；`Host` 组装控件、管理确认并解析应用自管的宿主交互；`Host/Designs` 负责专属呈现，不决定实际运行的 OS。`UiContent` 接受每次新建的 Avalonia `Control`，`UiList.ItemTemplate` 接受标准数据模板。状态不另存一份 UI 副本，也不经过序列化。

已有上轮矩阵与后续定向检查，包括 Fluent、Material 设计，均运行于 **macOS 26.6.2 上的 Avalonia.Headless**。此前 Command-period 期望按设计名选择；历史报告保留这一行为，不作为 OS 兼容矩阵。正常后端证据也运行于 macOS，使用真实 NSWindow 和控件树位图，没有捕获系统合成画面、注入系统输入或改变隐私权限。两种证据都不认证其他 OS、读屏或 IME。[proposed Note](../../notes/2026-12-08-mvp-avalonia-universal-ui.zh.md)记录官方设计参照、waiter 依据、实际结果与边界。
