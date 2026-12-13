namespace BlazorBindings.Benchmarks.ViewModels;

/// <summary>A small form: the cheap-page counterpart of a keystroke on the dashboard.</summary>
public sealed class FormViewModel : ObservableObject
{
    private string _name = "Name";
    private string _email = "name@example.org";
    private string _street = "Street 1";
    private string _city = "City";
    private string _notes = "";

    public string Name { get => _name; set => Set(ref _name, value); }
    public string Email { get => _email; set => Set(ref _email, value); }
    public string Street { get => _street; set => Set(ref _street, value); }
    public string City { get => _city; set => Set(ref _city, value); }
    public string Notes { get => _notes; set => Set(ref _notes, value); }
}
