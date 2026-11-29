namespace SmartScreen;
internal static class PowerTests
{
    internal static void Run(Skin skin){
        void Check(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);}
        Check(Display.BrightnessCommand(0).SequenceEqual(new byte[]{63,192,0,0,0,110})&&Display.BrightnessCommand(100).SequenceEqual(new byte[]{0,0,0,0,0,110}),"Revision A inverted brightness encoding");Check(Display.BrightnessCommand(25).SequenceEqual(new byte[]{47,192,0,0,0,110}),"Revision A 25 percent brightness encoding");
        Check(CaptureTarget.RecognizedPath(@"D:\Games\Example\game.exe",new HashSet<string>(StringComparer.OrdinalIgnoreCase){@"d:\games\example\game.exe"})&&!CaptureTarget.RecognizedPath(@"D:\Games\Other\game.exe",new HashSet<string>{ @"D:\Games\Example\game.exe"}),"Remembered game recognition is case insensitive and path specific");using var wire=new MemoryStream();using var display=new Display(wire,skin);
        display.Power(true,25);Check(wire.Length==12&&wire.ToArray()[5]==109&&wire.ToArray()[11]==110,"Screen on and brightness commands");
        display.Power(true,25);Check(wire.Length==12,"Unchanged power settings produce no USB commands");
        var pixels=new ushort[153600];display.Update(pixels);
        wire.SetLength(0);display.Power(false);Check(wire.ToArray().SequenceEqual(new byte[]{0,0,0,0,0,108}),"Screen off command");
        display.Power(false);Check(wire.Length==6,"Screen remains off without repeated commands");
        display.Power(true,25);Check(display.Update(pixels)>=307200,"Wake restores full baseline");
        display.Disconnect();wire.SetLength(0);display.Power(true,25);Check(wire.Length==12,"Reconnect restores power and brightness");
    }
}


