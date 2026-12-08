using System.Diagnostics;
using Lab4.Philosophers.Model;

namespace Lab4.Philosophers.Simulation;

/// <summary>
/// Поток-философ: размышляет, затем пытается захватить две вилки, ест и освобождает ресурсы.
/// </summary>
internal sealed class PhilosopherWorker
{
    private enum ForkWaitResult
    {
        Acquired,
        TimedOut,
        Cancelled
    }

    private readonly DiningSimulation _simulation;
    private readonly SimulationOptions _options;
    private readonly object _sync = new();
    private readonly Random _random;
    private readonly Fork _leftFork;
    private readonly Fork _rightFork;

    private PhilosopherState _state = PhilosopherState.Stopped;
    private long _stateSinceTimestamp;
    private long _thinkingTicks;
    private long _waitingTicks;
    private long _eatingTicks;
    private long _meals;
    private long _failedAttempts;
    private long _timeouts;

    private Thread? _thread;
    private Fork? _heldFirst;
    private Fork? _heldSecond;
    private int _waitingForkIndex = -1;
    private bool _firstForkBarrierPassed;

    public PhilosopherWorker(
        DiningSimulation simulation,
        int index,
        Fork leftFork,
        Fork rightFork,
        Random random)
    {
        _simulation = simulation;
        Index = index;
        _leftFork = leftFork;
        _rightFork = rightFork;
        _random = random;
        _options = simulation.Options;
        _stateSinceTimestamp = Stopwatch.GetTimestamp();
    }

    public int Index { get; }

    public string Name => $"Ф{Index + 1}";

    public Fork LeftFork => _leftFork;

    public Fork RightFork => _rightFork;

    public PhilosopherState State
    {
        get
        {
            lock (_sync)
            {
                return _state;
            }
        }
    }

    public bool IsBlockedForDeadlockDetection =>
        State is PhilosopherState.Hungry or PhilosopherState.WaitingForFork;

    public int WaitingForkIndex
    {
        get
        {
            lock (_sync)
            {
                return _waitingForkIndex;
            }
        }
    }

    public void Start(CancellationToken token, ManualResetEventSlim startGate)
    {
        _thread = new Thread(() => Run(token, startGate))
        {
            IsBackground = true,
            Name = $"Philosopher-{Index + 1}"
        };
        _thread.Start();
    }

    public void Join(TimeSpan timeout) => _thread?.Join(timeout);

    public PhilosopherSnapshot GetSnapshot()
    {
        lock (_sync)
        {
            var now = Stopwatch.GetTimestamp();
            var thinking = _thinkingTicks;
            var waiting = _waitingTicks;
            var eating = _eatingTicks;

            var current = now - _stateSinceTimestamp;
            if (current > 0)
            {
                switch (_state)
                {
                    case PhilosopherState.Thinking:
                        thinking += current;
                        break;
                    case PhilosopherState.Hungry:
                    case PhilosopherState.WaitingForFork:
                    case PhilosopherState.Backoff:
                        waiting += current;
                        break;
                    case PhilosopherState.Eating:
                        eating += current;
                        break;
                }
            }

            return new PhilosopherSnapshot(
                Index,
                _state,
                _meals,
                _failedAttempts,
                _timeouts,
                TicksToMilliseconds(thinking),
                TicksToMilliseconds(waiting),
                TicksToMilliseconds(eating));
        }
    }

    public void ReleaseHeldForks()
    {
        if (_heldSecond is not null)
        {
            ReleaseFork(_heldSecond);
            _heldSecond = null;
        }

        if (_heldFirst is not null)
        {
            ReleaseFork(_heldFirst);
            _heldFirst = null;
        }
    }

