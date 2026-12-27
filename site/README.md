# Site do Nuvra Dock

Página de apresentação do Nuvra Dock, feita em HTML, CSS e JavaScript puros (sem framework). A Vercel não roda build: as páginas de cada idioma são geradas no computador por `site-src/build.mjs` e entram prontas no repositório.

- `index.html` e `novidades.html`: português (raiz `/` e `/novidades`)
- `<idioma>/index.html` e `<idioma>/novidades.html`: os outros 21 idiomas (`/en/`, `/es/`, `/ar/`, `/zh-hant/` ...). **Não edite à mão**: são geradas.
- `404.html`: página de erro
- `assets/`: estilo, script, ícone, imagem de compartilhamento (`og.jpg`) e prints das telas em WebP (`assets/img/`, gerados a partir de `docs/screenshots/`)
- `assets/motion.css` e `assets/motion.js`: animações das páginas do Nuvra e do Tiggo (aparelho fixo que troca de tela na rolagem, aberturas, textos). Sem biblioteca. Quem pede menos movimento no sistema vê tudo parado
- `assets/transition.js`: a transição em círculo na troca entre Nuvra e Tiggo. Navegador sem suporte troca de página normalmente
- Relógio do Tiggo: os prints têm uma hora fixa, e `motion.js` cobre essa parte com a hora, a data e a saudação de quem está visitando. As posições (`.nowt-*` em `motion.css`) são em pixels do print de 1280 de largura: se um print do Tiggo mudar de layout, confira se a hora continua no lugar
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

Quando os prints de `docs/screenshots/` mudarem, gere os WebP de novo (largura 1280, ou 1600 para o Studio) e substitua em `assets/img/`, mantendo os mesmos nomes. Depois de mudar qualquer arquivo de `assets/`, rode `node site-src/build.mjs` para renovar o `?v=` das páginas.

## Temas na página

A seção de temas usa as mesmas cores de `panel/index.html` (`PHONEDESK_THEMES` e `PHONEDESK_THEMES_VIBRANT`). Se um tema mudar no app, atualize a tabela em `assets/site.js`. Os temas com nome de marca de terceiros (Apple StandBy, Nest Hub Clean, Nothing / LED, Braun Industrial e Tahoe Glass) ficaram fora da página de propósito.

## Idiomas

- Modelos: `site-src/templates/index.html` e `novidades.html`, com `{{chave}}` no lugar de cada texto.
- Textos: um arquivo por idioma em `site-src/i18n/<idioma>.json`. Lista de idiomas em `site-src/languages.json` (o árabe tem `dir: rtl`).
- Gerar as páginas: `node site-src/build.mjs` (Node 18+). Para conferir sem gravar: `node site-src/build.mjs --check` (acusa texto faltando em algum idioma ou página desatualizada).
- Os nomes de telas e opções seguem as traduções do próprio app (`panel/locale-nuvra.js` e `panel/locale-panel.js`).

Detecção automática (`assets/lang.js`): só na raiz em português (`/` e `/novidades`). Se o navegador estiver em outro idioma suportado, leva para a pasta dele; idioma não suportado vai para o inglês; chinês de Taiwan/Hong Kong vai para `zh-hant`. Quem escolhe um idioma no menu do topo tem a escolha lembrada no navegador e não é mais redirecionado. Robôs de busca não são redirecionados, e cada página aponta para as outras pelo `hreflang`.

## Novidades

A cada versão nova:

1. Acrescente a versão no topo de `site-src/releases.json` (a primeira da lista recebe o selo "Versão atual").
2. Em cada `site-src/i18n/<idioma>.json`, acrescente os textos dela em `releases` (mesma quantidade de itens do português), em linguagem simples, sem nomes de arquivos ou funções.
3. Rode `node site-src/build.mjs` e envie `site/` junto.

O `CHANGELOG.md` continua sendo o registro técnico.
