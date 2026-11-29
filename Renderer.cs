using SkiaSharp;
using System.Globalization;
namespace SmartScreen;
public sealed class Renderer : IDisposable
{
    private readonly Skin skin;
    private readonly SKBitmap bitmap;
    private readonly SKTypeface face=SKTypeface.FromFamilyName("Segoe UI",SKFontStyle.Bold);
    private readonly ConditionalStyle style=new();
    private readonly Dictionary<int,SKBitmap> assets=new(); private readonly Dictionary<int,SKTypeface> fonts=new();
    private readonly Dictionary<int,(long Time,double? Value,string? Text,double[]? Series)> cache=new();
    public Renderer(Skin skin,string? directory=null){
        this.skin=skin;bitmap=new(skin.Width,skin.Height,SKColorType.Bgra8888,SKAlphaType.Opaque);
        string root=Path.GetFullPath(directory??AppContext.BaseDirectory)+Path.DirectorySeparatorChar;
        try{
            for(int i=0;i<skin.Elements.Length;i++){
                var e=skin.Elements[i]; if(e.FontFile!=null){var f=SkinGraphics.AssetPath(root,e.FontFile);if(Path.GetExtension(f).ToLowerInvariant() is not (".ttf" or ".otf"))throw new InvalidDataException("Unsupported font file");fonts[i]=SKTypeface.FromFile(f)??throw new InvalidDataException("Invalid font");} if(e.Type!="image"||e.Source=="game.icon")continue;
                var path=Path.GetFullPath(Path.Combine(root,e.File??throw new InvalidDataException("Missing image file")));
                if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Asset outside skin");
                // Do not traverse reparse points in imported assets.
                for(string? part=path;part!=null&&part.Length>=root.Length;part=Path.GetDirectoryName(part))
                    if((File.GetAttributes(part)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Asset symlink");
                using var codec=SKCodec.Create(path)??throw new InvalidDataException("Bad image");
                if(codec.Info.Width>4096||codec.Info.Height>4096)throw new InvalidDataException("Image too large");
                assets[i]=SKBitmap.Decode(codec)??throw new InvalidDataException("Bad image");
            }
        }catch{Dispose();throw;}
    }
    private sealed record Visual(double? Value,string? Text,double[]? Series,SKColor Color,SKBitmap? Icon);
    private readonly Dictionary<int,Visual> visuals=new(); private readonly Dictionary<int,(int Rate,double Next)> fpsDeadlines=new();
    private readonly Dictionary<int,SKFont> drawFonts=new();
    private readonly List<SKRectI> dirty=new();
    internal IReadOnlyList<SKRectI> DirtyRects=>dirty;
    internal int RepaintPixels{get;private set;} internal bool FpsUpdated{get;private set;}
    private static SKRectI Bounds(Element e)=>new(e.X,e.Y,e.X+e.Width,e.Y+e.Height);
    private static bool Intersects(SKRectI a,SKRectI b)=>a.Left<b.Right&&a.Right>b.Left&&a.Top<b.Bottom&&a.Bottom>b.Top;
    private void Invalidate(SKRectI rect){
        for(int i=0;i<dirty.Count;){var r=dirty[i];if(Intersects(rect,r)){rect=new(Math.Min(rect.Left,r.Left),Math.Min(rect.Top,r.Top),Math.Max(rect.Right,r.Right),Math.Max(rect.Bottom,r.Bottom));dirty.RemoveAt(i);i=0;}else i++;}dirty.Add(rect);
    }
    public SKBitmap Render(IReadOnlyDictionary<string,double?> values,IReadOnlyDictionary<string,string?>? strings=null,IReadOnlyDictionary<string,double[]>? series=null,long? timestamp=null,SKBitmap? gameIcon=null,bool forceFull=false,int? fpsRefreshHz=null)
    {
        long now=timestamp??Environment.TickCount64;dirty.Clear();FpsUpdated=false;bool first=visuals.Count==0;
        for(int i=0;i<skin.Elements.Length;i++){
            var e=skin.Elements[i];
            bool had=cache.TryGetValue(i,out var sample);
            bool iconChanged=e.Source=="game.icon"&&(!visuals.TryGetValue(i,out var oldIcon)||!ReferenceEquals(oldIcon.Icon,gameIcon));
            if(e.Source=="game.fps"&&fpsRefreshHz.HasValue){
                int hz=RefreshModes.Normalize(fpsRefreshHz.Value);double interval=1000.0/hz;
                if(fpsDeadlines.TryGetValue(i,out var due)&&due.Rate==hz){
                    if(now+0.0001<due.Next)continue;
                    double next=due.Next+interval*(Math.Floor(Math.Max(0,now-due.Next)/interval)+1);
                    fpsDeadlines[i]=(hz,next);
                }else fpsDeadlines[i]=(hz,now+interval);
            }else if(had&&!iconChanged&&now-sample.Time<1000.0/e.RefreshHz)continue;
            if(had&&e.Source==null)continue;
            double? v=e.Source!=null&&values.TryGetValue(e.Source,out var n)?n:null;
            string? s=e.Source!=null&&strings!=null&&strings.TryGetValue(e.Source,out var st)?st:null;
            double[]? graph=e.Source!=null&&series!=null&&series.TryGetValue(e.Source,out var arr)?arr:null;
            cache[i]=(now,v,s,graph);
            var color=SKColor.Parse(s!=null?e.Color:style.Resolve(i,e,v));
            if(e.Gradient is {Length:>1} stops && e.Rules is not {Length:>0} && v is double val && double.IsFinite(val))color=SkinGraphics.ColorAt(stops,val);
            string? str=e.Type=="text"?(s??(e.Source==null?e.Text??"":v.HasValue&&double.IsFinite(v.Value)?v.Value.ToString(e.Format,CultureInfo.InvariantCulture)+e.Suffix:"--")):null;
            var visual=new Visual(e.Type is "bar" or "arc"?v:null,str,graph?.ToArray(),color,e.Source=="game.icon"?gameIcon:null);
            if(visuals.TryGetValue(i,out var old)&&old.Value==visual.Value&&old.Text==visual.Text&&old.Color==visual.Color&&ReferenceEquals(old.Icon,visual.Icon)&&((old.Series==null&&graph==null)||(old.Series!=null&&graph!=null&&old.Series.AsSpan().SequenceEqual(graph))))continue;
            visuals[i]=visual;if(e.Source=="game.fps")FpsUpdated=true;
            Invalidate(Bounds(e));
        }
        if(first||forceFull){dirty.Clear();dirty.Add(new SKRectI(0,0,skin.Width,skin.Height));}
        RepaintPixels=dirty.Sum(r=>r.Width*r.Height);
        if(dirty.Count==0)return bitmap;
        using var canvas=new SKCanvas(bitmap);using var paint=new SKPaint{IsAntialias=true};
        foreach(var r in dirty){
            canvas.Save();canvas.ClipRect(new SKRect(r.Left,r.Top,r.Right,r.Bottom));canvas.Clear(SKColor.Parse(skin.Background));
            for(int i=0;i<skin.Elements.Length;i++)if(Intersects(r,Bounds(skin.Elements[i])))Draw(canvas,paint,i,visuals[i]);
            canvas.Restore();
        }
        canvas.Flush();return bitmap;
    }
    private void Draw(SKCanvas canvas,SKPaint paint,int i,Visual visual){
        var e=skin.Elements[i];var value=visual.Value;var bounds=SKRect.Create(e.X,e.Y,e.Width,e.Height);
        canvas.Save();canvas.ClipRect(bounds);paint.Color=visual.Color;paint.Style=SKPaintStyle.Fill;
        if(e.Type=="text"&&!drawFonts.ContainsKey(i))drawFonts[i]=new SKFont(fonts.TryGetValue(i,out var custom)?custom:face,e.FontSize);
            if(e.Type=="rect")DrawPanel(canvas,paint,e,bounds);
            else if(e.Type=="image"){paint.Color=SKColors.White;var icon=e.Source=="game.icon"?visual.Icon:assets[i];if(icon!=null)canvas.DrawBitmap(icon,bounds,paint);}
            else if(e.Type=="bar"){
                SkinGraphics.DrawBar(canvas,paint,e,bounds,value);
            }else if(e.Type=="arc"){
                float inset=e.StrokeWidth/2+1;var oval=new SKRect(bounds.Left+inset,bounds.Top+inset,bounds.Right-inset,bounds.Bottom-inset);
                paint.Style=SKPaintStyle.Stroke;paint.StrokeWidth=e.StrokeWidth;paint.StrokeCap=SKStrokeCap.Round;var color=paint.Color;paint.Color=SKColor.Parse(e.TrackColor);canvas.DrawArc(oval,e.ArcStart,e.ArcSweep,false,paint);paint.Color=color;
                if(value.HasValue&&double.IsFinite(value.Value))canvas.DrawArc(oval,e.ArcStart,(float)(e.ArcSweep*Math.Clamp((value.Value-e.Min)/(e.Max-e.Min),0,1)),false,paint);
            }else if(e.Type=="graph"){
                paint.Color=SKColor.Parse(e.TrackColor);canvas.DrawRect(bounds,paint);
                var a=visual.Series;
                if(a!=null && a.Length>0){
                    // One column per bucket; use max to keep short spikes visible.
                    int buckets=Math.Min(e.Width,a.Length); float? previousX=null,previousY=null;
                    for(int j=0;j<buckets;j++){
                        int start=j*a.Length/buckets,end=(j+1)*a.Length/buckets;double max=double.NegativeInfinity;
                        for(int k=start;k<end;k++)if(double.IsFinite(a[k]))max=Math.Max(max,a[k]);
                        if(!double.IsFinite(max)){previousX=previousY=null;continue;}
                        float x=e.X+j*e.Width/(float)buckets;
                        float h=(float)(e.Height*Math.Clamp((max-e.Min)/(e.Max-e.Min),0,1));
                        paint.Color=SKColor.Parse(Skin.ResolveColor(e,max));if(e.LineGraph){float cx=x+e.Width/(2f*buckets),cy=e.Y+e.Height-h;paint.StrokeWidth=e.LineWidth;if(previousX.HasValue&&previousY.HasValue)canvas.DrawLine(previousX.Value,previousY.Value,cx,cy,paint);else canvas.DrawCircle(cx,cy,1,paint);previousX=cx;previousY=cy;}else canvas.DrawRect(SKRect.Create(x,e.Y+e.Height-h,Math.Max(1,e.Width/(float)buckets),h),paint);
                    }
                }
            }else{
                var font=drawFonts[i];
                var str=visual.Text??"";
                var align=e.Align switch{"center"=>SKTextAlign.Center,"right"=>SKTextAlign.Right,_=>SKTextAlign.Left};
                float x=e.Align switch{"center"=>e.X+e.Width/2f,"right"=>e.X+e.Width,_=>e.X};
                if(e.FixedDigits>0&&str.Length<=e.FixedDigits&&str.All(c=>char.IsAsciiDigit(c)||c==45)){DrawFixedDigits(canvas,paint,font,e,str);canvas.Restore();return;} if(font.MeasureText(str)>e.Width){string ell="\u2026";while(str.Length>0&&font.MeasureText(str+ell)>e.Width)str=str[..^1];str+=ell;} canvas.DrawText(str,x,e.Y+e.FontSize,align,font,paint);
            }
        canvas.Restore();
    }
    private static void DrawPanel(SKCanvas canvas,SKPaint paint,Element e,SKRect bounds){
        void Shape(SKRect r){float radius=Math.Min(e.Radius,Math.Min(r.Width,r.Height)/2);if(radius>0)canvas.DrawRoundRect(r,radius,radius,paint);else canvas.DrawRect(r,paint);}
        var original=paint.Color;
        using(var shader=e.FillEndColor==null?null:SKShader.CreateLinearGradient(new SKPoint(bounds.Left,bounds.Top),new SKPoint(bounds.Right,bounds.Bottom),[original,SKColor.Parse(e.FillEndColor)],null,SKShaderTileMode.Clamp)){
            paint.Shader=shader;Shape(bounds);paint.Shader=null;
        }
        if(e.GlowColor!=null&&e.GlowRadius>0){using var blur=SKMaskFilter.CreateBlur(SKBlurStyle.Normal,e.GlowRadius);paint.MaskFilter=blur;paint.Color=SKColor.Parse(e.GlowColor);paint.Style=SKPaintStyle.Stroke;paint.StrokeWidth=2;var r=bounds;r.Inflate(-Math.Min(e.GlowRadius,Math.Min(bounds.Width,bounds.Height)/4),-Math.Min(e.GlowRadius,Math.Min(bounds.Width,bounds.Height)/4));Shape(r);paint.MaskFilter=null;}
        if(e.OutlineColor!=null&&e.OutlineWidth>0){var r=bounds;r.Inflate(-Math.Min(e.OutlineWidth/2,r.Width/4),-Math.Min(e.OutlineWidth/2,r.Height/4));paint.Color=SKColor.Parse(e.OutlineColor);paint.Style=SKPaintStyle.Stroke;paint.StrokeWidth=e.OutlineWidth;Shape(r);}
        paint.Style=SKPaintStyle.Fill;paint.Color=original;
    }
    private static void DrawFixedDigits(SKCanvas canvas,SKPaint paint,SKFont font,Element e,string text){
        float widest=0;foreach(char c in "0123456789-")widest=Math.Max(widest,font.MeasureText(c.ToString()));
        float slot=Math.Min(e.Width/(float)e.FixedDigits,(float)Math.Ceiling(widest/4)*4+4);
        float width=slot*e.FixedDigits;
        float left=e.Align switch{"center"=>e.X+(e.Width-width)/2,"right"=>e.X+e.Width-width,_=>e.X};
        var padded=text.PadLeft(e.FixedDigits);
        for(int i=0;i<padded.Length;i++)if(padded[i]!=32){
            canvas.Save();canvas.ClipRect(SKRect.Create(left+i*slot,e.Y,slot,e.Height));
            canvas.DrawText(padded[i].ToString(),left+(i+.5f)*slot,e.Y+e.FontSize,SKTextAlign.Center,font,paint);canvas.Restore();
        }
    }
    public void Dispose(){foreach(var f in drawFonts.Values)f.Dispose();foreach(var a in assets.Values)a.Dispose();foreach(var f in fonts.Values)f.Dispose();bitmap.Dispose();face.Dispose();}
}











