using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Lab4.Philosophers.Model;

namespace Lab4.Philosophers.Ui;

/// <summary>
/// Схема круглого стола: философы, вилки, состояния и сводка модели.
/// </summary>
public sealed class DiningTableControl : Control
{
    private static readonly StringFormat CenterFormat = new()
    {
        Alignment = StringAlignment.Center,
        LineAlignment = StringAlignment.Center
    };

    private SimulationSnapshot? _snapshot;

    public DiningTableControl()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.UserPaint,
            true);

        BackColor = UiTheme.Surface;
        DoubleBuffered = true;
        MinimumSize = new Size(360, 240);
    }

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public SimulationSnapshot? Snapshot
    {
        get => _snapshot;
        set
        {
            _snapshot = value;
            Invalidate();
        }
    }

    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int PreviewPhilosopherCount { get; set; } = 5;

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        graphics.Clear(BackColor);

        var snapshot = _snapshot;
        var count = Math.Clamp(snapshot?.PhilosopherCount ?? PreviewPhilosopherCount, 2, 12);

        var legendHeight = Math.Clamp(Height * 0.105f, 26f, 38f);
        var area = new RectangleF(12, 12, Width - 24, Height - 24 - legendHeight);
        if (area.Width < 120 || area.Height < 120)
        {
            return;
        }

        var center = new PointF(area.Left + area.Width / 2f, area.Top + area.Height / 2f);
        var outerRadius = Math.Min(area.Width, area.Height) / 2f - 3f;
        var nodeRadius = Math.Clamp(outerRadius * 0.22f, 19f, 34f);
        var nodeDistance = outerRadius - nodeRadius - 1f;
        var tableRadius = Math.Max(32f, Math.Min(outerRadius * 0.45f, nodeDistance - nodeRadius - 14f));
        var forkDistance = tableRadius + (nodeDistance - nodeRadius - tableRadius) * 0.5f;

        var states = BuildStates(snapshot, count);
        var meals = snapshot?.Philosophers.Select(philosopher => philosopher.Meals).ToArray()
                    ?? new long[count];
        var forkOwners = snapshot?.ForkOwners
                         ?? Enumerable.Repeat(-1, count).ToArray();

        DrawTable(graphics, center, tableRadius);
        DrawForkLinks(graphics, center, count, states, forkOwners, nodeDistance, forkDistance);
        DrawForks(graphics, center, count, states, forkOwners, forkDistance, count > 8);
        DrawPhilosophers(graphics, center, count, states, meals, nodeDistance, nodeRadius);
        DrawCenterSummary(graphics, center, tableRadius, snapshot, count);
        DrawLegend(graphics, snapshot, count, legendHeight);
    }

    private static PhilosopherState[] BuildStates(SimulationSnapshot? snapshot, int count)
    {
        if (snapshot is null)
        {
            return Enumerable.Repeat(PhilosopherState.Stopped, count).ToArray();
        }

        return snapshot.Philosophers
            .OrderBy(philosopher => philosopher.Index)
            .Select(philosopher => philosopher.State)
            .ToArray();
    }

    private static void DrawTable(Graphics graphics, PointF center, float tableRadius)
    {
        var bounds = new RectangleF(
            center.X - tableRadius,
            center.Y - tableRadius,
            tableRadius * 2,
            tableRadius * 2);

        using (var shadow = new SolidBrush(Color.FromArgb(18, 15, 23, 42)))
        {
            graphics.FillEllipse(
                shadow,
                bounds.X + 2,
                bounds.Y + 5,
                bounds.Width,
                bounds.Height);
        }

        using (var fill = new LinearGradientBrush(
                   bounds,
                   Color.White,
                   Color.FromArgb(241, 245, 249),
                   90f))
        {
            graphics.FillEllipse(fill, bounds);
        }

        using (var border = new Pen(UiTheme.BorderStrong, 1.4f))
        {
            graphics.DrawEllipse(border, bounds);
        }

        var inner = RectangleF.Inflate(bounds, -8, -8);
        if (inner.Width > 20 && inner.Height > 20)
        {
            using var innerPen = new Pen(Color.FromArgb(226, 232, 240), 1f)
            {
                DashStyle = DashStyle.Dot
            };
            graphics.DrawEllipse(innerPen, inner);
        }
    }

    private static void DrawForkLinks(
        Graphics graphics,
        PointF center,
        int count,
        IReadOnlyList<PhilosopherState> states,
        IReadOnlyList<int> forkOwners,
        float nodeDistance,
        float forkDistance)
    {
        var step = 360f / count;

        for (var forkIndex = 0; forkIndex < count; forkIndex++)
        {
            var owner = forkOwners[forkIndex];
            if (owner < 0 || owner >= count)
            {
                continue;
            }

            var forkAngle = -90f + (forkIndex + 0.5f) * step;
            var forkPoint = Polar(center, forkDistance, forkAngle);
            var philosopherPoint = Polar(center, nodeDistance, -90f + owner * step);
            var color = UiTheme.ForState(states[owner]);

            using var pen = new Pen(Color.FromArgb(85, color), 1.4f)
            {
                DashStyle = DashStyle.Dot
            };
            graphics.DrawLine(pen, forkPoint, philosopherPoint);
        }
    }

    private static void DrawForks(
        Graphics graphics,
        PointF center,
        int count,
        IReadOnlyList<PhilosopherState> states,
        IReadOnlyList<int> forkOwners,
        float forkDistance,
        bool compact)
    {
        var step = 360f / count;
        var radius = compact ? 8f : 9.5f;

        for (var forkIndex = 0; forkIndex < count; forkIndex++)
        {
            var angle = -90f + (forkIndex + 0.5f) * step;
            var point = Polar(center, forkDistance, angle);
            var owner = forkOwners[forkIndex];
            var ownerColor = owner >= 0 && owner < count
                ? UiTheme.ForState(states[owner])
                : Color.FromArgb(148, 163, 184);

            var circle = new RectangleF(point.X - radius, point.Y - radius, radius * 2, radius * 2);

            using (var shadow = new SolidBrush(Color.FromArgb(20, 15, 23, 42)))
            {
                graphics.FillEllipse(shadow, circle.X + 1, circle.Y + 2, circle.Width, circle.Height);
            }

            using (var fill = new SolidBrush(owner >= 0 ? Color.White : UiTheme.SurfaceMuted))
            {
                graphics.FillEllipse(fill, circle);
            }

            using (var border = new Pen(ownerColor, owner >= 0 ? 1.7f : 1.1f))
            {
                graphics.DrawEllipse(border, circle);
            }

            var state = graphics.Save();
            graphics.TranslateTransform(point.X, point.Y);
            graphics.RotateTransform(angle + 90f);

            using (var pen = new Pen(ownerColor, compact ? 1.1f : 1.3f))
            {
                var scale = compact ? 0.82f : 1f;
                graphics.DrawLine(pen, 0, 4.5f * scale, 0, -1.5f * scale);
                graphics.DrawLine(pen, -3.1f * scale, -1.5f * scale, 3.1f * scale, -1.5f * scale);
                graphics.DrawLine(pen, -3.1f * scale, -1.5f * scale, -3.1f * scale, -6.4f * scale);
                graphics.DrawLine(pen, 0, -1.5f * scale, 0, -7f * scale);
                graphics.DrawLine(pen, 3.1f * scale, -1.5f * scale, 3.1f * scale, -6.4f * scale);
            }

            graphics.Restore(state);
        }
    }

    private static void DrawPhilosophers(
        Graphics graphics,
        PointF center,
        int count,
        IReadOnlyList<PhilosopherState> states,
        IReadOnlyList<long> meals,
        float nodeDistance,
        float nodeRadius)
    {
        var step = 360f / count;
        var nameFont = count > 8 || nodeRadius < 25 ? UiTheme.TableNameSmall : UiTheme.TableName;
        var mealFont = UiTheme.TableSmall;

        for (var index = 0; index < count; index++)
        {
            var angle = -90f + index * step;
            var point = Polar(center, nodeDistance, angle);
            var state = states[index];
            var color = UiTheme.ForState(state);
            var fillColor = UiTheme.FillForState(state);
            var textColor = UiTheme.TextForState(state);

            if (state == PhilosopherState.Eating)
            {
                var phase = (Environment.TickCount64 % 1400) / 1400f;
                var glowRadius = nodeRadius + 4f + phase * 7f;
                var alpha = (int)(95 * (1f - phase));
                using var glow = new Pen(Color.FromArgb(alpha, color), 2.2f);
                graphics.DrawEllipse(
                    glow,
                    point.X - glowRadius,
                    point.Y - glowRadius,
                    glowRadius * 2,
                    glowRadius * 2);
            }

            using (var shadow = new SolidBrush(Color.FromArgb(24, 15, 23, 42)))
            {
                graphics.FillEllipse(
                    shadow,
                    point.X - nodeRadius + 1.5f,
                    point.Y - nodeRadius + 3f,
                    nodeRadius * 2,
                    nodeRadius * 2);
            }

            var bounds = new RectangleF(
                point.X - nodeRadius,
                point.Y - nodeRadius,
                nodeRadius * 2,
                nodeRadius * 2);

            using (var fill = new SolidBrush(fillColor))
            {
                graphics.FillEllipse(fill, bounds);
            }

            using (var border = new Pen(color, 2.1f))
            {
                graphics.DrawEllipse(border, bounds);
            }

            var nameRect = new RectangleF(
                point.X - nodeRadius,
                point.Y - nodeRadius * 0.58f,
                nodeRadius * 2,
                nodeRadius * 1.05f);

            using (var nameBrush = new SolidBrush(textColor))
            {
                graphics.DrawString($"Ф{index + 1}", nameFont, nameBrush, nameRect, CenterFormat);
            }

            var mealRect = new RectangleF(
                point.X - nodeRadius,
                point.Y + nodeRadius * 0.30f,
                nodeRadius * 2,
                12);

            using (var mealBrush = new SolidBrush(textColor))
            {
                graphics.DrawString(meals[index].ToString(), mealFont, mealBrush, mealRect, CenterFormat);
            }
        }
    }

    private static void DrawCenterSummary(
        Graphics graphics,
        PointF center,
        float tableRadius,
        SimulationSnapshot? snapshot,
        int count)
    {
        var lines = new List<(string Text, Font Font, Color Color, float Extra)>
        {
            ($"{count} философов", UiTheme.TableCenter, UiTheme.Muted, 0)
        };

        if (snapshot is null)
        {
            lines.Add(("—", UiTheme.TableCenterValue, UiTheme.Text, 2));
            lines.Add(("Готово к запуску", UiTheme.TableCenter, UiTheme.Muted, 0));
            lines.Add(("нажмите «Запустить»", UiTheme.TableSmall, UiTheme.Muted, 0));
        }
        else
        {
            var valueFont = tableRadius < 58 ? UiTheme.TableCenterValueSmall : UiTheme.TableCenterValue;
            lines.Add((FormatElapsed(snapshot.Elapsed), valueFont, UiTheme.Text, 2));
            lines.Add(($"{snapshot.TotalMeals} приёмов", UiTheme.TableCenter, UiTheme.Muted, 0));

            if (snapshot.DeadlockActive)
            {
                lines.Add(("ТУПИК", UiTheme.SmallBold, UiTheme.Danger, 3));
            }
            else if (!snapshot.IsRunning)
            {
                lines.Add(("остановлено", UiTheme.TableSmall, UiTheme.Muted, 0));
            }
            else if (snapshot.Collisions > 0)
            {
                lines.Add(($"коллизии: {snapshot.Collisions}", UiTheme.SmallBold, UiTheme.Danger, 0));
            }
        }

        var sizes = lines
            .Select(line => graphics.MeasureString(line.Text, line.Font, int.MaxValue, CenterFormat))
            .ToArray();

        var totalHeight = sizes.Sum(size => size.Height) + lines.Sum(line => line.Extra);
        var y = center.Y - totalHeight / 2f;

        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            var height = sizes[index].Height;

            using var brush = new SolidBrush(line.Color);
            graphics.DrawString(
                line.Text,
                line.Font,
                brush,
                new RectangleF(center.X - tableRadius, y, tableRadius * 2, height),
                CenterFormat);

            y += height + line.Extra;
        }
    }

    private void DrawLegend(Graphics graphics, SimulationSnapshot? snapshot, int count, float legendHeight)
    {
        var y = Height - legendHeight + legendHeight / 2f + 2;
        var items = new[]
        {
            (PhilosopherState.Thinking, "Думает"),
            (PhilosopherState.Hungry, "Голоден"),
            (PhilosopherState.WaitingForFork, "Ждёт вилку"),
            (PhilosopherState.Eating, "Ест")
        };

        var widths = items
            .Select(item => graphics.MeasureString(item.Item2, UiTheme.Legend).Width)
            .ToArray();

        var spacing = 18f;
        var totalWidth = widths.Sum() + items.Length * spacing + items.Length * 10f;
        var x = Math.Max(14f, (Width - totalWidth) / 2f - 60f);

        for (var index = 0; index < items.Length; index++)
        {
            var color = UiTheme.ForState(items[index].Item1);
            using (var dot = new SolidBrush(color))
            {
                graphics.FillEllipse(dot, x, y - 5, 10, 10);
            }

            using (var ring = new Pen(Color.FromArgb(210, 255, 255, 255), 1f))
            {
                graphics.DrawEllipse(ring, x, y - 5, 10, 10);
            }

            using (var text = new SolidBrush(UiTheme.Muted))
            {
                graphics.DrawString(
                    items[index].Item2,
                    UiTheme.Legend,
                    text,
                    x + 15,
                    y - 9);
            }

            x += widths[index] + spacing + 10f;
        }

        var status = snapshot is null
            ? "предпросмотр"
            : $"коллизии: {snapshot.Collisions}   ·   тупиков: {snapshot.DeadlockCount}";

        var statusColor = snapshot is null
            ? UiTheme.Muted
            : snapshot.Collisions > 0 || snapshot.DeadlockActive || snapshot.DeadlockCount > 0
                ? UiTheme.Danger
                : UiTheme.Success;

        var statusSize = graphics.MeasureString(status, UiTheme.Legend).Width;
        using var statusBrush = new SolidBrush(statusColor);
        graphics.DrawString(
            status,
            UiTheme.Legend,
            statusBrush,
            Width - statusSize - 16,
            y - 9);
    }

    private static PointF Polar(PointF center, float radius, float angleDegrees)
    {
        var radians = angleDegrees * Math.PI / 180.0;
        return new PointF(
            center.X + (float)(Math.Cos(radians) * radius),
            center.Y + (float)(Math.Sin(radians) * radius));
    }

    private static string FormatElapsed(TimeSpan elapsed) =>
        elapsed.TotalHours >= 1
            ? elapsed.ToString(@"h\:mm\:ss")
            : elapsed.ToString(@"mm\:ss");
}
