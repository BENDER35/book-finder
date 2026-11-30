using System.Text;
using System.Text.Json;
using BookFinder.Models;
using BookFinder.Services;

namespace BookFinder.Cli;

public sealed class Options
{
    public List<string> Query { get; } = new();
    public List<string> Providers { get; set; } = new() { "openlibrary", "archive", "google" };
    public int Limit { get; set; } = 10;
    public int Total { get; set; } = 50;
    public string Format { get; set; } = "table";
    public string Sort { get; set; } = "relevance";
    public string Output { get; set; } = "";
    public double Timeout { get; set; } = 15;
    public bool Help { get; set; }
    public bool ListProviders { get; set; }
}

public static class CommandLine
{
    private const string HelpText = """
        BookFinder .NET - busca libros en fuentes públicas y tiendas online.

        Uso:
          bookfinder <términos> [opciones]

        Opciones:
          --providers NOMBRES   Fuentes separadas por comas (openlibrary,archive,google,gutendex)
          --limit N             Resultados por fuente (por defecto 10)
          --total N             Resultados finales tras fusionar (por defecto 50)
          --format FORMATO      table | json | csv (por defecto table)
          --sort CRITERIO       relevance | year | title (por defecto relevance)
          --output FICHERO      Escribe la salida en un fichero UTF-8
          --timeout SEGUNDOS    Tiempo de espera por petición (por defecto 15)
          --list-providers      Lista las fuentes disponibles
          -h, --help            Muestra esta ayuda

        Ejemplo:
          bookfinder "python" --providers openlibrary,archive --limit 5 --format json

        Variables de entorno:
          GOOGLE_BOOKS_API_KEY   Clave opcional para Google Books / Play Books
        """;

