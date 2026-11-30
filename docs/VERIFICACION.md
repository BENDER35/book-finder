# Verificación del espejo

Este fichero se creó directamente en GitLab para comprobar la sincronización inversa hacia GitHub.

- Fecha: 2026-11-30
- Dirección probada: GitLab -> GitHub
- Método: GitLab CI con clave de despliegue y comparación de SHA (anti-bucle).

Tras el pipeline, ambos repositorios deben apuntar al mismo commit.
