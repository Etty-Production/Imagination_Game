using Lab4.Philosophers.Model;
using Lab4.Philosophers.Ui;

namespace Lab4.Philosophers;

/// <summary>Встроенная справка: модель, стратегии, показатели и сценарии демонстрации.</summary>
public sealed class HelpForm : Form
{
    public HelpForm()
    {
        Text = "Справка — Обедающие философы";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(760, 640);
        MinimumSize = new Size(680, 520);
        BackColor = UiTheme.Background;
        Font = UiTheme.Body;
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = UiTheme.Background,
            Padding = new Padding(16),
            Margin = Padding.Empty
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));

        var header = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.Header,
            Margin = new Padding(0, 0, 0, 10)
        };
        header.Controls.Add(new Label
        {
            Text = "Как устроена модель",
            AutoSize = true,
            Font = UiTheme.Heading,
            ForeColor = Color.White,
            BackColor = UiTheme.Header,
            Location = new Point(18, 9)
        });
        header.Controls.Add(new Label
        {
            Text = "Обедающие философы · вариант 1 · ОСиСП, лабораторная работа №4",
            AutoSize = true,
            Font = UiTheme.BodySmall,
            ForeColor = UiTheme.HeaderMuted,
            BackColor = UiTheme.Header,
            Location = new Point(20, 36)
        });

        var contentCard = new CardPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16, 12, 8, 12),
            Margin = Padding.Empty
        };

        var text = new RichTextBox
        {
            Dock = DockStyle.Fill,
            BorderStyle = BorderStyle.None,
            ReadOnly = true,
            BackColor = UiTheme.Surface,
            ForeColor = UiTheme.Text,
            Font = UiTheme.Body,
            ScrollBars = RichTextBoxScrollBars.Vertical,
            DetectUrls = false,
            WordWrap = true,
            Margin = Padding.Empty,
            TabStop = false
        };

        BuildContent(text);
        contentCard.Controls.Add(text);

        var footer = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = UiTheme.Background,
            Margin = new Padding(0, 10, 0, 0)
        };

        var closeButton = new Button
        {
            Text = "Понятно",
            Size = new Size(116, 36),
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
            FlatStyle = FlatStyle.Flat,
            BackColor = UiTheme.AccentDark,
            ForeColor = Color.White,
            Font = UiTheme.Button,
            Cursor = Cursors.Hand,
            DialogResult = DialogResult.OK
        };
        closeButton.FlatAppearance.BorderSize = 0;
        closeButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(17, 94, 89);
        closeButton.Location = new Point(footer.Width - closeButton.Width, 8);
        footer.Resize += (_, _) =>
            closeButton.Location = new Point(footer.ClientSize.Width - closeButton.Width, 8);
        footer.Controls.Add(closeButton);

        root.Controls.Add(header, 0, 0);
        root.Controls.Add(contentCard, 0, 1);
        root.Controls.Add(footer, 0, 2);
        Controls.Add(root);

        AcceptButton = closeButton;
        CancelButton = closeButton;
    }

    private static void BuildContent(RichTextBox text)
    {
        AppendHeading(text, "Модель");
        AppendParagraph(
            text,
            "За круглым столом сидят N философов. Каждому для еды нужны две вилки — " +
            "критические ресурсы, за которые конкурируют соседи. Философ поочерёдно размышляет, " +
            "испытывает голод, пытается захватить обе вилки, ест и освобождает ресурсы.");
        AppendParagraph(
            text,
            "Философы — это реальные потоки System.Threading.Thread, а не таймеры и не имитация. " +
            "Доступ к вилке защищён критической секцией (Monitor): захват — Monitor.TryEnter, " +
            "освобождение — Monitor.Exit. В стратегии «Официант» дополнительно используется " +
            "семафор SemaphoreSlim, а одновременный старт потоков выполняет ManualResetEventSlim и барьер.");

        AppendHeading(text, "Стратегии разрешения конфликта");
        foreach (var strategy in StrategyCatalog.All)
        {
            AppendBullet(text, strategy.Title, strategy.Description + " Механизм: " + strategy.Mechanism + ".");
        }

        AppendHeading(text, "Как воспроизвести и разрешить тупик");
        AppendNumbered(text, 1, "Выберите стратегию «Классическая», включите одновременный старт и нажмите «Запустить».");
        AppendNumbered(text, 2, "Все потоки одновременно возьмут левые вилки и будут бесконечно ждать правые. Через 2,5 с устойчивого цикла детектор, анализирующий граф ожидания вилок, зафиксирует тупик: карточка «Тупики» и строка состояния станут красными.");
        AppendNumbered(text, 3, "Нажмите «Остановить», выберите «Упорядочивание ресурсов», «Официант» или «Тайм-аут и повтор» и запустите снова — модель продолжит работу без взаимной блокировки.");
        AppendParagraph(
            text,
            "Для стратегии «Тайм-аут и повтор» тайм-аут задаётся отдельным полем. " +
            "После неудачного захвата философ освобождает уже удержанное, выдерживает случайную паузу " +
            "и повторяет попытку, поэтому тупик автоматически разрешается.");

        AppendHeading(text, "Показатели");
        AppendBullet(text, "На схеме", "цвет круга показывает состояние философа, цвет иконки вилки — её владельца. Число внутри круга — количество завершённых приёмов пищи.");
        AppendBullet(text, "Статистика философа", "доля активного времени (размышления + еда), доля блокировки (голод, ожидание вилки, пауза повтора), среднее ожидание на приём, сбои захвата и тайм-ауты.");
        AppendBullet(text, "Сводные карточки", "приёмы пищи, пропускная способность (приёмов в минуту), активность, блокировка, доля успешных обращений, количество обнаруженных и разрешённых тупиков.");
        AppendBullet(text, "Корректность", "счётчик коллизий проверяет, что поток начинает есть, только удерживая обе свои вилки. В корректной реализации он всегда равен нулю.");

        AppendHeading(text, "Что сравнивать в экспериментах");
        AppendParagraph(
            text,
            "Меняйте число философов, диапазоны размышления и еды, тайм-аут и стратегию. " +
            "Классическая стратегия при синхронном старте демонстрирует полную блокировку и нулевую " +
            "пропускную способность. Упорядочивание и «официант» дают стабильную работу. " +
            "Стратегия с тайм-аутами показывает компромисс: нет тупика, но появляются сбои захвата, " +
            "паузы повтора и снижение пропускной способности.");
        AppendParagraph(
            text,
            "Приём пищи учитывается только после его завершения. При остановке модели незаконченный " +
            "приём не засчитывается, а удерживаемые вилки освобождаются в finally-блоке потока.");

        text.Select(0, 0);
        text.ScrollToCaret();
    }

    private static void AppendHeading(RichTextBox text, string value)
    {
        SelectEnd(text);
        using var font = new Font("Segoe UI", 11.5f, FontStyle.Bold);
        text.SelectionFont = font;
        text.SelectionColor = UiTheme.AccentDark;
        text.AppendText(value + "\n");
        text.SelectionColor = UiTheme.Text;
    }

    private static void AppendParagraph(RichTextBox text, string value)
    {
        SelectEnd(text);
        text.SelectionFont = UiTheme.Body;
        text.SelectionColor = Color.FromArgb(51, 65, 85);
        text.AppendText(value + "\n\n");
    }

    private static void AppendBullet(RichTextBox text, string title, string value)
    {
        SelectEnd(text);
        text.SelectionFont = UiTheme.BodyBold;
        text.SelectionColor = UiTheme.Text;
        text.AppendText("•  " + title + ". ");

        text.SelectionFont = UiTheme.Body;
        text.SelectionColor = Color.FromArgb(51, 65, 85);
        text.AppendText(value + "\n");
    }

    private static void AppendNumbered(RichTextBox text, int number, string value)
    {
        SelectEnd(text);
        text.SelectionFont = UiTheme.BodyBold;
        text.SelectionColor = UiTheme.Text;
        text.AppendText($"{number}. ");

        text.SelectionFont = UiTheme.Body;
        text.SelectionColor = Color.FromArgb(51, 65, 85);
        text.AppendText(value + "\n");
    }

    private static void SelectEnd(RichTextBox text)
    {
        text.SelectionStart = text.TextLength;
        text.SelectionLength = 0;
    }
}
