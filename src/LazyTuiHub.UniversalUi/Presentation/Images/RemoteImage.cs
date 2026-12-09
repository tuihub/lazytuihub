using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Media;

namespace LazyTuiHub.UniversalUi;

/// <summary>Asynchronous HTTP, file or avares image with cancellation, a placeholder and consumer-owned bitmap lifetime.</summary>
public sealed partial class RemoteImage : TemplatedControl
{
    private const int DefaultDecodeWidth = 360;
    public static readonly StyledProperty<string?> SourceProperty = AvaloniaProperty.Register<RemoteImage, string?>(
        nameof(Source)
    );
    public static readonly StyledProperty<int> DecodeWidthProperty = AvaloniaProperty.Register<RemoteImage, int>(
        nameof(DecodeWidth),
        DefaultDecodeWidth,
        validate: value => value > 0
    );
    public static readonly StyledProperty<Stretch> StretchProperty = Image.StretchProperty.AddOwner<RemoteImage>();
    public static readonly StyledProperty<string?> AlternativeTextProperty = AvaloniaProperty.Register<
        RemoteImage,
        string?
    >(nameof(AlternativeText));
    public static readonly StyledProperty<object?> PlaceholderProperty = AvaloniaProperty.Register<
        RemoteImage,
        object?
    >(nameof(Placeholder));
    public static readonly StyledProperty<IUniversalImageLoader?> LoaderProperty = AvaloniaProperty.Register<
        RemoteImage,
        IUniversalImageLoader?
    >(nameof(Loader));
    public static readonly DirectProperty<RemoteImage, bool> HasImageProperty = AvaloniaProperty.RegisterDirect<
        RemoteImage,
        bool
    >(nameof(HasImage), control => control.HasImage);
    public static readonly DirectProperty<RemoteImage, bool> IsLoadingProperty = AvaloniaProperty.RegisterDirect<
        RemoteImage,
        bool
    >(nameof(IsLoading), control => control.IsLoading);
    public static readonly DirectProperty<RemoteImage, ImageLoadState> LoadStateProperty =
        AvaloniaProperty.RegisterDirect<RemoteImage, ImageLoadState>(nameof(LoadState), control => control.LoadState);
    public static readonly DirectProperty<RemoteImage, Exception?> ErrorProperty = AvaloniaProperty.RegisterDirect<
        RemoteImage,
        Exception?
    >(nameof(Error), control => control.Error);

    private Image? imageControl;
    private ContentPresenter? placeholderControl;
    private readonly TextBlock fallback = new()
    {
        Classes = { "caption", "universal-image-fallback" },
        TextWrapping = TextWrapping.Wrap,
        TextAlignment = TextAlignment.Center,
        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
    };
    private UniversalImageLease? image;
    private CancellationTokenSource? pending;
    private ImageLoadState loadState;
    private Exception? error;
    private bool inViewport = true;

    static RemoteImage() =>
        TemplateProperty.OverrideDefaultValue<RemoteImage>(new FuncControlTemplate<RemoteImage>(BuildTemplate));

    public RemoteImage()
    {
        AutomationProperties.SetAccessibilityView(fallback, AccessibilityView.Raw);
        EffectiveViewportChanged += ViewportChanged;
    }

    /// <summary>Application-wide loader. Configure once with an identified HTTP client before opening pages.</summary>
    public static IUniversalImageLoader DefaultLoader { get; set; } = new UniversalImageLoader();

    public string? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }
    public int DecodeWidth
    {
        get => GetValue(DecodeWidthProperty);
        set => SetValue(DecodeWidthProperty, value);
    }
    public Stretch Stretch
    {
        get => GetValue(StretchProperty);
        set => SetValue(StretchProperty, value);
    }
    public string? AlternativeText
    {
        get => GetValue(AlternativeTextProperty);
        set => SetValue(AlternativeTextProperty, value);
    }
    public object? Placeholder
    {
        get => GetValue(PlaceholderProperty);
        set => SetValue(PlaceholderProperty, value);
    }
    public IUniversalImageLoader? Loader
    {
        get => GetValue(LoaderProperty);
        set => SetValue(LoaderProperty, value);
    }
    public bool HasImage => image is not null;
    public bool IsLoading => LoadState == ImageLoadState.Loading;
    public ImageLoadState LoadState => loadState;
    public Exception? Error => error;

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        imageControl = e.NameScope.Find<Image>("PART_Image");
        placeholderControl = e.NameScope.Find<ContentPresenter>("PART_Placeholder");
        UpdatePresentation();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        inViewport = IsEffectivelyVisible;
        _ = LoadAsync();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Cancel();
        inViewport = true;
        SetImage(null);
        SetAndRaise(ErrorProperty, ref error, null);
        SetState(ImageLoadState.Empty);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == AlternativeTextProperty || change.Property == PlaceholderProperty)
            UpdatePresentation();
        if (
            (
                change.Property == SourceProperty
                || change.Property == DecodeWidthProperty
                || change.Property == LoaderProperty
            ) && TopLevel.GetTopLevel(this) is not null
        )
            _ = LoadAsync();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new RemoteImageAutomationPeer(this);

    private sealed class RemoteImageAutomationPeer(RemoteImage owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;

        protected override string? GetNameCore()
        {
            var name = base.GetNameCore();
            return string.IsNullOrWhiteSpace(name) ? owner.AlternativeText : name;
        }

        protected override bool IsContentElementCore() => !string.IsNullOrEmpty(GetName());

        protected override bool IsControlElementCore() => !string.IsNullOrEmpty(GetName());
    }
}
