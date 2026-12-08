namespace Lab4.Philosophers.Ui;

/// <summary>Карточка сводного показателя.</summary>
public sealed class MetricCard : CardPanel
{
    private readonly Label _caption;
    private readonly Label _value;
    private readonly Label _hint;
    private readonly Color _defaultBorder = UiTheme.Border;

    public MetricCard(string caption, string hint)
    {
        Padding = new Padding(14, 9, 14, 7);

        _caption = new Label
        {
            Text = caption,
            Dock = DockStyle.Fill,
            AutoEllipsis = true,
            Font = UiTheme.BodySmall,
            ForeColor = UiTheme.Muted,
            TextAlign = ContentAlignment.MiddleLeft
        };

        _value = new Label
        {
            Text = "—",
            Dock = DockStyle.Fill,
            Font = UiTheme.MetricValue,
            ForeColor = UiTheme.Text,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };

        _hint = new Label
        {
            Text = hint,
            Dock = DockStyle.Fill,
            AutoEllipsis = true,
            Font = UiTheme.BodySmall,
            ForeColor = UiTheme.Muted,
            TextAlign = ContentAlignment.MiddleLeft
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 17));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 17));
        layout.Controls.Add(_caption, 0, 0);
        layout.Controls.Add(_value, 0, 1);
        layout.Controls.Add(_hint, 0, 2);

        Controls.Add(layout);
        MinimumSize = new Size(110, 86);
    }

    public void SetValue(string value, string? hint = null, Color? valueColor = null, bool compact = false)
    {
        _value.Text = value;
        _value.ForeColor = valueColor ?? UiTheme.Text;
        _value.Font = compact ? UiTheme.MetricValueSmall : UiTheme.MetricValue;

        if (hint is not null)
        {
            _hint.Text = hint;
        }
    }

    public void SetHighlighted(bool highlighted)
    {
        BorderColor = highlighted ? UiTheme.Danger : _defaultBorder;
        _caption.ForeColor = highlighted ? UiTheme.DangerDark : UiTheme.Muted;
    }
}
