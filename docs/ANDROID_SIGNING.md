# Assinatura do APK Android (release)

O `NuvraDock.apk` publicado nas releases é assinado com uma **chave de release privada**, guardada apenas nos *secrets* do GitHub Actions. Nenhuma chave de assinatura fica no repositório (`*.keystore` e `*.jks` estão no `.gitignore`).

> Até a `1.0.7`, o APK era assinado com o `android/app/debug.keystore` commitado no repositório (senha pública `android`). Qualquer pessoa podia gerar um APK "atualizado" com a mesma assinatura. Esse arquivo foi removido.

## 1. Gerar a chave (uma única vez)

Requer o `keytool` do JDK 17+. Guarde o arquivo e as senhas num gerenciador de senhas e faça backup: **se a chave for perdida, os usuários vão precisar desinstalar o app de novo para instalar a próxima versão.**

```powershell
keytool -genkeypair -v `
  -keystore nuvradock-release.jks -storetype PKCS12 `
  -alias nuvradock -keyalg RSA -keysize 4096 -validity 10000 `
  -dname "CN=Nuvra Dock"
```

(No Linux/macOS, troque as crases `` ` `` por `\`.) Com `PKCS12`, a senha da chave é a mesma do keystore.

## 2. Converter para Base64

```powershell
[Convert]::ToBase64String([IO.File]::ReadAllBytes("nuvradock-release.jks")) | Set-Clipboard
```

Linux/macOS: `base64 -w0 nuvradock-release.jks` (no macOS: `base64 -i nuvradock-release.jks`).

## 3. Cadastrar os secrets no GitHub

Em **Settings › Secrets and variables › Actions › New repository secret**:

| Secret | Valor |
|---|---|
| `ANDROID_KEYSTORE_BASE64` | o Base64 do passo 2 |
| `ANDROID_KEYSTORE_PASSWORD` | a senha do keystore |
| `ANDROID_KEY_ALIAS` | `nuvradock` (ou o alias que você usou) |
| `ANDROID_KEY_PASSWORD` | opcional; se vazio, usa a senha do keystore |

Sem esses secrets o job `build-android` do `release.yml` falha com uma mensagem clara, em vez de publicar um APK com assinatura insegura.

## Primeira release com a nova chave: reinstalação única

O Android só aceita atualizar um app se a assinatura for a mesma. Como a chave mudou, a primeira versão assinada com ela **não instala por cima** das versões antigas:

- **Pelo cabo USB (agente):** nada a fazer. O agente detecta `INSTALL_FAILED_UPDATE_INCOMPATIBLE`, desinstala a versão antiga e instala a nova automaticamente.
- **Instalação manual do APK:** desinstale o Nuvra Dock do celular antes de instalar o novo `NuvraDock-*.apk`. Depois disso as atualizações voltam a funcionar normalmente.

Para conferir a assinatura de um APK: `apksigner verify --print-certs NuvraDock-X.Y.Z.apk`.
