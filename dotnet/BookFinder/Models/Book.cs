namespace BookFinder.Models;

/// <summary>Un libro normalizado, independientemente de la fuente de origen.</summary>
public sealed class Book
{
    public string Title { get; set; } = "";
    public List<string> Authors { get; set; } = new();
    public string? Year { get; set; }
    public string? Isbn { get; set; }
    public string? Publisher { get; set; }
    public string Url { get; set; } = "";
    public string? Cover { get; set; }
    public string? Price { get; set; }
    public string? Currency { get; set; }
    public string? Language { get; set; }
    public List<string> Sources { get; set; } = new();
    public double Score { get; set; }
}
