using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAvalonia.Styling;
using FluentAvalonia.UI.Controls;

namespace FluentAvaloniaReuse;

internal static class Program
{
    private const int WideWidth = 900;
    private const int MediumWidth = 460;
    private const int NarrowWidth = 360;
    private const int ExtraTabSteps = 2;
    private const string SubscribeLabel = "Subscribe";
    private static readonly TimeSpan TransitionSettlingTime = TimeSpan.FromMilliseconds(300);
    private static readonly JsonSerializerOptions EvidenceOptions = new() { WriteIndented = true };

    private sealed record Specimen(
        Window Window,
        Button Launcher,
        FACommandBar Bar,
        FACommandBarButton[] Commands,
        Dictionary<string, int> Activations
    );

    private static async Task Main(string[] args)
    {
        var output = Path.GetFullPath(args[0]);
        Directory.CreateDirectory(output);
        await using var session = HeadlessUnitTestSession.StartNew(typeof(Program));
        await session.Dispatch(
            async () =>
            {
                await RunProbe(output);
                return true;
            },
            CancellationToken.None
        );
    }

    private static async Task RunProbe(string output)
    {
        Application.Current!.Styles.Add(new FluentAvaloniaTheme { PreferSystemTheme = false });
        var specimen = CreateSpecimen();
        specimen.Window.Show();
        List<object> evidence = [];
        foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
        {
            Application.Current.RequestedThemeVariant = variant;
            specimen.Window.Width = WideWidth;
            specimen.Commands[0].Label = SubscribeLabel;
            evidence.Add(await CommandState("wide-" + variant, output, specimen));
            specimen.Window.Width = MediumWidth;
            evidence.Add(await CommandState("medium-short-label-" + variant, output, specimen));
            specimen.Commands[0].Label = "Subscribe to selected feeds and update all unread articles";
            evidence.Add(await CommandState("medium-long-label-" + variant, output, specimen));
            specimen.Window.Width = NarrowWidth;
            evidence.Add(await CommandState("narrow-long-label-" + variant, output, specimen));
            evidence.Add(await OverflowState("overflow-" + variant, output, specimen));
            specimen.Bar.IsOpen = false;
            specimen.Window.Width = WideWidth;
            specimen.Commands[0].Label = SubscribeLabel;
            evidence.Add(
                await DialogState("escape-none-" + variant, output, specimen, FAContentDialogButton.None, Key.Escape)
            );
            evidence.Add(
                await DialogState("enter-none-" + variant, output, specimen, FAContentDialogButton.None, Key.Enter)
            );
            evidence.Add(
                await DialogState(
                    "escape-safe-close-" + variant,
                    output,
                    specimen,
                    FAContentDialogButton.Close,
                    Key.Escape
                )
            );
            evidence.Add(
                await DialogState(
                    "enter-safe-close-" + variant,
                    output,
                    specimen,
                    FAContentDialogButton.Close,
                    Key.Enter
                )
            );
            evidence.Add(
                await DialogState(
                    "click-cancel-" + variant,
                    output,
                    specimen,
                    FAContentDialogButton.None,
                    Key.None,
                    clickCancel: true
                )
            );
            evidence.Add(
                await DialogState(
                    "enter-explicit-delete-" + variant,
                    output,
                    specimen,
                    FAContentDialogButton.Close,
                    Key.Enter,
                    focusDelete: true
                )
            );
        }
        specimen.Window.Close();
        await File.WriteAllTextAsync(
            Path.Combine(output, "evidence.json"),
            JsonSerializer.Serialize(
                new
                {
                    Scope = "FluentAvalonia controls on macOS Avalonia.Headless; not native WinUI 3 execution",
                    Package = "FluentAvaloniaUI 3.1.0",
                    Assembly = typeof(FAContentDialog).Assembly.FullName,
                    Evidence = evidence,
                },
                EvidenceOptions
            )
        );
    }

    private static Specimen CreateSpecimen()
    {
        var launcher = new Button { Name = "Launcher", Content = "Delete selected articles…" };
        FACommandBarButton[] commands =
        [
            new() { Name = SubscribeLabel, Label = SubscribeLabel },
            new() { Name = "Refresh", Label = "Refresh feeds" },
            new() { Name = "Read", Label = "Mark as read" },
        ];
        var activations = new Dictionary<string, int>(StringComparer.Ordinal);
        var commandBar = new FACommandBar { DefaultLabelPosition = FACommandBarDefaultLabelPosition.Right };
        foreach (var command in commands)
        {
            commandBar.PrimaryCommands.Add(command);
            activations[command.Name!] = 0;
            command.Click += (_, _) => activations[command.Name!]++;
        }
        commandBar.SecondaryCommands.Add(new FACommandBarButton { Label = "Reading settings" });
        var window = new Window
        {
            Width = WideWidth,
            Height = 420,
            Content = new StackPanel
            {
                Margin = new Thickness(24),
                Spacing = 20,
                Children =
                {
                    new TextBlock { Text = "FluentAvalonia 3.1.0 controls · macOS headless rendering" },
                    commandBar,
                    launcher,
                },
            },
        };
        return new(window, launcher, commandBar, commands, activations);
    }

