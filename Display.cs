using System.IO.Ports;
using SkiaSharp;
using Microsoft.Win32;
using System.Diagnostics;
namespace SmartScreen;
public sealed class Display : IDisposable
{
    private sealed record Region(int X,int Y,int Right,int Bottom,int Priority){public long Served;public int Bytes=>(Right-X)*(Bottom-Y)*2+6*((Bottom-Y+39)/40);}
    private readonly List<Region> regions=new();
    private SerialPort? port;
    private readonly Stream? output;
    private bool initialized; private bool? powered;private int appliedBrightness=-2;
    internal Display(Stream output,Skin? skin=null):this(skin){this.output=output;}
    private void Write(byte[] data,int offset,int count){if(output!=null)output.Write(data,offset,count);else port!.Write(data,offset,count);}
    private readonly ushort[] sent=new ushort[320*480];
    private readonly byte[] packet=new byte[6+320*40*2];
    private long sequence;
    
    
    public long BytesSent{get;private set;}
    public long PacketsSent{get;private set;} public bool LastWriteWasFps{get;private set;}
    public Display(Skin? skin=null){SetSkin(skin);} internal void SetSkin(Skin? skin){regions.Clear();initialized=false;
        if(skin!=null)foreach(var e in skin.Elements.Where(e=>e.Source!=null)){
            int x=e.X/4*4,y=e.Y/4*4,r=Math.Min(320,(e.X+e.Width+3)/4*4),b=Math.Min(480,(e.Y+e.Height+3)/4*4);
            var region=new Region(x,y,r,b,e.Priority);
            // Merge overlapping dynamic elements, so one widget cannot leave fragments of another.
            for(int i=0;i<regions.Count;){
                var a=regions[i];
                if(a.X<region.Right&&a.Right>region.X&&a.Y<region.Bottom&&a.Bottom>region.Y){
                    region=new(Math.Min(a.X,region.X),Math.Min(a.Y,region.Y),Math.Max(a.Right,region.Right),Math.Max(a.Bottom,region.Bottom),Math.Max(a.Priority,region.Priority));regions.RemoveAt(i);i=0;
                }else i++;
            }
            if(e.Type=="graph"&&region.Right-region.X>32&&region.X==x&&region.Y==y&&region.Bottom==b&&region.Right==r){for(int gx=x;gx<r;gx+=24)regions.Add(new(gx,y,Math.Min(gx+24,r),b,e.Priority));}else regions.Add(region);
        }
        if(regions.Count==0)for(int y=0;y<480;y+=40)for(int x=0;x<320;x+=40)regions.Add(new(x,y,x+40,y+40,0));
    }
    private static string FindPort(){
        using var root=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\USB\VID_1A86&PID_5722");
        using var key=root?.OpenSubKey(@"USB35INCHIPSV2\Device Parameters");
        if(key?.GetValue("PortName") is string name&&SerialPort.GetPortNames().Contains(name,StringComparer.OrdinalIgnoreCase))return name;
        throw new IOException("Turing USB display not found.");
    }
    private void Connect(){
        port=new SerialPort(FindPort(),12000000,Parity.None,8,StopBits.One){DtrEnable=true,RtsEnable=true,WriteTimeout=1000,ReadTimeout=1000};
        port.Open();port.DiscardInBuffer();port.DiscardOutBuffer();
        byte[] orientation=[0,0,0,0,0,121,100,1,64,1,224,0,0,0,0,0];
        Write(orientation,0,orientation.Length);initialized=false;
    }
    internal static byte[] BrightnessCommand(int percent){int level=(255*(100-Math.Clamp(percent,0,100)))/100;return [(byte)(level>>2),(byte)((level&3)<<6),0,0,0,110];}
    internal void Power(bool on,int brightness=-1){if(port==null&&output==null)Connect();if(powered!=on){byte[] cmd=[0,0,0,0,0,(byte)(on?109:108)];Write(cmd,0,6);powered=on;initialized=false;appliedBrightness=-2;}if(on&&brightness>=0&&appliedBrightness!=brightness){var cmd=BrightnessCommand(brightness);Write(cmd,0,6);appliedBrightness=brightness;}}
    public static ushort[] Encode(SKBitmap bmp){
        var pixels=bmp.Pixels;var result=new ushort[pixels.Length];
        for(int i=0;i<pixels.Length;i++){var c=pixels[i];result[i]=(ushort)(((c.Red&248)<<8)|((c.Green&252)<<3)|(c.Blue>>3));}return result;
    }
    private bool Dirty(ushort[] current,Region r){
        for(int y=r.Y;y<r.Bottom;y++)if(!current.AsSpan(y*320+r.X,r.Right-r.X).SequenceEqual(sent.AsSpan(y*320+r.X,r.Right-r.X)))return true;return false;
    }
    // Revision A command and chunk format unchanged; deliberately avoid FlushFileBuffers, which has no serial write timeout.
    private int SendRectangle(ushort[] current,int minX,int minY,int maxX,int maxY){
        int length=6+(maxX-minX+1)*(maxY-minY+1)*2;
        packet[0]=(byte)(minX>>2);packet[1]=(byte)(((minX&3)<<6)+(minY>>4));packet[2]=(byte)(((minY&15)<<4)+(maxX>>6));packet[3]=(byte)(((maxX&63)<<2)+(maxY>>8));packet[4]=(byte)maxY;packet[5]=197;
        int pos=6;for(int j=minY;j<=maxY;j++)for(int k=minX;k<=maxX;k++){ushort c=current[j*320+k];packet[pos++]=(byte)c;packet[pos++]=(byte)(c>>8);}
        Write(packet,0,6);
        for(int offset=6;offset<length;offset+=2560)Write(packet,offset,Math.Min(2560,length-offset));
        for(int j=minY;j<=maxY;j++){int start=j*320+minX,count=maxX-minX+1;Array.Copy(current,start,sent,start,count);}
        BytesSent+=length;PacketsSent++;return length;
    }
    private int SendRegion(ushort[] current,Region r){
        if(r.Priority>=100&&(r.Right-r.X)*(r.Bottom-r.Y)*2<=packet.Length-6)return SendRectangle(current,r.X,r.Y,r.Right-1,r.Bottom-1); int bytes=0;for(int y=r.Y;y<r.Bottom;y+=40)bytes+=SendRectangle(current,r.X,y,r.Right-1,Math.Min(y+39,r.Bottom-1));return bytes;
    }
    public int Update(ushort[] current,int budget=24000,bool singleRegion=false){
        if(current.Length!=sent.Length)throw new ArgumentException("Wrong frame size");
        if(port==null&&output==null)Connect();
        int bytes=0;sequence++;LastWriteWasFps=false;
        if(!initialized){
            for(int y=0;y<480;y+=40)bytes+=SendRectangle(current,0,y,319,y+39);
            initialized=true;foreach(var r in regions)r.Served=sequence;return bytes;
        }
        foreach(var r in regions.Where(r=>Dirty(current,r)).OrderByDescending(r=>r.Priority>=100?1000:r.Priority+Math.Min(120,(sequence-r.Served)*2))){
            // Tight bounding box of all changed pixels, aligned to four pixels; never send individual glyph fragments.
            int x0=r.Right,y0=r.Bottom,x1=-1,y1=-1;
            for(int y=r.Y;y<r.Bottom;y++)for(int x=r.X;x<r.Right;x++)if(current[y*320+x]!=sent[y*320+x]){x0=Math.Min(x0,x);y0=Math.Min(y0,y);x1=Math.Max(x1,x);y1=Math.Max(y1,y);}
            if(x1<0)continue;
            Region dirty=new(x0/4*4,y0/4*4,Math.Min(320,(x1+4)/4*4),Math.Min(480,(y1+4)/4*4),r.Priority);
            if(singleRegion&&r.Priority<100){int maxRows=Math.Max(4,Math.Min(40,8192/(2*(dirty.Right-dirty.X)))/4*4);dirty=dirty with{Bottom=Math.Min(dirty.Bottom,dirty.Y+maxRows)};} if(bytes>0&&bytes+dirty.Bytes>budget)continue;
            bytes+=SendRegion(current,dirty);r.Served=sequence;LastWriteWasFps=r.Priority>=100;
            if(singleRegion)break;
        }
        return bytes;
    }
    public void Update(SKBitmap bmp)=>Update(Encode(bmp),int.MaxValue);
    public void Disconnect(){try{port?.DiscardOutBuffer();}catch{}try{port?.Dispose();}catch{}port=null;initialized=false;powered=null;appliedBrightness=-2;}
    public void Dispose()=>Disconnect();
}








