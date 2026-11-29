using System.IO.Compression;
using SkiaSharp;
namespace SmartScreen;
internal static class PackageTests
{
    internal static void Run(Skin skin){
        void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);}
        var tmp=Path.Combine(Path.GetTempPath(),"SmartScreen-test-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(tmp);
        try{
            string folder=Path.Combine(AppContext.BaseDirectory,"Skins","Industrial"),zip=Path.Combine(tmp,"Industrial.zip"),root=Path.Combine(tmp,"imported");
            SkinPackages.Export(folder,zip);string name=SkinPackages.Import(zip,root,["Industrial"]);
            Check(name=="Industrial-2"&&SkinPackages.Read(Path.Combine(root,name)).Elements.Length==skin.Elements.Length,"ZIP round trip and builtin collision");
            Check(SkinPackages.Import(zip,root,["Industrial"])=="Industrial-3","ZIP import does not overwrite existing skin");
            void Bad(string filename,string entryName){string path=Path.Combine(tmp,filename+".zip");using(var a=ZipFile.Open(path,ZipArchiveMode.Create)){using var w=new StreamWriter(a.CreateEntry(entryName).Open());w.Write("test");}bool rejected=false;try{SkinPackages.Import(path,root,[]);}catch(IOException){rejected=true;}catch(InvalidDataException){rejected=true;}Check(rejected&&!Directory.Exists(Path.Combine(root,filename)),"Reject "+entryName);}
            Bad("Traversal","../outside.json");Bad("Executable","payload.exe");Bad("Rooted","C:/outside.json");Bad("Missing","readme.json");
            var thresholds=new WarningThresholds(true,40,70,130,65,80,70,90);
            var modified=thresholds.Apply(skin);var fps=modified.Elements.First(e=>e.Source=="game.fps");
            Check(Skin.ResolveColor(fps,39)=="#EF4444"&&Skin.ResolveColor(fps,40)=="#F59E0B"&&Skin.ResolveColor(fps,130)=="#16A34A","Custom FPS thresholds");
            Check(!new WarningThresholds(true,100,60,120).Valid&&ReferenceEquals(new WarningThresholds().Apply(skin),skin),"Invalid thresholds rejected; disabled preserves skin");
            var panel=new Element("rect",0,0,320,480,"#203043",Radius:12,FillEndColor:"#40566E",OutlineColor:"#75CFCF",GlowColor:"#1B6F70",GlowRadius:3);
            var effectSkin=new Skin(1,320,480,"#000000",[panel]);effectSkin.Validate();using var renderer=new Renderer(effectSkin);
            var bmp=renderer.Render(new Dictionary<string,double?>(),timestamp:1000);Check(bmp.GetPixel(20,20)!=bmp.GetPixel(300,460),"Gradient panel effects render");
            Check(CaptureTarget.SameProcess(new(42,"game.exe",true,100),new(42,"GAME.exe",true,100))&&!CaptureTarget.SameProcess(new(42,"game.exe",true,100),new(42,"game.exe",true,200)),"Manual target rejects reused PID with changed start time"); Check(CaptureTarget.GamePath(@"D:\SteamLibrary\steamapps\common\Game\Game.exe")&&!CaptureTarget.GamePath(@"C:\Windows\explorer.exe"),"Game installation path heuristic");
        }finally{Directory.Delete(tmp,true);}
    }
}


