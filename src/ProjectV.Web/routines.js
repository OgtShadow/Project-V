// Routines: the list with a start, the editor, and the tile in Dzisiaj. A routine is put together from what V has done already, so nobody has to know the tools.
import { ask, send, element, redraw, drawing, row, button, nothing } from './elements.js';

const at = id => document.getElementById(id);
const opened = new Set(), skipped = new Map(); // by id, so that a new list does not lose them
let draft = null; // what is in the editor

const count = steps => `${steps} ${steps === 1 ? 'krok' : steps % 10 >= 2 && steps % 10 <= 4 && (steps % 100 < 12 || steps % 100 > 14) ? 'kroki' : 'kroków'}`;

/** A routine may need a word at its start, e.g. the name of a game. Then the user finishes the command in the field. */
const needsWord = routine => routine.steps.some(step => Object.values(step.arguments).some(value => /\{\w+\}/.test(value)));

/** A message like any other, so it waits for its turn and stays in the conversation. */
function start(routine) {
  if (needsWord(routine)) return dispatchEvent(new CustomEvent('draft', { detail: `${routine.name} ` }));
  const without = [...skipped.get(routine.id) ?? []].sort((a, b) => a - b).map(i => i + 1);
  skipped.delete(routine.id);
  send('command', { text: routine.name + (without.length ? ` bez ${without.length > 1 ? 'kroków' : 'kroku'} ${without.join(', ')}` : '') });
}

export async function loadRoutineButtons() {
  const routines = await ask('routines') ?? [];
  at('starting').hidden = routines.length === 0;
  redraw(at('routineButtons'), ...routines.map(routine => button(routine.name, routine.id, () => start({ ...routine, id: null }), { title: routine.steps.map(step => step.title).join('\n') })));
}

export async function loadRoutines() {
  if (draft) return loadChoice(); // the editor stays as it is, only the newest actions come
  const routines = await ask('routines') ?? [];
  redraw(at('routineList'), ...routines.length ? routines.map(show) : [nothing('Nie ma jeszcze rutyn. Ułożysz pierwszą z tego, co V już dla Ciebie robił.')]);
}

function show(routine) {
  const skip = skipped.get(routine.id) ?? new Set();
  const run = button('Uruchom', `run ${routine.id}`, () => { start(routine); loadRoutines(); }, { disabled: skip.size === routine.steps.length });
  const steps = element('ol', { class: 'list' }, ...routine.steps.map((step, i) => element('li', {}, element('label', { class: 'choice' },
    element('input', { type: 'checkbox', checked: !skip.has(i), onchange: ({ currentTarget }) => {
      if (currentTarget.checked) skip.delete(i); else skip.add(i);
      skipped.set(routine.id, skip);
      run.disabled = skip.size === routine.steps.length;
    } }),
    element('span', {}, `${i + 1}. ${step.title}`, step.alwaysAsk && element('span', { class: 'muted' }, ' · pyta osobno'))))));
  const details = element('details', { open: opened.has(routine.id), ontoggle: () => opened[details.open ? 'add' : 'delete'](routine.id) },
    element('summary', { 'data-key': `steps ${routine.id}` }, routine.name, element('span', { class: 'muted' }, `\n${count(routine.steps.length)}${routine.schedule ? ` · ${planned(routine.schedule)}` : ''}${routine.granted ? ' · stała zgoda' : ''}`)),
    element('p', { class: 'muted' }, 'Odznacz to, co tym razem pominąć.'), steps,
    button('Zmień', `edit ${routine.id}`, () => edit(routine)));
  return element('li', { class: 'row routine' }, details, run);
}

// ---- Editor

at('newRoutine').addEventListener('click', () => edit({ id: null, name: '', phrases: [], steps: [] }));
at('cancelRoutine').addEventListener('click', () => leave());

function edit(routine) {
  draft = { id: routine.id, steps: routine.steps.map(step => ({ ...step })) };
  at('routineTitle').textContent = routine.id ? 'Zmiana rutyny' : 'Nowa rutyna';
  at('routineName').value = routine.name;
  at('routinePhrases').value = routine.phrases.join('\n');
  for (const box of days()) box.checked = routine.schedule?.days.includes(Number(box.value)) ?? false;
  at('routineTime').value = routine.schedule?.time ?? '08:00';
  at('deleteRoutine').hidden = !routine.id;
  at('deleteRoutine').textContent = 'Usuń rutynę';
  complain(null);
  turn();
  showSteps();
  loadChoice();
  at('routineName').focus();
}

