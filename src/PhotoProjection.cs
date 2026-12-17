// Calque photo : le modèle est aligné à la main sur une photo (vue 3D), puis chaque triangle visible prend la couleur
// de la photo à sa place. Les couleurs sont regroupées en quelques teintes (les ombres de la photo ne créent pas de
// teinte en plus), les faces cachées prolongent les faces vues, et les limites se calent sur les reliefs du modèle.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mesh3D
{
    /// <summary>Vue au moment du calque : caméra, taille de la vue, photo et sa place dans la vue.</summary>
    public sealed class PhotoView
    {
        public double PosX, PosY, PosZ;          // position de la caméra
        public double LookX, LookY, LookZ;       // direction du regard (unitaire)
        public double UpX, UpY, UpZ;             // haut de la caméra
        public double FovDeg;                    // champ horizontal (degrés), comme la caméra WPF
        public int ViewW, ViewH;                 // taille de la vue (pixels)
        public int[] Photo; public int PhotoW, PhotoH;   // pixels ARGB de la photo
        public double PhotoScale, PhotoX, PhotoY;        // point de la vue = point de la photo × échelle + décalage
    }

    public sealed class PhotoResult
    {
        public byte[] Labels;
        public List<int> Palette = new List<int>();
        public int SeenTriangles;                // triangles vus sur la photo
        public double SeenArea;                  // part de la surface du modèle vue sur la photo (0..1)
        public double OutsidePhoto;              // part du modèle à l'écran qui tombe hors de la photo (0..1)
        public int Reliefs, ReliefsRecolored;    // petits reliefs fermés trouvés, et ceux passés d'une seule couleur
    }

    public static class PhotoProjection
    {
        /// <summary>Test : montre les petits reliefs fermés trouvés (une couleur par relief) au lieu du calque.</summary>
        public static bool DebugReliefs = Environment.GetEnvironmentVariable("MRDUSS_RELIEFS") == "1";
        const double LightWeight = 0.5;          // la clarté compte moitié moins : une ombre ne fait pas une autre couleur

        /// <param name="colors">nombre de couleurs voulu (2 à 12), ou 0 = automatique</param>
        /// <param name="snap">caler les limites de couleur sur les reliefs (creux) du modèle</param>
        public static PhotoResult Project(Segmentation seg, PhotoView v, int colors, bool snap)
        {
            var m = seg.Model; int n = m.TriangleCount; var V = m.V;
            if (n == 0) throw new InvalidOperationException("modèle vide");

            // ---- 1. image des triangles vus (tampon de profondeur), jusqu'à 2 fois la taille de la vue
            double ss = Math.Max(1.0, Math.Min(2.0, Math.Sqrt(3.0e6 / Math.Max(1.0, (double)v.ViewW * v.ViewH))));
            int W = Math.Max(16, (int)(v.ViewW * ss)), H = Math.Max(16, (int)(v.ViewH * ss));
            double f = (W / 2.0) / Math.Tan(v.FovDeg * Math.PI / 360);
            double lx = v.LookX, ly = v.LookY, lz = v.LookZ; Norm(ref lx, ref ly, ref lz);
            double rx = ly * v.UpZ - lz * v.UpY, ry = lz * v.UpX - lx * v.UpZ, rz = lx * v.UpY - ly * v.UpX; Norm(ref rx, ref ry, ref rz);
            double ux = ry * lz - rz * ly, uy = rz * lx - rx * lz, uz = rx * ly - ry * lx; Norm(ref ux, ref uy, ref uz);
            var id = new int[W * H]; var depth = new float[W * H];
            for (int i = 0; i < id.Length; i++) id[i] = -1;
            var sx = new double[3]; var sy = new double[3]; var iz = new double[3];
            for (int t = 0; t < n; t++)
            {
                int o = t * 9; bool ok = true;
                for (int k = 0; k < 3; k++)
                {
                    double dx = V[o + k * 3] - v.PosX, dy = V[o + k * 3 + 1] - v.PosY, dz = V[o + k * 3 + 2] - v.PosZ;
                    double zc = dx * lx + dy * ly + dz * lz;
                    if (zc <= 1e-6) { ok = false; break; }
                    sx[k] = W / 2.0 + f * (dx * rx + dy * ry + dz * rz) / zc;
                    sy[k] = H / 2.0 - f * (dx * ux + dy * uy + dz * uz) / zc;
                    iz[k] = 1.0 / zc;
                }
                if (!ok) continue;
                double area = (sx[1] - sx[0]) * (sy[2] - sy[0]) - (sx[2] - sx[0]) * (sy[1] - sy[0]);
                if (Math.Abs(area) < 1e-12) continue;
                int x0 = Math.Max(0, (int)Math.Floor(Math.Min(sx[0], Math.Min(sx[1], sx[2])))), x1 = Math.Min(W - 1, (int)Math.Ceiling(Math.Max(sx[0], Math.Max(sx[1], sx[2]))));
                int y0 = Math.Max(0, (int)Math.Floor(Math.Min(sy[0], Math.Min(sy[1], sy[2])))), y1 = Math.Min(H - 1, (int)Math.Ceiling(Math.Max(sy[0], Math.Max(sy[1], sy[2]))));
                if (x0 > x1 || y0 > y1) continue;
                double inv = 1.0 / area;
                for (int y = y0; y <= y1; y++)
                {
                    double py = y + 0.5;
                    for (int x = x0; x <= x1; x++)
                    {
                        double px = x + 0.5;
                        double w0 = ((sx[1] - px) * (sy[2] - py) - (sx[2] - px) * (sy[1] - py)) * inv;
                        double w1 = ((sx[2] - px) * (sy[0] - py) - (sx[0] - px) * (sy[2] - py)) * inv;
                        double w2 = 1 - w0 - w1;
                        if (w0 < 0 || w1 < 0 || w2 < 0) continue;
                        float z = (float)(w0 * iz[0] + w1 * iz[1] + w2 * iz[2]);   // 1/profondeur : plus grand = plus près
                        int p = y * W + x;
                        if (z > depth[p]) { depth[p] = z; id[p] = t; }
                    }
                }
            }

            // ---- 2. couleur de la photo sous chaque triangle vu (sans le bord de la silhouette, souvent sur le fond)
            var sr = new double[n]; var sg = new double[n]; var sb = new double[n]; var cnt = new int[n];
            int onModel = 0, outside = 0;
            for (int y = 1; y < H - 1; y++)
                for (int x = 1; x < W - 1; x++)
                {
                    int p = y * W + x, t = id[p];
                    if (t < 0) continue;
                    onModel++;
                    if (id[p - 1] < 0 || id[p + 1] < 0 || id[p - W] < 0 || id[p + W] < 0) continue;
                    double qx = ((x + 0.5) / ss - v.PhotoX) / v.PhotoScale, qy = ((y + 0.5) / ss - v.PhotoY) / v.PhotoScale;
                    int ix = (int)qx, iy = (int)qy;
                    if (qx < 0 || qy < 0 || ix >= v.PhotoW || iy >= v.PhotoH) { outside++; continue; }
                    int c = v.Photo[iy * v.PhotoW + ix];
                    if (((c >> 24) & 255) < 128) continue;                       // photo détourée : fond transparent
                    sr[t] += (c >> 16) & 255; sg[t] += (c >> 8) & 255; sb[t] += c & 255; cnt[t]++;
                }
            var seen = new List<int>();
            for (int t = 0; t < n; t++) if (cnt[t] > 0) seen.Add(t);
            if (seen.Count < 20) throw new InvalidOperationException("le modèle ne recouvre pas la photo : aligne-le d'abord dessus (tourner, déplacer, zoomer)");
            var res = new PhotoResult { SeenTriangles = seen.Count, OutsidePhoto = onModel > 0 ? outside / (double)onModel : 0 };
            double seenArea = 0; foreach (int t in seen) seenArea += seg.Area[t];
            res.SeenArea = seenArea / Math.Max(1e-12, seg.TotalArea);

            // ---- 3. regroupement des couleurs (k-moyennes en Lab, clarté atténuée)
            var lab = new double[seen.Count][]; var wt = new double[seen.Count];
            for (int i = 0; i < seen.Count; i++)
            {
                int t = seen[i];
                int rgb = ((int)(sr[t] / cnt[t]) << 16) | ((int)(sg[t] / cnt[t]) << 8) | (int)(sb[t] / cnt[t]);
                lab[i] = Lab(rgb); wt[i] = cnt[t];
            }
            int kWanted = colors > 0 ? Math.Max(2, Math.Min(12, colors)) : 8;
            var cen = KMeans(lab, wt, kWanted);
            var assign = Assign(lab, cen);
            if (colors <= 0)
            {
                // automatique : on fusionne les teintes trop proches, puis on oublie les teintes infimes (bruit, reflets)
                while (cen.Count > 1)
                {
                    int a = -1, b = -1; double best = double.MaxValue;
                    for (int i = 0; i < cen.Count; i++) for (int j = i + 1; j < cen.Count; j++) { double d = Dist(cen[i], cen[j]); if (d < best) { best = d; a = i; b = j; } }
                    if (best >= 16) break;
                    double wa = 0, wb = 0;
                    for (int i = 0; i < assign.Length; i++) { if (assign[i] == a) wa += wt[i]; else if (assign[i] == b) wb += wt[i]; }
                    for (int c = 0; c < 3; c++) cen[a][c] = (cen[a][c] * wa + cen[b][c] * wb) / Math.Max(1e-9, wa + wb);
                    cen.RemoveAt(b);
                    assign = Assign(lab, cen);
                }
            }
            double total = wt.Sum();
            var weight = new double[cen.Count];
            for (int i = 0; i < assign.Length; i++) weight[assign[i]] += wt[i];
            var keep = Enumerable.Range(0, cen.Count).Where(c => weight[c] >= total * 0.003).ToList();
            if (keep.Count == 0) keep.Add(Array.IndexOf(weight, weight.Max()));
            cen = keep.Select(c => cen[c]).ToList();
            assign = Assign(lab, cen);
            // couleur de chaque teinte : pour une teinte claire, sa moitié la plus claire (les ombres de la photo l'assombrissent) ;
            // pour une teinte sombre, sa moitié la plus sombre (les reflets l'éclaircissent : un noir resterait gris)
            var order = new List<int>(); var rgbOf = new int[cen.Count]; weight = new double[cen.Count];
            for (int c = 0; c < cen.Count; c++)
            {
                double sw = 0, sl = 0;
                for (int i = 0; i < assign.Length; i++) if (assign[i] == c) { sw += wt[i]; sl += lab[i][0] * wt[i]; }
                weight[c] = sw;
                double meanL = sw > 0 ? sl / sw : 50;
                bool dark = meanL < 45;
                double w2 = 0, L = 0, A = 0, B = 0;
                for (int i = 0; i < assign.Length; i++)
                    if (assign[i] == c && (dark ? lab[i][0] <= meanL : lab[i][0] >= meanL)) { w2 += wt[i]; L += lab[i][0] * wt[i]; A += lab[i][1] * wt[i]; B += lab[i][2] * wt[i]; }
                rgbOf[c] = w2 > 0 ? ColorAdvisor.LabToRgb(new[] { L / w2, A / w2, B / w2 }) : ColorAdvisor.LabToRgb(cen[c]);
                order.Add(c);
            }
            order = order.OrderByDescending(c => weight[c]).ToList();
            var rank = new int[cen.Count];
            for (int r = 0; r < order.Count; r++) { rank[order[r]] = r; res.Palette.Add(rgbOf[order[r]]); }

            // ---- 4. étiquettes : faces vues, lissage, puis faces cachées par propagation sur la surface
            const byte None = 255;
            var lbl = new byte[n];
            for (int t = 0; t < n; t++) lbl[t] = None;
            for (int i = 0; i < seen.Count; i++) lbl[seen[i]] = (byte)rank[assign[i]];
            var adj = seg.Adj;
            if (adj != null)
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    var next = (byte[])lbl.Clone();
                    foreach (int t in seen)
                    {
                        int a = adj[t * 3], b = adj[t * 3 + 1], c = adj[t * 3 + 2];
                        byte la = a >= 0 ? lbl[a] : None, lb = b >= 0 ? lbl[b] : None, lc = c >= 0 ? lbl[c] : None;
                        byte maj = la != None && (la == lb || la == lc) ? la : lb != None && lb == lc ? lb : None;
                        if (maj != None && maj != lbl[t]) next[t] = maj;
                    }
                    lbl = next;
                }
                var queue = new Queue<int>();
                for (int t = 0; t < n; t++) if (lbl[t] != None) queue.Enqueue(t);
                while (queue.Count > 0)
                {
                    int t = queue.Dequeue();
                    for (int e = 0; e < 3; e++)
                    {
                        int u = adj[t * 3 + e];
                        if (u >= 0 && lbl[u] == None) { lbl[u] = lbl[t]; queue.Enqueue(u); }
                    }
                }
            }
            // pièces jamais vues (ou modèle sans voisinage) : couleur majoritaire de leur zone, sinon la teinte principale
            if (lbl.Any(x => x == None))
            {
                var votes = new Dictionary<int, double[]>();
                for (int t = 0; t < n; t++)
                {
                    if (lbl[t] == None) continue;
                    double[] vv; int z = seg.TriPatch[t];
                    if (!votes.TryGetValue(z, out vv)) { vv = new double[res.Palette.Count]; votes[z] = vv; }
                    vv[lbl[t]] += seg.Area[t];
                }
                for (int t = 0; t < n; t++)
                {
                    if (lbl[t] != None) continue;
                    double[] vv;
                    lbl[t] = votes.TryGetValue(seg.TriPatch[t], out vv) ? (byte)Array.IndexOf(vv, vv.Max()) : (byte)0;
                }
            }
            // ---- 5. nettoyage et calage des limites sur les reliefs (on garde les petits détails : yeux, truffe…)
            lbl = seg.RemoveSmallIslands(lbl, 0.0002);
            if (snap && adj != null)
            {
                int[] fixedPick;
                lbl = WholeReliefs(seg, lbl, cnt, res, out fixedPick);
                if (DebugReliefs) { res.Palette = new List<int> { 0xDDDDDD, 0xE53935, 0x1E88E5, 0x43A047, 0xFDD835, 0x8E24AA, 0xFB8C00, 0x00ACC1 }; res.Labels = lbl; return res; }
                lbl = seg.RefineLabels(lbl, 0.0002);
                // le recalage ne doit pas redéborder dans un relief déjà décidé
                for (int t = 0; t < n; t++) if (fixedPick[t] >= 0) lbl[t] = (byte)fixedPick[t];
            }
            res.Labels = lbl;
            return res;
        }

        /// <summary>
        /// Petits reliefs fermés par un pli creux (œil, sourcil, bouton…) : une seule couleur pour tout le relief.
        /// Si une couleur différente de son entourage en couvre au moins 25 %, c'est un détail de cette couleur
        /// (photo un peu décalée) : tout le relief la prend ; sinon il prend la couleur de son entourage.
        /// </summary>
        static byte[] WholeReliefs(Segmentation seg, byte[] lbl, int[] seenCount, PhotoResult res, out int[] fixedPick)
        {
            int n = seg.TriangleCount; var adj = seg.Adj; var Nor = seg.Nor; var Cen = seg.Cen;
            var outLbl = (byte[])lbl.Clone();
            fixedPick = new int[n]; for (int t = 0; t < n; t++) fixedPick[t] = -1;
            Func<int, int, bool> fold = (a, b) =>
            {
                float dot = Nor[a * 3] * Nor[b * 3] + Nor[a * 3 + 1] * Nor[b * 3 + 1] + Nor[a * 3 + 2] * Nor[b * 3 + 2];
                if (dot > 0.97f) return false;                                        // moins de ~14° : surface lisse
                float vx = Cen[b * 3] - Cen[a * 3], vy = Cen[b * 3 + 1] - Cen[a * 3 + 1], vz = Cen[b * 3 + 2] - Cen[a * 3 + 2];
                return vx * Nor[a * 3] + vy * Nor[a * 3 + 1] + vz * Nor[a * 3 + 2] > 1e-9f;   // pli creux
            };
            var region = new int[n]; for (int t = 0; t < n; t++) region[t] = -1;
            double maxArea = seg.TotalArea * 0.015;
            var stack = new Stack<int>(); var members = new List<int>();
            int rc = 0;
            for (int t0 = 0; t0 < n; t0++)
            {
                if (region[t0] >= 0) continue;
                members.Clear(); double area = 0, seenArea = 0;
                region[t0] = rc; stack.Push(t0);
                while (stack.Count > 0)
                {
                    int t = stack.Pop(); members.Add(t); area += seg.Area[t]; if (seenCount[t] > 0) seenArea += seg.Area[t];
                    for (int e = 0; e < 3; e++)
                    {
                        int u = adj[t * 3 + e];
                        if (u >= 0 && region[u] < 0 && !fold(t, u)) { region[u] = rc; stack.Push(u); }
                    }
                }
                rc++;
                if (DebugReliefs) { byte dl = (byte)(area > maxArea ? 0 : 1 + rc % 7); foreach (int t in members) outLbl[t] = dl; continue; }
                if (area > maxArea || members.Count < 3) continue;
                res.Reliefs++;
                if (seenArea < area * 0.5) continue;
                // couleurs dans le relief et autour
                var inside = new Dictionary<byte, double>(); var around = new Dictionary<byte, double>();
                foreach (int t in members)
                {
                    double v; inside.TryGetValue(lbl[t], out v); inside[lbl[t]] = v + seg.Area[t];
                    for (int e = 0; e < 3; e++)
                    {
                        int u = adj[t * 3 + e];
                        if (u >= 0 && region[u] != region[t]) { double w; around.TryGetValue(lbl[u], out w); around[lbl[u]] = w + seg.Area[u]; }
                    }
                }
                if (around.Count == 0) continue;
                byte sur = around.OrderByDescending(p => p.Value).First().Key;
                byte pick = sur; bool changed = false;
                var other = inside.Where(p => p.Key != sur).OrderByDescending(p => p.Value).FirstOrDefault();
                if (other.Value >= area * 0.25) pick = other.Key;
                foreach (int t in members) { if (outLbl[t] != pick) changed = true; outLbl[t] = pick; fixedPick[t] = pick; }
                if (changed) res.ReliefsRecolored++;
            }
            return outLbl;
        }

        static void Norm(ref double x, ref double y, ref double z)
        {
            double l = Math.Sqrt(x * x + y * y + z * z); if (l < 1e-12) return;
            x /= l; y /= l; z /= l;
        }

        static readonly double[] Lin = Enumerable.Range(0, 256).Select(c => { double v = c / 255.0; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }).ToArray();

        static double[] Lab(int rgb)
        {
            double r = Lin[(rgb >> 16) & 255], g = Lin[(rgb >> 8) & 255], b = Lin[rgb & 255];
            double x = (0.4124 * r + 0.3576 * g + 0.1805 * b) / 0.95047, y = 0.2126 * r + 0.7152 * g + 0.0722 * b, z = (0.0193 * r + 0.1192 * g + 0.9505 * b) / 1.08883;
            Func<double, double> f = q => q > 0.008856 ? Math.Pow(q, 1.0 / 3) : 7.787 * q + 16.0 / 116;
            double fx = f(x), fy = f(y), fz = f(z);
            return new[] { 116 * fy - 16, 500 * (fx - fy), 200 * (fy - fz) };
        }

        static double Dist(double[] a, double[] b)
        {
            double dl = (a[0] - b[0]) * LightWeight;
            return Math.Sqrt(dl * dl + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2]));
        }

        static int[] Assign(double[][] pts, List<double[]> cen)
        {
            var a = new int[pts.Length];
            for (int i = 0; i < pts.Length; i++)
            {
                double best = double.MaxValue;
                for (int c = 0; c < cen.Count; c++) { double d = Dist(pts[i], cen[c]); if (d < best) { best = d; a[i] = c; } }
            }
            return a;
        }

        /// <summary>k-moyennes pondérées, départ « k-means++ » déterministe.</summary>
        static List<double[]> KMeans(double[][] pts, double[] wt, int k)
        {
            var rnd = new Random(7);
            var cen = new List<double[]>();
            int first = Array.IndexOf(wt, wt.Max());
            cen.Add((double[])pts[first].Clone());
            var d2 = new double[pts.Length];
            while (cen.Count < k)
            {
                double sum = 0;
                for (int i = 0; i < pts.Length; i++)
                {
                    double best = double.MaxValue;
                    foreach (var c in cen) { double d = Dist(pts[i], c); if (d < best) best = d; }
                    d2[i] = best * best * wt[i]; sum += d2[i];
                }
                if (sum <= 1e-9) break;                                    // moins de couleurs que demandé
                double r = rnd.NextDouble() * sum; int pick = pts.Length - 1;
                for (int i = 0; i < pts.Length; i++) { r -= d2[i]; if (r <= 0) { pick = i; break; } }
                cen.Add((double[])pts[pick].Clone());
            }
            for (int it = 0; it < 15; it++)
            {
                var a = Assign(pts, cen);
                var acc = new double[cen.Count, 4];
                for (int i = 0; i < pts.Length; i++) { int c = a[i]; acc[c, 0] += pts[i][0] * wt[i]; acc[c, 1] += pts[i][1] * wt[i]; acc[c, 2] += pts[i][2] * wt[i]; acc[c, 3] += wt[i]; }
                for (int c = 0; c < cen.Count; c++) if (acc[c, 3] > 0) cen[c] = new[] { acc[c, 0] / acc[c, 3], acc[c, 1] / acc[c, 3], acc[c, 2] / acc[c, 3] };
            }
            return cen;
        }
    }
}