    public static Options Parse(string[] args)
    {
        var options = new Options();
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "-h":
                case "--help":
                    options.Help = true;
                    break;
                case "--list-providers":
                    options.ListProviders = true;
                    break;
                case "--providers":
                    options.Providers = Next(args, ref i)
                        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .Select(p => p.ToLowerInvariant()).ToList();
                    break;
                case "--limit":
                    options.Limit = int.Parse(Next(args, ref i));
                    break;
                case "--total":
                    options.Total = int.Parse(Next(args, ref i));
                    break;
                case "--format":
                    options.Format = Next(args, ref i).ToLowerInvariant();
                    break;
                case "--sort":
                    options.Sort = Next(args, ref i).ToLowerInvariant();
                    break;
                case "--output":
                    options.Output = Next(args, ref i);
                    break;
                case "--timeout":
                    options.Timeout = double.Parse(Next(args, ref i));
                    break;
                default:
                    if (args[i].StartsWith("--", StringComparison.Ordinal))
                        throw new ArgumentException($"opción desconocida: {args[i]}");
                    options.Query.Add(args[i]);
                    break;
            }
        }
        return options;
    }

    private static string Next(string[] args, ref int index)
    {
        if (index + 1 >= args.Length)
            throw new ArgumentException($"falta el valor para {args[index]}");
        return args[++index];
    }

    public static async Task<int> RunAsync(Options options)
    {
        if (options.Help)
        {
            Console.WriteLine(HelpText);
            return 0;
        }
        if (options.ListProviders)
        {
            Console.WriteLine("Fuentes disponibles:");
            Console.WriteLine("  openlibrary  Open Library - catálogo abierto (sin clave)");
            Console.WriteLine("  archive      Internet Archive - libros digitalizados (sin clave)");
            Console.WriteLine("  google       Google Books / Play - clave opcional GOOGLE_BOOKS_API_KEY");
            Console.WriteLine("  gutendex     Proyecto Gutenberg - dominio público (opcional)");
            return 0;
        }
        if (options.Query.Count == 0)
        {
            Console.Error.WriteLine("Error: indica los términos de búsqueda. Usa --help para ver las opciones.");
            return 2;
        }
        if (options.Limit < 1 || options.Total < 1)
        {
            Console.Error.WriteLine("Error: --limit y --total deben ser >= 1.");
            return 2;
        }
        if (options.Format is not ("table" or "json" or "csv"))
        {
            Console.Error.WriteLine("Error: --format debe ser table, json o csv.");
            return 2;
        }
        if (options.Sort is not ("relevance" or "year" or "title"))
        {
            Console.Error.WriteLine("Error: --sort debe ser relevance, year o title.");
            return 2;
        }

        var service = BookSearchService.CreateDefault();
        var timeout = TimeSpan.FromSeconds(Math.Max(1, options.Timeout));
        var result = await service.SearchAsync(
            string.Join(' ', options.Query), options.Providers, options.Limit, timeout, CancellationToken.None);
        var books = service.Sort(result.Books, options.Sort).Take(options.Total).ToList();

        var output = options.Format switch
        {
            "json" => ToJson(books),
            "csv" => ToCsv(books),
            _ => ToTable(books),
        };

        if (!string.IsNullOrEmpty(options.Output))
        {
            await File.WriteAllTextAsync(options.Output, output + "\n", Encoding.UTF8);
            Console.Error.WriteLine($"Guardado en {options.Output}");
        }
        else
        {
            Console.WriteLine(output);
        }

        foreach (var warning in result.Warnings)
            Console.Error.WriteLine($"Aviso [{warning}]");
        return 0;
    }

    private static string ToJson(IReadOnlyList<Book> books) => JsonSerializer.Serialize(books,
        new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        });

    private static string ToCsv(IReadOnlyList<Book> books)
    {
        var lines = new List<string>
        {
            "title,authors,year,isbn,publisher,sources,price,currency,url,cover",
        };
        foreach (var book in books)
        {
            lines.Add(string.Join(',',
                Cell(book.Title),
                Cell(string.Join("; ", book.Authors)),
                Cell(book.Year),
                Cell(book.Isbn),
                Cell(book.Publisher),
                Cell(string.Join("; ", book.Sources)),
                Cell(book.Price),
                Cell(book.Currency),
                Cell(book.Url),
                Cell(book.Cover)));
        }
        return string.Join('\n', lines);
    }

    private static string Cell(string? value)
    {
        var text = value ?? "";
        return text.Contains(',') || text.Contains('"') || text.Contains('\n')
            ? "\"" + text.Replace("\"", "\"\"") + "\""
            : text;
    }

    private static string ToTable(IReadOnlyList<Book> books)
    {
        if (books.Count == 0)
            return "Sin resultados. Prueba otra búsqueda o activa más proveedores.";

        string[] headers = ["#", "TÍTULO", "AUTOR(ES)", "AÑO", "FUENTE(S)", "PRECIO"];
        var rows = books.Select((book, index) => new[]
        {
            (index + 1).ToString(),
            Trunc(book.Title, 38),
            Trunc(string.Join(", ", book.Authors), 24) is { Length: > 0 } a ? a : "—",
            book.Year ?? "—",
            Trunc(string.Join(", ", book.Sources), 26),
            string.IsNullOrEmpty(book.Price) ? "—" : $"{book.Price} {book.Currency}".Trim(),
        }).ToList();

        var widths = Enumerable.Range(0, headers.Length)
            .Select(col => Math.Max(headers[col].Length, rows.Max(row => row[col].Length)))
            .ToArray();

        string Render(string[] cells) => string.Join("  ",
            cells.Select((cell, col) => cell.PadRight(widths[col])));

        var lines = new List<string> { Render(headers), string.Join("  ", widths.Select(w => new string('-', w))) };
        lines.AddRange(rows.Select(Render));
        return string.Join('\n', lines);
    }

    private static string Trunc(string text, int width) =>
        string.IsNullOrEmpty(text) ? "" : text.Length <= width ? text : text[..(width - 1)] + "…";
}
