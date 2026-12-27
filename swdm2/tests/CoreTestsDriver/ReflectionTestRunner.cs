using System.Collections;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace Swdm2.TestDrivers;

// Shared by the four fallback drivers. Reflection avoids xUnit v2/v3 type ambiguity.
internal static class ReflectionTestRunner
{
    internal static int SelfTest(Action<Task>? awaitTask = null)
    {
        PassProbe.Disposals = 0;
        AsyncCleanupProbe.Disposals = 0;
        InlineTheoryProbe.Calls = 0;
        var failures = 0;
        foreach (var (type, expected) in new[]
        {
            (typeof(PassProbe), 0), (typeof(FailureProbe), 1), (typeof(ConstructorProbe), 1),
            (typeof(CleanupProbe), 1), (typeof(TheoryProbe), 1), (typeof(SkipProbe), 1),
            (typeof(OutputProbe), 1), (typeof(OnlineRunFailureProbe), 1), (typeof(OnlineOutcomeFailureProbe), 1),
            (typeof(OnlineOutcomeSuccessProbe), 0), (typeof(AsyncCleanupProbe), 0), (typeof(AsyncFailureProbe), 1),
            (typeof(InlineTheoryProbe), 0), (typeof(ValueTaskProbe), 0),
        })
        {
            if (Run(typeof(ReflectionTestRunner).Assembly, "RunnerProbe", new[] { type.FullName! }, awaitTask: awaitTask) != expected) failures++;
        }
        if (Run(typeof(ReflectionTestRunner).Assembly, "RunnerProbe", new[] { "NoSuchTests" }) == 0) failures++;
        if (PassProbe.Disposals != 1 || AsyncCleanupProbe.Disposals != 1 || InlineTheoryProbe.Calls != 2) failures++;
        TimeoutProbe.LaterCalls = 0;
        if (Run(typeof(ReflectionTestRunner).Assembly, "RunnerProbe", new[] { typeof(TimeoutProbe).FullName! },
            awaitTask: _ => throw new TestAwaitTimeoutException("Expected timeout probe")) != 3 || TimeoutProbe.LaterCalls != 0)
            failures++;
        var selectedBudgets = new List<TimeSpan>();
        if (Run(typeof(ReflectionTestRunner).Assembly, "RunnerProbe", new[] { typeof(DeclaredBudgetProbe).FullName! },
            awaitTestTask: (task, budget) => { selectedBudgets.Add(budget); task.GetAwaiter().GetResult(); }) != 0
            || !selectedBudgets.SequenceEqual(new[] { TimeSpan.FromMinutes(2), TimeSpan.FromMilliseconds(1), TimeSpan.FromMinutes(15) }))
            failures++;
        InvalidBudgetProbe.Calls = 0;
        foreach (var invalid in new[] { -1, 15 * 60 * 1000 + 1 })
        {
            try { SelectTestTimeout(invalid); failures++; }
            catch (ArgumentOutOfRangeException) { }
        }
        if (Run(typeof(ReflectionTestRunner).Assembly, "RunnerProbe", new[] { typeof(InvalidBudgetProbe).FullName! },
            awaitTestTask: (_, _) => throw new InvalidOperationException("Invalid timeout must not reach await adapter.")) != 3
            || InvalidBudgetProbe.Calls != 0) failures++;
        TimeoutProbe.LaterCalls = 0;
        if (Run(typeof(ReflectionTestRunner).Assembly, "RunnerProbe", new[] { typeof(TimeoutProbe).FullName! },
            awaitTestTask: (_, _) => throw new TestAwaitTimeoutException("Expected declared-budget adapter timeout")) != 3
            || TimeoutProbe.LaterCalls != 0) failures++;
        Console.WriteLine($"Runner self-test: failures={failures} (intentional probe failures above are expected)");
        return failures == 0 ? 0 : 1;
    }

    private sealed class ProbeFactAttribute : Attribute
    {
        public string? Skip { get; set; }
        public int Timeout { get; set; }
    }
    private sealed class DeclaredBudgetProbe
    {
        [ProbeFact] public Task ADefault() => Task.CompletedTask;
        [ProbeFact(Timeout = 1)] public Task BShort() => Task.CompletedTask;
        [ProbeFact(Timeout = 15 * 60 * 1000)] public Task CMaximum() => Task.CompletedTask;
    }
    private sealed class InvalidBudgetProbe
    {
        public static int Calls;
        public InvalidBudgetProbe() => Calls++;
        [ProbeFact(Timeout = 15 * 60 * 1000 + 1)] public Task Invalid() { Calls++; return Task.CompletedTask; }
    }

