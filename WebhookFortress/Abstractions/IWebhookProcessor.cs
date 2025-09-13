using WebhookFortress.Models;

namespace WebhookFortress.Abstractions;

public interface IWebhookProcessor
{
    bool CanProcess(WebhookRequest webhookRequest);


    Task<WebhookProcessingResult> ProcessAsync(WebhookRequest webhookRequest, CancellationToken cancellationToken = default);
}

public class WebhookProcessingResult
{
    public bool IsSuccess { get; set; }

    public string? ErrorMessage { get; set; }

    public bool ShouldRetry { get; set; } = true;

    public Dictionary<string, object> Context { get; set; } = new();

    public static WebhookProcessingResult Success(Dictionary<string, object>? context = null)
    {
        return new WebhookProcessingResult
        {
            IsSuccess = true,
            Context = context ?? new()
        };
    }

    public static WebhookProcessingResult Failure(string errorMessage, bool shouldRetry = true, Dictionary<string, object>? context = null)
    {
        return new WebhookProcessingResult
        {
            IsSuccess = false,
            ErrorMessage = errorMessage,
            ShouldRetry = shouldRetry,
            Context = context ?? new()
        };
    }
}