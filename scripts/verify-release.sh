#!/usr/bin/env bash
# Verificador obrigatório de Release do Nuvra Dock.
# Garante que TODA release publicada no GitHub contenha todos os pacotes e versões
# suportados pelo UpdateService.cs, para nenhuma plataforma ficar para trás.
set -euo pipefail

REPO="${1:-GermanoRoberto/phonedesk}"
CSPROJ="agent/NuvraDock.Agent/NuvraDock.Agent.csproj"
VER="${2:-$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$CSPROJ" | head -n1 | tr -d '[:space:]')}"

if [[ -z "$VER" ]]; then
  echo "ERRO: Não foi possível ler <Version> de $CSPROJ" >&2
  exit 1
fi

REQUIRED_ASSETS=(
  "NuvraDock-${VER}.apk"
  "NuvraDockAgent-${VER}-win-x64.zip"
  "NuvraDockAgent-${VER}-osx-x64.tar.gz"
  "NuvraDockAgent-${VER}-osx-arm64.tar.gz"
  "NuvraDockAgent-${VER}-linux-x64.tar.gz"
  "NuvraDockAgent-${VER}-linux-arm64.tar.gz"
  "SHA256SUMS-${VER}.txt"
)

echo "Verificando release v${VER} em ${REPO}..."
JSON="$(curl -fsSL "https://api.github.com/repos/${REPO}/releases/tags/v${VER}")"
MISSING=0
for asset in "${REQUIRED_ASSETS[@]}"; do
  if ! grep -q "\"name\": \"${asset}\"" <<<"$JSON"; then
    echo "FALTANDO na release v${VER}: ${asset}" >&2
    MISSING=1
  else
    echo "  OK: ${asset}"
  fi
done

if [[ "$MISSING" -ne 0 ]]; then
  echo "FALHA: Release v${VER} incompleta! Não deixe nenhuma plataforma para trás." >&2
  exit 1
fi
echo "Release v${VER} 100% completa em todas as plataformas."
