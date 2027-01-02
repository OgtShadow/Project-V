// Stars behind the tiles: almost still when V waits, faster when it works. Drawn once and moved by the graphics card, so they cost little.
import { element, reducedMotion } from './elements.js';

const idle = 0.04; // part of the speed during work
const layers = [1, 1.7].map(slower => {
  const canvas = element('canvas', { class: 'sky', 'aria-hidden': true });
  document.body.prepend(canvas);
  const style = getComputedStyle(document.documentElement);
  // The lower half repeats the upper one, so the end of the way looks like its beginning.
  const way = canvas.animate([{ transform: 'translateY(0)' }, { transform: 'translateY(-50%)' }],
    { duration: parseFloat(style.getPropertyValue('--motion-drift')) * 1000 * slower, iterations: Infinity });
  way.playbackRate = idle;
  return { canvas, way, stars: Array.from({ length: 70 }, () => [Math.random(), Math.random(), 0.5 + 1.1 * Math.random() ** 2, 0.3 + 0.55 * Math.random()]) };
});

function paint() {
  const color = getComputedStyle(document.documentElement).getPropertyValue('--color-star');
  for (const { canvas, stars } of layers) {
    canvas.width = innerWidth * devicePixelRatio;
    canvas.height = 2 * innerHeight * devicePixelRatio;
    const pen = canvas.getContext('2d');
    pen.scale(devicePixelRatio, devicePixelRatio);
    pen.fillStyle = color;
    for (const [x, y, size, glow] of stars) {
      pen.globalAlpha = glow;
      for (const half of [0, 1]) {
        pen.beginPath();
        // A whole star on both sides of the seam.
        pen.arc(x * innerWidth, size + y * (innerHeight - 2 * size) + half * innerHeight, size, 0, 6.3);
        pen.fill();
      }
    }
  }
}

const tick = 250; // ms between the small moves of the waiting sky
let working = false, quiet = false, ramp = 0, slow = 0;
function move() {
  cancelAnimationFrame(ramp);
  clearInterval(slow);
  const still = quiet || reducedMotion.matches || document.hidden;
  const goal = working ? 1 : idle;
  if (still || layers[0].way.playbackRate === goal && !working) return wait(still);
  for (const { way } of layers) way.play();
  (function step() {
    const rate = layers[0].way.playbackRate, next = Math.abs(goal - rate) < 0.01 ? goal : rate + (goal - rate) / 20;
    for (const { way } of layers) way.playbackRate = next;
    if (next !== goal) ramp = requestAnimationFrame(step);
    else if (!working) wait(false);
  })();
}

/** Less than a pixel at a time looks the same as a smooth move, but the window is drawn 4 times a second and not 60. */
function wait(still) {
  for (const { way } of layers) way.pause();
  if (!still) slow = setInterval(() => { for (const { way } of layers) way.currentTime += tick * idle; }, tick);
}

/** @param changes working: V does something now; quiet: a game takes the whole screen */
export function sky(changes) {
  const next = { working, quiet, ...changes };
  if (next.working === working && next.quiet === quiet) return;
  ({ working, quiet } = next);
  move();
}

addEventListener('resize', paint);
new MutationObserver(paint).observe(document.documentElement, { attributeFilter: ['data-theme'] });
document.addEventListener('visibilitychange', move);
reducedMotion.addEventListener('change', move);
paint();
move();
