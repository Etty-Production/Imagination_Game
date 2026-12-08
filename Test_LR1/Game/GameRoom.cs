namespace Test_LR1.Game;

public enum RoomPhase
{
    Countdown,
    Racing,
    RoundOver
}

public sealed class Racer
{
    public const int DefaultLives = 3;

    public Racer(string connectionId, string name, int colorIndex, long joinOrder)
    {
        ConnectionId = connectionId;
        Name = name;
        ColorIndex = colorIndex;
        JoinOrder = joinOrder;
        Lives = DefaultLives;
    }

    public string ConnectionId { get; }
    public string Name { get; }
    public int ColorIndex { get; }
    public long JoinOrder { get; }

    public double X { get; set; }
    public double Y { get; set; }
    public double Angle { get; set; }
    public double Speed { get; set; }
    public double StartY { get; set; }
    public bool Alive { get; set; }
    public int Lives { get; set; } = DefaultLives;
    public int Place { get; set; }
    public string? DeathReason { get; set; }

    public double Steer { get; set; }
    public bool Throttle { get; set; }
    public bool Brake { get; set; }
    public double LastInputAt { get; set; }

    public double SmoothedSteer { get; set; }
    public double SmoothedThrottle { get; set; }
    public double SmoothedBrake { get; set; }
    public double StunUntil { get; set; }
    public double InvulnerableUntil { get; set; }

    public double Progress => Y - StartY;

    public void ResetForRace(double x, double y, double angle)
    {
        X = x;
        Y = y;
        Angle = angle;
        Speed = 0d;
        StartY = y;
        Alive = true;
        Lives = DefaultLives;
        Place = 0;
        DeathReason = null;
        Steer = 0d;
        Throttle = false;
        Brake = false;
        SmoothedSteer = 0d;
        SmoothedThrottle = 0d;
        SmoothedBrake = 0d;
        StunUntil = 0d;
        InvulnerableUntil = 0d;
    }
}

/// <summary>
/// Одна игровая комната. Вся физика, столкновения и жизненный цикл гонки
/// выполняются здесь, на сервере. Клиент только отправляет управление и
/// рисует полученные снимки состояния.
/// </summary>
public sealed class GameRoom
{
    public const int Capacity = 10;

    private const double CountdownSeconds = 3d;
    private const double RoundOverSeconds = 5d;
    private const double InputTimeoutSeconds = 1.5d;
    private const double CarAcceleration = 330d;
    private const double BrakeDeceleration = 720d;
    private const double RollingResistance = 100d;
    private const double TurnRate = 1.55d;
    private const double SteerSmoothing = 5.0d;
    private const double ThrottleSmoothing = 3.2d;
    private const double BrakeSmoothing = 5.5d;
    private const double StunSeconds = 0.75d;
    private const double RespawnInvulnerabilitySeconds = 0.8d;
    private const double CarCollisionOffset = 24d;

    private readonly object _sync = new();
    private readonly Dictionary<string, Racer> _racers = new();

    private WorldMap _map;
    private RoomPhase _phase = RoomPhase.Countdown;
    private double _timer = CountdownSeconds;
    private double _raceTime;
    private double _time;
    private long _nextJoinOrder;
    private int _roundNumber = 1;
    private string? _winnerId;

    public GameRoom(string id, string name, int sequence, WorldConfig? config = null)
    {
        Id = id;
        Name = name;
        Sequence = sequence;
        _map = new WorldMap(config ?? WorldConfig.Create(Random.Shared.Next(1, int.MaxValue)));
    }

    public string Id { get; }
    public string Name { get; }
    public int Sequence { get; }
    public string GroupName => GameGroups.For(Id);

    public int Count
    {
        get
        {
            lock (_sync)
            {
                return _racers.Count;
            }
        }
    }

    public bool HasRacer(string connectionId)
    {
        lock (_sync)
        {
            return _racers.ContainsKey(connectionId);
        }
    }

