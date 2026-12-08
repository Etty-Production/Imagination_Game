namespace Test_LR1.Game;

public enum ObstacleKind
{
    Cone,
    Barrier,
    Car,
    Truck
}

public readonly record struct Obstacle(double X, double Y, double Width, double Height, ObstacleKind Kind);

/// <summary>
/// Описание процедурной трассы. Мир бесконечен по оси Y, поэтому и сервер,
/// и клиент могут сгенерировать одинаковую дорогу для любого участка.
/// </summary>
public sealed class WorldConfig
{
    public const double RoadHalfWidth = 180d;
    public const double LaneWidth = 90d;
    public const int LaneCount = 4;
    public const double SegmentLength = 240d;
    public const double MaxSpeed = 820d;
    public const double CarRadius = 24d;
    public const double EdgeMargin = 16d;
    public const double ObstacleHitMargin = 220d;

    private const double Wave1Amplitude = 260d;
    private const double Wave1Frequency = 0.00035d;
    private const double Wave2Amplitude = 110d;
    private const double Wave2Frequency = 0.0011d;

    public required int Seed { get; init; }
    public required double PhaseA { get; init; }
    public required double PhaseB { get; init; }

    public double RoadCenter(double y) => RoadCenter(y, PhaseA, PhaseB);

    public static double RoadCenter(double y, double phaseA, double phaseB)
    {
        return Wave1Amplitude * Math.Sin(y * Wave1Frequency + phaseA)
             + Wave2Amplitude * Math.Sin(y * Wave2Frequency + phaseB);
    }

    public double RoadAngle(double y)
    {
        double left = RoadCenter(y - 1d);
        double right = RoadCenter(y + 1d);
        return Math.Atan2(right - left, 2d);
    }

    public static WorldConfig Create(int seed)
    {
        // Random используется только для выбора фазы волн. Клиент получает
        // готовые PhaseA/PhaseB в снимке и не зависит от реализации Random.
        var rng = new Random(seed);
        return new WorldConfig
        {
            Seed = seed,
            PhaseA = rng.NextDouble() * Math.Tau,
            PhaseB = rng.NextDouble() * Math.Tau
        };
    }
}

/// <summary>
/// Детерминированный генератор препятствий. Точная копия этого алгоритма
/// находится в wwwroot/js/game.js (generateBand). Любое изменение здесь
/// требует зеркального изменения на клиенте.
/// </summary>
public static class WorldGenerator
{
    public static uint Mix(uint value)
    {
        unchecked
        {
            value ^= value >> 16;
            value *= 0x7feb352du;
            value ^= value >> 15;
            value *= 0x846ca68bu;
            value ^= value >> 16;
            return value;
        }
    }

    private static uint Next(ref uint state)
    {
        unchecked
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return state;
        }
    }

    private static double Rand(ref uint state) => Next(ref state) / 4294967296d;

    public static Obstacle[] GenerateBand(WorldConfig config, int bandIndex)
    {
        // Первые полосы свободны для стартовой решётки. Препятствия ставим
        // только в чётные полосы и не в каждой: между соседними препятствиями
        // остаётся не менее ~390 мировых единиц, поэтому трасса проходима.
        if (bandIndex < 4 || (bandIndex & 1) != 0)
        {
            return Array.Empty<Obstacle>();
        }

        unchecked
        {
            uint state = Mix((uint)config.Seed)
                       ^ Mix((uint)bandIndex * 0x9E3779B1u + 0x85EBCA6Bu);
            state = Mix(state);
            if (state == 0)
            {
                state = 0x9E3779B9u;
            }

            // Примерно 28% чётных полос остаются полностью пустыми.
            if (Rand(ref state) >= 0.72d)
            {
                return Array.Empty<Obstacle>();
            }

            int lane = (int)(Next(ref state) % WorldConfig.LaneCount);
            double bandStart = bandIndex * WorldConfig.SegmentLength;

            double yRoll = Rand(ref state);
            double kindRoll = Rand(ref state);
            double jitterRoll = Rand(ref state);

            double y = bandStart + 70d + yRoll * (WorldConfig.SegmentLength - 150d);

            ObstacleKind kind = kindRoll < 0.42d ? ObstacleKind.Cone
                : kindRoll < 0.72d ? ObstacleKind.Barrier
                : kindRoll < 0.90d ? ObstacleKind.Car
                : ObstacleKind.Truck;

            (double width, double height) = kind switch
            {
                ObstacleKind.Cone => (30d, 30d),
                ObstacleKind.Barrier => (124d, 32d),
                ObstacleKind.Car => (72d, 132d),
                ObstacleKind.Truck => (96d, 190d),
                _ => (30d, 30d)
            };

            double x = config.RoadCenter(y)
                     + (lane - (WorldConfig.LaneCount - 1) / 2d) * WorldConfig.LaneWidth
                     + (jitterRoll - 0.5d) * 30d;

            return new[] { new Obstacle(x, y, width, height, kind) };
        }
    }
}

/// <summary>
/// Кэш полос препятствий для одной гонки. Используется только игровым
/// потоком комнаты, поэтому дополнительная синхронизация не нужна.
/// </summary>
public sealed class WorldMap
{
    private readonly Dictionary<int, Obstacle[]> _bands = new();
    private readonly HashSet<int> _destroyedBands = new();

    public WorldMap(WorldConfig config) => Config = config;

    public WorldConfig Config { get; }

    public IReadOnlyCollection<int> DestroyedBands => _destroyedBands;

    public void DestroyBand(int bandIndex) => _destroyedBands.Add(bandIndex);

    public Obstacle[] GetBand(int bandIndex)
    {
        if (!_bands.TryGetValue(bandIndex, out Obstacle[]? band))
        {
            band = WorldGenerator.GenerateBand(Config, bandIndex);
            _bands[bandIndex] = band;
        }

        return band;
    }

    public bool TryFindHit(double x, double y, double radius, out int bandIndex)
    {
        int first = (int)Math.Floor((y - WorldConfig.ObstacleHitMargin) / WorldConfig.SegmentLength);
        int last = (int)Math.Floor((y + WorldConfig.ObstacleHitMargin) / WorldConfig.SegmentLength);

        for (int index = first; index <= last; index++)
        {
            if (_destroyedBands.Contains(index))
            {
                continue;
            }

            foreach (Obstacle obstacle in GetBand(index))
            {
                if (Math.Abs(x - obstacle.X) < obstacle.Width / 2d + radius
                    && Math.Abs(y - obstacle.Y) < obstacle.Height / 2d + radius)
                {
                    bandIndex = index;
                    return true;
                }
            }
        }

        bandIndex = -1;
        return false;
    }

    public bool HitsObstacle(double x, double y, double radius)
    {
        return TryFindHit(x, y, radius, out _);
    }

    public bool IsOffRoad(double x, double y)
    {
        return Math.Abs(x - Config.RoadCenter(y)) > WorldConfig.RoadHalfWidth - WorldConfig.EdgeMargin;
    }
}
