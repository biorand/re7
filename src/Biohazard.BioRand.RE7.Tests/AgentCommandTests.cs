using Biohazard.BioRand.RE7.Commands;
using IntelOrca.Biohazard.BioRand;
using System.Text;

namespace Biohazard.BioRand.RE7.Tests;

public class AgentCommandTests {
    [Fact]
    public void ClientIdAndSecret_SignInAsApp() {
        var headers = GetHeaders(clientId: "id", clientSecret: "secret", apiKey: null);
        Assert.Equal("Basic", headers.Authorization!.Scheme);
        Assert.Equal("id:secret", Encoding.UTF8.GetString(Convert.FromBase64String(headers.Authorization.Parameter!)));
        Assert.False(headers.Contains("X-API-KEY"));
    }

    [Fact]
    public void ClientIdAndSecret_AreUsedInsteadOfOldKey() {
        var headers = GetHeaders(clientId: "id", clientSecret: "secret", apiKey: "old");
        Assert.Equal("Basic", headers.Authorization!.Scheme);
        Assert.False(headers.Contains("X-API-KEY"));
    }

    [Fact]
    public void OldKeyAlone_IsSentInItsOldHeader() {
        var headers = GetHeaders(clientId: null, clientSecret: null, apiKey: "old");
        Assert.Null(headers.Authorization);
        Assert.Equal("old", Assert.Single(headers.GetValues("X-API-KEY")));
    }

    private static System.Net.Http.Headers.HttpRequestHeaders GetHeaders(
        string? clientId, string? clientSecret, string? apiKey) {
        var agent = AgentCommand.CreateAgent(new AgentCommand.Settings {
            Host = "http://localhost",
            ClientId = clientId,
            ClientSecret = clientSecret,
            ApiKey = apiKey,
            InputPath = "input.pak",
            Beta = false
        }, 1, new Handler());
        return AgentCommand.GetHttpClient(agent).DefaultRequestHeaders;
    }

    private sealed class Handler : IRandomizerAgentHandler {
        public string BuildVersion => "";
        public IntelOrca.Biohazard.BioRand.RandomizerConfigurationDefinition ConfigurationDefinition => new();
        public RandomizerConfiguration DefaultConfiguration => new();
        public Task<bool> CanGenerateAsync(RandomizerAgent.QueueResponseItem queueItem) => Task.FromResult(false);
        public Task<IntelOrca.Biohazard.BioRand.RandomizerOutput> GenerateAsync(
            RandomizerAgent.QueueResponseItem queueItem, RandomizerInput input)
            => throw new NotSupportedException();
        public void LogInfo(string message) { }
        public void LogError(Exception ex, string message) { }
    }
}
