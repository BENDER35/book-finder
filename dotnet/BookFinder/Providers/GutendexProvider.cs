using System.Text.Json;
using BookFinder.Models;
using BookFinder.Services;

namespace BookFinder.Providers;

/// <summary>Proyecto Gutenberg a través de Gutendex (libros de dominio público).</summary>
public sealed class GutendexProvider : IBookProvider
{
    public string Name => "gutendex";

    public async Task<IReadOnlyList<Book>> SearchAsync(
        string query, int limit, TimeSpan timeout, CancellationToken ct)
    {
        var url = "https://gutendex.com/books?search=" + Uri.EscapeDataString(query);
        using var doc = await JsonHttp.GetAsync(url, timeout, ct);
        var books = new List<Book>();

        if (!doc.RootElement.TryGetProperty("results", out var results)
            || results.ValueKind != JsonValueKind.Array)
            return books;

        var index = 0;
        foreach (var item in results.EnumerateArray())
        {
            if (index >= limit)
                break;

            var authors = new List<string>();
            if (item.TryGetProperty("authors", out var list) && list.ValueKind == JsonValueKind.Array)
                foreach (var author in list.EnumerateArray())
                {
                    var name = JsonHelpers.Str(author, "name");
                    if (!string.IsNullOrWhiteSpace(name))
                        authors.Add(name!);
                }

            var id = JsonHelpers.Scalar(item, "id");
            books.Add(new Book
            {
                Title = JsonHelpers.First(item, "title") ?? "Sin título",
                Authors = authors.Take(5).ToList(),
                Url = string.IsNullOrEmpty(id) ? "" : "https://www.gutenberg.org/ebooks/" + id,
                Cover = JsonHelpers.Str(item, "cover"),
                Language = JsonHelpers.Strings(item, "languages").FirstOrDefault(),
                Sources = new List<string> { "Proyecto Gutenberg" },
                Score = 0.85 - index * 0.01,
            });
            index++;
        }
        return books;
    }
}
