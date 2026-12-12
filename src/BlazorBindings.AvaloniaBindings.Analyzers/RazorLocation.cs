using System.Collections.Immutable;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace BlazorBindings.AvaloniaBindings.Analyzers;

/// <summary>
/// Where to report an attribute that Razor wrote into its generated C#.
/// </summary>
/// <remarks>
/// Razor maps no source position to the name of an unmatched attribute (its line is <c>#line hidden</c>). The mapped
/// positions before and after it enclose its tag in the .razor file, which Razor projects pass to analyzers as an
/// additional file: the attribute is searched there. Without that file, the diagnostic goes to the nearest mapped
/// position of the same tag (another attribute, a value), else to the generated code.
/// </remarks>
internal static class RazorLocation
{
    private const int MaxTokensToScan = 5000;

    public static Location Find(
        BlockSyntax block, int openIndex, int index, SyntaxNode nameSyntax, string name,
        ImmutableArray<AdditionalText> additionalFiles, CancellationToken cancellationToken)
    {
        var tree = block.SyntaxTree;
        if (!IsHidden(tree, nameSyntax.SpanStart))
            return nameSyntax.GetLocation();

        return FindInRazorFile(nameSyntax, name, additionalFiles, cancellationToken)
            ?? NearestMappedTokenOfTag(block, openIndex, index)
            ?? nameSyntax.GetLocation();
    }

    private static Location? FindInRazorFile(SyntaxNode nameSyntax, string name, ImmutableArray<AdditionalText> additionalFiles, CancellationToken cancellationToken)
    {
        var before = Scan(nameSyntax.GetFirstToken(), forward: false);
        var after = Scan(nameSyntax.GetLastToken(), forward: true);
        var path = before?.Path ?? after?.Path;
        if (path is null || (before is { } b && after is { } a && !SamePath(b.Path, a.Path)))
            return null;

        var file = FindFile(additionalFiles, path);
        var text = file?.GetText(cancellationToken);
        if (file is null || text is null)
            return null;

        var start = before is { } from ? ToPosition(text, from.EndLinePosition) : 0;
        var end = after is { } to ? ToPosition(text, to.StartLinePosition) : text.Length;
        if (end <= start)
            return null;

        var match = Regex.Match(
            text.ToString(TextSpan.FromBounds(start, end)),
            @"(?<![\w.:@-])" + Regex.Escape(name) + @"\s*=");
        if (!match.Success)
            return null;

        var span = new TextSpan(start + match.Index, name.Length);
        return Location.Create(file.Path, span, text.Lines.GetLinePositionSpan(span));
    }

    /// <summary>The mapped span of the nearest token with a source position before/after <paramref name="token"/>.</summary>
    private static FileLinePositionSpan? Scan(SyntaxToken token, bool forward)
    {
        var tree = token.SyntaxTree;
        if (tree is null)
            return null;

        for (var i = 0; i < MaxTokensToScan; i++)
        {
            token = forward ? token.GetNextToken() : token.GetPreviousToken();
            if (token.RawKind == 0)
                return null;

            if (token.Span.Length > 0 && !IsHidden(tree, token.SpanStart))
            {
                var mapped = tree.GetMappedLineSpan(token.Span);
                return mapped.HasMappedPath ? mapped : null;
            }
        }
        return null;
    }

    /// <summary>The first token with a source position of the tag's statements, nearest first, outside of nested lambdas (child content).</summary>
    private static Location? NearestMappedTokenOfTag(BlockSyntax block, int openIndex, int index)
    {
        var end = index;
        while (end + 1 < block.Statements.Count && IsAttributeStatement(block.Statements[end + 1]))
            end++;

        for (var distance = 0; distance <= System.Math.Max(index - openIndex, end - index); distance++)
        {
            foreach (var i in new[] { index + distance, index - distance })
            {
                if (i < openIndex || i > end || (distance == 0 && i != index))
                    continue;

                foreach (var token in block.Statements[i].DescendantTokens(node => node is not AnonymousFunctionExpressionSyntax))
                {
                    if (token.Span.Length > 0 && !IsHidden(block.SyntaxTree, token.SpanStart))
                        return token.GetLocation();
                }
            }
        }
        return null;
    }

    public static bool IsAttributeStatement(StatementSyntax statement) =>
        statement is ExpressionStatementSyntax { Expression: InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax memberAccess } }
        && memberAccess.Name.Identifier.ValueText is "AddComponentParameter" or "AddAttribute";

    private static bool IsHidden(SyntaxTree tree, int position) =>
        tree.GetLineVisibility(position) == LineVisibility.Hidden;

    private static AdditionalText? FindFile(ImmutableArray<AdditionalText> additionalFiles, string path)
    {
        foreach (var file in additionalFiles)
        {
            if (SamePath(file.Path, path))
                return file;
        }
        return null;
    }

    private static bool SamePath(string a, string b) =>
        string.Equals(a.Replace('\\', '/'), b.Replace('\\', '/'), System.StringComparison.OrdinalIgnoreCase);

    private static int ToPosition(SourceText text, LinePosition position)
    {
        if (position.Line >= text.Lines.Count)
            return text.Length;

        var line = text.Lines[position.Line];
        return System.Math.Min(line.Start + position.Character, line.End);
    }
}
