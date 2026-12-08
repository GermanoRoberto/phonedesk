#!/usr/bin/env bash
# Instalador e desinstalador oficial do Nuvra Dock para macOS (Apple Silicon / Intel / Hackintosh) e Linux (x64 / ARM64)
# Instalar:    curl -fsSL https://raw.githubusercontent.com/GermanoRoberto/phonedesk/main/install.sh | bash
# Desinstalar: bash install.sh --uninstall [--purge]
set -euo pipefail

REPO="GermanoRoberto/phonedesk"

sha256_file() {
  local file="$1"
  if command -v sha256sum >/dev/null 2>&1; then
    sha256sum "$file" | awk '{print tolower($1)}'
  elif command -v shasum >/dev/null 2>&1; then
    shasum -a 256 "$file" | awk '{print tolower($1)}'
  else
    echo "Erro: sha256sum/shasum nao encontrado para validar integridade." >&2
    return 1
  fi
}

verify_sha256_value() {
  local file="$1"
  local expected
  expected="$(printf '%s' "$2" | tr '[:upper:]' '[:lower:]')"
  local label="$3"
  if ! printf '%s' "$expected" | grep -Eq '^[0-9a-f]{64}$'; then
    echo "Erro: checksum SHA-256 ausente ou invalido para $label. Instalacao abortada." >&2
    exit 1
  fi
  local actual
  actual="$(sha256_file "$file")"
  if [ "$actual" != "$expected" ]; then
    echo "Erro: checksum SHA-256 divergente para $label (esperado $expected, obtido $actual). Instalacao abortada." >&2
    exit 1
  fi
}

verify_sha256_from_sums() {
  local file="$1"
  local sums="$2"
  local asset="$3"
  if [ ! -f "$sums" ]; then
    echo "Erro: arquivo de checksums ausente ($sums). Instalacao abortada." >&2
    exit 1
  fi
  local expected
  expected="$(awk -v f="$asset" '$2==f || $2=="*"f {print tolower($1)}' "$sums" | head -n 1)"
  if [ -z "$expected" ]; then
    echo "Erro: entrada SHA-256 nao encontrada para $asset em $sums. Instalacao abortada." >&2
    exit 1
  fi
  verify_sha256_value "$file" "$expected" "$asset"
}

assert_safe_nuvra_dir() {
  local target="${1:-}"
  local local_dir="${2:-}"
  local config_dir="${3:-}"
  if [ -z "${HOME:-}" ] || [ -z "$target" ] || [ -z "$local_dir" ] || [ -z "$config_dir" ]; then
    echo "Erro: variavel de caminho vazia recusada na remocao." >&2
    return 1
  fi
  local clean="${target%/}"
  local home_clean="${HOME%/}"
  if [ -z "$clean" ] || [ "$clean" = "/" ] || [ "$clean" = "$home_clean" ]; then
    echo "Erro: caminho raiz/home recusado: $target" >&2
    return 1
  fi
  case "$clean" in
    *"/.."*|*"../"*)
      echo "Erro: path traversal recusado: $target" >&2
      return 1
      ;;
  esac
  if [ "$clean" = "${local_dir%/}/app" ] \
    || [ "$clean" = "${local_dir%/}/platform-tools" ] \
    || [ "$clean" = "${local_dir%/}" ] \
    || [ "$clean" = "${config_dir%/}" ]; then
    case "$clean" in
      */NuvraDock|*/NuvraDock/app|*/NuvraDock/platform-tools)
        return 0
        ;;
    esac
  fi
  echo "Erro: caminho fora das pastas oficiais do Nuvra Dock recusado: $target" >&2
  return 1
}

safe_rm_dir() {
  local target="${1:-}"
  assert_safe_nuvra_dir "$target" "$LOCAL_DIR" "$CONFIG_DIR"
  if [ -d "$target" ]; then
    rm -rf -- "$target"
    echo "Removido: $target"
  fi
}

# Modos de teste automatizado (nao alteram o sistema)
if [ "${1:-}" = "--verify-test" ]; then
  verify_sha256_from_sums "${2:-}" "${3:-}" "${4:-}"
  echo "OK: SHA-256 verificado para ${4:-}"
  exit 0
fi

if [ "${1:-}" = "--test-safe-rm" ]; then
  assert_safe_nuvra_dir "${2:-}" "${3:-}" "${4:-}"
  echo "OK: caminho permitido: ${2:-}"
  exit 0
fi

if [ -z "${HOME:-}" ]; then
  echo "Erro: HOME nao definida. Abortando." >&2
  exit 1
fi

OS="$(uname -s)"
ARCH="$(uname -m)"