    private void Run(CancellationToken token, ManualResetEventSlim startGate)
    {
        try
        {
            startGate.Wait(token);
            token.ThrowIfCancellationRequested();

            if (!_options.SynchronizedStart)
            {
                ChangeState(PhilosopherState.Thinking);
                SleepRandom(_options.ThinkMinMs, _options.ThinkMaxMs, token);
            }

            while (!token.IsCancellationRequested)
            {
                ChangeState(PhilosopherState.Hungry);

                if (!AcquireBothForks(token))
                {
                    break;
                }

                ChangeState(PhilosopherState.Eating);
                _simulation.OnMealStarted(this);

                SleepRandom(_options.EatMinMs, _options.EatMaxMs, token);

                var mealNumber = IncrementMeals();
                _simulation.OnMealCompleted(this, mealNumber);
                ChangeState(PhilosopherState.Thinking);
                ReleaseHeldForks();

                SleepRandom(_options.ThinkMinMs, _options.ThinkMaxMs, token);
            }
        }
        catch (OperationCanceledException)
        {
            // Штатная остановка модели.
        }
        catch (Exception exception)
        {
            _simulation.ReportWorkerError(this, exception);
        }
        finally
        {
            ReleaseHeldForks();
            ChangeState(PhilosopherState.Stopped);
        }
    }

    private bool AcquireBothForks(CancellationToken token)
    {
        return _options.Strategy switch
        {
            ConflictStrategy.Classic => AcquireWithoutTimeout(_leftFork, _rightFork, token),
            ConflictStrategy.Ordered => AcquireOrdered(token),
            ConflictStrategy.Waiter => AcquireWithWaiter(token),
            ConflictStrategy.TimeoutBackoff => AcquireWithTimeoutAndBackoff(token),
            _ => throw new ArgumentOutOfRangeException()
        };
    }

    private bool AcquireOrdered(CancellationToken token)
    {
        // Последний философ берёт сначала правую (нулевую) вилку — порядок захвата
        // становится единым для всех, цикл ожидания разрывается.
        return Index == _options.PhilosopherCount - 1
            ? AcquireWithoutTimeout(_rightFork, _leftFork, token)
            : AcquireWithoutTimeout(_leftFork, _rightFork, token);
    }

    private bool AcquireWithWaiter(CancellationToken token)
    {
        ChangeState(PhilosopherState.WaitingForFork);

        try
        {
            _simulation.Waiter.Wait(token);
        }
        catch (OperationCanceledException)
        {
            return false;
        }

        try
        {
            return AcquireWithoutTimeout(_leftFork, _rightFork, token);
        }
        finally
        {
            _simulation.Waiter.Release();
        }
    }

    private bool AcquireWithoutTimeout(Fork first, Fork second, CancellationToken token)
    {
        if (WaitForFork(first, timeoutMs: null, token) != ForkWaitResult.Acquired)
        {
            return false;
        }

        _heldFirst = first;

        if (!_firstForkBarrierPassed &&
            _options.Strategy == ConflictStrategy.Classic &&
            _options.SynchronizedStart)
        {
            _firstForkBarrierPassed = true;
            _simulation.SynchronizeFirstFork(token);
        }

        ChangeState(PhilosopherState.WaitingForFork);

        if (WaitForFork(second, timeoutMs: null, token) != ForkWaitResult.Acquired)
        {
            ReleaseHeldForks();
            return false;
        }

        _heldSecond = second;
        return true;
    }

    private bool AcquireWithTimeoutAndBackoff(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            ChangeState(PhilosopherState.Hungry);

            var firstResult = WaitForFork(_leftFork, _options.TimeoutMs, token);
            if (firstResult == ForkWaitResult.Cancelled)
            {
                return false;
            }

            if (firstResult == ForkWaitResult.TimedOut)
            {
                RegisterFailedAttempt();
                Backoff(token);
                continue;
            }

            _heldFirst = _leftFork;
            ChangeState(PhilosopherState.WaitingForFork);

            var secondResult = WaitForFork(_rightFork, _options.TimeoutMs, token);
            if (secondResult == ForkWaitResult.Cancelled)
            {
                return false;
            }

            if (secondResult == ForkWaitResult.TimedOut)
            {
                ReleaseHeldForks();
                RegisterFailedAttempt();
                Backoff(token);
                continue;
            }

            _heldSecond = _rightFork;
            return true;
        }

