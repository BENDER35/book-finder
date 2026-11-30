#!/usr/bin/env python3
"""BookFinder - buscador de libros en fuentes públicas y tiendas online.

Uso rápido:
    python3 bookfinder.py "python" --providers openlibrary,archive,google --format table

El proyecto es 100 % stdlib (sin dependencias). Las fuentes que no requieren
credenciales son Open Library e Internet Archive. Google Books admite una clave
de API opcional mediante GOOGLE_BOOKS_API_KEY y Gutendex es opcional.
"""

from __future__ import annotations

import argparse
import csv
import io
import json
import os
import re
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
from concurrent.futures import ThreadPoolExecutor, as_completed
from dataclasses import asdict, dataclass, field
from typing import Any, Callable

USER_AGENT = "BookFinder/1.0 (+https://github.com/BENDER35/book-finder)"
DEFAULT_TIMEOUT = 15.0
DEFAULT_PROVIDERS = ("openlibrary", "archive", "google")


class ProviderError(RuntimeError):
    """Fallo controlado de una fuente (no detiene las demás)."""


@dataclass
class Book:
    title: str
    authors: list[str] = field(default_factory=list)
    year: str | None = None
    isbn: str | None = None
    publisher: str | None = None
    url: str = ""
    cover: str | None = None
    price: str | None = None
    currency: str | None = None
    language: str | None = None
    sources: list[str] = field(default_factory=list)
    score: float = 0.0

    def to_dict(self) -> dict[str, Any]:
        data = asdict(self)
        data["authors"] = [a for a in self.authors if a]
        return data


def fetch_json(url: str, timeout: float) -> dict[str, Any]:
    """Descarga JSON con User-Agent, reintentos y errores controlados."""
    last_error: Exception | None = None
    for attempt in range(3):
        request = urllib.request.Request(
            url,
            headers={"User-Agent": USER_AGENT, "Accept": "application/json"},
        )
        try:
            with urllib.request.urlopen(request, timeout=timeout) as response:
                return json.loads(response.read().decode("utf-8"))
        except urllib.error.HTTPError as exc:
            last_error = exc
            retryable = exc.code == 429 or 500 <= exc.code < 600
            host = urllib.parse.urlsplit(url).netloc
            if not retryable or attempt == 2:
                raise ProviderError(
                    f"HTTP {exc.code} en {host}"
                    + (" (¿cuota agotada? usa tu propia clave)" if exc.code == 429 else "")
                ) from exc
        except (urllib.error.URLError, TimeoutError, ValueError) as exc:
            last_error = exc
            if attempt == 2:
                raise ProviderError(
                    f"sin conexión con {urllib.parse.urlsplit(url).netloc}: {exc}"
                ) from exc
        time.sleep(0.5 * (2**attempt))
    raise ProviderError(f"error inesperado: {last_error}")


def _first(value: Any) -> str | None:
    """Devuelve el primer elemento de una lista o un valor escalar no vacío."""
    if isinstance(value, list):
        for item in value:
            result = _first(item)
            if result:
                return result
        return None
    if value is None:
        return None
    text = str(value).strip()
    return text or None


def _year(value: Any) -> str | None:
    text = _first(value)
    if not text:
        return None
    match = re.search(r"(?:1[5-9]\d{2}|20\d{2}|21\d{2})", text)
    return match.group(0) if match else None


# ---------------------------------------------------------------------------
# Proveedores. Firma común: (query, limit, timeout) -> list[Book]
# ---------------------------------------------------------------------------


