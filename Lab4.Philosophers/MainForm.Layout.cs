using Lab4.Philosophers.Model;
using Lab4.Philosophers.Ui;

namespace Lab4.Philosophers;

public sealed partial class MainForm
{
    private NumericUpDown _countInput = null!;
    private ComboBox _strategyInput = null!;
    private NumericUpDown _thinkMinInput = null!;
    private NumericUpDown _thinkMaxInput = null!;
    private NumericUpDown _eatMinInput = null!;
    private NumericUpDown _eatMaxInput = null!;
    private NumericUpDown _timeoutInput = null!;
    private CheckBox _syncStartInput = null!;
    private Button _startButton = null!;
    private Button _stopButton = null!;
    private Label _strategyHint = null!;
    private Label _statusDot = null!;
    private Label _statusTitle = null!;
    private Label _statusDetail = null!;
    private CardPanel _statusCard = null!;
    private TableLayoutPanel _statusLayout = null!;
    private DiningTableControl _tableControl = null!;
    private LogListBox _logList = null!;
    private BufferedDataGridView _statsGrid = null!;
    private MetricCard _mealsCard = null!;
    private MetricCard _throughputCard = null!;
    private MetricCard _activeCard = null!;
    private MetricCard _blockedCard = null!;
    private MetricCard _successCard = null!;
    private MetricCard _deadlockCard = null!;
    private ToolTip _toolTip = null!;

