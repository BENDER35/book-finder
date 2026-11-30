"""Pruebas unitarias sin red: simulan las respuestas de las APIs."""

import importlib.util
import pathlib
import unittest
from unittest.mock import patch

ROOT = pathlib.Path(__file__).resolve().parents[1]
spec = importlib.util.spec_from_file_location("bookfinder", ROOT / "bookfinder.py")
bookfinder = importlib.util.module_from_spec(spec)
spec.loader.exec_module(bookfinder)

OPENLIBRARY_SAMPLE = {
    "docs": [
        {
            "key": "/works/OL123W",
            "title": "Python para todos",
            "author_name": ["Ana Ejemplo"],
            "first_publish_year": 2020,
            "isbn": ["9788412345678"],
            "publisher": ["Editorial Uno"],
            "cover_i": 12345,
            "language": ["spa"],
        }
    ]
}

GOOGLE_SAMPLE = {
    "items": [
        {
            "volumeInfo": {
                "title": "Python para todos",
                "authors": ["Ana Ejemplo"],
                "publishedDate": "2020-05-01",
                "industryIdentifiers": [{"type": "ISBN_13", "identifier": "9788412345678"}],
                "publisher": "Editorial Dos",
                "imageLinks": {"thumbnail": "http://books.google.com/img?id=1"},
                "infoLink": "https://play.google.com/store/books/details?id=1",
                "language": "es",
            },
            "saleInfo": {"listPrice": {"amount": "24.99", "currencyCode": "EUR"}},
        }
    ]
}

ARCHIVE_SAMPLE = {
    "response": {
        "docs": [
            {
                "identifier": "python_intro_2021",
                "title": "Introducción a Python",
                "creator": ["Carlos Prueba"],
                "year": "2021",
            }
        ]
    }
}


class ProviderTests(unittest.TestCase):
    @patch.object(bookfinder, "fetch_json", return_value=OPENLIBRARY_SAMPLE)
    def test_openlibrary(self, _mock):
        books = bookfinder.search_openlibrary("python", 5, 1)
        self.assertEqual(books[0].title, "Python para todos")
        self.assertEqual(books[0].year, "2020")
        self.assertEqual(books[0].isbn, "9788412345678")
        self.assertTrue(books[0].cover.startswith("https://covers.openlibrary.org/"))

    @patch.object(bookfinder, "fetch_json", return_value=GOOGLE_SAMPLE)
    def test_google(self, _mock):
        books = bookfinder.search_google("python", 5, 1)
        self.assertEqual(books[0].price, "24.99")
        self.assertEqual(books[0].currency, "EUR")
        self.assertTrue(books[0].cover.startswith("https://"))

    @patch.object(bookfinder, "fetch_json", return_value=ARCHIVE_SAMPLE)
    def test_archive(self, _mock):
        books = bookfinder.search_archive("python", 5, 1)
        self.assertEqual(books[0].year, "2021")
        self.assertIn("archive.org/details/python_intro_2021", books[0].url)


class AggregationTests(unittest.TestCase):
    def test_dedup_merges_sources_and_keeps_price(self):
        first = bookfinder.Book("Python", ["A"], isbn="9788412345678", sources=["Open Library"], score=1.0)
        second = bookfinder.Book(
            "Python", ["A"], isbn="978-84-1234567-8", price="10", currency="EUR",
            sources=["Google Books"], score=1.1,
        )
        merged = bookfinder.merge_books([first, second])
        self.assertEqual(len(merged), 1)
        self.assertEqual(len(merged[0].sources), 2)
        self.assertEqual(merged[0].price, "10")

    @patch.object(bookfinder, "fetch_json", side_effect=bookfinder.ProviderError("HTTP 429"))
    def test_failed_provider_does_not_stop_others(self, _mock):
        books, warnings = bookfinder.search_all("python", ["google", "openlibrary"], 5, 1)
        self.assertEqual(books, [])
        self.assertEqual(len(warnings), 2)

    def test_formatters(self):
        book = bookfinder.Book("Libro", ["Autor"], year="2020", sources=["Open Library"])
        self.assertIn("Libro", bookfinder.format_table([book]))
        self.assertIn('"title": "Libro"', bookfinder.format_json([book]))
        self.assertIn("title,authors", bookfinder.format_csv([book]))


if __name__ == "__main__":
    unittest.main()
