using System.Diagnostics;
using System.Runtime.InteropServices;
namespace SmartScreen;
internal sealed record TargetInfo(int Pid,string Name,bool Game,long? StartTicks=null);
internal static class CaptureTarget
{
    internal static bool GamePath(string? path)=>path!=null&&(path.Contains("\\steamapps\\common\\",StringComparison.OrdinalIgnoreCase)||path.Contains("\\GOG Games\\",StringComparison.OrdinalIgnoreCase)||path.Contains("\\Epic Games\\",StringComparison.OrdinalIgnoreCase));
    internal static bool KnownGame(string name)=>name.Equals("EscapeFromTarkov.exe",StringComparison.OrdinalIgnoreCase);
    internal static int Choose(TargetInfo? current,bool confirmed,bool fresh,TargetInfo? foreground,TargetInfo? knownRunning){
        if(foreground is {Game:true})return foreground.Pid;
        if(current is {Game:true})return current.Pid;
        if(knownRunning is {Game:true})return knownRunning.Pid;
        if(foreground!=null&&(current==null||!confirmed||!fresh||foreground.Pid!=current.Pid))return foreground.Pid;
        return current?.Pid??0;
    }
    [StructLayout(LayoutKind.Sequential)]private struct Rect{public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential)]private struct MonitorInfo{public int Size;public Rect Monitor,Work;public uint Flags;}
    [DllImport("user32.dll")]private static extern bool GetWindowRect(IntPtr window,out Rect rect);
    [DllImport("user32.dll")]private static extern IntPtr MonitorFromWindow(IntPtr window,uint flags);
    [DllImport("user32.dll",CharSet=CharSet.Auto)]private static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
    internal static bool FullScreen(IntPtr window){
        if(window==IntPtr.Zero||!GetWindowRect(window,out var r))return false;
        var info=new MonitorInfo{Size=Marshal.SizeOf<MonitorInfo>()};
        if(!GetMonitorInfo(MonitorFromWindow(window,2),ref info))return false;
        var m=info.Monitor;
        return Math.Abs(r.Left-m.Left)<=12&&Math.Abs(r.Top-m.Top)<=12&&Math.Abs(r.Right-m.Right)<=12&&Math.Abs(r.Bottom-m.Bottom)<=12;
    }
    internal static TargetInfo? FromPid(int pid){try{using var p=Process.GetProcessById(pid);long? started=null;try{started=p.StartTime.ToUniversalTime().Ticks;}catch{}return new(pid,p.ProcessName+".exe",true,started);}catch{return null;}}
    internal static bool SameProcess(TargetInfo? a,TargetInfo? b)=>a!=null&&b!=null&&a.Pid==b.Pid&&a.Name.Equals(b.Name,StringComparison.OrdinalIgnoreCase)&&(!a.StartTicks.HasValue||a.StartTicks==b.StartTicks);
    internal static bool RecognizedPath(string? path,IReadOnlySet<string>? remembered)=>GamePath(path)||(path!=null&&remembered?.Contains(path)==true);
    internal static bool IsGame(Process p,IntPtr hwnd,IReadOnlySet<string>? remembered=null){if(KnownGame(p.ProcessName+".exe")||FullScreen(hwnd))return true;try{return RecognizedPath(p.MainModule?.FileName,remembered);}catch{return false;}}
    internal static TargetInfo? KnownRunning(IReadOnlySet<string>? remembered=null){
        foreach(var p in Process.GetProcessesByName("EscapeFromTarkov"))using(p){
            try{if(p.MainWindowHandle!=IntPtr.Zero)return new(p.Id,"EscapeFromTarkov.exe",true);}catch{}
        }
        foreach(var p in Process.GetProcesses())using(p){try{if(p.Id!=Environment.ProcessId&&p.MainWindowHandle!=IntPtr.Zero&&RecognizedPath(p.MainModule?.FileName,remembered))return new(p.Id,p.ProcessName+".exe",true);}catch{}}
        return null;
    }
}





