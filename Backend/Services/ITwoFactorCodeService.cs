namespace Backend.Services;

public interface ITwoFactorCodeService
{
    Task<string> GenerateAndStoreAsync(int userId);
    Task<bool> ValidateAndConsumeAsync(int userId, string code);
}
