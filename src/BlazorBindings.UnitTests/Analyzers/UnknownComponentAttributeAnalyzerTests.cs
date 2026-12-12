using System.Collections.Immutable;
using System.IO;
using BlazorBindings.AvaloniaBindings.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace BlazorBindings.UnitTests.Analyzers;

/// <summary>
/// The snippets are shaped like Razor's output: <c>OpenComponent&lt;T&gt;</c>, then one call per attribute, unmatched
/// attributes with their name as string literal (parameters are written with <c>nameof</c>).
/// </summary>
public class UnknownComponentAttributeAnalyzerTests
{
    private const string Elements = "global::BlazorBindings.AvaloniaBindings.Elements";

    [Test]
    public async Task UnknownAttributeIsReported()
    {
        var diagnostics = await Analyze($$"""
            __builder.OpenComponent<{{Elements}}.TextBox>(0);
            __builder.AddComponentParameter(1, "Txet", "Name");
            __builder.CloseComponent();
            """);

        Assert.That(diagnostics, Has.Length.EqualTo(1));
        Assert.That(diagnostics[0].Id, Is.EqualTo("BBAR001"));
        Assert.That(diagnostics[0].GetMessage(), Is.EqualTo("'TextBox' has no parameter or attached property 'Txet'"));
    }

    [Test]
    public async Task ParametersAreAccepted()
    {
        var diagnostics = await Analyze($$"""
            __builder.OpenComponent<{{Elements}}.TextBox>(0);
            __builder.AddComponentParameter(1, nameof({{Elements}}.TextBox.Text), "a");
            __builder.AddComponentParameter(2, "IsReadOnly", true);
            __builder.AddComponentParameter(3, "Margin", new global::Avalonia.Thickness(1));
            __builder.CloseComponent();
            """);

        Assert.That(diagnostics, Is.Empty);
    }

    [Test]
    public async Task NamesHandledByTheLibraryAreAccepted()
    {
        var diagnostics = await Analyze($$"""
            __builder.OpenComponent<{{Elements}}.Button>(0);
            __builder.AddComponentParameter(1, "class", "bold");
            __builder.AddComponentParameter(2, "Attached", (global::System.Action<{{Elements}}.Button>)(b => { }));
            __builder.AddAttribute(3, "ChildContent", (RenderFragment)(b => { }));
            __builder.CloseComponent();
            """);

        Assert.That(diagnostics, Is.Empty);
    }

    [Test]
    public async Task AttachedPropertiesWithAttachmentComponentAreAccepted()
    {
        var diagnostics = await Analyze($$"""
            __builder.OpenComponent<{{Elements}}.Border>(0);
            __builder.AddComponentParameter(1, "Grid.Column", "1");
            __builder.AddComponentParameter(2, "ToolTip.Tip", "tip");
            __builder.AddComponentParameter(3, "AutomationProperties.Name", "name");
            __builder.CloseComponent();
            """);

        Assert.That(diagnostics, Is.Empty);
    }

    [Test]
    public async Task UnknownAttachedPropertyIsReported()
    {
        var diagnostics = await Analyze($$"""
            __builder.OpenComponent<{{Elements}}.Border>(0);
            __builder.AddComponentParameter(1, "Grid.Colum", "1");
            __builder.AddComponentParameter(2, "Nope.Thing", "true");
            __builder.CloseComponent();
            """);

        Assert.That(diagnostics.Select(d => d.GetMessage()), Is.EqualTo(new[]
        {
            "'Border' has no parameter or attached property 'Grid.Colum'",
            "'Border' has no parameter or attached property 'Nope.Thing'",
        }));
    }

    [Test]
    public async Task HandWrittenRegistrationInSourceIsAccepted()
    {
        var diagnostics = await Analyze($$"""
            global::BlazorBindings.AvaloniaBindings.AttachedPropertyRegistry.RegisterAttachedPropertyHandler("My.Prop", (element, value) => { });
            __builder.OpenComponent<{{Elements}}.Border>(0);
            __builder.AddComponentParameter(1, "My.Prop", "1");
            __builder.CloseComponent();
            """);

        Assert.That(diagnostics, Is.Empty);
    }

