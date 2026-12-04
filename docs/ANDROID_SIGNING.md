# Assinatura do APK Android (release)

O `NuvraDock.apk` publicado nas releases é assinado com uma **chave de release privada**, guardada apenas nos *secrets* do GitHub Actions. Nenhuma chave de assinatura fica no repositório (`*.keystore` e `*.jks` estão no `.gitignore`).

> Até a `1.0.7`, o APK era assinado com o `android/app/debug.keystore` commitado no repositório (senha pública `android`, certificado `CN=PhoneDesk`, SHA-256 `aed8910c…90556806`). A partir da `1.0.8` a chave é outra, e a troca é feita por **rotação de chave** (APK Signature Scheme v3), para que o app **atualize por cima das versões antigas sem desinstalar**. Veja a seção [Rotação de chave](#rotação-de-chave-a-partir-da-108).

## 1. Gerar a chave (uma única vez)

Requer o `keytool` do JDK 17+. Guarde o arquivo e as senhas num gerenciador de senhas e faça backup: **se a chave for perdida, os usuários vão precisar desinstalar o app para instalar a próxima versão.**

```powershell
keytool -genkeypair -v `
  -keystore nuvradock-release.jks -storetype PKCS12 `
  -alias nuvradock -keyalg RSA -keysize 4096 -validity 10000 `
  -dname "CN=Nuvra Dock"
```

(No Linux/macOS, troque as crases `` ` `` por `\`.) Com `PKCS12`, a senha da chave é a mesma do keystore.

## 2. Criar a linhagem de rotação (uma única vez)

A linhagem é um arquivo em que a chave antiga atesta que a nova é sua sucessora. Ela precisa da chave antiga, que está no histórico do git:

```powershell
git show ee66ef6:android/app/debug.keystore > previous.keystore   # no PowerShell 5.1 use: cmd /c "git show ee66ef6:android/app/debug.keystore > previous.keystore"
apksigner rotate --out nuvradock-lineage.bin `
  --old-signer --ks previous.keystore --ks-pass pass:android --ks-key-alias androiddebugkey `
  --new-signer --ks nuvradock-release.jks --ks-key-alias nuvradock
apksigner lineage --in nuvradock-lineage.bin --print-certs
```

Guarde o `nuvradock-lineage.bin` junto com a chave nova e faça backup dele: **toda versão futura precisa ser assinada com a mesma linhagem.**

## 3. Converter para Base64

```powershell
foreach ($f in 'nuvradock-release.jks','previous.keystore','nuvradock-lineage.bin') {
  [IO.File]::WriteAllText("$f.base64.txt", [Convert]::ToBase64String([IO.File]::ReadAllBytes($f)))
}
```

Linux/macOS: `base64 -w0 <arquivo>` (no macOS: `base64 -i <arquivo>`).

## 4. Cadastrar os secrets no GitHub

Em **Settings › Secrets and variables › Actions › New repository secret**:

| Secret | Valor |
|---|---|
| `ANDROID_KEYSTORE_BASE64` | Base64 do `nuvradock-release.jks` |
| `ANDROID_KEYSTORE_PASSWORD` | a senha do keystore novo |
| `ANDROID_KEY_ALIAS` | `nuvradock` (ou o alias que você usou) |
| `ANDROID_KEY_PASSWORD` | opcional; se vazio, usa a senha do keystore |
| `ANDROID_OLD_KEYSTORE_BASE64` | Base64 do `previous.keystore` (o antigo `debug.keystore`) |
| `ANDROID_OLD_KEYSTORE_PASSWORD` | opcional; padrão `android` |
| `ANDROID_OLD_KEY_ALIAS` | opcional; padrão `androiddebugkey` |
| `ANDROID_SIGNING_LINEAGE_BASE64` | Base64 do `nuvradock-lineage.bin` |

Sem os secrets obrigatórios o job `build-android` do `release.yml` falha com uma mensagem clara, em vez de publicar um APK que obrigaria os usuários a reinstalar o app.

## Rotação de chave (a partir da 1.0.8)

O Android só aceita atualizar um app se a assinatura for compatível com a do app instalado. Com a rotação, o APK sai assinado assim:

| Android | Esquema verificado | Certificado que o celular vê | Atualiza por cima da 1.0.7? |
|---|---|---|---|
| 7 e 8 (API 24–27) | v2 | antigo (`CN=PhoneDesk`) | sim |
| 9 ou mais novo (API 28+) | v3, com a linhagem antigo → novo | novo (`CN=Nuvra Dock`) | sim |

O comando de assinatura (o mesmo que o `release.yml` usa):

```powershell
apksigner sign `
  --ks previous.keystore --ks-pass pass:android --ks-key-alias androiddebugkey `
  --next-signer --ks nuvradock-release.jks --ks-key-alias nuvradock `
  --lineage nuvradock-lineage.bin --rotation-min-sdk-version 28 `
  NuvraDock.apk
```

`--rotation-min-sdk-version 28` é necessário: sem ele, o `apksigner` (build-tools 33+) só aplica a chave nova a partir do Android 13.

**Segurança:** enquanto a rotação estiver ativa, a chave antiga (pública) continua sendo aceita pelos celulares com Android 7 e 8, como já acontecia até a 1.0.7. Num celular com Android 9+, depois que a 1.0.8 é instalada, o sistema passa a confiar na chave nova. Numa versão futura, quando não houver mais usuários na 1.0.7, dá para revogar as permissões da chave antiga na linhagem (com `apksigner lineage`; veja `apksigner help lineage`) e deixar de assinar o v2 com ela.

Para conferir a assinatura de um APK:

```powershell
apksigner verify -v --print-certs NuvraDock-X.Y.Z.apk
apksigner verify --print-certs --min-sdk-version 24 --max-sdk-version 27 NuvraDock-X.Y.Z.apk   # o que o Android 7-8 vê
apksigner verify --print-certs --min-sdk-version 28 NuvraDock-X.Y.Z.apk                        # o que o Android 9+ vê
```