    // A declaration cannot disable the bound or consume the driver's complete 30min limit.
    private static TimeSpan SelectTestTimeout(int milliseconds)
    {
        if (milliseconds < 0 || milliseconds > 15 * 60 * 1000)
            throw new ArgumentOutOfRangeException(nameof(milliseconds), "Fact Timeout must be 0 (default) or 1..900000 milliseconds.");
        return milliseconds == 0 ? TimeSpan.FromMinutes(2) : TimeSpan.FromMilliseconds(milliseconds);
    }
    private sealed class ProbeTheoryAttribute : Attribute { }
    private abstract class ProbeDataAttribute : Attribute { }
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    private sealed class InlineDataAttribute(int value) : ProbeDataAttribute
    {
        public IEnumerable<object?[]> GetData(MethodInfo _) => new[] { new object?[] { value } };
    }
    private sealed class InlineTheoryProbe
    {
        public static int Calls;
        [ProbeTheory, InlineData(1), InlineData(2)]
        public void Row(int value)
        {
            if (value is not (1 or 2)) throw new InvalidOperationException("Incorrect data row.");
            Calls++;
        }
    }
    private sealed class PassProbe : IDisposable
    {
        public static int Disposals;
        [ProbeFact] public void Pass() { }
        public void Dispose() => Disposals++;
    }
    private sealed class AsyncCleanupProbe : IAsyncDisposable
    {
        public static int Disposals;
        [ProbeFact] public async Task Pass() => await Task.Yield();
        public async ValueTask DisposeAsync() { await Task.Yield(); Disposals++; }
    }
    private sealed class ValueTaskProbe
    {
        [ProbeFact] public async ValueTask Pass() => await Task.Yield();
        [ProbeFact] public async ValueTask<int> GenericPass() { await Task.Yield(); return 42; }
    }
    private sealed class TimeoutProbe
    {
        public static int LaterCalls;
        [ProbeFact] public Task ATimeout() => new TaskCompletionSource().Task;
        [ProbeFact] public void ZLater() => LaterCalls++;
    }
    private sealed class FailureProbe { [ProbeFact] public void Fail() => throw new InvalidOperationException("Expected probe failure"); }
    private sealed class AsyncFailureProbe
    {
        [ProbeFact] public async Task Fail() { await Task.Yield(); throw new InvalidOperationException("Expected async probe failure"); }
    }
    private sealed class ConstructorProbe
    {
        public ConstructorProbe() => throw new InvalidOperationException("Expected constructor failure");
        [ProbeFact] public void Pass() { }
    }
    private sealed class CleanupProbe : IDisposable
    {
        [ProbeFact] public void Pass() { }
        public void Dispose() => throw new InvalidOperationException("Expected cleanup failure");
    }
    private sealed class TheoryProbe { [ProbeTheory] public void MissingData(int value) { } }
    private sealed class SkipProbe { [ProbeFact(Skip = "Expected skip")] public void Skip() { } }
    private sealed class OutputProbe
    {
        [ProbeFact] public void Downgrade() { Console.Error.Write("ENV-"); Console.Error.WriteLine("DOWNGRADE: expected"); }
    }
    private sealed class OnlineRunFailureProbe
    {
        [ProbeFact] public void Downgrade() => Console.WriteLine("[ONLINE-RUN-FAIL] Network");
    }
    private sealed class OnlineOutcomeFailureProbe
    {
        [ProbeFact] public void Downgrade() => Console.WriteLine("[ONLINE-RUN-OUTCOME=Failed] download failed");
    }
    private sealed class OnlineOutcomeSuccessProbe
    {
        [ProbeFact] public void Success() => Console.WriteLine("[ONLINE-RUN-OUTCOME=Success] actual files verified");
    }
    internal static int Run(Assembly assembly, string driver, string[] args, Action<string>? onFailure = null,
        Action<Task>? awaitTask = null, Action<Task, TimeSpan>? awaitTestTask = null)
    {
        if (args.Any(a => a.StartsWith("--", StringComparison.Ordinal) && a != "--") || args.Count(a => !a.StartsWith("--", StringComparison.Ordinal)) > 1)
        {
            Console.WriteLine("[DRIVER-ERROR] Expected at most one test type prefix; no execution flags are supported.");
            return 2;
        }
        int pass = 0, fail = 0, skip = 0, inconclusive = 0;
        var clock = Stopwatch.StartNew();
        var filter = args.FirstOrDefault(a => !a.StartsWith("--", StringComparison.Ordinal));
        foreach (var type in assembly.GetTypes().OrderBy(t => t.FullName))
        {
            if (filter is not null && !(type.FullName ?? "").StartsWith(filter, StringComparison.Ordinal)) continue;
            if (type.IsAbstract) continue;
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static).OrderBy(m => m.Name))
            {
                var attributes = method.GetCustomAttributes(true);
                var fact = attributes.FirstOrDefault(a => IsNamed(a.GetType(), "FactAttribute") || IsNamed(a.GetType(), "TheoryAttribute"));
                if (fact is null) continue;
                var name = $"{type.FullName}.{method.Name}";
                if (fact.GetType().GetProperty("Skip")?.GetValue(fact) is string reason && !string.IsNullOrEmpty(reason))
                {
                    skip++;
                    Console.WriteLine($"[SKIP] {name}: {reason}");
                    continue;
                }
                TimeSpan testTimeout;
                try
                {
                    var declared = fact.GetType().GetProperty("Timeout")?.GetValue(fact);
                    testTimeout = SelectTestTimeout(declared is null ? 0 : declared is int milliseconds
                        ? milliseconds : throw new NotSupportedException("Fact Timeout must be an integer in milliseconds."));
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[DRIVER-ERROR] {name}: invalid test timeout: {Unwrap(ex)}");
                    return 3;
                }
                List<object?[]> rows;
                try
                {
                    rows = GetRows(method, attributes, IsNamed(fact.GetType(), "TheoryAttribute"));
                }
                catch (Exception ex)
                {
                    fail++;
                    Console.WriteLine($"[FAIL] {name}: test data: {Unwrap(ex)}");
                    continue;
                }
                foreach (var row in rows)
                {
                    var caseName = rows.Count == 1 ? name : $"{name}[{string.Join(",", row)}]";
                    object? instance = null;
                    Exception? error = null;
                    var stdout = Console.Out;
                    var stderr = Console.Error;
                    var observation = new Observation();
                    Console.SetOut(new ObservedWriter(stdout, observation));
                    Console.SetError(new ObservedWriter(stderr, observation));
                    Console.WriteLine($"[RUN] {name}");
                    try
                    {
                        if (method.ReturnType == typeof(void) && method.IsDefined(typeof(AsyncStateMachineAttribute), false))
                            throw new NotSupportedException("async void tests require the xUnit runner.");
                        instance = Activator.CreateInstance(type) ?? throw new InvalidOperationException("Test constructor returned null.");
                        var lifecycle = type.GetInterfaces().FirstOrDefault(i => i.FullName == "Xunit.IAsyncLifetime");
                        if (lifecycle is not null) Await(GetLifecycleMethod(lifecycle, "InitializeAsync").Invoke(instance, null), awaitTask);
                        Await(method.Invoke(instance, row), awaitTestTask is null
                            ? awaitTask : task => awaitTestTask(task, testTimeout));
                    }
                    catch (Exception ex) { error = Unwrap(ex); }
                    finally
                    {
                        try
                        {
                            if (instance is not null)
                            {
                                var lifecycle = type.GetInterfaces().FirstOrDefault(i => i.FullName == "Xunit.IAsyncLifetime");
                                if (lifecycle is not null) Await(GetLifecycleMethod(lifecycle, "DisposeAsync").Invoke(instance, null), awaitTask);
                                else if (instance is IAsyncDisposable asyncDisposable) Await(asyncDisposable.DisposeAsync(), awaitTask);
                            }
                        }
                        catch (Exception ex) { error = error is null ? Unwrap(ex) : new AggregateException(error, Unwrap(ex)); }
                        try { (instance as IDisposable)?.Dispose(); }
                        catch (Exception ex) { error = error is null ? Unwrap(ex) : new AggregateException(error, Unwrap(ex)); }
                        Console.SetOut(stdout);
                        Console.SetError(stderr);
                    }
                    if (error is not null)
                    {
                        fail++;
                        Console.WriteLine($"[FAIL] {caseName}: {error}");
                        try { onFailure?.Invoke(caseName); }
                        catch (Exception ex) { Console.WriteLine($"[EVIDENCE-ERROR] {ex.Message}"); }
                        if (error is TestAwaitTimeoutException || error is AggregateException aggregate &&
                            aggregate.Flatten().InnerExceptions.Any(e => e is TestAwaitTimeoutException))
                        {
                            Console.WriteLine($"[DRIVER-ERROR] {driver}: async operation timed out; stopping before unfinished work can affect another test.");
                            return 3;
                        }
                    }
                    else if (observation.Inconclusive)
                    {
                        inconclusive++;
                        Console.WriteLine($"[INCONCLUSIVE] {caseName}: environment or online validation was downgraded.");
                    }
                    else
                    {
                        pass++;
                        Console.WriteLine($"[PASS] {caseName}");
                    }
                }
            }
        }
        Console.WriteLine($"{driver}: pass={pass} fail={fail} skip={skip} inconclusive={inconclusive} in {clock.ElapsedMilliseconds}ms");
        if (pass + fail + skip + inconclusive == 0) Console.WriteLine("[EMPTY-RUN] No tests matched.");
        return pass > 0 && fail == 0 && skip == 0 && inconclusive == 0 ? 0 : 1;
    }

    private static bool IsNamed(Type type, string name)
    {
        for (Type? current = type; current is not null; current = current.BaseType)
            if (current.Name.EndsWith(name, StringComparison.Ordinal)) return true;
        return false;
    }

    private static MethodInfo GetLifecycleMethod(Type lifecycle, string name) =>
        lifecycle.GetMethod(name) ?? lifecycle.GetInterfaces().Select(i => i.GetMethod(name)).FirstOrDefault(m => m is not null)
        ?? throw new NotSupportedException($"Lifecycle method {name} is unavailable.");

    private static List<object?[]> GetRows(MethodInfo method, object[] attributes, bool theory)
    {
        if (!theory) return new List<object?[]> { Array.Empty<object?>() };
        var rows = new List<object?[]>();
        foreach (var attribute in attributes)
        {
            if (!IsNamed(attribute.GetType(), "DataAttribute")) continue;
            if (attribute.GetType().Name != "InlineDataAttribute")
                throw new NotSupportedException($"Unsupported data source: {attribute.GetType().Name}. Use the xUnit runner.");
            var getData = attribute.GetType().GetMethod("GetData", new[] { typeof(MethodInfo) })
                ?? throw new NotSupportedException("InlineData API is not supported by this driver.");
            var data = getData.Invoke(attribute, new object[] { method }) as IEnumerable
                ?? throw new InvalidOperationException("InlineData returned no enumerable.");
            foreach (var value in data)
                rows.Add(value as object?[] ?? throw new InvalidOperationException("InlineData returned an invalid/null row."));
        }
        if (rows.Count == 0) throw new InvalidOperationException("Theory contains no supported data rows.");
        return rows;
    }

    private static void Await(object? result, Action<Task>? awaitTask)
    {
        if (result is null) return;
        var task = result switch
        {
            Task asyncTask => asyncTask,
            ValueTask valueTask => valueTask.AsTask(),
            _ when result.GetType().IsGenericType && result.GetType().GetGenericTypeDefinition() == typeof(ValueTask<>) =>
                (Task)result.GetType().GetMethod("AsTask")!.Invoke(result, null)!,
            _ => throw new NotSupportedException($"Unsupported test return type: {result.GetType().Name}")
        };
        if (awaitTask is not null) awaitTask(task);
        else task.GetAwaiter().GetResult();
    }

    private static Exception Unwrap(Exception error) => error is TargetInvocationException { InnerException: { } inner } ? Unwrap(inner) : error;

    private sealed class Observation
    {
        public bool Inconclusive { get; private set; }
        private string _tail = "";
        public void Write(char value)
        {
            lock (this)
            {
                _tail = (_tail + value);
                if (_tail.Length > 64) _tail = _tail[^64..];
                if (new[] { "ENV-SKIP", "ONLINE-SKIP", "ONLINE-FAIL", "ENV-DOWNGRADE", "SWDM2_SKIP_ONLINE=1", "[ONLINE-RESULT-FAIL]", "[ONLINE-DEPLOY-FAIL]", "[ONLINE-ACL-FAIL]",
                    "[ONLINE-RUN-FAIL]", "[ONLINE-RUN-OUTCOME=Failed]", "[ONLINE-RUN-OUTCOME=Cancelled]",
                    "[ONLINE-RUN-OUTCOME=LoginFailure]", "[ONLINE-RUN-OUTCOME=ItemNotFound]" }
                    .Any(marker => _tail.Contains(marker, StringComparison.Ordinal))) Inconclusive = true;
            }
        }
    }

    private sealed class ObservedWriter(TextWriter target, Observation observation) : TextWriter
    {
        public override Encoding Encoding => target.Encoding;
        public override void Write(char value) { observation.Write(value); target.Write(value); }
        public override void Write(string? value)
        {
            if (value is null) return;
            foreach (var character in value) observation.Write(character);
            target.Write(value);
        }
        public override void Flush() => target.Flush();
    }
}

// An adapter can use this to abort the run after its bounded wait expires.
internal sealed class TestAwaitTimeoutException(string message) : TimeoutException(message);