function leave() {
  dispatchEvent(new Event('routines'));
  draft = null;
  turn();
  loadRoutines();
  at('newRoutine').focus();
}

function turn() {
  at('routineEditor').hidden = !draft;
  at('routineOverview').hidden = !!draft;
}

function complain(problem) {
  at('routineProblem').hidden = !problem;
  at('routineProblem').textContent = problem;
}

const names = ['pn', 'wt', 'śr', 'czw', 'pt', 'sob', 'nd'];
const day = new Intl.DateTimeFormat('pl', { weekday: 'long' });
at('routineDays').append(...names.map((name, i) => element('label', { class: 'choice', title: day.format(new Date(2027, 0, 4 + i)) }, element('input', { type: 'checkbox', value: i + 1 }), name)));
const days = () => [...at('routineDays').querySelectorAll('input')];
const planned = ({ days, time }) => `${{ '1,2,3,4,5,6,7': 'codziennie', '1,2,3,4,5': 'w dni robocze', '6,7': 'w weekendy' }[days.join()] ?? days.map(d => names[d - 1]).join(', ')} o ${time}`;

const shapes = { up: 'M9 5L15 11L13.6 12.4L9 7.8L4.4 12.4L3 11Z', remove: 'M4.6 3L9 7.4L13.4 3L15 4.6L10.6 9L15 13.4L13.4 15L9 10.6L4.6 15L3 13.4L7.4 9L3 4.6Z' };
const icon = (label, shape, key, onclick) =>
  element('button', { type: 'button', class: 'button button-icon', title: label, 'aria-label': label, 'data-key': key, onclick }, drawing('', 18, '0 0 18 18', ['', shapes[shape]]));

function showSteps() {
  const { steps } = draft;
  redraw(at('routineSteps'), ...steps.length ? steps.map((step, i) => element('li', { class: 'row' },
    element('span', { class: 'text' }, element('span', {}, `${i + 1}. ${step.title}`),
      element('label', { class: 'choice muted' }, element('input', { type: 'checkbox', checked: step.alwaysAsk, onchange: event => { step.alwaysAsk = event.currentTarget.checked; } }), 'Zawsze pytaj o ten krok')),
    i > 0 && icon('Przesuń wyżej', 'up', `up ${i}`, () => {
      [steps[i - 1], steps[i]] = [steps[i], steps[i - 1]];
      showSteps();
    }),
    icon('Usuń krok', 'remove', `remove ${i}`, () => { steps.splice(i, 1); showSteps(); loadChoice(); })))
    : [nothing('Dodaj kroki z listy poniżej.')]);
}

const same = (a, b) => a.tool === b.tool && JSON.stringify(a.arguments) === JSON.stringify(b.arguments);

async function loadChoice() {
  const known = await ask('routineSteps') ?? [];
  if (!draft) return;
  const left = known.filter(step => !draft.steps.some(used => same(used, step)));
  redraw(at('routineChoice'), ...left.length
    ? left.map(step => row(step.title, null, button('Dodaj', `add ${step.tool} ${JSON.stringify(step.arguments)}`, () => {
      draft.steps.push({ ...step });
      showSteps();
      loadChoice();
    }, { type: 'button', 'aria-label': `Dodaj: ${step.title}` })))
    : [nothing('Nie ma tu nic więcej. Wydaj V zwykłe polecenie, np. „otwórz kalkulator”, a pojawi się na tej liście.')]);
}

at('routineEditor').addEventListener('submit', async event => {
  event.preventDefault();
  const saved = await ask('saveRoutine', { id: draft.id, draft: {
    name: at('routineName').value,
    phrases: at('routinePhrases').value.split('\n'),
    steps: draft.steps.map(({ tool, arguments: values, alwaysAsk }) => ({ tool, arguments: values, alwaysAsk })),
    schedule: days().some(box => box.checked) ? { days: days().filter(box => box.checked).map(box => Number(box.value)), time: at('routineTime').value } : null,
  } });
  if (saved?.id) leave();
  else complain(saved?.error ?? 'Nie udało się zapisać. Sprawdź, czy V ma połączenie z rdzeniem.');
});

// It cannot be undone, so it takes two clicks.
at('deleteRoutine').addEventListener('click', async ({ currentTarget }) => {
  if (currentTarget.textContent !== 'Na pewno usunąć?') {
    currentTarget.textContent = 'Na pewno usunąć?';
    return;
  }
  await ask('deleteRoutine', { id: draft.id });
  leave();
});
at('deleteRoutine').addEventListener('blur', ({ currentTarget }) => { currentTarget.textContent = 'Usuń rutynę'; });
