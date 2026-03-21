namespace Backend.Settings;

public class RateLimitSettings
{
    public int MaxFailedAttempts { get; set; } = 5;
    public int WindowMinutes { get; set; } = 15;
}
