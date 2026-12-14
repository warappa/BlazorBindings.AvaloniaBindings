# AGENTS.md

Guidance for AI coding agents (and humans) working in this repository.
Tool setup and conventions: see [`docs/ai-agents.md`](docs/ai-agents.md).

## Project

**BlazorBindings.AvaloniaBindings** lets you build native [Avalonia](https://avaloniaui.net/) apps with the
Blazor/Razor component model. Blazor components wrap **real Avalonia controls** (no HTML/hybrid rendering).
It is a fork of Dreamescaper's MobileBlazorBindings (MAUI); some MAUI-era names and commented-out code remain
(e.g. in `samples/ControlGallery`). Status: experimental.

Requirements: **.NET 11 SDK** (C# 15), **Avalonia 12** (Avalonia 11.3 is maintained on the `avalonia-11` branch, last release tag `v0.1`). Package versions are managed centrally in
`Directory.Packages.props` (never put a `Version=` on a `PackageReference`). Versioning uses Nerdbank.GitVersioning (`version.json`).

## Collaboration

Act as a sparring partner: neither a yes-man nor a nay-man.

- Be honest and respectful. If a plan, fix or design looks wrong, fragile, or worse than an alternative, say so
  plainly before implementing it, explain why, and propose the better option.
- Push back with substance (concrete risks, evidence from the code, tests or docs), not by reflex. When a plan is
  good, say so briefly and get on with it; don't invent objections.
- Point out blind spots: side effects, missed cases, conflicts with conventions in this file.
- The maintainer has the final say.

## Layout

| Path | What |
|---|---|
| `src/BlazorBindings.AvaloniaBindings.Core` | Renderer-agnostic core: `NativeComponentRenderer`, `ElementManager`, element handler interfaces |
| `src/BlazorBindings.AvaloniaBindings` | The library: `Elements/` (Blazor wrappers of Avalonia controls), renderer, `Navigation/` (`INavigation` on Avalonia's `NavigationPage`) |
| `src/BlazorBindings.AvaloniaBindings/Properties/AttributeInfo.cs` | `[assembly: GenerateComponent(...)]` list of which Avalonia controls get wrappers |
| `src/BlazorBindings.AvaloniaBindings.DataGrid` | Separate package: wrapper for `Avalonia.Controls.DataGrid` (own `Properties/AttributeInfo.cs`; keeps that non-trim-safe dependency out of the core package) |
| `src/BlazorBindings.AvaloniaBindings.ComponentGenerator` | Roslyn source generator that generates the wrappers on every build; shipped in the library package for apps' own controls (has its own `AGENTS.md`) |
| `src/BlazorBindings.AvaloniaBindings.Analyzers` | Roslyn analyzer `BBAR001`: attributes of wrapper components that no parameter or attached property handles (otherwise a runtime exception); shipped in the library package, added to this repository's Razor projects by `Directory.Build.targets` |
| `src/BlazorBindings.AvaloniaBindings.HelloWorld` | Minimal runnable app for quick manual checks |
| `src/BlazorBindings.TrimmingTests` | Headless smoke-test app, published trimmed and Native AOT in CI; exit code 0 = pass (see skill `build-and-test`) |
| `src/BlazorBindings.UnitTests` | NUnit + `Avalonia.Headless.NUnit` + AwesomeAssertions (free FluentAssertions fork, same API); element tests are `.razor` files under `Elements/` |
| `benchmarks/BlazorBindings.Benchmarks` | Headless benchmark: a large Razor page and its XAML twin, time with phases, allocations, counts, leak check; `benchmarks/gate.sh` compares with the committed `benchmarks/baseline.json` and writes a dashboard to `artifacts/benchmarks/dashboard.html` (see `benchmarks/README.md`) |
| `samples/ControlGallery` | Showcase app; one page per control, registered in `AppShell.razor` |
| `samples/XamlHosting` | Vanilla XAML MVVM app hosting Razor views via `BlazorHost` (ViewLocator, `DataContextComponent`); its own controls (code-only `TodoProgress`, XAML `EmptyState`) are wrapped in same-project mode, so CI builds that mode |

## Commands

Run from the repository root (same as CI, `.github/workflows/dotnet.yml`):

```sh
dotnet restore BlazorBindings.AvaloniaBindings.slnx
dotnet build BlazorBindings.AvaloniaBindings.slnx -c Release --no-restore
dotnet test src/BlazorBindings.UnitTests -c Release --no-build
```

- Filter tests: `dotnet test src/BlazorBindings.UnitTests --filter "FullyQualifiedName~ButtonTests"`.
- If the machine only has a **newer** .NET runtime than the target framework (e.g. only .NET 11),
  prefix test/run commands with `DOTNET_ROLL_FORWARD=Major`.
- A change is done only when the solution builds with **zero warnings** and all tests pass.
- The libraries are `IsAotCompatible` (trim + AOT analyzers on): no `dynamic`, and a `Type` that reaches component
  instantiation needs `[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]` (same on generic `T`).
  Library changes touching reflection, navigation or component types: also run the trimming smoke test (skill `build-and-test`).
- Library changes that can affect rendering, allocations or lifetimes: run `benchmarks/gate.sh` (local only, about
  3 minutes; Release, idle machine). For a time question use `benchmarks/gate.sh --ab main`; while developing, one
  round is enough for an indication (`--ab main --rounds 1 --no-leak`: allocations are reliable, single-round times
  only indicative). If numbers moved on purpose, update the baseline in the same change (`--update-baseline`, the
  full run) and say why in the commit message.

## Generated code (important)

- **Never hand-edit** `Elements/**/*.generated.cs` or `*.generated.attachment.cs`. Every build of the library (and
  DataGrid) regenerates them with the source generator and overwrites them. They are committed so changes show up as
  diffs, but not compiled: the compiler uses the generator's output directly.
- To change a wrapper: edit the `GenerateComponent` attribute in `Properties/AttributeInfo.cs` (or the generator
  itself), build (see skill `add-avalonia-control`) and commit the regenerated files together with the change.
  CI fails if a build changes the committed generated files.
- Hand-written behavior goes into a sibling partial class without `.generated` (e.g. `Elements/Button.cs`,
  `Elements/Canvas.cs`), using the `partial` hooks such as `RegisterAdditionalHandlers()`.
- In code, `AC` is the conventional alias for `Avalonia.Controls` to distinguish native controls from the Blazor wrappers of the same name.

## Code style

- Avalonia 12 compiles XAML `{Binding}`s by default: every binding in `.axaml` needs an `x:DataType`. Verify with
  `--no-incremental` builds; an incremental build can hide XAML compile errors (they show up as "No precompiled XAML found").
- Follow `.editorconfig` (prefers file-scoped namespaces for new files; don't convert existing files just for style).
- One type (class, record, struct, enum) per file, named after the type. Existing multi-type files are converted when touched, not just for style.
- Nullable reference types are enabled everywhere and nullable warnings are errors. Annotate honestly: `?` where
  null is possible, plus a null check. In the library, use `= null!` only for `[Inject]`/lifecycle-initialized
  members, `= default!` only for required internal `[Parameter]`s, and `!` only when provably non-null (with a
  comment if it isn't obvious). Tests and samples may use `!` pragmatically.
- Null checks use patterns: `x is null` / `x is not null`, never `x == null` / `x != null` (`.editorconfig` covers the
  related IDE0041/IDE0019/IDE0260; no analyzer flags `== null` itself, so this rule is on you).
- Generated files carry an `<auto-generated>` header, which keeps them nullable-oblivious. Never put that header
  into hand-written files.
- Unknown component tags (`RZ10012`) and attributes (`BBAR001`) are build errors in this repository
  (`Directory.Build.props`). Fix the markup, don't suppress them: both would throw at runtime.
- Keep changes minimal and focused; don't reformat unrelated code.
- Bug fixes come with a regression test in `src/BlazorBindings.UnitTests` when feasible.

## Git workflow

- Never commit to `main` directly. Work on a branch with a prefix: `bugfixes/`, `experiments/`, `maintenance/`, `features/`.
- Merge back into `main` with `git merge --no-ff`.
- **Agents never push** and never rewrite published history. The maintainer pushes.
- Don't commit IDE/user folders (`.vscode/`, `.idea/`, `.vscodecsdt/`), `bin/`, `obj/`.

## Skills

Reusable step-by-step workflows live in [`.agents/skills/`](.agents/skills/) ([Agent Skills](https://agentskills.io) format):

- `build-and-test`: build and test exactly like CI, plus diagnosing failures
- `add-avalonia-control`: expose another built-in Avalonia control via the component generator
- `wrap-third-party-control`: hand-write a Blazor wrapper for a 3rd-party/custom Avalonia control
- `control-gallery-sample`: add or update a ControlGallery page to demo a control
