namespace StudyTracker.API.Security;

public static class LoginProtection
{
    public const string RateLimitPolicy = "login";
    public const int MaxFailedAttempts = 5;
    public const int LockoutMinutes = 5;
    public const int RequestsPerMinute = 10;
}