        return false;
    }

    private ForkWaitResult WaitForFork(Fork fork, int? timeoutMs, CancellationToken token)
    {
        var started = Stopwatch.GetTimestamp();
        var waitingStateSet = false;

        while (!token.IsCancellationRequested)
        {
            var sliceMs = 30;

            if (timeoutMs is int timeout)
            {
                var elapsedMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                var remainingMs = (int)Math.Ceiling(timeout - elapsedMs);

                if (remainingMs <= 0)
                {
                    SetWaitingFork(-1);
                    RegisterTimeout();
                    return ForkWaitResult.TimedOut;
                }

                sliceMs = Math.Min(sliceMs, remainingMs);
            }

            if (Monitor.TryEnter(fork.SyncRoot, Math.Max(1, sliceMs)))
            {
                fork.SetOwner(Index);
                SetWaitingFork(-1);
                return ForkWaitResult.Acquired;
            }

            if (!waitingStateSet)
            {
                ChangeState(PhilosopherState.WaitingForFork);
                SetWaitingFork(fork.Index);
                waitingStateSet = true;
            }
        }

        SetWaitingFork(-1);
        return ForkWaitResult.Cancelled;
    }

    private void Backoff(CancellationToken token)
    {
        ChangeState(PhilosopherState.Backoff);
        SleepRandom(_options.RetryBackoffMinMs, _options.RetryBackoffMaxMs, token);
    }

    private void RegisterFailedAttempt()
    {
        lock (_sync)
        {
            _failedAttempts++;
        }
    }

    private void RegisterTimeout()
    {
        long total;
        lock (_sync)
        {
            total = ++_timeouts;
        }

        // Не засоряем журнал: первые тайм-ауты и далее каждый 25-й.
        if (total <= 3 || total % 25 == 0)
        {
            _simulation.Log(
                $"{Name}: тайм-аут захвата вилки (всего {total}).",
                SimulationLogLevel.Warning);
        }
    }

    private void ReleaseFork(Fork fork)
    {
        fork.SetOwner(-1);
        Monitor.Exit(fork.SyncRoot);
    }

    private void ChangeState(PhilosopherState newState)
    {
        lock (_sync)
        {
            if (_state == newState)
            {
                return;
            }

            var now = Stopwatch.GetTimestamp();
            var delta = now - _stateSinceTimestamp;
            if (delta > 0)
            {
                switch (_state)
                {
                    case PhilosopherState.Thinking:
                        _thinkingTicks += delta;
                        break;
                    case PhilosopherState.Hungry:
                    case PhilosopherState.WaitingForFork:
                    case PhilosopherState.Backoff:
                        _waitingTicks += delta;
                        break;
                    case PhilosopherState.Eating:
                        _eatingTicks += delta;
                        break;
                }
            }

            _state = newState;
            _stateSinceTimestamp = now;

            if (newState != PhilosopherState.WaitingForFork)
            {
                _waitingForkIndex = -1;
            }
        }
    }

    private void SetWaitingFork(int forkIndex)
    {
        lock (_sync)
        {
            _waitingForkIndex = forkIndex;
        }
    }

    private long IncrementMeals()
    {
        lock (_sync)
        {
            return ++_meals;
        }
    }

    private void SleepRandom(int minMs, int maxMs, CancellationToken token)
    {
        var durationMs = _random.Next(minMs, maxMs + 1);
        var deadline = Stopwatch.GetTimestamp() +
                       (long)(durationMs * (Stopwatch.Frequency / 1000.0));

        while (true)
        {
            token.ThrowIfCancellationRequested();

            var remainingTicks = deadline - Stopwatch.GetTimestamp();
            if (remainingTicks <= 0)
            {
                return;
            }

            var remainingMs = (int)Math.Ceiling(TicksToMilliseconds(remainingTicks));
            token.WaitHandle.WaitOne(Math.Max(1, Math.Min(25, remainingMs)));
        }
    }

    private static double TicksToMilliseconds(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;
}
