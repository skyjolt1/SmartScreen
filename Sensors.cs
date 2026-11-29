using LibreHardwareMonitor.Hardware;
using System.Security.Principal;
namespace SmartScreen;
public sealed class Sensors : IDisposable
{
    private readonly Computer computer = new() { IsCpuEnabled = true, IsGpuEnabled = true, IsMemoryEnabled = true, IsStorageEnabled = true, IsNetworkEnabled = true };
    private readonly bool elevated = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
    private string? primaryNetwork;private long nextNetworkCheck; private readonly int[][] topology=CpuTopology.Read(); public Sensors() { computer.Open(); }
    public Dictionary<string,string?> Names {get;}=new(); public string CpuTemperatureDiagnostic {get;private set;}="CPU temperature not sampled"; public Dictionary<string,double?> Read()
    {
        var result = new Dictionary<string,double?>(); int diskIndex=0,netIndex=0;Names.Clear();if(Environment.TickCount64>=nextNetworkCheck){nextNetworkCheck=Environment.TickCount64+10000;try{primaryNetwork=System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Up&&n.NetworkInterfaceType!=System.Net.NetworkInformation.NetworkInterfaceType.Loopback&&n.GetIPProperties().GatewayAddresses.Any(g=>g.Address.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork&&!g.Address.Equals(System.Net.IPAddress.Any))).OrderByDescending(n=>n.Speed).FirstOrDefault()?.Name;}catch{primaryNetwork=null;}}
        foreach (var h in computer.Hardware)
        {
            h.Update();
            foreach (var sub in h.SubHardware) sub.Update();
            string? prefix = h.HardwareType switch { HardwareType.Cpu => "cpu", HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel => "gpu", HardwareType.Memory => "ram", HardwareType.Storage => "disk", HardwareType.Network => "network", _ => null };
            if (prefix == null) continue; if(prefix is "cpu" or "gpu")Names[prefix+".name"]=h.Name.Replace("AMD ","").Replace(" 8-Core Processor","").Replace("NVIDIA GeForce ","");
            var all = h.Sensors.Concat(h.SubHardware.SelectMany(s=>s.Sensors)).ToArray();
            foreach(var s in all){string raw=$"{prefix}.raw.{s.Identifier}";result[raw]=prefix=="cpu" && !elevated && s.SensorType != SensorType.Load ? null : s.Value;Names["label."+raw]=h.Name+" / "+s.Name;}
            ISensor? Find(SensorType type, params string[] names) => names.Select(name=>all.FirstOrDefault(s=>s.SensorType==type && s.Name.Equals(name,StringComparison.OrdinalIgnoreCase))).FirstOrDefault(s=>s!=null);
            void Add(string key, ISensor? sensor, double scale=1, bool positive=false) { var v=sensor?.Value; if(v.HasValue && float.IsFinite(v.Value) && (!positive || v>0) && (!result.ContainsKey(key)||result[key]==null)) result[key]=v.Value*scale; }
            if(prefix=="ram"){
                if(h.Identifier.ToString() != "/ram") continue;
                Add("ram.load",Find(SensorType.Load,"Memory")); Add("ram.used",Find(SensorType.Data,"Memory Used")); Add("ram.available",Find(SensorType.Data,"Memory Available"));
                continue;
            }
                        if(prefix=="disk"){
                string key=$"disk[{diskIndex++}]";Names[key+".name"]=h.Name;
                Add(key+".temperature",Find(SensorType.Temperature,"Temperature","Drive Temperature","Composite Temperature"),positive:true);
                Add(key+".load",Find(SensorType.Load,"Total Activity"));
                Add(key+".read",Find(SensorType.Throughput,"Read Rate"),1.0/1048576);Add(key+".write",Find(SensorType.Throughput,"Write Rate"),1.0/1048576);continue;
            }
            if(prefix=="network"){
                string key=$"network[{netIndex++}]";Names[key+".name"]=h.Name;
                Add(key+".download",Find(SensorType.Throughput,"Download Speed"),1.0/1048576);Add(key+".upload",Find(SensorType.Throughput,"Upload Speed"),1.0/1048576);string stable="network.adapter."+h.Identifier;Add(stable+".download",Find(SensorType.Throughput,"Download Speed"),1.0/1048576);Add(stable+".upload",Find(SensorType.Throughput,"Upload Speed"),1.0/1048576);Names["label."+stable+".download"]=h.Name+" / Download";Names["label."+stable+".upload"]=h.Name+" / Upload";if(h.Name.Equals(primaryNetwork,StringComparison.OrdinalIgnoreCase)){Names["network.name"]=h.Name;Add("network.download",Find(SensorType.Throughput,"Download Speed"),1.0/1048576);Add("network.upload",Find(SensorType.Throughput,"Upload Speed"),1.0/1048576);}continue;
            }
            Add(prefix+".load", Find(SensorType.Load, prefix=="cpu"?"CPU Total":"GPU Core"));
            if(prefix=="cpu"){var temps=all.Where(s=>s.SensorType==SensorType.Temperature).ToArray(); CpuTemperatureDiagnostic="CPU: "+string.Join("; ",temps.Select(s=>s.Name+"="+(s.Value?.ToString()??"null")))+"; elevated="+elevated; if(elevated){var valid=temps.Where(s=>s.Value is float t&&float.IsFinite(t)&&t>0&&t<150).ToArray(); var chosen=new[]{"Core (Tctl/Tdie)","CPU Package","CPU (Tctl/Tdie)","Core (Tdie)","Core (Tctl)"}.Select(n=>valid.FirstOrDefault(s=>s.Name.Equals(n,StringComparison.OrdinalIgnoreCase))).FirstOrDefault(s=>s!=null)??valid.Where(s=>s.Name.Contains("CCD",StringComparison.OrdinalIgnoreCase)||s.Name.Contains("Core",StringComparison.OrdinalIgnoreCase)).OrderByDescending(s=>s.Value).FirstOrDefault(); Add("cpu.temperature",chosen,positive:true); CpuTemperatureDiagnostic+="; chosen="+(chosen?.Name??"none"); }} if(prefix=="gpu" || elevated){
                if(prefix=="gpu")Add(prefix+".temperature", Find(SensorType.Temperature, prefix=="cpu"?"Core (Tctl/Tdie)":"GPU Core","CPU Package","CPU (Tctl/Tdie)"),positive:true);
                Add(prefix+".power", Find(SensorType.Power,prefix=="cpu"?"Package":"GPU Package","CPU Package","GPU Power"),positive:prefix=="cpu");
            }
            if(prefix=="gpu") {
                Add("gpu.vram.used",Find(SensorType.SmallData,"GPU Memory Used"),1.0/1024);
                Add("gpu.vram.total",Find(SensorType.SmallData,"GPU Memory Total"),1.0/1024);
                Add("gpu.clock",Find(SensorType.Clock,"GPU Core"));
                Add("gpu.memory.clock",Find(SensorType.Clock,"GPU Memory"));
                Add("gpu.hotspot",Find(SensorType.Temperature,"GPU Hot Spot","GPU Hotspot")); Add("gpu.fan",Find(SensorType.Fan,"GPU Fan","GPU Fan 1"));Add("gpu.fan.percent",Find(SensorType.Control,"GPU Fan","GPU Fan 1"));Add("gpu.memory.temperature",Find(SensorType.Temperature,"GPU Memory Junction","GPU Memory"));Add("gpu.memory.load",Find(SensorType.Load,"GPU Memory Controller"));
            }
            if(prefix=="cpu"){
                if(elevated){Add("cpu.ccd.temperature",Find(SensorType.Temperature,"CCD1 (Tdie)","CPU CCD1 (Tdie)"),positive:true);Add("cpu.clock",Find(SensorType.Clock,"Core #1","CPU Core #1"),positive:true);var clocks=all.Where(s=>s.SensorType==SensorType.Clock&&s.Name.Contains("Core",StringComparison.OrdinalIgnoreCase)&&s.Value is float v&&float.IsFinite(v)&&v>0).ToArray();if(clocks.Length>0)result["cpu.clock.max"]=clocks.Max(s=>s.Value); } var threads=all.Where(s=>s.SensorType==SensorType.Load && s.Index>=2).OrderBy(s=>s.Index).ToArray();
                var logical=threads.ToDictionary(s=>s.Index-2,s=>(double?)s.Value); foreach(var pair in logical)result[$"cpu.thread[{pair.Key}].load"]=pair.Value; foreach(var core in CpuTopology.Map(topology,logical))result[$"cpu.core[{core.Key}].load"]=core.Value; result["cpu.core.count"]=topology.Length;
            }
        }
        if(result.TryGetValue("ram.used",out var used)&&result.TryGetValue("ram.available",out var available)&&used.HasValue&&available.HasValue)result["ram.total"]=used+available; if(result.TryGetValue("gpu.vram.used",out var vu)&&result.TryGetValue("gpu.vram.total",out var vt)&&vu.HasValue&&vt>0)result["gpu.vram.load"]=100*vu/vt; result["disk.count"]=diskIndex;result["network.count"]=netIndex; return result;
    }
    public string[] CpuLoadNames()=>computer.Hardware.Where(h=>h.HardwareType==HardwareType.Cpu).SelectMany(h=>h.Sensors.Concat(h.SubHardware.SelectMany(s=>s.Sensors))).Where(s=>s.SensorType==SensorType.Load).Select(s=>s.Name+" | "+s.Identifier).ToArray(); public void Dispose()=>computer.Close();
}






