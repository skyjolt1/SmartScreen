using System.Text.Json;
using SkiaSharp;
namespace SmartScreen;
internal static class SmoothingThemeTests
{
    internal static void Run(){
        void Check(bool test,string name){if(!test)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);}
        Check(RefreshModes.Windows.SequenceEqual(Enumerable.Range(1,20).Select(i=>50*i))&&RefreshModes.NormalizeWindow(1000)==1000&&RefreshModes.NormalizeWindow(75)==400,"50-1000 ms window settings");
        var f=new FpsSmoother();
        Check(f.Read(100,10,"FPS D",1000,400,false)==100&&f.Read(50,10,"FPS D",1050,400,false)==50,"Smoothing disabled is exact passthrough");
        Check(f.Read(100,10,"FPS D",1100,400,true)==100,"EMA initializes without stale history");
        var next=f.Read(50,10,"FPS D",1250,400,true);
        Check(next.HasValue&&Math.Abs(next.Value-(50+50*Math.Exp(-1)))<1e-8,"EMA uses frame timestamp, tau 150 ms");
        Check(f.Read(20,10,"FPS D",1250,400,true)==next,"EMA does not repeat filtering without new frame");
        Check(f.Read(70,20,"FPS D",1300,400,true)==70&&f.Read(90,20,"FPS P",1350,400,true)==90,"EMA resets for game and source changes");
        Check(f.Read(40,20,"FPS P",1400,800,true)==40&&f.Read(null,20,"FPS P",1450,800,true)==null&&f.Read(70,20,"FPS P",1500,800,true)==70,"EMA resets on window changes and missing data");
        Check(f.Read(100,20,"FPS P",1550,800,false)==100,"EMA can be disabled immediately");
        var values=new Dictionary<string,double?>{{"game.fps",123},{"game.fps.out",123},{"game.fps.game",72},{"game.fps.fg_bonus",51},{"ram.load",57.5},{"cpu.power",64},{"gpu.power",157},{"gpu.clock",2720},{"game.fps.low1",94},{"game.frametime",8.1},{"cpu.load",46},{"gpu.load",78},{"cpu.temperature",63},{"gpu.temperature",71},{"ram.used",18.4},{"gpu.vram.used",7.2}};
        for(int i=0;i<8;i++)values["cpu.core["+i+"].load"]=15+i*11;
        var strings=new Dictionary<string,string?>{{"game.name","Escape from Tarkov"},{"game.fps.mode","FPS D"},{"game.fps.label","OUT"},{"cpu.name","Ryzen 7 5700X"},{"gpu.name","RTX 5070"}};
        var graph=Enumerable.Range(0,50).Select(i=>i%12==0?35d:6+i%9d).ToArray();
        var series=new Dictionary<string,double[]>{{"game.frametime.sweep",graph}};
        foreach(var name in new[]{"Porcelain","Verdant","GlassCards","BenchmarkNeon","CompactOverlay"}){
            string folder=Path.Combine(AppContext.BaseDirectory,"Skins",name);
            var skin=JsonSerializer.Deserialize<Skin>(File.ReadAllText(Path.Combine(folder,"skin.json")),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!;
            skin.Validate();using var r=new Renderer(skin,folder);using var wire=new MemoryStream();using var display=new Display(wire,skin);
            using var icon=new SKBitmap(24,24);icon.Erase(SKColors.DarkBlue);
            var bmp=r.Render(values,strings,series,timestamp:1000,gameIcon:icon);
            Check(bmp.Width==320&&bmp.Height==480&&bmp.GetPixel(319,479)==SKColor.Parse(skin.Background),name+" validates and renders expected background");
            var initial=Display.Encode(bmp);display.Update(initial);
            using(var image=SKImage.FromBitmap(bmp))using(var data=image.Encode(SKEncodedImageFormat.Png,100))using(var stream=File.Create(Path.Combine(folder,"preview.png")))data.SaveTo(stream);
            values["game.fps"]=124;
            var changed=Display.Encode(r.Render(values,strings,series,timestamp:1100,gameIcon:icon));
            int bytes=display.Update(changed,singleRegion:true);
            Check(bytes>0&&display.LastWriteWasFps&&bytes<16000,name+" retains prioritized compact FPS update");
            values["game.fps"]=123;
        }
    }
}


