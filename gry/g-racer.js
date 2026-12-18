'use strict';
// ── Wyścig ── jazda z czasem w pseudo-3D: trasa z odcinków (zakręty, wzniesienia), ruch uliczny, punkty kontrolne
function racer() {
  const W = 640, H = 360, SEG = 200, RUMBLE = 3, ROADW = 2000, CAMH = 1000, DEPTH = 1 / Math.tan(50 * Math.PI / 180), DRAW = 170;
  const MAXS = SEG * 60, ACC = MAXS / 5, BRAKE = -MAXS, DECEL = -MAXS / 5, OFFDEC = -MAXS / 2, OFFLIM = MAXS / 4, CENTRI = .3;
  const PLAYER_Z = CAMH * DEPTH, CARW = 500, STAGES = 5, STAGE_SEGS = 2200;
  const keys = { l: 0, r: 0, gas: 0, brake: 0 };
  const mk = (label, k, cls) => {
    const b = el('button', 'btn pad' + (cls ? ' ' + cls : ''), label);
    b.onpointerdown = e => { e.preventDefault(); if (state !== 'run') { go(); return; } keys[k] = 1; };
    b.onpointerup = b.onpointerleave = b.onpointercancel = () => keys[k] = 0;
    b.oncontextmenu = e => e.preventDefault(); return b;
  };
  const cb = canvasBox(W, H, [mk('◀', 'l'), mk('▲', 'gas'), mk('▼', 'brake'), mk('▶', 'r'), mk('⇧', 'gas', 'primary'), mk('⇩', 'brake')]);
  const ctx = cb.ctx;
  const THEMES = [
    { sky: ['#2b1838', '#f0903a'], fog: '#c8704a', grass: ['#5a3e26', '#4e3520'], rumble: ['#f2f2f4', '#e5484d'], road: ['#4a4a52', '#45454d'], lane: '#f2f2f4', hill: '#3a2232', tree: 'palm' },
    { sky: ['#05070f', '#1a2440'], fog: '#141a2c', grass: ['#141822', '#10131b'], rumble: ['#5fd7ff', '#1d2a3a'], road: ['#26262c', '#232329'], lane: '#5fd7ff', hill: '#0d1222', tree: 'lamp' },
    { sky: ['#1e2a3a', '#7a8a96'], fog: '#5c6a70', grass: ['#24502e', '#1f4627'], rumble: ['#f2f2f4', '#f08a24'], road: ['#4a4a50', '#45454b'], lane: '#f2f2f4', hill: '#24342e', tree: 'pine' },
    { sky: ['#2a3446', '#b8c8da'], fog: '#a8b6c6', grass: ['#e4eaf2', '#d4dce8'], rumble: ['#e5484d', '#f2f2f4'], road: ['#55555d', '#505058'], lane: '#ffd36b', hill: '#7a8aa0', tree: 'pine' },
    { sky: ['#1a0a0c', '#7a2a18'], fog: '#5a2418', grass: ['#2a1a16', '#241612'], rumble: ['#f08a24', '#16161a'], road: ['#38343a', '#343036'], lane: '#f08a24', hill: '#2a1210', tree: 'lamp' }
  ];
  // ── grafiki (rysowane raz) ──
  function off(w, h, draw) { const c = document.createElement('canvas'); c.width = w; c.height = h; draw(c.getContext('2d')); return c; }
  function carImg(body, top, brake, lean, witch) {
    return off(160, 84, g => {
      g.translate(80, 0); g.transform(1, 0, lean * .12, 1, 0, 0); g.translate(-80, 0);
      g.fillStyle = '#00000066'; g.beginPath(); g.ellipse(80, 78, 74, 7, 0, 0, 7); g.fill();
      g.fillStyle = '#111114'; rr(g, 10, 54, 30, 26, 5); g.fill(); rr(g, 120, 54, 30, 26, 5); g.fill();
      const q = g.createLinearGradient(0, 30, 0, 72); q.addColorStop(0, body); q.addColorStop(1, shade(body, -.45)); g.fillStyle = q; rr(g, 4, 34, 152, 36, 10); g.fill();
      g.fillStyle = top; g.beginPath(); g.moveTo(34, 36); g.lineTo(46, 8); g.lineTo(114, 8); g.lineTo(126, 36); g.fill();
      g.fillStyle = '#1a2230'; g.beginPath(); g.moveTo(42, 34); g.lineTo(51, 13); g.lineTo(109, 13); g.lineTo(118, 34); g.fill();
      g.fillStyle = '#ffffff22'; g.fillRect(52, 15, 22, 4);
      if (witch) { const wb = spr('sp-witch-bust'); if (wb) g.drawImage(wb, 56, -4, 48, 48 * wb.height / wb.width); }
      g.shadowColor = '#ff3a4a'; g.shadowBlur = brake ? 16 : 6; g.fillStyle = brake ? '#ff7a84' : '#e5484d'; rr(g, 12, 42, 34, 9, 3); g.fill(); rr(g, 114, 42, 34, 9, 3); g.fill(); g.shadowBlur = 0;
      g.fillStyle = '#16161a'; rr(g, 58, 50, 44, 12, 3); g.fill(); g.fillStyle = '#f2f2f4'; g.fillRect(62, 53, 36, 6);
      g.fillStyle = '#2a2a30'; g.beginPath(); g.arc(30, 70, 4, 0, 7); g.arc(130, 70, 4, 0, 7); g.fill();
    });
  }
  function shade(hex, k) { const n = parseInt(hex.slice(1), 16), f = c => Math.max(0, Math.min(255, Math.round(c * (1 + k)))); return 'rgb(' + f(n >> 16) + ',' + f((n >> 8) & 255) + ',' + f(n & 255) + ')'; }
  const mkP = () => [-1, 0, 1].map(l => [carImg('#f08a24', '#c46a12', false, l, 1), carImg('#f08a24', '#c46a12', true, l, 1)]);
  let PCAR = mkP(); (function w() { if (!spr('sp-witch-bust')) setTimeout(w, 200); else PCAR = mkP(); })();
  const TCARS = [['#5fd7ff', '#3a9ec0'], ['#e8e8ee', '#b8b8c2'], ['#e5484d', '#a82a30'], ['#4ade80', '#2a9a52'], ['#ffd36b', '#c89a30'], ['#9a7cff', '#6a50c8']].map(([a, b]) => carImg(a, b, false, 0));
  const SPR = {
    palm: off(120, 220, g => { g.strokeStyle = '#6a4424'; g.lineWidth = 10; g.beginPath(); g.moveTo(64, 220); g.quadraticCurveTo(50, 120, 62, 40); g.stroke(); g.fillStyle = '#2f6a3a'; for (let i = 0; i < 7; i++) { const a = -Math.PI / 2 + (i - 3) * .45; g.beginPath(); g.moveTo(62, 40); g.quadraticCurveTo(62 + Math.cos(a) * 40, 40 + Math.sin(a) * 30 - 10, 62 + Math.cos(a) * 58, 40 + Math.sin(a) * 20 + 30); g.quadraticCurveTo(62 + Math.cos(a) * 30, 46 + Math.sin(a) * 16, 62, 46); g.fill(); } }),
    pine: off(120, 220, g => { g.fillStyle = '#4a3020'; g.fillRect(54, 170, 12, 50); for (let i = 0; i < 4; i++) { g.fillStyle = i % 2 ? '#1e5a32' : '#24683a'; g.beginPath(); g.moveTo(60, 10 + i * 34); g.lineTo(10 + i * 4, 90 + i * 30); g.lineTo(110 - i * 4, 90 + i * 30); g.fill(); } g.fillStyle = '#ffffff18'; g.beginPath(); g.moveTo(60, 10); g.lineTo(40, 70); g.lineTo(60, 60); g.fill(); }),
    lamp: off(70, 240, g => { g.fillStyle = '#3a3a44'; g.fillRect(31, 30, 8, 210); g.fillRect(31, 24, 30, 6); g.shadowColor = '#ffd2a3'; g.shadowBlur = 20; g.fillStyle = '#fff4e4'; rr(g, 46, 26, 20, 8, 3); g.fill(); }),
    bush: off(120, 60, g => { g.fillStyle = '#1e4a28'; for (const [x, y, r] of [[30, 40, 24], [60, 30, 30], [92, 40, 24]]) { g.beginPath(); g.arc(x, y, r, 0, 7); g.fill(); } g.fillStyle = '#ffffff12'; g.beginPath(); g.arc(56, 22, 14, 0, 7); g.fill(); }),
    rock: off(120, 70, g => { g.fillStyle = '#6a6470'; g.beginPath(); g.moveTo(8, 70); g.lineTo(24, 22); g.lineTo(60, 6); g.lineTo(98, 24); g.lineTo(114, 70); g.fill(); g.fillStyle = '#ffffff22'; g.beginPath(); g.moveTo(24, 22); g.lineTo(60, 6); g.lineTo(54, 30); g.fill(); }),
    sign: off(220, 160, g => { g.fillStyle = '#3a3a44'; g.fillRect(30, 90, 10, 70); g.fillRect(180, 90, 10, 70); g.fillStyle = '#121216'; rr(g, 4, 6, 212, 96, 10); g.fill(); g.strokeStyle = '#f08a24'; g.lineWidth = 4; g.stroke(); const em = spr('emblem'); if (em) { const h = 74, w = h * em.width / em.height; g.drawImage(em, 30, 16, w, h); } g.fillStyle = '#ffd2a3'; g.font = '800 34px ' + FONT; g.textBaseline = 'middle'; g.fillText('PAKER', 92, 56); })
  };
  const ARCH = off(520, 200, g => {
    g.fillStyle = '#3a3a44'; g.fillRect(0, 30, 18, 170); g.fillRect(502, 30, 18, 170);
    g.fillStyle = '#121216'; g.fillRect(0, 10, 520, 50); for (let i = 0; i < 26; i++) for (let j = 0; j < 2; j++) if ((i + j) % 2) { g.fillStyle = '#f2f2f4'; g.fillRect(i * 20, 12 + j * 10, 20, 10); }
    g.fillStyle = '#f08a24'; g.shadowColor = '#f08a24'; g.shadowBlur = 12; g.fillRect(0, 34, 520, 22); g.shadowBlur = 0;
    const em = spr('emblem'); if (em) { const h = 36, w = h * em.width / em.height; g.drawImage(em, 260 - w / 2, 24 - 2, w, h); }
  });
  const BG = THEMES.map((th, i) => off(1280, 200, g => {
    let s = 11 + i * 7; const R = () => (s = (s * 9301 + 49297) % 233280) / 233280;
    g.fillStyle = th.hill; g.beginPath(); g.moveTo(0, 200);
    for (let x = 0; x <= 1280; x += 40) g.lineTo(x, 200 - 50 - Math.sin(x / 1280 * Math.PI * 6) * 22 - Math.sin(x / 1280 * Math.PI * 14) * 10 - R() * 12);
    g.lineTo(1280, 200); g.fill();
    if (i === 1 || i === 4) { for (let x = 0; x < 1280; x += 30 + R() * 30) { const h = 30 + R() * 90, w = 20 + R() * 30; g.fillStyle = shade(th.hill, .3); g.fillRect(x, 200 - h, w, h); g.fillStyle = (i === 1 ? '#5fd7ff' : '#f08a24') + '55'; for (let y = 200 - h + 6; y < 196; y += 10) for (let wx = x + 4; wx < x + w - 4; wx += 7) if (R() < .4) g.fillRect(wx, y, 3, 4); } }
  }));

  // ── trasa ──
  let segs, trackLen;
  const easeIn = (a, b, p) => a + (b - a) * p * p, easeInOut = (a, b, p) => a + (b - a) * (-Math.cos(p * Math.PI) / 2 + .5);
  function lastY() { return segs.length ? segs[segs.length - 1].y2 : 0; }
  function addSeg(curve, y) { const n = segs.length; segs.push({ i: n, y1: lastY(), y2: y, curve, sprites: [], cars: [], dark: Math.floor(n / RUMBLE) % 2, th: Math.min(STAGES - 1, Math.floor(n / STAGE_SEGS)) }); }
  function addRoad(enter, hold, leave, curve, y) {
    const sy = lastY(), ey = sy + y * SEG, tot = enter + hold + leave;
    for (let n = 0; n < enter; n++) addSeg(easeIn(0, curve, n / enter), easeInOut(sy, ey, n / tot));
    for (let n = 0; n < hold; n++) addSeg(curve, easeInOut(sy, ey, (enter + n) / tot));
    for (let n = 0; n < leave; n++) addSeg(easeInOut(curve, 0, n / leave), easeInOut(sy, ey, (enter + hold + n) / tot));
  }
  function buildTrack() {
    segs = []; let s = 2024; const R = () => (s = (s * 9301 + 49297) % 233280) / 233280;
    addRoad(30, 40, 30, 0, 0);
    while (segs.length < STAGES * STAGE_SEGS - 200) {
      const k = R(), len = 25 + (R() * 50 | 0), c = (R() < .5 ? -1 : 1) * (2 + R() * 4), hill = (R() < .5 ? -1 : 1) * (10 + R() * 40);
      if (k < .2) addRoad(len, len, len, 0, 0);
      else if (k < .45) addRoad(len, len, len, c, 0);
      else if (k < .6) addRoad(len, len, len, 0, hill);
      else if (k < .8) addRoad(len, len, len, c, hill);
      else { addRoad(len >> 1, len >> 1, len >> 1, c, 0); addRoad(len >> 1, len >> 1, len >> 1, -c, 0); }
    }
    addRoad(60, 60, 80, 0, -lastY() / SEG);
    trackLen = segs.length * SEG;
    // pobocze
    for (let n = 20; n < segs.length; n += 3 + (R() * 4 | 0)) {
      const th = THEMES[segs[n].th], side = R() < .5 ? -1 : 1, r = R();
      const t = r < .55 ? th.tree : r < .75 ? (th.tree === 'pine' ? 'rock' : 'bush') : r < .85 ? 'sign' : th.tree;
      segs[n].sprites.push({ img: SPR[t], w: t === 'sign' ? 1100 : t === 'lamp' ? 420 : t === 'rock' || t === 'bush' ? 700 : 900, off: side * (1.25 + R() * 1.6) });
    }
    for (let st = 1; st <= STAGES; st++) { const n = (st * STAGE_SEGS) % segs.length; segs[n].arch = true; segs[n].sprites = []; }
    segs[8].arch = true;
  }
  let cars;
  function buildCars() {
    cars = [];
    for (let i = 0; i < 70; i++) {
      const z = (20 + Math.random() * (segs.length - 20) | 0) * SEG, lane = [-.66, 0, .66][Math.random() * 3 | 0];
      const c = { off: lane, z, speed: MAXS * (.22 + Math.random() * .3), img: TCARS[Math.random() * TCARS.length | 0] };
      cars.push(c); seg(z).cars.push(c);
    }
  }
  const seg = z => segs[Math.floor(z / SEG) % segs.length];

  // ── stan gry ──
  let pos, speed, px, time, score, stage, laps, state, banner, skyOff = 0, tNow = 0, crash = 0, lastSegI = 0;
  function fresh() { pos = 0; speed = 0; px = 0; time = 50; score = 0; stage = 0; laps = 0; banner = null; crash = 0; lastSegI = 0; buildCars(); state = 'ready'; info(); }
  function info() { $('#info').textContent = tr('Etap ', 'Stage ') + (stage + 1) + ' · ' + tr('wynik ', 'score ') + Math.floor(score) + ' · ' + tr('rekord ', 'best ') + best('wyscig', Math.floor(score)); }
  function go() { if (state === 'ready') state = 'run'; else if (state === 'over') { fresh(); state = 'run'; } }
  const overlap = (x1, w1, x2, w2, k = 1) => Math.abs(x1 - x2) < (w1 + w2) * k / 2;
  function update(dt) {
    tNow += dt;
    if (banner && (banner.t -= dt) <= 0) banner = null;
    if (state !== 'run') { if (state === 'over') speed = Math.max(0, speed + DECEL * 2 * dt); pos = (pos + speed * dt) % trackLen; return; }
    const ps = seg(pos + PLAYER_Z), pct = speed / MAXS, dx = dt * 2 * pct;
    pos = (pos + speed * dt) % trackLen;
    if (keys.l) px -= dx; if (keys.r) px += dx;
    px -= dx * pct * ps.curve * CENTRI;
    if (keys.gas) speed += ACC * dt; else if (keys.brake) speed += BRAKE * dt; else speed += DECEL * dt;
    if ((px < -1 || px > 1) && speed > OFFLIM) speed += OFFDEC * dt;
    // przeszkody na poboczu
    if (px < -1 || px > 1) for (const s of ps.sprites) {
      const sw = s.w / ROADW;
      if (overlap(px, CARW / ROADW, s.off + sw / 2 * Math.sign(s.off), sw * .6)) { speed = MAXS / 6; pos = (ps.i * SEG - PLAYER_Z + trackLen) % trackLen; crash = .4; break; }
    }
    // ruch uliczny
    for (const c of ps.cars) if (speed > c.speed && overlap(px, CARW / ROADW, c.off, CARW / ROADW, .8)) { speed = c.speed * (c.speed / speed); pos = (c.z - PLAYER_Z + trackLen) % trackLen; crash = .4; break; }
    px = Math.max(-2.5, Math.min(2.5, px)); speed = Math.max(0, Math.min(MAXS, speed));
    crash = Math.max(0, crash - dt);
    for (const c of cars) {
      const old = seg(c.z);
      // omijanie gracza i innych aut
      const ahead = seg(c.z + SEG * 8);
      if (Math.abs(c.z - pos) < SEG * 40 && ahead.i >= seg(pos + PLAYER_Z).i && Math.abs(c.off - px) < .4 && c.z > pos) c.off += (c.off > px ? 1 : -1) * dt * .5;
      c.off = Math.max(-.85, Math.min(.85, c.off));
      c.z = (c.z + c.speed * dt) % trackLen;
      const nw = seg(c.z); if (nw !== old) { old.cars.splice(old.cars.indexOf(c), 1); nw.cars.push(c); }
    }
    skyOff += ps.curve * pct * dt * .015;
    score += speed * dt / 200;
    time -= dt;
    // punkty kontrolne
    const si = ps.i;
    if (si < lastSegI - 100) laps++;
    lastSegI = si;
    const st = laps * STAGES + Math.floor(si / STAGE_SEGS);
    if (st > stage) { stage = st; const bonus = Math.max(30, 48 - laps * 5); time += bonus; banner = { t: 2.5, text: tr('Punkt kontrolny! +', 'Checkpoint! +') + bonus + ' s' }; score += 2000; }
    if (time <= 0) { time = 0; state = 'over'; best('wyscig', Math.floor(score)); }
    info.t = (info.t || 0) + dt; if (info.t > .5) { info.t = 0; info(); }
  }

  // ── rysowanie ──
  function project(p, cx, cy, cz) {
    p.cx = -cx; p.cy = p.wy - cy; p.cz = p.wz - cz;
    p.sc = DEPTH / p.cz; p.sx = Math.round(W / 2 + p.sc * p.cx * W / 2); p.sy = Math.round(H / 2 - p.sc * p.cy * H / 2); p.sw = Math.round(p.sc * ROADW * W / 2);
  }
  function poly(x1, y1, x2, y2, x3, y3, x4, y4, c) { ctx.fillStyle = c; ctx.beginPath(); ctx.moveTo(x1, y1); ctx.lineTo(x2, y2); ctx.lineTo(x3, y3); ctx.lineTo(x4, y4); ctx.fill(); }
  function drawSprite(img, ww, sc, x, y, ox, clip) {
    const dw = ww * sc * W / 2, dh = dw * img.height / img.width, dx = x + dw * ox, dy = y - dh;
    if (dw < 1 || dw > W * 4) return;
    const ch = clip ? Math.max(0, dy + dh - clip) : 0; if (ch >= dh) return;
    ctx.drawImage(img, 0, 0, img.width, img.height - img.height * ch / dh, dx, dy, dw, dh - ch);
  }
  const P1 = {}, P2 = {};
  function draw() {
    const base = seg(pos), bp = (pos % SEG) / SEG, ps = seg(pos + PLAYER_Z), pp = ((pos + PLAYER_Z) % SEG) / SEG, py = ps.y1 + (ps.y2 - ps.y1) * pp;
    const th = THEMES[ps.th];
    const sk = ctx.createLinearGradient(0, 0, 0, H / 2 + 20); sk.addColorStop(0, th.sky[0]); sk.addColorStop(1, th.sky[1]); ctx.fillStyle = sk; ctx.fillRect(0, 0, W, H);
    if (ps.th === 0) { const q = ctx.createRadialGradient(W / 2, H / 2 - 10, 4, W / 2, H / 2 - 10, 70); q.addColorStop(0, '#fff4c8'); q.addColorStop(.35, '#ffb25c'); q.addColorStop(1, '#ffb25c00'); ctx.fillStyle = q; ctx.fillRect(W / 2 - 80, H / 2 - 90, 160, 160); }
    const bg = BG[ps.th], ox = -(((skyOff * 1280) % 1280 + 1280) % 1280), by = H / 2 + 30 - bg.height - py / 2000 * 4;
    ctx.drawImage(bg, ox, by); ctx.drawImage(bg, ox + 1280, by);
    let maxy = H, x = 0, dx = -(base.curve * bp);
    const list = [];
    for (let n = 0; n < DRAW; n++) {
      const s = segs[(base.i + n) % segs.length], looped = s.i < base.i, cz = pos - (looped ? trackLen : 0);
      P1.wy = s.y1; P1.wz = s.i * SEG; P2.wy = s.y2; P2.wz = (s.i + 1) * SEG;
      project(P1, px * ROADW - x, py + CAMH, cz); project(P2, px * ROADW - x - dx, py + CAMH, cz);
      x += dx; dx += s.curve;
      s.clip = maxy; s.sx = P1.sx; s.sy = P1.sy; s.sc = P1.sc; s.sx2 = P2.sx; s.sy2 = P2.sy; s.sc2 = P2.sc; s.vis = false;
      if (P1.cz <= DEPTH || P2.sy >= P1.sy || P2.sy >= maxy) continue;
      s.vis = true;
      const T = THEMES[s.th], d = s.dark, r1 = P1.sw / 6, r2 = P2.sw / 6, l1 = P1.sw / 32, l2 = P2.sw / 32;
      ctx.fillStyle = T.grass[d]; ctx.fillRect(0, P2.sy, W, P1.sy - P2.sy + 1);
      poly(P1.sx - P1.sw - r1, P1.sy, P1.sx - P1.sw, P1.sy, P2.sx - P2.sw, P2.sy, P2.sx - P2.sw - r2, P2.sy, T.rumble[d]);
      poly(P1.sx + P1.sw + r1, P1.sy, P1.sx + P1.sw, P1.sy, P2.sx + P2.sw, P2.sy, P2.sx + P2.sw + r2, P2.sy, T.rumble[d]);
      poly(P1.sx - P1.sw, P1.sy, P1.sx + P1.sw, P1.sy, P2.sx + P2.sw, P2.sy, P2.sx - P2.sw, P2.sy, T.road[d]);
      if (!d) for (const k of [-1 / 3, 1 / 3]) { const a = P1.sx + P1.sw * 2 * k, b = P2.sx + P2.sw * 2 * k; poly(a - l1, P1.sy, a + l1, P1.sy, b + l2, P2.sy, b - l2, P2.sy, T.lane); }
      if (s.arch) { const k = 4; for (let i = 0; i < 8; i++) poly(P1.sx - P1.sw + i * P1.sw / k, P1.sy, P1.sx - P1.sw + (i + .5) * P1.sw / k, P1.sy, P2.sx - P2.sw + (i + .5) * P2.sw / k, P2.sy, P2.sx - P2.sw + i * P2.sw / k, P2.sy, i % 2 ? '#16161a' : '#f2f2f4'); }
      const f = Math.min(.85, (n / DRAW) ** 1.6 * 1.1); if (f > .02) { ctx.globalAlpha = f; ctx.fillStyle = T.fog; ctx.fillRect(0, P2.sy, W, P1.sy - P2.sy + 1); ctx.globalAlpha = 1; }
      maxy = P2.sy;
    }
    // duszki od najdalszych
    for (let n = DRAW - 1; n > 0; n--) {
      const s = segs[(base.i + n) % segs.length]; if (!s.sc || s.sc <= 0 || s.sy > H + 400) continue;
      for (const c of s.cars) {
        const p = (c.z % SEG) / SEG, sc = s.sc + (s.sc2 - s.sc) * p, sx = s.sx + (s.sx2 - s.sx) * p + sc * c.off * ROADW * W / 2, sy = s.sy + (s.sy2 - s.sy) * p;
        if (sc > 0) drawSprite(c.img, CARW, sc, sx, sy, -.5, s.clip);
      }
      for (const sp of s.sprites) drawSprite(sp.img, sp.w, s.sc, s.sx + s.sc * sp.off * ROADW * W / 2, s.sy, sp.off < 0 ? -1 : 0, s.clip);
      if (s.arch && s.sc > 0) drawSprite(ARCH, ROADW * 2.5, s.sc, s.sx, s.sy, -.5, s.clip);
    }
    // gracz
    const lean = keys.l && speed > 0 ? 0 : keys.r && speed > 0 ? 2 : 1, bounce = (speed > 0 ? Math.sin(tNow * 30) * (px < -1 || px > 1 ? 2.5 : .8) : 0) + (crash > 0 ? Math.sin(crash * 60) * 3 : 0);
    const img = PCAR[lean][keys.brake && speed > 0 ? 1 : 0], cw = 180, ch = cw * img.height / img.width;
    ctx.drawImage(img, W / 2 - cw / 2, H - ch - 6 + bounce, cw, ch);
    if (speed > MAXS * .6 && Math.random() < .5) { ctx.fillStyle = '#ffffff30'; ctx.fillRect(W / 2 - 60 + Math.random() * 120, H - 12, 3, 3); }
    hud();
  }
  function hud() {
    ctx.save(); ctx.textBaseline = 'middle';
    ctx.fillStyle = '#0d0d10b0'; rr(ctx, W / 2 - 60, 8, 120, 44, 10); ctx.fill(); ctx.strokeStyle = '#f08a2488'; ctx.lineWidth = 1.5; ctx.stroke();
    ctx.textAlign = 'center'; ctx.font = '600 11px ' + FONT; ctx.fillStyle = '#ffd2a3'; ctx.fillText(tr('CZAS', 'TIME'), W / 2, 18);
    ctx.font = '800 24px ' + FONT; ctx.fillStyle = time < 10 && Math.floor(tNow * 4) % 2 ? '#e5484d' : '#f2f2f4'; ctx.fillText(Math.ceil(time), W / 2, 38);
    ctx.textAlign = 'left'; ctx.fillStyle = '#0d0d10b0'; rr(ctx, 8, 8, 132, 30, 8); ctx.fill(); ctx.stroke(); ctx.font = '700 15px ' + FONT; ctx.fillStyle = '#f2f2f4'; ctx.fillText(String(Math.floor(score)).padStart(7, '0'), 18, 24);
    ctx.textAlign = 'right'; ctx.fillStyle = '#0d0d10b0'; rr(ctx, W - 108, 8, 100, 30, 8); ctx.fill(); ctx.stroke(); ctx.fillStyle = '#ffd2a3'; ctx.fillText(tr('Etap ', 'Stage ') + (stage + 1), W - 18, 24);
    // prędkościomierz
    const kmh = Math.round(speed / MAXS * 260), cx = W - 62, cy = H - 40;
    ctx.fillStyle = '#0d0d10b0'; ctx.beginPath(); ctx.arc(cx, cy, 44, Math.PI, 0); ctx.lineTo(cx + 44, cy + 20); ctx.lineTo(cx - 44, cy + 20); ctx.fill();
    ctx.lineWidth = 6; ctx.strokeStyle = '#2a2a31'; ctx.beginPath(); ctx.arc(cx, cy, 34, Math.PI, 0); ctx.stroke();
    ctx.strokeStyle = '#f08a24'; ctx.shadowColor = '#f08a24'; ctx.shadowBlur = 8; ctx.beginPath(); ctx.arc(cx, cy, 34, Math.PI, Math.PI + Math.PI * speed / MAXS); ctx.stroke(); ctx.shadowBlur = 0;
    ctx.textAlign = 'center'; ctx.fillStyle = '#f2f2f4'; ctx.font = '800 18px ' + FONT; ctx.fillText(kmh, cx, cy - 4); ctx.font = '600 10px ' + FONT; ctx.fillStyle = '#ffd2a3'; ctx.fillText('km/h', cx, cy + 12);
    if (banner && state === 'run') { ctx.font = '800 26px ' + FONT; ctx.globalAlpha = Math.min(1, banner.t * 2); ctx.fillStyle = '#ffd2a3'; ctx.shadowColor = '#f08a24'; ctx.shadowBlur = 16; ctx.fillText(banner.text, W / 2, 90); }
    ctx.restore();
    if (state === 'ready') overlay(ctx, W, H, tr('Wyścig', 'Race'), TAP());
    if (state === 'over') overlay(ctx, W, H, tr('Koniec czasu!', 'Time’s up!'), tr('Wynik: ', 'Score: ') + Math.floor(score) + ' · ' + TAP());
  }

  // ── klawiatura ──
  const KEYS = { arrowleft: 'l', a: 'l', arrowright: 'r', d: 'r', arrowup: 'gas', w: 'gas', ' ': 'gas', arrowdown: 'brake', s: 'brake' };
  const offK = onKeys(e => {
    const k = e.key.toLowerCase(); if (!(k in KEYS)) return false;
    if (state !== 'run') { if (!e.repeat) go(); return; }
    keys[KEYS[k]] = 1;
  });
  const up = e => { const k = e.key.toLowerCase(); if (k in KEYS) keys[KEYS[k]] = 0; };
  const blur = () => { for (const k in keys) keys[k] = 0; };
  addEventListener('keyup', up); addEventListener('blur', blur);
  cb.c.onpointerdown = () => { if (state !== 'run') go(); };
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), button('?', () => modal(tr('Wyścig', 'Race'),
    tr('Jedź jak najdalej, zanim skończy się czas. Każda brama z logo Paker to punkt kontrolny, który dodaje sekundy. Omijaj inne auta, a na poboczu uważaj na drzewa i latarnie – zderzenie zatrzymuje. W zakrętach samochód znosi na zewnątrz. Sterowanie: ←→ lub A/D – skręt, ↑/W/spacja – gaz, ↓/S – hamulec. Na telefonie: ◀▶ po lewej, ⇧ gaz i ⇩ hamulec po prawej.',
      'Drive as far as you can before time runs out. Every Paker gate is a checkpoint that adds seconds. Avoid other cars and watch out for trees and lamps on the roadside – a crash stops you. Curves push you outwards. Controls: ←→ or A/D steer, ↑/W/space accelerate, ↓/S brake. On a phone: ◀▶ on the left, ⇧ gas and ⇩ brake on the right.'), [['OK']])));
  buildTrack();
  fresh();
  const stopLoop = loop(dt => { update(dt); draw(); });
  return { resize: cb.fit, stop() { stopLoop(); offK(); removeEventListener('keyup', up); removeEventListener('blur', blur); } };
}
