using SkiaSharp;
using System.Runtime.InteropServices;
namespace SmartScreen;
// Published snapshots are immutable. Reuse scratch; allocate only on a changed image.
internal sealed class FrameEncoder
{
    private readonly ushort[] scratch;
    private ushort[]? previous;
    public FrameEncoder(int width,int height){scratch=new ushort[checked(width*height)];}
    public ushort[] Encode(SKBitmap bitmap,IReadOnlyList<SKRectI>? dirty=null){
        int width=bitmap.Width,height=bitmap.Height,stride=bitmap.RowBytes;
        if(!BitConverter.IsLittleEndian||bitmap.ColorType!=SKColorType.Bgra8888||bitmap.AlphaType!=SKAlphaType.Opaque||width*height!=scratch.Length)throw new ArgumentException("Expected opaque little-endian BGRA8888 frame");
        var raw=bitmap.GetPixelSpan();
        if(previous!=null&&dirty is {Count:0})return previous;
        var areas=previous==null||dirty==null?new[]{new SKRectI(0,0,width,height)}:dirty;
        foreach(var area in areas)for(int y=area.Top;y<area.Bottom;y++){
            var row=MemoryMarshal.Cast<byte,uint>(raw.Slice(y*stride+area.Left*4,area.Width*4));
            var output=scratch.AsSpan(y*width+area.Left,area.Width);
            for(int x=0;x<row.Length;x++){
                uint p=row[x];output[x]=(ushort)(((p>>8)&0xf800)|((p>>5)&0x07e0)|((p>>3)&0x001f));
            }
        }
        if(previous==null||!scratch.AsSpan().SequenceEqual(previous))previous=(ushort[])scratch.Clone();
        return previous;
    }
}

