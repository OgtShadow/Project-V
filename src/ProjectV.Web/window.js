import { send, receive, ask, element, drawing, redraw, logo, askStar, consent } from './elements.js';
import { sky } from './sky.js';
import { showMaximized } from './frame.js';
import { scroller } from './scroller.js';
import { refreshSection, showWaiting } from './sections.js';
import { typing, plain } from './typing.js';

const [side, divider, lift, steps, askedFor, phase, stepButtons, stepList, above, queue, pause, queueState, queueList, recent, lines, found, commands, form, text, go, status, context] =
  ['side', 'divider', 'lift', 'steps', 'asked', 'phase', 'stepButtons', 'stepList', 'above', 'queue', 'pause', 'queueState', 'queueList', 'recent', 'lines', 'found', 'commands', 'form', 'text', 'go', 'status', 'context'].map(id => document.getElementById(id));

scroller(document.getElementById('today'));

const states = {
  ready: 'V jest gotowy.',
  working: 'V pracuje…',
  asking: 'V czeka na Twoją odpowiedź.',
  noModel: 'Brak modelu.',
  noCore: 'Brak połączenia z rdzeniem.',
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
      line.group && element('div', { class: 'undo', 'data-undo': line.group, hidden: true },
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
    sky({ working: view.status === 'working' });
    if (view.status !== before.status) showTrouble();

    const atEnd = isAtEnd();
    if (view.task?.number !== before.task?.number) showSteps(view.task);
    if (view.queue?.version !== before.queue?.version) showQueue(view.queue);
    showButton();
    // The question is always below the conversation.
    const newQuestion = view.question && view.question.actionId !== asked;
    for (const node of lines.querySelectorAll(':scope > .last')) {
      if (node.dataset.action !== view.question?.actionId) node.remove();
    }
    const added = add(view.lines);
    if (newQuestion) lines.append(element('div', { class: 'card last', 'data-action': view.question.actionId }, consent(view.question)));
    asked = view.question?.actionId ?? null;

    if (atEnd && (added || newQuestion)) toEnd();
    // A plan is read from its beginning, so a question that does not fit shows its top first.
    const card = newQuestion && lines.querySelector(':scope > .last');
    if (card && card.offsetHeight > lines.clientHeight) card.scrollIntoView();
    showWaiting(view.question, () => lines.querySelector(':scope > .last')?.scrollIntoView());
    if (added || before.status === 'noCore') {
      loadRecent();
      refreshSection();
    }
    if (before.status === 'noCore' && view.status !== 'noCore') loadCommands();
  },
  quiet({ quiet }) { sky({ quiet }); },
  frame({ maximized }) { showMaximized(maximized); },
  show({ draft }) {
    learn();
    if (draft) {
      text.value = [text.value.trim(), draft].filter(Boolean).join(' ');
      typist.update();
      typed();
    }
    text.focus();
    refreshSection();
  },
});

// The conversation stays at its end also when the steps or the window take a part of its space.
let stick = true;
lines.addEventListener('scroll', () => { stick = isAtEnd(); });
new ResizeObserver(() => { if (stick) toEnd(); }).observe(lines);

// ---- Steps

const phases = { working: 'W toku', stopping: 'Kończę bieżący krok…', done: 'Gotowe', stopped: 'Przerwane' };
const stepStates = { working: 'w toku', asking: 'czeka na zgodę', done: 'zrobione', failed: 'nie udało się', declined: 'bez zgody' };
const stepShapes = {
  working: 'M9 4A5 5 0 1 1 9 14A5 5 0 1 1 9 4Z',
  done: 'M7 14L2 9L3.6 7.4L7 10.8L14.4 3.4L16 5Z',
  failed: 'M4.6 3L9 7.4L13.4 3L15 4.6L10.6 9L15 13.4L13.4 15L9 10.6L4.6 15L3 13.4L7.4 9L3 4.6Z',
  declined: 'M3 8H15V10H3Z',
};
let closed = null; // group of the steps that the user has closed

