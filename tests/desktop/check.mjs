// Tries the quick bar, the notification and the window on a real Windows desktop, with the real model.
//   dotnet build
//   node tests/desktop/check.mjs            needs Node 22 or newer, Ollama and an unlocked screen; takes about three minutes
// It starts its own core, node and desktop program on port 5790, with data in a temporary folder, so V of the user may work beside it.
// It presses real keys and moves the mouse, so nobody should use the computer at that time.
import { spawn, execFileSync } from 'node:child_process';
import { mkdtempSync, mkdirSync, writeFileSync, rmSync, existsSync } from 'node:fs';
import { randomBytes } from 'node:crypto';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';

const root = resolve(import.meta.dirname, '../..');
const pictures = join(root, 'artifacts', 'desktop-check');
const data = mkdtempSync(join(tmpdir(), 'projectv-desktop-'));
const core = 'http://127.0.0.1:5790', debug = 'http://127.0.0.1:9333';
const env = {
  ...process.env,
  PROJECTV_TOKEN: randomBytes(32).toString('hex'),
  PROJECTV_CORE_URL: core,
  PROJECTV_DATA: data,
  PROJECTV_MODULES: join(root, 'artifacts', 'modules'),
  WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS: '--remote-debugging-port=9333',
  WEBVIEW2_USER_DATA_FOLDER: join(data, 'web'), // the sizes of the tiles of the user stay as they are
};
// The files module must not see the real folders of the user.
mkdirSync(join(data, 'modules', 'files'), { recursive: true });
for (const name of ['Pobrane', 'OneDrive']) mkdirSync(join(data, 'trial', name), { recursive: true });
writeFileSync(join(data, 'modules', 'files', 'folders.json'), JSON.stringify({ Pobrane: join(data, 'trial', 'Pobrane'), OneDrive: join(data, 'trial', 'OneDrive') }));
const sleep = ms => new Promise(done => setTimeout(done, ms));
const results = [];
const note = (ok, what, detail = '') => {
  results.push(ok);
  console.log(`${ok === null ? '-' : ok ? 'OK ' : 'BŁĄD'} ${what}${detail === '' ? '' : ': ' + detail}`);
};

async function until(what, condition, seconds = 30) {
  for (const end = Date.now() + seconds * 1000; Date.now() < end; await sleep(50)) {
    const value = await condition().catch(() => null);
    if (value) return value;
  }
  throw new Error(`Nie doczekałem się: ${what}`);
}

// --- Windows
const native = `
$ProgressPreference = 'SilentlyContinue'
Add-Type -AssemblyName System.Windows.Forms
Add-Type @'
using System; using System.Text; using System.Runtime.InteropServices;
public static class W {
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w, out uint p);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr w);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr w, StringBuilder t, int n);
  [DllImport("user32.dll")] public static extern void keybd_event(byte k, byte s, uint f, UIntPtr e);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, int x, int y, uint d, UIntPtr e);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr w, out R r);
  public struct R { public int L, T, Ri, B; }
  // Explorer can have windows with the same title.
  public static IntPtr Find(string t) {
    var w = IntPtr.Zero;
    while ((w = FindWindowEx(IntPtr.Zero, w, null, t)) != IntPtr.Zero) {
      uint p; GetWindowThreadProcessId(w, out p);
      if (System.Diagnostics.Process.GetProcessById((int)p).ProcessName == "ProjectV.Desktop") return w;
    }
    return w;
  }
  public static string Front() { var t = new StringBuilder(300); GetWindowText(GetForegroundWindow(), t, 300); return t.ToString(); }
}
'@
[void][W]::SetProcessDPIAware()
[Console]::OutputEncoding = [Text.Encoding]::UTF8
`;
const windows = script => execFileSync('powershell', ['-NoProfile', '-EncodedCommand', Buffer.from(native + script, 'utf16le').toString('base64')],
  { encoding: 'utf8', stdio: ['ignore', 'pipe', 'inherit'] }).trim();

/** Presses Win + Alt + V and returns the time until the bar is on the screen, in milliseconds. */
const pressShortcut = () => Number(windows(`
$bar = [W]::Find('V: szybki pasek')
$clock = [Diagnostics.Stopwatch]::StartNew()
foreach ($k in 0x5B, 0x12, 0x56) { [W]::keybd_event($k, 0, 0, [UIntPtr]::Zero) }
foreach ($k in 0x56, 0x12, 0x5B) { [W]::keybd_event($k, 0, 2, [UIntPtr]::Zero) }
while (-not [W]::IsWindowVisible($bar) -and $clock.ElapsedMilliseconds -lt 3000) { [Threading.Thread]::Sleep(1) }
[int]$clock.Elapsed.TotalMilliseconds`));

