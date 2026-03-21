namespace Backend.Settings;

public class Fido2Settings
{
    public string ServerDomain { get; set; } = "localhost";
    public string ServerName { get; set; } = "2FA Digital Twin";
    public List<string> Origins { get; set; } = new();
    public int TimestampDriftTolerance { get; set; } = 300;
}
