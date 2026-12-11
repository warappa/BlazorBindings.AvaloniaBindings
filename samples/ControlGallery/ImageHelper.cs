#nullable enable annotations
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using System.Reflection;

namespace ControlGallery;

public static class ImageHelper
{
    public static Bitmap LoadFromResource(Uri resourceUri)
    {
        return new Bitmap(AssetLoader.Open(resourceUri));
    }

    public static Bitmap LoadFromResource(string resourceUri)
    {
        return LoadFromResource(new Uri($"avares://{Assembly.GetEntryAssembly().GetName().Name}/Resources/Images/{resourceUri}", UriKind.Absolute));
    }

    private static readonly Dictionary<string, Bitmap> _resourceCache = new();

    /// <summary>
    /// Loads a bundled image from Resources/Images once and reuses it, so item templates
    /// don't decode the same image on every render. Returns null for a null or empty path.
    /// </summary>
    public static Bitmap? LoadCachedResource(string? resourcePath)
    {
        if (string.IsNullOrEmpty(resourcePath))
            return null;

        if (!_resourceCache.TryGetValue(resourcePath, out var bitmap))
        {
            bitmap = LoadFromResource(resourcePath);
            _resourceCache[resourcePath] = bitmap;
        }

        return bitmap;
    }

    public static Bitmap? LoadFromWebString(string url)
    {
        using var httpClient = new HttpClient();
        try
        {
            var response = httpClient.GetAsync(url).GetAwaiter().GetResult();
            if (!response.IsSuccessStatusCode)
            {
                var content = response.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
                response.EnsureSuccessStatusCode();
            }

            var data = response.Content.ReadAsStream();
            return new Bitmap(data);
        }
        catch (HttpRequestException ex)
        {
            Console.WriteLine($"An error occurred while downloading image '{url}' : {ex.Message}");
            return null;
        }
    }

    public static async Task<Bitmap?> LoadFromWeb(Uri url)
    {
        using var httpClient = new HttpClient();
        try
        {
            var response = await httpClient.GetAsync(url);
            if (!response.IsSuccessStatusCode)
            {
                var content = response.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
                response.EnsureSuccessStatusCode();
            }
            var data = await response.Content.ReadAsByteArrayAsync();
            return new Bitmap(new MemoryStream(data));
        }
        catch (HttpRequestException ex)
        {
            Console.WriteLine($"An error occurred while downloading image '{url}' : {ex.Message}");
            return null;
        }
    }
}