using Lab4.Philosophers.Model;
using Lab4.Philosophers.Simulation;

namespace Lab4.Philosophers.Tests;

public sealed class DiningSimulationTests
{
    [Fact]
    public void ClassicWithSynchronizedStart_DetectsDeadlockAndReleasesForks()
    {
        using var simulation = new DiningSimulation(CreateOptions(ConflictStrategy.Classic, detectionMs: 800));
        simulation.Start();

        var deadline = DateTime.UtcNow.AddSeconds(6);
        SimulationSnapshot snapshot;
        do
        {
            Thread.Sleep(100);
            snapshot = simulation.GetSnapshot();
        }
        while (!snapshot.DeadlockActive && DateTime.UtcNow < deadline);

        Assert.True(snapshot.DeadlockActive, "Детектор не обнаружил классический тупик.");
        Assert.Equal(0, snapshot.TotalMeals);
        Assert.Equal(0, snapshot.SuccessRatioPercent);
        Assert.Equal(0, snapshot.Collisions);
        Assert.True(snapshot.BlockedPercent > 95);

        simulation.Stop();
        var final = simulation.GetSnapshot();

        Assert.True(final.DeadlockCount >= 1);
        Assert.False(final.DeadlockActive);
        Assert.All(final.ForkOwners, owner => Assert.Equal(-1, owner));
        Assert.All(final.Philosophers, philosopher => Assert.Equal(PhilosopherState.Stopped, philosopher.State));
    }

    [Theory]
    [InlineData(ConflictStrategy.Ordered)]
    [InlineData(ConflictStrategy.Waiter)]
    [InlineData(ConflictStrategy.TimeoutBackoff)]
    public void SafeStrategy_MakesProgressWithoutDeadlock(ConflictStrategy strategy)
    {
        using var simulation = new DiningSimulation(CreateOptions(strategy));
        simulation.Start();
        Thread.Sleep(1800);

        var running = simulation.GetSnapshot();
        Assert.True(running.IsRunning);
        Assert.True(running.TotalMeals > 0, "Модель не успела завершить ни одного приёма пищи.");
        Assert.Equal(0, running.DeadlockCount);
        Assert.Equal(0, running.Collisions);
        AssertForkOwnershipInvariant(running);

        foreach (var philosopher in running.Philosophers)
        {
            Assert.InRange(philosopher.ActivePercent, 0, 100);
            Assert.InRange(philosopher.BlockedPercent, 0, 100);
            Assert.True(philosopher.TotalMs > 0);
        }

        simulation.Stop();
        var final = simulation.GetSnapshot();

        Assert.All(final.ForkOwners, owner => Assert.Equal(-1, owner));
        Assert.All(final.Philosophers, philosopher => Assert.Equal(PhilosopherState.Stopped, philosopher.State));
    }

    [Fact]
    public void Options_RejectInvalidConfiguration()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SimulationOptions { PhilosopherCount = 1 }.Validate());

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SimulationOptions { PhilosopherCount = 13 }.Validate());

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SimulationOptions { ThinkMinMs = 900, ThinkMaxMs = 200 }.Validate());

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SimulationOptions { EatMinMs = 900, EatMaxMs = 200 }.Validate());
    }

    private static SimulationOptions CreateOptions(ConflictStrategy strategy, int detectionMs = 2500) => new()
    {
        PhilosopherCount = 5,
        Strategy = strategy,
        ThinkMinMs = 60,
        ThinkMaxMs = 160,
        EatMinMs = 120,
        EatMaxMs = 300,
        TimeoutMs = 400,
        SynchronizedStart = true,
        DeadlockDetectionMs = detectionMs,
        RetryBackoffMinMs = 20,
        RetryBackoffMaxMs = 60,
        RandomSeed = 2026
    };

    private static void AssertForkOwnershipInvariant(SimulationSnapshot snapshot)
    {
        for (var forkIndex = 0; forkIndex < snapshot.ForkOwners.Count; forkIndex++)
        {
            var owner = snapshot.ForkOwners[forkIndex];
            if (owner < 0)
            {
                continue;
            }

            var leftNeighbour = forkIndex;
            var rightNeighbour = (forkIndex - 1 + snapshot.PhilosopherCount) % snapshot.PhilosopherCount;
            Assert.True(
                owner == leftNeighbour || owner == rightNeighbour,
                $"Вилка {forkIndex + 1} удерживается не соседним философом Ф{owner + 1}.");
        }
    }
}
