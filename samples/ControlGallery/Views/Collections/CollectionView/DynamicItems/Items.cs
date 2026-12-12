namespace ControlGallery.Views.Collections.CollectionView.DynamicItems;

public static class Items
{
    /// <summary>Bundled images (Resources/Images), so the page works offline.</summary>
    public static readonly string[] Images =
    [
        "Fish/nemo.png",
        "Fish/dory.png",
        "Fish/bruce.png",
        "Fish/gill.png",
    ];

    public static ItemModel[] GetItems()
    {
        var items = new ItemModel[]
        {
            new ImageItemModel(Images[0]),
            new TextItemModel("Avalonia is a cross-platform UI framework for .NET: one codebase for Windows, macOS, Linux, iOS, Android and the browser."),
            new ImageItemModel(Images[1]),
            new TextItemModel("BlazorBindings.AvaloniaBindings lets you write Avalonia UIs with Razor components instead of XAML."),
            new ImageItemModel(Images[2]),
            new TextItemModel(".NET is a cross-platform runtime for cloud, mobile, desktop, and IoT apps."),
            new ImageItemModel(Images[3]),
            new TextItemModel("Items of different types share one ListBox; the item template picks a component per type."),
        };

        return Enumerable.Repeat(items, 20).SelectMany(i => i).ToArray();
    }
}
