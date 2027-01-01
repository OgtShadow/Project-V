// Shows how the length of the remembered conversation changes the waiting time. It helps to choose when V should summarize.
//   node tests/commands/context.mjs gemma4:12b
// Takes about a minute and keeps the model busy, so V answers later during it.
const model = process.argv[2] ?? 'gemma4:12b';
const ollama = process.env.OLLAMA_BASE_URL || 'http://localhost:11434';
const size = 32768;

const nouns = ['rachunek', 'spotkanie', 'notatka', 'zakupy', 'dentysta', 'samochód', 'raport', 'muzyka'];
const turns = count => Array.from({ length: count }, (_, i) => [
  { role: 'user', content: `Sprawa ${i}: ${nouns[i % 8]} numer ${i * 37 % 1000}, termin ${i % 28 + 1} dnia miesiąca, proszę to zapamiętać razem z poprzednimi.` },
  { role: 'assistant', content: `Zapamiętane: sprawa ${i}, ${nouns[i % 8]} numer ${i * 37 % 1000}, dzień ${i % 28 + 1}.` },
]).flat();

async function ask(messages, limit = 40) {
  const answer = await (await fetch(`${ollama}/api/chat`, {
    method: 'POST',
    body: JSON.stringify({ model, messages, stream: false, think: false, options: { num_ctx: size, num_predict: limit } }),
  })).json();
  if (answer.error) throw new Error(answer.error);
  return answer;
}
const seconds = time => `${((time ?? 0) / 1e9).toFixed(1)} s`;

await ask([{ role: 'user', content: 'cześć' }]);
for (const count of [20, 80, 160, 260]) {
  // A different beginning every time, so that nothing is left from the previous measurement.
  const messages = [{ role: 'system', content: `Próba ${Math.random()}` }, ...turns(count)];
  const first = await ask([...messages, { role: 'user', content: 'Jaki numer miała sprawa 3?' }]);
  const next = await ask([...messages, { role: 'user', content: 'Jaki numer miała sprawa 5?' }]);
  console.log(`${first.prompt_eval_count} tokenów (${Math.round(100 * first.prompt_eval_count / size)}%): czytanie od nowa ${seconds(first.prompt_eval_duration)}, `
    + `następne pytanie ${seconds(next.prompt_eval_duration)} | ${first.message.content.trim()} | ${next.message.content.trim()}`);
}
console.log('Poprawnie: 111 i 185.');
