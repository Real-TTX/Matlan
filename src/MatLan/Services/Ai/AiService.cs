using System.Globalization;
using System.Text.Json;
using MatLan.Data;
using MatLan.Localization;
using Microsoft.EntityFrameworkCore;

namespace MatLan.Services.Ai;

/// <summary>
/// One call of the AI with the boundary around it: switched on, the brake per address, the token budgets (all checked before anything is sent), the transport (the active profile, or the
/// profile being tested), one JSON object as the answer, read leniently, at most two nudges when the answer has another shape. Every step is written to the run; for a run
/// for a person only its size (what somebody learns and says in a conversation is nobody else's business).
/// </summary>
public static class AiService
{
    public static class Codes
    {
        public const string Disabled = "disabled";
        public const string NotConfigured = "not-configured";
        public const string Limit = "limit";
        public const string Failed = "failed";

        /// <summary>The model cannot read the pictures the action needs (a profile with a vision model fixes it).</summary>
        public const string NoVision = "no-vision";
    }

    /// <summary>
    /// What a run is asked: the action, the messages (system first), the field the JSON answer must have (alternatives separated by <c>|</c>: one of them is enough),
    /// who asks and from where. <c>NeedsAttachments</c>: an answer given without seeing the attached pictures (the model cannot read them) is useless.
    /// </summary>
    public sealed record Call(AiAction Action, IReadOnlyList<AiMessage> Messages, string RequiredField, long? UserId, string? Address, string? Prompt,
        long? ProfileId = null, bool NeedsAttachments = false);

    public sealed record Outcome(AiRun Run, JsonElement? Result, string? Error, string? Code = null)
    {
        public bool Ok => Error is null && Result is not null;
    }

    /// <summary>One way to reach a model.</summary>
    public sealed record Transport(string Name, string Model, Func<AiRequest, CancellationToken, Task<AiResponse>> Complete);

