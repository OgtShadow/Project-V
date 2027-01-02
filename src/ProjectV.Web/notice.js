import { send, receive, element, logo, consent } from './elements.js';

const notice = document.getElementById('notice');
let timer, leaving; // the text that is being read, when the notification leaves by itself

// An answer leaves by itself, later when there is more to read. A question stays until it is answered or expires.
function leaveAfter(text) {
  clearTimeout(timer);
  leaving = text;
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

receive({
  working({ step, stopping, next, waiting }) {
    leaveAfter();
    show(
      opening(element('span', { class: 'answer muted' }, stopping ? 'Kończę bieżący krok…' : step ?? 'Pracuję nad tym…',
        next && `\nPotem: ${next}${waiting > 1 ? ` (razem czeka: ${waiting})` : ''}`)),
      element('div', { class: 'buttons' }, element('button', { class: 'button', disabled: stopping, onclick: () => send('stop') }, 'Zatrzymaj')));
  },
  answer({ text, group }) {
    leaveAfter(text);
    show(
      opening(element('span', { class: 'answer' }, text)),
      element('div', { class: 'buttons' },
        group && element('button', { class: 'button', onclick: () => { send('hide'); send('undo', { group }); } }, 'Cofnij'),
        element('button', { class: 'button', onclick: () => send('hide') }, 'Zamknij')));
  },
  question({ question }) {
    leaveAfter();
    // A click beside the buttons opens the window, where there is more space.
    const card = consent(question);
    card.addEventListener('click', event => event.target.closest('.button') || send('window'));
    show(card);
  },
  notice({ notice: { id, module, title, text, at, actions, until } }) {
    leaveAfter(); // stays until the user closes it
    const close = action => () => send('notice', { id, action });
    // V proposes something, so what it proposes is the main button.
    const offer = module === 'routine' || module.startsWith('hint:');
    const buttons = kind => actions.map((action, index) => element('button', { class: kind, onclick: close(index) }, action.label));
    const late = Date.now() - Date.parse(at) > 2 * 60 * 1000;
    show(
      opening(element('span', { class: 'answer' },
        element('strong', {}, title), '\n', text,
        late && element('span', { class: 'muted' }, `\nCzekało od ${new Date(at).toLocaleString('pl', { dateStyle: 'medium', timeStyle: 'short' })}`))),
      element('div', { class: 'buttons' },
        ...(offer ? buttons('button button-main') : []),
        element('button', { class: offer ? 'button' : 'button button-main', onclick: close(null) }, offer ? 'Nie teraz' : until ? 'Dobrze' : 'Zrobione'),
        ...(offer ? [] : buttons('button'))));
  },
  hidden() {
    open = false;
    leaveAfter();
  },
});

// Nobody loses an answer that is being read.
notice.addEventListener('mouseenter', () => clearTimeout(timer));
notice.addEventListener('mouseleave', () => leaveAfter(leaving));

document.fonts.ready.finally(() => send('ready'));
