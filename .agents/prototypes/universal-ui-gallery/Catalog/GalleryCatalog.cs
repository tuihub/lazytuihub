using LazyTuiHub.UniversalUi.Gallery.Specimens.Actions;
using LazyTuiHub.UniversalUi.Gallery.Specimens.Collections;
using LazyTuiHub.UniversalUi.Gallery.Specimens.Feedback;
using LazyTuiHub.UniversalUi.Gallery.Specimens.Inputs;
using LazyTuiHub.UniversalUi.Gallery.Specimens.Lists;
using LazyTuiHub.UniversalUi.Gallery.Specimens.Scaffolds;
using LazyTuiHub.UniversalUi.Gallery.Specimens.Tokens;

namespace LazyTuiHub.UniversalUi.Gallery.Catalog;

internal static class GalleryCatalog
{
    private const string TokensGroup = "Tokens & Typography";
    private const string ScaffoldsGroup = "Layout Scaffolds";
    private const string ActionsGroup = "Actions & Dialogs";
    private const string InputsGroup = "Inputs & Forms";
    private const string ListsGroup = "Lists & Cards";
    private const string FeedbackGroup = "Feedback & Empty States";

    internal static IReadOnlyList<SpecimenDefinition> Definitions { get; } =
    [
        new(
            "typography",
            TokensGroup,
            "Typography",
            "中英文混排与八个正式字阶 / Mixed Chinese-English text and eight public typography roles",
            UniversalSymbol.Info,
            () => new TypographySample(),
            "Typography"
        ),
        new(
            "spacing",
            TokensGroup,
            "Spacing",
            "真实设计间距资源 / Actual design spacing resources",
            UniversalSymbol.Info,
            () => new SpacingSample(),
            "Spacing"
        ),
        new(
            "color-roles",
            TokensGroup,
            "Color roles",
            "随明暗变化的正式语义画刷 / Public theme-aware semantic brushes",
            UniversalSymbol.Info,
            () => new ColorRolesSample(),
            "ColorRoles"
        ),
        new(
            "symbol-icon",
            TokensGroup,
            "SymbolIcon",
            "正式语义图标全集及三档尺寸 / Complete public symbol set and sizes",
            UniversalSymbol.Search,
            () => new SymbolIconSample(),
            "SymbolIcon"
        ),
        new(
            "theme-escape-hatch",
            TokensGroup,
            "UniversalTheme & DesignContent",
            "自定义组件的主题上下文与按需多设计兜底容器 / Theme snapshot and lazy per-design container for custom plugin widgets",
            UniversalSymbol.AutoFix,
            () => new ThemeEscapeHatchSample(),
            "ThemeEscapeHatch"
        ),
        new(
            "app-shell-scaffold",
            ScaffoldsGroup,
            "AppShellScaffold",
            "全局导航、底部入口与横幅 / Global navigation, footer destinations and banner",
            UniversalSymbol.NavigationMenu,
            () => new AppShellScaffoldSample(),
            "AppShellScaffold"
        ),
        new(
            "workspace-scaffold",
            ScaffoldsGroup,
            "WorkspaceScaffold",
            "导航、画布、检查器及模态抽屉 / Navigation, canvas, inspector and drawer",
            UniversalSymbol.SidebarLeft,
            () => new WorkspaceScaffoldSample(),
            "WorkspaceScaffold"
        ),
        new(
            "page-scaffold",
            ScaffoldsGroup,
            "PageScaffold",
            "统一页头、搜索、工具栏、状态与主体 / Header, search, actions, state and body",
            UniversalSymbol.ListView,
            () => new PageScaffoldSample(),
            "PageScaffold"
        ),
        new(
            "drawer-form-scaffold",
            ScaffoldsGroup,
            "DrawerFormScaffold",
            "固定页头与操作区、可滚动字段 / Fixed header and actions with scrollable fields",
            UniversalSymbol.Edit,
            () => new DrawerFormScaffoldSample(),
            "DrawerFormScaffold"
        ),
        new(
            "navigation-list",
            ScaffoldsGroup,
            "NavigationList",
            "分组侧栏列表、跨分组单选互斥与固定底部槽位 / Grouped sidebar navigation with cross-section exclusion and sticky footer",
            UniversalSymbol.SidebarLeft,
            () => new NavigationListSample(),
            "NavigationList"
        ),
        new(
            "action-button",
            ActionsGroup,
            "ActionButton",
            "标准 Button 内容、命令、语义与视觉强调 / Standard Button content, commands, role and emphasis",
            UniversalSymbol.Add,
            () => new ActionButtonSample(),
            "ActionButton"
        ),
        new(
            "command-bar",
            ActionsGroup,
            "CommandBar",
            "透明自适应工具栏，按设计与空间自动收纳溢出按钮 / Unstyled adaptive toolbar with design-aware overflow into More",
            UniversalSymbol.MoreHorizontal,
            () => new CommandBarSample(),
            "CommandBar"
        ),
        new(
            "confirmation",
            ActionsGroup,
            "Confirmation",
            "安全取消、初焦、默认动作与捕获的命令目标 / Safe cancellation, focus, default action and captured target",
            UniversalSymbol.Warning,
            () => new ConfirmationSample(),
            "Confirmation"
        ),
        new(
            "field",
            InputsGroup,
            "Field",
            "与输入关联的标签、说明、错误与辅助动作 / Label, description, error and accessory",
            UniversalSymbol.Edit,
            () => new FieldSample(),
            "Field"
        ),
        new(
            "search-field",
            InputsGroup,
            "SearchField",
            "标准 TextBox 的搜索与清空 / Search and clear using standard TextBox binding",
            UniversalSymbol.Search,
            () => new SearchFieldSample(),
            "SearchField"
        ),
        new(
            "token-field",
            InputsGroup,
            "TokenField",
            "稳定输入框及可键盘增删的标签 / Stable editor and keyboard-editable tokens",
            UniversalSymbol.Filter,
            () => new TokenFieldSample(),
            "TokenField"
        ),
        new(
            "card",
            ListsGroup,
            "Card",
            "静态内容表面 / Static content surface",
            UniversalSymbol.Info,
            () => new CardSample(),
            "Card"
        ),
        new(
            "interactive-card",
            ListsGroup,
            "InteractiveCard",
            "整卡命令、键盘焦点与选中状态 / Whole-card command, focus and selection",
            UniversalSymbol.GridView,
            () => new InteractiveCardSample(),
            "InteractiveCard"
        ),
        new(
            "list-tile",
            ListsGroup,
            "ListTile",
            "前导、标题、描述、尾随与徽章 / Leading, title, description, trailing and badge",
            UniversalSymbol.ListView,
            () => new ListTileSample(),
            "ListTile"
        ),
        new(
            "badge",
            ListsGroup,
            "Badge",
            "语义徽章与状态标签，随设计系统自适应形态 / Semantic count, status and tag badge adapted to the active design",
            UniversalSymbol.Info,
            () => new BadgeSample(),
            "Badge"
        ),
        new(
            "expansion-tile",
            ListsGroup,
            "ExpansionTile",
            "标准 Expander 生命周期 / Standard Expander lifecycle",
            UniversalSymbol.ChevronDown,
            () => new ExpansionTileSample(),
            "ExpansionTile"
        ),
        new(
            "segmented-selector",
            ListsGroup,
            "SegmentedSelector",
            "同一上下文中的单选范围或模式 / Single selection of a range or mode",
            UniversalSymbol.Filter,
            () => new SegmentedSelectorSample(),
            "SegmentedSelector"
        ),
        new(
            "aspect-ratio-box",
            ListsGroup,
            "AspectRatioBox",
            "维持子内容的宽高比 / Preserve the child aspect ratio",
            UniversalSymbol.GridView,
            () => new AspectRatioBoxSample(),
            "AspectRatioBox"
        ),
        new(
            "remote-image",
            ListsGroup,
            "RemoteImage",
            "真实本地资源加载与失败占位 / Actual bundled image loading and failure placeholder",
            UniversalSymbol.Folder,
            () => new RemoteImageSample(),
            "RemoteImage"
        ),
        new(
            "auto-height-grid",
            ListsGroup,
            "AutoHeightGridLayout",
            "按实际列宽测量并支持集合键盘导航 / Measure using actual column width and preserve collection keyboard navigation",
            UniversalSymbol.GridView,
            () => new AutoHeightGridLayoutSample(),
            "AutoHeightGridLayout"
        ),
        new(
            "status-banner",
            FeedbackGroup,
            "StatusBanner",
            "驻留非模态反馈、动作与关闭 / Persistent nonmodal feedback, action and dismissal",
            UniversalSymbol.Info,
            () => new StatusBannerSample(),
            "StatusBanner"
        ),
        new(
            "toast-host",
            FeedbackGroup,
            "ToastHost",
            "实际 ToastService 的瞬态通知 / Transient notifications from the real ToastService",
            UniversalSymbol.Info,
            () => new ToastHostSample(),
            "ToastHost"
        ),
        new(
            "empty-state",
            FeedbackGroup,
            "EmptyState",
            "空状态说明与下一步动作 / Empty-state explanation and next actions",
            UniversalSymbol.Search,
            () => new EmptyStateSample(),
            "EmptyState"
        ),
        new(
            "progress-indicator",
            FeedbackGroup,
            "ProgressIndicator",
            "标准范围与不确定进度 / Standard range and indeterminate progress",
            UniversalSymbol.Refresh,
            () => new ProgressIndicatorSample(),
            "ProgressIndicator"
        ),
    ];

    internal static IReadOnlyList<GalleryEntry> CreateEntries() =>
        Definitions
            .Select(definition => new GalleryEntry(
                definition.Id,
                definition.Group,
                definition.Title,
                definition.Summary,
                definition.Symbol,
                definition.Create(),
                SampleSources.Read(definition.SourceStem + "Specimen.axaml"),
                SampleSources.Read(definition.SourceStem + "Sample.cs")
            ))
            .ToArray();
}
