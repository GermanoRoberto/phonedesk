// Nuvra Dock e Tiggo Notch: movimento do site. Sem biblioteca e sem nada de fora.
// Cada bloco só roda se a parte dele existir na página. "Menos movimento" no sistema deixa tudo parado.
(() => {
  const $ = (s, r = document) => r.querySelector(s);
  const $$ = (s, r = document) => [...r.querySelectorAll(s)];
  const html = document.documentElement;
  const still = matchMedia('(prefers-reduced-motion: reduce)').matches;
  const narrow = matchMedia('(max-width: 999px)').matches;
  const seen = (el, fn, opt = { rootMargin: '0px 0px -12% 0px' }) => {
    const o = new IntersectionObserver(es => es.forEach(e => fn(e.isIntersecting)), opt);
    o.observe(el);
    return o;
  };
  const once = (el, fn) => { const o = seen(el, v => { if (v) { o.disconnect(); fn(); } }); };
  // repete só com a página à vista
  const every = (fn, ms) => setInterval(() => { if (!document.hidden) fn(); }, ms);
  // linha de rolagem em que um passo da história vira o atual
  const band = (top, bottom) => ({ rootMargin: `-${top}% 0px -${bottom}% 0px` });

  /* ---------- Título da abertura, palavra por palavra ---------- */
  const hero = $('.hero');
  if (hero) {
    const h1 = $('h1', hero);
    // japonês, chinês e tailandês não separam palavras com espaço: o título entra por partes inteiras
    const whole = /^(ja|zh|th)/.test(html.lang);
    let i = 0;
    const wrap = text => {
      const w = document.createElement('span'), s = document.createElement('span');
      w.className = 'w'; s.textContent = text; s.style.setProperty('--i', i++);
      w.append(s);
      return w;
    };
    const split = node => {
      for (const c of [...node.childNodes]) {
        if (c.nodeType === 1) { split(c); continue; }
        const f = document.createDocumentFragment();
        c.data.split(/(\s+)/).forEach(t => f.append(t.trim() ? wrap(t) : t));
        c.replaceWith(f);
      }
    };
    if (whole) hero.classList.add('whole'); else split(h1);
    requestAnimationFrame(() => requestAnimationFrame(() => hero.classList.add('go')));
    setTimeout(() => hero.classList.add('live'), still ? 0 : 1800);
  }

  /* ---------- Entradas ao rolar ---------- */
  $$('.compare, .steps, .mini-grid, .cat-grid, .stats .wrap, .compat, .pills').forEach(g => {
    g.classList.add('kids', 'reveal');
    [...g.children].forEach((c, n) => c.style.setProperty('--n', n));
  });
  $$('.feature li').forEach(li => li.style.setProperty('--n', [...li.parentNode.children].indexOf(li)));
  $$('.reveal').forEach(el => once(el, () => el.classList.add('in')));

  /* ---------- Luz que segue o mouse nos cartões ---------- */
  $$('.compare > div, .step, .mini, .panel, .compat > div').forEach(c => {
    const l = document.createElement('span');
    l.className = 'lum';
    c.classList.add('spot');
    c.append(l);
    c.addEventListener('pointermove', e => {
      const r = c.getBoundingClientRect();
      c.style.setProperty('--x', `${e.clientX - r.left}px`);
      c.style.setProperty('--y', `${e.clientY - r.top}px`);
    });
  });

  /* ---------- Números que contam ---------- */
  if (!still) $$('.stat b').forEach(b => {
    if (!/^\d+$/.test(b.textContent)) return;
    const to = +b.textContent;
    once(b, () => {
      const t0 = performance.now();
      (function step(t) {
        const p = Math.min(1, Math.max(0, (t - t0) / 1100));
        b.textContent = Math.round(to * (1 - (1 - p) ** 4));
        if (p < 1) requestAnimationFrame(step);
      })(t0);
    });
  });

  /* ---------- Celulares que trocam de tela ---------- */
  const GLOWS = ['#2dd4bf', '#7c6cf5', '#f59e0b', '#f0609e', '#6ea8e8']; // Início, Atalhos, Desempenho, Mídia, Clima
  const pager = imgs => k => {
    const old = imgs.findIndex(x => x.classList.contains('on'));
    if (old === k) return;
    imgs.forEach((im, n) => { im.classList.toggle('was', n === old); im.classList.toggle('on', n === k); });
  };
  const press = (buttons, k) => buttons.forEach((b, n) => b.setAttribute('aria-pressed', String(n === k)));

  // abertura: passa pelas telas sozinho e acompanha o mouse
  const desk = $('.nuvra-hero .desk');
  if (desk) {
    const tabs = $$('.screen-tabs button', desk), imgs = $$('.screen img', desk), turn = pager(imgs);
    let cur = 0, t0 = Date.now();
    const go = k => { cur = k; t0 = Date.now(); turn(k); press(tabs, k); desk.style.setProperty('--glow', GLOWS[k]); };
    go(0);
    tabs.forEach((b, k) => b.addEventListener('click', () => go(k)));
    if (!still) every(() => { if (Date.now() - t0 >= 4200) go((cur + 1) % imgs.length); }, 100);
    hero.addEventListener('pointermove', e => {
      const r = hero.getBoundingClientRect();
      hero.style.setProperty('--mx', ((e.clientX - r.left) / r.width - .5).toFixed(3));
      hero.style.setProperty('--my', ((e.clientY - r.top) / r.height - .5).toFixed(3));
    });
  }

  // recursos: o celular fica parado e o texto passa ao lado
  const stage = $('.stage:not(.tstage)');
  if (stage) {
    const arts = $$('.story .feature'), rail = $$('.rail i', stage), turn = pager($$('.screen img', stage));
    const pick = k => {
      turn(k);
      stage.dataset.k = k;
      stage.style.setProperty('--glow', GLOWS[k]);
      arts.forEach((a, n) => a.classList.toggle('now', n === k));
      rail.forEach((r, n) => r.classList.toggle('on', n === k));
    };
    pick(0);
    arts.forEach((a, k) => seen(a, v => v && pick(k), narrow ? band(62, 36) : band(49, 49)));
  }

  // a tela vira o app aberto: Jogos (biblioteca e jogando), OBS, Discord e Spotify
  const live = $('.live-apps');
  if (live) {
    const buttons = $$('.live-list button', live), box = $('.live-stage', live), turn = pager($$('.screen img', live));
    const STEPS = [[0, '#f59e0b'], [0, '#ff7a45'], [1, '#ef4444'], [2, '#5865f2'], [3, '#1db954']]; // [botão, cor] de cada imagem
    let cur = 0, t0 = 0, visible = false;
    const go = k => {
      const [b, glow] = STEPS[k];
      cur = k; t0 = Date.now(); turn(k); press(buttons, b);
      box.dataset.k = b;
      live.style.setProperty('--glow', glow);
    };
    go(0);
    buttons.forEach((b, n) => b.addEventListener('click', () => { go(STEPS.findIndex(s => s[0] === n)); t0 += 8000; }));
    seen(box, v => { if (v && !visible) t0 = Date.now(); visible = v; }, { threshold: .4 });
    if (!still) every(() => { if (visible && Date.now() - t0 > (cur < 2 ? 3000 : 4800)) go((cur + 1) % STEPS.length); }, 200);
  }

  /* ---------- Efeitos presos à rolagem: --p vai de 0 a 1 ---------- */
  const lifts = $$('[data-p]');
  if (lifts.length) {
    let queued = false;
    const roll = () => {
      queued = false;
      lifts.forEach(el => {
        const top = el.getBoundingClientRect().top, h = innerHeight;
        const p = still ? 1 : Math.min(1, Math.max(0, (h * 1.02 - top) / (h * +el.dataset.p)));
        el.style.setProperty('--p', p.toFixed(3));
      });
    };
    const ask = () => { if (!queued) { queued = true; requestAnimationFrame(roll); } };
    addEventListener('scroll', ask, { passive: true });
    addEventListener('resize', ask);
    roll();
  }

  /* ---------- O menu mostra onde você está ---------- */
  $$('.nav a[href^="#"]').forEach(a => {
    const s = $(a.getAttribute('href'));
    if (s) seen(s, v => a.classList.toggle('here', v), band(45, 50));
  });

  /* ---------- Tiggo: hora, data e saudação de quem está visitando ---------- */
  // Os prints têm uma hora fixa. Aqui um texto cobre essa parte e mostra a hora do navegador. Medidas em pixels do print.
  if (html.classList.contains('tiggo')) {
    const HEADER = /^(agentes|ajustes|alertas|chat|ferramentas|foco|ia|meu-dia|musica)/;
    const kindOf = name => HEADER.test(name) ? 'bar' : /^(descanso|pilula)/.test(name) ? 'pill' : /^inicio/.test(name) ? 'card' : name === 'saudacao' ? 'hello' : '';
    const INSIDE = { bar: '<span></span><b></b>', pill: '<b></b>', card: '<b></b><span></span>', hello: '<b></b>' };
    const clocks = [];
    const cover = (host, url) => {
      const name = (url.match(/tiggo-([a-z-]+)\.webp/) || [])[1] || '', kind = kindOf(name);
      if (!kind) return;
      const el = document.createElement('div');
      el.className = `nowt nowt-${kind}`;
      el.dataset.of = name;
      el.innerHTML = INSIDE[kind];
      host.classList.add('has-now');
      host.append(el);
      clocks.push([kind, el]);
    };
    $$('.sc').forEach(s => cover(s, s.style.backgroundImage));
    $$('.lay > img, .shot > img, .studio-shot > img').forEach(im => cover(im.parentNode, im.getAttribute('src')));
    const word = (d, opt) => d.toLocaleDateString('pt-BR', opt).replace('.', '');
    const tick = () => {
      const d = new Date(), h = d.getHours();
      const time = `${String(h).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}`;
      const wd = word(d, { weekday: 'short' }), day = wd.charAt(0).toUpperCase() + wd.slice(1);
      const date = `${d.getDate()} ${word(d, { month: 'short' })}`;
      const hello = h >= 5 && h < 12 ? 'Bom dia' : h >= 12 && h < 18 ? 'Boa tarde' : 'Boa noite';
      clocks.forEach(([kind, el]) => {
        $('b', el).textContent = kind === 'hello' ? `${hello}, Ana` : time;
        if (kind === 'bar') $('span', el).textContent = `${day}, ${date}`;
        if (kind === 'card') $('span', el).innerHTML = `<i>${day}</i> ${date}`;
      });
    };
    tick();
    every(tick, 1000);
  }

  /* ---------- Tiggo: o notch da abertura ---------- */
  // tamanho em pixels do print, raio da borda e cor do brilho
  const shape = (el, [w, h, r, glow]) => { el.style.cssText = `--nw:${w}px;--nhv:${h}px;--nr:${r}px;--glow:${glow}`; };
  const scene = (scs, id) => scs.forEach(e => e.classList.toggle('on', e.dataset.s === id));
  const notch = $('.sky .notch');
  if (notch) {
    const S = {
      rest: [376, 72, 22, '#ffa94d'], home: [1080, 388, 60, '#a45cf0'], music: [1080, 430, 60, '#a45cf0'], pill: [464, 72, 22, '#c06cf0'],
      sign: [720, 304, 56, '#ffb866'], agent: [1080, 404, 60, '#ffa94d'], hi: [640, 148, 48, '#ff9a4d']
    };
    const mouse = $('.sky .mouse'), scs = $$('.sc', notch);
    const move = (x, y, o = 1) => {
      const k = parseFloat(getComputedStyle(notch.parentNode).getPropertyValue('--k'));
      mouse.style.opacity = o;
      mouse.style.transform = `translate(${x * k}px, ${y * k}px)`;
    };
    const set = s => { shape(notch, S[s]); scene(scs, s); hero.style.setProperty('--nh', `calc(${S[s][1]}px * var(--k))`); };
    // roteiro: [o que acontece, quanto tempo fica]
    const film = [
      [() => { set('rest'); move(300, 420, 0); }, 1500],
      [() => move(20, 30), 750],
      [() => set('home'), 3000],
      [() => set('music'), 3200],
      [() => { move(420, 480, 0); set('pill'); }, 2300],
      [() => set('sign'), 2700],
      [() => move(-90, 235), 900],
      [() => { move(300, 420, 0); set('rest'); }, 1100],
      [() => set('agent'), 1700],
      [() => move(-130, 285), 900],
      [() => notch.classList.add('hit'), 500],
      [() => { notch.classList.remove('hit'); move(300, 460, 0); set('hi'); }, 2500]
    ];
    let k = 0, next = 0, hold = false, tap = 0;
    if (still) set('home');
    else {
      film[0][0]();
      next = Date.now() + film[0][1];
      every(() => {
        if (hold || Date.now() < next) return;
        k = (k + 1) % film.length;
        film[k][0]();
        next = Date.now() + film[k][1];
      }, 50);
    }
    // com o mouse em cima ele abre, como no app; no toque, cada toque mostra uma tela
    notch.addEventListener('pointerenter', e => { if (e.pointerType === 'mouse') { hold = true; move(0, 0, 0); set('home'); } });
    notch.addEventListener('pointerleave', e => { if (e.pointerType === 'mouse') { hold = false; k = 3; set('pill'); next = Date.now() + 1500; } });
    const order = ['home', 'music', 'pill', 'sign', 'agent', 'hi'];
    notch.addEventListener('click', () => { tap = (tap + 1) % order.length; set(order[tap]); k = film.length - 1; next = Date.now() + 2600; });
  }

  /* ---------- Tiggo: o monitor fica parado e o notch muda ---------- */
  const mon = $('.tstage');
  if (mon) {
    // na ordem dos recursos da página: cena, tamanho, raio e cor
    const SCENES = [
      ['t-cmd', 1080, 388, 60, '#2ee6b4'], ['pill', 464, 72, 22, '#c06cf0'], ['t-dia', 1080, 800, 60, '#4f8ff0'], ['sign', 720, 304, 56, '#ffb866'],
      ['t-ag', 1080, 404, 60, '#ffa94d'], ['t-al', 1080, 718, 60, '#c06cf0'], ['t-fe', 1080, 716, 60, '#4f8ff0'], ['t-ch', 1080, 750, 60, '#ff9a4d']
    ];
    const arts = $$('.tstory .feature'), rail = $$('.rail i', mon), scs = $$('.sc', mon), nt = $('.notch', mon);
    let was = -1, timer;
    const show = ([id, ...size]) => { shape(nt, size); mon.style.setProperty('--glow', size[3]); scene(scs, id); };
    const pick = k => {
      if (k === was) return;
      was = k;
      show(SCENES[k]);
      arts.forEach((a, n) => a.classList.toggle('now', n === k));
      rail.forEach((r, n) => r.classList.toggle('on', n === k));
      clearTimeout(timer);
      // música: começa fechado, com o equalizador, e depois abre
      if (k === 1 && !still) timer = setTimeout(() => { if (was === 1) show(['t-mu', 1080, 430, 60, '#c06cf0']); }, 1500);
    };
    pick(0);
    arts.forEach((a, k) => seen(a, v => v && pick(k), narrow ? band(68, 30) : band(49, 49)));
  }

  /* ---------- Tiggo: a capa do disco muda a cor da página ---------- */
  const covers = $('.covers');
  if (covers) {
    const COLORS = ['#c678f5', '#2ee6b4', '#cfd3da'];
    const buttons = $$('button', covers), swaps = $$('.swap');
    let cur = 0, visible = false, t0 = 0;
    const go = k => {
      cur = k; t0 = Date.now(); press(buttons, k);
      swaps.forEach(s => $$('.lay', s).forEach((l, n) => l.classList.toggle('on', n === k)));
      if (visible) html.style.setProperty('--accent', COLORS[k]);
    };
    go(0);
    buttons.forEach((b, k) => b.addEventListener('click', () => { go(k); t0 += 6000; }));
    seen($('#cores'), v => { visible = v; if (v) go(cur); else html.style.removeProperty('--accent'); }, band(40, 40));
    if (!still) every(() => { if (visible && Date.now() - t0 > 3400) go((cur + 1) % COLORS.length); }, 200);
  }
})();
