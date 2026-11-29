using System.Globalization;
namespace SmartScreen;
internal sealed record CapturedFrame(int Pid,string Chain,string App,string? Type,double? AppMs,double? DisplayMs,double? CpuBusy,double? GpuBusy,double? QpcMs=null,double? PresentedMs=null,double? PresentQpcMs=null);
internal sealed class FrameCsv
{
    private Dictionary<string,int>? cols;
    public bool HasHeader=>cols!=null;
    public CapturedFrame? Parse(string line){
        string[] fields=line.TrimStart('\uFEFF').Split(',');
        if(fields.Length>1&&fields[0].Equals("Application",StringComparison.OrdinalIgnoreCase)){
            cols=new(StringComparer.OrdinalIgnoreCase);
            for(int i=0;i<fields.Length;i++)cols[fields[i]]=i;
            return null;
        }
        if(cols==null)return null;
        string? Get(params string[] names){foreach(var n in names)if(cols.TryGetValue(n,out int i)&&i<fields.Length)return fields[i];return null;}
        double? Num(bool positive,params string[] names)=>double.TryParse(Get(names),NumberStyles.Float,CultureInfo.InvariantCulture,out double v)&&double.IsFinite(v)&&v>=0&&(!positive||v>0)?v:null;
        if(!int.TryParse(Get("ProcessID"),out int pid)||pid<=0||Get("SwapChainAddress") is not string chain)return null;
        var app=Num(true,"FrameTime","MsBetweenAppStart");
        var display=Num(true,"DisplayedTime","MsBetweenDisplayChange");
        var presented=Num(true,"MsBetweenPresents");if(app==null&&display==null&&presented==null)return null;
        var qpc=Num(true,"CPUStartQPCTime","CPUStartQPCTimeInMs");
        var latency=Num(false,"DisplayLatency","MsUntilDisplayed");
        return new(pid,chain,Get("Application")??"",Get("FrameType"),app,display,Num(false,"CPUBusy","MsCPUBusy"),Num(false,"GPUBusy","MsGPUBusy"),qpc.HasValue&&display.HasValue&&latency.HasValue?qpc+latency:qpc,presented,Num(true,"PresentStartQPCTime","TimeInMs")??qpc);
    }
}
internal sealed class FrameSweep
{
    internal const int Bins=50;
    private readonly double[] values=Enumerable.Repeat(double.NaN,Bins).ToArray();
    private readonly long[] ticks=Enumerable.Repeat(long.MinValue,Bins).ToArray();
    public void Add(long time,double ms){
        if(!double.IsFinite(ms)||ms<=0||time<0)return;
        long tick=time/100;int i=(int)(tick%Bins);
        if(ticks[i]>tick)return;
        if(ticks[i]!=tick){ticks[i]=tick;values[i]=ms;}else values[i]=Math.Max(values[i],ms);
    }
    public double[] Read(long time){
        long tick=time/100;
        return Enumerable.Range(0,Bins).Select(i=>ticks[i]!=long.MinValue&&tick-ticks[i]<Bins&&ticks[i]<=tick?values[i]:double.NaN).ToArray();
    }
}
internal static class FrameStats
{
    private static double? Fps(double[] values)=>values.Length>=1?1000/values.Average():null;
    internal static CapturedFrame[] Window(CapturedFrame[] history,double milliseconds=300){
        if(history.Length==0)return [];
        var timed=history.Where(f=>f.QpcMs.HasValue).ToArray();
        if(timed.Length>0){double latest=timed.Max(f=>f.QpcMs!.Value);return timed.Where(f=>latest-f.QpcMs!.Value<=milliseconds).ToArray();}
        return history.TakeLast(8).ToArray();
    }
    public static Dictionary<string,double?> Calculate(CapturedFrame[] recent,CapturedFrame[] history,bool usePresented=false){
        var result=new Dictionary<string,double?>();
        double[] display=recent.Where(f=>f.DisplayMs.HasValue).Select(f=>f.DisplayMs!.Value).ToArray();
        double[] app=recent.Where(f=>f.Type=="Application"&&f.AppMs.HasValue).Select(f=>f.AppMs!.Value).ToArray();
        bool typed=recent.Length>0&&recent.All(f=>f.Type is "Application" or "Intel XeSS-FG" or "AMD AFMF");
        result["game.fps.displayed"]=Fps(display);
        result["game.fps.rendered"]=typed?Fps(app):null;
        var presented=recent.Where(f=>f.PresentedMs.HasValue).Select(f=>f.PresentedMs!.Value).ToArray();result["game.fps.presented"]=Fps(presented);result["game.fps"]=usePresented?result["game.fps.presented"]:result["game.fps.displayed"]; if(usePresented)result["game.fps.displayed"]=null;
        var main=usePresented?presented:display;result["game.frametime"]=main.Length>0?main[^1]:null; result["game.fps.out"]=result["game.fps.displayed"];result["game.fps.game"]=result["game.fps.rendered"]; bool generated=recent.Any(f=>f.Type is "Intel XeSS-FG" or "AMD AFMF"); result["game.fps.fg_bonus"]=!usePresented&&typed&&generated&&result["game.fps.out"] is double output&&result["game.fps.game"] is double baseFps&&output>=baseFps?output-baseFps:null;
        var valid=history.Where(f=>usePresented?f.PresentedMs.HasValue:f.DisplayMs.HasValue).ToArray();
        var d=valid.Select(f=>(usePresented?f.PresentedMs:f.DisplayMs)!.Value).OrderDescending().ToArray();
        var timestamps=valid.Where(f=>f.QpcMs.HasValue).Select(f=>f.QpcMs!.Value).ToArray();
        bool warmed=timestamps.Length>=300&&timestamps.Max()-timestamps.Min()>=5000;
        if(warmed&&d.Length>=300)result["game.fps.low1"]=1000/d.Take((int)Math.Ceiling(d.Length*.01)).Average();
        if(warmed&&d.Length>=1000)result["game.fps.low01"]=1000/d.Take((int)Math.Ceiling(d.Length*.001)).Average();
        var last=recent.LastOrDefault(f=>f.Type=="Application")??recent.LastOrDefault();
        if(last!=null){result["game.cpu.busy"]=last.CpuBusy;result["game.gpu.busy"]=last.GpuBusy;}
        return result;
    }
}



