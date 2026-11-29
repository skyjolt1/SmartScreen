using SkiaSharp;
namespace SmartScreen;
internal static class UsbRegressionTests
{
    internal static void Run(Skin skin){
        void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);}
        using var wire=new MemoryStream();
        using var display=new Display(wire,skin);
        using var renderer=new Renderer(skin);
        ushort[] Render(double fps,double[] graph,long now)=>Display.Encode(renderer.Render(new Dictionary<string,double?>{{"game.fps",fps}},series:new Dictionary<string,double[]>{{"game.frametime.sweep",graph}},timestamp:now));
        var graph=Enumerable.Repeat(8.0,50).ToArray();
        var a=Render(85,graph,1000);display.Update(a);wire.SetLength(0);
        graph[20]=35;var b=Render(86,graph,2000);
        long beforePackets=display.PacketsSent; int fpsBytes=display.Update(b,singleRegion:true); Check(display.PacketsSent-beforePackets==1,"FPS glyph update uses a single rectangle command");
        Check(fpsBytes>0&&fpsBytes<176*68*2,"FPS sends tight changed bounds");
        var raw=wire.ToArray();int x=(raw[0]<<2)|(raw[1]>>6);int y=((raw[1]&63)<<4)|(raw[2]>>4);
        Check(x>=12&&x<188&&y>=52&&y<120,"FPS first before graph"); int right=((raw[2]&15)<<6)|(raw[3]>>2); Check(right-x+1<=48,"Single changed digit does not shift adjacent digits");
        graph[20]=12;var c=Render(87,graph,3000);wire.SetLength(0);
        int newer=display.Update(c,singleRegion:true);
        raw=wire.ToArray();y=((raw[1]&63)<<4)|(raw[2]>>4);
        Check(newer>0&&y>=52&&y<120,"Newest FPS preempts pending graph");
        int graphBytes=0;for(int i=0;i<30;i++){int n=display.Update(c,singleRegion:true);if(n==0)break;graphBytes+=n;}
        Check(graphBytes>0&&graphBytes<296*50*2,"Sweep updates changed columns only");
        Check(display.Update(c)==0,"Stable screen no traffic");
        Console.WriteLine($"USB BENCH: FPS 85->86 {fpsBytes} bytes; 86->87 {newer} bytes; one graph bin {graphBytes} bytes. Alpha008 full regions FPS 23948 bytes; graph 30796 bytes.");
    }
}


