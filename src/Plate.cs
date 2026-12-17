// Plaque image (peinture 3D couleur) : une image devient une plaque à imprimer à plat, une case par pixel, colorée
// (couleurs de l'image ramenées aux bobines ou à la gamme Full Spectrum), avec ou sans relief.
// Toutes les hauteurs tombent pile sur une couche : socle et relief en nombre entier de couches.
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
    public sealed class PlateMesh
    {
        public float[] P;            // sommets x, y, z
        public int[] T;              // triangles : 3 sommets chacun
        public int[] Col;            // couleur RGB de chaque triangle
        public double Width, Height, MaxZ, Layer;
        public int Nx, Ny, Colors;
        public int TriangleCount { get { return T.Length / 3; } }
    }

    public static class Plate
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>
        /// col : couleurs (RGB) des cases, nx × ny, ligne 0 en haut ; lum : clarté 0…1 de chaque case (pour le relief).
        /// relief : 0 aucun, 1 clair en haut (peinture 3D couleur / lithophanie), 2 foncé en haut.
        /// piece / pid : seulement les cases de ce morceau (null = toute l'image) ; offX, offY : décalage du morceau (mm).
        /// </summary>
        public static PlateMesh Build(int[] col, double[] lum, int nx, int ny, double widthMm, double layer, double baseMm, int relief, double reliefMm,
                                      int[] piece = null, int pid = 0, double offX = 0, double offY = 0)
        {
            if (layer <= 0) layer = 0.08;
            double cs = widthMm / nx;
            int baseL = Math.Max(1, (int)Math.Round(baseMm / layer)), relL = relief == 0 ? 0 : Math.Max(0, (int)Math.Round(reliefMm / layer));
            int vx = nx + 1, vy = ny + 1;
            Func<int, int, bool> inP = (i, j) => i >= 0 && j >= 0 && i < nx && j < ny && (piece == null || piece[j * nx + i] == pid);
            // sommets du dessus : hauteur = socle + relief (moyenne des cases voisines du morceau), en couches entières
            var zTop = new double[vx * vy];
            for (int j = 0; j < vy; j++)
                for (int i = 0; i < vx; i++)
                {
                    double s = 0; int n = 0;
                    for (int dj = -1; dj <= 0; dj++)
                        for (int di = -1; di <= 0; di++)
                            if (inP(i + di, j + dj)) { s += lum[(j + dj) * nx + i + di]; n++; }
                    double l = n > 0 ? s / n : 0;
                    if (relief == 2) l = 1 - l;
                    zTop[j * vx + i] = (baseL + (int)Math.Round(relL * l)) * layer;
                }
            // sommets utilisés seulement, numérotés à la demande
            var map = new Dictionary<int, int>();
            var pts = new List<float>();
            Func<int, int, bool, int> V = (i, j, up) =>
            {
                int key = (up ? 0 : vx * vy) + j * vx + i, v;
                if (map.TryGetValue(key, out v)) return v;
                v = pts.Count / 3; map[key] = v;
                pts.Add((float)(i * cs + offX)); pts.Add((float)((ny - j) * cs + offY)); pts.Add(up ? (float)zTop[j * vx + i] : 0f);
                return v;
            };
            var tri = new List<int>(); var tc = new List<int>();
            var counts = new Dictionary<int, int>();
            for (int j = 0; j < ny; j++) for (int i = 0; i < nx; i++) if (inP(i, j)) { int c = col[j * nx + i], k; counts.TryGetValue(c, out k); counts[c] = k + 1; }
            if (counts.Count == 0) return null;
            int under = counts.OrderByDescending(kv => kv.Value).First().Key;   // couleur du dessous : la plus fréquente
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    if (!inP(i, j)) continue;
                    int k = col[j * nx + i];
                    int a = V(i, j, true), b = V(i + 1, j, true), c = V(i + 1, j + 1, true), d = V(i, j + 1, true);
                    tri.AddRange(new[] { a, d, c, a, c, b }); tc.Add(k); tc.Add(k);
                    a = V(i, j, false); b = V(i + 1, j, false); c = V(i + 1, j + 1, false); d = V(i, j + 1, false);
                    tri.AddRange(new[] { a, c, d, a, b, c }); tc.Add(under); tc.Add(under);
                }
            // côtés : sur chaque bord du morceau (bord de l'image ou coupe), couleur de la case, normale vers l'extérieur
            Action<int, int, int, int, double, double, int> wall = (i1, j1, i2, j2, ox, oy, k) =>
            {
                int p = V(i1, j1, true), q = V(i2, j2, true), pb = V(i1, j1, false), qb = V(i2, j2, false);
                double ax = pts[q * 3] - pts[p * 3], ay = pts[q * 3 + 1] - pts[p * 3 + 1];
                // triangle (pb, qb, q) : normale horizontale = (ay·hq, -ax·hq)
                if (ay * ox - ax * oy >= 0) tri.AddRange(new[] { pb, qb, q, pb, q, p });
                else tri.AddRange(new[] { pb, q, qb, pb, p, q });
                tc.Add(k); tc.Add(k);
            };
            for (int j = 0; j <= ny; j++)          // arêtes horizontales (y fixe) entre la case du dessus (j-1) et celle du dessous (j)
                for (int i = 0; i < nx; i++)
                {
                    bool up = inP(i, j - 1), dn = inP(i, j);
                    if (up == dn) continue;
                    if (dn) wall(i, j, i + 1, j, 0, 1, col[j * nx + i]);           // morceau en dessous : le côté regarde vers le haut de l'image (+y)
                    else wall(i, j, i + 1, j, 0, -1, col[(j - 1) * nx + i]);
                }
            for (int j = 0; j < ny; j++)           // arêtes verticales (x fixe) entre la case de gauche (i-1) et celle de droite (i)
                for (int i = 0; i <= nx; i++)
                {
                    bool lf = inP(i - 1, j), rt = inP(i, j);
                    if (lf == rt) continue;
                    if (rt) wall(i, j, i, j + 1, -1, 0, col[j * nx + i]);
                    else wall(i, j, i, j + 1, 1, 0, col[j * nx + i - 1]);
                }
            double maxZ = 0; for (int i = 2; i < pts.Count; i += 3) maxZ = Math.Max(maxZ, pts[i]);
            return new PlateMesh
            {
                P = pts.ToArray(), T = tri.ToArray(), Col = tc.ToArray(), Width = nx * cs, Height = ny * cs, MaxZ = maxZ, Layer = layer,
                Nx = nx, Ny = ny, Colors = counts.Count
            };
        }

        /// <summary>Morceau de chaque case : cases reliées sans traverser une coupe. vCut[(j)*(nx+1)+i] : coupe à x = i ; hCut[j*nx+i] : coupe à y = j.</summary>
        public static int[] Pieces(int nx, int ny, bool[] vCut, bool[] hCut, out int count)
        {
            var p = new int[nx * ny];
            for (int i = 0; i < p.Length; i++) p[i] = -1;
            count = 0;
            var st = new Stack<int>();
            for (int s = 0; s < p.Length; s++)
            {
                if (p[s] >= 0) continue;
                p[s] = count; st.Push(s);
                while (st.Count > 0)
                {
                    int c = st.Pop(), i = c % nx, j = c / nx;
                    if (i + 1 < nx && !vCut[j * (nx + 1) + i + 1] && p[c + 1] < 0) { p[c + 1] = count; st.Push(c + 1); }
                    if (i > 0 && !vCut[j * (nx + 1) + i] && p[c - 1] < 0) { p[c - 1] = count; st.Push(c - 1); }
                    if (j + 1 < ny && !hCut[(j + 1) * nx + i] && p[c + nx] < 0) { p[c + nx] = count; st.Push(c + nx); }
                    if (j > 0 && !hCut[j * nx + i] && p[c - nx] < 0) { p[c - nx] = count; st.Push(c - nx); }
                }
                count++;
            }
            return p;
        }
        /// <summary>3MF simple : une matière (couleur) par teinte, chaque triangle avec la sienne ; hauteur de couche notée dans les métadonnées.</summary>
        public static void Write3mf(PlateMesh m, string path, string title) { Write3mf(new List<PlateMesh> { m }, null, path, title); }

        public static void Write3mf(List<PlateMesh> parts, List<string> names, string path, string title)
        {
            var m = parts[0];
            var pal = parts.SelectMany(q => q.Col).Distinct().ToList();
            var idx = new Dictionary<int, int>();
            for (int i = 0; i < pal.Count; i++) idx[pal[i]] = i;
            string tmp = path + ".tmp";
            if (File.Exists(tmp)) File.Delete(tmp);
            using (var fs = new FileStream(tmp, FileMode.CreateNew))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                Text(zip, "[Content_Types].xml",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                    "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                    "<Default Extension=\"model\" ContentType=\"application/vnd.ms-package.3dmanufacturing-3dmodel+xml\"/></Types>\n");
                Text(zip, "_rels/.rels",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Target=\"/3D/3dmodel.model\" Id=\"rel0\" Type=\"http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel\"/></Relationships>\n");
                var e = zip.CreateEntry("3D/3dmodel.model", CompressionLevel.Optimal);
                using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false), 1 << 20))
                {
                    w.NewLine = "\n";
                    w.WriteLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
                    w.WriteLine("<model unit=\"millimeter\" xml:lang=\"fr-FR\" xmlns=\"http://schemas.microsoft.com/3dmanufacturing/core/2015/02\">");
                    w.WriteLine(" <metadata name=\"Application\">MrDuss-1.0</metadata>");
                    w.WriteLine(" <metadata name=\"Title\">" + SecurityElement.Escape(title) + "</metadata>");
                    w.WriteLine(" <metadata name=\"MrDuss:layer_height\">" + m.Layer.ToString("0.###", Inv) + "</metadata>");
                    w.WriteLine(" <resources>");
                    w.WriteLine("  <basematerials id=\"1\">");
                    foreach (int c in pal) w.WriteLine("   <base name=\"#" + (c & 0xFFFFFF).ToString("X6") + "\" displaycolor=\"#" + (c & 0xFFFFFF).ToString("X6") + "\"/>");
                    w.WriteLine("  </basematerials>");
                    for (int o = 0; o < parts.Count; o++)
                    {
                        m = parts[o];
                        string nm = names != null && o < names.Count ? names[o] : title;
                        w.WriteLine("  <object id=\"" + (o + 2) + "\" type=\"model\" name=\"" + SecurityElement.Escape(nm) + "\" pid=\"1\" pindex=\"0\">");
                        w.WriteLine("   <mesh>");
                        w.WriteLine("    <vertices>");
                        for (int i = 0; i < m.P.Length; i += 3)
                            w.WriteLine("     <vertex x=\"" + m.P[i].ToString("0.####", Inv) + "\" y=\"" + m.P[i + 1].ToString("0.####", Inv) + "\" z=\"" + m.P[i + 2].ToString("0.####", Inv) + "\"/>");
                        w.WriteLine("    </vertices>");
                        w.WriteLine("    <triangles>");
                        for (int t = 0; t < m.TriangleCount; t++)
                            w.WriteLine("     <triangle v1=\"" + m.T[t * 3] + "\" v2=\"" + m.T[t * 3 + 1] + "\" v3=\"" + m.T[t * 3 + 2] + "\" pid=\"1\" p1=\"" + idx[m.Col[t]] + "\"/>");
                        w.WriteLine("    </triangles>");
                        w.WriteLine("   </mesh>");
                        w.WriteLine("  </object>");
                    }
                    w.WriteLine(" </resources>");
                    w.Write(" <build>");
                    for (int o = 0; o < parts.Count; o++) w.Write("<item objectid=\"" + (o + 2) + "\"/>");
                    w.WriteLine("</build>");
                    w.WriteLine("</model>");
                }
            }
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        static void Text(ZipArchive zip, string name, string text)
        {
            var e = zip.CreateEntry(name, CompressionLevel.Optimal);
            using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false))) w.Write(text);
        }

        /// <summary>Hauteur de couche d'une plaque Mr Duss (métadonnée « MrDuss:layer_height »), 0 sinon.</summary>
        public static double LayerOf(string path)
        {
            try
            {
                if (path == null || !path.EndsWith(".3mf", StringComparison.OrdinalIgnoreCase) || !File.Exists(path)) return 0;
                using (var zip = ZipFile.OpenRead(path))
                {
                    var e = zip.GetEntry("3D/3dmodel.model");
                    if (e == null) return 0;
                    using (var r = new StreamReader(e.Open()))
                    {
                        var buf = new char[4096]; int n = r.Read(buf, 0, buf.Length);
                        string head = new string(buf, 0, n);
                        var mt = System.Text.RegularExpressions.Regex.Match(head, "name=\"MrDuss:layer_height\">([0-9.]+)<");
                        double v;
                        return mt.Success && double.TryParse(mt.Groups[1].Value, NumberStyles.Float, Inv, out v) ? v : 0;
                    }
                }
            }
            catch { return 0; }
        }
    }
}
