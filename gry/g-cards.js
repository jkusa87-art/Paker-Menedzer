'use strict';
const newDeck = () => { const d = []; for (let s = 0; s < 4; s++) for (let r = 1; r <= 13; r++) d.push({ s, r }); return shuffle(d); };
const downCard = () => { const e = el('div', 'card down'); return e; };
function handSize() { const cols = main.clientWidth < 600 ? 5 : 8; cardSize(cols, 5); }

// ───────── Oko (Blackjack) ─────────
function blackjack() {
  let bank = store.get('bj.bank', 1000), bet = Math.min(50, bank), deck = [], dealer = [], player = [], phase = 'bet', msg = '', doubled = false;
  const val = h => { let t = 0, a = 0; h.forEach(c => { t += c.r === 1 ? 11 : Math.min(10, c.r); if (c.r === 1) a++; }); while (t > 21 && a--) t -= 10; return t; };
  const draw = () => { if (deck.length < 12) deck = newDeck(); return deck.pop(); };
  function info() { $('#info').textContent = tr('Saldo ', 'Bank ') + bank + ' · ' + tr('stawka ', 'bet ') + bet; }
  function deal() {
    if (bet > bank) bet = bank; if (bet <= 0) return;
    deck = deck.length < 12 ? newDeck() : deck; dealer = [draw(), draw()]; player = [draw(), draw()]; phase = 'play'; doubled = false; msg = '';
    if (val(player) === 21) finish(); else render();
  }
  function hit() { player.push(draw()); if (val(player) > 21) finish(); else render(); }
  function dbl() { if (bank < bet * 2 || player.length !== 2) return; doubled = true; player.push(draw()); finish(); }
  function finish() {
    phase = 'done'; const pv = val(player); let net;
    if (pv <= 21) while (val(dealer) < 17) dealer.push(draw());
    const dv = val(dealer), stake = bet * (doubled ? 2 : 1);
    if (pv > 21) { net = -stake; msg = tr('Przekroczyłeś 21. Przegrana.', 'Bust. You lose.'); }
    else if (pv === 21 && player.length === 2 && !(dv === 21 && dealer.length === 2)) { net = Math.floor(stake * 1.5); msg = tr('Blackjack! Wygrywasz 3:2.', 'Blackjack! Pays 3:2.'); }
    else if (dv > 21) { net = stake; msg = tr('Krupier przekroczył 21. Wygrywasz!', 'Dealer busts. You win!'); }
    else if (pv > dv) { net = stake; msg = tr('Wygrywasz!', 'You win!'); }
    else if (pv < dv) { net = -stake; msg = tr('Krupier wygrywa.', 'Dealer wins.'); }
    else { net = 0; msg = tr('Remis – stawka wraca.', 'Push – your bet is returned.'); }
    bank += net; store.set('bj.bank', bank); msg += net ? ' (' + (net > 0 ? '+' : '') + net + ')' : ''; render();
  }
  function row(label, cards, hideSecond) {
    const w = el('div', 'gwrap'); w.style.cssText = 'min-height:0;padding:0;gap:4px';
    const v = hideSecond ? '?' : val(cards);
    w.append(el('div', 'gtext sm', label + (cards.length ? ' · ' + v : '')));
    const h = el('div', 'hand'); cards.forEach((c, i) => { const e = cardEl(c); if (hideSecond && i === 1) { e.className = 'card down'; e.textContent = ''; } h.append(e); }); w.append(h); return w;
  }
  function render() {
    handSize(); info();
    const w = el('div', 'gwrap'); main.textContent = ''; main.append(w);
    if (phase === 'bet') {
      if (bank <= 0) { w.append(el('div', 'gtext', tr('Skończyły się żetony.', 'You are out of chips.')), button(tr('Zacznij od 1000', 'Restart with 1000'), () => { bank = 1000; bet = 50; store.set('bj.bank', bank); render(); }, 'primary')); return; }
      w.append(el('div', 'gtext', tr('Wybierz stawkę', 'Place your bet')), el('div', 'gtext', String(bet)));
      const r = el('div', 'cpad'); [[-50, '−50'], [-10, '−10'], [10, '+10'], [50, '+50'], [100, '+100']].forEach(([d, t]) => r.append(button(t, () => { bet = Math.max(10, Math.min(bank, bet + d)); render(); })));
      w.append(r, button(tr('Rozdaj', 'Deal'), deal, 'primary'));
      if (msg) w.prepend(el('div', 'gtext', msg));
      return;
    }
    w.append(row(tr('Krupier', 'Dealer'), dealer, phase === 'play'), el('div', 'gtext', msg || (phase === 'play' ? tr('Twój ruch', 'Your move') : '')), row(tr('Ty', 'You'), player, false));
    const r = el('div', 'cpad');
    if (phase === 'play') { r.append(button(tr('Dobierz', 'Hit'), hit, 'primary'), button(tr('Pas', 'Stand'), finish)); if (player.length === 2 && bank >= bet * 2) r.append(button(tr('Podwój', 'Double'), dbl)); }
    else r.append(button(tr('Kolejna ręka', 'Next hand'), () => { phase = 'bet'; bet = Math.min(bet, Math.max(10, bank)); msg = ''; render(); }, 'primary'));
    w.append(r);
  }
  $('#actions').append(button('?', () => modal(tr('Oko', 'Blackjack'), tr('Zbliż się do 21 punktów, nie przekraczając ich. Figury to 10, as to 1 lub 11. Krupier dobiera do 17. Blackjack płaci 3:2.', 'Get closer to 21 than the dealer without going over. Face cards count 10, an ace 1 or 11. The dealer draws to 17. Blackjack pays 3:2.'), [['OK']])));
  render();
  return { resize: render, stop() { } };
}

