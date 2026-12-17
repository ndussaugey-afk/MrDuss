// Machines et bobines chargées : nombre de bobines et couleur de chaque filament, par imprimante.
// Enregistré dans %APPDATA%\MrDuss\machines.json. Les propositions de couleurs sont recalées
// sur les bobines de la machine choisie : la couleur n° k correspond à la bobine (filament) n° k.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Mesh3D
{
    public sealed class Spool
    {
        public int Rgb;
        public string Name = "";
        public string Type = "PLA";
        /// <summary>Bobine hors service (emplacement en panne, filament absent…) : elle garde son numéro mais aucune proposition ne l'utilise.</summary>
        public bool Off;
        public Spool() { }
        public Spool(int rgb, string name) { Rgb = rgb; Name = name; Type = MachineStore.TypeInName(name) ?? "PLA"; }
        public Spool(int rgb, string name, string type) { Rgb = rgb; Name = name; Type = string.IsNullOrWhiteSpace(type) ? "PLA" : type.Trim(); }
        public Spool Copy() { return new Spool(Rgb, Name, Type) { Off = Off }; }
    }

    /// <summary>Une liste de bobines à importer (slicer installé ou fichier ouvert).</summary>
    public sealed class SpoolSource
    {
        public string Label = "", Printer = "", Origin = "";
        public List<Spool> Spools = new List<Spool>();
        public DateTime When;          // date de la synchro (fichier du slicer modifié, ou lecture sur l'imprimante)
        public bool Project;           // filaments d'un projet ouvert dans le slicer, pas de l'imprimante
        public string Note = "";       // remarque (ex. plus de filaments que de têtes)
        public bool Sure;              // synchro fiable (lue sur l'imprimante, ou réglage du slicer au nom exact sans couleur par défaut)
        public string Address = "";    // adresse de l'imprimante lue (trouvée sur le réseau si la machine n'en avait pas)
        public bool Selected;          // imprimante choisie en ce moment dans ce slicer (ses filaments sont les plus à jour)
        /// <summary>Signature des couleurs et types (pour savoir si une synchro a changé).</summary>
        public string Key { get { return Origin + "|" + string.Join(",", Spools.Select(s => ColorExport.Hex(s.Rgb) + "/" + s.Type)); } }
        public override string ToString() { return Label; }
    }

    /// <summary>
    /// Import des bobines (couleur et type) : filaments réglés dans les slicers de la famille Orca installés
    /// (Snapmaker Orca, OrcaSlicer, Anycubic Slicer Next, Orca-Flashforge, Bambu Studio), imprimante par imprimante,
    /// ou filaments du projet 3MF ouvert.
    /// </summary>
    /// <summary>
    /// Vraies bobines envoyées par Mr Duss à chaque imprimante d'un slicer (%APPDATA%\MrDuss\bobines-envoyees.txt) :
    /// le slicer garde ensuite les mélanges comme filaments supplémentaires, qu'il ne faut pas relire comme des bobines.
    /// </summary>
    public static class SentSpools
    {
        static string FilePath { get { return Path.Combine(ColorAdvisor.ConfigDir, "bobines-envoyees.txt"); } }

        public static void Remember(string printer, IEnumerable<int> spools)
        {
            if (string.IsNullOrEmpty(printer)) return;
            try
            {
                var lines = File.Exists(FilePath) ? File.ReadAllLines(FilePath, Encoding.UTF8).ToList() : new List<string>();
                lines.RemoveAll(l => l.StartsWith(printer + "\t", StringComparison.OrdinalIgnoreCase));
                lines.Add(printer + "\t" + string.Join(",", spools.Select(c => "#" + (c & 0xFFFFFF).ToString("X6", CultureInfo.InvariantCulture))));
                Directory.CreateDirectory(ColorAdvisor.ConfigDir);
                File.WriteAllLines(FilePath, lines, new UTF8Encoding(false));
            }
            catch { }
        }

        /// <summary>Nombre de vraies bobines en tête de « cols » (0 : inconnu).</summary>
        public static int RealCount(string printer, string[] cols)
        {
            try
            {
                if (string.IsNullOrEmpty(printer) || !File.Exists(FilePath)) return 0;
                var line = File.ReadAllLines(FilePath, Encoding.UTF8).LastOrDefault(l => l.StartsWith(printer + "\t", StringComparison.OrdinalIgnoreCase));
                if (line == null) return 0;
                var sent = line.Substring(printer.Length + 1).Split(',');
                if (sent.Length == 0 || sent.Length >= cols.Length) return 0;
                for (int i = 0; i < sent.Length; i++)
                {
                    int a, b;
                    if (!MachineStore.TryHex(sent[i], out a) || !MachineStore.TryHex(cols[i], out b) || (a & 0xFFFFFF) != (b & 0xFFFFFF)) return 0;
                }
                return sent.Length;
            }
            catch { return 0; }
        }
    }

    public static class SpoolImport
    {
        static readonly string[] Slicers = {
            "Snapmaker Orca", @"Snapmaker_Orca\Snapmaker_Orca.conf",
            "OrcaSlicer", @"OrcaSlicer\OrcaSlicer.conf",
            "Anycubic Slicer Next", @"AnycubicSlicerNext\AnycubicSlicerNext.conf",
            "Orca-Flashforge", @"Orca-Flashforge\Orca-Flashforge.conf",
            "Bambu Studio", @"BambuStudio\BambuStudio.conf" };

        public static List<SpoolSource> FromSlicers()
        {
            var res = new List<SpoolSource>();
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            for (int s = 0; s + 1 < Slicers.Length; s += 2)
            {
                try
                {
                    string path = Path.Combine(appData, Slicers[s + 1]);
                    if (!File.Exists(path)) continue;
                    var lines = File.ReadAllLines(path, Encoding.UTF8).Where(l => !l.TrimStart().StartsWith("#"));
                    var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                    var root = js.DeserializeObject(string.Join("\n", lines)) as Dictionary<string, object>;
                    if (root == null) continue;
                    object o;
                    // emplacements réels des boîtiers de bobines (ACE d'Anycubic : « 1,2,3,4 ») : jamais plus de bobines que ça
                    int slotCap = 0;
                    if (root.TryGetValue("ams_filament_ids", out o) && o is Dictionary<string, object>)
                        foreach (var v in ((Dictionary<string, object>)o).Values)
                        {
                            var sv = v as string;
                            if (sv != null) slotCap = Math.Max(slotCap, sv.Split(',').Count(x => x.Trim().Length > 0));
                        }
                    var entries = new List<Dictionary<string, object>>();
                    // réglages par imprimante : « orca_presets » (famille Orca), « anycubic_presets » (Anycubic Slicer Next)
                    foreach (string key in new[] { "orca_presets", "anycubic_presets" })
                        if (root.TryGetValue(key, out o) && o is object[])
                            foreach (var e in (object[])o) { var d = e as Dictionary<string, object>; if (d != null) entries.Add(d); }
                    string current = null;
                    if (root.TryGetValue("presets", out o) && o is Dictionary<string, object>)
                    {
                        entries.Add((Dictionary<string, object>)o);
                        current = Str((Dictionary<string, object>)o, "machine");
                    }
                    foreach (var d in entries)
                    {
                        string machine = Str(d, "machine");
                        string colors = Str(d, "filament_colors");
                        if (string.IsNullOrEmpty(machine) || string.IsNullOrEmpty(colors) || machine == "Default Printer") continue;
                        // filaments d'un projet ouvert : « …(fichier.3mf) » dans le nom de l'imprimante ou d'un préréglage de filament
                        bool project = machine.IndexOf(".3mf", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                       d.Any(kv => kv.Key.StartsWith("filament", StringComparison.Ordinal) && kv.Value is string &&
                                                   ((string)kv.Value).IndexOf(".3mf)", StringComparison.OrdinalIgnoreCase) >= 0);
                        var src = new SpoolSource { Printer = machine, Origin = Slicers[s], When = File.GetLastWriteTime(path), Project = project,
                                                    Selected = current != null && current == machine };
                        var cols = colors.Split(',');
                        // les mélanges envoyés par Mr Duss (« Mixed Filament ») restent dans la liste des filaments du slicer :
                        // on ne garde que les vraies bobines (celles envoyées par Mr Duss, ou le nombre d'emplacements du boîtier)
                        int keep = SentSpools.RealCount(machine, cols);
                        if (keep <= 0 && slotCap > 0 && cols.Length > slotCap) keep = slotCap;
                        if (keep > 0 && keep < cols.Length) cols = cols.Take(keep).ToArray();
                        for (int i = 0; i < cols.Length; i++)
                        {
                            int rgb; if (!MachineStore.TryHex(cols[i], out rgb)) continue;
                            string preset = i == 0 ? Str(d, "filament") : Str(d, "filament_" + i.ToString("00", CultureInfo.InvariantCulture));
                            if (string.IsNullOrEmpty(preset)) preset = Str(d, "filament");
                            string type = TypeFromPreset(preset);
                            src.Spools.Add(new Spool(rgb, MachineStore.AutoName(rgb, type), type));
                        }
                        if (src.Spools.Count == 0) continue;
                        src.Label = Slicers[s] + " — " + machine + " : " + src.Spools.Count + " filament(s) (" +
                                    string.Join(", ", src.Spools.Select(x => x.Name)) + ")";
                        if (!res.Any(r => r.Label == src.Label)) res.Add(src);
                    }
                }
                catch { }
            }
            return res;
        }

        /// <summary>Filaments du projet 3MF ouvert (null s'il n'en a pas).</summary>
        public static SpoolSource FromModel(MeshModel m, string fileName)
        {
            if (m == null || m.ProjectFilamentColors.Count == 0) return null;
            var src = new SpoolSource { Printer = m.ProjectPrinter ?? "", Origin = "Fichier" };
            for (int i = 0; i < m.ProjectFilamentColors.Count; i++)
            {
                int rgb = m.ProjectFilamentColors[i];
                string type = i < m.ProjectFilamentTypes.Count && m.ProjectFilamentTypes[i].Length > 0 ? m.ProjectFilamentTypes[i] : "PLA";
                src.Spools.Add(new Spool(rgb, MachineStore.AutoName(rgb, type), type));
            }
            src.Label = "Fichier ouvert — " + fileName + (string.IsNullOrEmpty(m.ProjectPrinter) ? "" : " (" + m.ProjectPrinter + ")") +
                        " : " + src.Spools.Count + " filament(s) (" + string.Join(", ", src.Spools.Select(x => x.Name)) + ")";
            return src;
        }

        static string Str(Dictionary<string, object> d, string k) { object o; return d.TryGetValue(k, out o) ? o as string : null; }

        static readonly string[] Qualifiers = { "MATTE", "SILK", "HF", "BASIC", "WOOD", "MARBLE", "GLOW", "TRANSLUCENT", "SNAPSPEED", "TOUGH", "GRADIENT",
                                                "RAINBOW", "STARLIGHT", "HIGH", "SPEED", "LITE", "METAL", "GALAXY", "SPARKLE", "FULL", "SPECTRUM", "95A", "90A", "CF", "GF" };

        /// <summary>Type de filament d'après le nom du préréglage (« Snapmaker PLA Matte @U1 0.4 nozzle » → « PLA Matte »).</summary>
        public static string TypeFromPreset(string preset)
        {
            if (string.IsNullOrWhiteSpace(preset)) return "PLA";
            string p = preset;
            int k = p.IndexOf('@'); if (k >= 0) p = p.Substring(0, k);
            k = p.IndexOf('('); if (k >= 0) p = p.Substring(0, k);
            var words = p.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < words.Length; i++)
            {
                if (MachineStore.TypeInName(words[i]) == null) continue;
                var t = new List<string> { words[i] };
                for (int j = i + 1; j < words.Length && t.Count < 3; j++)
                {
                    if (Array.IndexOf(Qualifiers, words[j].ToUpperInvariant()) < 0) break;
                    t.Add(words[j]);
                }
                return string.Join(" ", t);
            }
            return "PLA";
        }

        /// <summary>Ressemblance entre le nom d'une machine et celui d'une imprimante du slicer (mots communs).</summary>
        public static int Score(string machine, string printer)
        {
            Func<string, HashSet<string>> words = s => new HashSet<string>(
                System.Text.RegularExpressions.Regex.Replace((s ?? "").ToLowerInvariant(), @"\(.*?\)|\d+(\.\d+)?\s*(mm\s*)?nozzle|nozzle|perso", " ")
                .Split(new[] { ' ', '-', '_' }, StringSplitOptions.RemoveEmptyEntries));
            var a = words(machine); var b = words(printer);
            if (a.Count == 0 || b.Count == 0) return 0;
            int common = a.Count(w => b.Contains(w));
            if (common < Math.Min(2, a.Count)) return 0;
            // « U1 #1 » et « U1 #2 » : deux imprimantes différentes
            bool conflict = a.Any(w => w.StartsWith("#")) && b.Any(w => w.StartsWith("#")) && !a.Where(w => w.StartsWith("#")).Any(b.Contains);
            return common * 10 - Math.Abs(a.Count - b.Count) - (printer.Contains(".3mf") ? 5 : 0) - (conflict ? 15 : 0);
        }

        /// <summary>Nombre de têtes connu (Snapmaker U1 : 4), 0 si inconnu.</summary>
        public static int Heads(string machine)
        {
            return global::Mesh3D.Slicers.BrandOf(machine) == "snapmaker" && System.Text.RegularExpressions.Regex.IsMatch((machine ?? "").ToLowerInvariant(), @"\bu1\b") ? 4 : 0;
        }

        /// <summary>
        /// Synchro des bobines d'UNE imprimante : lues directement sur l'imprimante si son adresse est connue (Snapmaker U1, Moonraker),
        /// sinon les filaments réglés pour cette imprimante dans les slicers (jamais ceux d'un projet ouvert, ni d'une autre imprimante).
        /// </summary>
        public static SpoolSource Sync(Machine m, out string why) { return Sync(m, null, out why); }

        /// <summary>Idem ; avec la liste de toutes les machines, une U1 sans adresse est cherchée sur le réseau et reconnue à ses bobines.</summary>
        public static SpoolSource Sync(Machine m, IList<Machine> all, out string why)
        {
            why = null;
            string addrNote = null;
            if (!string.IsNullOrWhiteSpace(m.Address) && !ReadsOverNetwork(m))
            {
                // la lecture réseau ne sait lire qu'une Snapmaker U1 : à cette adresse, ce serait les bobines d'une autre imprimante
                var owner = all == null ? null : all.FirstOrDefault(x => x != m && ReadsOverNetwork(x) &&
                                                                         string.Equals((x.Address ?? "").Trim(), m.Address.Trim(), StringComparison.OrdinalIgnoreCase));
                addrNote = "Adresse " + m.Address.Trim() + " ignorée" + (owner != null ? " : c'est celle de « " + owner.Name + " »" : "") +
                           " (seules les Snapmaker U1 se lisent par le réseau).";
            }
            else if (!string.IsNullOrWhiteSpace(m.Address))
            {
                string err;
                var net = FromU1(m.Address.Trim(), out err);
                if (net != null) return Finish(net, m);
                why = "imprimante injoignable à l'adresse " + m.Address.Trim() + " (" + err + ")";
            }
            else if (all != null && Heads(m.Name) == 4)
            {
                SpoolSource found;
                if (AutoU1(all).TryGetValue(m, out found))
                {
                    var s = Clone(found);
                    s.Sure = false;
                    s.Note = "Snapmaker U1 trouvée sur le réseau à l'adresse " + s.Address + ", reconnue à ses bobines : vérifie que c'est bien « " + m.Name + " ».";
                    return Finish(s, m);
                }
            }
            string brand = global::Mesh3D.Slicers.BrandOf(m.Name);
            // slicer qui sait synchroniser les filaments avec cette marque d'imprimante
            string own = brand == "snapmaker" ? "Snapmaker Orca" : brand == "anycubic" ? "Anycubic Slicer Next" : brand == "flashforge" ? "Orca-Flashforge" : brand == "bambu" ? "Bambu Studio" : null;
            // seulement les réglages qui portent exactement le nom de cette imprimante (pas un modèle voisin, ni un projet)
            // marque connue : seulement son slicer (un autre slicer n'a que des filaments réglés à la main) ; sinon, sans couleur par défaut
            // un seul filament réglé pour une imprimante à plusieurs bobines : préréglage par défaut, jamais synchronisé
            var cands = FromSlicers().Where(s => !s.Project && !AllDefault(s) && Exact(m.Name, s.Printer) &&
                                                 !(s.Spools.Count == 1 && m.Spools.Count > 1) &&
                                                 (own != null ? s.Origin == own : !s.Spools.Any(x => (x.Rgb & 0xFFFFFF) == OrcaDefault))).ToList();
            if (cands.Count == 0)
            {
                string w = own != null ? "pas de filaments synchronisés pour « " + m.Name + " » dans " + own
                                       : "aucun slicer n'a de filaments réglés pour « " + m.Name + " »";
                if (addrNote != null) w += " — " + addrNote;
                why = why == null ? w : why + " ; " + w;
                return null;
            }
            // l'imprimante choisie en ce moment dans le slicer d'abord, puis la buse de 0,4, puis la plus récente
            var best = cands.OrderByDescending(s => s.Selected)
                            .ThenByDescending(s => System.Text.RegularExpressions.Regex.IsMatch(s.Printer, @"\b0\.4\b"))
                            .ThenByDescending(s => s.When).First();
            best.Sure = false;   // le slicer garde la dernière synchro faite dans le slicer, pas forcément les bobines d'aujourd'hui
            best.Note = best.Spools.Any(x => (x.Rgb & 0xFFFFFF) == OrcaDefault)
                ? "Une couleur est celle par défaut du slicer (#26A69A) : filament sans doute jamais synchronisé avec l'imprimante."
                : "D'après la dernière synchro faite dans " + best.Origin + " (« " + best.Printer + " ») : vérifie que les bobines n'ont pas changé depuis.";
            if (addrNote != null) best.Note += " " + addrNote;
            return Finish(best, m);
        }

        /// <summary>Bobines lisibles directement sur l'imprimante par son adresse IP (Snapmaker, API Moonraker de l'U1).</summary>
        public static bool ReadsOverNetwork(Machine m)
        {
            return m != null && global::Mesh3D.Slicers.BrandOf(m.Name) == "snapmaker";
        }

        static SpoolSource Clone(SpoolSource s)
        {
            return new SpoolSource { Label = s.Label, Printer = s.Printer, Origin = s.Origin, When = s.When, Project = s.Project, Note = s.Note, Sure = s.Sure,
                                     Address = s.Address, Spools = s.Spools.Select(x => x.Copy()).ToList() };
        }

        static readonly object _findLock = new object();
        static List<SpoolSource> _found; static DateTime _foundAt;

        /// <summary>
        /// U1 enregistrées sans adresse ↔ U1 trouvées sur le réseau (pas déjà prises par une autre machine) :
        /// association qui rapproche le plus les bobines enregistrées de celles lues, emplacement par emplacement.
        /// </summary>
        static Dictionary<Machine, SpoolSource> AutoU1(IList<Machine> all)
        {
            var res = new Dictionary<Machine, SpoolSource>();
            var want = all.Where(x => string.IsNullOrWhiteSpace(x.Address) && Heads(x.Name) == 4).ToList();
            if (want.Count == 0) return res;
            List<SpoolSource> found;
            lock (_findLock)
            {
                if (_found == null || (DateTime.Now - _foundAt).TotalMinutes > 5) { _found = FindU1(); _foundAt = DateTime.Now; }
                found = _found;
            }
            var taken = new HashSet<string>(all.Where(x => !string.IsNullOrWhiteSpace(x.Address) && ReadsOverNetwork(x)).Select(x => x.Address.Trim()), StringComparer.OrdinalIgnoreCase);
            var free = found.Where(f => !taken.Contains(f.Address)).ToList();
            if (free.Count == 0) return res;
            Func<Machine, SpoolSource, double> cost = (mm, f) =>
            {
                double c = 0; int n = Math.Max(mm.Spools.Count, f.Spools.Count);
                for (int i = 0; i < n; i++)
                {
                    if (i >= mm.Spools.Count || i >= f.Spools.Count) { c += 100; continue; }
                    double[] p = MachineStore.Lab(mm.Spools[i].Rgb), q = MachineStore.Lab(f.Spools[i].Rgb);
                    c += Math.Min(100, Math.Sqrt((p[0] - q[0]) * (p[0] - q[0]) + (p[1] - q[1]) * (p[1] - q[1]) + (p[2] - q[2]) * (p[2] - q[2])));
                }
                return c;
            };
            // meilleure association (peu de machines : on essaie toutes les permutations)
            double best = double.MaxValue; int[] bestPick = null;
            var pick = new int[want.Count];
            Action<int, HashSet<int>, double> rec = null;
            rec = (k, used, acc) =>
            {
                if (acc >= best) return;
                if (k == want.Count) { best = acc; bestPick = (int[])pick.Clone(); return; }
                // une machine peut rester sans imprimante trouvée (moins de U1 allumées que de machines)
                pick[k] = -1; rec(k + 1, used, acc + 100.0 * Math.Max(1, want[k].Spools.Count));
                for (int j = 0; j < free.Count; j++)
                {
                    if (used.Contains(j)) continue;
                    used.Add(j); pick[k] = j;
                    rec(k + 1, used, acc + cost(want[k], free[j]));
                    used.Remove(j);
                }
            };
            if (want.Count <= 6 && free.Count <= 8) rec(0, new HashSet<int>(), 0);
            if (bestPick != null)
                for (int k = 0; k < want.Count; k++) if (bestPick[k] >= 0) res[want[k]] = free[bestPick[k]];
            return res;
        }

        const int OrcaDefault = 0x26A69A;   // couleur de filament par défaut d'Orca (filament jamais synchronisé)
        static bool AllDefault(SpoolSource s) { return s.Spools.All(x => (x.Rgb & 0xFFFFFF) == OrcaDefault); }

        static string[] NameWords(string s)
        {
            return System.Text.RegularExpressions.Regex.Replace((s ?? "").ToLowerInvariant(), @"\(.*?\)|\d+(\.\d+)?\s*(mm\s*)?nozzle|nozzle|perso", " ")
                .Split(new[] { ' ', '-', '_' }, StringSplitOptions.RemoveEmptyEntries);
        }

        /// <summary>Même imprimante : mêmes mots (« Snapmaker U1 #1 » = « Snapmaker U1 #1 (0.4 nozzle) », ≠ « Snapmaker U1 »).</summary>
        static bool Exact(string machine, string printer)
        {
            var a = new HashSet<string>(NameWords(machine)); var b = new HashSet<string>(NameWords(printer));
            return a.Count > 0 && a.SetEquals(b);
        }

        static SpoolSource Finish(SpoolSource s, Machine m)
        {
            int heads = Heads(m.Name);
            if (heads > 0 && s.Spools.Count > heads)
            {
                s.Note = (s.Note.Length > 0 ? s.Note + " " : "") + s.Spools.Count + " filaments dans " + s.Origin + " pour " + heads +
                         " têtes : ce sont sans doute ceux d'un projet, seuls les " + heads + " premiers sont repris.";
                s.Spools = s.Spools.Take(heads).ToList();
                s.Sure = false;
            }
            return s;
        }

        /// <summary>Texte de la provenance d'une synchro.</summary>
        public static string Describe(SpoolSource s)
        {
            if (s.Origin == NetOrigin) return "lues sur l'imprimante (" + s.Printer + ") à " + s.When.ToString("HH:mm:ss", CultureInfo.GetCultureInfo("fr-FR"));
            return "réglées dans " + s.Origin + " pour « " + s.Printer + " » (" + s.When.ToString("dd/MM 'à' HH:mm", CultureInfo.GetCultureInfo("fr-FR")) + ")";
        }

        public const string NetOrigin = "Imprimante (réseau)";

        static string Get(string url, int timeoutMs)
        {
            var rq = (System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
            rq.Timeout = timeoutMs; rq.ReadWriteTimeout = timeoutMs; rq.Proxy = null; rq.KeepAlive = false;
            using (var rs = rq.GetResponse())
            using (var sr = new StreamReader(rs.GetResponseStream(), Encoding.UTF8)) return sr.ReadToEnd();
        }

        static Dictionary<string, object> Status(string body, string obj)
        {
            var d = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(body) as Dictionary<string, object>;
            foreach (var k in new[] { "result", "status", obj })
            {
                object o;
                d = d != null && d.TryGetValue(k, out o) ? o as Dictionary<string, object> : null;
            }
            return d;
        }

        static string Clean(object o)
        {
            string s = (o as string ?? "").Trim();
            return s.Equals("NONE", StringComparison.OrdinalIgnoreCase) || s.Equals("Generic", StringComparison.OrdinalIgnoreCase) ? "" : s;
        }

        static Spool MakeSpool(int rgb, string type, string sub, string vendor)
        {
            if (type.Length == 0) type = "PLA";
            if (sub.Length > 0 && !sub.Equals("Basic", StringComparison.OrdinalIgnoreCase)) type += " " + sub;
            var sp = new Spool(rgb, MachineStore.AutoName(rgb, type), type);
            if (vendor.Length > 0) sp.Name = vendor + " " + sp.Name;
            return sp;
        }

        /// <summary>
        /// Bobines chargées sur une Snapmaker U1, en lecture seule par son API locale (Moonraker) :
        /// objet print_task_config (couleur RRGGBBAA, type, sous-type, marque de chaque tête), sinon filament_detect (puces RFID).
        /// Port 80, sinon 7125.
        /// </summary>
        public static SpoolSource FromU1(string address, out string error)
        {
            return FromU1(address, 3000, out error);
        }

        static SpoolSource FromU1(string address, int timeoutMs, out string error)
        {
            error = null;
            string a = address.Trim().TrimEnd('/');
            if (!a.StartsWith("http", StringComparison.OrdinalIgnoreCase)) a = "http://" + a;
            var bases = new List<string> { a };
            if (!System.Text.RegularExpressions.Regex.IsMatch(a, @":\d+$")) bases.Add(a + ":7125");
            foreach (var b in bases)
            {
                try
                {
                    var src = new SpoolSource { Printer = address.Trim(), Address = address.Trim(), Origin = NetOrigin, When = DateTime.Now, Sure = true };
                    var cfg = Status(Get(b + "/printer/objects/query?print_task_config", timeoutMs), "print_task_config");
                    var cols = cfg == null ? new object[0] : Arr(cfg, "filament_color_rgba");
                    if (cols.Length > 0)
                    {
                        var types = Arr(cfg, "filament_type"); var subs = Arr(cfg, "filament_sub_type"); var vendors = Arr(cfg, "filament_vendor"); var exist = Arr(cfg, "filament_exist");
                        for (int i = 0; i < cols.Length; i++)
                        {
                            string h = (cols[i] as string ?? "").Trim().TrimStart('#');
                            int rgb;
                            if (h.Length < 6 || !int.TryParse(h.Substring(0, 6), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out rgb)) rgb = 0x9E9E9E;
                            src.Spools.Add(MakeSpool(rgb, i < types.Length ? Clean(types[i]) : "", i < subs.Length ? Clean(subs[i]) : "", i < vendors.Length ? Clean(vendors[i]) : ""));
                            // tête sans filament : hors service
                            if (i < exist.Length && exist[i] is bool && !(bool)exist[i]) src.Spools[i].Off = true;
                        }
                    }
                    else
                    {
                        var det = Status(Get(b + "/printer/objects/query?filament_detect", timeoutMs), "filament_detect");
                        var info = det == null ? new object[0] : Arr(det, "info");
                        if (info.Length == 0) { error = "pas d'informations de filament (print_task_config / filament_detect) à cette adresse"; continue; }
                        foreach (var o in info)
                        {
                            var d = o as Dictionary<string, object> ?? new Dictionary<string, object>();
                            object c; int rgb = d.TryGetValue("RGB_1", out c) && c is int ? (int)c & 0xFFFFFF : 0x9E9E9E;
                            object t, s, v;
                            src.Spools.Add(MakeSpool(rgb, d.TryGetValue("MAIN_TYPE", out t) ? Clean(t) : "", d.TryGetValue("SUB_TYPE", out s) ? Clean(s) : "",
                                                     d.TryGetValue("VENDOR", out v) ? Clean(v) : ""));
                        }
                    }
                    src.Label = "Imprimante " + src.Printer + " : " + string.Join(", ", src.Spools.Select(x => x.Name));
                    return src;
                }
                catch (System.Net.WebException ex)
                {
                    var hr = ex.Response as System.Net.HttpWebResponse;
                    error = hr != null && (int)hr.StatusCode == 401 ? "accès refusé par l'imprimante" : ex.Message;
                }
                catch (Exception ex) { error = ex.Message; }
            }
            return null;
        }

        /// <summary>
        /// Cherche les Snapmaker U1 sur le réseau local (adresses x.y.z.1 à 254 de chaque carte réseau active) :
        /// lecture seule de print_task_config sur le port 80. Renvoie une source par imprimante trouvée (Printer = adresse IP).
        /// </summary>
        public static List<SpoolSource> FindU1()
        {
            var prefixes = new List<string>();
            foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up ||
                    ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                var ip = ni.GetIPProperties();
                if (ip.GatewayAddresses.Count == 0) continue;
                foreach (var ua in ip.UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork) continue;
                    var bytes = ua.Address.GetAddressBytes();
                    if (bytes[0] == 169 && bytes[1] == 254) continue;
                    string pre = bytes[0] + "." + bytes[1] + "." + bytes[2] + ".";
                    if (!prefixes.Contains(pre)) prefixes.Add(pre);
                }
            }
            var found = new System.Collections.Concurrent.ConcurrentBag<SpoolSource>();
            var hosts = prefixes.Take(2).SelectMany(p => Enumerable.Range(1, 254).Select(i => p + i)).ToList();
            System.Threading.Tasks.Parallel.ForEach(hosts, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 64 }, h =>
            {
                try
                {
                    // connexion rapide sur le port 80 avant la requête HTTP
                    using (var tc = new System.Net.Sockets.TcpClient())
                    {
                        var ar = tc.BeginConnect(h, 80, null, null);
                        if (!ar.AsyncWaitHandle.WaitOne(400) || !tc.Connected) return;
                    }
                    var cfg = Status(Get("http://" + h + "/printer/objects/query?print_task_config", 1500), "print_task_config");
                    if (cfg == null || Arr(cfg, "filament_color_rgba").Length == 0) return;
                    string err;
                    var src = FromU1(h, 2000, out err);
                    if (src != null) found.Add(src);
                }
                catch { }
            });
            return found.OrderBy(s => System.Net.IPAddress.Parse(s.Printer).GetAddressBytes()[3]).ToList();
        }

        static object[] Arr(Dictionary<string, object> d, string k) { object o; return d.TryGetValue(k, out o) && o is object[] ? (object[])o : new object[0]; }
    }

    public sealed class Machine
    {
        public string Name = "";
        public List<Spool> Spools = new List<Spool>();
        /// <summary>Adresse réseau (IP ou IP:port) pour lire les bobines directement sur l'imprimante (Snapmaker U1).</summary>
        public string Address = "";
        /// <summary>Dernière synchro proposée (mise en place ou ignorée) : on ne la repropose pas tant qu'elle ne change pas.</summary>
        public string SyncKey = "";
        /// <summary>
        /// Moment où ces bobines ont été établies (lues sur l'imprimante, synchro du slicer mise en place, ou enregistrées à la main) :
        /// une synchro du slicer plus ancienne ne les remplace pas d'office.
        /// </summary>
        public DateTime SetAt;
        public Machine CopyAll() { return new Machine { Name = Name, Address = Address, SyncKey = SyncKey, SetAt = SetAt, Spools = Spools.Select(s => s.Copy()).ToList() }; }
        public override string ToString() { return Name; }
        /// <summary>Nombre de bobines utilisables (pas hors service).</summary>
        public int Usable { get { return Spools.Count(s => !s.Off); } }
        /// <summary>La bobine n° i (0…) peut-elle servir ? (si toutes sont hors service, on les garde toutes)</summary>
        public bool CanUse(int i) { return i >= 0 && i < Spools.Count && (!Spools[i].Off || Usable == 0); }
    }

    public static class MachineStore
    {
        public const string FreeName = "Aucune (couleurs libres)";
        public static string FilePath { get { return Path.Combine(ColorAdvisor.ConfigDir, "machines.json"); } }

        static readonly string[] DefaultNames = {
            "Anycubic Kobra 3 Max", "Anycubic Kobra 3 Max V2", "Anycubic Kobra 4", "Creality K2 Plus Combo",
            "Flashforge Creator 5 Pro", "Snapmaker U1 #1", "Snapmaker U1 #2" };

        public static List<Spool> DefaultSpools()
        {
            return new List<Spool> {
                new Spool(0xF5F5F5, "PLA blanc"), new Spool(0x1E1E1E, "PLA noir"),
                new Spool(0xC62828, "PLA rouge"), new Spool(0x1565C0, "PLA bleu") };
        }

        /// <summary>Machines enregistrées (ou celles par défaut) et nom de la machine choisie (null = couleurs libres).</summary>
        public static List<Machine> Load(out string selected)
        {
            bool mixing; return Load(out selected, out mixing);
        }

        /// <summary>Idem, avec le choix « mélanges Full Spectrum » (activé par défaut).</summary>
        public static List<Machine> Load(out string selected, out bool mixing)
        {
            selected = null; mixing = true;
            var list = new List<Machine>();
            try
            {
                if (File.Exists(FilePath))
                {
                    var root = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(FilePath, Encoding.UTF8)) as Dictionary<string, object>;
                    if (root != null)
                    {
                        object o;
                        if (root.TryGetValue("selection", out o)) selected = o as string;
                        if (root.TryGetValue("melanges", out o) && o is bool) mixing = (bool)o;
                        if (root.TryGetValue("machines", out o) && o is object[])
                            foreach (var mo in (object[])o)
                            {
                                var md = mo as Dictionary<string, object>; if (md == null) continue;
                                var m = new Machine { Name = md.ContainsKey("nom") ? (md["nom"] as string ?? "") : "" };
                                if (m.Name.Length == 0) continue;
                                if (md.ContainsKey("adresse")) m.Address = md["adresse"] as string ?? "";
                                if (md.ContainsKey("synchro")) m.SyncKey = md["synchro"] as string ?? "";
                                DateTime at;
                                if (md.ContainsKey("bobines_le") && DateTime.TryParse(md["bobines_le"] as string, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out at)) m.SetAt = at;
                                if (md.ContainsKey("bobines") && md["bobines"] is object[])
                                    foreach (var so in (object[])md["bobines"])
                                    {
                                        var sd = so as Dictionary<string, object>; if (sd == null) continue;
                                        int rgb;
                                        if (!TryHex(sd.ContainsKey("couleur") ? sd["couleur"] as string : null, out rgb)) rgb = 0x9E9E9E;
                                        string nm = sd.ContainsKey("nom") ? (sd["nom"] as string ?? "") : "";
                                        string ty = sd.ContainsKey("type") ? sd["type"] as string : null;
                                        if (string.IsNullOrWhiteSpace(ty)) ty = TypeInName(nm) ?? "PLA";
                                        if (IsAutoName(nm)) nm = Rename(nm, rgb, ty);   // couleur changée sans renommer : le nom suit
                                        m.Spools.Add(new Spool(rgb, nm, ty) { Off = sd.ContainsKey("hors_service") && sd["hors_service"] is bool && (bool)sd["hors_service"] });
                                    }
                                if (m.Spools.Count == 0) m.Spools = DefaultSpools();
                                list.Add(m);
                            }
                    }
                }
            }
            catch { list.Clear(); }
            // adresse d'une Snapmaker U1 donnée par erreur à une imprimante d'une autre marque : on l'enlève
            foreach (var m in list)
                if (!string.IsNullOrWhiteSpace(m.Address) && !SpoolImport.ReadsOverNetwork(m) &&
                    list.Any(x => x != m && SpoolImport.ReadsOverNetwork(x) && string.Equals((x.Address ?? "").Trim(), m.Address.Trim(), StringComparison.OrdinalIgnoreCase)))
                { m.Address = ""; m.SyncKey = ""; }
            if (list.Count == 0)
                foreach (var n in DefaultNames) list.Add(new Machine { Name = n, Spools = DefaultSpools() });
            string sel = selected;
            if (sel != null && !list.Any(m => m.Name == sel)) selected = null;
            return list;
        }

        public static bool ReadOnly;   // tests (captures) : rien n'est écrit dans machines.json

        public static void Save(List<Machine> machines, string selected, bool? mixing = null)
        {
            if (ReadOnly) return;
            if (mixing == null) { string s0; bool mx; Load(out s0, out mx); mixing = mx; }
            var root = new Dictionary<string, object>();
            root["selection"] = selected;
            root["melanges"] = mixing.Value;
            root["machines"] = machines.Select(m =>
            {
                var md = new Dictionary<string, object> {
                    { "nom", m.Name },
                    { "bobines", m.Spools.Select(s =>
                        {
                            var d = new Dictionary<string, object> { { "couleur", ColorExport.Hex(s.Rgb) }, { "nom", s.Name }, { "type", s.Type } };
                            if (s.Off) d["hors_service"] = true;
                            return (object)d;
                        }).ToArray() } };
                if (!string.IsNullOrWhiteSpace(m.Address)) md["adresse"] = m.Address.Trim();
                if (!string.IsNullOrEmpty(m.SyncKey)) md["synchro"] = m.SyncKey;
                if (m.SetAt > DateTime.MinValue) md["bobines_le"] = m.SetAt.ToString("o", CultureInfo.InvariantCulture);
                return (object)md;
            }).ToArray();
            Directory.CreateDirectory(ColorAdvisor.ConfigDir);
            File.WriteAllText(FilePath, new JavaScriptSerializer().Serialize(root), new UTF8Encoding(false));
        }

        // noms automatiques : suivent la couleur tant que l'utilisateur n'a pas écrit son propre nom
        static readonly string[] AutoNames = { "blanc", "noir", "gris", "rouge", "bordeaux", "orange", "jaune", "vert", "cyan", "bleu", "violet", "magenta", "rose", "marron", "beige", "or", "argent", "chair" };
        // plusieurs teintes de référence par nom (teintes de filament courantes et couleurs pures)
        static readonly object[] AutoRefs = {
            "blanc", 0xF5F5F5, "blanc", 0xFFFFFF, "noir", 0x1E1E1E, "noir", 0x000000, "gris", 0x8D8D8D, "gris", 0x808080, "gris", 0x5A5A5A,
            "rouge", 0xC62828, "rouge", 0xFF0000, "rouge", 0xE53935, "bordeaux", 0x7B1E2B, "orange", 0xEF6C00, "orange", 0xFF8000,
            "jaune", 0xF9D71C, "jaune", 0xFFFF00, "vert", 0x2E7D32, "vert", 0x00FF00, "vert", 0x4CAF50, "cyan", 0x00ACC1, "cyan", 0x00FFFF,
            "bleu", 0x1565C0, "bleu", 0x0000FF, "bleu", 0x2196F3, "bleu", 0x0D47A1, "violet", 0x6A1B9A, "violet", 0x800080,
            "magenta", 0xD81B60, "magenta", 0xFF00FF, "rose", 0xF48FB1, "marron", 0x6B4226, "marron", 0x8B4513, "beige", 0xE8D2B0,
            "or", 0xC9A227, "argent", 0xB0B7BF, "chair", 0xF1C9A5 };

        static List<Spool> _refs;

        /// <summary>Nom de couleur le plus proche (« noir », « marron »…).</summary>
        public static string ColorWord(int rgb)
        {
            if (_refs == null)
            {
                var refs = new List<Spool>();
                for (int i = 0; i + 1 < AutoRefs.Length; i += 2) refs.Add(new Spool((int)AutoRefs[i + 1], (string)AutoRefs[i], "PLA"));
                _refs = refs;
            }
            return _refs[Nearest(rgb, _refs)].Name;
        }

        public static string AutoName(int rgb) { return AutoName(rgb, "PLA"); }
        public static string AutoName(int rgb, string type) { return (string.IsNullOrWhiteSpace(type) ? "PLA" : type.Trim()) + " " + ColorWord(rgb); }

        /// <summary>Nom automatique : vide, ou « &lt;type ou marque&gt; &lt;couleur&gt; » (le nom suit alors la couleur).</summary>
        public static bool IsAutoName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return true;
            string n = name.Trim();
            int k = n.LastIndexOf(' ');
            return k > 0 && k <= 30 && AutoNames.Any(a => string.Equals(a, n.Substring(k + 1), StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Nom automatique mis à jour pour une nouvelle couleur, en gardant ce qui précède la couleur (« Sunlu PLA noir » → « Sunlu PLA rouge »).</summary>
        public static string Rename(string name, int rgb, string type)
        {
            if (string.IsNullOrWhiteSpace(name)) return AutoName(rgb, type);
            string n = name.Trim();
            int k = n.LastIndexOf(' ');
            return k > 0 ? n.Substring(0, k) + " " + ColorWord(rgb) : AutoName(rgb, type);
        }

        static readonly System.Text.RegularExpressions.Regex TypeRx = new System.Text.RegularExpressions.Regex(
            @"^(PLA\+?|PLA-CF|PLA-GF|PETG|PETG-CF|PETG-GF|PCTG|PET|ABS|ABS-GF|ASA|ASA-CF|TPU|TPE|PA|PA6|PA12|PA-CF|PA-GF|PAHT-CF|PC|PC-ABS|PVA|BVOH|HIPS|PPS|PEBA|PP|NYLON)$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        /// <summary>Premier mot du nom qui est un type de filament (PLA, PETG…), sinon null.</summary>
        public static string TypeInName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            foreach (var w in name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (TypeRx.IsMatch(w)) return w.ToUpperInvariant() == "NYLON" ? "PA" : w.ToUpperInvariant();
            return null;
        }

        public static bool TryHex(string s, out int rgb)
        {
            rgb = 0;
            if (s == null) return false;
            s = s.Trim().TrimStart('#');
            if (s.Length == 8) s = s.Substring(0, 6);   // RRGGBBAA (Orca écrit parfois la transparence)
            return s.Length == 6 && int.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out rgb);
        }

        /// <summary>Texte pour Claude : la liste des filaments chargés.</summary>
        public static string Describe(Machine m, bool mixing = false)
        {
            var sb = new StringBuilder();
            sb.AppendFormat(CultureInfo.InvariantCulture, "Filaments chargés sur l'imprimante « {0} » ({1} bobines utilisables) : ", m.Name, m.Usable == 0 ? m.Spools.Count : m.Usable);
            bool first = true; var off = new List<string>();
            for (int i = 0; i < m.Spools.Count; i++)
            {
                if (!m.CanUse(i)) { off.Add((i + 1).ToString(CultureInfo.InvariantCulture) + " (" + m.Spools[i].Name + ")"); continue; }
                sb.AppendFormat(CultureInfo.InvariantCulture, "{0}{1} = {2} {3}", first ? "" : " ; ", i + 1, m.Spools[i].Name, ColorExport.Hex(m.Spools[i].Rgb));
                first = false;
            }
            if (off.Count > 0)
                sb.Append(". Hors service en ce moment, ne les utilise pas : bobine " + string.Join(", ", off));
            if (mixing)
                sb.Append(". Le trancheur (Snapmaker Orca, mode Full Spectrum) mélange ces filaments couche par couche pour obtenir des teintes intermédiaires " +
                          "(par exemple un marron à partir de rouge, jaune et noir, un rose ou une couleur chair à partir de rouge, jaune et blanc). " +
                          "Choisis donc les vraies couleurs réalistes de l'objet en hex, sans te limiter à ces bobines : Mr Duss calculera le mélange le plus proche. " +
                          "Ne remplace jamais une teinte réaliste par une couleur fantaisiste pour coller aux bobines (pas de peau bleue ni de cheveux verts) : " +
                          "si une teinte réaliste n'est pas atteignable (par exemple une peau claire sans bobine blanche), garde-la quand même, " +
                          "Mr Duss dira quelle bobine charger.");
            if (mixing)
            {
                if (m.Usable >= 2)
                {
                    // palette Full Spectrum déjà intégrée au slicer : teintes sûres pour les propositions « Bobines »
                    var pal = FullSpectrum.Palette(m);
                    sb.Append("\nPalette Full Spectrum de ces bobines, déjà prête dans le slicer (" + pal.Count + " teintes) : " +
                              string.Join(" ; ", pal.Select(r => ColorExport.Hex(r.Rgb) + " " + ColorWord(r.Rgb) +
                                                                 (r.Idx.Length == 1 ? " (bobine " + (r.Idx[0] + 1) + ")"
                                                                                    : " (" + string.Join(" + ", r.Idx.Select((ix, k) => "b" + (ix + 1) + " " + r.Pct[k] + " %")) + ")"))) +
                              ". Pour les propositions « Bobines », prends uniquement des teintes de cette palette, avec leur code hex exact : " +
                              "elles s'impriment telles quelles. Pour les autres, garde les vraies couleurs mesurées : Mr Duss prendra le mélange le plus proche.");
                }
            }
            else
                sb.Append(". Propose les vraies couleurs réalistes de l'objet en hex : Mr Duss prendra pour chacune la bobine la plus proche " +
                          "et dira quelle bobine charger s'il en manque. Ne remplace jamais une teinte réaliste par une couleur fantaisiste pour coller aux bobines " +
                          "(une tête n'est pas bleue et rouge). Si ces bobines permettent une version réaliste, fais-en une proposition qui n'utilise qu'elles, " +
                          "avec exactement leurs codes hex.");
            return sb.ToString();
        }

        // ------------------------------------------------------------------ recalage sur les bobines
        /// <summary>
        /// Recale une proposition sur les bobines de la machine : la palette devient la liste des bobines
        /// (couleur n° k = bobine n° k) et chaque couleur proposée prend la bobine la plus proche à l'œil.
        /// </summary>
        public static ColorScheme SnapToSpools(ColorScheme original, Machine m)
        {
            var s = original.Clone();
            s.Original = original;
            s.Palette = m.Spools.Select(x => x.Rgb).ToList();
            s.ColorNames = m.Spools.Select(x => x.Name).ToList();
            s.Slots = true; s.MachineName = m.Name;
            var map = new byte[Math.Max(1, original.Palette.Count)];
            var missing = new List<string>();
            for (int i = 0; i < original.Palette.Count; i++)
            {
                double d;
                map[i] = (byte)Nearest(original.Palette[i], m.Spools, out d);
                if (d > 28 * 28)   // écart de couleur nettement visible : la bonne bobine n'est pas chargée
                    missing.Add((i < original.ColorNames.Count && original.ColorNames[i].Length > 0 ? original.ColorNames[i] + " " : "") +
                                ColorExport.Hex(original.Palette[i]) + " → bobine " + (map[i] + 1).ToString(CultureInfo.InvariantCulture));
            }
            if (original.Labels != null)
            {
                s.Labels = new byte[original.Labels.Length];
                for (int t = 0; t < s.Labels.Length; t++)
                {
                    int l = original.Labels[t];
                    s.Labels[t] = l < map.Length ? map[l] : (byte)0;
                }
            }
            var used = new SortedSet<int>(); for (int i = 0; i < original.Palette.Count; i++) used.Add(map[i]);
            s.Description = (string.IsNullOrEmpty(original.Description) ? "" : original.Description + " ") +
                            "Bobines utilisées : " + string.Join(", ", used.Select(k => (k + 1).ToString(CultureInfo.InvariantCulture))) + "." +
                            (missing.Count > 0 ? " Pas chargé (remplacé) : " + string.Join(" ; ", missing) + "." : "");
            return s;
        }

        /// <summary>
        /// Proposition retouchée à la main : on garde les numéros de bobine si c'est la même machine
        /// (seules les teintes changent), sinon chaque bobine prend la plus proche sur la nouvelle machine.
        /// </summary>
        public static ColorScheme RemapEdited(ColorScheme cur0, Machine m, bool mixing = false, List<MixRecipe> gamut = null)
        {
            // une proposition « mélange » repart de ses couleurs voulues
            var cur = cur0.Clone();
            if (cur.Mixed && cur.Targets != null) { cur.Palette = new List<int>(cur.Targets); cur.Mixed = false; cur.Targets = null; cur.Recipes = null; }
            if (m == null)
            {
                var f = cur.Clone(); f.Slots = false; f.MachineName = null; f.Original = null;
                return f;
            }
            if (mixing)
            {
                // y compris une proposition « bobines » : chaque bobine devient un mélange pur, les numéros restent
                var mx = FullSpectrum.MixToSpools(cur, m, gamut ?? FullSpectrum.Gamut(m));
                mx.Original = null; mx.Description = cur0.Description;
                return mx;
            }
            if (cur.Slots && cur.MachineName == m.Name && cur.Labels != null && cur.Labels.All(l => l < m.Spools.Count && m.CanUse(l)))
            {
                var s = cur.Clone();
                s.Palette = m.Spools.Select(x => x.Rgb).ToList();
                s.ColorNames = m.Spools.Select(x => x.Name).ToList();
                return s;
            }
            var r = SnapToSpools(cur, m);
            r.Original = null; r.Description = cur.Description;
            return r;
        }

        public static HashSet<int> UsedSlots(ColorScheme s)
        {
            var used = new HashSet<int>();
            if (s.Labels != null) foreach (var l in s.Labels) used.Add(l);
            return used;
        }

        public static int Nearest(int rgb, List<Spool> spools)
        {
            double d; return Nearest(rgb, spools, out d);
        }

        public static int Nearest(int rgb, List<Spool> spools, out double bd)
        {
            double[] a = Lab(rgb); int best = 0; bd = double.MaxValue;
            bool skipOff = spools.Any(s => !s.Off);   // bobines hors service ignorées (sauf si toutes le sont)
            for (int i = 0; i < spools.Count; i++)
            {
                if (skipOff && spools[i].Off) continue;
                double[] b = Lab(spools[i].Rgb);
                double d = (a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2]);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        public static double[] Lab(int rgb)
        {
            Func<int, double> lin = c => { double v = c / 255.0; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); };
            double r = lin((rgb >> 16) & 255), g = lin((rgb >> 8) & 255), b = lin(rgb & 255);
            double x = (0.4124 * r + 0.3576 * g + 0.1805 * b) / 0.95047, y = 0.2126 * r + 0.7152 * g + 0.0722 * b, z = (0.0193 * r + 0.1192 * g + 0.9505 * b) / 1.08883;
            Func<double, double> f = v => v > 0.008856 ? Math.Pow(v, 1.0 / 3) : 7.787 * v + 16.0 / 116;
            double fx = f(x), fy = f(y), fz = f(z);
            return new[] { 116 * fy - 16, 500 * (fx - fy), 200 * (fy - fz) };
        }
    }

    /// <summary>Un mélange Full Spectrum : bobines (index) et pourcentages, avec la couleur estimée.</summary>
    public sealed class MixRecipe
    {
        public int[] Idx; public int[] Pct; public int Rgb; public double[] Lab;

        public string Text(Machine m)
        {
            if (Idx.Length == 1) return "bobine " + (Idx[0] + 1) + " pure (" + m.Spools[Idx[0]].Name + ")";
            var parts = new List<string>();
            for (int k = 0; k < Idx.Length; k++)
                parts.Add(Pct[k].ToString(CultureInfo.InvariantCulture) + " % " + m.Spools[Idx[k]].Name + " (" + (Idx[k] + 1).ToString(CultureInfo.InvariantCulture) + ")");
            return string.Join(" + ", parts);
        }
    }

    /// <summary>
    /// Estimation des teintes que le mode Full Spectrum de Snapmaker Orca peut obtenir en alternant les couches
    /// de 2 ou 3 bobines (2 couleurs : 15 à 85 % ; 3 couleurs : 15 à 70 %, comme la correspondance automatique d'Orca).
    /// Le rendu réel dépend de la translucidité des filaments : c'est un aperçu, Orca recalcule la recette exacte.
    /// </summary>
    public static class FullSpectrum
    {
        static double Lin(int c) { double v = c / 255.0; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
        static int Srgb(double v)
        {
            v = Math.Max(0, Math.Min(1, v));
            double s = v <= 0.0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055;
            return (int)Math.Round(s * 255);
        }

        // ---- modèle spectral de Kubelka-Munk (comme FilamentMixer, utilisé par le fork OrcaSlicer-FullSpectrum) :
        // chaque couleur devient une courbe de réflectance (méthode de Smits), les filaments translucides se mélangent
        // comme des pigments (K/S additifs), et un résidu garantit qu'une bobine pure redonne exactement sa couleur.
        // Jaune + bleu donnent du vert, rouge + vert du brun, blanc + rouge du rose, comme l'annonce Snapmaker.
        const int NB = 36;                       // 380 à 730 nm, pas de 10 nm
        // réglages du modèle, calés sur le nuancier imprimé officiel de Snapmaker (--calibrer-fs)
        public static double OpticalShare = 0.25;   // part du mélange optique (moyenne des couches vues de loin)
        public static double Floor = 0.002;         // réflectance minimale d'une couleur (pouvoir colorant des teintes vives)
        public static double LightWeak = 0;         // une couleur claire couvre moins : poids × (1 − LightWeak × clarté²)
        public static double VividStrong = 0;       // une couleur vive couvre plus : poids × (1 + VividStrong × saturation)
        static double[] _xb, _yb, _zb, _white;
        static readonly object _specLock = new object();
        static readonly Dictionary<int, double[][]> _spec = new Dictionary<int, double[][]>();   // { réflectance, couleur relue }

        static double Lobe(double x, double mu, double s1, double s2) { double t = (x - mu) / (x < mu ? s1 : s2); return Math.Exp(-0.5 * t * t); }
        static double Step(double x, double a, double b) { if (x <= a) return 0; if (x >= b) return 1; double t = (x - a) / (b - a); return t * t * (3 - 2 * t); }

        static void InitSpectral()
        {
            if (_white != null) return;
            // fonctions colorimétriques CIE 1931 (approximation analytique de Wyman, Sloan et Shirley, 2013)
            _xb = new double[NB]; _yb = new double[NB]; _zb = new double[NB];
            for (int i = 0; i < NB; i++)
            {
                double l = 380 + 10 * i;
                _xb[i] = 1.056 * Lobe(l, 599.8, 37.9, 31.0) + 0.362 * Lobe(l, 442.0, 16.0, 26.7) - 0.065 * Lobe(l, 501.1, 20.4, 26.2);
                _yb[i] = 0.821 * Lobe(l, 568.8, 46.9, 40.5) + 0.286 * Lobe(l, 530.9, 16.3, 31.1);
                _zb[i] = 1.217 * Lobe(l, 437.0, 11.8, 36.0) + 0.681 * Lobe(l, 459.0, 26.0, 13.8);
            }
            var one = new double[NB]; for (int i = 0; i < NB; i++) one[i] = 1;
            _white = RgbRaw(one);
        }

        static double[] RgbRaw(double[] r)
        {
            double X = 0, Y = 0, Z = 0;
            for (int i = 0; i < NB; i++) { X += r[i] * _xb[i]; Y += r[i] * _yb[i]; Z += r[i] * _zb[i]; }
            return new[] { 3.2406 * X - 1.5372 * Y - 0.4986 * Z, -0.9689 * X + 1.8758 * Y + 0.0415 * Z, 0.0557 * X - 0.2040 * Y + 1.0570 * Z };
        }

        /// <summary>Couleur RVB linéaire d'une réflectance (le blanc parfait donne 1, 1, 1).</summary>
        static double[] SpecToRgb(double[] r) { var c = RgbRaw(r); return new[] { c[0] / _white[0], c[1] / _white[1], c[2] / _white[2] }; }

        /// <summary>Réflectance plausible d'une couleur RVB linéaire (méthode de Smits : blanc + cyan/magenta/jaune + rouge/vert/bleu).</summary>
        static double[] Reflectance(double r, double g, double b)
        {
            var s = new double[NB];
            for (int i = 0; i < NB; i++)
            {
                double l = 380 + 10 * i;
                double red = Step(l, 575, 615), blue = 1 - Step(l, 470, 530), green = Step(l, 465, 505) * (1 - Step(l, 565, 605));
                double cyan = 1 - red, magenta = 1 - green, yellow = Step(l, 475, 515);
                double v;
                if (r <= g && r <= b) v = r + (g <= b ? (g - r) * cyan + (b - g) * blue : (b - r) * cyan + (g - b) * green);
                else if (g <= r && g <= b) v = g + (r <= b ? (r - g) * magenta + (b - r) * blue : (b - g) * magenta + (r - b) * red);
                else v = b + (r <= g ? (r - b) * yellow + (g - r) * green : (g - b) * yellow + (r - g) * red);
                s[i] = Math.Max(Floor, Math.Min(0.999, v));
            }
            return s;
        }

        static double[][] SpectrumOf(int rgb, double[] lin)
        {
            lock (_specLock)
            {
                InitSpectral();
                double[][] e;
                if (_spec.TryGetValue(rgb, out e)) return e;
                var refl = Reflectance(lin[0], lin[1], lin[2]);
                e = new[] { refl, SpecToRgb(refl) };
                _spec[rgb] = e;
                return e;
            }
        }

        /// <summary>
        /// Couleur perçue d'un mélange Full Spectrum : 75 % mélange « matière » de Kubelka-Munk (filaments translucides :
        /// la lumière traverse plusieurs couches) et 25 % mélange optique des fines couches vues de loin.
        /// </summary>
        public static int Mix(List<Spool> sp, int[] idx, int[] pct)
        {
            int raw = MixRaw(sp, idx, pct);
            return idx.Length < 2 ? raw : KitCorrect(sp, idx, pct, raw);
        }

        static int MixRaw(List<Spool> sp, int[] idx, int[] pct)
        {
            if (idx.Length == 1) return sp[idx[0]].Rgb & 0xFFFFFF;   // bobine pure : sa couleur exacte
            var add = new double[3]; var ks = new double[NB]; var resid = new double[3];
            var wk = new double[idx.Length];
            double tw = 0;
            for (int k = 0; k < idx.Length; k++)
            {
                int c0 = sp[idx[k]].Rgb & 0xFFFFFF;
                double y = 0.2126 * Lin((c0 >> 16) & 255) + 0.7152 * Lin((c0 >> 8) & 255) + 0.0722 * Lin(c0 & 255);
                int hi = Math.Max((c0 >> 16) & 255, Math.Max((c0 >> 8) & 255, c0 & 255)), lo = Math.Min((c0 >> 16) & 255, Math.Min((c0 >> 8) & 255, c0 & 255));
                wk[k] = pct[k] * Math.Max(0.05, 1 - LightWeak * y * y) * (1 + VividStrong * (hi - lo) / 255.0);
                tw += wk[k];
            }
            for (int k = 0; k < idx.Length; k++)
            {
                int rgb = sp[idx[k]].Rgb & 0xFFFFFF; double w = wk[k] / tw;
                double[] c = { Lin((rgb >> 16) & 255), Lin((rgb >> 8) & 255), Lin(rgb & 255) };
                var e = SpectrumOf(rgb, c);
                for (int i = 0; i < NB; i++) { double R = e[0][i]; ks[i] += w * (1 - R) * (1 - R) / (2 * R); }
                for (int j = 0; j < 3; j++) { add[j] += w * c[j]; resid[j] += w * (c[j] - e[1][j]); }
            }
            var mixed = new double[NB];
            for (int i = 0; i < NB; i++) mixed[i] = 1 + ks[i] - Math.Sqrt(ks[i] * ks[i] + 2 * ks[i]);
            double[] km;
            lock (_specLock) km = SpecToRgb(mixed);
            int[] o = new int[3];
            for (int j = 0; j < 3; j++) o[j] = Srgb(OpticalShare * add[j] + (1 - OpticalShare) * Math.Max(0, Math.Min(1, km[j] + resid[j])));
            return (o[0] << 16) | (o[1] << 8) | o[2];
        }

        /// <summary>
        /// Calage du modèle sur un nuancier imprimé (lignes « édition code i:pct,j:pct r,g,b », couleurs relevées sur les photos
        /// du nuancier officiel Snapmaker) : écart moyen avec les réglages actuels, puis meilleurs réglages trouvés.
        /// </summary>
        public static string Calibrate(string refFile)
        {
            var rows = new List<string[]>();
            foreach (var line in File.ReadAllLines(refFile))
            {
                var p = line.Trim().Split(' ');
                if (p.Length == 4) rows.Add(p);
            }
            var eds = rows.Select(r => r[0]).Distinct().ToList();
            var spools = new Dictionary<string, List<Spool>>();
            foreach (var ed in eds)
            {
                var l = new List<Spool>();
                for (int k = 1; k <= 4; k++)
                {
                    var r = rows.First(x => x[0] == ed && x[2] == k + ":100");
                    var c = r[3].Split(',').Select(int.Parse).ToArray();
                    l.Add(new Spool((c[0] << 16) | (c[1] << 8) | c[2], "F" + k));
                }
                spools[ed] = l;
            }
            var mixes = rows.Where(r => !r[2].EndsWith(":100")).ToList();
            Func<string, double[]> err = delegate (string detail)
            {
                lock (_specLock) _spec.Clear();
                double sum = 0, max = 0, sum3 = 0; int n3 = 0;
                foreach (var r in mixes)
                {
                    var parts = r[2].Split(',');
                    var idx = parts.Select(s => int.Parse(s.Split(':')[0]) - 1).ToArray();
                    var pct = parts.Select(s => int.Parse(s.Split(':')[1])).ToArray();
                    var c = r[3].Split(',').Select(int.Parse).ToArray();
                    int want = (c[0] << 16) | (c[1] << 8) | c[2];
                    int got = MixRaw(spools[r[0]], idx, pct);
                    double[] a = MachineStore.Lab(want), b = MachineStore.Lab(got);
                    double d = Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2]));
                    sum += d; max = Math.Max(max, d);
                    if (idx.Length > 2) { sum3 += d; n3++; }
                }
                return new[] { sum / mixes.Count, max, n3 > 0 ? sum3 / n3 : 0 };
            };
            var sb = new StringBuilder();
            double o0 = OpticalShare, f0 = Floor, w0 = LightWeak;
            var cur = err(null);
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0} mélanges ; réglages actuels (optique {1}, plancher {2}, clair {3}) : ΔE moyen {4:0.0}, max {5:0.0}, 3-4 couleurs {6:0.0}\r\n",
                            mixes.Count, o0, f0, w0, cur[0], cur[1], cur[2]);
            double v0 = VividStrong;
            double best = double.MaxValue; double bo = o0, bf = f0, bw = w0, bv = v0; double[] be = cur;
            foreach (double o in new[] { 0.0, 0.1, 0.2, 0.3, 0.4, 0.5 })
                foreach (double f in new[] { 0.002, 0.005, 0.01, 0.02, 0.04, 0.07 })
                    foreach (double w in new[] { 0.0, 0.3, 0.6 })
                        foreach (double v in new[] { 0.0, 0.5, 1.0, 2.0, 3.0, 5.0 })
                        {
                            OpticalShare = o; Floor = f; LightWeak = w; VividStrong = v;
                            var e = err(null);
                            if (e[0] < best) { best = e[0]; bo = o; bf = f; bw = w; bv = v; be = e; }
                        }
            sb.AppendFormat(CultureInfo.InvariantCulture, "meilleurs réglages : optique {0}, plancher {1}, clair {2}, vif {3} : ΔE moyen {4:0.0}, max {5:0.0}, 3-4 couleurs {6:0.0}\r\n",
                            bo, bf, bw, bv, be[0], be[1], be[2]);
            OpticalShare = bo; Floor = bf; LightWeak = bw; VividStrong = bv;
            lock (_specLock) _spec.Clear();
            foreach (var r in mixes)
            {
                var parts = r[2].Split(',');
                var idx = parts.Select(s => int.Parse(s.Split(':')[0]) - 1).ToArray();
                var pct = parts.Select(s => int.Parse(s.Split(':')[1])).ToArray();
                var c = r[3].Split(',').Select(int.Parse).ToArray();
                int want = (c[0] << 16) | (c[1] << 8) | c[2];
                int got = MixRaw(spools[r[0]], idx, pct);
                double[] a = MachineStore.Lab(want), b = MachineStore.Lab(got);
                double d = Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2]));
                sb.AppendFormat(CultureInfo.InvariantCulture, "  {0} {1,-5} {2,-16} imprimé {3}  calculé {4}  ΔE {5:0}\r\n", r[0], r[1], r[2], ColorExport.Hex(want), ColorExport.Hex(got), d);
            }
            OpticalShare = o0; Floor = f0; LightWeak = w0; VividStrong = v0;
            lock (_specLock) _spec.Clear();
            return sb.ToString();
        }

        // ---- nuancier officiel du kit « PLA Full Spectrum » de Snapmaker (wiki « Full Spectrum Color Reference ») ----
        /// <summary>Bobines des 2 kits officiels : codes hex de Snapmaker (wiki, Table 1 ; filaments_colours.json de Snapmaker Orca).</summary>
        public static readonly string[][] Kits = {
            new[] { "Kit Full Spectrum blanc (Snapmaker)", "#00C3FF=PLA Full Spectrum cyan,#F54399=PLA Full Spectrum magenta,#FAE727=PLA Full Spectrum jaune,#F5F4F2=PLA Full Spectrum blanc" },
            new[] { "Kit Full Spectrum gris (Snapmaker)", "#08ABFB=PLA Full Spectrum cyan,#D93B90=PLA Full Spectrum magenta,#F9ED3D=PLA Full Spectrum jaune,#9199A4=PLA Full Spectrum gris" } };
        static readonly int[][] KitHex = { new[] { 0x00C3FF, 0xF54399, 0xFAE727, 0xF5F4F2 }, new[] { 0x08ABFB, 0xD93B90, 0xF9ED3D, 0x9199A4 } };
        // couleurs relevées sur les photos des 2 × 39 pastilles imprimées par Snapmaker (même lumière, même appareil) :
        // « édition code bobine:% r,g,b » ; bobines 1 cyan, 2 magenta, 3 jaune, 4 blanc (édition W) ou gris (édition G)
        const string KitPhotos =
            "W A1 1:100 0,135,203|W A2 2:100 238,0,108|W A3 3:100 238,187,0|W A4 4:100 218,218,218|W A6 2:20,3:80 238,119,11|W A8 2:33,3:67 237,104,21|" +
            "W A9 2:50,3:50 235,87,28|W A10 2:67,3:33 234,69,37|W A12 2:80,3:20 230,55,54|W A15 2:80,4:20 241,5,125|W A17 2:67,4:33 245,52,141|W A18 2:50,4:50 248,81,158|" +
            "W A20 2:20,4:80 245,139,186|W A22 2:33,4:67 246,108,172|W A24 1:20,2:80 133,49,123|W A26 1:33,2:67 105,54,132|W A27 1:50,2:50 77,63,146|W A28 1:67,2:33 47,81,164|" +
            "W A30 1:80,2:20 0,97,179|W A33 1:80,4:20 0,143,205|W A35 1:67,4:33 0,157,210|W A36 1:50,4:50 0,169,215|W A37 1:33,4:67 0,181,218|W A39 1:20,4:80 99,194,221|" +
            "W A42 3:20,4:80 234,207,71|W A44 3:33,4:67 232,201,16|W A45 3:50,4:50 233,196,0|W A46 3:67,4:33 232,191,0|W A48 3:80,4:20 232,189,0|W A51 1:20,3:80 75,147,0|" +
            "W A53 1:33,3:67 13,137,1|W A54 1:50,3:50 0,128,30|W A55 1:67,3:33 0,127,62|W A57 1:80,3:20 0,121,85|W A70 1:34,2:33,3:33 86,82,45|W A62 1:34,2:33,4:33 106,94,167|" +
            "W A94 1:34,3:33,4:33 17,152,59|W A83 2:34,3:33,4:33 226,104,44|W A155 1:25,2:25,3:25,4:25 103,97,63|G A1 1:100 0,187,238|G A2 2:100 238,24,125|G A3 3:100 252,212,0|" +
            "G A4 4:100 153,155,156|G A6 2:20,3:80 248,114,39|G A8 2:33,3:67 245,91,48|G A9 2:50,3:50 238,79,59|G A10 2:67,3:33 240,68,71|G A12 2:80,3:20 236,61,85|" +
            "G A15 2:80,4:20 193,43,116|G A17 2:67,4:33 179,56,120|G A18 2:50,4:50 178,79,136|G A20 2:20,4:80 157,111,145|G A22 2:33,4:67 170,99,144|G A24 1:20,2:80 155,82,153|" +
            "G A26 1:33,2:67 126,88,160|G A27 1:50,2:50 92,96,171|G A28 1:67,2:33 57,109,184|G A30 1:80,2:20 0,127,201|G A33 1:80,4:20 0,156,208|G A35 1:67,4:33 0,161,202|" +
            "G A36 1:50,4:50 12,161,192|G A37 1:33,4:67 55,148,173|G A39 1:20,4:80 92,147,165|G A42 3:20,4:80 162,152,85|G A44 3:33,4:67 160,146,54|G A45 3:50,4:50 202,179,34|" +
            "G A46 3:67,4:33 201,174,0|G A48 3:80,4:20 217,184,0|G A51 1:20,3:80 137,191,14|G A53 1:33,3:67 119,188,52|G A54 1:50,3:50 63,168,75|G A55 1:67,3:33 35,160,95|" +
            "G A57 1:80,3:20 0,163,127|G A70 1:34,2:33,3:33 120,108,95|G A62 1:34,2:33,4:33 105,107,169|G A94 1:34,3:33,4:33 101,169,89|G A83 2:34,3:33,4:33 203,97,76|G A155 1:25,2:25,3:25,4:25 130,118,103";
        static readonly Dictionary<int, int> _kitRole = new Dictionary<int, int>();
        static Dictionary<string, List<double[]>> _kitDelta;   // « édition|bobines » → points { part de la 1re bobine, Δr, Δg, Δb }

        static double De(double[] a, double[] b) { return Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2])); }
        static int Rgb3(string s) { var c = s.Split(',').Select(int.Parse).ToArray(); return (c[0] << 16) | (c[1] << 8) | c[2]; }

        /// <summary>Bobine d'un kit officiel : édition × 4 + rôle (0 cyan, 1 magenta, 2 jaune, 3 blanc ou gris), −1 sinon.</summary>
        static int KitRole(int rgb)
        {
            rgb &= 0xFFFFFF;
            lock (_kitRole)
            {
                int v;
                if (_kitRole.TryGetValue(rgb, out v)) return v;
                v = -1; double best = 6.5;
                var a = MachineStore.Lab(rgb);
                for (int e = 0; e < KitHex.Length; e++)
                    for (int r = 0; r < 4; r++)
                    {
                        double d = De(a, MachineStore.Lab(KitHex[e][r]));
                        if (d < best) { best = d; v = e * 4 + r; }
                    }
                _kitRole[rgb] = v;
                return v;
            }
        }

        /// <summary>True si toutes les bobines en service sont celles d'un kit Full Spectrum officiel.</summary>
        public static bool IsKit(Machine m)
        {
            bool any = false;
            for (int i = 0; i < m.Spools.Count; i++) { if (!m.CanUse(i)) continue; if (KitRole(m.Spools[i].Rgb) < 0) return false; any = true; }
            return any;
        }

        /// <summary>Écart entre les pastilles imprimées par Snapmaker et le modèle calculé sur les mêmes photos.</summary>
        static Dictionary<string, List<double[]>> KitDeltas()
        {
            lock (_kitRole)
            {
                if (_kitDelta != null) return _kitDelta;
                var d = new Dictionary<string, List<double[]>>();
                var rows = KitPhotos.Split('|').Select(x => x.Split(' ')).ToList();
                foreach (var ed in new[] { "W", "G" })
                {
                    var pures = new List<Spool>();
                    for (int k = 1; k <= 4; k++) pures.Add(new Spool(Rgb3(rows.First(x => x[0] == ed && x[2] == k + ":100")[3]), "F" + k));
                    foreach (var r in rows.Where(x => x[0] == ed && !x[2].EndsWith(":100")))
                    {
                        var parts = r[2].Split(',');
                        var idx = parts.Select(s => int.Parse(s.Split(':')[0]) - 1).ToArray();
                        var pct = parts.Select(s => int.Parse(s.Split(':')[1])).ToArray();
                        Array.Sort(idx, pct);
                        int model = MixRaw(pures, idx, pct), photo = Rgb3(r[3]);
                        string key = ed + "|" + string.Join("", idx);
                        List<double[]> l;
                        if (!d.TryGetValue(key, out l)) d[key] = l = new List<double[]>();
                        l.Add(new double[] { pct[0] / (double)pct.Sum(), ((photo >> 16) & 255) - ((model >> 16) & 255),
                                             ((photo >> 8) & 255) - ((model >> 8) & 255), (photo & 255) - (model & 255) });
                    }
                }
                foreach (var l in d.Values) l.Sort((x, y) => x[0].CompareTo(y[0]));
                _kitDelta = d;
                return d;
            }
        }

        /// <summary>
        /// Bobines d'un kit officiel : la couleur calculée est corrigée de l'écart mesuré sur le nuancier imprimé par Snapmaker
        /// (pastilles exactes à 20/33/50/67/80 %, interpolé entre elles ; trios et quatuor autour des parts égales).
        /// </summary>
        static int KitCorrect(List<Spool> sp, int[] idx, int[] pct, int rgb)
        {
            int n = idx.Length;
            if (n < 2 || n > 4) return rgb;
            var roles = new int[n]; int ed = -1;
            for (int k = 0; k < n; k++)
            {
                int v = KitRole(sp[idx[k]].Rgb);
                if (v < 0) return rgb;
                roles[k] = v % 4;
                if (roles[k] == 3 || ed < 0) ed = v / 4;   // le blanc ou le gris donne l'édition
            }
            if (roles.Distinct().Count() != n) return rgb;
            var r2 = (int[])roles.Clone(); var p2 = pct.Select(x => (double)x).ToArray();
            Array.Sort(r2, p2);
            double tot = p2.Sum();
            if (tot <= 0) return rgb;
            List<double[]> pts;
            if (!KitDeltas().TryGetValue((ed == 0 ? "W" : "G") + "|" + string.Join("", r2), out pts) || pts.Count == 0) return rgb;
            var delta = new double[3];
            if (n == 2)
            {
                double f = p2[0] / tot;
                double[] lo = { 0, 0, 0, 0 }, hi = { 1, 0, 0, 0 };   // bobine pure : écart nul
                foreach (var p in pts) { if (p[0] <= f && p[0] >= lo[0]) lo = p; if (p[0] >= f && p[0] <= hi[0]) hi = p; }
                double t = hi[0] > lo[0] ? (f - lo[0]) / (hi[0] - lo[0]) : 0;
                for (int j = 0; j < 3; j++) delta[j] = lo[j + 1] + t * (hi[j + 1] - lo[j + 1]);
            }
            else
            {
                double s = n == 3 ? 27 : 256;
                foreach (var x in p2) s *= x / tot;
                s = Math.Min(1, s);
                for (int j = 0; j < 3; j++) delta[j] = s * pts[0][j + 1];
            }
            int[] c = { (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255 };
            for (int j = 0; j < 3; j++) c[j] = Math.Max(0, Math.Min(255, (int)Math.Round(c[j] + delta[j])));
            return (c[0] << 16) | (c[1] << 8) | c[2];
        }

        /// <summary>
        /// Palette Full Spectrum complète des bobines en service, construite comme le nuancier officiel de Snapmaker
        /// (39 teintes avec 4 bobines) : bobines pures, chaque paire à 20/33/50/67/80 %, chaque trio à 34/33/33 %, les 4 à 25 %.
        /// Avec plus de bobines : moins de dosages par paire ; teintes quasi identiques retirées ; « max » teintes au plus.
        /// </summary>
        public static List<MixRecipe> Palette(Machine m, int max = 64)
        {
            var use = new List<int>();
            for (int i = 0; i < m.Spools.Count; i++)
                if (m.CanUse(i) && !use.Any(j => (m.Spools[j].Rgb & 0xFFFFFF) == (m.Spools[i].Rgb & 0xFFFFFF))) use.Add(i);
            var list = new List<MixRecipe>();
            foreach (int i in use) list.Add(Make(m, new[] { i }, new[] { 100 }));
            int u = use.Count, pairs = u * (u - 1) / 2;
            int[] ratios = pairs <= 6 ? new[] { 20, 33, 50, 67, 80 } : pairs <= 15 ? new[] { 33, 50, 67 } : new[] { 50 };
            var mixes = new List<MixRecipe>();
            for (int a = 0; a < u; a++)
                for (int b = a + 1; b < u; b++)
                    foreach (int p in ratios) mixes.Add(Make(m, new[] { use[a], use[b] }, new[] { p, 100 - p }));
            if (u <= 5)
                for (int a = 0; a < u; a++)
                    for (int b = a + 1; b < u; b++)
                        for (int c = b + 1; c < u; c++)
                            mixes.Add(Make(m, new[] { use[a], use[b], use[c] }, new[] { 34, 33, 33 }));
            if (u == 4) mixes.Add(Make(m, use.ToArray(), new[] { 25, 25, 25, 25 }));
            foreach (var r in mixes)
                if (!list.Any(x => De(x.Lab, r.Lab) < 2.5)) list.Add(r);
            if (list.Count > max)
            {
                // trop de teintes : on garde les bobines pures puis, une à une, la teinte la plus éloignée des autres
                var keep = list.Take(u).ToList(); var rest = list.Skip(u).ToList();
                while (keep.Count < max && rest.Count > 0)
                {
                    MixRecipe best = null; double bd = -1;
                    foreach (var r in rest) { double d = keep.Min(x => De(x.Lab, r.Lab)); if (d > bd) { bd = d; best = r; } }
                    keep.Add(best); rest.Remove(best);
                }
                var order = list;
                list = order.Where(x => keep.Contains(x)).ToList();
            }
            return list;
        }

        /// <summary>Test : quelques mélanges classiques à 50/50 (--test-melanges).</summary>
        public static string ClassicMixes()
        {
            var pairs = new[] { new[] { 0xF2C200, 0x1F5FBF }, new[] { 0xFFFF00, 0x0000FF }, new[] { 0xC62828, 0x1F5FBF }, new[] { 0xC62828, 0x2E8B3A },
                                new[] { 0xC62828, 0xF5F5F5 }, new[] { 0x1A1A1A, 0xF5F5F5 }, new[] { 0x0090D4, 0xE0007E }, new[] { 0xE0007E, 0xFFE000 },
                                new[] { 0x0090D4, 0xFFE000 }, new[] { 0x9D432C, 0xFFFFFF }, new[] { 0xE8DBB7, 0x9D432C } };
            var sb = new StringBuilder();
            foreach (var p in pairs)
            {
                var l = new List<Spool> { new Spool(p[0], ""), new Spool(p[1], "") };
                foreach (int a in new[] { 70, 50, 30 })
                {
                    int m = Mix(l, new[] { 0, 1 }, new[] { a, 100 - a });
                    sb.AppendFormat(CultureInfo.InvariantCulture, "{0} {1}% + {2} → {3} ({4})   ", ColorExport.Hex(p[0]), a, ColorExport.Hex(p[1]), ColorExport.Hex(m), MachineStore.ColorWord(m));
                }
                sb.AppendLine();
            }
            return sb.ToString();
        }

        static MixRecipe Make(Machine m, int[] idx, int[] pct)
        {
            var r = new MixRecipe { Idx = idx, Pct = pct, Rgb = Mix(m.Spools, idx, pct) };
            r.Lab = MachineStore.Lab(r.Rgb);
            return r;
        }

        /// <summary>Toutes les teintes atteignables avec les bobines de la machine.</summary>
        public static List<MixRecipe> Gamut(Machine m)
        {
            var list = new List<MixRecipe>();
            int n = m.Spools.Count;
            for (int i = 0; i < n; i++) if (m.CanUse(i)) list.Add(Make(m, new[] { i }, new[] { 100 }));
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    if (m.Spools[i].Rgb == m.Spools[j].Rgb || !m.CanUse(i) || !m.CanUse(j)) continue;
                    for (int a = 15; a <= 85; a += 5) list.Add(Make(m, new[] { i, j }, new[] { a, 100 - a }));
                }
            int step = m.Usable > 8 ? 10 : 5;
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                    for (int k = j + 1; k < n; k++)
                        if (m.CanUse(i) && m.CanUse(j) && m.CanUse(k))
                        for (int a = 15; a <= 70; a += step)
                            for (int b = 15; b <= 70; b += step)
                            {
                                int c = 100 - a - b;
                                if (c < 15 || c > 70) continue;
                                list.Add(Make(m, new[] { i, j, k }, new[] { a, b, c }));
                            }
            return list;
        }

        /// <summary>Mélange le plus proche d'une couleur voulue (un peu favorable aux mélanges simples).</summary>
        public static MixRecipe Closest(int target, List<MixRecipe> gamut, out double deltaE)
        {
            double[] t = MachineStore.Lab(target);
            MixRecipe best = null; double bestCost = double.MaxValue; deltaE = 0;
            foreach (var r in gamut)
            {
                double d = Math.Sqrt((t[0] - r.Lab[0]) * (t[0] - r.Lab[0]) + (t[1] - r.Lab[1]) * (t[1] - r.Lab[1]) + (t[2] - r.Lab[2]) * (t[2] - r.Lab[2]));
                double cost = d + (r.Idx.Length - 1) * 1.5;
                if (cost < bestCost) { bestCost = cost; best = r; deltaE = d; }
            }
            return best;
        }

        /// <summary>
        /// Proposition « mélange » : on garde les vraies couleurs voulues (Targets, envoyées au slicer),
        /// et la palette affichée devient la couleur estimée du mélange de bobines le plus proche.
        /// </summary>
        public static ColorScheme MixToSpools(ColorScheme original, Machine m, List<MixRecipe> gamut)
        {
            var s = original.Clone();
            s.Original = original;
            s.Slots = false; s.Mixed = true; s.MachineName = m.Name;
            s.Targets = new List<int>(original.Palette);
            s.Recipes = new List<string>(); s.Mixes = new List<MixRecipe>(); s.MixError = new List<double>();
            var hard = new List<string>();
            int mixes = 0;
            for (int i = 0; i < original.Palette.Count; i++)
            {
                double d;
                var r = Closest(original.Palette[i], gamut, out d);
                s.Palette[i] = r.Rgb;
                s.Recipes.Add(r.Text(m)); s.Mixes.Add(r); s.MixError.Add(d);
                if (r.Idx.Length > 1) mixes++;
                if (d > HardDeltaE)
                    hard.Add(i < original.ColorNames.Count && original.ColorNames[i].Length > 0 ? original.ColorNames[i] : ColorExport.Hex(original.Palette[i]));
            }
            s.Description = (string.IsNullOrEmpty(original.Description) ? "" : original.Description + " ") +
                            "Full Spectrum : " + mixes + " teinte(s) mélangée(s) à partir des bobines." +
                            (hard.Count > 0 ? " Difficile avec ces bobines : " + string.Join(", ", hard) + " (" + MissingAdvice(s, m) + ")." : "");
            return s;
        }

        /// <summary>Écart (ΔE) au-delà duquel la couleur voulue n'est pas vraiment atteignable avec les bobines.</summary>
        public const double HardDeltaE = 15;

        /// <summary>Conseil : quelle bobine charger pour obtenir les couleurs difficiles.</summary>
        public static string MissingAdvice(ColorScheme s, Machine m)
        {
            if (s.MixError == null || s.Targets == null) return "";
            var want = new List<string>();
            for (int i = 0; i < s.Targets.Count && i < s.MixError.Count; i++)
                if (s.MixError[i] > HardDeltaE)
                {
                    string nm = MachineStore.ColorWord(s.Targets[i]);
                    if (!want.Contains(nm)) want.Add(nm);
                }
            return want.Count == 0 ? "" : "charge une bobine " + string.Join(" ou ", want) + " pour les obtenir";
        }

        /// <summary>
        /// Dégradés variés entre les bobines (paires et trios, la plus foncée au départ) : chaque palier est un mélange
        /// Full Spectrum (100 %, 85/15, 70/30… 100 %). Formes : à plat, vagues, zigzag, spirale, biais, tout autour, bandes,
        /// pied fondu, du centre vers le bord, ombré, chevrons, sommet fondu, inversé, mosaïque — calculées pièce par pièce.
        /// Une pièce plate (plaque, lettre couchée) prend ses dégradés vue de dessus.
        /// </summary>
        public static List<ColorScheme> Gradients(Segmentation seg, Machine m, int steps, int count, IList<int> chosen = null, IList<int> sizes = null)
        {
            var res = new List<ColorScheme>();
            if (seg == null || m == null) return res;
            var use = Enumerable.Range(0, m.Spools.Count).Where(i => m.CanUse(i)).ToList();
            // bobines choisies par la personne (v2.32) ; sinon toutes celles utilisables
            var pool = chosen == null ? use : chosen.Where(i => use.Contains(i)).Distinct().ToList();
            if (pool.Count < 2) pool = use;
            if (pool.Count < 2) return res;
            steps = Math.Max(3, Math.Min(30, steps));
            Func<int, double[]> lab = i => MachineStore.Lab(m.Spools[i].Rgb);
            Func<int, int, double> dE = (i, j) => { double[] a = lab(i), b = lab(j); return Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2])); };
            // couleurs : groupes de 2, 3, 4… bobines bien différentes, du plus foncé au plus clair
            var want = (sizes ?? new[] { 2, 3 }).Where(z => z >= 2 && z <= pool.Count).Distinct().OrderBy(z => z).ToList();
            if (want.Count == 0) want.Add(2);
            var bySize = new List<List<int[]>>();
            foreach (int z in want)
            {
                var lst = new List<int[]>();
                foreach (var comb in Combos(pool, z))
                {
                    var o = comb.OrderBy(i => lab(i)[0]).ToArray();
                    bool ok = true;
                    for (int q = 0; q + 1 < o.Length && ok; q++) if (dE(o[q], o[q + 1]) < 8) ok = false;
                    if (ok) lst.Add(o);
                    if (lst.Count >= 300) break;
                }
                bySize.Add(lst.OrderByDescending(o => { double sum = 0; for (int q = 0; q + 1 < o.Length; q++) sum += dE(o[q], o[q + 1]); return sum; }).ToList());
            }
            var sets = new List<int[]>();
            for (int i = 0; i < bySize.Max(l => l.Count); i++) foreach (var l in bySize) if (i < l.Count) sets.Add(l[i]);
            if (sets.Count == 0) return res;

            // repère de chaque triangle dans SA pièce : hauteur, largeur, profondeur, angle autour, distance au centre
            int n = seg.TriangleCount, pieces = Math.Max(1, seg.ClusterCount);
            var u = new float[n]; var v = new float[n]; var xf = new float[n]; var an = new float[n]; var rd = new float[n];
            var flat = new bool[pieces]; var rmax = new float[pieces];
            Func<int, int> pc = t => seg.TriCluster == null ? 0 : Math.Min(pieces - 1, seg.TriCluster[t]);
            Func<int, int, float> lo = (k, a) => seg.ClusterBox != null ? seg.ClusterBox[k * 6 + a] : a == 0 ? seg.MinX : a == 1 ? seg.MinY : seg.MinZ;
            Func<int, int, float> hi = (k, a) => seg.ClusterBox != null ? seg.ClusterBox[k * 6 + 3 + a] : a == 0 ? seg.MaxX : a == 1 ? seg.MaxY : seg.MaxZ;
            Func<float, float, float, float> nf = (x, l, h) => h - l > 1e-6f ? Math.Max(0f, Math.Min(1f, (x - l) / (h - l))) : 0.5f;
            for (int k = 0; k < pieces; k++) flat[k] = hi(k, 2) - lo(k, 2) < 0.35f * Math.Max(hi(k, 0) - lo(k, 0), hi(k, 1) - lo(k, 1));
            for (int t = 0; t < n; t++)
            {
                int k = pc(t);
                float x = seg.Cen[t * 3], y = seg.Cen[t * 3 + 1], z = seg.Cen[t * 3 + 2];
                float zf = nf(z, lo(k, 2), hi(k, 2)), yf = nf(y, lo(k, 1), hi(k, 1));
                xf[t] = nf(x, lo(k, 0), hi(k, 0));
                float dx = x - (lo(k, 0) + hi(k, 0)) / 2, dy = y - (lo(k, 1) + hi(k, 1)) / 2, dz = z - (lo(k, 2) + hi(k, 2)) / 2;
                an[t] = (float)((Math.Atan2(dy, dx) + Math.PI) / (2 * Math.PI));
                rd[t] = (float)Math.Sqrt(dx * dx + dy * dy + (flat[k] ? 0 : dz * dz));
                rmax[k] = Math.Max(rmax[k], rd[t]);
                u[t] = flat[k] ? yf : zf;           // sens principal : la hauteur (vue de dessus pour une pièce plate)
                v[t] = flat[k] ? xf[t] : an[t];     // sens secondaire : le tour de l'objet (la largeur pour une pièce plate)
            }
            for (int t = 0; t < n; t++) { float r0 = rmax[pc(t)]; rd[t] = r0 > 1e-6f ? rd[t] / r0 : 0; }
            Func<double, double> tri = x => { double f = x - Math.Floor(x); return 1 - Math.Abs(2 * f - 1); };
            Func<double, double> c01 = x => x < 0 ? 0 : x > 1 ? 1 : x;
            Func<int, double> mosaic = t => { if (seg.TriPatch == null) return u[t]; uint h = (uint)seg.TriPatch[t] * 2654435761u; return ((h >> 8) & 0xFFFF) / 65535.0; };
            var pats = new List<Tuple<string, string, Func<int, double>>>
            {
                Tuple.Create("à plat", "bandes bien droites, de bas en haut", (Func<int, double>)(t => u[t])),
                Tuple.Create("en vagues", "les bandes ondulent tout autour", (Func<int, double>)(t => u[t] * 0.8 + 0.2 * (0.5 + 0.5 * Math.Sin(2 * Math.PI * v[t] * 4)))),
                Tuple.Create("en zigzag", "les bandes font des dents de scie tout autour", (Func<int, double>)(t => u[t] * 0.8 + 0.2 * tri(v[t] * 6))),
                Tuple.Create("en spirale", "les couleurs montent en tournant, comme un ruban", (Func<int, double>)(t => tri(u[t] * 2 + v[t]))),
                Tuple.Create("en biais", "bandes inclinées", (Func<int, double>)(t => c01(u[t] * 0.7 + xf[t] * 0.3))),
                Tuple.Create("tout autour", "la couleur change en faisant le tour de l'objet", (Func<int, double>)(t => tri(an[t]))),
                Tuple.Create("en bandes", "la couleur monte, redescend et remonte", (Func<int, double>)(t => tri(u[t] * 1.5))),
                Tuple.Create("pied fondu", "fondu sur le bas, couleur unie au-dessus", (Func<int, double>)(t => c01(u[t] * 2.5))),
                Tuple.Create("du centre vers le bord", "la couleur part du cœur de l'objet", (Func<int, double>)(t => rd[t])),
                Tuple.Create("ombré", "suit les formes : dessus clair, dessous foncé", (Func<int, double>)(t => 0.5 + 0.5 * seg.Nor[t * 3 + 2])),
                Tuple.Create("en chevrons", "bandes en V", (Func<int, double>)(t => u[t] * 0.75 + 0.25 * Math.Abs(2 * xf[t] - 1))),
                Tuple.Create("sommet fondu", "couleur unie, fondu vers le haut", (Func<int, double>)(t => c01((u[t] - 0.55) / 0.45))),
                Tuple.Create("inversé", "clair en bas, foncé en haut", (Func<int, double>)(t => 1 - u[t])),
                Tuple.Create("mosaïque", "chaque zone du modèle prend une nuance, comme un vitrail", (Func<int, double>)mosaic)
            };
            // chaque forme avec des couleurs différentes, à tour de rôle, sans jamais répéter la même combinaison
            var done = new HashSet<string>();
            for (int round = 0; round < sets.Count && res.Count < count; round++)
                for (int p = 0; p < pats.Count && res.Count < count; p++)
                {
                    var sp = sets[(p + round) % sets.Count];
                    string key = p + ":" + string.Join(",", sp);
                    if (!done.Add(key)) continue;
                    res.Add(GradientScheme(seg, m, sp, Math.Min(30, Math.Max(steps, 2 * sp.Length - 1)), pats[p].Item1, pats[p].Item2, pats[p].Item3));
                }
            return res;
        }

        /// <summary>Toutes les combinaisons de k bobines prises dans pool (ordre conservé).</summary>
        static IEnumerable<int[]> Combos(List<int> pool, int k)
        {
            if (k < 1 || k > pool.Count) yield break;
            var idx = new int[k];
            for (int i = 0; i < k; i++) idx[i] = i;
            while (true)
            {
                yield return idx.Select(i => pool[i]).ToArray();
                int p = k - 1;
                while (p >= 0 && idx[p] == pool.Count - k + p) p--;
                if (p < 0) yield break;
                idx[p]++;
                for (int q = p + 1; q < k; q++) idx[q] = idx[q - 1] + 1;
            }
        }

        /// <summary>Un dégradé : paliers de mélange le long des bobines sp (2 ou 3), posés selon f(triangle) entre 0 et 1.</summary>
        static ColorScheme GradientScheme(Segmentation seg, Machine m, int[] sp, int steps, string shape, string about, Func<int, double> f)
        {
            var names = sp.Select(i => m.Spools[i].Name).ToList();
            var s = new ColorScheme { Name = "Dégradé " + shape + " : " + string.Join(" → ", names), Source = "Full Spectrum", Refine = false };
            s.Recipes = new List<string>(); s.Mixes = new List<MixRecipe>(); s.MixError = new List<double>();
            int segs = sp.Length - 1; string last = null;
            for (int k = 0; k < steps; k++)
            {
                double pos = (double)k / (steps - 1) * segs;
                int g = Math.Min(segs - 1, (int)Math.Floor(pos));
                int r = (int)(Math.Round((1 - (pos - g)) * 100 / 5) * 5);   // part de la bobine sp[g]
                if (r > 0 && r < 15) r = r < 8 ? 0 : 15;
                if (r > 85 && r < 100) r = r > 92 ? 100 : 85;
                int a = sp[g], b = sp[g + 1];
                int[] idx = r == 100 ? new[] { a } : r == 0 ? new[] { b } : new[] { a, b };
                int[] pct = r == 100 || r == 0 ? new[] { 100 } : new[] { r, 100 - r };
                string key = string.Join(",", idx) + ":" + string.Join(",", pct);
                if (key == last) continue;
                last = key;
                var rec = new MixRecipe { Idx = idx, Pct = pct, Rgb = Mix(m.Spools, idx, pct) };
                s.Mixes.Add(rec); s.MixError.Add(0); s.Palette.Add(rec.Rgb); s.Recipes.Add(rec.Text(m));
                s.ColorNames.Add(idx.Length == 1 ? m.Spools[idx[0]].Name
                    : pct[0].ToString(CultureInfo.InvariantCulture) + " % " + m.Spools[a].Name + " + " + pct[1].ToString(CultureInfo.InvariantCulture) + " % " + m.Spools[b].Name);
            }
            int c = s.Palette.Count;
            s.Labels = new byte[seg.TriangleCount];
            for (int t = 0; t < s.Labels.Length; t++)
            {
                double x = f(t);
                if (double.IsNaN(x)) x = 0;
                s.Labels[t] = (byte)Math.Max(0, Math.Min(c - 1, (int)(x * c)));
            }
            s.Mixed = true; s.Targets = new List<int>(s.Palette); s.MachineName = m.Name;
            s.Description = "Dégradé " + shape + " (" + about + "), " + c + " paliers : " + string.Join(" → ", names) + ".";
            return s;
        }

        /// <summary>
        /// Couleurs uniques : tout l'objet d'une seule couleur (rouge, bleu, vert…). Bobines pures d'abord, puis, avec les mélanges,
        /// les teintes de la gamme les plus différentes les unes des autres.
        /// </summary>
        public static List<ColorScheme> UniqueColors(Segmentation seg, Machine m, int count, bool mixing)
        {
            // UNE seule couleur de la tête aux pieds : tout noir, tout rouge, tout bleu… puis les teintes mélangées de la gamme.
            // Pas de trait noir à la base : chaque triangle reçoit la même couleur.
            var res = new List<ColorScheme>();
            if (seg == null || m == null) return res;
            var cands = new List<MixRecipe>();
            foreach (int i in Enumerable.Range(0, m.Spools.Count).Where(i => m.CanUse(i)))
                cands.Add(new MixRecipe { Idx = new[] { i }, Pct = new[] { 100 }, Rgb = m.Spools[i].Rgb });
            if (mixing)
            {
                List<MixRecipe> pal = null;
                try { pal = Palette(m); } catch { }
                if (pal != null)
                {
                    var mixes = pal.Where(r => r.Idx.Length >= 2 && r.Idx.All(i => m.CanUse(i))).ToList();
                    cands.AddRange(ColorExport.Spread(mixes, cands.Select(r => r.Rgb).ToList(), Math.Max(0, count - cands.Count)));
                }
            }
            foreach (var r in cands.Take(count))
            {
                string word = r.Idx.Length == 1 ? m.Spools[r.Idx[0]].Name : MachineStore.ColorWord(r.Rgb);
                var s = new ColorScheme { Name = "Couleur unique : " + word, Source = "Full Spectrum", Refine = false };
                s.Recipes = new List<string> { r.Text(m) }; s.Mixes = new List<MixRecipe> { r }; s.MixError = new List<double> { 0 };
                s.Palette.Add(r.Rgb); s.ColorNames.Add(word);
                s.Labels = new byte[seg.TriangleCount];   // tout à 0 : une seule couleur partout
                s.Mixed = true; s.Targets = new List<int>(s.Palette); s.MachineName = m.Name;
                s.Description = "Tout l'objet d'une seule couleur, de la tête aux pieds : " + (r.Idx.Length == 1 ? "bobine pure" : r.Text(m)) + ".";
                res.Add(s);
            }
            return res;
        }

        /// <summary>
        /// Art libre : des teintes de la gamme Full Spectrum mélangées dans n'importe quel ordre et dans n'importe quel sens
        /// (bandes, vagues, damier, rayons, taches, spirale), sur tout l'objet : pour un pot, un vase, une déco…
        /// </summary>
        public static List<ColorScheme> ArtFree(Segmentation seg, Machine m, int steps, int count)
        {
            var res = new List<ColorScheme>();
            if (seg == null || m == null) return res;
            List<MixRecipe> pal = null;
            try { pal = Palette(m); } catch { }
            if (pal == null) return res;
            pal = pal.Where(r => r.Idx.All(i => m.CanUse(i))).ToList();
            if (pal.Count < 3) return res;
            int n = seg.TriangleCount;
            steps = Math.Max(3, Math.Min(12, steps));
            float sMax = Math.Max(1e-6f, Math.Max(seg.MaxX - seg.MinX, Math.Max(seg.MaxY - seg.MinY, seg.MaxZ - seg.MinZ)));
            var rnd = new Random(12345 + n);
            string[] looks = { "en bandes", "en vagues", "en damier", "en rayons", "en taches", "en spirale", "pop et néon", "glitch", "façon Mondrian", "pois et trame" };
            string[] descs = {
                null, null, null, null, null, null,
                "Pop et néon : grandes bandes horizontales avec les teintes les plus vives de ta gamme. Une couleur par couche : très peu de changements de filament.",
                "Glitch : fond sombre, fines lignes néon et quelques blocs décalés, comme un écran qui bugue. Surtout des bandes horizontales : peu coûteux.",
                "Façon Mondrian : grille de traits noirs, cases blanches, rouges, bleues et jaunes (les teintes les plus proches dans ta gamme). Beaucoup de changements de filament.",
                "Pois et trame : pois de couleur sur un fond, de plus en plus gros vers le haut, comme une trame d'imprimerie. Beaucoup de changements de filament." };
            Func<int, double> sat = q => { int r0 = (q >> 16) & 255, g0 = (q >> 8) & 255, b0 = q & 255; int mx = Math.Max(r0, Math.Max(g0, b0)), mn = Math.Min(r0, Math.Min(g0, b0)); return mx == 0 ? 0 : (mx - mn) / (double)mx * (mx / 255.0); };
            Func<int, double> lum = q => 0.3 * ((q >> 16) & 255) + 0.59 * ((q >> 8) & 255) + 0.11 * (q & 255);
            var vivid = pal.OrderByDescending(q => sat(q.Rgb)).Take(Math.Max(6, pal.Count / 4)).ToList();
            float zr = Math.Max(1e-6f, seg.MaxZ - seg.MinZ);
            Func<double> rv = () => rnd.NextDouble() * 2 - 1;
            Func<double[], double[]> unit = a => { double l = Math.Sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2]); return l < 1e-9 ? new[] { 0.0, 0, 1 } : new[] { a[0] / l, a[1] / l, a[2] / l }; };
            Func<double[], double[], double[]> cross = (a, b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
            for (int k = 0; k < count; k++)
            {
                int c = 3 + rnd.Next(Math.Max(1, steps - 2));
                int look = k % looks.Length;
                List<MixRecipe> cols;
                if (look == 8) { double dd; cols = new[] { 0xF4F4F2, 0x1E1E1E, 0xD32F2F, 0x1F5FBF, 0xF2C200 }.Select(hx => Closest(hx, pal, out dd)).ToList(); }
                else if (look >= 6)
                {
                    cols = ColorExport.Spread(vivid.OrderBy(x => rnd.Next()).ToList(), new List<int>(), look == 9 ? 2 : look == 7 ? Math.Min(4, c) : c).OrderBy(x => rnd.Next()).ToList();
                    if (look == 7) cols.Insert(0, pal.OrderBy(q => lum(q.Rgb)).First());
                    if (look == 9 && cols.Count == 2 && rnd.Next(2) == 0) cols.Reverse();
                }
                else cols = ColorExport.Spread(pal.OrderBy(x => rnd.Next()).ToList(), new List<int>(), c).OrderBy(x => rnd.Next()).ToList();
                if (cols.Count < 2) continue;
                c = cols.Count;
                var d = unit(new[] { rv(), rv(), rv() });
                var d2 = unit(cross(d, Math.Abs(d[2]) < 0.9 ? new[] { 0.0, 0, 1 } : new[] { 1.0, 0, 0 }));
                var d3 = cross(d, d2);
                var dh = unit(new[] { d[0], d[1], 0.0 });
                double f = 1 + rnd.Next(4), ph = rnd.NextDouble();
                // Mondrian : traits verticaux (sur une direction horizontale) et horizontaux, épais d'environ 1,8 mm
                var uL = Enumerable.Range(0, 2 + rnd.Next(3)).Select(i => rnd.NextDouble() * 0.8 - 0.4).ToArray();
                var zL = Enumerable.Range(0, 2 + rnd.Next(3)).Select(i => 0.1 + rnd.NextDouble() * 0.8).ToArray();
                double wu = 0.9 / sMax, wz = 0.9 / zr;
                double sp = Math.Max(4.0, sMax / 14.0);
                var s = new ColorScheme { Name = (look >= 6 ? "Art moderne " : "Art libre ") + looks[look] + " : " + c + " teintes", Source = "Full Spectrum", Refine = false };
                s.Recipes = new List<string>(); s.Mixes = new List<MixRecipe>(); s.MixError = new List<double>();
                foreach (var r in cols) { s.Mixes.Add(r); s.MixError.Add(0); s.Palette.Add(r.Rgb); s.Recipes.Add(r.Text(m)); s.ColorNames.Add(MachineStore.ColorWord(r.Rgb)); }
                s.Labels = new byte[n];
                for (int t = 0; t < n; t++)
                {
                    double x = (seg.Cen[t * 3] - seg.MinX) / sMax - 0.5, y = (seg.Cen[t * 3 + 1] - seg.MinY) / sMax - 0.5, z = (seg.Cen[t * 3 + 2] - seg.MinZ) / sMax - 0.5;
                    double a = x * d[0] + y * d[1] + z * d[2], b = x * d2[0] + y * d2[1] + z * d2[2], e = x * d3[0] + y * d3[1] + z * d3[2];
                    double ang = (Math.Atan2(e, b) + Math.PI) / (2 * Math.PI), val;
                    int idx;
                    switch (look)
                    {
                        case 0: val = a * f + ph; idx = (int)Math.Floor((val - Math.Floor(val)) * c); break;
                        case 1: val = a * f + 0.18 * Math.Sin(2 * Math.PI * (b * 2 + ph)) + ph; idx = (int)Math.Floor((val - Math.Floor(val)) * c); break;
                        case 2: idx = (int)(Math.Floor((a + 1) * f * 2) + Math.Floor((b + 1) * f * 2)); break;
                        case 3: val = ang * (f + 2) + ph; idx = (int)Math.Floor((val - Math.Floor(val)) * c); break;
                        case 4: { long h = (long)Math.Floor((x + 1) * f * 3) * 73856093L ^ (long)Math.Floor((y + 1) * f * 3) * 19349663L ^ (long)Math.Floor((z + 1) * f * 3) * 83492791L; idx = (int)(Math.Abs(h) % c); break; }
                        case 5: val = ang + a * f + ph; idx = (int)Math.Floor((val - Math.Floor(val)) * c); break;
                        case 6:
                        {
                            double zf6 = (seg.Cen[t * 3 + 2] - seg.MinZ) / zr; int nb = c * (f > 2 ? 2 : 1);
                            idx = (int)Math.Floor(zf6 * nb) + (int)(ph * c); break;
                        }
                        case 7:
                        {
                            double zf7 = (seg.Cen[t * 3 + 2] - seg.MinZ) / zr; int row = (int)Math.Floor(zf7 * (36 + f * 6));
                            uint hv = (uint)(row * 73856093) ^ (uint)(k * 19349663); hv *= 2654435761u;
                            double hr = (hv % 1000u) / 1000.0, u7 = x * dh[0] + y * dh[1];
                            if (hr < 0.68) idx = 0;
                            else if (hr < 0.9) idx = 1 + (int)((hv / 1000u) % (uint)(c - 1));
                            else idx = u7 > (((hv >> 8) % 100u) / 100.0 - 0.5) * 0.6 ? 1 + (int)((hv >> 4) % (uint)(c - 1)) : 0;
                            break;
                        }
                        case 8:
                        {
                            double zf8 = (seg.Cen[t * 3 + 2] - seg.MinZ) / zr, u8 = x * dh[0] + y * dh[1];
                            if (uL.Any(q => Math.Abs(u8 - q) < wu) || zL.Any(q => Math.Abs(zf8 - q) < wz)) idx = 1;
                            else
                            {
                                int iu = uL.Count(q => u8 > q), iz = zL.Count(q => zf8 > q);
                                uint hm = (uint)(iu * 73856093) ^ (uint)(iz * 19349663) ^ (uint)(k * 83492791); hm *= 2654435761u;
                                int pick = (int)((hm >> 24) % 10u);
                                idx = pick < 6 ? 0 : 2 + pick % 3;
                            }
                            break;
                        }
                        default:
                        {
                            double zf9 = (seg.Cen[t * 3 + 2] - seg.MinZ) / zr;
                            double gx = seg.Cen[t * 3] / sp, gy = seg.Cen[t * 3 + 1] / sp, gz = seg.Cen[t * 3 + 2] / sp;
                            double ddx = gx - Math.Floor(gx) - 0.5, ddy = gy - Math.Floor(gy) - 0.5, ddz = gz - Math.Floor(gz) - 0.5;
                            double rad = 0.12 + 0.3 * zf9;
                            idx = ddx * ddx + ddy * ddy + ddz * ddz < rad * rad ? 1 : 0; break;
                        }
                    }
                    s.Labels[t] = (byte)(((idx % c) + c) % c);
                }
                s.Mixed = true; s.Targets = new List<int>(s.Palette); s.MachineName = m.Name;
                s.Description = descs[look] ?? ("Art libre " + looks[look] + " : " + c + " teintes de ta gamme, mélangées dans un sens au hasard.");
                res.Add(s);
            }
            return res;
        }

        /// <summary>Recalcule une seule couleur voulue (retouche à la main).</summary>
        public static void SetTarget(ColorScheme s, int i, int target, Machine m, List<MixRecipe> gamut)
        {
            double d;
            var r = Closest(target, gamut, out d);
            s.Targets[i] = target; s.Palette[i] = r.Rgb; s.Recipes[i] = r.Text(m);
            if (s.Mixes != null && i < s.Mixes.Count) s.Mixes[i] = r;
            if (s.MixError != null && i < s.MixError.Count) s.MixError[i] = d;
        }
    }
}
