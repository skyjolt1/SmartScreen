using System.Diagnostics;
using System.Security.Principal;
namespace SmartScreen;
internal static class Autostart
{
    private static string Sid=>WindowsIdentity.GetCurrent().User?.Value??throw new InvalidOperationException("No user SID");
    private static string TaskName=>"SmartScreen-Monitor-"+Sid;
    private static dynamic Connect(){
        var type=Type.GetTypeFromProgID("Schedule.Service")??throw new InvalidOperationException("Task Scheduler unavailable");
        dynamic svc=Activator.CreateInstance(type)!;svc.Connect();return svc;
    }
    public static bool Enabled(){
        dynamic svc=Connect();dynamic folder=svc.GetFolder(@"\");
        try{dynamic task=folder.GetTask(TaskName);return (bool)task.Enabled;}catch(System.Runtime.InteropServices.COMException ex) when((uint)ex.HResult==0x80070002){return false;}
    }
    public static void Set(bool enabled){
        if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))throw new UnauthorizedAccessException("Run SmartScreen as administrator to change autostart.");
        dynamic svc=Connect();dynamic folder=svc.GetFolder(@"\");
        if(!enabled){
            try{folder.DeleteTask(TaskName,0);}catch(System.Runtime.InteropServices.COMException ex) when((uint)ex.HResult==0x80070002){}
            return;
        }
        var exe=Environment.ProcessPath??throw new InvalidOperationException("Executable path unavailable");
        if(Path.GetFileName(exe).Equals("dotnet.exe",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Launch SmartScreen.exe first.");
        dynamic task=svc.NewTask(0);
        task.RegistrationInfo.Description="SmartScreen hardware monitor for the current Windows user";
        task.Principal.UserId=Sid;task.Principal.LogonType=3;task.Principal.RunLevel=1;
        task.Settings.Enabled=true;task.Settings.AllowDemandStart=true;task.Settings.DisallowStartIfOnBatteries=false;task.Settings.StopIfGoingOnBatteries=false;task.Settings.ExecutionTimeLimit="PT0S";task.Settings.MultipleInstances=2;
        dynamic trigger=task.Triggers.Create(9);trigger.UserId=Sid;
        dynamic action=task.Actions.Create(0);action.Path=exe;action.Arguments="--gui --start-minimized";action.WorkingDirectory=AppContext.BaseDirectory;
        folder.RegisterTaskDefinition(TaskName,task,6,Sid,null,3,null);
    }
}
