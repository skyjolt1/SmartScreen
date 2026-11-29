using System.Diagnostics;
using System.Runtime.InteropServices;
namespace SmartScreen;
// ABI: GameTechDev/PresentMon v2.3.1 IntelPresentMon/PresentMonAPI2/PresentMonAPI.h.
internal sealed class PresentMonNative : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] internal struct QueryElement{
        public int Metric,Stat;public uint DeviceId,ArrayIndex;public ulong Offset,Size;
        public QueryElement(int metric){Metric=metric;Stat=0;DeviceId=ArrayIndex=0;Offset=Size=0;}
    }
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]private delegate int Open(out IntPtr session);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]private delegate int Handle(IntPtr handle);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]private delegate int SetUInt(IntPtr handle,uint value);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]private delegate int Register(IntPtr session,out IntPtr query,[In,Out] QueryElement[] elements,ulong count,out uint bytes);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]private delegate int Consume(IntPtr query,uint pid,[Out] byte[] buffer,ref uint count);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]private delegate int RegisterDynamic(IntPtr session,out IntPtr query,[In,Out] QueryElement[] elements,ulong count,double windowMs,double offsetMs);
    private IntPtr library,session,query; private IntPtr dynamicQuery; private Handle? freeDynamic; private RegisterDynamic? registerDynamic; private Consume? pollDynamic; private int dynamicWindow; private QueryElement[] dynamicElements=[]; private byte[] dynamicBuffer=[];private int dynamicStride; internal string? GameFpsStatus{get;private set;}
    private Handle? close,free;private SetUInt? start,stop;private Consume? consume;
    private int tracked;private string app="";private uint stride;
    private readonly QueryElement[] elements=[new(1),new(7),new(8),new(9),new(14),new(17),new(24),new(63),new(78),new(77)];
    private byte[] buffer=[];
    internal string Status{get;private set;}="";
    internal static string? FindDll(){
        string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Intel","PresentMon");
        if(!Directory.Exists(root))return null;
        return Directory.EnumerateFiles(root,"PresentMonAPI2.dll",SearchOption.AllDirectories).FirstOrDefault();
    }
    private T Fn<T>(string name) where T:Delegate=>Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(library,name));
    private static void Check(int status,string operation){if(status!=0)throw new IOException(operation+" PM_STATUS="+status);}
    internal PresentMonNative(string path){
        try{
            library=NativeLibrary.Load(path);
            close=Fn<Handle>("pmCloseSession");free=Fn<Handle>("pmFreeFrameQuery");
            start=Fn<SetUInt>("pmStartTrackingProcess");stop=Fn<SetUInt>("pmStopTrackingProcess");consume=Fn<Consume>("pmConsumeFrames");
            Check(Fn<Open>("pmOpenSession")(out session),"pmOpenSession");
            int flush=Fn<SetUInt>("pmSetEtwFlushPeriod")(session,20);
            Check(Fn<Register>("pmRegisterFrameQuery")(session,out query,elements,(ulong)elements.Length,out stride),"pmRegisterFrameQuery");
            if(stride==0||stride>4096)throw new IOException("Unexpected PresentMon blob size");
            for(int i=0;i<elements.Length;i++){
                ulong expected=i==7?4UL:8UL;
                if(elements[i].Size!=expected||elements[i].Offset+expected>stride)throw new IOException("Unexpected PresentMon metric layout: "+elements[i].Metric);
            }
            buffer=new byte[checked((int)stride*256)];
            Status="API, ETW flush "+(flush==0?"20 ms":"request failed "+flush);try{freeDynamic=Fn<Handle>("pmFreeDynamicQuery");registerDynamic=Fn<RegisterDynamic>("pmRegisterDynamicQuery");pollDynamic=Fn<Consume>("pmPollDynamicQuery");EnsureDynamic(400);}catch(Exception e){GameFpsStatus=e.Message;}
        }catch{Dispose();throw;}
    }
    internal void Poll(int pid,string name,Action<CapturedFrame,long> add){
        if(pid!=tracked){
            if(tracked>0)stop!(session,(uint)tracked);
            tracked=0;
            if(pid<=0)return;
            int status=start!(session,(uint)pid);
            if(status!=0&&status!=7)throw new IOException("pmStartTrackingProcess PM_STATUS="+status);
            tracked=pid;app=name;
        }
        if(tracked==0)return;
        for(int batch=0;batch<4;batch++){
            uint count=256;Check(consume!(query,(uint)tracked,buffer,ref count),"pmConsumeFrames");
            if(count>256)throw new IOException("Invalid frame count");
            long arrived=Environment.TickCount64;
            for(int i=0;i<count;i++){
                int b=checked(i*(int)stride);
                int O(int k)=>b+checked((int)elements[k].Offset);
                double? D(int k,bool positive=true){double n=BitConverter.ToDouble(buffer,O(k));return double.IsFinite(n)&&n>=0&&(!positive||n>0)?n:null;}
                ulong ticks=BitConverter.ToUInt64(buffer,O(1));
                double? stamp=ticks>0?ticks*1000.0/Stopwatch.Frequency:null;
                double? latency=D(6,false),display=D(5),appMs=D(2),presented=D(8);ulong pt=BitConverter.ToUInt64(buffer,O(9));double? presentStamp=pt>0?pt*1000.0/Stopwatch.Frequency:stamp;
                if(display==null&&appMs==null&&presented==null)continue;
                int type=BitConverter.ToInt32(buffer,O(7));
                string? frameType=type switch{2=>"Application",50=>"Intel XeSS-FG",100=>"AMD AFMF",_=>null};
                add(new CapturedFrame(tracked,BitConverter.ToUInt64(buffer,O(0)).ToString("X"),app,frameType,appMs,display,D(3,false),D(4,false),stamp.HasValue&&display.HasValue&&latency.HasValue?stamp+latency:stamp,presented,presentStamp),arrived);
            }
            if(count<256)break;
        }
    }
    private void EnsureDynamic(int window){
        if(dynamicWindow==window)return;
        if(dynamicQuery!=IntPtr.Zero){freeDynamic?.Invoke(dynamicQuery);dynamicQuery=IntPtr.Zero;}
        dynamicWindow=window;
        try{
            if(registerDynamic==null||pollDynamic==null)throw new IOException("Application FPS dynamic API unavailable");
            // v2.3.1 wrapper calculates blob stride as last element offset plus size.
            dynamicElements=[new QueryElement(1),new QueryElement(62){Stat=1}];
            Check(registerDynamic(session,out dynamicQuery,dynamicElements,(ulong)dynamicElements.Length,window,0),"Application FPS dynamic query");
            ulong size=dynamicElements[^1].Offset+dynamicElements[^1].Size;
            if(size==0||size>4096||dynamicElements.Any(e=>e.Size!=8||e.Offset+8>size))throw new IOException("Unexpected dynamic metric layout");
            dynamicStride=(int)size;dynamicBuffer=new byte[checked(dynamicStride*64)];GameFpsStatus="Application FPS SDK ready";
        }catch(Exception e){GameFpsStatus=e.Message;if(dynamicQuery!=IntPtr.Zero){freeDynamic?.Invoke(dynamicQuery);dynamicQuery=IntPtr.Zero;}}
    }
    internal Dictionary<string,double> ReadGameFps(int window){
        EnsureDynamic(window);var result=new Dictionary<string,double>();if(dynamicQuery==IntPtr.Zero||tracked<=0)return result;
        try{
            uint count=64;int status=pollDynamic!(dynamicQuery,(uint)tracked,dynamicBuffer,ref count);if(status!=0){GameFpsStatus="Application FPS poll status "+status;return result;}
            if(count>64)throw new IOException("Invalid swapchain count");
            for(int i=0;i<count;i++){int b=i*dynamicStride;ulong chain=BitConverter.ToUInt64(dynamicBuffer,b+(int)dynamicElements[0].Offset);double fps=BitConverter.ToDouble(dynamicBuffer,b+(int)dynamicElements[1].Offset);if(double.IsFinite(fps)&&fps>0&&fps<=10000)result[chain.ToString("X")]=fps;}
            GameFpsStatus="Application FPS SDK ready";
        }catch(Exception e){GameFpsStatus=e.Message;}
        return result;
    }
    public void Dispose(){ if(dynamicQuery!=IntPtr.Zero){try{freeDynamic?.Invoke(dynamicQuery);}catch{}dynamicQuery=IntPtr.Zero;}
        if(tracked>0&&session!=IntPtr.Zero)try{stop?.Invoke(session,(uint)tracked);}catch{}
        tracked=0;
        if(query!=IntPtr.Zero)try{free?.Invoke(query);}catch{}query=IntPtr.Zero;
        if(session!=IntPtr.Zero)try{close?.Invoke(session);}catch{}session=IntPtr.Zero;
        if(library!=IntPtr.Zero){NativeLibrary.Free(library);library=IntPtr.Zero;}
    }
}


