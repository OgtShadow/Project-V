// Moving of the quick bar, without a browser.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { dragging, leftEdge } from '../../src/ProjectV.Web/moving.js';

function logo() {
  const handle = new EventTarget(), calls = [];
  handle.setPointerCapture = () => {};
  const stop = dragging(handle, { start: from => calls.push('start', from.x), move: x => calls.push(x), end: () => calls.push('end') });
  handle.addEventListener('click', () => calls.push('click'));
  const fire = (type, data = {}) => handle.dispatchEvent(Object.assign(new Event(type), { button: 0, clientX: 0, clientY: 0, detail: 1, pointerId: 1, ...data }));
  return { calls, fire, stop };
}

test('a press without a move stays a click', () => {
  const { calls, fire } = logo();
  fire('pointerdown');
  fire('pointermove', { clientX: 2, clientY: 2 });
  fire('pointerup');
  fire('click');
  assert.deepEqual(calls, ['click']);
});

test('a drag moves and does not click, and the next press clicks again', () => {
  const { calls, fire } = logo();
  fire('pointerdown', { clientX: 10 });
  fire('pointermove', { clientX: 30 });
  fire('pointermove', { clientX: 5 });
  fire('pointerup');
  fire('lostpointercapture');
  fire('click');
  assert.deepEqual(calls, ['start', 10, 20, -5, 'end']);
  fire('pointerdown');
  fire('pointerup');
  fire('click');
  assert.equal(calls.at(-1), 'click');
});

test('the keyboard clicks also after a drag', () => {
  const { calls, fire } = logo();
  fire('pointerdown');
  fire('pointermove', { clientY: 30 });
  fire('pointerup');
  fire('click', { detail: 0 });
  assert.equal(calls.at(-1), 'click');
});

test('a bar hidden during a drag ends it once', () => {
  const { calls, fire, stop } = logo();
  stop();
  fire('pointerdown');
  fire('pointermove', { clientX: 30 });
  stop();
  fire('pointermove', { clientX: 60 });
  fire('pointerup');
  assert.deepEqual(calls, ['start', 0, 30, 'end']);
});

test('the bar stays on the screen', () => {
  assert.equal(leftEdge(null, 1600, 200, 20, 50), 220);
  assert.equal(leftEdge(0.5, 1600, 200, 20, 50), 800);
  assert.equal(leftEdge(-1, 1600, 200, 20, 50), 20);
  assert.equal(leftEdge(0.95, 1600, 200, 20, 50), 1330);
  assert.equal(leftEdge(0.95, 1600, 900, 20, 50), 630); // a longer text needs more place
});
