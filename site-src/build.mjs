// Nuvra Dock: gera as páginas do site em todos os idiomas.
// Uso: node site-src/build.mjs        (gera em site/)
//      node site-src/build.mjs --check (só confere se as traduções estão completas e se site/ está em dia)
// Textos: site-src/i18n/<idioma>.json. Versões da página Novidades: site-src/releases.json.
import { readFileSync, writeFileSync, mkdirSync, existsSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const SRC = dirname(fileURLToPath(import.meta.url));
const OUT = join(SRC, '..', 'site');
const BASE = 'https://phonedesk-site.vercel.app';
const CHECK = process.argv.includes('--check');

const langs = JSON.parse(readFileSync(join(SRC, 'languages.json'), 'utf8'))
  .filter(l => !process.env.SITE_LANGS || process.env.SITE_LANGS.split(',').includes(l.code));
const releases = JSON.parse(readFileSync(join(SRC, 'releases.json'), 'utf8'));
const templates = {
  index: readFileSync(join(SRC, 'templates', 'index.html'), 'utf8'),
  novidades: readFileSync(join(SRC, 'templates', 'novidades.html'), 'utf8')
};
// Chaves que podem faltar num idioma e caem no inglês (links para documentos que só existem em pt e en).
const FALLBACK_EN = new Set(['dl.guideUrl']);

const dict = Object.fromEntries(langs.map(l => [l.code, JSON.parse(readFileSync(join(SRC, 'i18n', `${l.code}.json`), 'utf8'))]));
const prefix = code => (code === 'pt' ? '/' : `/${code}/`);
const pageUrl = (code, page) => prefix(code) + (page === 'index' ? '' : page);

const problems = [];
const usedKeys = new Set(Object.values(templates).flatMap(t => [...t.matchAll(/\{\{([^$}][^}]*)\}\}/g)].map(m => m[1])));
usedKeys.add('news.version').add('news.current').add('news.added').add('news.fixed').add('common.language')
  .add('js.copy').add('js.copied').add('js.copyFail').add('js.downloadFor');

for (const l of langs) {
  const d = dict[l.code];
  for (const k of usedKeys) {
    if (typeof d[k] !== 'string' && !(FALLBACK_EN.has(k) && l.code !== 'pt')) problems.push(`${l.code}: falta "${k}"`);
  }
  for (const r of releases) {
    const t = d.releases && d.releases[r.version];
    if (!t || !Array.isArray(t.new) || !Array.isArray(t.fixed)) { problems.push(`${l.code}: falta a versão ${r.version} em "releases"`); continue; }
    const ref = dict.pt.releases[r.version];
    if (t.new.length !== ref.new.length || t.fixed.length !== ref.fixed.length) problems.push(`${l.code}: versão ${r.version} tem itens a mais ou a menos que o português`);
  }
}
if (problems.length) {
  console.error('Traduções incompletas:\n  ' + problems.join('\n  '));
  process.exit(1);
}

