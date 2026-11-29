using SkiaSharp;
namespace SmartScreen;
public sealed record Rule(double? Below, double? AtLeast, string Color);
public sealed record Element(string Type, int X, int Y, int Width, int Height, string Color, string? Source = null, string? Text = null, string Format = "0", string Suffix = "", float FontSize = 20, double Min = 0, double Max = 100, Rule[]? Rules = null, string MissingColor = "#777777", double Hysteresis = 0, int Priority = 10, int RefreshHz = 2, string? File = null, string Align = "left", string Direction = "right", int Segments = 1, float Gap = 0, string TrackColor = "#30343A", string? FontFile = null, ColorStop[]? Gradient = null, int FixedDigits = 0, float Radius = 0, float StrokeWidth = 5, float ArcStart = 135, float ArcSweep = 270, bool LineGraph = false, string? FillEndColor = null, string? OutlineColor = null, float OutlineWidth = 1, string? GlowColor = null, float GlowRadius = 0, float LineWidth = 1.5f);
public sealed record Skin(int Version, int Width, int Height, string Background, Element[] Elements)
{
    public void Validate()
    {
        if (Version != 1 || !((Width==320&&Height==480)||(Width==480&&Height==320)) || Elements == null || Elements.Length>500) throw new InvalidDataException("Unsupported skin.");
        SKColor.Parse(Background);
        foreach (var e in Elements){
            if (e.X < 0 || e.Y < 0 || e.Width <= 0 || e.Height <= 0 || (long)e.X + e.Width > Width || (long)e.Y + e.Height > Height || e.Type is not ("text" or "bar" or "rect" or "graph" or "image" or "arc") || !double.IsFinite(e.Min)||!double.IsFinite(e.Max)||e.Max <= e.Min || !double.IsFinite(e.Hysteresis)||e.Hysteresis<0 || e.RefreshHz<1||e.RefreshHz>50 || !float.IsFinite(e.Radius)||e.Radius<0||!float.IsFinite(e.StrokeWidth)||e.StrokeWidth<=0||e.StrokeWidth>40||!float.IsFinite(e.ArcStart)||!float.IsFinite(e.ArcSweep)||e.ArcSweep<=0||e.ArcSweep>360||e.FixedDigits<0 || e.FixedDigits>6 || (e.FixedDigits>0&&e.Type!="text") || e.Priority<0||e.Priority>100 || !float.IsFinite(e.FontSize)||e.FontSize<=0||e.FontSize>480 || e.Align is not ("left" or "center" or "right"))
                throw new InvalidDataException("Invalid element: " + e);
            if(!float.IsFinite(e.OutlineWidth)||e.OutlineWidth<0||e.OutlineWidth>20||!float.IsFinite(e.GlowRadius)||e.GlowRadius<0||e.GlowRadius>16||!float.IsFinite(e.LineWidth)||e.LineWidth<=0||e.LineWidth>12)throw new InvalidDataException("Invalid effect geometry");foreach(var c in new[]{e.FillEndColor,e.OutlineColor,e.GlowColor})if(c!=null)SKColor.Parse(c);SKColor.Parse(e.Color);SKColor.Parse(e.MissingColor);SKColor.Parse(e.TrackColor); if(e.Direction is not ("left" or "right" or "up" or "down" or "center" or "centerVertical") || e.Segments<1 || e.Segments>100 || !float.IsFinite(e.Gap) || e.Gap<0 || (e.Segments-1)*e.Gap >= (e.Direction is "up" or "down" or "centerVertical" ? e.Height : e.Width))throw new InvalidDataException("Invalid bar geometry"); if(e.Gradient is { } g){if(g.Length<2||g.Length>32)throw new InvalidDataException("Invalid gradient");for(int i=0;i<g.Length;i++){SKColor.Parse(g[i].Color);if(!double.IsFinite(g[i].Value)||(i>0&&g[i].Value<=g[i-1].Value))throw new InvalidDataException("Invalid gradient stops");}}
            foreach(var r in e.Rules??[]){SKColor.Parse(r.Color);if(r.Below.HasValue&&r.AtLeast.HasValue&&r.Below<=r.AtLeast)throw new InvalidDataException("Invalid color range");}
        }
    }
    public static string ResolveColor(Element e, double? value)
    {
        if (value is null || !double.IsFinite(value.Value)) return e.Source == null ? e.Color : e.MissingColor;
        foreach (var rule in e.Rules ?? [])
            if ((!rule.Below.HasValue || value < rule.Below) && (!rule.AtLeast.HasValue || value >= rule.AtLeast)) return rule.Color;
        return e.Color;
    }
}
public sealed class ConditionalStyle
{
    private readonly Dictionary<int,string> previous=new();
    public string Resolve(int index,Element e,double? v)
    {
        string next=Skin.ResolveColor(e,v);
        if(v==null||!double.IsFinite(v.Value)){previous.Remove(index);return next;}
        if(e.Hysteresis>0 && previous.TryGetValue(index,out var old) && old!=next){
            // Preserve previous band near either boundary; compare effective first-match colors.
            if(Skin.ResolveColor(e,v-e.Hysteresis)==old || Skin.ResolveColor(e,v+e.Hysteresis)==old) return old;
        }
        previous[index]=next;return next;
    }
}






