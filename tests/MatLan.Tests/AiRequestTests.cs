using System.Net;
using System.Text;
using System.Text.Json;
using MatLan.Services.Ai;

namespace MatLan.Tests;

/// <summary>What goes to a model, so that the real ones take it.</summary>
public sealed class AiRequestTests
{
    [Fact]
    public void The_last_message_of_the_person_asks_for_JSON_and_the_messages_given_stay_as_they_are()
    {
        var photo = new AiAttachment { Name = "photo" };
        var spoken = AiMessage.User("Un café, por favor.");
        spoken.Attachments.Add(photo);
        AiMessage[] given = [AiMessage.System("Answer as JSON."), AiMessage.User("Hola"), AiMessage.Assistant("¿Qué desea?"), spoken];
        var sent = AiService.AskForJson(given);
        Assert.Equal(["system", "user", "assistant", "user"], sent.Select(m => m.Role));
        Assert.Equal("Hola", sent[1].Content);
        Assert.StartsWith("Un café, por favor.\n", sent[3].Content, StringComparison.Ordinal);
        Assert.Contains("JSON", sent[3].Content, StringComparison.Ordinal);
        Assert.Same(photo, Assert.Single(sent[3].Attachments));
        Assert.Equal("Un café, por favor.", spoken.Content);
    }

    [Fact]
    public async Task A_virtual_model_without_a_provider_is_asked_only_once()
    {
        var calls = 0;
        using var http = new HttpClient(new Stub(_ =>
        {
            calls++;
            return (HttpStatusCode.ServiceUnavailable, "{\"error\":{\"message\":\"The model 'vision' has no provider yet.\"}}");
        }));
        var answer = await ChatCompletionsClient.CompleteAsync(http, "http://ai.test/v1", "k", "vision", new AiRequest { Messages = [AiMessage.User("json")], Json = true }, 100, null, CancellationToken.None, 5);
        Assert.False(answer.Ok);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task The_request_has_the_model_the_messages_and_JSON_mode()
    {
        JsonElement? body = null;
        using var http = new HttpClient(new Stub(text =>
        {
            body = JsonDocument.Parse(text).RootElement.Clone();
            return (HttpStatusCode.OK, "{\"choices\":[{\"message\":{\"role\":\"assistant\",\"content\":\"{\\\"reply\\\":\\\"Hola\\\"}\"},\"finish_reason\":\"stop\"}]}");
        }));
        var answer = await ChatCompletionsClient.CompleteAsync(http, "http://ai.test/v1", "k", "default", new AiRequest { Messages = AiService.AskForJson([AiMessage.System("s"), AiMessage.User("u")]), Json = true }, 100, null, CancellationToken.None, 5);
        Assert.True(answer.Ok, answer.Error);
        Assert.Equal("{\"reply\":\"Hola\"}", answer.Text);
        Assert.Equal("default", body!.Value.GetProperty("model").GetString());
        Assert.Equal("json_object", body.Value.GetProperty("response_format").GetProperty("type").GetString());
        Assert.Contains("JSON", body.Value.GetProperty("messages")[1].GetProperty("content").GetString(), StringComparison.Ordinal);
    }

    private sealed class Stub(Func<string, (HttpStatusCode Status, string Body)> answer) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var (status, body) = answer(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }
}
