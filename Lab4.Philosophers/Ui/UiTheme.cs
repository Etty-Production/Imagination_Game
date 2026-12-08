using System.Drawing.Drawing2D;
using Lab4.Philosophers.Model;

namespace Lab4.Philosophers.Ui;

internal static class UiTheme
{
    public static readonly Color Background = Color.FromArgb(241, 245, 249);
    public static readonly Color Surface = Color.White;
    public static readonly Color SurfaceMuted = Color.FromArgb(248, 250, 252);
    public static readonly Color Border = Color.FromArgb(226, 232, 240);
    public static readonly Color BorderStrong = Color.FromArgb(203, 213, 225);
    public static readonly Color Text = Color.FromArgb(15, 23, 42);
    public static readonly Color Muted = Color.FromArgb(100, 116, 139);
    public static readonly Color Accent = Color.FromArgb(13, 148, 136);
    public static readonly Color AccentDark = Color.FromArgb(15, 118, 110);
    public static readonly Color AccentSoft = Color.FromArgb(240, 253, 250);
    public static readonly Color Danger = Color.FromArgb(220, 38, 38);
    public static readonly Color DangerDark = Color.FromArgb(185, 28, 28);
    public static readonly Color DangerSoft = Color.FromArgb(254, 242, 242);
    public static readonly Color Warning = Color.FromArgb(217, 119, 6);
    public static readonly Color WarningSoft = Color.FromArgb(255, 251, 235);
    public static readonly Color Success = Color.FromArgb(5, 150, 105);
    public static readonly Color SuccessSoft = Color.FromArgb(236, 253, 245);
    public static readonly Color Header = Color.FromArgb(15, 23, 42);
    public static readonly Color HeaderMuted = Color.FromArgb(148, 163, 184);

    public static readonly Font Body = new("Segoe UI", 9.5f);
    public static readonly Font BodySmall = new("Segoe UI", 8.5f);
    public static readonly Font BodyBold = new("Segoe UI", 9.5f, FontStyle.Bold);
    public static readonly Font SmallBold = new("Segoe UI", 8.25f, FontStyle.Bold);
    public static readonly Font Section = new("Segoe UI", 8.25f, FontStyle.Bold);
    public static readonly Font Subtitle = new("Segoe UI", 9.25f);
    public static readonly Font Heading = new("Segoe UI", 12f, FontStyle.Bold);
    public static readonly Font Title = new("Segoe UI", 17f, FontStyle.Bold);
    public static readonly Font MetricValue = new("Segoe UI", 18f, FontStyle.Bold);
    public static readonly Font MetricValueSmall = new("Segoe UI", 14.5f, FontStyle.Bold);
    public static readonly Font TableName = new("Segoe UI", 10.5f, FontStyle.Bold);
    public static readonly Font TableNameSmall = new("Segoe UI", 9.25f, FontStyle.Bold);
    public static readonly Font TableSmall = new("Segoe UI", 7.5f);
    public static readonly Font TableCenter = new("Segoe UI", 8.5f);
    public static readonly Font TableCenterValue = new("Segoe UI", 16f, FontStyle.Bold);
    public static readonly Font TableCenterValueSmall = new("Segoe UI", 13f, FontStyle.Bold);
    public static readonly Font Legend = new("Segoe UI", 8.5f);
    public static readonly Font Log = new("Consolas", 8.25f);
    public static readonly Font Button = new("Segoe UI", 10f, FontStyle.Bold);

    public static GraphicsPath RoundedRectangle(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        var diameter = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        var arc = new RectangleF(bounds.X, bounds.Y, diameter, diameter);

        path.AddArc(arc, 180, 90);
        arc.X = bounds.Right - diameter;
        path.AddArc(arc, 270, 90);
        arc.Y = bounds.Bottom - diameter;
        path.AddArc(arc, 0, 90);
        arc.X = bounds.Left;
        path.AddArc(arc, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static Color ForState(PhilosopherState state) => state switch
    {
        PhilosopherState.Thinking => Color.FromArgb(100, 116, 139),
        PhilosopherState.Hungry => Warning,
        PhilosopherState.WaitingForFork => Danger,
        PhilosopherState.Eating => Success,
        PhilosopherState.Backoff => Color.FromArgb(161, 98, 7),
        PhilosopherState.Stopped => Color.FromArgb(148, 163, 184),
        _ => Muted
    };

    public static Color FillForState(PhilosopherState state) => state switch
    {
        PhilosopherState.Thinking => Color.FromArgb(248, 250, 252),
        PhilosopherState.Hungry => WarningSoft,
        PhilosopherState.WaitingForFork => DangerSoft,
        PhilosopherState.Eating => SuccessSoft,
        PhilosopherState.Backoff => Color.FromArgb(254, 252, 232),
        PhilosopherState.Stopped => Color.FromArgb(248, 250, 252),
        _ => Surface
    };

    public static Color TextForState(PhilosopherState state) => state switch
    {
        PhilosopherState.Thinking => Color.FromArgb(51, 65, 85),
        PhilosopherState.Hungry => Color.FromArgb(146, 64, 14),
        PhilosopherState.WaitingForFork => Color.FromArgb(153, 27, 27),
        PhilosopherState.Eating => Color.FromArgb(6, 95, 70),
        PhilosopherState.Backoff => Color.FromArgb(133, 77, 14),
        PhilosopherState.Stopped => Muted,
        _ => Text
    };
}
