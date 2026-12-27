// Nuvra Dock: interações do site (temas, download, perguntas). As animações ficam em motion.js.
// Nada é enviado para fora da página.
(() => {
  const htmlLang = document.documentElement.lang || 'en';
  const lang = htmlLang.startsWith('pt') ? 'pt' : 'en'; // nomes dos temas: português ou inglês (como no app)
  const say = document.body.dataset; // textos do idioma da página (gerados por site-src/build.mjs)
  const reduce = matchMedia('(prefers-reduced-motion: reduce)').matches;

  /* ---------- Temas: mesmas paletas do app ---------- */
  const T = {
    'standby-oled':  ['OLED StandBy',   '#000000', '#000000', '#ffffff', '#94a3b8', '#86efac', '#2dd4bf', '#ffffff', 6, '#ffffff', 18, 300],
    'cobalt-desk':   ['Cobalt Desk',    '#050c1f', '#0b1e42', '#f8fafc', '#93c5fd', '#38bdf8', '#0ea5e9', '#1e3a8a', 24, '#60a5fa', 18, 500],
    'carbon-pro':    ['Carbon Pro',     '#11151d', '#1e2533', '#f1f5f9', '#94a3b8', '#34d399', '#10b981', '#334155', 28, '#94a3b8', 14, 400],
    'amber-night':   ['Amber Desk',     '#120b07', '#26150b', '#fef3c7', '#d6a87c', '#fbbf24', '#f59e0b', '#78350f', 22, '#fbbf24', 18, 600],
    'nordic-light':  ['Nordic Light',   '#f1f5f9', '#e2e8f0', '#0f172a', '#475569', '#0284c7', '#0284c7', '#ffffff', 88, '#cbd5e1', 16, 300],
    'crimson-studio':['Crimson Studio', '#16070b', '#2d0c17', '#fff1f2', '#fda4af', '#fb7185', '#f43f5e', '#881337', 24, '#fb7185', 18, 500],
    'forest-moss':   ['Forest Moss',    '#06130e', '#0d261c', '#ecfdf5', '#6ee7b7', '#6ee7b7', '#10b981', '#065f46', 24, '#34d399', 18, 600],
    'sunset-slate':  ['Sunset Slate',   '#0f172a', '#241a33', '#f8fafc', '#cbd5e1', '#f9a8d4', '#f9a8d4', '#1e293b', 32, '#475569', 20, 500],
    'aurora-teal':   ['Aurora Boreal',  '#031316', '#082c2c', '#ecfeff', '#67e8f9', '#2dd4bf', '#14b8a6', '#0d9488', 18, '#2dd4bf', 18, 300],
    'cyber-violet':  ['Cyber Violet',   '#0e0b14', '#17121f', '#faf5ff', '#c4b5fd', '#c4b5fd', '#c4b5fd', '#2a2338', 55, '#3b3350', 18, 300],
    'espresso-gold': ['Espresso Gold',  '#0f0b08', '#241911', '#fefce8', '#d6bc98', '#facc15', '#eab308', '#713f12', 22, '#facc15', 18, 500],
    'tokyo-sakura':  ['Tokyo Sakura',   '#141018', '#2a1829', '#fdf2f8', '#f9a8d4', '#f472b6', '#ec4899', '#9d174d', 20, '#f472b6', 18, 600],
    'ocean-mint':    ['Ocean Mint',     '#06121f', '#0b1d2e', '#f0f9ff', '#94b8cc', '#5eead4', '#5eead4', '#0f2a3f', 55, '#1e3a52', 18, 300],
    'solar-coral':   ['Solar Coral',    '#140c0a', '#1f1310', '#fff7ed', '#d6b8a3', '#fb923c', '#fb923c', '#2a1a14', 60, '#4a2c22', 18, 500],
    'monochrome-ink':['Mono Ink',       '#000000', '#141414', '#ffffff', '#a1a1aa', '#e4e4e7', '#d4d4d8', '#ffffff', 8, '#ffffff', 16, 400],
    'matcha-cream':  ['Matcha Cream',   '#f5f3ec', '#e7e4d8', '#1c241b', '#52634f', '#15803d', '#16a34a', '#ffffff', 86, '#cbd5c0', 16, 500],
    'paper-eink':    ['Paper E-Ink',    '#f2efe9', '#e7e2d8', '#18181b', '#52525b', '#18181b', '#18181b', '#e7e2d8', 85, '#d4cfc4', 14, 500],
    'crt-terminal':  ['Retro CRT',      '#040a04', '#040a04', '#86efac', '#22c55e', '#4ade80', '#22c55e', '#166534', 18, '#4ade80', 12, 400],
    'gaming-hud':    ['Gaming HUD',     '#0b0d12', '#121620', '#f8fafc', '#94a3b8', '#e2e8f0', '#22d3ee', '#1e293b', 36, '#334155', 14, 500],
    'vidro-liquido': [lang === 'pt' ? 'Vidro Líquido' : 'Liquid Glass', '#111827', '#111827', '#ffffff', '#cbd5e1', '#ffffff', '#e2e8f0', '#ffffff', 10, '#ffffff', 26, 300],
    'expressivo':    [lang === 'pt' ? 'Expressivo' : 'Expressive', '#1a1523', '#1a1523', '#f5eefc', '#cbb8e6', '#e9d5ff', '#c084fc', '#3b2b52', 60, '#3b2b52', 28, 600],
    'brutalista':    [lang === 'pt' ? 'Brutalista' : 'Brutalist', '#f4efe3', '#f4efe3', '#111111', '#3f3f3f', '#111111', '#ff5a1f', '#ffffff', 95, '#111111', 10, 700],
    'malha-aurora':  [lang === 'pt' ? 'Malha Aurora' : 'Aurora Mesh', '#070a14', '#070a14', '#f8fafc', '#a5b4fc', '#f8fafc', '#34d399', '#0f172a', 45, '#ffffff', 20, 300]
  };
  // Versões coloridas (chave "Cores vibrantes" do Studio)
  const V = {
    'sunset-slate':  ['#0f172a', '#3b1d5e', '#f8fafc', '#cbd5e1', '#f472b6', '#38bdf8', '#1e1b4b', 32, '#c084fc'],
    'cyber-violet':  ['#0c0617', '#200f3d', '#faf5ff', '#c4b5fd', '#c084fc', '#a855f7', '#6d28d9', 22, '#c084fc'],
    'ocean-mint':    ['#041221', '#0a2940', '#f0f9ff', '#7dd3fc', '#5eead4', '#38bdf8', '#0369a1', 20, '#5eead4'],
    'solar-coral':   ['#170a09', '#301410', '#fff7ed', '#fdba74', '#fb7185', '#f97316', '#9a3412', 22, '#fb7185'],
    'gaming-hud':    ['#090514', '#1b0a2e', '#f8fafc', '#a78bfa', '#22d3ee', '#f43f5e', '#1e1b4b', 36, '#f43f5e'],
    'vidro-liquido': ['#1e1b4b', '#0e7490', '#ffffff', '#e0e7ff', '#ffffff', '#f0abfc', '#ffffff', 12, '#ffffff'],
    'malha-aurora':  ['#070a14', '#070a14', '#f8fafc', '#c4b5fd', '#f8fafc', '#34d399', '#0f172a', 40, '#ffffff']
  };
  const rgba = (hex, a) => { const n = parseInt(hex.slice(1), 16); return `rgba(${n >> 16 & 255},${n >> 8 & 255},${n & 255},${a})`; };
  const demo = document.querySelector('.demo');
  const list = document.querySelector('.theme-list');
  const vib = document.querySelector('#vibrant');
  let theme = 'standby-oled';
  let firstPaint = true;
  // A troca de tema abre em círculo: a tela nova entra por cima da antiga, a partir do botão escolhido.
  function nextScreen() {
    const old = demo.querySelector('.demo-screen:last-of-type');
    demo.querySelectorAll('.demo-screen').forEach(x => { if (x !== old) x.remove(); });
    old.classList.remove('open');
    if (firstPaint || reduce) { firstPaint = false; return old; }
    const nu = old.cloneNode(true);
    const box = demo.getBoundingClientRect(), from = list.querySelector(`[data-t="${theme}"]`).getBoundingClientRect();
    nu.style.setProperty('--cx', `${Math.max(0, Math.min(box.width, from.left - box.left))}px`);
    nu.style.setProperty('--cy', `${Math.max(0, Math.min(box.height, from.top - box.top))}px`);
    nu.classList.add('open');
    nu.addEventListener('animationend', () => { old.remove(); nu.classList.remove('open'); }, { once: true });
    demo.append(nu);
    return nu;
  }
  function applyTheme() {
    if (!demo) return;
    const t = T[theme];
    let [, bg1, bg2, text, muted, clock, accent, card, op, border] = t;
    const radius = t[10], weight = t[11];
    if (vib && vib.checked && V[theme]) [bg1, bg2, text, muted, clock, accent, card, op, border] = V[theme];
    demo.closest('.themes').style.setProperty('--glow', accent);
    const s = nextScreen().style;
    s.setProperty('--t-bg', bg1 === bg2 ? bg1 : `linear-gradient(135deg, ${bg1}, ${bg2})`);
    s.setProperty('--t-text', text); s.setProperty('--t-muted', muted); s.setProperty('--t-clock', clock);
    s.setProperty('--t-accent', accent); s.setProperty('--t-card', rgba(card, Math.max(.04, op / 100)));
    s.setProperty('--t-border', rgba(border, op > 60 ? .9 : .14)); s.setProperty('--t-radius', `${radius / 10}cqi`);
    s.setProperty('--t-weight', weight);
    if (vib) vib.disabled = !V[theme];
    list.querySelectorAll('button').forEach(b => b.setAttribute('aria-pressed', String(b.dataset.t === theme)));
  }
  let touring = true; // passeia pelos temas até a pessoa escolher um
  if (list) {
    for (const [id, t] of Object.entries(T)) {
      const b = document.createElement('button');
      b.type = 'button'; b.dataset.t = id;
      b.innerHTML = `<i style="background:linear-gradient(135deg, ${t[1]} 0 50%, ${t[5]} 50% 100%)"></i>${t[0]}`;
      b.addEventListener('click', () => { touring = false; theme = id; applyTheme(); });
      list.append(b);
    }
    vib && vib.addEventListener('change', () => { touring = false; applyTheme(); });
    applyTheme();
    const tour = ['cobalt-desk', 'brutalista', 'tokyo-sakura', 'crt-terminal', 'solar-coral', 'matcha-cream', 'cyber-violet', 'standby-oled'];
    let step = 0, visible = false;
    if ('IntersectionObserver' in window && !reduce) {
      new IntersectionObserver(es => { visible = es[es.length - 1].isIntersecting; }, { threshold: .6 }).observe(demo);
      setInterval(() => {
        if (!visible || !touring || document.hidden) return;
        theme = tour[step++ % tour.length]; applyTheme();
      }, 2600);
    }
  }
  // Relógio de verdade no celular dos temas
  function tick() {
    if (!demo) return;
    const d = new Date();
    const hh = String(d.getHours()).padStart(2, '0'), mm = String(d.getMinutes()).padStart(2, '0');
    demo.querySelectorAll('.demo-clock').forEach(el => { el.innerHTML = `${hh}<i>:</i>${mm}`; });
    const loc = htmlLang === 'en' ? 'en-US' : htmlLang;
    const wd = d.toLocaleDateString(loc, { weekday: 'long' });
    const rest = d.toLocaleDateString(loc, { day: 'numeric', month: 'long' });
    const sep = /^(ja|zh|ko)/.test(loc) ? ' ' : /^ar/.test(loc) ? '، ' : ', ';
    demo.querySelectorAll('.demo-date').forEach(el => { el.innerHTML = `<b>${wd.charAt(0).toUpperCase() + wd.slice(1)}</b>${sep}${rest}`; });
  }
  tick(); setInterval(tick, 10000);

  /* ---------- Download: sistema do visitante ---------- */
  const ua = navigator.userAgent;
  const os = /Windows/i.test(ua) ? 'win' : /Mac OS X|Macintosh/i.test(ua) ? 'mac' : /Linux|X11/i.test(ua) && !/Android/i.test(ua) ? 'linux' : 'win';
  const osTabs = [...document.querySelectorAll('.os-tabs button')];
  const cmd = document.querySelector('.cmd code');
  function pickOs(k) {
    const b = osTabs.find(x => x.dataset.os === k) || osTabs[0];
    osTabs.forEach(x => x.setAttribute('aria-selected', String(x === b)));
    if (cmd) cmd.textContent = b.dataset.cmd;
  }
  osTabs.forEach(b => b.addEventListener('click', () => pickOs(b.dataset.os)));
  pickOs(os === 'linux' ? 'mac' : os);
  const osName = { win: 'Windows', mac: 'macOS', linux: 'Linux' }[os];
  const mobile = /Android|iPhone|iPad|Mobile/i.test(ua);
  if (!mobile) document.querySelectorAll('[data-os-label]').forEach(el => {
    el.textContent = (say.downloadFor || 'Free download for {os}').replace('{os}', osName);
  });
  const copy = document.querySelector('.cmd button');
  copy && copy.addEventListener('click', async () => {
    try { await navigator.clipboard.writeText(cmd.textContent); copy.textContent = say.copied; }
    catch { copy.textContent = say.copyFail; }
    setTimeout(() => { copy.textContent = say.copy; }, 1800);
  });

  /* ---------- Link direto para uma pergunta: já abre a resposta ---------- */
  const openAnswer = hash => {
    const el = hash.length > 1 && document.getElementById(hash.slice(1));
    if (el && el.tagName === 'DETAILS') el.open = true;
  };
  openAnswer(location.hash);
  document.addEventListener('click', e => {
    const a = e.target.closest('a[href*="#"]');
    if (a && a.pathname === location.pathname) openAnswer(a.hash);
  });
})();
