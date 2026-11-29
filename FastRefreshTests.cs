namespace SmartScreen;
internal static class FastRefreshTests
{
    internal static void Run(Skin skin){
        using var r=new Renderer(skin,Path.Combine(AppContext.BaseDirectory,"Skins","Industrial"));
        using var wire=new MemoryStream();using var display=new Display(wire,skin);
        ushort[] Render(int fps,long stamp)=>Display.Encode(r.Render(new Dictionary<string,double?>{{"game.fps",fps}},timestamp:stamp));
        void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);}
        display.Update(Render(80,1000));wire.SetLength(0);
        int total=0,max=0,updates=0;
        for(int i=1;i<=20;i++){
            int n=display.Update(Render(80+i,1000+i*50),singleRegion:true);
            if(n>0&&display.LastWriteWasFps)updates++;
            total+=n;max=Math.Max(max,n);
        }
        Check(updates==20,"20 distinct FPS values at 50 ms intervals");
        Console.WriteLine($"20 HZ USB DEMAND: {total} bytes/s, peak {max} bytes/update; FPS-only synthetic 80->100.");
        int stress=0,stressMax=0;
        for(int i=1;i<=20;i++){
            int n=display.Update(Render(i%2==1?99:100,2000+i*50),singleRegion:true);
            stress+=n;stressMax=Math.Max(stressMax,n);
        }
        Console.WriteLine($"20 HZ STRESS: {stress} bytes/s, peak {stressMax} bytes/update; alternating 99/100.");
    }
}
