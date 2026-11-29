using SkiaSharp;
namespace SmartScreen;
internal static class GraphicsTests
{
    public static void Run(){
        void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);}
        var stops=new[]{new ColorStop(0,"#000000"),new ColorStop(100,"#FFFFFF")};
        Check(SkinGraphics.ColorAt(stops,50)==new SKColor(128,128,128),"Gradient interpolation");
        Check(SkinGraphics.ColorAt(stops,-1)==SKColors.Black&&SkinGraphics.ColorAt(stops,120)==SKColors.White,"Gradient clamps");
        var mapped=CoreMapping.Map(new[]{("CPU Core #1 Thread #1",(double?)20),("CPU Core #1 Thread #2",(double?)80),("CPU Core #2 Thread #1",(double?)30),("CPU Core #2 Thread #2",(double?)70)});
        Check(mapped.Count==2&&mapped[0]==50&&mapped[1]==50,"Physical cores grouped by named SMT threads");
        Check(CoreMapping.Map(new[]{("CPU Core #1 Thread #1",(double?)20),("CPU Core #1 Thread #2",(double?)80),("CPU Core #2 Thread #1",(double?)30)}).Count==1,"Incomplete core omitted");
        var physical=CpuTopology.Map([[0,3],[1,2]],new Dictionary<int,double?>{{0,20},{1,90},{2,10},{3,40}}); Check(physical[0]==30&&physical[1]==50,"OS topology handles nonadjacent logical threads"); using var bitmap=new SKBitmap(100,30);
        using var canvas=new SKCanvas(bitmap);
        using var paint=new SKPaint{Color=SKColors.Red,IsAntialias=false};
        var e=new Element("bar",0,0,100,10,"#FF0000",Direction:"left",Segments:5,Gap:2);
        SkinGraphics.DrawBar(canvas,paint,e,new SKRect(0,0,100,10),50);
        Check(bitmap.GetPixel(95,5)==SKColors.Red&&bitmap.GetPixel(5,5)!=SKColors.Red,"Reverse segmented fill");
        paint.Color=SKColors.Red;
        SkinGraphics.DrawBar(canvas,paint,e with{Direction="center",Segments=1},new SKRect(0,10,100,20),50);
        Check(bitmap.GetPixel(50,15)==SKColors.Red&&bitmap.GetPixel(10,15)!=SKColors.Red&&bitmap.GetPixel(90,15)!=SKColors.Red,"Center-out fill");
        paint.Color=SKColors.Red;
        SkinGraphics.DrawBar(canvas,paint,e with{Direction="up",Segments=1},new SKRect(0,0,10,30),50);
        Check(bitmap.GetPixel(5,28)==SKColors.Red&&bitmap.GetPixel(5,2)!=SKColors.Red,"Bottom-up fill");
        paint.Color=SKColors.Red;
        SkinGraphics.DrawBar(canvas,paint,e,new SKRect(0,0,100,10),100);
        Check(bitmap.GetPixel(19,5)!=SKColors.Red,"Segment gap");
    }
}

