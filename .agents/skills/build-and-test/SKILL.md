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
dotnet restore BlazorBindings.AvaloniaBindings.slnx
dotnet build BlazorBindings.AvaloniaBindings.slnx -c Release --no-restore
dotnet test src/BlazorBindings.UnitTests -c Release --no-build
```

Expect `0 Warning(s)`, `0 Error(s)` and `Failed: 0`. Nullable warnings (CS86xx) are configured as errors
(`Directory.Build.props`): fix them with honest annotations, see `AGENTS.md`. The solution builds warning-free, so keep it that way: fix new
warnings instead of suppressing them. If a suppression is truly justified, scope it narrowly (file-level
`.editorconfig` section or `#pragma` with a comment explaining why).

### Only a newer .NET installed?

Projects target `net11.0`. If `dotnet --list-runtimes` shows no `Microsoft.NETCore.App 11.*` but a newer
major version, tests fail with "framework not found". Prefix test/run commands:

```sh
DOTNET_ROLL_FORWARD=Major dotnet test src/BlazorBindings.UnitTests -c Release --no-build
```

### Trimming / Native AOT smoke test

CI also publishes `src/BlazorBindings.TrimmingTests` trimmed and Native AOT and runs the binaries. Run it locally
after library changes that touch reflection, navigation or component types (`linux-x64` here; CI uses `win-x64`):

```sh
dotnet publish src/BlazorBindings.TrimmingTests -c Release -r linux-x64 -o artifacts/trimmed && artifacts/trimmed/BlazorBindings.TrimmingTests
dotnet publish src/BlazorBindings.TrimmingTests -c Release -r linux-x64 -p:PublishAot=true -o artifacts/aot && artifacts/aot/BlazorBindings.TrimmingTests
```

- The publish fails on any trim/AOT warning (`TreatWarningsAsErrors`). The binary prints one `ok`/`FAIL` line per
  check and `PASS`, exit code 0. A self-contained run needs no installed runtime, so no roll-forward prefix.
- A check that passes untrimmed (`dotnet run`) but fails published means trimmed-away metadata: find what the
  feature reflects on and annotate it, don't suppress.
- New library feature that relies on reflection (route discovery, parameters by name, …)? Add a check in
  `SmokeTests.cs` for it.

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
| `You must install or update .NET to run this application` | Missing net11 runtime, see roll-forward above |
| `BBAG001` / compile errors in generated code after editing `AttributeInfo.cs` | Invalid or duplicate registration, see skill `add-avalonia-control` |
| CI step "Check generated wrappers are up to date" fails | `Elements/**/*.generated*.cs` changes weren't committed: build locally and commit them |
| Flaky UI assertions | Missing `StateHasChanged()` or `Dispatcher.UIThread.RunJobs()` after state changes |
| `No precompiled XAML found for ...` | XAML compile error (e.g. AVLN2100: `{Binding}` without `x:DataType`); incremental builds may hide it, rebuild with `--no-incremental` |
| Animation/transition never completes in a test | A blocking wait loop starves the animation clock; `await Task.Delay(...)` in an `async` `[AvaloniaTest]` instead |
