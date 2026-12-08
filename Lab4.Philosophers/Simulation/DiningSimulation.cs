using System.Diagnostics;
using Lab4.Philosophers.Model;

namespace Lab4.Philosophers.Simulation;

/// <summary>
/// Модель «Обедающие философы»: N потоков конкурируют за N вилок (критических ресурсов).
/// </summary>
public sealed class DiningSimulation : IDisposable
{
    private readonly SimulationOptions _options;
    private readonly Fork[] _forks;
    private readonly PhilosopherWorker[] _philosophers;
    private readonly CancellationTokenSource _cancellation = new();
    private readonly ManualResetEventSlim _startGate = new(false);
    private readonly Barrier _firstForkBarrier;
    private readonly Stopwatch _clock = new();
    private readonly Thread _deadlockMonitor;
    private readonly SemaphoreSlim _waiter;
    private readonly object _logGate = new();
    private readonly Queue<SimulationLogEntry> _log = new();
    private readonly object _stopGate = new();

    private volatile bool _isRunning;
    private int _started;
    private int _deadlockActive;
    private int _deadlockCount;
    private int _resolvedDeadlockCount;
    private int _collisions;
    private long _totalMeals;
    private long _deadlockCandidateSince;
    private TimeSpan? _stoppedElapsed;
    private bool _disposed;

    public DiningSimulation(SimulationOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        _options = options;

        _forks = Enumerable.Range(0, options.PhilosopherCount)
            .Select(index => new Fork(index))
            .ToArray();

        _waiter = new SemaphoreSlim(options.PhilosopherCount - 1, options.PhilosopherCount - 1);
        _firstForkBarrier = new Barrier(options.PhilosopherCount);

        var masterRandom = options.RandomSeed.HasValue
            ? new Random(options.RandomSeed.Value)
            : new Random();

        _philosophers = Enumerable.Range(0, options.PhilosopherCount)
            .Select(index => new PhilosopherWorker(
                this,
                index,
                _forks[index],
                _forks[(index + 1) % options.PhilosopherCount],
                new Random(masterRandom.Next())))
            .ToArray();

        _deadlockMonitor = new Thread(MonitorDeadlocks)
        {
            IsBackground = true,
            Name = "DeadlockMonitor"
        };
    }

    public SimulationOptions Options => _options;

    internal SemaphoreSlim Waiter => _waiter;

    public bool IsRunning => _isRunning;

    public void Start()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (Interlocked.Exchange(ref _started, 1) != 0)
        {
            throw new InvalidOperationException("Модель уже была запущена.");
        }

        _clock.Start();
        _isRunning = true;

        LogLaunch();

        foreach (var philosopher in _philosophers)
        {
            philosopher.Start(_cancellation.Token, _startGate);
        }

