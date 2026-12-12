---
status: proposed
category: architecture
---
# MVP 节点端口、同步交付与状态

[English](2026-11-17-mvp-node-execution.en.md) | 中文

## 有效契约与边界

本 Note 定义由[框架执行器](2026-11-17-mvp-framework.zh.md)落实、并在 [WorkflowDemo](../../tests/RssDemo/WorkflowDemo.cs) 中验证的端口、同步交付、背压与节点局部状态契约。

### 端口声明与交付模式

模块声明节点名称、零或多个具名输入／输出端口、具体数据类型、交付模式以及单个异步执行函数。源、变换与汇由端口组合自然决定，无需三套独立执行引擎。连线要求数据类型与交付模式严格一致；转换、去重与重试语义由插件自定。

| 契约维度 | 流式端口（Streaming） | 同步端口（Synchronized） |
| --- | --- | --- |
| 交付语义 | 受背压约束尽快投递可用负载（单个本地队列内 FIFO）。 | 按原始 `messageKey` 字符串精确对齐全部同步输入，一次读取返回完整组。 |
| 顺序保证 | 不承诺不同流之间的业务处理顺序。 | 维护单次关联计算的声明依赖，不同键彼此独立推进。 |
| 读取方式 | 节点按需逐条消费到达消息。 | 节点一次原子获取完整同步输入组。 |
| 主要成本 | 传输、有界入口队列与缓冲。 | 对齐等待及未完整键组的内存暂存。 |

### 同步交付与生命周期语义

```text
A(k) 到达 -> 框架等待
B(k) 到达 -> 节点一次读取获得 { A(k), B(k) }
```

- **分组与配对**：节点声明的所有同步输入同属一组，且每个同步输入必须有上游生产者。同步输出显式提供 `messageKey`（核心不从持久化 ID 自动派生）。每个键在各端口维护独立 FIFO 并各取一项成组；重复键连续成组，不自动去重。
- **流与同步独立**：同步依赖不隐式约束流式端口。先发配置再发流消息不保证生效时机；需要严格绑定时须携带显式引用或在工作完成后发出同步输出。
- **关闭、失败与提前退出**：全部上游完成后端口关闭；若未完整组缺失已关闭端口，执行器立即报错并标明节点、键与缺失端口（即使流式端口仍开启）。绝不为未到达同步输入填充默认值。节点函数提前返回会关闭收件箱，后续上游写入立即报关闭错误，避免在满队列永久阻塞。
- **单流异步状态循环**：节点在单个异步循环中经 `context.ReadEventsAsync()` 统一消费两类事件（绑定执行器的 `CancellationToken`，避免反复发起并丢弃竞争读取）：

```csharp
public async Task ExecuteAsync(NodeContext context, CancellationToken ct)
{
    var options = (Factor: 1, Offset: 0);
    await foreach (var input in context.ReadEventsAsync())
    {
        if (input is SynchronizedInput sync)
            options = (sync.Get<int>("factor"), sync.Get<int>("offset"));
        else if (input is StreamInput data)
        {
            var snapshot = options;
            await context.WriteAsync("result", data.Get<int>() * snapshot.Factor + snapshot.Offset, ct);
        }
    }
}
```

### 传输、扇出与背压

- 本地端口基于 [.NET Channels](https://learn.microsoft.com/en-us/dotnet/core/extensions/channels) 提供每节点有界入口队列（`bufferCapacity` 默认 `16`）；满队列异步等待并向上游传递背压，不静默丢弃数据。
- 扇出按顺序投递到各下游分支，分支间不争抢同一消息；本地分支在只读约定下可共享负载引用，慢分支会向上游传导背压。
- 未完整的同步输入会移入内存待对齐表，目前无条目／字节预算或落盘机制；有界入口不等同于进程总内存有界。

## 关键设计取舍

- **逻辑成组而非物理同时**：同步交付由端口包装器提供逻辑原子读取，而非依赖物理时钟或多个互不协调的队列。
- **不可变快照切换状态**：循环内替换局部状态仅作用于后续开始的处理，正在进行的计算持有先前快照；更细粒度的取消或并发处理由节点显式选择。
- **可观测进度且不引入隐式顺序**：执行器发出瞬态 `running`、`waiting-synchronization`（含键与缺失端口）、`synchronized`、`completed`、`canceled` 回调。`demo:workflow` 用显式确认协调样例输入，不构成跨模式顺序承诺。
- **构建与测试协调**：并行触发 `check:analyzers` 与 `test` 时，`mise` 通过 [wait_for](https://mise.jdx.dev/tasks/task-configuration.html#wait-for) 串行化共享 `.NET` 输出写入，同时 `test` 通过 `build:web` 确保内嵌 Web 资产已构建。

## 开放项与目标范围

产品测试已覆盖交错与重复键、端口关闭或取消时的未完整组、端口不匹配、消费者提前退出、扇出／扇入、背压、失败取消、RSS 与 HTTP。MVP 之外与待完善项：批处理屏障、窗口与水位线、单节点多同步组、键自动传播、显式无结果标记、反馈环、慢分支隔离、待对齐内存预算及跨设备同步传输协议。