// ───────── Wojna ─────────
function war() {
  let me, cpu, pot, mc, cc, status, auto, timer, over, rounds;
  function fresh() { const d = newDeck(); me = d.slice(0, 26); cpu = d.slice(26); pot = []; mc = cc = null; status = tr('Dotknij „Dalej”', 'Press “Next”'); auto = false; over = false; rounds = 0; clearInterval(timer); render(); }
  const v = c => c.r === 1 ? 14 : c.r;
  function step() {
    if (over) return; rounds++;
    if (!me.length || !cpu.length) return end();
    mc = me.shift(); cc = cpu.shift(); pot.push(mc, cc); status = '';
    if (v(mc) === v(cc)) {
      status = tr('Wojna! Remis – bierzemy kolejne karty.', 'War! Tie – drawing more cards.');
      const n = Math.min(3, me.length - 1, cpu.length - 1);
      if (n < 0 || !me.length || !cpu.length) { if (!me.length) cpu.push(...shuffle(pot)); else me.push(...shuffle(pot)); pot = []; return end(); }
      for (let i = 0; i < n; i++) pot.push(me.shift(), cpu.shift());
    } else {
      const winner = v(mc) > v(cc) ? me : cpu; status = winner === me ? tr('Ty bierzesz stos!', 'You take the pile!') : tr('Komputer bierze stos.', 'The computer takes the pile.');
      winner.push(...shuffle(pot)); pot = [];
    }
    if (rounds > 3000) { end(); return; }
    if (!me.length || !cpu.length) end(); else render();
  }
  function end() { over = true; clearInterval(timer); auto = false; const w = me.length > cpu.length ? tr('Wygrałeś wojnę!', 'You won the war!') : tr('Komputer wygrał.', 'The computer won.'); status = w; render(); modal(tr('Koniec gry', 'Game over'), w, [[tr('Nowa gra', 'New game'), fresh], [tr('Zamknij', 'Close')]]); }
  function render() {
    handSize(); $('#info').textContent = tr('Ty ', 'You ') + me.length + ' : ' + cpu.length + tr(' komputer', ' computer');
    const w = el('div', 'gwrap'); main.textContent = ''; main.append(w);
    const side = (label, c, n) => { const s = el('div', 'gwrap'); s.style.cssText = 'min-height:0;padding:0;gap:6px'; s.append(el('div', 'gtext sm', label + ' · ' + n)); const h = el('div', 'hand'); h.append(c ? cardEl(c) : downCard()); s.append(h); return s; };
    const t = el('div'); t.style.cssText = 'display:flex;gap:28px;justify-content:center;flex-wrap:wrap';
    t.append(side(tr('Komputer', 'Computer'), cc, cpu.length), side(tr('Ty', 'You'), mc, me.length)); w.append(t, el('div', 'gtext', status));
    if (pot.length) w.append(el('div', 'gtext sm', tr('Stos na stole: ', 'Pile on the table: ') + pot.length));
    const r = el('div', 'cpad'); r.append(button(tr('Dalej', 'Next'), step, 'primary'), button(auto ? tr('Stop', 'Stop') : tr('Auto', 'Auto'), () => { auto = !auto; clearInterval(timer); if (auto) timer = setInterval(step, 350); render(); })); w.append(r);
  }
  $('#actions').append(button(tr('Nowa gra', 'New game'), fresh, 'primary'), button('?', () => modal(tr('Wojna', 'War'), tr('Każdy odkrywa wierzchnią kartę – wyższa bierze obie. Przy remisie wojna: dokładasz zakryte karty i odkrywasz kolejną. Wygrywa ten, kto zbierze wszystkie karty.', 'Each player flips the top card – the higher one takes both. On a tie it is war: add face-down cards and flip again. Collect every card to win.'), [['OK']])));
  fresh();
  return { resize: render, stop() { clearInterval(timer); } };
}
