using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;
using Xunit.Abstractions;
using Xunit.Sdk;

[assembly: TestFramework("BioRand.RE7.Tests.TestInfrastructure." + nameof(BioRand.RE7.Tests.TestInfrastructure.RunBudgetTestFramework), "BioRand.RE7.Tests")]

namespace BioRand.RE7.Tests.TestInfrastructure;

public sealed class RunBudgetTestFramework(IMessageSink diagnostics) : XunitTestFramework(diagnostics) {
    protected override ITestFrameworkExecutor CreateExecutor(AssemblyName assemblyName) =>
        new Executor(assemblyName, SourceInformationProvider, DiagnosticMessageSink);

    private sealed class Executor(AssemblyName assembly, ISourceInformationProvider source, IMessageSink diagnostics)
        : XunitTestFrameworkExecutor(assembly, source, diagnostics) {
        protected override async void RunTestCases(
            IEnumerable<IXunitTestCase> testCases, IMessageSink sink, ITestFrameworkExecutionOptions options) {
            using var runner = new LargestClassFirstRunner(TestAssembly, testCases, DiagnosticMessageSink,
                new BudgetReporter(sink, DiagnosticMessageSink), options);
            await runner.RunAsync();
        }
    }

    private sealed class LargestClassFirstRunner(
        ITestAssembly assembly, IEnumerable<IXunitTestCase> testCases, IMessageSink diagnostics, IMessageSink sink,
        ITestFrameworkExecutionOptions options)
        : XunitTestAssemblyRunner(assembly, testCases, diagnostics, sink, options) {
        protected override async Task AfterTestAssemblyStartingAsync() {
            await base.AfterTestAssemblyStartingAsync();
            TestCollectionOrderer = new LargestFirst(TestCases);
        }
    }

    private sealed class LargestFirst(IEnumerable<IXunitTestCase> testCases) : ITestCollectionOrderer {
        private readonly Dictionary<Guid, int> _testCount = testCases
            .GroupBy(testCase => testCase.TestMethod.TestClass.TestCollection.UniqueID)
            .ToDictionary(collection => collection.Key, collection => collection.Count());

        public IEnumerable<ITestCollection> OrderTestCollections(IEnumerable<ITestCollection> collections) =>
            collections.OrderByDescending(collection => _testCount.GetValueOrDefault(collection.UniqueID));
    }

    private sealed class BudgetReporter(IMessageSink inner, IMessageSink diagnostics) : LongLivedMarshalByRefObject, IMessageSink {
        private readonly RunBudget _budget = new(RunBudget.Limit, alert => diagnostics.OnMessage(new DiagnosticMessage(alert)));

        public bool OnMessage(IMessageSinkMessage message) {
            switch (message) {
                case ITestStarting starting:
                    _budget.Started(starting.Test.DisplayName);
                    break;
                case ITestFinished finished:
                    _budget.Finished(finished.Test.DisplayName, (double)finished.ExecutionTime);
                    break;
                case ITestAssemblyFinished:
                    _budget.Complete();
                    break;
            }

            return inner.OnMessage(message);
        }
    }
}

internal sealed class RunBudget : IDisposable {
    public static readonly TimeSpan Limit = TimeSpan.FromMinutes(5);

    private const int ReportedTests = 15;

    private readonly TimeSpan _limit;
    private readonly Action<string> _alert;
    private readonly long _started = Stopwatch.GetTimestamp();
    private readonly Timer _timer;
    private readonly ConcurrentDictionary<string, long> _running = new();
    private readonly ConcurrentBag<(string Name, double Seconds)> _finished = [];

    public RunBudget(TimeSpan limit, Action<string> alert) {
        _limit = limit;
        _alert = alert;
        _timer = new Timer(_ => Alert("is still going after"), null, limit, Timeout.InfiniteTimeSpan);
    }

    public void Started(string test) => _running[test] = Stopwatch.GetTimestamp();

    public void Finished(string test, double seconds) {
        _running.TryRemove(test, out _);
        _finished.Add((test, seconds));
    }

    public void Complete() {
        Dispose();
        if (Stopwatch.GetElapsedTime(_started) > _limit)
            Alert("took");
    }

    private void Alert(string verb) {
        try {
            _alert(Report(verb));
        } catch {
        }
    }

    public void Dispose() => _timer.Dispose();

    private string Report(string verb) {
        var report = new StringBuilder().AppendLine(CultureInfo.InvariantCulture,
            $"TEST TIME BUDGET EXCEEDED: the run {verb} {Stopwatch.GetElapsedTime(_started).TotalMinutes:0.0} minutes, over the limit of {_limit.TotalMinutes:0.##}. Tell the user the tests need to be made faster.");
        AppendTests(report, "Still running", _running.Select(x => (x.Key, Stopwatch.GetElapsedTime(x.Value).TotalSeconds)));
        AppendTests(report, "Slowest finished", _finished);
        return report.ToString();
    }

    private static void AppendTests(StringBuilder report, string title, IEnumerable<(string Name, double Seconds)> tests) {
        var slowest = tests.OrderByDescending(x => x.Seconds).Take(ReportedTests).ToArray();
        if (slowest.Length == 0)
            return;
        report.AppendLine(CultureInfo.InvariantCulture, $"{title}:");
        foreach (var (name, seconds) in slowest)
            report.AppendLine(CultureInfo.InvariantCulture, $"  {seconds,6:0.0} s  {name}");
    }
}
