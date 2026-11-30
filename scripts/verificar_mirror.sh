#!/usr/bin/env bash
# Comprueba que GitHub y GitLab apuntan al mismo commit en la rama indicada.
# Requiere: gh y glab autenticados, curl/jq.
set -euo pipefail

GH_REPO="${GH_REPO:-BENDER35/book-finder}"
GL_REPO="${GL_REPO:-BENDER_5000/book-finder}"
BRANCH="${BRANCH:-main}"

GH_ENCODED=$(printf '%s' "$GH_REPO" | sed 's|/|%2F|g')
GL_ENCODED=$(printf '%s' "$GL_REPO" | sed 's|/|%2F|g')

GH_SHA=$(gh api "repos/$GH_ENCODED/commits/$BRANCH" --jq '.sha')
GL_SHA=$(glab api "projects/$GL_ENCODED/repository/commits?ref_name=$BRANCH&per_page=1" | jq -r '.[0].id')

echo "GitHub : $GH_SHA"
echo "GitLab : $GL_SHA"

if [ "$GH_SHA" = "$GL_SHA" ]; then
  echo "OK: espejo bidireccional sincronizado en '$BRANCH'."
  exit 0
fi

echo "ERROR: los repositorios están desincronizados. Revisa los pipelines de espejo."
exit 1
