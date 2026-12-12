---
status: archived
category: repository
superseded_by:
    - 2026-12-12-dotnet-toolchain-delivery.en.md
---
# .NET toolchain and product delivery

English | [中文](2026-12-12-dotnet-delivery.zh.md)

This Note is the complete successor to [the prior .NET toolchain and product delivery Note](2026-11-24-dotnet-delivery.en.md). Development and CI use the .NET 10 LTS SDK managed by mise. [global.json](../../global.json) pins its exact servicing version in the final `10.0.4xx` feature band. The initial pin is SDK 10.0.404 with runtime 10.0.15. Microsoft services .NET 10 through November 14, 2028. This baseline carries forward the SDK and target framework decisions that superseded the corresponding selections in the [repository initialization](2026-11-15-repository-initialization.en.md) and [Proto API contract](2026-11-15-protobuf-api-contract.en.md) Notes. The former and current runtime families share that support end date. Their other package-management, contract and generation agreements remain effective. [Microsoft support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) · [SDK feature band lifecycle](https://learn.microsoft.com/en-us/dotnet/core/porting/versioning-sdk-msbuild-vs#lifecycle)

[Directory.Build.props](../../Directory.Build.props) sets `net10.0` across `src/`, `plugins/`, and `tests/`. The compiler defaults to C# 14. The API generator and Docker worker tests use the same runtime family. The retired Avalonia (`net10.0`) and Uno (`net10.0-desktop`) comparison prototypes have been removed from the repository and remain preserved at [Git revision `5949a35`](https://github.com/tuihub/lazytuihub/tree/5949a35).

Every product release ships a self-contained JIT host (`host/`) or remote CLI (`cli/`) built for the target OS and architecture. Each package includes its own runtime. The host loads managed business plugins into its runtime at cold startup. The remote CLI connects to a host over HTTPS. Development uses the shared mise runtime. Updating a release's runtime requires updating the SDK servicing pin and republishing the packages. The [release guide](../../docs/development/release.en.md) gives the commands and output layout.

Windows 7 uses the ordinary Windows x64 packages. Its verified scope and prerequisites belong to the [Win7 evaluation](2026-11-23-mvp-win7-cli.en.md) and are outside Microsoft's OS support matrix.
