using System.Collections.Immutable;
using System.IO;
using BlazorBindings.AvaloniaBindings.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace BlazorBindings.UnitTests.Analyzers;

/// <summary>
/// The snippets are shaped like Razor's output for a parameter with a value:
/// <c>AddComponentParameter(seq, nameof(Component.Name), RuntimeHelpers.TypeCheck&lt;T&gt;(value))</c>.
/// </summary>
public class ParameterValueAnalyzerTests
{
    private const string Elements = "global::BlazorBindings.AvaloniaBindings.Elements";
    private const string Values = "global::BlazorBindings.AvaloniaBindings";
    private const string TypeCheck = "global::Microsoft.AspNetCore.Components.CompilerServices.RuntimeHelpers.TypeCheck";

    private static string Parameter(string component, string name, string type, string value) => $$"""
        __builder.OpenComponent<{{Elements}}.{{component}}>(0);
        __builder.AddComponentParameter(1, nameof({{Elements}}.{{component}}.{{name}}), {{TypeCheck}}<{{type}}>({{value}}));
        __builder.CloseComponent();
        """;

    [TestCase("ThicknessValue", "8")]
    [TestCase("ThicknessValue", "8,4")]
    [TestCase("ThicknessValue", "8 4 8 0")]
    [TestCase("CornerRadiusValue", "8,8,0,0")]
    [TestCase("ColumnDefinitionsValue", "*,Auto,2*,48")]
    [TestCase("BrushValue", "Red")]
    [TestCase("BrushValue", "#60A917")]
    [TestCase("ColorValue", "rgb(10, 20, 30)")]
    [TestCase("TransformValue", "rotate(-90deg)")]
    [TestCase("TransformValue", "scale(2) translate(4px, 0)")]
    [TestCase("GeometryValue", "M0,0 L10,10 Z")]
    [TestCase("CursorValue", "Hand")]
    [TestCase("TextDecorationsValue", "Underline")]
    [TestCase("DoubleListValue", "6,4")]
    [TestCase("PointListValue", "0,0 10,0 5,10")]
    [TestCase("RelativePointValue", "50%,50%")]
    [TestCase("FontFamilyValue", "Inter")]
    [TestCase("KeyGestureValue", "Ctrl+S")]
    public async Task ValidStringFormsAreAccepted(string union, string value)
    {
        var diagnostics = await Analyze(Parameter("Border", "Margin", $"{Values}.{union}?", $"\"{value}\""));

        Assert.That(diagnostics, Is.Empty);
    }

    [TestCase("ThicknessValue", "new(8)", "Thickness")]
    [TestCase("ThicknessValue", "new Thickness(8, 4)", "Thickness")]
    [TestCase("ThicknessValue", "8,4,8", "Thickness")]
    [TestCase("ThicknessValue", "Spacing", "Thickness")]
    [TestCase("BrushValue", "Brushes.Red", "Brush")]
    [TestCase("BrushValue", "AccentBrush", "Brush")]
    [TestCase("BrushValue", "#12345", "Brush")]
    [TestCase("GeometryValue", "Triangle", "Geometry")]
    [TestCase("TransformValue", "Rotation", "Transform")]
    [TestCase("CursorValue", "handCursor", "Cursor")]
    [TestCase("TextDecorationsValue", "TextDecorations.Underline", "TextDecorations")]
    [TestCase("FontFamilyValue", "Fonts.Heading", "FontFamily")]
    [TestCase("ColumnDefinitionsValue", "*,Auto,x", "ColumnDefinitions")]
    public async Task InvalidStringFormsAndCSharpAreReported(string union, string value, string native)
    {
        var diagnostics = await Analyze(Parameter("Border", "Margin", $"{Values}.{union}?", $"\"{value}\""));

        Assert.That(diagnostics, Has.Length.EqualTo(1));
        Assert.That(diagnostics[0].Id, Is.EqualTo("BBAR002"));
        Assert.That(diagnostics[0].Severity, Is.EqualTo(DiagnosticSeverity.Error));
        Assert.That(diagnostics[0].GetMessage(), Does.StartWith($"'{value}' is not a valid {native} for 'Margin'"));
    }

    [Test]
    public async Task ConstantObjectSuggestsTheStringForm()
    {
        var diagnostics = await Analyze(Parameter("Border", "Margin", $"{Values}.ThicknessValue?", "new global::Avalonia.Thickness(8, 4)"));

        Assert.That(diagnostics.Select(d => (d.Id, d.Severity, d.GetMessage())), Is.EqualTo(new[]
        {
            ("BBAR003", DiagnosticSeverity.Info, "'Margin' can be written as a string, as in XAML"),
        }));
    }

