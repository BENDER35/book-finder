# Mirror Status
- GitHub: https://github.com/BENDER35/busqueda_libros_5000
- GitLab: https://gitlab.com/BENDER_5000/busqueda_libros_5000

This project is mirrored between GitHub and GitLab for backup and accessibility.


[![Mirror](https://img.shields.io/badge/mirror-GitHub%20%2F%20GitLab-blue)](https://gitlab.com/BENDER_5000/book-finder)
[![License: MIT](https://img.shields.io/badge/license-MIT-green.svg)](LICENSE)

Agregador de libros con **dos implementaciones**: un script Python (solo biblioteca estándar) y una aplicación **.NET 10** para Windows/Linux/macOS. Consulta varias fuentes en paralelo, normaliza los resultados, elimina duplicados y los muestra en tabla, JSON o CSV.

> **Sobre "todas las tiendas"**: no existe una API pública única que cubra a *todas* las librerías online (Amazon, Barnes & Noble, Casa del Libro, etc. no ofrecen consulta pública sin contrato y credenciales). Este proyecto cubre **todas las fuentes con API pública accesible** e incluye adaptadores preparados para añadir cualquier tienda en cuanto tengas credenciales. La lista es extensible; ver [«Añadir una fuente»](#añadir-una-fuente).

## Fuentes incluidas

| Proveedor | Qué aporta | Clave | Por defecto |
| --- | --- | --- | --- |
| `openlibrary` | Catálogo abierto de Open Library, portadas, ISBN, año | No | Sí |
| `archive` | Internet Archive, libros digitalizados | No | Sí |
| `google` | Google Books / Play Books, **precio** y moneda | Opcional (`GOOGLE_BOOKS_API_KEY`) | Sí |
| `gutendex` | Proyecto Gutenberg, dominio público | No | No (opcional) |

Si una fuente falla (por ejemplo, cuota agotada en Google Books), se muestra un aviso por `stderr` y las demás siguen funcionando.

## Inicio rápido (Python)

Requiere Python 3.9 o superior, sin dependencias externas.

```bash
python3 bookfinder.py "inteligencia artificial" --limit 5
python3 bookfinder.py "python" --providers openlibrary,archive --format json
python3 bookfinder.py "novela negra" --sort year --total 20 --output resultados.csv
python3 bookfinder.py --list-providers
```

Opciones principales: `--providers`, `--limit` (por fuente), `--total`, `--format table|json|csv`, `--sort relevance|year|title`, `--output`, `--timeout`, `--list-providers`.

Clave opcional de Google Books:

```bash
export GOOGLE_BOOKS_API_KEY="tu-clave-de-google-cloud"   # Windows: setx GOOGLE_BOOKS_API_KEY "tu-clave"
```

## Inicio rápido (.NET / Windows)

Requiere [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
cd dotnet\BookFinder
dotnet build -c Release
dotnet run -c Release -- "python" --limit 5
dotnet run -c Release -- "python" --providers openlibrary,archive --format json
.\bin\Release\net10.0\bookfinder.exe --list-providers
```

Los parámetros son los mismos que en la versión Python. Para publicar un ejecutable autocontenido:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -o publish
```

## Estructura

```text
bookfinder.py                    Implementación Python (stdlib)
tests/test_bookfinder.py         Pruebas unitarias sin red
dotnet/BookFinder/               Implementación .NET 10
  Models/Book.cs
  Providers/*.cs                 Adaptadores de fuentes
  Services/JsonHttp.cs           HTTP + reintentos
  Services/BookSearchService.cs  Paralelismo, deduplicación, orden
  Cli/CommandLine.cs             CLI y formatos de salida
docs/GUIA_ES.md                  Guía didáctica en español
docs/GUIDE_EN.md                 Guía didáctica en inglés
docs/GUIA_AST.md                 Guía didáctica en asturianu (bable)
.github/workflows/mirror.yml     GitHub -> GitLab
.gitlab-ci.yml                   GitLab -> GitHub
scripts/verificar_mirror.sh      Comprobación bidireccional
scripts/empaquetar.sh            Genera el ZIP de release
```

## Añadir una fuente

**Python**: escribe una función `search_mitienda(query, limit, timeout) -> list[Book]` en `bookfinder.py` y regístrala en el diccionario `PROVIDERS`.

**C#**: implementa `IBookProvider` en `dotnet/BookFinder/Providers/` y añade la instancia al diccionario de `BookSearchService.CreateDefault()`.

En ambos casos la fuente nueva se beneficia automáticamente de ejecución paralela, deduplicación y formatos de salida.

## Pruebas

```bash
python3 -m unittest discover -s tests -v
dotnet build dotnet/BookFinder/BookFinder.csproj -c Release
```

## Espejo bidireccional GitHub ↔ GitLab

- GitHub → GitLab: `.github/workflows/mirror.yml` (usa la clave SSH privada del secreto `GITLAB_SSH_KEY`).
- GitLab → GitHub: `.gitlab-ci.yml` (usa la clave SSH privada de la variable enmascarada `GITHUB_SSH_KEY`).
- Ambas direcciones usan **claves de despliegue con permiso de escritura**, limitadas a este repositorio.
- **Anti-bucles**: antes de hacer `push` se compara el SHA local con el SHA remoto; si son iguales, no se empuja nada. Así un cambio llega una sola vez en cada dirección.
- Comprobación manual: `./scripts/verificar_mirror.sh` (necesita `gh` y `glab` autenticados).

Repositorios: [GitHub](https://github.com/BENDER35/book-finder) · [GitLab](https://gitlab.com/BENDER_5000/book-finder)

## Release

Cada versión publica un ZIP con el código fuente (sin `.git`) en las dos plataformas. La v1.0.0 está disponible en la pestaña *Releases* de ambos repositorios.

## Licencia

MIT — ver [LICENSE](LICENSE).


## Uso en Windows

- **WSL2 (recomendado):** `wsl --install`, después abre Ubuntu y ejecuta los scripts `.sh` como en Linux.
- **PowerShell nativo:** los scripts de espejo tienen versión `.ps1` en `scripts/`:

```powershell
$env:GITLAB_TOKEN = "tu-token-de-gitlab"
.\scripts\mirror-to-gitlab.ps1
$env:GH_TOKEN = "tu-token-de-github"
.\scripts\mirror-to-github.ps1
```

- Si el script principal solo existe en Bash, ejecútalo desde WSL o Git Bash.


## Uso en Android

- **Termux (recomendado):** instala Termux desde F-Droid y ejecuta `pkg update && pkg install git openssh`; después clona el repositorio con `git clone <url>`.
- **Scripts de espejo para Termux:** están en `scripts/` con el sufijo `.termux.sh`:

```bash
export GITLAB_TOKEN="tu-token-de-gitlab"
./scripts/mirror-to-gitlab.termux.sh
export GH_TOKEN="tu-token-de-github"
./scripts/mirror-to-github.termux.sh
```

- Los scripts `.sh` originales también funcionan en Termux. Si alguna herramienta requiere escritorio, usa `proot-distro install ubuntu`.


## Versión Windows (.NET)

El espejo también está implementado en C#/.NET 10 en `dotnet/MirrorNet`:

```powershell
cd dotnet\MirrorNet
dotnet publish -c Release -r win-x64 --self-contained false
$env:GITLAB_TOKEN = "tu-token-de-gitlab"
.\bin\Release\net10.0\win-x64\publish\MirrorNet.exe --to=gitlab
$env:GH_TOKEN = "tu-token-de-github"
.\bin\Release\net10.0\win-x64\publish\MirrorNet.exe --to=github
```

Los repositorios de destino ya vienen configurados en `mirror.json`; también puedes indicarlos con `--repo=owner/name.git`.

<!-- PLATAFORMAS:INICIO -->
## Plataformas: Windows · Android (APK) · Termux y espejo GitHub <-> GitLab

| Plataforma | Versión en este repo | Uso |
|---|---|---|
| Linux | Programa principal del repo (`bookfinder.py`) | Ejecuta el programa como indica el README principal |
| Windows | `windows/book-finder.cmd` / `windows/book-finder.ps1`, o el proyecto .NET: `dotnet/BookFinder/BookFinder.csproj` | `powershell -ExecutionPolicy Bypass -File windows\book-finder.ps1 --list` · `windows\book-finder.cmd` |
| Android (APK) | `android/book-finder.apk` (WebView + puente a Termux) | Instala el APK y pulsa «Ejecutar en Termux» (requiere Termux de F-Droid) |
| Termux | `termux/book-finder.sh` | `bash termux/book-finder.sh --install` · `bash termux/book-finder.sh --list` · `bash termux/book-finder.sh --run 1` |

- **Espejo bidireccional automático:** GitHub: https://github.com/BENDER35/book-finder · GitLab: https://gitlab.com/BENDER_5000/book-finder
- GitLab → GitHub: *push mirror* nativo de GitLab (Settings → Repository → Mirroring) + respaldo `mirror-pull-gitlab.yml`.
- GitHub → GitLab: workflow `mirror-to-gitlab.yml` + `scripts/mirror.sh --to gitlab` (sin `--force`; si diverge, avisa).
- Verificar sin escribir: `bash scripts/mirror.sh --to gitlab --verify` y `bash scripts/mirror.sh --to github --verify`.
- Detalle completo y comandos de compilación: [`PLATAFORMAS.md`](PLATAFORMAS.md).
<!-- PLATAFORMAS:FIN -->

---

## Versión para Linux de bajos recursos / equipos antiguos (release aparte)

Se publica una release separada **`v2026.12.20-lowres`** pensada para equipos con pocos recursos o hardware antiguo.

### Artefactos (según el proyecto)
- `*-linux-portable.zip` / `.tar.gz`: paquete portable para Linux (scripts/JAR/binarios incluidos cuando aplica).
- `*_all.deb` / `*_amd64.deb`: paquete Debian/Ubuntu.
- `*-windows-x64.zip`: ejecutable/paquete para Windows x64 (cuando aplica).
- `*-linux-x64.zip`, `*-linux-arm64.zip`, `*-linux-armhf.zip`: binarios Linux (cuando aplica).
- `*.jar`: ejecutable Java (requiere JRE 8+), opción ligera para equipos antiguos.

### Recomendaciones para equipos antiguos / bajos recursos
- Preferir el binario/script/ JAR más simple (menor RAM/CPU).
- En Linux usar `.deb` o el paquete portable `.tar.gz`.
- Evitar modos con historial completo o ejecución paralela masiva; usar opciones de límite cuando existan.
- No requiere GPU ni servicios en segundo plano.
