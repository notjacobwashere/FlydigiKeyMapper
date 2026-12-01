using System.Diagnostics;
using System.Text.Json;
namespace FlydigiKeyMapper;

// Parent never loads VendorBridge. Worker publishes complete snapshots.
sealed class IsolatedVendorInput : IDisposable
{
    internal sealed record Snapshot(string Info, string[] Inputs);
    readonly CancellationTokenSource stop = new();
    readonly Task reader;
    readonly object gate = new();
    Snapshot snapshot = new("Starting USB worker…", []);
    long received;
    public IsolatedVendorInput() => reader = Task.Run(Supervise);
    public string Info { get { lock (gate) return snapshot.Info; } }
    public string[] Poll() { lock (gate) return Environment.TickCount64 - received < 500 ? snapshot.Inputs.ToArray() : []; }
    void Publish(Snapshot value) { lock (gate) { snapshot = value; received = Environment.TickCount64; } }
    async Task Supervise()
    {
        int failures = 0;
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var p = new Process { StartInfo = new ProcessStartInfo(Environment.ProcessPath!) {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
                    ArgumentList = { "--vendor-worker" } } };
                p.Start();
                try
                {
                    while (!stop.IsCancellationRequested)
                    {
                        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                        timeout.CancelAfter(3000);
                        var line = await p.StandardOutput.ReadLineAsync(timeout.Token);
                        if (line is null) throw new IOException("USB worker exited.");
                        var state = JsonSerializer.Deserialize<Snapshot>(line) ?? throw new IOException("Invalid worker snapshot.");
                        if (state.Info is null || state.Inputs is null || state.Inputs.Any(x => x is null || !x.StartsWith("V:", StringComparison.Ordinal)))
                            throw new IOException("Invalid worker input.");
                        Publish(state);
                    }
                }
                finally
                {
                    Publish(new("USB worker disconnected", []));
                    if (!p.HasExited) p.Kill(true);
                    await p.WaitForExitAsync();
                }
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
            catch (Exception ex) { Publish(new("USB worker: " + ex.Message, [])); }
            if (++failures >= 3) { Publish(new("USB worker stopped after repeated failures; restart mapper.", [])); break; }
            try { await Task.Delay(2500, stop.Token); } catch (OperationCanceledException) { break; }
        }
    }
    public void Dispose() { stop.Cancel(); try { reader.Wait(5000); } catch (AggregateException) { } }
    internal static void RunWorker()
    {
        using var vendor = new VendorInput();
        using var output = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
        while (true)
        {
            output.WriteLine(JsonSerializer.Serialize(new Snapshot(vendor.Info, vendor.Poll())));
            Thread.Sleep(50);
        }
    }
}