    [Test]
    public async Task GenericComponentValuesAreChecked()
    {
        // <ItemsControl ItemsSource="list" Margin="new(13, 0, 13, 0)" Padding="8" />: Razor passes the values to a
        // type inference method, which adds the component parameters.
        var diagnostics = await Analyze(
            """
            var list = new[] { 1, 2 };
            global::__Blazor.App.Page.TypeInference.CreateItemsControl_0(__builder, 0, 1, list, 2, "new(13, 0, 13, 0)", 3, "8");
            """,
            $$"""
            namespace __Blazor.App.Page
            {
                internal static class TypeInference
                {
                    public static void CreateItemsControl_0<T>(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder, int seq,
                        int __seq0, global::System.Collections.Generic.IEnumerable<T> __arg0, int __seq1, {{Values}}.ThicknessValue? __arg1,
                        int __seq2, {{Values}}.ThicknessValue? __arg2)
                    {
                        __builder.OpenComponent<{{Elements}}.ItemsControl<T>>(seq);
                        __builder.AddComponentParameter(__seq0, nameof({{Elements}}.ItemsControl<T>.ItemsSource), __arg0);
                        __builder.AddComponentParameter(__seq1, nameof({{Elements}}.ItemsControl<T>.Margin), __arg1);
                        __builder.AddComponentParameter(__seq2, nameof({{Elements}}.ItemsControl<T>.Padding), __arg2);
                        __builder.CloseComponent();
                    }
                }
            }
            """);

        Assert.That(diagnostics.Select(d => d.GetMessage()), Is.EqualTo(new[]
        {
            "'new(13, 0, 13, 0)' is not a valid Thickness for 'Margin': a plain attribute value of this parameter is its string form, as in XAML; write C# as @(...)",
        }));
    }

    [Test]
    public async Task ComputedValuesAreNotReported()
    {
        var diagnostics = await Analyze($$"""
            var margin = "8";
            double size = 4;
            {{Parameter("Border", "Margin", $"{Values}.ThicknessValue?", "margin")}}
            {{Parameter("Border", "Padding", $"{Values}.ThicknessValue?", "new global::Avalonia.Thickness(size)")}}
            """);

        Assert.That(diagnostics, Is.Empty);
    }

    [Test]
    public async Task NewTransitionsOrFlyoutInMarkupIsReported()
    {
        var diagnostics = await Analyze($$"""
            {{Parameter("Border", "Transitions", "global::Avalonia.Animation.Transitions", "new global::Avalonia.Animation.Transitions()")}}
            {{Parameter("Button", "Flyout", "global::Avalonia.Controls.Primitives.FlyoutBase", "new global::Avalonia.Controls.Flyout()")}}
            """);

        Assert.That(diagnostics.Select(d => d.GetMessage()), Is.EqualTo(new[]
        {
            "'Transitions' gets a new Transitions on every render, so the control's value is replaced each time (running transitions restart). Create it once, e.g. in a field.",
            "'Flyout' gets a new FlyoutBase on every render, so the control's value is replaced each time (an open flyout closes). Create it once, e.g. in a field.",
        }));
        Assert.That(diagnostics.Select(d => d.Id), Is.All.EqualTo("BBAR004"));
    }

    [Test]
    public async Task TransitionsFromAFieldAreNotReported()
    {
        var diagnostics = await Analyze($$"""
            var transitions = new global::Avalonia.Animation.Transitions();
            {{Parameter("Border", "Transitions", "global::Avalonia.Animation.Transitions", "transitions")}}
            """);

        Assert.That(diagnostics, Is.Empty);
    }

    private static async Task<ImmutableArray<Diagnostic>> Analyze(string buildRenderTreeBody, string otherCode = "")
    {
        var source = $$"""
            using Microsoft.AspNetCore.Components;
            using Microsoft.AspNetCore.Components.Rendering;

            public class Page : ComponentBase
            {
                protected override void BuildRenderTree(RenderTreeBuilder __builder)
                {
            {{buildRenderTreeBody}}
                }
            }

            {{otherCode}}
            """;

        var compilation = CSharpCompilation.Create(
            "AnalyzerTest",
            [CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Preview), path: "Page_razor.g.cs")],
            References.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Disable));

        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        Assert.That(errors, Is.Empty, "the snippet must compile");

        return await compilation
            .WithAnalyzers([new ParameterValueAnalyzer()])
            .GetAnalyzerDiagnosticsAsync();
    }

    private static readonly Lazy<MetadataReference[]> References = new(() =>
    {
        var platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        var libraries = new[]
        {
            typeof(BlazorBindings.AvaloniaBindings.Elements.AvaloniaObject).Assembly.Location,
            typeof(BlazorBindings.Core.NativeComponentRenderer).Assembly.Location,
            typeof(ComponentBase).Assembly.Location,
            typeof(Avalonia.AvaloniaObject).Assembly.Location,
            typeof(Avalonia.Controls.Control).Assembly.Location,
        };
        return platform.Concat(libraries).Distinct().Select(path => (MetadataReference)MetadataReference.CreateFromFile(path)).ToArray();
    });
}
