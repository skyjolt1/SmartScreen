namespace SmartScreen;
internal sealed record CaptureCandidate(int Pid,string Chain,long LastDisplay,int DisplayCount);
internal sealed class CaptureSelection
{
    internal const int FreshMs=2000;
    internal const int FocusGraceMs=1500;
    private (int Pid,string Chain)? selected;
    private long lastFocused; internal void Reset(){selected=null;lastFocused=0;}
    internal CaptureCandidate? Select(int foreground,long now,IEnumerable<CaptureCandidate> candidates){
        var live=candidates.Where(x=>x.DisplayCount>0&&now-x.LastDisplay<=FreshMs).ToArray();
        var current=selected is var key&&key.HasValue?live.FirstOrDefault(x=>x.Pid==key.Value.Pid&&x.Chain==key.Value.Chain):null;
        if(current!=null&&current.Pid!=foreground)return current; var best=live.Where(x=>x.Pid==foreground).OrderByDescending(x=>x.DisplayCount).ThenByDescending(x=>x.LastDisplay).FirstOrDefault();
        if(best!=null){
            lastFocused=now;
            // Do not jump between swapchains on a single short arrival burst.
            if(current!=null&&current.Pid==foreground&&current.DisplayCount*2>=best.DisplayCount)best=current;
            selected=(best.Pid,best.Chain);return best;
        }
        if(current!=null&&(current.Pid==foreground||now-lastFocused<=FocusGraceMs))return current;
        selected=null;return null;
    }
}


