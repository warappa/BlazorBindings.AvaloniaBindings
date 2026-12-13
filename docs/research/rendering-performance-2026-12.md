# Rendering performance: where Razor views spend time compared with XAML (2026-12)

Findings from porting a real app (26 screens, a large start page of about 860 lines of
markup) from Avalonia XAML to this library, then measuring and profiling both versions. Informative
research: re-verify before building on a number. Status of each fix is tracked at the end.

## Measurements (before the fixes in this document)

Same machine, same seeded data, Avalonia 12.2.1, library 0.2.0 with the class-diff fix
(`bugfixes/class-reapply-flash`).

| | Razor | XAML |
|---|---|---|
| Desktop startup to painted content (Release) | 843 ms | 753 ms |
| Android emulator startup to painted content | 3114 ms | 2726 ms |
| Headless: one keystroke in a bound TextBox on the large board | 17.3 ms, 1115 KB allocated | 4.5 ms, 28 KB |
| Headless: keystroke in a small form | 4.5 ms | 3.0 ms |
| Headless: scroll 40 px | 5.3 ms | 4.4 ms |
| Headless: open an ordinary screen | 52–67 ms | 47–71 ms |
| Headless: navigate back to the large board | 252 ms | 184 ms |
| Headless: large board data reload | 136 ms | 102 ms |

Ordinary screens and scrolling are close to XAML (once built, the controls are native). The gap is in
**re-rendering a large component**: it is paid per keystroke, per navigation back and per data reload.

## How the profile was taken

No tool install needed: the runtime's EventPipe sample profiler is switched on by environment variables
for the test process, and the trace is read with `Microsoft.Diagnostics.Tracing.TraceEvent`.

```sh
DOTNET_EnableEventPipe=1 DOTNET_EventPipeOutputPath=trace.nettrace DOTNET_EventPipeOutputStreaming=1 \
DOTNET_EventPipeConfig='Microsoft-DotNETCore-SampleProfiler:0:5,Microsoft-Windows-DotNETRuntime:0x14C14FCCBD:4' \
./MyApp.UiTests -method <benchmark test>
```

Run the test executable directly, not `dotnet test`, or the build processes write traces too. Put each
benchmark phase into its own `[MethodImpl(MethodImplOptions.NoInlining)]` method, so the samples can be
split by phase (find the phase frame in each stack, UI thread only). TraceEvent: package id
`Microsoft.Diagnostics.Tracing.TraceEvent` (not `Microsoft.Diagnostics.TraceEvent`);
`TraceLog.CreateFromEventPipeDataFile`, then each `Microsoft-DotNETCore-SampleProfiler` event's
`CallStack()`. EventPipe stacks are managed-only: time in the GC shows up at the allocating frame (for
example `Buffer.BulkMoveWithWriteBarrier` at odd places), so read allocation numbers next to the profile.

## Findings

Shares of UI-thread time on the large board (headless, so Skia drawing to a bitmap is included):

| | Keystroke | Back to board | Data reload |
|---|---|---|---|
| Blazor render queue (build tree, diff, apply to controls) | 47% | 48% | 39% |
| … re-applying parameters to native controls | 27% | 15% | 11% |
| … of which `Grid.ColumnDefinitions` replaced | 12% | – | – |
| TextChanged echo → extra render | – | 18% | 12% |
| Avalonia layout | 9% | 40% | 37% |
| Drawing (XAML pays this too) | 36% | 17% | 11% |

### 1. Two renders per event in a `DataContextComponent`

An event handler written in a `DataContextComponent` (a `@bind` or `@onclick` lambda) has that component
as its receiver, so Blazor renders it after the handler (`ComponentBase`'s `IHandleEvent`). The handler
usually sets a view-model property, whose PropertyChanged renders the component as well. Result: every
keystroke rendered the whole board twice. A one-off experiment (the board handling `IHandleEvent`
without the render) took a keystroke from 17.3 to 13.6 ms and halved the allocations.

### 2. Programmatic values echo as change events

Setting a native property from a parameter (`Text`, `SelectedDate`, `SelectedTime`, `Value`, …) makes
the control raise its change event, and the generated two-way handler forwards it to the callback as if
the user had changed it. With `@bind` that is an extra render of the owner for every such control when
it is created (on the board: one per medication row). Avalonia's TextBox raises `TextChanged` from a
posted dispatcher job, so a stack trace does not show the setter; the evidence is that the event fires
during navigation, when nobody types.

### 3. Unchanged values replaced on every render

Blazor re-supplies all parameters of a component whose parameters "may have changed" (see below), which
for elements with child content is every parent render. The generated `HandleParameter` skips a value
when `Equals(old, new)`; that works for strings and structs, but types without value equality are
replaced whenever the markup or a view-model getter creates a new instance:

- `ColumnDefinitions="@(new("*,Auto"))"`: each render swaps every grid's definitions (detach, attach,
  12 inherited-property notifications per definition, re-measure). On the board 780 of 872 follow-on
  property changes in a no-op re-render came from this.