case "$OS" in
  Darwin)
    OS_KEY="osx"
    LOCAL_DIR="$HOME/Library/Application Support/NuvraDock"
    CONFIG_DIR="$LOCAL_DIR"
    ;;
  Linux)
    OS_KEY="linux"
    LOCAL_DIR="${XDG_DATA_HOME:-$HOME/.local/share}/NuvraDock"
    CONFIG_DIR="${XDG_CONFIG_HOME:-$HOME/.config}/NuvraDock"
    ;;
  *)
    echo "Sistema nao suportado: $OS" >&2
    exit 1
    ;;
esac

case "$ARCH" in
  arm64|aarch64) ARCH_KEY="arm64" ;;
  x86_64|amd64)  ARCH_KEY="x64" ;;
  *)
    echo "Arquitetura nao suportada: $ARCH" >&2
    exit 1
    ;;
esac

RID="${OS_KEY}-${ARCH_KEY}"
INSTALL_DIR="$LOCAL_DIR/app"
PT_DIR="$LOCAL_DIR/platform-tools"

# Modo de desinstalacao
if [ "${1:-}" = "--uninstall" ]; then
  PURGE=0
  if [ "${2:-}" = "--purge" ]; then PURGE=1; fi
  echo ""
  echo "=== Desinstalador Nuvra Dock ($RID) ==="
  pkill -f "NuvraDockAgent" 2>/dev/null || true
  pkill -f "PhoneDeskAgent" 2>/dev/null || true
  sleep 1
  if [ "$OS" = "Darwin" ]; then
    PLIST="$HOME/Library/LaunchAgents/com.nuvradock.agent.plist"
    launchctl unload "$PLIST" 2>/dev/null || true
    rm -f -- "$PLIST"
  else
    UNIT="$HOME/.config/systemd/user/nuvradock.service"
    if command -v systemctl >/dev/null 2>&1; then
      systemctl --user disable --now nuvradock.service 2>/dev/null || true
    fi
    rm -f -- "$UNIT"
    if command -v systemctl >/dev/null 2>&1; then
      systemctl --user daemon-reload 2>/dev/null || true
    fi
  fi
  safe_rm_dir "$INSTALL_DIR"
  safe_rm_dir "$PT_DIR"
  if [ "$PURGE" -eq 1 ]; then
    safe_rm_dir "$LOCAL_DIR"
    if [ "$CONFIG_DIR" != "$LOCAL_DIR" ]; then
      safe_rm_dir "$CONFIG_DIR"
    fi
    echo "Configuracoes e dados locais removidos (--purge)."
  else
    echo "Configuracoes preservadas em: $CONFIG_DIR (use --uninstall --purge para remover tambem)."
  fi
  echo "Nuvra Dock desinstalado."
  exit 0
fi

TMP_DIR="$(mktemp -d)"
trap 'rm -rf "$TMP_DIR"' EXIT

echo ""
echo "=== Instalador Nuvra Dock ($RID) ==="

# 1. Descobrir ultima tag via redirect web
LATEST_URL="https://github.com/$REPO/releases/latest"
LOCATION="$(curl -fsSI "$LATEST_URL" | tr -d '\r' | awk 'tolower($1)=="location:" {print $2}' | tail -n 1)"
TAG="${LOCATION##*/releases/tag/}"
if [ -z "$TAG" ] || [ "$TAG" = "$LOCATION" ]; then
  echo "Nao foi possivel localizar a ultima release em $LATEST_URL" >&2
  exit 1
fi
VERSION="${TAG#v}"
echo "Versao encontrada: $TAG"

ARCHIVE="NuvraDockAgent-${VERSION}-${RID}.tar.gz"
SUMS="SHA256SUMS-${VERSION}.txt"
DL_BASE="https://github.com/$REPO/releases/download/$TAG"

echo "Baixando $ARCHIVE..."
curl -fsSL "$DL_BASE/$ARCHIVE" -o "$TMP_DIR/$ARCHIVE"
echo "Baixando $SUMS..."
if ! curl -fsSL "$DL_BASE/$SUMS" -o "$TMP_DIR/$SUMS"; then
  echo "Erro: nao foi possivel baixar $SUMS. Instalacao abortada." >&2
  exit 1
fi
verify_sha256_from_sums "$TMP_DIR/$ARCHIVE" "$TMP_DIR/$SUMS" "$ARCHIVE"
echo "Integridade SHA-256 verificada."

# 2. Encerrar instancias antigas
pkill -f "NuvraDockAgent" 2>/dev/null || true
pkill -f "PhoneDeskAgent" 2>/dev/null || true
sleep 1

# 3. Extrair para pasta oficial
mkdir -p "$INSTALL_DIR"
tar -xzf "$TMP_DIR/$ARCHIVE" -C "$INSTALL_DIR"
chmod +x "$INSTALL_DIR/NuvraDockAgent"
if [ "$OS" = "Darwin" ]; then
  xattr -dr com.apple.quarantine "$INSTALL_DIR" 2>/dev/null || true
