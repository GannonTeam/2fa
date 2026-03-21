namespace Backend.Settings;

public class VerifyRateLimitSettings
{
    public int MaxFailedAttempts { get; set; } = 10;
    public int WindowMinutes    { get; set; } = 10;
}
