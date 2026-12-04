# Assinatura do APK Android (release)

O `NuvraDock.apk` publicado nas releases é assinado com uma **chave de release privada**, guardada apenas nos *secrets* do GitHub Actions, usando **rotação de chave** a partir da chave antiga. Nenhuma chave de assinatura fica no repositório (`*.keystore` e `*.jks` estão no `.gitignore`).

> Até a `1.0.7`, o APK era assinado com o `android/app/debug.keystore` commitado no repositório (senha pública `android`). Qualquer pessoa podia gerar um APK "atualizado" com a mesma assinatura. Esse arquivo foi removido do repositório, mas continua no histórico (commit `ee66ef6`), de onde o `release.yml` o lê para a rotação.

## 1. Gerar a chave (uma única vez)

Requer o `keytool` do JDK 17+. Guarde o arquivo e as senhas num gerenciador de senhas e faça backup: **se a chave ou a linhagem forem perdidas, os usuários vão precisar desinstalar o app para instalar a próxima versão.**

```powershell
keytool -genkeypair -v `
  -keystore nuvradock-release.jks -storetype PKCS12 `
  -alias nuvradock -keyalg RSA -keysize 4096 -validity 10000 `
  -dname "CN=Nuvra Dock"
```

(No Linux/macOS, troque as crases `` ` `` por `\`.) Com `PKCS12`, a senha da chave é a mesma do keystore.

## 2. Criar a linhagem (rotação de chave, uma única vez)

A linhagem é um arquivo em que a chave antiga atesta que a nova é a sucessora. Use o `apksigner` do Android SDK (build-tools 33+) e o `debug.keystore` antigo, tirado do histórico:

```powershell
git show ee66ef6:android/app/debug.keystore > old-debug.keystore
apksigner rotate --out nuvradock-lineage.bin `
  --old-signer --ks old-debug.keystore --ks-pass pass:android --ks-key-alias androiddebugkey `
  --new-signer --ks nuvradock-release.jks --ks-key-alias nuvradock
```

Guarde o `nuvradock-lineage.bin` junto com a chave. Ele não é secreto, mas é obrigatório em todas as releases.

## 3. Converter para Base64

```powershell
[Convert]::ToBase64String([IO.File]::ReadAllBytes("nuvradock-release.jks")) | Set-Clipboard
```

Linux/macOS: `base64 -w0 nuvradock-release.jks` (no macOS: `base64 -i nuvradock-release.jks`). Faça o mesmo com o `nuvradock-lineage.bin`.

## 4. Cadastrar os secrets no GitHub

Em **Settings › Secrets and variables › Actions › New repository secret**:

| Secret | Valor |
|---|---|
| `ANDROID_KEYSTORE_BASE64` | o Base64 do passo 2 |
| `ANDROID_KEYSTORE_PASSWORD` | a senha do keystore |
| `ANDROID_KEY_ALIAS` | `nuvradock` (ou o alias que você usou) |
| `ANDROID_KEY_PASSWORD` | opcional; se vazio, usa a senha do keystore |
| `ANDROID_KEY_LINEAGE_BASE64` | o Base64 do `nuvradock-lineage.bin` |

Sem esses secrets o job `build-android` do `release.yml` falha com uma mensagem clara, em vez de publicar um APK com assinatura insegura.

## Como a rotação funciona

O APK sai assinado assim (`apksigner sign ... --next-signer ... --lineage ... --rotation-min-sdk-version 28`):

- **Android 7 e 8 (API 24 a 27):** veem só a assinatura v2, feita com a chave antiga. Atualizam por cima das versões antigas normalmente.
- **Android 9 ou mais novo (API 28+):** veem a assinatura v3 com a linhagem antiga → nova. Aceitam a atualização por cima da `1.0.7` e passam a confiar na chave nova.

Ninguém precisa desinstalar. Enquanto houver suporte a Android 7 e 8, a chave antiga (pública) continua valendo para esses aparelhos. Numa versão futura dá para tirar as permissões da chave antiga na linhagem (`apksigner lineage --set-installed-data false ...`).

Para conferir a assinatura de um APK: `apksigner verify --verbose --print-certs NuvraDock-X.Y.Z.apk`.
