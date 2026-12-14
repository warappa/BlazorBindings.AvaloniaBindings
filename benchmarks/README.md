# Benchmarks

A headless benchmark of the library and a local gate on top of it. It answers:

- **Is there a leak?** Navigation round trips; afterwards pages, components and controls must be collectable, live
  counters must be back where they started, and the heap after full collections must not grow per trip.
- **How much memory, and on what?** Allocated bytes per user action, the steady heap, and with `--trace alloc` the
  allocations by component (Blazor, this library, Avalonia, Skia), method and type.
- **How much time, and on what?** Time per action, split into phases (Blazor render and diff, applying to native
  controls, Avalonia layout, rendering and drawing, other), with `--trace cpu` by component and method.

and, against the values committed in `baseline.json`: **did memory or performance get better or worse?**

The method follows [`docs/research/rendering-performance-2026-12.md`](../docs/research/rendering-performance-2026-12.md)
(its "Test methodology" section and its checklist of traps), which measured a private app; this benchmark measures a
synthetic page of the same shape, committed and re-runnable.

## Quick start

```sh
benchmarks/gate.sh                       # run (about 2 minutes) and compare with baseline.json; exit 1 if worse
benchmarks/gate.sh --update-baseline     # accept the current numbers: commit baseline.json + history.jsonl with the change
benchmarks/gate.sh --ab main             # alternate this checkout and main in one session: the answer for time
benchmarks/gate.sh --trace alloc keystroke-dashboard          # where the allocations of one action go
benchmarks/gate.sh --trace cpu build-dashboard xaml           # where the time goes (variant razor or xaml)
benchmarks/gate.sh --history ratio.time  # medians over the accepted baselines
benchmarks/gate.sh --dashboard           # artifacts/benchmarks/dashboard.html (also written after every run)
```

Options for a run: `--samples N` (30), `--warmup N` (10), `--actions a,b`, `--trips N` (60), `--no-leak`, `--no-warm`, `--no-drawing`;
for `--ab` also `--rounds N` (3). Results go to `artifacts/benchmarks/` (not committed): the run's JSON, the leak checks'
JSON, the twin pictures and traces. The benchmark itself is `BlazorBindings.Benchmarks` (`dotnet run -c Release --
list` shows the actions); `gate.sh` builds it in Release with `--no-incremental` and wraps its commands.

Run it on an idle machine (an IDE indexing in the background inflated one side by 20–40 ms in the research).

## What runs

**Two variants of the same pages**, each in its own headless window with the Fluent theme, the Inter font and Skia
drawing (drawing to a bitmap is part of every sample, as for a real window; `--no-drawing` leaves it out):

- **razor**: the pages in `Razor/`, rendered by the library (`NavigationPage` root, `INavigation` for push and pop).
- **xaml**: their twins in `Xaml/`, plain Avalonia with compiled bindings, hosted the same way.

The large page (`Dashboard.razor` / `DashboardView.axaml`) has the shape of the research app's dashboard: about 2,400
visuals, data-templated lists, grids with column definitions, a bound `TextBox` per row, brushes from view-model
getters, one `DataContextComponent` whose `@bind` handlers re-render the whole page. **Change both files together.**
The run starts with a twin check: the visuals by type must match, apart from the `ContentControl` and
`ContentPresenter` the library adds per data-template item (+124 each here; else the run stops), and both pages are
saved as pictures and compared pixel by pixel.

**Actions** (`Harness/Actions.cs`):

