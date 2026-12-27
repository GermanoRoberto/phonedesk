// Troca entre Nuvra Dock e Tiggo Notch: a página nova se abre em círculo a partir de onde a pessoa clicou.
// Carrega no <head> porque o evento pagereveal acontece antes do primeiro desenho da página.
// Navegador sem View Transitions entre páginas só navega, como sempre.
(function () {
  var KEY = 'nuvra-iris', html = document.documentElement;
  document.addEventListener('click', function (e) {
    var a = e.target.closest && e.target.closest('a[href]');
    if (!a || a.origin !== location.origin) return;
    if ((a.pathname === '/tiggo') === html.classList.contains('tiggo')) return; // mesma parte do site
    var r = a.getBoundingClientRect();
    // clique pelo teclado não traz posição: usa o centro do link
    var x = e.clientX || r.left + r.width / 2, y = e.clientY || r.top + r.height / 2;
    try { sessionStorage.setItem(KEY, Math.round(x) + ',' + Math.round(y)); } catch (err) { /* modo privado */ }
  });
  window.addEventListener('pagereveal', function (e) {
    var at = null;
    try { at = sessionStorage.getItem(KEY); sessionStorage.removeItem(KEY); } catch (err) { /* modo privado */ }
    if (!at || !e.viewTransition) return;
    at = at.split(',');
    html.style.setProperty('--tx', at[0] + 'px');
    html.style.setProperty('--ty', at[1] + 'px');
    html.classList.add('iris');
    var done = function () { html.classList.remove('iris'); };
    e.viewTransition.finished.then(done, done);
  });
})();
