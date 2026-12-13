#if AVALONIA11
using Avalonia.Media;

namespace BlazorBindings.AvaloniaBindings;

public static class FontFeaturesExtensions
{
    extension(FontFeatureCollection)
    {
        public static FontFeatureCollection Parse(string fontFeaturesString)
        {
            var features = fontFeaturesString.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(FontFeature.Parse);

            var fontFeatureCollection = new FontFeatureCollection();
            fontFeatureCollection.AddRange(features);
            return fontFeatureCollection;
        }
    }
}

#endif