using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WebhookFortress.Abstractions;
using WebhookFortress.Models;

namespace WebhookFortress.Middleware;


public class WebhookDeduplicationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IWebhookStorage _storage;
    private readonly ISignatureValidator _signatureValidator;
    private readonly IEnumerable<IWebhookProcessor> _processors;
    private readonly ILogger<WebhookDeduplicationMiddleware> _logger;
    private readonly WebhookOptions _options;

    public WebhookDeduplicationMiddleware(
        RequestDelegate next,
        IWebhookStorage storage,
        ISignatureValidator signatureValidator,
        IEnumerable<IWebhookProcessor> processors,
        ILogger<WebhookDeduplicationMiddleware> logger,
        IOptions<WebhookOptions> options)
    {
        _next = next;
        _storage = storage;
        _signatureValidator = signatureValidator;
        _processors = processors;
        _logger = logger;
        _options = options.Value;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (!ShouldProcessRequest(context))
        {
            await _next(context);
            return;
        }

        try
        {
            var webhookRequest = await CreateWebhookRequestAsync(context);

            if (webhookRequest == null)
            {
                _logger.LogWarning("Failed to create webhook request from HTTP context");
                context.Response.StatusCode = 400;
                await context.Response.WriteAsync("Invalid webhook request");
                return;
            }

            if (await _storage.HasBeenProcessedAsync(webhookRequest.Id))
            {
                _logger.LogInformation("Duplicate webhook {WebhookId} ignored", webhookRequest.Id);
                context.Response.StatusCode = 200;
                await context.Response.WriteAsync("OK - Already processed");
                return;
            }

            if (_options.EnableSignatureVerification && !string.IsNullOrEmpty(_options.SignatureSecret))
            {
                var signature = webhookRequest.GetHeaderValue(_options.SignatureHeaderName);
                if (string.IsNullOrEmpty(signature) ||
                    !_signatureValidator.ValidateSignature(webhookRequest, _options.SignatureSecret, signature))
                {
                    _logger.LogWarning("Invalid signature for webhook {WebhookId}", webhookRequest.Id);
                    context.Response.StatusCode = 401;
                    await context.Response.WriteAsync("Unauthorized - Invalid signature");
                    return;
                }
            }

            if (!await _storage.StoreAsync(webhookRequest))
            {
                _logger.LogWarning("Failed to store webhook {WebhookId} - possible race condition", webhookRequest.Id);
                context.Response.StatusCode = 200;
                await context.Response.WriteAsync("OK - Already processed");
                return;
            }

            var processingResult = await ProcessWebhookAsync(webhookRequest);

            webhookRequest.IsProcessed = processingResult.IsSuccess;
            if (!processingResult.IsSuccess)
            {
                webhookRequest.LastError = processingResult.ErrorMessage;
                webhookRequest.AttemptCount++;
            }

            await _storage.UpdateAsync(webhookRequest);

            if (processingResult.IsSuccess)
            {
                context.Response.StatusCode = 200;
                await context.Response.WriteAsync("OK");
            }
            else
            {
                _logger.LogError("Failed to process webhook {WebhookId}: {Error}",
                    webhookRequest.Id, processingResult.ErrorMessage);

                context.Response.StatusCode = processingResult.ShouldRetry ? 500 : 400;
                await context.Response.WriteAsync($"Processing failed: {processingResult.ErrorMessage}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error in webhook middleware");
            context.Response.StatusCode = 500;
            await context.Response.WriteAsync("Internal server error");
        }
    }

    private bool ShouldProcessRequest(HttpContext context)
    {
        if (!string.Equals(context.Request.Method, "POST", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (_options.WebhookPaths.Any())
        {
            return _options.WebhookPaths.Contains(context.Request.Path);
        }

        return HasWebhookEndpointAttribute(context);
    }

    private bool HasWebhookEndpointAttribute(HttpContext context)
    {
      
        return true;
    }

    private async Task<WebhookRequest?> CreateWebhookRequestAsync(HttpContext context)
    {
        try
        {
            var request = context.Request;

            if (request.ContentLength > _options.MaxBodySize)
            {
                _logger.LogWarning("Webhook body size {Size} exceeds limit {Limit}",
                    request.ContentLength, _options.MaxBodySize);
                return null;
            }

            request.EnableBuffering();
            var body = await new StreamReader(request.Body).ReadToEndAsync();
            request.Body.Position = 0; 

            var headers = new Dictionary<string, string[]>();
            foreach (var header in request.Headers.Where(h => !_options.ExcludedHeaders.Contains(h.Key)))
            {
                headers[header.Key] = header.Value.ToArray();
            }

            var webhookId = ExtractWebhookId(headers, body, request.Path);

            var webhookRequest = new WebhookRequest
            {
                Id = webhookId,
                Method = request.Method,
                Path = request.Path,
                Headers = headers,
                Body = body,
                ContentType = request.ContentType ?? string.Empty,
                ReceivedAt = DateTimeOffset.UtcNow,
                Source = DetermineSource(headers, request.Path)
            };

            return webhookRequest;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create webhook request");
            return null;
        }
    }

    private string ExtractWebhookId(Dictionary<string, string[]> headers, string body, PathString path)
    {
        if (!string.IsNullOrEmpty(_options.IdHeaderName))
        {
            var headerKey = headers.Keys.FirstOrDefault(k =>
                string.Equals(k, _options.IdHeaderName, StringComparison.OrdinalIgnoreCase));

            if (headerKey != null && headers[headerKey].Length > 0)
            {
                return headers[headerKey][0];
            }
        }

        var commonIdHeaders = new[] { "X-Webhook-Id", "X-Event-Id", "Stripe-Event-Id", "X-GitHub-Delivery", "X-Telegram-Update-Id" };

        foreach (var headerName in commonIdHeaders)
        {
            var headerKey = headers.Keys.FirstOrDefault(k =>
                string.Equals(k, headerName, StringComparison.OrdinalIgnoreCase));

            if (headerKey != null && headers[headerKey].Length > 0)
            {
                return headers[headerKey][0];
            }
        }

        return GenerateContentHash(body, headers, path);
    }

    private string GenerateContentHash(string body, Dictionary<string, string[]> headers, PathString path)
    {
        var hashInput = new StringBuilder();
        hashInput.Append(path);
        hashInput.Append(body);

        if (_options.IncludeHeadersInHash)
        {
            foreach (var header in headers.OrderBy(h => h.Key))
            {
                hashInput.Append($"{header.Key}:{string.Join(",", header.Value)}");
            }
        }

        using var sha256 = SHA256.Create();
        var hash = sha256.ComputeHash(Encoding.UTF8.GetBytes(hashInput.ToString()));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private string? DetermineSource(Dictionary<string, string[]> headers, PathString path)
    {
        var pathString = path.Value?.ToLowerInvariant() ?? string.Empty;
        if (pathString.Contains("stripe")) return "stripe";
        if (pathString.Contains("github")) return "github";
        if (pathString.Contains("telegram")) return "telegram";

        var userAgent = headers.Keys
            .FirstOrDefault(k => string.Equals(k, "User-Agent", StringComparison.OrdinalIgnoreCase));

        if (userAgent != null && headers[userAgent].Length > 0)
        {
            var ua = headers[userAgent][0].ToLowerInvariant();
            if (ua.Contains("stripe")) return "stripe";
            if (ua.Contains("github")) return "github";
            if (ua.Contains("telegram")) return "telegram";
        }

        return null;
    }

    private async Task<WebhookProcessingResult> ProcessWebhookAsync(WebhookRequest webhookRequest)
    {
        var processor = _processors.FirstOrDefault(p => p.CanProcess(webhookRequest));

        if (processor == null)
        {
            _logger.LogWarning("No processor found for webhook {WebhookId} from source {Source}",
                webhookRequest.Id, webhookRequest.Source);
            return WebhookProcessingResult.Success();
        }

        return await processor.ProcessAsync(webhookRequest);
    }
}