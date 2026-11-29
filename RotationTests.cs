namespace SmartScreen;
internal static class RotationTests
{
    internal static void Run(Skin portrait){
        void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);}
        var folder=Path.Combine(AppContext.BaseDirectory,"Skins","Horizon");
        var landscape=SkinPackages.Read(folder);
        foreach(int angle in new[]{0,90,180,270}){
            var skin=ScreenRotation.Landscape(angle)?landscape:portrait;
            var input=new ushort[153600];
            int w=skin.Width,h=skin.Height;
            input[0]=1;input[w-1]=2;input[(h-1)*w]=3;input[^1]=4;
            var result=ScreenRotation.Rotate(input,angle);
            var expected=angle switch{90=>new ushort[]{3,1,4,2},180=>new ushort[]{4,3,2,1},270=>new ushort[]{2,4,1,3},_=>new ushort[]{1,2,3,4}};
            Check(new ushort[]{result[0],result[319],result[479*320],result[^1]}.SequenceEqual(expected),$"Rotation {angle}: corner mapping");
            var layout=ScreenRotation.Layout(skin,angle);
            Check(layout.Elements.All(e=>e.X>=0&&e.Y>=0&&e.X+e.Width<=320&&e.Y+e.Height<=480),$"Rotation {angle}: physical bounds");
            using var wire=new MemoryStream();using var display=new Display(wire,layout);display.Update(result);
            var fps=skin.Elements.First(e=>e.Source=="game.fps");
            var changed=(ushort[])input.Clone();changed[(fps.Y+2)*w+fps.X+2]=0xffff;
            var next=ScreenRotation.Rotate(changed,angle);
            wire.SetLength(0);wire.Position=0;int bytes=display.Update(next,singleRegion:true);
            var packet=wire.ToArray();
            int x=(packet[0]<<2)|(packet[1]>>6),y=((packet[1]&63)<<4)|(packet[2]>>4);
            var point=ScreenRotation.ToPhysical(fps.X+2,fps.Y+2,angle);
            Check(bytes==38&&display.LastWriteWasFps&&point.X>=x&&point.X<x+4&&point.Y>=y&&point.Y<y+4&&display.Update(next)==0,$"Rotation {angle}: 4x4 priority update and stable frame");
        }
    }
}