const esc = s => s.replace(/&/g, '&amp;').replace(/"/g, '&quot;').replace(/</g, '&lt;');
const GLOBE = '<svg viewBox="0 0 24 24" width="16" height="16" fill="none" stroke="currentColor" stroke-width="1.8" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3c2.5 2.6 3.8 5.6 3.8 9s-1.3 6.4-3.8 9c-2.5-2.6-3.8-5.6-3.8-9S9.5 5.6 12 3Z"/></svg>';

// O endereço do CSS e dos scripts leva um código do conteúdo: mudou o arquivo, o navegador baixa de novo na hora.
const stamp = html => html.replace(/\/assets\/([\w-]+\.(?:css|js))(?:\?v=\w+)?(?=")/g, (_, f) =>
  `/assets/${f}?v=${createHash('sha256').update(readFileSync(join(OUT, 'assets', f), 'utf8').replace(/\r\n/g, '\n')).digest('hex').slice(0, 8)}`);

function render(l, page) {
  const d = dict[l.code];
  const T = k => (typeof d[k] === 'string' ? d[k] : dict.en[k]);
  const alternates = [
    `  <link rel="canonical" href="${BASE}${pageUrl(l.code, page)}">`,
    ...langs.map(o => `  <link rel="alternate" hreflang="${o.htmlLang}" href="${BASE}${pageUrl(o.code, page)}">`),
    `  <link rel="alternate" hreflang="x-default" href="${BASE}${pageUrl('pt', page)}">`
  ].join('\n');
  const menu = [
    `      <details class="lang-menu">`,
    `        <summary class="lang" aria-label="${esc(T('common.language'))}: ${esc(l.name)}">${GLOBE}<span>${l.name}</span></summary>`,
    `        <ul>`,
    ...langs.map(o => `          <li><a href="${pageUrl(o.code, page)}" hreflang="${o.htmlLang}" lang="${o.htmlLang}" data-lang="${o.code}"${o.dir ? ` dir="${o.dir}"` : ''}${o.code === l.code ? ' aria-current="page"' : ''}>${o.name}</a></li>`),
    `        </ul>`,
    `      </details>`
  ].join('\n');
  const bodyData = ` data-copy="${esc(T('js.copy'))}" data-copied="${esc(T('js.copied'))}" data-copy-fail="${esc(T('js.copyFail'))}" data-download-for="${esc(T('js.downloadFor'))}"`;

  const vars = {
    htmlLang: l.htmlLang,
    dir: l.dir ? ` dir="${l.dir}"` : '',
    alternates,
    ogLocale: l.og,
    langScript: '  <script src="/assets/lang.js"></script>\n',
    bodyData,
    home: prefix(l.code),
    news: pageUrl(l.code, 'novidades'),
    langMenu: menu,
    themeNames: '',
    imgNote: l.code === 'pt' ? '' : `\n      <p class="img-note">${T('common.imgNote')}</p>`,
    releases: page === 'novidades' ? renderReleases(l, T) : ''
  };
  return templates[page].replace(/\{\{(\$?)([^}]+)\}\}/g, (_, isVar, k) => {
    const v = isVar ? vars[k] : T(k);
    if (v == null) throw new Error(`${l.code}/${page}: sem valor para ${isVar}${k}`);
    return v;
  });
}

function renderReleases(l, T) {
  const li = items => items.map(x => `<li>${x}</li>`).join('');
  // Só as 3 versões mais recentes; o histórico completo fica no link do CHANGELOG.
  return releases.slice(0, 3).map((r, i) => {
    const t = dict[l.code].releases[r.version];
    const name = r.name ? ` <span class="rel-name">· ${r.name}</span>` : '';
    const badge = i === 0 ? `<span class="rel-badge">${T('news.current')}</span>` : '';
    return `    <article class="rel" id="v${r.version}">
      <header class="rel-head"><h2>${T('news.version').replace('{v}', r.version)}${name}</h2>${badge}</header>
      <div class="rel-cols">
        <div><h3>${T('news.added')}</h3><ul class="checks">${li(t.new)}</ul></div>
        <div><h3>${T('news.fixed')}</h3><ul class="checks rel-fix">${li(t.fixed)}</ul></div>
      </div>
    </article>`;
  }).join('\n').trimStart();
}

let stale = [];
for (const l of langs) {
  for (const page of ['index', 'novidades']) {
    const file = join(OUT, l.code === 'pt' ? '' : l.code, `${page}.html`);
    const html = stamp(render(l, page));
    if (CHECK) {
      if (!existsSync(file) || readFileSync(file, 'utf8') !== html) stale.push(file);
    } else {
      mkdirSync(dirname(file), { recursive: true });
      writeFileSync(file, html);
    }
  }
}
// Páginas escritas à mão: só o código do CSS e dos scripts é atualizado.
for (const page of ['tiggo.html', '404.html']) {
  const file = join(OUT, page);
  const old = readFileSync(file, 'utf8'), html = stamp(old);
  if (html !== old) CHECK ? stale.push(file) : writeFileSync(file, html);
}
if (CHECK && stale.length) {
  console.error('Páginas desatualizadas (rode: node site-src/build.mjs):\n  ' + stale.join('\n  '));
  process.exit(1);
}
console.log(CHECK ? 'Site em dia.' : `Geradas ${langs.length * 2} páginas em ${langs.length} idiomas.`);
