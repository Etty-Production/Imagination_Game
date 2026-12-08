namespace Lab4.Philosophers.Model;

/// <summary>
/// Логика разрешения конфликта за вилки.
/// </summary>
public enum ConflictStrategy
{
    /// <summary>Каждый сначала берёт левую вилку, затем правую. Возможен тупик.</summary>
    Classic,

    /// <summary>Вилки захватываются в порядке возрастания номера. Тупик невозможен.</summary>
    Ordered,

    /// <summary>Семафор-«официант» допускает к столу не более N−1 философов.</summary>
    Waiter,

    /// <summary>Захват с тайм-аутом, освобождением захваченного и случайной паузой.</summary>
    TimeoutBackoff
}