fi
echo "Instalado em: $INSTALL_DIR"

# 4. Garantir ADB (platform-tools r37.0.3 pinado por SHA-256 calculado em 2026-12-02; SHA-1 conferido no repository2-3.xml do Google)
if ! command -v adb >/dev/null 2>&1 && [ ! -x "$PT_DIR/adb" ]; then
  PT_URL=""
  PT_SHA256=""
  PT_LABEL=""
  if [ "$OS" = "Darwin" ]; then
    PT_URL="https://dl.google.com/android/repository/platform-tools_r37.0.3-darwin.zip"
    PT_SHA256="df21339b9371fef9b19264404338dc686f59a88a1dce634b963da344909001d6"
    PT_LABEL="platform-tools_r37.0.3-darwin.zip"
  elif [ "$OS" = "Linux" ] && [ "$ARCH_KEY" = "x64" ]; then
    PT_URL="https://dl.google.com/android/repository/platform-tools_r37.0.3-linux.zip"
    PT_SHA256="214548146cadb2ca3508143d8a1d4be4c59de5bb837253e3ede89ed74cf450d1"
    PT_LABEL="platform-tools_r37.0.3-linux.zip"
  fi
  if [ -n "$PT_URL" ] && command -v unzip >/dev/null 2>&1; then
    echo "ADB nao encontrado. Baixando Android Platform Tools r37.0.3..."
    curl -fsSL "$PT_URL" -o "$TMP_DIR/pt.zip"
    verify_sha256_value "$TMP_DIR/pt.zip" "$PT_SHA256" "$PT_LABEL"
    echo "Integridade SHA-256 do ADB verificada."
    unzip -qo "$TMP_DIR/pt.zip" -d "$TMP_DIR/pt"
    safe_rm_dir "$PT_DIR"
    mv "$TMP_DIR/pt/platform-tools" "$PT_DIR"
    chmod +x "$PT_DIR/adb"
    echo "ADB instalado em: $PT_DIR"
  else
    echo "Aviso: instale o 'adb' pelo gerenciador de pacotes do sistema (ex: sudo apt install -y adb ou brew install android-platform-tools)."
  fi
fi

# 5. Configurar inicializacao automatica e iniciar
if [ "$OS" = "Darwin" ]; then
  PLIST="$HOME/Library/LaunchAgents/com.nuvradock.agent.plist"
  mkdir -p "$HOME/Library/LaunchAgents"
  launchctl unload "$PLIST" 2>/dev/null || true
  cat > "$PLIST" <<EOF
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>Label</key><string>com.nuvradock.agent</string>
  <key>ProgramArguments</key><array><string>$INSTALL_DIR/NuvraDockAgent</string></array>
  <key>WorkingDirectory</key><string>$INSTALL_DIR</string>
  <key>RunAtLoad</key><true/>
  <key>KeepAlive</key><dict><key>SuccessfulExit</key><false/></dict>
</dict></plist>
EOF
  launchctl load -w "$PLIST"
  sleep 2
  # second launch: the running agent hands over a one-time signed-in Studio address
  "$INSTALL_DIR/NuvraDockAgent" >/dev/null 2>&1 || true
else
  if command -v systemctl >/dev/null 2>&1 && systemctl --user status >/dev/null 2>&1; then
    UNIT_DIR="$HOME/.config/systemd/user"
    mkdir -p "$UNIT_DIR"
    cat > "$UNIT_DIR/nuvradock.service" <<EOF
[Unit]
Description=Nuvra Dock Desktop Agent
After=network.target sound.target

[Service]
ExecStart=$INSTALL_DIR/NuvraDockAgent
WorkingDirectory=$INSTALL_DIR
Restart=on-failure
RestartSec=3

[Install]
WantedBy=default.target
EOF
    systemctl --user daemon-reload
    systemctl --user enable --now nuvradock.service
  else
    nohup "$INSTALL_DIR/NuvraDockAgent" >/dev/null 2>&1 &
  fi
  sleep 2
  # second launch: the running agent hands over a one-time signed-in Studio address
  if command -v xdg-open >/dev/null 2>&1; then "$INSTALL_DIR/NuvraDockAgent" >/dev/null 2>&1 || true; fi
fi

echo ""
echo "Nuvra Dock instalado e rodando!"
echo "  Studio: rode NuvraDockAgent de novo (ou use o icone da barra de menus) para abrir ja logado"
echo "  Proximo passo no Android:"
echo "    1. Ative Depuracao USB nas Opcoes do Desenvolvedor."
echo "    2. Conecte o cabo USB e toque em 'Permitir depuracao USB' na tela do celular."
echo "    3. O Nuvra Dock instala o app automaticamente e abre o painel via USB."
echo "    4. Para uso sem cabo, configure em Geral > Wi-Fi & Tailscale no Studio."
echo ""
