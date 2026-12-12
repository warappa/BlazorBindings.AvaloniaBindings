// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace BlazorBindings.AvaloniaBindings.ComponentGenerator;

public sealed class UsingStatement
{
    public string? Alias { get; set; }
    public required string Namespace { get; set; }
    public bool IsUsed { get; set; }

    public string ComparableString => Alias?.ToUpperInvariant() ?? Namespace.ToUpperInvariant();

    // Namespace usings go to the top of the file, next to the project's global usings, so names resolve exactly as
    // with global usings. Aliases go inside the namespace block: a duplicate alias at file level would be an error
    // (CS1537) when the project has the same global alias (e.g. AC); inside the namespace they shadow it instead.
    // global:: because inside the namespace, MyApp could resolve to a generated sibling namespace (Elements.MyApp).
    public string UsingText => Alias is null
        ? $"using {Namespace};"
        : $"using {Alias} = global::{Namespace};";
}
