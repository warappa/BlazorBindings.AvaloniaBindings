# AGENTS.md: ComponentGenerator

Local rules for working **on the generator itself**. To just add or adjust a wrapper, use the skill
`add-avalonia-control` (only `Properties/AttributeInfo.cs` changes). The root [`AGENTS.md`](../../AGENTS.md) still applies.

## What it is

A console app (also packable as the dotnet tool `dotnet-generate-avalonia-blazor-components`) that:

1. registers the newest usable MSBuild via `Microsoft.Build.Locator` (`Program.RegisterMSBuild`),
2. opens the target project with Roslyn's `MSBuildWorkspace` and compiles it,
3. reads the assembly attributes `[GenerateComponent(typeof(X), ...)]` / `[GenerateComponentsFromAssembly(...)]`
   (`Program.GetTypesToGenerate` → `GenerateComponentSettings`, see `GenerateComponentData.cs`),
4. writes `<Name>.generated.cs` and `<Name>.generated.attachment.cs` per type into `Elements/[<Group>/]`.

It is **not** a Roslyn source generator. `SourceGenerator.cs` is a disabled (`#if FALSE`) experiment because
source generators don't work well with Razor.

## Map

| File | Responsibility |
|---|---|
| `Program.cs` | CLI options, MSBuild registration, workspace/compilation, attribute → settings, file writing, file header |
| `ComponentWrapperGenerator.cs` | Builds the file models (`BuildComponentModel`, `BuildAttachmentModel`) and renders them with the templates. Also usings, XML-doc reading, namespace/group mapping |
| `Model/*.cs` | Plain records the templates render (`ComponentFileModel`, `AttachmentFileModel`, ...): resolved C# strings, no Roslyn symbols |
| `Templates/*.cshtml` | What the generated files look like: [RazorBlade](https://github.com/ltrzesniewski/RazorBlade) plain-text templates, compiled to C# at build time |
| `GeneratedTypeInfo.cs` | Per-type context: names, base type, usings, type-name/namespace-alias resolution |
| `GeneratedPropertyInfo.cs` | Value parameters from CLR properties: filtering (public getter+setter, not obsolete, browsable), type mapping, `ToValueParameterModel` |
| `GeneratedPropertyInfo.EventCallback.cs` | `EventCallback` parameters from events and `PropertyChangedEvents` (enables `@bind-`) |
| `GeneratedPropertyInfo.RenderFragment.cs` | `RenderFragment` parameters (`ContentProperties`, templates, item lists) and which `RenderTreeBuilderHelper` method renders them |
| `GeneratedFieldInfo.cs` | Attached properties discovered from static `AvaloniaProperty` fields |

Layout changes go into `Templates/`; decisions about *what* to generate (filtering, type mapping, naming) go into the
`Generated*Info` classes, which fill the models.
| `Extensions/SymbolExtensions.cs` | Roslyn symbol helpers |

The attribute types themselves live in the **library**: `src/BlazorBindings.AvaloniaBindings/ComponentGenerator/`.
Adding an attribute option means changing both places (attribute class + `Program.GetTypesToGenerate` + its use).

## Running it

From the repository root:

```sh
dotnet run --project src/BlazorBindings.AvaloniaBindings.ComponentGenerator --no-launch-profile -- \
  src/BlazorBindings.AvaloniaBindings/BlazorBindings.AvaloniaBindings.csproj \
  -o src/BlazorBindings.AvaloniaBindings/Elements
```

- `RollForward=LatestMajor` is deliberate: an SDK's MSBuild only loads into a runtime of the same or newer major
  version. Don't remove it or pin the runtime.
- MSBuild packages (`Microsoft.Build.*`, `Microsoft.NET.StringTools`) must stay **compile-only**
  (`ExcludeAssets="runtime" PrivateAssets="all"`), otherwise `Microsoft.Build.Locator` fails with `MSBL001`. When
  updating Roslyn, add any newly flagged MSBuild package the same way.
- `Properties/launchSettings.json` is a Windows/Visual Studio profile, hence `--no-launch-profile` on the CLI.

## How to verify a generator change

There are no unit tests for the generator. **The regenerated `Elements/` folder is the test.**

1. Before changing anything, regenerate on a clean tree. Expect no diff (ignoring CRLF/LF; `git diff --ignore-cr-at-eol`).
2. Make the change, regenerate, and review `git diff --ignore-cr-at-eol --stat src/BlazorBindings.AvaloniaBindings/Elements`
   (for a template-only layout change, `git diff -w --ignore-blank-lines` must be empty).
   Every changed line must be explained by your change. Unrelated churn means a bug.
3. Build the solution (zero warnings) and run `src/BlazorBindings.UnitTests` (skill `build-and-test`).
4. Commit the generator change **together with** the regenerated files, so the tree stays reproducible.

## Gotchas

- Type names are resolved through `GeneratedTypeInfo.GetTypeNameAndAddNamespace`, which also records the usings they
  need. Resolve every name while building the model, before the usings are read (attachment files read them earlier,
  see `BuildAttachmentModel`). Resolving a name in a template is too late.
- Razor in the templates: text inside `@if`/`@foreach` needs `@:` (one line) or `<text>...</text>` (several lines); a
  newline right after `<text>` is emitted. `@using` is a directive, so don't name a variable `using`. Write
  `@(Model.Name)()` rather than `@Model.Name()`, which Razor reads as a method call. Extra blank lines in the output
  are harmless; don't fight Razor over them.
- Every generated file (including `*.generated.attachment.cs`) must start with the `<auto-generated>` header from
  `Program.cs`. It makes the compiler treat the file as generated: nullable-oblivious (the repo enables nullable and
  treats nullable warnings as errors) and skipped by analyzers. Hand-written partials must not carry it.
- The generator project itself has nullable enabled: Roslyn symbol lookups return nullable types, so handle a
  missing symbol with a descriptive exception rather than `!`.
- Generated code must compile without warnings. If the native API is obsolete, skip the member (properties,
  fields and events all check `IsObsolete`) rather than emitting `#pragma`s.
- Removing a generated parameter is a **breaking change** for library users. Call it out in the commit message.
- Generated code also compiles in **consumer assemblies** (apps generating wrappers for their own controls, see
  `docs/skills/create-avalonia-blazorbinding`). There, `MyApp.Controls.X` inside
  `namespace BlazorBindings.AvaloniaBindings.Elements` resolves `MyApp` to the generated sibling namespace
  `Elements.MyApp`, so emit type names with `GetGlobalFullName()` (`global::`), and `[RequiresPreviewFeatures]`
  library APIs need `#pragma warning disable CA2252`. Test such changes against a consumer project, not only by
  regenerating this repo.
