namespace SmartScreen;
internal enum ScreenMode { Auto, Game, Desktop }
internal sealed class ScreenModeSelector
{
    private bool game;
    private long? since;
    internal bool IsGame(ScreenMode mode,bool active,long now){
        if(mode!=ScreenMode.Auto){since=null;game=mode==ScreenMode.Game;return game;}
        if(active==game){since=null;return game;}
        since??=now;
        if(now-since.Value>=(active?750:5000)){game=active;since=null;}
        return game;
    }
}
