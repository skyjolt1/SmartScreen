using System.Text.Json;
namespace SmartScreen;
internal sealed record GuiSettings(string Skin="Industrial",bool SendToDisplay=true,bool MinimizeToTray=true,int FpsRefreshHz=10,int FpsWindowMs=400,int FpsConfigVersion=0,bool FpsSmoothing=false,WarningThresholds? Warnings=null,ScreenMode Mode=ScreenMode.Auto,string DesktopSkin="DeskClock",Dictionary<string,string>? Sources=null,int Brightness=-1,bool OffWhenLocked=false,string[]? RememberedGames=null,int Rotation=0,string LandscapeGameSkin="Horizon",string LandscapeDesktopSkin="HorizonDesk",bool PreserveSkinAspect=false);
internal static class GuiSettingsStore
{
    private static string FilePath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SmartScreen","settings.json");
    public static GuiSettings Load(){try{var s=JsonSerializer.Deserialize<GuiSettings>(File.ReadAllText(FilePath))??new();return s.FpsConfigVersion==0?s with{FpsRefreshHz=10,FpsWindowMs=400,FpsConfigVersion=1}:s with{FpsRefreshHz=RefreshModes.Normalize(s.FpsRefreshHz),FpsWindowMs=RefreshModes.NormalizeWindow(s.FpsWindowMs)};}catch{return new(FpsConfigVersion:1);}}
    public static void Save(GuiSettings settings){
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        string temporary=FilePath+".tmp";
        File.WriteAllText(temporary,JsonSerializer.Serialize(settings,new JsonSerializerOptions{WriteIndented=true}));
        File.Move(temporary,FilePath,true);
    }
}










