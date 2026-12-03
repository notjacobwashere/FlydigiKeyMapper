using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
namespace FlydigiKeyMapper;
sealed class VendorInput:IDisposable {
 [DllImport("VendorBridge.dll", CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)]
 static extern int BridgeOpen(string path);
 [DllImport("VendorBridge.dll", CallingConvention = CallingConvention.Cdecl)] static extern void BridgeClose();
 [DllImport("DirectGameInput.dll", CallingConvention = CallingConvention.Cdecl)] static extern int DirectOpen();
 [DllImport("DirectGameInput.dll", CallingConvention = CallingConvention.Cdecl)] static extern int DirectSend(byte command);
 [DllImport("DirectGameInput.dll", CallingConvention = CallingConvention.Cdecl)] static extern void DirectClose();
 [DllImport("VendorBridge.dll",CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode)] static extern int FindController(string control,out ushort address);
 public static readonly int[] Codes={0x10,0x11,0x16,0x17,0x12,0x13};
 public static readonly string[] Names={"C","Z","LM","RM","M1","M2"};
 readonly CancellationTokenSource stop=new();readonly Task? reader;bool disposed;int code=0x64;long received;string backend="direct USB";string info="Connecting to USB background reader…";
 public string Info=>Volatile.Read(ref info);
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
     string? lastDirectError = null;
     bool preferSpaceStation = false;
     while (!stop.IsCancellationRequested)
     {
         bool foundController = false;
         try
         {
             if (!File.Exists(cli)) throw new IOException("Install USBPcap and restart Windows.");
             Status("Looking for one wired Vader 5S…");
             var target = await Target(cli);
             foundController = true;
             if (preferSpaceStation)
             {
                 await ReadWithSpaceStation(cli, target);
             }
             else
             {
                 bool directReceived = false;
                 try
                 {
                     await ReadDirect(cli, target, () => directReceived = true);
                 }
                 catch (Exception directError) when (
                     !directReceived && !stop.IsCancellationRequested &&
                     directError is IOException or DllNotFoundException or EntryPointNotFoundException)
                 {
                     Log("Direct USB: " + directError.Message, ref lastDirectError);
                     Status("Direct USB unavailable; trying the installed Space Station component…");
                     try
                     {
                         await ReadWithSpaceStation(cli, target, () => preferSpaceStation = true);
                     }
                     catch (IOException fallbackError) when (!stop.IsCancellationRequested)
                     {
                         throw new IOException($"Direct USB: {directError.Message} Space Station fallback: {fallbackError.Message}");
                     }
                 }
             }
             if (!stop.IsCancellationRequested) throw new IOException("USB capture ended.");
         }
         catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
         catch (Exception error) when (error is not AccessViolationException)
         {
             if (!foundController) preferSpaceStation = false;
             Status(error.Message);
             Log(error.Message, ref lastError);
         }
         Interlocked.Exchange(ref received, 0);
         Volatile.Write(ref code, 0x64);
         try { await Task.Delay(2500, stop.Token); }
         catch (OperationCanceledException) { break; }
     }
 }

 async Task ReadDirect(string cli, (string control, ushort bus, ushort address) target, Action onReport)
 {
     backend = "direct USB";
     Check(DirectOpen(), "opening Vader 5S");
     try { await Capture(cli, target, true, onReport); }
     finally { DirectClose(); }
 }

 async Task ReadWithSpaceStation(string cli, (string control, ushort bus, ushort address) target, Action? onReport = null)
 {
     backend = "Space Station USB";
     var component = await VendorRuntime.Locate(stop.Token);
     int result = BridgeOpen(component);
     if (result < 0) throw new IOException($"Space Station bridge error 0x{result:X8}.");
     try
     {
         Status("Space Station USB reader connected; press an extra button.");
         await Capture(cli, target, false, onReport);
     }
     finally { BridgeClose(); }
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

 async Task Capture(string cli, (string control, ushort bus, ushort address) target, bool direct, Action? onReport)
 {
     using var capture = new Process { StartInfo = StartInfo(cli, "-d", target.control,
         "--devices", target.address.ToString(), "-s", "65535", "-b", "1048576", "-o", "-") };
     capture.Start();
     var errors = capture.StandardError.ReadToEndAsync();
     using var connection = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
     connection.CancelAfter(5000);
     var commands = direct ? RunCommands(connection) : Task.CompletedTask;
     try
     {
         await UsbCaptureDecoder.ReadPcap(capture.StandardOutput.BaseStream, target.bus, target.address,
             key =>
             {
                 onReport?.Invoke();
                 Volatile.Write(ref code, key);
                 Interlocked.Exchange(ref received, Environment.TickCount64);
                 connection.CancelAfter(5000);
             }, connection.Token);
     }
     catch (OperationCanceledException) when (!stop.IsCancellationRequested)
     {
         throw new IOException("No recent extra-button report from the controller.");
     }
     finally
     {
         Interlocked.Exchange(ref received, 0);
         connection.Cancel();
         if (!capture.HasExited) capture.Kill(true);
         await capture.WaitForExitAsync();
         await errors;
         await commands;
     }
 }

 async Task RunCommands(CancellationTokenSource connection)
 {
     try
     {
         while (!connection.IsCancellationRequested)
         {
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

 static void Check(int result, string operation)
 {
     if (result < 0) throw new IOException($"GameInput error 0x{result:X8} while {operation}.");
 }

 public string[] Poll(out bool fresh){long timestamp=Interlocked.Read(ref received);int key=Volatile.Read(ref code);fresh=timestamp>0&&Environment.TickCount64-timestamp<500;if(fresh){Status($"Vader 5S • {backend} input active");return Codes.Contains(key)?[$"V:{key:X2}"]:[];}return [];}
 public void Dispose(){if(disposed)return;disposed=true;stop.Cancel();try{reader?.Wait(3000);}catch(AggregateException){}}
}



