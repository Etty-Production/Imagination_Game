using Lab4.Philosophers.Model;

namespace Lab4.Philosophers.Model;

public sealed record StrategyOption(
    ConflictStrategy Value,
    string Title,
    string Description,
    string Mechanism)
{
    public override string ToString() => Title;
}

public static class StrategyCatalog
{
    public static IReadOnlyList<StrategyOption> All { get; } =
    [
        new(
            ConflictStrategy.Classic,
            "Классическая (возможен тупик)",
            "Каждый философ сначала берёт левую вилку, затем правую. При синхронном старте все удерживают левые вилки и бесконечно ждут правые — возникает взаимная блокировка.",
            "Monitor (критическая секция)"),
        new(
            ConflictStrategy.Ordered,
            "Упорядочивание ресурсов",
            "Вилки захватываются в порядке возрастания номера: последний философ сначала берёт правую вилку. Циклическое ожидание невозможно, тупик исключён.",
            "Monitor + порядок захвата"),
        new(
            ConflictStrategy.Waiter,
            "Официант (семафор N−1)",
            "Семафор-«официант» пропускает к столу не более N−1 философов одновременно. Как минимум один философ всегда может получить обе вилки, тупик исключён.",
            "SemaphoreSlim + Monitor"),
        new(
            ConflictStrategy.TimeoutBackoff,
            "Тайм-аут и повтор",
            "Захват каждой вилки ограничен тайм-аутом. При неудаче философ освобождает уже захваченное, выдерживает случайную паузу и повторяет попытку. Тупик предотвращается.",
            "Monitor.TryEnter(timeout) + backoff")
    ];

    public static StrategyOption Get(ConflictStrategy strategy) =>
        All.First(option => option.Value == strategy);
}
