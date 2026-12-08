namespace Lab4.Philosophers.Simulation;

/// <summary>
/// Критический ресурс — вилка. Доступ защищён критической секцией (Monitor).
/// </summary>
internal sealed class Fork
{
    private int _owner = -1;

    public Fork(int index)
    {
        Index = index;
    }

    public int Index { get; }

    public object SyncRoot { get; } = new();

    public int Owner => Volatile.Read(ref _owner);

    public void SetOwner(int philosopherIndex) => Volatile.Write(ref _owner, philosopherIndex);
}
