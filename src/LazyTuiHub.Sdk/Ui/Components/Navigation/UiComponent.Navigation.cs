using System.Text.Json.Serialization;

namespace LazyTuiHub.Sdk.Ui;

[JsonDerivedType(typeof(UiPageLink), "pageLink")]
[JsonDerivedType(typeof(UiExternalLink), "externalLink")]
[JsonDerivedType(typeof(UiBreadcrumbs), "breadcrumbs")]
[JsonDerivedType(typeof(UiPagination), "pagination")]
[JsonDerivedType(typeof(UiTabs), "tabs")]
[JsonDerivedType(typeof(UiWorkspacePane), "workspacePane")]
[JsonDerivedType(typeof(UiWindowLink), "windowLink")]
public abstract partial record UiComponent;
