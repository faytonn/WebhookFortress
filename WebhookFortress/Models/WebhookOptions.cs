namespace WebhookFortress.Models;


public class WebhookOptions
{

    public const string SectionName = "WebhookFortress";

    public TimeSpan DeduplicationWindow { get; set; } = TimeSpan.FromHours(24);

    public long MaxBodySize { get; set; } = 5 * 1024 * 1024; // 5MB

    public bool EnableSignatureVerification { get; set; } = true;

    public string SignatureHeaderName { get; set; } = "X-Hub-Signature-256";

    public string? SignatureSecret { get; set; }

    public string? IdHeaderName { get; set; }

    public bool IncludeHeadersInHash { get; set; } = false;

    public HashSet<string> ExcludedHeaders { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        "Date",
        "X-Request-Id",
        "X-Trace-Id",
        "User-Agent"
    };

    public int MaxRetryAttempts { get; set; } = 3;

    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromMinutes(5);

    public bool EnableDetailedLogging { get; set; } = false;

    public HashSet<string> WebhookPaths { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
