using System.Diagnostics;
using System.Text.Json;
namespace SmartScreen;
internal static class PerfProbe
{
    internal static async Task Run(Skin skin,string directory,int seconds=10,bool desktop=false,int rotation=0){
        using var proc=Process.GetCurrentProcess();
        await using var monitor=new MonitorSession(skin,directory,false,desktop:desktop?skin:null,desktopDirectory:directory,mode:desktop?ScreenMode.Desktop:ScreenMode.Game,rotation:rotation);
        for(int i=0;i<50&&monitor.Snapshot.Pixels==null;i++)await Task.Delay(100);
        if(monitor.Snapshot.Pixels==null)throw new Exception("No rendered frame: "+monitor.Snapshot.SensorError);
        await Task.Delay(1000);
        proc.Refresh();var cpu=proc.TotalProcessorTime;long allocations=GC.GetTotalAllocatedBytes(true);int g2=GC.CollectionCount(2);var begin=monitor.Snapshot.RenderCount;var watch=Stopwatch.StartNew();
        for(int i=0;i<seconds;i++){await Task.Delay(1000);if(monitor.Snapshot.UsbStatus=="Остановлено"||monitor.Snapshot.SensorError!=null)throw new Exception("Monitor failure: "+monitor.Snapshot.SensorError);}
        proc.Refresh();var s=monitor.Snapshot;double elapsed=watch.Elapsed.TotalSeconds;
        Console.WriteLine(JsonSerializer.Serialize(new{seconds=elapsed,cpuPct=(proc.TotalProcessorTime-cpu).TotalSeconds/elapsed/Environment.ProcessorCount*100,workingMiB=proc.WorkingSet64/1048576.0,privateMiB=proc.PrivateMemorySize64/1048576.0,allocatedMiBPerSecond=(GC.GetTotalAllocatedBytes(true)-allocations)/1048576.0/elapsed,gen2=GC.CollectionCount(2)-g2,renderHz=(s.RenderCount-begin)/elapsed,sensors=s.Values.Count,usbBytes=s.Bytes}));
    }
}


