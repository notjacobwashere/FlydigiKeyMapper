using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
namespace FlydigiKeyMapper;
sealed class VendorInput:IDisposable {
 [DllImport("DirectGip.dll", CallingConvention = CallingConvention.Cdecl)] static extern int DirectOpen();
 [DllImport("DirectGip.dll", CallingConvention = CallingConvention.Cdecl)] static extern int DirectSend(byte command);
 [DllImport("DirectGip.dll", CallingConvention = CallingConvention.Cdecl)] static extern void DirectClose();
 [DllImport("DirectGip.dll",CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode)] static extern int FindController(string control,out ushort address);
 public static readonly int[] Codes={0x10,0x11,0x16,0x17,0x12,0x13};
 public static readonly string[] Names={"C","Z","LM","RM","M1","M2"};
 readonly CancellationTokenSource stop=new();readonly Task? reader;bool disposed;int code=0x64;long received;string info="Connecting to USB background reader…";
 public string Info=>Volatile.Read(ref info);
 public bool ReaderCompleted => reader?.IsCompleted == true;
 void Status(string value)=>Volatile.Write(ref info,value);
 public VendorInput(){reader=Task.Run(ReadLoop);}
 static ProcessStartInfo StartInfo(string file,params string[] args){var s=new ProcessStartInfo(file){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};foreach(string a in args)s.ArgumentList.Add(a);return s;}
 async Task<string> Query(string file,params string[] args){using var p=new Process{StartInfo=StartInfo(file,args)};p.Start();var output=p.StandardOutput.ReadToEndAsync();var error=p.StandardError.ReadToEndAsync();using var timeout=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);timeout.CancelAfter(TimeSpan.FromSeconds(20));try{await p.WaitForExitAsync(timeout.Token);}finally{if(!p.HasExited)p.Kill(true);}string text=await output,err=await error;if(p.ExitCode!=0)throw new IOException(err.Length>0?err:"Device query failed.");return text;}
 async Task<(string control,ushort bus,ushort address)> Target(string cli){
 string interfaces=await Query(cli,"--extcap-interfaces");var targets=new List<(string,ushort,ushort)>();
 foreach(Match m in Regex.Matches(interfaces,@"interface \{value=(\\\\\.\\USBPcap(\d+))\}")){
  string control=m.Groups[1].Value;ushort bus=ushort.Parse(m.Groups[2].Value);
  int hr=FindController(control,out ushort address);
  if(hr==0)targets.Add((control,bus,address));
  else if(hr==unchecked((int)0x800700EA))throw new IOException("More than one Vader 5S is connected. Connect one controller.");
  else if(hr==unchecked((int)0x80070020))throw new IOException("USB capture is in use. Exit other mapper or capture programs.");
  else if(hr==unchecked((int)0x80070005))throw new IOException("Run the mapper as administrator to access USBPcap.");
 }
 if(targets.Count!=1)throw new IOException("Connect one Vader 5S by USB. If USBPcap was just installed, restart Windows first.");return targets[0];
 }

 async Task ReadLoop()
 {
     var cli = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
         "USBPcap", "USBPcapCMD.exe");
     string? lastError = null;
     int openFailures = 0;


     while (!stop.IsCancellationRequested)
     {

         try
         {
             if (!File.Exists(cli)) throw new IOException("Install USBPcap and restart Windows.");
             Status("Looking for one wired Vader 5S…");
             var target = await Target(cli);
             await ReadDirect(cli, target);
             openFailures = 0;
         }
         catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
         catch (Exception error) when (error is not AccessViolationException)
         {
             Status(error.Message);
             Log(error.Message, ref lastError);
             openFailures = error is GipException { Result: unchecked((int)0x8007048F), Operation: "opening Vader 5S" }
                 ? openFailures + 1 : 0;
             if (openFailures >= 3)
             {
                 Interlocked.Exchange(ref received, 0);
                 Status("Windows GIP device registration stalled; restarting USB worker.");
                 return;
             }
         }
         Interlocked.Exchange(ref received, 0);
         Volatile.Write(ref code, 0x64);
         try { await Task.Delay(2500, stop.Token); }
         catch (OperationCanceledException) { break; }
     }
 }

 async Task ReadDirect(string cli, (string control, ushort bus, ushort address) target)
 {
     Check(DirectOpen(), "opening Vader 5S");
     try { await Capture(cli, target); }
     finally { DirectClose(); }
 }
 static void Log(string message, ref string? lastError)
 {
     if (message == lastError) return;
     lastError = message;
     try
     {
         File.AppendAllText(AppPaths.FilePath("direct-usb.txt"),
             $"{DateTimeOffset.Now:O} {message}{Environment.NewLine}");
     }
     catch (IOException) { }
     catch (UnauthorizedAccessException) { }
 }

 async Task Capture(string cli, (string control, ushort bus, ushort address) target)
 {
     using var capture = new Process { StartInfo = StartInfo(cli, "-d", target.control,
         "--devices", target.address.ToString(), "-s", "65535", "-b", "1048576", "-o", "-") };
     capture.Start();
     var errors = capture.StandardError.ReadToEndAsync();
     using var connection = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
     Task monitor = Task.CompletedTask;
     try
     {
         // Start consuming the capture before enabling the controller stream.
         var captureTask = UsbCaptureDecoder.ReadPcap(capture.StandardOutput.BaseStream, target.bus, target.address,
             key =>
             {
                 Volatile.Write(ref code, key);
                 Interlocked.Exchange(ref received, Environment.TickCount64);
             }, connection.Token);
         monitor = RunCommands(connection);
         try
         {
             await captureTask;
             if (!connection.IsCancellationRequested)
                 throw new EndOfStreamException("USBPcap closed the capture stream.");
         }
         catch (OperationCanceledException) when (connection.IsCancellationRequested) { }
         catch (EndOfStreamException error)
         {
             if (!capture.HasExited)
                 throw;
             string detail = (await errors).Trim();
             throw new IOException($"USBPcap exited with code {capture.ExitCode}: {detail}", error);
         }
     }
     finally
     {
         Interlocked.Exchange(ref received, 0);
         connection.Cancel();
         if (!capture.HasExited) capture.Kill(true);
         await capture.WaitForExitAsync();
         await errors;
         await monitor;
     }
 }

 async Task RunCommands(CancellationTokenSource connection)
 {
     long started = Environment.TickCount64;
     try
     {
         while (!connection.IsCancellationRequested)
         {
             long lastReport = Interlocked.Read(ref received);
             if (Environment.TickCount64 - (lastReport == 0 ? started : lastReport) >= 10000)
                 throw new IOException("No recent extra-button report from the direct USB controller.");
             Check(DirectSend(0x16), "sending stream-start command");
             Check(DirectSend(0x85), "sending heartbeat command");
             if (Interlocked.Read(ref received) == 0)
                 Status("Direct USB commands sent; waiting for extra-button reports…");
             await Task.Delay(1000, connection.Token);
         }
     }
     catch (OperationCanceledException) when (connection.IsCancellationRequested) { }
     finally
     {
         connection.Cancel();
         DirectSend(0x18);
     }
 }

 sealed class GipException(int result, string operation) : IOException($"Windows GIP error 0x{result:X8} while {operation}.")
 {
     public int Result { get; } = result;
     public string Operation { get; } = operation;
 }
 static void Check(int result, string operation)
 {
     if (result < 0) throw new GipException(result, operation);
 }

 public string[] Poll(out bool fresh){long timestamp=Interlocked.Read(ref received);int key=Volatile.Read(ref code);fresh=timestamp>0&&Environment.TickCount64-timestamp<500;if(fresh){Status("Vader 5S • direct USB input active");return Codes.Contains(key)?[$"V:{key:X2}"]:[];}return [];}
 public void Dispose(){if(disposed)return;disposed=true;stop.Cancel();try{reader?.Wait(3000);}catch(AggregateException){}}
}
