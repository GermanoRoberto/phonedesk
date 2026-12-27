// Nuvra Dock: céu da tela Clima (sol, lua com fase real, nuvens, chuva, neve e raios) atrás dos cartões.
// Cada camada é desenhada uma vez num canvas; depois só o CSS desliza as camadas, sem redesenhar a cada quadro.
// Uso: nvWeatherSky(pagina, { code, isDay, empty, lite }). As nuvens (ceu-*.webp) guardam luz e transparência e são
// recoloridas para dia, noite e chuva.
(function () {
  'use strict';
  var CLOUDS = ['', 'poucas', 'parcial', 'fechado'];
  var images = {}, drawnKey = '', pending = null, flashTimer = 0, seed = 1;

  function rnd() { seed = (seed * 16807) % 2147483647; return seed / 2147483647; }

  function layer(w, h, scale) {
    var c = document.createElement('canvas');
    c.width = Math.ceil(w * scale); c.height = Math.ceil(h * scale);
    c.style.width = w + 'px'; c.style.height = h + 'px';
    var g = c.getContext('2d');
    g.scale(scale, scale);
    return { c: c, g: g };
  }

  function sky(code, isDay) {
    var snow = (code >= 71 && code <= 77) || code === 85 || code === 86;
    var storm = code >= 95;
    var rain = snow ? 0 : storm || code === 65 || code === 82 ? 1.6
      : code >= 51 && code <= 57 ? 0.5 : (code >= 61 && code <= 67) || (code >= 80 && code <= 82) ? 1 : 0;
    var cloud = rain || snow || code === 3 || (code >= 45 && code <= 48) ? 3 : code === 2 ? 2 : code === 1 ? 1 : 0;
    return { night: !isDay, cloud: cloud, rain: rain, snow: snow, storm: storm };
  }

  // idade da lua em dias (0 = nova, ~14,8 = cheia)
  function moonAge(ms) {
    var syn = 29.530588853;
    return ((((ms - Date.UTC(2000, 0, 6, 18, 14)) / 864e5) % syn) + syn) % syn;
  }
  // No hemisfério sul a parte iluminada fica do outro lado. O painel só conhece o fuso do celular.
  function southern() {
    var tz = '';
    try { tz = Intl.DateTimeFormat().resolvedOptions().timeZone || ''; } catch (_) {}
    return /^(Australia|Antarctica)\/|^America\/(Sao_Paulo|Bahia|Recife|Fortaleza|Maceio|Belem|Manaus|Cuiaba|Campo_Grande|Porto_Velho|Rio_Branco|Araguaina|Santarem|Eirunepe|Noronha|Argentina|Buenos_Aires|Montevideo|Asuncion|Santiago|Punta_Arenas|La_Paz|Lima)|^Africa\/(Johannesburg|Maputo|Harare|Luanda|Lusaka|Windhoek|Gaborone|Maseru|Mbabane|Blantyre)|^Pacific\/(Auckland|Fiji|Noumea|Port_Moresby)|^Indian\/(Antananarivo|Mauritius|Reunion)/.test(tz);
  }

  function drawSun(g, x, y, r) {
    var q = g.createRadialGradient(x, y, r * 0.7, x, y, r * 3);
    q.addColorStop(0, 'rgba(255,226,150,.7)'); q.addColorStop(0.28, 'rgba(255,214,130,.27)'); q.addColorStop(1, 'rgba(255,210,120,0)');
    g.fillStyle = q; g.fillRect(x - r * 3, y - r * 3, r * 6, r * 6);
    q = g.createRadialGradient(x - r * 0.2, y - r * 0.25, 0, x, y, r);
    q.addColorStop(0, '#fffdf0'); q.addColorStop(0.6, '#ffe89a'); q.addColorStop(1, '#ffc94a');
    g.fillStyle = q; g.beginPath(); g.arc(x, y, r, 0, 7); g.fill();
  }

  function drawMoon(g, x, y, r) {
    var turn = moonAge(Date.now()) / 29.530588853 * 2 * Math.PI, lit = (1 - Math.cos(turn)) / 2;
    var q = g.createRadialGradient(x, y, r * 0.8, x, y, r * 2.5);
    q.addColorStop(0, 'rgba(200,215,255,' + (0.12 + 0.3 * lit) + ')'); q.addColorStop(1, 'rgba(180,200,255,0)');
    g.fillStyle = q; g.fillRect(x - r * 2.5, y - r * 2.5, r * 5, r * 5);
    g.save();
    g.translate(x, y);
    if (southern()) g.rotate(Math.PI);
    g.fillStyle = 'rgba(70,82,122,.55)'; g.beginPath(); g.arc(0, 0, r, 0, 7); g.fill();
    // borda iluminada + terminador (meia elipse), por pontos
    var side = turn < Math.PI ? 1 : -1, i, a;
    g.beginPath();
    for (i = 0; i <= 40; i++) { a = -Math.PI / 2 + Math.PI * i / 40; g.lineTo(side * r * Math.cos(a), r * Math.sin(a)); }
    for (i = 40; i >= 0; i--) { a = -Math.PI / 2 + Math.PI * i / 40; g.lineTo(side * r * Math.cos(turn) * Math.cos(a), r * Math.sin(a)); }
    g.closePath(); g.clip();
    q = g.createRadialGradient(-r * 0.2, -r * 0.2, 0, 0, 0, r * 1.1);
    q.addColorStop(0, '#fbfaf2'); q.addColorStop(1, '#d5d9ea');
    g.fillStyle = q; g.fillRect(-r, -r, 2 * r, 2 * r);
    [[-0.35, -0.3, 0.3], [0.1, -0.42, 0.24], [0.38, -0.1, 0.21], [-0.45, 0.12, 0.24], [-0.08, 0.05, 0.17], [0.2, 0.42, 0.16], [-0.2, 0.55, 0.13]].forEach(function (m) {
      var s = g.createRadialGradient(m[0] * r, m[1] * r, 0, m[0] * r, m[1] * r, m[2] * r);
      s.addColorStop(0, 'rgba(150,160,190,.42)'); s.addColorStop(0.55, 'rgba(150,160,190,.28)'); s.addColorStop(1, 'rgba(150,160,190,0)');
      g.fillStyle = s; g.fillRect(-r, -r, 2 * r, 2 * r);
    });
    g.restore();
  }

  function stars(w, h, scale) {
    var l = layer(w, h, scale), i;
    seed = 5;
    for (i = 0; i < 70; i++) {
      l.g.fillStyle = 'rgba(255,255,255,' + (0.25 + 0.65 * rnd()) + ')';
      l.g.beginPath(); l.g.arc(rnd() * w, Math.pow(rnd(), 1.4) * h * 0.8, 0.4 + 0.7 * rnd(), 0, 7); l.g.fill();
    }
    return l.c;
  }

  // Recolore a imagem de luz (cinza) entre a cor da sombra e a da luz.
  function clouds(img, s, w, sunX, sunY, sunR) {
    var c = document.createElement('canvas');
    c.width = img.width; c.height = img.height;
    var g = c.getContext('2d');
    g.drawImage(img, 0, 0);
    var d = g.getImageData(0, 0, c.width, c.height), p = d.data, i, x, y, t, a;
    var wet = s.rain || s.snow;
    var tone = s.night ? (wet ? [[17, 23, 48], [88, 100, 146]] : [[24, 31, 64], [146, 158, 204]])
      : s.rain ? [[58, 70, 87], [150, 163, 181]] : s.cloud === 3 ? [[104, 120, 142], [206, 215, 226]] : [[150, 171, 203], [255, 255, 255]];
    var lo = 0, hi = 1;
    if (s.cloud === 3) { // céu fechado tem pouco contraste: estica a faixa de luz usada
      var v = [];
      for (i = 0; i < p.length; i += 404) if (p[i + 3] > 120) v.push(p[i] / 255);
      v.sort(function (m, n) { return m - n; });
      if (v.length > 10) { lo = v[Math.floor(v.length * 0.04)]; hi = Math.max(lo + 0.05, v[Math.floor(v.length * 0.97)]); }
    }
    var full = w * 1.06, k = img.width / full, sx = (sunX + w * 0.03) * k, sy = sunY * k, sr = sunR * 1.35 * k, left = img.width * 0.3;
    for (y = 0, i = 0; y < c.height; y++) for (x = 0; x < c.width; x++, i += 4) {
      a = p[i + 3];
      if (!a) continue;
      t = Math.min(1, Math.max(0, (p[i] / 255 - lo) / (hi - lo)));
      p[i] = tone[0][0] + (tone[1][0] - tone[0][0]) * t;
      p[i + 1] = tone[0][1] + (tone[1][1] - tone[0][1]) * t;
      p[i + 2] = tone[0][2] + (tone[1][2] - tone[0][2]) * t;
      if (s.cloud < 3) {
        var r = Math.sqrt((x - sx) * (x - sx) + (y - sy) * (y - sy)) / sr;
        if (r < 1) a *= 0.1 + 0.9 * r * r * r; // o sol e a lua continuam visíveis
        if (x < left) a *= 0.42 + 0.58 * Math.pow(x / left, 3); // e a temperatura, legível
        p[i + 3] = a;
      }
    }
    g.putImageData(d, 0, 0);
    c.style.width = full + 'px'; c.style.height = full * img.height / img.width + 'px'; c.style.left = -w * 0.03 + 'px';
    c.className = 'wx-cloud';
    return c;
  }

  // Camada de gotas ou flocos com o dobro da altura: a metade de cima repete a de baixo, então o laço não tem emenda.
  function drops(w, h, scale, o) {
    var tw = w + 140, l = layer(tw, h * 2, scale), g = l.g, i, n;
    seed = o.seed;
    for (i = 0; i < o.count; i++) {
      var x = rnd() * tw, y0 = rnd() * h, len = o.len * (0.7 + 0.6 * rnd()), al = o.alpha * (0.6 + 0.4 * rnd());
      for (n = -1; n < 2; n++) {
        var y = y0 + n * h;
        if (!o.len) { g.fillStyle = 'rgba(255,255,255,' + al + ')'; g.beginPath(); g.arc(x, y, o.width, 0, 7); g.fill(); continue; }
        var q = g.createLinearGradient(x, y, x - 0.1 * len, y + len);
        q.addColorStop(0, 'rgba(200,222,255,0)'); q.addColorStop(1, 'rgba(226,238,255,' + o.alpha + ')');
        g.strokeStyle = q; g.lineWidth = o.width; g.lineCap = 'round';
        g.beginPath(); g.moveTo(x, y); g.lineTo(x - 0.1 * len, y + len); g.stroke();
      }
    }
    l.c.className = 'wx-drops';
    l.c.style.left = '-70px';
    l.c.style.setProperty('--wx-dx', (o.len ? -0.1 : 0.08) * h + 'px');
    l.c.style.setProperty('--wx-t', o.time + 's');
    return l.c;
  }

  function flash(fx, page) {
    clearTimeout(flashTimer);
    flashTimer = setTimeout(function () {
      var el = fx.querySelector('.wx-flash');
      if (!el) return;
      if (page.classList.contains('wx-on') && !document.hidden) {
        el.classList.remove('go'); void el.offsetWidth; el.classList.add('go');
      }
      flash(fx, page);
    }, 15000 + Math.random() * 25000);
  }

  window.nvWeatherSky = function (page, o) {
    var fx = page && page.querySelector('.rd-wx-fx');
    if (!fx) return;
    pending = o;
    var w = fx.clientWidth, h = fx.clientHeight;
    if (!w || !h) return;
    var s = o.empty ? { night: true, cloud: 2 } : sky(Number(o.code || 0), o.isDay !== false);
    var box = fx.getBoundingClientRect();
    var cards = o.empty ? [] : Array.prototype.map.call(page.querySelectorAll('.rd-wx-card, .rd-wx-m div'), function (el) {
      var b = el.getBoundingClientRect();
      return { x: Math.round(b.left - box.left), y: Math.round(b.top - box.top), w: Math.round(b.width), h: Math.round(b.height), r: parseFloat(getComputedStyle(el).borderTopLeftRadius) || 0 };
    }).filter(function (c) { return c.w && c.h; });
    var img = null;
    if (s.cloud) {
      img = images[s.cloud];
      if (!img) {
        img = images[s.cloud] = new Image();
        img.onload = function () { if (pending) window.nvWeatherSky(page, pending); };
        img.src = '/panel/ceu-' + CLOUDS[s.cloud] + '.webp';
      }
    }
    var ready = !!(img && img.complete && img.naturalWidth);
    var body = !o.empty && s.cloud < 3; // sol ou lua à vista
    var key = JSON.stringify([s, w, h, !!o.lite, !!o.empty, ready, body && s.night ? Math.floor(Date.now() / 216e5) : 0, cards]);
    if (key === drawnKey) return;
    drawnKey = key;

    clearTimeout(flashTimer);
    fx.textContent = '';
    var add = function (el) { fx.appendChild(el); return el; };
    var dpr = Math.min(2, window.devicePixelRatio || 1);
    var r = Math.max(34, Math.min(56, Math.min(w, h) * 0.112)), x = w * 0.71, y = r + 6;

    if (s.night && s.cloud < 3) add(stars(w, h, dpr));
    var astro = null;
    if (body) {
      astro = layer(w, Math.min(h, y + r * 3), dpr);
      (s.night ? drawMoon : drawSun)(astro.g, x, y, r);
      add(astro.c);
    }
    if (ready) add(clouds(img, s, w, body ? x : -1e4, y, r));
    if (s.snow) {
      if (!o.lite) add(drops(w, h, 1.5, { count: 60, len: 0, width: 1.1, alpha: 0.55, time: 14, seed: 5 }));
      add(drops(w, h, o.lite ? 1 : 1.5, { count: 34, len: 0, width: 2.2, alpha: 0.85, time: 8, seed: 9 }));
    } else if (s.rain) {
      var k = s.rain * w / 915 * (o.lite ? 0.6 : 1), sc = o.lite ? 1 : 1.5;
      if (!o.lite) add(drops(w, h, sc, { count: 120 * k, len: 16, width: 0.8, alpha: 0.42, time: 1.05, seed: 5 }));
      add(drops(w, h, sc, { count: 60 * k, len: 32, width: 1.2, alpha: 0.62, time: 0.72, seed: 9 }));
      add(drops(w, h, sc, { count: 20 * k, len: 56, width: 1.9, alpha: 0.72, time: 0.5, seed: 13 }));
    }
    if (s.storm && !o.lite) { add(document.createElement('i')).className = 'wx-flash'; flash(fx, page); }

    // Vidro dos cartões: o mesmo céu por cima das camadas, só na área de cada cartão, para o texto continuar legível.
    var bg = getComputedStyle(page).backgroundImage;
    cards.forEach(function (c) {
      var v = add(document.createElement('i'));
      v.className = 'wx-veil';
      v.style.cssText = 'left:' + c.x + 'px;top:' + c.y + 'px;width:' + c.w + 'px;height:' + c.h + 'px;border-radius:' + c.r + 'px;background-size:' + w + 'px ' + h + 'px;background-position:' + -c.x + 'px ' + -c.y + 'px';
      v.style.backgroundImage = bg;
    });
    if (astro && cards.length) { // sol e lua quase nítidos por trás do vidro
      var gl = layer(w, Math.min(h, y + r * 3), dpr), g = gl.g;
      g.beginPath();
      cards.forEach(function (c) {
        var a = Math.min(c.r, c.w / 2, c.h / 2);
        g.moveTo(c.x + a, c.y);
        g.arcTo(c.x + c.w, c.y, c.x + c.w, c.y + c.h, a); g.arcTo(c.x + c.w, c.y + c.h, c.x, c.y + c.h, a);
        g.arcTo(c.x, c.y + c.h, c.x, c.y, a); g.arcTo(c.x, c.y, c.x + c.w, c.y, a);
        g.closePath();
      });
      g.clip();
      g.globalAlpha = 0.6;
      if ('filter' in g) g.filter = 'blur(' + 2.5 * dpr + 'px)';
      g.drawImage(astro.c, 0, 0, w, Math.min(h, y + r * 3));
      add(gl.c);
    }
    if (s.rain && !o.lite) {
      seed = 77;
      cards.forEach(function (c) {
        for (var i = 0, n = Math.max(1, Math.round(c.w / 90)); i < n; i++) {
          var e = add(document.createElement('i'));
          e.className = 'wx-splash';
          e.style.left = c.x + 12 + rnd() * (c.w - 24) + 'px';
          e.style.top = c.y + 'px';
          e.style.animationDelay = -rnd() + 's';
          e.style.animationDuration = 0.7 + 0.6 * rnd() + 's';
        }
      });
    }
  };
})();
