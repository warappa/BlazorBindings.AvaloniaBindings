using BlazorBindings.AvaloniaBindings.ComponentGenerator;
using XamlHosting.Controls;

// Blazor wrappers for the app's own controls, generated on build. The controls and the .razor views that use them are
// in this project, so the project file turns on same-project mode (BlazorBindingsWrappersBeforeCompile).
[assembly: GenerateComponent(typeof(TodoProgress))]  // code-only control with a ControlTheme
[assembly: GenerateComponent(typeof(EmptyState))]    // XAML UserControl (EmptyState.axaml)
