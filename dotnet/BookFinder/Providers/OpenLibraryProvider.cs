using System.Text.Json;
using BookFinder.Models;
using BookFinder.Services;

namespace BookFinder.Providers;

public sealed class OpenLibraryProvider : IBookProvider
{
    public string Name => "openlibrary";

    public async Task<IReadOnlyList<Book>> SearchAsync(
        string query, int limit, TimeSpan timeout, CancellationToken ct)
    {
        var url = "https://openlibrary.org/search.json?q=" + Uri.EscapeDataString(query)
            + $"&limit={limit}&fields=key,title,author_name,first_publish_year,isbn,publisher,cover_i,language";
        using var doc = await JsonHttp.GetAsync(url, timeout, ct);
        var books = new List<Book>();

        if (!doc.RootElement.TryGetProperty("docs", out var docs)
            || docs.ValueKind != JsonValueKind.Array)
            return books;

        var index = 0;
        foreach (var item in docs.EnumerateArray())
        {
            var key = JsonHelpers.Str(item, "key") ?? "";
            var coverId = JsonHelpers.Scalar(item, "cover_i");
            books.Add(new Book
            {
                Title = JsonHelpers.First(item, "title") ?? "Sin título",
                Authors = JsonHelpers.Strings(item, "author_name").Take(5).ToList(),
                Year = JsonHelpers.Year(JsonHelpers.Scalar(item, "first_publish_year")),
                Isbn = JsonHelpers.Strings(item, "isbn").FirstOrDefault(),
                Publisher = JsonHelpers.First(item, "publisher"),
                Url = string.IsNullOrEmpty(key) ? "" : "https://openlibrary.org" + key,
                Cover = string.IsNullOrEmpty(coverId)
                    ? null
                    : $"https://covers.openlibrary.org/b/id/{coverId}-M.jpg",
                Language = JsonHelpers.First(item, "language"),
                Sources = new List<string> { "Open Library" },
                Score = 1.0 - index * 0.01,
            });
            index++;
        }
        return books;
    }
}
