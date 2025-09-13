using System;
using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WebhookFortress.Abstractions;
using WebhookFortress.Models;

namespace WebhookFortress.Storage;

public class InMemoryWebhookStorage : IWebhookStorage
{
    private readonly ConcurrentDictionary<string, WebhookRequest> _storage = new();
    private readonly ILogger<InMemoryWebhookStorage> _logger;
    private readonly WebhookOptions _options;

    public InMemoryWebhookStorage(ILogger<InMemoryWebhookStorage> logger, IOptions<WebhookOptions> options)
    {
        _logger = logger;
        _options = options.Value;
    }

    public Task<bool> HasBeenProcessedAsync(string webhookId, CancellationToken cancellationToken = default)
    {
        var exists = _storage.ContainsKey(webhookId);

        if (_options.EnableDetailedLogging)
        {
            _logger.LogDebug("Checked webhook ID {WebhookId}: {Exists}", webhookId, exists);
        }

        return Task.FromResult(exists);
    }

    public Task<bool> StoreAsync(WebhookRequest webhookRequest, CancellationToken cancellationToken = default)
    {
        var added = _storage.TryAdd(webhookRequest.Id, webhookRequest);

        if (added)
        {
            _logger.LogInformation("Stored new webhook {WebhookId} from {Source}",
                webhookRequest.Id, webhookRequest.Source ?? "unknown");
        }
        else
        {
            _logger.LogWarning("Attempted to store duplicate webhook {WebhookId}", webhookRequest.Id);
        }

        return Task.FromResult(added);
    }

    public Task<WebhookRequest?> GetAsync(string webhookId, CancellationToken cancellationToken = default)
    {
        _storage.TryGetValue(webhookId, out var webhook);

        if (_options.EnableDetailedLogging)
        {
            _logger.LogDebug("Retrieved webhook {WebhookId}: {Found}",
                webhookId, webhook != null);
        }

        return Task.FromResult(webhook);
    }

    public Task UpdateAsync(WebhookRequest webhookRequest, CancellationToken cancellationToken = default)
    {
        _storage.AddOrUpdate(webhookRequest.Id, webhookRequest, (key, existing) => webhookRequest);

        if (_options.EnableDetailedLogging)
        {
            _logger.LogDebug("Updated webhook {WebhookId}", webhookRequest.Id);
        }

        return Task.CompletedTask;
    }

    public Task<int> CleanupExpiredAsync(DateTimeOffset olderThan, CancellationToken cancellationToken = default)
    {
        var expiredKeys = new List<string>();

        foreach (var kvp in _storage)
        {
            if (kvp.Value.ReceivedAt < olderThan)
            {
                expiredKeys.Add(kvp.Key);
            }
        }

        var removedCount = 0;
        foreach (var key in expiredKeys)
        {
            if (_storage.TryRemove(key, out _))
            {
                removedCount++;
            }
        }

        if (removedCount > 0)
        {
            _logger.LogInformation("Cleaned up {Count} expired webhooks older than {Timestamp}",
                removedCount, olderThan);
        }

        return Task.FromResult(removedCount);
    }

    public Task<IEnumerable<WebhookRequest>> GetPendingRetriesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var pendingRetries = _storage.Values
            .Where(w => !w.IsProcessed
                       && w.AttemptCount < _options.MaxRetryAttempts
                       && w.ReceivedAt.Add(_options.RetryDelay) <= now)
            .ToList();

        if (_options.EnableDetailedLogging && pendingRetries.Any())
        {
            _logger.LogDebug("Found {Count} webhooks pending retry", pendingRetries.Count);
        }

        return Task.FromResult<IEnumerable<WebhookRequest>>(pendingRetries);
    }

    public StorageStats GetStats()
    {
        var webhooks = _storage.Values.ToList();
        return new StorageStats
        {
            TotalCount = webhooks.Count,
            ProcessedCount = webhooks.Count(w => w.IsProcessed),
            PendingCount = webhooks.Count(w => !w.IsProcessed),
            FailedCount = webhooks.Count(w => !w.IsProcessed && w.AttemptCount >= _options.MaxRetryAttempts),
            OldestWebhook = webhooks.MinBy(w => w.ReceivedAt)?.ReceivedAt,
            NewestWebhook = webhooks.MaxBy(w => w.ReceivedAt)?.ReceivedAt
        };
    }
}

public class StorageStats
{
    public int TotalCount { get; set; }
    public int ProcessedCount { get; set; }
    public int PendingCount { get; set; }
    public int FailedCount { get; set; }
    public DateTimeOffset? OldestWebhook { get; set; }
    public DateTimeOffset? NewestWebhook { get; set; }
}