    public static async Task<Outcome> RunAsync(AppDbContext db, IServiceProvider services, Call call, CancellationToken ct = default)
    {
        var settings = await AiSettings.LoadAsync(db, ct);
        var limiter = services.GetRequiredService<AiRateLimiter>();
        var now = DateTime.UtcNow;
        var run = new AiRun
        {
            Action = call.Action,
            UserId = call.UserId,
            AddressHash = call.Address is null ? null : limiter.Hash(call.Address),
            StartDate = now,
            CreateUserId = call.UserId,
            Prompt = call.Action == AiAction.Test ? call.Prompt : null,
        };
        db.AiRuns.Add(run);
        var number = 0;
        void Step(AiStepKind kind, string text) => run.Steps.Add(new AiRunStep { Kind = kind, Text = text.Length > 60_000 ? text[..60_000] : text, Number = ++number, OccurredDate = DateTime.UtcNow, CreateUserId = call.UserId });

        async Task<Outcome> End(AiRunStatus status, string? error, string? code = null, JsonElement? result = null)
        {
            run.Status = status;
            run.Error = error is { Length: > 2000 } e ? e[..2000] : error;
            run.EndDate = DateTime.UtcNow;
            if (error is not null)
            {
                Step(AiStepKind.Warning, error);
            }

            await db.SaveChangesAsync(CancellationToken.None);
            return new Outcome(run, result, error, code);
        }

        // ---- before anything is sent ----
        if (!settings.Enabled && call.ProfileId is null)
        {
            return await End(AiRunStatus.Cancelled, Text.T("Ai.Disabled"), Codes.Disabled);
        }

        if (!limiter.TryTake(call.Address, settings.PerMinutePerAddress))
        {
            return await End(AiRunStatus.LimitReached, Text.T("Ai.Limit.Minute"), Codes.Limit);
        }

        if (await BudgetReasonAsync(db, settings, call.UserId, now, ct) is { } budget)
        {
            return await End(AiRunStatus.LimitReached, budget, Codes.Limit);
        }

        var transport = await TransportAsync(db, services, settings, call.ProfileId, ct, call.Action);
        if (transport is null)
        {
            return await End(AiRunStatus.Error, Text.T(call.ProfileId is null ? "Ai.NotConfigured" : "Ai.ProfileIncomplete"), Codes.NotConfigured);
        }

        run.ProfileName = transport.Name;
        run.Model = transport.Model;
        var messages = AskForJson(call.Messages);
        var fields = call.RequiredField.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        // the log of a person's run keeps only sizes: the administrators see what it cost, never what somebody wrote
        var personal = call.Action != AiAction.Test;
        Step(AiStepKind.Message, string.Join("\n\n---\n\n", messages.Select(m => $"[{m.Role}]\n" + (personal ? Size(m.Content) : m.Content) + AttachmentLine(m))));

        try
        {
            for (var attempt = 0; ; attempt++)
            {
                var response = await transport.Complete(new AiRequest { Messages = messages, Json = true, MaxTokens = settings.MaxTokens }, ct);
                var estimated = response.PromptTokens == 0 && response.CompletionTokens == 0;
                run.PromptTokens += estimated ? TokenEstimate.Of(messages) : response.PromptTokens;
                run.CompletionTokens += estimated ? TokenEstimate.Of(response.Text) : response.CompletionTokens;
                run.TokensEstimated |= estimated;
                run.Model = response.Model ?? run.Model;
                if (!response.Ok)
                {
                    return await End(AiRunStatus.Error, response.Error ?? Text.T("Ai.NoAnswer"), Codes.Failed);
                }

                Step(AiStepKind.Result, personal ? Size(response.Text) : response.Text ?? string.Empty);
                if (response.AttachmentsDropped && call.NeedsAttachments)
                {
                    // it answered without the picture it was asked about: nothing of that is worth storing
                    return await End(AiRunStatus.Error, Text.T("Ai.NoVision", run.Model ?? string.Empty), Codes.NoVision);
                }
                if (response.Note is { Length: > 0 } note)
                {
                    Step(AiStepKind.Warning, note);
                }

                // the first object with one of the required fields (a model may put a small object into a sentence before the real one)
                var found = LenientJson.Objects(response.Text).Take(4).Select(o => (JsonElement?)o).FirstOrDefault(o => fields.Any(f => o!.Value.TryGetProperty(f, out _)));
                if (found is { } o)
                {
                    if (!personal)
                    {
                        run.ResultJson = o.GetRawText();
                    }

                    return await End(AiRunStatus.Done, null, null, o);
                }

                if (response.Truncated)
                {
                    // cut off at the length cap: a nudge would only be cut off again
                    return await End(AiRunStatus.Stuck, Text.T("Ai.Truncated", settings.MaxTokens.ToString("N0", Languages.UiCulture(Languages.Current))), Codes.Failed);
                }

                if (attempt >= 2)
                {
                    return await End(AiRunStatus.Stuck, Text.T("Ai.WrongShape"), Codes.Failed);
                }

                messages.Add(AiMessage.Assistant(response.Text ?? string.Empty));
                messages.Add(AiMessage.User($"Answer with exactly ONE JSON object that has the field \"{fields[0]}\" – no other text, no Markdown."));
                Step(AiStepKind.Warning, "No JSON object with the required field: nudged.");
            }
        }
        catch (OperationCanceledException)
        {
            return await End(AiRunStatus.Cancelled, Text.T("Ai.Cancelled"), Codes.Failed);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            services.GetRequiredService<ILoggerFactory>().CreateLogger("Ai").LogWarning(ex, "AI run failed");
            return await End(AiRunStatus.Error, Text.T("Ai.Failed", ex.Message), Codes.Failed);
        }
    }

