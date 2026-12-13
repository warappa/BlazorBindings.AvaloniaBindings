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

## Navigation back to the board (2026-12-13)

Question: where does the gap to XAML on "back to the board" go (the app's start page: about 1,400 visuals,
data-templated lists), and can the library close it?

**Measured gap (alternating runs in one session, headless, n=25 each, three rounds):** XAML 194–199 ms /
58.1 MB, Razor (library `main`) 223–229 ms / 71.6 MB on a quiet machine. The gap is about **28 ms (14%)**,
not the 60 ms the first, non-alternating measurements suggested; reload of the board: XAML 103–107 ms /
26.7 MB, Razor 121–126 ms / 34.7 MB. With an IDE indexing in the background, every Razor number moved up
by 20–40 ms while XAML moved less: compare only within one alternating run on an idle machine.

**The CPU sampler does not show it.** The EventPipe sample profile of 60 back navigations had the same
number of samples for both (9606 vs 9650): the sampler misses native time and the GC, and the probe effect
is larger than the gap. Two methods worked instead:

- A counting probe in the benchmark: subscribe to `Changed` of every registered Avalonia property
  (`AvaloniaPropertyRegistry.Instance.GetRegistered/GetRegisteredAttached/GetRegisteredDirect` per type),
  count changes, theme-variant notifications per object, visuals by type, GCs and allocated bytes per
  navigation, and record the stack of a control notified more often than in XAML.
- An allocation profile: `DOTNET_EventPipeConfig='Microsoft-Windows-DotNETRuntime:0x1:5'` (GC keyword,
  verbose) gives `GCAllocationTick` events with stacks; group by type and by first non-BCL frame, for the
  stacks that contain the phase method.

**What the probe found (per back navigation):**

| | XAML | Razor |
|---|---|---|
| Visuals | 1417 | 1504 (+44 `ContentControl` template roots, +43 `ContentPresenter`) |
| Property changes | 60,556 | 64,164 |
| Theme-variant notifications | 4486 on 3143 objects | 6162 on 3524 objects |
| Controls notified three times | none | about 100 (TextBlocks, Buttons, ColumnDefinitions) |
| gen0 GCs / allocated | 3.9 / 58 MB | 4.5 / 72 MB |

The triple notifications came from data templates: the template returned an empty root, the item's content
was rendered into it only after Avalonia attached the root (it inherits the item as `DataContext` then), so
each control of an item was attached to the live tree on its own, and attached again in the next layout
pass; when the view model then replaced the list, the containers were cleared and built again.

**Allocation profile (sampled, back phase):** Avalonia's own style work dominates both (`StyleBase.Attach`,
`Setter.Instance`, `DynamicResourceExpression`). Razor-only: `StyledElement.ApplyClasses` (the class
difference via LINQ `Except` on every render, also when the attribute did not change), Blazor render tree
frames (`RenderTreeFrame[]`, `OpenRegion`), `NativeComponentAdapter.ApplyPrependFrame` (an interpolated debug
name string for every adapter), `RenderFragment` closures.

**Changes tried, each in an alternating A/B against `main`:**

| Change | Branch | Effect |
|---|---|---|
| Render a template item's content before its root is returned (the item is passed to `AddTemplateRoot`) | `bugfixes/template-content-before-attach` `643a959e` (merged as a correctness fix, see below) | triple notifications gone, theme notifications 6162 → 4952 per navigation; **time unchanged** (238/242/241 vs 241/250/239 ms) |
| Skip an unchanged `class` attribute (like every other parameter) and diff classes without LINQ; build the adapter's debug name only when read | `bugfixes/render-allocations` | allocation per back 71.6 → 68.6 MB, reload 34.7 → 31.8 MB; **time unchanged** |

**The template change is a correctness fix, not a speed-up** (maintainer, 2026-12-13). Before it,
`IDataTemplate.Build(item)` broke Avalonia's contract: it returned an empty root, so a template built without
being attached (measured, a drag preview, hosted by another control) stayed empty, and attach-time work
(`AttachedToVisualTree`, `Loaded`, transitions, resource lookups) ran more often than with a XAML template. The
`class` change is a consistency fix too: a class added in code was removed whenever the parent re-rendered for
an unrelated reason; now, like every other parameter and like web Blazor's DOM diff, the attribute is applied
only when it changes. Only the lazy adapter name is purely an allocation change.

**Attribution.** The Avalonia work is about the same in both (same controls, same styles; the extra template
wrappers and notifications cost no measurable time once removed). What is left is Blazor's render pipeline
itself: creating components, building and diffing render trees, and the adapters, about 16% of the back
phase in the CPU profile (Blazor core about 12%, BlazorBindings about 4%), roughly 35 ms of about 225 ms,
the size of the gap. Like the gap per keystroke, it is the cost of the approach, not a defect that a library
change removes; the remaining levers would be fewer components per control (a component per element is the
design) or not rebuilding the page on navigation (keeping the page alive, an app decision).

## Memory across navigation: no leak (2026-12-13)

A rising "managed memory" line in Rider (about 2 MB per navigation) was checked after the navigation-gap fixes above were merged.
Headless, heap after a forced full GC every 10 of 60 round trips (`GC.Collect(2, Forced, blocking,
compacting)` + `WaitForPendingFinalizers`, three rounds, then `GC.GetTotalMemory(true)`): flat for XAML and
for the port before and after the merges, ±2 KB per trip. On the real desktop head (GC events through
EventPipe, `Microsoft-Windows-DotNETRuntime:0x1:4`) gen2 stayed flat over 48–80 round trips. Each navigation
allocates 60–70 MB and the old page survives a few gen0/gen1 collections, so a chart between gen2 collections
climbs; that is not a leak. Real and constant: the port's steady heap is about 17 MB above XAML's (56.8 vs
39.0 MB on the app's large page), and the data-template fix adds 0.4–0.7 MB of it (cause not identified). Only a
forced full GC proves a leak or its absence; without a gen2 collection during a run, read the gen2 size
across gen1 collections.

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
| Navigation back to the board: gap attributed (Blazor render pipeline, about 28 ms of 225 ms), see above | (app investigation) | fixes 6 and 7 below; neither changes the time |
| 7. Data template item rendered before its root is returned (`IDataTemplate.Build` returns the finished item) | `bugfixes/template-content-before-attach` `643a959e` | test: a template built without attaching has its content; no triple attach in the app |
| 6. Unchanged `class` attribute not applied again; class difference without LINQ; adapter debug name built when read | `bugfixes/render-allocations` | test: a class added in code stays until the attribute changes; back to board 71.6 → 68.6 MB, time unchanged; 350 tests |

Note for app migrations: a repack with the same version (0.2.0) does not re-run the analyzer in an
incremental build of the app; build it with `--no-incremental`.