    public string PhaseLabel
    {
        get
        {
            lock (_sync)
            {
                return PhaseToLabel(_phase);
            }
        }
    }

    public bool TryAddRacer(string connectionId, string name, out Racer? racer)
    {
        lock (_sync)
        {
            if (_racers.Count >= Capacity)
            {
                racer = null;
                return false;
            }

            var newRacer = new Racer(connectionId, NormalizeName(name), FindFreeColor(), _nextJoinOrder++);
            (double x, double y, double angle) = GetSpawn(_racers.Count);
            newRacer.X = x;
            newRacer.Y = y;
            newRacer.StartY = y;
            newRacer.Angle = angle;
            newRacer.Speed = 0d;
            newRacer.Alive = _phase != RoomPhase.RoundOver;
            newRacer.DeathReason = newRacer.Alive ? null : "Ожидает следующей гонки";
            newRacer.LastInputAt = _time;

            _racers[connectionId] = newRacer;
            if (_phase == RoomPhase.Countdown)
            {
                // Во время отсчёта новичок не должен занимать чужую клетку
                // стартовой решётки — переставляем всех.
                ResetRacersForCountdown();
            }
            else
            {
                UpdateRanks();
            }

            racer = newRacer;
            return true;
        }
    }

    public bool TryRemoveRacer(string connectionId)
    {
        lock (_sync)
        {
            if (!_racers.Remove(connectionId))
            {
                return false;
            }

            UpdateRanks();
            if (_phase == RoomPhase.Racing)
            {
                CheckRoundEnd();
            }

            return true;
        }
    }

    public void SetInput(string connectionId, InputDto? input)
    {
        if (input is null)
        {
            return;
        }

        double steer = double.IsFinite(input.Steer) ? Math.Clamp(input.Steer, -1d, 1d) : 0d;

        lock (_sync)
        {
            if (!_racers.TryGetValue(connectionId, out Racer? racer)
                || _phase == RoomPhase.RoundOver
                || !racer.Alive)
            {
                return;
            }

            racer.Steer = steer;
            racer.Throttle = input.Throttle;
            racer.Brake = input.Brake;
            racer.LastInputAt = _time;
        }
    }

    public void Update(double deltaSeconds)
    {
        if (deltaSeconds <= 0d)
        {
            return;
        }

        lock (_sync)
        {
            if (_racers.Count == 0)
            {
                return;
            }

            _time += deltaSeconds;

            switch (_phase)
            {
                case RoomPhase.Countdown:
                    _timer -= deltaSeconds;
                    if (_timer <= 0d)
                    {
                        _timer = 0d;
                        _phase = RoomPhase.Racing;
                        _raceTime = 0d;
                        foreach (Racer racer in _racers.Values)
                        {
                            racer.LastInputAt = _time;
                        }

                        UpdateRanks();
                    }

                    break;

                case RoomPhase.Racing:
                    _raceTime += deltaSeconds;
                    StepRace(deltaSeconds);
                    break;

                case RoomPhase.RoundOver:
                    _timer -= deltaSeconds;
                    if (_timer <= 0d)
                    {
                        BeginNextRound();
                    }

                    break;
            }
        }
    }

