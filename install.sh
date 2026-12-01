#!/usr/bin/env bash
# Instalador oficial do Nuvra Dock para macOS (Apple Silicon / Intel / Hackintosh) e Linux (x64 / ARM64)
# Uso: curl -fsSL https://raw.githubusercontent.com/GermanoRoberto/phonedesk/main/install.sh | bash
set -euo pipefail

REPO="GermanoRoberto/phonedesk"
OS="$(uname -s)"
ARCH="$(uname -m)"

case "$OS" in
  Darwin)
    OS_KEY="osx"
    LOCAL_DIR="$HOME/Library/Application Support/NuvraDock"
    ;;
  Linux)
    OS_KEY="linux"
    LOCAL_DIR="${XDG_DATA_HOME:-$HOME/.local/share}/NuvraDock"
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
TMP_DIR="$(mktemp -d)"
trap 'rm -rf "$TMP_DIR"' EXIT

echo ""
echo "=== Instalador Nuvra Dock ($RID) ==="

# 1. Descobrir última tag via redirect web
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

if curl -fsSL "$DL_BASE/$SUMS" -o "$TMP_DIR/$SUMS"; then
  EXPECTED="$(awk -v f="$ARCHIVE" '$2==f || $2=="*"f {print tolower($1)}' "$TMP_DIR/$SUMS" | head -n 1)"
  if [ -n "$EXPECTED" ]; then
    if command -v sha256sum >/dev/null 2>&1; then
      ACTUAL="$(sha256sum "$TMP_DIR/$ARCHIVE" | awk '{print tolower($1)}')"
    else
      ACTUAL="$(shasum -a 256 "$TMP_DIR/$ARCHIVE" | awk '{print tolower($1)}')"
    fi
    if [ "$ACTUAL" != "$EXPECTED" ]; then
      echo "Erro: checksum SHA-256 divergente (esperado $EXPECTED, obtido $ACTUAL)" >&2
      exit 1
    fi
    echo "Integridade SHA-256 verificada."
  fi
fi

# 2. Encerrar instâncias antigas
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

# 4. Garantir ADB (Android Platform Tools)
if ! command -v adb >/dev/null 2>&1 && [ ! -x "$PT_DIR/adb" ]; then
  PT_URL=""
  if [ "$OS" = "Darwin" ]; then
    PT_URL="https://dl.google.com/android/repository/platform-tools-latest-darwin.zip"
  elif [ "$OS" = "Linux" ] && [ "$ARCH_KEY" = "x64" ]; then
    PT_URL="https://dl.google.com/android/repository/platform-tools-latest-linux.zip"
  fi
  if [ -n "$PT_URL" ] && command -v unzip >/dev/null 2>&1; then
    echo "ADB nao encontrado — baixando Android Platform Tools oficial do Google..."
    curl -fsSL "$PT_URL" -o "$TMP_DIR/pt.zip"
    unzip -qo "$TMP_DIR/pt.zip" -d "$TMP_DIR/pt"
    rm -rf "$PT_DIR"
    mv "$TMP_DIR/pt/platform-tools" "$PT_DIR"
    chmod +x "$PT_DIR/adb"
    echo "ADB instalado em: $PT_DIR"
  else
    echo "Aviso: instale o 'adb' pelo gerenciador de pacotes do sistema (ex: sudo apt install -y adb ou brew install android-platform-tools)."
  fi
fi

# 5. Configurar inicialização automática e iniciar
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
  open "http://127.0.0.1:8765/" 2>/dev/null || true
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
  command -v xdg-open >/dev/null 2>&1 && xdg-open "http://127.0.0.1:8765/" >/dev/null 2>&1 || true
fi

echo ""
echo "Nuvra Dock instalado e rodando!"
echo "  Studio: http://127.0.0.1:8765/"
echo "  Proximo passo no Android:"
echo "    1. Ative Depuracao USB nas Opcoes do Desenvolvedor."
echo "    2. Conecte o cabo USB e toque em 'Permitir depuracao USB' na tela do celular."
echo "    3. O Nuvra Dock instala o app automaticamente e configura o Wi-Fi sozinho!"
echo ""
