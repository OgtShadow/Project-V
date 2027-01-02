using System.Runtime.InteropServices;
using System.Text.Json;
using ProjectV.Client;
using ChatQuestion = ProjectV.Contracts.ChatQuestion; // the whole namespace also has a Message, like Windows Forms

namespace ProjectV.Desktop;

/// <summary>The bar under Win + Alt + V. Only for typing: the answer comes as a notification.</summary>
internal sealed class QuickBar : WebWindow
{
    private const int HotKeyMessage = 0x0312, HotKeyId = 1;

    private readonly Assistant _assistant;
    private ChatQuestion? _question;

    public QuickBar(Assistant assistant) : base("bar.html", seeThrough: true)
    {
        _assistant = assistant;
        Text = "V: szybki pasek";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Place(Screen.PrimaryScreen!);
    }

    /// <returns>False when another program has this shortcut.</returns>
    public bool RegisterShortcut() => RegisterHotKey(Handle, HotKeyId, 0x0001 | 0x0008 | 0x4000, 'V'); // Alt, Win, no repeat

    public void Open()
    {
        Place(Screen.FromPoint(Cursor.Position)); // the screen in use
        Show();
        Activate();
        FocusPage();
        Send(new { kind = "show", held = GetAsyncKeyState(0x0D) < 0 }); // Enter
    }

    /// <summary>Enter in the empty bar agrees to this question. Null when nothing waits.</summary>
    public void SetQuestion(ChatQuestion? question)
    {
        if (question?.ActionId == _question?.ActionId)
            return;
        _question = question;
        OnReady();
    }

    protected override void OnReady() => Send(new { kind = "question", question = _question });

    protected override async Task<object?> AskedAsync(string what, JsonElement details) =>
        what == "typing" ? await _assistant.TypingAsync() : await base.AskedAsync(what, details);

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == HotKeyMessage)
        {
            if (Visible)
                Dismiss();
            else
                Open();
        }
        base.WndProc(ref m);
    }

    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        Dismiss();
    }

    /// <summary>The size depends on the scale of the screen, which is known only after the window is there.</summary>
    private void Place(Screen screen)
    {
        var area = screen.WorkingArea;
        Location = new Point(area.Left + area.Width / 8, area.Top + area.Height / 4);
        Size = new Size(area.Width * 3 / 4, Scaled(86));
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
}
