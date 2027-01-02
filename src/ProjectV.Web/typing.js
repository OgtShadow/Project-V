// Typing in the bar and in the window: earlier commands under the arrows and the rest of a known command under Tab.
import { element } from './elements.js';

/** The same rule as in the core: letter case and Polish letters do not matter. Every letter stays one letter. */
export const plain = value => value.normalize('NFC').toLowerCase().replace(/./gsu, letter => letter.normalize('NFD')[0]).replaceAll('ł', 'l');

/**
 * @param input a field inside an element with the class "field"
 * @param changed called after the text was changed here and not by the user
 * @returns know(history, others): history with the newest first; done(text): the text was sent; update(): the text was changed outside
 */
export function typing(input, changed) {
  let history = [], others = [], place = -1, draft = '', rest = '';
  const typed = element('span'), ending = element('span');
  input.before(element('span', { class: 'hint', 'aria-hidden': true }, typed, ending));

  function update() {
    const start = plain(input.value);
    const match = start.trim().length >= 2 && place < 0 ? [...history, ...others].find(text => text.length > input.value.length && plain(text).startsWith(start)) : undefined;
    rest = match?.slice(input.value.length) ?? '';
    typed.textContent = input.value;
    ending.textContent = rest;
  }

  // In a field that is scrolled the ending is cut off, so Tab must not add something that nobody sees.
  // Checked only when it is needed, because the field of the bar is still growing after every letter.
  const seen = () => rest && typed.offsetWidth <= input.clientWidth;

  function put(text) {
    input.value = text;
    input.setSelectionRange(text.length, text.length);
    changed();
    update();
  }

  input.addEventListener('input', () => { place = -1; update(); });
  input.addEventListener('keydown', event => {
    if (event.defaultPrevented || event.isComposing || event.ctrlKey || event.altKey || event.metaKey || event.shiftKey) return;
    if (event.key === 'Tab' && seen()) {
      put(input.value + rest);
    } else if (event.key === 'ArrowUp' && place + 1 < history.length) {
      if (place < 0) draft = input.value;
      put(history[++place]);
    } else if (event.key === 'ArrowDown' && place >= 0) {
      place--;
      put(place < 0 ? draft : history[place]);
    } else {
      return;
    }
    event.preventDefault();
  });

  return {
    know(newHistory, newOthers) {
      // The list must not move while somebody goes through it.
      if (place >= 0) return;
      [history, others] = [newHistory ?? history, newOthers ?? others];
      update();
    },
    done(text) {
      history = [text.trim(), ...history.filter(old => old !== text.trim())];
      place = -1;
      update();
    },
    update,
    get rest() { return rest; },
  };
}
