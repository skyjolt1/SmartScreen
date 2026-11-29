using System.Diagnostics;
namespace SmartScreen;
internal sealed record RuntimeReading(double CpuPercent,double WorkingMiB,double PrivateMiB,double AllocatedMiBPerSecond,double RenderMs,double UsbMs,double SensorMs,double EncodeMs,long UnchangedFrames,double CaptureCpuPercent=0,double CaptureWorkingMiB=0);
internal sealed class RuntimeMeter : IDisposable
{
    private readonly Process process=Process.GetCurrentProcess();
    private long time=Stopwatch.GetTimestamp();
    private TimeSpan cpu;
    private long allocated=GC.GetTotalAllocatedBytes(false);
    private RuntimeReading last=new(0,0,0,0,0,0,0,0,0);
    public RuntimeMeter(){cpu=process.TotalProcessorTime;}
    public RuntimeReading Read(double render,double usb,double sensor,double encode,long unchanged){
        long now=Stopwatch.GetTimestamp();double seconds=Stopwatch.GetElapsedTime(time,now).TotalSeconds;
        if(seconds>=1){
            process.Refresh();var total=process.TotalProcessorTime;long bytes=GC.GetTotalAllocatedBytes(false);
            last=new((total-cpu).TotalSeconds/seconds/Environment.ProcessorCount*100,process.WorkingSet64/1048576.0,process.PrivateMemorySize64/1048576.0,(bytes-allocated)/1048576.0/seconds,render,usb,sensor,encode,unchanged);
            time=now;cpu=total;allocated=bytes;
        }
        return last with{RenderMs=render,UsbMs=usb,SensorMs=sensor,EncodeMs=encode,UnchangedFrames=unchanged};
    }
    public void Dispose()=>process.Dispose();
}
