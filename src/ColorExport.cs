// Export d'un modèle colorié, d'un seul tenant (aucune découpe) :
//   - OBJ + MTL : Snapmaker Orca / OrcaSlicer ouvre sa fenêtre « couleurs → filaments » à l'import
//     et convertit les couleurs en peinture multicolore ;
//   - 3MF « peint » : chaque triangle porte l'attribut paint_color (filament 1, 2, 3...) lu par Orca / Bambu Studio.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;

namespace Mesh3D
{
    public static class ColorExport
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static string F(float v) { return v.ToString("0.######", Inv); }

        /// <summary>Triangles exportables (on ignore ceux dont deux coins sont soudés au même sommet).</summary>
        static bool Valid(Segmentation s, int t)
        {
            if (s.VertexId == null) return s.Area[t] > 0;
            int a = s.VertexId[t * 3], b = s.VertexId[t * 3 + 1], c = s.VertexId[t * 3 + 2];
            return a != b && b != c && a != c;
        }

        public static string Hex(int rgb) { return "#" + (rgb & 0xFFFFFF).ToString("X6", Inv); }

        /// <summary>
        /// Décalage (x, y, z) de chaque pièce pour les regrouper de façon compacte : les 3MF « multi-plateaux »
        /// posent les pièces des plateaux 2, 3... loin à droite, ce qui ne tiendrait sur aucun plateau une fois réuni.
        /// </summary>
        public static float[] PackOffsets(Segmentation s)
        {
            int k = s.ClusterCount;
            var off = new float[Math.Max(1, k) * 3];
            if (k <= 1 || s.ClusterBox == null) return off;
            var b = s.ClusterBox;
            const double gap = 6;
            var order = new List<int>();
            for (int c = 0; c < k; c++) order.Add(c);
            order.Sort((p, q) => (b[q * 6 + 4] - b[q * 6 + 1]).CompareTo(b[p * 6 + 4] - b[p * 6 + 1]));
            double area = 0, maxW = 0;
            foreach (int c in order)
            {
                double w = b[c * 6 + 3] - b[c * 6], h = b[c * 6 + 4] - b[c * 6 + 1];
                area += (w + gap) * (h + gap); maxW = Math.Max(maxW, w);
            }
            double rowMax = Math.Max(maxW, Math.Sqrt(area) * 1.15);
            var px = new double[k]; var py = new double[k];
            double x = 0, y = 0, rowH = 0, totalW = 0;
            foreach (int c in order)
            {
                double w = b[c * 6 + 3] - b[c * 6], h = b[c * 6 + 4] - b[c * 6 + 1];
                if (x > 0 && x + w > rowMax) { x = 0; y += rowH + gap; rowH = 0; }
                px[c] = x; py[c] = y;
                x += w + gap; rowH = Math.Max(rowH, h); totalW = Math.Max(totalW, x - gap);
            }
            double totalH = y + rowH;
            double cx = (s.MinX + s.MaxX) / 2.0, cy = (s.MinY + s.MaxY) / 2.0;
            for (int c = 0; c < k; c++)
            {
                off[c * 3] = (float)(cx - totalW / 2 + px[c] - b[c * 6]);
                off[c * 3 + 1] = (float)(cy - totalH / 2 + py[c] - b[c * 6 + 1]);
                off[c * 3 + 2] = (float)(s.MinZ - b[c * 6 + 2]);
            }
            return off;
        }

        /// <summary>Sommets (soudés si possible) déjà décalés pièce par pièce, et la pièce de chaque sommet.</summary>
        static float[] PackedVertices(Segmentation s, float[] off, out int[] vertPiece)
        {
            int n = s.TriangleCount;
            bool welded = s.VertexId != null;
            int nv = welded ? s.VertexCount : n * 3;
            var src = welded ? s.WeldedPos : s.Model.V;
            var P = new float[nv * 3];
            vertPiece = new int[nv];
            for (int t = 0; t < n; t++)
                for (int k = 0; k < 3; k++)
                    vertPiece[welded ? s.VertexId[t * 3 + k] : t * 3 + k] = s.TriCluster == null ? 0 : s.TriCluster[t];
            for (int i = 0; i < nv; i++)
            {
                int c = vertPiece[i];
                P[i * 3] = src[i * 3] + off[c * 3];
                P[i * 3 + 1] = src[i * 3 + 1] + off[c * 3 + 1];
                P[i * 3 + 2] = src[i * 3 + 2] + off[c * 3 + 2];
            }
            return P;
        }

        public static string Legend(ColorScheme sc, string title)
        {
            var sb = new StringBuilder();
            sb.Append("Couleurs proposées par Mr Duss — ").Append(title).Append('\n');
            sb.Append(sc.Name).Append('\n');
            if (sc.Slots) sb.Append("Machine : ").Append(sc.MachineName).Append(" (filament n° = bobine n°)\n");
            var used = new HashSet<int>();
            if (sc.Labels != null) foreach (var l in sc.Labels) used.Add(l);
            if (sc.Mixed && sc.Targets != null && sc.Recipes != null)
            {
                sb.Append("Machine : ").Append(sc.MachineName).Append(" — mélanges Full Spectrum (recettes estimées ; Orca calcule les recettes exactes)\n");
                for (int i = 0; i < sc.Targets.Count; i++)
                    sb.AppendFormat(Inv, "Couleur {0} : {1} {2} ≈ {3}\n", i + 1, i < sc.ColorNames.Count ? sc.ColorNames[i] : "", Hex(sc.Targets[i]), i < sc.Recipes.Count ? sc.Recipes[i] : "");
                return sb.ToString();
            }
            for (int i = 0; i < sc.Palette.Count; i++)
                sb.AppendFormat(Inv, "{0} {1} : {2} {3}{4}\n", sc.Slots ? "Bobine" : "Filament", i + 1, i < sc.ColorNames.Count ? sc.ColorNames[i] : "", Hex(sc.Palette[i]),
                                sc.Slots && !used.Contains(i) ? " (non utilisée)" : "");
            return sb.ToString();
        }

        // ------------------------------------------------------------------ OBJ + MTL
        public static void WriteObj(Segmentation s, ColorScheme sc, string objPath)
        {
            string mtlName = Path.GetFileNameWithoutExtension(objPath) + ".mtl";
            string mtlPath = Path.Combine(Path.GetDirectoryName(objPath), mtlName);
            var utf8 = new UTF8Encoding(false);
            using (var w = new StreamWriter(mtlPath, false, utf8))
            {
                w.NewLine = "\n";   // le lecteur d'Orca refuse les fins de ligne \r\n
                w.WriteLine("# Mr Duss - " + sc.Name);
                for (int i = 0; i < sc.Palette.Count; i++)
                {
                    int c = sc.Palette[i];
                    w.WriteLine("newmtl couleur_" + (i + 1).ToString(Inv));
                    w.WriteLine("Ka 0 0 0");
                    w.WriteLine(string.Format(Inv, "Kd {0:0.####} {1:0.####} {2:0.####}", ((c >> 16) & 255) / 255.0, ((c >> 8) & 255) / 255.0, (c & 255) / 255.0));
                    w.WriteLine("d 1");
                    w.WriteLine("illum 1");
                    w.WriteLine();
                }
            }
            using (var w = new StreamWriter(objPath, false, utf8, 1 << 20))
            {
                w.NewLine = "\n";
                w.WriteLine("# Mr Duss - " + sc.Name);
                for (int i = 0; i < sc.Palette.Count; i++)
                    w.WriteLine("# couleur_" + (i + 1).ToString(Inv) + " = " + (i < sc.ColorNames.Count ? sc.ColorNames[i] : "") + " " + Hex(sc.Palette[i]));
                w.WriteLine("mtllib " + mtlName);
                int n = s.TriangleCount;
                bool welded = s.VertexId != null;
                int[] vp;
                var P = PackedVertices(s, PackOffsets(s), out vp);
                for (int i = 0; i < P.Length / 3; i++)
                    w.WriteLine("v " + F(P[i * 3]) + " " + F(P[i * 3 + 1]) + " " + F(P[i * 3 + 2]));
                for (int col = 0; col < sc.Palette.Count; col++)
                {
                    bool any = false;
                    for (int t = 0; t < n; t++)
                    {
                        if (sc.Labels[t] != col || !Valid(s, t)) continue;
                        if (!any) { w.WriteLine("usemtl couleur_" + (col + 1).ToString(Inv)); any = true; }
                        if (welded)
                            w.WriteLine("f " + (s.VertexId[t * 3] + 1).ToString(Inv) + " " + (s.VertexId[t * 3 + 1] + 1).ToString(Inv) + " " + (s.VertexId[t * 3 + 2] + 1).ToString(Inv));
                        else
                            w.WriteLine("f " + (t * 3 + 1).ToString(Inv) + " " + (t * 3 + 2).ToString(Inv) + " " + (t * 3 + 3).ToString(Inv));
                    }
                }
            }
        }

        // ------------------------------------------------------------------ 3MF peint
        /// <summary>Code de peinture d'un triangle entier dans l'état (= filament) donné, format Orca/Bambu/Prusa.</summary>
        public static string PaintCode(int state)
        {
            if (state <= 0) return "";
            if (state == 1) return "4";
            if (state == 2) return "8";
            // « 11 » puis 4 bits de (état - 3) ; à partir de 15, un quartet « 1111 » puis 4 bits de plus (filaments 18 à 32)
            int k = Math.Min(29, state - 3);
            return k < 15 ? k.ToString("X", Inv) + "C" : (k - 15).ToString("X", Inv) + "FC";
        }

