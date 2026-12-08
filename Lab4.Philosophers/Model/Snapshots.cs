namespace Lab4.Philosophers.Model;

public sealed record PhilosopherSnapshot(
    int Index,
    PhilosopherState State,
    long Meals,
    long FailedAttempts,
    long Timeouts,
    double ThinkingMs,
    double WaitingMs,
    double EatingMs)
{
    public double TotalMs => ThinkingMs + WaitingMs + EatingMs;

    public double ActivePercent => TotalMs > 0 ? (ThinkingMs + EatingMs) / TotalMs * 100.0 : 0;

    public double BlockedPercent => TotalMs > 0 ? WaitingMs / TotalMs * 100.0 : 0;

    public double EatingPercent => TotalMs > 0 ? EatingMs / TotalMs * 100.0 : 0;

    public double ThinkingPercent => TotalMs > 0 ? ThinkingMs / TotalMs * 100.0 : 0;

    /// <summary>Среднее время ожидания, приходящееся на один завершённый приём пищи.</summary>
    public double AverageWaitPerMealMs => Meals > 0 ? WaitingMs / Meals : WaitingMs;
}

public sealed record SimulationSnapshot(
    ConflictStrategy Strategy,
    int PhilosopherCount,
    bool IsRunning,
    bool DeadlockActive,
    int DeadlockCount,
    int ResolvedDeadlockCount,
    long TotalMeals,
    long FailedAttempts,
    long Timeouts,
    int Collisions,
    TimeSpan Elapsed,
    double ThroughputPerMinute,
    double EatingUtilizationPercent,
    double ActivePercent,
    double BlockedPercent,
    IReadOnlyList<PhilosopherSnapshot> Philosophers,
    IReadOnlyList<int> ForkOwners)
{
    public long SuccessRatioPercent
    {
        get
        {
            var requests = TotalMeals + FailedAttempts;
            return requests > 0 ? (long)Math.Round(TotalMeals * 100.0 / requests) : 0;
        }
    }
}
