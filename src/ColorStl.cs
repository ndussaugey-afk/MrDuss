// Export STL « une pièce par couleur ».
// Un STL ne garde pas de couleur : chaque couleur devient une pièce fermée (un volume), à charger ensemble dans le slicer
// comme un seul objet en plusieurs pièces, puis à associer chacune à son filament.
//  - couleurs secondaires (yeux, truffe…) : une « peau » de quelques dixièmes de mm, épousant la surface peinte ;
//  - couleur principale (la plus étendue) : tout le reste du volume, intérieur compris.
// Les pièces se touchent sans se chevaucher : leurs faces communes sont construites sur les mêmes sommets.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Mesh3D
{
    public sealed class StlPart
    {
        public int Index;            // n° de couleur (filament) dans la proposition, à partir de 0
        public int Rgb;
        public string Name;
        public string File;
        public bool Main;            // couleur principale : contient l'intérieur
        public int Triangles;
        public double Volume;        // cm³
        public int OpenEdges;        // arêtes sans voisine (0 = pièce bien fermée)
    }

    public static class ColorStl
    {
        struct VKey : IEquatable<VKey>
        {
            public int X, Y, Z;
            public bool Equals(VKey o) { return X == o.X && Y == o.Y && Z == o.Z; }
            public override bool Equals(object o) { return o is VKey && Equals((VKey)o); }
            public override int GetHashCode() { unchecked { return (X * 73856093) ^ (Y * 19349663) ^ (Z * 83492791); } }
        }

        /// <summary>Épaisseur de peau conseillée : 1 mm, moins pour les petits objets (jamais moins de 0,4 mm).</summary>
        public static double DefaultDepth(MeshModel m)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue, z1 = float.MinValue;
            for (int i = 0; i < m.TriangleCount * 9; i += 3)
            {
                float x = m.V[i], y = m.V[i + 1], z = m.V[i + 2];
                if (x < x0) x0 = x; if (y < y0) y0 = y; if (z < z0) z0 = z;
                if (x > x1) x1 = x; if (y > y1) y1 = y; if (z > z1) z1 = z;
            }
            double diag = Math.Sqrt((x1 - x0) * (double)(x1 - x0) + (y1 - y0) * (double)(y1 - y0) + (z1 - z0) * (double)(z1 - z0));
            return Math.Max(0.4, Math.Min(1.0, diag * 0.01));
        }

        /// <param name="labels">n° de couleur de chaque triangle</param>
        /// <param name="palette">couleur (RGB) de chaque n°</param>
        /// <param name="names">nom de chaque couleur (peut être plus court que la palette)</param>
        /// <param name="basePath">chemin choisi ; les pièces s'appellent « base - 1 blanc.stl », « base - 2 noir.stl »…</param>
        public static List<StlPart> Write(MeshModel m, byte[] labels, IList<int> palette, IList<string> names, string basePath, double depth)
        {
            int n = m.TriangleCount; var V = m.V;
            if (n == 0) throw new InvalidOperationException("modèle vide");
            // ---- sommets soudés
            var map = new Dictionary<VKey, int>(n);
            var vid = new int[n * 3];
            var px = new List<double>(n / 2 + 16); var py = new List<double>(n / 2 + 16); var pz = new List<double>(n / 2 + 16);
            for (int i = 0; i < n * 3; i++)
            {
                var k = new VKey { X = BitConverter.ToInt32(BitConverter.GetBytes(V[i * 3]), 0), Y = BitConverter.ToInt32(BitConverter.GetBytes(V[i * 3 + 1]), 0), Z = BitConverter.ToInt32(BitConverter.GetBytes(V[i * 3 + 2]), 0) };
                int id;
                if (!map.TryGetValue(k, out id)) { id = px.Count; map[k] = id; px.Add(V[i * 3]); py.Add(V[i * 3 + 1]); pz.Add(V[i * 3 + 2]); }
                vid[i] = id;
            }
            map = null;
            int nv = px.Count;
            // ---- normales aux sommets (pondérées par l'aire), puis sommets intérieurs
            var nx = new double[nv]; var ny = new double[nv]; var nz = new double[nv];
            for (int t = 0; t < n; t++)
            {
                int a = vid[t * 3], b = vid[t * 3 + 1], c = vid[t * 3 + 2];
                double ux = px[b] - px[a], uy = py[b] - py[a], uz = pz[b] - pz[a], wx = px[c] - px[a], wy = py[c] - py[a], wz = pz[c] - pz[a];
                double cx = uy * wz - uz * wy, cy = uz * wx - ux * wz, cz = ux * wy - uy * wx;
                nx[a] += cx; ny[a] += cy; nz[a] += cz; nx[b] += cx; ny[b] += cy; nz[b] += cz; nx[c] += cx; ny[c] += cy; nz[c] += cz;
            }
            var ix = new double[nv]; var iy = new double[nv]; var iz = new double[nv];
            for (int v = 0; v < nv; v++)
            {
                double l = Math.Sqrt(nx[v] * nx[v] + ny[v] * ny[v] + nz[v] * nz[v]);
                double s = l > 1e-20 ? depth / l : 0;
                ix[v] = px[v] - nx[v] * s; iy[v] = py[v] - ny[v] * s; iz[v] = pz[v] - nz[v] * s;
            }
            // ---- voisin de chaque arête orientée (a→b) : le triangle qui a l'arête (b→a)
            var edge = new Dictionary<long, int>(n * 3);
            for (int t = 0; t < n; t++)
                for (int e = 0; e < 3; e++)
                {
                    long key = (long)vid[t * 3 + e] * nv + vid[t * 3 + (e + 1) % 3];
                    if (!edge.ContainsKey(key)) edge[key] = t;
                }
            var nb = new int[n * 3];
            for (int t = 0; t < n; t++)
                for (int e = 0; e < 3; e++)
                {
                    int u;
                    nb[t * 3 + e] = edge.TryGetValue((long)vid[t * 3 + (e + 1) % 3] * nv + vid[t * 3 + e], out u) ? u : -1;
                }
            edge = null;
            // ---- couleurs présentes ; la plus étendue est la couleur principale (elle remplit l'intérieur)
            var area = new double[256];
            for (int t = 0; t < n; t++)
            {
                int a = vid[t * 3], b = vid[t * 3 + 1], c = vid[t * 3 + 2];
                double ux = px[b] - px[a], uy = py[b] - py[a], uz = pz[b] - pz[a], wx = px[c] - px[a], wy = py[c] - py[a], wz = pz[c] - pz[a];
                double cx = uy * wz - uz * wy, cy = uz * wx - ux * wz, cz = ux * wy - uy * wx;
                area[labels[t]] += Math.Sqrt(cx * cx + cy * cy + cz * cz);
            }
            var used = Enumerable.Range(0, 256).Where(i => area[i] > 0).ToList();
            int main = used.OrderByDescending(i => area[i]).First();
            string dir = Path.GetDirectoryName(Path.GetFullPath(basePath));
            string stem = Path.GetFileNameWithoutExtension(basePath);
            var parts = new List<StlPart>();
            var tri = new List<int>(n * 3);
            foreach (int col in used)
            {
                tri.Clear();
                for (int t = 0; t < n; t++)
                {
                    int a = vid[t * 3], b = vid[t * 3 + 1], c = vid[t * 3 + 2];
                    if (labels[t] == col)
                    {
                        tri.Add(a); tri.Add(b); tri.Add(c);                                     // surface peinte
                        if (col != main) { tri.Add(a + nv); tri.Add(c + nv); tri.Add(b + nv); } // fond de la peau
                        for (int e = 0; e < 3; e++)
                        {
                            int u = nb[t * 3 + e];
                            if (u >= 0 ? labels[u] == col : col == main) continue;
                            int p = vid[t * 3 + e], q = vid[t * 3 + (e + 1) % 3];
                            tri.Add(q); tri.Add(p); tri.Add(p + nv);                            // paroi le long de la limite de couleur
                            tri.Add(q); tri.Add(p + nv); tri.Add(q + nv);
                        }
                    }
                    else if (col == main) { tri.Add(a + nv); tri.Add(b + nv); tri.Add(c + nv); } // dessous des autres couleurs
                }
                string name = col < names.Count && !string.IsNullOrWhiteSpace(names[col]) ? names[col] : (col < palette.Count ? ColorExport.Hex(palette[col]).TrimStart('#') : "couleur");
                string file = Path.Combine(dir, Safe(stem + " - " + (col + 1) + " " + name) + ".stl");
                var part = new StlPart { Index = col, Rgb = col < palette.Count ? palette[col] : 0x808080, Name = name, File = file, Main = col == main, Triangles = tri.Count / 3 };
                Func<int, double> X = i => i < nv ? px[i] : ix[i - nv], Y = i => i < nv ? py[i] : iy[i - nv], Z = i => i < nv ? pz[i] : iz[i - nv];
                // contrôle : volume et arêtes non appariées
                double vol = 0;
                var open = new Dictionary<long, int>();
                for (int i = 0; i < tri.Count; i += 3)
                {
                    int a = tri[i], b = tri[i + 1], c = tri[i + 2];
                    vol += (X(a) * (Y(b) * Z(c) - Z(b) * Y(c)) - Y(a) * (X(b) * Z(c) - Z(b) * X(c)) + Z(a) * (X(b) * Y(c) - Y(b) * X(c))) / 6.0;
                    for (int e = 0; e < 3; e++)
                    {
                        int p = tri[i + e], q = tri[i + (e + 1) % 3];
                        long back = (long)q * (2L * nv) + p, fwd = (long)p * (2L * nv) + q;
                        int cnt;
                        if (open.TryGetValue(back, out cnt)) { if (cnt == 1) open.Remove(back); else open[back] = cnt - 1; }
                        else { open.TryGetValue(fwd, out cnt); open[fwd] = cnt + 1; }
                    }
                }
                part.Volume = vol / 1000.0;
                part.OpenEdges = open.Values.Sum();
                // écriture (STL binaire)
                using (var fs = new FileStream(file, FileMode.Create, FileAccess.Write))
                using (var w = new BinaryWriter(fs))
                {
                    var head = new byte[80];
                    var hb = Encoding.ASCII.GetBytes("Mr Duss - couleur " + (col + 1) + " " + ColorExport.Hex(part.Rgb));
                    Array.Copy(hb, head, Math.Min(80, hb.Length));
                    w.Write(head);
                    w.Write((uint)(tri.Count / 3));
                    for (int i = 0; i < tri.Count; i += 3)
                    {
                        int a = tri[i], b = tri[i + 1], c = tri[i + 2];
                        double ux = X(b) - X(a), uy = Y(b) - Y(a), uz = Z(b) - Z(a), wx = X(c) - X(a), wy = Y(c) - Y(a), wz = Z(c) - Z(a);
                        double cx = uy * wz - uz * wy, cy = uz * wx - ux * wz, cz = ux * wy - uy * wx;
                        double l = Math.Sqrt(cx * cx + cy * cy + cz * cz); if (l < 1e-30) l = 1;
                        w.Write((float)(cx / l)); w.Write((float)(cy / l)); w.Write((float)(cz / l));
                        w.Write((float)X(a)); w.Write((float)Y(a)); w.Write((float)Z(a));
                        w.Write((float)X(b)); w.Write((float)Y(b)); w.Write((float)Z(b));
                        w.Write((float)X(c)); w.Write((float)Y(c)); w.Write((float)Z(c));
                        w.Write((ushort)0);
                    }
                }
                parts.Add(part);
            }
            return parts;
        }

        /// <summary>Notice jointe aux pièces : quelle pièce = quel filament, et comment les charger.</summary>
        public static string Notice(List<StlPart> parts, string title, double depth)
        {
            var ci = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
            var sb = new StringBuilder();
            sb.Append("Pièces STL par couleur — ").Append(title).Append("\r\n\r\n");
            foreach (var p in parts)
                sb.Append("Filament ").Append(p.Index + 1).Append(" = ").Append(p.Name).Append(' ').Append(ColorExport.Hex(p.Rgb))
                  .Append(" : ").Append(Path.GetFileName(p.File))
                  .Append(p.Main ? "  (couleur principale : surface + tout l'intérieur)" : "  (peau de " + depth.ToString("0.0#", ci) + " mm)")
                  .Append("\r\n");
            sb.Append("\r\nDans le slicer (Orca, Snapmaker Orca, Anycubic Slicer Next, Flashforge, Creality Print, Bambu Studio) :\r\n");
            sb.Append("1. Sélectionne toutes ces pièces ensemble et glisse-les dans le slicer (ou Importer).\r\n");
            sb.Append("2. Quand il propose de les charger comme un seul objet en plusieurs pièces, réponds Oui : elles restent bien placées.\r\n");
            sb.Append("3. Dans la liste des objets, donne à chaque pièce son filament (numéro ci-dessus).\r\n");
            sb.Append("\r\nLe 3MF peint (« Enregistrer en couleurs… » > 3MF) reste plus simple : il s'ouvre directement avec ses couleurs.\r\n");
            return sb.ToString();
        }

        static string Safe(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '-');
            return s.Length > 120 ? s.Substring(0, 120) : s;
        }
    }
}
