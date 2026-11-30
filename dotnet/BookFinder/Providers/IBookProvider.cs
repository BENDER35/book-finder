using BookFinder.Models;

namespace BookFinder.Providers;

public interface IBookProvider
{
    /// <summary>Identificador usado en la opción --providers.</summary>
    string Name { get; }

    Task<IReadOnlyList<Book>> SearchAsync(
        string query, int limit, TimeSpan timeout, CancellationToken ct);
}