/** One step needs no tile, because the answer says the same. */
function showSteps(task) {
  const active = ['working', 'stopping'].includes(task?.phase);
  steps.hidden = !task || task.steps.length < 2 || task.group === closed;
  showAbove();
  if (steps.hidden) return;

  askedFor.textContent = askedFor.title = task.task;
  phase.textContent = phases[task.phase];
  const button = (label, onclick, attributes = {}) => element('button', { class: 'button', onclick, ...attributes }, label);
  // The same button stays, so that the keyboard does not lose its place with every step.
  const buttons = `${task.group} ${task.phase}`;
  if (stepButtons.dataset.for !== buttons) {
    stepButtons.dataset.for = buttons;
    stepButtons.replaceChildren(...active
      ? [element('button', { class: 'button button-icon', title: 'Zatrzymaj', 'aria-label': 'Zatrzymaj', disabled: task.phase === 'stopping', onclick: () => send('stop') }, icons.stop())]
      : [button('Cofnij', event => { event.currentTarget.disabled = true; send('undo', { group: task.group }); }, { 'data-undo': task.group, hidden: true }),
        button('Zamknij', () => { closed = task.group; showSteps(task); text.focus(); })]);
    if (!active) loadRecent(); // it knows what can be undone
  }

  stepList.replaceChildren(...task.steps.map(({ title, state }) => element('li', { class: `step ${state}` },
    state === 'asking' ? askStar(18) : drawing('', 18, '0 0 18 18', ['', stepShapes[state]]),
    element('span', {}, title), element('span', { class: 'muted' }, stepStates[state]))));
  if (active) stepList.scrollTop = stepList.scrollHeight;
}

const showAbove = () => { above.hidden = lift.hidden = steps.hidden && queue.hidden; };

// ---- Queue

const consents = { unknown: 'V może jeszcze zapytać', notNeeded: 'bez pytania o zgodę', asking: 'czeka na zgodę', given: 'zgoda jest' };

function showQueue({ paused, commands: waiting }) {
  queue.hidden = waiting.length === 0;
  showAbove();
  if (queue.hidden) return;

  queueState.textContent = paused ? 'Wstrzymana' : `Czeka: ${waiting.length}`;
  pause.title = paused ? 'Wznów kolejkę' : 'Wstrzymaj kolejkę';
  pause.setAttribute('aria-label', pause.title);
  pause.onclick = () => send('pause', { pause: !paused });
  pause.replaceChildren(icons[paused ? 'resume' : 'pause']());

  const button = (label, icon, number, place) => element('button', {
    class: 'button button-icon', title: label, 'aria-label': label, 'data-key': `${label} ${number}`, onclick: () => send('move', { number, place }),
  }, icons[icon]());
  redraw(queueList, ...waiting.map(({ number, text, consent: state }, i) => element('li', { class: 'row' },
    element('span', {}, text, element('span', { class: 'muted' }, `\n${consents[state]}`)),
    i > 0 && button('Przesuń wyżej', 'up', number, i - 1),
    button('Usuń z kolejki', 'remove', number, null))));
}

// ---- When something that V needs does not answer

const troubles = {
  noModel: ['Ollama nie odpowiada, więc nie mam teraz modelu. Działają najprostsze polecenia, np. „zamknij Spotify”, i komendy, których listę otwiera „/”. Przypomnienia przyjdą normalnie.', 'Uruchom Ollamę'],
  noCore: ['Nie mam połączenia z rdzeniem. Sprawdź, czy Docker Desktop działa. Połączę się sam, gdy tylko rdzeń wróci.', 'Uruchom Docker Desktop'],
};
const trouble = document.getElementById('trouble'), troubleHelp = document.getElementById('troubleHelp');
let waitingForTrouble = 0;
function showTrouble() {
  clearTimeout(waitingForTrouble);
  trouble.hidden = true;
  const problem = view.status;
  if (!troubles[problem]) return;
  // Not for a short break, e.g. when V has just started.
  waitingForTrouble = setTimeout(async () => {
    const { known, starting } = await ask('helpPrograms') ?? { known: [] };
    if (view.status !== problem) return;
    const early = problem === 'noCore' && starting;
    const [text, help] = early ? ['Docker jeszcze się uruchamia. Połączę się sam, gdy tylko będzie gotowy.'] : troubles[problem];
    document.getElementById('troubleText').textContent = text;
    troubleHelp.hidden = early || !known.includes(problem);
    if (early) waitingForTrouble = setTimeout(showTrouble, 60_000); // by then it may be a real problem
    troubleHelp.disabled = false;
    troubleHelp.textContent = help;
    troubleHelp.onclick = async () => {
      troubleHelp.disabled = true;
      troubleHelp.textContent = await ask('startProgram', { problem }) ? 'Uruchamiam…' : 'Nie udało się uruchomić';
    };
    trouble.hidden = false;
  }, 3000);
}
showTrouble();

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
  pause: () => drawing('', 18, '0 0 18 18', ['', 'M4 3H7.5V15H4ZM10.5 3H14V15H10.5Z']),
  resume: () => drawing('', 18, '0 0 18 18', ['', 'M5 2.5L15 9L5 15.5Z']),
  up: () => drawing('', 18, '0 0 18 18', ['', 'M9 5L15 11L13.6 12.4L9 7.8L4.4 12.4L3 11Z']),
  remove: () => drawing('', 18, '0 0 18 18', ['', stepShapes.failed]),
};
function showButton() {
  // With a text in the field it sends, because commands can wait in the queue.
  // The tile with the steps has its own stop.
  const kind = ['working', 'asking'].includes(view.status) && steps.hidden && !text.value.trim() ? 'stop' : 'send';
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
  const sent = text.value;
  text.value = '';
  typist.done(sent);
  typed();
  toEnd();
});
text.addEventListener('input', typed);

