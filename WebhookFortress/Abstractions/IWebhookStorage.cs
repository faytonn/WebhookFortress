using System;
using WebhookFortress.Models;

namespace WebhookFortress.Abstractions;

public interface IWebhookStorage
{

    Task<bool> HasBeenProcessedAsync(string webhookId, CancellationToken cancellationToken = default);

 
    Task<bool> StoreAsync(WebhookRequest webhookRequest, CancellationToken cancellationToken = default);

    Task<WebhookRequest?> GetAsync(string webhookId, CancellationToken cancellationToken = default);


    Task UpdateAsync(WebhookRequest webhookRequest, CancellationToken cancellationToken = default);


    Task<int> CleanupExpiredAsync(DateTimeOffset olderThan, CancellationToken cancellationToken = default);

    Task<IEnumerable<WebhookRequest>> GetPendingRetriesAsync(CancellationToken cancellationToken = default);
}
