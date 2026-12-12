namespace BlazorBindings.AvaloniaBindings;

internal static class RenderFragments
{
    public static RenderFragment FromComponentType([DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] Type componentType, Dictionary<string, object?>? parameters = null)
    {
        return builder =>
        {
            builder.OpenComponent(1, componentType);

            if (parameters is not null)
            {
                // AddMultipleAttributes is annotated with non-null values, but handles null values like AddAttribute does.
                builder.AddMultipleAttributes(2, parameters!);
            }

            builder.CloseComponent();
        };
    }
}
