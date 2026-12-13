using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace BlazorBindings.AvaloniaBindings.Analyzers;

/// <summary>
/// Checks component parameter values in Razor's generated C#: <c>RuntimeHelpers.TypeCheck&lt;T&gt;(value)</c>, one per
/// parameter with a value.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><see cref="InvalidStringFormId"/>: a plain attribute value of a union parameter (<c>Margin="..."</c> with
/// <c>ThicknessValue</c>) is a string that is parsed at runtime. An invalid one, or C# written without <c>@</c>
/// (<c>Margin="new(4)"</c>, which used to be an expression before these parameters took strings), would throw.</item>
/// <item><see cref="StringFormAvailableId"/>: a constant object (<c>@(new Thickness(4))</c>) can be written as a
/// string, as in XAML.</item>
/// <item><see cref="NewIdentityObjectId"/>: an object whose identity matters (transitions, flyouts, data templates)
/// created in the markup is a new one on every render, so the control's value is replaced each time.</item>
/// </list>
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ParameterValueAnalyzer : DiagnosticAnalyzer
{
    public const string InvalidStringFormId = "BBAR002";
    public const string StringFormAvailableId = "BBAR003";
    public const string NewIdentityObjectId = "BBAR004";

    private const string ValuesNamespace = "BlazorBindings.AvaloniaBindings";

    private static readonly DiagnosticDescriptor InvalidStringForm = new(
        id: InvalidStringFormId,
        title: "Invalid string value for a parameter",
        messageFormat: "'{0}' is not a valid {1} for '{2}': a plain attribute value of this parameter is its string form, as in XAML; write C# as @(...)",
        category: "BlazorBindings.AvaloniaBindings.Usage",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Parameters of types with a string form (Thickness, brushes, grid definitions, ...) take the string form for a plain attribute value and parse it at runtime, where an invalid value throws.");

    private static readonly DiagnosticDescriptor StringFormAvailable = new(
        id: StringFormAvailableId,
        title: "The value can be written as a string",
        messageFormat: "'{0}' can be written as a string, as in XAML",
        category: "BlazorBindings.AvaloniaBindings.Style",
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        description: "A constant value of a parameter with a string form reads like XAML when written as a string, and is compared as a string on every render.");

    private static readonly DiagnosticDescriptor NewIdentityObject = new(
        id: NewIdentityObjectId,
        title: "A new object on every render replaces the control's value",
        messageFormat: "'{0}' gets a new {1} on every render, so the control's value is replaced each time ({2}). Create it once, e.g. in a field.",
        category: "BlazorBindings.AvaloniaBindings.Performance",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Transitions, flyouts, context menus and data templates are compared by reference: one created in the markup is new on every render.");

    // Types whose identity matters, with what a replacement does.
    private static readonly (string MetadataName, string Effect)[] IdentityTypes =
    [
        ("Avalonia.Animation.Transitions", "running transitions restart"),
        ("Avalonia.Controls.Primitives.FlyoutBase", "an open flyout closes"),
        ("Avalonia.Controls.ContextMenu", "an open menu closes"),
        ("Avalonia.Controls.Templates.IDataTemplate", "all items are created again"),
    ];

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(InvalidStringForm, StringFormAvailable, NewIdentityObject);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();

        context.RegisterCompilationStartAction(start =>
        {
            var compilation = start.Compilation;
            var runtimeHelpers = compilation.GetTypeByMetadataName("Microsoft.AspNetCore.Components.CompilerServices.RuntimeHelpers");
            var union = compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.IUnion");
            if (runtimeHelpers is null)
                return;

            var identityTypes = ImmutableArray.CreateBuilder<(INamedTypeSymbol Type, string Effect)>();
            foreach (var (name, effect) in IdentityTypes)
            {
                if (compilation.GetTypeByMetadataName(name) is { } type)
                    identityTypes.Add((type, effect));
            }

            var state = new AnalysisState(runtimeHelpers, union, identityTypes.ToImmutable());
            start.RegisterOperationAction(state.AnalyzeInvocation, OperationKind.Invocation);
        });
    }

    private sealed class AnalysisState(
        INamedTypeSymbol runtimeHelpers,
        INamedTypeSymbol? union,
        ImmutableArray<(INamedTypeSymbol Type, string Effect)> identityTypes)
    {
        public void AnalyzeInvocation(OperationAnalysisContext context)
        {
            var invocation = (IInvocationOperation)context.Operation;
            var method = invocation.TargetMethod;
            if (method.Name != "TypeCheck"
                || !method.IsGenericMethod
                || !SymbolEqualityComparer.Default.Equals(method.ContainingType, runtimeHelpers)
                || invocation.Arguments.Length != 1)
            {
                return;
            }

            var type = method.TypeArguments[0];
            if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
                type = nullable.TypeArguments[0];

            var value = Unwrap(invocation.Arguments[0].Value);
            var parameterName = FindParameterName(invocation, out var nameLocation);

            if (IsUnion(type))
            {
                if (value.ConstantValue is { HasValue: true, Value: string text })
                {
                    if (!ParameterValueForms.IsValid(type.Name, text))
                    {
                        var native = type.Name.EndsWith("Value", System.StringComparison.Ordinal)
                            ? type.Name.Substring(0, type.Name.Length - "Value".Length)
                            : type.Name;
                        context.ReportDiagnostic(Diagnostic.Create(InvalidStringForm, nameLocation ?? value.Syntax.GetLocation(),
                            text, native, parameterName ?? type.Name));
                    }
                }
                else if (value is IObjectCreationOperation creation && IsConstant(creation) && parameterName is not null)
                {
                    context.ReportDiagnostic(Diagnostic.Create(StringFormAvailable, creation.Syntax.GetLocation(), parameterName));
                }

                return;
            }

            if (value is IObjectCreationOperation && parameterName is not null)
            {
                foreach (var (identityType, effect) in identityTypes)
                {
                    if (IsOrDerivesFrom(type, identityType))
                    {
                        context.ReportDiagnostic(Diagnostic.Create(NewIdentityObject, value.Syntax.GetLocation(), parameterName, identityType.Name, effect));
                        return;
                    }
                }
            }
        }

        private bool IsUnion(ITypeSymbol type) =>
            union is not null
            && type.ContainingNamespace?.ToDisplayString() == ValuesNamespace
            && type.AllInterfaces.Contains(union, SymbolEqualityComparer.Default);

        private static bool IsOrDerivesFrom(ITypeSymbol type, INamedTypeSymbol baseType)
        {
            if (baseType.TypeKind == TypeKind.Interface)
                return SymbolEqualityComparer.Default.Equals(type, baseType) || type.AllInterfaces.Contains(baseType, SymbolEqualityComparer.Default);

            for (var current = type; current is not null; current = current.BaseType)
            {
                if (SymbolEqualityComparer.Default.Equals(current, baseType))
                    return true;
            }
            return false;
        }

        private static IOperation Unwrap(IOperation operation)
        {
            while (operation is IConversionOperation conversion)
                operation = conversion.Operand;
            return operation;
        }

        // new Thickness(4), new("*,Auto"), new SolidColorBrush(Colors.Red) with constant (or static readonly) arguments.
        private static bool IsConstant(IObjectCreationOperation creation)
        {
            if (creation.Initializer is not null || creation.Arguments.Length == 0)
                return false;

            foreach (var argument in creation.Arguments)
            {
                var value = Unwrap(argument.Value);
                var isConstant = value.ConstantValue.HasValue
                    || value is IFieldReferenceOperation { Field.IsStatic: true, Field.IsReadOnly: true }
                    || value is IPropertyReferenceOperation { Property.IsStatic: true };
                if (!isConstant)
                    return false;
            }
            return true;
        }

        /// <summary>The parameter of <c>AddComponentParameter(seq, nameof(Component.Name), TypeCheck(...))</c>.</summary>
        private static string? FindParameterName(IInvocationOperation typeCheck, out Location? location)
        {
            location = null;
            var parent = typeCheck.Parent;
            while (parent is IConversionOperation)
                parent = parent.Parent; // AddComponentParameter takes object

            if (parent is IArgumentOperation { Parent: IInvocationOperation add } && add.Arguments.Length >= 2
                && add.Arguments[1].Value.ConstantValue is { HasValue: true, Value: string name })
            {
                // nameof(global::X.Name): the identifier is mapped to the attribute in the .razor file.
                if (add.Arguments[1].Syntax is ArgumentSyntax { Expression: InvocationExpressionSyntax nameOf }
                    && nameOf.ArgumentList.Arguments.Count == 1
                    && nameOf.ArgumentList.Arguments[0].Expression is MemberAccessExpressionSyntax member)
                {
                    location = member.Name.GetLocation();
                }
                return name;
            }

            return null;
        }
    }
}
