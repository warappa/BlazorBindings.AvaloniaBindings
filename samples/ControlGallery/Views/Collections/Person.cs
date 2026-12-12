namespace ControlGallery.Views.Collections;

/// <summary>Row type of the Table page; the DataGrid generates its columns from these properties.</summary>
public class Person
{
    public string Name { get; set; } = "";
    public int Age { get; set; }
    public bool IsActive { get; set; }
}
