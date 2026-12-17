// Lecture des fichiers STL (binaire / ASCII) et 3MF (cœur 3MF, matériaux, extension Production,
// couleurs des projets Bambu / Orca / Snapmaker Orca : extrudeur par objet/pièce et peinture multicolore).
// Code C# 5 (compilable avec le csc.exe livré avec Windows / .NET Framework 4.x).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace Mesh3D
{
    public sealed class MeshModel
    {
        public const int DefaultColor = unchecked((int)0xFF8FA9C4);

        public float[] V = new float[9 * 1024];   // 9 floats par triangle
        public int[] C = new int[1024];           // couleur ARGB par triangle
        public int TriangleCount;
        public string Format = "";
        public int ObjectCount;
        public List<string> ObjectNames = new List<string>();
        public List<int> ObjectStart = new List<int>();   // 1er triangle de chaque objet (3MF)
        public byte[] EmbeddedThumbnail;         // PNG intégré (3MF)
        public bool HasColors;
        // projet Orca / Bambu / Snapmaker Orca : filaments du fichier
        public List<int> ProjectFilamentColors = new List<int>();     // filaments réels (RGB)
        public List<string> ProjectFilamentTypes = new List<string>();
        public string ProjectPrinter;                                  // printer_settings_id
        public string ProjectMixedDefinitions;                         // mixed_filament_definitions (Full Spectrum)
        public List<int> ProjectMixedColors = new List<int>();         // couleur des filaments mélangés n+1, n+2…

        public void AddTriangle(float x1, float y1, float z1, float x2, float y2, float z2, float x3, float y3, float z3, int color)
        {
            if (TriangleCount == C.Length)
            {
                int n = C.Length * 2;
                Array.Resize(ref C, n);
                Array.Resize(ref V, n * 9);
            }
            int o = TriangleCount * 9;
            V[o] = x1; V[o + 1] = y1; V[o + 2] = z1;
            V[o + 3] = x2; V[o + 4] = y2; V[o + 5] = z2;
            V[o + 6] = x3; V[o + 7] = y3; V[o + 8] = z3;
            C[TriangleCount] = color;
            TriangleCount++;
        }

        /// <summary>
        /// Copie où chaque triangle est coupé en 4 (milieux des côtés) : même forme, triangles 2 fois plus petits.
        /// Le triangle t devient 4t … 4t+3 (même couleur). Le découpage est le même des deux côtés de chaque arête : maillage fermé gardé.
        /// </summary>
        public MeshModel Subdivided()
        {
            var r = new MeshModel
            {
                Format = Format, ObjectCount = ObjectCount, ObjectNames = new List<string>(ObjectNames), EmbeddedThumbnail = EmbeddedThumbnail, HasColors = HasColors,
                ProjectFilamentColors = new List<int>(ProjectFilamentColors), ProjectFilamentTypes = new List<string>(ProjectFilamentTypes),
                ProjectPrinter = ProjectPrinter, ProjectMixedDefinitions = ProjectMixedDefinitions, ProjectMixedColors = new List<int>(ProjectMixedColors)
            };
            foreach (int st in ObjectStart) r.ObjectStart.Add(st * 4);
            r.V = new float[TriangleCount * 4 * 9]; r.C = new int[TriangleCount * 4];
            for (int t = 0; t < TriangleCount; t++)
            {
                int o = t * 9;
                float ax = V[o], ay = V[o + 1], az = V[o + 2], bx = V[o + 3], by = V[o + 4], bz = V[o + 5], cx = V[o + 6], cy = V[o + 7], cz = V[o + 8];
                float abx = (ax + bx) / 2, aby = (ay + by) / 2, abz = (az + bz) / 2;
                float bcx = (bx + cx) / 2, bcy = (by + cy) / 2, bcz = (bz + cz) / 2;
                float cax = (cx + ax) / 2, cay = (cy + ay) / 2, caz = (cz + az) / 2;
                int col = C[t];
                r.AddTriangle(ax, ay, az, abx, aby, abz, cax, cay, caz, col);
                r.AddTriangle(abx, aby, abz, bx, by, bz, bcx, bcy, bcz, col);
                r.AddTriangle(cax, cay, caz, bcx, bcy, bcz, cx, cy, cz, col);
                r.AddTriangle(abx, aby, abz, bcx, bcy, bcz, cax, cay, caz, col);
            }
            return r;
        }

        /// <summary>
        /// Affinage ciblé : chaque arête plus longue que maxEdge (dans la sphère centre/rayon si radius > 0) est coupée en son milieu,
        /// passe après passe, jusqu'à ce qu'il n'y en ait plus ou que maxTris soit atteint. La décision et le milieu ne dépendent que des
        /// deux bouts de l'arête : les deux triangles qui la partagent la coupent pareil, le maillage reste fermé.
        /// parent[i] = triangle d'origine du triangle i. Renvoie this (parent = null) s'il n'y a rien à couper.
        /// </summary>
        public MeshModel RefinedTo(double maxEdge, double cx, double cy, double cz, double radius, int maxTris, out int[] parent)
        {
            parent = null;
            var cur = this; int[] par = null;
            double m2 = maxEdge * maxEdge, r2 = radius * radius;
            for (int pass = 0; pass < 16; pass++)
            {
                int n = cur.TriangleCount; var v = cur.V;
                Func<int, int, bool> cut = (o1, o2) =>
                {
                    float dx = v[o1] - v[o2], dy = v[o1 + 1] - v[o2 + 1], dz = v[o1 + 2] - v[o2 + 2];
                    if ((double)dx * dx + (double)dy * dy + (double)dz * dz <= m2) return false;
                    if (radius <= 0) return true;
                    double mx = (float)((v[o1] + v[o2]) * 0.5f) - cx, my = (float)((v[o1 + 1] + v[o2 + 1]) * 0.5f) - cy, mz = (float)((v[o1 + 2] + v[o2 + 2]) * 0.5f) - cz;
                    return mx * mx + my * my + mz * mz <= r2;
                };
                var flags = new byte[n]; int add = 0;
                for (int t = 0; t < n; t++)
                {
                    int o = t * 9; byte f = 0;
                    if (cut(o, o + 3)) f |= 1;        // a-b
                    if (cut(o + 3, o + 6)) f |= 2;    // b-c
                    if (cut(o + 6, o)) f |= 4;        // c-a
                    flags[t] = f; add += (f & 1) + ((f >> 1) & 1) + ((f >> 2) & 1);
                }
                if (add == 0 || n + add > maxTris) break;
                var r = new MeshModel
                {
                    Format = Format, ObjectCount = ObjectCount, ObjectNames = new List<string>(ObjectNames), EmbeddedThumbnail = EmbeddedThumbnail, HasColors = HasColors,
                    ProjectFilamentColors = new List<int>(ProjectFilamentColors), ProjectFilamentTypes = new List<string>(ProjectFilamentTypes),
                    ProjectPrinter = ProjectPrinter, ProjectMixedDefinitions = ProjectMixedDefinitions, ProjectMixedColors = new List<int>(ProjectMixedColors)
                };
                r.V = new float[(n + add) * 9]; r.C = new int[n + add];
                var np = new int[n + add];
                var starts = new HashSet<int>(cur.ObjectStart);
                var P = new float[18];   // a, b, c, milieu ab, milieu bc, milieu ca
                int col = 0, src = 0;
                Action<int, int, int> em = (i, j, k) =>
                {
                    np[r.TriangleCount] = src;
                    r.AddTriangle(P[i], P[i + 1], P[i + 2], P[j], P[j + 1], P[j + 2], P[k], P[k + 1], P[k + 2], col);
                };
                for (int t = 0; t < n; t++)
                {
                    if (starts.Contains(t)) r.ObjectStart.Add(r.TriangleCount);
                    int o = t * 9;
                    for (int q = 0; q < 9; q++) P[q] = v[o + q];
                    for (int q = 0; q < 3; q++)
                    {
                        P[9 + q] = (float)((P[q] + P[3 + q]) * 0.5f);
                        P[12 + q] = (float)((P[3 + q] + P[6 + q]) * 0.5f);
                        P[15 + q] = (float)((P[6 + q] + P[q]) * 0.5f);
                    }
                    col = cur.C[t]; src = par != null ? par[t] : t;
                    const int A = 0, B = 3, C0 = 6, AB = 9, BC = 12, CA = 15;
                    switch (flags[t])
                    {
                        case 0: em(A, B, C0); break;
                        case 1: em(A, AB, C0); em(AB, B, C0); break;
                        case 2: em(A, B, BC); em(A, BC, C0); break;
                        case 4: em(A, B, CA); em(CA, B, C0); break;
                        case 3: em(AB, B, BC); em(A, AB, BC); em(A, BC, C0); break;
                        case 6: em(BC, C0, CA); em(A, B, BC); em(A, BC, CA); break;
                        case 5: em(A, AB, CA); em(AB, B, C0); em(AB, C0, CA); break;
                        default: em(A, AB, CA); em(AB, B, BC); em(CA, BC, C0); em(AB, BC, CA); break;
                    }
                }
                cur = r; par = np;
            }
            if (par == null) return this;
            parent = par;
            return cur;
        }

        public void GetBounds(out float minX, out float minY, out float minZ, out float maxX, out float maxY, out float maxZ)
        {
            minX = minY = minZ = float.MaxValue;
            maxX = maxY = maxZ = float.MinValue;
            int n = TriangleCount * 9;
            for (int i = 0; i < n; i += 3)
            {
                float x = V[i], y = V[i + 1], z = V[i + 2];
                if (x < minX) minX = x; if (x > maxX) maxX = x;
                if (y < minY) minY = y; if (y > maxY) maxY = y;
                if (z < minZ) minZ = z; if (z > maxZ) maxZ = z;
            }
            if (TriangleCount == 0) { minX = minY = minZ = maxX = maxY = maxZ = 0; }
        }

        /// <summary>Volume en mm³ (somme des tétraèdres signés ; exact pour un maillage fermé).</summary>
        public double ComputeVolume()
        {
            double v = 0;
            int n = TriangleCount * 9;
            for (int i = 0; i < n; i += 9)
            {
                double x1 = V[i], y1 = V[i + 1], z1 = V[i + 2];
                double x2 = V[i + 3], y2 = V[i + 4], z2 = V[i + 5];
                double x3 = V[i + 6], y3 = V[i + 7], z3 = V[i + 8];
                v += x1 * (y2 * z3 - y3 * z2) - x2 * (y1 * z3 - y3 * z1) + x3 * (y1 * z2 - y2 * z1);
            }
            return Math.Abs(v / 6.0);
        }

        // ------------------------------------------------------------------ chargement
        public static MeshModel Load(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                return Load(fs, Path.GetExtension(path));
        }

        public static MeshModel Load(Stream s, string extensionHint)
        {
            byte[] data = ReadAll(s);
            bool isZip = data.Length > 4 && data[0] == 0x50 && data[1] == 0x4B && data[2] == 3 && data[3] == 4;
            if (isZip || string.Equals(extensionHint, ".3mf", StringComparison.OrdinalIgnoreCase))
                return ThreeMfReader.Load(data);
            return StlReader.Load(data);
        }

        public static byte[] ReadAll(Stream s)
        {
            var ms = s as MemoryStream;
            if (ms != null && ms.Position == 0) return ms.ToArray();
            var outMs = new MemoryStream();
            var buf = new byte[1 << 16];
            int r;
            while ((r = s.Read(buf, 0, buf.Length)) > 0) outMs.Write(buf, 0, r);
            return outMs.ToArray();
        }

        /// <summary>Lit seulement la miniature intégrée d'un 3MF (rapide, sans lire le maillage).</summary>
        public static byte[] ReadEmbeddedThumbnail(byte[] data)
        {
            try
            {
                using (var zip = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read))
                    return ThreeMfReader.FindThumbnail(zip);
            }
            catch { return null; }
        }
    }

    // ====================================================================== STL
    public static class StlReader
    {
        public static MeshModel Load(byte[] b)
        {
            var m = new MeshModel();
            m.ObjectCount = 1;
            bool binary = false;
            if (b.Length >= 84)
            {
                long n = BitConverter.ToUInt32(b, 80);
                if (84 + 50 * n == b.Length) binary = true;
            }
            if (!binary)
            {
                int i = 0;
                while (i < b.Length && i < 256 && (b[i] == ' ' || b[i] == '\t' || b[i] == '\r' || b[i] == '\n')) i++;
                bool startsSolid = i + 5 <= b.Length && Encoding.ASCII.GetString(b, i, 5).Equals("solid", StringComparison.OrdinalIgnoreCase);
                if (startsSolid && LoadAscii(b, m)) { m.Format = "STL ASCII"; return m; }
                if (b.Length < 84) throw new InvalidDataException("Fichier STL trop court ou invalide.");
            }
            LoadBinary(b, m);
            m.Format = "STL binaire";
            return m;
        }

        static void LoadBinary(byte[] b, MeshModel m)
        {
            long n = BitConverter.ToUInt32(b, 80);
            long max = (b.Length - 84) / 50;
            if (n > max) n = max;
            m.C = new int[Math.Max(16, (int)n)];
            m.V = new float[m.C.Length * 9];
            int o = 84;
            for (long t = 0; t < n; t++, o += 50)
            {
                int p = o + 12;
                m.AddTriangle(
                    BitConverter.ToSingle(b, p), BitConverter.ToSingle(b, p + 4), BitConverter.ToSingle(b, p + 8),
                    BitConverter.ToSingle(b, p + 12), BitConverter.ToSingle(b, p + 16), BitConverter.ToSingle(b, p + 20),
                    BitConverter.ToSingle(b, p + 24), BitConverter.ToSingle(b, p + 28), BitConverter.ToSingle(b, p + 32),
                    MeshModel.DefaultColor);
            }
        }

        static bool LoadAscii(byte[] b, MeshModel m)
        {
            int i = 0, len = b.Length;
            float[] v = new float[9];
            int k = 0;
            int solids = 0;
            while (i < len)
            {
                while (i < len && b[i] <= 32) i++;
                int start = i;
                while (i < len && b[i] > 32) i++;
                int tl = i - start;
                if (tl == 6 && Match(b, start, "vertex"))
                {
                    for (int c = 0; c < 3; c++)
                    {
                        while (i < len && b[i] <= 32) i++;
                        int s2 = i;
                        while (i < len && b[i] > 32) i++;
                        v[k * 3 + c] = ParseFloat(b, s2, i - s2);
                    }
                    k++;
                    if (k == 3)
                    {
                        m.AddTriangle(v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7], v[8], MeshModel.DefaultColor);
                        k = 0;
                    }
                }
                else if (tl == 5 && Match(b, start, "solid")) solids++;
            }
            if (solids > 1) m.ObjectCount = solids;
            return m.TriangleCount > 0;
        }

        static bool Match(byte[] b, int s, string w)
        {
            for (int j = 0; j < w.Length; j++) if ((b[s + j] | 32) != w[j]) return false;
            return true;
        }

        static float ParseFloat(byte[] b, int s, int l)
        {
            float f;
            float.TryParse(Encoding.ASCII.GetString(b, s, l), NumberStyles.Float, CultureInfo.InvariantCulture, out f);
            return f;
        }
    }

    // ====================================================================== 3MF
    public static class ThreeMfReader
    {
        const string NsProduction = "http://schemas.microsoft.com/3dmanufacturing/production/2015/06";

        sealed class Component { public string ObjectId; public string Path; public double[] T; }

        sealed class ObjDef
        {
            public string Id, Name, Pid, Type;
            public int PIndex;
            public List<float> Verts = new List<float>();
            public List<int> Tris = new List<int>();          // v1 v2 v3
            public List<int> TriColor = new List<int>();      // couleur 3MF résolue (0 = aucune)
            public List<int> TriPaint = new List<int>();      // état de peinture (0 = aucun)
            public List<Component> Comps = new List<Component>();
        }

        sealed class ModelFile
        {
            public Dictionary<string, ObjDef> Objects = new Dictionary<string, ObjDef>();
            public Dictionary<string, List<int>> Materials = new Dictionary<string, List<int>>();
            public List<Component> Items = new List<Component>();
        }

        sealed class Ctx
        {
            public ZipArchive Zip;
            public Dictionary<string, ModelFile> Files = new Dictionary<string, ModelFile>(StringComparer.OrdinalIgnoreCase);
            public string RootPath;
            public List<int> FilamentColors = new List<int>();
            public Dictionary<string, int> ObjectExtruder = new Dictionary<string, int>();  // id objet de build -> extrudeur
            public Dictionary<string, int> PartExtruder = new Dictionary<string, int>();    // "objet/pièce" -> extrudeur
            public Dictionary<string, string> ObjectNames = new Dictionary<string, string>();
            public Dictionary<string, List<double[]>> LayerRanges = new Dictionary<string, List<double[]>>(); // clé = n° d'objet (1..n) ; {minZ, maxZ, extrudeur}
            public List<bool> Locked = new List<bool>();   // triangle coloré par peinture / matériau (prioritaire)
            public MeshModel Model;
        }

        public static MeshModel Load(byte[] data)
        {
            var ctx = new Ctx();
            ctx.Model = new MeshModel();
            ctx.Model.Format = "3MF";
            using (var zip = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read))
            {
                ctx.Zip = zip;
                ctx.Model.EmbeddedThumbnail = FindThumbnail(zip);
                ctx.RootPath = FindRootModel(zip);
                ReadProjectSettings(ctx);
                ReadModelSettings(ctx);
                ReadLayerRanges(ctx);
                ModelFile root = GetFile(ctx, ctx.RootPath);
                if (root == null) throw new InvalidDataException("Aucun modèle 3D trouvé dans ce fichier 3MF.");
                var items = root.Items;
                if (items.Count == 0)   // pas de <build> : on affiche tous les objets de premier niveau
                    foreach (var o in root.Objects.Values) { var c = new Component(); c.ObjectId = o.Id; c.T = Identity(); items.Add(c); }
                foreach (var it in items)
                {
                    string file = string.IsNullOrEmpty(it.Path) ? ctx.RootPath : it.Path;
                    int ext = 0;
                    ctx.ObjectExtruder.TryGetValue(it.ObjectId, out ext);
                    string nm;
                    ObjDef od;
                    var mf = GetFile(ctx, file);
                    if (mf != null && mf.Objects.TryGetValue(it.ObjectId, out od) && !string.IsNullOrEmpty(od.Name)) nm = od.Name;
                    else if (!ctx.ObjectNames.TryGetValue(it.ObjectId, out nm)) nm = "Objet " + it.ObjectId;
                    ctx.Model.ObjectNames.Add(nm);
                    ctx.Model.ObjectCount++;
                    int first = ctx.Model.TriangleCount;
                    ctx.Model.ObjectStart.Add(first);
                    Emit(ctx, file, it.ObjectId, it.T, ext, it.ObjectId, 0);
                    List<double[]> ranges;
                    if (ctx.LayerRanges.TryGetValue(ctx.Model.ObjectCount.ToString(CultureInfo.InvariantCulture), out ranges) && ctx.FilamentColors.Count > 0)
                        ApplyLayerRanges(ctx, first, ranges);
                }
            }
            return ctx.Model;
        }

        // ---------------------------------------------------------------- miniature intégrée
        public static byte[] FindThumbnail(ZipArchive zip)
        {
            string[] prefer = { "Metadata/plate_1.png", "Auxiliaries/.thumbnails/thumbnail_middle.png", "Metadata/thumbnail.png",
                                "Auxiliaries/.thumbnails/thumbnail_3mf.png", "Metadata/plate_1_small.png" };
            foreach (var p in prefer)
            {
                var e = zip.GetEntry(p);
                if (e != null && e.Length > 0) return ReadEntry(e);
            }
            // relation de miniature déclarée dans _rels/.rels
            var rels = zip.GetEntry("_rels/.rels");
            if (rels != null)
            {
                string t = Encoding.UTF8.GetString(ReadEntry(rels));
                var m = Regex.Match(t, "Target=\"([^\"]+\\.(png|jpg|jpeg))\"[^>]*Type=\"[^\"]*thumbnail\"|Type=\"[^\"]*thumbnail\"[^>]*Target=\"([^\"]+\\.(png|jpg|jpeg))\"", RegexOptions.IgnoreCase);
                if (m.Success)
                {
                    string target = (m.Groups[1].Success && m.Groups[1].Value.Length > 0 ? m.Groups[1].Value : m.Groups[3].Value).TrimStart('/');
                    var e = zip.GetEntry(target);
                    if (e != null && e.Length > 0) return ReadEntry(e);
                }
            }
            return null;
        }

        static byte[] ReadEntry(ZipArchiveEntry e)
        {
            using (var s = e.Open()) return MeshModel.ReadAll(s);
        }

        static string FindRootModel(ZipArchive zip)
        {
            var rels = zip.GetEntry("_rels/.rels");
            if (rels != null)
            {
                string t = Encoding.UTF8.GetString(ReadEntry(rels));
                foreach (Match m in Regex.Matches(t, "<Relationship\\b[^>]*>", RegexOptions.IgnoreCase))
                {
                    if (m.Value.IndexOf("/3dmodel", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    var tm = Regex.Match(m.Value, "Target=\"([^\"]+)\"");
                    if (tm.Success) return tm.Groups[1].Value.TrimStart('/');
                }
            }
            foreach (var e in zip.Entries)
                if (e.FullName.EndsWith(".model", StringComparison.OrdinalIgnoreCase) && e.FullName.StartsWith("3D/", StringComparison.OrdinalIgnoreCase) && e.FullName.IndexOf('/', 3) < 0)
                    return e.FullName;
            return "3D/3dmodel.model";
        }

        // ---------------------------------------------------------------- réglages projet (couleurs)
        static void ReadProjectSettings(Ctx ctx)
        {
            var e = ctx.Zip.GetEntry("Metadata/project_settings.config");
            if (e != null)
            {
                string t = Encoding.UTF8.GetString(ReadEntry(e));
                var m = Regex.Match(t, "\"filament_colou?r\"\\s*:\\s*\\[([^\\]]*)\\]");
                if (m.Success)
                    foreach (Match c in Regex.Matches(m.Groups[1].Value, "\"(#[0-9A-Fa-f]{6,8})\""))
                        ctx.FilamentColors.Add(ParseColor(c.Groups[1].Value));
                var model = ctx.Model;
                model.ProjectFilamentColors = ctx.FilamentColors.Select(c => c & 0xFFFFFF).ToList();
                var ty = Regex.Match(t, "\"filament_type\"\\s*:\\s*\\[([^\\]]*)\\]");
                if (ty.Success) foreach (Match c in Regex.Matches(ty.Groups[1].Value, "\"([^\"]*)\"")) model.ProjectFilamentTypes.Add(c.Groups[1].Value);
                var pr = Regex.Match(t, "\"printer_settings_id\"\\s*:\\s*\"([^\"]*)\"");
                if (pr.Success) model.ProjectPrinter = pr.Groups[1].Value;
                // filaments mélangés (Full Spectrum) : filaments virtuels n+1, n+2… à la suite des filaments réels
                var mx = Regex.Match(t, "\"mixed_filament_definitions\"\\s*:\\s*\"([^\"]*)\"");
                if (mx.Success && mx.Groups[1].Value.Length > 0)
                {
                    model.ProjectMixedDefinitions = mx.Groups[1].Value;
                    int phys = ctx.FilamentColors.Count;
                    foreach (int c in MixedColors(mx.Groups[1].Value, ctx.FilamentColors.Take(phys).ToList()))
                        ctx.FilamentColors.Add(c);
                    model.ProjectMixedColors = ctx.FilamentColors.Skip(phys).Select(c => c & 0xFFFFFF).ToList();
                }
                return;
            }
            // PrusaSlicer
            e = ctx.Zip.GetEntry("Metadata/Slic3r_PE.config");
            if (e != null)
            {
                string t = Encoding.UTF8.GetString(ReadEntry(e));
                var m = Regex.Match(t, "^; (?:filament_colour|extruder_colour) = (.+)$", RegexOptions.Multiline);
                if (m.Success)
                    foreach (Match c in Regex.Matches(m.Groups[1].Value, "#[0-9A-Fa-f]{6}"))
                        ctx.FilamentColors.Add(ParseColor(c.Value));
                return;
            }
            // 3MF peint exporté par Mr Duss : couleurs proposées, une ligne par filament
            e = ctx.Zip.GetEntry("Metadata/MrDuss_couleurs.txt") ?? ctx.Zip.GetEntry("Metadata/Visionneuse3D_couleurs.txt");   // ancien nom de l'application
            if (e != null)
                foreach (Match c in Regex.Matches(Encoding.UTF8.GetString(ReadEntry(e)), "#[0-9A-Fa-f]{6}"))
                    ctx.FilamentColors.Add(ParseColor(c.Value));
        }

        /// <summary>
        /// Couleur affichée de chaque filament mélangé (Full Spectrum) d'après mixed_filament_definitions :
        /// lignes séparées par « ; », « a,b,actif,perso,%b,0,g&lt;ids&gt;,w&lt;poids&gt;,…,d&lt;supprimé&gt;,… ».
        /// Seules les lignes non supprimées comptent (ce sont elles qui reçoivent les numéros n+1, n+2…).
        /// </summary>
        public static List<int> MixedColors(string defs, List<int> physical)
        {
            var res = new List<int>();
            int n = physical.Count;
            if (n < 2) return res;
            foreach (string row in defs.Split(';'))
            {
                var tok = row.Split(',').Select(x => x.Trim()).ToArray();
                if (tok.Length < 4) continue;
                int a, b, en, pctB = 50;
                if (!int.TryParse(tok[0], out a) || !int.TryParse(tok[1], out b) || !int.TryParse(tok[2], out en)) continue;
                if (tok.Length == 4) int.TryParse(tok[3], out pctB); else if (tok.Length > 4) int.TryParse(tok[4], out pctB);
                bool deleted = tok.Any(x => x == "d1");
                if (deleted || a <= 0 || b <= 0) continue;
                var ids = new List<int>(); var w = new List<int>();
                string g = tok.FirstOrDefault(x => x.Length > 1 && (x[0] == 'g' || x[0] == 'G') && char.IsDigit(x[1]));
                if (g != null)
                {
                    string body = g.Substring(1);
                    if (body.Contains("/")) foreach (var p in body.Split('/')) { int v; if (int.TryParse(p, out v)) ids.Add(v); }
                    else foreach (char ch in body) if (ch >= '1' && ch <= '9') ids.Add(ch - '0');
                    string wt = tok.FirstOrDefault(x => x.Length > 1 && (x[0] == 'w' || x[0] == 'W') && char.IsDigit(x[1]));
                    if (wt != null) foreach (var p in wt.Substring(1).Split('/')) { int v; if (int.TryParse(p, out v)) w.Add(v); }
                }
                // en mode « Simple » (m2), Snapmaker Orca n'alterne que A et B même si la liste g en compte plus
                bool simple = tok.Any(x => x == "m2");
                if (ids.Count < 2 || (simple && ids.Count >= 3)) { ids = new List<int> { a, b }; w = new List<int> { 100 - pctB, pctB }; }
                if (w.Count != ids.Count) w = ids.Select(x => 1).ToList();
                double tot = w.Sum(); if (tot <= 0) continue;
                var add = new double[3]; var sub = new double[3]; bool ok = true;
                for (int k = 0; k < ids.Count; k++)
                {
                    if (ids[k] < 1 || ids[k] > n) { ok = false; break; }
                    int rgb = physical[ids[k] - 1]; double f = w[k] / tot;
                    double[] c = { Lin((rgb >> 16) & 255), Lin((rgb >> 8) & 255), Lin(rgb & 255) };
                    for (int j = 0; j < 3; j++) { add[j] += f * c[j]; sub[j] += f * Math.Log(Math.Max(0.015, c[j])); }
                }
                if (!ok) { res.Add(unchecked((int)0xFF808080)); continue; }
                res.Add(unchecked((int)0xFF000000) | (Srgb(0.5 * add[0] + 0.5 * Math.Exp(sub[0])) << 16) |
                        (Srgb(0.5 * add[1] + 0.5 * Math.Exp(sub[1])) << 8) | Srgb(0.5 * add[2] + 0.5 * Math.Exp(sub[2])));
            }
            return res;
        }

        static double Lin(int c) { double v = c / 255.0; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
        static int Srgb(double v)
        {
            v = Math.Max(0, Math.Min(1, v));
            double s = v <= 0.0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055;
            return (int)Math.Round(s * 255);
        }

        static void ReadModelSettings(Ctx ctx)
        {
            var e = ctx.Zip.GetEntry("Metadata/model_settings.config");
            if (e == null) return;
            try
            {
                var doc = new XmlDocument();
                doc.LoadXml(Encoding.UTF8.GetString(ReadEntry(e)));
                foreach (XmlElement obj in doc.SelectNodes("/config/object"))
                {
                    string id = obj.GetAttribute("id");
                    foreach (XmlElement md in obj.SelectNodes("metadata"))
                    {
                        if (md.GetAttribute("key") == "extruder") ctx.ObjectExtruder[id] = ToInt(md.GetAttribute("value"));
                        if (md.GetAttribute("key") == "name") ctx.ObjectNames[id] = md.GetAttribute("value");
                    }
                    foreach (XmlElement part in obj.SelectNodes("part"))
                        foreach (XmlElement md in part.SelectNodes("metadata"))
                            if (md.GetAttribute("key") == "extruder")
                                ctx.PartExtruder[id + "/" + part.GetAttribute("id")] = ToInt(md.GetAttribute("value"));
                }
            }
            catch { }
        }

        static void ReadLayerRanges(Ctx ctx)
        {
            var e = ctx.Zip.GetEntry("Metadata/layer_config_ranges.xml");
            if (e == null) return;
            try
            {
                var doc = new XmlDocument();
                doc.LoadXml(Encoding.UTF8.GetString(ReadEntry(e)));
                foreach (XmlElement obj in doc.SelectNodes("/objects/object"))
                {
                    var list = new List<double[]>();
                    foreach (XmlElement rg in obj.SelectNodes("range"))
                    {
                        double a, b;
                        double.TryParse(rg.GetAttribute("min_z"), NumberStyles.Float, CultureInfo.InvariantCulture, out a);
                        double.TryParse(rg.GetAttribute("max_z"), NumberStyles.Float, CultureInfo.InvariantCulture, out b);
                        var ex = rg.SelectSingleNode("option[@opt_key='extruder']");
                        int extr = ex != null ? ToInt(ex.InnerText.Trim()) : 0;
                        if (extr > 0) list.Add(new double[] { a, b, extr });
                    }
                    if (list.Count > 0) ctx.LayerRanges[obj.GetAttribute("id")] = list;
                }
            }
            catch { }
        }

        static void ApplyLayerRanges(Ctx ctx, int first, List<double[]> ranges)
        {
            var m = ctx.Model;
            if (m.TriangleCount <= first) return;
            float minZ = float.MaxValue;
            for (int t = first; t < m.TriangleCount; t++)
                for (int j = 2; j < 9; j += 3) if (m.V[t * 9 + j] < minZ) minZ = m.V[t * 9 + j];
            for (int t = first; t < m.TriangleCount; t++)
            {
                if (t < ctx.Locked.Count && ctx.Locked[t]) continue;
                double zc = (m.V[t * 9 + 2] + m.V[t * 9 + 5] + m.V[t * 9 + 8]) / 3.0 - minZ;
                foreach (var r in ranges)
                {
                    if (zc >= r[0] - 1e-4 && zc < r[1] + 1e-4)
                    {
                        int c = ColorForExtruder(ctx, (int)r[2]);
                        if (c != 0) { m.C[t] = c; m.HasColors = true; }
                        break;
                    }
                }
            }
        }

        // ---------------------------------------------------------------- lecture d'un fichier .model
        static ModelFile GetFile(Ctx ctx, string path)
        {
            path = path.TrimStart('/');
            ModelFile mf;
            if (ctx.Files.TryGetValue(path, out mf)) return mf;
            var e = ctx.Zip.GetEntry(path);
            if (e == null)
                foreach (var z in ctx.Zip.Entries) if (string.Equals(z.FullName, path, StringComparison.OrdinalIgnoreCase)) { e = z; break; }
            if (e == null) { ctx.Files[path] = null; return null; }
            mf = new ModelFile();
            ctx.Files[path] = mf;
            using (var s = e.Open()) Parse(s, mf);
            if (mf.Materials.Count > 0) ctx.Model.HasColors = true;
            return mf;
        }

        static void Parse(Stream s, ModelFile mf)
        {
            var settings = new XmlReaderSettings();
            settings.IgnoreComments = true; settings.IgnoreWhitespace = true;
            settings.DtdProcessing = DtdProcessing.Ignore;
            settings.XmlResolver = null;
            ObjDef cur = null;
            List<int> curMat = null;
            bool inBuild = false;
            using (var r = XmlReader.Create(s, settings))
            {
                while (r.Read())
                {
                    if (r.NodeType == XmlNodeType.EndElement)
                    {
                        if (r.LocalName == "object") cur = null;
                        else if (r.LocalName == "build") inBuild = false;
                        else if (r.LocalName == "basematerials" || r.LocalName == "colorgroup") curMat = null;
                        continue;
                    }
                    if (r.NodeType != XmlNodeType.Element) continue;
                    switch (r.LocalName)
                    {
                        case "vertex":
                            if (cur != null) { cur.Verts.Add(F(r, "x")); cur.Verts.Add(F(r, "y")); cur.Verts.Add(F(r, "z")); }
                            break;
                        case "triangle":
                            if (cur != null)
                            {
                                cur.Tris.Add(ToInt(r.GetAttribute("v1"))); cur.Tris.Add(ToInt(r.GetAttribute("v2"))); cur.Tris.Add(ToInt(r.GetAttribute("v3")));
                                int col = 0;
                                string pid = r.GetAttribute("pid");
                                string p1 = r.GetAttribute("p1");
                                if (pid == null && p1 != null) pid = cur.Pid;
                                if (pid != null) col = Lookup(mf, pid, p1 != null ? ToInt(p1) : cur.PIndex);
                                cur.TriColor.Add(col);
                                string paint = r.GetAttribute("paint_color");
                                if (paint == null) paint = r.GetAttribute("mmu_segmentation", "http://schemas.slic3r.org/3mf/2017/06");
                                if (paint == null && r.HasAttributes)
                                {
                                    for (int a = 0; a < r.AttributeCount; a++)
                                    {
                                        r.MoveToAttribute(a);
                                        if (r.LocalName == "mmu_segmentation") { paint = r.Value; break; }
                                    }
                                    r.MoveToElement();
                                }
                                cur.TriPaint.Add(paint != null ? DecodePaintState(paint) : 0);
                            }
                            break;
                        case "object":
                            cur = new ObjDef();
                            cur.Id = r.GetAttribute("id");
                            cur.Name = r.GetAttribute("name");
                            cur.Type = r.GetAttribute("type");
                            cur.Pid = r.GetAttribute("pid");
                            cur.PIndex = ToInt(r.GetAttribute("pindex"));
                            if (cur.Id != null) mf.Objects[cur.Id] = cur;
                            if (r.IsEmptyElement) cur = null;
                            break;
                        case "component":
                            if (cur != null)
                            {
                                var c = new Component();
                                c.ObjectId = r.GetAttribute("objectid");
                                c.Path = GetPath(r);
                                c.T = ParseTransform(r.GetAttribute("transform"));
                                cur.Comps.Add(c);
                            }
                            break;
                        case "build": inBuild = !r.IsEmptyElement; break;
                        case "item":
                            if (inBuild)
                            {
                                if (r.GetAttribute("printable") == "0") break;
                                var c = new Component();
                                c.ObjectId = r.GetAttribute("objectid");
                                c.Path = GetPath(r);
                                c.T = ParseTransform(r.GetAttribute("transform"));
                                mf.Items.Add(c);
                            }
                            break;
                        case "basematerials":
                        case "colorgroup":
                            curMat = new List<int>();
                            string mid = r.GetAttribute("id");
                            if (mid != null) mf.Materials[mid] = curMat;
                            if (r.IsEmptyElement) curMat = null;
                            break;
                        case "base":
                            if (curMat != null) curMat.Add(ParseColor(r.GetAttribute("displaycolor")));
                            break;
                        case "color":
                            if (curMat != null) curMat.Add(ParseColor(r.GetAttribute("color")));
                            break;
                    }
                }
            }
        }

        static string GetPath(XmlReader r)
        {
            string p = r.GetAttribute("path", NsProduction);
            if (p != null) return p;
            if (r.HasAttributes)
            {
                for (int a = 0; a < r.AttributeCount; a++)
                {
                    r.MoveToAttribute(a);
                    if (r.LocalName == "path") { p = r.Value; break; }
                }
                r.MoveToElement();
            }
            return p;
        }

        static int Lookup(ModelFile mf, string pid, int index)
        {
            List<int> list;
            if (mf.Materials.TryGetValue(pid, out list) && index >= 0 && index < list.Count) return list[index];
            return 0;
        }

        // ---------------------------------------------------------------- émission des triangles
        static void Emit(Ctx ctx, string file, string objectId, double[] t, int extruder, string buildId, int depth)
        {
            if (depth > 16) return;
            var mf = GetFile(ctx, file);
            if (mf == null) return;
            ObjDef od;
            if (!mf.Objects.TryGetValue(objectId, out od)) return;
            if (od.Type != null && od.Type != "model" && od.Type != "solidsupport" && od.Type != "other") return; // ignore supports négatifs, modificateurs…
            if (od.Comps.Count > 0)
            {
                foreach (var c in od.Comps)
                {
                    string f2 = string.IsNullOrEmpty(c.Path) ? file : c.Path.TrimStart('/');
                    int ext = extruder;
                    int pe;
                    if (ctx.PartExtruder.TryGetValue(buildId + "/" + c.ObjectId, out pe) && pe > 0) ext = pe;
                    Emit(ctx, f2, c.ObjectId, Mul(c.T, t), ext, buildId, depth + 1);
                }
            }
            if (od.Tris.Count == 0) return;
            int baseColor = ColorForExtruder(ctx, extruder);
            if (baseColor == 0 && od.Pid != null) baseColor = Lookup(mf, od.Pid, od.PIndex);
            if (baseColor == 0) baseColor = MeshModel.DefaultColor;
            if (extruder > 0 && ctx.FilamentColors.Count > 0) ctx.Model.HasColors = true;
            var v = od.Verts;
            int nv = v.Count / 3;
            var m = ctx.Model;
            float[] tv = new float[v.Count];
            for (int i = 0; i < nv; i++)
            {
                double x = v[i * 3], y = v[i * 3 + 1], z = v[i * 3 + 2];
                tv[i * 3] = (float)(t[0] * x + t[3] * y + t[6] * z + t[9]);
                tv[i * 3 + 1] = (float)(t[1] * x + t[4] * y + t[7] * z + t[10]);
                tv[i * 3 + 2] = (float)(t[2] * x + t[5] * y + t[8] * z + t[11]);
            }
            int nt = od.Tris.Count / 3;
            for (int k = 0; k < nt; k++)
            {
                int a = od.Tris[k * 3], b = od.Tris[k * 3 + 1], c = od.Tris[k * 3 + 2];
                if (a < 0 || b < 0 || c < 0 || a >= nv || b >= nv || c >= nv) continue;
                int col = baseColor;
                int paint = od.TriPaint[k];
                bool locked = false;
                if (paint > 0)
                {
                    int pc = ColorForExtruder(ctx, paint);
                    if (pc != 0) { col = pc; m.HasColors = true; locked = true; }
                }
                else if (od.TriColor[k] != 0) { col = od.TriColor[k]; locked = true; }
                ctx.Locked.Add(locked);
                m.AddTriangle(tv[a * 3], tv[a * 3 + 1], tv[a * 3 + 2], tv[b * 3], tv[b * 3 + 1], tv[b * 3 + 2], tv[c * 3], tv[c * 3 + 1], tv[c * 3 + 2], col);
            }
        }

        static int ColorForExtruder(Ctx ctx, int extruder)
        {
            if (extruder >= 1 && extruder <= ctx.FilamentColors.Count) return ctx.FilamentColors[extruder - 1];
            return 0;
        }

        // Décodage simplifié de la peinture multicolore (Orca/Bambu "paint_color", Prusa "mmu_segmentation") :
        // on prend l'état de la première feuille de l'arbre de subdivision.
        static int DecodePaintState(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            int pos = s.Length - 1;   // la chaîne est stockée à l'envers
            for (int guard = 0; guard < 64 && pos >= 0; guard++)
            {
                int nib = HexVal(s[pos--]);
                if (nib < 0) return 0;
                int split = nib & 3;
                if (split != 0) continue;           // nœud divisé : on descend dans le premier enfant
                int state = nib >> 2;
                if (state == 3)
                {
                    if (pos < 0) return 3;
                    int next = HexVal(s[pos]);
                    return next < 0 ? 3 : 3 + next;
                }
                return state;
            }
            return 0;
        }

        static int HexVal(char c)
        {
            if (c >= '0' && c <= '9') return c - '0';
            if (c >= 'a' && c <= 'f') return c - 'a' + 10;
            if (c >= 'A' && c <= 'F') return c - 'A' + 10;
            return -1;
        }

        // ---------------------------------------------------------------- utilitaires
        static double[] Identity() { return new double[] { 1, 0, 0, 0, 1, 0, 0, 0, 1, 0, 0, 0 }; }

        static double[] ParseTransform(string s)
        {
            if (string.IsNullOrEmpty(s)) return Identity();
            var parts = s.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 12) return Identity();
            var t = new double[12];
            for (int i = 0; i < 12; i++) double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out t[i]);
            return t;
        }

        // a appliqué d'abord, puis b (convention 3MF : vecteur ligne × matrice)
        static double[] Mul(double[] a, double[] b)
        {
            var r = new double[12];
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 3; col++)
                    r[row * 3 + col] = a[row * 3] * b[col] + a[row * 3 + 1] * b[3 + col] + a[row * 3 + 2] * b[6 + col];
            for (int col = 0; col < 3; col++)
                r[9 + col] = a[9] * b[col] + a[10] * b[3 + col] + a[11] * b[6 + col] + b[9 + col];
            return r;
        }

        static float F(XmlReader r, string name)
        {
            float f;
            float.TryParse(r.GetAttribute(name), NumberStyles.Float, CultureInfo.InvariantCulture, out f);
            return f;
        }

        static int ToInt(string s)
        {
            int v;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : 0;
        }

        public static int ParseColor(string s)
        {
            if (string.IsNullOrEmpty(s)) return 0;
            s = s.Trim().TrimStart('#');
            uint v;
            if (!uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) return 0;
            if (s.Length == 6) return unchecked((int)(0xFF000000u | v));
            if (s.Length == 8) // RRGGBBAA -> AARRGGBB (opaque forcé pour l'affichage)
                return unchecked((int)(0xFF000000u | (v >> 8)));
            return 0;
        }
    }
}
