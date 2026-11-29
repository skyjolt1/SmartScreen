using SkiaSharp;
namespace SmartScreen;
internal static class SkinPreview
{
    internal static byte[] Render(string folder,int? rotation=null,bool fit=false){
        var skin=SkinPackages.Read(folder);if(rotation.HasValue)skin=SkinOrientation.Adapt(skin,rotation.Value,fit);using var renderer=new Renderer(skin,folder);
        var values=new Dictionary<string,double?>{{"game.fps",128},{"game.fps.out",128},{"game.fps.game",84},{"game.fps.fg_bonus",44},{"game.fps.low1",72},{"game.frametime",7.8},{"cpu.load",46},{"gpu.load",78},{"cpu.temperature",63},{"gpu.temperature",71},{"cpu.power",64},{"gpu.power",157},{"gpu.clock",2720},{"ram.used",18.4},{"ram.load",57.5},{"gpu.vram.used",7.2},{"gpu.vram.load",60},{"network.download",2.68},{"network.upload",0.03}};
        for(int i=0;i<8;i++)values["cpu.core["+i+"].load"]=15+i*11;
        var strings=new Dictionary<string,string?>{{"game.name","Example Game"},{"game.fps.mode","FPS D"},{"game.fps.label","OUT"},{"cpu.name","Ryzen 7 5700X"},{"gpu.name","RTX 5070"},{"system.time","12:45"},{"system.date","30 ноября 2026"},{"system.day","понедельник"}};
        var graph=Enumerable.Range(0,50).Select(i=>i%12==0?35d:6+i%9d).ToArray();
        using var icon=new SKBitmap(24,24);icon.Erase(SKColor.Parse("#507DA4"));using(var canvas=new SKCanvas(icon))using(var paint=new SKPaint{Color=SKColors.White,IsAntialias=true})canvas.DrawRect(6,6,12,12,paint);
        using var image=SKImage.FromBitmap(renderer.Render(values,strings,new Dictionary<string,double[]>{{"game.frametime",graph},{"game.frametime.sweep",graph}},timestamp:1000,gameIcon:icon));
        using var png=image.Encode(SKEncodedImageFormat.Png,100);return png.ToArray();
    }
}