- `StrokeDashArray`, `RenderTransform="@(TransformOperations.Parse(...))"`, brushes returned by
  view-model getters (`new SolidColorBrush(...)` per call).

The view-model getter case is specific to Razor: a XAML binding calls the getter only when PropertyChanged
fires, a Razor render calls it every time. The library should absorb this; apps should not have to cache
values to make the library fast.

An audit (probe that re-renders each screen with no data change and records every native property set)
found only the cases above in the app. Parameter types of the library that compare by reference only
include: brushes, `ITransform`, `Geometry`, `IEffect`, `Cursor`, `Transitions`, flyouts,
`FontFeatureCollection`, `TextDecorationCollection`, `InlineCollection`, `Points`,
`ColumnDefinitions`/`RowDefinitions`, `ControlTheme`, `IDataTemplate`, `ICommand`.

## Web Blazor comparison (.NET 11)

Verified by decompiling `Microsoft.AspNetCore.Components` 11.0.0 (`ChangeDetection`, `RenderTreeDiffBuilder`):

- Component parameters: `ChangeDetection.MayHaveChanged` compares only primitives, string, decimal,
  DateTime, Guid, DateOnly, TimeOnly and event callbacks. Any other type (any struct, record, union,
  `RenderFragment`) counts as changed, so the child gets all parameters again. Same as here.
- HTML element attributes are diffed one by one with `object.Equals`, and their values are almost always
  strings, so unchanged attributes never reach the DOM. This library applies native values from
  components instead, so it only has its own per-parameter `Equals` as the second filter.
- Microsoft's guidance for components (learn.microsoft.com, "ASP.NET Core Razor component rendering",
  read 2026-12-13): non-primitive parameters always re-render; use `ShouldRender`, `IHandleEvent` or
  non-rendering handlers, immutable parameter types.

## C# 15 unions as parameters (verified with SDK 11.0.100)

- `public union MarginValue(string, Thickness);` compiles to a struct; its `Equals` is
  `ValueType.Equals`, which compares the contained value (equal strings are equal; two instances of a
  class without value equality are not). `ValueType.Equals` takes the reflection path for a struct with
  an object field: compare `.Value` directly in hot code.
