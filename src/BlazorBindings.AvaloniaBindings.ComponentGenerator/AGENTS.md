# AGENTS.md: ComponentGenerator

Local rules for working **on the generator itself**. To just add or adjust a wrapper, use the skill
`add-avalonia-control` (only `Properties/AttributeInfo.cs` changes). The root [`AGENTS.md`](../../AGENTS.md) still applies.

## What it is

An incremental Roslyn **source generator** (`WrapperGenerator`, netstandard2.0). It runs in every build of a project
that references it and:

1. reads the assembly attributes `[GenerateComponent(typeof(X), ...)]` / `[GenerateComponentsFromAssembly(...)]`
   (`ComponentSettingsReader` → `GenerateComponentSettings`, see `GenerateComponentData.cs`),
2. builds a model per file (`ComponentWrapperGenerator`) and renders it with a template (`Templates/`),
3. adds `[<Group>/]<Name>.generated.cs` and `[<Group>/]<Name>.generated.attachment.cs` to the compilation.

Where it runs:

- **In this repository**, the library and DataGrid import `build/GeneratedWrappers.targets`: the generator is an
  analyzer project reference, and after each compile its output is mirrored into `Elements/`. Those files are
  committed for reviewable diffs but **not compiled** (the compiler has the generated sources). CI fails if a build
  changes them.
- **For consumers**, it ships in the `BlazorBindings.AvaloniaBindings` package (`analyzers/dotnet/cs`), with
  `buildTransitive/BlazorBindings.AvaloniaBindings.ComponentGenerator.targets` (reference XML docs, see Gotchas, and
  same-project mode).
- Razor can't see source generator output of the same project: by default, wrappers are usable from `.razor` files
  in projects that reference the generating project. A Razor project that generates wrappers gets the hint `BBAG002`.
- **Same-project mode** (`<BlazorBindingsWrappersBeforeCompile>true</BlazorBindingsWrappersBeforeCompile>`, for apps
  with controls and pages in one project): before `BeforeCompile`, the package targets run the SDK's compiler with
  the project's sources, references and the generator into `obj/.../bbwrappers/` (`/generatedfilesout`). That
  compilation fails (no Razor output yet) and only its generated files are used: they are added as `Compile` items
  (per the manifest), and the generator is removed from the real compilation. Only generator, command-line and
  generator-load errors of that run are reported (`CustomErrorRegularExpression`). Incremental via
  `Inputs`/`Outputs` (manifest); the generator writes no manifest after an error, so the next build reports it again.

## Map

| File | Responsibility |
|---|---|
| `WrapperGenerator.cs` | The incremental pipeline: attribute check, reference docs, models, rendering, manifest, diagnostics |
| `ComponentSettingsReader.cs` | Assembly attributes → `GenerateComponentSettings` |
| `ComponentWrapperGenerator.cs` | Builds the file models (`BuildComponentModel`, `BuildAttachmentModel`). Also usings, XML-doc parsing, namespace/group mapping |
| `Model/*.cs` | Plain, equatable records the templates render (`ComponentFileModel`, `AttachmentFileModel`, ...): resolved C# strings, no Roslyn symbols |
| `Templates/*.cshtml` | What the generated files look like: [RazorBlade](https://github.com/ltrzesniewski/RazorBlade) plain-text templates, compiled to C# at build time |
| `XmlDocs/*.cs` | Doc comments of wrapped members: from source, or from the referenced assembly's XML documentation file |
| `GeneratedTypeInfo.cs` | Per-type context: names, base type, usings, type-name/namespace-alias resolution, doc lookup |
| `GeneratedPropertyInfo.cs` | Value parameters from CLR properties: filtering (public getter+setter, not obsolete, browsable), type mapping, `ToValueParameterModel` |
| `GeneratedPropertyInfo.EventCallback.cs` | `EventCallback` parameters from events and `PropertyChangedEvents` (enables `@bind-`) |
| `GeneratedPropertyInfo.RenderFragment.cs` | `RenderFragment` parameters (`ContentProperties`, templates, item lists) and which `RenderTreeBuilderHelper` method renders them |
| `GeneratedFieldInfo.cs` | Attached properties discovered from static `AvaloniaProperty` fields |
| `Extensions/SymbolExtensions.cs` | Roslyn symbol helpers |
| `DiagnosticDescriptors.cs`, `AnalyzerReleases.*.md` | The generator's diagnostics (`BBAG001` errors, `BBAG002` same-project hint) and their release tracking |
| `build/GeneratedWrappers.targets` | Repository-only MSBuild wiring (analyzer reference, mirror into `Elements/`) |

Layout changes go into `Templates/`; decisions about *what* to generate (filtering, type mapping, naming) go into the
`Generated*Info` classes, which fill the models.

The attribute types themselves live in the **library**: `src/BlazorBindings.AvaloniaBindings/ComponentGenerator/`.
Adding an attribute option means changing both places (attribute class + `ComponentSettingsReader` + its use).

## Running it

Just build: `dotnet build BlazorBindings.AvaloniaBindings.slnx`. The library's build regenerates `Elements/**/*.generated*.cs`.

- The generator targets netstandard2.0 and loads into the compiler: no runtime dependencies (RazorBlade embeds its
  sources, PolySharp only adds compile-time polyfills), and `Microsoft.CodeAnalysis.CSharp` must not be newer than the
  Roslyn of the oldest supported .NET SDK (see `Directory.Packages.props`).
- Analyzer rules apply (`EnforceExtendedAnalyzerRules`): no file IO, no `Environment.NewLine`, no `Console`.
- `TreatAsLocalProperty="PublishAot"`: an app's `dotnet publish -p:PublishAot=true` reaches this project as a global
  property, and netstandard2.0 can't be AOT-compiled.
- To debug, attach to the compiler, or build with `-p:ReportAnalyzer=true -v:d` for its timing.

## How to verify a generator change

There are no unit tests for the generator. **The regenerated `Elements/` folder is the test.**

1. Before changing anything, build on a clean tree. Expect no diff in `Elements/`.
2. Make the change, build, and review `git diff --stat -- '*.generated.cs' '*.generated.attachment.cs'`
   (for a template-only layout change, `git diff -w --ignore-blank-lines` must be empty).
   Every changed line must be explained by your change. Unrelated churn means a bug.
3. Build the solution (zero warnings) and run `src/BlazorBindings.UnitTests` (skill `build-and-test`).
4. Commit the generator change **together with** the regenerated files, so the tree stays reproducible.

## Gotchas

- Reference docs: the compiler creates references without documentation, so `GetDocumentationCommentXml()` returns
  nothing for Avalonia's symbols in a source generator (the old CLI got them from `MSBuildWorkspace`). The package's
  targets pass the XML files next to referenced DLLs as `AdditionalFiles` (metadata `BlazorBindingsReferenceDoc`);
  `XmlDocProvider` looks members up by `GetDocumentationCommentId()`. Don't rely on symbol docs for referenced
  assemblies: the IDE may provide them, the command line doesn't, and the output would differ.
- The compiler doesn't delete files it emitted for earlier builds. The generator writes `WrapperManifest.g.cs` (a
  comment listing the current files) when `BlazorBindingsWrapperManifest` is set; the mirror copies only those and
  deletes other `*.generated*.cs` in `Elements/`. Hand-written partials never match that pattern; keep it that way.
  No manifest is written when a type fails (`BBAG001`), so a failed build never deletes the wrappers of that type.
