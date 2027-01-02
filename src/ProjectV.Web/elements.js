// What all pages have in common: the connection with the program that shows them and a few shared elements.
const webview = window.chrome.webview;

export const send = (kind, data = {}) => webview.postMessage({ kind, ...data });

/** Calls the handler named like the message. */
export function receive(handlers) {
  webview.addEventListener('message', ({ data }) => handlers[data.kind]?.(data));
}

const asks = new Map();
/** Asks the program for something and waits for the answer. Without the core the answer is empty, never an error. */
export function ask(what, data = {}) {
  return new Promise(resolve => {
    const id = asks.size ? Math.max(...asks.keys()) + 1 : 1;
    asks.set(id, resolve);
    send('ask', { id, what, details: data }); // apart, because the details may have an id too
  });
}
receive({
  told({ id, value }) {
    asks.get(id)?.(value);
    asks.delete(id);
  },
});

// The look is common to all pages, and the others learn about a change at once.
const look = () => { document.documentElement.dataset.theme = localStorage.getItem('theme') ?? 'dark'; };
export function setLook(theme) {
  localStorage.setItem('theme', theme);
  look();
}
addEventListener('storage', look);
look();

export const reducedMotion = matchMedia('(prefers-reduced-motion: reduce)');

/** Text always goes in as text, never as HTML, because the model or a file could have written it. */
export function element(tag, attributes = {}, ...children) {
  const node = document.createElement(tag);
  for (const [name, value] of Object.entries(attributes)) {
    if (name.startsWith('on')) node.addEventListener(name.slice(2), value);
    else if (value !== false && value != null) node.setAttribute(name, value === true ? '' : value);
  }
  // The core sends null for what is missing, and the browser would write it as a word.
  node.append(...children.filter(child => child !== false && child != null));
  return node;
}

/** A row of a list: what it is, a note under it and the buttons. */
export const row = (title, note, ...controls) => element('li', { class: 'row' },
  element('span', { class: 'text' }, element('span', {}, title), note && element('span', { class: 'muted' }, note)), ...controls);
export const button = (label, key, onclick, attributes = {}) => element('button', { class: 'button', 'data-key': key, onclick, ...attributes }, label);
export const nothing = text => element('li', { class: 'muted' }, text);

/** Draws a list again, without the rows that are missing. The button that had the keyboard keeps it, if it is still there (data-key). */
export function redraw(list, ...rows) {
  const focused = list.contains(document.activeElement) && document.activeElement.dataset.key;
  list.replaceChildren(...rows.filter(Boolean));
  if (focused) [...list.querySelectorAll('[data-key]')].find(node => node.dataset.key === focused)?.focus();
}

export function drawing(className, size, viewBox, ...paths) {
  const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
  for (const [name, value] of Object.entries({ class: className, width: size, height: size, viewBox, 'aria-hidden': true }))
    svg.setAttribute(name, value);
  for (const [name, shape] of paths) {
    const path = document.createElementNS(svg.namespaceURI, 'path');
    path.setAttribute('class', name);
    path.setAttribute('d', shape);
    svg.append(path);
  }
  return svg;
}

export const logo = size => drawing('logo', size, '0 0 26 26', ['left', 'M1 3H8L13 16V24Z'], ['right', 'M25 3H18L13 16V24Z']);

export const askStar = (size = 22) => drawing('ask-star', size, '0 0 44 44', ['', 'M22 2C23 16 28 21 42 22C28 23 23 28 22 42C21 28 16 23 2 22C16 21 21 16 22 2Z']);

/** The question about consent, the same in the notification and in the window. */
export function consent(question) {
  const answer = value => () => send('answer', { actionId: question.actionId, answer: value });
  const details = Object.entries(question.details);

  return element('section', { class: 'consent', 'aria-label': 'Pytanie o zgodę' },
    element('div', { class: 'consent-title' }, element('strong', {}, 'V pyta o zgodę'), askStar()),
    question.for && element('span', { class: 'muted' }, `Dotyczy polecenia z kolejki: „${question.for}”`),
    element('span', { class: 'asked' }, question.title),
    question.preview && element('span', { class: 'preview' }, question.preview),
    details.length > 0 && element('dl', { class: 'details' }, ...details.flatMap(([name, value]) => [element('dt', {}, name), element('dd', {}, value)])),
    question.afterForeign && element('span', { class: 'muted' }, 'V czytał przed chwilą cudzy tekst, więc tym razem pyta.'),
    question.canUndo
      ? element('span', { class: 'muted' }, 'To da się potem cofnąć. Bez odpowiedzi pytanie wygaśnie po 5 minutach.')
      : element('span', { class: 'warning' }, 'Tego może się nie dać cofnąć. Bez odpowiedzi pytanie wygaśnie po 5 minutach.'),
    element('div', { class: 'buttons' },
      element('button', { class: 'button button-main', onclick: answer('once') }, question.button ?? 'Tak, tym razem'),
      question.always && element('button', { class: 'button', onclick: answer('always'), title: `Następnym razem bez pytania: ${question.always}` }, 'Zawsze'),
      element('button', { class: 'button', onclick: answer('no') }, 'Nie')));
}
