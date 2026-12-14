using SmartBubble.AI;
using SmartBubble.Application;
using System.Net.Http;
using System.Text.Json;
using Xunit;

public class CapabilityTests
{
    readonly Protocol protocol = new();
    readonly Provider profile = new(Guid.NewGuid(), Vendor.OpenRouter, "test", Endpoints.Default(Vendor.OpenRouter), "fixture");
    [Theory]
    [InlineData(OutputMode.Text)]
    [InlineData(OutputMode.JsonObject)]
    [InlineData(OutputMode.ReadOnlyProposal)]
    public async Task FeaturesAreOptIn(OutputMode mode)
    {
        using var request = protocol.Build(profile, new("Return JSON", "Question", mode));
        using var doc = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
        Assert.Equal(mode == OutputMode.JsonObject, doc.RootElement.TryGetProperty("response_format", out _));
        Assert.Equal(mode == OutputMode.ReadOnlyProposal, doc.RootElement.TryGetProperty("tools", out _));
    }
    [Theory]
    [InlineData("library", Fault.None)]
    [InlineData("other", Fault.Unsupported)]
    public async Task ToolDeltasNeverExecute(string name, Fault expected)
    {
        var body = """
        data: {"choices":[{"delta":{"tool_calls":[{"index":0,"function":{"name":"NAME","arguments":"{"}}]}}]}

        data: {"choices":[{"delta":{"tool_calls":[{"index":0,"function":{"arguments":"}"}}]}}]}

        data: [DONE]
        """.Replace("NAME", name);
        using var response = new HttpResponseMessage { Content = new StringContent(body) };
        var result = await protocol.Read(profile, response, false, _ => throw new InvalidOperationException(), default);
        Assert.Equal(expected, result.Error);
        Assert.Equal(expected == Fault.None ? "library" : null, result.Proposal?.Id);
    }
    [Fact]
    public async Task TruncationDoesNotBecomeSuccess()
    {
        using var response = new HttpResponseMessage { Content = new StringContent("data: {\"choices\":[{\"delta\":{\"content\":\"partial\"}}]}\n") };
        Assert.Equal(Fault.Interrupted, (await protocol.Read(profile, response, false, _ => { }, default)).Error);
    }
    [Fact]
    public async Task GeminiCatalogFiltersUnsupportedModels()
    {
        using var response = new HttpResponseMessage { Content = new StringContent("""
        {"models":[{"name":"models/a","inputTokenLimit":1024,"supportedGenerationMethods":["generateContent"]},{"name":"models/b","supportedGenerationMethods":["embedContent"]}]}
        """) };
        var result = await protocol.Read(profile with { Kind = Vendor.Gemini }, response, true, _ => { }, default);
        Assert.Equal(new ModelInfo("a", 1024), Assert.Single(result.Models!));
    }
}
