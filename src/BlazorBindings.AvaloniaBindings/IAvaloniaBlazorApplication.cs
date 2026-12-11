namespace BlazorBindings.AvaloniaBindings;

public interface IAvaloniaBlazorApplication
{
    IServiceProvider ServiceProvider { get; }

    void Initialize(IServiceProvider serviceProvider);
}
