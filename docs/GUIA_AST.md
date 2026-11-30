# Guía didáctica: cómo funciona BookFinder (asturianu / bable)

Esta guía enséñate pasu a pasu qué fai esti buscador de llibros, cómo usalu y cómo amplialu. Pensada pa xente que ta entamando con Python, APIs y Git.

## Lleición 1: qué ye una API

Una **API** ye una puerta pola qu'un programa pide datos a otru programa usando HTTP. Cuando escribes `python3 bookfinder.py "python"`, el script visita URLs asina:

```text
https://openlibrary.org/search.json?q=python&limit=5
```

El sirvidor devuelve un documentu **JSON** (testu estructuráu). El script conviértilu en datos de Python y saca'l títulu, l'autor, l'añu, el ISBN y la portada.

Cada llibrería online tien el so formatu. Por eso hai un **adaptador** (provider) por fonte: traduz la respuesta d'esa fonte a un oxetu `Book` común.

> Importante: non toes les tiendes dexen consultes públiques. Amazon, Barnes & Noble o Casa del Libro piden credenciales d'afiliáu o un contratu. BookFinder usa fontes abiertes y dexa la puerta abierta pa añadir tiendes con API de pagu.

## Lleición 2: preparar l'ambiente

Necesites Python 3.9 o posterior y Git. Nun fai falta instalar paquetes con `pip`.

```bash
python3 --version
git clone https://github.com/BENDER35/book-finder.git
cd book-finder
python3 bookfinder.py --list-providers
```

La última orde tien que mostrar cuatro fontes: `openlibrary`, `archive`, `google` y `gutendex`.

## Lleición 3: la to primer busca

```bash
python3 bookfinder.py "python"
```

Mira tres coses:

1. Les fontes consúltense **al empar** (en paralelu, con `ThreadPoolExecutor`).
2. Si una fonte falla, ves un `Aviso [...]` pero los demás resultaos siguen apaeciendo.
3. Los llibros repitíos xúntense: si Open Library y Google Books tienen el mesmu ISBN, queda una sola ficha coles dos fontes.

Prueba con dos fontes namás:

```bash
python3 bookfinder.py "python" --providers openlibrary,archive --limit 3
```

## Lleición 4: lleer la salida JSON

El formatu JSON va bien pa usar los datos dende otru programa:

```bash
python3 bookfinder.py "python" --limit 2 --format json
```

Ves oxetos con campos asina:

```json
{
  "title": "Python para todos",
  "authors": ["Ana Ejemplo"],
  "year": "2020",
  "isbn": "9788412345678",
  "sources": ["Open Library", "Google Books / Play"],
  "price": "24.99",
  "currency": "EUR",
  "url": "https://openlibrary.org/works/OL123W"
}
```

Guarda'l resultáu con `--output resultaos.json`. Pa fueyes de cálculu, usa `--format csv`.

## Lleición 5: filtrar y ordenar

| Opción | Qué fai | Exemplu |
| --- | --- | --- |
| `--limit` | Máximu per fonte | `--limit 3` |
| `--total` | Máximu final | `--total 10` |
| `--sort` | Orde: `relevance`, `year`, `title` | `--sort year` |
| `--timeout` | Segundos d'espera por petición | `--timeout 30` |

Exerciciu: busca 5 llibros per fonte de "ciencia ficción", ordénalos per añu y guarda un CSV.

<details>
<summary>Solución</summary>

```bash
python3 bookfinder.py "ciencia ficcion" --limit 5 --sort year --format csv --output ciencia-ficcion.csv
```

</details>

## Lleición 6: dientro del códigu

Abre `bookfinder.py` y atopa estes pieces:

- `fetch_json(url, timeout)`: descarga con `User-Agent`, torna a intentar errores 429/5xx y llanza `ProviderError` si falla.
- `search_openlibrary`, `search_archive`, `search_google`, `search_gutendex`: los adaptadores.
- `PROVIDERS`: el diccionariu que xune los nomes de les opciones coles funciones.
- `merge_books`: agrupa por ISBN (o por títulu + autor) y rellena los campos vacíos.
- `format_table`, `format_json`, `format_csv`: la presentación.

La clase `Book` ye'l **modelu común**. Gracies a ella, el restu del programa nun precisa saber de qué fonte vien cada llibro.

Les pruebes tán en `tests/test_bookfinder.py` y asemeyen la rede con `unittest.mock.patch`:

```bash
python3 -m unittest discover -s tests -v
```

## Lleición 7: añadir una fonte (exerciciu)

1. Escribe `search_mitienda(query, limit, timeout)` que devuelva una llista de `Book`.
2. Regístrala en `PROVIDERS["mitienda"] = search_mitienda`.
3. Añade una prueba con una respuesta falsa.
4. Executa `python3 bookfinder.py "python" --providers mitienda`.

En C# el procesu ye'l mesmu: implementa `IBookProvider` y regístralu en `BookSearchService.CreateDefault()`.

## Lleición 8: la versión .NET en Windows

La versión .NET usa `HttpClient` (asíncronu) y `System.Text.Json`. La lóxica d'axuntar resultaos ta en `Services/BookSearchService.cs`.

```powershell
cd dotnet\BookFinder
dotnet build -c Release
dotnet run -c Release -- "python" --format json
```

Compara la salida cola versión Python: tienen d'apaecer los mesmos campos.

## Lleición 9: l'espeyu bidireccional

El repositoriu ta en GitHub y GitLab al empar.

```text
 push en GitHub  --(GitHub Actions + clave SSH)-->  GitLab
 push en GitLab  --(GitLab CI + clave SSH)------->  GitHub
```

Pa nun facer un bucle infinitu, cada trabaju compara los SHA de dambes rames: si yá coinciden, nun empuxa nada. `scripts/verificar_mirror.sh` comprueba que los dos SHA son iguales.

## Glosariu

| Términu | Significáu |
| --- | --- |
| API | Interfaz pa pedir datos per HTTP |
| JSON | Format de testu pa intercambiar datos |
| Provider / adaptador | Traductor d'una fonte al modelu común |
| ISBN | Identificador únicu d'un llibro |
| Deduplicación | Xuntar fichas que representen el mesmu llibro |
| Espeyu (mirror) | Copia sincronizada d'un repositoriu |

## Exercicios finales

1. Añade un adaptador pa una API pública nueva.
2. Crea un formatu de salida Markdown.
3. Fai que `--sort year` funcione bien cuando falte l'añu.
4. Configura un espeyu coles tos claves de despliegue y compruébalu.
