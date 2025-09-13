using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using System.Text.Json;
using WebhookFortress.Extensions;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi.Models;
using Microsoft.OpenApi.Any;


var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddWebhookFortress(builder.Configuration);

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI();

app.MapGet("/", () => Results.Redirect("/swagger"));

app.UseWebhookFortress("/webhooks");

app.MapPost("/webhooks/stripe", (
    [FromBody] System.Text.Json.JsonElement payload,
    [FromHeader(Name = "X-Webhook-Id")] string? id,
    [FromHeader(Name = "X-Hub-Signature-256")] string? sig
) =>
{
    return Results.Ok(new { status = "processed_by_app", id, sig });
});



app.Run();