def search_openlibrary(query: str, limit: int, timeout: float) -> list[Book]:
    params = urllib.parse.urlencode(
        {
            "q": query,
            "limit": limit,
            "fields": (
                "key,title,author_name,first_publish_year,isbn,publisher,"
                "cover_i,language,edition_count"
            ),
        }
    )
    data = fetch_json(f"https://openlibrary.org/search.json?{params}", timeout)
    books: list[Book] = []
    for index, doc in enumerate(data.get("docs", [])):
        key = str(doc.get("key") or "")
        cover_id = doc.get("cover_i")
        isbns = doc.get("isbn") or []
        books.append(
            Book(
                title=_first(doc.get("title")) or "Sin título",
                authors=[str(a) for a in (doc.get("author_name") or [])][:5],
                year=_year(doc.get("first_publish_year")),
                isbn=str(isbns[0]) if isbns else None,
                publisher=_first(doc.get("publisher")),
                url=f"https://openlibrary.org{key}" if key else "",
                cover=(
                    f"https://covers.openlibrary.org/b/id/{cover_id}-M.jpg"
                    if cover_id
                    else None
                ),
                language=_first(doc.get("language")),
                sources=["Open Library"],
                score=1.0 - index * 0.01,
            )
        )
    return books


def search_archive(query: str, limit: int, timeout: float) -> list[Book]:
    params = urllib.parse.urlencode(
        [
            ("q", f"(title:({query}) OR creator:({query})) AND mediatype:texts"),
            ("fl[]", "identifier"),
            ("fl[]", "title"),
            ("fl[]", "creator"),
            ("fl[]", "year"),
            ("fl[]", "date"),
            ("rows", limit),
            ("output", "json"),
        ]
    )
    data = fetch_json(f"https://archive.org/advancedsearch.php?{params}", timeout)
    books: list[Book] = []
    for index, doc in enumerate(data.get("response", {}).get("docs", [])):
        identifier = _first(doc.get("identifier"))
        if not identifier:
            continue
        books.append(
            Book(
                title=_first(doc.get("title")) or identifier,
                authors=[str(a) for a in (doc.get("creator") or [])][:5]
                if isinstance(doc.get("creator"), list)
                else ([str(doc["creator"])] if doc.get("creator") else []),
                year=_year(doc.get("year") or doc.get("date")),
                url=f"https://archive.org/details/{urllib.parse.quote(identifier, safe='')}",
                cover=f"https://archive.org/services/img/{urllib.parse.quote(identifier, safe='')}",
                sources=["Internet Archive"],
                score=0.95 - index * 0.01,
            )
        )
    return books


def search_google(query: str, limit: int, timeout: float) -> list[Book]:
    params: dict[str, Any] = {
        "q": query,
        "maxResults": min(limit, 40),
        "printType": "books",
    }
    key = os.environ.get("GOOGLE_BOOKS_API_KEY")
    if key:
        params["key"] = key
    data = fetch_json(
        "https://www.googleapis.com/books/v1/volumes?"
        + urllib.parse.urlencode(params),
        timeout,
    )
    books: list[Book] = []
    for index, item in enumerate(data.get("items", [])):
        info = item.get("volumeInfo") or {}
        sale = item.get("saleInfo") or {}
        list_price = sale.get("listPrice") or {}
        identifiers = info.get("industryIdentifiers") or []
        isbn = next(
            (
                str(i["identifier"])
                for i in identifiers
                if i.get("type") in ("ISBN_13", "ISBN_10")
            ),
            None,
        )
        cover = (info.get("imageLinks") or {}).get("thumbnail")
        books.append(
            Book(
                title=_first(info.get("title")) or "Sin título",
                authors=[str(a) for a in (info.get("authors") or [])][:5],
                year=_year(info.get("publishedDate")),
                isbn=isbn,
                publisher=_first(info.get("publisher")),
                url=_first(info.get("infoLink")) or _first(item.get("selfLink")) or "",
                cover=cover.replace("http://", "https://") if cover else None,
                price=_first(list_price.get("amount")),
                currency=_first(list_price.get("currencyCode")),
                language=_first(info.get("language")),
                sources=["Google Books / Play"],
                score=1.05 - index * 0.01,
            )
        )
    return books


