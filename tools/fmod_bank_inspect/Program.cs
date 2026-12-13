// Inspecte une banque FMOD Studio : inventaire JSON (événements, paramètres, bus, VCA).
// Usage : fmod_bank_inspect <bank> [--master <Master.bank> [--strings <Master.strings.bank>]]
//         [--out artifacts/porsche-fmod-bank/inventory.json] [--instances]
//         [--extract <dossier>] : écrit les échantillons de la banque en WAV PCM 16 bits, sans inventaire.
using System.Text.Json;
using FMOD;
using FMOD.Studio;

string bankPath = null, master = null, strings = null, extractDir = null, outPath = "artifacts/porsche-fmod-bank/inventory.json";
bool instances = false, play = false;
for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--master": master = args[++i]; break;
        case "--strings": strings = args[++i]; break;
        case "--out": outPath = args[++i]; break;
        case "--instances": instances = true; break;
        case "--extract": extractDir = args[++i]; break;
        case "--play": play = true; break;
        default: bankPath = args[i]; break;
    }
}
if (bankPath == null) { Console.Error.WriteLine("usage: fmod_bank_inspect <bank> [--master f] [--strings f] [--out f] [--instances]"); return 2; }

static string Fmt(FMOD.GUID g)
{
    // La struct C# regroupe Data2/Data3 (2x16 bits) et Data4 (8 octets) dans trois int.
    var b = BitConverter.GetBytes(g.Data3).Concat(BitConverter.GetBytes(g.Data4)).ToArray();
    return $"{{{(uint)g.Data1:x8}-{(g.Data2 & 0xffff):x4}-{((uint)g.Data2 >> 16):x4}-{b[0]:x2}{b[1]:x2}-{b[2]:x2}{b[3]:x2}{b[4]:x2}{b[5]:x2}{b[6]:x2}{b[7]:x2}}}";
}
static int Fail(string step, FMOD.RESULT r) { Console.Error.WriteLine($"ECHEC {step}: {r} ({FMOD.Error.String(r)})"); return 1; }

if (extractDir != null) return SampleExtractor.Run(bankPath, extractDir);

var r = FMOD.Studio.System.create(out var studio);
if (r != FMOD.RESULT.OK) return Fail("Studio.create", r);
if (play) { studio.getCoreSystem(out var preCore); preCore.setOutput(FMOD.OUTPUTTYPE.NOSOUND); }
r = studio.initialize(64, FMOD.Studio.INITFLAGS.ALLOW_MISSING_PLUGINS, FMOD.INITFLAGS.NORMAL, IntPtr.Zero);
if (r != FMOD.RESULT.OK) return Fail("Studio.initialize", r);

foreach (var f in new[] { strings, master })
{
    if (f == null) continue;
    r = studio.loadBankFile(f, Environment.GetEnvironmentVariable("NB") == "1" ? LOAD_BANK_FLAGS.NONBLOCKING : LOAD_BANK_FLAGS.NORMAL, out var mb);
    if (r != FMOD.RESULT.OK) return Fail("loadBankFile " + Path.GetFileName(f), r);
}
r = studio.loadBankFile(bankPath, LOAD_BANK_FLAGS.NORMAL, out var bank);
if (r != FMOD.RESULT.OK) return Fail("loadBankFile " + Path.GetFileName(bankPath), r);

if (Environment.GetEnvironmentVariable("NB") == "1")
{
    for (int i = 0; i < 200; i++) { studio.update(); System.Threading.Thread.Sleep(20); }
    studio.getBankList(out var all);
    foreach (var b in all) { b.getLoadingState(out var st); b.getPath(out var bp); Console.WriteLine($"BANK {bp} {st}"); }
}
var events = new List<object>();
int instErrors = 0;
r = bank.getEventList(out var descs);
if (r != FMOD.RESULT.OK) return Fail("getEventList", r);
foreach (var d in descs)
{
    d.getPath(out var path); d.getID(out var gid); string guid = Fmt(gid);
    d.isOneshot(out var oneshot);
    d.is3D(out var is3d);
    d.getLength(out var len);
    d.getParameterDescriptionCount(out var pc);
    var ps = new List<object>();
    for (int p = 0; p < pc; p++)
    {
        d.getParameterDescriptionByIndex(p, out var pd);
        ps.Add(new { name = (string)pd.name, type = pd.type.ToString(), flags = pd.flags.ToString(), min = pd.minimum, max = pd.maximum, def = pd.defaultvalue });
    }
    string inst = null;
    if (instances)
    {
        var ri = d.createInstance(out var ei);
        if (ri == FMOD.RESULT.OK) ri = ei.release();
        if (ri != FMOD.RESULT.OK) { inst = ri.ToString(); instErrors++; } else inst = "OK";
    }
    events.Add(new { path, guid, loop = !oneshot, oneshot, is3d, lengthMs = len, parameters = ps, instance = inst });
}

