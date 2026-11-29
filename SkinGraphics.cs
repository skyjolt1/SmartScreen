using SkiaSharp;
namespace SmartScreen;
public sealed record ColorStop(double Value,string Color);
internal static class SkinGraphics
{
    internal static string AssetPath(string root,string relative)
    {
        root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(root))+Path.DirectorySeparatorChar; if(Path.IsPathRooted(relative))throw new InvalidDataException("Asset must be relative");
        var path=Path.GetFullPath(Path.Combine(root,relative));
        if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Asset outside skin");
        for(string? part=path;part!=null&&part.Length>=root.Length;part=Path.GetDirectoryName(part))
            if((File.GetAttributes(part)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Asset symlink");
        if(new FileInfo(path).Length>16*1024*1024)throw new InvalidDataException("Asset exceeds size limit");
        return path;
    }
    internal static SKColor ColorAt(ColorStop[] stops,double value)
    {
        if(value<=stops[0].Value)return SKColor.Parse(stops[0].Color);
        if(value>=stops[^1].Value)return SKColor.Parse(stops[^1].Color);
        for(int i=1;i<stops.Length;i++)if(value<=stops[i].Value){
            var a=SKColor.Parse(stops[i-1].Color);var b=SKColor.Parse(stops[i].Color);
            double t=(value-stops[i-1].Value)/(stops[i].Value-stops[i-1].Value);
            byte Mix(byte x,byte y)=>(byte)Math.Round(x+(y-x)*t);
            return new SKColor(Mix(a.Red,b.Red),Mix(a.Green,b.Green),Mix(a.Blue,b.Blue),Mix(a.Alpha,b.Alpha));
        }
        return SKColor.Parse(stops[^1].Color);
    }
    internal static void DrawBar(SKCanvas canvas,SKPaint paint,Element e,SKRect b,double? v)
    {
        var fill=paint.Color;var bg=SKColor.Parse(e.TrackColor);
        bool vertical=e.Direction is "up" or "down" or "centerVertical";
        bool reverse=e.Direction is "left" or "up";
        bool center=e.Direction is "center" or "centerVertical";
        float length=vertical?b.Height:b.Width;
        float ratio=v.HasValue&&double.IsFinite(v.Value)?(float)Math.Clamp((v.Value-e.Min)/(e.Max-e.Min),0,1):0;
        int n=e.Segments;float gap=n>1?e.Gap:0,cell=(length-gap*(n-1))/n;
        if(cell<=0)return;
        float begin=center?length*(1-ratio)/2:reverse?length*(1-ratio):0;
        float end=center?length*(1+ratio)/2:reverse?length:length*ratio;
        for(int i=0;i<n;i++){
            float start=i*(cell+gap),finish=start+cell;
            SKRect Rect(float l,float r)=>vertical?SKRect.Create(b.Left,b.Top+l,b.Width,r-l):SKRect.Create(b.Left+l,b.Top,r-l,b.Height);
            paint.Color=bg;canvas.DrawRect(Rect(start,finish),paint);
            float l=Math.Max(begin,start),r=Math.Min(end,finish);
            if(r>l){paint.Color=fill;canvas.DrawRect(Rect(l,r),paint);}
        }
    }
}

