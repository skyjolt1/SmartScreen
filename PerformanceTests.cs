using SkiaSharp;
namespace SmartScreen;
internal static class PerformanceTests
{
    public static void Run(){
        void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);}
        using var bitmap=new SKBitmap(320,480,SKColorType.Bgra8888,SKAlphaType.Opaque);
        var random=new Random(47);
        for(int i=0;i<1000;i++)bitmap.SetPixel(random.Next(320),random.Next(480),new SKColor((byte)random.Next(256),(byte)random.Next(256),(byte)random.Next(256)));
        var encoder=new FrameEncoder(320,480);
        var first=encoder.Encode(bitmap);
        Check(first.SequenceEqual(Display.Encode(bitmap)),"Optimized RGB565 equals existing encoder");
        Check(ReferenceEquals(first,encoder.Encode(bitmap)),"Identical frame reuses snapshot");
        var old=first[0];bitmap.SetPixel(0,0,SKColors.Red);var second=encoder.Encode(bitmap);
        Check(!ReferenceEquals(first,second)&&second[0]==0xf800&&first[0]==old,"Published snapshots remain immutable");
    }
}
