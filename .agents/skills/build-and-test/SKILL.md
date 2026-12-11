---
name: build-and-test
description: Build the BlazorBindings.AvaloniaBindings solution and run its NUnit/Avalonia.Headless test suite exactly like CI, run a filtered subset, collect coverage, and diagnose failures. Use before finishing any code change, when tests fail, or when asked to verify the build.
license: MIT
---

# Build and test

All commands run from the repository root.

## 1. Full CI-equivalent run

Mirrors `.github/workflows/dotnet.yml`:

```sh
dotnet restore BlazorBindings.AvaloniaBindings.sln
dotnet build BlazorBindings.AvaloniaBindings.sln -c Release --no-restore
dotnet test src/BlazorBindings.UnitTests -c Release --no-build
```

Expect `Failed: 0`. The build already has existing warnings (mostly in `samples/` and the `BlazorBindings.Maui*`
projects). Leave those alone, but **don't add new ones**. To see only warnings in files you touched, compare
`dotnet build ... 2>&1 | grep warning` before and after your change.

### Only a newer .NET installed?

Projects target `net10.0`. If `dotnet --list-runtimes` shows no `Microsoft.NETCore.App 10.*` but a newer
major version, tests fail with "framework not found". Prefix test/run commands:

```sh
DOTNET_ROLL_FORWARD=Major dotnet test src/BlazorBindings.UnitTests -c Release --no-build
```

## 2. Fast inner loop

```sh
# one test class / method (Debug, incremental build)
dotnet test src/BlazorBindings.UnitTests --filter "FullyQualifiedName~ButtonTests"
dotnet test src/BlazorBindings.UnitTests --filter "Name=ButtonOnClickEventCallback"
```

## 3. Coverage (optional)

```sh
dotnet test src/BlazorBindings.UnitTests -c Release --collect:"XPlat Code Coverage"
```

Results land in `src/BlazorBindings.UnitTests/TestResults/<guid>/coverage.cobertura.xml`.

## 4. Writing tests

- Element tests are Razor files in `src/BlazorBindings.UnitTests/Elements/[<Area>/]<Control>Tests.razor`,
  starting with `@inherits ElementTestBase`.
- Tests that render components must be `[AvaloniaTest]` (headless Avalonia UI thread). Plain `[Test]` is only for
  logic that never touches Avalonia (e.g. `Elements/ElementTests.cs`).
- Pattern:

  ```razor
  @inherits ElementTestBase

  @code
  {
      [AvaloniaTest]
      public async Task ButtonOnClickEventCallback()
      {
          bool clicked = false;
          var button = await Render<AC.Button>(@<Button OnClick="() => clicked = true" />);

          button.ClickTrigger();
          StateHasChanged();

          Assert.That(clicked, Is.True);
      }
  }
  ```

- `Render<T>` returns the **native** Avalonia control (`AC.*`), so assert against native properties.
- Helpers are in `src/BlazorBindings.UnitTests/TestUtils/`.

## 5. Diagnosing failures

| Symptom | Likely cause |
|---|---|
| `Application not initialized - did you use [AvaloniaTest]?` | Rendering test uses `[Test]` instead of `[AvaloniaTest]` |
| `You must install or update .NET to run this application` | Missing net10 runtime, see roll-forward above |
| Compile errors in `*.generated.cs` after editing `AttributeInfo.cs` | Wrappers not regenerated, see skill `add-avalonia-control` |
| Flaky UI assertions | Missing `StateHasChanged()` or `Dispatcher.UIThread.RunJobs()` after state changes |
