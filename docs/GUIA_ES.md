# Guía didáctica: cómo funciona BookFinder

Aprende paso a paso qué hace el buscador, cómo usarlo y cómo ampliarlo. Dirigida a personas que están empezando con Python, APIs y Git.

## Lección 1: qué es una API

Una **API** es una puerta a través de la que un programa pide datos a otro programa usando HTTP. Cuando escribes `python3 bookfinder.py "python"`, el script visita URLs como:

```text
https://openlibrary.org/search.json?q=python&limit=5
```

El servidor devuelve un documento **JSON** (texto estructurado). El script lo convierte en datos de Python y extrae título, autor, año, ISBN y portada.

Cada librería online tiene su propio formato. Por eso existe un **adaptador** (provider) por fuente: traduce la respuesta de esa fuente a un objeto `Book` común.

> Importante: no todas las tiendas permiten consultas públicas. Amazon o Casa del Libro requieren credenciales de afiliado o contrato. BookFinder usa fuentes abiertas y deja la puerta abierta para añadir tiendas con API de pago.

## Lección 2: preparar el entorno

Necesitas Python 3.9+ y Git. No hay que instalar paquetes con `pip`.

```bash
python3 --version
git clone https://github.com/BENDER35/book-finder.git
cd book-finder
python3 bookfinder.py --list-providers
```

La última orden debe mostrar cuatro fuentes: `openlibrary`, `archive`, `google` y `gutendex`.

## Lección 3: tu primera búsqueda

```bash
python3 bookfinder.py "python"
```

Observa tres cosas:

1. Se consultan varias fuentes **a la vez** (en paralelo, con `ThreadPoolExecutor`).
2. Si una falla, ves un `Aviso [...]` pero el resto de resultados aparecen.
3. Los libros duplicados se fusionan: si Open Library y Google Books tienen el mismo ISBN, se queda una sola ficha con las dos fuentes.

Prueba solo dos fuentes:

```bash
python3 bookfinder.py "python" --providers openlibrary,archive --limit 3
```

## Lección 4: leer la salida JSON

El formato JSON es ideal para usar los datos desde otro programa:

```bash
python3 bookfinder.py "python" --limit 2 --format json
```

Verás una lista de objetos con campos como:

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

Guarda el resultado en un fichero con `--output resultados.json`. Para CSV, usa `--format csv`; las hojas de cálculo lo abren directamente.

## Lección 5: filtrar y ordenar

| Opción | Qué hace | Ejemplo |
| --- | --- | --- |
| `--limit` | Máximo por fuente | `--limit 3` |
| `--total` | Máximo final | `--total 10` |
| `--sort` | Orden: `relevance`, `year`, `title` | `--sort year` |
| `--timeout` | Segundos de espera por petición | `--timeout 30` |

Ejercicio: busca 5 libros por fuente de "ciencia ficción", ordénalos por año y guarda un CSV.

<details>
<summary>Solución</summary>

```bash
python3 bookfinder.py "ciencia ficcion" --limit 5 --sort year --format csv --output sci-fi.csv
```

</details>

## Lección 6: por dentro del código

Abre `bookfinder.py` y localiza estas piezas:

- `fetch_json(url, timeout)`: descarga con `User-Agent`, reintenta errores 429/5xx y lanza `ProviderError` si falla.
- `search_openlibrary`, `search_archive`, `search_google`, `search_gutendex`: los adaptadores.
- `PROVIDERS`: el diccionario que conecta el nombre de la opción con la función.
- `merge_books`: agrupa por ISBN (o por título + autor) y rellena campos vacíos.
- `format_table`, `format_json`, `format_csv`: la presentación.

La clase `Book` es el **modelo común**. Gracias a ella, el resto del programa no necesita saber de qué fuente viene cada libro.

Las pruebas están en `tests/test_bookfinder.py` y suplantan la red con `unittest.mock.patch`:

```bash
python3 -m unittest discover -s tests -v
```

## Lección 7: añadir una fuente (ejercicio)

1. Crea `search_mitienda(query, limit, timeout)` que devuelva una lista de `Book`.
2. Regístrala en `PROVIDERS["mitienda"] = search_mitienda`.
3. Añade una prueba con una respuesta falsa.
4. Ejecuta `python3 bookfinder.py "python" --providers mitienda`.

En C# el procedimiento es equivalente: implementa `IBookProvider` y regístralo en `BookSearchService.CreateDefault()`.

## Lección 8: la versión .NET en Windows

La versión .NET usa `HttpClient` (asíncrono) y `System.Text.Json`. La lógica de agregación está en `Services/BookSearchService.cs`.

```powershell
cd dotnet\BookFinder
dotnet build -c Release
dotnet run -c Release -- "python" --format json
```

Compara la salida con la versión Python: deben aparecer los mismos campos.

## Lección 9: el espejo bidireccional

El repositorio vive en GitHub y GitLab a la vez.

```text
 push en GitHub  --(GitHub Actions + clave SSH)-->  GitLab
 push en GitLab  --(GitLab CI + clave SSH)------->  GitHub
```

Para no crear un bucle infinito, cada trabajo compara los SHA de ambas ramas: si ya coinciden, no empuja. `scripts/verificar_mirror.sh` comprueba que los dos SHA son iguales.

## Glosario

| Término | Significado |
| --- | --- |
| API | Interfaz para pedir datos por HTTP |
| JSON | Formato de texto para intercambiar datos |
| Provider / adaptador | Traductor de una fuente al modelo común |
| ISBN | Identificador único de un libro |
| Deduplicación | Fusionar fichas que representan el mismo libro |
| Espejo (mirror) | Copia sincronizada de un repositorio |

## Ejercicios finales

1. Añade un adaptador para una API pública nueva.
2. Crea un formato de salida Markdown.
3. Haz que `--sort year` ordene de forma fiable cuando falte el año.
4. Configura un espejo con tus propias claves de despliegue y verifícalo.