    /// <summary>The token budgets: all people per month, this person per day and per month. The sentence of the one that is used up, or null.</summary>
    private static async Task<string?> BudgetReasonAsync(AppDbContext db, AiSettings settings, long? userId, DateTime now, CancellationToken ct)
    {
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        if (settings.MonthlyTokens > 0 && await db.AiRuns.Where(r => r.StartDate >= monthStart).SumAsync(r => r.PromptTokens + r.CompletionTokens, ct) >= settings.MonthlyTokens)
        {
            return Text.T("Ai.Limit.AllMonth", settings.MonthlyTokens.ToString("N0", Languages.UiCulture(Languages.Current)));
        }

        if (userId is not { } uid)
        {
            return null;
        }

        if (settings.UserDailyTokens > 0 && await db.AiRuns.Where(r => r.UserId == uid && r.StartDate >= now.Date).SumAsync(r => r.PromptTokens + r.CompletionTokens, ct) >= settings.UserDailyTokens)
        {
            return Text.T("Ai.Limit.UserDay", settings.UserDailyTokens.ToString("N0", Languages.UiCulture(Languages.Current)));
        }

        if (settings.UserMonthlyTokens > 0 && await db.AiRuns.Where(r => r.UserId == uid && r.StartDate >= monthStart).SumAsync(r => r.PromptTokens + r.CompletionTokens, ct) >= settings.UserMonthlyTokens)
        {
            return Text.T("Ai.Limit.UserMonth", settings.UserMonthlyTokens.ToString("N0", Languages.UiCulture(Languages.Current)));
        }

        return null;
    }

    /// <summary>
    /// The messages with the wish for JSON in the last thing the person says: ChatGPT refuses JSON mode when only the instruction asks for it. The messages given stay as they are
    /// (a conversation is stored without this line).
    /// </summary>
    public static List<AiMessage> AskForJson(IReadOnlyList<AiMessage> messages)
    {
        var list = messages.ToList();
        var last = list.FindLastIndex(m => m.Role == "user");
        if (last >= 0)
        {
            list[last] = new AiMessage { Role = "user", Content = list[last].Content + "\n\n(Answer with one JSON object, as described.)", Attachments = list[last].Attachments };
        }

        return list;
    }

    /// <summary>For the log of a person's run: how long a text was, never the text.</summary>
    private static string Size(string? text) => $"({(text ?? string.Empty).Length.ToString("N0", CultureInfo.InvariantCulture)} characters, not kept)";

    /// <summary>For the log of a run: the names, types and sizes of the attachments of a message (never their content).</summary>
    private static string AttachmentLine(AiMessage m) => m.Attachments.Count == 0
        ? string.Empty
        : "\n[attachments: " + string.Join(", ", m.Attachments.Select(a => $"{a.Name} ({a.MediaType}, {a.Data.Length * 3 / 4 / 1024} KB)")) + "]";

