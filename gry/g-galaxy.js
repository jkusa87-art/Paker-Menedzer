'use strict';
// ── Galaktyka ── strzelanka kosmiczna: obcy wlatują po łukach, ustawiają się w formację i nurkują na gracza
function galaxy() {
  const W = 420, H = 600, COLS = 8, ROWS = 5;
  const keys = { l: 0, r: 0, fire: 0 };
  const mk = (label, k, cls) => {
    const b = el('button', 'btn pad' + (cls ? ' ' + cls : ''), label);
    b.onpointerdown = e => { e.preventDefault(); if (state !== 'run') { go(); return; } keys[k] = 1; if (k === 'fire') shoot(); };
    b.onpointerup = b.onpointerleave = b.onpointercancel = () => keys[k] = 0;
    b.oncontextmenu = e => e.preventDefault(); return b;
  };
  const cb = canvasBox(W, H, [mk('◀', 'l'), mk('▶', 'r'), mk('✦', 'fire', 'primary')]);
  const ctx = cb.ctx;
  let ship, enemies, bullets, ebullets, parts, pops, caps, stage, score, lives, state, tNow = 0, formT, diveT, spawnQ, banner, dragX = null, nextLife;
  const stars = Array.from({ length: 90 }, (_, i) => ({ x: Math.random() * W, y: Math.random() * H, z: .3 + (i % 3) * .35 }));

  // ── ścieżki (Catmull-Rom zamieniony na łamaną z długościami) ──
  function path(pts) {
    const out = [];
    const P = [pts[0], ...pts, pts[pts.length - 1]];
    for (let i = 1; i < P.length - 2; i++) for (let k = 0; k < 12; k++) {
      const t = k / 12, [p0, p1, p2, p3] = [P[i - 1], P[i], P[i + 1], P[i + 2]], t2 = t * t, t3 = t2 * t;
      out.push([.5 * (2 * p1[0] + (-p0[0] + p2[0]) * t + (2 * p0[0] - 5 * p1[0] + 4 * p2[0] - p3[0]) * t2 + (-p0[0] + 3 * p1[0] - 3 * p2[0] + p3[0]) * t3),
        .5 * (2 * p1[1] + (-p0[1] + p2[1]) * t + (2 * p0[1] - 5 * p1[1] + 4 * p2[1] - p3[1]) * t2 + (-p0[1] + 3 * p1[1] - 3 * p2[1] + p3[1]) * t3)]);
    }
    out.push(pts[pts.length - 1]);
    const len = [0]; for (let i = 1; i < out.length; i++) len.push(len[i - 1] + Math.hypot(out[i][0] - out[i - 1][0], out[i][1] - out[i - 1][1]));
    return { pts: out, len, total: len[len.length - 1] };
  }
  function at(p, s) {
    if (s >= p.total) return p.pts[p.pts.length - 1];
    let i = 1; while (p.len[i] < s) i++;
    const k = (s - p.len[i - 1]) / (p.len[i] - p.len[i - 1] || 1), a = p.pts[i - 1], b = p.pts[i];
    return [a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k];
  }
  const mir = pts => pts.map(([x, y]) => [W - x, y]);
  const ENTRY = [
    [[-20, -30], [140, 110], [260, 250], [190, 350], [90, 290], [130, 190]],
    [[-30, 460], [100, 390], [210, 300], [260, 200], [200, 120], [120, 150]],
    [[200, -30], [200, 120], [110, 230], [60, 320], [150, 380], [250, 300], [210, 200]]
  ];
  const slot = (c, r) => {
    const br = 1 + Math.sin(formT * 1.6) * .06, sway = Math.sin(formT * .7) * 18;
    return [W / 2 + sway + (c - (COLS - 1) / 2) * 42 * br, 78 + r * 38 * (1 + (br - 1) * .5)];
  };

  function fresh() { stage = 0; score = 0; lives = 3; nextLife = 10000; ship = { x: W / 2, y: H - 56, alive: true, inv: 0, cd: 0, twin: false, dead: 0 }; startStage(); state = 'ready'; }
  function startStage() {
    enemies = []; bullets = []; ebullets = []; parts = parts || []; pops = []; caps = []; formT = 0; diveT = 3; spawnQ = [];
    const kinds = r => r === 0 ? 3 : r <= 2 ? 2 : (r === 3 ? 1 : 0);
    // 5 grup po 8: każda grupa wlatuje dwiema lustrzanymi kolumnami
    const order = [[1, 2], [3, 4], [0, 1], [2, 3], [4, 0]];
    const slots = []; for (let r = 0; r < ROWS; r++) for (let c = 0; c < COLS; c++) if (r > 0 || (c >= 2 && c <= 5)) slots.push([c, r]);
    for (let i = slots.length - 1; i > 0; i--) { const j = (Math.random() * (i + 1)) | 0; [slots[i], slots[j]] = [slots[j], slots[i]]; }
    slots.sort((a, b) => b[1] - a[1]);
    let delay = 1.2;
    for (let g = 0; g * 8 < slots.length; g++) {
      const base = ENTRY[(g + stage) % ENTRY.length], grp = slots.slice(g * 8, g * 8 + 8);
      grp.forEach(([c, r], i) => {
        const pts = i % 2 ? mir(base) : base;
        spawnQ.push({ t: delay + (i >> 1) * .14, c, r, kind: kinds(r), path: path(pts) });
      });
      delay += 2.1 - Math.min(.8, stage * .1);
    }
    banner = { t: 2.2, text: tr('Etap ', 'Stage ') + (stage + 1) };
    info();
  }
  function info() { $('#info').textContent = tr('Etap ', 'Stage ') + (stage + 1) + ' · ' + tr('życia ', 'lives ') + lives + ' · ' + tr('wynik ', 'score ') + score + ' · ' + tr('rekord ', 'best ') + best('galaktyka', score); }
  function go() {
    if (state === 'ready') state = 'run';
    else if (state === 'over') { fresh(); state = 'run'; }
  }
  function addScore(n, x, y) {
    score += n; if (x != null) pops.push({ x, y, text: String(n), t: 0 });
    if (score >= nextLife) { nextLife += 10000; lives++; pops.push({ x: W / 2, y: H / 2, text: tr('+1 życie', '+1 life'), t: 0 }); }
    info();
  }
  function boom(x, y, col, n = 18, sp = 160) { for (let i = 0; i < n; i++) { const a = Math.random() * 7, v = sp * (.3 + Math.random()); parts.push({ x, y, vx: Math.cos(a) * v, vy: Math.sin(a) * v, t: 0, life: .4 + Math.random() * .5, col, s: 1.5 + Math.random() * 2.5 }); } }
  function shoot() {
    if (state !== 'run' || !ship.alive || ship.cd > 0) return;
    const max = ship.twin ? 6 : 3; if (bullets.length >= max) return;
    ship.cd = .16;
    if (ship.twin) bullets.push({ x: ship.x - 9, y: ship.y - 16 }, { x: ship.x + 9, y: ship.y - 16 });
    else bullets.push({ x: ship.x, y: ship.y - 18 });
  }
  function hitShip() {
    if (ship.inv > 0 || !ship.alive) return;
    ship.alive = false; ship.dead = 0; ship.twin = false; boom(ship.x, ship.y, '#f08a24', 40, 220); boom(ship.x, ship.y, '#fff', 14, 120);
    lives--; info();
    if (lives <= 0) { state = 'over'; best('galaktyka', score); }
  }
  function dive(e) {
    const side = e.x < ship.x ? 1 : -1, tx = Math.max(30, Math.min(W - 30, ship.x + (Math.random() - .5) * 80));
    e.state = 'dive'; e.s = 0; e.shots = 1 + (Math.random() < .3 + stage * .05 ? 1 : 0); e.shotAt = [200 + Math.random() * 60, 290 + Math.random() * 70];
    e.path = path([[e.x, e.y], [e.x - side * 40, e.y - 40], [e.x - side * 80, e.y + 10], [tx + side * 60, 330], [tx - side * 30, 470], [tx + side * 40, H + 50]]);
  }
  function update(dt) {
    tNow += dt;
    for (const s of stars) { s.y += (30 + s.z * 90) * dt; if (s.y > H) { s.y = 0; s.x = Math.random() * W; } }
    parts.forEach(p => { p.t += dt; p.x += p.vx * dt; p.y += p.vy * dt; p.vx *= .98; p.vy *= .98; }); parts = parts.filter(p => p.t < p.life);
    pops.forEach(p => { p.t += dt; p.y -= 30 * dt; }); pops = pops.filter(p => p.t < .9);
    if (state !== 'run') return;
    formT += dt; if (banner && (banner.t -= dt) <= 0) banner = null;
    // statek
    if (ship.alive) {
      const sp = 300;
      if (dragX != null) { const d = dragX - ship.x; ship.x += Math.sign(d) * Math.min(Math.abs(d), sp * 1.5 * dt); }
      ship.x += (keys.r - keys.l) * sp * dt; ship.x = Math.max(20, Math.min(W - 20, ship.x));
      ship.cd -= dt; ship.inv = Math.max(0, ship.inv - dt);
      if (keys.fire) shoot();
    } else if (lives > 0) { ship.dead += dt; if (ship.dead > 1.6 && !ebullets.length) { ship.alive = true; ship.x = W / 2; ship.inv = 2; } }
    // pociski
    bullets.forEach(b => b.y -= 640 * dt); bullets = bullets.filter(b => b.y > -20);
    ebullets.forEach(b => { b.x += b.vx * dt; b.y += b.vy * dt; }); ebullets = ebullets.filter(b => b.y < H + 20);
    // wlot nowych
    for (const q of spawnQ) if ((q.t -= dt) <= 0 && !q.done) { q.done = true; const p = q.path.pts[0]; enemies.push({ x: p[0], y: p[1], c: q.c, r: q.r, kind: q.kind, hp: q.kind === 3 ? 2 : 1, state: 'enter', path: q.path, s: 0, a: 0 }); }
    spawnQ = spawnQ.filter(q => !q.done);
    // przeciwnicy
    const speed = 230 + stage * 12;
    for (const e of enemies) {
      const px = e.x, py = e.y;
      if (e.state === 'enter' || e.state === 'dive') {
        e.s += speed * (e.state === 'dive' ? 1.05 : 1) * dt; const p = at(e.path, e.s); e.x = p[0]; e.y = p[1];
        if (e.state === 'dive' && e.shots > 0 && e.y > e.shotAt[2 - e.shots] && ship.alive) {
          e.shots--; const vx = Math.max(-90, Math.min(90, (ship.x - e.x) * .5)); ebullets.push({ x: e.x, y: e.y + 10, vx, vy: 260 + stage * 8 });
        }
        if (e.s >= e.path.total) { if (e.state === 'dive') { e.y = -30; e.x = slot(e.c, e.r)[0]; } e.state = 'join'; }
      } else if (e.state === 'join') {
        const [sx, sy] = slot(e.c, e.r), d = Math.hypot(sx - e.x, sy - e.y);
        if (d < 6) e.state = 'form'; else { e.x += (sx - e.x) / d * Math.min(d, speed * dt); e.y += (sy - e.y) / d * Math.min(d, speed * dt); }
      } else { const [sx, sy] = slot(e.c, e.r); e.x = sx; e.y = sy; }
      const vx = e.x - px, vy = e.y - py; if (vx || vy) e.a = Math.atan2(vy, vx) + Math.PI / 2; if (e.state === 'form') e.a *= .85;
    }
    // nurkowania
    if (!spawnQ.length) {
      diveT -= dt;
      if (diveT <= 0 && ship.alive) {
        const form = enemies.filter(e => e.state === 'form'), n = Math.min(form.length, 1 + (Math.random() < .4 + stage * .06 ? 1 : 0) + (stage >= 3 && Math.random() < .3 ? 1 : 0));
        for (let i = 0; i < n; i++) dive(form.splice(Math.random() * form.length | 0, 1)[0]);
        diveT = Math.max(.6, 2.2 - stage * .15) * (.6 + Math.random() * .8);
      }
    }
    // trafienia
    for (const b of bullets) for (const e of enemies) {
      if (b.dead || e.dead || Math.abs(b.x - e.x) > 15 || Math.abs(b.y - e.y) > 15) continue;
      b.dead = true; e.hp--;
      if (e.hp > 0) { boom(e.x, e.y, '#ffd2a3', 6, 90); continue; }
      e.dead = true; const diving = e.state === 'dive';
      addScore([50, 80, 100, 150][e.kind] * (diving ? 2 : 1), e.x, e.y - 10);
      boom(e.x, e.y, ['#5fd7ff', '#7cf08a', '#f08a24', '#ff5a6a'][e.kind]);
      if (diving && Math.random() < .14 && !caps.length) caps.push({ x: e.x, y: e.y, t: ship.twin ? 'shield' : 'twin' });
    }
    bullets = bullets.filter(b => !b.dead); enemies = enemies.filter(e => !e.dead);
    if (ship.alive) {
      for (const b of ebullets) if (Math.abs(b.x - ship.x) < 9 && Math.abs(b.y - ship.y) < 12) { b.dead = true; if (ship.inv <= 0) hitShip(); }
      ebullets = ebullets.filter(b => !b.dead);
      for (const e of enemies) if (Math.abs(e.x - ship.x) < 22 && Math.abs(e.y - ship.y) < 20 && ship.inv <= 0) { e.dead = true; boom(e.x, e.y, '#ff5a6a'); hitShip(); }
      enemies = enemies.filter(e => !e.dead);
    }
    for (const c of caps) { c.y += 110 * dt; if (ship.alive && Math.abs(c.x - ship.x) < 22 && Math.abs(c.y - ship.y) < 22) { c.got = true; if (c.t === 'twin') ship.twin = true; else ship.inv = 6; addScore(300, c.x, c.y - 14); boom(c.x, c.y, '#5fd7ff', 12, 100); } }
    caps = caps.filter(c => !c.got && c.y < H + 20);
    // koniec etapu
    if (!enemies.length && !spawnQ.length && state === 'run') { stage++; addScore(500 + stage * 100); startStage(); }
  }

  // ── rysowanie ──
  function drawShip(x, y, s = 1) {
    const im = av('fly');
    if (!im) return drawShipOld(x, y, s);
    ctx.save(); ctx.translate(x, y); ctx.scale(s, s);
    // iskry z miotły
    for (let i = 0; i < 7; i++) { const k = ((tNow * 2.4 + i / 7) % 1), a = 1 - k; ctx.globalAlpha = a * .9; ctx.fillStyle = i % 2 ? '#ffd23f' : '#ff7a1a'; ctx.shadowColor = '#ff7a1a'; ctx.shadowBlur = 8; ctx.beginPath(); ctx.arc(-9 + Math.sin(i * 5 + tNow * 9) * 4, 22 + k * 26, 2.8 * a + .6, 0, 7); ctx.fill(); }
    ctx.globalAlpha = 1; ctx.shadowBlur = 0;
    ctx.translate(0, Math.sin(tNow * 5) * 1.5); ctx.rotate(-.36);
    ctx.shadowColor = '#f08a24'; ctx.shadowBlur = 10;
    const h = 62, w = h * im.width / im.height; ctx.drawImage(im, -w / 2 - 2, -h * .55, w, h);
    ctx.restore();
  }
  function drawShipOld(x, y, s = 1) {
    ctx.save(); ctx.translate(x, y); ctx.scale(s, s);
    const fl = 6 + Math.sin(tNow * 40) * 3; ctx.fillStyle = '#5fd7ff'; ctx.shadowColor = '#5fd7ff'; ctx.shadowBlur = 10;
    ctx.beginPath(); ctx.moveTo(-5, 12); ctx.lineTo(0, 12 + fl); ctx.lineTo(5, 12); ctx.fill();
    ctx.shadowColor = '#f08a24'; ctx.shadowBlur = 12;
    const g = ctx.createLinearGradient(-18, 0, 18, 0); g.addColorStop(0, '#2a2a31'); g.addColorStop(.5, '#5a5a66'); g.addColorStop(1, '#2a2a31');
    ctx.fillStyle = g; ctx.beginPath(); ctx.moveTo(0, -20); ctx.lineTo(7, -4); ctx.lineTo(19, 8); ctx.lineTo(19, 14); ctx.lineTo(6, 10); ctx.lineTo(0, 14); ctx.lineTo(-6, 10); ctx.lineTo(-19, 14); ctx.lineTo(-19, 8); ctx.lineTo(-7, -4); ctx.closePath(); ctx.fill();
    ctx.strokeStyle = '#f08a24'; ctx.lineWidth = 1.5; ctx.stroke(); ctx.shadowBlur = 0;
    ctx.fillStyle = '#f08a24'; ctx.fillRect(-19, 4, 3, 10); ctx.fillRect(16, 4, 3, 10);
    ctx.fillStyle = '#ffd2a3'; ctx.beginPath(); ctx.ellipse(0, -4, 3.5, 7, 0, 0, 7); ctx.fill();
    ctx.restore();
  }
  function draw() {
    const g = ctx.createLinearGradient(0, 0, 0, H); g.addColorStop(0, '#0b0b14'); g.addColorStop(1, '#16121c'); ctx.fillStyle = g; ctx.fillRect(0, 0, W, H);
    for (const s of stars) { ctx.globalAlpha = .3 + s.z * .6; ctx.fillStyle = s.z > .9 ? '#ffd2a3' : '#fff'; ctx.fillRect(s.x, s.y, s.z * 2, s.z * 2 + (s.z > .9 ? 2 : 0)); } ctx.globalAlpha = 1;
    // przeciwnicy
    for (const e of enemies) {
      const im = spr('sp-alien' + e.kind), sz = e.kind === 3 ? 34 : 28, flap = e.state === 'form' ? 1 + Math.sin(tNow * 6 + e.c) * .06 : 1;
      ctx.save(); ctx.translate(e.x, e.y); ctx.rotate(e.state === 'form' ? 0 : e.a); ctx.scale(flap, 1);
      ctx.shadowColor = ['#5fd7ff', '#7cf08a', '#f08a24', '#ff5a6a'][e.kind]; ctx.shadowBlur = 10;
      if (e.kind === 3 && e.hp === 1) { ctx.filter = 'brightness(1.4) saturate(2)'; ctx.shadowColor = '#fff'; ctx.shadowBlur = 16; }
      if (im) ctx.drawImage(im, -sz / 2, -sz / 2, sz, sz); else { ctx.fillStyle = ctx.shadowColor; ctx.fillRect(-sz / 2, -sz / 2, sz, sz); }
      ctx.restore();
    }
    // pociski
    ctx.save(); ctx.shadowBlur = 10;
    ctx.shadowColor = '#f08a24'; ctx.fillStyle = '#ffe0b8'; for (const b of bullets) ctx.fillRect(b.x - 1.5, b.y - 8, 3, 14);
    ctx.shadowColor = '#ff5a6a'; ctx.fillStyle = '#ffb0b8'; for (const b of ebullets) { ctx.beginPath(); ctx.ellipse(b.x, b.y, 3, 6, Math.atan2(b.vy, b.vx) - Math.PI / 2, 0, 7); ctx.fill(); }
    ctx.restore();
    for (const c of caps) {
      ctx.save(); ctx.translate(c.x, c.y); ctx.rotate(Math.sin(tNow * 4) * .3); ctx.shadowColor = '#5fd7ff'; ctx.shadowBlur = 14; ctx.fillStyle = '#0b2530'; rr(ctx, -12, -9, 24, 18, 6); ctx.fill(); ctx.strokeStyle = '#5fd7ff'; ctx.lineWidth = 2; ctx.stroke();
      ctx.fillStyle = '#bfeaff'; ctx.font = '800 12px ' + FONT; ctx.textAlign = 'center'; ctx.textBaseline = 'middle'; ctx.fillText(c.t === 'twin' ? '×2' : '◈', 0, 1); ctx.restore();
    }
    if (ship.alive && state !== 'over') {
      if (!(ship.inv > 0 && ship.inv < 2.1 && Math.floor(tNow * 12) % 2)) drawShip(ship.x, ship.y);
      if (ship.inv > 2.1) { ctx.save(); ctx.strokeStyle = '#5fd7ff'; ctx.shadowColor = '#5fd7ff'; ctx.shadowBlur = 12; ctx.lineWidth = 2; ctx.globalAlpha = .6 + Math.sin(tNow * 10) * .3; ctx.beginPath(); ctx.arc(ship.x, ship.y, 26, 0, 7); ctx.stroke(); ctx.restore(); }
    }
    for (const p of parts) { ctx.globalAlpha = 1 - p.t / p.life; ctx.fillStyle = p.col; ctx.fillRect(p.x, p.y, p.s, p.s); } ctx.globalAlpha = 1;
    ctx.font = '700 13px ' + FONT; ctx.textAlign = 'center';
    for (const p of pops) { ctx.globalAlpha = 1 - p.t / .9; ctx.fillStyle = '#ffd2a3'; ctx.fillText(p.text, p.x, p.y); } ctx.globalAlpha = 1;
    // pasek
    ctx.fillStyle = '#f2f2f4'; ctx.font = '700 16px ' + FONT; ctx.textAlign = 'left'; ctx.fillText(String(score).padStart(6, '0'), 12, 24);
    ctx.textAlign = 'right'; ctx.fillStyle = '#ffd2a3'; ctx.fillText(tr('Etap ', 'Stage ') + (stage + 1), W - 12, 24);
    for (let i = 0; i < Math.min(6, lives - (ship.alive ? 1 : 0)); i++) drawShip(20 + i * 24, H - 14, .55);
    if (ship.twin) { ctx.textAlign = 'right'; ctx.fillStyle = '#5fd7ff'; ctx.font = '700 13px ' + FONT; ctx.fillText('×2', W - 12, H - 10); }
    if (banner && state === 'run') { ctx.textAlign = 'center'; ctx.globalAlpha = Math.min(1, banner.t * 2); ctx.fillStyle = '#ffd2a3'; ctx.font = '800 30px ' + FONT; ctx.shadowColor = '#f08a24'; ctx.shadowBlur = 16; ctx.fillText(banner.text, W / 2, H / 2); ctx.shadowBlur = 0; ctx.globalAlpha = 1; }
    if (state === 'ready') overlay(ctx, W, H, tr('Galaktyka', 'Galaxy'), TAP());
    if (state === 'over') overlay(ctx, W, H, tr('Koniec gry', 'Game over'), tr('Wynik: ', 'Score: ') + score + ' · ' + TAP());
  }

  // ── sterowanie ──
  const KEYS = { arrowleft: 'l', a: 'l', arrowright: 'r', d: 'r', ' ': 'fire', z: 'fire', k: 'fire', arrowup: 'fire', w: 'fire' };
  const offK = onKeys(e => {
    const k = e.key.toLowerCase(); if (!(k in KEYS)) return false;
    if (state !== 'run') { if (!e.repeat) go(); return; }
    keys[KEYS[k]] = 1; if (KEYS[k] === 'fire' && !e.repeat) shoot();
  });
  const up = e => { const k = e.key.toLowerCase(); if (k in KEYS) keys[KEYS[k]] = 0; };
  const blur = () => { keys.l = keys.r = keys.fire = 0; dragX = null; };
  addEventListener('keyup', up); addEventListener('blur', blur);
  // przesuwanie palcem lub myszą po planszy prowadzi statek i strzela
  const c = cb.c;
  c.onpointerdown = e => { if (state !== 'run') { go(); return; } c.setPointerCapture(e.pointerId); dragX = cb.pos(e).x; keys.fire = 1; shoot(); };
  c.onpointermove = e => { if (dragX != null) dragX = cb.pos(e).x; };
  c.onpointerup = c.onpointercancel = () => { dragX = null; keys.fire = 0; };
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), button('?', () => modal(tr('Galaktyka', 'Galaxy'),
    tr('Obcy wlatują falami, ustawiają się w formację i nurkują na twój statek. Zestrzel wszystkich, by przejść do kolejnego etapu – trafienie w nurkującego daje podwójne punkty. Czerwony dowódca wytrzymuje dwa trafienia. Czasem wypada kapsuła: ×2 to podwójne działo, ◈ to tarcza. Co 10 000 punktów dostajesz dodatkowy statek. Sterowanie: ←→ lub A/D – ruch, spacja – ogień (przytrzymaj); można też prowadzić statek palcem lub myszą po planszy.',
      'Aliens fly in waves, line up in formation and dive at your ship. Shoot them all to clear the stage – hitting a diver scores double. The red commander takes two hits. Sometimes a capsule drops: ×2 is a twin cannon, ◈ is a shield. Every 10,000 points gives an extra ship. Controls: ←→ or A/D move, space fires (hold); you can also steer by dragging on the screen.'), [['OK']])));
  parts = [];
  fresh();
  const stopLoop = loop(dt => { update(dt); draw(); });
  return { resize: cb.fit, stop() { stopLoop(); offK(); removeEventListener('keyup', up); removeEventListener('blur', blur); } };
}