        _deadlockMonitor.Start();
        _startGate.Set();
    }

    public void Stop()
    {
        lock (_stopGate)
        {
            if (!_isRunning)
            {
                return;
            }

            _isRunning = false;
            _cancellation.Cancel();
            _startGate.Set();

            var deadline = DateTime.UtcNow.AddSeconds(3);
            foreach (var philosopher in _philosophers)
            {
                var remaining = deadline - DateTime.UtcNow;
                if (remaining <= TimeSpan.Zero)
                {
                    break;
                }

                philosopher.Join(remaining);
            }

            _deadlockMonitor.Join(TimeSpan.FromMilliseconds(500));

            _clock.Stop();
            _stoppedElapsed = _clock.Elapsed;
            Interlocked.Exchange(ref _deadlockActive, 0);

            var failed = _philosophers.Sum(philosopher => philosopher.GetSnapshot().FailedAttempts);
            var timeouts = _philosophers.Sum(philosopher => philosopher.GetSnapshot().Timeouts);
            var meals = Interlocked.Read(ref _totalMeals);

            Log($"Модель остановлена. Приёмов пищи: {meals}, сбоев захвата: {failed}, тайм-аутов: {timeouts}.",
                SimulationLogLevel.Info);

            var collisions = Volatile.Read(ref _collisions);
            if (collisions == 0)
            {
                Log("Проверка взаимного исключения: коллизий доступа к вилкам не обнаружено.",
                    SimulationLogLevel.Success);
            }
            else
            {
                Log($"Проверка взаимного исключения: зафиксировано коллизий — {collisions}.",
                    SimulationLogLevel.Error);
            }

            if (Volatile.Read(ref _deadlockCount) > Volatile.Read(ref _resolvedDeadlockCount))
            {
                Log("Обнаруженный тупик остался неразрешённым — модель остановлена пользователем.",
                    SimulationLogLevel.Warning);
            }
        }
    }

    public SimulationSnapshot GetSnapshot()
    {
        var philosopherSnapshots = new PhilosopherSnapshot[_philosophers.Length];
        long totalMeals = 0;
        long failedAttempts = 0;
        long timeouts = 0;
        double thinkingMs = 0;
        double waitingMs = 0;
        double eatingMs = 0;

        for (var index = 0; index < _philosophers.Length; index++)
        {
            var snapshot = _philosophers[index].GetSnapshot();
            philosopherSnapshots[index] = snapshot;
            totalMeals += snapshot.Meals;
            failedAttempts += snapshot.FailedAttempts;
            timeouts += snapshot.Timeouts;
            thinkingMs += snapshot.ThinkingMs;
            waitingMs += snapshot.WaitingMs;
            eatingMs += snapshot.EatingMs;
        }

        var elapsed = _isRunning
            ? _clock.Elapsed
            : _stoppedElapsed ?? _clock.Elapsed;

        var totalTime = thinkingMs + waitingMs + eatingMs;
        var activePercent = totalTime > 0 ? (thinkingMs + eatingMs) / totalTime * 100.0 : 0.0;
        var blockedPercent = totalTime > 0 ? waitingMs / totalTime * 100.0 : 0.0;

        var eatingUtilization = elapsed.TotalMilliseconds > 0
            ? eatingMs / (elapsed.TotalMilliseconds * _philosophers.Length) * 100.0
            : 0.0;

        var throughput = elapsed.TotalMinutes > 0.001
            ? totalMeals / elapsed.TotalMinutes
            : 0.0;

        var forkOwners = _forks.Select(fork => fork.Owner).ToArray();

        return new SimulationSnapshot(
            _options.Strategy,
            _philosophers.Length,
            _isRunning,
            _isRunning && Volatile.Read(ref _deadlockActive) == 1,
            Volatile.Read(ref _deadlockCount),
            Volatile.Read(ref _resolvedDeadlockCount),
            totalMeals,
            failedAttempts,
            timeouts,
            Volatile.Read(ref _collisions),
            elapsed,
            throughput,
            eatingUtilization,
            activePercent,
            blockedPercent,
            philosopherSnapshots,
            forkOwners);
    }

    public IReadOnlyList<SimulationLogEntry> DrainLog()
    {
        lock (_logGate)
        {
            if (_log.Count == 0)
            {
                return Array.Empty<SimulationLogEntry>();
            }

            var entries = _log.ToArray();
            _log.Clear();
            return entries;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Stop();
        _disposed = true;
        _startGate.Dispose();
        _firstForkBarrier.Dispose();
        _cancellation.Dispose();
        _waiter.Dispose();
    }

    /// <summary>
    /// Барьер первой вилки: при классической стратегии и одновременном старте
    /// все философы сначала берут левую вилку, затем одновременно пытаются взять правую.
    /// </summary>
    internal void SynchronizeFirstFork(CancellationToken token)
    {
        try
        {
            _firstForkBarrier.SignalAndWait(TimeSpan.FromSeconds(5), token);
        }
        catch (BarrierPostPhaseException)
        {
            // Философ-нарушитель уже зафиксирован детектором; продолжаем работу.
        }
    }

    internal void OnMealStarted(PhilosopherWorker philosopher)
    {
        if (philosopher.LeftFork.Owner != philosopher.Index ||
            philosopher.RightFork.Owner != philosopher.Index)
        {
            Interlocked.Increment(ref _collisions);
            Log(
                $"НАРУШЕНИЕ взаимного исключения: {philosopher.Name} начал приём пищи, не удерживая обе вилки.",
                SimulationLogLevel.Error);
        }
    }

    internal void OnMealCompleted(PhilosopherWorker philosopher, long mealNumber)
    {
        Interlocked.Increment(ref _totalMeals);
        Log($"{philosopher.Name} завершил приём пищи №{mealNumber}.", SimulationLogLevel.Info);
    }

    internal void ReportWorkerError(PhilosopherWorker philosopher, Exception exception)
    {
        Log($"Ошибка потока {philosopher.Name}: {exception.Message}", SimulationLogLevel.Error);
    }

    internal void Log(string message, SimulationLogLevel level)
    {
        var elapsed = _isRunning
            ? _clock.Elapsed
            : _stoppedElapsed ?? _clock.Elapsed;

        lock (_logGate)
        {
            _log.Enqueue(new SimulationLogEntry(elapsed, message, level));

            while (_log.Count > 2000)
            {
                _log.Dequeue();
            }
        }
    }

    private void LogLaunch()
    {
        var strategy = StrategyCatalog.Get(_options.Strategy);

        Log(
            $"Запуск: философов — {_options.PhilosopherCount}, стратегия — «{strategy.Title}», " +
            $"размышление — {_options.ThinkMinMs}–{_options.ThinkMaxMs} мс, " +
            $"приём пищи — {_options.EatMinMs}–{_options.EatMaxMs} мс, " +
            $"одновременный старт — {(_options.SynchronizedStart ? "да" : "нет")}.",
            SimulationLogLevel.Info);

        Log(
            $"Механизм синхронизации: {strategy.Mechanism}. Детектор тупика фиксирует цикл ожидания, устойчивый {_options.DeadlockDetectionMs} мс.",
            SimulationLogLevel.Info);

        if (_options.Strategy == ConflictStrategy.Classic)
        {
            Log("Классическая стратегия не защищена от взаимной блокировки: возможен тупик.",
                SimulationLogLevel.Warning);
        }
        else
        {
            Log("Выбранная стратегия исключает или разрешает взаимную блокировку.", SimulationLogLevel.Success);
        }
    }

    private void MonitorDeadlocks()
    {
        var token = _cancellation.Token;

        while (!token.WaitHandle.WaitOne(200))
        {
            if (!_isRunning)
            {
                return;
            }

            var now = Stopwatch.GetTimestamp();
            var waitCycle = FindWaitCycle();

            if (waitCycle.Count > 0)
            {
                if (_deadlockCandidateSince == 0)
                {
                    _deadlockCandidateSince = now;
                }
            }
            else
            {
                _deadlockCandidateSince = 0;
            }

            var deadlockActive = Volatile.Read(ref _deadlockActive) == 1;
            if (!deadlockActive)
            {
                var cycleSustainedMs = _deadlockCandidateSince == 0
                    ? 0
                    : Stopwatch.GetElapsedTime(_deadlockCandidateSince).TotalMilliseconds;

                if (waitCycle.Count > 0 && cycleSustainedMs >= _options.DeadlockDetectionMs)
                {
                    Interlocked.Exchange(ref _deadlockActive, 1);
                    Interlocked.Increment(ref _deadlockCount);

                    var path = string.Join(" → ", waitCycle.Select(index => $"Ф{index + 1}"));
                    Log(
                        $"ТУПИК ОБНАРУЖЕН: устойчивый цикл ожидания ({cycleSustainedMs / 1000.0:F1} с).",
                        SimulationLogLevel.Error);
                    Log($"Цикл: {path}.", SimulationLogLevel.Error);
                }
            }
            else if (waitCycle.Count == 0)
            {
                Interlocked.Exchange(ref _deadlockActive, 0);
                Interlocked.Increment(ref _resolvedDeadlockCount);
                Log("Тупик разрешён: циклическое ожидание разорвано, работа продолжается.",
                    SimulationLogLevel.Warning);
            }
        }
    }

    /// <summary>
    /// Ищет цикл в графе ожидания «философ → владелец вилки, которую он ждёт».
    /// </summary>
    private List<int> FindWaitCycle()
    {
        var owners = _forks.Select(fork => fork.Owner).ToArray();
        var next = Enumerable.Repeat(-1, _philosophers.Length).ToArray();

        for (var index = 0; index < _philosophers.Length; index++)
        {
            var philosopher = _philosophers[index];
            if (philosopher.State != PhilosopherState.WaitingForFork)
            {
                continue;
            }

            var forkIndex = philosopher.WaitingForkIndex;
            if (forkIndex < 0 || forkIndex >= owners.Length)
            {
                continue;
            }

            var owner = owners[forkIndex];
            if (owner >= 0 && owner != index)
            {
                next[index] = owner;
            }
        }

        // Каждая вершина имеет не более одного исходящего ребра, поэтому цикл
        // ищется обходом цепочек ожидания.
        var color = new int[_philosophers.Length];
        var stack = new List<int>();

        for (var start = 0; start < _philosophers.Length; start++)
        {
            if (color[start] != 0)
            {
                continue;
            }

            stack.Clear();
            var current = start;

            while (current != -1 && color[current] == 0)
            {
                color[current] = 1;
                stack.Add(current);
                current = next[current];
            }

            if (current != -1 && color[current] == 1)
            {
                var cycleStart = stack.IndexOf(current);
                var cycle = stack.Skip(cycleStart).ToList();
                cycle.Add(current);
                return cycle;
            }

            foreach (var node in stack)
            {
                color[node] = 2;
            }
        }

        return new List<int>();
    }
}
