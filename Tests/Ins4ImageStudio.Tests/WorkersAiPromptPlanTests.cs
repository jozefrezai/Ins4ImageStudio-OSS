using Ins4ImageStudio.Services;
using Xunit;

namespace Ins4ImageStudio.Tests;

public sealed class WorkersAiPromptPlanTests
{
    private const string Valid = """
        {"scene":"Studio","category":"Accessories","item":"Bag","combined":["Hero","Detail","Side","Macro"],"solo":[["Front","Stitching"],["Wallet front","Wallet detail"]]}
        """;

    [Fact]
    public void Compact_plan_keeps_shot_order_and_brand_mark_rules()
    {
        var selection = new FullStylePromptSelection("Accessories", "Wallet", "Black");
        var plan = ImagePromptPlanningService.ParseCompactWorkersAiPlan("```json\n" + Valid + "\n```", [selection]);
        Assert.Equal(8, plan.Shots.Count);
        Assert.Equal(new[] { "Hero", "Detail", "Side", "Macro", "Front", "Stitching", "Wallet front", "Wallet detail" }, plan.Shots.Select(s => s.Prompt));
        Assert.Equal(new[] { 3, 5, 7 }, plan.Shots.Select((s, i) => (s.BrandMark, i)).Where(s => s.BrandMark).Select(s => s.i));
        Assert.Equal(new[] { 4, 6 }, plan.IndividualProducts.Select(x => x.StartIndex));
        Assert.Equal("Wallet", plan.IndividualProducts[1].Item);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"scene\":\"Studio\",\"category\":\"A\",\"item\":\"B\",\"combined\":[\"1\",\"2\",\"3\"],\"solo\":[[\"4\",\"5\"]]}")]
    [InlineData("{\"scene\":\"Studio\",\"category\":\"A\",\"item\":\"B\",\"combined\":[\"1\",\"2\",\"3\",\"4\"],\"solo\":[[\"5\",42]]}")]
    [InlineData("{\"scene\":\"Studio\",\"category\":\"A\",\"item\":\"B\",\"combined\":[\"1\",\"2\",\"3\",\"4\"],\"solo\":[[\"5\",\"6\"]]")]
    public void Malformed_plan_is_not_accepted_as_success(string reply)
    {
        Assert.Throws<ImageProviderException>(() =>
            ImagePromptPlanningService.ParseCompactWorkersAiPlan(reply, []));
    }

    [Theory]
    [InlineData("https://api.cloudflare.com/client/v4/accounts/sample/ai/v1", true)]
    [InlineData("https://api.cloudflare.com/client/v4/accounts/sample/ai/v1/", true)]
    [InlineData("https://api.cloudflare.com.example.com/client/v4/accounts/sample/ai/v1", false)]
    [InlineData("https://api.cloudflare.com:123/client/v4/accounts/sample/ai/v1", false)]
    [InlineData("https://api.cloudflare.com/client/v4/accounts/sample/ai/v1?query=1", false)]
    [InlineData("http://api.cloudflare.com/client/v4/accounts/sample/ai/v1", false)]
    public void Compact_mode_only_targets_real_workers_ai_endpoint(string url, bool expected)
    {
        Assert.Equal(expected, ImagePromptPlanningService.IsWorkersAiChatEndpoint(url));
    }
}