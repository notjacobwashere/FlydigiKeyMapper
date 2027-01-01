using System.Diagnostics;
using System.Text.Json;
namespace FlydigiKeyMapper;

// Keep native controller I/O in the worker. It publishes complete snapshots.
sealed class IsolatedVendorInput : IDisposable
{
    internal sealed record Snapshot(string Info, string[] Inputs, bool HasFreshInput = false);
    const int FastRetryLimit = 3;
    const int FreshnessMs = 500;
    readonly string workerMode;
    readonly CancellationTokenSource stop = new();
    readonly Task reader;
    readonly object gate = new();
    Snapshot snapshot = new("Starting USB worker…", []);
    long received;
    public IsolatedVendorInput(string workerMode = "--vendor-worker")
    {
        this.workerMode = workerMode;
        reader = Task.Run(Supervise);
    }
    public string Info { get { lock (gate) return snapshot.Info; } }
    public string[] Poll() { lock (gate) return Environment.TickCount64 - received < FreshnessMs ? snapshot.Inputs.ToArray() : []; }
    void Publish(Snapshot value) { lock (gate) { snapshot = value; received = Environment.TickCount64; } }
    async Task Supervise()
    {
        int failures = 0;
        bool recovering = false;
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var p = new Process { StartInfo = new ProcessStartInfo(Environment.ProcessPath!) {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardInput = true,
                    ArgumentList = { workerMode == "--vendor-worker-test" && failures >= FastRetryLimit
                        ? "--vendor-worker-recovered-test" : workerMode } } };
                p.Start();
                long started = Environment.TickCount64;
                bool waitingForRelease = recovering;
                try
                {
                    while (!stop.IsCancellationRequested)
                    {
                        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                        timeout.CancelAfter(8000);
                        string? line;
                        try { line = await p.StandardOutput.ReadLineAsync(timeout.Token); }
                        catch (OperationCanceledException) when (!stop.IsCancellationRequested)
                        { throw new IOException("USB worker heartbeat timed out."); }
                        if (line is null)
                        {
                            await p.WaitForExitAsync(timeout.Token);
                            throw new IOException($"USB worker exited with code 0x{p.ExitCode:X8}.");
                        }
                        var state = JsonSerializer.Deserialize<Snapshot>(line) ?? throw new IOException("Invalid worker snapshot.");
                        if (state.Info is null || state.Inputs is null || state.Inputs.Any(x => x is null || !VendorInput.Codes.Any(code => x == $"V:{code:X2}")))
                            throw new IOException("Invalid worker input.");
                        if (waitingForRelease && state.HasFreshInput)
                            waitingForRelease = state.Inputs.Length > 0;
                        Publish(waitingForRelease ? state with { Inputs = [] } : state);
                        if (Environment.TickCount64 - started >= 30000) failures = 0;
                    }
                }
                finally
                {
                    Publish(new("USB worker disconnected", []));
                    p.StandardInput.Close();
                    if (!p.HasExited)
                    {
                        using var shutdown = new CancellationTokenSource(3500);
                        try { await p.WaitForExitAsync(shutdown.Token); }
                        catch (OperationCanceledException) when (shutdown.IsCancellationRequested)
                        {
                            if (!p.HasExited) p.Kill(true);
                        }
                    }
                    await p.WaitForExitAsync();
                }
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                Publish(new("USB worker: " + ex.Message, []));
                try { File.AppendAllText(AppPaths.FilePath("vendor-worker-errors.txt"), $"{DateTimeOffset.Now:O} {ex}{Environment.NewLine}"); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            recovering = true;
            failures = Math.Min(failures + 1, FastRetryLimit + 2);
            int delay = failures <= FastRetryLimit ? 2500 : failures == FastRetryLimit + 1 ? 5000 : 15000;
            if (failures >= FastRetryLimit)
                Publish(new($"USB worker recovering automatically; retry in {delay / 1000.0:0.#} seconds.", []));
            try { await Task.Delay(delay, stop.Token); } catch (OperationCanceledException) { break; }
        }
    }
    public void Dispose()
    {
        stop.Cancel();
        try { reader.GetAwaiter().GetResult(); }
        finally { stop.Dispose(); }
    }
    internal static void RunWorker(string mode)
    {
        WorkerJob.ContainCurrentProcess();
        using var input = Console.OpenStandardInput();
        using var output = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
        var parentClosed = Task.Run(input.ReadByte);
        if (mode == "--vendor-worker-test")
        {
            output.WriteLine(JsonSerializer.Serialize(new Snapshot("Test worker ready", ["V:10"], true)));
            Thread.Sleep(1000);
            output.WriteLine("invalid snapshot");
            parentClosed.Wait();
            return;
        }
        if (mode == "--vendor-worker-recovered-test")
        {
            output.WriteLine(JsonSerializer.Serialize(new Snapshot("Recovered worker held input", ["V:10"], true)));
            if (parentClosed.Wait(500)) return;
            output.WriteLine(JsonSerializer.Serialize(new Snapshot("Recovered worker released input", [], true)));
            if (parentClosed.Wait(500)) return;
            while (!parentClosed.Wait(25))
                output.WriteLine(JsonSerializer.Serialize(new Snapshot("Recovered worker ready", ["V:10"], true)));
            return;
        }
        using var vendor = new VendorInput();
        while (!parentClosed.Wait(25))
        {
            if (vendor.ReaderCompleted)
            {
                output.WriteLine(JsonSerializer.Serialize(new Snapshot(vendor.Info, [])));
                return;
            }
            var buttons = vendor.Poll(out bool fresh);
            output.WriteLine(JsonSerializer.Serialize(new Snapshot(vendor.Info, buttons, fresh)));
        }
    }
}
