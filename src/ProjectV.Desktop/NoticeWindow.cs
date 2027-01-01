using System.Runtime.InteropServices;
using ProjectV.Contracts;

namespace ProjectV.Desktop;

/// <summary>A notification in the corner. It never takes the keyboard, so a key pressed in another program answers nothing.</summary>
internal sealed class NoticeWindow : WebWindow
{
    public NoticeWindow() : base("notice.html", seeThrough: true)
    {
        Text = "V: powiadomienie";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Width = Scaled(420); // the page measures its first content in this width
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var parameters = base.CreateParams;
            parameters.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE
            return parameters;
        }
    }

    // The window appears when the page has drawn the content, in OnContentSize.
    public void ShowWorking() => Send(new { kind = "working" });

    public void ShowAnswer(string text) => Send(new { kind = "answer", text });

    public void ShowQuestion(ChatQuestion question) => Send(new { kind = "question", question });

    public void ShowNotice(Notice notice) => Send(new { kind = "notice", notice });

    protected override void OnContentSize(int height)
    {
        // First the screen, because its scale decides about the size.
        var area = Screen.PrimaryScreen!.WorkingArea;
        Location = new Point(area.Right - Width, area.Bottom - Height);
        Size = new Size(Scaled(420), Math.Min(Scaled(height), area.Height - Scaled(32)));
        Location = new Point(area.Right - Width - Scaled(16), area.Bottom - Height - Scaled(16));
        if (!Visible)
            Show();
        // Other programs that are always on top may have covered it.
        SetWindowPos(Handle, -1, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); // topmost; no size, no move, no activate
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}