    private static async Task<object> DialogState(
        string name,
        string output,
        Specimen specimen,
        FAContentDialogButton defaultButton,
        Key key,
        bool focusDelete = false,
        bool clickCancel = false
    )
    {
        var window = specimen.Window;
        specimen.Launcher.Focus();
        var dialog = new FAContentDialog
        {
            Title = "Delete selected articles?",
            Content = "Deleted articles cannot be recovered.",
            PrimaryButtonText = "Delete",
            CloseButtonText = "Cancel",
            DefaultButton = defaultButton,
        };
        var primaryClicks = 0;
        var closeClicks = 0;
        dialog.PrimaryButtonClick += (_, _) => primaryClicks++;
        dialog.CloseButtonClick += (_, _) => closeClicks++;
        dialog.Opened += (_, _) =>
        {
            var controls = dialog.GetVisualDescendants().OfType<Button>().ToArray();
            AutomationProperties.SetAutomationId(
                controls.Single(button => string.Equals(button.Name, "PrimaryButton", StringComparison.Ordinal)),
                "ConfirmDeletion"
            );
            AutomationProperties.SetAutomationId(
                controls.Single(button => string.Equals(button.Name, "CloseButton", StringComparison.Ordinal)),
                "CancelDeletion"
            );
        };
        var completion = dialog.ShowAsync(window);
        await Settle(window);
        var buttons = dialog
            .GetVisualDescendants()
            .OfType<Button>()
            .Where(button => button.IsEffectivelyVisible)
            .ToArray();
        var initialFocus = DescribeFocus(window);
        List<string> tabFocus = [];
        for (var index = 0; index < buttons.Length + ExtraTabSteps; index++)
        {
            Press(window, Key.Tab);
            tabFocus.Add(DescribeFocus(window));
        }
        if (focusDelete)
            buttons.Single(button => Equals(button.Content, "Delete")).Focus();
        await Capture(window, Path.Combine(output, name));
        var focusBeforeKey = DescribeFocus(window);
        if (clickCancel)
            Click(window, buttons.Single(button => Equals(button.Content, "Cancel")));
        else
            Press(window, key);
        await Settle(window);
        var handledByControl = completion.IsCompleted;
        if (!handledByControl)
            dialog.Hide();
        var result = await completion;
        return new
        {
            Scenario = name,
            DefaultButton = defaultButton.ToString(),
            InitialFocus = initialFocus,
            FocusBeforeKey = focusBeforeKey,
            TabFocus = tabFocus,
            Buttons = buttons.Select(button => new
            {
                button.Name,
                button.Content,
                AutomationId = AutomationProperties.GetAutomationId(button),
                Classes = button.Classes.ToString(),
            }),
            Action = clickCancel ? "ClickCancel" : key.ToString(),
            HandledByControl = handledByControl,
            Result = result.ToString(),
            PrimaryClicks = primaryClicks,
            CloseClicks = closeClicks,
            FocusRestored = specimen.Launcher.IsFocused,
        };
    }

    private static async Task<object> CommandState(string name, string output, Specimen specimen)
    {
        await Capture(specimen.Window, Path.Combine(output, name));
        return new
        {
            Scenario = name,
            specimen.Bar.IsDynamicOverflowEnabled,
            Width = specimen.Window.Bounds.Width,
            Commands = specimen
                .Commands.Select(command => new
                {
                    command.Label,
                    command.IsInOverflow,
                    Bounds = command.Bounds.ToString(),
                })
                .ToArray(),
        };
    }

    private static async Task<object> OverflowState(string name, string output, Specimen specimen)
    {
        List<object> commands = [];
        foreach (var command in specimen.Commands)
        {
            if (!specimen.Bar.IsOpen)
            {
                var more = specimen
                    .Bar.GetVisualDescendants()
                    .OfType<Button>()
                    .Single(button => string.Equals(button.Name, "MoreButton", StringComparison.Ordinal));
                Click(specimen.Window, more);
                await Settle(specimen.Window);
            }
            var root = TopLevel.GetTopLevel(command)!;
            await Capture(root, Path.Combine(output, name + "-" + command.Name));
            var accessibleName = ControlAutomationPeer.CreatePeerForElement(command).GetName();
            var visible = command.IsEffectivelyVisible;
            Click(root, command);
            await Settle(specimen.Window);
            commands.Add(
                new
                {
                    command.Name,
                    command.Label,
                    Visible = visible,
                    AccessibleName = accessibleName,
                    Activated = specimen.Activations[command.Name!],
                }
            );
        }
        return new { Scenario = name, Commands = commands };
    }

    private static string DescribeFocus(Window window) =>
        window.FocusManager?.GetFocusedElement() is Control control
            ? $"{control.GetType().Name}:{control.Name}:{(control as ContentControl)?.Content}"
            : "none";

    private static void Click(TopLevel root, Control control)
    {
        var center = control
            .TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), root)!
            .Value;
        root.MouseDown(center, MouseButton.Left);
        root.MouseUp(center, MouseButton.Left);
    }

    private static void Press(Window window, Key key)
    {
        window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
        window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
    }

    private static async Task Settle(TopLevel root)
    {
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        root.UpdateLayout();
        await Task.Delay(TransitionSettlingTime);
    }

    private static async Task Capture(TopLevel root, string path)
    {
        await Settle(root);
        using var frame = root.CaptureRenderedFrame()!;
        await using var stream = File.Create(path + ".png");
        frame.Save(stream, new PngBitmapEncoderOptions());
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder
            .Configure<Application>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
