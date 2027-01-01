using IntelOrca.Biohazard.BioRand;
using Spectre.Console;
using Spectre.Console.Cli;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Biohazard.BioRand.RE7.Commands;

internal sealed class AgentCommand : AsyncCommand<AgentCommand.Settings> {
    internal const string ClientIdVariable = "BIORAND_CLIENT_ID";
    internal const string ClientSecretVariable = "BIORAND_CLIENT_SECRET";

    public sealed class Settings : CommandSettings {
        [Description("Host")]
        [CommandArgument(0, "<host>")]
        public required string Host { get; init; }

        [Description("Client ID of the app to run as. Defaults to the environment variable " + ClientIdVariable)]
        [CommandOption("--client-id")]
        public string? ClientId { get; init; }

        [Description("Client secret of the app. Defaults to the environment variable " + ClientSecretVariable +
                     ", which keeps it out of process lists")]
        [CommandOption("--client-secret")]
        public string? ClientSecret { get; init; }

        [Description("Old API key, only used when there is no client ID and secret")]
        [CommandOption("-k|--key")]
        public string? ApiKey { get; init; }

        [CommandOption("-i|--input")] public required string InputPath { get; init; }

        [CommandOption("-b|--beta")] public required bool Beta { get; init; }

        internal string? GetClientId() => GetOptionOrVariable(ClientId, ClientIdVariable);
        internal string? GetClientSecret() => GetOptionOrVariable(ClientSecret, ClientSecretVariable);

        private static string? GetOptionOrVariable(string? option, string variable)
            => string.IsNullOrEmpty(option) ? Environment.GetEnvironmentVariable(variable) : option;
    }

    public override ValidationResult Validate(CommandContext context, Settings settings) {
        var hasClientId = !string.IsNullOrEmpty(settings.GetClientId());
        var hasClientSecret = !string.IsNullOrEmpty(settings.GetClientSecret());
        if (hasClientId != hasClientSecret) {
            return ValidationResult.Error(hasClientId
                ? $"Client secret not specified. Use --client-secret or set {ClientSecretVariable}."
                : $"Client ID not specified. Use --client-id or set {ClientIdVariable}.");
        }

        if (!hasClientId && string.IsNullOrEmpty(settings.ApiKey)) {
            return ValidationResult.Error(
                $"No credentials specified. Set {ClientIdVariable} and {ClientSecretVariable}, or use --key.");
        }

        return base.Validate(context, settings);
    }

    public override async Task<int>
        ExecuteAsync(CommandContext context, Settings settings, CancellationToken token) {
        var gameId = await GetGameIdAsync(settings.Host, "re7")
                     ?? throw new Exception("re7 game moniker not found.");

        var agent = CreateAgent(settings, gameId, new RandomizerAgentHandler(settings.InputPath, settings.Beta));
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(token);
        ConsoleCancelEventHandler cancelHandler = (_, e) => {
            e.Cancel = true;
            cts.Cancel();
        };
        Console.CancelKeyPress += cancelHandler;
        try {
            await agent.RunAsync(cts.Token);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested) { }
        finally {
            Console.CancelKeyPress -= cancelHandler;
        }

        return 0;
    }

    internal static RandomizerAgent CreateAgent(Settings settings, int gameId, IRandomizerAgentHandler handler) {
        if (settings.GetClientId() is { Length: > 0 } clientId)
            return new RandomizerAgent(settings.Host, clientId, settings.GetClientSecret()!, gameId, handler);

        // The library no longer takes an API key, but the server still accepts one in its old header.
        // The agent sends the default headers of this client with every request, uploads included.
        var agent = new RandomizerAgent(settings.Host, "api-key", settings.ApiKey!, gameId, handler);
        var headers = GetHttpClient(agent).DefaultRequestHeaders;
        headers.Authorization = null;
        headers.Add("X-API-KEY", settings.ApiKey);
        return agent;
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_httpClient")]
    internal static extern ref HttpClient GetHttpClient(RandomizerAgent agent);

    private static async Task<int?> GetGameIdAsync(string uri, string moniker) {
        var client = new RandomizerClient(uri);
        var games = await client.GetGamesAsync();
        var game = games.FirstOrDefault(x => x.Moniker == moniker);
        return game?.Id;
    }

    private class RandomizerAgentHandler(string gameInputPath, bool beta) : IRandomizerAgentHandler {
        public string BuildVersion => RandomizerExecutor.BuildVersion;
        public RandomizerConfigurationDefinition ConfigurationDefinition => RandomizerExecutor.ConfigurationDefinition;
        public RandomizerConfiguration DefaultConfiguration => RandomizerExecutor.DefaultConfiguration;

        public Task<bool> CanGenerateAsync(RandomizerAgent.QueueResponseItem queueItem) {
            return Task.FromResult(true);
        }

        public Task<IntelOrca.Biohazard.BioRand.RandomizerOutput> GenerateAsync(
            RandomizerAgent.QueueResponseItem queueItem, RandomizerInput input) {
            var config = input.Configuration;

            // Special things for specific users
            if (beta) {
                if (!queueItem.UserTags.Contains("re7:tester")) {
                    throw new RandomizerUserException(
                        "The RE7 beta randomizer is currently only available to testers.");
                }
            }

            var specials = new List<string>();
            var userName = queueItem.UserName ?? "";
            if (userName.Equals("bawkbasoup", StringComparison.OrdinalIgnoreCase)) {
                specials.Add("bawk");
            }

            config["username"] = userName;
            config["tags"] = string.Join(",", queueItem.UserTags);
            config["special"] = string.Join(",", specials);

            var randomizer = new RandomizerExecutor(gameInputPath, new EmptyReporter());
            return Task.FromResult(randomizer.Randomize(input));
        }

        public void LogInfo(string message) =>
            AnsiConsole.MarkupLine($"[gray]{Timestamp} {Markup.Escape(message)}[/]");

        public void LogError(Exception ex, string message) =>
            AnsiConsole.MarkupLine(
                $"[red]{Timestamp} {Markup.Escape(message)} ({Markup.Escape(ex.Message)})[/]");

        private static string Timestamp => DateTime.Now.ToString("[[yyyy-MM-dd HH:mm]]");
    }
}
