using System.Runtime.InteropServices;
namespace SmartScreen;
internal static class CpuTopology
{
    [DllImport("kernel32.dll",SetLastError=true)] private static extern bool GetLogicalProcessorInformationEx(int relationship,IntPtr buffer,ref uint length);
    [DllImport("kernel32.dll")]private static extern ushort GetActiveProcessorGroupCount();
    internal static int[][] Read()
    {
        if(IntPtr.Size!=8||GetActiveProcessorGroupCount()!=1)return [];
        uint length=0;GetLogicalProcessorInformationEx(0,IntPtr.Zero,ref length);
        if(length==0||length>1024*1024)return [];
        IntPtr ptr=Marshal.AllocHGlobal((int)length);
        try{
            if(!GetLogicalProcessorInformationEx(0,ptr,ref length))return [];
            var groups=new List<int[]>();
            for(int offset=0;offset<(int)length;){
                if(length-offset<8)return [];
                int kind=Marshal.ReadInt32(ptr,offset),size=Marshal.ReadInt32(ptr,offset+4);
                if(size<8||offset+size>length)return [];
                if(kind==0){
                    if(size<48||Marshal.ReadInt16(ptr,offset+30)!=1||Marshal.ReadInt16(ptr,offset+40)!=0)return [];
                    ulong mask=unchecked((ulong)Marshal.ReadInt64(ptr,offset+32));
                    if(mask==0)return [];
                    groups.Add(Enumerable.Range(0,64).Where(i=>(mask&(1UL<<i))!=0).ToArray());
                }
                offset+=size;
            }
            return groups.OrderBy(g=>g[0]).ToArray();
        }finally{Marshal.FreeHGlobal(ptr);}
    }
    internal static Dictionary<int,double> Map(int[][] groups,IReadOnlyDictionary<int,double?> logical)
    {
        var result=new Dictionary<int,double>();
        for(int i=0;i<groups.Length;i++){
            var members=groups[i];
            if(members.Length==0||members.Any(t=>!logical.TryGetValue(t,out var v)||v==null||!double.IsFinite(v.Value)||v<0||v>100))continue;
            result[i]=members.Average(t=>logical[t]!.Value);
        }
        return result;
    }
}
