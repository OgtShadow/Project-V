import { send, receive, ask, askStar, logo, reducedMotion } from './elements.js';
import { asking, describe, presses } from './asking.js';
import { dragging, leftEdge } from './moving.js';
import { typing } from './typing.js';

const [bar, logoButton, text, ruler, dust] = ['bar', 'logo', 'text', 'ruler', 'dust'].map(id => document.getElementById(id));
logoButton.append(logo(16));
const star = askStar(14);
logoButton.after(star);

const typist = typing(text, () => {});
const consent = asking(text);
const enter = presses();
const invitation = text.placeholder;

// The question stands where the invitation does, so the first letter of a command hides it.
function showQuestion() {
  bar.classList.toggle('asking', !!consent.question);
  text.placeholder = consent.question ? describe(consent.question, s => widthFor(s) <= room()) : invitation;
  typist.update();
  fit();
}

// The window is as wide as the screen. The widest bar takes 3/4 of it and leaves a place for the dust on the right.
const margin = bar.offsetLeft;
const room = () => innerWidth * 3 / 4 - 2 * margin - fade * 1.2;
function widthFor(shown) {
  ruler.textContent = shown;
  return bar.offsetWidth - text.offsetWidth + ruler.offsetWidth + 8;
}
function fit() {
  const wanted = widthFor(text.value + typist.rest || text.placeholder);
  const width = Math.min(wanted, room());
  bar.style.width = `${width}px`;
  bar.style.left = `${leftEdge(place?.x, innerWidth, width, margin, fade * 1.2)}px`;
  bar.classList.toggle('full', wanted > room());
}

// --- Place on the screen. The page moves the bar to the sides, and the program moves the window up and down.
let place = JSON.parse(localStorage.getItem('bar'));
let grabbed = 0;
const stopMoving = dragging(logoButton, {
  start({ y }) {
    grabbed = bar.offsetLeft;
    bar.classList.add('moving');
    send('drag', { grabbed: Math.round(y * devicePixelRatio) });
  },
  move(x) {
    place = { ...place, x: (grabbed + x) / innerWidth };
    send('drag');
    fit();
  },
  async end() {
    place.x = bar.offsetLeft / innerWidth; // the edge of the screen could have stopped it
    bar.classList.remove('moving');
    place.y = await ask('place');
    localStorage.setItem('bar', JSON.stringify(place));
  },
});
// The settings in the window can forget the place.
addEventListener('storage', event => {
  if (event.key !== 'bar') return;
  place = JSON.parse(event.newValue);
  send('place', { y: place?.y });
  fit();
});

// --- Dust. Every grain leaves the fading edge on its own, drifts to the right and dies out.
const pen = dust.getContext('2d');
const fade = parseFloat(getComputedStyle(bar).paddingRight);
const grains = Array.from({ length: 210 }, () => born({}, true));
let colors, wind = 0, visible = false, last = 0;

function born(grain, anywhere = false) {
  grain.x = -fade * Math.random();          // counted from the edge, which moves when the text grows
  grain.y = 0.04 + 0.92 * Math.random();    // part of the height of the bar
  grain.vx = 5 + 17 * Math.random();
  grain.vy = (Math.random() - 0.5) * 5;
  grain.size = 0.4 + 1.1 * Math.random() ** 3;
  grain.life = 1.6 + 3 * Math.random();
  grain.age = anywhere ? grain.life * Math.random() : 0;
  grain.twinkle = Math.random() * 6.3;
  grain.drift = 0;
  return grain;
}

function grow(grain, step) {
  grain.age += step;
  grain.twinkle += step * 3;
  grain.x += (grain.vx + wind) * step;
  grain.drift += grain.vy * step;
  if (grain.age > grain.life) born(grain);
}

function draw(now) {
  if (!visible) return;
  const step = last ? Math.min((now - last) / 1000, 0.05) : 0;
  last = now;
  const box = bar.getBoundingClientRect();
  pen.clearRect(0, 0, innerWidth, innerHeight);
  wind *= Math.exp(-3 * step);

  for (const grain of grains) {
    if (!reducedMotion.matches) grow(grain, step);
    const glow = Math.sin(Math.PI * grain.age / grain.life) * (0.75 + 0.25 * Math.sin(grain.twinkle));
    // Light on the bar, violet outside it, so that it is visible over white programs.
    const outside = Math.min(Math.max(1 + grain.x / fade, 0), 1);
    const dot = new Path2D();
    dot.arc(box.right + grain.x, box.top + grain.y * box.height + grain.drift, grain.size, 0, 6.3);
    for (const [color, part] of [[colors.star, 1 - outside], [colors.accent, outside]]) {
      pen.globalAlpha = Math.max(glow * part, 0);
      pen.fillStyle = color;
      pen.fill(dot);
    }
  }
  if (!reducedMotion.matches) requestAnimationFrame(draw);
}

function resize() {
  dust.width = innerWidth * devicePixelRatio;
  dust.height = innerHeight * devicePixelRatio;
  pen.setTransform(devicePixelRatio, 0, 0, devicePixelRatio, 0, 0);
  // On another screen the bar appears at once in its place.
  bar.classList.add('moving');
  fit();
  bar.getBoundingClientRect();
  bar.classList.remove('moving');
}

// --- Keyboard and mouse
text.addEventListener('input', () => {
  fit();
  wind = Math.min(wind + 23, 80);
});
bar.addEventListener('submit', event => {
  event.preventDefault();
  const actionId = consent.accept();
  if (actionId) {
    send('answer', { actionId, answer: 'once' });
    showQuestion();
    send('hide');
    return;
  }
  if (!text.value.trim()) return;
  send('command', { text: text.value });
  const sent = text.value;
  text.value = '';
  typist.done(sent);
  fit();
  send('hide');
});
addEventListener('keyup', event => { if (event.key === 'Enter') enter.release(); });
addEventListener('keydown', event => {
  if (event.key === 'Escape') send('hide');
  if (event.key === 'Enter' && !enter.press()) event.preventDefault(); // a key held since another program agrees to nothing
  // The field has its own handler, which comes first.
  if (['Tab', 'ArrowUp', 'ArrowDown'].includes(event.key)) fit();
});
addEventListener('mousedown', event => {
  if (logoButton.contains(event.target)) {
    event.preventDefault(); // the field keeps the keyboard
    return;
  }
  if (event.target === text && text.value) return; // moves the cursor to correct a typo
  event.preventDefault();
  send('hide');
});
// The unfinished text goes to the window.
logoButton.addEventListener('click', () => {
  send('window', { draft: text.value });
  text.value = '';
  typist.update();
  fit();
});
addEventListener('resize', resize);
reducedMotion.addEventListener('change', () => requestAnimationFrame(draw));

async function learn() {
  const { history, commands } = await ask('typing');
  typist.know(history, commands);
  fit();
}

receive({
  show({ held }) {
    const style = getComputedStyle(document.documentElement);
    colors = { star: style.getPropertyValue('--color-star'), accent: style.getPropertyValue('--color-accent') };
    visible = true;
    enter.open(!!held);
    consent.open();
    showQuestion();
    learn();
    last = 0;
    text.focus();
    fit();
    requestAnimationFrame(now => {
      draw(now);
      requestAnimationFrame(() => send('painted'));
    });
  },
  hidden() {
    visible = false;
    stopMoving();
  },
  question({ question }) {
    consent.set(question);
    showQuestion();
  },
});

document.fonts.load(getComputedStyle(text).font).finally(() => {
  resize();
  send('place', { y: place?.y });
  send('ready');
});
