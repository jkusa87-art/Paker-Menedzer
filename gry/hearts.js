'use strict';
/* Kierki – 4 graczy (Ty i 3 komputerowych). Gracz 0 na dole, dalej zgodnie z ruchem wskazówek zegara. */
function hearts() {
  const NAMES = [tr('Ty', 'You'), 'Ola', 'Marek', 'Zosia'];
  let g, board, timer = null, chosen = new Set(), alive = true;

  const points = c => c.s === 1 ? 1 : c.s === 0 && c.r === 12 ? 13 : 0;
  const val = c => c.r === 1 ? 14 : c.r;
  const sortHand = h => h.sort((a, b) => [2, 3, 0, 1].indexOf(a.s) - [2, 3, 0, 1].indexOf(b.s) || val(a) - val(b));
  const save = () => store.set('kierki.game', g);
  const later = (fn, ms) => { clearTimeout(timer); timer = setTimeout(() => alive && fn(), ms); };

  function newGame() { g = { total: [0, 0, 0, 0], round: 0 }; deal(); }
  function deal() {
    const d = shuffle(Array.from({ length: 52 }, (_, i) => ({ id: i, s: Math.floor(i / 13), r: i % 13 + 1 })));
    g.hands = [0, 1, 2, 3].map(i => sortHand(d.slice(i * 13, i * 13 + 13)));
    g.taken = [0, 0, 0, 0]; g.trick = []; g.broken = false; g.first = true;
    g.passDir = [1, 3, 2, 0][g.round % 4]; // lewo, prawo, naprzeciwko, bez wymiany
    g.phase = g.passDir ? 'pass' : 'play';
    chosen.clear();
    if (g.phase === 'play') startPlay();
    save(); render(); step();
  }
  function startPlay() { g.phase = 'play'; g.turn = g.hands.findIndex(h => h.some(c => c.s === 2 && c.r === 2)); }

  function legal(p) {
    const h = g.hands[p];
    if (!g.trick.length) {
      if (g.first) return h.filter(c => c.s === 2 && c.r === 2);
      const nh = h.filter(c => c.s !== 1);
      return g.broken || !nh.length ? h : nh;
    }
    const follow = h.filter(c => c.s === g.trick[0].c.s);
    if (follow.length) return follow;
    if (g.first) { const safe = h.filter(c => !points(c)); if (safe.length) return safe; }
    return h;
  }

  // ── gracze komputerowi ──
  function aiPass(h) {
    const danger = c => (c.s === 0 && c.r >= 12 || c.s === 0 && c.r === 1 ? 40 : 0) + (c.s === 1 ? 6 : 0) + val(c)
      + (h.filter(x => x.s === c.s).length <= 2 ? 8 : 0);
    return [...h].sort((a, b) => danger(b) - danger(a)).slice(0, 3);
  }
  function aiPlay(p) {
    const L = legal(p), low = a => a.reduce((x, y) => val(y) < val(x) ? y : x), high = a => a.reduce((x, y) => val(y) > val(x) ? y : x);
    const qs = c => c.s === 0 && c.r === 12;
    if (!g.trick.length) {
      const calm = L.filter(c => !(c.s === 0 && val(c) >= 12));
      return low(calm.length ? calm : L);
    }
    const lead = g.trick[0].c.s;
    if (L[0].s !== lead) { // nie ma do koloru: pozbądź się najgorszego
      const q = L.find(qs); if (q) return q;
      const big = L.filter(c => c.s === 0 && val(c) > 12); if (big.length) return high(big);
      const h = L.filter(c => c.s === 1); return high(h.length ? h : L);
    }
    const win = Math.max(...g.trick.filter(t => t.c.s === lead).map(t => val(t.c)));
    const under = L.filter(c => val(c) < win);
    if (under.length) return under.find(qs) || high(under);
    const notQ = L.filter(c => !qs(c)), pool = notQ.length ? notQ : L;
    return g.trick.length === 3 && !g.trick.some(t => points(t.c)) ? high(pool) : low(pool);
  }

  function pass() {
    const give = [[...chosen].map(id => g.hands[0].find(c => c.id === id)), aiPass(g.hands[1]), aiPass(g.hands[2]), aiPass(g.hands[3])];
    give.forEach((cards, p) => g.hands[p] = g.hands[p].filter(c => !cards.includes(c)));
    give.forEach((cards, p) => g.hands[(p + g.passDir) % 4].push(...cards));
    g.hands.forEach(sortHand); chosen.clear(); startPlay(); save(); render(); step();
  }

  function play(p, c) {
    g.hands[p] = g.hands[p].filter(x => x.id !== c.id);
    g.trick.push({ p, c });
    if (c.s === 1) g.broken = true;
    g.turn = g.trick.length === 4 ? -1 : (p + 1) % 4;
    save(); render(); step();
  }
  function collect() {
    const lead = g.trick[0].c.s;
    const w = g.trick.filter(t => t.c.s === lead).reduce((a, b) => val(b.c) > val(a.c) ? b : a).p;
    g.taken[w] += g.trick.reduce((s, t) => s + points(t.c), 0);
    g.trick = []; g.first = false; g.turn = w;
    if (!g.hands[0].length) return endRound();
    save(); render(); step();
  }
  function endRound() {
    const moon = g.taken.findIndex(t => t === 26);
    const add = moon >= 0 ? g.taken.map((_, i) => i === moon ? 0 : 26) : g.taken;
    g.total = g.total.map((t, i) => t + add[i]);
    g.round++; g.phase = 'end'; g.add = add; g.moon = moon;
    save(); render(); summary();
  }
  function summary() {
    const lines = NAMES.map((n, i) => `${n}: +${g.add[i]} → ${g.total[i]}`).join('\n');
    const over = Math.max(...g.total) >= 100;
    const moonText = g.moon >= 0 ? `${NAMES[g.moon]} – ${tr('wszystkie punkty, więc dostają je rywale!', 'shot the moon!')}\n\n` : '';
    if (!over) return modal(tr('Koniec rozdania', 'Hand over'), moonText + lines, [[tr('Dalej', 'Next'), deal]]);
    const best = Math.min(...g.total), winners = NAMES.filter((_, i) => g.total[i] === best).join(', ');
    modal(g.total[0] === best ? tr('Wygrana! 🎉', 'You win! 🎉') : tr('Koniec gry', 'Game over'),
      `${moonText}${lines}\n\n${tr('Wygrywa', 'Winner')}: ${winners}`, [[tr('Nowa gra', 'New game'), newGame]]);
  }

  function step() {
    clearTimeout(timer);
    if (g.phase !== 'play') return;
    if (g.trick.length === 4) later(collect, 1100);
    else if (g.turn !== 0) later(() => play(g.turn, aiPlay(g.turn)), 600);
  }

  function render() {
    $('#info').textContent = NAMES.map((n, i) => `${n} ${g.total[i]}`).join(' · '); // przed pomiarem – nagłówek może się zawinąć
    board = el('div', 'board'); main.textContent = ''; main.append(board);
    const { cw, ch } = cardSize(7, 5.2);
    const W = main.clientWidth, H = Math.max(main.clientHeight, ch * 4.4 + 60);
    board.style.width = W + 'px'; board.style.height = H + 'px';

    const seats = [null, [6, H * .34], [W / 2, 6], [W - 6, H * .34]];
    for (let p = 1; p < 4; p++) {
      const s = el('div', 'seat' + (g.turn === p && g.phase === 'play' ? ' turn' : ''), `${NAMES[p]} · 🂠${g.hands[p].length} · ${g.taken[p]} ${tr('pkt', 'pts')}`);
      s.style.top = seats[p][1] + 'px';
      if (p === 1) s.style.left = seats[p][0] + 'px';
      else if (p === 3) s.style.right = '6px';
      else { s.style.left = '50%'; s.style.transform = 'translateX(-50%)'; }
      board.append(s);
    }
    const mid = H * .38;
    const spots = [[0, ch * .62], [-cw * 1.15, 0], [0, -ch * .62], [cw * 1.15, 0]];
    g.trick.forEach(t => { const e = cardEl(t.c); place(e, W / 2 - cw / 2 + spots[t.p][0], mid - ch / 2 + spots[t.p][1]); board.append(e); });

    // ręka gracza: jeden lub dwa rzędy, zależnie od szerokości
    const hand = g.hands[0], two = W < 600 && hand.length > 7;
    const rowsOfHand = two ? [hand.slice(0, Math.ceil(hand.length / 2)), hand.slice(Math.ceil(hand.length / 2))] : [hand];
    const ok = g.phase === 'play' && g.turn === 0 ? new Set(legal(0).map(c => c.id)) : null;
    const handTop = H - 10 - ch - (two ? ch * .72 : 0);
    rowsOfHand.forEach((row, ri) => {
      const step = Math.min(cw * .9, (W - 16 - cw) / Math.max(1, row.length - 1));
      const x0 = (W - (step * (row.length - 1) + cw)) / 2;
      row.forEach((c, i) => {
        const e = cardEl(c), up = chosen.has(c.id) ? 14 : 0;
        if (ok && !ok.has(c.id)) e.classList.add('dim');
        if (up) e.classList.add('sel');
        e.style.zIndex = ri * 20 + i + 1;
        e.style.transition = 'none';
        place(e, x0 + i * step, handTop + ri * ch * .72 - up);
        e.onpointerdown = ev => {
          ev.preventDefault();
          if (g.phase === 'pass') { chosen.has(c.id) ? chosen.delete(c.id) : chosen.size < 3 && chosen.add(c.id); render(); }
          else if (ok && ok.has(c.id)) play(0, c);
        };
        board.append(e);
      });
    });

    const msg = el('div', 'msg'); msg.style.top = handTop - 52 + 'px';
    if (g.phase === 'pass') {
      const who = [null, tr('w lewo', 'left'), tr('naprzeciwko', 'across'), tr('w prawo', 'right')][g.passDir];
      const b = button(`${tr('Oddaj 3 karty', 'Pass 3 cards')} ${who} (${chosen.size}/3)`, pass, 'primary');
      b.disabled = chosen.size !== 3; msg.append(b);
    } else if (g.phase === 'play' && g.turn === 0) msg.textContent = g.first && !g.trick.length ? tr('Zacznij od 2♣', 'Lead the 2♣') : tr('Twój ruch', 'Your turn');
    else if (g.phase === 'end') msg.append(button(tr('Dalej', 'Next'), summary, 'primary'));
    board.append(msg);
  }

  $('#actions').append(button(tr('Nowa gra', 'New game'), () => modal(tr('Nowa gra?', 'New game?'), tr('Punkty zostaną wyzerowane.', 'Scores will be reset.'), [[tr('Tak', 'Yes'), newGame], [tr('Nie', 'No')]]), 'primary'),
    button('?', () => modal(tr('Kierki', 'Hearts'), tr('Unikaj punktów: każdy kier to 1 punkt, a dama pik 13. Trzeba dokładać do koloru. Kierami można wyjść dopiero, gdy ktoś już dorzucił kiera. Kto zbierze wszystkie 26 punktów, daje je rywalom. Gra kończy się przy 100 punktach – wygrywa najmniejszy wynik.',
      'Avoid points: each heart is 1, the queen of spades 13. Follow suit. Hearts can be led only after one has been played. Taking all 26 points gives them to the opponents. The game ends at 100 – lowest score wins.'), [['OK']])));

  g = store.get('kierki.game', null);
  if (!g) newGame(); else { render(); if (g.phase === 'end') summary(); else step(); }
  return { resize: render, stop: () => { alive = false; clearTimeout(timer); } };
}