- The mirror is skipped in design-time builds (the compiler doesn't run there), so an IDE doesn't update `Elements/`;
  a real build does.
- Emitted files start with a UTF-8 BOM (the compiler writes them that way). Leave it.
- Two types with the same component name in the same group are reported as `BBAG001` (hint names must be unique).
- Type names are resolved through `GeneratedTypeInfo.GetTypeNameAndAddNamespace`, which also records the usings they
  need. Resolve every name while building the model, before the usings are read (attachment files read them earlier,
  see `BuildAttachmentModel`). Resolving a name in a template is too late.
- Razor in the templates: text inside `@if`/`@foreach` needs `@:` (one line) or `<text>...</text>` (several lines); a
  newline right after `<text>` is emitted. `@using` is a directive, so don't name a variable `using`. Write
  `@(Model.Name)()` rather than `@Model.Name()`, which Razor reads as a method call. Extra blank lines in the output
  are harmless; don't fight Razor over them.
- Every generated file (including `*.generated.attachment.cs`) must start with the `<auto-generated>` header from
  `WrapperGenerator.FileHeader`. It makes the compiler treat the file as generated: nullable-oblivious (the repo
  enables nullable and treats nullable warnings as errors) and skipped by analyzers. Hand-written partials must not carry it.
- The generator project itself has nullable enabled: Roslyn symbol lookups return nullable types, so handle a
  missing symbol with a descriptive exception rather than `!`. Exceptions per type become `BBAG001` errors.
- Generated code must compile without warnings. If the native API is obsolete, skip the member (properties,
  fields and events all check `IsObsolete`) rather than emitting `#pragma`s.
- Removing a generated parameter is a **breaking change** for library users. Call it out in the commit message.
- Same-project mode must stay working: changes to the package targets or to the generator's MSBuild inputs
  (properties, additional files) are tested against a consumer project with the flag on (see the worked example in
  `docs/skills/create-avalonia-blazorbinding/references/example.md`).
- Generated code also compiles in **consumer assemblies** (apps generating wrappers for their own controls, see
  `docs/skills/create-avalonia-blazorbinding`). There, `MyApp.Controls.X` inside
  `namespace BlazorBindings.AvaloniaBindings.Elements` resolves `MyApp` to the generated sibling namespace
  `Elements.MyApp`, so emit type names with `GetGlobalFullName()` (`global::`), and `[RequiresPreviewFeatures]`
  library APIs need `#pragma warning disable CA2252`. Generated files are self-contained: they declare every
  `using` they need (namespaces at file level, next to a project's global usings, so names resolve as with them;
  aliases inside the namespace block, where they shadow a project's global alias such as `AC` instead of clashing,
  CS1537). A new simple name in a template needs its namespace in `GetDefaultUsings` or `EmitOnlyNamespaces`. Test
  such changes against a consumer project without global usings, not only by building this repo.
