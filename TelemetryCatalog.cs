namespace SmartScreen;
internal sealed record SensorDescriptor(string Group,string Label,string Unit);
internal static class TelemetryCatalog
{
    internal static readonly Dictionary<string,string> Targets=new(){
        ["cpu.temperature"]="CPU · температура",["cpu.power"]="CPU · мощность",["cpu.clock"]="CPU · частота",
        ["gpu.temperature"]="GPU · температура",["gpu.power"]="GPU · мощность",["gpu.clock"]="GPU · частота",
        ["network.download"]="Сеть · загрузка",["network.upload"]="Сеть · отдача"
    };
    internal static string Group(string key)=>key.Split('.', '[')[0] switch{"cpu"=>"CPU","gpu"=>"GPU","ram"=>"RAM","disk"=>"Диски","network"=>"Сеть","game"=>"Игра",_=>"Прочее"};
    internal static string RawType(string key){
        int i=key.IndexOf(".raw.",StringComparison.Ordinal);if(i<0)return "";
        var parts=key[(i+5)..].Split('/');return parts.Length>=3?parts[^2].ToLowerInvariant():"";
    }
    internal static bool Compatible(string target,string source){
        if(!Targets.ContainsKey(target)||target==source)return false;
        if(target.StartsWith("network."))return source.StartsWith("network.adapter.",StringComparison.Ordinal)&&source.EndsWith(target[7..],StringComparison.Ordinal);
        return source.StartsWith(target.Split('.')[0]+".raw.",StringComparison.Ordinal)&&RawType(source)==target.Split('.')[1];
    }
    internal static void Apply(Dictionary<string,double?> values,IReadOnlyDictionary<string,string> mapping){
        foreach(var (target,source) in mapping){
            if(!Compatible(target,source))continue;
            var v=values.GetValueOrDefault(source);
            values["auto."+target]=values.GetValueOrDefault(target);
            values[target]=v.HasValue&&double.IsFinite(v.Value)&&(!target.EndsWith(".temperature")||v.Value>0&&v.Value<150)?v:null;
        }
    }
    internal static SensorDescriptor Describe(string key,IReadOnlyDictionary<string,string?>? names=null){
        string k=key.StartsWith("auto.")?key[5..]:key;
        string type=RawType(k);
        string unit=type switch{"temperature"=>"°C","clock"=>"MHz","power"=>"W","load" or "control" or "level"=>"%","fan"=>"RPM","voltage"=>"V","data"=>"GiB","smalldata"=>"MiB","throughput"=>"B/s","current"=>"A","energy"=>"mWh","factor"=>"",_=>""};
        if(type==""){
            if(k.Contains("temperature")||k.EndsWith("hotspot"))unit="°C";
            else if(k.EndsWith(".load")||k.EndsWith(".percent"))unit="%";
            else if(k.Contains(".clock"))unit="MHz";
            else if(k.EndsWith(".power"))unit="W";
            else if(k.EndsWith(".fan"))unit="RPM";
            else if(k.StartsWith("game.fps"))unit="FPS";
            else if(k.Contains("frametime")||k.EndsWith(".busy"))unit="ms";
            else if(k.EndsWith(".download")||k.EndsWith(".upload")||k.EndsWith(".read")||k.EndsWith(".write"))unit="MiB/s";
            else if((k.StartsWith("ram.")||k.StartsWith("gpu.vram."))&&(k.EndsWith(".used")||k.EndsWith(".total")||k.EndsWith(".available")))unit="GiB";
        }
        string label=names?.GetValueOrDefault("label."+k)??Targets.GetValueOrDefault(k)??k;
        if(key.StartsWith("auto."))label+=" (авто)";
        return new(Group(k),label,unit);
    }
}