| Action | Variants | What |
|---|---|---|
| `keystroke-dashboard` | both | type or delete a character in a bound `TextBox` of the large page (real keyboard input) |
| `keystroke-form` | both | the same on a small form |
| `scroll-40px` | both | scroll the large page by 40 px |
| `build-dashboard` | both | switch from the detail page to the large page, built anew (the research's "back to the dashboard") |
| `reload-data` | both | replace the large page's data with new objects of the same content |
| `unrelated-change` | both | change one view-model property shown by one `TextBlock`: XAML updates one binding, Razor re-renders the page |
| `push-pop-detail` | both | push a page onto the navigation page and pop it |
| `list-inline-10/100/1000` | razor | render rows into an empty list (Blazor's render-list benchmark: the cost per row, and whether it grows linearly) |
| `list-components-1000` | razor | the same rows as one component each (Blazor's grid benchmark: the cost of component granularity) |
| `list-rotate-inline-100`, `list-rotate-keyed-100` | razor | move every row by one, without and with `@key` |
| `list-reverse-inline-100`, `list-reverse-keyed-100` | razor | reverse the rows (a sort toggle), without and with `@key` |
| `keystroke-dashboard.warm`, `keystroke-form.warm`, `scroll-40px.warm` | both | the same actions once the JIT is done with them (below) |

**Two measurements of the cheap actions.** They run first, so their plain numbers include the JIT warm-up of a fresh
process: 10 warm-up runs, then the samples, as a user meets them in the first minutes. Their `.warm` twins run after
all other actions: the action repeats (both variants in turn) until a batch of 100 compiles at most 30 methods (not
zero: the keystroke keeps rebuilding a reflection invoke stub in Blazor's event path, see "Traps"; at least 300, at most 1,000 repetitions, which bounds the warm pass at under a minute per action; a warning if the JIT is still busy), then the same samples.
`warmup.repetitions` records how long that took (shown, not judged). Both are gated. `--no-warm` skips the warm pass.

**A sample** (`Harness/Runner.cs`): prepare (untimed), a full garbage collection (untimed), then the action and
everything it causes: queued dispatcher jobs (Razor renders in one, a `TextBox` raises `TextChanged` from one), layout
and the drawn frame (render timer ticks). After a warm-up of 10 runs, 30 samples per variant, alternating which variant
goes first. Before the samples, one extra settle round must find no work left (else a warning: the samples would miss
part of the action), and the action's check must pass (e.g. the keystroke reached the view model).

**Phases** come from meters, not from stopwatches around code: Blazor's `aspnetcore.components.render_diff.duration`,
the library's `blazorbindings.apply_batch.duration` (see the main Readme, "Metrics"), and Avalonia's
`avalonia.ui.measure/arrange/render.time` and `avalonia.comp.*`. Times are exclusive: a Blazor render inside a layout
pass (a data template building its item during measure) counts as Blazor. `other` is the rest (dispatcher, bindings,
input handling, the action itself); if it grows, a phase is missing.

**Counting runs** (3 per action and variant, never mixed with timed samples): every native property change (a
subscription to all registered Avalonia properties), theme-variant notifications, components rendered, render tree
edits, `DataContextComponent` render requests by trigger, Avalonia's style and resource activities. They also fill the
"on what" tables in the result JSON (`details`): parameter updates per component type, property changes per property,
Avalonia activities.

**Leak check** (`Harness/LeakCheck.cs`, a fresh process per variant): 5 + 60 round trips (build the large page, push
and pop the detail page), a forced compacting full collection every 10 trips. Judged for razor only (xaml is the
reference):

- weak references to every page component, page control and pushed page must be dead at the end (needs Release,
  like Avalonia's leak tests: Debug keeps locals alive),
- `avalonia.ui.visual.count`, `avalonia.ui.dispatcher.timer.count` and `blazorbindings.components.live` must be back at
  their value after the warm-up,
- the heap after full collections must not grow by more than 8 KB per trip,
- the steady heap after a full collection (shown for both: the research's "Razor's steady heap is larger" question).

## The gate

`compare` judges each metric with gating against `baseline.json`. A metric is **worse** only if every condition of
its rule holds (like the .NET performance bot: a relative threshold, a minimum absolute change and, for times,
significance); anything else is the same, noise or better.

| Gate | Metrics | Worse when |
|---|---|---|
| ratio | `<action>/ratio.time` (Razor/XAML, paired samples of the same run) | more than 5 %, more than 0.02, and Welch's t above 2; only on the baseline's machine |
| bytes | `<action>/razor/alloc` | more than 3 % and 4 KB |
| count | `<action>/razor/count.*` (property changes, components, edits, render requests, style activities; not visuals and dropped binding echoes, shown only) | more than 1 % and more than 1 |
| zero | `leak/razor/alive.*`, `leak/razor/drift.*` | not 0, whatever the baseline says |
| slope | `leak/razor/slope` | more than 8 KB per trip |
| heap | `leak/razor/steady_heap` | more than 5 % and 512 KB |

**Absolute times are not gated against the stored baseline**: medians drift 5–10 % between sessions on the same
machine. They are recorded, and `--ab <ref>` compares them properly: this checkout's benchmark against the other
commit's library (built in a temporary git worktree), alternated in one session, three rounds, with a bootstrap 95 %
confidence interval of the median difference. The time ratio is gated because both variants run in the same session.
XAML numbers are never judged: they change with Avalonia, not with the library.

The baseline records the machine's **fingerprint** (CPU, cores, OS family, runtime major.minor, drawing; no host name).
On another machine the ratios are skipped and only counts, bytes and leaks are judged: record your own baseline there
before relying on time.

**Updating the baseline** (`--update-baseline`) writes `baseline.json` and appends a line to `history.jsonl` (the trend
over commits, `--history`). Do it together with the change that moved the numbers, from a clean working tree, and say
in the commit message why the numbers changed. Bytes and counts depend on the .NET and Avalonia versions: update the
baseline when those change.

When a metric is worse, the gate names the next step, e.g. `benchmarks/gate.sh --trace alloc keystroke-dashboard`.

## Dashboard

`artifacts/benchmarks/dashboard.html` is written after every gate and A/B run, and by `benchmarks/gate.sh
--dashboard`. It is one self-contained file: open it from disk, it needs no server and no network. The data (the
committed `history.jsonl` and `baseline.json`, and the newest 30 local runs, option `--runs`) is embedded into it,
because a page opened from `file://` may not load other local files.

- **Overview**: a run's environment, and every gated metric judged against the committed baseline (with the previous
  local run's value next to it, to see what changed since), by the gate's own
  rules (`Comparer.JudgeAll`), so the page and `compare` always agree. "Size" grades a change in multiples of the
  gate's threshold (`Comparer.Rules`, exported into the page): noise up to 1×, slight up to 2×, clear up to 5×, large
  up to 20×, huge beyond; a leak is always huge.
- **History**: a time window (1 hour to 1 year, default 1 month) with one scrollbar that moves all charts together;
  a chart per metric (Razor and its XAML twin in one chart, on one scale) over the accepted baselines (line) and the local runs (rings), with a filter and
  presets (`ratio.time`, `razor/alloc`, ...); each chart names its unit and which way is better ("lower is better",
  with a strip beside the axis, red toward worse and green toward better); a dashed line marks a change of Avalonia, .NET or machine between
  baselines, where numbers stop being comparable.
- **Run details**: per action the time by phase (Razor and XAML), every sample, all numbers with their spread, and
  the "on what" tables of the counting runs; the leak check (heap per checkpoint, live objects, drift) and the twin
  check.
- **Compare runs**: the medians of two runs and their change, largest first, with the gate's verdict and size grade
  of B against A. Absolute
  times aren't graded (they drift between sessions): for time between two commits use `--ab`.

The page is a template (`BlazorBindings.Benchmarks/Dashboard/dashboard.html`, plain HTML, CSS and JavaScript); the
`dashboard` command (`Dashboard/DashboardWriter.cs`) embeds the data. The markup is in `<template>` elements with a
little code in them, Blazor style (`{{ }}`, `:attribute`, `@event`, `each`, `if`, `<x-use>`; described above them);
a logic script prepares what they show, and a helpers script after it holds the template engine, number formatting and
the charts.

## Traces

`--trace cpu|alloc <action> [razor|xaml]` runs the action in a loop for 15 s in a child process with the runtime's
EventPipe switched on by environment variables (no tool to install) and summarizes the stacks inside the timed action:
by component (the innermost frame outside the .NET base library), by method and, for allocations, by type. The CPU
sampler sees managed stacks only: native drawing and the GC show up at the calling managed frame; read allocations next
to it. The `.nettrace` file stays in `artifacts/benchmarks/` for PerfView or `dotnet-trace`.

⚠ **The EventPipe sampler is biased on Linux.** It suspends threads only at GC safe points, so in optimized code a
sample lands on the next polling point, not where the time went: in one profile 87 % of the samples sat "in" a
zero-length `Array.Copy` under `RenderTreeBuilder.OpenRegion`. Use `--trace cpu` for the rough picture (which
component, which phase); for "which method" use `perf` (below), counts, or an A/B run.

**`perf` gives unbiased samples with resolved managed frames** (Linux, no root, verified with
`kernel.perf_event_paranoid = 2`):

```sh
DOTNET_PerfMapEnabled=1 DOTNET_EnableWriteXorExecute=0 \
  perf record -e cpu-clock:u -F 2999 -g --user-callchains -o out.data -- \
  benchmarks/BlazorBindings.Benchmarks/bin/Release/net11.0/BlazorBindings.Benchmarks steady --action <action> --variant razor
perf script -i out.data -F ip,sym > out.txt   # fold the stacks; keep those through the timed method
```

- Plain `-g` also asks for **kernel** call chains, which `perf_event_paranoid = 2` forbids, so the whole event is
  refused ("Failure to open event 'cpu-clock:u'", even with `:u`). `--user-callchains` fixes it.
- `DOTNET_PerfMapEnabled=1` writes `/tmp/perf-<pid>.map`, but with the default W^X double mapping the JIT code runs
  from a mapping perf does not match to it: every managed frame is `[unknown]`. `DOTNET_EnableWriteXorExecute=0`
  fixes it (for profiling only; it changes the code's memory protection).
- Frames carry their tier (`[Optimized]`, `[QuickJitted]`, `[OptimizedTier1]`, …): a profile of a warming process
  mixes tiers. For the steady cost, warm the action fully first or run with `DOTNET_TieredCompilation=0`.

## Traps found while building this

Each made the numbers wrong before it was fixed; keep them in mind when changing the harness.

- **Garbage collections lock in phase with alternating variants.** A collection runs after a fixed amount of
  allocation; with strict alternation it landed on every other Razor sample (+70–80 ms) and never on XAML, which made
  building the large page look 1.9× slower instead of 1.14×. Hence the full collection before every sample.
- **The process-wide allocation counter counts a fresh allocation context** after that collection (+9 KB on every
  sample). The UI thread's counter (`GC.GetAllocatedBytesForCurrentThread`) doesn't.
- **One keyboard device for all windows.** Focusing the XAML text box took the keyboard away from the Razor window:
  focus before every sample. A keystroke check that compares parity of "x" passes when no keystroke arrives at all:
  compare before and after.
- **Asymmetric state.** Showing the page that is already shown changed nothing for Razor but rebuilt XAML's view; after
  scrolling, Razor's changed text was off screen and nothing was drawn. Every action now starts on a freshly built page.
- **A Blazor component keeps its previous render tree** for the next diff, so a parent still references the child it
  removed last until it renders again: one page component stays reachable after navigating away (bounded at one, not a
  leak). The leak check lets the shell render twice more before counting.
- **`avalonia.ui.event.handler.count` is no leak signal**: it goes down when a handler is removed, not when its control
  is collected, and grows with every page built, in XAML too. It is shown, not judged.
- **Warm-up:** tiered compilation kept the first ~10 samples of the large page slower.
- **JIT tiering decides keystroke numbers, and action order decides tiering.** `keystroke-dashboard` used to run
  after `build-dashboard`'s warm-up and samples, which had already run most of the page's render code: its number was
  close to the steady state (Blazor phase 0.8 ms, 1.14× XAML). Run as the first action, the same keystroke measured a
  Blazor phase of 3.7 ms and 1.53×. Hence the order above and the `.warm` twins. A real page is worse: every nested `ChildContent` lambda of a large `.razor` file
  is its own method, so one keystroke runs hundreds of methods once each. In a private app's 1,250-line page,
  `System.Runtime.JitInfo.GetCompiledMethodCount()` still rose by 1,000–4,000 per 100 keystrokes after ten warm-up
  keystrokes, and only went quiet (≤ 10 per 100) after about 900–1,400 keystrokes. XAML went quiet after the
  first few hundred. So a keystroke ratio means "warming" or "warm" depending on what ran before; say which.
  Ways to tell: compare with `DOTNET_TieredCompilation=0` (everything fully optimized from the start), or count
  compiled methods per batch of repetitions and time only once a batch compiles (almost) nothing, with a minimum
  number of repetitions, because while the runtime counts calls before the next tier, nothing compiles either.
  This benchmark measures both (above); see also the research doc's "JIT warm-up" section.
- **Some compilation never stops.** After the warm-up, the large page's keystroke still compiled ~18 methods per 100
  repetitions once the other actions had run: all of them `dynamicClass::InvokeStub_Action`1.Invoke`, a reflection
  invoke stub. It is **Blazor's**: `EventCallback<T>.InvokeAsync` with an `IHandleEvent` receiver (every
  `DataContextComponent`, every `ComponentBase`) passes an `EventCallbackWorkItem`, whose `InvokeAsync(object)` calls
  a typed delegate such as the `@bind` setter's `Action<string>` through `MethodInfo.Invoke` (verified with a stack
  trace, Microsoft.AspNetCore.Components 11.0.0). Why the runtime keeps rebuilding the stub instead of reusing it is
  not verified. Found with an `EventListener` on the
  runtime's JIT events (`Microsoft-Windows-DotNETRuntime`, keyword `0x10`, `MethodLoadVerbose`): count by
  namespace + name to see what a "still busy" JIT is doing.
- **Theme transitions keep running after an action.** A theme whose controls animate (e.g. a 120 ms brush
  transition on hover or press, driven by wall-clock time) leaves layout and render work after the dispatcher queue
  is empty, at a random point of the animation: the "work left after settling" warning, noise in every sample.
  Set the theme's transition durations to zero in the benchmark (the private app's theme reads one resource for
  that), or the measured action ends mid-animation.

## Not covered

Startup, a real window (compositor on its own thread, GPU), Android and other platforms, a slow device. The synthetic
page has the research app's shape, not its content: a green gate does not prove a real app is fine. The XAML twin
measures the cost of the approach; the A/B mode measures the cost of a change.
