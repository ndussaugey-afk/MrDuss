// Imprimantes dans les slicers : chaque imprimante de Mr Duss doit exister dans chaque slicer installé.
// Une imprimante absente d'un slicer y est ajoutée comme imprimante « utilisateur » (imprimante, process 0,20 mm, filament),
// faite d'après le profil d'origine de cette imprimante dans un autre slicer (Snapmaker Orca, Anycubic Slicer Next, Flash Studio).
// On n'ajoute que des fichiers : les imprimantes déjà là (système ou utilisateur) ne sont jamais modifiées.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Mesh3D
{
    public static class PrinterPresets
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Une imprimante (modèle) dans un slicer : déjà là, ou à ajouter d'après le profil d'un autre slicer.</summary>
        public sealed class Item
        {
            public SlicerApp Slicer;
            public Machine Machine;          // première machine de Mr Duss de ce modèle
            public List<string> Machines = new List<string>();   // toutes les machines de ce modèle (U1 #1, U1 #2…)
            public string Have;              // imprimante du slicer qui convient déjà (null = absente)
            public bool HaveIsUser;          // … ajoutée par l'utilisateur (pas un profil d'origine du slicer)
            public SlicerApp Source;         // slicer dont on reprend le profil d'origine (si absente)
            public string SourcePrinter;     // nom du profil d'origine repris
            public string NewName;           // nom de l'imprimante ajoutée
            public string Warning;           // ex. G-code d'une autre imprimante dans un profil utilisateur
            public bool ToAdd { get { return NewName != null && Source != null; } }
        }

        // ------------------------------------------------------------------ où sont les réglages utilisateur d'un slicer
        /// <summary>Dossier des réglages utilisateur : %APPDATA%\…\user\&lt;dossier actif&gt; (preset_folder, sinon celui qui a des réglages, sinon « default »).</summary>
        public static string UserDir(SlicerApp s)
        {
            if (s == null || string.IsNullOrEmpty(s.Conf)) return null;
            string conf = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), s.Conf);
            string root = Path.Combine(Path.GetDirectoryName(conf), "user");
            string folder = null;
            try
            {
                if (File.Exists(conf))
                {
                    var txt = File.ReadAllText(conf, Encoding.UTF8);
                    var m = Regex.Match(txt, "\"preset_folder\"\\s*:\\s*\"([^\"]*)\"");
                    if (m.Success && m.Groups[1].Value.Length > 0) folder = m.Groups[1].Value;
                }
            }
            catch { }
            if (folder == null && Directory.Exists(root))
            {
                DateTime best = DateTime.MinValue;
                foreach (var d in Directory.GetDirectories(root))
                {
                    var files = new DirectoryInfo(d).GetFiles("*.json", SearchOption.AllDirectories);
                    if (files.Length == 0) continue;
                    var t = files.Max(f => f.LastWriteTimeUtc);
                    if (t > best) { best = t; folder = Path.GetFileName(d); }
                }
            }
            return Path.Combine(root, folder ?? "default");
        }

        /// <summary>Imprimantes utilisateur d'un slicer : nom → fichier.</summary>
        static Dictionary<string, string> UserPrinters(SlicerApp s)
        {
            var res = new Dictionary<string, string>();
            string dir = UserDir(s);
            if (dir == null || !Directory.Exists(Path.Combine(dir, "machine"))) return res;
            foreach (var f in Directory.GetFiles(Path.Combine(dir, "machine"), "*.json", SearchOption.AllDirectories))
                res[Path.GetFileNameWithoutExtension(f)] = f;
            return res;
        }

        /// <summary>Profils d'origine d'imprimantes fournis avec le slicer (listes des fabricants, ou images des modèles pour OrcaSlicer 2.5).</summary>
        static List<string> SystemPrinters(SlicerApp s)
        {
            var res = new List<string>();
            if (s == null || string.IsNullOrEmpty(s.Exe)) return res;
            string prof = Path.Combine(Path.GetDirectoryName(s.Exe), @"resources\profiles");
            if (!Directory.Exists(prof)) return res;
            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            foreach (var vf in Directory.GetFiles(prof, "*.json"))
            {
                try
                {
                    var v = js.DeserializeObject(File.ReadAllText(vf, Encoding.UTF8)) as Dictionary<string, object>;
                    object o;
                    if (v != null && v.TryGetValue("machine_list", out o) && o is object[])
                        foreach (var e in ((object[])o).OfType<Dictionary<string, object>>())
                        {
                            object n; if (e.TryGetValue("name", out n) && n is string && ((string)n).ToLowerInvariant().Contains("nozzle")) res.Add((string)n);
                        }
                }
                catch { }
            }
            // profils compilés (OrcaSlicer 2.5 : Fabricant.opc) : les modèles se lisent dans les images « Modèle_cover.png »
            foreach (var opc in Directory.GetFiles(prof, "*.opc"))
            {
                string vdir = Path.Combine(prof, Path.GetFileNameWithoutExtension(opc));
                if (!Directory.Exists(vdir)) continue;
                foreach (var png in Directory.GetFiles(vdir, "*_cover.png"))
                    res.Add(Path.GetFileNameWithoutExtension(png).Replace("_cover", ""));
            }
            return res;
        }

        // ------------------------------------------------------------------ état : quelles imprimantes manquent où
        /// <summary>Pour chaque slicer de la famille Orca installé et chaque modèle d'imprimante de Mr Duss : déjà là, ou à ajouter.</summary>
        public static List<Item> Check(List<Machine> machines)
        {
            var res = new List<Item>();
            var slicers = Slicers.Installed().Where(s => s.ReadsPaint && !string.IsNullOrEmpty(s.Conf) && File.Exists(s.Exe)).ToList();
            // un modèle = une imprimante (« Snapmaker U1 #1 » et « #2 » : la même)
            var models = new List<Item>();
            foreach (var m in machines)
            {
                var same = models.FirstOrDefault(x => ColorExport.SamePrinter(x.Machine.Name, m.Name));
                if (same != null) { same.Machines.Add(m.Name); continue; }
                var it = new Item { Machine = m }; it.Machines.Add(m.Name); models.Add(it);
            }
            foreach (var s in slicers)
            {
                var sys = SystemPrinters(s);
                var usr = UserPrinters(s);
                foreach (var md in models)
                {
                    var it = new Item { Slicer = s, Machine = md.Machine, Machines = md.Machines };
                    it.Have = sys.FirstOrDefault(n => ColorExport.SamePrinter(md.Machine.Name, n));
                    if (it.Have == null)
                    {
                        // déjà ajoutée par Mr Duss : c'est elle qui compte ; sinon la 1re imprimante utilisateur de ce modèle
                        string mine = PresetName(md.Machine);
                        var u = usr.ContainsKey(mine) ? mine :
                                usr.Keys.FirstOrDefault(n => ColorExport.SamePrinter(md.Machine.Name, Regex.Replace(n, @"\s*-\s*Copie.*$|\s*\(Mr Duss\)|\s*\(perso\)", "")));
                        if (u != null)
                        {
                            it.Have = u; it.HaveIsUser = true;
                            if (u != mine) it.Warning = UserPresetProblem(usr[u], md.Machine.Name, s);
                        }
                    }
                    // absente, ou ajoutée par l'utilisateur avec un défaut (G-code d'une autre imprimante…) : on en ajoute une correcte à côté
                    if (it.Have == null || it.Warning != null)
                    {
                        it.NewName = PresetName(md.Machine);
                        if (usr.ContainsKey(it.NewName)) { it.NewName = null; res.Add(it); continue; }
                        string sp;
                        it.Source = FindSource(s, md.Machine, out sp);
                        it.SourcePrinter = sp;
                    }
                    res.Add(it);
                }
            }
            return res;
        }

        /// <summary>
        /// Défaut d'une imprimante utilisateur : G-code de démarrage d'une autre imprimante (« machine: P1S » dans une Kobra…),
        /// ou zones interdites du plateau à la manière d'Anycubic, que ce slicer lit comme tout le plateau interdit.
        /// </summary>
        static string UserPresetProblem(string file, string machine, SlicerApp s)
        {
            try
            {
                var d = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(File.ReadAllText(file, Encoding.UTF8)) as Dictionary<string, object>;
                if (d == null) return null;
                object o;
                if (d.TryGetValue("machine_start_gcode", out o) && o is string)
                {
                    string other = ColorExport.ForeignMachineGcode((string)o, machine);
                    if (other != null) return "son G-code de démarrage est celui d'une autre imprimante (« machine: " + other + " », Bambu Lab) : à ne pas utiliser pour imprimer";
                }
                if (s.Brand != "anycubic" && d.TryGetValue("bed_exclude_area", out o) && ColorExport.SplitExcludeArea(o))
                    return "ses zones interdites du plateau sont écrites à la manière d'Anycubic : " + s.Name + " y voit tout le plateau interdit (« too close to exclusion area »)";
                return null;
            }
            catch { return null; }
        }

        static string PresetName(Machine m)
        {
            string n = Regex.Replace(m.Name, @"\s*#\d+", "").Trim();
            return n + " 0.4 nozzle (Mr Duss)";
        }

        /// <summary>Slicer qui a le profil d'origine de l'imprimante (celui de la marque d'abord, puis Snapmaker Orca, puis les autres).</summary>
        static SlicerApp FindSource(SlicerApp target, Machine m, out string printer)
        {
            printer = null;
            var order = new List<SlicerApp>();
            var own = Slicers.Recommended(m.Name, true); if (own != null) order.Add(own);
            var so = Slicers.SnapmakerOrca(); if (so != null) order.Add(so);
            order.AddRange(Slicers.Installed().Where(x => x.ReadsPaint));
            foreach (var s in order.Distinct())
            {
                if (s == target) continue;
                Dictionary<string, object> mach, proc, fil; string mn, pn, fn;
                if (Flat(s, m, out mn, out mach, out pn, out proc, out fn, out fil)) { printer = mn; return s; }
            }
            return null;
        }

        /// <summary>Profils d'origine « aplatis » (héritages résolus) de l'imprimante dans un slicer : imprimante (buse 0,4), process et filament par défaut.</summary>
        static bool Flat(SlicerApp s, Machine m, out string mname, out Dictionary<string, object> mach, out string pname, out Dictionary<string, object> proc,
                         out string fname, out Dictionary<string, object> fil)
        {
            mname = pname = fname = null; mach = proc = fil = null;
            if (s == null || string.IsNullOrEmpty(s.Exe)) return false;
            string prof = Path.Combine(Path.GetDirectoryName(s.Exe), @"resources\profiles");
            if (!Directory.Exists(prof)) return false;
            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            string brand = Slicers.BrandOf(m.Name);
            foreach (var vendorFile in Directory.GetFiles(prof, "*.json"))
            {
                string vendor = Path.GetFileNameWithoutExtension(vendorFile);
                if (brand.Length > 0 && Slicers.BrandOf(vendor) != brand) continue;
                string root = Path.Combine(prof, vendor);
                Dictionary<string, object> v;
                try { v = js.DeserializeObject(File.ReadAllText(vendorFile, Encoding.UTF8)) as Dictionary<string, object>; } catch { continue; }
                if (v == null || !Directory.Exists(root)) continue;
                Func<string, Dictionary<string, string>> listOf = key =>
                {
                    var res = new Dictionary<string, string>();
                    object o;
                    if (v.TryGetValue(key, out o) && o is object[])
                        foreach (var e in ((object[])o).OfType<Dictionary<string, object>>())
                        {
                            object n, sp;
                            if (e.TryGetValue("name", out n) && e.TryGetValue("sub_path", out sp) && n is string && sp is string) res[(string)n] = (string)sp;
                        }
                    return res;
                };
                var machines = listOf("machine_list");
                string mn = machines.Keys.Where(k => ColorExport.SamePrinter(m.Name, k) && k.ToLowerInvariant().Contains("nozzle"))
                                         .OrderBy(k => Regex.IsMatch(k, @"\b0\.4\b") ? 0 : 1).FirstOrDefault();
                if (mn == null) continue;
                var ma = ColorExport.FlattenProfile(root, machines, mn, js);
                if (ma == null) continue;
                object o2;
                string pn = ma.TryGetValue("default_print_profile", out o2) ? o2 as string : null;
                string fn = null;
                if (ma.TryGetValue("default_filament_profile", out o2)) fn = o2 is object[] ? ((object[])o2).OfType<string>().FirstOrDefault() : o2 as string;
                var pr = pn != null ? ColorExport.FlattenProfile(root, listOf("process_list"), pn, js) : null;
                var fi = fn != null ? ColorExport.FlattenProfile(root, listOf("filament_list"), fn, js) : null;
                if (pr == null || fi == null) continue;
                mname = mn; mach = ma; pname = pn; proc = pr; fname = fn; fil = fi;
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ ajout
        /// <summary>
        /// Ajoute l'imprimante au slicer (imprimante + process + filament, réglages utilisateur « de base » sans héritage).
        /// dir = dossier des réglages utilisateur (null = celui du slicer). Renvoie les fichiers écrits ; why dit pourquoi en cas d'échec.
        /// </summary>
        public static List<string> Install(Item it, string dir, out string why)
        {
            why = null;
            var written = new List<string>();
            if (!it.ToAdd) { why = "rien à ajouter"; return written; }
            Dictionary<string, object> mach, proc, fil; string mn, pn, fn;
            if (it.Source == null || !Flat(it.Source, it.Machine, out mn, out mach, out pn, out proc, out fn, out fil))
            { why = "aucun slicer installé n'a le profil d'origine de « " + it.Machine.Name + " »"; return written; }
            dir = dir ?? UserDir(it.Slicer);
            if (dir == null) { why = "dossier des réglages de " + it.Slicer.Name + " introuvable"; return written; }
            string ver = ColorExport.AppVersion(it.Slicer) ?? "2.0.0.0";
            string N = it.NewName;
            double lh; object o;
            string layer = proc.TryGetValue("layer_height", out o) && double.TryParse(Convert.ToString(o, Inv), NumberStyles.Float, Inv, out lh) ? lh.ToString("0.00", Inv) : "0.20";
            string P = layer + "mm Standard @" + N;
            string F = Regex.Replace(fn, @"\s*@.*$", "").Trim();
            if (F.Length == 0) F = "Generic PLA";
            F += " @" + N;

            var mp = Clean(mach);
            mp["name"] = N; mp["from"] = "User"; mp["inherits"] = ""; mp["version"] = ver;
            mp["printer_settings_id"] = N;
            mp["default_print_profile"] = P;
            mp["default_filament_profile"] = new object[] { F };
            ColorExport.AdaptGcode(mp, it.Slicer);

            var pp = Clean(proc);
            pp["name"] = P; pp["from"] = "User"; pp["inherits"] = ""; pp["version"] = ver;
            pp["print_settings_id"] = P;
            pp["compatible_printers"] = new object[] { N }; pp["compatible_printers_condition"] = "";
            ColorExport.AdaptGcode(pp, it.Slicer);

            var fp = Clean(fil);
            fp["name"] = F; fp["from"] = "User"; fp["inherits"] = ""; fp["version"] = ver;
            fp["filament_settings_id"] = new object[] { F };
            fp["compatible_printers"] = new object[] { N }; fp["compatible_printers_condition"] = "";
            fp["compatible_prints"] = new object[0]; fp["compatible_prints_condition"] = "";
            ColorExport.AdaptGcode(fp, it.Slicer);

            string user = Path.GetFileName(dir);
            try
            {
                written.Add(WritePreset(dir, "machine", N, mp, user));
                written.Add(WritePreset(dir, "process", P, pp, user));
                written.Add(WritePreset(dir, "filament", F, fp, user));
            }
            catch (Exception ex) { why = "écriture impossible : " + ex.Message; }
            return written;
        }

        // ------------------------------------------------------------------ réglage d'impression « Full Spectrum » par imprimante
        /// <summary>
        /// Snapmaker Orca range les mélanges Full Spectrum (mixed_filament_definitions) dans le réglage d'impression : en
        /// changeant d'imprimante dans le slicer, ils disparaissent. Pour chaque imprimante de Mr Duss, un réglage d'impression
        /// « 0.10mm Full Spectrum @<imprimante> (Mr Duss) » contient toute la gamme de SES bobines ; le choisir après un
        /// changement d'imprimante la fait revenir. Réécrit à chaque appel (bobines changées). Renvoie les lignes du compte rendu.
        /// </summary>
        public static List<string> InstallFullSpectrum(List<Machine> machines, string dir)
        {
            var log = new List<string>();
            var s = Slicers.SnapmakerOrca();
            if (s == null) { log.Add("Snapmaker Orca n'est pas installé."); return log; }
            dir = dir ?? UserDir(s);
            if (dir == null) { log.Add("Dossier des réglages de Snapmaker Orca introuvable."); return log; }
            // liste des réglages d'un réglage d'impression : celle du process d'origine de la U1 dans Snapmaker Orca
            Dictionary<string, object> m0, p0, f0; string mn0, pn0, fn0;
            if (!Flat(s, new Machine { Name = "Snapmaker U1" }, out mn0, out m0, out pn0, out p0, out fn0, out f0))
            { log.Add("Réglages d'origine de Snapmaker Orca introuvables."); return log; }
            var keys = new HashSet<string>(Clean(p0).Keys);
            var usr = UserPrinters(s); var sys = SystemPrinters(s);
            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            string ver = ColorExport.AppVersion(s) ?? "2.4.2";
            foreach (var m in machines)
            {
                if (m.Spools.Count < 2) { log.Add("– " + m.Name + " : moins de 2 bobines, pas de mélange"); continue; }
                // imprimantes de ce modèle dans Snapmaker Orca ; « U1 #1 » : seulement celles marquées « #1 »
                string num = Regex.Match(m.Name, @"#\d+").Value;
                Func<string, string> bare = n => Regex.Replace(n, @"\s*-\s*Copie.*$|\s*\((Mr Duss|perso)\)", "");
                var printers = usr.Keys.Concat(sys).Where(n => ColorExport.SamePrinter(m.Name, bare(n))).Distinct().ToList();
                var mine = num.Length > 0 ? printers.Where(n => n.Contains(num)).ToList() : printers.Where(n => !Regex.IsMatch(n, @"#\d")).ToList();
                if (mine.Count == 0) mine = printers;
                if (mine.Count == 0) { log.Add("– " + m.Name + " : pas d'imprimante de ce modèle dans Snapmaker Orca"); continue; }
                // parents d'origine aussi (la ligne de commande compare avec eux)
                foreach (var u in mine.Where(usr.ContainsKey).ToList())
                {
                    try
                    {
                        var d = js.DeserializeObject(File.ReadAllText(usr[u], Encoding.UTF8)) as Dictionary<string, object>;
                        object ih; if (d != null && d.TryGetValue("inherits", out ih) && ih is string && ((string)ih).Length > 0 && !mine.Contains((string)ih)) mine.Add((string)ih);
                    }
                    catch { }
                }
                string why;
                var tpl = ColorExport.FindTemplate(null, m, out why, s);
                if (tpl == null) { log.Add("– " + m.Name + " : " + why); continue; }
                var st = js.DeserializeObject(tpl.SettingsJson) as Dictionary<string, object>;
                if (st == null) { log.Add("– " + m.Name + " : réglages illisibles"); continue; }
                // toute la gamme des bobines utilisables (comme la palette du projet envoyé à Snapmaker Orca)
                var pal = FullSpectrum.Palette(m).Where(r => r.Idx.Length >= 2 && r.Idx.All(i => m.CanUse(i))).ToList();
                var rows = new List<string>();
                foreach (var r in pal) rows.Add(ColorExport.MixRow(r, rows.Count + 1));
                st["mixed_filament_definitions"] = string.Join(";", rows);
                ColorExport.ApplyColorMixingProcess(st, tpl.Printer);
                var pp = new Dictionary<string, object>();
                foreach (var kv in st)
                    if (keys.Contains(kv.Key) || kv.Key.StartsWith("mixed_") || kv.Key.StartsWith("dithering_")) pp[kv.Key] = kv.Value;
                double lh; object o;
                string layer = pp.TryGetValue("layer_height", out o) && double.TryParse(Convert.ToString(o, Inv), NumberStyles.Float, Inv, out lh) ? lh.ToString("0.00", Inv) : "0.10";
                string P = layer + "mm Full Spectrum @" + m.Name + " (Mr Duss)";
                pp["name"] = P; pp["from"] = "User"; pp["inherits"] = ""; pp["version"] = ver;
                pp["print_settings_id"] = P;
                pp["compatible_printers"] = mine.Cast<object>().ToArray(); pp["compatible_printers_condition"] = "";
                try
                {
                    // notre propre réglage : remplacé (bobines changées), jamais celui d'un autre nom
                    string sub = Path.Combine(dir, "process", "base");
                    foreach (var old in Directory.Exists(sub) ? Directory.GetFiles(sub, "*mm Full Spectrum @" + m.Name.Replace("#", "?") + " (Mr Duss).*") : new string[0])
                        if (Path.GetFileNameWithoutExtension(old).EndsWith("@" + m.Name + " (Mr Duss)")) File.Delete(old);
                    WritePreset(dir, "process", P, pp, Path.GetFileName(dir));
                    log.Add("✓ " + m.Name + " : « " + P + " » — " + rows.Count + " mélanges de " + string.Join(", ", m.Spools.Where((x, i) => m.CanUse(i)).Select(x => x.Name)) +
                            " ; pour : " + string.Join(", ", mine));
                }
                catch (Exception ex) { log.Add("– " + m.Name + " : écriture impossible : " + ex.Message); }
            }
            return log;
        }

        static Dictionary<string, object> Clean(Dictionary<string, object> d)
        {
            var res = new Dictionary<string, object>();
            foreach (var kv in d)
                if (Array.IndexOf(ColorExport.ProfileMeta, kv.Key) < 0 && !kv.Key.StartsWith("compatible_")) res[kv.Key] = kv.Value;
            return res;
        }

        static string WritePreset(string dir, string type, string name, Dictionary<string, object> d, string user)
        {
            string sub = Path.Combine(dir, type, "base");
            Directory.CreateDirectory(sub);
            string safe = string.Concat(name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch));
            string json = Path.Combine(sub, safe + ".json");
            if (File.Exists(json)) throw new IOException("« " + safe + ".json » existe déjà (pas remplacé)");
            File.WriteAllText(json, Pretty(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(d)), new UTF8Encoding(false));
            long now = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
            File.WriteAllText(Path.Combine(sub, safe + ".info"),
                "sync_info = \nuser_id = " + (user == "default" ? "" : user) + "\nsetting_id = \nbase_id = \nupdated_time = " + now.ToString(Inv) + "\n", new UTF8Encoding(false));
            return json;
        }

        /// <summary>JSON sur plusieurs lignes (une clé par ligne), comme les réglages écrits par les slicers.</summary>
        static string Pretty(string json)
        {
            var sb = new StringBuilder();
            bool str = false, esc = false; int depth = 0;
            foreach (char c in json)
            {
                if (str)
                {
                    sb.Append(c);
                    if (esc) esc = false; else if (c == '\\') esc = true; else if (c == '"') str = false;
                    continue;
                }
                if (c == '"') { str = true; sb.Append(c); }
                else if (c == '{') { depth++; sb.Append("{\n").Append(' ', depth * 4); }
                else if (c == '}') { depth--; sb.Append('\n').Append(' ', depth * 4).Append('}'); }
                else if (c == ',' && depth == 1) sb.Append(",\n").Append(' ', depth * 4);
                else if (c == ':' && depth == 1) sb.Append(": ");
                else sb.Append(c);
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ rapport
        /// <summary>Texte du bilan : par slicer, les imprimantes présentes, à ajouter, ou impossibles.</summary>
        public static string Report(List<Item> items)
        {
            var sb = new StringBuilder();
            foreach (var g in items.GroupBy(i => i.Slicer.Name))
            {
                sb.AppendLine(g.Key + " :");
                foreach (var it in g)
                {
                    string who = string.Join(", ", it.Machines);
                    if (it.Have != null)
                        sb.AppendLine((it.Warning != null ? "  ! " : "  ✓ ") + who + " — « " + it.Have + " »" + (it.HaveIsUser ? " (imprimante utilisateur)" : "") +
                                      (it.Warning != null ? "\n      " + it.Warning : ""));
                    if (it.ToAdd)
                        sb.AppendLine("  + " + who + " — " + (it.Have != null ? "version correcte à ajouter" : "à ajouter") + " : « " + it.NewName + " », d'après « " + it.SourcePrinter + " » de " + it.Source.Name);
                    else if (it.Have == null)
                        sb.AppendLine("  – " + who + " — absente, et aucun slicer installé n'a son profil d'origine");
                }
            }
            return sb.ToString();
        }
    }
}
