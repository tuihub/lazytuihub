# Avalonia composition comparison

This standalone experiment compares A, ordinary Avalonia controls with a common layout, with B, the same business model and commands with design-specific composition. Both use the selected theme. It is outside the product solution and default CI; `Sdk/UiPage` is a comparison fixture, not a complete public control framework.

## Design and host are separate

`--design fluent|material|macos` selects appearance and component composition, independently of the actual OS. The prototype defaults to `fluent`; this is not the product's `Auto` design-selection policy. The design selector requests a presentation change while preserving the model; hot switching has the known lifecycle defect below. New controls replace the old presentation; focus, editor selection and open dialogs are not retained.

The host supplies platform services and standard control behavior. Application-owned confirmation shortcuts use the actual OS by default. Optional `--host macos|windows|linux` **simulates only that application shortcut policy**, currently the Command-period cancellation alias. It does not change Avalonia's backend, standard TextBox shortcuts, native menus, IME, accessibility or runtime compatibility. Reports distinguish `hostOs`, `interactionHost`, `simulatedHost` and `simulatedScope`. Selecting the `macos` design is not an instruction to emulate macOS input.

## Run and reproduce

From the repository root, open the interactive specimen:

```sh
mise exec -- dotnet run --project .agents/prototypes/avalonia-universal/Host/Host.csproj -- --design fluent --mode semantic
```

`--mode direct` selects A; `--mode semantic` selects B. The window also switches design, composition and consumer. Search, tokens, selection and drafts remain in their existing view models.

After building, run a headless matrix for one design/mode:

```sh
mise exec -- dotnet .agents/prototypes/avalonia-universal/Host/bin/Debug/net10.0/AvaloniaUniversal.Host.dll --verify --design material --mode semantic --output .local/avalonia-universal/review
```

It covers 1040/430 DIP and light/dark. `--theme light --width 430` restricts a diagnostic run. Repeat with other designs/modes to compare them. PNGs, matching control/data JSON, input traces and `measurement.json` are written under `<output>/<design>/<mode>-<theme>-<width>/`; failed checks remain recorded and return a nonzero exit code.

Alternative probes use the same DLL command and an explicit local output directory:

| Arguments | Scope | Output below `--output` |
| --- | --- | --- |
| `--verify --composition` | Actual design selection, the independent export-settings consumer and return navigation | `composition/` |
| `--verify --deletion-target --design material --mode semantic` | Confirmation captures its original target despite changed selection and skips a removed target | `material-semantic/` |
| `--verify --host-keys --design fluent --mode semantic` | Check application cancellation policy for the initial design; optional `--host windows` simulates another policy | `host-keys/<design>/<mode>-host-<host>-runtime\|simulated/` |
| `--verify --host-axes` | Reproduce same-window design switching with fixed host policy; currently exposes the known transition failure | `host-axes/` |
| `--design macos --mode semantic --native-probe .local/avalonia-universal/native-review` (without `--verify`) | A normal backend window with programmatic owner/modal/cancel observations | The directory passed to `--native-probe` |

Use separate output directories for evidence you want to retain. For example, run `--verify --host-keys --design macos --mode semantic --host windows --output .local/avalonia-universal/host-review` to hold the design fixed while simulating application policy. The report labels the simulation separately from the actual host. Simulation is not a Windows/Linux execution result.

## Code and evidence

The initial-process `--host-keys` cases passed for three B designs plus Fluent A on actual macOS, and for the macOS design with simulated Windows policy. They do not establish reliable hot switching: after a Material confirmation opens and closes, a same-window switch to the macOS design currently crashes in an Avalonia transition. `--host-axes` retains this reproduction; `.local/avalonia-universal/host-axes-lifetime-attempt/run-failure.log` records the unresolved failure. The earlier composition probe's 49 checks cover its particular path, not every live-switch state. This is a presentation-lifetime defect, not an OS-support decision.

`Sample` owns ordinary property notifications, observable collections and commands. `Consumers` declares business meaning and standard Avalonia bindings/templates. `Host` assembles controls, manages confirmation and resolves its application-owned host interaction. `Host/Designs` owns design-specific presentation; it does not determine which OS is running. `UiContent` accepts a fresh Avalonia `Control`, and `UiList.ItemTemplate` accepts a standard data template. State is neither copied into another UI model nor serialized.

The recorded previous matrix and focused follow-ups ran **on macOS 26.6.2 using Avalonia.Headless**, including the Fluent and Material designs. The earlier Command-period expectation was selected by design name; the historical reports retain that behavior and are not an OS compatibility matrix. The optional normal-backend evidence also ran on macOS, with a real NSWindow and a control-tree bitmap. It did not capture the OS compositor, inject system input or alter privacy permissions. Neither evidence type certifies other operating systems, screen readers or IME. The [proposed Note](../../notes/2026-12-08-mvp-avalonia-universal-ui.en.md) records authoritative design references, waiter evidence, measured results and remaining boundaries.
