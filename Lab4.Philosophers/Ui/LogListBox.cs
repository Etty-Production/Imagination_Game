using Lab4.Philosophers.Model;

namespace Lab4.Philosophers.Ui;

/// <summary>Журнал событий с цветовой индикацией уровня сообщения.</summary>
public sealed class LogListBox : ListBox
{
    private const int MaxEntries = 600;
    private readonly ToolTip _toolTip = new()
    {
        AutoPopDelay = 15_000,
        InitialDelay = 500,
        ReshowDelay = 100,
        ShowAlways = true
    };

    private int _hoveredIndex = -1;

    public LogListBox()
    {
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = 21;
        BorderStyle = BorderStyle.None;
        BackColor = UiTheme.Surface;
        ForeColor = UiTheme.Text;
        Font = UiTheme.Log;        IntegralHeight = false;
        SelectionMode = SelectionMode.None;
        TabStop = false;
        HorizontalScrollbar = false;
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= Items.Count)
        {
            return;
        }

        var entry = (SimulationLogEntry)Items[e.Index];
        var bounds = e.Bounds;

        using (var background = new SolidBrush(BackColor))
        {
            e.Graphics.FillRectangle(background, bounds);
        }

        var color = entry.Level switch
        {
            SimulationLogLevel.Success => UiTheme.Success,
            SimulationLogLevel.Warning => UiTheme.Warning,
            SimulationLogLevel.Error => UiTheme.Danger,
            _ => UiTheme.Muted
        };

        using (var accent = new SolidBrush(color))
        {
            e.Graphics.FillRectangle(accent, bounds.X, bounds.Y + 4, 3, bounds.Height - 8);
        }

        var timestamp = entry.Timestamp.TotalHours >= 1
            ? entry.Timestamp.ToString(@"hh\:mm\:ss")
            : entry.Timestamp.ToString(@"mm\:ss\.fff");

        TextRenderer.DrawText(
            e.Graphics,
            timestamp,
            Font,
            new Rectangle(bounds.X + 9, bounds.Y, 62, bounds.Height),
            UiTheme.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        TextRenderer.DrawText(
            e.Graphics,
            entry.Message,
            Font,
            new Rectangle(bounds.X + 74, bounds.Y, Math.Max(0, bounds.Width - 78), bounds.Height),
            entry.Level == SimulationLogLevel.Info ? UiTheme.Text : color,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
            TextFormatFlags.NoPadding);
    }

    public void ReplaceEntries(IReadOnlyList<SimulationLogEntry> entries)
    {
        BeginUpdate();
        try
        {
            Items.Clear();
            foreach (var entry in entries)
            {
                Items.Add(entry);
            }

            Trim();
        }
        finally
        {
            EndUpdate();
        }

        ScrollToBottom();
    }

    public void Append(IReadOnlyList<SimulationLogEntry> entries, bool stickToBottom = true)
    {
        if (entries.Count == 0)
        {
            return;
        }

        BeginUpdate();
        try
        {
            foreach (var entry in entries)
            {
                Items.Add(entry);
            }

            Trim();
        }
        finally
        {
            EndUpdate();
        }

        if (stickToBottom)
        {
            ScrollToBottom();
        }
    }

    public bool IsScrolledToBottom
    {
        get
        {
            if (Items.Count == 0)
            {
                return true;
            }

            var visibleItems = Math.Max(1, ClientSize.Height / ItemHeight);
            return TopIndex >= Math.Max(0, Items.Count - visibleItems - 1);
        }
    }

    private void Trim()
    {
        while (Items.Count > MaxEntries)
        {
            Items.RemoveAt(0);
        }
    }

    private void ScrollToBottom()
    {
        if (Items.Count == 0)
        {
            return;
        }

        var visibleItems = Math.Max(1, ClientSize.Height / ItemHeight);
        TopIndex = Math.Max(0, Items.Count - visibleItems);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        var index = IndexFromPoint(e.Location);
        if (index == _hoveredIndex)
        {
            return;
        }

        _hoveredIndex = index;
        _toolTip.SetToolTip(
            this,
            index >= 0 && index < Items.Count
                ? ((SimulationLogEntry)Items[index]).Message
                : null);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hoveredIndex = -1;
        _toolTip.SetToolTip(this, null);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _toolTip.Dispose();
        }

        base.Dispose(disposing);
    }
}
