using Microsoft.AspNetCore.Builder;
using WebhookFortress.Middleware;

namespace WebhookFortress.Extensions
{
    public static class ApplicationBuilderExtensions
    {

        public static IApplicationBuilder UseWebhookFortress(this IApplicationBuilder app, string? pathPrefix = null)
        {
            if (!string.IsNullOrWhiteSpace(pathPrefix))
            {
                app.UseWhen(
                    ctx => ctx.Request.Path.StartsWithSegments(pathPrefix, StringComparison.OrdinalIgnoreCase),
                    branch => branch.UseMiddleware<WebhookDeduplicationMiddleware>());
            }
            else
            {
                app.UseMiddleware<WebhookDeduplicationMiddleware>();
            }

            return app;
        }
    }
}