- Razor passes a plain attribute (`Margin="4,2"`) as a **string literal** when the parameter type is a
  union with a string case. A normal struct with `implicit operator(string)` does not get this (the
  literal is emitted as C# code, error CS1501), nor does a union without a string case
  (`IntOrThick N="4"` is the int 4). `Margin="@(new Thickness(4))"` works as before.
- A target-typed `@(new("*,Auto"))` against such a union picks the union's **string** constructor, so
  this existing markup compiles unchanged and becomes a value-compared string (but see the trap below
  for markup without `@`).
- Blazor's change detection does not treat the union as immutable: the child still receives its
  parameters on every parent render. The gain is in the native-apply step.
- Consumers need the .NET 11 SDK for this Razor behavior.
- **Trap found in the migration:** on a non-string parameter, Razor treats an attribute value without `@` as
  a C# expression: `CornerRadius="new(1,2,3,4)"`, `Background="Brushes.Red"`, `Data="Triangle"` (a field).
  With a union parameter the same markup is a string, still compiles, and throws at runtime
  (`Invalid brush string: 'Avalonia.Media.Brushes.Silver'`). The library's own tests and samples had
  108 of these, the app 471. This is why the analyzer is an **error** for literals (BBAR002), not a hint.
- BBAR002 validates the literal per type (number counts for `Thickness`/`CornerRadius`/`Point`/…, grid
  lengths, `#hex`/`rgb()`/known color names, cursor and decoration names, path data starting with `M`,
  transform functions) and rejects C# lookalikes (`new(`, dotted names). A bare word is only accepted where
  Avalonia knows it as a name: otherwise it is most likely a field written without `@`. Strings computed at
  runtime (`Margin="@margin"`) cannot be checked and fail at runtime as before.
- Razor maps the `nameof(Component.Param)` argument of `AddComponentParameter` to the attribute in the
  `.razor` file (`#line`), but not the string literal: report the diagnostic on the `nameof` member name so
  it lands in the `.razor` file.
- Roslyn 4.14 (the analyzer's and generator's compiler package) cannot compile union conversions: analyzer
  tests that compile Razor-shaped snippets need Roslyn 5.x (test project only, `VersionOverride`). The
  analyzer itself needs no union API: it detects the unions by `System.Runtime.CompilerServices.IUnion`.

## Native AOT with .NET 11

- `Microsoft.DotNet.ILCompiler` 11 builds its input list from `ResolvedFileToPublish` in the target
  `_ComputeIlcCompileInputs`; before (10.0.x) it read `ManagedAssemblyToLink`. Per-assembly
  `TrimmerSingleWarn` metadata set on `ManagedAssemblyToLink` (our way to collapse the known IL2072 false
  positives in `Microsoft.AspNetCore.Components`) therefore reaches ILLink but no longer ILC, and the
  AOT smoke publish failed with four IL2072 errors after the move to .NET 11. Fix: set the metadata on
  `ResolvedFileToPublish` too (`BlazorBindings.TrimmingTests.csproj`). Verified: net10 branch clean,
  net11 commit 4 errors, fixed 0.
- Color names in string forms (`Background="CornflowerBlue"`) resolve in trimmed and AOT binaries
  (smoke check added).

## Decisions (maintainer, 2026-12-13)

- Move to .NET 11 and C# 15 unions; breaking API changes are acceptable.
- Goal: the library makes the performant way the easy way, keeps native types (`Thickness`, …) usable,
  and never relies on apps caching values for performance.
- Do: (1) one render per event in `DataContextComponent`; (2) drop echoed change events in the generator;
  (3) value comparison for parameter types where equality is well defined, used for the object case of
  union parameters too; (4) union parameters (string + native type) for types Avalonia parses from strings;
  (5) analyzer: suggest the string form, warn on inline creation of objects with identity (`Transitions`,
  flyouts).
- Follow-up, profile first: skip re-rendering leaf element components when no parameter changed
  (`NativeControlComponentBase.BuildRenderTree` was about 11% of a keystroke).
- Rejected: value comparison for all types (unclear for mutable objects with identity); app-side caching.

## Status

| Step | Branch / commit | Result |
|---|---|---|
| 1. One render per event (`DataContextComponent` implements `IHandleEvent`) | `bugfixes/redundant-rerenders` `86466a07` | tests: renders once, local-state handlers and async handlers still render |
| 2. Echoed change events dropped (generator template, 19 two-way handlers in 15 components) | `bugfixes/redundant-rerenders` `2e89c9f1` | tests: parameter value, user edit, normalizing handler, sync PropertyChanged |
| Measured: fixes 1+2 (headless, same benchmark) | | keystroke 17.3 → 13.3 ms (1115 → 583 KB), back to board 252 → 221 ms, reload 136 → 124 ms, scrolling unchanged; app's full check tier green |
| Target .NET 11 / C# 15 | `features/union-parameters` `49fc70e1` | builds and tests unchanged |
| 3. `ParameterEquality.AreEqual` in generated components and attachments | `features/union-parameters` `61f8ccb1` | tests: equal new grid definitions, dash list, transform and brush keep the native instance; changes still apply |
| 4. Union parameters: 23 `*Value` unions (`string` + native type) in `Values/`, generator maps 85 parameters in 40 components; markup of tests and samples migrated (breaking) | `features/union-parameters` | tests: string form parsed, native value kept, null not set, unchanged string not applied again, target-typed `new(...)` |
| 5. Analyzer BBAR002 (error: invalid string form or C# without `@`), BBAR003 (info: constant object can be a string), BBAR004 (warning: new transitions/flyout/context menu/data template in markup) | `features/union-parameters` | 35 analyzer tests; full solution builds with 0 warnings; 348 tests; trimmed + AOT smoke 17/17 |
| 5a. BBAR002 also for generic components (`TypeInference.Create…` calls instead of `TypeCheck`) | `features/union-parameters` | found in the app: two `Margin="new(...)"` on `ItemsControl` threw at runtime; analyzer test added |
| Measured: steps 1–5 in the app (headless, same benchmark, two runs) | | keystroke on the board 13.3 → 5.6 ms (583 → 283 KB; XAML 4.5 ms), keystroke on a form 4.6 → 3.1 ms, scroll 5.3 → 4.4 ms (= XAML), back to board 221 → 225 ms (unchanged; XAML 184 ms), reload 124 → 122 ms; app migration: 484 attributes, all found by BBAR002; app's full check tier green |
| Follow-up: skip re-rendering leaf element components whose parameters did not change | (app investigation) | profile first; navigation back to the board is now the largest gap to XAML |

Note for app migrations: a repack with the same version (0.2.0) does not re-run the analyzer in an
incremental build of the app; build it with `--no-incremental`.
