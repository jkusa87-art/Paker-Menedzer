'use strict';
const PL = (navigator.language || 'pl').toLowerCase().startsWith('pl');
const tr = (pl, en) => PL ? pl : en;
const $ = s => document.querySelector(s);
const main = $('#main');
const store = {
  get(k, d) { try { const v = localStorage.getItem('gry.' + k); return v == null ? d : JSON.parse(v); } catch { return d; } },
  set(k, v) { try { localStorage.setItem('gry.' + k, JSON.stringify(v)); } catch { } },
  del(k) { try { localStorage.removeItem('gry.' + k); } catch { } }
};
function el(tag, cls, text) { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e; }
function button(text, fn, cls) { const b = el('button', 'btn' + (cls ? ' ' + cls : ''), text); b.onclick = fn; return b; }
function select(options, value, fn) {
  const s = el('select', 'btn');
  for (const [v, t] of options) { const o = el('option', null, t); o.value = v; s.append(o); }
  s.value = value; s.onchange = () => fn(s.value); return s;
}
function modal(title, text, buttons) {
  const m = $('#modal'); m.querySelector('h2').textContent = title; m.querySelector('p').textContent = text;
  const row = m.querySelector('.row'); row.textContent = '';
  buttons.forEach(([t, fn], i) => row.append(button(t, () => { m.hidden = true; fn && fn(); }, i === 0 ? 'primary' : '')));
  m.hidden = false;
}
const fmtTime = s => Math.floor(s / 60) + ':' + String(s % 60).padStart(2, '0');
function shuffle(a) { for (let i = a.length - 1; i > 0; i--) { const j = Math.floor(Math.random() * (i + 1)); [a[i], a[j]] = [a[j], a[i]]; } return a; }

// ── karty: s = kolor (0 ♠, 1 ♥, 2 ♣, 3 ♦), r = 1 (as) … 13 (król) ──
const SUITS = ['♠', '♥', '♣', '♦'].map(x => x + '︎');
const RANKS = ['', 'A', '2', '3', '4', '5', '6', '7', '8', '9', '10', PL ? 'W' : 'J', PL ? 'D' : 'Q', 'K'];
const isRed = c => c.s === 1 || c.s === 3;
function cardEl(c) {
  const e = el('div', 'card' + (isRed(c) ? ' red' : ''));
  const corner = el('div', 'c'); corner.append(el('span', null, RANKS[c.r]), el('span', null, SUITS[c.s]));
  e.append(corner, el('div', 'm', SUITS[c.s]));
  return e;
}
const place = (e, x, y) => e.style.transform = `translate(${Math.round(x)}px,${Math.round(y)}px)`;
// rozmiar karty tak, by „cols” kolumn zmieściło się w oknie
function cardSize(cols, rowsHigh) {
  const gap = main.clientWidth < 600 ? 3 : 10;
  let cw = Math.floor((main.clientWidth - gap * (cols + 1)) / cols);
  cw = Math.min(cw, 140, Math.max(30, Math.floor((main.clientHeight - 20) / rowsHigh / 1.4)));
  const ch = Math.round(cw * 1.4);
  document.documentElement.style.setProperty('--cw', cw + 'px');
  document.documentElement.style.setProperty('--ch', ch + 'px');
  return { cw, ch, gap };
}
