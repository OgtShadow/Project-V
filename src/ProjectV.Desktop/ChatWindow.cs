using ProjectV.Client;

namespace ProjectV.Desktop;

/// <summary>The window with the conversation. Closing only hides it. Tiles and history come in task 2.3.</summary>
internal sealed class ChatWindow : WebWindow
{
    private AssistantView? _view;

    public ChatWindow() : base("window.html", seeThrough: false)
    {
        Text = "V";
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(0x19, 0x14, 0x30); // until the page is drawn
        ClientSize = new Size(Scaled(900), Scaled(640));
        MinimumSize = new Size(Scaled(480), Scaled(360));
    }

    public void Open()
    {
        Show();
        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;
        Activate();
        FocusPage();
        Send(new { kind = "show" });
    }

    public void Draw(AssistantView view)
    {
        _view = view;
        Send(new { kind = "view", view });
    }

    protected override void OnReady()
    {
        if (_view is not null)
            Draw(_view);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Dismiss();
        }
        base.OnFormClosing(e);
    }
}
