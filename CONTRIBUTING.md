# Contributing

Thanks for helping out! Issues and pull requests are welcome.

## Code of Conduct

This project has adopted the code of conduct defined by the Contributor Covenant
to clarify expected behavior in our community.
For more information, see the [.NET Foundation Code of Conduct](https://dotnetfoundation.org/code-of-conduct).

## Prerequisites

- [.NET 10 SDK](https://get.dot.net/) or newer
- Any IDE with .NET support (Visual Studio, Rider, VS Code with C# Dev Kit), or just the command line

## Building and testing

```sh
dotnet restore BlazorBindings.AvaloniaBindings.sln
dotnet build BlazorBindings.AvaloniaBindings.sln -c Release --no-restore
dotnet test src/BlazorBindings.UnitTests -c Release --no-build
```

If you only have a newer .NET runtime than .NET 10 installed, run tests and apps with `DOTNET_ROLL_FORWARD=Major`.

The solution builds with **zero warnings**. Please keep it that way.

## Generated wrappers

Most Blazor components in `src/BlazorBindings.AvaloniaBindings/Elements` are generated. Don't edit `*.generated.cs`
or `*.generated.attachment.cs` by hand. Change `src/BlazorBindings.AvaloniaBindings/Properties/AttributeInfo.cs`
(or the generator) and regenerate:

```sh
dotnet run --project src/BlazorBindings.AvaloniaBindings.ComponentGenerator --no-launch-profile -- \
  src/BlazorBindings.AvaloniaBindings/BlazorBindings.AvaloniaBindings.csproj \
  -o src/BlazorBindings.AvaloniaBindings/Elements
```

See the [Readme](Readme.md#-using-this-repository) for details.

## Pull requests

- Branch from `main` and keep each PR focused on one change.
- Add or update tests in `src/BlazorBindings.UnitTests` for bug fixes and new behavior.
- New or changed controls deserve a page in `samples/ControlGallery`.

## AI coding agents

The repository ships vendor-neutral instructions for AI coding agents: [`AGENTS.md`](AGENTS.md) and skills in
[`.agents/skills/`](.agents/skills/). See [docs/ai-agents.md](docs/ai-agents.md).
