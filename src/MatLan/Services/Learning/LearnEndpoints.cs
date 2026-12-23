using System.Text.Json;
using MatLan.Data;
using MatLan.Localization;
using MatLan.Services.Ai;
using Microsoft.AspNetCore.Antiforgery;
using QRCoder;

namespace MatLan.Services.Learning;

/// <summary>
/// The JSON addresses of the trainer, the lists and the conversations (<c>/live/…</c>, signed-in people only; the business layer checks every id, something a person may not see
/// answers 404). Every request that changes something carries the antiforgery token in the header <c>RequestVerificationToken</c>.
/// </summary>
public static class LearnEndpoints
{
    public const int MaxResults = 500;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static void MapLearnEndpoints(this IEndpointRouteBuilder app)
    {
        // ---- the trainer ----
        app.MapGet("/live/learn/package", async (string? source, long? deck, HttpContext http, AppDbContext db, CurrentUser me) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            if (await LearnerService.CurrentAsync(db, me.RequiredId, http.RequestAborted) is not { } learner)
            {
                return Results.NotFound();
            }

            var from = Enum.TryParse<StudySource>(source, ignoreCase: true, out var s) ? s : StudySource.Today;
            var package = await StudyService.PackageAsync(db, learner, from, deck, me.Today, http.RequestAborted);
            if (package is null)
            {
                return Results.NotFound();
            }

            var language = LearnLanguages.Get(learner.Language);
            return Results.Json(new
            {
                Learner = learner.Id,
                Language = new { language.Code, language.Voice, language.Letters, language.Name },
                Native = new { learner.NativeLanguage, LearnLanguages.Get(learner.NativeLanguage).Voice },
                Mode = learner.Mode == PracticeMode.Cards ? "cards" : "mixed",
                learner.Sound,
                package.Words,
                package.Pool,
                Day = await DayAsync(db, learner, me, http.RequestAborted),
            }, Json);
        });

        app.MapPost("/live/learn/results", async (ResultsBody body, HttpContext http, AppDbContext db, CurrentUser me) =>
        {
            if (body.Results is not { Length: > 0 and <= MaxResults })
            {
                return Results.BadRequest();
            }

            // the answers belong to the language they were given in, also when the person has switched since
            var learners = await LearnerService.ListAsync(db, me.RequiredId, http.RequestAborted);
            if (learners.FirstOrDefault(l => l.Id == body.Learner) is not { } learner)
            {
                return Results.NotFound();
            }

            var stored = await StudyService.RecordAsync(db, learner, body.Results, me.TimeZone, http.RequestAborted);
            return Results.Json(new { stored, Day = await DayAsync(db, learner, me, http.RequestAborted) }, Json);
        }).AddEndpointFilter(Antiforgery);

        app.MapPost("/live/words/{id:long}/mark", async (long id, MarkBody body, HttpContext http, AppDbContext db, CurrentUser me) =>
            await LearnerService.CurrentAsync(db, me.RequiredId, http.RequestAborted) is { } learner && await StudyService.MarkAsync(db, learner, id, body.Favorite, body.Known, http.RequestAborted) is { } card
                ? Results.Json(new { favorite = card.IsFavorite, known = card.IsKnown }, Json)
                : Results.NotFound()).AddEndpointFilter(Antiforgery);

        // a word of a conversation goes to the own list "From conversations"
        app.MapPost("/live/words/keep", async (KeepBody body, HttpContext http, AppDbContext db, CurrentUser me) =>
        {
            if (await LearnerService.CurrentAsync(db, me.RequiredId, http.RequestAborted) is not { } learner)
            {
                return Results.NotFound();
            }

            var kept = await DeckService.KeepAsync(db, learner, Text.T("Talk.List"), new WordInput(body.Term ?? string.Empty, body.Meaning ?? string.Empty), http.RequestAborted);
            return kept.Ok ? Results.Json(new { added = kept.Value }, Json) : Failure(new AssistFailure(kept.Error ?? Text.T("Words.Term.Required"), false));
        }).AddEndpointFilter(Antiforgery);

        // the QR code of the link of a list, only while the link works
        app.MapGet("/d/{token:guid}/qr.svg", async (Guid token, HttpContext http, AppDbContext db, InstanceService instance) =>
        {
            if (await DeckService.SharedAsync(db, token, http.RequestAborted) is null)
            {
                return Results.NotFound();
            }

            using var generator = new QRCodeGenerator();
            using var data = generator.CreateQrCode(await Links.DeckAsync(instance, http.Request, token), QRCodeGenerator.ECCLevel.M);
            http.Response.Headers.CacheControl = "private,max-age=300";
            http.Response.Headers.ContentSecurityPolicy = "default-src 'none'; style-src 'none'";
            return Results.Text(new SvgQRCode(data).GetGraphic(8, "#000000", "#ffffff", drawQuietZones: true), "image/svg+xml");
        }).AllowAnonymous();

