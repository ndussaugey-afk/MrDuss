// Mode test sans fenêtre :  MrDuss.exe --colors <fichier> <dossier_sortie> [--ai]
// Écrit dans le dossier : les vues (rendu + zones numérotées), chaque proposition en image,
// l'aperçu de la requête envoyée à Claude, un OBJ coloré et un 3MF peint de la 1re proposition, et un journal.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Mesh3D;

namespace Viewer3D
{
    public static class ColorTest
    {
        public static int Run(string file, string outDir, string[] args)
        {
            bool ai = Array.IndexOf(args, "--ai") >= 0;
            int ri = Array.IndexOf(args, "--reponse");
            string simulated = ri >= 0 && ri + 1 < args.Length ? args[ri + 1] : null;
            // --bobines "#F5F5F5=PLA blanc,#1E1E1E=PLA noir,..." : simule une machine et ses bobines chargées
            int bi = Array.IndexOf(args, "--bobines");
            Machine mach = null;
            if (bi >= 0 && bi + 1 < args.Length)
            {
                int mi = Array.IndexOf(args, "--machine");
                mach = new Machine { Name = mi >= 0 && mi + 1 < args.Length ? args[mi + 1] : "Machine de test" };
                foreach (var part in args[bi + 1].Split(','))
                {
                    var kv = part.Split(new[] { '=' }, 2); int rgb;
                    if (MachineStore.TryHex(kv[0], out rgb)) mach.Spools.Add(new Spool(rgb, kv.Length > 1 ? kv[1].Trim() : ColorExport.Hex(rgb)));
                }
                if (mach.Spools.Count == 0) mach = null;
            }
            // --machine-enregistree "Anycubic Kobra 3 Max" : une machine de machines.json (lue seulement)
            int ei = Array.IndexOf(args, "--machine-enregistree");
            if (ei >= 0 && ei + 1 < args.Length)
            {
                string sel; bool mx;
                mach = MachineStore.Load(out sel, out mx).FirstOrDefault(x => x.Name == args[ei + 1]);
            }
            // --slicer "Anycubic Slicer Next" : slicer visé par --projet (format des mélanges, projets récents)
            int si = Array.IndexOf(args, "--slicer");
            SlicerApp slicer = si >= 0 && si + 1 < args.Length ? Slicers.Installed().FirstOrDefault(x => x.Name == args[si + 1]) : null;
            bool mixing = mach != null && Array.IndexOf(args, "--melanges") >= 0;
            int maxC = mach != null && !mixing ? mach.Spools.Count : 6;
            int xi = Array.IndexOf(args, "--max-couleurs"); int xv;   // « Couleurs max par proposition » (1 à 30)
            if (xi >= 0 && xi + 1 < args.Length && int.TryParse(args[xi + 1], out xv)) maxC = Math.Max(1, Math.Min(30, mach != null && !mixing ? Math.Min(xv, mach.Spools.Count) : xv));
            string filaments = mach != null ? MachineStore.Describe(mach, mixing) : null;
            Directory.CreateDirectory(outDir);
            var log = new StringBuilder();
            var ci = CultureInfo.InvariantCulture;
            Action<string> L = s => { log.AppendLine(s); File.WriteAllText(Path.Combine(outDir, "journal.txt"), log.ToString(), Encoding.UTF8); };
            try
            {
                var sw = Stopwatch.StartNew();
                var m = MeshModel.Load(file);
                if (Array.IndexOf(args, "--sans-couleurs") >= 0) { m.HasColors = false; for (int t = 0; t < m.TriangleCount; t++) m.C[t] = 0; }   // propositions comme pour un STL
                L(string.Format(ci, "chargement : {0} triangles en {1:0.00} s", m.TriangleCount, sw.Elapsed.TotalSeconds));
                sw.Restart();
                var seg = Segmentation.Build(m, 30);
                L(string.Format(ci, "zones : {0} ; sommets soudés : {1} ; voisinage : {2} ; {3:0.00} s ; pièces séparées : {4}", seg.PatchCount, seg.VertexCount, seg.Adj != null, sw.Elapsed.TotalSeconds, seg.ClusterCount));
                int boundary = 0;
                if (seg.Adj != null) foreach (int a in seg.Adj) if (a < 0) boundary++;
                L("arêtes sans voisin (trous / bords) : " + boundary);

                sw.Restart();
                var views = ColorAdvisor.ViewsFor(seg);
                for (int i = 0; i < views.Count; i++)
                {
                    byte[] shaded, zones;
                    ColorAdvisor.RenderView(seg, views[i], 640, out shaded, out zones, null);
                    File.WriteAllBytes(Path.Combine(outDir, "vue" + (i + 1) + "-rendu.png"), shaded);
                    File.WriteAllBytes(Path.Combine(outDir, "vue" + (i + 1) + "-zones.png"), zones);
                }
                L(string.Format(ci, "vues : {0} en {1:0.00} s", views.Count, sw.Elapsed.TotalSeconds));

                string guess;
                var schemes = ColorAdvisor.ProposeOffline(seg, file, maxC, mach, mixing, out guess);
                {
                    var bpt = BodyParts.Compute(seg, false, false);
                    L(string.Format(ci, "parties : trouvé {0}, buste {1}, cou {2:0.0} mm (bas {3:0.0}), haut {4:0.0}, avant ({5:0.00}, {6:0.00}) ; peau {7:0.0} %, cheveux {8:0.0} %, haut {9:0.0} %, bas {10:0.0} %, chaussures {11:0.0} %, socle {12:0.0} % {13}",
                        bpt.Found, bpt.Bust, bpt.NeckZ, bpt.NeckBottomZ, bpt.TopZ, bpt.FrontX, bpt.FrontY, bpt.Share[0] * 100, bpt.Share[1] * 100, bpt.Share[2] * 100, bpt.Share[3] * 100, bpt.Share[4] * 100, bpt.Share[5] * 100, bpt.Note + " ; " + bpt.FaceNote));
                }
                L("hors ligne : " + (guess ?? "(générique)") + " ; " + schemes.Count + " propositions");
                if (filaments != null) L(filaments);

                // aperçu de la requête (images remplacées par leur taille)
                var msgs = new List<Dictionary<string, object>>();
                var req = ColorAdvisor.BuildRequest(seg, file, maxC, msgs, filaments);
                var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 512 };
                string body = js.Serialize(req);
                L("taille de la requête : " + (body.Length / 1024) + " Ko");
                File.WriteAllText(Path.Combine(outDir, "requete-apercu.json"),
                    Regex.Replace(body, "\"data\":\"([A-Za-z0-9+/=]{200,})\"", mm => "\"data\":\"<image " + (mm.Groups[1].Length * 3 / 4 / 1024) + " Ko>\""), Encoding.UTF8);

                if (simulated != null)
                {
                    var p = ColorAdvisor.ProposalFromToolInput(File.ReadAllText(simulated, Encoding.UTF8), seg, maxC);
                    L("réponse simulée : objet « " + p.ObjectName + " », " + p.Schemes.Count + " propositions");
                    schemes.InsertRange(0, p.Schemes);
                }
                if (ai)
                {
                    var cred = ColorAdvisor.FindCredentials();
                    if (cred == null) L("IA : aucune clé API trouvée");
                    else
                    {
                        sw.Restart();
                        L("IA : clé trouvée (" + cred.Source + "), appel de Claude…");
                        var p = ColorAdvisor.ProposeWithClaude(seg, file, maxC, cred, s => L("  " + s), filaments);
                        L(string.Format(ci, "IA : objet « {0} », {1} propositions en {2:0.0} s ; {3}", p.ObjectName, p.Schemes.Count, sw.Elapsed.TotalSeconds, p.Note));
                        L(string.Format(ci, "IA : {0} allers-retours ; jetons entrée {1}, sortie {2}, cache lu {3}, cache écrit {4} ; recherches web {5}",
                            p.Rounds, p.InputTokens, p.OutputTokens, p.CacheReadTokens, p.CacheWriteTokens, p.WebSearchCount));
                        foreach (var q in p.Searches) L("IA : recherche « " + q + " »");
                        string webDir = Path.Combine(outDir, "images-web"); Directory.CreateDirectory(webDir);
                        for (int w = 0; w < p.WebImages.Count; w++)
                        {
                            File.WriteAllBytes(Path.Combine(webDir, string.Format(ci, "{0:00}-image.jpg", w + 1)), p.WebImages[w].Data);
                            L("IA : image " + (w + 1) + " : " + p.WebImages[w].Caption + " — " + p.WebImages[w].SourceUrl + " (page " + p.WebImages[w].PageUrl + ")");
                        }
                        foreach (var s in p.Schemes) L("IA : [" + s.Category + "] « " + s.Name + " » — " + s.Description + (string.IsNullOrEmpty(s.RefUrl) ? "" : " (réf. " + s.RefUrl + ")"));
                        if (p.RawInput != null) File.WriteAllText(Path.Combine(outDir, "reponse-claude.json"), p.RawInput, new UTF8Encoding(false));
                        schemes.InsertRange(0, p.Schemes);
                    }
                }
                if (Array.IndexOf(args, "--degrades") >= 0 && mach != null)
                {
                    var g = FullSpectrum.Gradients(seg, mach, maxC, 30);
                    L("dégradés : " + g.Count);
                    foreach (var gs in g) L("   " + gs.Name + " — " + gs.Palette.Count + " paliers");
                    schemes.InsertRange(0, g);
                }
                if (Array.IndexOf(args, "--origine") >= 0)
                {
                    var o = ColorAdvisor.FromModelColors(seg, maxC);
                    L("couleurs d'origine : " + (o == null ? "aucune" : o.Description));
                    if (o != null) schemes.Insert(0, o);
                }
                // --etats-test N : N teintes de la gamme posées par blocs de triangles (test du codage de peinture au-delà de 18 filaments)
                int ti = Array.IndexOf(args, "--etats-test"); int tn;
                if (ti >= 0 && ti + 1 < args.Length && int.TryParse(args[ti + 1], out tn) && mach != null)
                {
                    var pal = FullSpectrum.Palette(mach).Take(Math.Max(1, tn)).ToList();
                    var ts = new ColorScheme { Name = "Test " + pal.Count + " teintes", Description = "test du codage de peinture", Source = "test" };
                    foreach (var r in pal) { ts.Palette.Add(r.Rgb); ts.ColorNames.Add("Teinte " + (ts.Palette.Count) + " " + ColorExport.Hex(r.Rgb)); }
                    ts.Labels = new byte[seg.TriangleCount];
                    for (int t = 0; t < ts.Labels.Length; t++) ts.Labels[t] = (byte)((long)t * pal.Count / ts.Labels.Length);
                    schemes.Insert(0, ts);
                    L("test : " + pal.Count + " teintes par blocs de triangles");
                }
                if (mach != null)
                {
                    var gamut = mixing ? FullSpectrum.Gamut(mach) : null;
                    if (mixing) L("teintes atteignables (Full Spectrum) : " + gamut.Count);
                    for (int i = 0; i < schemes.Count; i++)
                    {
                        schemes[i] = mixing ? FullSpectrum.MixToSpools(schemes[i], mach, gamut) : MachineStore.SnapToSpools(schemes[i], mach);
                        L("recalage " + (i + 1) + " : " + schemes[i].Description);
                        if (mixing)
                            for (int k = 0; k < schemes[i].Palette.Count; k++)
                                L("   " + schemes[i].ColorNames[k] + " voulu " + ColorExport.Hex(schemes[i].Targets[k]) + " → estimé " + ColorExport.Hex(schemes[i].Palette[k]) + " = " + schemes[i].Recipes[k]);
                    }
                }

                // --saveurs : gamme Full Spectrum des bobines et propositions « saveurs » sur les zones de la 1re proposition
                if (Array.IndexOf(args, "--saveurs") >= 0 && mach != null && schemes.Count > 0)
                {
                    sw.Restart();
                    var rep = FsRange.Analyze(mach, true);
                    File.WriteAllText(Path.Combine(outDir, "gamme.txt"), FsRange.Text(rep), Encoding.UTF8);
                    var fl = FsRange.Flavors(schemes[0], seg, rep, 6);
                    L(string.Format(ci, "gamme : {0} recettes, {1} teintes distinctes ; saveurs : {2} (base « {3} ») en {4:0.00} s", rep.Gamut.Count, rep.Distinct, fl.Count, schemes[0].Name, sw.Elapsed.TotalSeconds));
                    foreach (var f in fl) L("   " + f.Name + " — " + f.Description);
                    schemes.InsertRange(0, fl);
                }

                double pitch = SoftRenderer.PitchFor(m);
                for (int i = 0; i < schemes.Count; i++)
                {
                    var s = schemes[i];
                    sw.Restart();
                    var labels = s.Refine ? seg.RefineLabels(s.Labels, s.IslandFrac) : s.Labels;
                    double tr = sw.Elapsed.TotalSeconds;
                    SaveScheme(m, s, labels, Path.Combine(outDir, "proposition" + (i + 1) + ".png"), pitch);
                    if (s.Refine) SaveScheme(m, s, s.Labels, Path.Combine(outDir, "proposition" + (i + 1) + "-avant-recalage.png"), pitch);
                    var names = new List<string>();
                    for (int k = 0; k < s.Palette.Count; k++) names.Add(s.ColorNames[k] + " " + ColorExport.Hex(s.Palette[k]));
                    L(string.Format(ci, "proposition {0} [{1}] « {2} » : {3} ; recalage {4:0.00} s", i + 1, s.Source, s.Name, string.Join(", ", names), tr));
                }

                int chi = Array.IndexOf(args, "--choix"); int chv;   // --choix N : la proposition N part dans le projet
                if (chi >= 0 && chi + 1 < args.Length && int.TryParse(args[chi + 1], out chv) && chv >= 1 && chv <= schemes.Count) { var sc = schemes[chv - 1]; schemes.RemoveAt(chv - 1); schemes.Insert(0, sc); }
                if (schemes.Count > 0)
                {
                    var first = schemes[0].Clone();
                    if (first.Refine) first.Labels = seg.RefineLabels(first.Labels, first.IslandFrac);
                    sw.Restart();
                    string baseName = Path.Combine(outDir, "export");
                    ColorExport.WriteObj(seg, first, baseName + ".obj");
                    ColorExport.WritePainted3mf(seg, first, baseName + ".3mf", Path.GetFileNameWithoutExtension(file));
                    L(string.Format(ci, "exports OBJ + 3MF en {0:0.00} s", sw.Elapsed.TotalSeconds));
                    // relecture du 3MF peint par notre propre lecteur
                    var back = MeshModel.Load(baseName + ".3mf");
                    var counts = new Dictionary<int, int>();
                    for (int t = 0; t < back.TriangleCount; t++) { int c = back.C[t] & 0xFFFFFF; int n; counts.TryGetValue(c, out n); counts[c] = n + 1; }
                    var parts = new List<string>();
                    foreach (var kv in counts) parts.Add(ColorExport.Hex(kv.Key) + "×" + kv.Value);
                    L("relecture du 3MF : " + back.TriangleCount + " triangles ; " + string.Join(", ", parts));

                    // --projet : projet Snapmaker Orca Full Spectrum (bobines + mélanges + peinture)
                    if (Array.IndexOf(args, "--projet") >= 0 && mach != null && (first.Mixed || mixing))
                    {
                        string why;
                        L("slicer : " + (slicer == null ? "(Snapmaker Orca par défaut)" : slicer.Name + " — mélanges « " + slicer.MixFormat + " »"));
                        var tpl = ColorExport.FindTemplate(file, mach, out why, slicer);
                        if (tpl == null && slicer != null && slicer.Brand != "snapmaker")
                        {
                            L("projet : pas de modèle dans " + slicer.Name + " — " + why + " ; essai dans Snapmaker Orca");
                            slicer = Slicers.SnapmakerOrca();
                            tpl = ColorExport.FindTemplate(file, mach, out why, slicer);
                        }
                        if (tpl == null) L("projet : pas de modèle — " + why);
                        else
                        {
                            sw.Restart();
                            string fmt = slicer != null && slicer.MixFormat.Length > 0 ? slicer.MixFormat : "definitions";
                            var info = ColorExport.WriteFullSpectrum3mf(seg, first, mach, tpl, baseName + "-projet.3mf", Path.GetFileNameWithoutExtension(file),
                                                                        FullSpectrum.Palette(mach), fmt, ColorExport.FilamentKeys(slicer), slicer != null ? slicer.MaxFilaments : 0,
                                                                        ColorExport.SwatchPlatesOk(slicer));
                            ProjectReport(baseName + "-projet.3mf", tpl, L);
                            L(string.Format(ci, "projet écrit en {0:0.00} s d'après « {1} » ({2}, {3} filaments, Application {4}, plateau centre {5:0.#} ; {6:0.#}, {7} préréglages)",
                                sw.Elapsed.TotalSeconds, Path.GetFileName(tpl.File), tpl.Printer, tpl.FilamentCount, tpl.Application, tpl.BedCx, tpl.BedCy, tpl.Presets.Count));
                            foreach (var line in info) L("   " + line);
                            var pb = MeshModel.Load(baseName + "-projet.3mf");
                            L("   mixed_filament_definitions = " + pb.ProjectMixedDefinitions);
                            L("   filaments relus : " + string.Join(", ", pb.ProjectFilamentColors.Select(ColorExport.Hex)) + " + mélanges " + string.Join(", ", pb.ProjectMixedColors.Select(ColorExport.Hex)));
                            var pc = new Dictionary<int, int>();
                            for (int t = 0; t < pb.TriangleCount; t++) { int c = pb.C[t] & 0xFFFFFF; int n; pc.TryGetValue(c, out n); pc[c] = n + 1; }
                            L("   relecture du projet : " + pb.TriangleCount + " triangles ; " + string.Join(", ", pc.Select(kv => ColorExport.Hex(kv.Key) + "×" + kv.Value)));
                        }
                    }
                }
                L("OK");
                return 0;
            }
            catch (Exception ex)
            {
                L("ERREUR : " + ex);
                return 1;
            }
        }