    [Test]
    public async Task OtherComponentsAndElementsAreIgnored()
    {
        // Components that aren't wrappers check their attributes themselves (Blazor throws for unknown ones).
        var diagnostics = await Analyze("""
            __builder.OpenComponent<CascadingValue<int>>(0);
            __builder.AddComponentParameter(1, "Whatever", 1);
            __builder.CloseComponent();
            __builder.OpenElement(2, "div");
            __builder.AddAttribute(3, "whatever", "x");
            __builder.CloseElement();
            """);

        Assert.That(diagnostics, Is.Empty);
    }

    [Test]
    public async Task HiddenAttributeIsReportedAtNearestMappedPositionOfTheTag()
    {
        // Razor maps no position to the name of an unmatched attribute; another attribute of the tag is mapped.
        var diagnostics = await Analyze($$"""
            #line hidden
            __builder.OpenComponent<{{Elements}}.TextBox>(0);
            __builder.AddComponentParameter(1, "Txet", "Name");
            __builder.AddComponentParameter(2, nameof({{Elements}}.TextBox.
            #line (7,22)-(7,26) "Page.razor"
            Text
            #line hidden
            ), "a");
            __builder.CloseComponent();
            #line default
            """);

        Assert.That(diagnostics, Has.Length.EqualTo(1));
        var span = diagnostics[0].Location.GetMappedLineSpan();
        Assert.That(span.Path, Is.EqualTo("Page.razor"));
        Assert.That(span.StartLinePosition.Line, Is.EqualTo(6), "zero-based");
    }

    [Test]
    public async Task AttributeOfTagWithoutMappedPositionIsFoundInRazorFile()
    {
        // <TextBox Txet="probe" /> has no mapped position at all; the mapped value before it and the end of the file
        // enclose it in the .razor file.
        const string razor = """
            <StackPanel Spacing="@(4)">
                <TextBox Txet="probe" />
            </StackPanel>
            """;
        var diagnostics = await Analyze($$"""
            #line hidden
            __builder.OpenComponent<{{Elements}}.StackPanel>(0);
            __builder.AddComponentParameter(1, nameof({{Elements}}.StackPanel.Spacing),
            #line (1,24)-(1,25) "/app/Page.razor"
            4
            #line hidden
            );
            __builder.AddAttribute(2, "ChildContent", (RenderFragment)(__builder2 => {
                __builder2.OpenComponent<{{Elements}}.TextBox>(3);
                __builder2.AddComponentParameter(4, "Txet", "probe");
                __builder2.CloseComponent();
            }));
            __builder.CloseComponent();
            #line default
            """, new TestAdditionalText("/app/Page.razor", razor));

        Assert.That(diagnostics, Has.Length.EqualTo(1));
        var span = diagnostics[0].Location.GetLineSpan();
        Assert.That(span.Path, Is.EqualTo("/app/Page.razor"));
        Assert.That((span.StartLinePosition.Line, span.StartLinePosition.Character), Is.EqualTo((1, 13)), "zero-based: Txet in line 2");
    }

    private static async Task<ImmutableArray<Diagnostic>> Analyze(string buildRenderTreeBody, params AdditionalText[] additionalFiles)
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
            """;

        var compilation = CSharpCompilation.Create(
            "AnalyzerTest",
            [CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Latest), path: "Page_razor.g.cs")],
            References.Value,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Disable));

        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).ToArray();
        Assert.That(errors, Is.Empty, "the snippet must compile");

        return await compilation
            .WithAnalyzers([new UnknownComponentAttributeAnalyzer()], new AnalyzerOptions([.. additionalFiles]))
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

        return platform.Concat(libraries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToArray();
    });
}
