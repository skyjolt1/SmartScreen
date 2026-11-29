using SkiaSharp;
namespace SmartScreen;
internal static class CatalogTests
{
    internal static void Run(){
        void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);}
        string c="cpu.raw./amdcpu/0/temperature/1",g="gpu.raw./gpu-nvidia/0/power/0",net="network.adapter./nic/id.download";
        Check(TelemetryCatalog.Compatible("cpu.temperature",c)&&!TelemetryCatalog.Compatible("gpu.temperature",c)&&!TelemetryCatalog.Compatible("cpu.power",c),"Source mapping rejects incompatible units and hardware");
        Check(TelemetryCatalog.Compatible("network.download",net)&&!TelemetryCatalog.Compatible("network.upload",net)&&!TelemetryCatalog.Compatible("network.download","network.raw./nic/id/throughput/0"),"Network mapping uses scaled direction-specific sources");
        var values=new Dictionary<string,double?>{{"cpu.temperature",54},{c,62},{g,150},{"gpu.power",120},{net,2.4}};
        TelemetryCatalog.Apply(values,new Dictionary<string,string>{{"cpu.temperature",c},{"gpu.power",g},{"network.download",net}});
        Check(values["cpu.temperature"]==62&&values["auto.cpu.temperature"]==54&&values[c]==62&&values["gpu.power"]==150&&values["network.download"]==2.4,"Mapped values preserve raw and automatic telemetry");
        var missing=new Dictionary<string,double?>{{"cpu.temperature",54}};TelemetryCatalog.Apply(missing,new Dictionary<string,string>{{"cpu.temperature",c}});
        Check(missing["cpu.temperature"]==null&&missing["auto.cpu.temperature"]==54,"Missing explicit source is unavailable rather than fabricated");
        values[c]=0;TelemetryCatalog.Apply(values,new Dictionary<string,string>{{"cpu.temperature",c}});Check(values["cpu.temperature"]==null,"Invalid temperature is not displayed as zero");
        var info=TelemetryCatalog.Describe(c,new Dictionary<string,string?>{{"label."+c,"CCD1 (Tdie)"}});
        Check(info.Label=="CCD1 (Tdie)"&&info.Unit=="°C"&&info.Group=="CPU"&&TelemetryCatalog.Describe(net).Unit=="MiB/s","Sensor labels and units");
        var settings=new GuiSettings(Sources:new Dictionary<string,string>{{"cpu.temperature",c}});
        var restored=System.Text.Json.JsonSerializer.Deserialize<GuiSettings>(System.Text.Json.JsonSerializer.Serialize(settings));
        Check(restored?.Sources?.GetValueOrDefault("cpu.temperature")==c,"Source choice survives settings serialization");
        foreach(var folder in Directory.EnumerateDirectories(Path.Combine(AppContext.BaseDirectory,"Skins")).Where(d=>File.Exists(Path.Combine(d,"skin.json")))){
            var png=SkinPreview.Render(folder);using var bitmap=SKBitmap.Decode(png);
            Check(bitmap!=null&&bitmap.Width==SkinPackages.Read(folder).Width&&bitmap.Height==SkinPackages.Read(folder).Height,Path.GetFileName(folder)+" gallery preview from actual renderer");
        }
    }
}

