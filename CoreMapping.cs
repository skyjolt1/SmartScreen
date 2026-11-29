using System.Text.RegularExpressions;
namespace SmartScreen;
internal static class CoreMapping
{
    private static readonly Regex Pattern=new(@"(?:CPU\s+)?Core\s*#?(\d+)\s*Thread\s*#?(\d+)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    public static Dictionary<int,double> Map(IEnumerable<(string Name,double? Value)> sensors)
    {
        var groups=new Dictionary<int,Dictionary<int,double>>();
        foreach(var s in sensors){
            var m=Pattern.Match(s.Name);
            if(!m.Success||!s.Value.HasValue||!double.IsFinite(s.Value.Value)||s.Value<0||s.Value>100)continue;
            int c=int.Parse(m.Groups[1].Value),t=int.Parse(m.Groups[2].Value);
            if(!groups.TryGetValue(c,out var threads))groups[c]=threads=new();
            threads[t]=s.Value.Value;
        }
        if(groups.Count==0)return new();
        int expected=groups.Values.Max(x=>x.Count);
        int start=groups.ContainsKey(0)?0:1;
        return groups.Where(g=>g.Value.Count==expected&&g.Key>=start).ToDictionary(g=>g.Key-start,g=>g.Value.Values.Average());
    }
}
