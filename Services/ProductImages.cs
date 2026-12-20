using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;

namespace SariSariStore.Services;

/// <summary>
/// Product photos are ordinary files in <c>wwwroot/img/products</c>, named after the product:
/// "Coke Mismo 300ml" looks for coke-mismo-300ml.jpg (or .png/.webp). Nothing is fetched from
/// the internet, so the POS keeps working when the wifi is down and the pictures survive a
/// restart. Drop a file in and it appears on the next page load; a product without one gets a
/// lettered tile instead of a broken image.
/// </summary>
public class ProductImages(IWebHostEnvironment env, IMemoryCache cache)
{
    // Order matters: a real photo dropped in beside a generated illustration wins.
    private static readonly string[] Extensions = [".jpg", ".jpeg", ".png", ".webp", ".svg"];

    public string? UrlFor(string productName)
    {
        var slug = Slug(productName);
        if (slug.Length == 0)
        {
            return null;
        }

        var cached = cache.Get<string?>($"product-image:{slug}");
        if (cached is not null)
        {
            return cached;
        }

        foreach (var extension in Extensions)
        {
            var file = Path.Combine(env.WebRootPath, "img", "products", slug + extension);
            if (File.Exists(file))
            {
                var url = $"/img/products/{slug}{extension}";
                cache.Set($"product-image:{slug}", url, TimeSpan.FromMinutes(10));
                return url;
            }
        }

        return null;
    }

    /// <summary>"Ice (per bag)" -> "ice-per-bag"; "Sugar 1/4 kilo" -> "sugar-1-4-kilo".</summary>
    public static string Slug(string name)
    {
        var lowered = name.ToLowerInvariant();
        var ascii = new string(lowered.Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());
        return Regex.Replace(ascii, "-{2,}", "-").Trim('-');
    }
}
