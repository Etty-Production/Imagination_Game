using Lab4.Philosophers.Model;
using Lab4.Philosophers.Simulation;
using Lab4.Philosophers.Ui;

namespace Lab4.Philosophers;

public sealed partial class MainForm : Form
{
    private readonly System.Windows.Forms.Timer _refreshTimer;
    private DiningSimulation? _simulation;
    private SimulationSnapshot? _snapshot;
    private bool _isRunningUi;
    private bool _stopInProgress;
    private bool _closing;

    public MainForm()
    {
        Text = "Обедающие философы — лабораторная работа №4";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1380, 900);
        MinimumSize = new Size(1180, 800);
        AutoScaleMode = AutoScaleMode.Dpi;
        BackColor = UiTheme.Background;
        Font = UiTheme.Body;
        KeyPreview = true;
        DoubleBuffered = true;

        BuildUi();

        _refreshTimer = new System.Windows.Forms.Timer { Interval = 120 };
        _refreshTimer.Tick += (_, _) => RefreshUi();
        _refreshTimer.Start();

        SetRunningUi(false);
        SetIdleStatus();
        ResetStatsGrid((int)_countInput.Value);

        FormClosing += OnFormClosing;
        KeyDown += OnFormKeyDown;
    }

    private StrategyOption SelectedStrategyOption =>
        _strategyInput.SelectedItem as StrategyOption ?? StrategyCatalog.All[0];

    private void StartSimulation()
    {
        if (_simulation?.IsRunning == true || _stopInProgress)
        {
            return;
        }

        if (!TryCreateOptions(out var options, out var validationError))
        {
            MessageBox.Show(
                this,
                validationError,
                "Некорректные параметры",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        _simulation?.Dispose();
        _simulation = new DiningSimulation(options);
        _snapshot = null;

        _logList.ReplaceEntries(Array.Empty<SimulationLogEntry>());
        ResetStatsGrid(options.PhilosopherCount);
        _tableControl.PreviewPhilosopherCount = options.PhilosopherCount;
        _tableControl.Snapshot = null;
        SetRunningUi(true);

        try
        {
            _simulation.Start();
        }
        catch (Exception exception)
        {
            _simulation.Dispose();
            _simulation = null;
            _snapshot = null;
            SetRunningUi(false);
            SetIdleStatus();
            MessageBox.Show(
                this,
                $"Не удалось запустить модель:\n{exception.Message}",
                "Ошибка запуска",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        RefreshUi();
    }

    private async Task StopSimulationAsync()
    {
        if (_simulation is null || !_simulation.IsRunning || _stopInProgress)
        {
            return;
        }

        _stopInProgress = true;
        _stopButton.Enabled = false;

        try
        {
            var simulation = _simulation;
            await Task.Run(simulation.Stop);
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                this,
                $"Ошибка остановки модели:\n{exception.Message}",
                "Ошибка",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
        finally
        {
            _stopInProgress = false;
        }

        if (_closing || IsDisposed)
        {
            return;
        }

        RefreshUi();
        SetRunningUi(false);
        if (_snapshot is not null)
        {
            UpdateStatus(_snapshot);
        }
        else
        {
            SetIdleStatus();
        }
    }

    private bool TryCreateOptions(out SimulationOptions options, out string error)
    {
        options = null!;
        error = string.Empty;

        var strategy = SelectedStrategyOption.Value;
        var timeoutMs = (int)_timeoutInput.Value;

        try
        {
            var detectionMs = strategy == ConflictStrategy.TimeoutBackoff
                ? Math.Min(60_000, Math.Max(2500, timeoutMs * 2 + 1000))
                : 2500;

            options = new SimulationOptions
            {
                PhilosopherCount = (int)_countInput.Value,
                Strategy = strategy,
                ThinkMinMs = (int)_thinkMinInput.Value,
                ThinkMaxMs = (int)_thinkMaxInput.Value,
                EatMinMs = (int)_eatMinInput.Value,
                EatMaxMs = (int)_eatMaxInput.Value,
                TimeoutMs = timeoutMs,
                SynchronizedStart = _syncStartInput.Checked,
                DeadlockDetectionMs = detectionMs
            };

            options.Validate();
            return true;
        }
        catch (Exception exception)
        {
            error = exception.Message;
            return false;
        }
    }

    private void RefreshUi()
    {
        if (_simulation is null || _closing)
        {
            return;
        }

        var snapshot = _simulation.GetSnapshot();
        _snapshot = snapshot;

        _tableControl.Snapshot = snapshot;
        UpdateMetrics(snapshot);
        UpdateStatsGrid(snapshot);
        UpdateStatus(snapshot);

        var stickToBottom = _logList.IsScrolledToBottom;
        var logEntries = _simulation.DrainLog();
        _logList.Append(logEntries, stickToBottom);

        if (_isRunningUi && !snapshot.IsRunning)
        {
            SetRunningUi(false);
        }
    }

    private void UpdateMetrics(SimulationSnapshot snapshot)
    {
        _mealsCard.SetValue(
            snapshot.TotalMeals.ToString("N0"),
            "за сеанс");

        _throughputCard.SetValue(
            snapshot.ThroughputPerMinute.ToString("N1"),
            "приёмов в минуту");

        _activeCard.SetValue(
            $"{snapshot.ActivePercent:F0}%",
            "еда + размышления");

        _blockedCard.SetValue(
            $"{snapshot.BlockedPercent:F0}%",
            "ожидание вилок");

        _successCard.SetValue(
            $"{snapshot.SuccessRatioPercent}%",
            $"успешно {snapshot.TotalMeals:N0} / сбои {snapshot.FailedAttempts:N0}",
            compact: true);

        Color? deadlockColor = snapshot.DeadlockActive
            ? UiTheme.Danger
            : snapshot.DeadlockCount > 0
                ? UiTheme.Warning
                : null;

        _deadlockCard.SetValue(
            snapshot.DeadlockCount.ToString("N0"),
            $"разрешено: {snapshot.ResolvedDeadlockCount}",
            deadlockColor);
        _deadlockCard.SetHighlighted(snapshot.DeadlockActive);
    }

    private void UpdateStatsGrid(SimulationSnapshot snapshot)
    {
        var philosophers = snapshot.Philosophers
            .OrderBy(philosopher => philosopher.Index)
            .ToArray();

        if (_statsGrid.Rows.Count != philosophers.Length)
        {
            ResetStatsGrid(philosophers.Length);
        }

        for (var rowIndex = 0; rowIndex < philosophers.Length; rowIndex++)
        {
            var philosopher = philosophers[rowIndex];
            var row = _statsGrid.Rows[rowIndex];

            row.Cells["philosopher"].Value = $"Ф{philosopher.Index + 1}";

            var stateCell = row.Cells["state"];
            stateCell.Value = philosopher.State.ToRussian();
            stateCell.Style.ForeColor = UiTheme.TextForState(philosopher.State);
            stateCell.Style.BackColor = philosopher.State == PhilosopherState.Stopped
                ? UiTheme.Surface
                : UiTheme.FillForState(philosopher.State);
            stateCell.Style.Font = philosopher.State == PhilosopherState.Eating
                ? UiTheme.BodyBold
                : UiTheme.BodySmall;

            var ownedForks = snapshot.ForkOwners
                .Select((owner, index) => (Owner: owner, Index: index))
                .Where(item => item.Owner == philosopher.Index)
                .Select(item => item.Index + 1)
                .ToArray();

            row.Cells["forks"].Value = ownedForks.Length > 0
                ? string.Join(", ", ownedForks)
                : "—";

            row.Cells["meals"].Value = philosopher.Meals.ToString("N0");
            row.Cells["active"].Value = philosopher.ActivePercent.ToString("F0");
            row.Cells["blocked"].Value = philosopher.BlockedPercent.ToString("F0");
            row.Cells["wait"].Value = philosopher.Meals > 0
                ? philosopher.AverageWaitPerMealMs.ToString("N0")
                : "—";
            row.Cells["failures"].Value = philosopher.FailedAttempts.ToString("N0");
            row.Cells["timeouts"].Value = philosopher.Timeouts.ToString("N0");
        }
    }

    private void ResetStatsGrid(int count)
    {        _statsGrid.Rows.Clear();

        for (var index = 0; index < count; index++)
        {
            var rowIndex = _statsGrid.Rows.Add();
            var row = _statsGrid.Rows[rowIndex];
            row.Cells["philosopher"].Value = $"Ф{index + 1}";
            row.Cells["state"].Value = "—";
            row.Cells["forks"].Value = "—";
            row.Cells["meals"].Value = "0";
            row.Cells["active"].Value = "0";
            row.Cells["blocked"].Value = "0";
            row.Cells["wait"].Value = "0";
            row.Cells["failures"].Value = "0";
            row.Cells["timeouts"].Value = "0";
            row.Cells["state"].Style.ForeColor = UiTheme.Muted;
            row.Cells["state"].Style.BackColor = UiTheme.Surface;
        }

        _statsGrid.ClearSelection();
    }

    private void ResetToPreview(int count)
    {
        _simulation?.Dispose();
        _simulation = null;
        _snapshot = null;

        _tableControl.PreviewPhilosopherCount = count;
        _tableControl.Snapshot = null;
        ResetStatsGrid(count);
        _logList.ReplaceEntries(Array.Empty<SimulationLogEntry>());

        _mealsCard.SetValue("—");
        _throughputCard.SetValue("—");
        _activeCard.SetValue("—");
        _blockedCard.SetValue("—");
        _successCard.SetValue("—");
        _deadlockCard.SetValue("—", compact: false);
        _deadlockCard.SetHighlighted(false);

        SetIdleStatus();
    }

    private void UpdateStatus(SimulationSnapshot snapshot)
    {
        if (snapshot.DeadlockActive)
        {
            _statusDot.ForeColor = UiTheme.Danger;
            _statusTitle.ForeColor = UiTheme.DangerDark;
            _statusTitle.Text = "Обнаружен тупик";
            _statusDetail.Text =
                "Циклическое ожидание вилок. Остановите модель и выберите другую стратегию.";
            SetStatusCardColors(UiTheme.DangerSoft, Color.FromArgb(252, 165, 165));
            return;
        }

        if (snapshot.IsRunning)
        {
            _statusDot.ForeColor = UiTheme.Success;
            _statusTitle.ForeColor = UiTheme.Text;
            _statusTitle.Text = "Модель работает";
            _statusDetail.Text =
                $"{SelectedStrategyOption.Title} · {FormatElapsed(snapshot.Elapsed)}";
            SetStatusCardColors(UiTheme.SurfaceMuted, UiTheme.Border);
            return;
        }

        var hadUnresolvedDeadlock = snapshot.DeadlockCount > snapshot.ResolvedDeadlockCount;

        _statusDot.ForeColor = hadUnresolvedDeadlock ? UiTheme.Warning : UiTheme.Muted;
        _statusTitle.ForeColor = UiTheme.Text;
        _statusTitle.Text = "Модель остановлена";
        _statusDetail.Text = hadUnresolvedDeadlock
            ? $"Зафиксирован тупик. Приёмов: {snapshot.TotalMeals:N0} за {FormatElapsed(snapshot.Elapsed)}."
            : $"Приёмов: {snapshot.TotalMeals:N0} за {FormatElapsed(snapshot.Elapsed)}. Можно запустить снова.";
        SetStatusCardColors(UiTheme.SurfaceMuted, UiTheme.Border);
    }

    private void SetIdleStatus()
    {
        _statusDot.ForeColor = UiTheme.Muted;
        _statusTitle.ForeColor = UiTheme.Text;
        _statusTitle.Text = "Модель остановлена";
        _statusDetail.Text = "Задайте параметры и нажмите «Запустить».";
        SetStatusCardColors(UiTheme.SurfaceMuted, UiTheme.Border);
    }

    private void SetStatusCardColors(Color background, Color border)
    {
        _statusCard.BackColor = background;
        _statusLayout.BackColor = background;
        _statusCard.BorderColor = border;
    }

    private void SetRunningUi(bool running)
    {
        _isRunningUi = running;
        _startButton.Enabled = !running;
        _stopButton.Enabled = running;

        _countInput.Enabled = !running;
        _strategyInput.Enabled = !running;
        _thinkMinInput.Enabled = !running;
        _thinkMaxInput.Enabled = !running;
        _eatMinInput.Enabled = !running;
        _eatMaxInput.Enabled = !running;
        _syncStartInput.Enabled = !running;
        _timeoutInput.Enabled = !running &&
                               SelectedStrategyOption.Value == ConflictStrategy.TimeoutBackoff;
        _timeoutInput.BackColor = _timeoutInput.Enabled ? UiTheme.Surface : UiTheme.SurfaceMuted;
        _timeoutInput.ForeColor = _timeoutInput.Enabled ? UiTheme.Text : UiTheme.Muted;

        UpdateButtonStyles(running);
        UpdateStrategyHint();
    }

    private void UpdateButtonStyles(bool running)
    {
        if (running)
        {
            _startButton.BackColor = Color.FromArgb(203, 213, 225);
            _startButton.ForeColor = Color.White;
            _startButton.Cursor = Cursors.Default;

            _stopButton.BackColor = Color.White;
            _stopButton.ForeColor = UiTheme.DangerDark;
            _stopButton.FlatAppearance.BorderColor = Color.FromArgb(252, 165, 165);
            _stopButton.Cursor = Cursors.Hand;
        }
        else
        {
            _startButton.BackColor = UiTheme.AccentDark;
            _startButton.ForeColor = Color.White;
            _startButton.Cursor = Cursors.Hand;

            _stopButton.BackColor = UiTheme.SurfaceMuted;
            _stopButton.ForeColor = Color.FromArgb(203, 213, 225);
            _stopButton.FlatAppearance.BorderColor = UiTheme.Border;
            _stopButton.Cursor = Cursors.Default;
        }
    }

    private void UpdateStrategyHint()
    {
        var strategy = SelectedStrategyOption;
        _strategyHint.Text = $"{strategy.Description}\r\nМеханизм: {strategy.Mechanism}.";

        if (!_isRunningUi && _timeoutInput is not null)
        {
            var timeoutEnabled = strategy.Value == ConflictStrategy.TimeoutBackoff;
            _timeoutInput.Enabled = timeoutEnabled;
            _timeoutInput.BackColor = timeoutEnabled ? UiTheme.Surface : UiTheme.SurfaceMuted;
            _timeoutInput.ForeColor = timeoutEnabled ? UiTheme.Text : UiTheme.Muted;
        }
    }

    private void OnFormKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.F5 && _startButton.Enabled)
        {
            StartSimulation();
            e.Handled = true;
        }
        else if (e.KeyCode == Keys.Escape && _stopButton.Enabled)
        {
            _ = StopSimulationAsync();
            e.Handled = true;
        }
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        _closing = true;
        _refreshTimer.Stop();

        try
        {
            _simulation?.Dispose();
        }
        catch
        {
            // Форма закрывается — не препятствуем завершению приложения.
        }
    }

    private void ShowHelp()
    {
        using var help = new HelpForm();
        help.ShowDialog(this);
    }

    private static string FormatElapsed(TimeSpan elapsed)
    {
        if (elapsed.TotalHours >= 1)
        {
            return elapsed.ToString(@"h\:mm\:ss");
        }

        return elapsed.ToString(@"mm\:ss");
    }
}
