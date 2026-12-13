namespace BlazorBindings.Benchmarks.Harness;

/// <summary>A row of an "on what" table: e.g. a component type with its parameter updates and their time.</summary>
public sealed record DetailRow(string Name, double Count, double Ms);
