namespace Lab4.Philosophers.Model;

public enum SimulationLogLevel
{
    Info,
    Success,
    Warning,
    Error
}

public sealed record SimulationLogEntry(TimeSpan Timestamp, string Message, SimulationLogLevel Level)
{
    public override string ToString() => $"[{Timestamp:hh\\:mm\\:ss\\.fff}] {Message}";
}
