namespace LazyTuiHub.Sdk;

public sealed record ClientAuthDescriptor(string Mode, string ProviderId, string DisplayName = "", string LoginUri = "")
{
    public const string NoneMode = "none";
    public const string FormMode = "form";
    public const string RedirectMode = "redirect";
}
