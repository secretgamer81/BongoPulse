$ErrorActionPreference = "Stop"
$source = Get-Content -LiteralPath (Join-Path $PSScriptRoot "../src/Pulse.cs") -Raw
$test = @"
using System;
using System.Threading; using System.Net;
class BongoPulse {
    static void Send(string url,string id,string action) { lastAction=action; Interlocked.Increment(ref calls); }
    static volatile string lastAction;
    static int calls; int workerSession; Boost sendingBoost;
    static bool fail;
    static string Discover(string url){if(fail) throw new WebException("Simulated disconnect"); return "mock";}
    static void Main(){
        var p=instance=new BongoPulse();
        p.duration=210; p.level=3; p.endpoint=Endpoint("192.168.1.2","20010",false);
        if(p.endpoint!="http://192.168.1.2:20010/command" ||
           Endpoint("10.0.0.1","30010",true)!="https://10-0-0-1.lovense.club:30010/command" ||
           Endpoint("8.8.8.8","20010",false)!=null || Endpoint("10.0.0.1","65536",true)!=null)
            throw new Exception("Endpoint validation");
        p.TestPulse();
        p.checking=true; p.armed=true; p.TestPulse();
        var thread=new Thread(p.Run){IsBackground=true}; thread.Start();
        if(!SpinWait.SpinUntil(()=>!p.armed,1000) || calls!=0 || p.ready || !p.status.StartsWith("Connection OK"))
            throw new Exception("Connection test");
        p.armed=true; p.wake.Set();
        if(!SpinWait.SpinUntil(()=>p.ready,1000)) throw new Exception();
        int prior;
        BeginIncoming(out prior); Local(true); EndIncoming(prior);
        Local(false); Remote(null); Thread.Sleep(50);
        if(calls!=0) throw new Exception();
        Local(true); Thread.Sleep(135); Local(true); Thread.Sleep(135);
        if(calls!=1) throw new Exception();
        Thread.Sleep(160); if(calls!=2) throw new Exception();
        p.multiplayer=true; Remote(new object()); Thread.Sleep(40);
        if(calls!=2) throw new Exception();
        p.beatName="beat"; p.LoopBeat(0,"beat"); p.LoopBeat(4,"other");
        if(calls!=2) throw new Exception("Idle or unrelated animation");
        Remote(null);
        foreach(int state in new[]{1,3,4}) p.LoopBeat(state,"beat");
        Thread.Sleep(80);
        if(calls!=2) throw new Exception("Other avatar leaked into default scope");
        BeginIncoming(out prior); Local(true); EndIncoming(prior);
        if(!SpinWait.SpinUntil(()=>calls==3,500)) throw new Exception("Own avatar click ignored");
        p.Off(); Thread.Sleep(60);
        p.allWaifus=true;
        if(calls!=4) throw new Exception();
        if(!p.multiplayer) throw new Exception("Stop reset multiplayer");
        p.armed=true; p.wake.Set();
        if(!SpinWait.SpinUntil(()=>p.ready,1000)) throw new Exception("Restart");
        Remote(null);
        if(!SpinWait.SpinUntil(()=>calls==5,500)) throw new Exception("First remote pulse");
        Thread.Sleep(110); p.LoopBeat(4,"beat"); Thread.Sleep(110);
        if(calls!=5) throw new Exception("Remote pulse interrupted");
        Thread.Sleep(160);
        if(calls!=6) throw new Exception("Remote timing mismatch");
        Local(true); Thread.Sleep(110); Remote(null); Thread.Sleep(110);
        if(calls!=7) throw new Exception("Mixed pulse interrupted");
        Thread.Sleep(160);
        if(calls!=8) throw new Exception("Mixed pulse did not stop");
        for(int i=0;i<50;i++) Remote(null);
        Thread.Sleep(540);
        if(calls!=10) throw new Exception("Burst limit");
        p.TestPulse();
        if(!SpinWait.SpinUntil(()=>calls==11,500)) throw new Exception("Test pulse did not start");
        if(!SpinWait.SpinUntil(()=>calls==12,500)) throw new Exception("Test pulse did not stop");
        int second;
        int localStamp=p.lastHit;
        BeginIncoming(out prior); Local(false); EndIncoming(prior);
        if(!SpinWait.SpinUntil(()=>calls==13,500)) throw new Exception("Cooldown dropped incoming click");
        BeginIncoming(out prior); BeginIncoming(out second); EndIncoming(second); Local(true); EndIncoming(prior);
        if(incomingDepth!=0 || p.lastHit!=localStamp) throw new Exception("Click counted twice or leaked scope");
        Thread.Sleep(300);
        if(calls!=14) throw new Exception("Incoming burst");
        Local(true); Thread.Sleep(300);
        if(calls!=16) throw new Exception("Local after incoming");
        if(!p.boostEnabled || p.multiplier!=2 || p.boostSeconds!=5) throw new Exception("Boost defaults");
        int before;
        BeforeHeart(4,out before); AfterHeart(4,before,true); AfterHeart(5,before,false);
        if(p.boost!=null) throw new Exception("False completion");
        Local(true);
        if(!SpinWait.SpinUntil(()=>lastAction=="Vibrate:3",500)) throw new Exception("Base pulse");
        var timer=System.Diagnostics.Stopwatch.StartNew();
        AfterHeart(5,before,true);
        if(!SpinWait.SpinUntil(()=>lastAction=="Vibrate:6",500)) throw new Exception("Boost takeover");
        var original=p.boost;
        p.StartBoost(); Local(true); Remote(null); p.TestPulse();
        if(original==null || p.boost!=original) throw new Exception("Boost retriggered");
        Thread.Sleep(4500);
        if(lastAction!="Vibrate:6" || p.boost==null) throw new Exception("Short boost");
        if(!SpinWait.SpinUntil(()=>p.boost==null,1200) || lastAction!="Stop" || timer.ElapsedMilliseconds<4950) throw new Exception("Boost expiry");
        Console.WriteLine("2x boost ended at "+timer.ElapsedMilliseconds+" ms");
        Local(true); Thread.Sleep(80);
        if(lastAction!="Vibrate:3") throw new Exception("Restore");
        p.level=12; p.multiplier=5; p.boostSeconds=15;
        p.StartBoost();
        if(!SpinWait.SpinUntil(()=>lastAction=="Vibrate:20",500)) throw new Exception("Test boost cap");
        p.CancelBoost();
        if(!SpinWait.SpinUntil(()=>p.boost==null,500) || lastAction!="Stop") throw new Exception("Cancel boost");
        p.boostEnabled=false; p.StartBoost();
        if(p.boost!=null) throw new Exception("Disabled boost");
        p.boostEnabled=true; p.StartBoost();
        if(!SpinWait.SpinUntil(()=>lastAction=="Vibrate:20",500)) throw new Exception("Boost restart");
        p.Off();
        if(!SpinWait.SpinUntil(()=>p.boost==null,500) || lastAction!="Stop") throw new Exception("Emergency stop");
        p.StartBoost();
        if(p.boost!=null) throw new Exception("Disarmed test");
        int afterBoost=calls;
        fail=true; p.autoConnect=true; p.armed=true; p.wake.Set();
        if(!SpinWait.SpinUntil(()=>!p.armed && p.retrySession==p.generation,1000)) throw new Exception("Retry not scheduled");
        p.Off();
        if(p.retrySession==p.generation || calls!=afterBoost) throw new Exception("Manual stop did not cancel retry");
        p.quit=true; p.wake.Set(); thread.Join(1000);
        p.multiplayer=false; p.ready=true; p.armed=true;
        int previousStamp=p.lastRemoteHit;
        Remote(null); p.LoopBeat(4,"beat"); BeginIncoming(out prior); Local(true); EndIncoming(prior);
        if(p.lastRemoteHit!=previousStamp) throw new Exception("Multiplayer master switch ignored");
        Console.WriteLine("PASS");
    }
"@
$test += $source.Substring($source.IndexOf('    static BongoPulse instance'),$source.IndexOf('    BepInEx.Configuration.ConfigEntry<bool> boostSetting')-$source.IndexOf('    static BongoPulse instance'))
$test += $source.Substring($source.IndexOf('    static void Local'),$source.IndexOf('    bool SaveSettings')-$source.IndexOf('    static void Local'))
$test += $source.Substring($source.IndexOf('    void Run()')).Replace('Logger.LogWarning','Console.WriteLine')
Add-Type -TypeDefinition $test.Replace('class BongoPulse','public class BongoPulse').Replace('static void Main','public static void Main') -IgnoreWarnings
[BongoPulse]::Main()
