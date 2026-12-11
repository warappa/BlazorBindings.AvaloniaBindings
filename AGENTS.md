# AGENTS.md

Guidance for AI coding agents (and humans) working in this repository.
Tool setup and conventions: see [`docs/ai-agents.md`](docs/ai-agents.md).

## Project

**BlazorBindings.AvaloniaBindings** lets you build native [Avalonia](https://avaloniaui.net/) apps with the
Blazor/Razor component model. Blazor components wrap **real Avalonia controls** (no HTML/hybrid rendering).
It is a fork of Dreamescaper's MobileBlazorBindings (MAUI); the `BlazorBindings.Maui*` projects are legacy
lineage. Leave them alone unless the task is explicitly about them. Status: experimental.

Requirements: **.NET 10 SDK**, **Avalonia 11.3**. Package versions are managed centrally in
`Directory.Packages.props` (never put a `Version=` on a `PackageReference`). Versioning uses Nerdbank.GitVersioning (`version.json`).

## Layout

| Path | What |
|---|---|
| `src/BlazorBindings.Core` | Renderer-agnostic Blazor bindings core (element management, renderer base) |
| `src/BlazorBindings.AvaloniaBindings` | The library: `Elements/` (Blazor wrappers of Avalonia controls), renderer, navigation |
| `src/BlazorBindings.AvaloniaBindings/Properties/AttributeInfo.cs` | `[assembly: GenerateComponent(...)]` list of which Avalonia controls get wrappers |
| `src/BlazorBindings.AvaloniaBindings.ComponentGenerator` | Roslyn-based CLI that (re)generates `Elements/*.generated*.cs` |
| `src/BlazorBindings.UnitTests` | NUnit + `Avalonia.Headless.NUnit` + FluentAssertions; element tests are `.razor` files under `Elements/` |
| `samples/ControlGallery` | Showcase app; one page per control, registered in `AppShell.razor` |
| `samples/*` | Other sample apps |

## Commands

Run from the repository root (same as CI, `.github/workflows/dotnet.yml`):

```sh
dotnet restore BlazorBindings.AvaloniaBindings.sln
dotnet build BlazorBindings.AvaloniaBindings.sln -c Release --no-restore
dotnet test src/BlazorBindings.UnitTests -c Release --no-build
```

- Filter tests: `dotnet test src/BlazorBindings.UnitTests --filter "FullyQualifiedName~ButtonTests"`.
- If the machine only has a **newer** .NET runtime than the target framework (e.g. only .NET 11),
  prefix test/run commands with `DOTNET_ROLL_FORWARD=Major`.
- A change is done only when the solution builds without new warnings and all tests pass.

## Generated code (important)

- **Never hand-edit** `Elements/**/*.generated.cs` or `*.generated.attachment.cs`. They are overwritten by the generator.
- To change a wrapper: edit the `GenerateComponent` attribute in `Properties/AttributeInfo.cs` (or the generator
  itself), then regenerate (see skill `add-avalonia-control`) and commit the regenerated files together with the change.
- Hand-written behavior goes into a sibling partial class without `.generated` (e.g. `Elements/Button.cs`,
  `Elements/Canvas.cs`), using the `partial` hooks such as `RegisterAdditionalHandlers()`.
- In code, `AC` is the conventional alias for `Avalonia.Controls` to distinguish native controls from the Blazor wrappers of the same name.

## Code style

- Follow `.editorconfig` (prefers file-scoped namespaces for new files; don't convert existing files just for style).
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
