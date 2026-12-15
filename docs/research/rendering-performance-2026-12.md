# Rendering performance: Razor views compared with XAML (2026-12)

Findings from porting a real, private Avalonia MVVM app from XAML to this library and measuring both versions:
what the gap is, what the library changed to shrink it (time and memory), what did not help, and how the
measurements were taken, so that a later reader can judge whether a number can be trusted. Informative research:
re-verify before building on a number. Porting findings that are not about performance (API gaps, a porting
recipe) are in [`porting-a-xaml-app-2026-12.md`](porting-a-xaml-app-2026-12.md).

## Summary

- Once built, the controls are native Avalonia controls: scrolling and opening ordinary screens cost about the
  same as XAML.
- The cost of the approach is **re-rendering and building large components**: every render builds and diffs a
  Blazor render tree and runs one component per element. On a large page that is paid per keystroke (when the
  view model changes), per data reload and per navigation that builds the page again.
- Three library defects made this much worse than it has to be (two renders per event, echoed change events,
  unchanged values replaced on every render). They are fixed: a keystroke on the large page went from **3.9×** the
  XAML time to about **1.2–1.3×**.
- What remains on navigation (about 28 ms, 14%, on a page of about 1,400 visuals) is Blazor's render pipeline
  itself. It is not a defect a library change removes; skipping unchanged leaf renders was tried and gave nothing.
- No memory leak across navigation. The steady heap is larger than XAML's (about 17 MB in that app), constant.

## The app and the environment

- **App:** 26 screens, view models with CommunityToolkit.Mvvm, every screen a `DataContextComponent<TViewModel>`;
  `App.axaml`, theme and resources stay AXAML. The page that matters is the start page, a dashboard: about 860
  lines of markup, about 1,400 visuals, several data-templated lists, 24 grids with `ColumnDefinitions`, one
  `TextBox` per scheduled list row.
- **Seeded data**, the same for both builds: 4 top-level items, each with 2 scheduled entries in two time slots
  and one tracked entry with 2 slots, plus 12 + 12 history entries per item. All numbers below are for that
  dataset.
- **Machine:** one Linux x64 desktop, .NET SDK 11.0.100, Avalonia 12.2.1. Android: API 36 x86_64 emulator on the
  same host.
- **Library:** 0.2.0 throughout (`version.json` stays at 0.2.0 on `main`; local repacks reuse that version, see
  the methodology checklist).

## Current state (library `main` @ `877e950e`)

| Measure | Razor | XAML | Source |
|---|---|---|---|
| Keystroke in a bound TextBox on the dashboard | 5.6–5.9 ms, 230–280 KB | 4.5 ms, 28 KB | headless, after all fixes |
| Keystroke in a small form | 3.1–3.5 ms | 3.0 ms | headless |
| Scroll the dashboard 40 px | 4.4 ms | 4.4 ms | headless |
| Open an ordinary screen | 52–67 ms | 47–71 ms | headless, before the fixes (not re-measured) |
| Navigate back to the dashboard | 223–229 ms, 68.6 MB allocated | 194–199 ms, 58 MB | headless, alternating runs |
| Dashboard data reload | 121–126 ms, 31.8 MB | 103–107 ms, 26.7 MB | headless, alternating runs |
| Steady heap after a forced full GC | 56.8 MB | 39.0 MB | headless, 60 navigations |
| Desktop startup to painted content (Release) | 843 ms | 753 ms | real window, before the fixes |
| Android startup to painted content | 3114 ms | 2726 ms | emulator, before the fixes |
| Single-file trimmed linux-x64 binary | 60.84 MB | 60.25 MB | +0.59 MB (+1.0%) |

Startup and the real-window numbers were measured once, before the library fixes, and not repeated.

## Measurements over time

Headless benchmark (method below), median per action. Each column is a separate session.

| Measure | Before (0.2.0 + class-diff fix) | Fixes 1+2 | + unions and value comparison | XAML |
|---|---|---|---|---|
| Keystroke on the dashboard | 17.3 ms / 1115 KB | 13.3 ms / 583 KB | **5.6 ms / 283 KB** | 4.5 ms / 28 KB |
| Keystroke on a form | 4.5 ms / 84 KB | 4.6 ms / 58 KB | 3.1 ms / 47 KB | 3.0 ms / 27 KB |
| Scroll 40 px | 5.3 ms | 5.3 ms | 4.4 ms | 4.4 ms |
| Back to the dashboard | 252 ms / 87 MB | 221 ms | 225 ms | 184 ms / 58 MB |
| Data reload | 136 ms / 45 MB | 124 ms | 122 ms | 102 ms / 27 MB |

⚠ **Retracted:** the "about 60 ms" navigation gap these single-session runs suggested. In alternating runs on an
idle machine (n=25, three rounds) it is about **28 ms**: XAML 194–199 ms, Razor 223–229 ms. An IDE indexing in
the background had added 20–40 ms to the Razor runs and less to XAML. Compare the navigation and reload rows
only within one column, never across columns.

Real window (from the navigation call to the painted frame, median, before the fixes):

| | Desktop Razor | Desktop XAML | Android Razor | Android XAML |
|---|---|---|---|---|
| Dashboard → detail page | 64 ms | 41 ms | 115 ms | 97 ms |
| Dashboard → settings | 58 ms | 51 ms | – | – |
| Back to the dashboard | 298 ms | 209 ms | 491 ms | 330 ms |

Startup by phase (desktop: lean Release, 11 warm runs; Android: Release APK, 8 runs; ms from process start,
median, before the fixes):

| Phase | Desktop Razor | Desktop XAML | Android Razor | Android XAML |
|---|---|---|---|---|
| Window / main view created | 265 | 202 | – | – |
| Dashboard data applied | 580 | 545 | 2164 | 1934 |
| Dashboard painted | **843** | **753** | **3114** | **2726** |

On Android the worker-thread phases were equal or faster in Razor; the gap opens on the UI thread.