    /// <summary>
    /// The transport of a call: the profile with this id (the one being tested, active or not), else the active profile when it is complete (a key, a ChatGPT sign-in),
    /// else the relay MatAi (the capability <c>ai.openai</c>: <c>MATAI_URL</c>, <c>MATAI_KEY</c>, <c>MATAI_MODEL</c>, the virtual model <c>vision</c> for a picture, the usual one when that has no provider). Null when there is none.
    /// An own connection always wins: the app works fully without the relay.
    /// </summary>
    public static async Task<Transport?> TransportAsync(AppDbContext db, IServiceProvider services, AiSettings settings, long? profileId, CancellationToken ct, AiAction action = AiAction.Test)
    {
        var profile = profileId is { } wanted
            ? await db.AiProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.Id == wanted, ct)
            : await db.AiProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.IsActive, ct);
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("Ai");
        var http = services.GetRequiredService<IHttpClientFactory>();
        if (profile is not null)
        {
            if (profile.Provider == AiProvider.ChatGpt)
            {
                var account = AiAdmin.Account(services, profile);
                if (await account.IsConnectedAsync(ct))
                {
                    return new Transport(profile.Name, profile.Model, (r, c) => account.CompleteAsync(profile.Model, r.Messages, c, r.OnDelta));
                }
            }
            else if (await services.GetRequiredService<AiSecretStore>().LoadAsync(profile.SecretToken, AiSecretStore.ApiKey, ct) is { Length: > 0 } key)
            {
                return new Transport(profile.Name, profile.Model, (r, c) =>
                    ChatCompletionsClient.CompleteAsync(http.CreateClient("ai"), profile.BaseUrl, key, profile.Model, r, settings.MaxTokens, m => logger.LogWarning("{Message}", m.Replace(key, "***")), c, settings.TimeoutSeconds));
            }

            if (profileId is not null)
            {
                return null;
            }
        }

        return await RelayAsync(services, settings, action, logger, ct);
    }

    /// <summary>The relay MatAi when the broker bound it (or an administrator entered it): an OpenAI-compatible gateway with virtual models.</summary>
    public static async Task<Transport?> RelayAsync(IServiceProvider services, AiSettings settings, AiAction action, ILogger logger, CancellationToken ct)
    {
        if (services.GetService<MatPlatform.MatBindings>() is not { } bindings)
        {
            return null;
        }

        var binding = await bindings.GetAsync(MatPlatform.MatCapabilities.AiOpenAi, ct);
        if (binding["url"] is not { } url || binding["key"] is not { } key)
        {
            return null;
        }

        var usual = binding["model"] ?? "default";
        var http = services.GetRequiredService<IHttpClientFactory>();
        Task<AiResponse> Ask(string model, AiRequest r, CancellationToken c)
            => ChatCompletionsClient.CompleteAsync(http.CreateClient("ai"), url.TrimEnd('/'), key, model, r, settings.MaxTokens, m => logger.LogWarning("{Message}", m.Replace(key, "***")), c, settings.TimeoutSeconds);

        // a picture goes to the model for pictures; a MatAi without one often has a usual model that can see as well (an answer without the picture is refused by the caller)
        return action == AiAction.FromImage
            ? new Transport("MatAi", "vision", async (r, c) => await Ask("vision", r, c) is { Ok: true } seen ? seen : await Ask(usual, r, c))
            : new Transport("MatAi", usual, (r, c) => Ask(usual, r, c));
    }

    /// <summary>Whether the AI can be offered at all: switched on and a complete active profile, or the relay.</summary>
    public static async Task<bool> IsAvailableAsync(AppDbContext db, IServiceProvider services, CancellationToken ct = default)
    {
        if (!(await AiSettings.LoadAsync(db, ct)).Enabled)
        {
            return false;
        }

        var profile = await db.AiProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.IsActive, ct);
        if (profile is not null && services.GetRequiredService<AiSecretStore>().Has(profile.SecretToken, profile.Provider == AiProvider.ChatGpt ? AiSecretStore.ChatGpt : AiSecretStore.ApiKey))
        {
            return true;
        }

        return services.GetService<MatPlatform.MatBindings>() is { } bindings && (await bindings.GetAsync(MatPlatform.MatCapabilities.AiOpenAi, ct)) is { } b && b["url"] is not null && b["key"] is not null;
    }

    /// <summary>Tests a profile (the button on its page): a short question, the answer as a sentence.</summary>
    public static async Task<(bool Ok, string Text)?> TestAsync(AiContext c, long profileId, string? address, CancellationToken ct = default)
    {
        if (!await Accounts.UserAdmin.IsAdminAsync(c.Db, c.ActorId, ct))
        {
            return null;
        }

        var messages = new[] { AiMessage.System("You test a connection. Answer with one JSON object {\"message\": \"...\"} that says in a few words that you can be reached."), AiMessage.User("Are you there?") };
        var outcome = await RunAsync(c.Db, c.Services, new Call(AiAction.Test, messages, "message", c.ActorId, address, "Test", profileId), ct);
        return outcome.Ok
            ? (true, Text.T("Ai.Test.Ok", outcome.Run.ProfileName, outcome.Run.Model, outcome.Result!.Value.GetProperty("message").ToString()))
            : (false, Text.T("Ai.Test.Failed", outcome.Error ?? string.Empty));
    }
}
