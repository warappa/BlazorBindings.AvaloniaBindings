using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace BlazorBindings.AvaloniaBindings.Analyzers;

/// <summary>
/// Reports attributes of wrapper components that neither a parameter nor an attached property handles
/// (<c>&lt;TextBox PlaceholderText="..." /&gt;</c> on Avalonia 11, a typo, ...).
/// </summary>
/// <remarks>
/// Razor can't check them: <c>AvaloniaObject</c> captures unmatched attributes (for attached properties like
/// <c>Grid.Column="1"</c>), and its <c>HandleParameter</c> throws only at runtime. The analyzer reads the C# that
/// Razor generates: <c>OpenComponent&lt;TWrapper&gt;()</c>, followed by one <c>AddComponentParameter</c> /
/// <c>AddAttribute</c> per attribute. Parameters are written with <c>nameof</c> (checked by the compiler), unmatched
/// attributes with their name as string literal, which is what this analyzer checks.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnknownComponentAttributeAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "BBAR001";

    private const string ElementsNamespace = "BlazorBindings.AvaloniaBindings.Elements";

    private static readonly DiagnosticDescriptor Rule = new(
        id: DiagnosticId,
        title: "Unknown attribute on a component",
        messageFormat: "'{0}' has no parameter or attached property '{1}'",
        category: "BlazorBindings.AvaloniaBindings.Usage",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "The component throws at runtime for an attribute that is neither one of its parameters nor an attached property with a wrapper (Owner.Property).");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        // Razor's output is generated code.
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            var compilation = start.Compilation;
            var builderType = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder");
            var parameterAttribute = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Components.ParameterAttribute");
            var avaloniaObject = compilation.GetTypeByMetadataName(ElementsNamespace + ".AvaloniaObject");
            var styledElement = compilation.GetTypeByMetadataName(ElementsNamespace + ".StyledElement");
            if (builderType is null || parameterAttribute is null || avaloniaObject is null)
                return;

            var state = new AnalysisState(compilation, builderType, parameterAttribute, avaloniaObject, styledElement);
            start.RegisterOperationAction(state.AnalyzeInvocation, OperationKind.Invocation);
        });
    }

    private sealed class AnalysisState(
        Compilation compilation,
        INamedTypeSymbol builderType,
        INamedTypeSymbol parameterAttribute,
        INamedTypeSymbol avaloniaObject,
        INamedTypeSymbol? styledElement)
    {
        private readonly ConcurrentDictionary<ITypeSymbol, HashSet<string>> _parameterNames = new(SymbolEqualityComparer.Default);
        private readonly System.Lazy<HashSet<string>> _attachedProperties =
            new(() => AttachedPropertyNames.Collect(compilation, ElementsNamespace, parameterAttribute));

        public void AnalyzeInvocation(OperationAnalysisContext context)
        {
            var invocation = (IInvocationOperation)context.Operation;
            var method = invocation.TargetMethod;
            if (method.Name is not ("AddComponentParameter" or "AddAttribute")
                || !SymbolEqualityComparer.Default.Equals(method.ContainingType, builderType)
                || invocation.Arguments.Length < 2)
            {
                return;
            }

            var nameArgument = invocation.Arguments[1].Value;
            if (nameArgument.ConstantValue is not { HasValue: true, Value: string name })
                return;

            if (invocation.Syntax.Parent is not ExpressionStatementSyntax { Parent: BlockSyntax block } statement)
                return;

            var index = block.Statements.IndexOf(statement);
            var (component, openIndex) = FindOpenComponent(block, index, invocation.SemanticModel);
            if (component is null || !component.DerivesFrom(avaloniaObject))
                return;

            if (IsKnown(component, name))
                return;

            var location = RazorLocation.Find(block, openIndex, index, nameArgument.Syntax, name, context.Options.AdditionalFiles, context.CancellationToken);
            context.ReportDiagnostic(Diagnostic.Create(Rule, location, component.Name, name));
        }

        private bool IsKnown(ITypeSymbol component, string name)
        {
            if (GetParameterNames(component).Contains(name))
                return true;

            // Handled by hand-written code in AvaloniaObject (Attached, content of attachments) and StyledElement (class).
            if (name is "ChildContent" or "Attached")
                return true;
            if (name == "class" && styledElement is not null && component.DerivesFrom(styledElement))
                return true;

            return name.IndexOf('.') > 0 && _attachedProperties.Value.Contains(name);
        }

        private HashSet<string> GetParameterNames(ITypeSymbol component) => _parameterNames.GetOrAdd(component, type =>
        {
            var names = new HashSet<string>();
            for (var current = type; current is not null; current = current.BaseType)
            {
                foreach (var member in current.GetMembers())
                {
                    if (member is IPropertySymbol property && property.HasAttribute(parameterAttribute))
                        names.Add(property.Name);
                }
            }
            return names;
        });

        /// <summary>The component of the <c>OpenComponent&lt;T&gt;</c> that the attribute at <paramref name="index"/> belongs to.</summary>
        private static (ITypeSymbol? Component, int OpenIndex) FindOpenComponent(BlockSyntax block, int index, SemanticModel? semanticModel)
        {
            if (semanticModel is null)
                return (null, -1);

            for (var i = index - 1; i >= 0; i--)
            {
                if (block.Statements[i] is not ExpressionStatementSyntax { Expression: InvocationExpressionSyntax call })
                    return (null, -1);

                var name = call.Expression is MemberAccessExpressionSyntax memberAccess ? memberAccess.Name : null;
                switch (name?.Identifier.ValueText)
                {
                    case "AddComponentParameter":
                    case "AddAttribute":
                        continue;
                    case "OpenComponent":
                        return semanticModel.GetSymbolInfo(call).Symbol is IMethodSymbol { IsGenericMethod: true } open
                            ? (open.TypeArguments[0], i)
                            : (null, -1);
                    default:
                        // OpenElement, CloseComponent, AddContent, ...: not an attribute of a component.
                        return (null, -1);
                }
            }

            return (null, -1);
        }
    }
}