    private void BuildUi()
    {
        _toolTip = new ToolTip
        {
            AutoPopDelay = 12_000,
            InitialDelay = 350,
            ReshowDelay = 100,
            ShowAlways = true
        };

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = UiTheme.Background,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.Controls.Add(BuildHeader(), 0, 0);

        var body = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = UiTheme.Background,
            Padding = new Padding(16, 14, 16, 16)
        };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 322));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        body.Controls.Add(BuildSettingsCard(), 0, 0);
        body.Controls.Add(BuildRightPanel(), 1, 0);

        root.Controls.Add(body, 0, 1);
        Controls.Add(root);
    }

    private Control BuildHeader()
    {
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = UiTheme.Header,
            Padding = new Padding(24, 0, 20, 0),
            Margin = Padding.Empty
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));

        var titles = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.Header,
            Margin = Padding.Empty
        };

        var accent = new Panel
        {
            BackColor = UiTheme.Accent,
            Location = new Point(0, 17),
            Size = new Size(4, 40),
            Anchor = AnchorStyles.Top | AnchorStyles.Left
        };

        var title = new Label
        {
            Text = "Обедающие философы",
            AutoSize = true,
            Font = UiTheme.Title,
            ForeColor = Color.White,
            BackColor = UiTheme.Header,
            Location = new Point(14, 10)
        };

        var subtitle = new Label
        {
            Text = "Модель взаимного исключения и синхронизации потоков · вариант 1",
            AutoSize = true,
            Font = UiTheme.Subtitle,
            ForeColor = UiTheme.HeaderMuted,
            BackColor = UiTheme.Header,
            Location = new Point(16, 44)
        };

        titles.Controls.Add(accent);
        titles.Controls.Add(title);
        titles.Controls.Add(subtitle);

        var right = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = UiTheme.Header,
            Padding = new Padding(0, 23, 0, 0),
            Margin = Padding.Empty
        };

        var helpButton = new Button
        {
            Text = "Справка",
            Size = new Size(96, 30),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(30, 41, 59),
            ForeColor = Color.White,
            Font = UiTheme.BodySmall,
            Cursor = Cursors.Hand,
            Margin = new Padding(14, 0, 0, 0),
            TabStop = false
        };
        helpButton.FlatAppearance.BorderColor = Color.FromArgb(51, 65, 85);
        helpButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(51, 65, 85);
        helpButton.Click += (_, _) => ShowHelp();

        var version = new Label
        {
            Text = "WinForms · .NET 10",
            AutoSize = true,
            Font = UiTheme.BodySmall,
            ForeColor = UiTheme.HeaderMuted,
            BackColor = UiTheme.Header,
            Margin = new Padding(0, 7, 0, 0)
        };

        right.Controls.Add(helpButton);
        right.Controls.Add(version);

        header.Controls.Add(titles, 0, 0);
        header.Controls.Add(right, 1, 0);
        return header;
    }

    private Control BuildSettingsCard()
    {
        var card = new CardPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 12, 0)
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 12,
            BackColor = UiTheme.Surface,
            Padding = new Padding(16, 12, 16, 14),
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 88));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 19));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 84));

        var section = new Label
        {
            Text = "ПАРАМЕТРЫ МОДЕЛИ",
            Dock = DockStyle.Fill,
            Font = UiTheme.Section,
            ForeColor = UiTheme.Muted,
            TextAlign = ContentAlignment.BottomLeft,
            Margin = Padding.Empty
        };

        _countInput = CreateNumeric(2, 12, 5, 1);
        _toolTip.SetToolTip(_countInput, "Количество конкурирующих потоков-философов (2–12).");

        _strategyInput = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = UiTheme.Body,
            FlatStyle = FlatStyle.Flat,
            IntegralHeight = false,
            MaxDropDownItems = 6,
            Margin = Padding.Empty
        };
        _strategyInput.Items.AddRange(StrategyCatalog.All.Cast<object>().ToArray());
        _strategyInput.SelectedIndex = 0;
        _toolTip.SetToolTip(_strategyInput, "Логика разрешения конфликта за вилки.");

        _strategyHint = new Label
        {
            Dock = DockStyle.Fill,
            AutoSize = false,
            Font = UiTheme.BodySmall,
            ForeColor = UiTheme.Muted,
            TextAlign = ContentAlignment.TopLeft,
            Margin = new Padding(0, 2, 0, 6)
        };

        var thinkField = CreateRangeField(
            "Время размышления, мс",
            out _thinkMinInput,
            out _thinkMaxInput,
            100,
            10_000,
            200,
            800,
            100);
        _toolTip.SetToolTip(_thinkMinInput, "Нижняя граница случайной длительности размышления.");
        _toolTip.SetToolTip(_thinkMaxInput, "Верхняя граница случайной длительности размышления.");

        var eatField = CreateRangeField(
            "Время приёма пищи, мс",
            out _eatMinInput,
            out _eatMaxInput,
            100,
            10_000,
            300,
            1000,
            100);
        _toolTip.SetToolTip(_eatMinInput, "Нижняя граница случайной длительности приёма пищи.");
        _toolTip.SetToolTip(_eatMaxInput, "Верхняя граница случайной длительности приёма пищи.");

        _timeoutInput = CreateNumeric(50, 30_000, 600, 100);
        _toolTip.SetToolTip(_timeoutInput, "Тайм-аут одного захвата вилки. Используется стратегией «Тайм-аут и повтор».");

        _syncStartInput = new CheckBox
        {
            Text = "Одновременный старт (все сразу голодны)",
            Dock = DockStyle.Fill,
            Checked = true,
            Font = UiTheme.Body,
            ForeColor = UiTheme.Text,
            BackColor = UiTheme.Surface,
            Margin = Padding.Empty,
            Padding = new Padding(0, 10, 0, 0)
        };
        _toolTip.SetToolTip(
            _syncStartInput,
            "Потоки стартуют одновременно и сразу пытаются захватить вилки — так наглядно воспроизводится классический тупик.");

        var buttons = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 6, 0, 6),
            Padding = Padding.Empty
        };
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
        buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));

        _startButton = CreatePrimaryButton("Запустить");
        _startButton.Margin = new Padding(0, 0, 8, 0);
        _startButton.Click += (_, _) => StartSimulation();

        _stopButton = CreateSecondaryButton("Остановить");
        _stopButton.Margin = Padding.Empty;
        _stopButton.Click += async (_, _) => await StopSimulationAsync();

        buttons.Controls.Add(_startButton, 0, 0);
        buttons.Controls.Add(_stopButton, 1, 0);

        var hotkeys = new Label
        {
            Text = "F5 — запуск · Esc — остановка",
            Dock = DockStyle.Fill,
            Font = UiTheme.BodySmall,
            ForeColor = UiTheme.Muted,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = Padding.Empty
        };

        _statusCard = new CardPanel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.SurfaceMuted,
            BorderColor = UiTheme.Border,
            Margin = new Padding(0, 2, 0, 0)
        };

        var statusLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = UiTheme.SurfaceMuted,
            Padding = new Padding(12, 8, 12, 6),
            Margin = Padding.Empty
        };        statusLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 22));
        statusLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        statusLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 21));
        statusLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _statusLayout = statusLayout;

        _statusDot = new Label
        {
            Text = "●",
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 13f, FontStyle.Regular),
            ForeColor = UiTheme.Muted,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.TopLeft,
            Margin = Padding.Empty
        };

        _statusTitle = new Label
        {
            Text = "Модель остановлена",
            Dock = DockStyle.Fill,
            Font = UiTheme.BodyBold,
            ForeColor = UiTheme.Text,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = Padding.Empty
        };

        _statusDetail = new Label
        {
            Dock = DockStyle.Fill,
            Font = UiTheme.BodySmall,
            ForeColor = UiTheme.Muted,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.TopLeft,
            AutoEllipsis = true,
            Margin = Padding.Empty
        };

        statusLayout.Controls.Add(_statusDot, 0, 0);
        statusLayout.SetRowSpan(_statusDot, 2);
        statusLayout.Controls.Add(_statusTitle, 1, 0);
        statusLayout.Controls.Add(_statusDetail, 1, 1);
        _statusCard.Controls.Add(statusLayout);

        layout.Controls.Add(section, 0, 0);
        layout.Controls.Add(CreateInputField("Число философов", _countInput), 0, 1);
        layout.Controls.Add(CreateInputField("Стратегия разрешения конфликта", _strategyInput), 0, 2);
        layout.Controls.Add(_strategyHint, 0, 3);
        layout.Controls.Add(thinkField, 0, 4);
        layout.Controls.Add(eatField, 0, 5);
        layout.Controls.Add(CreateInputField("Тайм-аут захвата, мс (для повтора)", _timeoutInput), 0, 6);
        layout.Controls.Add(_syncStartInput, 0, 7);

        var tip = new Label
        {
            Text = "Совет: «Классическая» стратегия с одновременным стартом приводит " +
                   "к тупику — это ожидаемая демонстрация проблемы. Для рабочего " +
                   "режима выберите «Упорядочивание ресурсов».",
            Dock = DockStyle.Top,
            Height = 68,
            Font = UiTheme.BodySmall,
            ForeColor = Color.FromArgb(146, 64, 14),
            BackColor = UiTheme.WarningSoft,
            Padding = new Padding(10, 8, 10, 8),
            TextAlign = ContentAlignment.TopLeft,
            Margin = new Padding(0, 14, 0, 0)
        };
        layout.Controls.Add(tip, 0, 8);

        layout.Controls.Add(buttons, 0, 9);
        layout.Controls.Add(hotkeys, 0, 10);
        layout.Controls.Add(_statusCard, 0, 11);

        card.Controls.Add(layout);

        _strategyInput.SelectedIndexChanged += (_, _) => UpdateStrategyHint();
        _countInput.ValueChanged += (_, _) =>
        {
            if (_snapshot is null)
            {
                _tableControl.PreviewPhilosopherCount = (int)_countInput.Value;
            }

            if (!_isRunningUi && _statsGrid is not null)
            {
                ResetToPreview((int)_countInput.Value);
            }
        };

        _thinkMinInput.ValueChanged += (_, _) =>
        {
            if (_thinkMinInput.Value > _thinkMaxInput.Value)
            {
                _thinkMaxInput.Value = _thinkMinInput.Value;
            }
        };
        _thinkMaxInput.ValueChanged += (_, _) =>
        {
            if (_thinkMaxInput.Value < _thinkMinInput.Value)
            {
                _thinkMinInput.Value = _thinkMaxInput.Value;
            }
        };
        _eatMinInput.ValueChanged += (_, _) =>
        {
            if (_eatMinInput.Value > _eatMaxInput.Value)
            {
                _eatMaxInput.Value = _eatMinInput.Value;
            }
        };
        _eatMaxInput.ValueChanged += (_, _) =>
        {
            if (_eatMaxInput.Value < _eatMinInput.Value)
            {
                _eatMinInput.Value = _eatMaxInput.Value;
            }
        };

        UpdateStrategyHint();
        return card;
    }

    private Control BuildRightPanel()
    {
        var right = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = UiTheme.Background,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 102));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 51));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 49));

        right.Controls.Add(BuildMetricsRow(), 0, 0);

        var tableCard = new CardPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(1),
            Margin = new Padding(0, 0, 0, 10)
        };
        _tableControl = new DiningTableControl
        {
            Dock = DockStyle.Fill,
            PreviewPhilosopherCount = (int)_countInput.Value,
            Margin = Padding.Empty
        };
        tableCard.Controls.Add(_tableControl);
        right.Controls.Add(tableCard, 0, 1);

        right.Controls.Add(BuildBottomRow(), 0, 2);
        return right;
    }

    private Control BuildMetricsRow()
    {
        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 6,
            RowCount = 1,
            BackColor = UiTheme.Background,
            Margin = new Padding(0, 0, 0, 10),
            Padding = Padding.Empty
        };

        _mealsCard = new MetricCard("Приёмов пищи", "за сеанс");
        _throughputCard = new MetricCard("Пропускная", "приёмов в минуту");
        _activeCard = new MetricCard("Активность", "активное время");
        _blockedCard = new MetricCard("Блокировка", "ожидание вилок");
        _successCard = new MetricCard("Успех / сбои", "успешно / сбои");
        _deadlockCard = new MetricCard("Тупики", "обнаружено / решено");

        var cards = new[]
        {
            _mealsCard,
            _throughputCard,
            _activeCard,
            _blockedCard,
            _successCard,
            _deadlockCard
        };

        for (var index = 0; index < cards.Length; index++)
        {
            var card = cards[index];
            card.Dock = DockStyle.Fill;
            card.Margin = new Padding(0, 0, index == cards.Length - 1 ? 0 : 8, 0);
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / cards.Length));
            row.Controls.Add(card, index, 0);
        }

        return row;
    }

    private Control BuildBottomRow()
    {
        var row = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = UiTheme.Background,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
        row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _statsGrid = CreateStatsGrid();
        var statsCard = BuildTitledCard(
            "Статистика философов",
            "время — %; ожидание — мс/приём",
            _statsGrid);
        statsCard.Margin = new Padding(0, 0, 10, 0);

        _logList = new LogListBox { Dock = DockStyle.Fill, Margin = Padding.Empty };
        var logCard = BuildTitledCard(
            "Журнал событий",
            "ключевые события модели",
            _logList);
        logCard.Margin = Padding.Empty;

        row.Controls.Add(statsCard, 0, 0);
        row.Controls.Add(logCard, 1, 0);
        return row;
    }

    private static CardPanel BuildTitledCard(string title, string subtitle, Control content)
    {
        var card = new CardPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(1)
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = UiTheme.Surface,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = UiTheme.Surface,
            Padding = new Padding(12, 0, 12, 0),
            Margin = Padding.Empty
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var titleLabel = new Label
        {
            Text = title,
            Dock = DockStyle.Fill,
            Font = UiTheme.BodyBold,
            ForeColor = UiTheme.Text,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = Padding.Empty
        };

        var subtitleLabel = new Label
        {
            Text = subtitle,
            AutoSize = true,
            Font = UiTheme.BodySmall,
            ForeColor = UiTheme.Muted,
            TextAlign = ContentAlignment.MiddleRight,
            Anchor = AnchorStyles.Right,
            Margin = new Padding(8, 0, 0, 0)
        };

        header.Controls.Add(titleLabel, 0, 0);
        header.Controls.Add(subtitleLabel, 1, 0);

        var body = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.Surface,
            Padding = new Padding(10, 0, 10, 10),
            Margin = Padding.Empty
        };
        content.Dock = DockStyle.Fill;
        body.Controls.Add(content);

        layout.Controls.Add(header, 0, 0);
        layout.Controls.Add(body, 0, 1);
        card.Controls.Add(layout);
        return card;
    }

    private static BufferedDataGridView CreateStatsGrid()
    {
        var grid = new BufferedDataGridView
        {
            Dock = DockStyle.Fill,
            BackgroundColor = UiTheme.Surface,
            BorderStyle = BorderStyle.None,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AllowUserToResizeColumns = false,
            RowHeadersVisible = false,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            ColumnHeadersHeight = 34,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            EnableHeadersVisualStyles = false,
            CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
            GridColor = UiTheme.Border,
            Font = UiTheme.BodySmall,
            Margin = Padding.Empty,
            ScrollBars = ScrollBars.Vertical
        };

        grid.RowTemplate.Height = 27;
        grid.DefaultCellStyle.BackColor = UiTheme.Surface;
        grid.DefaultCellStyle.ForeColor = UiTheme.Text;
        grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(241, 245, 249);
        grid.DefaultCellStyle.SelectionForeColor = UiTheme.Text;
        grid.DefaultCellStyle.Padding = new Padding(3, 0, 3, 0);
        grid.ColumnHeadersDefaultCellStyle.BackColor = UiTheme.SurfaceMuted;
        grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(71, 85, 105);
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = UiTheme.SurfaceMuted;
        grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.FromArgb(71, 85, 105);
        grid.ColumnHeadersDefaultCellStyle.Font = UiTheme.SmallBold;
        grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(3, 0, 3, 0);

        AddColumn(grid, "philosopher", "Философ", 50);
        AddColumn(grid, "state", "Состояние", 78);
        AddColumn(grid, "forks", "Вилки", 46);
        AddColumn(grid, "meals", "Приёмов", 52);
        AddColumn(grid, "active", "Активно", 58);
        AddColumn(grid, "blocked", "Блокировка", 74);
        AddColumn(grid, "wait", "Ожидание", 68);
        AddColumn(grid, "failures", "Сбои", 44);
        AddColumn(grid, "timeouts", "Тайм-ауты", 62);

        return grid;
    }

    private static void AddColumn(DataGridView grid, string name, string header, int fillWeight)
    {
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = name,
            HeaderText = header,
            FillWeight = fillWeight,
            MinimumWidth = 44,
            SortMode = DataGridViewColumnSortMode.NotSortable,
            ReadOnly = true,
            DefaultCellStyle = { Alignment = DataGridViewContentAlignment.MiddleLeft }
        });
    }

    private static NumericUpDown CreateNumeric(
        decimal minimum,
        decimal maximum,
        decimal value,
        decimal increment)
    {
        return new NumericUpDown
        {
            Minimum = minimum,
            Maximum = maximum,
            Value = value,
            Increment = increment,
            DecimalPlaces = 0,
            ThousandsSeparator = false,
            BorderStyle = BorderStyle.FixedSingle,
            Font = UiTheme.Body,
            TextAlign = HorizontalAlignment.Right,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty
        };
    }

    private static Control CreateInputField(string caption, Control input)
    {
        var field = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 6),
            Padding = Padding.Empty
        };
        field.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        field.RowStyles.Add(new RowStyle(SizeType.Absolute, 17));
        field.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var label = new Label
        {
            Text = caption,
            Dock = DockStyle.Fill,
            Font = UiTheme.BodySmall,
            ForeColor = UiTheme.Muted,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = Padding.Empty
        };

        input.Dock = DockStyle.Fill;
        input.Margin = new Padding(0, 0, 0, 4);
        field.Controls.Add(label, 0, 0);
        field.Controls.Add(input, 0, 1);
        return field;
    }

    private static Control CreateRangeField(
        string caption,
        out NumericUpDown minimumInput,
        out NumericUpDown maximumInput,
        decimal minimum,
        decimal maximum,
        decimal initialMinimum,
        decimal initialMaximum,
        decimal increment)
    {
        minimumInput = CreateNumeric(minimum, maximum, initialMinimum, increment);
        maximumInput = CreateNumeric(minimum, maximum, initialMaximum, increment);

        var field = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 6),
            Padding = Padding.Empty
        };
        field.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        field.RowStyles.Add(new RowStyle(SizeType.Absolute, 17));
        field.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var label = new Label
        {
            Text = caption,
            Dock = DockStyle.Fill,
            Font = UiTheme.BodySmall,
            ForeColor = UiTheme.Muted,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = Padding.Empty
        };

        var range = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        range.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        range.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        range.Controls.Add(CreateRangePart("мин", minimumInput, new Padding(0, 0, 6, 4)), 0, 0);
        range.Controls.Add(CreateRangePart("макс", maximumInput, new Padding(0, 0, 0, 4)), 1, 0);

        field.Controls.Add(label, 0, 0);
        field.Controls.Add(range, 0, 1);
        return field;
    }

    private static Control CreateRangePart(string caption, NumericUpDown input, Padding margin)
    {
        var part = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = margin,
            Padding = Padding.Empty
        };
        part.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        part.RowStyles.Add(new RowStyle(SizeType.Absolute, 13));
        part.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var label = new Label
        {
            Text = caption,
            Dock = DockStyle.Fill,
            Font = new Font("Segoe UI", 7.25f),
            ForeColor = UiTheme.Muted,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = Padding.Empty
        };

        input.Margin = Padding.Empty;
        part.Controls.Add(label, 0, 0);
        part.Controls.Add(input, 0, 1);
        return part;
    }

    private static Button CreatePrimaryButton(string text)
    {
        var button = new Button
        {
            Text = text,
            Dock = DockStyle.Fill,
            FlatStyle = FlatStyle.Flat,
            BackColor = UiTheme.AccentDark,
            ForeColor = Color.White,
            Font = UiTheme.Button,
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(17, 94, 89);
        button.FlatAppearance.MouseDownBackColor = Color.FromArgb(13, 78, 74);
        return button;
    }

    private static Button CreateSecondaryButton(string text)
    {
        var button = new Button
        {
            Text = text,
            Dock = DockStyle.Fill,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.White,
            ForeColor = UiTheme.DangerDark,
            Font = UiTheme.Button,
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false
        };
        button.FlatAppearance.BorderColor = Color.FromArgb(252, 165, 165);
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.MouseOverBackColor = UiTheme.DangerSoft;
        button.FlatAppearance.MouseDownBackColor = Color.FromArgb(254, 226, 226);
        return button;
    }
}
