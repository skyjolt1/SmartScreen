using System.Diagnostics;
using System.Runtime.InteropServices;
using SkiaSharp;
namespace SmartScreen;
internal static class PipelineTests
{
    internal static void Run(Skin skin){
        void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);}
        Check(Marshal.SizeOf<PresentMonNative.QueryElement>()==32,"PresentMon 2.3.1 query element ABI size");
        var folder=Path.Combine(AppContext.BaseDirectory,"Skins","Industrial");
        using var a=new Renderer(skin,folder);using var b=new Renderer(skin,folder);
        var encoder=new FrameEncoder(320,480);var fullEncoder=new FrameEncoder(320,480);
        var graph=Enumerable.Repeat(8.0,50).ToArray();
        long pixels=0,fullPixels=0,fastTicks=0,fullTicks=0;
        for(int i=0;i<60;i++){
            long stamp=1000+i*100;graph[i%50]=5+i%30;
            var data=new Dictionary<string,double?>{{"game.fps",85+i%15},{"gpu.load",i/3},{"cpu.temperature",54+i/20}};
            var series=new Dictionary<string,double[]>{{"game.frametime.sweep",graph}};
            long t=Stopwatch.GetTimestamp();var aa=encoder.Encode(a.Render(data,series:series,timestamp:stamp),a.DirtyRects);
            if(i>0)fastTicks+=Stopwatch.GetTimestamp()-t;t=Stopwatch.GetTimestamp();var bb=fullEncoder.Encode(b.Render(data,series:series,timestamp:stamp,forceFull:true));
            if(i>0)fullTicks+=Stopwatch.GetTimestamp()-t;if(!aa.SequenceEqual(bb))throw new Exception("Incremental renderer mismatch at "+i);
            if(i>0){pixels+=a.RepaintPixels;fullPixels+=b.RepaintPixels;}
        }
        Check(true,"Incremental rendering plus RGB565 bit-exact over 60 transitions");
        Check(pixels<fullPixels/2,"Most pixels not redrawn on mixed updates");
        var unchanged=new Dictionary<string,double?>{{"game.fps",99}};
        a.Render(unchanged,timestamp:10000);a.Render(unchanged,timestamp:11000);
        Check(a.RepaintPixels==0,"Identical visual state does no repaint");
        Console.WriteLine($"PIPELINE BENCH: repainted {pixels} / {fullPixels} pixels; reduction {100.0*(1-pixels/(double)fullPixels):F1}% on synthetic mixed workload; mean draw+encode incremental {fastTicks*1000.0/Stopwatch.Frequency/59:F3} ms; full {fullTicks*1000.0/Stopwatch.Frequency/59:F3} ms");
    }
}

