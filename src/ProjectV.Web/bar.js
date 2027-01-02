import { send, receive, ask, logo, reducedMotion } from './elements.js';
import { typing } from './typing.js';

const [bar, logoButton, text, ruler, dust] = ['bar', 'logo', 'text', 'ruler', 'dust'].map(id => document.getElementById(id));
logoButton.append(logo(28));

const typist = typing(text, () => {});

// The widest bar leaves a place for the dust on the right.
function fit() {
  const room = innerWidth - 2 * bar.offsetLeft - fade * 1.2;
  ruler.textContent = text.value + typist.rest || text.placeholder;
  const wanted = bar.offsetWidth - text.offsetWidth + ruler.offsetWidth + 8;
  bar.style.width = `${Math.min(wanted, room)}px`;
  bar.classList.toggle('full', wanted > room);
}

// --- Dust. Every grain leaves the fading edge on its own, drifts to the right and dies out.
const pen = dust.getContext('2d');
const fade = parseFloat(getComputedStyle(bar).paddingRight);
const grains = Array.from({ length: 420 }, () => born({}, true));
let colors, wind = 0, visible = false, last = 0;

function born(grain, anywhere = false) {
  grain.x = -fade * Math.random();          // counted from the edge, which moves when the text grows
  grain.y = 0.04 + 0.92 * Math.random();    // part of the height of the bar
  grain.vx = 10 + 34 * Math.random();
  grain.vy = (Math.random() - 0.5) * 9;
  grain.size = 0.5 + 1.5 * Math.random() ** 3;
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
  fit();
}

// --- Keyboard and mouse
text.addEventListener('input', () => {
  fit();
  wind = Math.min(wind + 45, 160);
});
bar.addEventListener('submit', event => {
  event.preventDefault();
  if (!text.value.trim()) return;
  send('command', { text: text.value });
  const sent = text.value;
  text.value = '';
  typist.done(sent);
  fit();
  send('hide');
});
addEventListener('keydown', event => {
  if (event.key === 'Escape') send('hide');
  // The field has its own handler, which comes first.
  if (['Tab', 'ArrowUp', 'ArrowDown'].includes(event.key)) fit();
});
addEventListener('mousedown', event => {
  if (logoButton.contains(event.target)) return;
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
  show() {
    const style = getComputedStyle(document.documentElement);
    colors = { star: style.getPropertyValue('--color-star'), accent: style.getPropertyValue('--color-accent') };
    visible = true;
    learn();
    last = 0;
    text.focus();
    fit();
    requestAnimationFrame(now => {
      draw(now);
      requestAnimationFrame(() => send('painted'));
    });
  },
  hidden() { visible = false; },
});

document.fonts.load(getComputedStyle(text).font).finally(() => {
  resize();
  send('ready');
});
