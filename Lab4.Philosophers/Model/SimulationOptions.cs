namespace Lab4.Philosophers.Model;

/// <summary>
/// Параметры одного запуска модели.
/// </summary>
public sealed class SimulationOptions
{
    public int PhilosopherCount { get; init; } = 5;

    public ConflictStrategy Strategy { get; init; } = ConflictStrategy.Classic;

    public int ThinkMinMs { get; init; } = 200;

    public int ThinkMaxMs { get; init; } = 800;

    public int EatMinMs { get; init; } = 300;

    public int EatMaxMs { get; init; } = 1000;

    /// <summary>Тайм-аут одного захвата вилки для стратегии TimeoutBackoff.</summary>
    public int TimeoutMs { get; init; } = 600;

    /// <summary>Все потоки стартуют одновременно и сразу оказываются голодными.</summary>
    public bool SynchronizedStart { get; init; } = true;

    /// <summary>Окно детектора тупика: сколько должен просуществовать цикл ожидания, чтобы считаться тупиком.</summary>
    public int DeadlockDetectionMs { get; init; } = 2500;

    public int RetryBackoffMinMs { get; init; } = 60;

    public int RetryBackoffMaxMs { get; init; } = 220;

    public int? RandomSeed { get; init; }

    public void Validate()
    {
        if (PhilosopherCount is < 2 or > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(PhilosopherCount), "Количество философов должно быть от 2 до 12.");
        }

        ValidateRange(ThinkMinMs, ThinkMaxMs, "времени размышления");
        ValidateRange(EatMinMs, EatMaxMs, "времени приёма пищи");

        if (TimeoutMs is < 50 or > 30_000)
        {
            throw new ArgumentOutOfRangeException(nameof(TimeoutMs), "Тайм-аут должен быть от 50 до 30000 мс.");
        }

        if (RetryBackoffMinMs < 0 || RetryBackoffMaxMs < RetryBackoffMinMs)
        {
            throw new ArgumentOutOfRangeException(nameof(RetryBackoffMinMs), "Некорректный диапазон паузы перед повтором.");
        }

        if (DeadlockDetectionMs is < 500 or > 60_000)
        {
            throw new ArgumentOutOfRangeException(nameof(DeadlockDetectionMs), "Окно детектора тупика должно быть от 500 до 60000 мс.");
        }
    }

    private static void ValidateRange(int min, int max, string name)
    {
        if (min < 10 || max > 60_000)
        {
            throw new ArgumentOutOfRangeException(name, $"Диапазон {name} должен быть в пределах 10–60000 мс.");
        }

        if (min > max)
        {
            throw new ArgumentOutOfRangeException(name, $"Минимум {name} не может быть больше максимума.");
        }
    }
}
