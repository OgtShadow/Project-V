// Stars behind the tiles. They always drift and twinkle a little, and clearly flow when V works.
import { element, reducedMotion } from './elements.js';

const idle = 0.1; // part of the speed during work
const faster = 0.8, slower = 2.5; // seconds in which most of the change of the speed happens, so the stars run out of speed slowly
const tick = 100; // ms between the drawings of the waiting sky: the steps are smaller than a pixel, and 60 drawings a second would cost the graphics card

const canvas = element('canvas', { class: 'sky', 'aria-hidden': true });
document.body.prepend(canvas);
const pen = canvas.getContext('2d');
const stars = Array.from({ length: 140 }, () => {
  const near = Math.random(); // the near ones are bigger and faster
  return { x: Math.random(), y: Math.random(), size: 0.5 + 1.1 * near ** 2, speed: 0.55 + 0.45 * near, glow: 0.35 + 0.5 * Math.random(), phase: 6.3 * Math.random(), rhythm: 0.6 + 1.2 * Math.random() };
});
let color, drift; // from the tokens; drift: seconds in which the nearest star crosses the window during work
let working = false, quiet = false, speed = idle, time = 0, before = null, frame = 0, timer = 0;

function draw() {
  pen.clearRect(0, 0, innerWidth, innerHeight);
  pen.fillStyle = color;
  for (const { x, y, size, glow, phase, rhythm } of stars) {
    pen.globalAlpha = glow * (0.7 + 0.3 * Math.sin(phase + rhythm * time));
    pen.beginPath();
    pen.arc(x * innerWidth, y * (innerHeight + 2 * size) - size, size, 0, 6.3);
    pen.fill();
  }
}

function step(now) {
  // After a break, e.g. a hidden window, the stars go on from their places.
  const passed = before === null ? 0 : Math.min((now - before) / 1000, 0.25);
  before = now;
  const goal = working ? 1 : idle;
  speed += (goal - speed) * (1 - Math.exp(-passed / (goal > speed ? faster : slower)));
  time += passed;
  for (const star of stars) star.y = (star.y + star.speed * speed * passed / drift) % 1;
  draw();
  const next = () => { frame = requestAnimationFrame(step); };
  if (working || speed > 1.5 * idle) next();
  else timer = setTimeout(next, tick);
}

function move() {
  cancelAnimationFrame(frame);
  clearTimeout(timer);
  before = null;
  if (!quiet && !reducedMotion.matches && !document.hidden) frame = requestAnimationFrame(step);
}

function prepare() {
  const style = getComputedStyle(document.documentElement);
  color = style.getPropertyValue('--color-star');
  drift = parseFloat(style.getPropertyValue('--motion-drift'));
  canvas.width = innerWidth * devicePixelRatio;
  canvas.height = innerHeight * devicePixelRatio;
  pen.scale(devicePixelRatio, devicePixelRatio);
  draw();
}

/** @param changes working: V does something now; quiet: a game takes the whole screen */
export function sky(changes) {
  const next = { working, quiet, ...changes };
  if (next.working === working && next.quiet === quiet) return;
  ({ working, quiet } = next);
  move();
}

addEventListener('resize', prepare);
new MutationObserver(prepare).observe(document.documentElement, { attributeFilter: ['data-theme'] });
document.addEventListener('visibilitychange', move);
reducedMotion.addEventListener('change', () => { prepare(); move(); });
prepare();
move();
