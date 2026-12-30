// Day / night. The choice is remembered and also applies when printing.
const root = document.documentElement, themeBtn = document.getElementById('theme');
function setTheme(t) {
  root.dataset.theme = t;
  themeBtn.textContent = t === 'light' ? '\u263E Night' : '\u2600 Day';
  themeBtn.setAttribute('aria-label', t === 'light' ? 'Switch to night mode' : 'Switch to day mode');
  document.getElementById('page-bg').textContent = '@page { background:' + (t === 'light' ? '#ffffff' : '#050b16') + '; }';
}
setTheme(root.dataset.theme);
themeBtn.addEventListener('click', () => {
  const t = root.dataset.theme === 'light' ? 'dark' : 'light';
  setTheme(t);
  try { localStorage.setItem('icd-theme', t); } catch {}
});
const q = document.getElementById('q');
q.addEventListener('input', () => {
  const v = q.value.trim().toLowerCase();
  document.querySelectorAll('nav a[data-search]').forEach(a => a.classList.toggle('hide', !!v && !a.dataset.search.includes(v)));
  document.querySelectorAll('.grp').forEach(g => g.classList.toggle('hide', ![...g.querySelectorAll('a')].some(a => !a.classList.contains('hide'))));
});
// Stripe the visible rows.
function layout(card) {
  const rows = [...card.querySelectorAll('.row')].filter(r => r.checkVisibility());
  rows.forEach((r, i) => r.classList.toggle('alt', i % 2 === 1));
}
const active = () => document.querySelector('.card.active');
let queued = false;
function relayout() {
  if (queued) return;
  queued = true;
  requestAnimationFrame(() => { queued = false; if (active()) layout(active()); });
}
document.addEventListener('toggle', relayout, true);
function setAll(open) { active().querySelectorAll('details').forEach(d => d.open = open); relayout(); }
function show(id) {
  const card = document.getElementById(id);
  if (!card || !card.classList.contains('card')) return;
  document.querySelectorAll('.card.active').forEach(c => c.classList.remove('active'));
  document.querySelectorAll('nav a.sel').forEach(a => a.classList.remove('sel'));
  card.classList.add('active');
  document.querySelector('nav a[href="#' + id + '"]')?.classList.add('sel');
  window.scrollTo(0, 0);
  layout(card);
}
// Print everything expanded, then restore what was open.
let closed = [];
function beforePrint() {
  closed = [...document.querySelectorAll('details:not([open])')];
  closed.forEach(d => d.open = true);
  document.querySelectorAll('.card').forEach(c => c.querySelectorAll('.row').forEach((r, i) => r.classList.toggle('alt', i % 2 === 1)));
}
window.addEventListener('beforeprint', beforePrint);
window.addEventListener('afterprint', () => { closed.forEach(d => d.open = false); closed = []; relayout(); });
window.addEventListener('hashchange', () => show(location.hash.slice(1)));
show(location.hash.slice(1) || document.querySelector('.card').id);
