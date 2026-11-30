using System.Text.Json;
using BookFinder.Models;
using BookFinder.Services;

namespace BookFinder.Providers;

/// <summary>Internet Archive: libros digitalizados y de dominio público.</summary>
public sealed class ArchiveProvider : IBookProvider
{
    public string Name => "archive";

    public async Task<IReadOnlyList<Book>> SearchAsync(
        string query, int limit, TimeSpan timeout, CancellationToken ct)
    {
        var queryText = $"(title:({query}) OR creator:({query})) AND mediatype:texts";
        var url = "https://archive.org/advancedsearch.php?q=" + Uri.EscapeDataString(queryText)
            + "&fl%5B%5D=identifier&fl%5B%5D=title&fl%5B%5D=creator"
            + "&fl%5B%5D=year&fl%5B%5D=date"
            + $"&rows={limit}&output=json";
        using var doc = await JsonHttp.GetAsync(url, timeout, ct);
        var books = new List<Book>();

        if (!doc.RootElement.TryGetProperty("response", out var response)
            || !response.TryGetProperty("docs", out var docs)
            || docs.ValueKind != JsonValueKind.Array)
            return books;

        var index = 0;
        foreach (var item in docs.EnumerateArray())
        {
            var identifier = JsonHelpers.First(item, "identifier");
            if (string.IsNullOrWhiteSpace(identifier))
                continue;

            var escaped = Uri.EscapeDataString(identifier);
            books.Add(new Book
            {
                Title = JsonHelpers.First(item, "title") ?? identifier!,
                Authors = JsonHelpers.Strings(item, "creator").Take(5).ToList(),
                Year = JsonHelpers.Year(JsonHelpers.Scalar(item, "year")
                    ?? JsonHelpers.Scalar(item, "date")),
                Url = "https://archive.org/details/" + escaped,
                Cover = "https://archive.org/services/img/" + escaped,
                Sources = new List<string> { "Internet Archive" },
                Score = 0.95 - index * 0.01,
            });
            index++;
        }
        return books;
    }
}
