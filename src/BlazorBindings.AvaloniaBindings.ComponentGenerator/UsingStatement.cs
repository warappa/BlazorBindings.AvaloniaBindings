// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace BlazorBindings.AvaloniaBindings.ComponentGenerator;

public sealed class UsingStatement
{
    public string? Alias { get; set; }
    public required string Namespace { get; set; }
    public bool IsUsed { get; set; }
    public bool IsGlobalUsing { get; set; }

    public string ComparableString => Alias?.ToUpperInvariant() ?? Namespace.ToUpperInvariant();

    public string UsingText => $"using {(Alias is not null ? Alias + " = " : "")}{Namespace};";
}
