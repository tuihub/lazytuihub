---
status: proposed
category: architecture
---
# MVP 艺术插画与游戏截图图库

[English](2026-12-14-mvp-gallery.en.md) | 中文

## 有效契约与边界

图库插件（`lazytuihub.plugin.tuihub.gallery`，[LazyTuiHub.Plugin.TuiHub.Gallery](../../plugins/LazyTuiHub.Plugin.TuiHub.Gallery/)）承担个人数字插画、CG 套图、画集与游戏截图索引的**核心机制**（面向缺失可靠相机 EXIF 或 GPS 元数据的非标视觉资产），而具体平台的扫描器、探针、资料库与账号同步能力由官方及第三方扩展插件补全（[存储与 DAO](2026-11-17-mvp-storage-dao.zh.md) · [账户身份](2026-11-19-mvp-account-identity.zh.md) · [可信插件](2026-11-17-mvp-plugins.zh.md)）。

### 核心机制、观测对账与官方扩展体系

- **内容寻址存储与对称观测**：SQLite 表（`connections`、`items`、`assets`、`observations`、`sources`、`overrides`）将用户整理元数据（标题、开放式 `category`、画师、来源链接、关联游戏、标签、收藏、评分、备注）与本地／在线观测解耦。本地 `asset` 按账户与 `sha256` 唯一寻址（同时流式记录 `md5`），跨目录移动或重命名后完整保留标签、评分、关联游戏与多页归属；在线账号收藏按精确 `(provider, external_id)` 或 `content_md5` 与本地条目对称对账。
- **字段优先级与资料库快照**：外部资料库条目经由提供方注册的工作流管线（`gallery.prepare-import` -> 提供方拉取 -> `gallery.store`）落盘至 `sources` 快照。字段解析遵循**用户手动覆盖 > 按 `(provider, external_id)` 排序的首个非空资料库快照 > 本地探针／文件元数据**，停用扩展插件或离线时已导入与整理的元数据完全保留。
- **核心扫描器与开放扩展契约**：内置扫描器保持平台无关：`discover` 折叠同目录 `<stem>_p<n>` 多页套图、读取 PNG 内嵌 `tEXt`/`iTXt` 与同级 JSON 侧车元数据，并依次调用有序的 [IGallerySourceProbe](../../plugins/LazyTuiHub.Plugin.TuiHub.Gallery/Providers/Scanning/IGallerySourceProbe.cs) 扩展；`artbooks` 将含两张及以上图片的叶目录折叠为多页画集；`folder` 索引直接子目录。扩展插件通过 [GalleryProviderRegistration](../../plugins/LazyTuiHub.Plugin.TuiHub.Gallery/Providers/GalleryProviderRegistration.cs) 注册 `IGalleryScanner`、`IGallerySourceProbe`、`IGalleryCatalog`（可选 `SupportsHashLookup` 支持 `md5:<hash>` 一键自动匹配）及 `GalleryAccountProvider`。用户亦可手动合并（`GroupGalleryItems`）或拆分（`SplitGalleryItem`）多页条目。
- **官方扩展插件（仅限官方 API 或本地安装清单）**：
  - **Steam**（[LazyTuiHub.Plugin.TuiHub.Steam](../../plugins/LazyTuiHub.Plugin.TuiHub.Steam/)，`compatibleWith` Games/Gallery/Audio）：提供 `SteamGalleryProbe`（识别 `.../760/remote/<appId>/screenshots/...`，解析同级 `screenshots.vdf` 标题与时间戳，并在游戏库激活时经可选 `IGameReferenceLookup` 自动关联对应游戏）与 `SteamScreenshotScanner`（`steam-screenshots` 扫描策略，定位 `userdata/<uid>/760/remote/<appId>/screenshots`）。
  - **GOG**（[LazyTuiHub.Plugin.TuiHub.Gog](../../plugins/LazyTuiHub.Plugin.TuiHub.Gog/)，`compatibleWith` Games/Gallery/Audio）：提供 `GogGalleryProbe`，纯本地解析 `goggame-<id>.info` 清单标记附带画集／截图并关联对应游戏。
  - **Danbooru**（[LazyTuiHub.Plugin.TuiHub.Danbooru](../../plugins/LazyTuiHub.Plugin.TuiHub.Danbooru/)，`compatibleWith` Gallery）：基于 Danbooru 官方 REST JSON API（`/posts.json`、`/posts/{id}.json`、`/profile.json`，遵守 `robots.txt` 与速率限制）提供 `DanbooruCatalog`（支持 `md5:<hash>` 精确查找以驱动一键自动匹配）、`DanbooruAccount`（可选 Basic Auth `username:api_key` 同步 `ordfav:<user>` 收藏并按 MD5 对账）及 `DanbooruFileProbe`（识别 MD5／帖子 ID 文件名）。
