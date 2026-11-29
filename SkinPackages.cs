using System.IO.Compression;
using System.Text.Json;
namespace SmartScreen;
internal static class SkinPackages
{
    internal static string UserRoot=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SmartScreen","Skins");
    internal static Skin Read(string folder){
        var file=Path.Combine(folder,"skin.json");if(!File.Exists(file))throw new InvalidDataException("skin.json must be at the archive root");
        if(new FileInfo(file).Length>1024*1024)throw new InvalidDataException("skin.json too large");
        var skin=JsonSerializer.Deserialize<Skin>(File.ReadAllText(file),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new InvalidDataException("Empty skin");
        skin.Validate();return skin;
    }
    private static bool Reserved(string part){string n=part.Split((char)46)[0].ToUpperInvariant();return n is "CON" or "PRN" or "AUX" or "NUL" || (n.Length==4&&(n.StartsWith("COM")||n.StartsWith("LPT"))&&char.IsDigit(n[3]));}
    private static bool Allowed(string path)=>Path.GetExtension(path).ToLowerInvariant() is ".json" or ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp" or ".ttf" or ".otf";
    private static string SafeName(string name){
        if(string.IsNullOrWhiteSpace(name)||name.Length>60||Reserved(name)||name is "." or ".."||name.EndsWith('.')||name.EndsWith(' ')||name.Any(c=>!char.IsLetterOrDigit(c)&&c!='-'&&c!='_'&&c!=' '))throw new InvalidDataException("Invalid package name");
        return name;
    }
    internal static string Import(string zipPath,string root,IEnumerable<string> reserved){
        var name=SafeName(Path.GetFileNameWithoutExtension(zipPath));Directory.CreateDirectory(root);
        var used=new HashSet<string>(reserved,StringComparer.OrdinalIgnoreCase);
        foreach(var d in Directory.EnumerateDirectories(root))used.Add(Path.GetFileName(d));
        string selected=name;for(int n=2;used.Contains(selected);n++)selected=name+"-"+n;
        var stage=Path.Combine(root,".import-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);
        try{
            using var zip=ZipFile.OpenRead(zipPath);
            if(zip.Entries.Count>256)throw new InvalidDataException("Too many archive entries");
            long total=0;var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var entry in zip.Entries){
                string relative=entry.FullName.Replace('\\','/');
                if(relative.EndsWith('/'))continue;
                if(Path.IsPathRooted(relative)||relative.Length>200||relative.Split('/').Any(s=>s.Length==0||s is "." or ".."||s.EndsWith('.')||s.EndsWith(' ')||s.IndexOfAny(Path.GetInvalidFileNameChars())>=0||Reserved(s))||!Allowed(relative)||((entry.ExternalAttributes>>16)&0xF000)==0xA000)throw new InvalidDataException("Unsafe package entry: "+relative);
                if(!seen.Add(relative)||entry.Length>16*1024*1024||(total+=entry.Length)>48*1024*1024)throw new InvalidDataException("Package size or duplicate limit");
                var target=Path.GetFullPath(Path.Combine(stage,relative));
                if(!target.StartsWith(stage+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Path outside package");
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                using var input=entry.Open();using var output=new FileStream(target,FileMode.CreateNew);
                byte[] buffer=new byte[32768];long written=0;int count;
                while((count=input.Read(buffer))>0){written+=count;if(written>entry.Length||written>16*1024*1024)throw new InvalidDataException("Invalid expanded length");output.Write(buffer,0,count);}
                if(written!=entry.Length)throw new InvalidDataException("Invalid archive length");
            }
            var skin=Read(stage);using(var renderer=new Renderer(skin,stage)){}
            Directory.Move(stage,Path.Combine(root,selected));return selected;
        }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
    }
    internal static void Export(string folder,string destination){
        var skin=Read(folder);using(var renderer=new Renderer(skin,folder)){}
        var files=new HashSet<string>(StringComparer.OrdinalIgnoreCase){"skin.json"};
        foreach(var e in skin.Elements){if(e.File!=null)files.Add(e.File);if(e.FontFile!=null)files.Add(e.FontFile);}
        if(File.Exists(Path.Combine(folder,"preview.png")))files.Add("preview.png");
        string tmp=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{using(var archive=ZipFile.Open(tmp,ZipArchiveMode.Create)){long total=0;foreach(var relative in files){var file=SkinGraphics.AssetPath(Path.GetFullPath(folder)+Path.DirectorySeparatorChar,relative);if(!Allowed(relative)||(total+=new FileInfo(file).Length)>48*1024*1024)throw new InvalidDataException("Package size or file type");archive.CreateEntryFromFile(file,relative.Replace('\\','/'),CompressionLevel.Optimal);}}File.Move(tmp,destination,true);}
        finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}




