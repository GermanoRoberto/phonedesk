// Nuvra Dock: idioma do site.
// Na página em português (raiz), a primeira visita vai para o idioma do navegador; idioma sem tradução vai para o inglês.
// Quem escolhe um idioma no menu fica nele: a escolha é guardada neste navegador e não sai daqui.
// Robôs de busca não são redirecionados (eles acham cada idioma pelas tags hreflang).
(function () {
  var LANGS = ['pt', 'en', 'es', 'fr', 'de', 'it', 'nl', 'pl', 'cs', 'ru', 'uk', 'el', 'tr', 'ar', 'hi', 'id', 'vi', 'th', 'ja', 'ko', 'zh', 'zh-hant'];
  var KEY = 'nuvra-lang';
  function saved() { try { return localStorage.getItem(KEY); } catch (e) { return null; } }
  function save(v) { try { localStorage.setItem(KEY, v); } catch (e) { /* modo privado */ } }
  function fromBrowser() {
    var list = navigator.languages && navigator.languages.length ? navigator.languages : [navigator.language || ''];
    for (var i = 0; i < list.length; i++) {
      var tag = String(list[i]).toLowerCase(), base = tag.split('-')[0];
      if (base === 'zh') return /hant|-tw|-hk|-mo/.test(tag) ? 'zh-hant' : 'zh';
      if (LANGS.indexOf(base) >= 0) return base;
    }
    return 'en';
  }

  var isRoot = (document.documentElement.lang || '').indexOf('pt') === 0;
  var bot = /bot|crawl|spider|slurp|lighthouse|facebookexternalhit|embedly|preview/i.test(navigator.userAgent);
  if (isRoot && !bot) {
    var want = saved() || fromBrowser();
    if (want !== 'pt' && LANGS.indexOf(want) >= 0) {
      var page = location.pathname.replace(/^\/+/, '').replace(/^index(\.html)?$/, '');
      location.replace('/' + want + '/' + page + location.search + location.hash);
      return;
    }
  }

  document.addEventListener('click', function (e) {
    var t = e.target, a = t && t.closest ? t.closest('a[data-lang]') : null;
    if (a) { save(a.getAttribute('data-lang')); return; }
    // fecha o menu de idiomas ao clicar fora
    var open = document.querySelector('details.lang-menu[open]');
    if (open && !open.contains(t)) open.removeAttribute('open');
  });
  document.addEventListener('keydown', function (e) {
    if (e.key !== 'Escape') return;
    var open = document.querySelector('details.lang-menu[open]');
    if (open) { open.removeAttribute('open'); open.querySelector('summary').focus(); }
  });
})();
