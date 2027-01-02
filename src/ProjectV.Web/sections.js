// The left side of the window: Dzisiaj, Dziennik, Rutyny and Ustawienia. Every list comes from the core, so a new module appears here without a change.
import { ask, send, element, redraw, row, button, nothing, drawing, setLook } from './elements.js';
import { loadRoutines, loadRoutineButtons } from './routines.js';

const pages = { today: loadToday, journal: loadJournal, routines: loadRoutines, settings: loadSettings };
const at = id => document.getElementById(id);
const moment = new Intl.DateTimeFormat('pl', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' });
const time = new Intl.DateTimeFormat('pl', { hour: '2-digit', minute: '2-digit' });
const day = new Intl.DateTimeFormat('pl', { weekday: 'long', day: 'numeric', month: 'long' });

let current = 'today';
function open(name) {
  current = name;
  for (const button of document.querySelectorAll('[data-section]')) button.setAttribute('aria-current', button.dataset.section === name);
  for (const page of Object.keys(pages)) at(page).hidden = page !== name;
  refreshSection();
}
for (const button of document.querySelectorAll('[data-section]')) button.addEventListener('click', () => open(button.dataset.section));

/** Something has happened, so what is on the screen may be out of date. */
export const refreshSection = () => pages[current]();

// ---- Dzisiaj. "Ostatnio zrobione" is in window.js, because the conversation needs the same list.

export function showWaiting(question, show) {
  at('waiting').hidden = !question;
  at('waitingFor').textContent = question?.title ?? '';
  at('showQuestion').onclick = show;
}

let nextLook = 0;
async function loadToday() {
  loadRoutineButtons();
  const coming = await ask('upcoming') ?? [];
  at('coming').hidden = coming.length === 0;
  redraw(at('upcoming'), ...coming.map(({ title, at }) => row(title, when(new Date(at)))));
  // The nearest one passes by itself. Sooner than that something may come from elsewhere.
  clearTimeout(nextLook);
  const left = coming.length ? new Date(coming[0].at) - Date.now() + 1500 : Infinity;
  nextLook = setTimeout(() => { if (current === 'today' && !document.hidden) loadToday(); }, Math.min(Math.max(left, 1500), 60_000));
}

// Every tile takes the whole width or a half. A half that stands alone, or would be too narrow to read, fills the row by itself.
const halves = new Set(JSON.parse(localStorage.getItem('halves') ?? '[]'));
const wide = 'M2 4H16V14H2ZM4 6V12H14V6Z', narrow = 'M2 4H16V14H2ZM10 6V12H14V6Z';
for (const tile of document.querySelectorAll('#today > .tile')) {
  const change = element('button', { class: 'frame-button' });
  const show = () => {
    const half = halves.has(tile.id);
    tile.classList.toggle('half', half);
    change.title = half ? 'Na całą szerokość' : 'Na połowę szerokości';
    change.setAttribute('aria-label', `${tile.querySelector('h2').textContent}: ${change.title.toLowerCase()}`);
    change.replaceChildren(drawing('', 18, '0 0 18 18', ['', half ? wide : narrow]));
  };
  change.addEventListener('click', () => {
    if (!halves.delete(tile.id)) halves.add(tile.id);
    localStorage.setItem('halves', JSON.stringify([...halves]));
    show();
  });
  addEventListener('layout', () => {
    halves.clear();
    localStorage.removeItem('halves');
    show();
  });
  tile.querySelector('h2').after(change);
  show();
}

function when(date) {
  const midnight = new Date().setHours(0, 0, 0, 0);
  const days = Math.round((new Date(date).setHours(0, 0, 0, 0) - midnight) / 864e5); // a day may have 23 or 25 hours
  return `${['dzisiaj', 'jutro'][days] ?? day.format(date)}, ${time.format(date)}`;
}

// ---- Dziennik

const page = 30;
let undoable = false, shown = page;
const states = { waiting: 'czeka na zgodę', running: 'w toku', done: 'zrobione', failed: 'nie udało się', declined: 'bez zgody' };
const decisions = { once: 'za Twoją zgodą', always: 'za Twoją zgodą', standingGrant: 'stała zgoda', routine: 'zgoda na rutynę', undo: 'cofnięcie', expired: 'bez odpowiedzi' };

at('filters').append(...[['Wszystko', false], ['Da się cofnąć', true]].map(([label, value]) =>
  element('button', { class: 'button', 'aria-pressed': `${value === undoable}`, onclick: event => {
    for (const other of at('filters').children) other.setAttribute('aria-pressed', other === event.currentTarget);
    [undoable, shown] = [value, page];
    loadJournal();
  } }, label)));
at('more').addEventListener('click', () => { shown += page; loadJournal(); });

async function loadJournal() {
  // One more than needed tells if there are older ones.
  const entries = await ask('journal', { count: shown + 1, undoable }) ?? [];
  at('more').hidden = entries.length <= shown || shown >= 480;
  redraw(at('entries'), ...entries.length
    ? entries.slice(0, shown).map(entry => row(entry.title,
      [moment.format(new Date(entry.createdAt)), entry.undo === 'undone' ? 'cofnięte' : states[entry.state], entry.state !== 'declined' || entry.decision === 'expired' ? decisions[entry.decision] : null].filter(Boolean).join(' · '),
      entry.undo === 'available' && button('Cofnij', entry.id, async event => {
        event.currentTarget.disabled = true;
        await ask('undo', { action: entry.id });
        dispatchEvent(new Event('undone'));
        loadJournal();
      })))
    : [nothing(undoable ? 'Nie ma nic do cofnięcia.' : 'Dziennik jest pusty.')]);
}

// ---- Ustawienia

const MB = 2 ** 20, limits = [100, 250, 500, 1024, 2048, 5120, 10240, 20480].map(size => size * MB);
const size = bytes => bytes >= 1024 * MB ? `${(bytes / 1024 / MB).toLocaleString('pl', { maximumFractionDigits: 1 })} GB`
  : bytes >= MB ? `${Math.round(bytes / MB)} MB` : 'mniej niż 1 MB';

function loadSettings() {
  // Each part comes when it is ready, so that Ollama that does not answer does not hold the rest.
  loadGrants();
  loadFacts();
  loadComputer();
  ask('storage').then(showStorage);
  ask('backup').then(state => showBackup(state));
  ask('hints').then(showHints);
  showView();
  ask('startup').then(showStartup);
  loadModules();
}

async function loadGrants() {
  const grants = await ask('grants') ?? [];
  redraw(at('grants'), ...grants.length
    ? grants.map(grant => row(grant.title, `od ${moment.format(new Date(grant.grantedAt))}`, button('Odwołaj', grant.id, async event => {
      event.currentTarget.disabled = true;
      await ask('revoke', { id: grant.id });
      loadGrants();
    })))
    : [nothing('Nie ma stałych zgód. Nadasz ją przyciskiem „Zawsze”, gdy V o coś zapyta.')]);
}

async function loadFacts() {
  const facts = await ask('facts') ?? [];
  redraw(at('facts'), ...facts.length
    ? facts.map(fact => row(fact.text, `od ${moment.format(new Date(fact.at))}`, button('Usuń', `${fact.module}${fact.id}`, async event => {
      event.currentTarget.disabled = true;
      await ask('forget', { module: fact.module, id: fact.id });
      dispatchEvent(new Event('undone'));
      loadFacts();
    })))
    : [nothing('V nic o Tobie nie pamięta. Napisz na przykład „zapamiętaj, że mój pies to Reks”.')]);
}

async function loadComputer() {
  const [card, disk] = await Promise.all([ask('card'), ask('disk')]);
  const act = what => async event => {
    event.currentTarget.disabled = true;
    await ask(what);
    loadComputer();
  };
  const back = button('Pełny tryb', 'endHold', act('endHold')), lean = button('Tryb oszczędny', 'lean', act('lean'), { title: `Model zajmie ok. ${card?.leanSize} GB i będzie wolniejszy.` });
  const free = button('Zwolnij kartę', 'release', act('release'), { title: 'Model wczyta się sam przy następnym poleceniu.' });
  const used = card?.used == null ? 'Ollama nie odpowiada.' : card.used ? 'Model V zajmuje pamięć karty.' : 'Model V nie zajmuje teraz karty.';
  redraw(at('computer'),
    card?.mode === 'off' ? row('Karta ma być wolna', `${card.held}. Do tego czasu V pyta, zanim wczyta model.`, element('div', { class: 'buttons' }, lean, back))
      : card?.mode === 'lean' ? row('Karta w trybie oszczędnym', `Trwa ${card.held}. ${used}`, element('div', { class: 'buttons' }, card.used && free, back))
      : row('Karta graficzna', used, element('div', { class: 'buttons' }, card?.used && free, card && lean)),
    disk && row(`Dysk ${disk.name}`, `wolne ${size(disk.free)}`));
}

function showStorage(storage) {
  if (!storage) return;
  const change = limit => async () => showStorage(await ask('limit', { limit }));
  const lower = limits.filter(limit => limit < storage.limit).at(-1), higher = limits.find(limit => limit > storage.limit);
  redraw(at('storage'), row('Limit miejsca', `Rozmowa zajmuje ${size(storage.used)}. Po dojściu do limitu znikają najstarsze wiadomości.`,
    element('span', { class: 'stepper' },
      button('−', 'lower', change(lower), { 'aria-label': 'Zmniejsz limit', disabled: !lower }),
      element('span', { role: 'status' }, size(storage.limit)),
      button('+', 'higher', change(higher), { 'aria-label': 'Zwiększ limit', disabled: !higher }))));
}

/** The problem of this moment goes before the one from the newest copy. */
function showBackup(state, problem = state?.problem) {
  if (!state) return;
  const { folder, copies } = state;
  const choose = button(folder ? 'Zmień' : 'Wybierz folder', 'backupFolder', async () => showBackup(await ask('backupFolder') ?? state));
  if (!folder) {
    redraw(at('backup'), row('Kopii jeszcze nie ma', 'Najlepszy jest folder na innym dysku niż Docker.', choose));
    return;
  }
  const working = (wait, work) => async ({ currentTarget }) => {
    for (const other of at('backup').querySelectorAll('button')) other.disabled = true;
    currentTarget.textContent = wait;
    await work();
  };
  redraw(at('backup'),
    row('Raz dziennie', `${folder}. ${state.cloud ? 'Ten folder wysyła pliki do chmury, więc kopie opuszczą komputer. ' : ''}Zostaje 7 ostatnich kopii.`,
      element('div', { class: 'buttons' }, choose, button('Wyłącz', 'backupOff', async () => showBackup(await ask('backupOff'))))),
    row(problem ? 'Nie udało się' : copies.length ? 'Ostatnia kopia jest gotowa' : 'Nie ma jeszcze żadnej kopii', problem ? `${problem[0].toUpperCase()}${problem.slice(1)}.` : null,
      button('Zrób teraz', 'backupNow', working('Zapisuję…', async () => {
        const made = await ask('backupNow');
        showBackup(made.state, made.problem);
      }))),
    ...copies.map(copy => row(moment.format(new Date(copy.at)), size(copy.size), restoring(copy, state, working))));
}

function restoring(copy, state, working) {
  const label = 'Przywróć', sure = 'Na pewno przywrócić?';
  const restore = working('Przywracam…', async () => {
    const { problem } = await ask('restore', { name: copy.name });
    // The old conversation must not stay in the page.
    if (problem) showBackup(await ask('backup') ?? state, problem);
    else location.reload();
  });
  return button(label, copy.name, event => {
    if (event.currentTarget.textContent === sure) restore(event);
    else event.currentTarget.textContent = sure;
  }, {
    onblur: ({ currentTarget }) => { if (currentTarget.textContent === sure) currentTarget.textContent = label; },
    title: 'V wróci do tego dnia. Najpierw powstanie kopia obecnego stanu.',
  });
}

function showHints(hints) {
  if (!hints) return;
  redraw(at('hints'), row('V sam coś proponuje', hints.on
    ? 'Najwyżej raz dziennie, np. gdy kończy się miejsce na dysku. Zamknięty temat milczy przez tydzień.'
    : 'V odzywa się tylko wtedy, gdy o coś prosisz albo ma Ci coś przypomnieć.',
    button(hints.on ? 'Wyłącz' : 'Włącz', 'hints', async () => showHints(await ask('setHints', { on: !hints.on })))));
}

function showView() {
  const dark = document.documentElement.dataset.theme === 'dark';
  redraw(at('view'),
    row('Wygląd', dark ? 'ciemny' : 'jasny', button(dark ? 'Włącz jasny' : 'Włącz ciemny', 'look', () => { setLook(dark ? 'light' : 'dark'); showView(); })),
    row('Układ', 'Uchwyty między częściami okna zmieniają ich rozmiar, przyciski na kafelkach w „Dzisiaj” ich szerokość, a logo przesuwa szybki pasek.', button('Przywróć', 'layout', () => {
      dispatchEvent(new Event('layout'));
      localStorage.removeItem('bar');
    })),
    row('Szybki pasek', 'Win + Alt + V'),
    row('Zamknięcie okna', 'V działa dalej, przy zegarze.', button('Schowaj', 'hide', () => send('hide'))));
}

/** Null when V was started from the code, because then there is nothing to start with Windows. */
function showStartup(startup) {
  at('startup').hidden = !startup;
  if (!startup) return;
  redraw(at('startupList'), row('Start razem z Windows', startup.on
    ? 'V uruchamia się po zalogowaniu. Włącza też Docker Desktop i Ollamę, jeśli same nie wstaną.'
    : 'V uruchamiasz z menu Start.',
    button(startup.on ? 'Wyłącz' : 'Włącz', 'startup', async () => showStartup(await ask('setStartup', { on: !startup.on })))));
}

async function loadModules() {
  const { modules, failures } = await ask('modules') ?? { modules: [], failures: [] };
  redraw(at('modules'),
    ...failures.map(({ module, reason }) => row(module, `Nie działa: ${reason}`)),
    ...modules.map(module => row(module.description,
      `${module.available ? '' : 'Komputer nie jest połączony. '}${module.network.length ? `Łączy się z: ${module.network.join(', ')}` : 'Bez internetu'}${module.on ? '' : '. Wyłączony: V z niego nie korzysta.'}`,
      button(module.on ? 'Wyłącz' : 'Włącz', module.name, async event => {
        event.currentTarget.disabled = true;
        await ask('switchModule', { name: module.name, on: !module.on });
        loadModules();
      }, { 'aria-label': `${module.on ? 'Wyłącz' : 'Włącz'}: ${module.description}` }))));
}

open('today');
