// Durée et coût d'impression estimés, par imprimante : le slicer de l'imprimante tranche le plateau 1 du projet envoyé,
// en arrière-plan (ligne de commande, réglages à part dans un dossier temporaire : les fenêtres ouvertes du slicer ne sont
// pas touchées), puis Mr Duss lit le résumé de fin de G-code (durée, filament en mm et en g) et calcule le coût de la
// matière (prix du kg) et de l'électricité (puissance moyenne de l'imprimante × durée × prix du kWh).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Mesh3D
{
    public sealed class PrintEstimate
    {
        public string Machine, Slicer, Error;
        public double Seconds, Grams, Meters;
        public int Changes;
    }

    /// <summary>Prix de l'électricité et du filament, puissance moyenne de chaque imprimante (%APPDATA%\MrDuss\couts.json).</summary>
    public sealed class CostSettings
    {
        // tarif bleu EDF option Base, 6 kVA, TTC (août 2026) ; PLA courant ~20 €/kg
        public double EurPerKwh = 0.2001, EurPerKg = 20;
        // case « Coût de l'impression » : bobine (prix et poids), main-d'œuvre (€/h), TVA
        public double SpoolPrice = 20, SpoolKg = 1, LaborRate = 20, VatPct = 20; public bool VatDeclared = true;
        public bool ShowFields = true;
        public double TaxPct = 0;        // taxe ou cotisations sur le prix de vente HT (%)   // cases à remplir affichées ou cachées
        public Dictionary<string, double> Watts = new Dictionary<string, double>();

        static string FilePath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MrDuss", "couts.json"); } }

        public static CostSettings Load()
        {
            var c = new CostSettings();
            try
            {
                if (!File.Exists(FilePath)) return c;
                var d = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(File.ReadAllText(FilePath, Encoding.UTF8));
                object o;
                if (d.TryGetValue("prix_kwh", out o)) c.EurPerKwh = Convert.ToDouble(o, CultureInfo.InvariantCulture);
                if (d.TryGetValue("prix_kg", out o)) c.EurPerKg = Convert.ToDouble(o, CultureInfo.InvariantCulture);
                c.SpoolPrice = c.EurPerKg;
                if (d.TryGetValue("prix_bobine", out o)) c.SpoolPrice = Convert.ToDouble(o, CultureInfo.InvariantCulture);
                if (d.TryGetValue("poids_bobine_kg", out o)) c.SpoolKg = Convert.ToDouble(o, CultureInfo.InvariantCulture);
                if (d.TryGetValue("taux_horaire", out o)) c.LaborRate = Convert.ToDouble(o, CultureInfo.InvariantCulture);
                if (d.TryGetValue("tva", out o)) c.VatPct = Convert.ToDouble(o, CultureInfo.InvariantCulture); if (d.TryGetValue("tva_a_declarer", out o) && o is bool) c.VatDeclared = (bool)o;
                if (d.TryGetValue("taxe", out o)) c.TaxPct = Convert.ToDouble(o, CultureInfo.InvariantCulture);
                if (d.TryGetValue("afficher_champs", out o) && o is bool) c.ShowFields = (bool)o;
                if (d.TryGetValue("watts", out o) && o is Dictionary<string, object>)
                    foreach (var kv in (Dictionary<string, object>)o) c.Watts[kv.Key] = Convert.ToDouble(kv.Value, CultureInfo.InvariantCulture);
            }
            catch { }
            return c;
        }

        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            var d = new Dictionary<string, object> { { "prix_kwh", EurPerKwh }, { "prix_kg", EurPerKg }, { "watts", Watts },
                { "prix_bobine", SpoolPrice }, { "poids_bobine_kg", SpoolKg }, { "taux_horaire", LaborRate }, { "tva", VatPct }, { "afficher_champs", ShowFields }, { "taxe", TaxPct }, { "tva_a_declarer", VatDeclared } };
            File.WriteAllText(FilePath, new JavaScriptSerializer().Serialize(d), new UTF8Encoding(false));
        }

        public double WattsFor(string machine)
        {
            double w;
            return machine != null && Watts.TryGetValue(machine, out w) && w > 0 ? w : DefaultWatts(machine);
        }

        /// <summary>
        /// Puissance moyenne pendant une impression PLA (le plateau chauffant consomme le plus) : 50 à 250 W selon les
        /// fabricants ; plus le plateau est grand (ou le caisson chauffé), plus c'est élevé. À corriger avec une prise wattmètre.
        /// </summary>
        public static double DefaultWatts(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            if (n.Contains("k2")) return 250;                       // plateau 350 mm et caisson chauffé
            if (n.Contains("max")) return 220;                      // Kobra 3 Max : plateau 420 mm
            if (n.Contains("creator") || n.Contains("flashforge")) return 200;
            if (n.Contains("u1") || n.Contains("snapmaker")) return 150;
            return 130;
        }

        public double Material(PrintEstimate e) { return e.Grams / 1000.0 * EurPerKg; }
        public double Power(PrintEstimate e) { return e.Seconds / 3600.0 * WattsFor(e.Machine) / 1000.0 * EurPerKwh; }

        static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

        public static string Duration(double s)
        {
            int min = (int)Math.Round(s / 60);
            if (min < 60) return min + " min";
            int h = min / 60; min %= 60;
            if (h < 24) return h + " h " + min.ToString("00") + " min";
            return (h / 24) + " j " + (h % 24) + " h " + min.ToString("00");
        }

        /// <summary>« 11 h 45 min · 55,6 m de filament (166 g) · matière 3,32 € · électricité 0,47 € · total 3,79 € ».</summary>
        public string Line(PrintEstimate e)
        {
            if (e.Error != null) return e.Error;
            double mat = Material(e), pow = Power(e);
            return Duration(e.Seconds) + " · " + e.Meters.ToString("0.0", Fr) + " m de filament (" + e.Grams.ToString("0", Fr) + " g)" +
                   (e.Changes > 0 ? ", " + e.Changes + " changements" : "") +
                   " · matière " + mat.ToString("0.00", Fr) + " € · électricité " + pow.ToString("0.00", Fr) + " € (" + WattsFor(e.Machine).ToString("0", Fr) + " W)" +
                   " · total " + (mat + pow).ToString("0.00", Fr) + " €";
        }
    }

    public static class Estimator
    {
        /// <summary>Tranche le plateau 1 du projet avec le slicer donné (en arrière-plan) et lit durée et filament.</summary>
        public static PrintEstimate Run(SlicerApp s, string project, string machine, int timeoutSec = 900)
        {
            var e = new PrintEstimate { Machine = machine, Slicer = s != null ? s.Name : "" };
            if (s == null || !File.Exists(s.Exe)) { e.Error = "pas de slicer pour calculer la durée"; return e; }
            string dir = Path.Combine(Path.GetTempPath(), "MrDuss", "estimation", Guid.NewGuid().ToString("N").Substring(0, 10));
            string data = Path.Combine(dir, "data"), outd = Path.Combine(dir, "out");
            try
            {
                Directory.CreateDirectory(data); Directory.CreateDirectory(outd);
                var psi = new ProcessStartInfo(s.Exe, "--datadir \"" + data + "\" --slice 1 --outputdir \"" + outd + "\" \"" + project + "\"")
                {
                    UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = dir,
                    RedirectStandardOutput = true, RedirectStandardError = true
                };
                var err = new List<string>();
                using (var p = Process.Start(psi))
                {
                    p.OutputDataReceived += delegate { };
                    p.ErrorDataReceived += (o, a) => { if (a.Data != null) lock (err) if (err.Count < 200) err.Add(a.Data); };
                    p.BeginOutputReadLine(); p.BeginErrorReadLine();
                    if (!p.WaitForExit(timeoutSec * 1000))
                    {
                        KillTree(p.Id);
                        e.Error = s.Name + " n'a pas fini de trancher en " + (timeoutSec / 60) + " min (estimation abandonnée)";
                        return e;
                    }
                    p.WaitForExit();   // fin des sorties asynchrones
                }
                var g = Directory.GetFiles(outd, "*.gcode", SearchOption.AllDirectories).OrderByDescending(f => new FileInfo(f).Length).FirstOrDefault();
                if (g == null)
                {
                    List<string> errs; lock (err) errs = err.ToList();
                    string why = errs.FirstOrDefault(x => x.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0 && x.IndexOf("found error", StringComparison.OrdinalIgnoreCase) < 0);
                    e.Error = s.Name + " n'a pas pu trancher ce projet en arrière-plan" +
                              (why != null && why.IndexOf("custom G-code", StringComparison.OrdinalIgnoreCase) >= 0 || errs.Any(x => x.Contains("Parsing error"))
                                  ? " : il ne comprend pas le G-code de démarrage de cette imprimante (profil fait pour un autre slicer)"
                                  : why != null ? " (" + why.Trim() + ")" : "") +
                              " ; pour la durée, tranche-le dans le slicer";
                    return e;
                }
                if (!Parse(g, e)) e.Error = "résumé de durée introuvable dans le G-code de " + s.Name;
            }
            catch (Exception ex) { e.Error = "estimation impossible : " + ex.Message; }
            finally { try { Directory.Delete(dir, true); } catch { } }
            return e;
        }

        static void KillTree(int pid)
        {
            try
            {
                var k = Process.Start(new ProcessStartInfo("taskkill", "/T /F /PID " + pid) { UseShellExecute = false, CreateNoWindow = true });
                if (k != null) k.WaitForExit(10000);
            }
            catch { }
        }

        /// <summary>
        /// Résumé du G-code (famille Orca / Bambu) : à la fin (Orca, Snapmaker Orca, Anycubic Slicer Next : on prend la dernière
        /// occurrence, Anycubic écrit aussi des estimations en cours de route) ou au début (Flash Studio).
        /// </summary>
        public static bool Parse(string gcode, PrintEstimate e)
        {
            string tail = ReadPart(gcode, false, 4L << 20);
            if (ParseText(tail, e)) return true;
            return ParseText(ReadPart(gcode, true, 256L << 10), e);
        }

        static string ReadPart(string path, bool head, long max)
        {
            using (var fs = File.OpenRead(path))
            {
                long n = Math.Min(fs.Length, max);
                fs.Seek(head ? 0 : -n, head ? SeekOrigin.Begin : SeekOrigin.End);
                var buf = new byte[n];
                int got = 0; while (got < n) { int r = fs.Read(buf, got, (int)n - got); if (r <= 0) break; got += r; }
                return Encoding.UTF8.GetString(buf, 0, got);
            }
        }

        static bool ParseText(string t, PrintEstimate e)
        {
            var inv = CultureInfo.InvariantCulture;
            string time = Last(t, "; estimated printing time (normal mode) = ");
            if (time == null) time = Last(t, "; total estimated time: ");
            if (time == null) return false;
            double sec = 0;
            foreach (Match m in Regex.Matches(time.Split('=')[0], @"(\d+)\s*([dhms])"))
            {
                double v = double.Parse(m.Groups[1].Value, inv);
                switch (m.Groups[2].Value) { case "d": sec += v * 86400; break; case "h": sec += v * 3600; break; case "m": sec += v * 60; break; default: sec += v; break; }
            }
            e.Seconds = sec;
            string g = Last(t, "; total filament used [g] = ");
            if (g != null) e.Grams = double.Parse(g.Trim(), inv);
            else { string gs = Last(t, "; filament used [g] = "); if (gs != null) e.Grams = Sum(gs); }
            string mm = Last(t, "; filament used [mm] = ");
            if (mm != null) e.Meters = Sum(mm) / 1000.0;
            string ch = Last(t, "; total filament change = ");
            int c; if (ch != null && int.TryParse(ch.Trim(), NumberStyles.Integer, inv, out c)) e.Changes = c;
            return true;
        }

        static string Last(string t, string key)
        {
            int i = t.LastIndexOf(key, StringComparison.Ordinal);
            if (i < 0) return null;
            int a = i + key.Length, b = t.IndexOf('\n', a);
            return (b < 0 ? t.Substring(a) : t.Substring(a, b - a)).Trim();
        }

        static double Sum(string list)
        {
            double s = 0, v;
            foreach (var p in list.Split(','))
                if (double.TryParse(p.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) s += v;
            return s;
        }
    }
}
