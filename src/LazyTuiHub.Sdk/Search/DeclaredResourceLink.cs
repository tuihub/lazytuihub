namespace LazyTuiHub.Sdk;

public sealed record DeclaredResourceLink
{
    public ResourceNode? Resource { get; }
    public ResourceNodeScope Scope { get; }
    public string PathPattern { get; }
    public string PageId { get; }
    public string SubPathTemplate { get; }

    public DeclaredResourceLink(
        ResourceNode resource,
        string pageId,
        string subPathTemplate,
        string? relativePattern = null
    )
    {
        ArgumentNullException.ThrowIfNull(resource);
        Resource = resource;
        Scope = resource.Scope;
        var basePath = string.Join('/', resource.TemplateSegments());
        PathPattern = CombinePath(basePath, relativePattern);
        PageId = pageId;
        SubPathTemplate = subPathTemplate;
    }

    private DeclaredResourceLink(ResourceNodeScope scope, string pathPattern, string pageId, string subPathTemplate)
    {
        Scope = scope;
        PathPattern = pathPattern;
        PageId = pageId;
        SubPathTemplate = subPathTemplate;
    }

    public static DeclaredResourceLink ForPattern(
        ResourceNodeScope scope,
        string pathPattern,
        string pageId,
        string subPathTemplate
    ) => new(scope, pathPattern, pageId, subPathTemplate);

    private static string CombinePath(string basePath, string? relativePattern)
    {
        if (string.IsNullOrEmpty(relativePattern))
            return basePath;
        return string.IsNullOrEmpty(basePath) ? relativePattern : $"{basePath}/{relativePattern}";
    }
}
