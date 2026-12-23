using System.Net;
using MatLan.Data;
using MatLan.Services.Ai;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MatLan.Tests;

/// <summary>The helpers of the profile page: a saved key only ever goes to the saved address of its profile.</summary>
public sealed class AiAdminTests
{
    /// <summary>Answers every request with one model and remembers where it went and with which key.</summary>
    private sealed class Recorder : HttpMessageHandler
    {
        public List<(Uri? Url, string? Authorization)> Calls { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls.Add((request.RequestUri, request.Headers.Authorization?.ToString()));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"data":[{"id":"m1"}]}""") });
        }
    }

    [DbFact]
    public async Task A_saved_key_is_never_sent_to_another_address()
    {
        await using var database = await TestDatabase.CreateAsync();
        var db = database.Db;
        var admin = (await database.AddUserAsync("Admin", UserRole.Admin)).Id;
        var data = Path.Combine(Path.GetTempPath(), "matlan-ai-" + Guid.NewGuid().ToString("N"));
        var recorder = new Recorder();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["DataDirectory"] = data }).Build());
        services.AddDataProtection().SetApplicationName("MatLan.Tests");
        services.AddSingleton<AiSecretStore>();
        services.AddHttpClient("ai").ConfigurePrimaryHttpMessageHandler(() => recorder);
        await using var provider = services.BuildServiceProvider();
        try
        {
            var profile = new AiProfile { Name = "Own", Provider = AiProvider.OpenAiCompatible, BaseUrl = "https://models.example.com/v1", Model = "m1", CreateUserId = admin };
            db.AiProfiles.Add(profile);
            await db.SaveChangesAsync();
            await provider.GetRequiredService<AiSecretStore>().SaveAsync(profile.SecretToken, AiSecretStore.ApiKey, "saved-secret");
            var context = new AiContext(db, provider, admin);

            // another address without a typed key: refused, nothing sent
            var (models, error) = await AiAdmin.ModelsAsync(context, profile.Id, AiProvider.OpenAiCompatible, "https://evil.example/v1", null);
            Assert.Null(models);
            Assert.NotNull(error);
            Assert.Empty(recorder.Calls);

            // the saved address takes the saved key; another address takes only a typed one
            (models, _) = await AiAdmin.ModelsAsync(context, profile.Id, AiProvider.OpenAiCompatible, "https://models.example.com/v1/", null);
            Assert.Equal("m1", Assert.Single(models!).Id);
            Assert.Equal("Bearer saved-secret", recorder.Calls[^1].Authorization);
            Assert.StartsWith("https://models.example.com/", recorder.Calls[^1].Url!.ToString(), StringComparison.Ordinal);
            await AiAdmin.ModelsAsync(context, profile.Id, AiProvider.OpenAiCompatible, "https://other.example/v1", "typed-key");
            Assert.Equal("Bearer typed-key", recorder.Calls[^1].Authorization);
            Assert.StartsWith("https://other.example/", recorder.Calls[^1].Url!.ToString(), StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(data, recursive: true);
        }
    }
}