function typed() {
  showButton();
  showCommands();
  search();
}

// The beginning of a command that the user has to finish.
addEventListener('draft', ({ detail }) => {
  text.value = detail;
  typist.update();
  typed();
  text.focus();
});

// ---- Commands

let known = [], chosen = 0;
async function loadCommands() {
  known = await ask('commands');
  learn();
  showCommands();
}

// Tab knows the names of the routines.
addEventListener('routines', learn);

/** Commands may come from the bar or from another program too, so every opening of the window asks again. */
async function learn() {
  const { history, commands: names } = await ask('typing');
  typist.know(history, names);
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
  typist.update();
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
// After the list of commands, which uses the same keys.
const typist = typing(text, typed);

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
  for (const button of document.querySelectorAll('[data-undo]')) button.hidden = !groups.has(button.dataset.undo);
  if (atEnd) toEnd(); // the buttons take some space
  redraw(recent, ...done.length
    ? done.slice(0, 10).map(entry => element('li', { class: 'row' },
      element('span', { title: time.format(new Date(entry.at)) }, entry.title),
      element('button', { class: 'button', 'data-key': entry.actionId, onclick: event => { event.currentTarget.disabled = true; undo(entry.actionId); } }, 'Cofnij')))
    : [element('li', { class: 'muted' }, 'Tu pojawi się to, co da się cofnąć.')]);
}

async function undo(id) {
  await ask('undo', { action: id });
  loadRecent();
}
// The journal can undo too.
addEventListener('undone', loadRecent);

/**
 * A handle between two tiles. The size is kept as a part of the window.
 * @param part percent of the window at the pointer
 * @param limits the smallest and the biggest percent, for the current size of the letters
 */
function handle(node, { name, start, keys, part, limits }) {
  const saved = () => Number(localStorage.getItem(name)) || start;
  const apply = percent => {
    if (percent === null) return document.documentElement.style.removeProperty(`--${name}`);
    const [least, most] = limits(parseFloat(getComputedStyle(text).fontSize));
    const value = Math.max(least, Math.min(percent, most));
    document.documentElement.style.setProperty(`--${name}`, `${value}%`);
    node.setAttribute('aria-valuenow', Math.round(value));
    return value;
  };
  const save = percent => localStorage.setItem(name, apply(percent));
  node.addEventListener('pointerdown', event => node.setPointerCapture(event.pointerId));
  node.addEventListener('pointermove', event => { if (node.hasPointerCapture(event.pointerId)) save(part(event)); });
  node.addEventListener('dblclick', () => { localStorage.removeItem(name); apply(start); });
  node.addEventListener('keydown', event => {
    const step = { [keys[0]]: -2, [keys[1]]: 2 }[event.key];
    if (!step) return;
    event.preventDefault();
    save(apply(saved() ?? part({ clientX: 0, clientY: node.getBoundingClientRect().top })) + step);
  });
  addEventListener('resize', () => apply(saved()));
  apply(saved());
  addEventListener('layout', () => { localStorage.removeItem(name); apply(start); });
}
// The smallest sizes are counted in letters, so that the text stays readable.
handle(divider, {
  name: 'side', start: 33, keys: ['ArrowLeft', 'ArrowRight'],
  part: event => {
    const { left } = side.getBoundingClientRect(), { right } = document.getElementById('now').getBoundingClientRect();
    return 100 * (event.clientX - left) / (right - left);
  },
  limits: letter => [1400 * letter / innerWidth, 100 - 2200 * letter / innerWidth],
});
handle(lift, {
  name: 'above', start: null, keys: ['ArrowUp', 'ArrowDown'],
  part: event => 100 * (event.clientY - above.getBoundingClientRect().top) / above.parentElement.clientHeight,
  limits: letter => [Math.min(45, 800 * letter / innerHeight), 45],
});

addEventListener('keydown', event => {
  if (event.key !== 'Escape') return;
  if (text.value.startsWith('/')) {
    text.value = '';
    typist.update();
    typed();
  } else {
    send('hide');
  }
});

showButton();
document.fonts.ready.finally(() => send('ready'));
