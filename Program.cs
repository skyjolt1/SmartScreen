using SkiaSharp;
using System.Text.Json;
using System.Diagnostics;
using SmartScreen;
if(args.Length==0||args.Contains("--gui")||args.Contains("--gui-smoke")){int i=Array.IndexOf(args,"--rotation");Gui.Run(args.Contains("--gui-smoke"),args.Contains("--start-minimized"),i>=0&&i+1<args.Length?int.Parse(args[i+1]):null);return;}
if(args.Contains("--export-previews")){int i=Array.IndexOf(args,"--export-previews");if(i+1>=args.Length)throw new ArgumentException("Output directory required");string output=Path.GetFullPath(args[i+1]);Directory.CreateDirectory(output);foreach(var folder in Directory.EnumerateDirectories(Path.Combine(AppContext.BaseDirectory,"Skins"))){if(!File.Exists(Path.Combine(folder,"skin.json")))continue;string path=Path.Combine(output,Path.GetFileName(folder)+".png");File.WriteAllBytes(path,SkinPreview.Render(folder));Console.WriteLine(path);}return;}
if(args.Contains("--monitor-check")){using var monitor=new FrameMonitor();var timer=Stopwatch.StartNew();while(timer.ElapsedMilliseconds<5000){Thread.Sleep(250);var f=monitor.Read(500);if(f.Pid>0&&f.Values.GetValueOrDefault("game.fps") is double fps){Console.WriteLine($"Selected PID={f.Pid}; {f.Name}; FPS={fps:F1}; GAME={f.Values.GetValueOrDefault("game.fps.game")}; {monitor.CaptureDiagnostic}");return;}}Console.Error.WriteLine(monitor.CaptureDiagnostic+" | "+monitor.Error);Environment.ExitCode=1;return;}
if(args.Contains("--capture-check")){int i=Array.IndexOf(args,"--capture-check");int pid=int.Parse(args[i+1]);using var proc=Process.GetProcessById(pid);using var api=new PresentMonNative(PresentMonNative.FindDll()!);int count=0,displayCount=0,present=0;var types=new Dictionary<string,int>();var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<4000){api.Poll(pid,proc.ProcessName+".exe",(f,t)=>{count++;string type=f.Type??"Unknown";types[type]=types.GetValueOrDefault(type)+1;if(f.DisplayMs.HasValue)displayCount++;if(f.PresentedMs.HasValue)present++;});Thread.Sleep(25);}Console.WriteLine($"PID={pid}; frames={count}; displayed={displayCount}; presented={present}");foreach(var kv in api.ReadGameFps(500))Console.WriteLine($"chain={kv.Key}; application FPS={kv.Value:F1}");foreach(var kv in types)Console.WriteLine($"FrameType {kv.Key}: {kv.Value}");Console.WriteLine(api.GameFpsStatus);return;}
if(args.Contains("--api-check")){var dll=PresentMonNative.FindDll();if(dll==null){Console.WriteLine("PresentMon SDK not installed");Environment.ExitCode=2;return;}try{using var api=new PresentMonNative(dll);Console.WriteLine(api.Status+" | "+dll+" | "+api.GameFpsStatus);}catch(Exception e){Console.Error.WriteLine(e.Message);Environment.ExitCode=1;}return;}
if(args.Contains("--telemetry-check")){using var s=new Sensors();var v=s.Read();foreach(var kv in v.Where(kv=>!kv.Key.Contains(".raw.")).OrderBy(kv=>kv.Key))Console.WriteLine($"{kv.Key}={kv.Value}");foreach(var kv in s.Names)Console.WriteLine($"{kv.Key}={kv.Value}");return;}
if(args.Contains("--sensor-report")){using var s=new Sensors();s.Read();Console.WriteLine(JsonSerializer.Serialize(s.Names));Console.WriteLine(s.CpuTemperatureDiagnostic);Console.WriteLine(CpuAccessReport.Read());return;}
if(args.Contains("--cpu-sensors")){using var s=new Sensors();s.Read();foreach(var n in s.CpuLoadNames())Console.WriteLine(n);return;}
var argsList=args.ToList();bool preview=argsList.Contains("--preview"),once=argsList.Contains("--once");
var skinIndex=argsList.IndexOf("--skin");
var skinPath=skinIndex>=0&&skinIndex+1<argsList.Count?Path.GetFullPath(argsList[skinIndex+1]):Path.Combine(AppContext.BaseDirectory,"Skins","Industrial","skin.json");
var skin=JsonSerializer.Deserialize<Skin>(File.ReadAllText(skinPath),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!;
skin.Validate();
if(argsList.Contains("--soak-test")){await PerfProbe.Run(skin,Path.GetDirectoryName(skinPath)!,seconds:30,desktop:true,rotation:skin.Width==480?90:0);return;}
if(argsList.Contains("--perf-test")){await PerfProbe.Run(skin,Path.GetDirectoryName(skinPath)!,desktop:argsList.Contains("--desktop-perf"));return;}
if(argsList.Contains("--self-test")){SelfTests.Run(skin);FrameTests.Run();GraphicsTests.Run();PerformanceTests.Run();UsbRegressionTests.Run(skin);PipelineTests.Run(skin);FastRefreshTests.Run(skin);FrequencyTests.Run(skin);SmoothingThemeTests.Run();PackageTests.Run(skin);ModeTests.Run(skin);CatalogTests.Run();PowerTests.Run(skin);RotationTests.Run(skin);UniversalSkinTests.Run();return;}
using var stop=new CancellationTokenSource();
Console.CancelKeyPress+=(_,e)=>{e.Cancel=true;stop.Cancel();};
int rotationArg=argsList.IndexOf("--rotation");int cliRotation=rotationArg>=0&&rotationArg+1<argsList.Count?ScreenRotation.Normalize(int.Parse(argsList[rotationArg+1])):skin.Width==480?90:0;skin=SkinOrientation.Adapt(skin,cliRotation,argsList.Contains("--fit"));using var renderer=new Renderer(skin,Path.GetDirectoryName(skinPath));
using var frames=new FrameMonitor();using var identity=new GameIdentity();
using var display=new Display(ScreenRotation.Layout(skin,cliRotation));
var clock=Stopwatch.StartNew();
var durationIndex=argsList.IndexOf("--duration"); if(durationIndex>=0 && durationIndex+1<argsList.Count && int.TryParse(argsList[durationIndex+1],out int seconds) && seconds>0)stop.CancelAfter(TimeSpan.FromSeconds(seconds));
Dictionary<string,double?> values=new();Dictionary<string,string?> names=new();
using var first=new ManualResetEventSlim();
var sampleTask=Task.Run(()=>{
    try{using var sensors=new Sensors();while(!stop.IsCancellationRequested){Volatile.Write(ref values,sensors.Read());Volatile.Write(ref names,new Dictionary<string,string?>(sensors.Names));if(once)Console.WriteLine(sensors.CpuTemperatureDiagnostic);first.Set();if(stop.Token.WaitHandle.WaitOne(1000))break;}}
    catch(Exception e){Console.Error.WriteLine("Sensors: "+e.Message);first.Set();}
});
first.Wait(TimeSpan.FromSeconds(5));
ushort[]? latest=null;
var tx=preview||once?Task.CompletedTask:Task.Run(()=>{
    long retry=0;
    while(!stop.IsCancellationRequested){
        var image=Volatile.Read(ref latest);
        if(image!=null&&clock.ElapsedMilliseconds>=retry){
            var start=clock.ElapsedMilliseconds;
            try{int n=display.Update(image,singleRegion:true);long delay=Math.Max(n==0?20:0,(long)Math.Ceiling(n/230.0)-(clock.ElapsedMilliseconds-start));if(stop.Token.WaitHandle.WaitOne((int)delay))break;continue;}
            catch(Exception e){display.Disconnect();Console.Error.WriteLine("USB: "+e.Message);retry=clock.ElapsedMilliseconds+3000;}
        }
        if(stop.Token.WaitHandle.WaitOne(100))break;
    }
});
long lastPreview=-1000;string? lastError=null;
try{
    while(!stop.IsCancellationRequested){
        long start=clock.ElapsedMilliseconds;
        var snapshot=new Dictionary<string,double?>(Volatile.Read(ref values));
        var frame=frames.Read();foreach(var pair in frame.Values)snapshot[pair.Key]=pair.Value;
        if(frames.Error is string error&&error!=lastError){Console.Error.WriteLine(error);lastError=error;}
        var series=new Dictionary<string,double[]>{{"game.frametime",frame.History},{"game.frametime.sweep",frame.Sweep}};
        var game=identity.Resolve(frame.Pid,frame.Name);var strings=new Dictionary<string,string?>(Volatile.Read(ref names)){{"game.name",game.Name},{"game.fps.mode",frame.Mode},{"game.fps.label",frame.Mode=="FPS D"?"OUT":frame.Mode=="FPS P"?"PRESENT":"FPS"}};var bitmap=renderer.Render(snapshot,strings,series,gameIcon:game.Icon);
        if(once||(preview&&start-lastPreview>=1000)){
            using var img=SKImage.FromBitmap(bitmap);using var data=img.Encode(SKEncodedImageFormat.Png,100);using var stream=File.Create(Path.Combine(Environment.CurrentDirectory,"preview.png"));data.SaveTo(stream);lastPreview=start;
        }
        if(!preview){
            if(once){try{display.Update(ScreenRotation.Rotate(Display.Encode(bitmap),cliRotation),int.MaxValue);Console.WriteLine($"USB write completed: {display.BytesSent} bytes, {display.PacketsSent} packets.");}catch(Exception e){Console.Error.WriteLine(e.Message);Environment.ExitCode=1;}}
            else Volatile.Write(ref latest,ScreenRotation.Rotate(Display.Encode(bitmap),cliRotation));
        }
        if(once){Console.WriteLine(JsonSerializer.Serialize(snapshot.Where(x=>!x.Key.Contains(".raw.")).ToDictionary()));break;}
        if(stop.Token.WaitHandle.WaitOne((int)Math.Max(0,25-(clock.ElapsedMilliseconds-start))))break;
    }
}finally{stop.Cancel();Task.WaitAll(sampleTask,tx);Console.WriteLine($"USB totals: {display.BytesSent} bytes; {display.PacketsSent} packets; {clock.Elapsed.TotalSeconds:F2}s");}



































