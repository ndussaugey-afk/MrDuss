// Slicers installés sur le PC : détection, slicer conseillé pour chaque machine, dernier choix mémorisé.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace Mesh3D
{
    public sealed class SlicerApp
    {
        public string Name, Exe, Brand;
        public bool FullSpectrum;     // lit des mélanges de bobines (Full Spectrum, Mixed Filament)
        public string MixFormat = ""; // « definitions » : mixed_filament_definitions (Snapmaker Orca, Flash Studio) ; « slots » : filament_is_mixed… (Anycubic Slicer Next)
        public string Conf;           // réglages du slicer sous %APPDATA% (projets récents)
        public bool ReadsPaint;       // lit les 3MF peints de la famille Orca / Bambu
        public int MaxFilaments;      // filaments au plus dans un projet, mélanges compris (0 = pas de limite connue)
        public override string ToString() { return Name; }
    }

    public static class Slicers
    {
        // nom affiché, marque, format des mélanges, lit les 3MF peints, exe sous Program Files, nom dans « Programmes installés », réglages sous %APPDATA%
        // format « ? » : cherché dans le programme installé (OrcaSlicer 2.5 et suivants ont les « Mixed Filament », pas les plus anciens)
        static readonly object[][] Known = {
            new object[] { "Snapmaker Orca (Full Spectrum)", "snapmaker", "definitions", true, @"Snapmaker_Orca\snapmaker-orca.exe", @"^Snapmaker[_ ]?Orca", @"Snapmaker_Orca\Snapmaker_Orca.conf" },
            new object[] { "OrcaSlicer", "orca", "?", true, @"OrcaSlicer\orca-slicer.exe", @"^OrcaSlicer", @"OrcaSlicer\OrcaSlicer.conf" },
            new object[] { "Anycubic Slicer Next", "anycubic", "slots", true, @"AnycubicSlicerNext\AnycubicSlicerNext.exe", @"^Anycubic ?Slicer", @"AnycubicSlicerNext\AnycubicSlicerNext.conf" },
            new object[] { "Flash Studio (Flashforge)", "flashforge", "definitions", true, @"Flashforge\Flash Studio Desktop\flash studio.exe", @"^Flash ?Studio", @"Orca-Flashforge\Orca-Flashforge.conf" },
            new object[] { "Orca-Flashforge", "flashforge", "?", true, @"Orca-Flashforge\orca-flashforge.exe", @"^Orca[- ]?Flashforge", @"Orca-Flashforge\Orca-Flashforge.conf" },
            new object[] { "FlashPrint 5", "flashforge", "", false, @"FlashForge\FlashPrint 5\FlashPrint.exe", @"^FlashPrint" },
            new object[] { "Creality Print", "creality", "?", true, @"Creality\Creality Print 6.0\CrealityPrint.exe", @"^Creality ?Print", @"Creality\Creality Print\6.0\CrealityPrint.conf" },
            new object[] { "Bambu Studio", "bambu", "?", true, @"Bambu Studio\bambu-studio.exe", @"^Bambu ?Studio" },
            new object[] { "ElegooSlicer", "elegoo", "?", true, @"ElegooSlicer\elegoo-slicer.exe", @"^Elegoo ?Slicer" },
            new object[] { "PrusaSlicer", "prusa", "", false, @"Prusa3D\PrusaSlicer\prusa-slicer.exe", @"^PrusaSlicer" },
        };

        static List<SlicerApp> _cache;

        /// <summary>Slicers installés (dans l'ordre de la liste connue).</summary>
        public static List<SlicerApp> Installed()
        {
            if (_cache != null) return _cache;
            var reg = UninstallEntries();
            var list = new List<SlicerApp>();
            foreach (var k in Known)
            {
                string exe = null;
                foreach (var pf in new[] { Environment.GetEnvironmentVariable("ProgramFiles"), Environment.GetEnvironmentVariable("ProgramFiles(x86)"),
                                           Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs") })
                {
                    if (string.IsNullOrEmpty(pf)) continue;
                    string p = Path.Combine(pf, (string)k[4]);
                    if (File.Exists(p)) { exe = p; break; }
                }
                if (exe == null)
                    foreach (var e in reg)
                    {
                        if (!Regex.IsMatch(e[0], (string)k[5], RegexOptions.IgnoreCase)) continue;
                        string icon = (e[1] ?? "").Trim().Trim('"');
                        int comma = icon.LastIndexOf(','); if (comma > 2 && !icon.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) icon = icon.Substring(0, comma).Trim('"');
                        if (icon.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(icon) && !Path.GetFileName(icon).StartsWith("unins", StringComparison.OrdinalIgnoreCase)) { exe = icon; break; }
                        if (!string.IsNullOrEmpty(e[2]))
                        {
                            string p = Path.Combine(e[2], Path.GetFileName((string)k[4]));
                            if (File.Exists(p)) { exe = p; break; }
                        }
                    }
                if (exe != null && !list.Any(x => string.Equals(x.Exe, exe, StringComparison.OrdinalIgnoreCase)))
                {
                    string fmt = (string)k[2];
                    if (fmt == "?") fmt = DetectMixFormat(exe);
                    list.Add(new SlicerApp
                    {
                        Name = (string)k[0], Brand = (string)k[1], MixFormat = fmt, FullSpectrum = fmt.Length > 0, ReadsPaint = (bool)k[3], Exe = exe,
                        Conf = k.Length > 6 ? (string)k[6] : null,
                        // « Mixed Filament » : on ne peint qu'avec 32 filaments (OrcaSlicer) ; Flash Studio : 32 filaments, mélanges compris
                        MaxFilaments = fmt == "slots" || (fmt.Length > 0 && (string)k[1] == "flashforge") ? 32 : 0
                    });
                }
            }
            _cache = list;
            return list;
        }

        /// <summary>
        /// Format des mélanges d'un slicer de la famille Orca, cherché dans son programme (exe + 2 plus grosses DLL) :
        /// « definitions » (fork Full Spectrum), « slots » (Mixed Filament d'OrcaSlicer 2.5) ou "" ; résultat gardé tant que le programme ne change pas.
        /// </summary>
        static string DetectMixFormat(string exe)
        {
            string cachePath = Path.Combine(ColorAdvisor.ConfigDir, "slicers-melanges.json");
            Dictionary<string, object> cache = null;
            try { if (File.Exists(cachePath)) cache = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(cachePath, Encoding.UTF8)) as Dictionary<string, object>; }
            catch { }
            if (cache == null) cache = new Dictionary<string, object>();
            string dir = Path.GetDirectoryName(exe);
            List<FileInfo> files;
            try
            {
                files = new DirectoryInfo(dir).GetFiles("*.dll").OrderByDescending(f => f.Length).Take(2).ToList();
                files.Insert(0, new FileInfo(exe));
            }
            catch { return ""; }
            string key = string.Join("|", files.Select(f => f.FullName.ToLowerInvariant() + ":" + f.Length + ":" + f.LastWriteTimeUtc.Ticks));
            object o;
            if (cache.TryGetValue(key, out o) && o is string) return (string)o;
            bool defs = false, slots = false;
            foreach (var f in files)
            {
                try
                {
                    using (var fs = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    {
                        var buf = new byte[1 << 20]; int carry = 0, n;
                        while (!defs && (n = fs.Read(buf, carry, buf.Length - carry)) > 0)
                        {
                            int len = carry + n;
                            string s = Encoding.ASCII.GetString(buf, 0, len);
                            if (s.Contains("mixed_filament_definitions")) defs = true;
                            if (!slots && s.Contains("filament_is_mixed")) slots = true;
                            carry = Math.Min(64, len);   // chevauchement : un mot à cheval sur deux morceaux
                            Array.Copy(buf, len - carry, buf, 0, carry);
                        }
                    }
                }
                catch { }
                if (defs) break;
            }
            string fmt = defs ? "definitions" : slots ? "slots" : "";
            try
            {
                foreach (var old in cache.Keys.Where(x => x.StartsWith(files[0].FullName.ToLowerInvariant() + ":")).ToList()) cache.Remove(old);
                cache[key] = fmt;
                Directory.CreateDirectory(ColorAdvisor.ConfigDir);
                File.WriteAllText(cachePath, new JavaScriptSerializer().Serialize(cache), new UTF8Encoding(false));
            }
            catch { }
            return fmt;
        }

        /// <summary>Nom du slicer de la marque (même s'il n'est pas installé), pour le signaler.</summary>
        public static string BrandSlicerName(string brand)
        {
            switch (brand)
            {
                case "anycubic": return "Anycubic Slicer Next";
                case "flashforge": return "Flash Studio (Flashforge)";
                case "creality": return "Creality Print";
                case "bambu": return "Bambu Studio";
                case "elegoo": return "ElegooSlicer";
                case "snapmaker": return "Snapmaker Orca (Full Spectrum)";
                default: return null;
            }
        }

        static List<string[]> UninstallEntries()
        {
            var res = new List<string[]>();
            var roots = new[] {
                Tuple.Create(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"),
                Tuple.Create(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
                Tuple.Create(Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall") };
            foreach (var r in roots)
                try
                {
                    using (var k = r.Item1.OpenSubKey(r.Item2))
                        if (k != null)
                            foreach (var n in k.GetSubKeyNames())
                                try
                                {
                                    using (var s = k.OpenSubKey(n))
                                    {
                                        string dn = s == null ? null : s.GetValue("DisplayName") as string;
                                        if (string.IsNullOrEmpty(dn)) continue;
                                        res.Add(new[] { dn, s.GetValue("DisplayIcon") as string, s.GetValue("InstallLocation") as string });
                                    }
                                }
                                catch { }
                }
                catch { }
            return res;
        }

        /// <summary>Marque d'une imprimante d'après le nom de la machine.</summary>
        public static string BrandOf(string machine)
        {
            string m = (machine ?? "").ToLowerInvariant();
            if (Regex.IsMatch(m, @"snapmaker|\bu1\b|\bj1\b|\ba350|\ba250|artisan")) return "snapmaker";
            if (Regex.IsMatch(m, @"anycubic|kobra")) return "anycubic";
            if (Regex.IsMatch(m, @"flash ?forge|creator|adventurer|\bad5")) return "flashforge";
            if (Regex.IsMatch(m, @"creality|\bk1\b|\bk2\b|ender|hi combo")) return "creality";
            if (Regex.IsMatch(m, @"bambu|\ba1\b|\bp1[ps]\b|\bx1\b|\bh2d\b")) return "bambu";
            if (Regex.IsMatch(m, @"elegoo|centauri|neptune")) return "elegoo";
            if (Regex.IsMatch(m, @"prusa|\bmk4\b|\bxl\b|core one")) return "prusa";
            return "";
        }

        /// <summary>Slicer conseillé : celui de la marque de l'imprimante, sinon Snapmaker Orca (mélanges) ou OrcaSlicer.</summary>
        public static SlicerApp Recommended(string machine, bool mixed)
        {
            var list = Installed();
            if (list.Count == 0) return null;
            string brand = BrandOf(machine);
            // mélanges : le slicer de la marque s'il les lit (Anycubic Slicer Next, Flash Studio), sinon Snapmaker Orca (il connaît aussi les autres imprimantes)
            if (mixed)
            {
                var fs = list.FirstOrDefault(s => s.Brand == brand && s.FullSpectrum) ?? list.FirstOrDefault(s => s.Brand == "snapmaker" && s.FullSpectrum) ?? list.FirstOrDefault(s => s.FullSpectrum);
                if (fs != null) return fs;
            }
            var own = list.FirstOrDefault(s => s.Brand == brand && s.ReadsPaint) ?? list.FirstOrDefault(s => s.Brand == brand);
            if (own != null) return own;
            // pas le slicer de la marque : OrcaSlicer connaît la plupart des imprimantes (Creality K2, Bambu, Elegoo…)
            return list.FirstOrDefault(s => s.Brand == "orca") ?? list.FirstOrDefault(s => s.FullSpectrum) ?? list[0];
        }

        /// <summary>
        /// Slicer proposé par défaut pour imprimer : Snapmaker Orca pour toutes les imprimantes (choix de l'utilisateur, 16/12/2026 :
        /// toute la gamme Full Spectrum et les pastilles partout, toutes ses imprimantes y sont), sinon le slicer conseillé.
        /// </summary>
        public static SlicerApp Default(string machine, bool mixed)
        {
            return SnapmakerOrca() ?? Recommended(machine, mixed);
        }

        /// <summary>Snapmaker Orca (mélanges Full Spectrum pour toutes les imprimantes), s'il est installé.</summary>
        public static SlicerApp SnapmakerOrca()
        {
            return Installed().FirstOrDefault(s => s.Brand == "snapmaker" && s.FullSpectrum);
        }

        // ------------------------------------------------------------------ dernier choix (par machine)
        static string FilePath { get { return Path.Combine(ColorAdvisor.ConfigDir, "slicers.json"); } }

        static Dictionary<string, object> ReadChoices()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var d = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(FilePath, Encoding.UTF8)) as Dictionary<string, object>;
                    if (d != null) return d;
                }
            }
            catch { }
            return new Dictionary<string, object>();
        }

        /// <summary>Dernier slicer choisi pour cette machine (ou en général), s'il est toujours installé.</summary>
        public static SlicerApp LastChoice(string machine)
        {
            var d = ReadChoices();
            object o; string name = null;
            if (!string.IsNullOrEmpty(machine) && d.TryGetValue("machines", out o) && o is Dictionary<string, object>)
            {
                object v; if (((Dictionary<string, object>)o).TryGetValue(machine, out v)) name = v as string;
            }
            if (name == null && string.IsNullOrEmpty(machine) && d.TryGetValue("dernier", out o)) name = o as string;
            return name == null ? null : Installed().FirstOrDefault(s => s.Name == name);
        }

        public static void Remember(string machine, SlicerApp s)
        {
            try
            {
                var d = ReadChoices();
                d["dernier"] = s.Name;
                if (!string.IsNullOrEmpty(machine))
                {
                    object o;
                    var m = d.TryGetValue("machines", out o) && o is Dictionary<string, object> ? (Dictionary<string, object>)o : new Dictionary<string, object>();
                    m[machine] = s.Name;
                    d["machines"] = m;
                }
                Directory.CreateDirectory(ColorAdvisor.ConfigDir);
                File.WriteAllText(FilePath, new JavaScriptSerializer().Serialize(d), new UTF8Encoding(false));
            }
            catch { }
        }
    }
}
