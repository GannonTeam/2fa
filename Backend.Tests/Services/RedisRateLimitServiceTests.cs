using Backend.Services;
using Backend.Settings;
using Microsoft.Extensions.Options;
using Moq;
using StackExchange.Redis;

namespace Backend.Tests.Services;

public class RedisRateLimitServiceTests
{
    private readonly Mock<IDatabase> _dbMock;
    private readonly Mock<IConnectionMultiplexer> _muxMock;
    private readonly IOptions<RateLimitSettings> _settings;

    public RedisRateLimitServiceTests()
    {
        _dbMock = new Mock<IDatabase>();
        _muxMock = new Mock<IConnectionMultiplexer>();
        _muxMock.Setup(m => m.GetDatabase(It.IsAny<int>(), It.IsAny<object?>()))
                .Returns(_dbMock.Object);

        _settings = Options.Create(new RateLimitSettings
        {
            MaxFailedAttempts = 5,
            WindowMinutes = 15
        });
    }

    private RedisRateLimitService CreateService() =>
        new RedisRateLimitService(_muxMock.Object, _settings);

    // ------------------------------------------------------------------ //
    // IsRateLimitedAsync
    // ------------------------------------------------------------------ //

    [Fact]
    public async Task IsRateLimitedAsync_KeyAbsent_ReturnsFalse()
    {
        // Arrange: key does not exist — StringGetAsync returns RedisValue.Null
        var key = new RedisKey("ratelimit:user:1");
        _dbMock.Setup(d => d.StringGetAsync(
                It.Is<RedisKey>(k => k == key),
                It.IsAny<CommandFlags>()))
               .ReturnsAsync(RedisValue.Null);

        var service = CreateService();

        // Act
        var result = await service.IsRateLimitedAsync(1);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task IsRateLimitedAsync_CountBelowThreshold_ReturnsFalse()
    {
        // Arrange: counter is 4, threshold is 5
        var key = new RedisKey("ratelimit:user:2");
        _dbMock.Setup(d => d.StringGetAsync(
                It.Is<RedisKey>(k => k == key),
                It.IsAny<CommandFlags>()))
               .ReturnsAsync(new RedisValue("4"));

        var service = CreateService();

        // Act
        var result = await service.IsRateLimitedAsync(2);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task IsRateLimitedAsync_CountAtOrAboveThreshold_ReturnsTrue()
    {
        // Arrange: counter is exactly 5 (at threshold)
        var key = new RedisKey("ratelimit:user:3");
        _dbMock.Setup(d => d.StringGetAsync(
                It.Is<RedisKey>(k => k == key),
                It.IsAny<CommandFlags>()))
               .ReturnsAsync(new RedisValue("5"));

        var service = CreateService();

        // Act
        var result = await service.IsRateLimitedAsync(3);

        // Assert
        Assert.True(result);
    }

    // ------------------------------------------------------------------ //
    // RecordFailedAttemptAsync
    // ------------------------------------------------------------------ //

    [Fact]
    public async Task RecordFailedAttemptAsync_CallsStringIncrementWithCorrectKey()
    {
        // Arrange
        var expectedKey = new RedisKey("ratelimit:user:4");
        _dbMock.Setup(d => d.StringIncrementAsync(
                It.IsAny<RedisKey>(),
                It.IsAny<long>(),
                It.IsAny<CommandFlags>()))
               .ReturnsAsync(1L);
        _dbMock.Setup(d => d.KeyExpireAsync(
                It.IsAny<RedisKey>(),
                It.IsAny<TimeSpan?>(),
                It.IsAny<ExpireWhen>(),
                It.IsAny<CommandFlags>()))
               .ReturnsAsync(true);

        var service = CreateService();

        // Act
        await service.RecordFailedAttemptAsync(4, "127.0.0.1");

        // Assert: StringIncrementAsync was called with the correct key
        _dbMock.Verify(d => d.StringIncrementAsync(
            It.Is<RedisKey>(k => k == expectedKey),
            It.IsAny<long>(),
            It.IsAny<CommandFlags>()), Times.Once);
    }
}
