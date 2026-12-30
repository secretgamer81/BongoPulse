using System;
using UnityEngine.Networking;
using System.Net;
using System.Threading;
using System.Linq;
using System.Runtime.InteropServices;
using BepInEx;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using UnityEngine;

[BepInPlugin("local.bongo.lovense", "BongoPulse", PluginVersion.Value)]
[BepInProcess("BongoWaifu.exe")]
public sealed partial class BongoPulse : BaseUnityPlugin
{
    static BongoPulse instance;
    [ThreadStatic] static int incomingDepth;
    readonly AutoResetEvent wake = new AutoResetEvent(false);
    volatile bool armed, quit, ready;
    volatile string status = "Off";
    volatile bool multiplayer;
    bool allWaifus;
    int lastRemoteHit;
    string beatName;
    volatile bool autoConnect;
    bool startupPending;
    volatile int retrySession = -1;
    int retryAt;
    volatile int level, duration;
    int generation, lastHit;
    string endpoint;
    volatile bool checking;

    bool secure;
    string phone, port;
    int ignoreUntil;
    volatile bool boostEnabled = true;
    int multiplier = 2, boostSeconds = 5;
    sealed class Boost
    {
        public int strength, seconds;
        public volatile bool cancelled;
    }
    volatile Boost boost;
    BepInEx.Configuration.ConfigEntry<bool> boostSetting;
    BepInEx.Configuration.ConfigEntry<int> multiplierSetting, secondsSetting;
    Thread worker;
    BepInEx.Configuration.ConfigEntry<string> addressSetting, portSetting;
    BepInEx.Configuration.ConfigEntry<bool> tlsSetting, autoSetting, multiplayerSetting, allWaifusSetting;
    BepInEx.Configuration.ConfigEntry<int> strengthSetting, lengthSetting;
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);

    void Awake()
    {
        var girl = AccessTools.TypeByName("GirlController");
        if (girl == null || girl.Module.ModuleVersionId.ToString() != "4481ae23-ba73-41ce-9aeb-bd39bad4d711")
        {
            Logger.LogError("Game build changed. Hooks disabled.");
            enabled = false;
            return;
        }
        addressSetting = Config.Bind("Phone", "IP", "", "Local IPv4 from Lovense Game Mode");
        portSetting = Config.Bind("Phone", "Port", "20010", "Game Mode port");
        tlsSetting = Config.Bind("Phone", "HTTPS", false, "Use Lovense HTTPS hostname");
        strengthSetting = Config.Bind("Pulse", "Strength", 3, "Vibration level 1 to 20");
        lengthSetting = Config.Bind("Pulse", "Milliseconds", 210, "Pulse length 80 to 800 ms");
        phone = addressSetting.Value; port = portSetting.Value; secure = tlsSetting.Value;
        autoSetting = Config.Bind("Connection", "AutoConnect", false, "Enable Lovense at startup and retry lost connections.");
        multiplayerSetting = Config.Bind("Connection", "Multiplayer", true, "Respond to other players clicking your avatar. All Waifus expands this scope.");
        allWaifusSetting = Config.Bind("Connection", "AllWaifus", false,
            "With Multiplayer on, also respond to other players activating their own avatars.");
        multiplayer = multiplayerSetting.Value;
        allWaifus = allWaifusSetting.Value;
        startupPending = autoConnect = autoSetting.Value;

        level = Math.Max(1, Math.Min(20, strengthSetting.Value));
        duration = Math.Max(80, Math.Min(800, lengthSetting.Value));
        boostSetting = Config.Bind("Climax", "Enabled", true, "Boost when your own heart bar fills.");
        multiplierSetting = Config.Bind("Climax", "Multiplier", 2, "Strength multiplier from 1 to 5.");
        secondsSetting = Config.Bind("Climax", "Seconds", 5, "Duration from 1 to 15 seconds.");
        boostEnabled = boostSetting.Value;
        multiplier = Math.Max(1, Math.Min(5, multiplierSetting.Value));
        boostSeconds = Math.Max(1, Math.Min(15, secondsSetting.Value));
        var h = new Harmony("local.bongo.lovense");
        h.Patch(AccessTools.Method(girl, "bij"), postfix: new HarmonyMethod(typeof(BongoPulse), "Local"));
        h.Patch(AccessTools.Method("BongoWaifu.Multiplayer.MultiplayerSession:efn"), postfix: new HarmonyMethod(typeof(BongoPulse), "Remote"));
        // NetworkPlayer.ejc routes clicks owned by this client through efm, not efn.
        // Scope the flag to the synchronous handler so its character and visibility
        // checks still apply. Always unwind the scope if a game callback throws.
        h.Patch(AccessTools.Method(girl.Assembly.GetType("hl", true), "dyr"),
            prefix: new HarmonyMethod(typeof(BongoPulse), "BeginIncoming"),
            finalizer: new HarmonyMethod(typeof(BongoPulse), "EndIncoming"));
        Logger.LogInfo("Incoming avatar clicks routed to multiplayer");
        // During synchronized loops the server can suppress individual interaction RPCs.
        // Use the same animation marker as RemoteWaifuView.enp, independently of audio.
        try
        {
            var names = girl.Assembly.GetType("<PrivateImplementationDetails>{0E1DB05B-BBD6-4D8E-95C2-413BE8D9A4D2}.a", true);
            beatName = (string)AccessTools.Method(names, "bds").Invoke(null, null);
            if (string.IsNullOrEmpty(beatName)) throw new InvalidOperationException("Empty animation marker");
            h.Patch(AccessTools.Method("BongoWaifu.Multiplayer.RemoteWaifuView:enp"),
                postfix: new HarmonyMethod(typeof(BongoPulse), "AnimationBeat"));
            Logger.LogInfo("Remote animation hook installed for " + beatName);
        }
        catch (Exception ex) { Logger.LogWarning("Only multiplayer messages available: " + ex.Message); }
        // Only the owner's GirlController updates the local completion counter.
        try
        {
            h.Patch(AccessTools.Method(girl, "Update"),
                prefix: new HarmonyMethod(typeof(BongoPulse), "BeforeHeart"),
                postfix: new HarmonyMethod(typeof(BongoPulse), "AfterHeart"));
            Logger.LogInfo("Local heart completion hook installed.");
        }
        catch (Exception ex) { Logger.LogWarning("Automatic boost unavailable: " + ex.Message); }
        instance = this;
        worker = new Thread(Run) { IsBackground = true };
        worker.Start();
        Logger.LogInfo("Activation hooks installed. F9 and F10 follow the game hotkey setting.");
    }
    static void AnimationBeat(Spine.TrackEntry __0, Spine.Event __1, bool ___kuw, int ___kvd, Spine.TrackEntry ___kvl)
    {
        // The direct RPC already accounts for the one-shot track.
        if (instance == null || !___kuw || __0 == null || __0 == ___kvl || __1 == null || __1.Data == null) return;
        instance.LoopBeat(___kvd, __1.Data.Name);
    }
    static void Local(bool __result)
    {
        if (instance == null) return;
        // A received click may fail the local animation cooldown, but it was
        // already accepted by the server. Do not also treat it as a local hit.
        if (incomingDepth > 0) instance.Hit(true);
        else if (__result) instance.Hit();
    }
    static void BeginIncoming(out int __state)
    {
        __state = incomingDepth;
        incomingDepth++;
    }
    static void EndIncoming(int __state) { incomingDepth = __state; }
    // Owner echoes are filtered by NetworkPlayer.eji. A non-null sender means a poke.
    static void Remote(object __2) { if (__2 == null && instance != null) instance.OtherAvatarHit(); }
    void LoopBeat(int state, string marker)
    {
        // RemoteWaifuView.enz maps 1, 3 and 4 to the same clip. Count only
        // its actual push marker, never a timer, idle motion or state changes.
        if ((state == 1 || state == 3 || state == 4) && marker == beatName) OtherAvatarHit();
    }
    void OtherAvatarHit()
    {
        // Both remote activation messages and remote animation markers pass here.
        // Incoming clicks on our own avatar use Local instead.
        if (allWaifus) Hit(true);
    }
    static void BeforeHeart(int ___ipc, out int __state) { __state = ___ipc; }
    static void AfterHeart(int ___ipc, int __state, bool ___ipg)
    {
        if (___ipg && ___ipc == unchecked(__state + 1) && instance != null) instance.StartBoost();
    }
    int BoostStrength { get { return Math.Min(20, level * multiplier); } }
    void StartBoost()
    {
        if (!armed || !ready || checking || quit || !boostEnabled || boost != null) return;
        boost = new Boost { strength = BoostStrength, seconds = boostSeconds };
        wake.Set();
    }
    void CancelBoost()
    {
        var current = boost;
        if (current != null) { current.cancelled = true; wake.Set(); }
    }
    void Hit(bool remote = false)
    {
        if (!armed || !ready || boost != null) return;
        if (remote && !multiplayer) return;
        if (ignoreUntil != 0 && unchecked(Environment.TickCount - ignoreUntil) < 0) return;
        // Local and remote events refresh the same pulse regardless of menu visibility.
        if (remote) Interlocked.Exchange(ref lastRemoteHit, Environment.TickCount);
        else Interlocked.Exchange(ref lastHit, Environment.TickCount);
        wake.Set();
    }
    void TestPulse()
    {
        if (!armed || !ready || checking || quit || boost != null) return;
        Interlocked.Exchange(ref lastHit, Environment.TickCount);
        wake.Set();
    }
    void Off()
    {
        CancelBoost();
        startupPending = false; retrySession = -1;
        armed = false; ready = false; checking = false; status = "Off";
        Interlocked.Increment(ref generation);
        Interlocked.Exchange(ref lastRemoteHit, unchecked(Environment.TickCount - 1000));
        wake.Set();
    }
    static string Endpoint(string host, string portText, bool tls)
    {
        IPAddress ip;
        int number;
        if (!IPAddress.TryParse(host, out ip) || host != ip.ToString() ||
           ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork ||
           !int.TryParse(portText, out number) || number < 1 || number > 65535) return null;
        byte[] b = ip.GetAddressBytes();
        if (!(b[0] == 10 || (b[0] == 192 && b[1] == 168) ||
            (b[0] == 172 && b[1] >= 16 && b[1] <= 31))) return null;
        return (tls ? "https://" + host.Replace('.', '-') + ".lovense.club" : "http://" + host)
            + ":" + number + "/command";
    }
    bool SaveSettings()
    {
        string url = Endpoint(phone.Trim(), port.Trim(), secure);
        if (url == null) { status = "Check private IPv4 and port"; return false; }
        addressSetting.Value = phone.Trim(); portSetting.Value = port.Trim();
        tlsSetting.Value = secure; strengthSetting.Value = level; lengthSetting.Value = duration;
        endpoint = url;
        if (!armed) status = "Saved";
        return true;
    }
    bool EnabledOrWaiting { get { return (armed && !checking) || retrySession == generation; } }
    void StartSession(bool test)
    {
        if (armed || !SaveSettings()) return;
        retrySession = -1;
        checking = test; status = "Connecting...";
        ignoreUntil = unchecked(Environment.TickCount + 350);
        armed = true; wake.Set();
    }
    void Update()
    {
        bool shortcuts = gameHotkeys && gameHotkeys.isOn;
        bool stopping = shortcuts && GetAsyncKeyState(0x79) < 0;
        if (stopping) Off();
        Pump();
        RefreshPage();
        if (stopping || !tab || failed) return;
        if (shortcuts && Application.isFocused && Input.GetKeyDown(KeyCode.F9))
        {
            if (armed || EnabledOrWaiting) Off(); else StartSession(false);
            return;
        }
        if (startupPending)
        {
            startupPending = false;
            StartSession(false);
        }
        else if (autoConnect && retrySession == generation && !armed &&
                  unchecked(Environment.TickCount - retryAt) >= 0)
        {
            StartSession(false);
        }
    }
    void OnApplicationQuit() { Shutdown(); }
    void OnDestroy() { Shutdown(); }
    void Shutdown()
    {
        if (worker == null || quit) return;
        instance = null; quit = true; Off();
        for (int i = 0; i < 100 && !worker.Join(5); i++) Pump();
        closed = true;
        if (request != null) { request.Dispose(); request = null; }
    }
    // Only the Unity thread may construct or poll a UnityWebRequest.
    sealed class Job
    {
        public string url, body, response, error;
        public volatile bool done;
        public bool vibrate, cancelled;
        public Boost source;
        public int session;
    }
    volatile bool closed;
    int workerSession;
    Boost sendingBoost;
    Job pending;
    UnityWebRequest request;
    void Pump()
    {
        Job job = Interlocked.CompareExchange(ref pending, null, null);
        if (job == null) return;
        try
        {
            if (job.vibrate && (!armed || job.session != generation || quit))
            {
                if (request != null) request.Abort();
                throw new Exception("Pulse cancelled");
            }
            if (request == null && job.source != null && job.source.cancelled)
            {
                job.cancelled = true;
                Interlocked.Exchange(ref pending, null);
                job.done = true;
                return;
            }
            if (request == null)
            {
                request = new UnityWebRequest(job.url, "POST");
                request.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(job.body));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = 2; request.redirectLimit = 0;
                request.SetRequestHeader("Content-Type", "application/json");
                request.SetRequestHeader("X-platform", "BongoPulse");
                request.SendWebRequest();
            }
            if (!request.isDone) return;
            if (request.error != null || request.responseCode != 200) job.error = request.error ?? "HTTP error";
            else job.response = request.downloadHandler.text;
        }
        catch (Exception e) { job.error = e.Message; }
        if (request != null) { request.Dispose(); request = null; }
        Interlocked.Exchange(ref pending, null);
        job.done = true;
    }
    JObject Post(string url, JObject json)
    {
        Job job = new Job { source = sendingBoost, url = url, body = json.ToString(), session = workerSession, vibrate = ((string)json["action"] ?? "").StartsWith("Vibrate:") };
        Interlocked.Exchange(ref pending, job);
        while (!job.done)
        {
            if (closed) throw new Exception("Shutdown");
            Thread.Sleep(4);
        }
        if (job.cancelled) return null;
        if (job.error != null) throw new WebException(job.error);
        var result = JObject.Parse(job.response);
        if ((int)result["code"] != 200) throw new Exception("API code " + (int)result["code"]);
        return result;
    }
    string Discover(string url)
    {
        var data = Post(url, new JObject { { "command", "GetToys" } })["data"]["toys"];
        var toys = data.Type == JTokenType.String ? JObject.Parse((string)data) : (JObject)data;
        var online = toys.Properties().Where(p => (string)p.Value["status"] == "1").ToArray();
        if (online.Length != 1 || String.IsNullOrEmpty(online[0].Name)) throw new Exception("Connect exactly one device");
        return online[0].Name;
    }
    void Send(string url, string id, string action)
    {
        Post(url, new JObject { { "command", "Function" }, { "action", action }, { "toy", id }, { "timeSec", 2 }, { "apiVer", 1 } });
    }
    void Run()
    {
        while (!quit)
        {
            if (!armed && !quit) wake.WaitOne();
            if (!armed || quit) continue;
            int session = generation; workerSession = session; string url = endpoint; bool test = checking;
            string id = null;
            bool active = false;
            try
            {
                id = Discover(url);
                if (session != generation || !armed) continue;
                if (test)
                {
                    status = "Connection OK. One device found.";
                    checking = false; armed = false; continue;
                }
                Interlocked.Exchange(ref lastRemoteHit, unchecked(Environment.TickCount - 1000));
                Interlocked.Exchange(ref lastHit, unchecked(Environment.TickCount - 1000));
                status = "Ready"; ready = true;
                int started = 0;
                while (armed && session == generation && !quit)
                {
                    var current = boost;
                    if (current != null)
                    {
                        // Keep the device's two-second timeout even for longer boosts.
                        // Refresh only while connected, and stop at the requested deadline.
                        int start = Environment.TickCount, refresh = 0;
                        int end = current.seconds * 1000;
                        while (armed && session == generation && !quit && !current.cancelled)
                        {
                            int age = unchecked(Environment.TickCount - start);
                            if (age >= end) break;
                            if (age >= refresh)
                            {
                                active = true;
                                sendingBoost = current;
                                try { Send(url, id, "Vibrate:" + current.strength); }
                                finally { sendingBoost = null; }
                                refresh = age + 1200;
                                continue;
                            }
                            wake.WaitOne(Math.Min(end, refresh) - age);
                        }
                        if (active) Send(url, id, "Stop");
                        active = false;
                        Interlocked.Exchange(ref lastRemoteHit, unchecked(Environment.TickCount - 1000));
                        Interlocked.Exchange(ref lastHit, unchecked(Environment.TickCount - 1000));
                        boost = null;
                        continue;
                    }
                    int now = Environment.TickCount;
                    int localAge = unchecked(now - Volatile.Read(ref lastHit));
                    int remoteAge = unchecked(now - Volatile.Read(ref lastRemoteHit));
                    int width = duration;
                    bool fromRemote = multiplayer && remoteAge >= 0 && remoteAge < width;
                    int remaining = localAge >= 0 ? width - localAge : 0;
                    if (fromRemote) remaining = Math.Max(remaining, width - remoteAge);
                    if (active)
                    {
                        int elapsed = unchecked(now - started);
                        if (remaining <= 0 || elapsed >= 1500)
                        {
                            Send(url, id, "Stop");
                            active = false;
                            // Keep a short rest only at the continuous-output limit.
                            if (elapsed >= 1500) Thread.Sleep(150);
                            continue;
                        }
                        wake.WaitOne(Math.Min(remaining, 1500 - elapsed));
                        continue;
                    }
                    if (remaining <= 0) { wake.WaitOne(); continue; }
                    if (!armed || session != generation || quit) break;
                    started = now; active = true;
                    Send(url, id, "Vibrate:" + level);
                }
            }
            catch (Exception ex)
            {
                if (session == generation)
                {
                    ready = false;
                    if (autoConnect && !test)
                    {
                        status = "Connection lost. Retrying in 10 seconds.";
                        retryAt = unchecked(Environment.TickCount + 10000);
                        retrySession = session;
                    }
                    else status = ex is WebException ? "Connection failed - check LAN, IP and port" : "Check device count or API (see log)";
                    checking = false; armed = false;
                }
                Logger.LogWarning("Lovense: " + ex.Message);
            }
            finally
            {
                ready = false;
                boost = null;
                if (active) try { Send(url, id, "Stop"); } catch { Logger.LogWarning("Stop failed. Device timer set to 2 seconds."); }
            }
        }
    }
}
