using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using ProjectV.Client;

namespace ProjectV.Desktop;

/// <summary>The sign of V in the tray. The state is visible in its shape, not only in the colour (docs/interfejs.md, part 5).</summary>
internal static class TrayImage
{
    private static readonly PointF[] Left = [new(1, 3), new(8, 3), new(13, 16), new(13, 24)];
    private static readonly PointF[] Right = [new(25, 3), new(18, 3), new(13, 16), new(13, 24)];

    // The taskbar has its own colours, so these are not the tokens of the pages.
    private static readonly Color Violet = Color.FromArgb(0xA9, 0xAE, 0xFF), Grey = Color.FromArgb(0xCD, 0xCA, 0xE0),
        Coral = Color.FromArgb(0xFF, 0x9A, 0x7F), Dark = Color.FromArgb(0x22, 0x1B, 0x3C);

    public static Icon Draw(AssistantStatus status)
    {
        using var picture = new Bitmap(32, 32);
        using (var graphics = Graphics.FromImage(picture))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.ScaleTransform(32 / 26f, 32 / 26f);
            Arm(graphics, Left, status == AssistantStatus.NoCore ? Grey : Violet, full: status is not (AssistantStatus.NoCore or AssistantStatus.NoModel));
            Arm(graphics, Right, status == AssistantStatus.NoCore ? Grey : Color.White, full: status != AssistantStatus.NoCore);

            if (status is AssistantStatus.Asking or AssistantStatus.Working)
            {
                using var dot = new SolidBrush(status == AssistantStatus.Asking ? Coral : Dark);
                graphics.FillEllipse(dot, 14, 13, 12, 12);
            }
            if (status == AssistantStatus.Working)
            {
                using var ring = new Pen(Color.White, 2.5f);
                graphics.DrawEllipse(ring, 15.75f, 14.75f, 8.5f, 8.5f);
            }
        }

        // Icon.FromHandle does not own the handle, so a copy is made and the handle is given back.
        var handle = picture.GetHicon();
        using var borrowed = Icon.FromHandle(handle);
        var icon = (Icon)borrowed.Clone();
        DestroyIcon(handle);
        return icon;
    }

    private static void Arm(Graphics graphics, PointF[] shape, Color color, bool full)
    {
        if (full)
        {
            using var brush = new SolidBrush(color);
            graphics.FillPolygon(brush, shape);
        }
        else
        {
            using var pen = new Pen(color, 1.8f) { LineJoin = LineJoin.Round };
            graphics.DrawPolygon(pen, shape);
        }
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(nint icon);
}