        /// <summary>Relit les réglages du projet écrit : filaments, mélanges, et tableaux « par filament » restés à l'ancien nombre.</summary>
        static void ProjectReport(string path, ColorExport.ProjectTemplate tpl, Action<string> L)
        {
            using (var zip = System.IO.Compression.ZipFile.OpenRead(path))
            {
                var e = zip.GetEntry("Metadata/project_settings.config");
                string text; using (var r = new StreamReader(e.Open(), Encoding.UTF8)) text = r.ReadToEnd();
                var d = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(text) as Dictionary<string, object>;
                Func<string, string> show = k =>
                {
                    object o; if (!d.TryGetValue(k, out o)) return "(absent)";
                    var a = o as object[]; return a == null ? Convert.ToString(o, CultureInfo.InvariantCulture) : "[" + string.Join(" | ", a.Select(x => Convert.ToString(x, CultureInfo.InvariantCulture))) + "]";
                };
                int n = ((object[])d["filament_colour"]).Length;
                L("   relecture des réglages : " + n + " filaments (modèle : " + tpl.FilamentCount + ")");
                foreach (var k in new[] { "printer_settings_id", "filament_colour", "filament_settings_id", "filament_type", "filament_is_mixed", "filament_mixed_components",
                                          "filament_mixed_sublayer_ratios", "filament_mixed_gradient", "enable_mixed_color_sublayer", "mixed_filament_definitions",
                                          "nozzle_temperature", "filament_map", "inherits_group", "different_settings_to_system" })
                    L("   " + k + " = " + show(k));
                object fm; d.TryGetValue("flush_volumes_matrix", out fm);
                L("   flush_volumes_matrix : " + (fm is object[] ? ((object[])fm).Length + " valeurs (attendu " + n * n + ")" : "absent"));
                var odd = new List<string>();
                foreach (var kv in d)
                {
                    var a = kv.Value as object[];
                    if (a == null || a.Length == n || a.Length == 1 || a.Length == 0) continue;
                    if (a.Length == tpl.FilamentCount && tpl.FilamentCount != n) odd.Add(kv.Key + "=" + a.Length);
                    else if (kv.Key.StartsWith("filament_")) odd.Add(kv.Key + "=" + a.Length);
                }
                L("   tableaux à un autre nombre que " + n + " : " + (odd.Count == 0 ? "aucun" : string.Join(", ", odd)));
                L("   fichiers : " + string.Join(", ", zip.Entries.Select(x => x.FullName)));
            }
        }

        static void SaveScheme(MeshModel m, ColorScheme s, byte[] labels, string png, double pitch)
        {
            var colors = new int[labels.Length];
            for (int t = 0; t < labels.Length; t++) colors[t] = unchecked((int)0xFF000000) | s.Palette[Math.Min(s.Palette.Count - 1, (int)labels[t])];
            var pix = SoftRenderer.Render(m, colors, 420, 25, pitch > 30 ? pitch : 15, null);
            using (var bmp = SoftRenderer.ToBitmap(pix, 420, 420)) bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
        }
    }
}