/** Types only when the bar has the keyboard, so nothing goes to a program of the user. */
function typeInBar(text) {
  const answer = windows(`
$end = [DateTime]::Now.AddSeconds(2)
while ([W]::Front() -ne 'V: szybki pasek' -and [DateTime]::Now -lt $end) { [Threading.Thread]::Sleep(20) }
if ([W]::Front() -ne 'V: szybki pasek') { 'NIE' } else { [Windows.Forms.SendKeys]::SendWait('${text.replace(/[+^%~(){}[\]]/g, '{$&}')}{ENTER}'); 'TAK' }`);
  if (answer !== 'TAK') throw new Error('Pasek nie dostał klawiatury.');
}

// --- Pages, over the debugging port of WebView2
async function page(name) {
  const target = await until(`strona ${name}`, async () => (await (await fetch(`${debug}/json`)).json()).find(t => t.url.endsWith(`/${name}`)));
  const socket = new WebSocket(target.webSocketDebuggerUrl);
  await new Promise((done, fail) => { socket.onopen = done; socket.onerror = fail; });
  let last = 0;
  const waiting = new Map();
  socket.onmessage = ({ data }) => {
    const message = JSON.parse(data);
    waiting.get(message.id)?.(message);
    waiting.delete(message.id);
  };
  const call = (method, params = {}) => new Promise((done, fail) => {
    // E.g. a hidden page never gives its picture.
    const limit = setTimeout(() => fail(new Error(`strona ${name} nie odpowiada na ${method}`)), 30000);
    waiting.set(++last, message => { clearTimeout(limit); done(message); });
    socket.send(JSON.stringify({ id: last, method, params }));
  });
  const run = async expression => {
    const { result } = await call('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true });
    if (result.exceptionDetails) throw new Error(result.exceptionDetails.exception?.description ?? 'błąd strony');
    return result.result.value;
  };
  return {
    run,
    visible: () => run(`document.visibilityState === 'visible'`),
    text: () => run('document.body.innerText'),
    picture: async file => writeFileSync(join(pictures, `${file}.png`), Buffer.from((await call('Page.captureScreenshot')).result.data, 'base64')),
    close: () => socket.close(),
  };
}

const started = [];
function start(project, folder, options = {}) {
  const program = spawn(join(root, 'src', project, 'bin/Debug', folder, `${project}.exe`), { env, cwd: root, stdio: ['pipe', 'pipe', 'pipe'], ...options });
  program.log = '';
  for (const stream of [program.stdout, program.stderr]) stream.on('data', d => program.log += d);
  started.push(program);
  return program;
}
const health = async () => (await fetch(`${core}/health`)).json();

try {
  if (windows(`if (Get-Process LogonUI -ErrorAction SilentlyContinue) { 'TAK' }`) === 'TAK') throw new Error('Ekran jest zablokowany.');
  if (!existsSync(env.PROJECTV_MODULES)) throw new Error('Najpierw uruchom dotnet build.');
  mkdirSync(pictures, { recursive: true });

  start('ProjectV.Core', 'net10.0');
  await until('rdzeń', health);
  start('ProjectV.Node', 'net10.0');
  await until('węzeł', async () => (await health()).node);
  let desktop = start('ProjectV.Desktop', 'net10.0-windows');
  let [bar, notice, window] = [await page('bar.html'), await page('notice.html'), await page('window.html')];
  await sleep(1500);

  /** Sends a command from the bar and waits for the notification with the expected kind of content. */
  async function command(text, selector) {
    const before = await window.run(`document.querySelectorAll('#lines .line').length`);
    const opened = pressShortcut();
    typeInBar(text);
    await until('schowanie paska', async () => !(await bar.visible()), 3);
    await until('wiadomość w oknie', async () => await window.run(`document.querySelectorAll('#lines .line').length`) > before, 5);
    await until(`powiadomienie po „${text}”`, async () => await notice.visible() && await notice.run(`!!document.querySelector('${selector}')`), 90);
    return opened;
  }
  const closeNotice = async () => {
    await notice.run(`[...document.querySelectorAll('button')].find(b => b.textContent === 'Zamknij')?.click()`);
    await until('zamknięcie powiadomienia', async () => !(await notice.visible()), 3);
  };

  const first = await command('ile ramu jest zajęte?', '.answer:not(.muted)');
  note(first < 300, 'pasek otwiera się prawdziwym skrótem', `${first} ms`);
  note(/\d/.test(await notice.text()), 'wynik przychodzi w powiadomieniu', (await notice.text()).split('\n')[0]);
  await notice.picture('powiadomienie');
  await closeNotice();

  const times = [];
  for (let i = 0; i < 5; i++) {
    times.push(pressShortcut());
    pressClosed();
    await until('schowanie paska skrótem', async () => !(await bar.visible()), 3);
  }
  note(Math.max(...times) < 300, 'kolejne otwarcia, a ponowny skrót chowa pasek', `${times.join(', ')} ms`);

  // Only a program that the user has not opened, because it gets closed.
  const running = process => windows(`@(Get-Process ${process} -ErrorAction SilentlyContinue).Count`) !== '0';
  const program = [['notatnik', 'notepad'], ['painta', 'mspaint']].find(([, process]) => !running(process));
  if (!program) {
    note(null, 'Notatnik i Paint są otwarte, więc pominięte: otwieranie, pytanie o zgodę');
  } else {
    const [name, process] = program;
    await command(`otwórz ${name}`, '.answer:not(.muted)');
    const opened = await until(name, async () => running(process), 10).catch(() => false);
    note(!!opened, `„otwórz ${name}” działa jak w konsoli`, (await notice.text()).split('\n')[0]);
    await closeNotice();

    await command(`zamknij ${name}`, '.consent');
    const front = windows('[W]::Front()');
    note(front !== 'V: powiadomienie', 'pytanie o zgodę nie przejmuje klawiatury');
    await notice.picture('pytanie');
    // A real click on "Nie", because only it can take the focus from the other program.
    const place = JSON.parse(await notice.run(`(() => {
      const box = [...document.querySelectorAll('button')].find(b => b.textContent === 'Nie').getBoundingClientRect();
      return JSON.stringify([(box.x + box.width / 2) * devicePixelRatio, (box.y + box.height / 2) * devicePixelRatio]);
    })()`));
    const after = windows(`
$r = New-Object W+R; [void][W]::GetWindowRect([W]::Find('V: powiadomienie'), [ref]$r)
$old = [Windows.Forms.Cursor]::Position
[void][W]::SetCursorPos($r.L + ${Math.round(place[0])}, $r.T + ${Math.round(place[1])})
Start-Sleep -Milliseconds 100
[W]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero); [W]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero)
Start-Sleep -Milliseconds 200
[void][W]::SetCursorPos($old.X, $old.Y)
[W]::Front()`);
    note(after !== 'V: powiadomienie', 'kliknięcie przycisku też jej nie przejmuje');
    await until('odpowiedź po odmowie', async () => await notice.visible() && await notice.run(`!!document.querySelector('.answer:not(.muted)')`));
    note(running(process), 'po „Nie” program zostaje', (await notice.text()).split('\n')[0]);
    await closeNotice();

    // Win + Alt + V and Enter, with the real keys. An unfinished text must not go instead of the consent.
    await bar.run(`document.getElementById('text').value = 'niedokończone'`);
    await command(`zamknij ${name}`, '.consent');
    note(/Zamknięcie programu/.test(await notice.text()), 'pytanie jest po polsku, bez nazw narzędzi');
    await sleep(600);
    pressShortcut();
    await until('pytanie w pasku', () => bar.run(`document.querySelector('#bar.asking') && document.getElementById('text').placeholder`), 3);
    await bar.picture('pasek-pytanie');
    typeInBar('');
    const closed = await until('zamknięcie programu', async () => !running(process), 20).catch(() => false);
    note(!!closed, 'Win + Alt + V i Enter dają zgodę, a program się zamyka');
    await until('odpowiedź po zgodzie', async () => await notice.visible() && await notice.run(`!!document.querySelector('.answer:not(.muted)')`));
    await closeNotice();
  }

  // The command goes on when the bar is hidden at once, and the logo opens the window with the same conversation.
  pressShortcut();
  await until('pasek', bar.visible, 3);
  await bar.run(`(() => { const t = document.getElementById('text'); t.value = 'otwórz Spotify'; t.dispatchEvent(new Event('input')); })()`);
  await sleep(1200);
  await bar.picture('pasek');
  await bar.run(`document.getElementById('logo').click()`);
  await until('okno', window.visible, 3);
  note(!(await bar.visible()), 'logo otwiera okno i chowa pasek', `${await window.run(`document.querySelectorAll('#lines .line').length`)} wiadomości`);
  await sleep(300);
  await window.picture('okno');
  note(!/null|undefined/.test(await window.text()), 'w oknie nie ma technicznych dopisków');

  const type = value => window.run(`(() => { const t = document.getElementById('text'); t.value = ${JSON.stringify(value)}; t.dispatchEvent(new Event('input')); })()`);
  await type('/');
  await sleep(300);
  await window.picture('komendy');
  note(await window.run(`document.querySelectorAll('#commands li').length`) > 5, 'znak „/” otwiera listę komend');
  await type('/szukaj RAMU');
  const match = await until('wyniki', () => window.run(`!document.getElementById('found').hidden && document.querySelector('#found .user')?.textContent`), 3).catch(() => '');
  await window.picture('szukanie');
  note(/ramu/i.test(match), '/szukaj zawęża rozmowę podczas pisania', match);
  await type('');
  const width = await window.run(`(() => {
    const divider = document.getElementById('divider');
    for (let i = 0; i < 4; i++) divider.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowRight' }));
    return document.getElementById('side').offsetWidth;
  })()`);
  // The frame is drawn by the page, so its buttons and the size of a maximized window need a check.
  const size = () => window.run('`${innerWidth}x${innerHeight}`');
  const before = await size();
  await window.run(`document.getElementById('maximize').click()`);
  const filled = await until('maksymalizacja', () => window.run(`document.getElementById('maximize').title === 'Przywróć' && Math.abs(innerWidth - screen.availWidth) <= 2 && Math.abs(innerHeight - screen.availHeight) <= 2`), 3).catch(() => false);
  await window.picture('okno-na-calym-ekranie');
  note(!!filled, 'zmaksymalizowane okno zajmuje dokładnie ekran bez paska zadań', await window.run('`${innerWidth}x${innerHeight} z ${screen.availWidth}x${screen.availHeight}`'));
  await window.run(`document.getElementById('maximize').click()`);
  note(!!await until('przywrócenie', async () => await size() === before, 3).catch(() => false), 'drugie kliknięcie przywraca rozmiar', await size());
  await window.run(`document.getElementById('close').click()`);
  await until('schowanie okna przyciskiem', async () => !(await window.visible()), 3);
  await bar.run(`document.getElementById('logo').click()`);
  await until('okno', window.visible, 3);
  note(await size() === before, 'zamknięcie tylko chowa okno, a rozmiar zostaje');

  await window.run(`dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }))`);
  await until('schowanie okna', async () => !(await window.visible()), 3);
  note(true, 'Esc chowa okno');

  // The conversation is in the core and the sizes are on the disk, so both must survive a new start of the program.
  const count = await window.run(`document.querySelectorAll('#lines .line').length`);
  for (const p of [bar, notice, window]) p.close();
  await sleep(6000); // the browser writes the sizes to the disk after a moment
  desktop.kill();
  await sleep(3000);
  desktop = start('ProjectV.Desktop', 'net10.0-windows');
  [bar, notice, window] = [await page('bar.html'), await page('notice.html'), await page('window.html')];
  const after = await until('rozmowa po ponownym uruchomieniu', async () => await window.run(`document.querySelectorAll('#lines .line').length`) >= count, 10).catch(() => false);
  note(!!after, 'rozmowa zostaje po ponownym uruchomieniu okna', `${count} wiadomości`);
  note(!(await notice.visible()), 'stara odpowiedź nie wyskakuje ponownie');
  const now = await window.run(`document.getElementById('side').offsetWidth`);
  note(now === width, 'szerokość kafelków też zostaje', `${width} i ${now} px`);

  // Steps: a command with a few of them gets its own tile.
  await bar.run(`document.getElementById('logo').click()`);
  await until('okno', window.visible, 3);
  await window.run(`(() => { const t = document.getElementById('text'); t.value = 'Sprawdź dyski, pamięć i kartę graficzną.'; t.dispatchEvent(new Event('input')); document.getElementById('form').requestSubmit(); })()`);
  const stepped = await until('kroki', () => window.run(`!document.getElementById('steps').hidden && document.getElementById('phase').textContent === 'Gotowe'`), 60).catch(() => false);
  await window.picture('kroki');
  note(!!stepped, 'kafelek pokazuje kroki zadania', await window.run(`[...document.querySelectorAll('.step')].map(s => s.innerText.replace(/\\s+/g, ' ')).join('; ')`));
  await window.run(`[...document.querySelectorAll('#steps button')].find(b => b.textContent === 'Zamknij')?.click()`);
  await window.run(`dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }))`);
  await until('schowanie okna', async () => !(await window.visible()), 3);
  if (await notice.visible()) await closeNotice();

  // Stop: a long answer ends at once.
  stopping: {
    await window.run(`(() => { const t = document.getElementById('text'); t.value = 'Opowiedz bardzo długą historię zamku, co najmniej 40 zdań.'; t.dispatchEvent(new Event('input')); document.getElementById('form').requestSubmit(); })()`);
    const busy = await until('praca', () => window.run(`document.getElementById('go').dataset.kind === 'stop'`), 5).catch(() => false);
    if (!busy) { note(false, 'nie widać przycisku „Zatrzymaj”'); break stopping; }
    await sleep(1500);
    const from = Date.now();
    await window.run(`document.activeElement.blur(); document.getElementById('go').click()`);
    const stopped = await until('przerwanie', () => window.run(`[...document.querySelectorAll('#lines .line')].at(-1).textContent.startsWith('Przerwane')`), 10).catch(() => false);
    note(!!stopped, '„Zatrzymaj” przerywa odpowiedź', `${Date.now() - from} ms`);
    if (await notice.visible()) await closeNotice();
  }

  await fetch(`${core}/tools/reminders_add`, {
    method: 'POST',
    headers: { authorization: `Bearer ${env.PROJECTV_TOKEN}`, 'content-type': 'application/json' },
    body: JSON.stringify({ text: 'próba paska', in_minutes: 1 }),
  });
  await until('przypomnienie', async () => await notice.visible() && (await notice.text()).includes('próba paska'), 100);
  await notice.picture('przypomnienie');
  await notice.run(`document.getElementById('notice').dispatchEvent(new MouseEvent('mouseleave'))`);
  await sleep(8000); // an answer of this length would be gone
  note(await notice.visible(), 'przypomnienie czeka, także po zjechaniu myszą');
  await notice.run(`[...document.querySelectorAll('button')].find(b => b.textContent === 'Zrobione').click()`);
  await until('zamknięcie przypomnienia', async () => !(await notice.visible()), 3);
  const left = await until('potwierdzenie w rdzeniu', async () =>
    (await (await fetch(`${core}/notices`, { headers: { authorization: `Bearer ${env.PROJECTV_TOKEN}` } })).json()).length === 0, 5).catch(() => false);
  note(!!left, 'przypomnienie przychodzi samo i znika po „Zrobione”');

  const memory = windows(`
$all = Get-CimInstance Win32_Process
$ids = @(${desktop.pid}); do { $n = $ids.Count; $ids += @($all | Where-Object { $ids -contains $_.ParentProcessId -and $ids -notcontains $_.ProcessId } | ForEach-Object ProcessId) } while ($ids.Count -gt $n)
[int]((Get-Process -Id $ids -ErrorAction SilentlyContinue | Measure-Object PrivateMemorySize64 -Sum).Sum / 1MB)`);
  note(null, 'pamięć programu z przeglądarką, wszystko schowane', `${memory} MB`);

  for (const p of [bar, notice, window]) p.close();
  desktop.kill();
  await sleep(6000); // longer than the time after which the core notices a lost node
  note((await health()).node, 'po nagłym końcu programu okna węzeł i moduły działają dalej');
} catch (error) {
  note(false, 'próba przerwana', error.message);
  for (const program of started) console.log(program.log.split('\n').slice(-15).join('\n'));
} finally {
  for (const program of started.reverse()) program.kill();
  await sleep(1000);
  rmSync(data, { recursive: true, force: true, maxRetries: 20, retryDelay: 200 });
}
console.log(`Obrazy stron: ${pictures}`);
process.exit(results.includes(false) ? 1 : 0);

function pressClosed() {
  windows(`
foreach ($k in 0x5B, 0x12, 0x56) { [W]::keybd_event($k, 0, 0, [UIntPtr]::Zero) }
foreach ($k in 0x56, 0x12, 0x5B) { [W]::keybd_event($k, 0, 2, [UIntPtr]::Zero) }`);
}
