namespace SmartScreen;
internal sealed record WarningThresholds(bool Enabled=false,int FpsRed=30,int FpsOrange=60,int FpsGreen=120,int CpuWarn=75,int CpuCritical=85,int GpuWarn=75,int GpuCritical=85)
{
    internal bool Valid=>FpsRed>=1&&FpsRed<FpsOrange&&FpsOrange<FpsGreen&&FpsGreen<=1000&&CpuWarn>=20&&CpuWarn<CpuCritical&&CpuCritical<=120&&GpuWarn>=20&&GpuWarn<GpuCritical&&GpuCritical<=120;
    internal Skin Apply(Skin skin){
        if(!Enabled||!Valid)return skin;
        Rule[] fps=[new(FpsRed,null,"#EF4444"),new(FpsOrange,null,"#F59E0B"),new(FpsGreen,null,"#CA8A04"),new(null,FpsGreen,"#16A34A")];
        Rule[] Temp(int warn,int critical,string normal)=>[new(warn,null,normal),new(critical,null,"#F59E0B"),new(null,critical,"#EF4444")];
        return skin with{Elements=skin.Elements.Select(e=>e.Source switch{
            "game.fps" or "game.fps.out" or "game.fps.game"=>e with{Rules=fps,Hysteresis=2,Gradient=null},
            "cpu.temperature"=>e with{Rules=Temp(CpuWarn,CpuCritical,e.Color),Hysteresis=1,Gradient=null},
            "gpu.temperature"=>e with{Rules=Temp(GpuWarn,GpuCritical,e.Color),Hysteresis=1,Gradient=null},
            _=>e}).ToArray()};
    }
}
