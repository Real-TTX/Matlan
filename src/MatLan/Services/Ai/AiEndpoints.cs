using System.Text.Json;
using MatLan.Data;
using MatLan.Services.Learning;

namespace MatLan.Services.Ai;

/// <summary>
/// The JSON addresses of the profile page for administrators: the models of a provider and the state of a ChatGPT sign-in (checked in <see cref="AiAdmin"/>). A key typed into
/// the page goes as a header, never in the address. What the AI does for learners is in <c>Services.Learning.LearnEndpoints</c>.
/// </summary>
public static class AiEndpoints
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static void MapAiEndpoints(this IEndpointRouteBuilder app)
    {
        // a POST with the antiforgery header: it calls the provider with a saved key, so no link and no foreign page may start it
        app.MapPost("/live/ai/models", async (AiProvider provider, long? id, string? baseUrl, HttpContext http, AppDbContext db, CurrentUser me) =>
        {
            var (models, error) = await AiAdmin.ModelsAsync(new AiContext(db, http.RequestServices, me.RequiredId), id, provider, baseUrl, http.Request.Headers["X-Ai-Key"].ToString(), http.RequestAborted);
            http.Response.Headers.CacheControl = "no-store";
            return Results.Json(new { models = models?.Select(m => new { m.Id, m.Name, m.Free }), error }, Json);
        }).AddEndpointFilter(LearnEndpoints.Antiforgery);

        app.MapGet("/live/ai/profiles/{id:long}/chatgpt", async (long id, HttpContext http, AppDbContext db, CurrentUser me) =>
        {
            var status = await AiAdmin.ChatGptStatusAsync(new AiContext(db, http.RequestServices, me.RequiredId), id, poll: true, http.RequestAborted);
            http.Response.Headers.CacheControl = "no-store";
            return status is null ? Results.NotFound() : Results.Json(ChatGptAccount.StatusJson(status), Json);
        });
    }
}