## Where the time went (profile before the fixes)

Shares of UI-thread time on the dashboard (headless, so Skia drawing to a bitmap is included):

| | Keystroke | Back to dashboard | Data reload |
|---|---|---|---|
| Blazor render queue (build tree, diff, apply to controls) | 47% | 48% | 39% |
| … re-applying parameters to native controls | 27% | 15% | 11% |
| … of which `Grid.ColumnDefinitions` replaced | 12% | – | – |
| TextChanged echo → extra render | – | 18% | 12% |
| Avalonia layout | 9% | 40% | 37% |
| Drawing (XAML pays this too) | 36% | 17% | 11% |

Three causes, all in how a component re-renders, none in Avalonia:

1. **Two renders per event in a `DataContextComponent`.** An event handler written in the component (a `@bind`
   or `@onclick` lambda) has the component as its receiver, so Blazor renders it after the handler
   (`ComponentBase`'s `IHandleEvent`). The handler usually sets a view-model property, whose PropertyChanged
   renders the component as well: every keystroke rendered the whole page twice.
2. **Programmatic values echo as change events.** Setting a native property from a parameter (`Text`,
   `SelectedDate`, `SelectedTime`, `Value`, …) makes the control raise its change event, and the generated
   two-way handler forwarded it to the callback as if the user had changed it. With `@bind` that is one extra
   render of the owner per such control when it is created (on the dashboard: one per scheduled row). Avalonia's
   TextBox raises `TextChanged` from a posted dispatcher job, so a stack trace does not show the setter; the
   evidence is that the event fires during navigation, when nobody types.
3. **Unchanged values replaced on every render.** Blazor re-supplies all parameters of a component with child
   content on every parent render (it cannot prove a `RenderFragment` unchanged). The generated
   `HandleParameter` skipped a value when `Equals(old, new)`: fine for strings and structs, but types without
   value equality were replaced whenever the markup or a view-model getter created a new instance:
   - `ColumnDefinitions="@(new("*,Auto"))"`: each render swapped every grid's definitions (detach, attach,
     12 inherited-property notifications per definition, re-measure). On the dashboard 780 of 872 follow-on
     property changes in a no-op re-render came from this.
   - `StrokeDashArray`, `RenderTransform="@(TransformOperations.Parse(...))"`, brushes returned by view-model
     getters (`new SolidColorBrush(...)` per call).

   The getter case is specific to Razor: a XAML binding calls the getter only when PropertyChanged fires, a Razor
   render calls it every time. The library should absorb this; apps should not have to cache values to make the
   library fast.

An audit (a probe that re-renders each of the 20 screens with no data change and records every native property
set) found only these cases in the app. Library parameter types that compare by reference only include brushes,
`ITransform`, `Geometry`, `IEffect`, `Cursor`, `Transitions`, flyouts, `FontFeatureCollection`,
`TextDecorationCollection`, `InlineCollection`, `Points`, `ColumnDefinitions`/`RowDefinitions`, `ControlTheme`,
`IDataTemplate`, `ICommand`.

## What was changed, and what it bought

