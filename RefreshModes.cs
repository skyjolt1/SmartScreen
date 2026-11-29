namespace SmartScreen;
internal static class RefreshModes
{
    internal static readonly int[] Rates=[5,10,15,20,25,30,35,40,45,50];
    internal static int Normalize(int hz)=>Rates.Contains(hz)?hz:10;
    // Poll more often than the visual refresh interval. No full frame required.
    internal static readonly int[] Windows=Enumerable.Range(1,20).Select(i=>i*50).ToArray(); internal static int NormalizeWindow(int ms)=>Windows.Contains(ms)?ms:400;
    internal static int RenderPollMs(int hz)=>hz>=40?10:hz>=30?12:20;
}


