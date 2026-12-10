using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Metadata;

namespace LazyTuiHub.UniversalUi;

/// <summary>Lazy escape-hatch container that instantiates either the active design's template or the shared Default template.</summary>
public sealed class DesignContent : Decorator
{
    public static readonly StyledProperty<object?> ContentProperty = AvaloniaProperty.Register<DesignContent, object?>(
        nameof(Content)
    );
    public static readonly StyledProperty<IDataTemplate?> DefaultProperty = AvaloniaProperty.Register<
        DesignContent,
        IDataTemplate?
    >(nameof(Default));
    public static readonly StyledProperty<IDataTemplate?> FluentProperty = AvaloniaProperty.Register<
        DesignContent,
        IDataTemplate?
    >(nameof(Fluent));
    public static readonly StyledProperty<IDataTemplate?> MacOSProperty = AvaloniaProperty.Register<
        DesignContent,
        IDataTemplate?
    >(nameof(MacOS));
    public static readonly StyledProperty<IDataTemplate?> MaterialProperty = AvaloniaProperty.Register<
        DesignContent,
        IDataTemplate?
    >(nameof(Material));

    private IDataTemplate? builtTemplate;
    private object? builtContent;
    private bool hasBuilt;

    /// <summary>Optional payload passed to the selected template; when null, the built view inherits <see cref="StyledElement.DataContext"/>.</summary>
    public object? Content
    {
        get => GetValue(ContentProperty);
        set => SetValue(ContentProperty, value);
    }

    [Content]
    public IDataTemplate? Default
    {
        get => GetValue(DefaultProperty);
        set => SetValue(DefaultProperty, value);
    }

    public IDataTemplate? Fluent
    {
        get => GetValue(FluentProperty);
        set => SetValue(FluentProperty, value);
    }

    public IDataTemplate? MacOS
    {
        get => GetValue(MacOSProperty);
        set => SetValue(MacOSProperty, value);
    }

    public IDataTemplate? Material
    {
        get => GetValue(MaterialProperty);
        set => SetValue(MaterialProperty, value);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        UpdateBuiltChild();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (
            change.Property == ContentProperty
            || change.Property == DefaultProperty
            || change.Property == FluentProperty
            || change.Property == MacOSProperty
            || change.Property == MaterialProperty
        )
            UpdateBuiltChild();
    }

    private void UpdateBuiltChild()
    {
        if (TopLevel.GetTopLevel(this) is null)
            return;
        var selected = SelectTemplate();
        var explicitContent = Content;
        if (hasBuilt && ReferenceEquals(selected, builtTemplate) && Equals(explicitContent, builtContent))
            return;
        hasBuilt = true;
        builtTemplate = selected;
        builtContent = explicitContent;
        var child = selected?.Build(explicitContent ?? DataContext);
        if (child is not null && explicitContent is not null)
            child.DataContext = explicitContent;
        Child = child;
    }

    private IDataTemplate? SelectTemplate()
    {
        if (!UniversalStyles.TryGetDesign(this, out var design))
            return Default;
        return design switch
        {
            UniversalDesign.Fluent => Fluent ?? Default,
            UniversalDesign.MacOS => MacOS ?? Default,
            UniversalDesign.Material => Material ?? Default,
            _ => Default,
        };
    }
}
