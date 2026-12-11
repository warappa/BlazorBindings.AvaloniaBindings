---
name: control-gallery-sample
description: Add or update a demo page in the samples/ControlGallery Avalonia app to showcase a Blazor-wrapped control, register it as a tab in AppShell.razor, build it and run it for a visual check. Use after adding/changing a control wrapper, when reproducing a UI bug interactively, or when asked to demo a component.
license: MIT
---

# ControlGallery sample page

`samples/ControlGallery` is a desktop Avalonia app whose main window is a left-docked `TabControl` (`AppShell.razor`).
Each tab hosts one page component from `Views/<Category>/`.

## 1. Pick the category folder

Existing categories (folder → namespace `ControlGallery.Views.<Category>`):
`PresentData`, `InitiateCommands`, `SetValues`, `EditText`, `Collections`, `Layouts`, `Navigation`, `Gestures`,
`ErrorBoundaries`, `Shell`. Prefer an existing one. A new folder also needs a new `@using` at the top of `AppShell.razor`.

## 2. Create the page

`Views/<Category>/<Control>Page.razor`, modeled on `Views/InitiateCommands/ButtonPage.razor`:

```razor
<ContentControl Tag="@("MyControl")">
    <StackPanel Margin="new(20)" Spacing="10">
        <TextBlock>Value: @value</TextBlock>
        <Slider Minimum="0" Maximum="100" @bind-Value="value" />
    </StackPanel>
</ContentControl>

@code {
    double? value = 50; // generated value parameters/callbacks are nullable (EventCallback<double?>)
}
```

- Blazor wrappers come from `BlazorBindings.AvaloniaBindings.Elements` (already in `_Imports.razor`). Native types use
  the `AC.` alias (`AC.Dock.Left`).
- Show the meaningful states: a bound property, an event, a template/RenderFragment if the control has one.
- Images: put them in `Resources/Images/` (embedded as Avalonia resources) and load them with
  `ImageHelper.LoadFromResource("name.png")`. Don't hotlink external URLs.

## 3. Register the tab

In `AppShell.razor`, add a `TabItem` under the matching `@*Category*@` comment:

```razor
<TabItem Header="@("MyControl")">
    <MyControlPage />
</TabItem>
```

## 4. Build and run

```sh
dotnet build samples/ControlGallery
dotnet run --project samples/ControlGallery      # needs a desktop session (X11/Wayland/Windows/macOS)
```

- With only a newer .NET runtime installed, prefix `DOTNET_ROLL_FORWARD=Major`.
- Without a display (CI, headless agent) a successful build is the check. Cover behavior with a test
  instead (skill `build-and-test`), and ask the user to look at it visually if needed.
- If you can take screenshots, open the new tab and verify the layout and interaction.

## 5. Done when

- The page builds without new warnings, the tab appears in the gallery, and the interactions work.
