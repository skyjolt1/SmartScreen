namespace SmartScreen;
internal static class FrequencyTests
{
    internal static void Run(Skin skin){
        void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);}
        foreach(int hz in RefreshModes.Rates){
            using var renderer=new Renderer(skin,Path.Combine(AppContext.BaseDirectory,"Skins","Industrial"));
            using var wire=new MemoryStream();using var display=new Display(wire,skin);
            ushort[] R(int fps,long stamp)=>Display.Encode(renderer.Render(new Dictionary<string,double?>{{"game.fps",fps}},timestamp:stamp,fpsRefreshHz:hz));
            display.Update(R(80,1000));wire.SetLength(0);
            long bytes=0,stress=0;int writes=0,max=0;
            for(int i=1;i<=hz;i++){long t=1000+(long)Math.Ceiling(i*1000.0/hz);int n=display.Update(R(80+i,t),singleRegion:true);if(n>0&&display.LastWriteWasFps)writes++;bytes+=n;max=Math.Max(max,n);}
            Check(writes==hz,$"{hz} Hz renders every scheduled synthetic value");
            display.Update(R(100,3000));wire.SetLength(0);
            for(int i=1;i<=hz;i++){long t=3000+(long)Math.Ceiling(i*1000.0/hz);stress+=display.Update(R(i%2==1?99:100,t),singleRegion:true);}
            Console.WriteLine($"RATE {hz}: {bytes} bytes/s normal, {stress} bytes/s 99/100 stress, peak {max} bytes");
        }
        Check(RefreshModes.Normalize(100)==10&&RefreshModes.Normalize(35)==35,"Refresh setting validates range");
    }
}