| # | Change | Branch (merged to `main`) | Time | Memory |
|---|---|---|---|---|
| 0 | Apply `class` as a difference (add new, then remove dropped) instead of `Classes.Replace` | `bugfixes/class-reapply-flash` | – | – (fixes a visible gray flash through a `BrushTransition` on navigation) |
| 1 | `DataContextComponent` implements `IHandleEvent`: one render per event | `bugfixes/redundant-rerenders` | with 2: keystroke 17.3 → 13.3 ms, back 252 → 221 ms, reload 136 → 124 ms | with 2: keystroke 1115 → 583 KB |
| 2 | Generated two-way handlers drop events whose value equals the last applied parameter (19 handlers, 15 components) | `bugfixes/redundant-rerenders` | (with 1) | (with 1) |
| 3 | `ParameterEquality.AreEqual` in generated components and attachments: value comparison where equality is well defined | `features/union-parameters` | with 4: keystroke 13.3 → **5.6 ms**, form 4.6 → 3.1 ms, scroll 5.3 → 4.4 ms; navigation unchanged | with 4: keystroke 583 → 283 KB |
| 4 | C# 15 union parameters (`string` + native type) for the 23 types Avalonia parses from strings (85 parameters in 40 components) | `features/union-parameters` | (with 3) | (with 3) |
| 5 | Analyzers BBAR002 (error: invalid string form, or C# without `@`), BBAR003, BBAR004 | `features/union-parameters` | – | – (makes the breaking markup change of 4 safe) |
| 6 | Unchanged `class` attribute not applied again; class difference without LINQ; adapter debug name built when read | `bugfixes/render-allocations` | unchanged | back 71.6 → **68.6 MB**, reload 34.7 → 31.8 MB |
| 7 | A data template renders its item's content before its root is returned (`IDataTemplate.Build` returns the finished item) | `bugfixes/template-content-before-attach` | unchanged | triple attach of about 100 controls per navigation gone; theme-variant notifications 6162 → 4952 |

The keystroke win of 3+4 is the grid definitions: unchanged `"*,Auto"` strings are no longer parsed and swapped
on every render. 6 and 7 are **correctness fixes**, merged as such (maintainer, 2026-12-13): before 7,
`Build(item)` returned an empty root, so a template built without being attached (measured, a drag preview,
hosted by another control) stayed empty and attach-time work (`AttachedToVisualTree`, `Loaded`, transitions,
resource lookups) ran more often than with XAML; before 6, a class added in code was removed whenever the parent
re-rendered for an unrelated reason. Only the lazy adapter name is purely an allocation change.

Migration cost of 4: on a non-string parameter Razor reads an attribute without `@` as C#
(`Margin="new(8)"`, `Background="Brushes.Red"`); with a union parameter the same markup is a string that
compiles and throws at runtime. BBAR002 found 108 such attributes in this repository's tests and samples and 484
in the app (480 rewritten mechanically to the string form, since the `Thickness` constructor order equals the
string order; two `Margin="new(...)"` on the generic `ItemsControl` were missed by the first analyzer version,
see 5a in the status table).

## What did not work, or was not kept

- **Skipping re-renders of leaf element components whose parameters are unchanged** (branch
  `experiments/skip-unchanged-leaf-renders`, not merged). `AvaloniaObject.SetParametersAsync` compared all
  parameters except delegates and collections; equal → no apply, no render, new event callbacks stored without a
  render. It skipped 164 of 496 element components per keystroke (the other 332 have `ChildContent`, a new
  delegate on every render, or an `ItemsSource`) and allocated a fifth less (283 → 228 KB). Alternating A/B
  against `main`, three runs each: keystroke 5.94 ms both, form 3.32 vs 3.47 ms, back 242 vs 248 ms, reload
  131 ms both. **No gain:** skipping a leaf saves an empty render and diff, which cost about what the
  per-parameter checks already cost. A first, stricter prototype (value types only) skipped too little and
  allocated *more*. Lesson: count the skip rate before measuring time.
- **`IHandleEvent` on the app's page** (experiment before fix 1): the page's `HandleEventAsync` only invoked the
  callback. It took a keystroke from 17.3 to 13.6 ms, but as an app-side override it silently stops re-rendering
  handlers that change component state without a view-model property. Kept only as documented library behavior
  of `DataContextComponent` (fix 1, with tests for local-state and async handlers).
- **Fixes 6 and 7 as speed-ups.** Both removed measurable work (3 MB per navigation; the triple attach and about
  1,200 theme notifications) and neither moved the time in alternating A/Bs (7: 238/242/241 vs 241/250/239 ms).
  The extra Avalonia work they removed was not where the time was.
- **Finding the navigation gap with the CPU sampler.** 60 back navigations had the same number of samples in
  both builds (9606 vs 9650). The sampler misses native time and the GC, and its probe effect is larger than the
  gap. Counting and allocation profiling found the differences (see the methodology).
- **Rejected without trying** (maintainer, 2026-12-13): value comparison for all types (unclear for mutable
  objects with identity), and app-side caching of values.

## What remains: navigation is Blazor's render pipeline

Per back navigation to the dashboard, counted by the probe (before fixes 6 and 7):

| | XAML | Razor |
|---|---|---|
| Visuals | 1417 | 1504 (+44 `ContentControl` template roots, +43 `ContentPresenter`) |
| Property changes | 60,556 | 64,164 |
| Theme-variant notifications | 4486 on 3143 objects | 6162 on 3524 objects |
| Controls notified three times | none | about 100 (TextBlocks, Buttons, ColumnDefinitions) |
| gen0 GCs / allocated | 3.9 / 58 MB | 4.5 / 72 MB |

The triple notifications came from data templates (fixed by 7: the template returned an empty root, the item's
content was rendered into it only after Avalonia attached the root, so each control of an item was attached on
its own and again in the next layout pass). Allocation profile of the back phase: Avalonia's own style work
dominates both (`StyleBase.Attach`, `Setter.Instance`, `DynamicResourceExpression`); Razor-only were
`StyledElement.ApplyClasses` (fixed by 6), Blazor render tree frames (`RenderTreeFrame[]`, `OpenRegion`),
`NativeComponentAdapter.ApplyPrependFrame` (fixed by 6), `RenderFragment` closures.

**Attribution.** The Avalonia work is about the same in both (same controls, same styles). What is left is
creating components, building and diffing render trees and the adapters: about 16% of the back phase in the CPU
profile (Blazor core about 12%, this library about 4%), roughly 35 ms of about 225 ms, the size of the gap. Like
the remaining gap per keystroke (about 1.4 ms on the dashboard: container re-rendering while child content is a
new delegate on every render), it is the cost of the approach. The remaining levers are app decisions: smaller
components around the parts that change, or keeping a page alive across navigation instead of rebuilding it.

## Memory across navigation: no leak

A rising "managed memory" line in Rider (about 2 MB per navigation, Release) was checked after fixes 6 and 7.

- **Headless**, 60 round trips on two navigation paths, heap after a forced full GC every 10 trips: flat for
  XAML (+1.6 to +1.8 KB per trip) and for the port before the fixes, with 7 alone, and on current `main`
  (−0.7 to −1.2 KB per trip, Debug included).
- **Real desktop head** (Release, own instance on a copy of a real database, GC events through EventPipe): gen2
  stayed at 42.0 MB and 37.0 MB after warm-up over 48 and 80 round trips; the heap between collections swung
  42–57 MB. The GC handle count rose (about 13,400 → 16,500 over 80 trips): weak handles freed only once their
  `WeakReference` objects are collected in gen2, not a leak by itself.
- Why a chart climbs: each navigation allocates 58–72 MB and the old page survives a few gen0/gen1 collections,
  so it is promoted and the heap grows until the next gen2 collection. That sawtooth (37–117 MB without forced
  GCs) is the same in XAML and Razor.
- **Real and constant:** the port's steady heap is about 17 MB above XAML's (56.8 vs 39.0 MB after a full GC);
  fix 7 adds 0.4–0.7 MB of it. The cause of either is not identified.

## Background verified along the way

### Web Blazor comparison (.NET 11)

Verified by decompiling `Microsoft.AspNetCore.Components` 11.0.0 (`ChangeDetection`, `RenderTreeDiffBuilder`):

- Component parameters: `ChangeDetection.MayHaveChanged` compares only primitives, string, decimal, DateTime,
  Guid, DateOnly, TimeOnly and event callbacks. Any other type (any struct, record, union, `RenderFragment`)
  counts as changed, so the child gets all parameters again. Same as here.
- HTML element attributes are diffed one by one with `object.Equals`, and their values are almost always
  strings, so unchanged attributes never reach the DOM. This library applies native values from components
  instead, so its own per-parameter comparison is the second filter.
- Microsoft's guidance (learn.microsoft.com, "ASP.NET Core Razor component rendering", read 2026-12-13):
  non-primitive parameters always re-render; use `ShouldRender`, `IHandleEvent` or non-rendering handlers,
  immutable parameter types.

### C# 15 unions as parameters (verified with SDK 11.0.100)

- `public union MarginValue(string, Thickness);` compiles to a struct; its `Equals` is `ValueType.Equals`, which
  compares the contained value (equal strings are equal; two instances of a class without value equality are
  not). `ValueType.Equals` takes the reflection path for a struct with an object field: compare `.Value`
  directly in hot code.
- Razor passes a plain attribute (`Margin="4,2"`) as a **string literal** when the parameter type is a union
  with a string case. A normal struct with `implicit operator(string)` does not get this (the literal is emitted
  as C# code, error CS1501), nor does a union without a string case (`IntOrThick N="4"` is the int 4).
  `Margin="@(new Thickness(4))"` works as before.
- A target-typed `@(new("*,Auto"))` against such a union picks the union's **string** constructor, so this
  markup compiles unchanged and becomes a value-compared string.
- Blazor's change detection does not treat the union as immutable: the child still receives its parameters on
  every parent render. The gain is in the native-apply step.
- Consumers need the .NET 11 SDK for this Razor behavior.
- **Trap:** on a non-string parameter, Razor treats an attribute value without `@` as a C# expression
  (`CornerRadius="new(1,2,3,4)"`, `Background="Brushes.Red"`, `Data="Triangle"` for a field). With a union
  parameter the same markup is a string, still compiles, and throws at runtime (`Invalid brush string:
  'Avalonia.Media.Brushes.Silver'`). This is why BBAR002 is an **error** for literals, not a hint.
- BBAR002 validates the literal per type (number counts for `Thickness`/`CornerRadius`/`Point`/…, grid lengths,
  `#hex`/`rgb()`/known color names, cursor and decoration names, path data starting with `M`, transform
  functions) and rejects C# lookalikes (`new(`, dotted names). A bare word is only accepted where Avalonia knows
  it as a name: otherwise it is most likely a field written without `@`. Strings computed at runtime
  (`Margin="@margin"`) cannot be checked and fail at runtime as before.
- Razor maps the `nameof(Component.Param)` argument of `AddComponentParameter` to the attribute in the `.razor`
  file (`#line`), but not the string literal: report on the `nameof` member name so the diagnostic lands in the
  `.razor` file. For generic components Razor passes values to a `TypeInference.Create…` method instead of
  `RuntimeHelpers.TypeCheck`; the analyzer checks both.
- Roslyn 4.14 (the analyzer's and generator's compiler package) cannot compile union conversions: analyzer tests
  that compile Razor-shaped snippets need Roslyn 5.x (test project only, `VersionOverride`). The analyzer itself
  needs no union API: it detects unions by `System.Runtime.CompilerServices.IUnion`.

### Native AOT with .NET 11

- `Microsoft.DotNet.ILCompiler` 11 builds its input list from `ResolvedFileToPublish` in
  `_ComputeIlcCompileInputs`; 10.0.x read `ManagedAssemblyToLink`. Per-assembly `TrimmerSingleWarn` metadata set
  on `ManagedAssemblyToLink` (to collapse the known IL2072 false positives in `Microsoft.AspNetCore.Components`)
  reaches ILLink but no longer ILC: the AOT smoke publish failed with four IL2072 errors after the move to
  .NET 11. Fix: set the metadata on `ResolvedFileToPublish` too (`BlazorBindings.TrimmingTests.csproj`).
  Verified: net10 branch clean, net11 commit 4 errors, fixed 0.
- Color names in string forms (`Background="CornflowerBlue"`) resolve in trimmed and AOT binaries (smoke check).

## Test methodology

The benchmark, probes and A/B scripts lived in the app's test project and in scratch files; **none of them is
committed in this repository or in the app**. This section describes them well enough to rebuild them, and lists
the traps that made earlier numbers wrong. Since then, this method lives in a committed benchmark on a synthetic
page of the same shape: [`benchmarks/`](../../benchmarks/README.md) (with traps found while building it).

### Headless benchmark

- An `Avalonia.Headless` test, **Release**, with Skia rendering (drawing to a bitmap is included for both
  builds), the app's real `App`, theme and seeded database.
- Per action 25–40 samples after a warm-up, two runs; time and allocated bytes per sample; the median is
  reported. Actions: one keystroke in a bound TextBox (dashboard and a small form), scroll 40 px, open a screen,
  navigate back to the dashboard, reload the dashboard's data.
- A sample must include all the work the action causes: Razor renders in a queued dispatcher job, and TextBox
  raises `TextChanged` from a posted job. Stopping the clock before the dispatcher queue is empty measures only
  part of the Razor side.
- The same test source runs against both builds (XAML on one branch, Razor on another, same Avalonia version).

### Real-window timing (startup and navigation)

- Temporary instrumentation logs a timing point after all queued UI work has run (a job posted at `Background`
  priority, i.e. after Razor's render jobs) **plus two frames**, so the frame that lays out and paints the result
  is done. Startup: ms from process start, 8–11 warm runs, median.
- ⚠ A first version logged on the next frame. That was wrong for Razor, which renders in a job queued after that
  frame.

### CPU profile

No tool install: the runtime's EventPipe sample profiler is switched on by environment variables, and the trace
is read with `Microsoft.Diagnostics.Tracing.TraceEvent` (package id with `Tracing`, not
`Microsoft.Diagnostics.TraceEvent`).

```sh
DOTNET_EnableEventPipe=1 DOTNET_EventPipeOutputPath=trace.nettrace DOTNET_EventPipeOutputStreaming=1 \
DOTNET_EventPipeConfig='Microsoft-DotNETCore-SampleProfiler:0:5,Microsoft-Windows-DotNETRuntime:0x14C14FCCBD:4' \
./MyApp.UiTests -method <benchmark test>
```

Run the test executable directly, not `dotnet test`, or the build processes write traces too. Put each phase in
its own `[MethodImpl(MethodImplOptions.NoInlining)]` method so samples can be split by phase (find the phase
frame in each stack, UI thread only). Read: `TraceLog.CreateFromEventPipeDataFile`, then each
`Microsoft-DotNETCore-SampleProfiler` event's `CallStack()`. EventPipe stacks are managed-only: GC time shows up
at the allocating frame (for example `Buffer.BulkMoveWithWriteBarrier` at odd places), so read allocation
numbers next to the profile.

⚠ (2026-12-14) On Linux the sampler suspends threads only at GC safe points: in optimized code its samples land
on the next polling point, not where the time went (87 % of one profile "in" a zero-length `Array.Copy` under
`RenderTreeBuilder.OpenRegion`). Its exclusive and its inclusive attribution are unreliable below the phase level.
`perf` has no such bias; the recipe (`--user-callchains`, `DOTNET_PerfMapEnabled=1`,
`DOTNET_EnableWriteXorExecute=0`) and its two traps are in [`benchmarks/README.md`](../../benchmarks/README.md)
under "Traces".

### Counting probe

For gaps the sampler cannot see. In the benchmark, subscribe to `Changed` of every registered Avalonia property
(`AvaloniaPropertyRegistry.Instance.GetRegistered/GetRegisteredAttached/GetRegisteredDirect` per type) and count
per action: property changes, theme-variant notifications per object, visuals by type, GCs and allocated bytes;
record the stack of a control notified more often than in XAML. The no-change audit is the same probe around a
re-render with unchanged data: every native property set it records is redundant work.

### Allocation profile

`DOTNET_EventPipeConfig='Microsoft-Windows-DotNETRuntime:0x1:5'` (GC keyword, verbose) gives `GCAllocationTick`
events with stacks; group by type and by first non-BCL frame, for the stacks that contain the phase method.

### Memory / leak check

- Headless: N round trips; every 10, `GC.Collect(2, GCCollectionMode.Forced, blocking: true, compacting: true)`
  + `GC.WaitForPendingFinalizers()`, three rounds, then `GC.GetTotalMemory(true)`; fit the slope per trip after a
  warm-up. Only a forced full GC proves a leak or its absence.
- Real head: GC events through EventPipe (`Microsoft-Windows-DotNETRuntime:0x1:4` → `GCStart` + `GCHeapStats`
  per collection; TraceEvent's `EventPipeEventSource`, `src.Clr.GCHeapStats`). Without a gen2 collection during
  the run, judge by the gen2 size across gen1 collections (whatever survives a navigation is promoted there).
  Stopping the app cuts a streamed trace mid-block (`FormatException: Read past end of stream`): catch it, the
  events before are intact.

### Is the result trustworthy? Checklist

Each item is a trap that produced a wrong or misleading number in this work.

- **Alternate the variants within one session** (base, variant, base, variant, …; n≥25, three rounds). Medians on
  the same machine drifted 5–10% between sessions, also for screens the change could not touch.
- **Idle machine.** An IDE indexing in the background inflated the Razor side by 20–40 ms and XAML less, which
  produced the retracted 60 ms gap.
- **Is the variant really what ran?** `version.json` stays at 0.2.0, so a repack of the library is a new package
  under the old version: delete `~/.nuget/packages/blazorbindings.avaloniabindings*`, restore with
  `--force-evaluate` (lock files otherwise fail with NU1403), and build the app with `--no-incremental` (an
  incremental build does not re-run the analyzers).
- **Release, not Debug** for time. Debug is fine for leak slopes.
- **Did the action finish?** The timing point must come after the dispatcher queue is empty and the frame is
  painted (see the next-frame trap above).
- **Headless times include Skia drawing** (36% of a keystroke before the fixes): both builds pay it, so it
  shrinks ratios; compare shares with that in mind.
- **The CPU sampler misses native time and the GC.** Equal sample counts do not mean equal time; count events and
  allocations.
- **A prototype that skips work: count what it skipped** before timing it.
- **Which JIT state was measured?** A keystroke on a large page can take twice as long while the JIT is still
  tiering its render lambdas up (hundreds of keystrokes), and what ran before the action decides how far that got.
  Say "warming" or "warm"; cross-check with `DOTNET_TieredCompilation=0`. See "JIT warm-up" above.
- **Profiles from the EventPipe sampler are safepoint-biased** in optimized code; settle "which method" with
  `perf`, counts or an A/B run.
- **A rising memory chart is not a leak** until the heap after a forced full GC rises per trip.
- **Reproduce the reported path.** The first leak runs used a different navigation path than the one reported.
- Record with each number: commit of the library and the app, SDK, Avalonia version, Release/Debug, headless or
  real window, n, and whether the run alternated.

## JIT warm-up and where the steady time goes (2026-12-14)

A second private app (a 1,250-line start page, 944 components re-rendered per keystroke, 6,077 render-tree
frames, all from one `@bind` on the page's `DataContextComponent`) measured a keystroke at about **2×** XAML's time
while the synthetic benchmark showed 1.14×. The native work per keystroke was identical in both builds (11
property changes, all on the TextBox). The gap was the JIT, plus Blazor's whole-page render:

| Runtime configuration (same session, n = 20) | XAML | Razor | Ratio | Razor Blazor phase |
|---|---:|---:|---:|---:|
| default (tiered JIT, Dynamic PGO) | 3.84 ms | 7.22 ms | 1.88× | 3.30 ms |
| `TieredPGO=0` | 3.27 ms | 5.77 ms | 1.76× | 2.43 ms |
| `TC_CallCountingDelayMs=0` | 3.35 ms | 5.04 ms | 1.50× | 1.66 ms |
| ReadyToRun publish | 3.45 ms | 5.88 ms | 1.70× | 2.40 ms |
| `TieredCompilation=0` (everything fully optimized) | 2.72 ms | 3.91 ms | 1.44× | 1.13 ms |
| warm: after the JIT went quiet (~1,400 keystrokes), 3 × 30 | 2.63 ms | 3.66 ms | 1.39× | 0.99 ms |

- **Why Razor warms up so slowly.** Each nested `ChildContent` (and each data-template body) compiles to its own
  lambda, so a large page is hundreds of small methods that each run once per render. Every method starts at
  tier 0 (or as ReadyToRun code) and is promoted only after about 30 calls, counted only after 100 ms without
  any new tier-0 compilation; a page that keeps compiling keeps restarting that delay, and with Dynamic PGO a
  method passes an extra instrumented tier. OFFICIAL (learn.microsoft.com, "Runtime configuration options for
  compilation", 2026-12-14): the knobs `TieredCompilation`, `TC_QuickJitForLoops`, `TieredPGO`, `ReadyToRun`
  and their `runtimeconfig.json` names. The 30-call threshold and 100 ms delay come from the runtime's design
  doc (github.com/dotnet/runtime, `docs/design/features/tiered-compilation.md`), not from the official docs.
- **A library-side lever without app changes.** `System.Runtime.TieredCompilation.CallCountingDelayMs = 0` is read
  from `runtimeconfig.json` (verified: the keystroke went from 7.96 ms to 5.1–5.2 ms), so the package could set it
  for consuming apps through `buildTransitive` (`RuntimeHostConfigurationOption`, as `BlazorBindingsMetricsSupport`
  does), with an opt-out property. Navigation did not change, and cold start on the desktop did not get slower
  (4.05–4.12 s vs 4.16–4.36 s, 5 runs, 16 threads). Open: startup on a slow Android device, and whether a UI
  library should change a process-wide runtime setting at all (maintainer decision).
- **Fewer wrapper components: small gain.** About half of the 944 rendered components were the library's own
  wrappers (`ContentPropertyComponent`, `ListContentPropertyComponent`, data-template parts). A prototype that lets
  `Panel` and `Decorator` take their `ChildContent` directly (the element implements `IContainerElementHandler`
  against `Children`/`Child`) cut 944 → 736 renders per keystroke, pixel-identical, 370 of 371 tests passing (text
  inside a `Border` lost the wrapper's "does not accept text" error). It gave nothing measurable under the default
  JIT and about 10 % of the Blazor phase fully optimized: a wrapper render costs ~0.6 µs. Not pursued.
- **Where the warm time goes** (`perf`, fully optimized, 45,000 samples; shares of Blazor's render queue, which is
  42 % of the keystroke, the rest being layout, drawing and the TextBox): diffing 62 % (`ComputeDiff`), of which
  pushing parameters into child components 43 %; the library's element `SetParametersAsync` 32 %; reflection
  parameter setting for non-element components 8.6 %. The library's `HandleParameter` is 21 %:
  - ~12 % is the **dispatch itself** (overstated, see "One parameter lookup per element" below: the inlined case
    bodies were counted too): a parameter falls through one string `switch` per class level, 8–10 deep for
    a `Button` (Button → ContentControl → TemplatedControl → Control → InputElement → Layoutable → Visual →
    StyledElement → Animatable → AvaloniaObject);
  - ~6 % is **`ParameterEquality.AreEqual(object, object)`**: generated code passes the typed union value as
    `object`, which boxes a nullable struct per comparison and unwraps it through an `IUnion` type check;
  - ~2 % is **attached properties** (`Grid.Column`, `AutomationProperties.AutomationId`) applied to the control on
    every render, without an equality check.

  Those three are library fixes that need no app change, worth roughly a third of the steady render-queue time
  together; tracked in the private app's backlog for now. The rest is Blazor re-rendering the whole page because
  the `@bind` handler belongs to it; a smaller render scope (the bound control in its own component) is an app
  change.

## Union and value-type parameters compared without boxing (2026-12-15)

Generated components used to call `ParameterEquality.AreEqual(object, object)` with the stored parameter value: a
`double?`, an enum or a union (`BrushValue?`) was boxed on every comparison, for every parameter of every render. The
generator now emits `AreEqualUnion<T>(T?, object?)` for union parameters (reads `Value` through a constrained call:
a C# 15 union keeps its case as an object already, so nothing is boxed) and `AreEqualValue<T>(T?, object?)` for other
value types (`EqualityComparer<T>.Default`); reference and generic parameters keep `AreEqual`. Same results (tests),
0 bytes per typed comparison (test). One quick A/B round each: the synthetic dashboard keystroke allocates
106.5 → 98.5 KB (−7.5 %); a private app's 944-component page 131.5 → 108.8 KB (−17.3 %). Times did not move beyond
single-round noise.

**Still boxed: value-type cases of the unions themselves.** `union ThicknessValue(string?, Thickness?)` stores its
case in one `object` field, so `Margin="@(new Thickness(4))"` boxes the `Thickness` on every render (the string form
`Margin="4"` does not). C# 15 also accepts hand-shaped *custom unions*, which several generators produce
(NonboxingUnion, Purview.Unions, Non-Boxing-Unions, Ferrous.Unions; read 2026-12-15, not adopted). Common shape and
the edge cases they solve:

- `[System.Runtime.CompilerServices.Union]` struct implementing `IUnion`; a constructor per case; `HasValue`; one
  `TryGetValue(out T)` per case, which the compiler uses for `is`/`switch` without boxing. `object? Value` is still
  part of the contract and boxes a value-type case on every read, in all of them.
- Storage: a typed field per case plus a tag (`byte` up to 255 cases; 0 = no case, so `default` is empty and every
  `TryGetValue` is false). NonboxingUnion keeps the fields sequential on purpose (explicit layouts hurt the JIT and are
  unsound with references); Non-Boxing-Unions overlaps unmanaged cases with `FieldOffset(0)` and shares one `object`
  field for all reference cases.
- A nullable case (`Thickness?`, `int?`) collapses to its underlying type; null means no case. Reference cases are
  stored nullable, exposed non-null with `NotNullWhen(true)`.
- Equality: only NonboxingUnion generates `IEquatable<T>`/`==` (same case and `EqualityComparer<T>` on the value);
  without it a struct union falls back to `ValueType.Equals`, which boxes and reflects. Purview rejects two case
  types that convert into each other (UNI0008).
- Generic cases: Non-Boxing-Unions binds a generic path through reflection (`MakeGenericMethod`): not trim/AOT safe.

For this library, such unions would remove the creation box only for computed values, and `AreEqualUnion` would have
to switch from `Value` (which would then box) to the union's typed equality. Not worth it while the string form is
the common case; revisit if profiles show union creation.

## Attached properties: unchanged values skipped, no reflection call (2026-12-15)

Attached property values (the attribute form `Grid.Column="1"`, `AutomationProperties.AutomationId="…"`, and the
`Attached` callback) were set on the native control on every render, even when unchanged. `AvaloniaObject` now skips
a value equal to the last applied one (`ParameterEquality.AreEqual`), like element parameters; `UnsetValue` still
clears. The `Attached` callback is called typed: generated elements override `InvokeAttached` with
`attached is Action<Self>` (contravariance covers callbacks typed for a base component); `DynamicInvoke` remains only
for hand-written wrappers. Its dictionary is reused and the removed-keys check is a loop instead of LINQ.

One quick A/B round each, against the non-boxing comparison above: the synthetic page (15 attached values) shows no
measurable change. A private app's page with 1,026 attribute-form attached values: warm keystroke 3.72 → 3.55 ms
(−4.6 %), data reload 93.0 → 89.7 ms (−3.6 %), keystroke allocations 109 → 106 KB; the warming keystroke's +16 % in
that round was noise (alternating single-action runs: medians 7.13 vs 7.07 ms).

**Correction:** the reflection invoke stub that keeps compiling during the warm keystroke (benchmark README, "Traps")
is Blazor's, not this path: `EventCallback<T>.InvokeAsync` with an `IHandleEvent` receiver calls
`EventCallbackWorkItem.InvokeAsync(object)`, which invokes a typed delegate (the `@bind` setter's `Action<string>`)
through `MethodInfo.Invoke` (stack trace, Microsoft.AspNetCore.Components 11.0.0). Every `@bind` event of a
`DataContextComponent` pays it. The library could avoid it for its own receivers (`GetReceiver`/`GetDelegate` exist,
the generated handlers know `T`); not done.

## One parameter lookup per element: measured, not adopted (2026-12-15)

The profile above put ~12 % of the render queue on the **dispatch** in `HandleParameter`: a name falls through one
generated string `switch` per class level until a level knows it. Tried: resolve every parameter in one lookup.
Maintainer decision: not adopted; the design is recorded here because it is a reusable shape.

**Why not one flattened switch per element** (the obvious form): a `Button`'s chain has 112 cases (Button 8,
ContentControl 5, TemplatedControl 17, Control 7, InputElement 39, Layoutable 12, Visual 14, StyledElement 9,
Animatable 1). Copying every ancestor's cases into each of the 132 generated elements gives ~14,000 cases instead of
760. And an app that wraps its own controls compiles the generated code in its own assembly, where the library's
per-level case code is not reachable.

**What was built instead: a per-type parameter handler table.**

```csharp
// Library: immutable, built once per generated type.
public sealed class ParameterHandlerTable
{
    private readonly Dictionary<string, Action<AvaloniaObject, object?>> _handlers;
    public static ParameterHandlerTable Empty { get; } = new(new());
    // New table = this one + handlers; a handler replaces one of the same name (derived wins, like the switch order).
    public ParameterHandlerTable Extend(params ReadOnlySpan<(string Name, Action<AvaloniaObject, object?> Handler)> handlers);
    public bool TryGetHandler(string name, [MaybeNullWhen(false)] out Action<AvaloniaObject, object?> handler);
}

// AvaloniaObject: the chain's root, and the one lookup.
protected static ParameterHandlerTable TypeParameterHandlers => ParameterHandlerTable.Empty;
protected virtual ParameterHandlerTable ParameterHandlers => TypeParameterHandlers;
protected virtual void HandleParameter(string name, object? value)
{
    if (ParameterHandlers.TryGetHandler(name, out var handler)) { handler(this, value); return; }
    // then as before: Attached, HandleAdditionalParameter, ChildContent, attached-property registry, throw
}

// Generated per element (no HandleParameter override any more):
protected static new ParameterHandlerTable TypeParameterHandlers { get; } =
    ContentControl.TypeParameterHandlers.Extend(
        (nameof(ClickMode), static (component, value) => ((Button)component).HandleClickModeParameter(value)),
        (nameof(OnClick), static (component, value) => ((Button)component).HandleOnClickParameter(value)) /* … */);
protected override ParameterHandlerTable ParameterHandlers => TypeParameterHandlers;
private void HandleClickModeParameter(object value) { /* the former case body, unchanged */ }
```

Properties of the shape:

- **Works across assemblies.** A consumer's generated wrapper extends `<Base>.TypeParameterHandlers` (one protected
  static per type, reached through the base type's name) and never needs the base's per-parameter code: the base's
  delegates are already in the table.
- **Static, cast-only delegates.** `static` lambdas are cached once; the per-call cost is a type check and a direct
  call. The case bodies became private instance methods, so the event handlers stay local functions of `this` and
  `-=`/`+=` keep matching across renders (a lambda capturing the component would allocate a closure per call and
  never unsubscribe).
- **Generic elements** (`ListBox<T>`) get one table per instantiation, through the static of the closed type.
- **Hand-written wrappers keep working unchanged:** they still override `HandleParameter` and call `base`, which
  ends in `AvaloniaObject`'s lookup with the most derived generated type's table. One order change: a hand-written
  override in a *middle* class is now asked before a derived generated class's parameters (matters only on a name
  collision).
- **Cost:** +2,000 generated lines (+9,154 / −7,159; each case became a method with a header), and new public API
  (`ParameterHandlerTable`, two protected members on every element). Tables build on first use of each type.

**Result.** 0 warnings, 378 tests, trimmed and AOT smoke pass, gate 0 worse. A private app's 944-component page, one
quick A/B round: warm keystroke 3.62 → 3.62 ms, other actions within single-round noise (the XAML side, untouchable
by the change, moved up to +12 %), allocations unchanged. `perf` on the steady keystroke (fully optimized, ~21,500
samples each, one session), shares of the render queue:

| build | dispatch | `HandleParameter` inclusive |
|---|---|---|
| switch per class level | 10.4 % | 13.1 % |
| table, `Dictionary` | 7.6 % | 11.1 % |
| table, `FrozenDictionary` | 8.5 % | 12.4 % |

So about 3 % of the render queue, ~1 % of the keystroke. Two reasons the gain is small:

- **The "12 %" was overstated.** The switches had their case bodies inlined, so their self time also held the
  casts and property assignments, not only the string matching. Only part of it was ever dispatch.
- **A dictionary lookup is not free.** `Dictionary<string, Action<…>>` is a shared-generic (`__Canon`) instantiation:
  each lookup pays a runtime generic-dictionary lookup (`CreateDictionaryLookupHelper`), an interface call to the
  comparer (`VSD_DispatchStub`) and CoreLib's precompiled hashing (`[unknown]` frames in perf). `FrozenDictionary`
  (ordinal string keys) was no better here.

The code was not merged.

## Open questions

- What makes up the constant 17 MB of extra steady heap, and the 0.4–0.7 MB from fix 7?
- Startup and real-window navigation after the fixes (measured only before them).
- A real low-end phone (only an emulator on a fast x86 host was measured), battery, hot reload of `.razor` files.
- ~~A committed, re-runnable benchmark in this repository (a synthetic large page), so the numbers no longer depend
  on a private app.~~ Done: [`benchmarks/`](../../benchmarks/README.md). On its synthetic page (about 2,400 visuals,
  headless, Skia), Razor takes 1.13× XAML's time to build the page, 1.15× for a keystroke (4.7× the allocations),
  and keeps 31.6 MB steady heap vs 26.0 MB; no leak in 60 round trips.

## Decisions (maintainer, 2026-12-13)

- Move to .NET 11 and C# 15 unions; breaking API changes are acceptable.
- Goal: the library makes the performant way the easy way, keeps native types (`Thickness`, …) usable, and never
  relies on apps caching values for performance.
- Do: (1) one render per event in `DataContextComponent`; (2) drop echoed change events in the generator;
  (3) value comparison for parameter types where equality is well defined, used for the object case of union
  parameters too; (4) union parameters (string + native type) for types Avalonia parses from strings;
  (5) analyzer: suggest the string form, warn on inline creation of objects with identity (`Transitions`,
  flyouts).
- Skipping leaf re-renders: tried, no gain, not adopted.
- One parameter lookup per element (handler table): tried, ~1 % of a keystroke, not adopted (2026-12-15).
- Fixes 6 and 7: merged as correctness fixes.
- Rejected: value comparison for all types; app-side caching.

## Status

| Step | Branch / commit | Result |
|---|---|---|
| 0. Class attribute applied as a difference | `bugfixes/class-reapply-flash` `c7d2c073` | `ClassAttributeTests`: two of four fail on the old code |
| 1. One render per event (`DataContextComponent` implements `IHandleEvent`) | `bugfixes/redundant-rerenders` `86466a07` | tests: renders once, local-state handlers and async handlers still render |
| 2. Echoed change events dropped (generator template, 19 two-way handlers in 15 components) | `bugfixes/redundant-rerenders` `00e7f225` | tests: parameter value, user edit, normalizing handler, sync PropertyChanged |
| Target .NET 11 / C# 15 | `features/union-parameters` `2b4de1d1` | builds and tests unchanged |
| 3. `ParameterEquality.AreEqual` in generated components and attachments | `features/union-parameters` `c0e41a9f` | tests: equal new grid definitions, dash list, transform and brush keep the native instance; changes still apply |
| 4. Union parameters: 23 `*Value` unions in `Values/`, 85 parameters in 40 components; tests and samples migrated (breaking) | `features/union-parameters` | tests: string form parsed, native value kept, null not set, unchanged string not applied again, target-typed `new(...)` |
| 5. Analyzers BBAR002 (error), BBAR003 (info: constant object can be a string), BBAR004 (warning: new transitions/flyout/context menu/data template in markup) | `features/union-parameters` | 35 analyzer tests; 0 warnings; 348 tests; trimmed + AOT smoke 17/17 |
| 5a. BBAR002 also for generic components (`TypeInference.Create…`) | `features/union-parameters` | found in the app: two `Margin="new(...)"` on `ItemsControl` threw at runtime; test added |
| Skip unchanged leaf renders | `experiments/skip-unchanged-leaf-renders` (not merged) | 357 tests; no time gain, see above |
| 6. Unchanged `class` not re-applied; class diff without LINQ; lazy adapter debug name | `bugfixes/render-allocations` `ebf9f99e` | test: a class added in code stays until the attribute changes; 350 tests |
| 7. Data template item rendered before its root is returned | `bugfixes/template-content-before-attach` `5b8e4286` | test: a template built without attaching has its content; 351 tests, trimmed + AOT smoke pass |
| One parameter lookup per element (handler table) | not committed (design recorded above) | 378 tests, gate 0 worse; ~1 % of a keystroke, not adopted |
