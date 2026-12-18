'use strict';
// ── Wieże ── obrona: czarownica stawia magiczne wieże przy ścieżce, a roboty maszerują do portalu
function towers() {
  const T = 36, CW = 18, CH = 12, HUD = 32, PH = 54, W = CW * T, PY = HUD + CH * T, H = PY + PH, WAVES = 15;
  const cb = canvasBox(W, H), ctx = cb.ctx;
  const MAPS = [
    [[-1, 1], [15, 1], [15, 4], [2, 4], [2, 7], [15, 7], [15, 10], [18, 10]],
    [[-1, 5], [4, 5], [4, 1], [9, 1], [9, 9], [14, 9], [14, 3], [18, 3]],
    [[-1, 10], [3, 10], [3, 2], [7, 2], [7, 8], [11, 8], [11, 2], [15, 2], [15, 9], [18, 9]]
  ];
  const TOW = {
    spark: { pl: 'Iskra', en: 'Spark', cost: 50, dmg: [8, 14, 24], rate: [.5, .4, .3], rng: [2.6, 2.9, 3.2], up: [40, 70], col: '#ff9a3c' },
    frost: { pl: 'Mróz', en: 'Frost', cost: 70, dmg: [3, 5, 8], rate: [.9, .8, .7], rng: [2.4, 2.6, 2.8], up: [50, 80], slow: [.55, .45, .35], col: '#5fd7ff' },
    boom: { pl: 'Wybuch', en: 'Blast', cost: 100, dmg: [22, 38, 60], rate: [1.4, 1.2, 1], rng: [3, 3.3, 3.6], up: [70, 110], spl: [.9, 1.1, 1.3], col: '#e5484d' }
  };
  const TK = ['spark', 'frost', 'boom'];
  const ED = { walk: { hp: 30, sp: 48, gold: 5, dmg: 1, r: 10 }, fast: { hp: 18, sp: 88, gold: 6, dmg: 1, r: 8 }, tank: { hp: 150, sp: 34, gold: 14, dmg: 2, r: 13 }, boss: { hp: 800, sp: 28, gold: 70, dmg: 5, r: 17 } };
  let grid, pathPx, cum, L, en, tw, bullets, fx, pops, queue, spawnT, interval, wave, waveActive, gold, lives, score, state, sel, build, hover, speed, tNow = 0, shake = 0, hits = [], msg;

  function rng(s) { return () => { s |= 0; s = s + 0x6D2B79F5 | 0; let t = Math.imul(s ^ s >>> 15, 1 | s); t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }; }
  function genMap() {
    const R = rng(Date.now() & 0xffffff), wp = MAPS[R() * MAPS.length | 0];
    grid = Array.from({ length: CH }, () => Array(CW).fill(0));
    for (let i = 0; i < wp.length - 1; i++) {
      const [x0, y0] = wp[i], [x1, y1] = wp[i + 1], sx = Math.sign(x1 - x0), sy = Math.sign(y1 - y0);
      for (let x = x0, y = y0; ; x += sx, y += sy) { if (x >= 0 && y >= 0 && x < CW && y < CH) grid[y][x] = 1; if (x === x1 && y === y1) break; }
    }
    for (let n = 0; n < 14;) { const x = R() * CW | 0, y = R() * CH | 0; if (!grid[y][x]) { grid[y][x] = 2 + (R() < .5 ? 1 : 0); n++; } }
    pathPx = wp.map(([x, y]) => [(x + .5) * T, HUD + (y + .5) * T]); cum = [0];
    for (let i = 1; i < pathPx.length; i++) cum.push(cum[i - 1] + Math.hypot(pathPx[i][0] - pathPx[i - 1][0], pathPx[i][1] - pathPx[i - 1][1]));
    L = cum[cum.length - 1];
  }
  function posAt(d) {
    let i = 1; while (i < cum.length - 1 && d > cum[i]) i++;
    const k = Math.max(0, Math.min(1, (d - cum[i - 1]) / (cum[i] - cum[i - 1])));
    return [pathPx[i - 1][0] + (pathPx[i][0] - pathPx[i - 1][0]) * k, pathPx[i - 1][1] + (pathPx[i][1] - pathPx[i - 1][1]) * k];
  }
  function info() { $('#info').textContent = tr('Fala ', 'Wave ') + wave + '/' + WAVES + ' · ' + tr('wynik ', 'score ') + score + ' · ' + tr('rekord ', 'best ') + best('wieze', score); }
  function fresh() {
    genMap(); en = []; tw = []; bullets = []; fx = []; pops = []; queue = []; wave = 0; waveActive = false; gold = 150; lives = 20; score = 0; sel = null; build = 'spark'; hover = null; speed = 1; msg = null; state = 'ready'; shake = 0; info();
  }
  function go() { if (state === 'ready') state = 'run'; else if (state === 'win' || state === 'over') { fresh(); state = 'run'; } }
  function say(t, d = 2.2) { msg = { t, d }; }
  function startWave() {
    if (state !== 'run' || waveActive || wave >= WAVES) return;
    wave++; waveActive = true; const n = wave, a = [];
    for (let i = 0; i < 6 + n * 2; i++) a.push('walk');
    if (n >= 3) for (let i = 0; i < n; i++) a.push('fast');
    if (n >= 5) for (let i = 0; i < Math.floor((n - 3) / 2); i++) a.push('tank');
    for (let i = a.length - 1; i > 0; i--) { const j = Math.random() * (i + 1) | 0;[a[i], a[j]] = [a[j], a[i]]; }
    if (n % 5 === 0) for (let i = 0; i < n / 5; i++) a.push('boss');
    queue = a; spawnT = 0; interval = Math.max(.35, .8 - n * .03); info();
    if (n % 5 === 0) say(tr('Uwaga: szef robotów!', 'Watch out: a robot boss!'));
  }
  function spawn(k) {
    const d = ED[k], m = 1 + (wave - 1) * (k === 'boss' ? .15 : .25), hp = Math.round(d.hp * m);
    en.push({ k, hp, max: hp, sp: d.sp, d: 0, gold: d.gold, dmg: d.dmg, r: d.r, slow: 0, sf: 1, flash: 0, x: pathPx[0][0], y: pathPx[0][1], ph: Math.random() * 6 });
  }
  const cost = (k, lv) => lv < 0 ? TOW[k].cost : TOW[k].up[lv];
  const spent = t => TOW[t.k].cost + TOW[t.k].up.slice(0, t.lv).reduce((a, b) => a + b, 0);
  function place(tx, ty) {
    if (tx < 0 || ty < 0 || tx >= CW || ty >= CH || grid[ty][tx] || tw.some(t => t.tx === tx && t.ty === ty)) return false;
    const c = TOW[build].cost; if (gold < c) { say(tr('Za mało złota', 'Not enough gold'), 1.2); return false; }
    gold -= c; tw.push({ tx, ty, k: build, lv: 0, cd: .3, ang: -Math.PI / 2, x: (tx + .5) * T, y: HUD + (ty + .5) * T }); burst((tx + .5) * T, HUD + (ty + .5) * T, [TOW[build].col, '#fff'], 8, 80); return true;
  }
  function upgrade() {
    if (!sel || sel.lv >= 2) return; const c = TOW[sel.k].up[sel.lv]; if (gold < c) { say(tr('Za mało złota', 'Not enough gold'), 1.2); return; }
    gold -= c; sel.lv++; burst(sel.x, sel.y, [TOW[sel.k].col, '#fff'], 12, 100);
  }
  function sell() { if (!sel) return; gold += Math.floor(spent(sel) * .6); burst(sel.x, sel.y, ['#ffd23f', '#fff'], 10, 90); tw.splice(tw.indexOf(sel), 1); sel = null; }
  function burst(x, y, cols, n = 8, sp = 90) { for (let i = 0; i < n; i++) { const a = Math.random() * 6.3, v = sp * (.3 + Math.random()); fx.push({ x, y, vx: Math.cos(a) * v, vy: Math.sin(a) * v, t: 0, life: .35 + Math.random() * .4, col: cols[i % cols.length] }); } }
  function pop(x, y, txt) { pops.push({ x, y, t: 0, txt }); }
  function hurtE(e, v) {
    if (e.dead) return; e.hp -= v; e.flash = .08;
    if (e.hp <= 0) { e.dead = true; gold += e.gold; score += e.gold * 2; pop(e.x, e.y - 8, '+' + e.gold); burst(e.x, e.y, ['#9aa0ad', '#f08a24', '#ffd23f'], e.k === 'boss' ? 24 : 9, 110); info(); }
  }
  function fire(t, e) {
    const D = TOW[t.k]; t.ang = Math.atan2(e.y - t.y, e.x - t.x); t.cd = D.rate[t.lv];
    bullets.push({ x: t.x + Math.cos(t.ang) * 12, y: t.y + Math.sin(t.ang) * 12, tgt: e, lx: e.x, ly: e.y, k: t.k, lv: t.lv, sp: t.k === 'boom' ? 230 : 340 });
  }
  function update(rdt) {
    tNow += rdt;
    fx.forEach(p => { p.t += rdt; p.x += p.vx * rdt; p.y += p.vy * rdt; p.vx *= .93; p.vy *= .93; }); fx = fx.filter(p => p.t < p.life);
    pops.forEach(p => { p.t += rdt; p.y -= 26 * rdt; }); pops = pops.filter(p => p.t < .9);
    if (shake > 0) shake -= rdt; if (msg && (msg.d -= rdt) <= 0) msg = null;
    if (state !== 'run') return;
    const dt = rdt * speed;
    if (waveActive && queue.length) { spawnT -= dt; if (spawnT <= 0) { spawn(queue.shift()); spawnT = interval; } }
    for (const e of en) {
      if (e.dead) continue; e.flash = Math.max(0, e.flash - dt);
      if (e.slow > 0) e.slow -= dt; e.d += e.sp * (e.slow > 0 ? e.sf : 1) * dt;
      if (e.d >= L) { e.dead = true; e.leak = true; lives -= e.dmg; shake = .3; burst(e.x, e.y, ['#e5484d', '#fff'], 8); if (lives <= 0) { lives = 0; state = 'over'; best('wieze', score); info(); } continue; }
      [e.x, e.y] = posAt(e.d);
    }
    for (const t of tw) {
      t.cd -= dt; if (t.cd > 0) continue;
      const D = TOW[t.k], rr2 = D.rng[t.lv] * T; let tg = null;
      for (const e of en) if (!e.dead && Math.hypot(e.x - t.x, e.y - t.y) <= rr2 && (!tg || e.d > tg.d)) tg = e;
      if (tg) fire(t, tg);
    }
    for (const b of bullets) {
      const D = TOW[b.k]; if (b.tgt && !b.tgt.dead) { b.lx = b.tgt.x; b.ly = b.tgt.y; } else if (b.k !== 'boom') { b.dead = true; continue; }
      const dx = b.lx - b.x, dy = b.ly - b.y, d = Math.hypot(dx, dy), m = b.sp * dt;
      if (d <= m + 4) {
        b.dead = true;
        if (b.k === 'boom') {
          const R = D.spl[b.lv] * T; for (const e of en) if (!e.dead && Math.hypot(e.x - b.lx, e.y - b.ly) <= R + e.r) hurtE(e, D.dmg[b.lv]);
          fx.push({ x: b.lx, y: b.ly, vx: 0, vy: 0, t: 0, life: .3, ring: R }); burst(b.lx, b.ly, ['#ff7a1a', '#ffd23f', '#e5484d'], 10, 120); shake = Math.max(shake, .1);
        } else { hurtE(b.tgt, D.dmg[b.lv]); if (b.k === 'frost' && !b.tgt.dead) { b.tgt.slow = 1.6; b.tgt.sf = D.slow[b.lv]; } }
      } else { b.x += dx / d * m; b.y += dy / d * m; }
    }
    bullets = bullets.filter(b => !b.dead); en = en.filter(e => !e.dead);
    if (waveActive && !queue.length && !en.length && state === 'run') {
      waveActive = false; const bonus = 20 + wave * 6; gold += bonus; score += bonus * 2; info();
      if (wave >= WAVES) { state = 'win'; best('wieze', score); } else say(tr('Fala odparta! +', 'Wave cleared! +') + bonus);
    }
  }
  // ── rysowanie ──
  function drawTile(x, y) {
    const px = x * T, py = HUD + y * T, v = grid[y][x];
    if (v === 1) { ctx.fillStyle = '#4a3f33'; ctx.fillRect(px, py, T, T); ctx.fillStyle = '#5a4c3d'; ctx.fillRect(px + 2, py + 2, T - 4, T - 4); ctx.fillStyle = '#ffffff08'; ctx.fillRect(px + 6, py + 6, 6, 3); return; }
    ctx.fillStyle = (x + y) % 2 ? '#1c2a22' : '#1f2e26'; ctx.fillRect(px, py, T, T);
    if (v === 2) { ctx.fillStyle = '#4a4e5a'; ctx.beginPath(); ctx.ellipse(px + 18, py + 22, 12, 9, 0, 0, 7); ctx.fill(); ctx.fillStyle = '#6a6f7e'; ctx.beginPath(); ctx.ellipse(px + 15, py + 19, 7, 4, 0, 0, 7); ctx.fill(); }
    if (v === 3) { ctx.fillStyle = '#4a3020'; ctx.fillRect(px + 16, py + 22, 4, 9); ctx.fillStyle = '#1e5a32'; ctx.beginPath(); ctx.moveTo(px + 18, py + 3); ctx.lineTo(px + 8, py + 26); ctx.lineTo(px + 28, py + 26); ctx.fill(); ctx.fillStyle = '#24683a'; ctx.beginPath(); ctx.moveTo(px + 18, py + 9); ctx.lineTo(px + 10, py + 26); ctx.lineTo(px + 26, py + 26); ctx.fill(); }
  }
  function drawPortals() {
    const a = pathPx[0], z = pathPx[pathPx.length - 1];
    for (const [x, y, col] of [[Math.max(10, a[0]), a[1], '#5fd7ff'], [Math.min(W - 10, z[0]), z[1], '#f08a24']]) {
      ctx.save(); ctx.shadowColor = col; ctx.shadowBlur = 16; ctx.strokeStyle = col; ctx.lineWidth = 3; ctx.beginPath(); ctx.ellipse(x, y, 9 + Math.sin(tNow * 4) * 1.5, 15, 0, 0, 7); ctx.stroke(); ctx.restore();
    }
  }
  function drawTower(t, ghost) {
    const D = TOW[t.k], x = t.x, y = t.y; ctx.save(); if (ghost) ctx.globalAlpha = .6;
    ctx.fillStyle = '#00000066'; ctx.beginPath(); ctx.ellipse(x, y + 12, 14, 5, 0, 0, 7); ctx.fill();
    ctx.fillStyle = '#34363f'; ctx.beginPath(); ctx.arc(x, y + 2, 15, 0, 7); ctx.fill(); ctx.strokeStyle = D.col; ctx.lineWidth = 2; ctx.shadowColor = D.col; ctx.shadowBlur = 8; ctx.stroke(); ctx.shadowBlur = 0;
    ctx.translate(x, y); ctx.rotate(t.ang + Math.PI / 2);
    if (t.k === 'spark') { ctx.fillStyle = '#16161a'; ctx.fillRect(-2.5, -17, 5, 13); ctx.fillStyle = D.col; ctx.shadowColor = D.col; ctx.shadowBlur = 10; ctx.beginPath(); ctx.arc(0, 0, 8, 0, 7); ctx.fill(); ctx.fillStyle = '#fff6c8'; ctx.beginPath(); ctx.arc(-2, -2, 3, 0, 7); ctx.fill(); }
    else if (t.k === 'frost') { ctx.rotate(-t.ang - Math.PI / 2 + tNow * .8); ctx.fillStyle = D.col; ctx.shadowColor = D.col; ctx.shadowBlur = 12; ctx.beginPath(); ctx.moveTo(0, -13); ctx.lineTo(8, 0); ctx.lineTo(0, 13); ctx.lineTo(-8, 0); ctx.closePath(); ctx.fill(); ctx.fillStyle = '#e8fbff'; ctx.beginPath(); ctx.moveTo(0, -9); ctx.lineTo(3, 0); ctx.lineTo(0, 5); ctx.lineTo(-3, 0); ctx.fill(); }
    else { ctx.fillStyle = '#16161a'; ctx.fillRect(-4, -18, 8, 14); ctx.beginPath(); ctx.arc(0, 0, 10, 0, 7); ctx.fill(); ctx.strokeStyle = D.col; ctx.lineWidth = 2.5; ctx.shadowColor = D.col; ctx.shadowBlur = 10; ctx.stroke(); ctx.fillStyle = D.col; ctx.beginPath(); ctx.arc(0, 0, 4, 0, 7); ctx.fill(); }
    ctx.restore();
    if (!ghost) { ctx.fillStyle = '#ffd23f'; for (let i = 0; i <= t.lv; i++) ctx.fillRect(x - (t.lv + 1) * 3.5 + i * 7 + 1, y + 14, 5, 3); }
  }
  function drawEnemy(e) {
    const bob = Math.sin(tNow * 9 + e.ph) * 1.4, x = e.x, y = e.y + bob, r = e.r, fl = e.flash > 0;
    ctx.fillStyle = '#00000066'; ctx.beginPath(); ctx.ellipse(e.x, e.y + r, r, r * .4, 0, 0, 7); ctx.fill();
    ctx.save();
    if (e.slow > 0) { ctx.shadowColor = '#5fd7ff'; ctx.shadowBlur = 10; }
    const body = fl ? '#fff' : e.k === 'boss' ? '#a82a30' : e.k === 'tank' ? '#6a6f7e' : e.k === 'fast' ? '#8fa0b8' : '#9aa0ad';
    if (e.k === 'fast') {
      ctx.fillStyle = body; ctx.beginPath(); ctx.arc(x, y, r, 0, 7); ctx.fill(); ctx.strokeStyle = '#5a5a66'; ctx.lineWidth = 2; ctx.beginPath(); ctx.moveTo(x - r - 3, y - r); ctx.lineTo(x + r + 3, y - r); ctx.stroke();
    } else { ctx.fillStyle = body; rr(ctx, x - r, y - r, r * 2, r * 2, r * .35); ctx.fill(); ctx.strokeStyle = '#4a4e5a'; ctx.lineWidth = 2; ctx.stroke(); if (e.k !== 'walk') { ctx.fillStyle = '#16161a'; ctx.fillRect(x - r - 2, y - r + 2, 4, r * 2 - 4); ctx.fillRect(x + r - 2, y - r + 2, 4, r * 2 - 4); } }
    ctx.shadowBlur = 0; ctx.fillStyle = '#f08a24'; ctx.shadowColor = '#f08a24'; ctx.shadowBlur = 6; ctx.fillRect(x - r * .55, y - r * .3, r * 1.1, Math.max(3, r * .3)); ctx.restore();
    if (e.hp < e.max) { const w = r * 2; ctx.fillStyle = '#0d0d10cc'; ctx.fillRect(x - r, y - r - 7, w, 4); ctx.fillStyle = e.hp / e.max > .5 ? '#4ade80' : '#e5484d'; ctx.fillRect(x - r, y - r - 7, w * e.hp / e.max, 4); }
  }
  function btn(x, y, w, h, l1, l2, fn, o = {}) {
    hits.push({ x, y, w, h, fn });
    ctx.fillStyle = o.on ? '#f08a2433' : '#1a1a20'; rr(ctx, x, y, w, h, 8); ctx.fill(); ctx.strokeStyle = o.dis ? '#3a3a44' : o.on ? '#f08a24' : '#5a5a66'; ctx.lineWidth = o.on ? 2.5 : 1.5; ctx.stroke();
    ctx.globalAlpha = o.dis ? .45 : 1; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
    if (o.dot) { ctx.fillStyle = o.dot; ctx.beginPath(); ctx.arc(x + 14, y + h / 2, 7, 0, 7); ctx.fill(); }
    ctx.fillStyle = '#f2f2f4'; ctx.font = '700 14px ' + FONT; ctx.fillText(l1, x + w / 2 + (o.dot ? 10 : 0), y + (l2 ? h / 2 - 8 : h / 2)); if (l2) { ctx.fillStyle = '#ffd2a3'; ctx.font = '600 12px ' + FONT; ctx.fillText(l2, x + w / 2 + (o.dot ? 10 : 0), y + h / 2 + 9); } ctx.globalAlpha = 1;
  }
  function panel() {
    hits = []; ctx.fillStyle = '#0d0d10'; ctx.fillRect(0, PY, W, PH); ctx.fillStyle = '#f08a2455'; ctx.fillRect(0, PY, W, 2);
    const y = PY + 7, h = 40;
    if (sel) {
      const D = TOW[sel.k], up = sel.lv < 2;
      btn(10, y, 128, h, up ? tr('Ulepsz', 'Upgrade') : tr('Maksimum', 'Maxed'), up ? D.up[sel.lv] + ' ●' : '', upgrade, { dis: !up || gold < D.up[sel.lv], dot: null });
      btn(146, y, 118, h, tr('Sprzedaj', 'Sell'), '+' + Math.floor(spent(sel) * .6) + ' ●', sell);
      ctx.textAlign = 'left'; ctx.textBaseline = 'middle'; ctx.fillStyle = D.col; ctx.font = '700 14px ' + FONT; ctx.fillText(tr(D.pl, D.en) + ' · ' + tr('poz. ', 'lvl ') + (sel.lv + 1), 276, y + 12);
      ctx.fillStyle = '#c8c8d0'; ctx.font = '600 12px ' + FONT; ctx.fillText(tr('obr. ', 'dmg ') + D.dmg[sel.lv] + ' · ' + tr('zasięg ', 'range ') + D.rng[sel.lv].toFixed(1), 276, y + 30);
    } else TK.forEach((k, i) => btn(10 + i * 134, y, 126, h, tr(TOW[k].pl, TOW[k].en), TOW[k].cost + ' ●', () => { build = k; }, { on: build === k, dis: gold < TOW[k].cost, dot: TOW[k].col }));
    btn(W - 224, y, 62, h, '×' + speed, '', () => { speed = speed === 1 ? 2 : 1; }, { on: speed === 2 });
    const can = state === 'run' && !waveActive && wave < WAVES;
    btn(W - 154, y, 144, h, waveActive ? tr('Fala ', 'Wave ') + wave + '…' : '▶ ' + tr('Fala ', 'Wave ') + (wave + 1), waveActive ? en.length + queue.length + ' ' + tr('robotów', 'robots') : '', startWave, { dis: !can });
  }
  function hud() {
    ctx.fillStyle = '#0d0d10'; ctx.fillRect(0, 0, W, HUD); ctx.fillStyle = '#f08a2455'; ctx.fillRect(0, HUD - 2, W, 2);
    drawBust(ctx, 8, 5, 26); ctx.textBaseline = 'middle'; ctx.font = '700 15px ' + FONT; ctx.textAlign = 'left';
    ctx.fillStyle = '#ffd23f'; ctx.beginPath(); ctx.arc(54, 16, 7, 0, 7); ctx.fill(); ctx.fillStyle = '#f2f2f4'; ctx.fillText(String(gold), 66, 17);
    ctx.fillStyle = '#e5484d'; ctx.fillText('♥', 130, 17); ctx.fillStyle = '#f2f2f4'; ctx.fillText(String(lives), 148, 17);
    ctx.fillStyle = '#ffd2a3'; ctx.fillText(tr('Fala ', 'Wave ') + wave + '/' + WAVES, 200, 17);
    ctx.textAlign = 'right'; ctx.fillStyle = '#f2f2f4'; ctx.fillText(String(score), W - 10, 17);
  }
  function draw() {
    ctx.fillStyle = '#0d0d10'; ctx.fillRect(0, 0, W, H);
    ctx.save(); if (shake > 0) ctx.translate((Math.random() - .5) * shake * 14, (Math.random() - .5) * shake * 14);
    ctx.beginPath(); ctx.rect(0, HUD, W, CH * T); ctx.clip();
    for (let y = 0; y < CH; y++) for (let x = 0; x < CW; x++) drawTile(x, y);
    drawPortals();
    if (hover && state === 'run' && !sel) {
      const { tx, ty } = hover, ok = tx >= 0 && ty >= 0 && tx < CW && ty < CH && !grid[ty][tx] && !tw.some(t => t.tx === tx && t.ty === ty);
      if (tx >= 0 && ty >= 0 && tx < CW && ty < CH) {
        ctx.fillStyle = ok ? '#4ade8033' : '#e5484d33'; ctx.fillRect(tx * T, HUD + ty * T, T, T);
        if (ok) { ctx.strokeStyle = TOW[build].col + '99'; ctx.lineWidth = 1.5; ctx.beginPath(); ctx.arc((tx + .5) * T, HUD + (ty + .5) * T, TOW[build].rng[0] * T, 0, 7); ctx.stroke(); drawTower({ tx, ty, k: build, lv: 0, ang: -Math.PI / 2, x: (tx + .5) * T, y: HUD + (ty + .5) * T }, true); }
      }
    }
    for (const t of tw) drawTower(t);
    if (sel) { ctx.strokeStyle = '#ffffffaa'; ctx.lineWidth = 1.5; ctx.setLineDash([5, 4]); ctx.beginPath(); ctx.arc(sel.x, sel.y, TOW[sel.k].rng[sel.lv] * T, 0, 7); ctx.stroke(); ctx.setLineDash([]); ctx.strokeStyle = '#f08a24'; ctx.lineWidth = 2; ctx.strokeRect(sel.tx * T + 1, HUD + sel.ty * T + 1, T - 2, T - 2); }
    en.slice().sort((a, b) => a.y - b.y).forEach(drawEnemy);
    for (const b of bullets) {
      const D = TOW[b.k]; ctx.save(); ctx.shadowColor = D.col; ctx.shadowBlur = 10; ctx.fillStyle = b.k === 'boom' ? '#2a1214' : D.col; ctx.strokeStyle = D.col; ctx.lineWidth = 2;
      ctx.beginPath(); ctx.arc(b.x, b.y, b.k === 'boom' ? 6 : b.k === 'frost' ? 4 : 3.5, 0, 7); ctx.fill(); if (b.k === 'boom') ctx.stroke(); ctx.restore();
    }
    for (const p of fx) { ctx.globalAlpha = 1 - p.t / p.life; if (p.ring) { ctx.strokeStyle = '#ff9a3c'; ctx.lineWidth = 3; ctx.beginPath(); ctx.arc(p.x, p.y, p.ring * (.4 + p.t / p.life * .6), 0, 7); ctx.stroke(); } else { ctx.fillStyle = p.col; ctx.fillRect(p.x - 2, p.y - 2, 4, 4); } } ctx.globalAlpha = 1;
    ctx.font = '700 13px ' + FONT; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
    for (const p of pops) { ctx.globalAlpha = 1 - p.t / .9; ctx.fillStyle = '#ffd23f'; ctx.fillText(p.txt, p.x, p.y); } ctx.globalAlpha = 1;
    if (msg && state === 'run') { ctx.font = '600 15px ' + FONT; const w = ctx.measureText(msg.t).width + 28; ctx.globalAlpha = Math.min(1, msg.d * 2); ctx.fillStyle = '#0d0d10dd'; rr(ctx, W / 2 - w / 2, HUD + 8, w, 28, 8); ctx.fill(); ctx.fillStyle = '#ffd2a3'; ctx.fillText(msg.t, W / 2, HUD + 22); ctx.globalAlpha = 1; }
    ctx.restore();
    hud(); panel();
    if (state === 'ready') overlay(ctx, W, H, tr('Wieże', 'Towers'), TAP());
    if (state === 'win') overlay(ctx, W, H, tr('Obrona udana!', 'Defence held!'), tr('Wynik: ', 'Score: ') + score + ' · ' + TAP());
    if (state === 'over') overlay(ctx, W, H, tr('Roboty przedarły się', 'The robots broke through'), tr('Wynik: ', 'Score: ') + score + ' · ' + TAP());
  }

  // ── sterowanie ──
  function tap(e) {
    if (state !== 'run') { go(); return; }
    const p = cb.pos(e);
    if (p.y >= PY) { for (const h of hits) if (p.x >= h.x && p.x <= h.x + h.w && p.y >= h.y && p.y <= h.y + h.h) { h.fn(); return; } return; }
    const tx = Math.floor(p.x / T), ty = Math.floor((p.y - HUD) / T); if (p.y < HUD) return;
    const t = tw.find(t => t.tx === tx && t.ty === ty);
    if (t) { sel = sel === t ? null : t; return; }
    if (sel) { sel = null; return; }
    place(tx, ty);
  }
  cb.c.onpointerdown = tap;
  cb.c.onpointermove = e => { const p = cb.pos(e); hover = { tx: Math.floor(p.x / T), ty: Math.floor((p.y - HUD) / T) }; };
  cb.c.onpointerleave = () => hover = null;
  const offK = onKeys(e => {
    const k = e.key.toLowerCase();
    if (!['1', '2', '3', ' ', 'u', 's', 'f', 'escape', 'enter'].includes(k)) return false;
    if (state !== 'run') { if (!e.repeat) go(); return; }
    if (e.repeat) return;
    if (k === '1' || k === '2' || k === '3') { build = TK[+k - 1]; sel = null; }
    else if (k === ' ' || k === 'enter') startWave();
    else if (k === 'u') upgrade(); else if (k === 's') sell(); else if (k === 'f') speed = speed === 1 ? 2 : 1; else if (k === 'escape') sel = null;
  });
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), button('?', () => modal(tr('Wieże', 'Towers'),
    tr('Roboty maszerują ścieżką do portalu – nie wpuść ich! Wybierz wieżę na dole i dotknij wolnego pola przy ścieżce, żeby ją postawić. Iskra strzela szybko w jeden cel, Mróz spowalnia roboty, Wybuch rani wszystkie w okolicy. Dotknij wieży, żeby ją ulepszyć (do 3 poziomów) lub sprzedać. Za pokonane roboty dostajesz złoto. Gdy wszystko gotowe, dotknij ▶ Fala – masz do odparcia 15 fal, a co piątą prowadzi szef robotów. Klawisze: 1, 2, 3 – wybór wieży, spacja – następna fala, U – ulepsz, S – sprzedaj, F – szybciej.',
      'Robots march along the path to the portal – don’t let them through! Pick a tower at the bottom and tap a free tile next to the path to build it. Spark fires fast at one target, Frost slows robots, Blast hurts everything nearby. Tap a tower to upgrade it (up to 3 levels) or sell it. Defeated robots give gold. When you are ready, tap ▶ Wave – there are 15 waves to hold off, and every fifth is led by a robot boss. Keys: 1, 2, 3 pick a tower, space starts the next wave, U upgrades, S sells, F speeds up.'), [['OK']])));
  fresh();
  const stopLoop = loop(dt => { update(dt); draw(); });
  return { resize: cb.fit, stop() { stopLoop(); offK(); } };
}
