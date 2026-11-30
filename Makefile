.PHONY: help test run build package mirror-check

help:
	@echo "make test          Pruebas Python (sin red)"
	@echo "make run Q=python  Búsqueda rápida"
	@echo "make build         Compila la versión .NET"
	@echo "make package       Genera release/book-finder-1.0.0.zip"
	@echo "make mirror-check  Compara GitHub y GitLab"

test:
	python3 -m unittest discover -s tests -v

Q ?= python
run:
	python3 bookfinder.py "$(Q)" --limit 5

build:
	dotnet build dotnet/BookFinder/BookFinder.csproj -c Release

package:
	bash scripts/empaquetar.sh 1.0.0

mirror-check:
	bash scripts/verificar_mirror.sh
