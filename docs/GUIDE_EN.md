# Learning guide: how BookFinder works

A step-by-step guide to what the search tool does, how to use it and how to extend it. Aimed at people new to Python, APIs and Git.

## Lesson 1: what an API is

An **API** is a door through which one program asks another for data over HTTP. When you run `python3 bookfinder.py "python"`, the script visits URLs like:

```text
https://openlibrary.org/search.json?q=python&limit=5
```

The server returns **JSON** (structured text). The script turns it into Python data and extracts title, author, year, ISBN and cover image.

Every online bookstore formats its data differently. That is why there is one **adapter** (provider) per source: it translates that source's response into a common `Book` object.

> Note: not every store offers a public API. Amazon, Barnes & Noble or Casa del Libro require affiliate credentials or a contract. BookFinder uses open sources and is ready for commercial APIs once you have credentials.

## Lesson 2: set up

You need Python 3.9+ and Git. No `pip install` is required.

```bash
python3 --version
git clone https://github.com/BENDER35/book-finder.git
cd book-finder
python3 bookfinder.py --list-providers
```

You should see four sources: `openlibrary`, `archive`, `google` and `gutendex`.

## Lesson 3: your first search

```bash
python3 bookfinder.py "python"
```

Notice three things:

1. Sources are queried **at the same time** (in parallel, using `ThreadPoolExecutor`).
2. If one source fails you see a `Warning [...]` on stderr, but the other results remain.
3. Duplicate books are merged: if Open Library and Google Books share an ISBN, you get one record listing both sources.

Try only two sources:

```bash
python3 bookfinder.py "python" --providers openlibrary,archive --limit 3
```

## Lesson 4: reading JSON output

JSON is ideal when another program consumes the data:

```bash
python3 bookfinder.py "python" --limit 2 --format json
```

You will see objects with fields such as:

```json
{
  "title": "Python for everybody",
  "authors": ["Ana Example"],
  "year": "2020",
  "isbn": "9788412345678",
  "sources": ["Open Library", "Google Books / Play"],
  "price": "24.99",
  "currency": "EUR",
  "url": "https://openlibrary.org/works/OL123W"
}
```

Use `--output results.json` to save it. For spreadsheets, use `--format csv`.

## Lesson 5: filtering and sorting

| Option | Meaning | Example |
| --- | --- | --- |
| `--limit` | Maximum per source | `--limit 3` |
| `--total` | Maximum final count | `--total 10` |
| `--sort` | Order: `relevance`, `year`, `title` | `--sort year` |
| `--timeout` | Seconds per request | `--timeout 30` |

Exercise: search 5 books per source for "science fiction", sort by year and save a CSV.

<details>
<summary>Solution</summary>

```bash
python3 bookfinder.py "science fiction" --limit 5 --sort year --format csv --output sci-fi.csv
```

</details>

## Lesson 6: inside the code

Open `bookfinder.py` and find these pieces:

- `fetch_json(url, timeout)`: downloads with a `User-Agent`, retries 429/5xx errors and raises `ProviderError` on failure.
- `search_openlibrary`, `search_archive`, `search_google`, `search_gutendex`: the adapters.
- `PROVIDERS`: the dictionary mapping option names to functions.
- `merge_books`: groups by ISBN (or title + author) and fills empty fields.
- `format_table`, `format_json`, `format_csv`: presentation.

`Book` is the **common model**. Thanks to it the rest of the program never needs to know where a book came from.

Tests live in `tests/test_bookfinder.py` and mock the network with `unittest.mock.patch`:

```bash
python3 -m unittest discover -s tests -v
```

## Lesson 7: add a source (exercise)

1. Write `search_mystore(query, limit, timeout)` returning a list of `Book`.
2. Register it as `PROVIDERS["mystore"] = search_mystore`.
3. Add a test with a fake response.
4. Run `python3 bookfinder.py "python" --providers mystore`.

In C# the process is the same: implement `IBookProvider` and register it in `BookSearchService.CreateDefault()`.

## Lesson 8: the .NET version on Windows

The .NET version uses asynchronous `HttpClient` and `System.Text.Json`. The aggregation logic is in `Services/BookSearchService.cs`.

```powershell
cd dotnet\BookFinder
dotnet build -c Release
dotnet run -c Release -- "python" --format json
```

Compare the output with the Python version: the same fields should appear.

## Lesson 9: the bidirectional mirror

The repository lives on GitHub and GitLab at the same time.

```text
 push to GitHub  --(GitHub Actions + SSH key)-->  GitLab
 push to GitLab  --(GitLab CI + SSH key)------->  GitHub
```

To avoid an infinite loop, each job compares the SHAs of both branches: if they already match, nothing is pushed. `scripts/verificar_mirror.sh` checks that both SHAs are equal.

## Glossary

| Term | Meaning |
| --- | --- |
| API | Interface to request data over HTTP |
| JSON | Text format for exchanging data |
| Provider / adapter | Translator from a source to the common model |
| ISBN | Unique identifier for a book |
| Deduplication | Merging records that describe the same book |
| Mirror | Synchronized copy of a repository |

## Final exercises

1. Add an adapter for a new public API.
2. Create a Markdown output format.
3. Make `--sort year` robust when the year is missing.
4. Set up a mirror with your own deploy keys and verify it.