        // ---- the help of the AI ----
        app.MapPost("/live/words/{id:long}/explain", async (long id, HttpContext http, AppDbContext db, CurrentUser me) =>
        {
            if (await LearnerService.CurrentAsync(db, me.RequiredId, http.RequestAborted) is not { } learner || await DeckService.WordAsync(db, learner, id, http.RequestAborted) is not { } word)
            {
                return Results.NotFound();
            }

            var (result, failure) = await WordAssistant.ExplainAsync(db, http.RequestServices, learner, word, Address(http), http.RequestAborted);
            return failure is null ? Results.Json(new { text = result!.Text, hook = result.Hook }, Json) : Failure(failure);
        }).AddEndpointFilter(Antiforgery);

        app.MapPost("/live/ai/word", async (TextBody body, HttpContext http, AppDbContext db, CurrentUser me) =>
        {
            if (await LearnerService.CurrentAsync(db, me.RequiredId, http.RequestAborted) is not { } learner)
            {
                return Results.NotFound();
            }

            var (result, failure) = await WordAssistant.CompleteAsync(db, http.RequestServices, learner, body.Text, Address(http), http.RequestAborted);
            return failure is null ? Results.Json(result!.Words[0], Json) : Failure(failure);
        }).AddEndpointFilter(Antiforgery);

        // words for a list, as a proposal: a pasted list or a file (no AI), a photo, a text or a topic (AI)
        app.MapPost("/live/words/propose", async (HttpContext http, AppDbContext db, CurrentUser me) =>
        {
            if (!http.Request.HasFormContentType || await LearnerService.CurrentAsync(db, me.RequiredId, http.RequestAborted) is not { } learner)
            {
                return Results.BadRequest();
            }

            var form = await http.Request.ReadFormAsync(http.RequestAborted);
            var text = form["text"].ToString();
            var file = form.Files.GetFile("file");
            if (file is { Length: > WordAssistant.MaxImageBytes })
            {
                return Failure(new AssistFailure(Text.T("Ai.Image.Invalid"), false));
            }

            byte[] bytes = [];
            if (file is not null)
            {
                using var buffer = new MemoryStream();
                await file.CopyToAsync(buffer, http.RequestAborted);
                bytes = buffer.ToArray();
            }

            var (proposal, failure) = form["kind"].ToString() switch
            {
                "photo" => await WordAssistant.FromImageAsync(db, http.RequestServices, learner, bytes, Address(http), http.RequestAborted),
                "text" => await WordAssistant.FromTextAsync(db, http.RequestServices, learner, text, Address(http), http.RequestAborted),
                "topic" => await WordAssistant.FromTopicAsync(db, http.RequestServices, learner, text, Address(http), http.RequestAborted),
                _ => FromList(bytes.Length > 0 ? System.Text.Encoding.UTF8.GetString(bytes) : text),
            };
            return failure is null ? Results.Json(proposal, Json) : Failure(failure);
        }).AddEndpointFilter(Antiforgery).DisableAntiforgery();

        app.MapPost("/live/talk/{id:long}", async (long id, TextBody body, HttpContext http, AppDbContext db, CurrentUser me) =>
        {
            if (await TalkService.GetAsync(db, me.RequiredId, id, http.RequestAborted) is not { } dialogue)
            {
                return Results.NotFound();
            }

            var (added, failure) = await TalkService.SayAsync(db, http.RequestServices, dialogue, body.Text, Address(http), http.RequestAborted);
            return failure is null ? Results.Json(new { messages = added }, Json) : Failure(failure);
        }).AddEndpointFilter(Antiforgery);
    }

    private static (WordProposal?, AssistFailure?) FromList(string text)
    {
        var words = DeckService.Parse(text);
        return words.Count == 0 ? (null, new AssistFailure(Text.T("Add.List.None"), false)) : (new WordProposal(string.Empty, words), null);
    }

    private static async Task<object> DayAsync(AppDbContext db, Learner learner, CurrentUser me, CancellationToken ct)
    {
        var day = await StudyService.DayAsync(db, learner, me.Today, ct);
        return new { day.Done, day.Goal, day.Due, day.NewLeft, day.Streak };
    }

    private static string? Address(HttpContext http) => http.Connection.RemoteIpAddress?.ToString();

    private static IResult Failure(AssistFailure failure)
        => Results.Json(new { error = failure.Message }, Json, statusCode: failure.Limit ? StatusCodes.Status429TooManyRequests : StatusCodes.Status422UnprocessableEntity);

    /// <summary>A request that changes something: the antiforgery token of the page is in the header.</summary>
    public static async ValueTask<object?> Antiforgery(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        try
        {
            await context.HttpContext.RequestServices.GetRequiredService<IAntiforgery>().ValidateRequestAsync(context.HttpContext);
        }
        catch (AntiforgeryValidationException)
        {
            return Results.Json(new { error = Text.T("Common.PageExpired"), expired = true }, Json, statusCode: StatusCodes.Status400BadRequest);
        }

        return await next(context);
    }

    public sealed record ResultsBody(long Learner, StudyResult[]? Results);

    public sealed record MarkBody(bool? Favorite, bool? Known);

    public sealed record TextBody(string? Text);

    public sealed record KeepBody(string? Term, string? Meaning);
}