        public static void WritePainted3mf(Segmentation s, ColorScheme sc, string path, string title)
        {
            if (File.Exists(path)) File.Delete(path);
            int n = s.TriangleCount;
            var level = n > 1500000 ? CompressionLevel.Fastest : CompressionLevel.Optimal;
            using (var fs = new FileStream(path, FileMode.CreateNew))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                WriteText(zip, "[Content_Types].xml",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                    "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                    "<Default Extension=\"model\" ContentType=\"application/vnd.ms-package.3dmanufacturing-3dmodel+xml\"/>" +
                    "<Default Extension=\"txt\" ContentType=\"text/plain\"/></Types>\n");
                WriteText(zip, "_rels/.rels",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Target=\"/3D/3dmodel.model\" Id=\"rel0\" Type=\"http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel\"/></Relationships>\n");
                WriteText(zip, "Metadata/MrDuss_couleurs.txt", Legend(sc, title));

                var e = zip.CreateEntry("3D/3dmodel.model", level);
                using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false), 1 << 20))
                {
                    w.NewLine = "\n";
                    w.WriteLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
                    w.WriteLine("<model unit=\"millimeter\" xml:lang=\"fr-FR\" xmlns=\"http://schemas.microsoft.com/3dmanufacturing/core/2015/02\">");
                    w.WriteLine(" <metadata name=\"Application\">MrDuss-1.0</metadata>");
                    w.WriteLine(" <metadata name=\"Title\">" + SecurityElement.Escape(title) + "</metadata>");
                    w.WriteLine(" <metadata name=\"Description\">" + SecurityElement.Escape(sc.Name) + "</metadata>");
                    w.WriteLine(" <resources>");
                    bool welded = s.VertexId != null;
                    int[] vp;
                    var P = PackedVertices(s, PackOffsets(s), out vp);
                    int nv = P.Length / 3;
                    int pieces = Math.Max(1, s.ClusterCount);
                    var codes = new string[sc.Palette.Count];
                    for (int i = 0; i < codes.Length; i++) codes[i] = PaintCode(i + 1);
                    // sommets et triangles rangés par pièce (tri par comptage)
                    var vStart = new int[pieces + 1]; var tStart = new int[pieces + 1];
                    for (int i = 0; i < nv; i++) vStart[vp[i] + 1]++;
                    for (int t = 0; t < n; t++) if (Valid(s, t)) tStart[(s.TriCluster == null ? 0 : s.TriCluster[t]) + 1]++;
                    for (int p = 0; p < pieces; p++) { vStart[p + 1] += vStart[p]; tStart[p + 1] += tStart[p]; }
                    var vOrder = new int[nv]; var tOrder = new int[tStart[pieces]];
                    var local = new int[nv];
                    {
                        var vf = (int[])vStart.Clone(); var tf = (int[])tStart.Clone();
                        for (int i = 0; i < nv; i++) { int p = vp[i]; local[i] = vf[p] - vStart[p]; vOrder[vf[p]++] = i; }
                        for (int t = 0; t < n; t++) if (Valid(s, t)) { int p = s.TriCluster == null ? 0 : s.TriCluster[t]; tOrder[tf[p]++] = t; }
                    }
                    var written = new List<int>();
                    // un objet par pièce : le trancheur peut les disposer (et les répartir sur plusieurs plateaux)
                    for (int piece = 0; piece < pieces; piece++)
                    {
                        if (tStart[piece + 1] == tStart[piece]) continue;
                        string name = pieces > 1 ? title + " - pièce " + (piece + 1).ToString(Inv) : title;
                        w.WriteLine("  <object id=\"" + (piece + 1).ToString(Inv) + "\" type=\"model\" name=\"" + SecurityElement.Escape(name) + "\">");
                        w.WriteLine("   <mesh>");
                        w.WriteLine("    <vertices>");
                        for (int j = vStart[piece]; j < vStart[piece + 1]; j++)
                        {
                            int i = vOrder[j];
                            w.WriteLine("     <vertex x=\"" + F(P[i * 3]) + "\" y=\"" + F(P[i * 3 + 1]) + "\" z=\"" + F(P[i * 3 + 2]) + "\"/>");
                        }
                        w.WriteLine("    </vertices>");
                        w.WriteLine("    <triangles>");
                        for (int j = tStart[piece]; j < tStart[piece + 1]; j++)
                        {
                            int t = tOrder[j];
                            int a = welded ? s.VertexId[t * 3] : t * 3, b = welded ? s.VertexId[t * 3 + 1] : t * 3 + 1, c = welded ? s.VertexId[t * 3 + 2] : t * 3 + 2;
                            if (vp[a] != piece || vp[b] != piece || vp[c] != piece) continue;   // sommet partagé avec une autre pièce (cas limite)
                            w.WriteLine("     <triangle v1=\"" + local[a].ToString(Inv) + "\" v2=\"" + local[b].ToString(Inv) + "\" v3=\"" + local[c].ToString(Inv) +
                                        "\" paint_color=\"" + codes[Math.Min(codes.Length - 1, (int)sc.Labels[t])] + "\"/>");
                        }
                        w.WriteLine("    </triangles>");
                        w.WriteLine("   </mesh>");
                        w.WriteLine("  </object>");
                        written.Add(piece + 1);
                    }
                    w.WriteLine(" </resources>");
                    w.WriteLine(" <build>");
                    foreach (int id in written) w.WriteLine("  <item objectid=\"" + id.ToString(Inv) + "\" printable=\"1\"/>");
                    w.WriteLine(" </build>");
                    w.WriteLine("</model>");
                }
            }
        }

        static void WriteText(ZipArchive zip, string name, string text)
        {
            var e = zip.CreateEntry(name, CompressionLevel.Optimal);
            using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false))) w.Write(text);
        }

        // ------------------------------------------------------------------ projet Snapmaker Orca « Full Spectrum »
        /// <summary>Réglages d'un vrai projet Snapmaker Orca / Orca / Bambu, repris pour écrire un projet complet.</summary>
        public sealed class ProjectTemplate
        {
            public string File, Printer, Application, SettingsJson;
            public int FilamentCount;
            public double BedCx = 128, BedCy = 128;
            public double BedX0 = 0, BedY0 = 0, BedX1 = 256, BedY1 = 256;
            public Dictionary<string, byte[]> Presets = new Dictionary<string, byte[]>();   // Metadata/*_settings_*.config
            public HashSet<string> FilamentKeys = new HashSet<string>();   // réglages « par filament » connus du modèle (profils du slicer)
            public bool FromProfiles;   // fait d'après les profils de l'imprimante installés avec le slicer (pas d'un projet enregistré)
        }

        // ------------------------------------------------------------------ projet modèle d'après les profils du slicer
        internal static readonly string[] ProfileMeta = { "name", "from", "inherits", "instantiation", "type", "setting_id", "version", "sub_path", "is_custom_defined", "renamed_from", "description" };

        /// <summary>Profil système « aplati » (héritages résolus) d'un fichier de la liste du fabricant ; null s'il manque.</summary>
        internal static Dictionary<string, object> FlattenProfile(string root, Dictionary<string, string> list, string name, System.Web.Script.Serialization.JavaScriptSerializer js)
        {
            var chain = new List<Dictionary<string, object>>();
            var seen = new HashSet<string>();
            while (!string.IsNullOrEmpty(name) && seen.Add(name))
            {
                string sub;
                if (!list.TryGetValue(name, out sub)) return null;
                var d = js.DeserializeObject(File.ReadAllText(Path.Combine(root, sub), Encoding.UTF8)) as Dictionary<string, object>;
                if (d == null) return null;
                chain.Add(d);
                object o; name = d.TryGetValue("inherits", out o) ? o as string : null;
            }
            var res = new Dictionary<string, object>();
            for (int i = chain.Count - 1; i >= 0; i--) foreach (var kv in chain[i]) res[kv.Key] = kv.Value;
            return res;
        }

        internal static string AppVersion(SlicerApp s)
        {
            try
            {
                if (s != null && File.Exists(s.Exe))
                {
                    var v = System.Diagnostics.FileVersionInfo.GetVersionInfo(s.Exe).FileVersion;
                    if (!string.IsNullOrWhiteSpace(v)) return v.Trim();
                }
                // pas de version dans le programme (OrcaSlicer, Flash Studio) : celle que le slicer écrit dans ses réglages
                if (s != null && !string.IsNullOrEmpty(s.Conf))
                {
                    string conf = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), s.Conf);
                    if (File.Exists(conf))
                    {
                        var m = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(conf, Encoding.UTF8), "\"version\"\\s*:\\s*\"(\\d+(\\.\\d+)+)\"");
                        if (m.Success) return m.Groups[1].Value;
                    }
                }
            }
            catch { }
            return null;
        }

        /// <summary>
        /// Projet modèle fait d'après les profils système installés avec le slicer : imprimante (buse 0,4), son process et
        /// son filament par défaut. Sert quand aucun projet de cette imprimante n'a encore été enregistré.
        /// </summary>
        public static ProjectTemplate TemplateFromProfiles(SlicerApp slicer, Machine m, out string why)
        {
            why = "";
            try
            {
                if (slicer == null || string.IsNullOrEmpty(slicer.Exe)) { why = "slicer inconnu"; return null; }
                string prof = Path.Combine(Path.GetDirectoryName(slicer.Exe), @"resources\profiles");
                if (!Directory.Exists(prof)) { why = "profils de " + slicer.Name + " introuvables"; return null; }
                var js = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                string brand = Slicers.BrandOf(m.Name);
                foreach (var vendorFile in Directory.GetFiles(prof, "*.json"))
                {
                    string vendor = Path.GetFileNameWithoutExtension(vendorFile);
                    if (brand.Length > 0 && Slicers.BrandOf(vendor) != brand) continue;
                    string root = Path.Combine(prof, vendor);
                    var v = js.DeserializeObject(File.ReadAllText(vendorFile, Encoding.UTF8)) as Dictionary<string, object>;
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
                    // même imprimante exactement, buse 0,4 de préférence
                    string mname = machines.Keys.Where(k => SamePrinter(m.Name, k) && k.ToLowerInvariant().Contains("nozzle"))
                                                .OrderBy(k => System.Text.RegularExpressions.Regex.IsMatch(k, @"\b0\.4\b") ? 0 : 1).FirstOrDefault();
                    if (mname == null) continue;
                    var mach = FlattenProfile(root, machines, mname, js);
                    if (mach == null) continue;
                    object o2;
                    string pname = mach.TryGetValue("default_print_profile", out o2) ? o2 as string : null;
                    string fname = null;
                    if (mach.TryGetValue("default_filament_profile", out o2)) fname = o2 is object[] ? ((object[])o2).OfType<string>().FirstOrDefault() : o2 as string;
                    var procs = listOf("process_list"); var fils = listOf("filament_list");
                    var proc = pname != null ? FlattenProfile(root, procs, pname, js) : null;
                    var fil = fname != null ? FlattenProfile(root, fils, fname, js) : null;
                    if (proc == null || fil == null) { why = "profils incomplets pour « " + mname + " » (process « " + pname + " », filament « " + fname + " »)"; continue; }

                    var st = new Dictionary<string, object>();
                    foreach (var kv in proc) if (Array.IndexOf(ProfileMeta, kv.Key) < 0 && !kv.Key.StartsWith("compatible_")) st[kv.Key] = kv.Value;
                    foreach (var kv in mach) if (Array.IndexOf(ProfileMeta, kv.Key) < 0) st[kv.Key] = kv.Value;
                    var t = new ProjectTemplate { FromProfiles = true, FilamentCount = 1, Printer = mname };
                    foreach (var kv in fil)
                    {
                        if (Array.IndexOf(ProfileMeta, kv.Key) >= 0 || kv.Key.StartsWith("compatible_")) continue;
                        if (kv.Key == "filament_id") { st["filament_ids"] = new object[] { kv.Value }; t.FilamentKeys.Add("filament_ids"); continue; }
                        var arr = kv.Value as object[];
                        st[kv.Key] = arr != null ? (arr.Length > 0 ? new object[] { arr[0] } : arr) : new object[] { kv.Value };
                        t.FilamentKeys.Add(kv.Key);
                    }
                    string ver = AppVersion(slicer);
                    string app = slicer.Brand == "snapmaker" ? "Snapmaker_Orca-" + (ver ?? "2.4.0") : "BambuStudio-" + (ver ?? "2.3.2");
                    st["from"] = "project"; st["name"] = "project_settings"; st["version"] = app.Substring(app.IndexOf('-') + 1);
                    st["printer_settings_id"] = mname; st["print_settings_id"] = pname;
                    st["filament_settings_id"] = new object[] { fname }; t.FilamentKeys.Add("filament_settings_id");
                    st["filament_colour"] = new object[] { "#FFFFFF" };
                    st["flush_volumes_matrix"] = new object[] { "0" };   // remise à n×n filaments (purge 140 entre deux couleurs)
                    st["inherits_group"] = new object[] { "", "", "" };
                    st["different_settings_to_system"] = new object[] { "", "", "" };
                    st["compatible_printers"] = new object[0]; st["compatible_printers_condition"] = ""; st["compatible_prints"] = new object[0]; st["compatible_prints_condition"] = "";
                    object sem;
                    if (st.TryGetValue("single_extruder_multi_material", out sem) && Convert.ToString(sem, Inv) == "1") st["enable_prime_tower"] = "1";
                    t.Application = app;
                    t.File = slicer.Name + " — profils « " + mname + " », « " + pname + " », « " + fname + " »";
                    t.SettingsJson = js.Serialize(st);
                    object pa;
                    if (st.TryGetValue("printable_area", out pa) && pa is object[])
                    {
                        double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
                        foreach (var p in (object[])pa)
                        {
                            var xy = (p as string ?? "").Split('x'); double x, y;
                            if (xy.Length == 2 && double.TryParse(xy[0], NumberStyles.Float, Inv, out x) && double.TryParse(xy[1], NumberStyles.Float, Inv, out y))
                            { x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y); }
                        }
                        if (x1 > x0 && y1 > y0) { t.BedCx = (x0 + x1) / 2; t.BedCy = (y0 + y1) / 2; t.BedX0 = x0; t.BedY0 = y0; t.BedX1 = x1; t.BedY1 = y1; }
                    }
                    return t;
                }
                if (why.Length == 0) why = "pas de profil « " + m.Name + " » dans " + slicer.Name;
                return null;
            }
            catch (Exception ex) { why = "profils illisibles : " + ex.Message; return null; }
        }

        /// <summary>Lit les réglages d'un projet 3MF (null si ce n'est pas un projet de la famille Orca / Bambu).</summary>
        public static ProjectTemplate ReadTemplate(string file)
        {
            try
            {
                if (string.IsNullOrEmpty(file) || !file.EndsWith(".3mf", StringComparison.OrdinalIgnoreCase) || !File.Exists(file)) return null;
                using (var zip = ZipFile.OpenRead(file))
                {
                    var ps = zip.GetEntry("Metadata/project_settings.config");
                    if (ps == null) return null;
                    var t = new ProjectTemplate { File = file };
                    using (var r = new StreamReader(ps.Open(), Encoding.UTF8)) t.SettingsJson = r.ReadToEnd();
                    var js = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                    var d = js.DeserializeObject(t.SettingsJson) as Dictionary<string, object>;
                    if (d == null) return null;
                    object o;
                    if (!d.TryGetValue("filament_colour", out o) || !(o is object[])) return null;
                    t.FilamentCount = ((object[])o).Length;
                    t.Printer = d.TryGetValue("printer_settings_id", out o) ? o as string ?? "" : "";
                    if (d.TryGetValue("printable_area", out o) && o is object[])
                    {
                        double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
                        foreach (var p in (object[])o)
                        {
                            var xy = (p as string ?? "").Split('x');
                            double x, y;
                            if (xy.Length == 2 && double.TryParse(xy[0], NumberStyles.Float, Inv, out x) && double.TryParse(xy[1], NumberStyles.Float, Inv, out y))
                            { x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y); }
                        }
                        if (x1 > x0 && y1 > y0) { t.BedCx = (x0 + x1) / 2; t.BedCy = (y0 + y1) / 2; t.BedX0 = x0; t.BedY0 = y0; t.BedX1 = x1; t.BedY1 = y1; }
                    }
                    var root = zip.GetEntry("3D/3dmodel.model");
                    if (root != null)
                        using (var r = new StreamReader(root.Open(), Encoding.UTF8))
                        {
                            var buf = new char[8192]; int k = r.Read(buf, 0, buf.Length);
                            var m = System.Text.RegularExpressions.Regex.Match(new string(buf, 0, k), "<metadata name=\"Application\">([^<]*)</metadata>");
                            if (m.Success) t.Application = m.Groups[1].Value;
                        }
                    if (string.IsNullOrEmpty(t.Application)) t.Application = "BambuStudio-2.3.4";
                    foreach (var e in zip.Entries)
                        if (System.Text.RegularExpressions.Regex.IsMatch(e.FullName, @"^Metadata/(filament|machine|process)_settings_\d+\.config$"))
                            using (var s = e.Open()) using (var ms = new MemoryStream()) { s.CopyTo(ms); t.Presets[e.FullName] = ms.ToArray(); }
                    return t;
                }
            }
            catch { return null; }
        }

        /// <summary>
        /// Projet servant de modèle pour la machine : le fichier ouvert ou un projet récent de Snapmaker Orca, de la même
        /// imprimante et avec autant de filaments que de bobines. Null s'il n'y en a pas (why dit pourquoi).
        /// </summary>
        public static ProjectTemplate FindTemplate(string openFile, Machine m, out string why) { return FindTemplate(openFile, m, out why, null); }

        /// <summary>
        /// Idem, dans les projets récents d'un slicer donné (Snapmaker Orca par défaut). Hors Snapmaker Orca, le projet doit
        /// être de la même imprimante exactement (Kobra 3 Max ≠ Kobra 3 Max V2) mais peut avoir un autre nombre de filaments.
        /// </summary>
        public static ProjectTemplate FindTemplate(string openFile, Machine m, out string why, SlicerApp slicer)
        {
            why = "";
            bool snap = slicer == null || slicer.Brand == "snapmaker";
            string appName = slicer == null ? "Snapmaker Orca" : slicer.Name;
            var files = new List<string>();
            if (openFile != null) files.Add(openFile);
            try
            {
                string conf = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), snap || string.IsNullOrEmpty(slicer.Conf) ? @"Snapmaker_Orca\Snapmaker_Orca.conf" : slicer.Conf);
                if (File.Exists(conf))
                {
                    var txt = File.ReadAllText(conf, Encoding.UTF8);
                    var rp = System.Text.RegularExpressions.Regex.Match(txt, "\"recent_projects\"\\s*:\\s*\\{([^}]*)\\}");
                    if (rp.Success)
                        foreach (System.Text.RegularExpressions.Match f in System.Text.RegularExpressions.Regex.Matches(rp.Groups[1].Value, "\"\\d+\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\""))
                            files.Add(f.Groups[1].Value.Replace("\\\\", "\\"));
                }
            }
            catch { }
            ProjectTemplate best = null; int bestScore = 0;
            var seen = new List<string>();
            foreach (var f in files.Take(16))
            {
                var t = ReadTemplate(f);
                if (t == null) continue;
                int sc = SpoolImport.Score(m.Name, t.Printer);
                seen.Add(Path.GetFileName(f) + " (" + t.Printer + ", " + t.FilamentCount + " filaments)");
                if (sc <= 0) continue;
                // projet d'un slicer d'une autre famille (Creality Print…) : ses réglages ne se relisent pas tels quels
                if (!OrcaFamily(t.Application)) continue;
                bool sameCount = t.FilamentCount == m.Spools.Count;
                // autre nombre de filaments (le projet est remis au bon nombre) ou autre slicer : même imprimante exactement
                if ((!snap || !sameCount) && !SamePrinter(m.Name, t.Printer)) continue;
                // projet fait avec un profil au G-code d'une autre imprimante (Bambu P1S dans une Kobra…) : jamais repris
                string foreign = ForeignMachineGcode(t.SettingsJson, m.Name);
                if (foreign != null) { seen[seen.Count - 1] += " — écarté : G-code de « " + foreign + " »"; continue; }
                if (sameCount) sc += 4;   // même nombre de filaments : réglages repris tels quels
                if (f == openFile) sc += 3;   // à imprimante égale, le fichier ouvert d'abord
                if (sc > bestScore) { best = t; bestScore = sc; }
            }
            if (best == null)
            {
                why = "aucun projet " + appName + " de l'imprimante « " + m.Name + " » trouvé" +
                      (seen.Count > 0 ? " (vus : " + string.Join(" ; ", seen.Take(4)) + ")" : "");
                // pas de projet enregistré : on part des profils de l'imprimante installés avec le slicer
                string why2;
                best = TemplateFromProfiles(slicer ?? Slicers.SnapmakerOrca(), m, out why2);
                if (best == null) why += " ; " + why2;
                // OrcaSlicer 2.5 range ses profils dans un format compilé : on prend ceux de la même imprimante chez un autre slicer
                // de la famille Orca (celui de la marque, puis Snapmaker Orca) ; le slicer visé les relit comme réglages du projet
                if (best == null && slicer != null)
                {
                    var others = new List<SlicerApp>();
                    var own = Slicers.Recommended(m.Name, true);
                    if (own != null) others.Add(own);
                    var so = Slicers.SnapmakerOrca();
                    if (so != null) others.Add(so);
                    others.AddRange(Slicers.Installed().Where(x => x.ReadsPaint));
                    foreach (var o in others.Distinct().Where(x => x != slicer))
                    {
                        string w3;
                        best = TemplateFromProfiles(o, m, out w3);
                        if (best != null)
                        {
                            why += " ; profils de l'imprimante pris dans " + o.Name;
                            break;
                        }
                    }
                }
            }
            // modèle fait par un autre slicer (projet récent ou profils d'origine) : rendu lisible par le slicer visé
            if (best != null)
            {
                string a = AdaptTemplate(best, slicer ?? Slicers.SnapmakerOrca());
                if (a != null) why += (why.Length > 0 ? " ; " : "") + a;
            }
            return best;
        }

        /// <summary>
        /// Modèle de projet rendu lisible par le slicer visé : marque d'application (OrcaSlicer refuse « Snapmaker_Orca-2.4… »,
        /// Flash Studio refuse un projet d'une version plus récente que lui), G-code et réglages (voir AdaptGcode). Null si rien n'a changé.
        /// </summary>
        public static string AdaptTemplate(ProjectTemplate t, SlicerApp target)
        {
            if (t == null || target == null || string.IsNullOrEmpty(t.SettingsJson)) return null;
            var js = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var st = js.DeserializeObject(t.SettingsJson) as Dictionary<string, object>;
            if (st == null) return null;
            var said = new List<string>();
            string app = t.Application ?? "";
            if (target.Brand != "snapmaker" && app.StartsWith("Snapmaker", StringComparison.OrdinalIgnoreCase))
            { app = "BambuStudio-2.3.2"; st["version"] = "2.3.2"; }
            Version tv = ParseVersion(app.Contains("-") ? app.Substring(app.LastIndexOf('-') + 1) : app), sv = ParseVersion(AppVersion(target));
            if (tv != null && sv != null && tv > sv)
            {
                string v = sv.ToString();
                app = (app.Contains("-") ? app.Substring(0, app.LastIndexOf('-')) : "BambuStudio") + "-" + v; st["version"] = v;
                said.Add("projet marqué version " + v + " (" + target.Name + " refuse les versions plus récentes que lui)");
            }
            if (app != (t.Application ?? "")) t.Application = app;
            int n = AdaptGcode(st, target);
            if (n > 0) said.Add("G-code et réglages adaptés à " + target.Name);
            t.SettingsJson = js.Serialize(st);
            // surface imprimable peut-être rétrécie (zones interdites Anycubic) : placement des objets et de la tour d'après elle
            object pa;
            if (st.TryGetValue("printable_area", out pa))
            {
                var bp = BedPoints(pa);
                if (bp.Count >= 3)
                {
                    double x0 = bp.Min(p => p[0]), y0 = bp.Min(p => p[1]), x1 = bp.Max(p => p[0]), y1 = bp.Max(p => p[1]);
                    if (x1 > x0 && y1 > y0) { t.BedX0 = x0; t.BedY0 = y0; t.BedX1 = x1; t.BedY1 = y1; t.BedCx = (x0 + x1) / 2; t.BedCy = (y0 + y1) / 2; }
                }
            }
            // préréglages du projet (imprimante, process, filaments) : mêmes corrections
            foreach (var k in t.Presets.Keys.ToList())
            {
                try
                {
                    var d = js.DeserializeObject(Encoding.UTF8.GetString(t.Presets[k])) as Dictionary<string, object>;
                    if (d != null && AdaptGcode(d, target) > 0) t.Presets[k] = new UTF8Encoding(false).GetBytes(js.Serialize(d));
                }
                catch { }
            }
            return said.Count > 0 ? string.Join(" ; ", said) : null;
        }

        static Version ParseVersion(string s)
        {
            var m = System.Text.RegularExpressions.Regex.Match(s ?? "", @"\d+(\.\d+){1,3}");
            if (!m.Success) return null;
            var p = m.Value.Split('.').Select(x => int.Parse(x, Inv)).ToList();
            while (p.Count < 3) p.Add(0);
            return p.Count == 3 ? new Version(p[0], p[1], p[2]) : new Version(p[0], p[1], p[2], p[3]);
        }

        // variables de G-code propres à un slicer : un autre slicer refuse de trancher (« Not a variable name ») ;
        // on les remplace par une valeur fixe quand le G-code part dans un slicer d'une autre marque
        static readonly string[][] OwnGcodeVars = {
            // Snapmaker Orca, U1 : caisson 0 = garder chaud (ABS…), 1 = refroidir doucement, 2 = refroidir fort ; 1 convient au PLA
            new[] { "snapmaker", "chamber_cooling_mode", "1" },
        };

        // réglages qu'un slicer vérifie (plage permise) alors qu'un autre y met une valeur hors plage : marque du slicer qui vérifie, clé, min, max
        // (Anycubic Slicer Next met 0 à retraction_distances_when_cut ; Snapmaker Orca refuse le projet : « 0 not in range [10,18] »)
        static readonly object[][] CheckedRanges = {
            new object[] { "*", "retraction_distances_when_cut", 10.0, 18.0 },
            // Anycubic Slicer Next laisse « nil » (pas de valeur) ; OrcaSlicer et Flash Studio refusent : « nil not in range [0, 1500] » (0 = température de la buse)
            new object[] { "*", "filament_flush_temp", 0.0, 1500.0 },
        };

        static object ClampValue(object v, double min, double max, ref bool changed)
        {
            var arr = v as object[];
            if (arr != null)
            {
                var res = new object[arr.Length];
                for (int i = 0; i < arr.Length; i++) res[i] = ClampValue(arr[i], min, max, ref changed);
                return res;
            }
            double d;
            string sv = Convert.ToString(v, Inv);
            if (sv == "nil") { changed = true; return min.ToString(Inv); }   // pas de valeur : la plus petite permise
            if (!double.TryParse(sv, NumberStyles.Float, Inv, out d) || (d >= min && d <= max)) return v;
            changed = true;
            return Math.Max(min, Math.Min(max, d)).ToString(Inv);
        }

        /// <summary>
        /// Réglages pris chez un autre slicer rendus acceptables par le slicer visé : G-code de l'imprimante (démarrage, fin,
        /// changement…) sans les variables propres à l'autre slicer, valeurs ramenées dans les plages que le slicer visé vérifie.
        /// </summary>
        public static int AdaptGcode(Dictionary<string, object> st, SlicerApp target)
        {
            int n = 0;
            if (st == null || target == null) return 0;
            foreach (var r in CheckedRanges)
            {
                object v;
                if (((string)r[0] != "*" && (string)r[0] != target.Brand) || !st.TryGetValue((string)r[1], out v)) continue;
                bool ch = false;
                var nv = ClampValue(v, (double)r[2], (double)r[3], ref ch);
                if (ch) { st[(string)r[1]] = nv; n++; }
            }
            foreach (var key in st.Keys.Where(k => k.EndsWith("_gcode") || k.EndsWith("gcode_template")).ToList())
            {
                var s = st[key] as string;
                if (string.IsNullOrEmpty(s)) continue;
                foreach (var v in OwnGcodeVars)
                {
                    if (v[0] == target.Brand || s.IndexOf(v[1], StringComparison.Ordinal) < 0) continue;
                    s = System.Text.RegularExpressions.Regex.Replace(s, @"\b" + v[1] + @"\b", v[2]); n++;
                }
                // G-code Anycubic (Kobra 4, changement de filament) : « { local loops_ = loops_ - 1 } » redéclare une variable ;
                // Flash Studio refuse (« Expecting tag alternative ») mais accepte la simple affectation « { loops_ = loops_ - 1 } »
                if (target.Brand == "flashforge")
                {
                    var re = new System.Text.RegularExpressions.Regex(@"\{\s*local\s+(\w+)\s*=\s*\1\b");
                    if (re.IsMatch(s)) { s = re.Replace(s, "{ $1 = $1"); n++; }
                }
                st[key] = s;
            }
            if (target.Brand != "anycubic") n += FixExcludeArea(st);
            return n;
        }

        static List<double[]> BedPoints(object v)
        {
            var res = new List<double[]>();
            var arr = v as object[];
            if (arr == null) { var s = v as string; if (s == null) return res; arr = s.Split(',').Cast<object>().ToArray(); }
            foreach (var o in arr)
            {
                var xy = (Convert.ToString(o, Inv) ?? "").Split('x'); double x, y;
                if (xy.Length == 2 && double.TryParse(xy[0].Trim(), NumberStyles.Float, Inv, out x) && double.TryParse(xy[1].Trim(), NumberStyles.Float, Inv, out y))
                    res.Add(new[] { x, y });
            }
            return res;
        }

        /// <summary>
        /// Zones interdites du plateau à la manière d'Anycubic Slicer Next : plusieurs rectangles de 4 points mis bout à bout
        /// (Kobra 3 Max : une bande de 3 mm à gauche et une à droite). Les autres slicers n'y lisent qu'un seul polygone, qui couvre
        /// alors tout le plateau (« too close to exclusion area » pour n'importe quel objet).
        /// </summary>
        public static bool SplitExcludeArea(object v) { var p = BedPoints(v); return p.Count > 4 && p.Count % 4 == 0; }

        /// <summary>
        /// Zones interdites façon Anycubic traduites pour les autres slicers : une bande le long d'un bord rétrécit la surface
        /// imprimable (même effet), les rectangles plats sont ignorés, il reste au plus une zone interdite (la plus grande).
        /// </summary>
        static int FixExcludeArea(Dictionary<string, object> st)
        {
            object v, pa;
            if (!st.TryGetValue("bed_exclude_area", out v) || !SplitExcludeArea(v)) return 0;
            var pts = BedPoints(v);
            var bed = st.TryGetValue("printable_area", out pa) ? BedPoints(pa) : new List<double[]>();
            if (bed.Count < 3) return 0;
            double bx0 = bed.Min(p => p[0]), by0 = bed.Min(p => p[1]), bx1 = bed.Max(p => p[0]), by1 = bed.Max(p => p[1]);
            double nx0 = bx0, ny0 = by0, nx1 = bx1, ny1 = by1, keepArea = 0;
            double[] keep = null;
            const double e = 0.01;
            for (int i = 0; i + 3 < pts.Count; i += 4)
            {
                var r = pts.Skip(i).Take(4).ToList();
                double x0 = r.Min(p => p[0]), y0 = r.Min(p => p[1]), x1 = r.Max(p => p[0]), y1 = r.Max(p => p[1]);
                if (x1 - x0 < e || y1 - y0 < e) continue;   // rectangle plat : rien d'interdit
                bool fullH = y0 <= by0 + e && y1 >= by1 - e, fullW = x0 <= bx0 + e && x1 >= bx1 - e;
                if (fullH && x0 <= bx0 + e) nx0 = Math.Max(nx0, x1);
                else if (fullH && x1 >= bx1 - e) nx1 = Math.Min(nx1, x0);
                else if (fullW && y0 <= by0 + e) ny0 = Math.Max(ny0, y1);
                else if (fullW && y1 >= by1 - e) ny1 = Math.Min(ny1, y0);
                else if ((x1 - x0) * (y1 - y0) > keepArea) { keepArea = (x1 - x0) * (y1 - y0); keep = new[] { x0, y0, x1, y1 }; }
            }
            Func<double, double, string> P = (x, y) => x.ToString("0.###", Inv) + "x" + y.ToString("0.###", Inv);
            bool asText = v is string;
            Func<object[], object> Out = a => asText ? (object)string.Join(",", a.Select(o => (string)o)) : a;
            if (nx1 - nx0 > 10 && ny1 - ny0 > 10 && (nx0 != bx0 || ny0 != by0 || nx1 != bx1 || ny1 != by1))
                st["printable_area"] = Out(new object[] { P(nx0, ny0), P(nx1, ny0), P(nx1, ny1), P(nx0, ny1) });
            st["bed_exclude_area"] = Out(keep == null ? new object[] { "0x0" } : new object[] { P(keep[0], keep[1]), P(keep[2], keep[1]), P(keep[2], keep[3]), P(keep[0], keep[3]) });
            return 1;
        }

        /// <summary>
        /// G-code de démarrage d'une autre imprimante dans des réglages (profil fait avec l'assistant d'un slicer à partir d'une
        /// Bambu P1S…) : renvoie le nom de cette imprimante (« P1S-0.4 »), ou null.
        /// </summary>
        public static string ForeignMachineGcode(string text, string machine)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var m = System.Text.RegularExpressions.Regex.Match(text, @";=+\s*machine:\s*([A-Za-z0-9 ._+-]+?)\s*=+");
            if (!m.Success) return null;
            string other = m.Groups[1].Value.Trim();
            string model = System.Text.RegularExpressions.Regex.Replace(other, @"-?\d+(\.\d+)?$", "").Trim();
            if (model.Length == 0 || (machine ?? "").IndexOf(model, StringComparison.OrdinalIgnoreCase) >= 0) return null;
            return other;
        }

        /// <summary>Projet écrit par un slicer de la famille Bambu / Orca (Snapmaker Orca, OrcaSlicer, Anycubic Slicer Next, Flash Studio).</summary>
        static bool OrcaFamily(string app)
        {
            app = (app ?? "").ToLowerInvariant();
            return app.StartsWith("bambustudio") || app.StartsWith("snapmaker_orca") || app.StartsWith("orca") || app.StartsWith("anycubic") || app.StartsWith("flash");
        }

        /// <summary>Même modèle d'imprimante au sens large (la marque peut manquer d'un côté) : « Kobra 3 Max » = « Anycubic Kobra 3 Max 0.4 nozzle ».</summary>
        public static bool SameFamily(string machine, string printer)
        {
            Func<string, HashSet<string>> words = s => new HashSet<string>(
                System.Text.RegularExpressions.Regex.Replace((s ?? "").ToLowerInvariant(), @"\(.*?\)|\d+(\.\d+)?\s*(mm\s*)?(nozzle|nzl)|nozzle|perso|combo|mr duss|#\d+", " ")
                .Split(new[] { ' ', '-', '_' }, StringSplitOptions.RemoveEmptyEntries));
            var a = words(machine); var b = words(printer);
            if (a.Count == 0 || b.Count == 0) return true;
            foreach (var brand in new[] { "anycubic", "snapmaker", "creality", "flashforge", "bambu", "lab", "prusa" }) { a.Remove(brand); b.Remove(brand); }
            return a.SetEquals(b);
        }

        /// <summary>Même imprimante exactement : mêmes mots (hors buse, « Combo », « #2 »), ex. Kobra 3 Max ≠ Kobra 3 Max V2.</summary>
        public static bool SamePrinter(string machine, string printer)
        {
            Func<string, HashSet<string>> words = s => new HashSet<string>(
                System.Text.RegularExpressions.Regex.Replace((s ?? "").ToLowerInvariant(), @"\(.*?\)|\d+(\.\d+)?\s*(mm\s*)?(nozzle|nzl)|nozzle|perso|combo|#\d+", " ")
                .Split(new[] { ' ', '-', '_' }, StringSplitOptions.RemoveEmptyEntries));
            var a = words(machine); var b = words(printer);
            return a.Count > 0 && a.SetEquals(b);
        }

        // ------------------------------------------------------------------ filaments d'un projet : nombre, mélanges
        static readonly string[] FilamentKeysBuiltIn = {
            "activate_air_filtration", "activate_chamber_temp_control", "additional_cooling_fan_speed", "chamber_temperature", "chamber_temperatures",
            "close_fan_the_first_x_layers", "complete_print_exhaust_fan_speed", "cool_plate_temp", "cool_plate_temp_initial_layer", "default_filament_colour",
            "during_print_exhaust_fan_speed", "enable_overhang_bridge_fan", "enable_pressure_advance", "eng_plate_temp", "eng_plate_temp_initial_layer",
            "fan_cooling_layer_time", "fan_max_speed", "fan_min_speed", "full_fan_speed_layer", "hot_plate_temp", "hot_plate_temp_initial_layer", "idle_temperature",
            "nozzle_temperature", "nozzle_temperature_initial_layer", "nozzle_temperature_range_high", "nozzle_temperature_range_low", "overhang_fan_speed",
            "overhang_fan_threshold", "pressure_advance", "reduce_fan_stop_start_freq", "required_nozzle_HRC", "slow_down_for_layer_cooling", "slow_down_layer_time",
            "slow_down_min_speed", "support_material_interface_fan_speed", "temperature_vitrification", "textured_plate_temp", "textured_plate_temp_initial_layer",
            "supertack_plate_temp", "supertack_plate_temp_initial_layer", "dont_slow_down_outer_wall", "adaptive_pressure_advance", "adaptive_pressure_advance_model",
            "adaptive_pressure_advance_overhangs", "adaptive_pressure_advance_bridges", "volumetric_speed_coefficients" };

        /// <summary>Réglages « par filament » d'un slicer : ceux de son profil de filament commun, plus une liste connue.</summary>
        public static HashSet<string> FilamentKeys(SlicerApp slicer)
        {
            var keys = new HashSet<string>(FilamentKeysBuiltIn);
            try
            {
                if (slicer != null && !string.IsNullOrEmpty(slicer.Exe))
                {
                    string prof = Path.Combine(Path.GetDirectoryName(slicer.Exe), @"resources\profiles");
                    if (Directory.Exists(prof))
                    {
                        var js = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                        foreach (var f in Directory.GetFiles(prof, "fdm_filament_common.json", SearchOption.AllDirectories).Take(6))
                        {
                            var d = js.DeserializeObject(File.ReadAllText(f, Encoding.UTF8)) as Dictionary<string, object>;
                            if (d != null) foreach (var k in d.Keys) if (k != "type" && k != "name" && k != "from" && k != "instantiation" && !k.StartsWith("compatible_")) keys.Add(k);
                        }
                    }
                }
            }
            catch { }
            return keys;
        }

        /// <summary>
        /// Refait les filaments d'un projet : le filament j du nouveau projet prend les réglages du filament src[j] de l'ancien
        /// (tous les réglages « par filament », la matrice de purge comprise).
        /// </summary>
        public static void RemapFilaments(Dictionary<string, object> st, int oldCount, int[] src, ICollection<string> keys)
        {
            int nn = src.Length;
            if (oldCount <= 0 || nn == 0) return;
            foreach (var key in st.Keys.ToList())
            {
                var arr = st[key] as object[];
                if (arr == null || arr.Length == 0) continue;
                if (key == "flush_volumes_matrix" && arr.Length == oldCount * oldCount)
                {
                    // deux filaments repris du même ancien filament sont quand même deux couleurs : la plus grande purge du projet (140 par défaut)
                    double big = 0;
                    for (int i = 0; i < oldCount; i++)
                        for (int j = 0; j < oldCount; j++)
                        {
                            double v;
                            if (i != j && double.TryParse(Convert.ToString(arr[i * oldCount + j], Inv), NumberStyles.Float, Inv, out v)) big = Math.Max(big, v);
                        }
                    object fallback = big > 0 ? big.ToString("0.###", Inv) : "140";
                    var mat = new object[nn * nn];
                    for (int i = 0; i < nn; i++)
                        for (int j = 0; j < nn; j++)
                            mat[i * nn + j] = i == j ? (object)"0" : src[i] == src[j] ? fallback : arr[Math.Min(src[i], oldCount - 1) * oldCount + Math.Min(src[j], oldCount - 1)];
                    st[key] = mat; continue;
                }
                if (key == "flush_volumes_vector" && arr.Length == 2 * oldCount)
                {
                    var vec = new object[2 * nn];
                    for (int i = 0; i < nn; i++) { int s = Math.Min(src[i], oldCount - 1); vec[2 * i] = arr[2 * s]; vec[2 * i + 1] = arr[2 * s + 1]; }
                    st[key] = vec; continue;
                }
                // réglage d'impression, puis un par filament, puis imprimante
                if ((key == "inherits_group" || key == "different_settings_to_system") && arr.Length == oldCount + 2)
                {
                    var g = new List<object> { arr[0] };
                    g.AddRange(src.Select(i => arr[1 + Math.Min(i, oldCount - 1)]));
                    g.Add(arr[arr.Length - 1]);
                    st[key] = g.ToArray(); continue;
                }
                if (arr.Length != oldCount && !(arr.Length == 1 && key.StartsWith("filament_mixed"))) continue;
                if (!key.StartsWith("filament_") && !keys.Contains(key)) continue;
                st[key] = src.Select(i => arr[Math.Min(i, arr.Length - 1)]).ToArray();
            }
        }

        /// <summary>Réglages « par filament » : ceux du slicer, plus ceux des filaments enregistrés dans le projet modèle (nozzle_temperature_HS…).</summary>
        public static HashSet<string> TemplateFilamentKeys(ProjectTemplate tpl, ICollection<string> slicerKeys)
        {
            var js = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var fkeys = new HashSet<string>(slicerKeys ?? FilamentKeysBuiltIn);
            fkeys.UnionWith(tpl.FilamentKeys);
            foreach (var kv in tpl.Presets)
            {
                if (!kv.Key.StartsWith("Metadata/filament_settings_", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    var fd = js.DeserializeObject(Encoding.UTF8.GetString(kv.Value)) as Dictionary<string, object>;
                    if (fd != null)
                        foreach (var key in fd.Keys)
                            if (key != "name" && key != "from" && key != "inherits" && key != "version" && key != "type" && key != "instantiation" &&
                                key != "setting_id" && key != "is_custom_defined" && !key.StartsWith("compatible_")) fkeys.Add(key);
                }
                catch { }
            }
            return fkeys;
        }

        /// <summary>Projet modèle avec un autre nombre de filaments : remis à n filaments (réglages du dernier filament repris).</summary>
        public static void FitFilamentCount(Dictionary<string, object> settings, ProjectTemplate tpl, int n, ICollection<string> fkeys, List<string> info)
        {
            if (tpl.FilamentCount == n || tpl.FilamentCount <= 0) return;
            RemapFilaments(settings, tpl.FilamentCount, Enumerable.Range(0, n).Select(i => Math.Min(i, tpl.FilamentCount - 1)).ToArray(), fkeys);
            if (info != null)
                info.Add("Projet modèle à " + tpl.FilamentCount + " filament(s) mis à " + n + " filaments (réglages de filament repris du projet : vérifie-les dans le slicer)");
        }

        /// <summary>Parts d'un mélange au format « Mixed Filament » (Orca, Anycubic Slicer Next) : « 0.7,0.3 ».</summary>
        static string MixRatios(MixRecipe r)
        {
            double tot = r.Pct.Sum();
            return string.Join(",", r.Pct.Select(p => (p / tot).ToString("0.####", Inv)));
        }

        public const string ColorMixingProcess = "0.10mm Color Mixing @Snapmaker U1 (0.4 nozzle)";

        /// <summary>Réglage système de Snapmaker Orca pour les mélanges (fichier JSON installé), null s'il est absent.</summary>
        public static string FindColorMixingPreset()
        {
            var roots = new List<string>();
            foreach (var pf in new[] { Environment.GetEnvironmentVariable("ProgramW6432"), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) })
                if (!string.IsNullOrEmpty(pf)) roots.Add(Path.Combine(pf, @"Snapmaker_Orca\resources\profiles\Snapmaker"));
            roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Snapmaker_Orca\system\Snapmaker"));
            foreach (var r in roots)
                try
                {
                    if (!Directory.Exists(r)) continue;
                    var f = Directory.GetFiles(r, ColorMixingProcess + ".json", SearchOption.AllDirectories).FirstOrDefault();
                    if (f != null) return f;
                }
                catch { }
            return null;
        }

        /// <summary>
        /// Projet Full Spectrum d'une U1 buse 0,4 : on applique le process « 0.10mm Color Mixing » de Snapmaker Orca
        /// (couches de 0,1 mm, conseillées pour que les mélanges se fondent). Renvoie la ligne d'info, ou null.
        /// </summary>
        public static string ApplyColorMixingProcess(Dictionary<string, object> settings, string printer)
        {
            if (printer == null) return null;
            if (printer.IndexOf("U1", StringComparison.OrdinalIgnoreCase) < 0 || printer.IndexOf("0.4", StringComparison.Ordinal) < 0)
                return ApplyUserMixingProcess(settings, printer);
            string f = FindColorMixingPreset();
            if (f == null) return null;
            try
            {
                var js = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                var preset = js.DeserializeObject(File.ReadAllText(f, Encoding.UTF8)) as Dictionary<string, object>;
                if (preset == null) return null;
                var skip = new HashSet<string> { "type", "name", "inherits", "from", "setting_id", "instantiation", "description", "compatible_printers" };
                int changed = 0;
                foreach (var kv in preset)
                {
                    if (skip.Contains(kv.Key) || !settings.ContainsKey(kv.Key) || !(kv.Value is string)) continue;
                    var cur = settings[kv.Key];
                    if (cur is object[]) { var arr = (object[])cur; settings[kv.Key] = arr.Select(x => (object)kv.Value).ToArray(); }
                    else settings[kv.Key] = kv.Value;
                    changed++;
                }
                settings["print_settings_id"] = ColorMixingProcess;
                return "Process : « " + ColorMixingProcess + " » (couches de 0,1 mm, réglage de Snapmaker pour les mélanges ; " + changed + " réglages repris)";
            }
            catch { return null; }
        }

        /// <summary>
        /// Autre imprimante que la U1 : process « 0.10mm Full Spectrum @… » de l'utilisateur dans Snapmaker Orca (s'il existe
        /// pour cette imprimante) ; on reprend ses réglages (couches fines). Renvoie la ligne d'info, ou null.
        /// </summary>
        static string ApplyUserMixingProcess(Dictionary<string, object> settings, string printer)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Snapmaker_Orca\user\default\process");
                if (!Directory.Exists(dir)) return null;
                var js = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                foreach (var f in Directory.GetFiles(dir, "*Full Spectrum*.json"))
                {
                    var preset = js.DeserializeObject(File.ReadAllText(f, Encoding.UTF8)) as Dictionary<string, object>;
                    if (preset == null) continue;
                    object cp; bool match = false;
                    if (preset.TryGetValue("compatible_printers", out cp) && cp is object[])
                        match = ((object[])cp).Any(x => string.Equals(x as string, printer, StringComparison.OrdinalIgnoreCase));
                    if (!match) continue;
                    var skip = new HashSet<string> { "type", "name", "inherits", "from", "setting_id", "instantiation", "description", "compatible_printers",
                                                     "compatible_printers_condition", "version", "print_settings_id" };
                    int changed = 0;
                    foreach (var kv in preset)
                    {
                        if (skip.Contains(kv.Key) || !settings.ContainsKey(kv.Key) || !(kv.Value is string)) continue;
                        var cur = settings[kv.Key];
                        if (cur is object[]) { var arr = (object[])cur; settings[kv.Key] = arr.Select(x => (object)kv.Value).ToArray(); }
                        else settings[kv.Key] = kv.Value;
                        changed++;
                    }
                    string name = Path.GetFileNameWithoutExtension(f);
                    settings["print_settings_id"] = name;
                    return "Process : « " + name + " » (le tien, couches fines ; " + changed + " réglages repris)";
                }
            }
            catch { }
            return null;
        }

        /// <summary>Emprise des objets sur le plateau (cases de 2 mm), pour placer la tour de purge à côté.</summary>
        sealed class Footprint
        {
            const double Cell = 2;
            readonly double _x0, _y0, _x1, _y1; readonly int _nx, _ny; readonly bool[] _occ;
            public Footprint(ProjectTemplate t)
            {
                _x0 = t.BedX0; _y0 = t.BedY0; _x1 = t.BedX1; _y1 = t.BedY1;
                _nx = Math.Max(1, (int)Math.Ceiling((_x1 - _x0) / Cell)); _ny = Math.Max(1, (int)Math.Ceiling((_y1 - _y0) / Cell));
                _occ = new bool[_nx * _ny];
            }
            int I(double x) { return Math.Max(0, Math.Min(_nx - 1, (int)Math.Floor((x - _x0) / Cell))); }
            int J(double y) { return Math.Max(0, Math.Min(_ny - 1, (int)Math.Floor((y - _y0) / Cell))); }
            public void Mark(double x0, double y0, double x1, double y1)
            {
                if (x1 < _x0 || y1 < _y0 || x0 > _x1 || y0 > _y1) return;
                int i1 = I(x1), j1 = J(y1);
                for (int j = J(y0); j <= j1; j++) for (int i = I(x0); i <= i1; i++) _occ[j * _nx + i] = true;
            }
            public bool Free(double x0, double y0, double x1, double y1, bool clip = false)
            {
                if (clip) { x0 = Math.Max(x0, _x0); y0 = Math.Max(y0, _y0); x1 = Math.Min(x1, _x1); y1 = Math.Min(y1, _y1); }
                if (x0 < _x0 || y0 < _y0 || x1 > _x1 || y1 > _y1) return false;
                int i1 = I(x1), j1 = J(y1);
                for (int j = J(y0); j <= j1; j++) for (int i = I(x0); i <= i1; i++) if (_occ[j * _nx + i]) return false;
                return true;
            }
        }

        static double Setting(Dictionary<string, object> st, string key, double def)
        {
            object o; double v;
            if (!st.TryGetValue(key, out o)) return def;
            if (o is object[] && ((object[])o).Length > 0) o = ((object[])o)[0];
            return o is string && double.TryParse((string)o, NumberStyles.Float, Inv, out v) ? v : def;
        }

        static string PlatesFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MrDuss", "plateaux.txt"); } }

        /// <summary>Morceaux d'une découpe envoyés au slicer : un par plateau (true), ou le moins de plateaux possible (false, par défaut).</summary>
        public static bool OnePiecePerPlate
        {
            get { try { return File.Exists(PlatesFile) && File.ReadAllText(PlatesFile).Trim() == "un-par-plateau"; } catch { return false; } }
            set { try { Directory.CreateDirectory(Path.GetDirectoryName(PlatesFile)); File.WriteAllText(PlatesFile, value ? "un-par-plateau" : "le-moins-possible"); } catch { } }
        }

        static double[] Extent(float[] P)
        {
            var b = new[] { double.MaxValue, double.MaxValue, double.MaxValue, double.MinValue, double.MinValue, double.MinValue };
            for (int i = 0; i + 2 < P.Length; i += 3)
                for (int k = 0; k < 3; k++) { b[k] = Math.Min(b[k], P[i + k]); b[k + 3] = Math.Max(b[k + 3], P[i + k]); }
            return b;
        }

        /// <summary>
        /// Morceaux d'une découpe (pièces séparées) : s'ils ne tiennent pas ensemble sur le plateau, ou si l'on veut un morceau par plateau,
        /// chacun garde sa vraie taille et va sur un plateau (rangés le moins de plateaux possible). Les sommets P sont posés à leur place
        /// sur LEUR plateau (coordonnées du plateau 1) ; plateOf = plateau de chaque pièce. Rend le nombre de plateaux (1 = rien changé).
        /// </summary>
        static int SpreadPlates(float[] P, int[] vp, int pieces, ProjectTemplate tpl, bool tower, int[] plateOf, out string note)
        {
            note = null;
            const double Margin = 6, Gap = 8, Tower = 52;
            double bw = tpl.BedX1 - tpl.BedX0 - 2 * Margin, bh = tpl.BedY1 - tpl.BedY0 - 2 * Margin;
            if (bw <= 10 || bh <= 10) return 1;
            var b = new double[pieces * 6];
            for (int c = 0; c < pieces; c++) { b[c * 6] = b[c * 6 + 1] = double.MaxValue; b[c * 6 + 3] = b[c * 6 + 4] = double.MinValue; }
            for (int i = 0; i < vp.Length; i++)
            {
                int c = Math.Min(pieces - 1, vp[i]);
                b[c * 6] = Math.Min(b[c * 6], P[i * 3]); b[c * 6 + 1] = Math.Min(b[c * 6 + 1], P[i * 3 + 1]);
                b[c * 6 + 3] = Math.Max(b[c * 6 + 3], P[i * 3]); b[c * 6 + 4] = Math.Max(b[c * 6 + 4], P[i * 3 + 1]);
            }
            var live = Enumerable.Range(0, pieces).Where(c => b[c * 6 + 3] >= b[c * 6]).ToList();
            if (live.Count < 2) return 1;
            double uw = bw - (tower ? Tower : 0), uh = bh;   // la place de la tour de purge reste libre sur la droite
            var all = Extent(P);
            bool one = OnePiecePerPlate;
            if (!one && all[3] - all[0] <= uw && all[4] - all[1] <= uh) return 1;   // tout tient déjà sur un plateau
            // un morceau trop large mais qui tient tourné d'un quart de tour : on le tourne
            var turn = new bool[pieces];
            foreach (int c in live)
            {
                double w0 = b[c * 6 + 3] - b[c * 6], h0 = b[c * 6 + 4] - b[c * 6 + 1];
                if ((w0 > bw || h0 > bh) && h0 <= bw && w0 <= bh) turn[c] = true;
            }
            if (turn.Any(q => q))
            {
                for (int i = 0; i < vp.Length; i++)
                {
                    int c = Math.Min(pieces - 1, vp[i]); if (!turn[c]) continue;
                    double cx = (b[c * 6] + b[c * 6 + 3]) / 2, cy = (b[c * 6 + 1] + b[c * 6 + 4]) / 2, x0 = P[i * 3] - cx, y0 = P[i * 3 + 1] - cy;
                    P[i * 3] = (float)(cx - y0); P[i * 3 + 1] = (float)(cy + x0);
                }
                foreach (int c in live)
                    if (turn[c])
                    {
                        double cx = (b[c * 6] + b[c * 6 + 3]) / 2, cy = (b[c * 6 + 1] + b[c * 6 + 4]) / 2, hw = (b[c * 6 + 4] - b[c * 6 + 1]) / 2, hh = (b[c * 6 + 3] - b[c * 6]) / 2;
                        b[c * 6] = cx - hw; b[c * 6 + 3] = cx + hw; b[c * 6 + 1] = cy - hh; b[c * 6 + 4] = cy + hh;
                    }
            }
            if (live.Any(c => b[c * 6 + 3] - b[c * 6] > bw || b[c * 6 + 4] - b[c * 6 + 1] > bh)) return 1;   // un morceau seul est trop grand : réduit plus loin
            // rangement : par rangées, du plus haut au plus bas ; plateau suivant quand c'est plein
            var order = one ? live : live.OrderByDescending(c => b[c * 6 + 4] - b[c * 6 + 1]).ToList();
            var px = new double[pieces]; var py = new double[pieces];
            int plate = 0; double x = 0, y = 0, rowH = 0; bool first = true;
            foreach (int c in order)
            {
                double w = b[c * 6 + 3] - b[c * 6], h = b[c * 6 + 4] - b[c * 6 + 1];
                if (!first)
                {
                    if (one) { plate++; x = 0; y = 0; rowH = 0; }
                    else
                    {
                        // seul sur sa plaque, un morceau peut prendre la place de la tour (le slicer la mettra ailleurs)
                        if (x + w > uw) { x = 0; y += rowH + Gap; rowH = 0; }
                        if (y + h > uh) { plate++; x = 0; y = 0; rowH = 0; }
                    }
                }
                first = false;
                plateOf[c] = plate; px[c] = x; py[c] = y;
                x += w + Gap; rowH = Math.Max(rowH, h);
            }
            int plates = plate + 1;
            if (plates < 2) return 1;
            // chaque plateau : son rangement centré en hauteur, collé à gauche (la tour de purge va à droite)
            for (int p = 0; p < plates; p++)
            {
                var on = live.Where(c => plateOf[c] == p).ToList();
                double lw = on.Max(c => px[c] + b[c * 6 + 3] - b[c * 6]), lh = on.Max(c => py[c] + b[c * 6 + 4] - b[c * 6 + 1]);
                double x0 = tpl.BedX0 + Margin + (tower ? 0 : (bw - lw) / 2), y0 = tpl.BedCy - lh / 2;
                foreach (int c in on) { px[c] += x0 - b[c * 6]; py[c] += y0 - b[c * 6 + 1]; }
            }
            for (int i = 0; i < vp.Length; i++) { int c = Math.Min(pieces - 1, vp[i]); P[i * 3] += (float)px[c]; P[i * 3 + 1] += (float)py[c]; }
            var fr = CultureInfo.GetCultureInfo("fr-FR");
            string who = string.IsNullOrEmpty(tpl.Printer) ? "l'imprimante" : "« " + tpl.Printer + " »";
            note = live.Count + " morceaux répartis sur " + plates + " plateaux de " + who + " (" + Math.Round(tpl.BedX1 - tpl.BedX0).ToString(fr) + " × " +
                   Math.Round(tpl.BedY1 - tpl.BedY0).ToString(fr) + " mm), à leur vraie taille" + (one ? " : un morceau par plateau." : " : le moins de plateaux possible.") +
                   " Dans le slicer, « Trancher tous les plateaux », puis imprime-les un par un.";
            return plates;
        }

        /// <summary>
        /// Fait tenir le modèle (sommets P, modifiés en place) sur le plateau et sous la hauteur maxi de l'imprimante du projet :
        /// quart de tour si ça suffit, sinon réduction uniforme (avec la place de la tour de purge). box = x0,y0,z0,x1,y1,z1 après coup.
        /// Rend la phrase à afficher, ou null si le modèle tenait déjà.
        /// </summary>
        static string FitToBed(float[] P, Dictionary<string, object> st, ProjectTemplate tpl, bool tower, double[] box)
        {
            Func<double[]> ext = () =>
            {
                var b = new[] { double.MaxValue, double.MaxValue, double.MaxValue, double.MinValue, double.MinValue, double.MinValue };
                for (int i = 0; i + 2 < P.Length; i += 3)
                    for (int k = 0; k < 3; k++) { b[k] = Math.Min(b[k], P[i + k]); b[k + 3] = Math.Max(b[k + 3], P[i + k]); }
                return b;
            };
            var e = ext();
            Array.Copy(e, box, 6);
            if (P.Length < 3) return null;
            double sx = e[3] - e[0], sy = e[4] - e[1], sz = e[5] - e[2];
            const double Margin = 6;
            double bw = tpl.BedX1 - tpl.BedX0 - 2 * Margin, bh = tpl.BedY1 - tpl.BedY0 - 2 * Margin;
            double hz = Setting(st, "printable_height", 0) - 1;
            if (bw <= 10 || bh <= 10 || sx <= 0 || sy <= 0) return null;
            Func<double, double, double, double, double> scale = (w, h, a, b) =>
                Math.Min(1, Math.Min(w / a, Math.Min(h / b, hz > 10 && sz > 0 ? hz / sz : 1)));
            double s0 = scale(bw, bh, sx, sy), s1 = scale(bw, bh, sy, sx);
            bool turn = s1 > s0 + 0.005;
            double s = Math.Max(s0, s1);
            if (s >= 0.999 && !turn) return null;
            // réduit : on garde aussi la place de la tour de purge (45 mm + marge) sur un côté
            if (s < 0.999 && tower && Setting(st, "enable_prime_tower", 1) != 0)
            {
                double best = 0; bool bt = turn;
                foreach (var rot in new[] { false, true })
                {
                    double a = rot ? sy : sx, b = rot ? sx : sy;
                    double v = Math.Max(scale(bw - 52, bh, a, b), scale(bw, bh - 52, a, b));
                    if (v > best + 0.005) { best = v; bt = rot; }
                }
                if (best > 0.05) { s = best; turn = bt; }
            }
            double cx = (e[0] + e[3]) / 2, cy = (e[1] + e[4]) / 2;
            for (int i = 0; i + 2 < P.Length; i += 3)
            {
                double x = P[i] - cx, y = P[i + 1] - cy, z = P[i + 2] - e[2];
                if (turn) { double t = x; x = -y; y = t; }
                P[i] = (float)(cx + x * s); P[i + 1] = (float)(cy + y * s); P[i + 2] = (float)(e[2] + z * s);
            }
            Array.Copy(ext(), box, 6);
            var fr = CultureInfo.GetCultureInfo("fr-FR");
            string size = Math.Round(tpl.BedX1 - tpl.BedX0).ToString(fr) + " × " + Math.Round(tpl.BedY1 - tpl.BedY0).ToString(fr) +
                          (hz > 10 ? " × " + Math.Round(hz + 1).ToString(fr) : "") + " mm";
            string who = string.IsNullOrEmpty(tpl.Printer) ? "l'imprimante" : "« " + tpl.Printer + " »";
            if (s >= 0.999)
                return "Modèle tourné d'un quart de tour pour tenir sur le plateau de " + who + " (" + size + ").";
            return "! Modèle trop grand pour " + who + " (plateau " + size + ", modèle " + Math.Round(sx).ToString(fr) + " × " + Math.Round(sy).ToString(fr) + " × " +
                   Math.Round(sz).ToString(fr) + " mm) : réduit à " + Math.Round(s * 100).ToString(fr) + " %" + (turn ? " et tourné d'un quart de tour" : "") +
                   " pour que le slicer puisse faire le G-code. Pour garder la vraie taille, coupe-le en morceaux avec « Couper / taille… », ou envoie-le à une machine plus grande.";
        }

        /// <summary>
        /// Tour de purge (changements de filament) : si sa place du projet modèle tombe sur les objets, on la met à l'endroit
        /// libre du plateau le plus proche. Renvoie la ligne d'info, ou null si rien n'a changé.
        /// </summary>
        static string PlaceWipeTower(Dictionary<string, object> st, ProjectTemplate tpl, Footprint fp, int plate = 0)
        {
            if (Setting(st, "enable_prime_tower", 1) == 0) return null;
            // Flash Studio élargit la tour à environ 40 mm (U1 : 40,5 × 40,5 mm pour 30 mm réglés) : on réserve 45 × 45 mm
            double w = Math.Max(45, Setting(st, "prime_tower_width", 35)), brim = Setting(st, "prime_tower_brim_width", 3), depth = Math.Max(45, w), pad = Math.Max(0, brim) + 2;
            double cx = Setting(st, "wipe_tower_x", tpl.BedCx), cy = Setting(st, "wipe_tower_y", tpl.BedCy);
            // la place prévue par le projet modèle est gardée tant qu'elle ne touche aucun objet ET qu'elle tient sur le plateau
            // (un projet modèle d'une autre imprimante peut la mettre dehors : « un chemin du G-code va au-delà de la limite du plateau »)
            bool onBed = cx - pad >= tpl.BedX0 && cx + w + pad <= tpl.BedX1 && cy - pad >= tpl.BedY0 && cy + depth + pad <= tpl.BedY1;
            if (onBed && fp.Free(cx - pad, cy - pad, cx + w + pad, cy + depth + pad, true))
            {
                if (plate > 0) { SetPerPlate(st, "wipe_tower_x", plate, cx); SetPerPlate(st, "wipe_tower_y", plate, cy); }
                return null;
            }
            double bx = 0, by = 0, bd = double.MaxValue;
            for (double y = tpl.BedY0 + pad; y + depth + pad <= tpl.BedY1; y += 2)
                for (double x = tpl.BedX0 + pad; x + w + pad <= tpl.BedX1; x += 2)
                {
                    double d = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                    if (d < bd && fp.Free(x - pad, y - pad, x + w + pad, y + depth + pad)) { bd = d; bx = x; by = y; }
                }
            if (bd == double.MaxValue) return "! La tour de purge n'a pas de place libre à côté du modèle : dans le slicer, déplace-la ou réduis la taille du modèle.";
            SetPerPlate(st, "wipe_tower_x", plate, bx);
            SetPerPlate(st, "wipe_tower_y", plate, by);
            return plate > 0 ? null : "Tour de purge placée sur une zone libre du plateau (x " + bx.ToString("0", Inv) + ", y " + by.ToString("0", Inv) + " mm)";
        }

        /// <summary>
        /// Plateau 2 de pastilles possible dans ce slicer : Anycubic Slicer Next (2.0.0.7) plante au chargement de tout projet
        /// à 2 plateaux (essais en ligne de commande, même avec une seule pastille sur le 2e) ; Snapmaker Orca, OrcaSlicer et
        /// Flash Studio les tranchent plateau par plateau.
        /// </summary>
        public static bool SwatchPlatesOk(SlicerApp s) { return s == null || s.Brand != "anycubic"; }

        /// <summary>Réglage « par plateau » (wipe_tower_x…) : une valeur par plateau, les manquantes reprennent la 1re.</summary>
        static void SetPerPlate(Dictionary<string, object> st, string key, int plate, double v)
        {
            object o; var list = new List<object>();
            if (st.TryGetValue(key, out o)) { if (o is object[]) list.AddRange((object[])o); else if (o != null) list.Add(o); }
            string sv = v.ToString("0.###", Inv);
            object first = list.Count > 0 ? list[0] : sv;
            while (list.Count <= plate) list.Add(first);
            list[plate] = sv;
            st[key] = list.ToArray();
        }

        /// <summary>
        /// Pastilles de la palette (comme la palette d'un peintre) sur les plateaux 2, 3… du projet : une par filament,
        /// avec son nom ; perPlate = filaments différents au plus par plateau (0 = tous sur le plateau 2).
        /// </summary>
        sealed class SwatchPlates
        {
            public List<int> Fil = new List<int>(); public List<string> Name = new List<string>();
            public List<int> Plate = new List<int>(); public List<double> X = new List<double>(), Y = new List<double>();
            public int Plates = 1;
            public const double Size = 12, Height = 6, Pitch = 15;

            public static SwatchPlates Make(Machine m, List<MixRecipe> mixes, int n, ProjectTemplate tpl, Dictionary<string, object> st, int perPlate, int first = 1)
            {
                var r = new SwatchPlates();
                var fil = new List<int>(); var names = new List<string>();
                for (int i = 0; i < n; i++)
                    if (m.CanUse(i)) { fil.Add(i + 1); names.Add(MachineStore.ColorWord(m.Spools[i].Rgb) + " — " + m.Spools[i].Name + " pur"); }
                for (int k = 0; k < mixes.Count; k++) { fil.Add(n + k + 1); names.Add(PaletteLabel(mixes[k], m)); }
                if (fil.Count == 0) return r;
                int per = perPlate > 1 ? perPlate : fil.Count;
                int chunks = (fil.Count + per - 1) / per;
                r.Plates = first + chunks;   // plateaux 0 … first-1 = le modèle (ses morceaux)
                // plateaux rangés comme dans Orca / Bambu : colonnes = arrondi de √(nombre de plateaux), écart = 1/5 du plateau
                int cols = (int)Math.Round(Math.Sqrt(r.Plates)); if (Math.Sqrt(r.Plates) > cols) cols++;
                double sx = (tpl.BedX1 - tpl.BedX0) * 1.2, sy = (tpl.BedY1 - tpl.BedY0) * 1.2;
                for (int c = 0; c < chunks; c++)
                {
                    int a = c * per, cnt = Math.Min(per, fil.Count - a), plate = c + first;
                    int ncol = Math.Max(4, (int)Math.Ceiling(Math.Sqrt(cnt * 1.3))), nrow = (cnt + ncol - 1) / ncol;
                    double x0 = tpl.BedCx - (ncol * Pitch - (Pitch - Size)) / 2, y0 = tpl.BedCy - (nrow * Pitch - (Pitch - Size)) / 2;
                    double ox = (plate % cols) * sx, oy = -(plate / cols) * sy;
                    var foot = new Footprint(tpl);
                    for (int j = 0; j < cnt; j++)
                    {
                        double px = x0 + (j % ncol) * Pitch, py = y0 + (j / ncol) * Pitch;
                        foot.Mark(px, py, px + Size, py + Size);
                        r.Fil.Add(fil[a + j]); r.Name.Add("Palette " + (plate + 1) + " · " + (a + j + 1).ToString("00", Inv) + " · " + names[a + j]);
                        r.Plate.Add(plate); r.X.Add(px + ox); r.Y.Add(py + oy);
                    }
                    foot.Mark(x0 - 6, y0, x0 - 1, y0 + 5);
                    PlaceWipeTower(st, tpl, foot, plate);
                }
                return r;
            }
        }

        /// <summary>Ligne de mixed_filament_definitions d'un mélange (format de « Color Mixing » de Snapmaker Orca).</summary>
        internal static string MixRow(MixRecipe r, int uid)
        {
            // Comme Snapmaker Orca (MixedFilament.cpp / Plater.cpp) : 2 bobines = mode « Simple » (m2, alternance d'après
            // le % de B) ; 3 bobines et plus = liste g + poids w en mode « LayerCycle » (m0), sinon seules A et B servent.
            int a = r.Idx[0] + 1, b = r.Idx[1] + 1;
            int pctB = (int)Math.Round(100.0 * r.Pct[1] / (r.Pct[0] + r.Pct[1]));
            string g = "", w = "";
            int mode = 2;
            if (r.Idx.Length >= 3)
            {
                bool ext = r.Idx.Any(x => x + 1 > 9);
                g = string.Join(ext ? "/" : "", r.Idx.Select(x => (x + 1).ToString(Inv)));
                w = string.Join("/", r.Pct.Select(x => x.ToString(Inv)));
                mode = 0; pctB = 50;
            }
            return string.Format(Inv, "{0},{1},1,1,{2},0,g{3},w{4},m{5},z0,xa0,xb0,d0,o0,u{6},cm2", a, b, pctB, g, w, mode, uid);
        }

        static string MixKey(MixRecipe r) { return string.Join("/", r.Idx) + ":" + string.Join("/", r.Pct); }

        /// <summary>
        /// « Mixed Filament » (OrcaSlicer 2.5, Anycubic Slicer Next) : chaque mélange devient un filament de plus (copie des
        /// réglages de sa 1re bobine), fait de bobines numérotées à partir de 1, couches alternées selon les parts.
        /// </summary>
        static void ApplySlotMixes(Dictionary<string, object> settings, int n, object[] cols, List<MixRecipe> mixes, ICollection<string> fkeys, List<string> info)
        {
            int k = mixes.Count;
            if (k > 0)
                RemapFilaments(settings, n, Enumerable.Range(0, n).Concat(mixes.Select(r => r.Idx[0])).ToArray(), fkeys);
            var all = cols.Concat(mixes.Select(r => (object)Hex(r.Rgb))).ToArray();
            settings["filament_colour"] = all;
            if (settings.ContainsKey("filament_multi_colour")) settings["filament_multi_colour"] = all;
            Func<Func<int, string>, object[]> per = f => Enumerable.Range(0, n + k).Select(i => (object)f(i)).ToArray();
            settings["filament_is_mixed"] = per(i => i < n ? "0" : "1");
            settings["filament_mixed_components"] = per(i => i < n ? "" : string.Join(",", mixes[i - n].Idx.Select(x => (x + 1).ToString(Inv))));
            settings["filament_mixed_sublayer_ratios"] = per(i => i < n ? "" : MixRatios(mixes[i - n]));
            settings["filament_mixed_gradient"] = per(i => "0");
            settings["filament_mixed_gradient_range"] = per(i => "");
            if (settings.ContainsKey("filament_mixed_gradient_curve")) settings["filament_mixed_gradient_curve"] = per(i => "");
            if (settings.ContainsKey("filament_mixed_gradient_per_part")) settings["filament_mixed_gradient_per_part"] = per(i => "0");
            if (!settings.ContainsKey("enable_mixed_color_sublayer")) settings["enable_mixed_color_sublayer"] = "0";
            if (k > 0)
                info.Add("Mélanges : " + k + " « Mixed Filament » (filaments " + (n + 1) + " à " + (n + k) + "), couches alternées selon les parts de chaque bobine");
        }

        /// <summary>
        /// « count » mélanges parmi « cands », choisis un à un comme la teinte la plus éloignée de celles déjà là (bobines,
        /// mélanges du modèle, mélanges déjà retenus) ; rendus dans l'ordre de la palette.
        /// </summary>
        public static List<MixRecipe> Spread(List<MixRecipe> cands, IEnumerable<int> have, int count)
        {
            var labs = have.Select(c => MachineStore.Lab(c)).ToList();
            var rest = cands.ToList(); var keep = new HashSet<MixRecipe>();
            Func<double[], double[], double> de = (a, b) => Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2]));
            while (keep.Count < count && rest.Count > 0)
            {
                MixRecipe best = null; double bd = -1;
                foreach (var r in rest)
                {
                    var lab = r.Lab ?? MachineStore.Lab(r.Rgb);
                    double d = labs.Count == 0 ? 1000 : labs.Min(x => de(x, lab));
                    if (d > bd) { bd = d; best = r; }
                }
                keep.Add(best); rest.Remove(best); labs.Add(best.Lab ?? MachineStore.Lab(best.Rgb));
            }
            return cands.Where(keep.Contains).ToList();
        }

        /// <summary>Nom court d'une teinte de la palette : « orange — 50 % magenta + 50 % jaune ».</summary>
        public static string PaletteLabel(MixRecipe r, Machine m)
        {
            string word = MachineStore.ColorWord(r.Rgb);
            if (r.Idx.Length == 1) return word + " — " + m.Spools[r.Idx[0]].Name + " pur";
            var parts = new List<string>();
            for (int k = 0; k < r.Idx.Length; k++) parts.Add(r.Pct[k].ToString(Inv) + " % " + m.Spools[r.Idx[k]].Name);
            return word + " — " + string.Join(" + ", parts);
        }

        /// <summary>
        /// Projet « palette Full Spectrum » : une pastille par teinte de la palette (objet séparé, avec son filament),
        /// filaments 1…n = bobines, puis tous les mélanges de la palette (Mixed Filaments de Snapmaker Orca).
        /// Renvoie la légende (pastille → filament → recette).
        /// </summary>
        public static List<string> WritePaletteProject(Machine m, List<MixRecipe> pal, ProjectTemplate tpl, string path, string title,
                                                       string format = "definitions", ICollection<string> filamentKeys = null)
        {
            int n = m.Spools.Count;
            bool slots = format == "slots";
            if (slots) pal = pal.Where(r => r.Idx.Length <= 3).ToList();   // « Mixed Filament » : 3 bobines au plus
            var rows = new List<string>(); var mixes = new List<MixRecipe>(); var fil = new int[pal.Count];
            for (int i = 0; i < pal.Count; i++)
            {
                var r = pal[i];
                if (r.Idx.Length == 1) { fil[i] = r.Idx[0] + 1; continue; }
                rows.Add(MixRow(r, rows.Count + 1)); mixes.Add(r);
                fil[i] = n + rows.Count;
            }
            var js = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var settings = (Dictionary<string, object>)js.DeserializeObject(tpl.SettingsJson);
            var info = new List<string>();
            var fkeys = TemplateFilamentKeys(tpl, filamentKeys);
            FitFilamentCount(settings, tpl, n, fkeys, info);
            var cols = m.Spools.Select(x => (object)Hex(x.Rgb)).ToArray();
            string pi = null;
            SentSpools.Remember(tpl.Printer, m.Spools.Select(x => x.Rgb));
            if (slots) ApplySlotMixes(settings, n, cols, mixes, fkeys, info);
            else
            {
                settings["filament_colour"] = cols;
                if (settings.ContainsKey("filament_multi_colour")) settings["filament_multi_colour"] = cols;
                settings["mixed_filament_definitions"] = string.Join(";", rows);
                pi = rows.Count > 0 ? ApplyColorMixingProcess(settings, tpl.Printer) : null;
            }

            const double size = 12, height = 6, pitch = 15;
            int ncol = Math.Max(4, (int)Math.Ceiling(Math.Sqrt(pal.Count * 1.3)));
            int nrow = (pal.Count + ncol - 1) / ncol;
            double x0 = tpl.BedCx - (ncol * pitch - (pitch - size)) / 2, y0 = tpl.BedCy - (nrow * pitch - (pitch - size)) / 2;
            var names = new List<string>();
            for (int i = 0; i < pal.Count; i++)
            {
                string label = PaletteLabel(pal[i], m);
                names.Add((i + 1).ToString("00", Inv) + " · " + label);
                info.Add("Pastille " + (i + 1).ToString(Inv) + " (rangée " + (i / ncol + 1) + ", colonne " + (i % ncol + 1) + ") : filament " + fil[i] +
                         " = " + label + " ≈ " + Hex(pal[i].Rgb));
            }
            if (pi != null) info.Add(pi);
            var foot = new Footprint(tpl);
            for (int i = 0; i < pal.Count; i++)
            {
                double px = x0 + (i % ncol) * pitch, py = y0 + (i / ncol) * pitch;
                foot.Mark(px, py, px + size, py + size);
            }
            foot.Mark(x0 - 6, y0, x0 - 1, y0 + 5);
            string wt = PlaceWipeTower(settings, tpl, foot);
            if (wt != null) info.Add(wt);

            if (File.Exists(path)) File.Delete(path);
            using (var fs = new FileStream(path, FileMode.CreateNew))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                WriteText(zip, "[Content_Types].xml",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                    "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                    "<Default Extension=\"model\" ContentType=\"application/vnd.ms-package.3dmanufacturing-3dmodel+xml\"/>" +
                    "<Default Extension=\"png\" ContentType=\"image/png\"/><Default Extension=\"txt\" ContentType=\"text/plain\"/></Types>\n");
                WriteText(zip, "_rels/.rels",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Target=\"/3D/3dmodel.model\" Id=\"rel-1\" Type=\"http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel\"/></Relationships>\n");
                WriteText(zip, "Metadata/project_settings.config", js.Serialize(settings));
                foreach (var kv in tpl.Presets)
                {
                    var pe = zip.CreateEntry(kv.Key, CompressionLevel.Optimal);
                    using (var st = pe.Open()) st.Write(kv.Value, 0, kv.Value.Length);
                }
                WriteText(zip, "Metadata/MrDuss_couleurs.txt", title + " — " + m.Name + "\n" + string.Join("\n", info) + "\n");

                var model = new StringBuilder();
                model.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
                model.Append("<model unit=\"millimeter\" xml:lang=\"en-US\" xmlns=\"http://schemas.microsoft.com/3dmanufacturing/core/2015/02\" xmlns:BambuStudio=\"http://schemas.bambulab.com/package/2021\">\n");
                model.Append(" <metadata name=\"Application\">" + SecurityElement.Escape(tpl.Application) + "</metadata>\n");
                model.Append(" <metadata name=\"BambuStudio:3mfVersion\">1</metadata>\n");
                model.Append(" <metadata name=\"Title\">" + SecurityElement.Escape(title) + "</metadata>\n");
                model.Append(" <resources>\n");
                // pastilles (+ ergot à l'avant gauche, à côté de la pastille 1)
                int count = pal.Count + 1;
                for (int i = 0; i < count; i++)
                {
                    bool tab = i == pal.Count;
                    double sx = tab ? 5 : size, sy = tab ? 5 : size, sz = tab ? 1.2 : height;
                    model.Append("  <object id=\"" + (i + 1).ToString(Inv) + "\" type=\"model\">\n   <mesh>\n    <vertices>\n");
                    for (int v = 0; v < 8; v++)
                        model.Append("     <vertex x=\"" + F((float)((v & 1) == 1 ^ (v & 2) == 2 ? sx : 0)) + "\" y=\"" + F((float)((v & 2) == 2 ? sy : 0)) +
                                     "\" z=\"" + F((float)((v & 4) == 4 ? sz : 0)) + "\"/>\n");
                    model.Append("    </vertices>\n    <triangles>\n");
                    int[] f = { 0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7, 0, 1, 5, 0, 5, 4, 1, 2, 6, 1, 6, 5, 2, 3, 7, 2, 7, 6, 3, 0, 4, 3, 4, 7 };
                    for (int t = 0; t < f.Length; t += 3)
                        model.Append("     <triangle v1=\"" + f[t].ToString(Inv) + "\" v2=\"" + f[t + 1].ToString(Inv) + "\" v3=\"" + f[t + 2].ToString(Inv) + "\"/>\n");
                    model.Append("    </triangles>\n   </mesh>\n  </object>\n");
                }
                model.Append(" </resources>\n <build>\n");
                for (int i = 0; i < count; i++)
                {
                    double tx, ty;
                    if (i == pal.Count) { tx = x0 - 6; ty = y0; }
                    else { tx = x0 + (i % ncol) * pitch; ty = y0 + (i / ncol) * pitch; }
                    model.Append("  <item objectid=\"" + (i + 1).ToString(Inv) + "\" transform=\"1 0 0 0 1 0 0 0 1 " + tx.ToString("0.###", Inv) + " " + ty.ToString("0.###", Inv) +
                                 " 0\" printable=\"1\"/>\n");
                }
                model.Append(" </build>\n</model>\n");
                WriteText(zip, "3D/3dmodel.model", model.ToString());

                var ms = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<config>\n");
                for (int i = 0; i < count; i++)
                {
                    string name = i == pal.Count ? "ergot (pastille 1 à côté)" : names[i];
                    int ex = i == pal.Count ? 1 : fil[i];
                    ms.Append("  <object id=\"" + (i + 1).ToString(Inv) + "\">\n    <metadata key=\"name\" value=\"" + SecurityElement.Escape(name) + "\"/>\n" +
                              "    <metadata key=\"extruder\" value=\"" + ex.ToString(Inv) + "\"/>\n  </object>\n");
                }
                ms.Append("  <plate>\n    <metadata key=\"plater_id\" value=\"1\"/>\n    <metadata key=\"plater_name\" value=\"\"/>\n    <metadata key=\"locked\" value=\"false\"/>\n");
                for (int i = 0; i < count; i++)
                    ms.Append("    <model_instance>\n      <metadata key=\"object_id\" value=\"" + (i + 1).ToString(Inv) + "\"/>\n      <metadata key=\"instance_id\" value=\"0\"/>\n    </model_instance>\n");
                ms.Append("  </plate>\n</config>\n");
                WriteText(zip, "Metadata/model_settings.config", ms.ToString());
            }
            return info;
        }

        /// <summary>
        /// Projet Snapmaker Orca prêt à imprimer en Full Spectrum : filaments 1…n = bobines de la machine, filaments n+1…
        /// = mélanges (mixed_filament_definitions, comme les crée « Color Mixing Match »), chaque triangle peint avec son
        /// filament. Les réglages (imprimante, process, filaments) viennent du projet modèle. Renvoie la liste des filaments.
        /// </summary>
        /// <summary>
        /// N° de filament (1…) qu'aura chaque couleur de la palette dans le projet Snapmaker Orca (bobines, puis mélanges
        /// dans l'ordre de la palette) ; 0 = couleur pas encore utilisée. Même règle que WriteFullSpectrum3mf.
        /// </summary>
        public static int[] FilamentNumbers(ColorScheme sc, Machine m)
        {
            int n = m.Spools.Count;
            var used = MachineStore.UsedSlots(sc);
            var res = new int[sc.Palette.Count];
            var rowKeys = new List<string>(); var rowRgb = new List<int>();
            for (int i = 0; i < sc.Palette.Count; i++)
            {
                if (!used.Contains(i)) continue;
                var r = sc.Mixes != null && i < sc.Mixes.Count ? sc.Mixes[i] : null;
                if (r == null) { res[i] = 1 + MachineStore.Nearest(sc.Palette[i], m.Spools); continue; }
                if (r.Idx.Length == 1) { res[i] = r.Idx[0] + 1; continue; }
                string key = string.Join("/", r.Idx) + ":" + string.Join("/", r.Pct);
                int k = rowKeys.IndexOf(key);
                if (k < 0 && n + rowKeys.Count + 1 > 16)
                {
                    var cands = m.Spools.Select(x => x.Rgb).Concat(rowRgb).Select(c => new Spool(c, "")).ToList();
                    res[i] = MachineStore.Nearest(r.Rgb, cands) + 1;
                    continue;
                }
                if (k < 0) { rowKeys.Add(key); rowRgb.Add(r.Rgb); k = rowKeys.Count - 1; }
                res[i] = n + k + 1;
            }
            return res;
        }

        public static List<string> WriteFullSpectrum3mf(Segmentation s, ColorScheme sc, Machine m, ProjectTemplate tpl, string path, string title,
                                                        List<MixRecipe> palette = null, string format = "definitions", ICollection<string> filamentKeys = null,
                                                        int maxTotal = 0, bool swatches = false, int swatchPerPlate = 0, double layerHeight = 0, bool multiPlates = true)
        {
            int n = m.Spools.Count;
            bool slots = format == "slots";
            var slotMixes = new List<MixRecipe>();   // format « slots » : un filament de plus par mélange
            sc = sc.Clone();
            ColorAdvisor.DropUnused(sc);
            // numéro de filament de chaque couleur de la palette
            var filamentOf = new int[sc.Palette.Count];
            var rows = new List<string>(); var rowKeys = new List<string>(); var rowRgb = new List<int>();
            var info = new List<string>();
            // code de peinture des triangles : 32 filaments au plus ; et pas plus que le slicer n'en accepte
            // (codage au-delà de 18 filaments en cours de vérification : 18 au plus d'ici là)
            int MaxFilaments = maxTotal > 0 ? Math.Min(18, maxTotal) : 18;
            List<MixRecipe> gam = null;
            for (int i = 0; i < sc.Palette.Count; i++)
            {
                var r = sc.Mixes != null && i < sc.Mixes.Count ? sc.Mixes[i] : null;
                string cname = i < sc.ColorNames.Count ? sc.ColorNames[i] : Hex(sc.Palette[i]);
                if (r == null)
                {
                    // couleur sans recette (couleurs d'origine, plaque photo, pinceau, proposition non mélangée) : le mélange Full Spectrum
                    // le plus proche de tes bobines, plutôt que la bobine pure (sinon les dégradés disparaissent dans le slicer)
                    int want = sc.Palette[i] & 0xFFFFFF, sp0 = MachineStore.Nearest(want, m.Spools);
                    if (gam == null) { try { gam = FullSpectrum.Gamut(m); } catch { } if (gam == null) gam = new List<MixRecipe>(); }
                    double de; var g = gam.Count > 0 ? FullSpectrum.Closest(want, gam, out de) : null;
                    if (g != null && g.Idx.Length >= 2 && ColorAdvisor.ColorDist(g.Rgb & 0xFFFFFF, want) + 1 < ColorAdvisor.ColorDist(m.Spools[sp0].Rgb & 0xFFFFFF, want)) r = g;
                    else { filamentOf[i] = 1 + sp0; continue; }
                }
                if (r.Idx.Length == 1) { filamentOf[i] = r.Idx[0] + 1; info.Add(cname + " → filament " + filamentOf[i] + " (" + m.Spools[r.Idx[0]].Name + ")"); continue; }
                string key = MixKey(r);
                int k = rowKeys.IndexOf(key);
                if (k < 0 && n + rows.Count + 1 > MaxFilaments)
                {
                    // trop de mélanges : on reprend le filament existant le plus proche
                    var cands = m.Spools.Select(x => x.Rgb).Concat(rowRgb).Select(c => new Spool(c, "")).ToList();
                    int j = MachineStore.Nearest(r.Rgb, cands);
                    filamentOf[i] = j + 1;
                    info.Add(cname + " → filament " + filamentOf[i] + " (trop de mélanges : teinte la plus proche reprise)");
                    continue;
                }
                if (k < 0)
                {
                    rowRgb.Add(r.Rgb);
                    rowKeys.Add(key); k = rowKeys.Count - 1;
                    rows.Add(MixRow(r, k + 1)); slotMixes.Add(r);
                }
                filamentOf[i] = n + k + 1;
                info.Add(cname + " → filament " + filamentOf[i] + " = " + r.Text(m));
            }
            var codes = filamentOf.Select(f => PaintCode(f)).ToArray();
            // palette complète : les autres mélanges des bobines, prêts à peindre dans le slicer (après ceux du modèle),
            // dans tous les slicers. « Mixed Filament » (Anycubic, OrcaSlicer) : 3 bobines par mélange au plus. Slicer limité
            // (32 filaments, mélanges compris) : on garde les teintes les plus éloignées les unes des autres.
            if (palette != null)
            {
                int first = n + rows.Count + 1;
                var cands = palette.Where(r => r.Idx.Length >= 2 && (!slots || r.Idx.Length <= 3) && !rowKeys.Contains(MixKey(r))).ToList();
                int offered = cands.Count;
                int budget = Math.Max(0, (maxTotal > 0 ? maxTotal : 64) - n - rows.Count);
                if (cands.Count > budget)
                    cands = Spread(cands, m.Spools.Where((x, i) => m.CanUse(i)).Select(x => x.Rgb).Concat(rowRgb), budget);
                foreach (var r in cands)
                {
                    rowKeys.Add(MixKey(r)); rowRgb.Add(r.Rgb);
                    rows.Add(MixRow(r, rows.Count + 1)); slotMixes.Add(r);
                }
                if (cands.Count > 0)
                    info.Add("Palette Full Spectrum : " + cands.Count + " autres mélanges de tes bobines (filaments " + first + " à " + (first + cands.Count - 1) +
                             ") prêts à peindre dans le slicer" +
                             (cands.Count < offered ? " ; " + (offered - cands.Count) + " teintes voisines laissées de côté (" + maxTotal + " filaments au plus dans ce slicer)" : ""));
            }

            // réglages du projet modèle : couleurs des bobines et mélanges
            var js = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            var settings = (Dictionary<string, object>)js.DeserializeObject(tpl.SettingsJson);
            var fkeys = TemplateFilamentKeys(tpl, filamentKeys);
            FitFilamentCount(settings, tpl, n, fkeys, info);
            if (layerHeight > 0)
            {
                settings["layer_height"] = layerHeight.ToString("0.###", Inv);
                info.Add("Hauteur de couche : " + layerHeight.ToString("0.00", CultureInfo.GetCultureInfo("fr-FR")) + " mm (celle choisie pour la plaque image).");
            }
            var cols = m.Spools.Select(x => (object)Hex(x.Rgb)).ToArray();
            SentSpools.Remember(tpl.Printer, m.Spools.Select(x => x.Rgb));
            if (slots) ApplySlotMixes(settings, n, cols, slotMixes, fkeys, info);
            else
            {
                settings["filament_colour"] = cols;
                if (settings.ContainsKey("filament_multi_colour")) settings["filament_multi_colour"] = cols;
                settings["mixed_filament_definitions"] = string.Join(";", rows);
                if (rows.Count > 0) { string pi = ApplyColorMixingProcess(settings, tpl.Printer); if (pi != null) info.Add(pi); }
            }
            // modèle posé au centre du plateau ; la tour de purge va sur une zone libre
            int[] vp;
            var P = PackedVertices(s, PackOffsets(s), out vp);
            bool tower = rows.Count > 0 || m.Spools.Count > 1;
            // morceaux (découpe) trop grands ensemble pour un plateau : répartis sur plusieurs plateaux, à leur vraie taille
            int pieceCount = Math.Max(1, s.ClusterCount);
            var plateOf = new int[pieceCount];
            string plateNote = null; int modelPlates = 1;
            if (multiPlates && pieceCount > 1) modelPlates = SpreadPlates(P, vp, pieceCount, tpl, tower, plateOf, out plateNote);
            if (plateNote != null) info.Add(plateNote);
            // modèle fait pour une machine plus grande : tourné et/ou réduit pour tenir sur CE plateau (sinon pas de G-code possible)
            var box = new double[6];
            string fitNote = modelPlates > 1 ? null : FitToBed(P, settings, tpl, tower, box);
            if (modelPlates > 1) { var b0 = Extent(P); Array.Copy(b0, box, 6); }
            if (fitNote != null) info.Add(fitNote);
            double tx = modelPlates > 1 ? 0 : tpl.BedCx - (box[0] + box[3]) / 2.0, ty = modelPlates > 1 ? 0 : tpl.BedCy - (box[1] + box[4]) / 2.0, tz = -box[2];
            var feet = new Footprint[modelPlates];
            for (int p = 0; p < modelPlates; p++) feet[p] = new Footprint(tpl);
            for (int t = 0; t < s.TriangleCount; t++)
            {
                if (!Valid(s, t)) continue;
                int a = s.VertexId != null ? s.VertexId[t * 3] : t * 3, b = s.VertexId != null ? s.VertexId[t * 3 + 1] : t * 3 + 1, c = s.VertexId != null ? s.VertexId[t * 3 + 2] : t * 3 + 2;
                var foot = feet[plateOf[Math.Min(pieceCount - 1, s.TriCluster == null ? 0 : s.TriCluster[t])]];
                foot.Mark(Math.Min(P[a * 3], Math.Min(P[b * 3], P[c * 3])) + tx, Math.Min(P[a * 3 + 1], Math.Min(P[b * 3 + 1], P[c * 3 + 1])) + ty,
                          Math.Max(P[a * 3], Math.Max(P[b * 3], P[c * 3])) + tx, Math.Max(P[a * 3 + 1], Math.Max(P[b * 3 + 1], P[c * 3 + 1])) + ty);
            }
            if (tower)
            {
                string wt = PlaceWipeTower(settings, tpl, feet[0]); if (wt != null) info.Add(wt);
                for (int p = 1; p < modelPlates; p++) PlaceWipeTower(settings, tpl, feet[p], p);
            }
            // palette du peintre : une pastille par filament (bobines et mélanges) sur le(s) plateau(x) suivant(s)
            var sw = swatches ? SwatchPlates.Make(m, slotMixes, n, tpl, settings, swatchPerPlate, modelPlates) : new SwatchPlates();
            // plateaux rangés comme dans Orca / Bambu : colonnes = arrondi de √(nombre de plateaux), écart = 1/5 du plateau
            int allPlates = sw.Fil.Count > 0 ? sw.Plates : modelPlates;
            int pcols = (int)Math.Round(Math.Sqrt(allPlates)); if (Math.Sqrt(allPlates) > pcols) pcols++;
            double psx = (tpl.BedX1 - tpl.BedX0) * 1.2, psy = (tpl.BedY1 - tpl.BedY0) * 1.2;
            if (sw.Fil.Count > 0 && modelPlates > 1)
                info.Add("Plateaux 1 à " + modelPlates + " = tes morceaux ; plateaux " + (modelPlates + 1) + " et suivants = la palette (une pastille par filament).");
            else if (sw.Fil.Count > 0)
                info.Add("Plateau 1 = ton modèle peint ; " + (sw.Plates > 2 ? "plateaux 2 à " + sw.Plates : "plateau 2") + " = la palette : " + sw.Fil.Count +
                         " pastilles, une par filament (bobines et mélanges, leur nom dans la liste des objets) pour choisir tes teintes comme sur la palette d'un peintre." +
                         " Tranche le plateau 1 pour imprimer le modèle ; imprime une fois la palette pour voir les vraies couleurs.");
            string settingsJson = js.Serialize(settings);

            if (File.Exists(path)) File.Delete(path);
            int swBase = Math.Max(1, s.ClusterCount) + 1;   // n° du 1er objet « pastille »
            int nt = s.TriangleCount;
            var level = nt > 1500000 ? CompressionLevel.Fastest : CompressionLevel.Optimal;
            using (var fs = new FileStream(path, FileMode.CreateNew))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                WriteText(zip, "[Content_Types].xml",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                    "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                    "<Default Extension=\"model\" ContentType=\"application/vnd.ms-package.3dmanufacturing-3dmodel+xml\"/>" +
                    "<Default Extension=\"png\" ContentType=\"image/png\"/><Default Extension=\"txt\" ContentType=\"text/plain\"/></Types>\n");
                WriteText(zip, "_rels/.rels",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Target=\"/3D/3dmodel.model\" Id=\"rel-1\" Type=\"http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel\"/></Relationships>\n");
                WriteText(zip, "Metadata/project_settings.config", settingsJson);
                foreach (var kv in tpl.Presets)
                {
                    var pe = zip.CreateEntry(kv.Key, CompressionLevel.Optimal);
                    using (var st = pe.Open()) st.Write(kv.Value, 0, kv.Value.Length);
                }
                WriteText(zip, "Metadata/MrDuss_couleurs.txt", Legend(sc, title) + "\nFilaments du projet :\n" + string.Join("\n", info) + "\n");

                var written = new List<int>();
                var e = zip.CreateEntry("3D/3dmodel.model", level);
                using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false), 1 << 20))
                {
                    w.NewLine = "\n";
                    w.WriteLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
                    w.WriteLine("<model unit=\"millimeter\" xml:lang=\"en-US\" xmlns=\"http://schemas.microsoft.com/3dmanufacturing/core/2015/02\" xmlns:BambuStudio=\"http://schemas.bambulab.com/package/2021\">");
                    w.WriteLine(" <metadata name=\"Application\">" + SecurityElement.Escape(tpl.Application) + "</metadata>");
                    w.WriteLine(" <metadata name=\"BambuStudio:3mfVersion\">1</metadata>");
                    w.WriteLine(" <metadata name=\"Title\">" + SecurityElement.Escape(title) + "</metadata>");
                    w.WriteLine(" <metadata name=\"Description\">" + SecurityElement.Escape("Mr Duss : " + sc.Name) + "</metadata>");
                    w.WriteLine(" <resources>");
                    bool welded = s.VertexId != null;
                    int nv = P.Length / 3;
                    int pieces = Math.Max(1, s.ClusterCount);
                    var vStart = new int[pieces + 1]; var tStart = new int[pieces + 1];
                    for (int i = 0; i < nv; i++) vStart[vp[i] + 1]++;
                    for (int t = 0; t < nt; t++) if (Valid(s, t)) tStart[(s.TriCluster == null ? 0 : s.TriCluster[t]) + 1]++;
                    for (int p = 0; p < pieces; p++) { vStart[p + 1] += vStart[p]; tStart[p + 1] += tStart[p]; }
                    var vOrder = new int[nv]; var tOrder = new int[tStart[pieces]];
                    var local = new int[nv];
                    {
                        var vf = (int[])vStart.Clone(); var tf = (int[])tStart.Clone();
                        for (int i = 0; i < nv; i++) { int p = vp[i]; local[i] = vf[p] - vStart[p]; vOrder[vf[p]++] = i; }
                        for (int t = 0; t < nt; t++) if (Valid(s, t)) { int p = s.TriCluster == null ? 0 : s.TriCluster[t]; tOrder[tf[p]++] = t; }
                    }
                    for (int piece = 0; piece < pieces; piece++)
                    {
                        if (tStart[piece + 1] == tStart[piece]) continue;
                        string name = pieces > 1 ? title + " - pièce " + (piece + 1).ToString(Inv) : title;
                        w.WriteLine("  <object id=\"" + (piece + 1).ToString(Inv) + "\" type=\"model\" name=\"" + SecurityElement.Escape(name) + "\">");
                        w.WriteLine("   <mesh>");
                        w.WriteLine("    <vertices>");
                        for (int j = vStart[piece]; j < vStart[piece + 1]; j++)
                        {
                            int i = vOrder[j];
                            w.WriteLine("     <vertex x=\"" + F(P[i * 3]) + "\" y=\"" + F(P[i * 3 + 1]) + "\" z=\"" + F(P[i * 3 + 2]) + "\"/>");
                        }
                        w.WriteLine("    </vertices>");
                        w.WriteLine("    <triangles>");
                        for (int j = tStart[piece]; j < tStart[piece + 1]; j++)
                        {
                            int t = tOrder[j];
                            int a = welded ? s.VertexId[t * 3] : t * 3, b = welded ? s.VertexId[t * 3 + 1] : t * 3 + 1, c = welded ? s.VertexId[t * 3 + 2] : t * 3 + 2;
                            if (vp[a] != piece || vp[b] != piece || vp[c] != piece) continue;
                            string code = codes[Math.Min(codes.Length - 1, (int)sc.Labels[t])];
                            w.WriteLine("     <triangle v1=\"" + local[a].ToString(Inv) + "\" v2=\"" + local[b].ToString(Inv) + "\" v3=\"" + local[c].ToString(Inv) + "\"" +
                                        (code.Length > 0 ? " paint_color=\"" + code + "\"" : "") + "/>");
                        }
                        w.WriteLine("    </triangles>");
                        w.WriteLine("   </mesh>");
                        w.WriteLine("  </object>");
                        written.Add(piece + 1);
                    }
                    // pastilles de la palette : un cube chacune (objets pieces+1…)
                    int[] cube = { 0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7, 0, 1, 5, 0, 5, 4, 1, 2, 6, 1, 6, 5, 2, 3, 7, 2, 7, 6, 3, 0, 4, 3, 4, 7 };
                    for (int j = 0; j < sw.Fil.Count; j++)
                    {
                        w.WriteLine("  <object id=\"" + (swBase + j).ToString(Inv) + "\" type=\"model\" name=\"" + SecurityElement.Escape(sw.Name[j]) + "\">");
                        w.WriteLine("   <mesh>");
                        w.WriteLine("    <vertices>");
                        for (int v = 0; v < 8; v++)
                            w.WriteLine("     <vertex x=\"" + F((float)((v & 1) == 1 ^ (v & 2) == 2 ? SwatchPlates.Size : 0)) + "\" y=\"" + F((float)((v & 2) == 2 ? SwatchPlates.Size : 0)) +
                                        "\" z=\"" + F((float)((v & 4) == 4 ? SwatchPlates.Height : 0)) + "\"/>");
                        w.WriteLine("    </vertices>");
                        w.WriteLine("    <triangles>");
                        for (int q = 0; q < cube.Length; q += 3)
                            w.WriteLine("     <triangle v1=\"" + cube[q].ToString(Inv) + "\" v2=\"" + cube[q + 1].ToString(Inv) + "\" v3=\"" + cube[q + 2].ToString(Inv) + "\"/>");
                        w.WriteLine("    </triangles>");
                        w.WriteLine("   </mesh>");
                        w.WriteLine("  </object>");
                    }
                    w.WriteLine(" </resources>");
                    // posé au centre du plateau de l'imprimante du projet
                    // morceaux répartis : chacun sur son plateau (plateaux rangés en grille, comme dans le slicer)
                    w.WriteLine(" <build>");
                    foreach (int id in written)
                    {
                        int pl = plateOf[Math.Min(pieceCount - 1, id - 1)];
                        double ox = (pl % pcols) * psx, oy = -(pl / pcols) * psy;
                        string tr = "1 0 0 0 1 0 0 0 1 " + (tx + ox).ToString("0.####", Inv) + " " + (ty + oy).ToString("0.####", Inv) + " " + tz.ToString("0.####", Inv);
                        w.WriteLine("  <item objectid=\"" + id.ToString(Inv) + "\" transform=\"" + tr + "\" printable=\"1\"/>");
                    }
                    for (int j = 0; j < sw.Fil.Count; j++)
                        w.WriteLine("  <item objectid=\"" + (swBase + j).ToString(Inv) + "\" transform=\"1 0 0 0 1 0 0 0 1 " + sw.X[j].ToString("0.###", Inv) + " " +
                                    sw.Y[j].ToString("0.###", Inv) + " 0\" printable=\"1\"/>");
                    w.WriteLine(" </build>");
                    w.WriteLine("</model>");
                }
                // objets (filament 1 par défaut, chaque triangle est peint) et plateau 1
                var ms = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<config>\n");
                foreach (int id in written)
                {
                    string name = written.Count > 1 ? title + " - pièce " + id.ToString(Inv) : title;
                    ms.Append("  <object id=\"" + id.ToString(Inv) + "\">\n    <metadata key=\"name\" value=\"" + SecurityElement.Escape(name) + "\"/>\n    <metadata key=\"extruder\" value=\"1\"/>\n  </object>\n");
                }
                for (int pl = 0; pl < modelPlates; pl++)
                {
                    ms.Append("  <plate>\n    <metadata key=\"plater_id\" value=\"" + (pl + 1).ToString(Inv) + "\"/>\n    <metadata key=\"plater_name\" value=\"" +
                              (modelPlates > 1 ? "Plaque " + (pl + 1).ToString(Inv) : "") + "\"/>\n    <metadata key=\"locked\" value=\"false\"/>\n");
                    foreach (int id in written)
                        if (plateOf[Math.Min(pieceCount - 1, id - 1)] == pl)
                            ms.Append("    <model_instance>\n      <metadata key=\"object_id\" value=\"" + id.ToString(Inv) + "\"/>\n      <metadata key=\"instance_id\" value=\"0\"/>\n    </model_instance>\n");
                    ms.Append("  </plate>\n");
                }
                if (sw.Fil.Count > 0)
                {
                    // objets « pastille » (filament de la teinte) puis un plateau par groupe de pastilles
                    var obj = new StringBuilder();
                    for (int j = 0; j < sw.Fil.Count; j++)
                        obj.Append("  <object id=\"" + (swBase + j).ToString(Inv) + "\">\n    <metadata key=\"name\" value=\"" + SecurityElement.Escape(sw.Name[j]) + "\"/>\n" +
                                   "    <metadata key=\"extruder\" value=\"" + sw.Fil[j].ToString(Inv) + "\"/>\n  </object>\n");
                    ms.Insert(ms.ToString().IndexOf("  <plate>", StringComparison.Ordinal), obj.ToString());
                    for (int p = modelPlates; p < sw.Plates; p++)
                    {
                        ms.Append("  <plate>\n    <metadata key=\"plater_id\" value=\"" + (p + 1).ToString(Inv) + "\"/>\n    <metadata key=\"plater_name\" value=\"Palette\"/>\n    <metadata key=\"locked\" value=\"false\"/>\n");
                        for (int j = 0; j < sw.Fil.Count; j++)
                            if (sw.Plate[j] == p)
                                ms.Append("    <model_instance>\n      <metadata key=\"object_id\" value=\"" + (swBase + j).ToString(Inv) + "\"/>\n      <metadata key=\"instance_id\" value=\"0\"/>\n    </model_instance>\n");
                        ms.Append("  </plate>\n");
                    }
                }
                ms.Append("</config>\n");
                WriteText(zip, "Metadata/model_settings.config", ms.ToString());
            }
            return info;
        }
    }
}
