using System.Text.Json;
using BookFinder.Models;
using BookFinder.Services;

namespace BookFinder.Providers;

/// <summary>Google Books / Play Books. Sin clave la cuota compartida suele agotarse.</summary>
public sealed class GoogleBooksProvider : IBookProvider
{
    public string Name => "google";

    public async Task<IReadOnlyList<Book>> SearchAsync(
        string query, int limit, TimeSpan timeout, CancellationToken ct)
    {
        var url = "https://www.googleapis.com/books/v1/volumes?q=" + Uri.EscapeDataString(query)
            + $"&maxResults={Math.Min(limit, 40)}&printType=books";
        var key = Environment.GetEnvironmentVariable("GOOGLE_BOOKS_API_KEY");
        if (!string.IsNullOrWhiteSpace(key))
            url += "&key=" + Uri.EscapeDataString(key);

        using var doc = await JsonHttp.GetAsync(url, timeout, ct);
        var books = new List<Book>();

        if (!doc.RootElement.TryGetProperty("items", out var items)
            || items.ValueKind != JsonValueKind.Array)
            return books;

        var index = 0;
        foreach (var item in items.EnumerateArray())
        {
            var info = item.TryGetProperty("volumeInfo", out var v) ? v : default;
            var sale = item.TryGetProperty("saleInfo", out var s) ? s : default;
            var priceBlock = sale.ValueKind == JsonValueKind.Object
                && sale.TryGetProperty("listPrice", out var p) ? p : default;

            string? isbn = null;
            if (info.ValueKind == JsonValueKind.Object
                && info.TryGetProperty("industryIdentifiers", out var ids)
                && ids.ValueKind == JsonValueKind.Array)
            {
                foreach (var id in ids.EnumerateArray())
                {
                    var type = JsonHelpers.Str(id, "type");
                    if (type is "ISBN_13" or "ISBN_10")
                    {
                        isbn = JsonHelpers.Str(id, "identifier");
                        if (type == "ISBN_13")
                            break;
                    }
                }
            }

            string? cover = null;
            if (info.ValueKind == JsonValueKind.Object
                && info.TryGetProperty("imageLinks", out var links)
                && links.ValueKind == JsonValueKind.Object)
                cover = JsonHelpers.Str(links, "thumbnail")?.Replace("http://", "https://");

            books.Add(new Book
            {
                Title = JsonHelpers.First(info, "title") ?? "Sin título",
                Authors = JsonHelpers.Strings(info, "authors").Take(5).ToList(),
                Year = JsonHelpers.Year(JsonHelpers.Scalar(info, "publishedDate")),
                Isbn = isbn,
                Publisher = JsonHelpers.First(info, "publisher"),
                Url = JsonHelpers.First(info, "infoLink") ?? JsonHelpers.Str(item, "selfLink") ?? "",
                Cover = cover,
                Price = JsonHelpers.Scalar(priceBlock, "amount"),
                Currency = JsonHelpers.Str(priceBlock, "currencyCode"),
                Language = JsonHelpers.First(info, "language"),
                Sources = new List<string> { "Google Books / Play" },
                Score = 1.05 - index * 0.01,
            });
            index++;
        }
        return books;
    }
}
