// The frame of the window, drawn by the page instead of Windows. Moving it, double click and the system menu come from app-region in window.css.
import { send, drawing } from './elements.js';

const [grip, minimize, maximize, close] = ['grip', 'minimize', 'maximize', 'close'].map(id => document.getElementById(id));
const icon = shape => drawing('', 12, '0 0 12 12', ['', shape]);

minimize.append(icon('M1 5.5H11V6.5H1Z'));
close.append(icon('M1.7 1L6 5.3L10.3 1L11 1.7L6.7 6L11 10.3L10.3 11L6 6.7L1.7 11L1 10.3L5.3 6L1 1.7Z'));

/** Called at every change of the size of the window. */
export function showMaximized(maximized) {
  maximize.title = maximized ? 'Przywróć' : 'Maksymalizuj';
  maximize.setAttribute('aria-label', maximize.title);
  maximize.replaceChildren(icon(maximized
    ? 'M3 1H11V9H9V11H1V3H3ZM4 3H9V8H10V2H4ZM2 4V10H8V4Z'
    : 'M1 1H11V11H1ZM2 2V10H10V2Z'));
  grip.hidden = maximized;
}
showMaximized(false);

minimize.addEventListener('click', () => send('frame', { do: 'minimize' }));
maximize.addEventListener('click', () => send('frame', { do: 'maximize' }));
close.addEventListener('click', () => send('hide'));
// The page covers the upper edge of the window, so it has to pass the mouse on. Windows has the other edges.
grip.addEventListener('mousedown', event => { if (event.button === 0) send('frame', { do: 'stretch' }); });