    public GameSnapshotDto CreateSnapshot(double serverTime)
    {
        lock (_sync)
        {
            UpdateRanks();

            Racer? leader = _racers.Values
                .Where(r => r.Alive)
                .OrderByDescending(r => r.Progress)
                .FirstOrDefault();

            int aliveCount = _racers.Values.Count(r => r.Alive);
            Racer? winner = _winnerId is null
                ? null
                : _racers.Values.FirstOrDefault(r => r.ConnectionId == _winnerId);

            PlayerSnapshotDto[] players = _racers.Values
                .OrderBy(r => r.Place)
                .ThenByDescending(r => r.Progress)
                .Select(r => new PlayerSnapshotDto
                {
                    Id = r.ConnectionId,
                    Name = r.Name,
                    Color = r.ColorIndex,
                    X = r.X,
                    Y = r.Y,
                    Angle = r.Angle,
                    Speed = r.Speed,
                    Alive = r.Alive,
                    Lives = r.Lives,
                    Place = r.Place,
                    Distance = Math.Max(0d, r.Progress * 0.1d),
                    DeathReason = r.DeathReason
                })
                .ToArray();

            return new GameSnapshotDto
            {
                ServerTime = serverTime,
                RoomId = Id,
                RoomName = Name,
                Phase = PhaseToLabel(_phase),
                Timer = Math.Max(0d, _timer),
                RaceTime = _raceTime,
                RoundNumber = _roundNumber,
                AliveCount = aliveCount,
                Capacity = Capacity,
                MaxLives = Racer.DefaultLives,
                LeaderId = leader?.ConnectionId,
                WinnerId = _winnerId,
                WinnerName = winner?.Name,
                Seed = _map.Config.Seed,
                PhaseA = _map.Config.PhaseA,
                PhaseB = _map.Config.PhaseB,
                RoadHalfWidth = WorldConfig.RoadHalfWidth,
                LaneWidth = WorldConfig.LaneWidth,
                LaneCount = WorldConfig.LaneCount,
                SegmentLength = WorldConfig.SegmentLength,
                MaxSpeed = WorldConfig.MaxSpeed,
                Players = players,
                DestroyedObstacles = _map.DestroyedBands.OrderBy(index => index).ToArray()
            };
        }
    }

    private void StepRace(double deltaSeconds)
    {
        int steps = Math.Clamp((int)Math.Ceiling(deltaSeconds / 0.016d), 1, 4);
        double step = deltaSeconds / steps;

        for (int i = 0; i < steps && _phase == RoomPhase.Racing; i++)
        {
            foreach (Racer racer in _racers.Values)
            {
                if (racer.Alive)
                {
                    StepCar(racer, step);
                }
            }

            foreach (Racer racer in _racers.Values)
            {
                if (!racer.Alive)
                {
                    continue;
                }

                // Небольшая неуязвимость после столкновения/возврата на дорогу
                // защищает от повторного срабатывания в том же кадре.
                if (_time < racer.InvulnerableUntil)
                {
                    continue;
                }

                if (IsOffRoad(racer))
                {
                    ReturnToRoad(racer);
                    continue;
                }

                if (TryFindObstacleHit(racer, out int bandIndex))
                {
                    HandleCollision(racer, bandIndex);
                }
            }

            UpdateRanks();

            if (CheckRoundEnd())
            {
                return;
            }
        }
    }

    private bool IsOffRoad(Racer racer)
    {
        double offsetX = Math.Sin(racer.Angle) * CarCollisionOffset;
        double offsetY = Math.Cos(racer.Angle) * CarCollisionOffset;

        return _map.IsOffRoad(racer.X, racer.Y)
            || _map.IsOffRoad(racer.X + offsetX, racer.Y + offsetY)
            || _map.IsOffRoad(racer.X - offsetX, racer.Y - offsetY);
    }

    private bool TryFindObstacleHit(Racer racer, out int bandIndex)
    {
        if (_map.TryFindHit(racer.X, racer.Y, WorldConfig.CarRadius, out bandIndex))
        {
            return true;
        }

        double offsetX = Math.Sin(racer.Angle) * CarCollisionOffset;
        double offsetY = Math.Cos(racer.Angle) * CarCollisionOffset;

        if (_map.TryFindHit(racer.X + offsetX, racer.Y + offsetY, WorldConfig.CarRadius, out bandIndex)
            || _map.TryFindHit(racer.X - offsetX, racer.Y - offsetY, WorldConfig.CarRadius, out bandIndex))
        {
            return true;
        }

        bandIndex = -1;
        return false;
    }

