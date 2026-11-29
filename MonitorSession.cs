using System.Diagnostics;
using SkiaSharp;
namespace SmartScreen;
internal sealed record MonitorSnapshot(ushort[]? Pixels, Dictionary<string,double?> Values, string? AppName, string? CaptureError, string UsbStatus, long Bytes, long Packets, string? SensorError, long RenderCount, RuntimeReading? Runtime=null,string? CpuTemperatureDiagnostic=null,string? CaptureDiagnostic=null,double FpsWriteAgeMs=-1,int RepaintPixels=0,double FpsWritesHz=0,double RenderHz=0,int FpsTargetHz=20,int FpsWindow=400,bool FpsSmoothed=false,string ActiveMode="Game",Dictionary<string,string?>? SensorNames=null,int Width=320,int Height=480);
internal sealed class MonitorSession : IAsyncDisposable
{
    private readonly CancellationTokenSource stop=new(); private readonly AutoResetEvent imageReady=new(false);
    private readonly Task worker;
    private MonitorSnapshot snapshot=new(null,new(),null,null,"Подключение...",0,0,null,0);
    public MonitorSnapshot Snapshot=>Volatile.Read(ref snapshot);
    private IReadOnlyDictionary<string,string> sources=new Dictionary<string,string>();internal void SetSources(IReadOnlyDictionary<string,string>? map)=>Volatile.Write(ref sources,map==null?new Dictionary<string,string>():new Dictionary<string,string>(map)); private int brightness=-1,blanked,managePower;internal bool ManagePower{get=>Volatile.Read(ref managePower)!=0;set=>Volatile.Write(ref managePower,value?1:0);}internal int Brightness{get=>Volatile.Read(ref brightness);set=>Volatile.Write(ref brightness,Math.Clamp(value,-1,50));}internal bool Blanked{get=>Volatile.Read(ref blanked)!=0;set=>Volatile.Write(ref blanked,value?1:0);} private IReadOnlySet<string> remembered=new HashSet<string>(StringComparer.OrdinalIgnoreCase);internal void SetRemembered(IEnumerable<string>? paths)=>Volatile.Write(ref remembered,new HashSet<string>(paths??[],StringComparer.OrdinalIgnoreCase));private int screenMode;internal ScreenMode Mode{get=>(ScreenMode)Volatile.Read(ref screenMode);set=>Volatile.Write(ref screenMode,(int)value);} private int manualPid;public int ManualPid{get=>Volatile.Read(ref manualPid);set=>Volatile.Write(ref manualPid,Math.Max(0,value));} private int fpsSmoothing;public bool FpsSmoothing{get=>Volatile.Read(ref fpsSmoothing)!=0;set=>Volatile.Write(ref fpsSmoothing,value?1:0);} private int sendToDisplay;private int fpsRefreshHz=10;private int fpsWindowMs=400;public int FpsWindowMs{get=>Volatile.Read(ref fpsWindowMs);set=>Volatile.Write(ref fpsWindowMs,RefreshModes.NormalizeWindow(value));}public int FpsRefreshHz{get=>Volatile.Read(ref fpsRefreshHz);set=>Volatile.Write(ref fpsRefreshHz,RefreshModes.Normalize(value));} private long fpsWrites;
    public bool SendToDisplay { get=>Volatile.Read(ref sendToDisplay)!=0; set=>Volatile.Write(ref sendToDisplay,value?1:0); }
    private sealed record Published(ushort[] Pixels,double? EventQpcMs,Skin Layout); private Published? latest; private double lastFpsWriteAge=-1;
    private Dictionary<string,double?> readings=new(); private Dictionary<string,string?> names=new();
    private string? sensorError,captureError;
    private string usbStatus="Подключение...";
    private long bytes,packets; private long usbStarted; private string? tempDiagnostic; private double sensorMs,usbMs;
    public MonitorSession(Skin skin,string directory,bool send,int fpsHz=10,int fpsWindow=400,bool fpsSmooth=false,Skin? desktop=null,string? desktopDirectory=null,ScreenMode mode=ScreenMode.Game,int rotation=0){Mode=mode;
        SendToDisplay=send;FpsRefreshHz=fpsHz;FpsWindowMs=fpsWindow;FpsSmoothing=fpsSmooth;
        worker=Task.Factory.StartNew(()=>Run(skin,directory,desktop,desktopDirectory,rotation),CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default).Unwrap();
    }
    private async Task Run(Skin skin,string directory,Skin? desktop,string? desktopDirectory,int rotation){
        var token=stop.Token;skin=SkinOrientation.Adapt(skin,rotation);if(desktop!=null)desktop=SkinOrientation.Adapt(desktop,rotation);
        try{
            using var gameRenderer=new Renderer(skin,directory);using var deskRenderer=desktop==null?null:new Renderer(desktop,desktopDirectory);var gameEncoder=new FrameEncoder(skin.Width,skin.Height);var deskEncoder=new FrameEncoder(skin.Width,skin.Height);var gameLayout=ScreenRotation.Layout(skin,rotation);var deskLayout=desktop==null?null:ScreenRotation.Layout(desktop,rotation);ushort[]? lastLogical=null,lastPhysical=null;var modes=new ScreenModeSelector();bool? lastGame=null; using var meter=new RuntimeMeter();
            using var frames=new FrameMonitor();using var identity=new GameIdentity();var fpsFilter=new FpsSmoother();
            var sampler=Task.Factory.StartNew(()=>{
                try{
                    using var sensors=new Sensors();bool reportWritten=false;
                    while(!token.IsCancellationRequested){
                        var sw=Stopwatch.StartNew(); Volatile.Write(ref readings,sensors.Read());Volatile.Write(ref names,new Dictionary<string,string?>(sensors.Names));Volatile.Write(ref tempDiagnostic,sensors.CpuTemperatureDiagnostic);if(!reportWritten&&SendToDisplay){CpuAccessReport.Save(sensors.CpuTemperatureDiagnostic);reportWritten=true;} Volatile.Write(ref sensorMs,sw.Elapsed.TotalMilliseconds);
                        if(token.WaitHandle.WaitOne(1000))break;
                    }
                }catch(Exception e){Volatile.Write(ref sensorError,e.Message);}
            },CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
            var transmitter=Task.Factory.StartNew(()=>{
                using var display=new Display(gameLayout);Skin activeLayout=gameLayout; var wakeHandles=new WaitHandle[]{token.WaitHandle,imageReady};
                bool wasEnabled=false,wasBlanked=false,managedPower=false; ushort[]? completed=null;
                while(!token.IsCancellationRequested){
                    if(!SendToDisplay){
                        if(wasEnabled)display.Disconnect(); completed=null;
                        wasEnabled=false;wasBlanked=false;Volatile.Write(ref usbStatus,"Предпросмотр без USB");
                        if(token.WaitHandle.WaitOne(150))break;
                        continue;
                    }
                    wasEnabled=true;
                    var published=Volatile.Read(ref latest); var pixels=published?.Pixels;
                    if(pixels==null){if(WaitHandle.WaitAny(wakeHandles,100)==0)break;continue;}
                    var sw=Stopwatch.StartNew();
                    try{
                        if(Blanked){managedPower=true;if(!wasBlanked){display.Power(false);wasBlanked=true;completed=null;}Volatile.Write(ref usbStatus,"Экран выключен по блокировке Windows");if(token.WaitHandle.WaitOne(150))break;continue;}if(managedPower||ManagePower||Brightness>=0){managedPower=true;display.Power(true,Brightness);wasBlanked=false;} if(!ReferenceEquals(activeLayout,published!.Layout)){activeLayout=published.Layout;display.SetSkin(activeLayout);completed=null;} if(ReferenceEquals(completed,pixels)){Volatile.Write(ref usbStatus,"Запись USB выполнена");if(WaitHandle.WaitAny(wakeHandles,100)==0)break;continue;} Volatile.Write(ref usbStarted,Environment.TickCount64);int count=display.Update(pixels,singleRegion:true); if(display.LastWriteWasFps)Interlocked.Increment(ref fpsWrites); if(display.LastWriteWasFps&&published?.EventQpcMs is double stamp){double age=Stopwatch.GetTimestamp()*1000.0/Stopwatch.Frequency-stamp;Volatile.Write(ref lastFpsWriteAge,age>=0&&age<60000?age:-1);}Volatile.Write(ref usbStarted,0); Volatile.Write(ref usbMs,sw.Elapsed.TotalMilliseconds); completed=count==0?pixels:null;
                        Volatile.Write(ref usbStatus,"Запись USB выполнена");
                        Interlocked.Exchange(ref bytes,display.BytesSent);
                        Interlocked.Exchange(ref packets,display.PacketsSent);
                        if(count==0){if(WaitHandle.WaitAny(wakeHandles,100)==0)break;}else if(token.WaitHandle.WaitOne((int)Math.Max(0,Math.Ceiling(count/230.0)-sw.ElapsedMilliseconds)))break;
                    }catch(Exception e){
                        Volatile.Write(ref usbStarted,0);display.Disconnect();wasBlanked=false;completed=null;Volatile.Write(ref usbStatus,"USB: "+e.Message);
                        if(token.WaitHandle.WaitOne(3000))break;
                    }
                }
            },CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
            try{
                long count=0,unchanged=0,prevWrites=0,prevRender=0,measureAt=Stopwatch.GetTimestamp();double writeHz=0,renderHz=0;double? fpsEventStamp=null;
                while(!token.IsCancellationRequested){
                    var sw=Stopwatch.StartNew();
                    var values=new Dictionary<string,double?>(Volatile.Read(ref readings));TelemetryCatalog.Apply(values,Volatile.Read(ref sources));
                    frames.SetRemembered(Volatile.Read(ref remembered));frames.ManualPid=ManualPid;var frame=frames.Read(FpsWindowMs);
                    foreach(var kv in frame.Values)values[kv.Key]=kv.Value; double? rawFps=values.GetValueOrDefault("game.fps");values["game.fps.raw"]=rawFps;values["game.fps"]=fpsFilter.Read(rawFps,frame.Pid,frame.Mode,frame.EventQpcMs,FpsWindowMs,FpsSmoothing);
                    captureError=frames.Error;bool isGame=desktop==null||modes.IsGame(Mode,frames.IsGame(frame.Pid)&&rawFps.HasValue,Environment.TickCount64);bool changedMode=lastGame!=isGame;lastGame=isGame;var renderer=isGame?gameRenderer:deskRenderer!;var encoder=isGame?gameEncoder:deskEncoder;var layout=isGame?gameLayout:deskLayout!;if(changedMode)fpsEventStamp=null;
                    var game=identity.Resolve(frame.Pid,frame.Name); var strings=new Dictionary<string,string?>(Volatile.Read(ref names)){{"game.name",game.Name},{"game.fps.mode",frame.Mode},{"game.fps.label",frame.Mode=="FPS D"?"OUT":frame.Mode=="FPS P"?"PRESENT":"FPS"}}; var now=DateTime.Now;strings["system.time"]=now.ToString("HH:mm");strings["system.date"]=now.ToString("dd MMMM yyyy",System.Globalization.CultureInfo.GetCultureInfo("ru-RU"));strings["system.day"]=now.ToString("dddd",System.Globalization.CultureInfo.GetCultureInfo("ru-RU")); var bitmap=renderer.Render(values,strings,new Dictionary<string,double[]>{{"game.frametime",frame.History},{"game.frametime.sweep",frame.Sweep}},gameIcon:game.Icon,fpsRefreshHz:FpsRefreshHz,forceFull:changedMode);
                    double renderMs=sw.Elapsed.TotalMilliseconds; var enc=Stopwatch.StartNew(); var pixels=encoder.Encode(bitmap,renderer.DirtyRects); double encodeMs=enc.Elapsed.TotalMilliseconds; bool imageChanged=changedMode||!ReferenceEquals(pixels,lastLogical); if(!imageChanged)unchanged++; var runtime=meter.Read(renderMs,Volatile.Read(ref usbMs),Volatile.Read(ref sensorMs),encodeMs,unchanged);
                    if(renderer.FpsUpdated)fpsEventStamp=frame.EventQpcMs; if(!ReferenceEquals(lastLogical,pixels)){lastLogical=pixels;lastPhysical=ScreenRotation.Rotate(pixels,rotation);} Volatile.Write(ref latest,new Published(lastPhysical!,fpsEventStamp,layout));if(imageChanged)imageReady.Set();
                    double seconds=Stopwatch.GetElapsedTime(measureAt).TotalSeconds;if(seconds>=1){long writes=Interlocked.Read(ref fpsWrites);writeHz=(writes-prevWrites)/seconds;renderHz=(count-prevRender)/seconds;prevWrites=writes;prevRender=count;measureAt=Stopwatch.GetTimestamp();} Volatile.Write(ref snapshot,new(pixels,values,game.Name,captureError,Volatile.Read(ref usbStarted)>0&&Environment.TickCount64-Volatile.Read(ref usbStarted)>3000?"USB: write stalled":Volatile.Read(ref usbStatus),Interlocked.Read(ref bytes),Interlocked.Read(ref packets),Volatile.Read(ref sensorError),++count,runtime,Volatile.Read(ref tempDiagnostic),frames.CaptureDiagnostic,Volatile.Read(ref lastFpsWriteAge),renderer.RepaintPixels,writeHz,renderHz,FpsRefreshHz,FpsWindowMs,FpsSmoothing,isGame?"Game":"Desktop",Volatile.Read(ref names),bitmap.Width,bitmap.Height));
                    if(token.WaitHandle.WaitOne((int)Math.Max(0,(isGame?RefreshModes.RenderPollMs(FpsRefreshHz):100)-sw.ElapsedMilliseconds)))break;
                }
            }finally{stop.Cancel();await Task.WhenAll(sampler,transmitter);}
        }catch(Exception ex){Volatile.Write(ref snapshot,Snapshot with{SensorError="Ядро: "+ex.Message,UsbStatus="Остановлено"});}
    }
    public async ValueTask DisposeAsync(){stop.Cancel();try{await worker;}finally{imageReady.Dispose();stop.Dispose();}}
}
























