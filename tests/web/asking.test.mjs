// The consent from the quick bar, without a browser: node --test tests/web/*.test.mjs
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { asking, describe, presses } from '../../src/ProjectV.Web/asking.js';

const question = (actionId, more = {}) => ({ actionId, title: 'Zamknięcie programu notatnik', button: 'Zamknij', canUndo: false, ...more });

function bar() {
  const [field, clock] = [{ value: '' }, { time: 0 }];
  return { field, clock, consent: asking(field, () => clock.time) };
}

test('Enter agrees to the question that waits, once', () => {
  const { clock, consent } = bar();
  consent.set(question('a'));
  clock.time = 600;
  consent.open();
  assert.equal(consent.accept(), 'a');
  assert.equal(consent.accept(), null);
});

test('A draft is not sent instead of the consent and comes back when the question is gone', () => {
  const { field, clock, consent } = bar();
  field.value = 'otwórz spo';
  consent.set(question('a'));
  clock.time = 600;
  consent.open();
  assert.equal(field.value, '');
  consent.open(); // closed with Esc and opened again
  assert.equal(consent.accept(), 'a');
  assert.equal(field.value, '');
  consent.open();
  assert.equal(field.value, 'otwórz spo');
});

test('A typed command is not a consent', () => {
  const { field, clock, consent } = bar();
  consent.set(question('a'));
  clock.time = 600;
  consent.open();
  field.value = 'pauza';
  assert.equal(consent.accept(), null);
  assert.equal(consent.question.actionId, 'a');
});

test('A question that has just come, also in place of another one, is not answered by accident', () => {
  const { clock, consent } = bar();
  consent.open();
  consent.set(question('a'));
  clock.time = 499;
  assert.equal(consent.accept(), null);
  clock.time = 1000;
  consent.set(question('b'));
  assert.equal(consent.accept(), null);
  clock.time = 1500;
  assert.equal(consent.accept(), 'b');
});

test('Enter does nothing after the question expired or was answered elsewhere', () => {
  const { field, clock, consent } = bar();
  field.value = 'szkic';
  consent.set(question('a'));
  clock.time = 600;
  consent.open();
  consent.set(null);
  assert.equal(consent.accept(), null);
  assert.equal(field.value, ''); // the draft waits for the next opening, or this Enter would send it
});

test('A held Enter counts once, and a press after the bar was hidden counts again', () => {
  const enter = presses();
  enter.open(false);
  assert.equal(enter.press(), true);
  assert.equal(enter.press(), false); // held
  enter.open(false);                  // the bar was hidden before the key went up
  assert.equal(enter.press(), true);
  enter.open(true);                   // held since another program
  assert.equal(enter.press(), false);
  enter.release();
  assert.equal(enter.press(), true);
});

test('The bar warns about what cannot be undone', () => {
  assert.equal(describe(question('a')), 'Zamknięcie programu notatnik. Tego może się nie dać cofnąć. Enter: Zamknij');
  assert.equal(describe(question('a', { title: 'Pokaz', button: null, canUndo: true })), 'Pokaz. Enter: Tak, tym razem');
  assert.match(describe(question('a', { title: 'x'.repeat(300) })), /^x{89}….* Enter: Zamknij$/);
  const narrow = describe(question('a', { title: 'Porządki w folderze Pobrane' }), text => text.length <= 60);
  assert.equal(narrow, 'Porządki w fol… Tego może się nie dać cofnąć. Enter: Zamknij');
});