def search_gutendex(query: str, limit: int, timeout: float) -> list[Book]:
    data = fetch_json(
        "https://gutendex.com/books?search=" + urllib.parse.quote(query), timeout
    )
    books: list[Book] = []
    for index, item in enumerate(data.get("results", [])[:limit]):
        books.append(
            Book(
                title=_first(item.get("title")) or "Sin título",
                authors=[
                    str(a.get("name") or "") for a in (item.get("authors") or [])
                ][:5],
                url=f"https://www.gutenberg.org/ebooks/{item.get('id')}",
                cover=_first(item.get("cover")),
                language=_first(item.get("languages")),
                sources=["Proyecto Gutenberg"],
                score=0.85 - index * 0.01,
            )
        )
    return books


PROVIDERS: dict[str, Callable[[str, int, float], list[Book]]] = {
    "openlibrary": search_openlibrary,
    "archive": search_archive,
    "google": search_google,
    "gutendex": search_gutendex,
}


# ---------------------------------------------------------------------------
# Agregación, deduplicación y presentación
# ---------------------------------------------------------------------------


def _dedup_key(book: Book) -> tuple[str, ...]:
    if book.isbn:
        return ("isbn", re.sub(r"\D", "", book.isbn))
    title = re.sub(r"[^\w\s]", "", book.title.casefold()).strip()
    author = re.sub(r"[^\w\s]", "", (book.authors[0] if book.authors else "").casefold())
    return ("title", title, author)


def merge_books(books: list[Book]) -> list[Book]:
    merged: dict[tuple[str, ...], Book] = {}
    for book in books:
        key = _dedup_key(book)
        if key not in merged:
            merged[key] = book
            continue
        existing = merged[key]
        for source in book.sources:
            if source not in existing.sources:
                existing.sources.append(source)
        for attr in ("year", "isbn", "publisher", "url", "cover", "price", "currency", "language"):
            if not getattr(existing, attr) and getattr(book, attr):
                setattr(existing, attr, getattr(book, attr))
        if not existing.authors and book.authors:
            existing.authors = book.authors
        existing.score = max(existing.score, book.score)
    return list(merged.values())


def search_all(
    query: str,
    provider_names: list[str],
    per_provider: int,
    timeout: float,
) -> tuple[list[Book], list[str]]:
    books: list[Book] = []
    warnings: list[str] = []
    with ThreadPoolExecutor(max_workers=max(1, len(provider_names))) as pool:
        futures = {
            pool.submit(PROVIDERS[name], query, per_provider, timeout): name
            for name in provider_names
        }
        for future in as_completed(futures):
            name = futures[future]
            try:
                books.extend(future.result())
            except ProviderError as exc:
                warnings.append(f"{name}: {exc}")
            except Exception as exc:  # noqa: BLE001 - una fuente nunca rompe el resto
                warnings.append(f"{name}: error inesperado ({exc})")
    return merge_books(books), warnings


def sort_books(books: list[Book], mode: str) -> list[Book]:
    if mode == "year":
        return sorted(books, key=lambda b: (b.year or "", b.title.casefold()), reverse=True)
    if mode == "title":
        return sorted(books, key=lambda b: b.title.casefold())
    return sorted(books, key=lambda b: (-b.score, b.title.casefold()))


def _trunc(text: str, width: int) -> str:
    return text if len(text) <= width else text[: width - 1] + "…"


def format_table(books: list[Book]) -> str:
    if not books:
        return "Sin resultados. Prueba otra búsqueda o activa más proveedores."
    rows = [
        (
            str(i),
            _trunc(b.title, 38),
            _trunc(", ".join(b.authors) or "—", 24),
            b.year or "—",
            _trunc(", ".join(b.sources), 26),
            (f"{b.price} {b.currency or ''}".strip() if b.price else "—"),
        )
        for i, b in enumerate(books, 1)
    ]
    headers = ("#", "TÍTULO", "AUTOR(ES)", "AÑO", "FUENTE(S)", "PRECIO")
    widths = [max(len(headers[i]), *(len(r[i]) for r in rows)) for i in range(6)]
    line = "  ".join(headers[i].ljust(widths[i]) for i in range(6))
    separator = "  ".join("-" * w for w in widths)
    body = ["  ".join(row[i].ljust(widths[i]) for i in range(6)) for row in rows]
    return "\n".join([line, separator, *body])


