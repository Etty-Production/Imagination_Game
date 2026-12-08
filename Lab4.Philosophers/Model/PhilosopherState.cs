namespace Lab4.Philosophers.Model;

/// <summary>
/// Состояние потока-философа.
/// </summary>
public enum PhilosopherState
{
    Thinking,
    Hungry,
    WaitingForFork,
    Eating,
    Backoff,
    Stopped
}

public static class PhilosopherStateNames
{
    public static string ToRussian(this PhilosopherState state) => state switch
    {
        PhilosopherState.Thinking => "Думает",
        PhilosopherState.Hungry => "Голоден",
        PhilosopherState.WaitingForFork => "Ждёт вилку",
        PhilosopherState.Eating => "Ест",
        PhilosopherState.Backoff => "Повтор",
        PhilosopherState.Stopped => "Остановлен",
        _ => state.ToString()
    };

    /// <summary>Ожидание вилки или пауза перед повтором считаются блокировкой.</summary>
    public static bool IsBlocked(this PhilosopherState state) =>
        state is PhilosopherState.Hungry
            or PhilosopherState.WaitingForFork
            or PhilosopherState.Backoff;
}
