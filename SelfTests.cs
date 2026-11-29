using SkiaSharp;
namespace SmartScreen;
public static class SelfTests
{
    public static void Run(Skin skin)
    {
        void Check(bool condition,string name){if(!condition)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);}
        var e=skin.Elements.Single(x=>x.Source=="game.fps");
        Check(Skin.ResolveColor(e,29)=="#EF4444","FPS below 30");
        Check(Skin.ResolveColor(e,30)=="#F59E0B","FPS 30 boundary");
        Check(Skin.ResolveColor(e,60)=="#EAB308","FPS 60 boundary");
        Check(Skin.ResolveColor(e,120)=="#22C55E","FPS 120 boundary");
        Check(Skin.ResolveColor(e,null)==e.MissingColor,"Missing FPS");
        var temp=skin.Elements.First(x=>x.Source=="cpu.temperature");
        Check(Skin.ResolveColor(temp,85)=="#EF4444","CPU warning");
        Check(Skin.ResolveColor(temp,59)=="#22C55E","CPU normal");
        var style=new ConditionalStyle();
        Check(style.Resolve(0,e,29)=="#EF4444","Initial band");
        Check(style.Resolve(0,e,30)=="#EF4444","FPS hysteresis holds");
        Check(style.Resolve(0,e,33)=="#F59E0B","FPS hysteresis releases");
        Check(style.Resolve(0,e,null)==e.MissingColor,"Missing clears state");
        Check(style.Resolve(0,e,30)=="#F59E0B","Hysteresis state reset");
        using var r=new Renderer(skin);
        var b=r.Render(new Dictionary<string,double?>{{"game.fps",25},{"cpu.temperature",85}},series:new Dictionary<string,double[]>{{"game.frametime",new[]{5.0,12.0,40.0}},{"game.frametime.sweep",new[]{5.0,12.0,40.0}}},timestamp:1000);
        Check(b.Width==320 && b.Height==480,"Render dimensions");
        Check(b.Pixels.Any(c=>c==SKColor.Parse("#EF4444")),"Warning rendered into actual bitmap");
        Check(b.Pixels.Any(c=>c==SKColor.Parse(skin.Background)),"Background rendered");
        Check(b.GetPixel(270,180)==SKColor.Parse("#EF4444"),"Graph spike visible");
        var a=Display.Encode(b);
        Check(a.Length==153600,"RGB565 frame length");
        using var pixel=new SKBitmap(1,1);pixel.SetPixel(0,0,SKColors.Red);
        Check(Display.Encode(pixel)[0]==0xf800,"RGB565 red");
        using var wire=new MemoryStream();
        using var display=new Display(wire);
        var frame=new ushort[320*480];
        frame[0]=0xf800;frame[^1]=0x001f;
        int initial=display.Update(frame);
        Check(initial>=307200&&initial==wire.Length,"First update sends entire frame despite budget");
        Check(display.Update(frame)==0,"Unchanged frame sends nothing");
        wire.SetLength(0);
        frame[321]=0x07e0;
        Check(display.Update(frame)==38,"Single dirty pixel refreshes aligned 4x4 region");
        var raw=wire.ToArray();Check(raw.Take(6).SequenceEqual(new byte[]{0,0,0,12,3,197})&&raw[16]==224&&raw[17]==7,"Aligned region header and RGB565 LE");
        using var r2=new Renderer(skin);
        var b2=r2.Render(new Dictionary<string,double?>{{"game.fps",25}},timestamp:1000);
        var first=Display.Encode(b2);
        b2=r2.Render(new Dictionary<string,double?>{{"game.fps",144}},timestamp:1025);
        Check(first.SequenceEqual(Display.Encode(b2)),"Refresh rate cache");
        b2=r2.Render(new Dictionary<string,double?>{{"game.fps",144}},timestamp:1050);
        Check(!first.SequenceEqual(Display.Encode(b2)),"Refresh rate cache expires"); using var icon=new SKBitmap(8,8);icon.Erase(SKColors.Green);using var iconRenderer=new Renderer(new Skin(1,320,480,"#000000",[new Element("image",8,8,24,24,"#FFFFFF",Source:"game.icon")]));var ib=iconRenderer.Render(new Dictionary<string,double?>(),gameIcon:icon);Check(ib.GetPixel(12,12)==SKColors.Green,"Dynamic game icon"); var iconCleared=iconRenderer.Render(new Dictionary<string,double?>(),timestamp:2000);Check(iconCleared.GetPixel(12,12)==SKColors.Black,"Missing game icon clears background");
    }
}





