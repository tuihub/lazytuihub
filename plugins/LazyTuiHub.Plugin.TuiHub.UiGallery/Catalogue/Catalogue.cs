using LazyTuiHub.Plugin.TuiHub.UiGallery.Examples;
using LazyTuiHub.Sdk.Ui;

namespace LazyTuiHub.Plugin.TuiHub.UiGallery;

internal static class Catalogue
{
    public static Category[] Categories { get; } =
    [
        new(
            "Foundations",
            "Design with a common vocabulary of type, color, symbols and spacing.",
            [
                new("type", "Typography", typeof(UiText), "Compare the semantic type scale.", TypeScale.Build),
                new(
                    "colors",
                    "Colors & tones",
                    typeof(UiTextStyle),
                    "Communicate status through semantic color.",
                    SemanticColor.Build
                ),
                new(
                    "symbols",
                    "Symbols",
                    typeof(UiSymbols),
                    "Use a semantic symbol alongside its accessible label.",
                    Symbols.Build,
                    "icons"
                ),
                new("spacing", "Spacing", typeof(UiGroup), "Compare space within and between groups.", Spacing.Build),
            ]
        ),
        new(
            "Layout",
            "Arrange arbitrary children and compare the space they receive.",
            [
                new("stack", "Stack", typeof(UiGroup), "Order children vertically.", Composition.Stack),
                new(
                    "row",
                    "Row",
                    typeof(UiGroup),
                    "Lay out a row that becomes a stack when space runs out.",
                    Composition.Row
                ),
                new(
                    "wrap",
                    "Wrap",
                    typeof(UiGroup),
                    "Wrap children at their intrinsic widths.",
                    Composition.Wrap,
                    "flex flow"
                ),
                new(
                    "grid",
                    "Grid",
                    typeof(UiGroup),
                    "Distribute children across equal-width tracks.",
                    Composition.Grid
                ),
                new(
                    "frame",
                    "Frame & alignment",
                    typeof(UiFrame),
                    "Anchor children and control their insets.",
                    FrameExamples.Build,
                    "padding"
                ),
                new(
                    "divider",
                    "Divider",
                    typeof(UiDivider),
                    "Separate adjacent sections.",
                    Surfaces.Divider,
                    "separator"
                ),
            ]
        ),
        new(
            "Actions",
            "Invoke commands and organize related actions.",
            [
                new(
                    "buttons",
                    "Button",
                    typeof(UiButton),
                    "Invoke a command using a labeled or symbolic button.",
                    Buttons.Build,
                    "buttons prominent disabled"
                ),
                new(
                    "menus",
                    "Menu",
                    typeof(UiMenu),
                    "Offer commands in a pull-down or contextual menu.",
                    Menus.Build,
                    "context menu dropdown"
                ),
                new(
                    "actions",
                    "Action group",
                    typeof(UiActionGroup),
                    "Keep primary and frequent commands accessible at smaller widths.",
                    Actions.Build,
                    "overflow"
                ),
            ]
        ),
        new(
            "Forms & inputs",
            "Enter, select and validate values.",
            [
                new(
                    "text",
                    "Text input",
                    typeof(UiInput),
                    "Edit a single line of text.",
                    Inputs.Fields,
                    "password secure validation"
                ),
                new("textarea", "Textarea", typeof(UiInput), "Edit multiline text.", Inputs.Multiline, "text area"),
                new(
                    "search",
                    "Search field",
                    typeof(UiInput),
                    "Filter a collection by typing or clearing a query.",
                    Inputs.Search
                ),
                new(
                    "tags",
                    "Tag input",
                    typeof(UiInput),
                    "Add and remove individual tokens.",
                    Inputs.Tags,
                    "chips tokens"
                ),
                new(
                    "folder",
                    "Folder input",
                    typeof(UiInput),
                    "Select a local directory with the system folder chooser.",
                    FormExamples.Folder
                ),
                new(
                    "select",
                    "Select",
                    typeof(UiPicker),
                    "Choose one value from a pop-up menu.",
                    Choices.Build,
                    "dropdown combobox"
                ),
                new(
                    "radio",
                    "Radio group",
                    typeof(UiPicker),
                    "Choose one of several visible alternatives.",
                    SelectionControls.Radio
                ),
                new(
                    "segmented",
                    "Segmented control",
                    typeof(UiPicker),
                    "Choose between adjacent options.",
                    SelectionControls.Segments
                ),
                new(
                    "checkbox",
                    "Checkbox",
                    typeof(UiToggle),
                    "Select independent options.",
                    SelectionControls.Checkbox
                ),
                new(
                    "switch",
                    "Switch",
                    typeof(UiToggle),
                    "Apply a Boolean preference immediately.",
                    SelectionControls.Switch
                ),
                new("slider", "Slider", typeof(UiNumberInput), "Drag to adjust a numeric value.", NumberInputs.Slider),
                new(
                    "stepper",
                    "Stepper",
                    typeof(UiNumberInput),
                    "Increment or decrement a numeric value.",
                    NumberInputs.Stepper
                ),
                new(
                    "form",
                    "Form layout",
                    typeof(UiForm),
                    "Align fields of different kinds in one form.",
                    FormExamples.Form
                ),
            ]
        ),
        new(
            "Data display",
            "Present text, surfaces, collections and their properties.",
            [
                new(
                    "labels",
                    "Text & label",
                    typeof(UiText),
                    "Give content a name with optional supporting symbols.",
                    Labels.Build
                ),
                new(
                    "badges",
                    "Badge",
                    typeof(UiBadge),
                    "Mark status or counts in a compact label.",
                    StatusExamples.Badges
                ),
                new(
                    "card",
                    "Card",
                    typeof(UiCard),
                    "Keep related content together in a titled surface.",
                    Surfaces.Card
                ),
                new(
                    "disclosure",
                    "Disclosure",
                    typeof(UiDisclosure),
                    "Expand or collapse a section in place.",
                    Surfaces.Disclosure,
                    "accordion collapsible"
                ),
                new("code", "Code block", typeof(UiCode), "Read or copy a source example.", CodeBlock.Build),
                new(
                    "records",
                    "Record row",
                    typeof(UiRecordCard),
                    "Show a structured record with actions.",
                    Records.Build
                ),
                new(
                    "properties",
                    "Description list",
                    typeof(UiDescriptionList),
                    "Align property names, values and their sources.",
                    Collections.Properties,
                    "key value attributes"
                ),
                new(
                    "list",
                    "List",
                    typeof(UiList),
                    "Select one or several rows by their stable keys.",
                    Collections.List
                ),
                new("table", "Table", typeof(UiTable), "Compare records across sortable columns.", Collections.Table),
            ]
        ),
        new(
            "Navigation",
            "Move between locations, panels and window commands.",
            [
                new(
                    "breadcrumbs",
                    "Breadcrumbs",
                    typeof(UiBreadcrumbs),
                    "Follow the ancestors of the current location.",
                    NavigationExamples.Breadcrumbs
                ),
                new(
                    "tabs",
                    "Tabs",
                    typeof(UiTabs),
                    "Switch panels within the same object.",
                    NavigationExamples.TabStyles,
                    "tab bar strip"
                ),
                new(
                    "link",
                    "Link",
                    typeof(UiPageLink),
                    "Open a workspace destination or an external resource.",
                    NavigationExamples.Links,
                    "external link UiExternalLink"
                ),
                new(
                    "pagination",
                    "Pagination",
                    typeof(UiPagination),
                    "Read adjacent pages in an ordered collection.",
                    NavigationExamples.Pagination,
                    "previous next"
                ),
                new(
                    "sidebar",
                    "Sidebar",
                    typeof(UiFilter),
                    "Select a collection or workspace destination.",
                    WorkspaceChrome.Sidebar
                ),
                new(
                    "toolbar",
                    "Toolbar",
                    typeof(UiPageContent),
                    "Operate on a window, collection or current selection.",
                    WorkspaceChrome.Toolbar
                ),
            ]
        ),
        new(
            "Feedback & overlays",
            "Communicate state or bring a focused task into view.",
            [
                new(
                    "banners",
                    "Alert & banner",
                    typeof(UiNotice),
                    "Present inline status and recovery actions.",
                    StatusExamples.Banners
                ),
                new(
                    "toast",
                    "Toast",
                    typeof(UiToast),
                    "Show a dismissible status message with optional recovery.",
                    StatusExamples.Toast
                ),
                new(
                    "progress",
                    "Progress & loading",
                    typeof(UiProgress),
                    "Communicate known and unknown durations.",
                    Progress.Both,
                    "spinner"
                ),
                new(
                    "empty",
                    "Empty state",
                    typeof(UiEmptyState),
                    "Offer a next action when a collection has no items.",
                    StatusExamples.Empty,
                    "blank slate no results"
                ),
                new(
                    "popover",
                    "Popover",
                    typeof(UiPopover),
                    "Attach a temporary panel to its trigger.",
                    Surfaces.Popover
                ),
                new(
                    "sheet",
                    "Modal sheet",
                    typeof(UiAction),
                    "Collect values or a lookup result in a scoped window sheet.",
                    ModalForm.Examples,
                    "modal form lookup sheet"
                ),
                new(
                    "confirm",
                    "Confirmation dialog",
                    typeof(UiAction),
                    "Explain the effect of a destructive command before committing it.",
                    ModalForm.Confirmation,
                    "alert dialog"
                ),
            ]
        ),
        new(
            "Workspace shell",
            "Explore how collection, detail and inspector regions work together.",
            [
                new(
                    "split",
                    "Master\u2013detail split",
                    typeof(UiWorkspacePane),
                    "Select a record, open its detail and return to the collection.",
                    WorkspaceChrome.Split
                ),
                new(
                    "inspector",
                    "Inspector pane",
                    typeof(UiInspector),
                    "Inspect the selection alongside a collection.",
                    WorkspaceChrome.Inspector
                ),
            ],
            Architecture: true
        ),
        new(
            "Domain kits",
            "Reuse views with article, game or source semantics.",
            [
                new(
                    "article-blocks",
                    "Article reader",
                    typeof(UiArticle),
                    "Read structured articles and original-source links.",
                    ArticleBlocks.Build
                ),
                new(
                    "posters",
                    "Media posters & shelf",
                    typeof(UiPoster),
                    "Recognize artwork, installation evidence and alternative titles.",
                    Posters.Build,
                    "",
                    Posters.Open
                ),
                new(
                    "field",
                    "Metadata provenance",
                    typeof(UiInput),
                    "Compare a source value with a personal override.",
                    SourceField.Build
                ),
            ],
            Architecture: true
        ),
        new(
            "Page templates",
            "Explore complete pages, including their commands, data and return paths.",
            [
                new(
                    "reader",
                    "Reader",
                    typeof(UiPageContent),
                    "Browse and read a publication.",
                    Reader.Build,
                    "",
                    Reader.Open
                ),
                new(
                    "library",
                    "Game library",
                    typeof(UiPageContent),
                    "Browse artwork, inspect a title and edit its metadata.",
                    Library.Build,
                    "",
                    Library.Open
                ),
                new(
                    "editor",
                    "Metadata editor",
                    typeof(UiAction),
                    "Edit source-aware values and save or cancel changes.",
                    Editor.Build,
                    "",
                    Editor.Open
                ),
                new(
                    "sources",
                    "Source settings",
                    typeof(UiPageContent),
                    "Inspect and change source connections.",
                    Sources.Build,
                    "",
                    Sources.Open
                ),
            ],
            Architecture: true
        ),
    ];
}
