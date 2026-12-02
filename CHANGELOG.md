# Changelog

Todas as mudanças notáveis do **Nuvra Dock** serão documentadas neste arquivo.

---

## [1.0.5]

### Novidades & Melhorias
- **Temas, Relógios Modulares & Papel de Parede na Home:**
  - Adicionados 16 novos temas prontos no **Nuvra Dock Studio** (total de 24 presets).
  - Novos estilos de relógio (**Empilhado Vertical**, **Editorial Clássico** e **Matriz LED**) e novos layouts da Tela Inicial (**Minimalista Canto** e **Painel Glass**).
  - Correção do artefato de interseção no relógio **Vazado Duo Outline** usando `paint-order: stroke fill`.
  - Papel de parede exclusivo da Tela Inicial com controles ao vivo de **Posição Horizontal/Vertical**, **Zoom**, **Escurecer** e **Desfoque** direto abaixo da pré-visualização.
- **Clima Simplificado, Mais Fiel & Alerta Legível:**
  - Exibição limpa (`Cidade • Condição`) e layout Centralizado com clima no canto superior esquerdo e alerta logo abaixo em pílula translúcida de alto contraste.
  - Fallback automático de clima no `WeatherService` (Open-Meteo `Auto` → `icon_seamless` → consulta leve → `wttr.in`) e nova tentativa automática em `12s` no painel.
- **Documentação, Segurança & Release Multiplataforma:**
  - `README.md` bilíngue (`Português` / `English`), `CHANGELOG.md` dedicado, instruções de verificação `SHA-256`, aviso de segurança sobre ADB Wi-Fi e workflow automático de release para Windows, macOS e Linux.

---

## [1.0.4]

### Novidades
- **Instalação 100% Plug-and-Play (Windows, macOS & Linux):**
  - `NuvraDock.apk` agora vai embutido dentro do próprio executável `NuvraDockAgent` e também incluso nos pacotes `.zip` / `.tar.gz`.
  - **Auto-instalação do ADB (`Android Platform Tools`) oficial do Google:** se a máquina não tiver `adb`, o agente baixa e configura automaticamente em segundo plano.
  - Novos instaladores oficiais de 1 comando: `install.ps1` (Windows) e `install.sh` (macOS & Linux), com validação SHA-256 e inicialização automática.
  - Aviso claro no Studio quando o celular estiver aguardando toque em *"Permitir depuração USB"* (`unauthorized`).
- **Relógios Modulares Corrigidos & Alinhados na Home:**
  - Estilos de relógio (**Padrão**, **Placas Flip**, **Vazado Outline**, **Branco Puro**, **Analógico Suíço com segundos**) e layouts (**Com Agenda & Clima** e **Centralizado**) com posicionamento limpo e respeitando 100% as cores do tema ativo.
  - Seletor rápido de relógio e layout direto na aba **Temas** com pré-visualização ao vivo.
- **StandBy Puro com Brilho Real (Online & Sem Computador):**
  - Slider **Brilho do StandBy Puro** (`1%` a `100%`) comandando o brilho real no Android e a opacidade visual, salvo em `localStorage` para funcionar mesmo com o computador desligado.
  - Curva solar noturna opcional usando o brilho escolhido como teto diurno.
- **Wi-Fi Direto & Fallback Automático Pós-Reboot:**
  - Link direto e QR Code com token de autenticação prontos no Studio (`Geral › Wi-Fi`).
  - O app Android (`com.nuvradock.app` v1.0.4) salva automaticamente o fallback Wi-Fi na primeira conexão USB e reconecta pela rede mesmo após reiniciar o aparelho.
