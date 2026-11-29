using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Microsoft.Win32;
using System.Security.Principal;
namespace SmartScreen;
internal static class CpuAccessReport
{
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    private static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,uint mode,uint flags,IntPtr template);
    internal static string Read()
    {
        bool admin=new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
        string version=LibreHardwareMonitor.PawnIo.PawnIo.Version?.ToString()??"not registered";
        using var key=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO");
        string image=key?.GetValue("ImagePath")?.ToString()??"not registered";
        using var h=CreateFile(@"\\?\GLOBALROOT\Device\PawnIO",0xC0000000,3,IntPtr.Zero,3,0x80,IntPtr.Zero);
        int error=h.IsInvalid?Marshal.GetLastWin32Error():0;
        return $"Administrator={admin}; PawnIO registry version={version}; service image={image}; device open Win32={error}";
    }
    internal static void Save(string diagnostic)
    {
        try{
            string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SmartScreen");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder,"cpu-access.txt"),DateTimeOffset.Now.ToString("O")+Environment.NewLine+Read()+Environment.NewLine+diagnostic);
        }catch{}
    }
}
