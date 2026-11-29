using System.Diagnostics;
using System.Runtime.InteropServices;
namespace SmartScreen;
public sealed class FrameMonitor : IDisposable
{
    private sealed class Chain
    {
        public readonly Queue<(long Stamp,CapturedFrame Frame)> Frames=new();
        public readonly FrameSweep Sweep=new(); public readonly FrameSweep PresentedSweep=new();public long LastDisplay=-100000,LastPresented=-100000;
    }
    private readonly object gate=new();private IReadOnlySet<string> remembered=new HashSet<string>(StringComparer.OrdinalIgnoreCase);internal void SetRemembered(IReadOnlySet<string> paths)=>Volatile.Write(ref remembered,paths);private int nativePid;private int nativeGame;internal bool IsGame(int pid)=>pid>0&&(ManualPid==pid||(Volatile.Read(ref nativePid)==pid&&Volatile.Read(ref nativeGame)!=0)); private int manualPid;private TargetInfo? manualIdentity; internal int ManualPid{get=>Volatile.Read(ref manualPid);set{int p=Math.Max(0,value);if(p==Volatile.Read(ref manualPid))return;Volatile.Write(ref manualIdentity,p>0?CaptureTarget.FromPid(p):null);Volatile.Write(ref manualPid,p);}}private string? nativeName;private int requestedFpsWindow=400;private (int Pid,int Window,long Stamp,Dictionary<string,double> Rates)? sdkFps;private string? sdkStatus;
    private readonly Dictionary<(int,string),Chain> chains=new();
    private Process? process; private readonly CancellationTokenSource nativeStop=new(); private Task? nativeTask; private string backend="CSV fallback"; private string? apiFailure;
    private readonly string session="SmartScreen-"+Environment.ProcessId+"-"+Guid.NewGuid().ToString("N")[..8];
    private string? error; private long nextDiagnostic; private string? lastDiagnostic;
    private readonly CaptureSelection selector=new(); private int cachedPid;
    private string? cachedName;
    public string? Error { get { lock(gate)return error; } }
    [DllImport("user32.dll")]private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr hWnd,out uint pid);
    public FrameMonitor(){ var dll=PresentMonNative.FindDll(); if(dll!=null){nativeTask=Task.Factory.StartNew(()=>NativeLoop(dll),CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);}else{apiFailure="PresentMon Service SDK not installed";StartConsole();} }
    private void StartConsole(){
        var path=Path.Combine(AppContext.BaseDirectory,"Tools","PresentMon.exe");
        if(!File.Exists(path)){error="PresentMon executable missing";return;}
        try{
            var info=new ProcessStartInfo(path){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
            foreach(var arg in new[]{"--session_name",session,"--v2_metrics","--qpc_time_ms","--track_frame_type","--output_stdout","--no_console_stats","--no_track_input"})info.ArgumentList.Add(arg);
            process=Process.Start(info)!;
            var child=process;
            _=Task.Run(async()=>{
                try{
                    var parser=new FrameCsv();
                    while(await child.StandardOutput.ReadLineAsync() is string line){
                        if(parser.Parse(line) is CapturedFrame f)Add(f,Environment.TickCount64);
                    }
                    if(!parser.HasHeader)lock(gate)error??="PresentMon stopped without CSV data.";
                }catch(Exception e){lock(gate)error=e.Message;}
            });
            _=Task.Run(async()=>{try{while(await child.StandardError.ReadLineAsync() is string line){lock(gate)error=string.IsNullOrEmpty(error)?line:(error+"\n"+line)[Math.Max(0,error.Length+line.Length+1-4000)..];}}catch{}});
        }catch(Exception e){error=e.Message;}
    }
    private void NativeLoop(string dll){
        PresentMonNative? api=null;
        try{api=new PresentMonNative(dll);lock(gate)backend=api.Status;}
        catch(Exception ex){lock(gate)apiFailure=ex.Message;if(!nativeStop.IsCancellationRequested)StartConsole();return;}
        using(api){
            int tracked=0,previousManual=0;string name="";long nextLife=0,nextRetry=0,nextGameFps=0,nextTarget=0,nextKnown=0,lastFrame=-100000;bool confirmed=false;TargetInfo? current=null,known=null;
            while(!nativeStop.IsCancellationRequested){
                long now=Environment.TickCount64;
                if(now>=nextTarget){
                    nextTarget=now+250;
                    var hwnd=GetForegroundWindow();GetWindowThreadProcessId(hwnd,out var pid);
                    if(tracked>0&&now>=nextLife){nextLife=now+500;try{using var p=Process.GetProcessById(tracked);if(!string.Equals(p.ProcessName+".exe",name,StringComparison.OrdinalIgnoreCase))current=null;}catch{current=null;}}
                    TargetInfo? foreground=null;
                    if(pid>0&&pid!=Environment.ProcessId)try{using var p=Process.GetProcessById((int)pid);var exe=p.ProcessName+".exe";if(!Excluded.Contains(exe))foreground=new((int)pid,exe,CaptureTarget.IsGame(p,hwnd,Volatile.Read(ref remembered)));}catch{}
                    if(now>=nextKnown&&current?.Game!=true){nextKnown=now+2000;known=CaptureTarget.KnownRunning(Volatile.Read(ref remembered));} if(current==null&&known?.Pid==tracked&&tracked>0){known=CaptureTarget.KnownRunning(Volatile.Read(ref remembered));}
                    int manual=ManualPid;if(manual!=previousManual){current=null;confirmed=false;previousManual=manual;}var pinned=manual>0?CaptureTarget.FromPid(manual):null;if(manual>0&&!CaptureTarget.SameProcess(Volatile.Read(ref manualIdentity),pinned)){pinned=null;Volatile.Write(ref manualIdentity,null);}int target=manual>0?(pinned?.Pid??0):CaptureTarget.Choose(current,confirmed,now-lastFrame<=CaptureSelection.FreshMs,foreground,known);
                    if(target!=tracked){current=pinned?.Pid==target?pinned:foreground?.Pid==target?foreground:known?.Pid==target?known:null;tracked=target;name=current?.Name??"";confirmed=false;lastFrame=-100000;nextRetry=0;nextGameFps=0;lock(gate){chains.Clear();selector.Reset();sdkFps=null;sdkStatus=null;}}
                    else if(pinned!=null)current=pinned;else if(foreground?.Pid==tracked&&foreground.Game)current=foreground;
                    Volatile.Write(ref nativeGame,current?.Game==true?1:0);Volatile.Write(ref nativePid,tracked);Volatile.Write(ref nativeName,name);
                }
                if(now>=nextRetry){try{api.Poll(tracked,name,(f,t)=>{if(f.DisplayMs.HasValue||f.PresentedMs.HasValue){confirmed=true;lastFrame=t;}Add(f,t);});lock(gate)error=null;}catch(Exception e){lock(gate)error=e.Message;nextRetry=now+500;}}
                if(tracked>0&&confirmed&&now>=nextGameFps){nextGameFps=now+100;int w=Volatile.Read(ref requestedFpsWindow);var rates=api.ReadGameFps(w);lock(gate){sdkFps=(tracked,w,now,rates);sdkStatus=api.GameFpsStatus;}} if(nativeStop.Token.WaitHandle.WaitOne(25))break;
            }
        }
    }
    private static readonly HashSet<string> Excluded=new(StringComparer.OrdinalIgnoreCase){"dwm.exe","explorer.exe","SearchHost.exe","StartMenuExperienceHost.exe","ShellExperienceHost.exe","chrome.exe","msedge.exe","firefox.exe","brave.exe","opera.exe","Discord.exe","Steam.exe","steamwebhelper.exe","PresentMon.exe","SmartScreen.exe","ApplicationFrameHost.exe","Taskmgr.exe","Code.exe","msedgewebview2.exe","WindowsTerminal.exe","TextInputHost.exe","ChatGPT.exe","BsgLauncher.exe","EscapeFromTarkov_BE.exe","Gemini.exe","NVIDIA Overlay.exe","NVIDIA Share.exe","vivaldi.exe","Telegram.exe","Tabby.exe","TickTick.exe","mmc.exe","windhawk.exe","CHXSmartScreen.exe","PresentMonService.exe"};
    private void Add(CapturedFrame f,long now){
        if(f.Pid==Environment.ProcessId||(Excluded.Contains(f.App)&&f.Pid!=ManualPid))return;
        lock(gate){
            var key=(f.Pid,f.Chain);
            if(!chains.TryGetValue(key,out var chain)){
                if(chains.Count>=128){
                    var oldest=chains.MinBy(x=>x.Value.Frames.Last().Stamp).Key;chains.Remove(oldest);
                }
                chains[key]=chain=new();
            }
            var q=chain.Frames;q.Enqueue((now,f));
            while(q.Count>0&&(now-q.Peek().Stamp>10000||q.Count>10000))q.Dequeue();
            if(f.DisplayMs is double ms){chain.LastDisplay=now;chain.Sweep.Add(f.QpcMs is double t?(long)t:now,ms);}if(f.PresentedMs is double pm){chain.LastPresented=now;chain.PresentedSweep.Add(f.PresentQpcMs is double pt?(long)pt:now,pm);}
        }
    }
    public (Dictionary<string,double?> Values,string? Name,double[] History,double[] Sweep,int Pid,double? EventQpcMs,string Mode) Read(int fpsWindowMs=400){Volatile.Write(ref requestedFpsWindow,RefreshModes.NormalizeWindow(fpsWindowMs));
        GetWindowThreadProcessId(GetForegroundWindow(),out var pid);
        if(pid==Environment.ProcessId)pid=0;
        var now=Environment.TickCount64;
        CapturedFrame[] recent,history;double[] sweep;bool usePresented=false;double? sdkGame=null;
        lock(gate){
            var candidates=chains.Select(x=>new CaptureCandidate(x.Key.Item1,x.Key.Item2,Math.Max(x.Value.LastDisplay,x.Value.LastPresented),x.Value.Frames.Count(f=>now-f.Stamp<=CaptureSelection.FreshMs&&(f.Frame.DisplayMs.HasValue||f.Frame.PresentedMs.HasValue))));
            int preferred=ManualPid>0?ManualPid:Volatile.Read(ref nativePid);var best=selector.Select(preferred>0?preferred:(int)pid,now,preferred>0?candidates.Where(c=>c.Pid==preferred):candidates);
            if(best==null){ReportCapture(now,$"foreground={pid}; tracked={nativePid} {nativeName}; selected=none; chains={chains.Count}; error={error}");return(new(),null,[],[],0,null,"FPS");} ReportCapture(now,$"foreground={pid}; tracked={nativePid} {nativeName}; selected={best.Pid}; chain={best.Chain}; displayed={best.DisplayCount}; lastDisplayAgeMs={now-best.LastDisplay}; eventAgeMs={EventAge(chains[(best.Pid,best.Chain)].Frames.LastOrDefault(f=>f.Frame.DisplayMs.HasValue).Frame?.QpcMs)}; error={error}");
            pid=(uint)best.Pid;
            var chain=chains[(best.Pid,best.Chain)]; if(sdkFps is var sample&&sample.HasValue&&sample.Value.Pid==best.Pid&&sample.Value.Window==fpsWindowMs&&now-sample.Value.Stamp<=500&&sample.Value.Rates.TryGetValue(best.Chain,out var v))sdkGame=v;
            usePresented=now-chain.LastDisplay>300&&now-chain.LastPresented<=CaptureSelection.FreshMs;
            history=chain.Frames.Where(x=>now-x.Stamp<=10000).Select(x=>x.Frame).ToArray();
            if(usePresented)history=history.Select(f=>f with{QpcMs=f.PresentQpcMs}).ToArray();
            recent=FrameStats.Window(chain.Frames.Where(x=>now-x.Stamp<=CaptureSelection.FreshMs&&(usePresented?x.Frame.PresentedMs.HasValue:x.Frame.DisplayMs.HasValue)).Select(x=>usePresented?x.Frame with{QpcMs=x.Frame.PresentQpcMs}:x.Frame).ToArray(),RefreshModes.NormalizeWindow(fpsWindowMs));
            var graphTime=history.Where(f=>f.QpcMs.HasValue&&(usePresented?f.PresentedMs.HasValue:f.DisplayMs.HasValue)).Select(f=>f.QpcMs!.Value).DefaultIfEmpty(now).Max();
            sweep=(usePresented?chain.PresentedSweep:chain.Sweep).Read((long)graphTime);
        }
        if(recent.Length==0)return(new(),null,[],[],0,null,"FPS");
        if(cachedPid!=(int)pid){
            cachedPid=(int)pid;cachedName=Path.GetFileNameWithoutExtension(recent[^1].App);
            try{using var p=Process.GetProcessById((int)pid);var n=p.MainModule?.FileVersionInfo.ProductName;if(!string.IsNullOrWhiteSpace(n))cachedName=n;}catch{}
        }
        var stats=FrameStats.Calculate(recent,history,usePresented);stats["game.fps.game.sdk"]=sdkGame; if(sdkGame.HasValue&&stats["game.fps.fg_bonus"]==null)stats["game.fps.game"]=sdkGame; return(stats,cachedName,history.Where(f=>usePresented?f.PresentedMs.HasValue:f.DisplayMs.HasValue).Select(f=>(usePresented?f.PresentedMs:f.DisplayMs)!.Value).ToArray(),sweep,(int)pid,recent.Where(f=>f.QpcMs.HasValue).Select(f=>f.QpcMs).Max(),usePresented?"FPS P":"FPS D");
    }
    private static string EventAge(double? qpc){if(qpc is not double t)return "n/a";double age=Stopwatch.GetTimestamp()*1000.0/Stopwatch.Frequency-t;return age>=-100&&age<=60000?Math.Max(0,age).ToString("0.0"):"n/a";}
    private void ReportCapture(long now,string report){ if(now<nextDiagnostic)return;nextDiagnostic=now+2000;lastDiagnostic=backend+"; "+sdkStatus+(apiFailure==null?"":"; API fallback: "+apiFailure)+"; "+report; } public string? CaptureDiagnostic { get { lock(gate)return lastDiagnostic; } }
    public void Dispose(){ nativeStop.Cancel(); try{nativeTask?.Wait(2000);}catch{}
        if(process==null)return;
        try{
            if(!process.HasExited){
                var info=new ProcessStartInfo(process.StartInfo.FileName){UseShellExecute=false,CreateNoWindow=true};
                info.ArgumentList.Add("--session_name");info.ArgumentList.Add(session);info.ArgumentList.Add("--terminate_existing_session");
                using var end=Process.Start(info);end?.WaitForExit(1500);
                if(!process.WaitForExit(1500))process.Kill();
            }
        }catch{}finally{process.Dispose();}
    }
}


















