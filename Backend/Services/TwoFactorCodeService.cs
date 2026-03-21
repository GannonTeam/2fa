using System.Security.Cryptography;
using Backend.Data;
using Backend.Models;
using Microsoft.EntityFrameworkCore;

namespace Backend.Services;

public class TwoFactorCodeService : ITwoFactorCodeService
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _clock;

    public TwoFactorCodeService(AppDbContext db, TimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<string> GenerateAndStoreAsync(int userId)
    {
        // Delete all existing codes for this user.
        var existingCodes = _db.TwoFactorCodes.Where(t => t.UserId == userId);
        _db.TwoFactorCodes.RemoveRange(existingCodes);

        // Generate a 6-digit cryptographically random code with zero-padding.
        string codeStr = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

        // Insert new code with 5-minute expiry.
        _db.TwoFactorCodes.Add(new TwoFactorCode
        {
            UserId = userId,
            Code = codeStr,
            ExpiresAt = _clock.GetUtcNow().UtcDateTime.AddMinutes(5)
        });

        await _db.SaveChangesAsync();

        return codeStr;
    }

    public async Task<bool> ValidateAndConsumeAsync(int userId, string code)
    {
        var now = _clock.GetUtcNow().UtcDateTime;

        var record = await _db.TwoFactorCodes.FirstOrDefaultAsync(t =>
            t.UserId == userId &&
            t.Code == code &&
            t.ExpiresAt > now);

        if (record == null)
            return false;

        _db.TwoFactorCodes.Remove(record);
        await _db.SaveChangesAsync();

        return true;
    }
}
