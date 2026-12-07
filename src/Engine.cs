// Shared state behind the window and the tray panel: devices, settings, presets, on/off.
// Lives on the UI thread; device I/O runs on the thread pool under one lock.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace LogiLight
{
    /// <summary>How a status message should look: neutral, success, warning or error.</summary>
    enum Tone { Info, Ok, Warn, Error }

    class Engine
    {
        public static Engine I;

        readonly SynchronizationContext ui;
        readonly object applyLock = new object();
        readonly HashSet<LedDevice> dirty = new HashSet<LedDevice>();
        readonly Timer debounce;                  // fires on a pool thread, then posts Flush to the UI thread
        static readonly string LastOnFile = Path.Combine(Settings.Dir, "last-on.ini");

        public List<LedDevice> Devices = new List<LedDevice>();
        public Dictionary<ushort, DeviceSetting> Settings_;
        public List<Preset> User;
        public List<Preset> BuiltIns;
        public string ActivePreset;
        public bool Discovering;
        bool rediscover;

        /// <summary>The device list changed (after a scan).</summary>
        public event Action DevicesChanged;
        /// <summary>Settings were replaced as a whole (preset, on/off): views holding DeviceSetting objects must rebuild.</summary>
        public event Action SettingsReplaced;
        /// <summary>The preset list or the active preset changed.</summary>
        public event Action PresetsChanged;
        /// <summary>A message for the status line.</summary>
        public event Action<string, Tone> Message;

        public Engine()
        {
            ui = SynchronizationContext.Current;
            Settings_ = Settings.Load();
            try { User = Presets.LoadUser(); } catch (Exception) { User = new List<Preset>(); }
            BuiltIns = Presets.BuiltIns();
            debounce = new Timer(_ => ui.Post(__ => Flush(), null), null, Timeout.Infinite, Timeout.Infinite);
        }

        public IEnumerable<LedDevice> Lit { get { return Devices.Where(d => d.Controllable); } }

        public void ReloadBuiltIns() { BuiltIns = Presets.BuiltIns(); Raise(PresetsChanged); }

        void Raise(Action a) { if (a != null) a(); }
        void Say(string text, Tone t) { var m = Message; if (m != null) m(text, t); }

        // ---------------------------------------------------------------- discovery

        /// <summary>Scans for devices off the UI thread.</summary>
        /// <param name="applySaved">Re-apply the saved lighting to devices that were not there before (or to all, with applyAll).</param>
        /// <param name="waitAttempts">Extra scans, 2 s apart, while saved devices are still missing (at logon they show up late).</param>
        public void Discover(bool applySaved = false, bool applyAll = false, int waitAttempts = 0)
        {
            if (Discovering) { rediscover = true; return; }
            Discovering = true;
            Raise(DevicesChanged);
            var known = new HashSet<ushort>(applyAll ? Enumerable.Empty<ushort>() : Devices.Select(d => d.Pid));
            var saved = Settings_.ToDictionary(k => k.Key, k => k.Value.Clone());
            ThreadPool.QueueUserWorkItem(_ =>
            {
                List<LedDevice> found = new List<LedDevice>(); string error = null;
                var done = new HashSet<ushort>();
                for (int attempt = 0; attempt <= waitAttempts; attempt++)
                {
                    if (attempt > 0) Thread.Sleep(2000);
                    lock (applyLock)
                    {
                        try { found = LedDevice.Discover(); error = null; }
                        catch (Exception ex) { error = ex.Message; continue; }
                        if (applySaved)
                            foreach (var d in found)
                            {
                                DeviceSetting s;
                                if (!d.Controllable || known.Contains(d.Pid) || done.Contains(d.Pid) || !saved.TryGetValue(d.Pid, out s)) continue;
                                try { d.Apply(s); done.Add(d.Pid); } catch (Exception) { }
                            }
                    }
                    if (!applySaved || saved.Keys.All(k => done.Contains(k) || known.Contains(k))) break;
                }
                ui.Post(__ =>
                {
                    Discovering = false;
                    Devices = found;
                    foreach (var d in Lit) SettingFor(d);
                    Raise(DevicesChanged);
                    if (error != null) Say(L.F("scan.err", error), Tone.Error);
                    if (rediscover) { rediscover = false; Discover(true); }
                }, null);
            });
        }

        public DeviceSetting SettingFor(LedDevice d)
        {
            DeviceSetting s;
            if (!Settings_.TryGetValue(d.Pid, out s)) Settings_[d.Pid] = s = new DeviceSetting();
            return s;
        }

        /// <summary>Current settings of every known device, plugged in or not.</summary>
        public Dictionary<ushort, DeviceSetting> Snapshot()
        {
            var snap = new Dictionary<ushort, DeviceSetting>();
            foreach (var d in Lit) snap[d.Pid] = SettingFor(d).Clone();
            foreach (var kv in Settings_) if (!snap.ContainsKey(kv.Key)) snap[kv.Key] = kv.Value.Clone();
            return snap;
        }

        // ---------------------------------------------------------------- applying (debounced, off the UI thread)

        /// <summary>A control in the window changed one device's setting.</summary>
        public void Changed(LedDevice d)
        {
            if (ActivePreset != null) { ActivePreset = null; Raise(PresetsChanged); }
            dirty.Add(d);
            debounce.Change(120, Timeout.Infinite);
        }

        public void Flush()
        {
            debounce.Change(Timeout.Infinite, Timeout.Infinite);
            if (dirty.Count == 0) return;
            var jobs = dirty.Select(d => Tuple.Create(d, SettingFor(d).Clone())).ToList();
            dirty.Clear();
            try { Settings.Save(Settings_); } catch (Exception ex) { Say(L.F("saveErr", ex.Message), Tone.Error); }
            Interlocked.Increment(ref inFlight);
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try { lock (applyLock)
                {
                    var failed = new List<string>();
                    foreach (var j in jobs)
                    {
                        try { j.Item1.Apply(j.Item2); }
                        catch (Exception) { failed.Add(j.Item1.Name); }
                    }
                    if (failed.Count > 0) ui.Post(__ => Say(L.F("applyFail", string.Join(", ", failed)), Tone.Error), null);
                } }
                finally { Interlocked.Decrement(ref inFlight); }
            });
        }

        /// <summary>Waits for pending writes (on exit).</summary>
        public void Drain()
        {
            Flush();
            for (int i = 0; i < 100 && Thread.VolatileRead(ref inFlight) > 0; i++) Thread.Sleep(30);
        }
        int inFlight;

        /// <summary>Re-sends every device's lighting (e.g. after G HUB was closed).</summary>
        public void ReapplyAll() { foreach (var d in Lit) dirty.Add(d); Flush(); }

        // ---------------------------------------------------------------- presets

        /// <summary>Applies a preset to the plugged-in devices; returns how many it covered.</summary>
        public int ApplyPreset(Preset p, bool remember = true)
        {
            int n = 0;
            foreach (var d in Lit)
            {
                var s = p.For(d);
                if (s == null) continue;
                Settings_[d.Pid] = s; dirty.Add(d); n++;
            }
            ActivePreset = remember && n > 0 ? p.Name : null;
            Flush();
            Raise(SettingsReplaced); Raise(PresetsChanged);
            return n;
        }

        public string ApplyPresetMessage(Preset p, out Tone tone)
        {
            int n = ApplyPreset(p);
            tone = n == 0 ? Tone.Warn : Tone.Ok;
            return n == 0 ? L.F("p.none", p.Name) : L.F("p.applied", p.Name);
        }

        public Preset FindUser(string name) { return User.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)); }

        /// <summary>Saves the current lighting under a name (replacing a preset with that name). Returns true if it replaced one.</summary>
        public bool SavePreset(string name)
        {
            var snap = Snapshot();
            var existing = FindUser(name);
            var preset = new Preset { Name = existing != null ? existing.Name : name, Saved = snap, Preview = Presets.PreviewOf(snap) };
            if (existing != null) User[User.IndexOf(existing)] = preset; else User.Add(preset);
            ActivePreset = preset.Name;
            SaveUser(); Raise(PresetsChanged);
            return existing != null;
        }

        public bool RenamePreset(Preset p, string name)
        {
            if (User.Any(x => x != p && string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))) return false;
            if (ActivePreset == p.Name) ActivePreset = name;
            p.Name = name;
            SaveUser(); Raise(PresetsChanged);
            return true;
        }

        public void DeletePreset(Preset p)
        {
            User.Remove(p);
            if (ActivePreset == p.Name) ActivePreset = null;
            SaveUser(); Raise(PresetsChanged);
        }

        void SaveUser()
        {
            try { Presets.SaveUser(User); } catch (Exception ex) { Say(L.F("p.saveErr", ex.Message), Tone.Error); }
        }

        // ---------------------------------------------------------------- on / off

        public bool IsOff
        {
            get
            {
                var lit = Lit.ToList();
                return lit.Count > 0 && lit.All(d => d.Zones.All(z => SettingFor(d).Zone(z.Index).Effect == Fx.Off));
            }
        }

        /// <summary>Turns every light off, remembering the current look so it can come back.</summary>
        public void TurnOff()
        {
            if (IsOff) return;
            try { Directory.CreateDirectory(Settings.Dir); File.WriteAllText(LastOnFile, "; " + (ActivePreset ?? "") + "\r\n" + Settings.Serialize(Snapshot())); } catch (Exception) { }
            ApplyPreset(BuiltIns.Last(), false);
        }

        /// <summary>Brings back the look from before TurnOff (or the first built-in look).</summary>
        public void TurnOn()
        {
            Dictionary<ushort, DeviceSetting> last = null; string name = null;
            try
            {
                if (File.Exists(LastOnFile))
                {
                    var lines = File.ReadAllLines(LastOnFile);
                    if (lines.Length > 0 && lines[0].StartsWith("; ")) name = lines[0].Substring(2).Trim();
                    last = Settings.Parse(lines);
                }
            }
            catch (Exception) { }
            bool usable = last != null && Lit.Any(d => last.ContainsKey(d.Pid) && last[d.Pid].Zones.Values.Any(z => z.Effect != Fx.Off));
            if (!usable) { ApplyPreset(BuiltIns[0], false); return; }
            ApplyPreset(new Preset { Name = name ?? "", Saved = last }, false);
            if (!string.IsNullOrEmpty(name) && (FindUser(name) != null || BuiltIns.Any(b => b.Name == name))) { ActivePreset = name; Raise(PresetsChanged); }
        }
    }
}
