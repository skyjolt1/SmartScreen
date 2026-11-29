namespace SmartScreen;
internal static class ScreenRotation
{
    internal static int Normalize(int angle)=>angle is 90 or 180 or 270?angle:0;
    internal static bool Landscape(int angle)=>Normalize(angle) is 90 or 270;
    internal static (int X,int Y) ToPhysical(int x,int y,int angle)=>Normalize(angle) switch{
        90=>(319-y,x),180=>(319-x,479-y),270=>(y,479-x),_=>(x,y)};
    internal static ushort[] Rotate(ushort[] logical,int angle){
        angle=Normalize(angle);if(angle==0)return logical;
        if(logical.Length!=153600)throw new ArgumentException("Wrong frame size");
        int width=Landscape(angle)?480:320,height=Landscape(angle)?320:480;
        var physical=new ushort[logical.Length];
        for(int y=0;y<height;y++)for(int x=0;x<width;x++){var (px,py)=ToPhysical(x,y,angle);physical[py*320+px]=logical[y*width+x];}
        return physical;
    }
    internal static Skin Layout(Skin skin,int angle){
        angle=Normalize(angle);if(angle==0)return skin;
        if(skin.Width!=(Landscape(angle)?480:320)||skin.Height!=(Landscape(angle)?320:480))throw new ArgumentException("Skin dimensions do not match rotation");
        return new Skin(skin.Version,320,480,skin.Background,skin.Elements.Select(e=>{
            var (x0,y0)=ToPhysical(e.X,e.Y,angle);var (x1,y1)=ToPhysical(e.X+e.Width-1,e.Y+e.Height-1,angle);
            return e with{X=Math.Min(x0,x1),Y=Math.Min(y0,y1),Width=Math.Abs(x1-x0)+1,Height=Math.Abs(y1-y0)+1};
        }).ToArray());
    }
}
