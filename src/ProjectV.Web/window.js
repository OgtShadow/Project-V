import { send, receive, ask, element, drawing, logo, consent } from './elements.js';

const [side, divider, recent, lines, found, commands, form, text, go, status, context] =
  ['side', 'divider', 'recent', 'lines', 'found', 'commands', 'form', 'text', 'go', 'status', 'context'].map(id => document.getElementById(id));

const states = {
  ready: 'V jest gotowy.',
  working: 'V pracuje…',
  asking: 'V czeka na Twoją odpowiedź.',
  noModel: 'Model nie odpowiada. Działają tylko komendy. Listę otwiera „/”.',
  noCore: 'Nie mam połączenia z rdzeniem. Próbuję połączyć się ponownie.',
};
const day = new Intl.DateTimeFormat('pl', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' });
const time = new Intl.DateTimeFormat('pl', { hour: '2-digit', minute: '2-digit' });

let view = { status: 'noCore' };

// ---- Conversation

const drawn = new Map(); // key of a line -> its element, in any order
const key = line => line.number ?? `here ${line.at}`;
let first = null, allLoaded = false, loading = false, asked = null;

function draw(line) {
  const at = { title: `${day.format(new Date(line.at))}, ${time.format(new Date(line.at))}`, 'data-day': new Date(line.at).toDateString() };
  switch (line.kind) {
    case 'user': return element('div', { class: 'line user', ...at }, line.text);
    case 'topic': return element('div', { class: 'mark muted', role: 'separator', ...at }, line.text);
    case 'summary': return element('div', { class: 'mark muted', ...at },
      element('details', {}, element('summary', {}, 'Starsza część rozmowy streszczona'), line.text));
    default: return element('div', { class: 'line', ...at }, logo(22), element('div', {}, line.text,
      line.group && element('div', { class: 'undo', 'data-group': line.group, hidden: true },
        element('button', { class: 'button', onclick: event => { event.currentTarget.disabled = true; send('undo', { group: line.group }); } }, 'Cofnij'))));
  }
}

/** Puts new lines in their places. A line without a number stays where it came. */
function add(list) {
  const fresh = list.filter(line => !drawn.has(key(line)));
  for (const line of fresh) {
    const node = draw(line);
    node.number = line.number;
    drawn.set(key(line), node);
    const numbered = [...lines.children].filter(child => child.number);
    const next = line.number && numbered.find(child => child.number > line.number);
    lines.insertBefore(node, next || lines.querySelector(':scope > .last'));
    if (line.number && (first === null || line.number < first)) first = line.number;
  }
  if (fresh.length) markDays();
  return fresh.length > 0;
}

function markDays() {
  for (const mark of lines.querySelectorAll('.day')) mark.remove();
  let before = null;
  for (const node of lines.querySelectorAll('[data-day]')) {
    if (node.dataset.day !== before) node.before(element('div', { class: 'mark muted day' }, day.format(new Date(node.dataset.day))));
    before = node.dataset.day;
  }
}

const isAtEnd = () => lines.scrollHeight - lines.scrollTop - lines.clientHeight < lines.clientHeight / 8;
const toEnd = () => { lines.scrollTop = lines.scrollHeight; };

async function loadEarlier() {
  if (loading || allLoaded || first === null) return;
  loading = true;
  const earlier = await ask('earlier', { before: first });
  const fromEnd = lines.scrollHeight - lines.scrollTop;
  if (!add(earlier) && view.status !== 'noCore') allLoaded = true;
  lines.scrollTop = lines.scrollHeight - fromEnd;
  loading = false;
}
lines.addEventListener('scroll', () => { if (lines.scrollTop < lines.clientHeight) loadEarlier(); });

receive({
  view(message) {
    const before = view;
    view = message.view;
    status.textContent = states[view.status];
    showContext(view.context);
    showButton();

    const atEnd = isAtEnd();
    // What is always below the conversation: the question and the commands that wait.
    const newQuestion = view.question && view.question.actionId !== asked;
    const queue = JSON.stringify(view.queued);
    for (const node of lines.querySelectorAll(':scope > .last')) {
      if (node.matches('.queued') || node.dataset.action !== view.question?.actionId) node.remove();
    }
    const added = add(view.lines);
    if (newQuestion) lines.append(element('div', { class: 'card last', 'data-action': view.question.actionId }, consent(view.question)));
    asked = view.question?.actionId ?? null;
    // The command that V does now is already above.
    lines.append(...view.queued.map(command => element('div', { class: 'line user queued last' }, command, element('span', { class: 'muted' }, 'czeka'))));

    if (atEnd && (added || newQuestion || queue !== JSON.stringify(before.queued))) toEnd();
    if (added || before.status === 'noCore') loadRecent();
    if (before.status === 'noCore' && view.status !== 'noCore') loadCommands();
  },
  show() { text.focus(); },
});

// ---- Under the conversation

function showContext(use) {
  context.hidden = use?.used == null;
  if (context.hidden) return;
  const part = `${Math.min(100, Math.round(100 * use.used / use.size))}%`;
  const bar = element('div', {});
  bar.style.setProperty('--part', part);
  context.replaceChildren(`Pamięć rozmowy: ${part}`, element('div', { class: 'bar', 'aria-hidden': true }, bar));
}

const icons = {
  send: () => drawing('', 18, '0 0 18 18', ['', 'M9 1L16 8L14.6 9.4L10 4.8V17H8V4.8L3.4 9.4L2 8Z']),
  stop: () => drawing('', 18, '0 0 18 18', ['', 'M4 4H14V14H4Z']),
};
function showButton() {
  // With a text in the field it sends, because commands can wait in the queue.
  const kind = ['working', 'asking'].includes(view.status) && !text.value.trim() ? 'stop' : 'send';
  if (go.dataset.kind === kind) return;
  go.dataset.kind = kind;
  go.title = kind === 'stop' ? 'Zatrzymaj' : 'Wyślij';
  go.setAttribute('aria-label', go.title);
  go.replaceChildren(icons[kind]());
}

form.addEventListener('submit', event => {
  event.preventDefault();
  if (go.dataset.kind === 'stop') {
    // Enter in the empty field must not stop anything by accident.
    if (event.submitter === go && document.activeElement !== text) send('stop');
    return;
  }
  if (!text.value.trim() || searched() !== null) return;
  send('command', { text: text.value });
  text.value = '';
  typed();
  toEnd();
});
text.addEventListener('input', typed);

function typed() {
  showButton();
  showCommands();
  search();
}

// ---- Commands

let known = [], chosen = 0;
async function loadCommands() {
  known = await ask('commands');
  showCommands();
}

function showCommands() {
  const matching = /^\/\S*$/.test(text.value) ? known.filter(c => plain(c.name).startsWith(plain(text.value)) && c.name !== text.value) : [];
  commands.hidden = matching.length === 0;
  text.setAttribute('aria-expanded', !commands.hidden);
  chosen = 0;
  commands.replaceChildren(...matching.map((command, i) =>
    element('li', { id: `command-${i}`, role: 'option', onmousedown: event => { event.preventDefault(); complete(command.name); } },
      element('strong', {}, command.name), element('span', { class: 'muted' }, command.description))));
  choose(0);
}

/** The same rule as in the core: Polish letters do not matter. */
const plain = value => value.toLowerCase().normalize('NFD').replace(/\p{Mn}/gu, '').replaceAll('ł', 'l');

function choose(index) {
  const count = commands.children.length;
  if (!count) return text.removeAttribute('aria-activedescendant');
  chosen = (index + count) % count;
  [...commands.children].forEach((item, i) => item.setAttribute('aria-selected', i === chosen));
  text.setAttribute('aria-activedescendant', `command-${chosen}`);
}

function complete(name) {
  // These are the whole command already, so the next Enter runs them.
  text.value = name === '/szukaj' ? '/szukaj ' : name;
  typed();
}

text.addEventListener('keydown', event => {
  if (commands.hidden) return;
  if (event.key === 'ArrowDown') choose(chosen + 1);
  else if (event.key === 'ArrowUp') choose(chosen - 1);
  else if (event.key === 'Tab' || event.key === 'Enter') complete(commands.children[chosen].firstChild.textContent);
  else return;
  event.preventDefault();
});

// ---- Search: the conversation is narrowed already during typing

/** The searched words, or null when it is not a search. */
const searched = () => text.value.match(/^\/szukaj(?:\s+(.*))?$/i)?.slice(1).map(words => words?.trim() ?? '')[0] ?? null;
let searches = 0;
async function search() {
  const words = searched(), mine = ++searches;
  if (!words) {
    found.hidden = true;
    lines.hidden = false;
    return;
  }
  await new Promise(done => setTimeout(done, 200));
  if (mine !== searches) return;
  const results = await ask('earlier', { search: words });
  if (mine !== searches) return;
  found.replaceChildren(...results.length
    ? results.flatMap(line => [element('span', { class: 'muted' }, `${day.format(new Date(line.at))}, ${time.format(new Date(line.at))}`), draw(line)])
    : [element('span', { class: 'muted' }, 'Nie ma tego w rozmowie.')]);
  lines.hidden = true;
  found.hidden = false;
  found.scrollTop = found.scrollHeight;
}

// ---- Left side

async function loadRecent() {
  const done = await ask('recent');
  const atEnd = isAtEnd();
  const groups = new Set(done.map(entry => entry.groupId));
  for (const button of lines.querySelectorAll('.undo')) button.hidden = !groups.has(button.dataset.group);
  if (atEnd) toEnd(); // the buttons take some space
  recent.replaceChildren(...done.length
    ? done.slice(0, 10).map(entry => element('li', { class: 'row' },
      element('span', { title: time.format(new Date(entry.at)) }, entry.title),
      element('button', { class: 'button', onclick: event => { event.currentTarget.disabled = true; undo(entry.actionId); } }, 'Cofnij')))
    : [element('li', { class: 'muted' }, 'Tu pojawi się to, co da się cofnąć.')]);
}

async function undo(id) {
  await ask('undo', { action: id });
  loadRecent();
}

// The sides are kept as a part of the window. The smallest width is counted in letters, so that the text stays readable.
const startWidth = 33;
function resize(percent) {
  const letter = parseFloat(getComputedStyle(text).fontSize), width = innerWidth / 100;
  const value = Math.max(14 * letter / width, Math.min(percent, 100 - 22 * letter / width));
  document.documentElement.style.setProperty('--side', `${value}%`);
  divider.setAttribute('aria-valuenow', Math.round(value));
  return value;
}
const saved = () => Number(localStorage.getItem('side')) || startWidth;
const save = percent => localStorage.setItem('side', resize(percent));
divider.addEventListener('pointerdown', event => divider.setPointerCapture(event.pointerId));
divider.addEventListener('pointermove', event => { if (divider.hasPointerCapture(event.pointerId)) save(100 * event.clientX / innerWidth); });
divider.addEventListener('dblclick', () => save(startWidth));
divider.addEventListener('keydown', event => {
  const step = { ArrowLeft: -2, ArrowRight: 2 }[event.key];
  if (step) save(resize(saved()) + step);
});
addEventListener('resize', () => resize(saved()));

addEventListener('keydown', event => {
  if (event.key !== 'Escape') return;
  if (text.value.startsWith('/')) {
    text.value = '';
    typed();
  } else {
    send('hide');
  }
});

resize(saved());
showButton();
document.fonts.ready.finally(() => send('ready'));