    private void HandleCollision(Racer racer, int bandIndex)
    {
        // Препятствие разрушается для всех участников заезда.
        _map.DestroyBand(bandIndex);
        racer.Lives = Math.Max(0, racer.Lives - 1);
        racer.Speed = 0d;
        racer.SmoothedSteer = 0d;
        racer.SmoothedThrottle = 0d;
        racer.SmoothedBrake = 0d;
        racer.StunUntil = _time + StunSeconds;
        racer.InvulnerableUntil = _time + StunSeconds + 0.15d;

        if (racer.Lives == 0)
        {
            Kill(racer, "Машина разбита");
        }
        else
        {
            racer.DeathReason = null;
        }
    }

    private void ReturnToRoad(Racer racer)
    {
        double angle = _map.Config.RoadAngle(racer.Y);
        double center = _map.Config.RoadCenter(racer.Y);
        double halfLane = (WorldConfig.LaneCount - 1) / 2d;

        int[] lanes = Enumerable.Range(0, WorldConfig.LaneCount)
            .OrderBy(lane => Math.Abs(
                center + (lane - halfLane) * WorldConfig.LaneWidth - racer.X))
            .ToArray();

        foreach (int lane in lanes)
        {
            double x = center + (lane - halfLane) * WorldConfig.LaneWidth;
            if (IsPlaceFree(x, racer.Y, angle))
            {
                racer.X = x;
                racer.Angle = angle;
                racer.Speed = 0d;
                racer.SmoothedSteer = 0d;
                racer.SmoothedThrottle = 0d;
                racer.SmoothedBrake = 0d;
                racer.StunUntil = _time + 0.45d;
                racer.InvulnerableUntil = _time + RespawnInvulnerabilitySeconds;
                return;
            }
        }

        // Резервный вариант: центр дороги. Следующий тик либо освободит
        // место, либо обработает столкновение обычным образом.
        racer.X = center;
        racer.Angle = angle;
        racer.Speed = 0d;
        racer.StunUntil = _time + 0.45d;
        racer.InvulnerableUntil = _time + RespawnInvulnerabilitySeconds;
    }

    private bool IsPlaceFree(double x, double y, double angle)
    {
        double offsetX = Math.Sin(angle) * CarCollisionOffset;
        double offsetY = Math.Cos(angle) * CarCollisionOffset;
        double radius = WorldConfig.CarRadius + 6d;

        return !_map.HitsObstacle(x, y, radius)
            && !_map.HitsObstacle(x + offsetX, y + offsetY, radius)
            && !_map.HitsObstacle(x - offsetX, y - offsetY, radius);
    }

    private void StepCar(Racer racer, double deltaSeconds)
    {
        bool hasFreshInput = _time - racer.LastInputAt <= InputTimeoutSeconds;
        bool stunned = _time < racer.StunUntil;

        double targetThrottle = !stunned && hasFreshInput && racer.Throttle ? 1d : 0d;
        double targetBrake = !stunned && hasFreshInput && racer.Brake ? 1d : 0d;
        double targetSteer = !stunned && hasFreshInput ? racer.Steer : 0d;

        racer.SmoothedThrottle += (targetThrottle - racer.SmoothedThrottle)
            * (1d - Math.Exp(-ThrottleSmoothing * deltaSeconds));
        racer.SmoothedBrake += (targetBrake - racer.SmoothedBrake)
            * (1d - Math.Exp(-BrakeSmoothing * deltaSeconds));
        racer.SmoothedSteer += (targetSteer - racer.SmoothedSteer)
            * (1d - Math.Exp(-SteerSmoothing * deltaSeconds));

        double acceleration = CarAcceleration * racer.SmoothedThrottle
                            - BrakeDeceleration * racer.SmoothedBrake
                            - RollingResistance;

        double speed = Math.Clamp(
            racer.Speed + acceleration * deltaSeconds,
            0d,
            WorldConfig.MaxSpeed);

        double grip = 0.45d + 0.55d * Math.Clamp(speed / 350d, 0d, 1d);
        double angle = racer.Angle
            + racer.SmoothedSteer * TurnRate * grip * deltaSeconds;

        racer.Angle = NormalizeAngle(angle);
        racer.X += Math.Sin(racer.Angle) * speed * deltaSeconds;
        racer.Y += Math.Cos(racer.Angle) * speed * deltaSeconds;
        racer.Speed = speed;
    }

