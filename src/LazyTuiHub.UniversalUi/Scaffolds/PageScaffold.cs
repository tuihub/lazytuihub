using System.Collections;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Metadata;

namespace LazyTuiHub.UniversalUi;

/// <summary>A page header, adaptive search and command row, status slots and a bounded body.</summary>
public sealed partial class PageScaffold : TemplatedControl
{
    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<PageScaffold, string?>(
        nameof(Title),
        null
    );
    public static readonly StyledProperty<string?> SubtitleProperty = AvaloniaProperty.Register<PageScaffold, string?>(
        nameof(Subtitle),
        null
    );
    public static readonly StyledProperty<Control?> HeaderLeadingProperty = AvaloniaProperty.Register<
        PageScaffold,
        Control?
    >(nameof(HeaderLeading), null);
    public static readonly StyledProperty<Control?> SearchProperty = AvaloniaProperty.Register<PageScaffold, Control?>(
        nameof(Search),
        null
    );
    public static readonly StyledProperty<CommandBar?> CommandBarProperty = AvaloniaProperty.Register<
        PageScaffold,
        CommandBar?
    >(nameof(CommandBar), null);
    public static readonly StyledProperty<Control?> FilterBarProperty = AvaloniaProperty.Register<
        PageScaffold,
        Control?
    >(nameof(FilterBar), null);
    public static readonly StyledProperty<Control?> BannerProperty = AvaloniaProperty.Register<PageScaffold, Control?>(
        nameof(Banner),
        null
    );
    public static readonly StyledProperty<bool> IsBusyProperty = AvaloniaProperty.Register<PageScaffold, bool>(
        nameof(IsBusy),
        false
    );
    public static readonly StyledProperty<bool> IsEmptyProperty = AvaloniaProperty.Register<PageScaffold, bool>(
        nameof(IsEmpty),
        false
    );
    public static readonly StyledProperty<Control?> EmptyContentProperty = AvaloniaProperty.Register<
        PageScaffold,
        Control?
    >(nameof(EmptyContent), null);
    public static readonly StyledProperty<Control?> BodyProperty = AvaloniaProperty.Register<PageScaffold, Control?>(
        nameof(Body),
        null
    );
    public static readonly StyledProperty<PageBodyLayout> BodyLayoutProperty = AvaloniaProperty.Register<
        PageScaffold,
        PageBodyLayout
    >(nameof(BodyLayout), PageBodyLayout.Fill);
    public static readonly StyledProperty<double> BodyMaxWidthProperty = AvaloniaProperty.Register<
        PageScaffold,
        double
    >(nameof(BodyMaxWidth), double.NaN);

    static PageScaffold() =>
        TemplateProperty.OverrideDefaultValue<PageScaffold>(
            new FuncControlTemplate<PageScaffold>((owner, _) => owner.BuildTemplate())
        );

    public string? Title
    {
        get => GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }
    public string? Subtitle
    {
        get => GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }
    public Control? HeaderLeading
    {
        get => GetValue(HeaderLeadingProperty);
        set => SetValue(HeaderLeadingProperty, value);
    }
    public Control? Search
    {
        get => GetValue(SearchProperty);
        set => SetValue(SearchProperty, value);
    }
    public CommandBar? CommandBar
    {
        get => GetValue(CommandBarProperty);
        set => SetValue(CommandBarProperty, value);
    }
    public Control? FilterBar
    {
        get => GetValue(FilterBarProperty);
        set => SetValue(FilterBarProperty, value);
    }
    public Control? Banner
    {
        get => GetValue(BannerProperty);
        set => SetValue(BannerProperty, value);
    }
    public bool IsBusy
    {
        get => GetValue(IsBusyProperty);
        set => SetValue(IsBusyProperty, value);
    }
    public bool IsEmpty
    {
        get => GetValue(IsEmptyProperty);
        set => SetValue(IsEmptyProperty, value);
    }
    public Control? EmptyContent
    {
        get => GetValue(EmptyContentProperty);
        set => SetValue(EmptyContentProperty, value);
    }

    [Content]
    public Control? Body
    {
        get => GetValue(BodyProperty);
        set => SetValue(BodyProperty, value);
    }
    public PageBodyLayout BodyLayout
    {
        get => GetValue(BodyLayoutProperty);
        set => SetValue(BodyLayoutProperty, value);
    }

    /// <summary>Optional maximum width for Form and Reading body layouts; defaults to 720 DIP when NaN.</summary>
    public double BodyMaxWidth
    {
        get => GetValue(BodyMaxWidthProperty);
        set => SetValue(BodyMaxWidthProperty, value);
    }
}
