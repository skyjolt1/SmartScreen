using SkiaSharp;
namespace SmartScreen;
internal static class UniversalSkinTests
{
    internal static void Run(){
        void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);}
        foreach(var folder in Directory.EnumerateDirectories(Path.Combine(AppContext.BaseDirectory,"Skins")).Where(d=>File.Exists(Path.Combine(d,"skin.json")))){
            var source=SkinPackages.Read(folder);string name=Path.GetFileName(folder);
            foreach(int angle in new[]{0,90,180,270})foreach(bool fit in new[]{false,true}){
                var adapted=SkinOrientation.Adapt(source,angle,fit);
                int width=ScreenRotation.Landscape(angle)?480:320,height=ScreenRotation.Landscape(angle)?320:480;
                adapted.Validate();bool ok=adapted.Width==width&&adapted.Height==height&&adapted.Elements.Length==source.Elements.Length;
                ok &= adapted.Elements.Zip(source.Elements).All(p=>p.First.Source==p.Second.Source&&p.First.Type==p.Second.Type&&p.First.Priority==p.Second.Priority&&p.First.RefreshHz==p.Second.RefreshHz);
                if(source.Width==width)ok&=ReferenceEquals(adapted,source);
                using var bmp=SKBitmap.Decode(SkinPreview.Render(folder,angle,fit));
                ok&=bmp!=null&&bmp.Width==width&&bmp.Height==height;
                var logical=Display.Encode(bmp!);var physical=ScreenRotation.Rotate(logical,angle);var layout=ScreenRotation.Layout(adapted,angle);
                using var wire=new MemoryStream();using var display=new Display(wire,layout);ok&=display.Update(physical)>=307200&&display.Update(physical)==0;
                var dynamic=adapted.Elements.FirstOrDefault(e=>e.Source!=null);
                if(dynamic!=null){var changed=(ushort[])logical.Clone();changed[dynamic.Y*width+dynamic.X]^=0xffff;var next=ScreenRotation.Rotate(changed,angle);ok&=display.Update(next,singleRegion:true)>0&&display.Update(next)==0;}
                Check(ok,$"{name}: {angle} degrees, {(fit?"fit":"adaptive")}, rendered and USB dirty update");
            }
        }
        var original=new Skin(1,320,480,"#FFFFFF",[new Element("bar",319,479,1,1,"#000000",Source:"cpu.load",Segments:2,Gap:0.9f),new Element("image",10,10,20,20,"#FFFFFF",Source:"game.icon")]);
        original.Validate();
        var result=SkinOrientation.Adapt(original,90);
        Check(result.Elements[0].Width>=1&&result.Elements[0].Height>=1&&result.Elements[1].Width==result.Elements[1].Height&&original.Width==320&&original.Elements[0].X==319,"Future valid skin geometry adapts without mutating original");
    }
}
