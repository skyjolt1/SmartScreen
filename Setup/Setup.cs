using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Diagnostics;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Security.Principal;

internal static class Setup
{
    const string Version="0.0.23-beta";
    const string Marker="SmartScreen.install";
    const string UninstallKey=@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\SmartScreenMonitor";
    static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"SmartScreen");
    static readonly string Menu=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),"SmartScreen.lnk");
    static readonly string Exe=Path.Combine(Root,"SmartScreen.exe");
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool MoveFileEx(string from,string to,int flags);
    static bool Owned(string folder){return Directory.Exists(folder)&&!(new DirectoryInfo(folder).Attributes.HasFlag(FileAttributes.ReparsePoint))&&File.Exists(Path.Combine(folder,Marker))&&File.ReadAllText(Path.Combine(folder,Marker))=="SmartScreenMonitor";}
    static void CheckNotRunning(){
        foreach(var p in Process.GetProcessesByName("SmartScreen"))using(p){
            string path=null;try{path=p.MainModule.FileName;}catch{}
            if(string.Equals(path,Exe,StringComparison.OrdinalIgnoreCase))throw new IOException("Закройте установленный SmartScreen, включая значок в трее.");
        }
    }
    static bool DesktopRuntime(){
        var d=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"dotnet\shared\Microsoft.WindowsDesktop.App");
        return Directory.Exists(d)&&Directory.GetDirectories(d,"10.*").Any(x=>File.Exists(Path.Combine(x,"PresentationFramework.dll")));
    }
    static bool PresentMon(){
        var d=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"Intel\PresentMon");
        return Directory.Exists(d)&&Directory.GetFiles(d,"PresentMonAPI2.dll",SearchOption.AllDirectories).Length>0;
    }
    static bool PawnIo(){using(var key=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO"))return key!=null;}
    static void Open(string url){try{Process.Start(url);}catch{}}
    static void Extract(string stage){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip")){
            if(stream==null)throw new IOException("Missing embedded package.");
            using(var zip=new ZipArchive(stream,ZipArchiveMode.Read)){
                long sum=0;
                foreach(var e in zip.Entries){
                    if(string.IsNullOrEmpty(e.Name))continue;
                    string path=Path.GetFullPath(Path.Combine(stage,e.FullName.Replace('/',Path.DirectorySeparatorChar)));
                    if(!path.StartsWith(stage+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||e.Length>256L*1024*1024||(sum+=e.Length)>512L*1024*1024)throw new IOException("Invalid package.");
                    Directory.CreateDirectory(Path.GetDirectoryName(path));e.ExtractToFile(path,false);
                }
            }
        }
        foreach(string name in new[]{"SmartScreen.exe","SmartScreen.dll","SmartScreen.runtimeconfig.json","Skins\\Industrial\\skin.json","Uninstall.exe"})if(!File.Exists(Path.Combine(stage,name)))throw new IOException("Package incomplete: "+name);
        File.WriteAllText(Path.Combine(stage,Marker),"SmartScreenMonitor");
    }
    static void Install(){
        if(!DesktopRuntime()){
            if(MessageBox.Show("Требуется .NET 10 Desktop Runtime x64. Открыть официальный сайт?","SmartScreen",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)==DialogResult.Yes)Open("https://dotnet.microsoft.com/download/dotnet/10.0");
            return;
        }
        string deps="";if(!PawnIo())deps+="\nPawnIO: не обнаружен сервис (температура CPU может быть недоступна).";
        if(!PresentMon())deps+="\nPresentMon SDK: не обнаружен (для FPS установите SDK или отдельно PresentMon Console).";
        if(MessageBox.Show("Установить SmartScreen "+Version+" в:\n"+Root+"\n\nВаши темы и настройки сохраняются."+deps+"\n\nПродолжить?", "SmartScreen Setup",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        if(Directory.Exists(Root)&&!Owned(Root))throw new IOException("Папка назначения уже существует и не принадлежит этому установщику.");
        CheckNotRunning();string stage=Root+".stage-"+Guid.NewGuid().ToString("N");string backup=Root+".backup-"+Guid.NewGuid().ToString("N");bool moved=false;
        try{
            Directory.CreateDirectory(stage);Extract(stage);
            if(Directory.Exists(Root)){Directory.Move(Root,backup);moved=true;}
            try{Directory.Move(stage,Root);}catch{if(moved&&!Directory.Exists(Root))Directory.Move(backup,Root);throw;}
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic shortcut=shell.CreateShortcut(Menu);shortcut.TargetPath=Exe;shortcut.WorkingDirectory=Root;shortcut.Save();
            using(var key=Registry.LocalMachine.CreateSubKey(UninstallKey)){
                key.SetValue("DisplayName","SmartScreen Monitor");key.SetValue("DisplayVersion",Version);key.SetValue("Publisher","SmartScreen");key.SetValue("InstallLocation",Root);key.SetValue("DisplayIcon",Exe);key.SetValue("UninstallString","\""+Path.Combine(Root,"Uninstall.exe")+"\"");key.SetValue("NoModify",1,RegistryValueKind.DWord);key.SetValue("NoRepair",1,RegistryValueKind.DWord);
            }
            if(moved&&Owned(backup))Directory.Delete(backup,true);
        }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
        string message="Установка завершена. Запуск из меню Пуск: SmartScreen. Настройки и темы сохранены.";
        if(deps.Length>0)message+="\n\nНе установленные зависимости можно скачать с официальных страниц:\nPawnIO: github.com/namazso/PawnIO.Setup/releases\nPresentMon: github.com/GameTechDev/PresentMon/releases";
        MessageBox.Show(message,"SmartScreen",MessageBoxButtons.OK,MessageBoxIcon.Information);
    }
    static void Remove(){
        if(!Owned(Root))throw new IOException("Установка SmartScreen не обнаружена.");
        if(MessageBox.Show("Удалить SmartScreen? Настройки, темы и драйверы останутся.","SmartScreen",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        CheckNotRunning();
        // Remove only this user's scheduled task when it points to this installation.
        dynamic svc=Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));svc.Connect();dynamic folder=svc.GetFolder(@"\");
        string taskName="SmartScreen-Monitor-"+WindowsIdentity.GetCurrent().User.Value;
        try{dynamic task=folder.GetTask(taskName);foreach(dynamic action in task.Definition.Actions)if((int)action.Type==0&&string.Equals((string)action.Path,Exe,StringComparison.OrdinalIgnoreCase)){folder.DeleteTask(taskName,0);break;}}
        catch(COMException e){if((uint)e.HResult!=0x80070002)throw;}
        string self=Path.Combine(Root,"Uninstall.exe");
        foreach(string file in Directory.GetFiles(Root))if(!string.Equals(file,self,StringComparison.OrdinalIgnoreCase))File.Delete(file);
        foreach(string dir in Directory.GetDirectories(Root)){if(new DirectoryInfo(dir).Attributes.HasFlag(FileAttributes.ReparsePoint))throw new IOException("Unexpected linked directory.");Directory.Delete(dir,true);}
        if(File.Exists(Menu))File.Delete(Menu);Registry.LocalMachine.DeleteSubKeyTree(UninstallKey,false);
        if(!MoveFileEx(self,null,4)||!MoveFileEx(Root,null,4))throw new IOException("Программа удалена, но оставшуюся папку нужно удалить после выхода.");
        MessageBox.Show("SmartScreen удалён. Служебный файл установщика будет удалён при перезагрузке. Темы и настройки сохранены.","SmartScreen");
    }
    [STAThread] static int Main(string[] args){
        try{
            if(args.Length==1&&args[0]=="--verify"){
                string temp=Path.Combine(Path.GetTempPath(),"SmartScreen-verify-"+Guid.NewGuid().ToString("N"));try{Directory.CreateDirectory(temp);Extract(temp);return 0;}finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
            }
#if REMOVE
            Remove();
#else
            Install();
#endif
            return 0;
        }catch(Exception e){if(args.Length==1&&args[0]=="--verify")return 2;MessageBox.Show(e.Message,"SmartScreen Setup",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
    }
}



