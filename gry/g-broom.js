'use strict';
// ── Lot na miotle ── czarownica leci przez nocne niebo: zbiera gwiazdki, omija wieże, nietoperze i burze
function broom() {
  const W = 640, H = 400, GND = 36;
  const keys = { l: 0, r: 0, u: 0, d: 0 };
  const mk = (label, k) => {
    const b = el('button', 'btn pad', label);
    b.onpointerdown = e => { e.preventDefault(); if (state !== 'run') { go(); return; } keys[k] = 1; ptr = null; };
    b.onpointerup = b.onpointerleave = b.onpointercancel = () => keys[k] = 0;
    b.oncontextmenu = e => e.preventDefault(); return b;
  };
  const act = (label, fn, cls) => { const b = el('button', 'btn pad' + (cls ? ' ' + cls : ''), label); b.onpointerdown = e => { e.preventDefault(); if (state !== 'run') { go(); return; } fn(); }; b.oncontextmenu = e => e.preventDefault(); return b; };
  const cb = canvasBox(W, H, [mk('◀', 'l'), mk('▲', 'u'), mk('▼', 'd'), mk('▶', 'r'), act('✦', () => boost(), 'primary')]);
  const ctx = cb.ctx;
  const SKY = [['#1a1033', '#5a2a5a'], ['#080b1c', '#1a2448'], ['#2a1840', '#e0805a']];
  let P, obs, stars, pus, fx, pops, state, score, lives, magic, boostT, dist, scroll, nextAt, spawnN, ptr, tNow = 0, shake = 0, msg, winT = 0, theme = 0;

  function off(w, h, draw) { const c = document.createElement('canvas'); c.width = w; c.height = h; draw(c.getContext('2d')); return c; }
  const BG = [
    off(1280, H, g => { g.fillStyle = '#2a1f4a'; g.beginPath(); g.moveTo(0, H); for (let x = 0; x <= 1280; x += 20) g.lineTo(x, H - 120 - Math.sin(x / 1280 * Math.PI * 4) * 40 - Math.sin(x / 1280 * Math.PI * 10) * 14); g.lineTo(1280, H); g.fill(); }),
    off(1280, H, g => {
      g.fillStyle = '#17112e'; g.fillRect(0, H - 40, 1280, 40);
      for (let i = 0; i < 26; i++) { const x = i * 50 + (i * 37 % 20), h = 50 + (i * 53 % 50); g.fillStyle = '#17112e'; g.beginPath(); g.moveTo(x, H - 36); g.lineTo(x + 18, H - 36 - h); g.lineTo(x + 36, H - 36); g.fill(); g.beginPath(); g.moveTo(x + 4, H - 36 - h * .45); g.lineTo(x + 18, H - 36 - h * 1.15); g.lineTo(x + 32, H - 36 - h * .45); g.fill(); }
    })
  ];
  const STARS = Array.from({ length: 70 }, (_, i) => ({ x: (i * 97) % W, y: (i * 53) % (H - 120), z: .3 + (i % 5) / 6, p: i }));
  const CLOUDS = Array.from({ length: 6 }, (_, i) => ({ x: i * 120, y: 40 + (i * 61) % 180, s: .6 + (i % 3) * .3 }));

  function info() { $('#info').textContent = tr('Wynik ', 'Score ') + score + ' · ' + tr('rekord ', 'best ') + best('miotla', score); }
  function fresh() {
    P = { x: 130, y: H / 2, vx: 0, vy: 0, inv: 0, ph: 0 }; obs = []; stars = []; pus = []; fx = []; pops = []; score = 0; lives = 3; magic = 0; boostT = 0; dist = 0; scroll = 0; nextAt = 500; spawnN = 0; ptr = null; msg = null; shake = 0; state = 'ready'; theme = 0; info();
  }
  function go() { if (state === 'ready') state = 'run'; else if (state === 'over') { fresh(); state = 'run'; } }
  function say(t, d = 2) { msg = { t, d }; }
  const R = (a, b) => a + Math.random() * (b - a);
  function burst(x, y, cols, n = 8, sp = 90) { for (let i = 0; i < n; i++) { const a = Math.random() * 6.3, v = sp * (.3 + Math.random()); fx.push({ x, y, vx: Math.cos(a) * v, vy: Math.sin(a) * v, t: 0, life: .35 + Math.random() * .4, col: cols[i % cols.length] }); } }
  function pop(x, y, txt) { pops.push({ x, y, t: 0, txt }); }
  function boost() { if (state !== 'run' || boostT > 0) return; if (magic < 12) { say(tr('Zbierz 12 gwiazdek, by użyć magii', 'Collect 12 stars to use magic'), 1.4); return; } magic = 0; boostT = 4; say(tr('Magiczny pęd!', 'Magic rush!'), 1.2); burst(P.x, P.y, ['#ffd23f', '#ff9a3c', '#fff'], 18, 160); }

  // ── generowanie przeszkód ──
  function starLine(x, y, n, amp) { for (let i = 0; i < n; i++) stars.push({ x: x + i * 34, y: y + Math.sin(i / (n - 1 || 1) * Math.PI) * -amp, ph: i }); }
  function spawn() {
    spawnN++; const x = W + 60, r = Math.random(), sc = dist / 1000;
    if (spawnN % 9 === 0) pus.push({ x: x + 200, y: R(110, 280), k: Math.random() < .5 ? 'shield' : 'heart' });
    if (r < .25) { starLine(x, R(100, 290), 7, R(20, 60)); }
    else if (r < .55) {
      const gap = Math.max(120, 175 - sc * 4), top = R(60, H - GND - gap - 80), bot = H - GND - top - gap;
      obs.push({ k: 'hang', x, y: 0, w: 46, h: top }, { k: 'tower', x, y: H - GND - bot, w: 46, h: bot });
      starLine(x - 20, H - GND - bot - gap / 2, 3, 0);
    } else if (r < .75) { const n = 2 + (Math.random() * 2 | 0); for (let i = 0; i < n; i++) obs.push({ k: 'bat', x: x + i * 90, y: R(90, 280), r: 13, ph: Math.random() * 6, a: R(25, 55), vx: R(40, 90) }); starLine(x + 20, R(110, 270), 4, 30); }
    else if (r < .9) { const y = R(60, 150); obs.push({ k: 'storm', x, y, r: 36, t: R(0, 1.6) }); starLine(x - 40, y + 140, 5, 20); }
    else { const h = R(110, 230); obs.push({ k: 'tower', x, y: H - GND - h, w: 46, h }); starLine(x - 30, H - GND - h - 80, 5, 40); }
  }
  function hurt() {
    if (state !== 'run' || P.inv > 0 || boostT > 0) return;
    if (P.shield) { P.shield = false; P.inv = 1; burst(P.x, P.y, ['#8fdcff', '#fff'], 14, 130); return; }
    lives--; shake = .35; P.inv = 2.2; burst(P.x, P.y, ['#ffd2a3', '#f08a24', '#fff'], 14, 140); P.vy = -120;
    if (lives <= 0) { state = 'over'; winT = 0; best('miotla', score); info(); }
  }
  function update(dt) {
    tNow += dt;
    fx.forEach(p => { p.t += dt; p.x += p.vx * dt; p.y += p.vy * dt; p.vx *= .94; p.vy *= .94; }); fx = fx.filter(p => p.t < p.life);
    pops.forEach(p => { p.t += dt; p.y -= 30 * dt; }); pops = pops.filter(p => p.t < .9);
    if (shake > 0) shake -= dt; if (msg && (msg.d -= dt) <= 0) msg = null;
    if (state === 'over') winT += dt;
    if (state !== 'run') return;
    const rush = boostT > 0; if (rush) boostT -= dt;
    const vs = Math.min(400, 200 + dist * .011) * (rush ? 1.6 : 1); scroll += vs * dt; dist += vs * dt;
    theme = Math.floor(dist / 9000) % 3;
    if (P.inv > 0) P.inv -= dt;
    // sterowanie
    let tx = 0, ty = 0;
    if (ptr) { const dx = ptr.x - P.x, dy = ptr.y - P.y; tx = Math.max(-1, Math.min(1, dx / 40)); ty = Math.max(-1, Math.min(1, dy / 40)); }
    else { tx = keys.r - keys.l; ty = keys.d - keys.u; }
    P.vx += (tx * 190 - P.vx) * Math.min(1, dt * 9); P.vy += (ty * 250 - P.vy) * Math.min(1, dt * 9);
    P.x = Math.max(50, Math.min(W * .62, P.x + P.vx * dt)); P.y = Math.max(24, Math.min(H - GND - 18, P.y + P.vy * dt)); P.ph += dt;
    if (Math.random() < dt * 50) fx.push({ x: P.x - 34, y: P.y + 12 + R(-3, 3), vx: -60 - vs * .2, vy: R(-12, 12), t: 0, life: .5, col: rush ? ['#ffd23f', '#ff7a1a', '#fff'][Math.random() * 3 | 0] : '#ffb25f' });
    if (scroll > nextAt) { spawn(); scroll = 0; nextAt = Math.max(260, 440 - dist * .018); }
    // obiekty
    for (const o of obs) {
      o.x -= (vs + (o.vx || 0)) * dt;
      if (o.k === 'bat') o.y += Math.sin(tNow * 4 + o.ph) * o.a * dt * 2.4;
      if (o.k === 'storm') o.t += dt;
      let hit = false;
      if (o.k === 'tower' || o.k === 'hang') hit = P.x + 11 > o.x && P.x - 11 < o.x + o.w && P.y + 12 > o.y && P.y - 12 < o.y + o.h;
      else if (o.k === 'bat') hit = Math.hypot(P.x - o.x, P.y - o.y) < o.r + 11;
      else if (o.k === 'storm') { const z = (o.t % 2.2) > 1.7; o.zap = z; hit = z && (Math.hypot(P.x - o.x, P.y - o.y) < o.r + 8 || (Math.abs(P.x - o.x) < 16 && P.y > o.y)); }
      if (hit) hurt();
    }
    obs = obs.filter(o => o.x > -120 && !(o.k === 'bat' && o.x < -60));
    for (const s of stars) {
      s.x -= vs * dt;
      const d = Math.hypot(P.x - s.x, P.y - s.y), mag = rush ? 150 : 0;
      if (mag && d < mag) { s.x += (P.x - s.x) * Math.min(1, dt * 8); s.y += (P.y - s.y) * Math.min(1, dt * 8); }
      if (d < 22) { s.got = true; magic = Math.min(12, magic + 1); const pts = rush ? 20 : 10; score += pts; pop(s.x, s.y - 8, '+' + pts); burst(s.x, s.y, ['#ffd23f', '#fff'], 5, 80); info(); }
    }
    stars = stars.filter(s => !s.got && s.x > -30);
    for (const p of pus) {
      p.x -= vs * dt;
      if (Math.hypot(P.x - p.x, P.y - p.y) < 24) { p.got = true; if (p.k === 'heart') { lives = Math.min(5, lives + 1); pop(p.x, p.y - 10, '+♥'); } else { P.shield = true; pop(p.x, p.y - 10, tr('tarcza', 'shield')); } burst(p.x, p.y, ['#8fdcff', '#fff', '#ff9aa8'], 10, 100); }
    }
    pus = pus.filter(p => !p.got && p.x > -30);
    score += Math.round(vs * dt * (rush ? .1 : .04) * 10) / 10; score = Math.round(score * 10) / 10;
  }
  // ── rysowanie ──
  function drawBG() {
    const t = SKY[theme], g = ctx.createLinearGradient(0, 0, 0, H); g.addColorStop(0, t[0]); g.addColorStop(1, t[1]); ctx.fillStyle = g; ctx.fillRect(0, 0, W, H);
    for (const s of STARS) { ctx.globalAlpha = (.3 + s.z * .5) * (.6 + .4 * Math.sin(tNow * 2 + s.p)); ctx.fillStyle = '#fff'; ctx.fillRect(((s.x - dist * .02 * s.z) % W + W) % W, s.y, s.z * 2, s.z * 2); } ctx.globalAlpha = 1;
    ctx.fillStyle = theme === 2 ? '#ffe6b8' : '#f2ecd6'; ctx.beginPath(); ctx.arc(500, theme === 2 ? 250 : 80, 26, 0, 7); ctx.fill(); ctx.fillStyle = SKY[theme][0] + 'cc'; ctx.beginPath(); ctx.arc(510, (theme === 2 ? 250 : 80) - 6, 24, 0, 7); ctx.fill();
    ctx.globalAlpha = .18; ctx.fillStyle = '#fff'; for (const c of CLOUDS) { const x = ((c.x - dist * .05 * c.s) % (W + 160) + W + 160) % (W + 160) - 80; ctx.beginPath(); ctx.ellipse(x, c.y, 60 * c.s, 16 * c.s, 0, 0, 7); ctx.ellipse(x + 30 * c.s, c.y - 8 * c.s, 40 * c.s, 14 * c.s, 0, 0, 7); ctx.fill(); } ctx.globalAlpha = 1;
    for (const [img, k] of [[BG[0], .12], [BG[1], .35]]) { const ox = -((dist * k) % 1280); ctx.drawImage(img, ox, 0); ctx.drawImage(img, ox + 1280, 0); }
  }
  function drawObs(o) {
    if (o.k === 'tower') {
      const x = o.x, y = o.y, w = o.w; ctx.fillStyle = '#4a4e5a'; ctx.fillRect(x, y + 16, w, o.h - 16); ctx.fillStyle = '#34363f'; ctx.fillRect(x + w - 8, y + 16, 8, o.h - 16);
      ctx.fillStyle = '#6a6f7e'; for (let yy = y + 26; yy < y + o.h - 10; yy += 24) ctx.fillRect(x + 4, yy, w - 12, 3);
      ctx.fillStyle = '#ffd23f'; ctx.fillRect(x + w / 2 - 4, y + 34, 8, 12);
      ctx.fillStyle = '#a82a30'; ctx.beginPath(); ctx.moveTo(x - 5, y + 18); ctx.lineTo(x + w / 2, y - 22); ctx.lineTo(x + w + 5, y + 18); ctx.fill();
    } else if (o.k === 'hang') {
      ctx.fillStyle = '#4a4e5a'; ctx.beginPath(); ctx.moveTo(o.x, 0); ctx.lineTo(o.x + o.w, 0); ctx.lineTo(o.x + o.w / 2 + 6, o.h); ctx.lineTo(o.x + o.w / 2 - 6, o.h); ctx.fill();
      ctx.fillStyle = '#6a6f7e'; ctx.beginPath(); ctx.moveTo(o.x + 4, 0); ctx.lineTo(o.x + 14, 0); ctx.lineTo(o.x + o.w / 2 - 4, o.h - 6); ctx.fill();
    } else if (o.k === 'bat') {
      const f = Math.sin(tNow * 18 + o.ph) * 8; ctx.fillStyle = '#2a2236'; ctx.beginPath(); ctx.ellipse(o.x, o.y, 9, 8, 0, 0, 7); ctx.fill();
      ctx.beginPath(); ctx.moveTo(o.x - 4, o.y); ctx.quadraticCurveTo(o.x - 20, o.y - 12 - f, o.x - 26, o.y + 2); ctx.quadraticCurveTo(o.x - 16, o.y + 2, o.x - 8, o.y + 6); ctx.fill();
      ctx.beginPath(); ctx.moveTo(o.x + 4, o.y); ctx.quadraticCurveTo(o.x + 20, o.y - 12 - f, o.x + 26, o.y + 2); ctx.quadraticCurveTo(o.x + 16, o.y + 2, o.x + 8, o.y + 6); ctx.fill();
      ctx.fillStyle = '#e5484d'; ctx.fillRect(o.x - 5, o.y - 3, 3, 3); ctx.fillRect(o.x + 2, o.y - 3, 3, 3);
    } else if (o.k === 'storm') {
      const warn = (o.t % 2.2) > 1.2 && !o.zap, z = o.zap; ctx.fillStyle = z ? '#8a84a8' : warn && Math.floor(tNow * 12) % 2 ? '#6a6488' : '#4a4660';
      for (const [dx, dy, r] of [[-22, 4, 20], [0, -6, 26], [24, 4, 20], [0, 10, 24]]) { ctx.beginPath(); ctx.arc(o.x + dx, o.y + dy, r, 0, 7); ctx.fill(); }
      if (z) { ctx.save(); ctx.shadowColor = '#ffe680'; ctx.shadowBlur = 16; ctx.strokeStyle = '#fff6c8'; ctx.lineWidth = 5; ctx.beginPath(); ctx.moveTo(o.x, o.y + 20); let yy = o.y + 20, xx = o.x; while (yy < H - GND) { yy += 28; xx += Math.sin(yy * 1.7) * 14; ctx.lineTo(xx, yy); } ctx.stroke(); ctx.restore(); }
    }
  }
  function drawStar(s) { const y = s.y + Math.sin(tNow * 4 + s.ph) * 2.5; ctx.save(); ctx.translate(s.x, y); ctx.rotate(tNow * 1.5 + s.ph); ctx.shadowColor = '#ffd23f'; ctx.shadowBlur = 10; ctx.fillStyle = '#ffd23f'; ctx.beginPath(); for (let i = 0; i < 10; i++) { const a = i * Math.PI / 5 - Math.PI / 2, r = i % 2 ? 5 : 11; ctx.lineTo(Math.cos(a) * r, Math.sin(a) * r); } ctx.closePath(); ctx.fill(); ctx.restore(); }
  function drawPU(p) { const y = p.y + Math.sin(tNow * 4) * 3, col = p.k === 'heart' ? '#ff6a7a' : '#8fdcff'; ctx.save(); ctx.shadowColor = col; ctx.shadowBlur = 12; ctx.fillStyle = '#0d0d10'; ctx.beginPath(); ctx.arc(p.x, y, 15, 0, 7); ctx.fill(); ctx.strokeStyle = col; ctx.lineWidth = 3; ctx.stroke(); ctx.restore(); ctx.fillStyle = col; ctx.font = '800 17px ' + FONT; ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText(p.k === 'heart' ? '♥' : '◈', p.x, y + 1); }
  function drawWitch() {
    if (P.inv > 0 && Math.floor(tNow * 14) % 2 && boostT <= 0) return;
    const im = av('fly'), bob = Math.sin(P.ph * 5) * 2;
    ctx.save(); ctx.translate(P.x, P.y + bob);
    if (boostT > 0) { ctx.shadowColor = '#ffd23f'; ctx.shadowBlur = 22; }
    ctx.rotate(1.0 + Math.max(-.3, Math.min(.3, P.vy / 600)));
    if (im) { const h = 64, w = h * im.width / im.height; ctx.drawImage(im, -w / 2 - 3, -h * .5, w, h); } else { ctx.fillStyle = '#f08a24'; ctx.fillRect(-12, -10, 30, 20); }
    ctx.restore();
    if (P.shield) { ctx.save(); ctx.strokeStyle = '#8fdcffcc'; ctx.shadowColor = '#8fdcff'; ctx.shadowBlur = 12; ctx.lineWidth = 2.5; ctx.beginPath(); ctx.arc(P.x, P.y, 28, 0, 7); ctx.stroke(); ctx.restore(); }
  }
  function hud() {
    ctx.fillStyle = '#0d0d10aa'; rr(ctx, 8, 8, 200, 32, 10); ctx.fill();
    for (let i = 0; i < Math.min(5, lives); i++) drawBust(ctx, 14 + i * 24, 12, 22);
    ctx.textBaseline = 'middle'; ctx.font = '700 15px ' + FONT; ctx.textAlign = 'right'; ctx.fillStyle = '#f2f2f4'; ctx.fillText(String(Math.floor(score)), W - 14, 22);
    ctx.font = '600 12px ' + FONT; ctx.fillStyle = '#c8c8d0'; ctx.fillText(Math.floor(dist / 40) + ' m', W - 14, 40);
    // pasek magii
    ctx.fillStyle = '#0d0d10aa'; rr(ctx, W / 2 - 90, 10, 180, 18, 9); ctx.fill();
    const k = boostT > 0 ? boostT / 4 : magic / 12; ctx.save(); rr(ctx, W / 2 - 88, 12, 176, 14, 7); ctx.clip(); ctx.fillStyle = boostT > 0 ? '#ff9a3c' : magic >= 12 ? '#ffd23f' : '#b07cff'; ctx.fillRect(W / 2 - 88, 12, 176 * k, 14); ctx.restore();
    ctx.textAlign = 'center'; ctx.font = '700 11px ' + FONT; ctx.fillStyle = '#fff'; ctx.fillText(boostT > 0 ? tr('MAGICZNY PĘD', 'MAGIC RUSH') : magic >= 12 ? tr('✦ GOTOWE – spacja', '✦ READY – space') : '✦ ' + magic + '/12', W / 2, 19);
  }
  function draw() {
    ctx.save(); if (shake > 0) ctx.translate((Math.random() - .5) * shake * 16, (Math.random() - .5) * shake * 16);
    drawBG();
    ctx.fillStyle = '#0f0b1e'; ctx.fillRect(0, H - GND, W, GND); ctx.fillStyle = '#2a1f4a'; ctx.fillRect(0, H - GND, W, 3);
    obs.forEach(drawObs); stars.forEach(drawStar); pus.forEach(drawPU); drawWitch();
    for (const p of fx) { ctx.globalAlpha = 1 - p.t / p.life; ctx.fillStyle = p.col; ctx.fillRect(p.x - 2, p.y - 2, 4, 4); } ctx.globalAlpha = 1;
    ctx.font = '700 13px ' + FONT; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
    for (const p of pops) { ctx.globalAlpha = 1 - p.t / .9; ctx.fillStyle = '#ffd2a3'; ctx.fillText(p.txt, p.x, p.y); } ctx.globalAlpha = 1;
    ctx.restore();
    hud();
    if (msg && state === 'run') { ctx.font = '600 15px ' + FONT; ctx.textAlign = 'center'; const w = ctx.measureText(msg.t).width + 28; ctx.globalAlpha = Math.min(1, msg.d * 2); ctx.fillStyle = '#0d0d10dd'; rr(ctx, W / 2 - w / 2, 54, w, 28, 8); ctx.fill(); ctx.fillStyle = '#ffd2a3'; ctx.fillText(msg.t, W / 2, 68); ctx.globalAlpha = 1; }
    if (state === 'ready') overlay(ctx, W, H, tr('Lot na miotle', 'Broom Flight'), TAP());
    if (state === 'over' && winT > .6) overlay(ctx, W, H, tr('Koniec lotu', 'Flight over'), tr('Wynik: ', 'Score: ') + Math.floor(score) + ' · ' + TAP());
  }

  // ── sterowanie ──
  const KEYS = { arrowleft: 'l', a: 'l', arrowright: 'r', d: 'r', arrowup: 'u', w: 'u', arrowdown: 'd', s: 'd' };
  const offK = onKeys(e => {
    const k = e.key.toLowerCase();
    if (!(k in KEYS) && ![' ', 'x', 'shift', 'enter'].includes(k)) return false;
    if (state !== 'run') { if (!e.repeat) go(); return; }
    if (k in KEYS) { keys[KEYS[k]] = 1; ptr = null; } else if (!e.repeat) boost();
  });
  const up = e => { const k = e.key.toLowerCase(); if (k in KEYS) keys[KEYS[k]] = 0; };
  const blur = () => { for (const k in keys) keys[k] = 0; ptr = null; };
  addEventListener('keyup', up); addEventListener('blur', blur);
  cb.c.onpointerdown = e => { if (state !== 'run') { go(); return; } ptr = cb.pos(e); try { cb.c.setPointerCapture(e.pointerId); } catch (_) { } };
  cb.c.onpointermove = e => { if (ptr) ptr = cb.pos(e); };
  cb.c.onpointerup = cb.c.onpointercancel = () => ptr = null;
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), button('?', () => modal(tr('Lot na miotle', 'Broom Flight'),
    tr('Czarownica Paker leci na miotle przez nocne niebo. Zbieraj gwiazdki, omijaj wieże, zwisające kolce, nietoperze i burzowe chmury (groźne, gdy uderza piorun). Różowe serce daje życie, niebieska tarcza chroni przed jednym uderzeniem. Po zebraniu 12 gwiazdek możesz użyć magii: przez 4 sekundy jesteś niezniszczalna, lecisz szybciej i przyciągasz gwiazdki. Sterowanie: strzałki/WASD – lot, spacja lub X – magia. Na telefonie: krzyżak albo przeciągnij palcem po ekranie, ✦ – magia.',
      'The Paker witch flies on her broom through the night sky. Collect stars and dodge towers, hanging spikes, bats and storm clouds (dangerous when lightning strikes). A pink heart gives a life, a blue shield absorbs one hit. After 12 stars you can use magic: for 4 seconds you are invincible, faster and pull stars toward you. Controls: arrows/WASD fly, space or X uses magic. On a phone: d-pad or drag a finger across the screen, ✦ is magic.'), [['OK']])));
  fresh();
  const stopLoop = loop(dt => { update(dt); draw(); });
  return { resize: cb.fit, stop() { stopLoop(); offK(); removeEventListener('keyup', up); removeEventListener('blur', blur); } };
}
