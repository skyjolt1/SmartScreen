namespace SmartScreen;
// Optional time-based EMA of the FPS number only. Never filter frametime samples.
internal sealed class FpsSmoother
{
    private double? previous;
    private double lastEvent;
    private int pid,window;
    private string? mode;
    private bool enabled;
    internal double? Read(double? raw,int process,string source,double? eventMs,int windowMs,bool smooth){
        if(raw is not double value||!double.IsFinite(value)||value<0||process<=0||eventMs is not double stamp||!double.IsFinite(stamp)){
            previous=null;pid=0;return raw;
        }
        if(!smooth||!enabled||previous==null||pid!=process||mode!=source||window!=windowMs||stamp<lastEvent||stamp-lastEvent>2000){
            previous=value;lastEvent=stamp;pid=process;mode=source;window=windowMs;enabled=smooth;return value;
        }
        double dt=stamp-lastEvent;
        if(dt>0){const double tau=150;previous+= (value-previous.Value)*(1-Math.Exp(-dt/tau));lastEvent=stamp;}
        return previous;
    }
}
