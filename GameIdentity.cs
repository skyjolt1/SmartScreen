using SkiaSharp;
using System.Diagnostics;
using System.Drawing;
namespace SmartScreen;
internal sealed class GameIdentity : IDisposable
{
    private int pid;
    private string? name;
    private SKBitmap? bitmap;
    public (string? Name,SKBitmap? Icon) Resolve(int processId,string? fallback){
        if(pid==processId)return(name,bitmap);
        pid=processId;bitmap?.Dispose();bitmap=null;name=fallback;
        if(processId<=0)return(null,null);
        try{
            using var p=Process.GetProcessById(processId);if(p.ProcessName.Equals("EscapeFromTarkov",StringComparison.OrdinalIgnoreCase))name="Escape from Tarkov";string? path=p.MainModule?.FileName;
            if(path==null)return(name,null);
            var n=FileVersionInfo.GetVersionInfo(path).ProductName;
            if(!string.IsNullOrWhiteSpace(n))name=n;
            if(string.Equals(Path.GetFileNameWithoutExtension(path),"EscapeFromTarkov",StringComparison.OrdinalIgnoreCase))name="Escape from Tarkov";
            using var icon=Icon.ExtractAssociatedIcon(path);
            if(icon!=null){
                using var image=icon.ToBitmap();
                using var stream=new MemoryStream();image.Save(stream,System.Drawing.Imaging.ImageFormat.Png);
                stream.Position=0;bitmap=SKBitmap.Decode(stream);
            }
        }catch{}
        return(name,bitmap);
    }
    public void Dispose()=>bitmap?.Dispose();
}