- **可选日历足迹联动**：当日历插件（`lazytuihub.plugin.tuihub.calendar`）处于激活态时，图库按 UTC 捕获日期将有明确捕获时间的作品聚合为每日一条全天足迹事件写入 `ICalendarLedger`，避免单图刷屏；停用日历时图库完全不受影响。

### SkiaSharp 图像解码、空间色彩索引与签名媒体端点

| 图像格式 | 尺寸、缩略图与空间色彩特征提取 | 缩略图缓存策略 |
| --- | --- | --- |
| PNG、JPEG、WebP、GIF、BMP | MIT 许可 `SkiaSharp`（`4.159.0`）+ `SkiaSharp.NativeAssets.Linux.NoDependencies`（`4.159.0`）经 `SKCodec` 解码（动图统一取首帧）为 `Rgba8888` + `SKAlphaType.Unpremul`，单次缩放至 `100×100` 完成非预乘主色调 `#RRGGBB` 与 5×5 空间色彩特征提取，并按长边 `<= 560 px` 叠底 `#202020` 输出缩略图。 | 含 WebP 在内的全部受支持格式均统一写入 `<PluginDataDirectory>/thumbnails/<sha256>.jpg`（JPEG `q=84`）；增量重扫在 `(path, file_size, mtime_unix)` 未变且已存在有效特征、MD5 与缩略图时直接跳过哈希与图像解码。 |

- **原生库加载与零商业许可门禁**：MIT 许可的 `SkiaSharp`（`4.159.0`）在 macOS、Linux 与 Windows 7+ x64 上实现无许可密钥、零 `NuGetAudit` 告警的 PNG/JPEG/WebP/GIF/BMP 统一解码与缩略图生成；宿主 `PluginAssemblies` 挂载 `AssemblyLoadContext.Default.ResolvingUnmanagedDll`，通过 `AssemblyDependencyResolver` 自动解析插件私有原生依赖。
- **5×5 空间色块模糊检索**：缩略图管线单次解码顺带提取固定 `450 B`（`25 × 18` `uint8`）的 `spatial_palette` 特征存入 `assets` 表，锚定 18 色固定语义色板（4 阶无彩色、12 核心色相、暖肤、棕褐），在标准各向同性 OKLab 感知空间（`sigma = 0.15`）按非预乘不透明度加权并除以每格 `400` 像素归一化，使透明底 PNG/WebP 留白自然衰减趋零而不误匹配纯黑或纯白。查询接口（`color_grid`，25 字符 ASCII `.` 通配与 `0`–`9`/`a`–`h`）在按账户懒加载的内存特征缓存上执行 4 邻域容差（`lambda = 0.75`）、`L_2^2` 均方防偏科距离、`D_max = 0.75` 噪音截断与 Top-200 有界最大堆 Early-Exit 剪枝。
- **组合筛选与多页同页原子性**：确定性筛选（`scope`、开放式 `category`、`creator`、`tag`、`game_id`）、文本搜索（`query`）与物理单页条件（`aspect_bucket`、`origin_id`、`color_grid`）在 `QueryGalleryItems` 中按 `AND` 交集组合；针对多页套图，物理单页条件必须在同一张 `asset` 页面上原子满足，按所有命中页中的最小距离排序并在 `GalleryItemSummary` 返回 `matched_page_index`。
- **媒体端点与访问隔离**：`GET`/`HEAD /api/plugins/lazytuihub.plugin.tuihub.gallery/media/thumbnails/{assetId}` 与 `.../originals/{assetId}` 支持 HTTP Range、`ETag` 与逐条目 `ResourceAccess` 读权限校验。启用 `Access:Enabled=true` 时，Proto 响应通过 `IMediaTicketService` 为媒体路径签发短生命周期单资源只读 `?ticket=` 票据（[账户身份](2026-11-19-mvp-account-identity.zh.md)）。

