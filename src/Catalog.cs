// The list of devices G HUB knows, by USB / wireless product id.
// Read from G HUB's own catalogue when G HUB is installed (its readable JSON files only),
// otherwise from the snapshot embedded at build time (catalog.tsv, made by tools/gen_catalog.py).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace LogiLight
{
    class CatalogEntry
    {
        public string Model, Name, Type, Lighting;
    }

    static class Catalog
    {
        static Dictionary<ushort, CatalogEntry> cache;
        public static string Source { get; private set; }

        /// <summary>Lightspeed, Unifying and Bolt receivers: wireless devices sit behind them at indexes 1-6.</summary>
        public static readonly HashSet<ushort> Receivers = new HashSet<ushort> {
            0xC52B, 0xC532, 0xC539, 0xC53A, 0xC53D, 0xC53F, 0xC541, 0xC545, 0xC547, 0xC548, 0xC54D };

        public static CatalogEntry Find(ushort pid)
        {
            if (cache == null) cache = Load();
            CatalogEntry e; return cache.TryGetValue(pid, out e) ? e : null;
        }

        static Dictionary<ushort, CatalogEntry> Load()
        {
            var map = new Dictionary<ushort, CatalogEntry>();
            try { LoadFromGHub(map); } catch (Exception) { }
            int fromGHub = map.Count;
            LoadEmbedded(map); // fills ids missing from G HUB's readable files
            Source = fromGHub > 0 ? L.F("cat.installed", fromGHub) : L.F("cat.embedded", map.Count);
            return map;
        }

        static void LoadFromGHub(Dictionary<ushort, CatalogEntry> map)
        {
            string depots = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "LGHUB", "depots");
            if (!Directory.Exists(depots)) return;
            var idRx = new Regex("046d_([0-9a-f]{4})", RegexOptions.IgnoreCase);
            foreach (var depot in Directory.GetDirectories(depots))
            {
                string dir = Path.Combine(depot, @"core\data\devices");
                if (!Directory.Exists(dir)) continue;
                foreach (var file in Directory.GetFiles(dir, "*.json"))
                {
                    string text = File.ReadAllText(file);
                    if (!text.TrimStart('﻿', ' ', '\r', '\n').StartsWith("{")) continue; // encrypted container: skipped
                    var root = Json.Parse(text) as IDictionary;
                    var devices = root == null ? null : root["devices"] as IEnumerable;
                    if (devices == null) continue;
                    foreach (IDictionary d in devices)
                    {
                        var e = new CatalogEntry { Model = Str(d, "modelId"), Name = Str(d, "displayName") ?? Str(d, "modelId"), Type = Str(d, "type") ?? "" };
                        var caps = d["capabilities"] as IDictionary;
                        var light = caps == null ? null : caps["lightingSupport"] as IDictionary;
                        e.Lighting = light == null ? "" : Str(light, "deviceCategory") ?? "";
                        foreach (IDictionary mode in (d["modes"] as IEnumerable) ?? new object[0])
                            foreach (IDictionary itf in (mode["interfaces"] as IEnumerable) ?? new object[0])
                            {
                                var m = idRx.Match(Str(itf, "id") ?? "");
                                ushort pid;
                                if (m.Success && ushort.TryParse(m.Groups[1].Value, NumberStyles.HexNumber, null, out pid) && !map.ContainsKey(pid))
                                    map[pid] = e;
                            }
                    }
                }
            }
        }

        static void LoadEmbedded(Dictionary<ushort, CatalogEntry> map)
        {
            using (var s = typeof(Catalog).Assembly.GetManifestResourceStream("catalog.tsv"))
            {
                if (s == null) return;
                using (var r = new StreamReader(s))
                {
                    string line;
                    while ((line = r.ReadLine()) != null)
                    {
                        var f = line.Split('\t');
                        ushort pid;
                        if (f.Length < 5 || !ushort.TryParse(f[0], NumberStyles.HexNumber, null, out pid) || map.ContainsKey(pid)) continue;
                        map[pid] = new CatalogEntry { Model = f[1], Name = f[2], Type = f[3], Lighting = f[4] };
                    }
                }
            }
        }

        static string Str(IDictionary d, string key) { return d.Contains(key) ? d[key] as string : null; }
    }
}
