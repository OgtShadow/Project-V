using Microsoft.Web.WebView2.Core;
using ProjectV.Client;
using ProjectV.Contracts;

namespace ProjectV.Desktop;

/// <summary>Connects the conversation with the bar, the notification, the window and the icon in the tray.</summary>
internal sealed class DesktopApp : ApplicationContext
{
    private readonly Assistant _assistant;
    private readonly Backups _backups;
    private readonly QuickBar _bar;
    private readonly NoticeWindow _notice = new();
    private readonly ChatWindow _window;
    private readonly NotifyIcon _tray = new() { Text = "V" };
    private readonly System.Windows.Forms.Timer _slow = new() { Interval = 700 }; // a quick answer needs no "working" before it
    private readonly System.Windows.Forms.Timer _screen = new() { Interval = 2000 };
    private readonly List<ChatLine> _held = []; // answers that wait: for the end of a game or of a notice that could not wait
    private readonly List<ChatLine> _answers = []; // answers shown in the corner last
    private bool _quiet; // a game or a film takes the whole screen: only questions are shown, because they expire
    private AssistantView _shown;
    private string? _corner; // notice shown now
    private bool _working; // the corner tells what V does now

    public event Action<Exception>? Failed;

    public DesktopApp(Assistant assistant, Backups backups)
    {
        (_assistant, _backups) = (assistant, backups);
        _shown = assistant.View;
        _bar = new QuickBar(assistant);
        _window = new ChatWindow(assistant, backups);

        foreach (var window in new WebWindow[] { _bar, _notice, _window })
        {
            window.Command += assistant.Send;
            window.Answered += (action, answer) =>
            {
                _notice.Dismiss();
                _ = assistant.AnswerAsync(action, answer);
            };
            window.NoticeClosed += (id, action) => _ = assistant.CloseNoticeAsync(id, action);
            window.WindowWanted += OpenWindow;
            window.UndoWanted += group => _ = assistant.UndoGroupAsync(group);
            window.StopWanted += () => _ = assistant.StopAsync();
            window.PauseWanted += pause => _ = assistant.PauseQueueAsync(pause);
            window.MoveWanted += (number, place) => _ = assistant.MoveInQueueAsync(number, place);
        }
        _notice.VisibleChanged += (_, _) => ShowNotices();

        _slow.Tick += (_, _) =>
        {
            _slow.Stop();
            if (_shown.Status == AssistantStatus.Working && !WindowInUse && !FullScreen.InUse)
            {
                _working = true;
                _notice.ShowWorking(_shown.Task, _shown.Queue);
            }
        };

        _screen.Tick += (_, _) => CheckScreen();

        _tray.Icon = TrayImage.Draw(_shown.Status);
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
                _bar.Open();
        };
        var menu = _tray.ContextMenuStrip = new ContextMenuStrip();
        menu.Items.Add("Napisz do V", null, (_, _) => _bar.Open());
        menu.Items.Add("Otwórz okno", null, (_, _) => OpenWindow());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Zakończ", null, (_, _) => ExitThread());
    }

    /// <summary>Once a day. Looks more often, because the computer may be off at any hour.</summary>
    private async void KeepBackups()
    {
        while (true)
        {
            await Task.Delay(TimeSpan.FromMinutes(5));
            if (await Task.Run(() => _backups.SaveDailyAsync(default)) is { } problem)
                Tell($"Nie udało się zrobić kopii zapasowej V: {problem}. Folder zmienisz w Ustawieniach.");
            await Task.Delay(TimeSpan.FromMinutes(25));
        }
    }

    /// <summary>Something that only this program knows. It waits for the end of a game.</summary>
    private void Tell(string text)
    {
        _held.Add(new(null, MessageKind.V, text, DateTimeOffset.Now));
        CheckScreen();
    }

    private bool WindowInUse => _window.Visible && Form.ActiveForm == _window;

    public async void Start()
    {
        try
        {
            var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ProjectV", "web");
            var browser = await CoreWebView2Environment.CreateAsync(null, data);
            browser.BrowserProcessExited += (_, e) =>
            {
                if (e.BrowserProcessExitKind == CoreWebView2BrowserProcessExitKind.Failed)
                    Failed?.Invoke(new InvalidOperationException("przeglądarka, która je rysuje, przestała działać. Uruchom V ponownie."));
            };
            await Task.WhenAll(_bar.LoadAsync(browser), _notice.LoadAsync(browser), _window.LoadAsync(browser));

            var ui = SynchronizationContext.Current!;
            _assistant.Changed += view => ui.Post(_ => Show(view), null);
            _assistant.Start();
            Signals.Listen(ui, () => OpenWindow(), ExitThread);
            _screen.Start();
            _tray.Visible = true;
            KeepBackups();
            if (!_bar.RegisterShortcut())
                _notice.ShowAnswer("Skrót Win + Alt + V jest zajęty przez inny program. Pasek otwiera ikona V przy zegarze.");
        }
        catch (Exception ex)
        {
            Failed?.Invoke(ex);
        }
    }

    private void Show(AssistantView view)
    {
        var before = _shown;
        _shown = view;
        if (view.Status != before.Status)
            ShowStatus(view.Status);

        _window.Draw(view);
        _bar.SetQuestion(view.Question);

        if (view.Status != AssistantStatus.Working)
        {
            _slow.Stop();
            _working = false;
        }
        else if (before.Status != AssistantStatus.Working)
        {
            _slow.Start();
        }
        else if (_working && _notice.Visible && (view.Task != before.Task || view.Queue != before.Queue))
        {
            _notice.ShowWorking(view.Task, view.Queue);
        }

        // A question that was answered in the window or has expired must not stay in the corner.
        if (before.Question is not null && view.Question is null)
            _notice.Dismiss();
        if (!WindowInUse)
        {
            if (view.Question is { } question)
            {
                if (question.ActionId != before.Question?.ActionId)
                    _notice.ShowQuestion(question);
            }
            else if (view.Answer is { } answer && answer != before.Answer)
            {
                _working = false; // V may still do something else, but this is what the user waits for
                // Asked now and not by the timer, because a game may have just started.
                if (FullScreen.InUse)
                    _held.Add(answer);
                else
                    ShowAnswers([answer]);
            }
        }

        if (_corner is not null && view.Notices.All(n => n.Id != _corner))
        {
            _corner = null;
            _notice.Dismiss();
        }
        ShowNotices();
    }

    private void CheckScreen()
    {
        var quiet = FullScreen.InUse;
        if (quiet != _quiet)
            _window.SetQuiet(_quiet = quiet);
        if (_shown.Status == AssistantStatus.Asking)
            return;
        if (_held.Count > 0 && !quiet && !_notice.Visible)
        {
            ShowAnswers([.. _held]);
            _held.Clear();
        }
        else
        {
            ShowNotices();
        }
    }

    private void ShowAnswers(IReadOnlyList<ChatLine> answers)
    {
        _answers.Clear();
        _answers.AddRange(answers);
        _notice.ShowAnswer(string.Join("\n\n", answers.Select(a => a.Text)), answers.Count == 1 ? answers[0].Group : null);
    }

    /// <summary>Notices wait until the corner is free, because an answer and a question are about what the user does now.</summary>
    private void ShowNotices()
    {
        if (_shown.Status is AssistantStatus.Working or AssistantStatus.Asking)
            return;
        // One that disappears soon goes first. It takes the place of another one, which comes back later, and does not wait for the end of a game.
        var notice = _shown.Notices.FirstOrDefault(n => n.Until is not null);
        if (notice is null && !_notice.Visible && _held.Count == 0 && !FullScreen.InUse)
            notice = _shown.Notices.FirstOrDefault();
        if (notice is null || (notice.Id == _corner && _notice.Visible))
            return;
        if (_notice.ShowsAnswer)
        {
            _held.InsertRange(0, _answers);
            _answers.Clear();
        }
        _corner = notice.Id;
        _notice.ShowNotice(notice);
    }

    private void ShowStatus(AssistantStatus status)
    {
        var old = _tray.Icon;
        _tray.Icon = TrayImage.Draw(status);
        old?.Dispose();
        _tray.Text = status switch
        {
            AssistantStatus.Ready => "V: gotowy",
            AssistantStatus.Working => "V: pracuje",
            AssistantStatus.Asking => "V: czeka na Twoją odpowiedź",
            AssistantStatus.NoModel => "V: brak modelu",
            _ => "V: brak połączenia z rdzeniem",
        };
    }

    private void OpenWindow(string? draft = null)
    {
        _bar.Dismiss();
        _notice.Dismiss();
        _held.Clear(); // the conversation has them
        _window.Open(draft);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _tray.Visible = false; // otherwise the icon stays until the mouse goes over it
            _tray.Dispose();
            _slow.Dispose();
            _screen.Dispose();
            _bar.Dispose();
            _notice.Dispose();
            _window.Dispose();
        }
        base.Dispose(disposing);
    }
}
