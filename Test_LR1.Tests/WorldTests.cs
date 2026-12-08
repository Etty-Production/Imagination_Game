using Test_LR1.Game;

namespace Test_LR1.Tests;

public sealed class WorldTests
{
    private static WorldConfig CreateConfig() => new()
    {
        Seed = 123456,
        PhaseA = 1.234567,
        PhaseB = 4.321
    };

    [Theory]
    [InlineData(4, ObstacleKind.Barrier, 48.844293, 1058.333685)]
    [InlineData(6, ObstacleKind.Barrier, 360.619978, 1528.943665)]
    [InlineData(10, ObstacleKind.Cone, 429.237862, 2502.560528)]
    public void GenerateBand_WithKnownSeed_ReturnsExpectedObstacle(
        int bandIndex,
        ObstacleKind expectedKind,
        double expectedX,
        double expectedY)
    {
        // Arrange
        WorldConfig config = CreateConfig();

        // Act
        Obstacle[] obstacles = WorldGenerator.GenerateBand(config, bandIndex);

        // Assert
        Obstacle obstacle = Assert.Single(obstacles);
        Assert.Equal(expectedKind, obstacle.Kind);
        Assert.Equal(expectedX, obstacle.X, 3);
        Assert.Equal(expectedY, obstacle.Y, 3);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(7)]
    [InlineData(9)]
    public void GenerateBand_OnStartOrOddBand_ReturnsNoObstacles(int bandIndex)
    {
        // Arrange
        WorldConfig config = CreateConfig();

        // Act
        Obstacle[] obstacles = WorldGenerator.GenerateBand(config, bandIndex);

        // Assert
        Assert.Empty(obstacles);
    }

    [Fact]
    public void GenerateBand_ForSameSeedAndBand_IsDeterministic()
    {
        // Arrange
        WorldConfig config = CreateConfig();

        // Act
        Obstacle[] first = WorldGenerator.GenerateBand(config, 10);
        Obstacle[] second = WorldGenerator.GenerateBand(config, 10);

        // Assert
        Assert.Equal(first, second);
    }

    [Fact]
    public void GenerateBand_AcrossManyBands_KeepsTrafficSparseAndPassable()
    {
        // Arrange
        WorldConfig config = CreateConfig();
        int generatedBands = 0;
        int obstaclesCount = 0;

        // Act
        for (int band = 4; band < 1000; band++)
        {
            Obstacle[] obstacles = WorldGenerator.GenerateBand(config, band);
            Assert.InRange(obstacles.Length, 0, 1);

            if (band % 2 != 0)
            {
                Assert.Empty(obstacles);
                continue;
            }

            generatedBands++;
            obstaclesCount += obstacles.Length;
        }

        // Assert
        Assert.True(obstaclesCount > 0);
        Assert.True(obstaclesCount < generatedBands);
    }

    [Fact]
    public void TryFindHit_ForExistingObstacle_ReturnsItsBand()
    {
        // Arrange
        WorldConfig config = CreateConfig();
        WorldMap map = new(config);
        Obstacle obstacle = Assert.Single(map.GetBand(4));

        // Act
        bool hit = map.TryFindHit(obstacle.X, obstacle.Y, WorldConfig.CarRadius, out int bandIndex);

        // Assert
        Assert.True(hit);
        Assert.Equal(4, bandIndex);
        Assert.True(map.HitsObstacle(obstacle.X, obstacle.Y, WorldConfig.CarRadius));
    }

    [Fact]
    public void DestroyedBand_IsSkippedByCollisionSearch()
    {
        // Arrange
        WorldConfig config = CreateConfig();
        WorldMap map = new(config);
        Obstacle obstacle = Assert.Single(map.GetBand(4));

        // Act
        map.DestroyBand(4);
        bool hit = map.TryFindHit(obstacle.X, obstacle.Y, WorldConfig.CarRadius, out int bandIndex);

        // Assert
        Assert.Contains(4, map.DestroyedBands);
        Assert.False(hit);
        Assert.Equal(-1, bandIndex);
    }

    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(0, 1, true)]
    [InlineData(0, -1, true)]
    [InlineData(1000, 2, true)]
    public void IsOffRoad_RespectsRoadBoundaries(double y, int side, bool expectedOffRoad)
    {
        // Arrange
        WorldConfig config = CreateConfig();
        WorldMap map = new(config);
        double x = config.RoadCenter(y) + side * (WorldConfig.RoadHalfWidth + 5);

        // Act
        bool offRoad = map.IsOffRoad(x, y);

        // Assert
        Assert.Equal(expectedOffRoad, offRoad);
    }

    [Theory]
    [InlineData(-1000)]
    [InlineData(0)]
    [InlineData(500)]
    [InlineData(10000)]
    public void RoadCenterAndAngle_AreFiniteOnInfiniteMap(double y)
    {
        // Arrange
        WorldConfig config = CreateConfig();

        // Act
        double center = config.RoadCenter(y);
        double angle = config.RoadAngle(y);

        // Assert
        Assert.True(double.IsFinite(center));
        Assert.True(double.IsFinite(angle));
        Assert.InRange(angle, -Math.PI / 2, Math.PI / 2);
    }
}
