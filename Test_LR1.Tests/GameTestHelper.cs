using Test_LR1.Game;

namespace Test_LR1.Tests;

internal static class GameTestHelper
{
    public static WorldConfig Config(int seed = 123456) => new()
    {
        Seed = seed,
        PhaseA = 1.234567,
        PhaseB = 4.321
    };

    public static GameRoom CreateRoom(int seed = 123456)
        => new("room-test", "Test room", 1, Config(seed));

    public static void Advance(GameRoom room, double seconds)
    {
        int steps = (int)Math.Ceiling(seconds * 60);
        for (int i = 0; i < steps; i++)
        {
            room.Update(1.0 / 60.0);
        }
    }

    public static PlayerSnapshotDto Player(GameSnapshotDto snapshot, string playerId)
        => snapshot.Players.Single(player => player.Id == playerId);

    public static GameSnapshotDto DriveIntoObstacles(
        GameRoom room,
        string playerId,
        Func<PlayerSnapshotDto, bool> stopCondition,
        double maxSeconds = 40)
    {
        GameSnapshotDto snapshot = room.CreateSnapshot(0);
        PlayerSnapshotDto player = Player(snapshot, playerId);
        int steps = (int)(maxSeconds * 60);

        for (int step = 0; step < steps && !stopCondition(player); step++)
        {
            Obstacle? target = FindNearestObstacleAhead(snapshot, player);
            double steer = 0;

            if (target is { } obstacle)
            {
                double desiredAngle = Math.Atan2(obstacle.X - player.X, obstacle.Y - player.Y);
                double difference = desiredAngle - player.Angle;
                difference = Math.Atan2(Math.Sin(difference), Math.Cos(difference));
                steer = Math.Clamp(difference * 2, -1, 1);
            }

            room.SetInput(playerId, new InputDto
            {
                Throttle = true,
                Steer = steer
            });
            room.Update(1.0 / 60.0);
            snapshot = room.CreateSnapshot(step / 60.0);
            player = Player(snapshot, playerId);

            if (!player.Alive)
            {
                break;
            }
        }

        return snapshot;
    }

    public static PlayerSnapshotDto DriveOffRoad(GameRoom room, string playerId)
    {
        GameSnapshotDto snapshot = room.CreateSnapshot(0);
        PlayerSnapshotDto player = Player(snapshot, playerId);

        for (int step = 0; step < 60 * 15; step++)
        {
            room.SetInput(playerId, new InputDto { Throttle = true, Steer = 1 });
            room.Update(1.0 / 60.0);
            snapshot = room.CreateSnapshot(step / 60.0);
            player = Player(snapshot, playerId);

            if (!player.Alive)
            {
                break;
            }

            if (player.Y > 30 && Math.Abs(player.Speed) < 0.001)
            {
                return player;
            }
        }

        throw new InvalidOperationException("Машина не была возвращена на дорогу за отведённое время.");
    }

    public static double NearestLaneCenter(PlayerSnapshotDto player, WorldConfig config)
    {
        double center = config.RoadCenter(player.Y);
        double lanePosition = (player.X - center) / WorldConfig.LaneWidth
            + (WorldConfig.LaneCount - 1) / 2d;
        int lane = (int)Math.Round(lanePosition);

        return center + (lane - (WorldConfig.LaneCount - 1) / 2d) * WorldConfig.LaneWidth;
    }

    private static Obstacle? FindNearestObstacleAhead(
        GameSnapshotDto snapshot,
        PlayerSnapshotDto player)
    {
        WorldConfig config = new()
        {
            Seed = snapshot.Seed,
            PhaseA = snapshot.PhaseA,
            PhaseB = snapshot.PhaseB
        };

        HashSet<int> destroyed = snapshot.DestroyedObstacles.ToHashSet();
        int firstBand = (int)Math.Floor(player.Y / snapshot.SegmentLength);

        for (int band = firstBand; band <= firstBand + 15; band++)
        {
            if (destroyed.Contains(band))
            {
                continue;
            }

            foreach (Obstacle obstacle in WorldGenerator.GenerateBand(config, band))
            {
                if (obstacle.Y > player.Y + 20)
                {
                    return obstacle;
                }
            }
        }

        return null;
    }
}