def format_json(books: list[Book]) -> str:
    return json.dumps([b.to_dict() for b in books], ensure_ascii=False, indent=2)


def format_csv(books: list[Book]) -> str:
    output = io.StringIO()
    writer = csv.writer(output)
    writer.writerow(
        ["title", "authors", "year", "isbn", "publisher", "sources", "price", "currency", "url", "cover"]
    )
    for book in books:
        writer.writerow(
            [
                book.title,
                "; ".join(book.authors),
                book.year or "",
                book.isbn or "",
                book.publisher or "",
                "; ".join(book.sources),
                book.price or "",
                book.currency or "",
                book.url,
                book.cover or "",
            ]
        )
    return output.getvalue()


FORMATTERS = {"table": format_table, "json": format_json, "csv": format_csv}


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        prog="bookfinder.py",
        description="Busca libros en fuentes públicas y tiendas online (agregador).",
        epilog=(
            "Ejemplo: python3 bookfinder.py 'inteligencia artificial' "
            "--providers openlibrary,archive --limit 5 --format json"
        ),
    )
    parser.add_argument("query", nargs="*", help="términos de búsqueda")
    parser.add_argument(
        "--providers",
        default=",".join(DEFAULT_PROVIDERS),
        help="fuentes separadas por comas (por defecto: %(default)s)",
    )
    parser.add_argument("--limit", type=int, default=10, help="resultados por fuente (10)")
    parser.add_argument("--total", type=int, default=50, help="resultados finales (50)")
    parser.add_argument(
        "--format", choices=sorted(FORMATTERS), default="table", help="formato de salida"
    )
    parser.add_argument("--output", help="escribe la salida en un fichero UTF-8")
    parser.add_argument("--timeout", type=float, default=DEFAULT_TIMEOUT, help="segundos por petición")
    parser.add_argument(
        "--sort", choices=("relevance", "year", "title"), default="relevance", help="orden"
    )
    parser.add_argument("--list-providers", action="store_true", help="lista las fuentes disponibles")
    return parser


def main(argv: list[str] | None = None) -> int:
    parser = build_parser()
    args = parser.parse_args(argv)
    if args.list_providers:
        print("Fuentes disponibles:")
        for name, description in (
            ("openlibrary", "Open Library - catálogo abierto (sin clave)"),
            ("archive", "Internet Archive - libros digitalizados (sin clave)"),
            ("google", "Google Books / Play - clave opcional GOOGLE_BOOKS_API_KEY"),
            ("gutendex", "Proyecto Gutenberg - libros de dominio público (opcional)"),
        ):
            print(f"  {name:<12} {description}")
        return 0
    if not args.query:
        parser.error("indica los términos de búsqueda (o usa --list-providers)")
    if args.limit < 1 or args.total < 1:
        parser.error("--limit y --total deben ser >= 1")
    names = [n.strip().lower() for n in args.providers.split(",") if n.strip()]
    unknown = [n for n in names if n not in PROVIDERS]
    if unknown:
        parser.error(f"proveedores desconocidos: {', '.join(unknown)}")

    books, warnings = search_all(" ".join(args.query), names, args.limit, args.timeout)
    books = sort_books(books, args.sort)[: args.total]
    output = FORMATTERS[args.format](books)
    if args.output:
        with open(args.output, "w", encoding="utf-8") as handle:
            handle.write(output + ("\n" if not output.endswith("\n") else ""))
        print(f"Guardado en {args.output}", file=sys.stderr)
    else:
        print(output)
    for warning in warnings:
        print(f"Aviso [{warning}]", file=sys.stderr)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
