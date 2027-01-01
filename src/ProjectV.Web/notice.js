import { send, receive, element, logo, consent } from './elements.js';

const notice = document.getElementById('notice');
let timer;

// An answer leaves by itself, later when there is more to read. A question stays until it is answered or expires.
function leaveAfter(text) {
  clearTimeout(timer);
  if (text !== undefined) timer = setTimeout(() => send('hide'), 6000 + 60 * text.length);
}

// The window appears only after it gets the size, and a hidden page draws no frames, so this must not wait for one.
let open = false;
function tellSize() {
  notice.style.maxHeight = 'none'; // the window still has the height of the previous content
  const height = Math.ceil(notice.getBoundingClientRect().height);
  notice.style.maxHeight = '';
  send('size', { height });
}

function show(...content) {
  notice.replaceChildren(...content);
  open = true;
  tellSize();
}
addEventListener('resize', () => open && tellSize()); // another width breaks the lines in other places

const opening = (...content) => element('button', { class: 'open', title: 'Otwórz okno V', onclick: () => send('window') }, logo(22), ...content);

let shown = '';
receive({
  working() {
    leaveAfter();
    show(opening(element('span', { class: 'muted' }, 'Pracuję nad tym…')));
  },
  answer({ text }) {
    shown = text;
    leaveAfter(text);
    show(
      opening(element('span', { class: 'answer' }, text)),
      element('div', { class: 'buttons' }, element('button', { class: 'button', onclick: () => send('hide') }, 'Zamknij')));
  },
  question({ question }) {
    leaveAfter();
    // A click beside the buttons opens the window, where there is more space.
    const card = consent(question);
    card.addEventListener('click', event => event.target.closest('.button') || send('window'));
    show(card);
  },
  notice({ notice: { id, title, text, at, actions } }) {
    leaveAfter(); // stays until the user closes it
    const close = action => () => send('notice', { id, action });
    const late = Date.now() - Date.parse(at) > 2 * 60 * 1000;
    show(
      opening(element('span', { class: 'answer' },
        element('strong', {}, title), '\n', text,
        late && element('span', { class: 'muted' }, `\nCzekało od ${new Date(at).toLocaleString('pl', { dateStyle: 'medium', timeStyle: 'short' })}`))),
      element('div', { class: 'buttons' },
        element('button', { class: 'button button-main', onclick: close(null) }, 'Zrobione'),
        ...actions.map((action, index) => element('button', { class: 'button', onclick: close(index) }, action.label))));
  },
  hidden() {
    open = false;
    leaveAfter();
  },
});

// Nobody loses an answer that is being read.
notice.addEventListener('mouseenter', () => clearTimeout(timer));
notice.addEventListener('mouseleave', () => notice.querySelector('.answer') && leaveAfter(shown));

document.fonts.ready.finally(() => send('ready'));
