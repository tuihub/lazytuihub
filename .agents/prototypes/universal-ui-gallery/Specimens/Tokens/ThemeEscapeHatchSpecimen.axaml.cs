using Avalonia;
using Avalonia.Controls;

namespace LazyTuiHub.UniversalUi.Gallery.Specimens.Tokens;

public partial class ThemeEscapeHatchSpecimen : UserControl
{
    public ThemeEscapeHatchSpecimen()
    {
        InitializeComponent();
        ActualThemeVariantChanged += (_, _) => ApplyThemeSnapshot();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ApplyThemeSnapshot();
    }

    private void ApplyThemeSnapshot()
    {
        var theme = UniversalTheme.Of(this);
        ThemeSnapshotCard.Background = theme.SurfaceBrush;
        ThemeSnapshotCard.BorderBrush = theme.AccentBrush;
        ThemeSnapshotCard.CornerRadius = theme.CardRadius;
        ThemeSummary.Text = $"Design: {theme.Design} · Mode: {(theme.IsDark ? "Dark" : "Light")}";
        ThemeMetrics.Text =
            $"ControlHeight={theme.ControlHeight}  ControlRadius={theme.ControlRadius.TopLeft}  CardRadius={theme.CardRadius.TopLeft}  SpaceMd={theme.SpaceMd}";
    }
}
