# Site do Nuvra Dock

Página de apresentação do Nuvra Dock, feita em HTML, CSS e JavaScript puros (sem framework e sem etapa de build).

- `index.html`: português (raiz `/`)
- `en/index.html`: inglês (`/en/`)
- `novidades.html` e `en/novidades.html`: o que mudou em cada versão, em linguagem de usuário (`/novidades` e `/en/novidades`)
- `404.html`: página de erro
- `assets/`: estilo, script, ícone, imagem de compartilhamento (`og.jpg`) e prints das telas em WebP (`assets/img/`, gerados a partir de `docs/screenshots/`)
- `vercel.json`: endereços limpos, cache dos arquivos, cabeçalhos de segurança e o comando que evita publicar de novo quando nada mudou nesta pasta

O site não carrega nada de fora (nem fontes, nem analytics), então não precisa de aviso de cookies.

## Ver no computador

```bash
cd site
python -m http.server 8080
# abra http://localhost:8080
```

## Publicar na Vercel (primeira vez)

1. Entre em https://vercel.com com a conta do GitHub.
2. **Add New → Project** e importe `GermanoRoberto/phonedesk`.
3. Em **Root Directory**, clique em **Edit** e escolha a pasta `site`.
4. **Framework Preset:** `Other`. Deixe Build Command e Output Directory vazios.
5. Clique em **Deploy**. O endereço sai como `<nome-do-projeto>.vercel.app`; para escolher o nome, troque o **Project Name** antes do deploy (por exemplo `nuvra-dock`).

Depois disso, cada push no `main` que mexer em `site/` publica sozinho. Mudanças só no app não disparam deploy.

## Atualizar os prints

Quando os prints de `docs/screenshots/` mudarem, gere os WebP de novo (largura 1280, ou 1600 para o Studio) e substitua em `assets/img/`, mantendo os mesmos nomes.

## Temas na página

A seção de temas usa as mesmas cores de `panel/index.html` (`PHONEDESK_THEMES` e `PHONEDESK_THEMES_VIBRANT`). Se um tema mudar no app, atualize a tabela em `assets/site.js`. Os temas com nome de marca de terceiros (Apple StandBy, Nest Hub Clean, Nothing / LED, Braun Industrial e Tahoe Glass) ficaram fora da página de propósito.

## Novidades

A cada versão nova, acrescente um bloco `<article class="rel">` no topo de `novidades.html` e de `en/novidades.html`, com "O que tem de novo" e "O que foi corrigido" em linguagem simples (sem nomes de arquivos ou funções), e mova o selo "Versão atual" para ele. O `CHANGELOG.md` continua sendo o registro técnico.
