'use strict';
/* Mahjong – pasjans z kostkami. Pozycje w połówkach kostki: [x, y, warstwa]. */
function mahjong() {
  const block = (x0, x1, y0, y1, z) => { const out = []; for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) out.push([x * 2, y * 2, z]); return out; };
  const LAYOUTS = {
    s: { name: tr('Mały (72)', 'Small (72)'), pos: () => [...block(0, 5, 0, 7, 0), ...block(1, 4, 1, 5, 1), ...block(2, 3, 3, 4, 2)] },
    t: { name: tr('Żółw (144)', 'Turtle (144)'), pos: () => [
      ...[[1, 12], [3, 10], [2, 11], [1, 12], [1, 12], [2, 11], [3, 10], [1, 12]].flatMap(([a, b], y) => block(a, b, y, y, 0)),
      [0, 7, 0], [26, 7, 0], [28, 7, 0], ...block(4, 9, 1, 6, 1), ...block(5, 8, 2, 5, 2), ...block(6, 7, 3, 4, 3), [13, 7, 4]] }
  };
  const COLORS = { p: '#1565c0', b: '#2e7d32', m: '#c8232c' };
  const FACES = {};
  for (let n = 1; n <= 9; n++) { FACES['p' + n] = [n, '●', COLORS.p]; FACES['b' + n] = [n, '‖', COLORS.b]; FACES['m' + n] = [n, '万', COLORS.m]; }
  [['wE', '東'], ['wS', '南'], ['wW', '西'], ['wN', '北']].forEach(([k, s]) => FACES[k] = [s, '', '#1d1d1f']);
  FACES.dR = ['中', '', COLORS.m]; FACES.dG = ['發', '', COLORS.b]; FACES.dW = ['▢', '', COLORS.p];
  const match = (a, b) => a === b || a[0] === b[0] && (a[0] === 'F' || a[0] === 'S'); // dowolny kwiat z kwiatem, pora roku z porą roku
  const face = f => f[0] === 'F' ? ['✿', f[1], '#d81b60'] : f[0] === 'S' ? ['☀', f[1], '#e65100'] : FACES[f];

  let size = store.get('mahjong.layout', main.clientWidth < 600 ? 's' : 't'), g, sel = null, hint = [], undo = [], alive = true;
  const save = () => g.over ? store.del('mahjong.game') : store.set('mahjong.game', { g, size, undo: undo.slice(-72) });

  // odkryta: nic na niej nie leży i ma wolny lewy lub prawy bok
  function free(t, list) {
    let left = false, right = false;
    for (const o of list) {
      if (o === t || Math.abs(o.y - t.y) >= 2) continue;
      if (o.z > t.z && Math.abs(o.x - t.x) < 2) return false;
      if (o.z === t.z) { if (o.x === t.x - 2) left = true; if (o.x === t.x + 2) right = true; }
    }
    return !left || !right;
  }
  // rozkład, który na pewno da się rozwiązać: pary przydzielane w kolejności możliwego zdejmowania
  function fill(tiles, pairs) {
    for (let attempt = 0; attempt < 500; attempt++) {
      let rest = tiles.slice(); const bag = shuffle(pairs.slice());
      while (rest.length) {
        const open = shuffle(rest.filter(t => free(t, rest)));
        if (open.length < 2) break;
        const [a, b] = open, [fa, fb] = bag[rest.length / 2 - 1];
        a.f = fa; b.f = fb; rest = rest.filter(t => t !== a && t !== b);
      }
      if (!rest.length) return true;
    }
    return false;
  }
  function pairList(n) {
    const kinds = shuffle(Object.keys(FACES)), pairs = [];
    if (n === 72) for (const k of kinds.slice(0, 18)) pairs.push([k, k], [k, k]);
    else { for (const k of kinds) pairs.push([k, k], [k, k]); pairs.push(['F1', 'F2'], ['F3', 'F4'], ['S1', 'S2'], ['S3', 'S4']); }
    return pairs;
  }
  function fresh() {
    let tiles;
    do { tiles = LAYOUTS[size].pos().map(([x, y, z], id) => ({ id, x, y, z })); } while (!fill(tiles, pairList(tiles.length)));
    g = { tiles, over: false }; sel = null; hint = []; undo = []; save(); render();
  }
  function findPair() {
    const open = g.tiles.filter(t => free(t, g.tiles));
    for (let i = 0; i < open.length; i++) for (let j = i + 1; j < open.length; j++) if (match(open[i].f, open[j].f)) return [open[i], open[j]];
    return null;
  }
  // przetasowanie pozostałych kostek na tych samych miejscach
  function reshuffle() {
    if (g.over) return;
    const left = g.tiles.map(t => t.f), pairs = [];
    while (left.length) { const a = left.pop(), j = left.findIndex(b => match(a, b)); pairs.push([a, left.splice(j, 1)[0]]); }
    const tiles = g.tiles.map(t => ({ ...t }));
    if (!fill(tiles, pairs)) return modal('Mahjong', tr('Z tego układu nie da się już przetasować – cofnij ruch albo zacznij od nowa.', 'This position cannot be reshuffled – undo or start again.'), [['OK']]);
    undo.push(JSON.stringify(g.tiles)); g.tiles = tiles; sel = null; hint = []; save(); render();
  }
  function tap(t) {
    if (g.over || !free(t, g.tiles)) return;
    hint = [];
    const a = g.tiles.find(x => x.id === sel);
    if (a && a !== t && match(a.f, t.f)) {
      undo.push(JSON.stringify(g.tiles));
      g.tiles = g.tiles.filter(x => x !== a && x !== t); sel = null;
      if (!g.tiles.length) {
        g.over = true; save(); render();
        return modal(tr('Wygrana! 🎉', 'You win! 🎉'), tr('Wszystkie kostki zdjęte.', 'All tiles cleared.'), [[tr('Nowa gra', 'New game'), fresh], [tr('Zamknij', 'Close')]]);
      }
      save(); render();
      if (!findPair()) setTimeout(() => alive && modal(tr('Brak par', 'No pairs left'), tr('Nie ma już pasujących odkrytych kostek.', 'No matching free tiles.'),
        [[tr('Przetasuj', 'Shuffle'), reshuffle], [tr('Nowa gra', 'New game'), fresh], [tr('Zamknij', 'Close')]]), 250);
      return;
    }
    sel = sel === t.id ? null : t.id; render();
  }
  function render() {
    const all = LAYOUTS[size].pos();
    const maxX = Math.max(...all.map(p => p[0])) + 2, maxY = Math.max(...all.map(p => p[1])) + 2;
    const tw = Math.max(20, Math.min(100, Math.floor(Math.min((main.clientWidth - 40) / (maxX / 2), (main.clientHeight - 30) / (maxY / 2) / 1.3))));
    const th = Math.round(tw * 1.3), lift = Math.max(4, Math.round(tw * .16));
    const board = el('div', 'board'); main.textContent = ''; main.append(board);
    board.style.width = maxX / 2 * tw + lift * 4 + 'px'; board.style.height = maxY / 2 * th + 30 + 'px';
    board.style.setProperty('--tw', tw + 'px'); board.style.setProperty('--th', th + 'px'); board.style.setProperty('--lift', lift + 'px');
    for (const t of g.tiles) {
      const [a, b, color] = face(t.f), e = el('button', 'tile3');
      e.append(el('b', null, a)); if (b) e.append(el('i', null, b));
      e.style.color = color;
      if (!free(t, g.tiles)) e.classList.add('dim');
      if (t.id === sel) e.classList.add('sel');
      if (hint.includes(t.id)) e.classList.add('hint');
      e.style.left = t.x / 2 * tw + t.z * lift + 'px';
      e.style.top = 12 + t.y / 2 * th - t.z * lift + 'px';
      e.style.zIndex = t.z * 1000 + t.y * 40 + t.x + 1;
      e.onclick = () => tap(t);
      board.append(e);
    }
    $('#info').textContent = `${tr('Kostki', 'Tiles')}: ${g.tiles.length}`;
  }
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'),
    button(tr('Cofnij', 'Undo'), () => { if (!g.over && undo.length) { g.tiles = JSON.parse(undo.pop()); sel = null; hint = []; save(); render(); } }),
    button(tr('Podpowiedź', 'Hint'), () => { if (g.over) return; const p = findPair(); if (p) { hint = p.map(t => t.id); render(); } else reshuffle(); }),
    button(tr('Przetasuj', 'Shuffle'), reshuffle),
    select(Object.entries(LAYOUTS).map(([k, v]) => [k, v.name]), size, v => { size = v; store.set('mahjong.layout', v); fresh(); }),
    button('?', () => modal('Mahjong', tr('Zdejmuj parami takie same kostki, które są odkryte: nic na nich nie leży i mają wolny lewy lub prawy bok. Dowolny kwiat ✿ pasuje do kwiatu, a słońce ☀ do słońca.',
      'Remove matching pairs of free tiles: nothing on top and the left or right side open. Any flower ✿ matches a flower, any sun ☀ matches a sun.'), [['OK']])));
  const saved = store.get('mahjong.game', null);
  if (saved && saved.size === size) { g = saved.g; undo = saved.undo || []; render(); } else fresh();
  return { resize: render, stop: () => { alive = false; } };
}
