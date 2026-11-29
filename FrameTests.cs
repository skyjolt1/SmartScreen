namespace SmartScreen;
internal static class FrameTests
{
    public static void Run(){
        void Check(bool test,string name){if(!test)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);}
        var parser=new FrameCsv();
        parser.Parse("Application,ProcessID,SwapChainAddress,PresentRuntime,FrameType,CPUStartTime,FrameTime,CPUBusy,CPUWait,GPUBusy,DisplayedTime");
        var a=parser.Parse("game.exe,123,0x01,DXGI,Application,1,16,5,11,8,8")!;
        var g=parser.Parse("game.exe,123,0x01,DXGI,AMD AFMF,1,16,0,0,0,8")!;
        var u=parser.Parse("game.exe,123,0x01,DXGI,Unknown,1,16,5,11,8,8")!;
        var dropped=parser.Parse("game.exe,123,0x01,DXGI,Application,1,16,5,11,8,NA")!;
        Check(a.Pid==123&&a.DisplayMs==8&&a.AppMs==16&&a.GpuBusy==8,"V2 CSV schema");
        Check(dropped.DisplayMs==null,"Dropped frame not displayed");
        var stats=FrameStats.Calculate([a,g,a,g],[a,g,a,g]);
        Check(stats["game.fps.displayed"]==125&&stats["game.fps.rendered"]==62.5,"Known generated vs app FPS");
        Check(stats["game.fps.out"]==125&&stats["game.fps.game"]==62.5&&stats["game.fps.fg_bonus"]==62.5,"Known FG exposes separate FPS and bonus"); stats=FrameStats.Calculate([a,u,a,u],[a,u,a,u]); Check(stats["game.fps.fg_bonus"]==null,"Unknown FG is not inferred"); Check(FrameStats.Calculate([a,a],[a,a])["game.fps.fg_bonus"]==null,"No explicit FG evidence does not imply FG off");
        Check(stats["game.fps.rendered"]==null&&stats["game.fps.displayed"]==125,"Unknown frame type not guessed");
        stats=FrameStats.Calculate([dropped,dropped],[dropped,dropped]);
        Check(stats["game.fps.displayed"]==null&&stats["game.fps"]==null,"No displayed intervals gives missing displayed FPS");
        var clocked=new FrameCsv();clocked.Parse("Application,ProcessID,SwapChainAddress,FrameType,CPUStartQPCTime,DisplayLatency,FrameTime,DisplayedTime");var cf=clocked.Parse("game.exe,123,0x01,Application,1000,20,10,10")!;Check(cf.QpcMs==1020,"QPC display time parsed");var fast=FrameStats.Window([cf with{QpcMs=500},cf with{QpcMs=720},cf with{QpcMs=1020}]);Check(fast.Length==2,"300 ms FPS window uses event timestamps");Check(FrameStats.Calculate([cf,cf],[cf,cf]).GetValueOrDefault("game.fps.low1")==null,"1 percent low warmup");var many=Enumerable.Range(0,320).Select(i=>cf with{QpcMs=1000+i*20,DisplayMs=20}).ToArray();Check(FrameStats.Calculate(many,many)["game.fps.low1"]==50,"1 percent low after warmup");var sel=new CaptureSelection(); var active=new CaptureCandidate(10,"main",1000,60); var overlay=new CaptureCandidate(10,"overlay",1000,3); Check(sel.Select(10,1000,[active,overlay])?.Chain=="main","Dominant game chain selected"); Check(sel.Select(0,1250,[active,overlay])?.Chain=="main","Short focus loss preserves capture"); Check(sel.Select(10,1400,[active with{DisplayCount=40},overlay with{DisplayCount=60}])?.Chain=="main","Minor swapchain fluctuations preserve capture"); Check(sel.Select(10,3100,[active,overlay])==null,"Stale capture expires"); Check(FrameStats.Calculate([cf],[cf])["game.fps"]==100,"Single valid interval is usable"); var eft=new TargetInfo(11,"EscapeFromTarkov.exe",true);var desktop=new TargetInfo(12,"Other.exe",false);var otherGame=new TargetInfo(13,"Game.exe",true); Check(CaptureTarget.Choose(desktop,true,true,eft,eft)==11,"Foreground game replaces pinned desktop application");Check(CaptureTarget.Choose(eft,true,true,desktop,eft)==11,"Alt-Tab preserves game over desktop application");Check(CaptureTarget.Choose(null,false,false,desktop,eft)==11,"Running EFT discovered when unfocused");Check(CaptureTarget.Choose(eft,true,true,otherGame,eft)==13,"New foreground game replaces previous game");Check(CaptureTarget.Choose(desktop,true,true,new TargetInfo(14,"Other2.exe",false),null)==14,"Ordinary capture does not lock forever");Check(CaptureTarget.Choose(null,false,false,null,null)==0,"Exited game clears target");var persisted=new CaptureSelection();persisted.Select(10,1000,[active]);Check(persisted.Select(0,4500,[active with{LastDisplay=4490}])?.Pid==10,"Alt-Tab keeps a still-producing game beyond grace");Check(persisted.Select(20,7000,[active with{LastDisplay=6990},new CaptureCandidate(20,"other",6990,200)])?.Pid==10,"Foreground overlay does not replace captured game"); var hidden=cf with{DisplayMs=null,PresentedMs=12.5,PresentQpcMs=1020};var hiddenStats=FrameStats.Calculate([hidden],[hidden],true);Check(hiddenStats["game.fps"]==80&&hiddenStats["game.fps.displayed"]==null&&hiddenStats["game.frametime"]==12.5,"Presented fallback distinguishes unshown frames"); var sweep=new FrameSweep();sweep.Add(1000,8);sweep.Add(1099,40);
        Check(sweep.Read(1100)[10]==40,"Sweep retains worst spike");
        sweep.Add(1100,10);
        Check(sweep.Read(1200)[10]==40&&sweep.Read(1200)[11]==10,"Sweep stable previous columns");
        Check(double.IsNaN(sweep.Read(6100)[10]),"Sweep expires old columns");
    }
}






