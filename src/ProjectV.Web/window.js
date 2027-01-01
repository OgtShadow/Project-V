import { send, receive, element, drawing, logo, consent } from './elements.js';

const [lines, form, text, status] = ['lines', 'form', 'text', 'status'].map(id => document.getElementById(id));
form.querySelector('button').append(drawing('', 18, '0 0 18 18', ['', 'M9 1L16 8L14.6 9.4L10 4.8V17H8V4.8L3.4 9.4L2 8Z']));

const states = {
  ready: 'V jest gotowy.',
  working: 'V pracuje…',
  asking: 'V czeka na Twoją odpowiedź.',
  noModel: 'Model nie odpowiada. Działają tylko proste polecenia, np. „cofnij” i „pokaż zgody”.',
  noCore: 'Nie mam połączenia z rdzeniem. Próbuję połączyć się ponownie.',
};

let drawn = 0, asked = null;

receive({
  view({ view }) {
    status.textContent = states[view.status];
    const atEnd = lines.scrollHeight - lines.scrollTop - lines.clientHeight < 60;

    lines.querySelector('.consent')?.closest('.card').remove();
    for (const line of view.lines.slice(drawn))
      lines.append(line.fromUser
        ? element('div', { class: 'line user' }, line.text)
        : element('div', { class: 'line' }, logo(22), element('span', {}, line.text)));
    const added = view.lines.length > drawn;
    drawn = view.lines.length;
    if (view.question) lines.append(element('div', { class: 'card' }, consent(view.question)));

    const newQuestion = view.question && view.question.actionId !== asked;
    asked = view.question?.actionId ?? null;
    if (atEnd && (added || newQuestion)) lines.scrollTop = lines.scrollHeight;
  },
  show() { text.focus(); },
});

form.addEventListener('submit', event => {
  event.preventDefault();
  if (!text.value.trim()) return;
  send('command', { text: text.value });
  text.value = '';
  lines.scrollTop = lines.scrollHeight;
});
addEventListener('keydown', event => {
  if (event.key === 'Escape') send('hide');
});

document.fonts.ready.finally(() => send('ready'));