### Proto AIP API、Web UI 与 CLI 一致性

图库在 `/api/plugins/lazytuihub.plugin.tuihub.gallery/v1/*` 暴露 15 个 RPC 的 Proto + Google AIP `GalleryService`（[gallery_service.proto](../../plugins/LazyTuiHub.Plugin.TuiHub.Gallery/Api/Protos/lazytuihub/gallery/v1/gallery_service.proto)）、全局搜索接入（`PluginRegistration.Search`）、`--command gallery` CLI 能力以及独立 Spectrum 2 Web UI（[Gallery Web](../../plugins/LazyTuiHub.Plugin.TuiHub.Gallery/web/)），以核心机制视图（`全部`、`本地`、`在线`、`多页套图`、`待匹配`、`收藏`、`来源与账号`）与动态 `分类` 胶囊组织导航，支持瀑布流、网格、`TableView`、多页灯箱（`ArrowLeft`/`ArrowRight`/`Escape` 与 `1:1` 缩放）、多选合并套图、检查器一键 `自动匹配`／`匹配资料库`／来源观测／手动锁定字段／开放式 `分类` 编辑、游戏关联、URL 筛选同步（`?q=&aspect=&category=&creator=&tag=&game=&origin=&sort=&grid=&item=`）以及顶栏 5×5 **色彩构图** Popover（详见 [MVP Web 前端](2026-12-11-mvp-web-frontend.zh.md)）。

```sh
mise run run -- --command gallery --action inspect
mise run run -- --command gallery --action scan --root /path/to/artworks --scanner discover
```

## 关键设计取舍

- **主插件核心机制与官方扩展解耦**：与游戏库一致，将具体平台规则从图库主包剥离后，停用 Steam、GOG 或 Danbooru 均不影响主插件运行；官方扩展严格限定于拥有官方 API 或本地清单的平台（不引入非官方站点爬虫）。
- **不预设相机 EXIF 时间轴**：区别于依赖相机拍摄时间与地理位置的相册工具，图库默认按入库顺序与画幅／分类／画师／标签／关联游戏维度组织，仅在来源明确提供可信时间戳（如 Steam `screenshots.vdf` 或截图文件名时间戳）时写入 `capture_time`。
- **非破坏性移除来源**：移除目录或账号连接仅清理对应观测记录而保留用户整理的条目元数据与已关联资料库快照，避免临时断盘或断开账号造成整理成果丢失。

## 开放项与目标范围

自动化测试覆盖 `_p0`/`_p1` 多页折叠、Steam `screenshots.vdf` 与 `steam-screenshots` 扫描及游戏关联、GOG `goggame-*.info` 探针、Danbooru 回环 REST API MD5 自动匹配与收藏对账及字段覆盖优先级、SHA-256 移动去重、合并／拆分套图、`SkiaSharp` WebP/PNG 缩略图与原图输出、5×5 空间 OKLab 模糊搜图（4 邻域召回、噪音截断、多色 `L_2^2` 防偏科排序、线稿抗均值、透明通道隔离、多页同页原子筛选与 `matched_page_index` 返回、非法 `color_grid` 校验）、全局搜索以及 `Access:Enabled=true` 下签名媒体票据的鉴权与撤权失效验证（[GalleryPluginTests](../../tests/LazyTuiHub.Tests/Gallery/GalleryPluginTests.cs)）。本基准版暂不包含感知哈希近似查重、非官方站点爬虫与 AI 自动打标。