    private static void Kill(Racer racer, string reason)
    {
        if (!racer.Alive)
        {
            return;
        }

        racer.Alive = false;
        racer.Speed = 0d;
        racer.DeathReason = reason;
    }

    private bool CheckRoundEnd()
    {
        if (_phase != RoomPhase.Racing)
        {
            return true;
        }

        int aliveCount = _racers.Values.Count(r => r.Alive);
        bool shouldEnd = aliveCount == 0 || (aliveCount == 1 && _racers.Count > 1);

        if (!shouldEnd)
        {
            return false;
        }

        _winnerId = aliveCount == 1
            ? _racers.Values.First(r => r.Alive).ConnectionId
            : null;

        _phase = RoomPhase.RoundOver;
        _timer = RoundOverSeconds;
        UpdateRanks();
        return true;
    }

    private void BeginNextRound()
    {
        _roundNumber++;
        _winnerId = null;
        _phase = RoomPhase.Countdown;
        _timer = CountdownSeconds;
        _raceTime = 0d;
        _map = new WorldMap(WorldConfig.Create(Random.Shared.Next(1, int.MaxValue)));
        ResetRacersForCountdown();
    }

    private void ResetRacersForCountdown()
    {
        Racer[] ordered = _racers.Values
            .OrderBy(r => r.JoinOrder)
            .ToArray();

        for (int i = 0; i < ordered.Length; i++)
        {
            (double x, double y, double angle) = GetSpawn(i);
            ordered[i].ResetForRace(x, y, angle);
            ordered[i].LastInputAt = _time;
        }

        UpdateRanks();
    }

    private (double X, double Y, double Angle) GetSpawn(int index)
    {
        int row = index / WorldConfig.LaneCount;
        int gridSlot = index % WorldConfig.LaneCount;
        int lane = gridSlot switch
        {
            0 => 1,
            1 => 2,
            2 => 0,
            _ => 3
        };

        double y = -row * 180d;
        double x = _map.Config.RoadCenter(y)
                 + (lane - (WorldConfig.LaneCount - 1) / 2d) * WorldConfig.LaneWidth;
        double angle = _map.Config.RoadAngle(y);

        return (x, y, angle);
    }

    private int FindFreeColor()
    {
        for (int color = 0; color < Capacity; color++)
        {
            if (!_racers.Values.Any(r => r.ColorIndex == color))
            {
                return color;
            }
        }

        return 0;
    }

    private void UpdateRanks()
    {
        Racer[] ordered = _racers.Values
            .OrderByDescending(r => r.Alive)
            .ThenByDescending(r => r.Progress)
            .ThenBy(r => r.JoinOrder)
            .ToArray();

        for (int i = 0; i < ordered.Length; i++)
        {
            ordered[i].Place = i + 1;
        }
    }

    private static string NormalizeName(string? name)
    {
        string value = (name ?? string.Empty).Trim();
        if (value.Length == 0)
        {
            return "Гонщик";
        }

        return value.Length > 24 ? value[..24] : value;
    }

    private static double NormalizeAngle(double angle)
    {
        angle %= Math.Tau;
        if (angle > Math.PI)
        {
            angle -= Math.Tau;
        }
        else if (angle < -Math.PI)
        {
            angle += Math.Tau;
        }

        return angle;
    }

    private static string PhaseToLabel(RoomPhase phase) => phase switch
    {
        RoomPhase.Countdown => "countdown",
        RoomPhase.Racing => "racing",
        RoomPhase.RoundOver => "roundover",
        _ => "waiting"
    };
}
