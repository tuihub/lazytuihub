using System.Text.Json;
using Avalonia.Styling;
using LazyTuiHub.UniversalUi;
using Microsoft.Extensions.Logging;

namespace LazyTuiHub.Desktop;

public sealed partial class DesktopAppearance
{
    private const string RestartNotice = "The new design system will take effect the next time you start LazyTuiHub.";
    private readonly AppearanceSettings settings;
    private readonly ILogger<DesktopAppearance> logger;
    private DesktopApp? application;
    private UniversalDesign? installedDesign;
    private string? loadError;

    public AppearancePreferences Preferences { get; private set; } = new();
    public UniversalDesign EffectiveDesign => installedDesign ?? UniversalStyles.ResolveDesign(Preferences.Design);
    public bool RestartRequired =>
        installedDesign is { } current && UniversalStyles.ResolveDesign(Preferences.Design) != current;
    public bool IsDarkTheme =>
        Preferences.Color switch
        {
            ColorMode.Dark => true,
            ColorMode.Light => false,
            _ => application?.ActualThemeVariant == ThemeVariant.Dark,
        };
    public string Status { get; private set; } = string.Empty;
    public string? LoadError
    {
        get => loadError;
        private set
        {
            if (string.Equals(loadError, value, StringComparison.Ordinal))
                return;
            loadError = value;
            LoadErrorChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? LoadErrorChanged;

    public DesktopAppearance(AppearanceSettings settings, ILogger<DesktopAppearance> logger)
    {
        this.settings = settings;
        this.logger = logger;
        Load();
    }

    public void Initialize(DesktopApp app)
    {
        if (application is not null)
            return;
        var design = UniversalStyles.ResolveDesign(Preferences.Design);
        app.Styles.Add(UniversalStyles.CreateTheme(design));
        installedDesign = design;
        application = app;
        ApplyImmediatePreferences();
    }

    public void AttachWorkspace(string? database)
    {
        if (!settings.UseWorkspace(database))
            return;
        if (database is not null)
            Load();
        else
        {
            LoadError = null;
            Status = RestartRequired ? RestartNotice : string.Empty;
        }
        ApplyImmediatePreferences();
    }

    public bool Change(AppearancePreferences preferences)
    {
        settings.Save(preferences);
        Preferences = preferences;
        LoadError = null;
        ApplyImmediatePreferences();
        Status = RestartRequired ? RestartNotice : string.Empty;
        return RestartRequired;
    }

    private void Load()
    {
        try
        {
            Preferences = settings.Load();
            LoadError = null;
            Status = RestartRequired ? RestartNotice : string.Empty;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            LoadError = error.Message;
            Status = $"Could not load appearance settings: {error.Message}";
            LogSettingsFailure(logger, error);
        }
    }

    private void ApplyImmediatePreferences()
    {
        if (application is null)
            return;
        application.RequestedThemeVariant = Preferences.Color switch
        {
            ColorMode.Light => ThemeVariant.Light,
            ColorMode.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default,
        };
        UniversalMotion.SetReducedMotion(application, Preferences.ReduceMotion);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not load desktop appearance settings.")]
    private static partial void LogSettingsFailure(ILogger logger, Exception exception);
}
