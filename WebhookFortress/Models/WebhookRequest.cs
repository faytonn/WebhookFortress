namespace WebhookFortress.Models;


public class WebhookRequest
{

    public string Id { get; set; } = string.Empty;

    public string Method { get; set; } = string.Empty;

    public string Path { get; set; } = string.Empty;

 
    public Dictionary<string, string[]> Headers { get; set; } = new();

    public string Body { get; set; } = string.Empty;

    public string ContentType { get; set; } = string.Empty;

    public DateTimeOffset ReceivedAt { get; set; } = DateTimeOffset.UtcNow;

    public string? Source { get; set; }

    public bool IsProcessed { get; set; }

    public int AttemptCount { get; set; } = 1;

    public string? LastError { get; set; }

    public string? GetHeaderValue(string headerName)
    {
        var key = Headers.Keys.FirstOrDefault(k =>
            string.Equals(k, headerName, StringComparison.OrdinalIgnoreCase));

        return key != null && Headers[key].Length > 0 ? Headers[key][0] : null;
    }

    public string[] GetHeaderValues(string headerName)
    {
        var key = Headers.Keys.FirstOrDefault(k =>
            string.Equals(k, headerName, StringComparison.OrdinalIgnoreCase));

        return key != null ? Headers[key] : Array.Empty<string>();
    }
}
