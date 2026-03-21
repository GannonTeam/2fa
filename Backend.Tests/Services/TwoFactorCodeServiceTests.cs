using Backend.Data;
using Backend.Models;
using Backend.Services;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace Backend.Tests.Services;

public class TwoFactorCodeServiceTests : IDisposable
{
    private readonly AppDbContext _db;
    private readonly Mock<TimeProvider> _clockMock;

    // Fixed "now" used across all tests
    private readonly DateTimeOffset _now = new DateTimeOffset(2026, 3, 19, 12, 0, 0, TimeSpan.Zero);

    public TwoFactorCodeServiceTests()
    {
        var dbOptions = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        _db = new AppDbContext(dbOptions);

        _clockMock = new Mock<TimeProvider>();
        _clockMock.Setup(c => c.GetUtcNow()).Returns(_now);
    }

    private TwoFactorCodeService CreateService() =>
        new TwoFactorCodeService(_db, _clockMock.Object);

    // ------------------------------------------------------------------ //
    // GenerateAndStoreAsync
    // ------------------------------------------------------------------ //

    [Fact]
    public async Task GenerateAndStoreAsync_AlwaysReturnsSixCharacterZeroPaddedString()
    {
        // Seed a user so the foreign key constraint is satisfied
        _db.Users.Add(new User { Id = 1, Email = "a@a.com", PasswordHash = "hash" });
        _db.SaveChanges();

        var service = CreateService();
        var result = await service.GenerateAndStoreAsync(1);

        Assert.Equal(6, result.Length);
        Assert.Equal(result, result.PadLeft(6, '0'));
    }

    // ------------------------------------------------------------------ //
    // ValidateAndConsumeAsync
    // ------------------------------------------------------------------ //

    [Fact]
    public async Task ValidateAndConsumeAsync_ExpiredCode_ReturnsFalse()
    {
        // Seed a user and an expired code (expired 1 second before mocked now)
        _db.Users.Add(new User { Id = 2, Email = "b@b.com", PasswordHash = "hash" });
        _db.TwoFactorCodes.Add(new TwoFactorCode
        {
            UserId = 2,
            Code = "123456",
            ExpiresAt = _now.DateTime.AddSeconds(-1)
        });
        _db.SaveChanges();

        var service = CreateService();
        var result = await service.ValidateAndConsumeAsync(2, "123456");

        Assert.False(result);

        // Row must NOT have been deleted
        var rowStillExists = await _db.TwoFactorCodes.AnyAsync(t => t.UserId == 2 && t.Code == "123456");
        Assert.True(rowStillExists);
    }

    [Fact]
    public async Task ValidateAndConsumeAsync_ValidCode_ReturnsTrueAndDeletesRow()
    {
        // Seed a user and a non-expired code
        _db.Users.Add(new User { Id = 3, Email = "c@c.com", PasswordHash = "hash" });
        _db.TwoFactorCodes.Add(new TwoFactorCode
        {
            UserId = 3,
            Code = "654321",
            ExpiresAt = _now.DateTime.AddMinutes(5)
        });
        _db.SaveChanges();

        var service = CreateService();
        var result = await service.ValidateAndConsumeAsync(3, "654321");

        Assert.True(result);

        // Row must have been deleted
        var rowStillExists = await _db.TwoFactorCodes.AnyAsync(t => t.UserId == 3 && t.Code == "654321");
        Assert.False(rowStillExists);
    }

    [Fact]
    public async Task ValidateAndConsumeAsync_SecondUse_ReturnsFalse()
    {
        // Seed a user; generate a code via the service
        _db.Users.Add(new User { Id = 4, Email = "d@d.com", PasswordHash = "hash" });
        _db.SaveChanges();

        var service = CreateService();
        var code = await service.GenerateAndStoreAsync(4);

        // First use should succeed
        var firstResult = await service.ValidateAndConsumeAsync(4, code);
        Assert.True(firstResult);

        // Second use with the same code must fail (row was deleted)
        var secondResult = await service.ValidateAndConsumeAsync(4, code);
        Assert.False(secondResult);
    }

    public void Dispose() => _db.Dispose();
}