var buses = new List<string>(); var vcas = new List<string>();
if (bank.getBusList(out var bl) == FMOD.RESULT.OK) foreach (var b in bl) { b.getPath(out var p); buses.Add(p); }
if (bank.getVCAList(out var vl) == FMOD.RESULT.OK) foreach (var v in vl) { v.getPath(out var p); vcas.Add(p); }

Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));
File.WriteAllText(outPath, JsonSerializer.Serialize(new { bank = Path.GetFileName(bankPath), master = master != null, events, buses, vcas }, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"OK events={events.Count} buses={buses.Count} vcas={vcas.Count} instanceErrors={instErrors} -> {outPath}");
foreach (var e in events) Console.WriteLine("  " + JsonSerializer.Serialize(e).Substring(0, Math.Min(260, JsonSerializer.Serialize(e).Length)));
if (Environment.GetEnvironmentVariable("BUSES") == "1")
{
    studio.getBankList(out var bl2);
    foreach (var bk in bl2)
    {
        if (bk.getBusList(out var bs) == FMOD.RESULT.OK) foreach (var bu in bs) { bu.getPath(out var bp); bu.getVolume(out var bv, out var bfv); bu.getMute(out var bm); Console.WriteLine($"BUS {bp} vol={bv}/{bfv} mute={bm}"); }
        if (bk.getVCAList(out var vs) == FMOD.RESULT.OK) foreach (var vc in vs) { vc.getPath(out var vp); vc.getVolume(out var vv, out var vfv); Console.WriteLine($"VCA {vp} vol={vv}/{vfv}"); }
    }
}
if (Environment.GetEnvironmentVariable("CORETEST") == "1")
{
    studio.getCoreSystem(out var c2);
    c2.getMasterChannelGroup(out var mg);
    mg.getDSP(FMOD.CHANNELCONTROL_DSP_INDEX.HEAD, out var mh2); mh2.setMeteringEnabled(false, true);
    c2.createChannelGroup("t", out var cg2);
    c2.createDSPByType(FMOD.DSP_TYPE.OSCILLATOR, out var osc); osc.setParameterFloat(1, 50f); osc.setParameterFloat(0, 0);
    cg2.addDSP(FMOD.CHANNELCONTROL_DSP_INDEX.TAIL, osc); mg.addGroup(cg2);
    float pk = 0; for (int i = 0; i < 60; i++) { studio.update(); System.Threading.Thread.Sleep(20); mh2.getMeteringInfo(IntPtr.Zero, out var m2); pk = Math.Max(pk, m2.peaklevel[0]); }
    Console.WriteLine($"CORETEST master peak with 50 Hz oscillator = {pk:F4}");
}
if (play)
{
    // Joue chaque événement (paramètres à 40 % de leur plage) 1,5 s sur une sortie NOSOUND et relève le pic du master.
    studio.getCoreSystem(out var core);
    core.getMasterChannelGroup(out var masterGroup);
    masterGroup.getDSP(FMOD.CHANNELCONTROL_DSP_INDEX.HEAD, out var head);
    head.setMeteringEnabled(false, true);
    var at = new FMOD.ATTRIBUTES_3D { forward = new FMOD.VECTOR { x = 1 }, up = new FMOD.VECTOR { z = 1 } };
    studio.setListenerAttributes(0, at);
    foreach (var d in descs)
    {
        d.getID(out var gid);
        // ONLY="début de GUID" : ne joue que cet événement.
        if (Environment.GetEnvironmentVariable("ONLY") is { Length: > 0 } only && !Fmt(gid).Contains(only, StringComparison.OrdinalIgnoreCase)) continue;
        var rl = d.loadSampleData();
        FMOD.Studio.LOADING_STATE ls = default;
        for (int i = 0; i < 100; i++) { studio.update(); d.getSampleLoadingState(out ls); if (ls != FMOD.Studio.LOADING_STATE.LOADING) break; System.Threading.Thread.Sleep(20); }
        d.createInstance(out var inst);
        d.getParameterDescriptionCount(out var n);
        for (int p = 0; p < n; p++)
        {
            d.getParameterDescriptionByIndex(p, out var pd);
            if ((pd.flags & FMOD.Studio.PARAMETER_FLAGS.READONLY) == 0) inst.setParameterByID(pd.id, pd.minimum + (pd.maximum - pd.minimum) * float.Parse(Environment.GetEnvironmentVariable("PV") ?? "0.4", System.Globalization.CultureInfo.InvariantCulture));
        }
        // SET="nom=valeur,..." fixe des paramètres précis (valeurs réelles), après PV.
        foreach (var kv in (Environment.GetEnvironmentVariable("SET") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = kv.Split('=');
            inst.setParameterByName(parts[0], float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture));
        }
        var src = at; src.position = new FMOD.VECTOR { x = float.Parse(Environment.GetEnvironmentVariable("SX") ?? "3", System.Globalization.CultureInfo.InvariantCulture) }; if (Environment.GetEnvironmentVariable("FWD") == "-1") src.forward = new FMOD.VECTOR { x = -1 };
        inst.set3DAttributes(src);
        string exp = Environment.GetEnvironmentVariable("EXP") ?? "";
        if (exp.Contains("vol0")) inst.setVolume(0f);
        if (exp.Contains("far")) { src.position = new FMOD.VECTOR { x = 386, y = -258, z = -11 }; inst.set3DAttributes(src); }
        var rs = inst.start();
        if (exp.Contains("vol0")) inst.setVolume(1f);
        float peak = 0, sum = 0; string state = "";
        for (int i = 0; i < int.Parse(Environment.GetEnvironmentVariable("DUR") ?? "75"); i++)
        {
            if (Environment.GetEnvironmentVariable("RAMP") is { } rp)
            {
                float dur = int.Parse(Environment.GetEnvironmentVariable("DUR") ?? "75");
                if (d.getParameterDescriptionByName(rp, out var rpd) == FMOD.RESULT.OK) inst.setParameterByID(rpd.id, rpd.minimum + (rpd.maximum - rpd.minimum) * (Environment.GetEnvironmentVariable("REV") == "1" ? 1 - i / dur : i / dur));
            }
            studio.update();
            if (i < 4) { inst.getPlaybackState(out var s0); inst.getChannelGroup(out var cg0); cg0.getNumDSPs(out var nd); Console.WriteLine($"  step{i} state={s0} cgvalid={cg0.hasHandle()} dsps={nd}"); } System.Threading.Thread.Sleep(20);
            if (head.getMeteringInfo(IntPtr.Zero, out var mi) == FMOD.RESULT.OK) { sum += Math.Max(mi.peaklevel[0], mi.peaklevel[1]); peak = Math.Max(peak, Math.Max(mi.peaklevel[0], mi.peaklevel[1])); if (Environment.GetEnvironmentVariable("RAMP") != null && i % 25 == 0) Console.WriteLine($"  t={i} peak={Math.Max(mi.peaklevel[0], mi.peaklevel[1]):F4}"); }
        }
        if (Environment.GetEnvironmentVariable("CG") == "1")
        {
            inst.getChannelGroup(out var icg); icg.getDSP(FMOD.CHANNELCONTROL_DSP_INDEX.HEAD, out var ihead); ihead.setMeteringEnabled(false, true);
            float ip = 0; for (int i = 0; i < 100; i++) { studio.update(); System.Threading.Thread.Sleep(20); ihead.getMeteringInfo(IntPtr.Zero, out var imi); ip = Math.Max(ip, imi.peaklevel[0]); }
            icg.getNumGroups(out var ng); icg.getNumDSPs(out var nd2); icg.getVolume(out var gv); icg.getMute(out var gm);
            Console.WriteLine($"CG {Fmt(gid)} groupPeak={ip:F4} groups={ng} dsps={nd2} vol={gv} mute={gm}");
        }
        inst.getPlaybackState(out var ps); state = ps.ToString();
        Console.WriteLine($"PLAY {Fmt(gid)} peak={peak:F4} sum={sum:F3} state={state} load={rl}/{ls} start={rs}");
        inst.stop(FMOD.Studio.STOP_MODE.IMMEDIATE); inst.release(); studio.update();
    }
}
studio.unloadAll(); studio.release();
return instErrors == 0 ? 0 : 1;
