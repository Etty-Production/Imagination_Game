namespace Test_LR1.Game;

public sealed class InputDto
{
    public double Steer { get; set; }
    public bool Throttle { get; set; }
    public bool Brake { get; set; }
}

public sealed class JoinResultDto
{
    public bool Success { get; init; }
    public string? Error { get; init; }
    public string? RoomId { get; init; }
    public string? RoomName { get; init; }
    public string? PlayerId { get; init; }
    public string? PreviousRoomId { get; init; }
    public int Capacity { get; init; }
}

public sealed class RoomInfoDto
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required int Players { get; init; }
    public required int Capacity { get; init; }
    public required string Phase { get; init; }
    public required bool Joinable { get; init; }
}

public sealed class PlayerSnapshotDto
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required int Color { get; init; }
    public required double X { get; init; }
    public required double Y { get; init; }
    public required double Angle { get; init; }
    public required double Speed { get; init; }
    public required bool Alive { get; init; }
    public required int Lives { get; init; }
    public required int Place { get; init; }
    public required double Distance { get; init; }
    public string? DeathReason { get; init; }
}

public sealed class GameSnapshotDto
{
    public required double ServerTime { get; init; }
    public required string RoomId { get; init; }
    public required string RoomName { get; init; }
    public required string Phase { get; init; }
    public required double Timer { get; init; }
    public required double RaceTime { get; init; }
    public required int RoundNumber { get; init; }
    public required int AliveCount { get; init; }
    public required int Capacity { get; init; }
    public required int MaxLives { get; init; }
    public string? LeaderId { get; init; }
    public string? WinnerId { get; init; }
    public string? WinnerName { get; init; }

    public required int Seed { get; init; }
    public required double PhaseA { get; init; }
    public required double PhaseB { get; init; }
    public required double RoadHalfWidth { get; init; }
    public required double LaneWidth { get; init; }
    public required int LaneCount { get; init; }
    public required double SegmentLength { get; init; }
    public required double MaxSpeed { get; init; }

    public required PlayerSnapshotDto[] Players { get; init; }
    public required int[] DestroyedObstacles { get; init; }
}
