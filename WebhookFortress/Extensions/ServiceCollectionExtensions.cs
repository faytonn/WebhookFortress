using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using WebhookFortress.Abstractions;
using WebhookFortress.Models;
using WebhookFortress.Storage;

namespace WebhookFortress.Extensions;


public static class ServiceCollectionExtensions
{

    public static IServiceCollection AddWebhookFortress(this IServiceCollection services, IConfiguration configuration)
    {
        return services.AddWebhookFortress(configuration.GetSection(WebhookOptions.SectionName));
    }

    public static IServiceCollection AddWebhookFortress(this IServiceCollection services, IConfigurationSection configurationSection)
    {
        services.Configure<WebhookOptions>(configurationSection);

        services.AddSingleton<ISignatureValidator, HmacSha256SignatureValidator>();
        services.AddSingleton<IWebhookStorage, InMemoryWebhookStorage>();

        return services;
    }


    public static IServiceCollection AddWebhookFortress(this IServiceCollection services, Action<WebhookOptions> configureOptions)
    {
        services.Configure(configureOptions);

        services.AddSingleton<ISignatureValidator, HmacSha256SignatureValidator>();
        services.AddSingleton<IWebhookStorage, InMemoryWebhookStorage>();

        return services;
    }


    public static IServiceCollection AddWebhookStorage<TStorage>(this IServiceCollection services)
        where TStorage : class, IWebhookStorage
    {
        services.AddSingleton<IWebhookStorage, TStorage>();
        return services;
    }

    public static IServiceCollection AddSignatureValidator<TValidator>(this IServiceCollection services)
        where TValidator : class, ISignatureValidator
    {
        services.AddSingleton<ISignatureValidator, TValidator>();
        return services;
    }

    public static IServiceCollection AddWebhookProcessor<TProcessor>(this IServiceCollection services)
        where TProcessor : class, IWebhookProcessor
    {
        services.AddScoped<IWebhookProcessor, TProcessor>();
        return services;
    }

    public static IServiceCollection AddWebhookProcessors(this IServiceCollection services, params Type[] processorTypes)
    {
        foreach (var processorType in processorTypes)
        {
            if (!typeof(IWebhookProcessor).IsAssignableFrom(processorType))
            {
                throw new ArgumentException($"Type {processorType.Name} does not implement IWebhookProcessor");
            }

            services.AddScoped(typeof(IWebhookProcessor), processorType);
        }

        return services;
    }
}


// Extension methods for configuring WebhookFortress middleware.
//public static class WebApplicationExtensions
//{
//    public static WebApplication UseWebhookFortress(this WebApplication app, string? pathPattern = null)
//    {
//        if (!string.IsNullOrEmpty(pathPattern))
//        {
//            app.Map(pathPattern, builder =>
//            {
//                builder.UseMiddleware<Middleware.WebhookDeduplicationMiddleware>();
//            });
//        }
//        else
//        {
//            app.UseMiddleware<Middleware.WebhookDeduplicationMiddleware>();
//        }

//        return app;
//    }
//}