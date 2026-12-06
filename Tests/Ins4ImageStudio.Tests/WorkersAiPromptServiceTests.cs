using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ins4ImageStudio.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Ins4ImageStudio.Tests;

public sealed class WorkersAiPromptServiceTests
{
    private const string Model = "@cf/google/gemma-4-26b-a4b-it";
    private const string Reply = """
        {"scene":"Studio","category":"Accessories","item":"Bag","combined":["Leather hero","Detail","Side","Macro"],"solo":[["Leather front","Stitching detail"]]}
        """;

    [Fact]
    public async Task Compact_reply_traverses_the_real_planner_without_a_live_provider()
    {
        using var wire = new FakeWorkersAi("stop");
        using var client = new HttpClient(wire);
        var plan = await CreatePlan(client);
        Assert.Equal(1, wire.RequestCount);
        Assert.Equal(6, plan.Shots.Count);
        Assert.Contains("Leather hero", plan.Shots[0].Prompt);
        Assert.Contains("Strict continuity", plan.Shots[0].Prompt);
        Assert.Equal(2, plan.Shots.Count(s => s.BrandMark));
        Assert.Single(plan.IndividualProducts);
    }

    [Fact]
    public async Task Truncation_does_not_retry_or_return_a_partial_plan()
    {
        using var wire = new FakeWorkersAi("length");
        using var client = new HttpClient(wire);
        var error = await Assert.ThrowsAsync<ImageProviderException>(() => CreatePlan(client));
        Assert.Equal(502, error.HttpStatusCode);
        Assert.Equal(1, wire.RequestCount);
    }

    private static Task<ImagePromptPlan> CreatePlan(HttpClient client)
    {
        var settings = JsonSerializer.Deserialize<RuntimeAiSettingsSnapshot>(JsonSerializer.Serialize(new
        {
            PromptProvider = "OpenAI-Compatible",
            PromptModel = Model,
            PromptBaseUrl = "https://api.cloudflare.com/client/v4/accounts/sample/ai/v1",
            PromptApiKey = "test-only"
        }))!;
        var planner = new ImagePromptPlanningService(new ClientFactory(client), new RuntimeSettings(settings),
            new ConfigurationBuilder().Build(), NullLogger<ImagePromptPlanningService>.Instance);
        return planner.CreateAsync("leather bag", null, null, [], null, [], [], null, null, false, false, CancellationToken.None);
    }

    private sealed class ClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name)
        {
            Assert.Equal("openai-compatible", name);
            return client;
        }
    }

    private sealed class RuntimeSettings(RuntimeAiSettingsSnapshot settings) : IRuntimeAiSettingsService
    {
        public Task<RuntimeAiSettingsSnapshot> GetAsync(CancellationToken cancellationToken) => Task.FromResult(settings);
        public Task SaveAsync(RuntimeAiSettingsUpdate update, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task SaveAdminAsync(AdminRuntimeSettingsUpdate update, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class FakeWorkersAi(string finishReason) : HttpMessageHandler
    {
        public int RequestCount { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestCount++;
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("https://api.cloudflare.com/client/v4/accounts/sample/ai/v1/chat/completions", request.RequestUri!.AbsoluteUri);
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            Assert.Equal(Model, json.RootElement.GetProperty("model").GetString());
            Assert.Equal(1250, json.RootElement.GetProperty("max_tokens").GetInt32());
            Assert.Contains("compact valid JSON", json.RootElement.GetProperty("messages")[0].GetProperty("content").GetString());
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { choices = new[] { new { finish_reason = finishReason, message = new { content = Reply } } } })
            };
        }
    }
}