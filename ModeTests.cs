using SkiaSharp;
namespace SmartScreen;
internal static class ModeTests
{
    internal static void Run(Skin game){
        void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);}
        var mode=new ScreenModeSelector();
        Check(!mode.IsGame(ScreenMode.Auto,false,0)&&!mode.IsGame(ScreenMode.Auto,true,100)&&!mode.IsGame(ScreenMode.Auto,true,800)&&mode.IsGame(ScreenMode.Auto,true,850),"Auto mode waits for sustained game activity");
        Check(mode.IsGame(ScreenMode.Auto,false,1000)&&mode.IsGame(ScreenMode.Auto,true,3000)&&mode.IsGame(ScreenMode.Auto,false,4000)&&mode.IsGame(ScreenMode.Auto,false,8999)&&!mode.IsGame(ScreenMode.Auto,false,9000),"Auto mode tolerates capture gaps and returns to desktop");
        Check(mode.IsGame(ScreenMode.Game,false,9100)&&!mode.IsGame(ScreenMode.Desktop,true,9200),"Manual screen modes override detection");
        var folder=Path.Combine(AppContext.BaseDirectory,"Skins","DeskClock");var desk=SkinPackages.Read(folder);
        using var r=new Renderer(desk,folder);var values=new Dictionary<string,double?>{{"cpu.load",35},{"cpu.temperature",54},{"gpu.load",12},{"gpu.temperature",42},{"ram.used",20.8},{"ram.load",65},{"gpu.vram.used",3.4},{"gpu.vram.load",28},{"network.download",2.68},{"network.upload",0.03}};
        var strings=new Dictionary<string,string?>{{"system.time","12:45"},{"system.date","30 ноября 2026"},{"cpu.name","Ryzen 7 5700X"},{"gpu.name","RTX 5070"}};
        var a=Display.Encode(r.Render(values,strings,timestamp:1000));using var wire=new MemoryStream();using var display=new Display(wire,game);display.Update(new ushort[153600]);display.SetSkin(desk);Check(display.Update(a)>=307200,"Layout change sends full baseline");
        values["network.download"]=3.2;var b=Display.Encode(r.Render(values,strings,timestamp:2100));Check(display.Update(b,singleRegion:true)>0,"Desktop dynamic regions replace game layout");
        display.SetSkin(game);Check(display.Update(new ushort[153600])>=307200,"Returning to game sends full baseline");
        using var image=SKImage.FromBitmap(r.Render(values,strings,timestamp:3200));using var png=image.Encode(SKEncodedImageFormat.Png,100);using var file=File.Create(Path.Combine(folder,"preview.png"));png.SaveTo(file);
    }
}
