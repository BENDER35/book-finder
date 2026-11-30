using System.Text.RegularExpressions;
using BookFinder.Models;
using BookFinder.Providers;

namespace BookFinder.Services;

public sealed record SearchResult(IReadOnlyList<Book> Books, IReadOnlyList<string> Warnings);

/// <summary>Consulta todas las fuentes en paralelo, fusiona duplicados y ordena.</summary>
public sealed class BookSearchService
{
    private readonly IReadOnlyDictionary<string, IBookProvider> _providers;

    public BookSearchService(IReadOnlyDictionary<string, IBookProvider> providers)
        => _providers = providers;

    public static BookSearchService CreateDefault() => new(new Dictionary<string, IBookProvider>
    {
        ["openlibrary"] = new OpenLibraryProvider(),
        ["archive"] = new ArchiveProvider(),
        ["google"] = new GoogleBooksProvider(),
        ["gutendex"] = new GutendexProvider(),
    });

    public async Task<SearchResult> SearchAsync(
        string query, IEnumerable<string> names, int limit, TimeSpan timeout, CancellationToken ct)
    {
        var tasks = names.Select(name => SearchOneAsync(name, query, limit, timeout, ct)).ToList();
        var completed = await Task.WhenAll(tasks);

        var books = completed.SelectMany(item => item.Books).ToList();
        var warnings = completed.Where(item => item.Error is not null)
            .Select(item => $"{item.Name}: {item.Error}").ToList();
        return new SearchResult(Merge(books), warnings);
    }

    public IReadOnlyList<Book> Sort(IReadOnlyList<Book> books, string mode)
    {
        return mode switch
        {
            "year" => books.OrderByDescending(b => b.Year ?? "").ThenBy(b => b.Title, StringComparer.OrdinalIgnoreCase).ToList(),
            "title" => books.OrderBy(b => b.Title, StringComparer.OrdinalIgnoreCase).ToList(),
            _ => books.OrderByDescending(b => b.Score).ThenBy(b => b.Title, StringComparer.OrdinalIgnoreCase).ToList(),
        };
    }

    private async Task<(string Name, IReadOnlyList<Book> Books, string? Error)> SearchOneAsync(
        string name, string query, int limit, TimeSpan timeout, CancellationToken ct)
    {
        if (!_providers.TryGetValue(name, out var provider))
            return (name, Array.Empty<Book>(), "proveedor desconocido");

        try
        {
            return (name, await provider.SearchAsync(query, limit, timeout, ct), null);
        }
        catch (ProviderException ex)
        {
            return (name, Array.Empty<Book>(), ex.Message);
        }
        catch (OperationCanceledException)
        {
            return (name, Array.Empty<Book>(), "cancelado");
        }
    }

    private static List<Book> Merge(IEnumerable<Book> books)
    {
        var merged = new Dictionary<string, Book>();
        foreach (var book in books)
        {
            var key = Key(book);
            if (!merged.TryGetValue(key, out var existing))
            {
                merged[key] = book;
                continue;
            }

            foreach (var source in book.Sources)
                if (!existing.Sources.Contains(source, StringComparer.Ordinal))
                    existing.Sources.Add(source);

            existing.Year ??= book.Year;
            existing.Isbn ??= book.Isbn;
            existing.Publisher ??= book.Publisher;
            existing.Url = string.IsNullOrEmpty(existing.Url) ? book.Url : existing.Url;
            existing.Cover ??= book.Cover;
            existing.Price ??= book.Price;
            existing.Currency ??= book.Currency;
            existing.Language ??= book.Language;
            if (existing.Authors.Count == 0)
                existing.Authors = book.Authors;
            existing.Score = Math.Max(existing.Score, book.Score);
        }
        return merged.Values.ToList();
    }

    private static string Key(Book book)
    {
        if (!string.IsNullOrWhiteSpace(book.Isbn))
            return "isbn:" + new string(book.Isbn.Where(char.IsDigit).ToArray());
        var title = Normalize(book.Title);
        var author = Normalize(book.Authors.FirstOrDefault() ?? "");
        return $"title:{title}|{author}";
    }

    private static string Normalize(string value) =>
        Regex.Replace(value, @"[^\p{L}\p{N}\s]", "").Trim().ToLowerInvariant();
}
