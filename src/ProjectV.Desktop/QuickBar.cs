using System.Runtime.InteropServices;

namespace ProjectV.Desktop;

/// <summary>The bar under Win + Alt + V. Only for typing: the answer comes as a notification.</summary>
internal sealed class QuickBar : WebWindow
{
    private const int HotKeyMessage = 0x0312, HotKeyId = 1;

    public QuickBar() : base("bar.html", seeThrough: true)
    {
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
        Send(new { kind = "show" });
    }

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
        Size = new Size(area.Width * 3 / 4, Scaled(118));
    }

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
}
