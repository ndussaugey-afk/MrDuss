// Découpe d'un modèle (STL, 3MF) en morceaux par des plans verticaux (coupes droites tracées sur la vue de dessus),
// avec mise à l'échelle. Chaque coupe est refermée par une face plane (trous compris) : les morceaux restent fermés,
// prêts à trancher.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mesh3D
{
    public static class MeshCut
    {
        /// <summary>Soupe de triangles : 9 nombres par triangle, une couleur RGB par triangle.</summary>
        public sealed class Soup
        {
            public List<double> V = new List<double>();
            public List<int> C = new List<int>();
            public int Count { get { return C.Count; } }
            public void Add(double[] a, double[] b, double[] c, int col)
            {
                // triangle écrasé (deux sommets confondus) laissé de côté ; les triangles très fins sont gardés (pas de trou)
                var ka = Key(a); var kb = Key(b); var kc = Key(c);
                if (ka.Equals(kb) || kb.Equals(kc) || ka.Equals(kc)) return;
                V.Add(a[0]); V.Add(a[1]); V.Add(a[2]); V.Add(b[0]); V.Add(b[1]); V.Add(b[2]); V.Add(c[0]); V.Add(c[1]); V.Add(c[2]);
                C.Add(col);
            }
        }

        sealed class Seg { public double[] A, B; public Tuple<long, long, long> KA, KB; public int Col; }

        static Tuple<long, long, long> Key(double[] p) { return Tuple.Create((long)Math.Round(p[0] * 1e4), (long)Math.Round(p[1] * 1e4), (long)Math.Round(p[2] * 1e4)); }

        /// <summary>
        /// Coupe par une suite de plans verticaux (nx, ny, d) : côté = nx·x + ny·y − d. Renvoie les morceaux non vides.
        /// open : nombre de contours de coupe qui ne se referment pas (modèle pas étanche à cet endroit).
        /// </summary>
        public static List<Soup> Cut(Soup src, IList<double[]> planes, out int open) { return Cut(src, planes, out open, null); }

        /// <summary>Tenons (partie positive) et trous (partie négative) posés sur les faces de coupe, pour emboîter les morceaux.</summary>
        public sealed class Joints
        {
            public bool On;
            public double Diam;          // diamètre du tenon (mm) ; 0 = automatique
            public double Gap = 0.3;     // jeu sur le diamètre (mm)
            public int Made, Skipped;    // tenons posés ; coupes trop fines pour en poser
        }

        /// <summary>Même découpe, avec tenons et trous d'assemblage si joints.On.</summary>
        public static List<Soup> Cut(Soup src, IList<double[]> planes, out int open, Joints joints)
        {
            open = 0;
            var pieces = new List<Soup> { src };
            foreach (var pl in planes)
            {
                var next = new List<Soup>();
                foreach (var s in pieces)
                {
                    Soup neg, pos; int o;
                    Split(s, pl, out neg, out pos, out o, joints, planes);
                    open += o;
                    if (neg.Count > 0) next.Add(neg);
                    if (pos.Count > 0) next.Add(pos);
                }
                pieces = next;
            }
            return pieces;
        }

        static double[] Inter(double[] p, double[] q, double dp, double dq)
        {
            // toujours calculé dans le même sens (ordre des sommets) : les deux triangles d'une arête donnent le même point
            bool swap = p[0] > q[0] || (p[0] == q[0] && (p[1] > q[1] || (p[1] == q[1] && p[2] > q[2])));
            if (swap) { var t = p; p = q; q = t; var e = dp; dp = dq; dq = e; }
            double k = dp / (dp - dq);
            return new[] { p[0] + k * (q[0] - p[0]), p[1] + k * (q[1] - p[1]), p[2] + k * (q[2] - p[2]) };
        }

        static void Split(Soup s, double[] pl, out Soup neg, out Soup pos, out int open, Joints joints, IList<double[]> all)
        {
            double nx = pl[0], ny = pl[1], d = pl[2];
            neg = new Soup(); pos = new Soup();
            var capNeg = new List<Seg>(); var capPos = new List<Seg>();
            var V = s.V;
            for (int t = 0; t < s.Count; t++)
            {
                int o = t * 9;
                var p = new[] { new[] { V[o], V[o + 1], V[o + 2] }, new[] { V[o + 3], V[o + 4], V[o + 5] }, new[] { V[o + 6], V[o + 7], V[o + 8] } };
                var dist = new double[3]; var up = new bool[3]; int nup = 0;
                for (int k = 0; k < 3; k++) { dist[k] = nx * p[k][0] + ny * p[k][1] - d; up[k] = dist[k] >= 0; if (up[k]) nup++; }
                int col = s.C[t];
                if (nup == 3) { pos.Add(p[0], p[1], p[2], col); continue; }
                if (nup == 0) { neg.Add(p[0], p[1], p[2], col); continue; }
                int a = 0;
                for (int k = 0; k < 3; k++) if (up[k] == (nup == 1)) a = k;   // le sommet seul de son côté
                int b = (a + 1) % 3, c = (a + 2) % 3;
                var P = Inter(p[a], p[b], dist[a], dist[b]);
                var Q = Inter(p[a], p[c], dist[a], dist[c]);
                Soup sa = up[a] ? pos : neg, so = up[a] ? neg : pos;
                sa.Add(p[a], P, Q, col);
                so.Add(P, p[b], p[c], col);
                so.Add(P, p[c], Q, col);
                var kP = Key(P); var kQ = Key(Q);
                if (kP.Equals(kQ)) continue;
                // bord de la face de coupe : en sens inverse du bord du morceau
                var la = new Seg { A = Q, B = P, KA = kQ, KB = kP, Col = col };
                var lo = new Seg { A = P, B = Q, KA = kP, KB = kQ, Col = col };
                (up[a] ? capPos : capNeg).Add(la);
                (up[a] ? capNeg : capPos).Add(lo);
            }
            int o1, o2;
            var loopsNeg = Loops(capNeg, out o1); var loopsPos = Loops(capPos, out o2);
            List<double[]> pins = null; bool pegPos = false;
            if (joints != null && joints.On && neg.Count > 0 && pos.Count > 0 && loopsNeg.Count > 0)
            {
                pins = Places(loopsNeg, nx, ny, d, joints, all, pl);
                if (pins.Count == 0) joints.Skipped++; else joints.Made += pins.Count;
                var p0 = loopsNeg[0][0].A;
                pegPos = Vol(pos, p0) < Vol(neg, p0);   // le tenon va sur le plus petit morceau (le bras), le trou dans le plus gros (le tronc)
            }
            int h1 = 0, h2 = 0;
            if (neg.Count > 0) Cap(loopsNeg, neg, nx, ny, true, pins, !pegPos, joints, out h1);    // face de coupe du côté négatif : tournée vers +n
            if (pos.Count > 0) Cap(loopsPos, pos, nx, ny, false, pins, pegPos, joints, out h2);
            open = o1 + o2 + h1 + h2;
        }

        /// <summary>Contours de la coupe : segments chaînés en boucles fermées (open : bouts qui ne se referment pas).</summary>
        static List<List<Seg>> Loops(List<Seg> segs, out int open)
        {
            open = 0;
            var byStart = new Dictionary<Tuple<long, long, long>, int>();
            for (int i = 0; i < segs.Count; i++) if (!byStart.ContainsKey(segs[i].KA)) byStart[segs[i].KA] = i;
            var used = new bool[segs.Count];
            var loops = new List<List<Seg>>();
            for (int s0 = 0; s0 < segs.Count; s0++)
            {
                if (used[s0]) continue;
                var loop = new List<Seg>(); int s = s0; bool closed = false;
                while (true)
                {
                    used[s] = true; loop.Add(segs[s]);
                    int nxt;
                    if (!byStart.TryGetValue(segs[s].KB, out nxt)) break;
                    if (nxt == s0) { closed = true; break; }
                    if (used[nxt]) break;
                    s = nxt;
                }
                if (closed && loop.Count >= 3) loops.Add(loop); else open++;
            }
            return loops;
        }

        /// <summary>
        /// Referme la coupe : contours, trous raccordés à leur contour, puis découpés en triangles (oreilles).
        /// pins : tenons à poser (x, y, z, rayon, longueur, couleur) ; peg : ce côté reçoit le tenon (sinon le trou).
        /// </summary>
        static void Cap(List<List<Seg>> loops, Soup target, double nx, double ny, bool facePlus, List<double[]> pins, bool peg, Joints j, out int open)
        {
            open = 0;
            if (loops.Count == 0) return;
            // repère du plan : u le long de la coupe, v = hauteur ; sens choisi pour que la face regarde vers l'extérieur
            double ex = -ny, ey = nx, sg = facePlus ? 1 : -1;
            var polys = new List<List<double[]>>();   // points 3D + (u, v) en [3], [4] + couleur en [5]
            foreach (var l in loops)
                polys.Add(l.Select(q => new[] { q.A[0], q.A[1], q.A[2], sg * (q.A[0] * ex + q.A[1] * ey), q.A[2], q.Col }).ToList());
            var outers = new List<List<double[]>>(); var holes = new List<List<double[]>>();
            foreach (var pg in polys) { double ar = Area(pg); if (Math.Abs(ar) < 1e-12) continue; (ar > 0 ? outers : holes).Add(pg); }
            // tenon (tube qui sort de la face) ou trou (tube qui rentre dans le morceau) : un cercle percé dans la face, puis le tube et son fond
            if (pins != null)
                foreach (var pin in pins)
                {
                    double rr = peg ? pin[3] : pin[3] + j.Gap / 2, len = peg ? pin[4] : pin[4] + 0.6;
                    double dir = (facePlus == peg) ? 1 : -1;
                    double nl = Math.Sqrt(nx * nx + ny * ny), ux = ex / nl, uy = ey / nl, ax = dir * nx / nl, ay = dir * ny / nl;
                    const int N = 28;
                    var top = new double[N][]; var bot = new double[N][];
                    for (int k = 0; k < N; k++)
                    {
                        double t = 2 * Math.PI * k / N, cu = Math.Cos(t) * rr, cv = Math.Sin(t) * rr;
                        top[k] = new[] { pin[0] + cu * ux, pin[1] + cu * uy, pin[2] + cv };
                        bot[k] = new[] { top[k][0] + ax * len, top[k][1] + ay * len, top[k][2] };
                    }
                    int col = (int)pin[5];
                    var ring = top.Select(q => new[] { q[0], q[1], q[2], sg * (q[0] * ex + q[1] * ey), q[2], (double)col }).ToList();
                    if (Area(ring) > 0) ring.Reverse();
                    holes.Add(ring);
                    var c2 = new[] { pin[0] + ax * len, pin[1] + ay * len, pin[2] };
                    var endN = peg ? new[] { ax, ay, 0.0 } : new[] { -ax, -ay, 0.0 };
                    for (int k = 0; k < N; k++)
                    {
                        int k2 = (k + 1) % N;
                        double s = peg ? 1 : -1;   // tenon : paroi tournée vers l'extérieur ; trou : vers l'axe
                        var rad = new[] { s * ((top[k][0] + top[k2][0]) / 2 - pin[0]), s * ((top[k][1] + top[k2][1]) / 2 - pin[1]), s * ((top[k][2] + top[k2][2]) / 2 - pin[2]) };
                        AddO(target, top[k], top[k2], bot[k2], rad, col);
                        AddO(target, top[k], bot[k2], bot[k], rad, col);
                        AddO(target, c2, bot[k], bot[k2], endN, col);
                    }
                }
            // trous : raccordés au contour qui les contient (le plus petit), du plus à droite au plus à gauche
            foreach (var h in holes.OrderByDescending(h => h.Max(q => q[3])))
            {
                var hv = h.OrderByDescending(q => q[3]).First();
                List<double[]> host = null; double best = double.MaxValue;
                foreach (var ou in outers) { double ar = Area(ou); if (ar < best && Inside(ou, hv[3], hv[4])) { best = ar; host = ou; } }
                if (host == null) { open++; continue; }
                int hi = h.IndexOf(hv);
                int oi = -1;
                foreach (int k in Enumerable.Range(0, host.Count).OrderBy(k => Sq(host[k][3] - hv[3]) + Sq(host[k][4] - hv[4])))
                {
                    if (Visible(host, holes, hv, host[k])) { oi = k; break; }
                }
                if (oi < 0) oi = Enumerable.Range(0, host.Count).OrderBy(k => Sq(host[k][3] - hv[3]) + Sq(host[k][4] - hv[4])).First();
                var merged = new List<double[]>();
                for (int k = 0; k <= oi; k++) merged.Add(host[k]);
                for (int k = 0; k <= h.Count; k++) merged.Add(h[(hi + k) % h.Count]);
                for (int k = oi; k < host.Count; k++) merged.Add(host[k]);
                int pos = outers.IndexOf(host); outers[pos] = merged;
            }
            foreach (var ou in outers) Triangulate(ou, target);
        }

        /// <summary>
        /// Où poser les tenons sur une face de coupe : le point le plus loin des bords de chaque zone (et un second sur une grande face,
        /// pour que les morceaux ne tournent pas). Renvoie x, y, z, rayon, longueur, couleur ; rien si la zone est trop fine.
        /// </summary>
        static List<double[]> Places(List<List<Seg>> loops, double nx, double ny, double d, Joints j, IList<double[]> all, double[] self)
        {
            var res = new List<double[]>();
            double nl = Math.Sqrt(nx * nx + ny * ny), ex = -ny / nl, ey = nx / nl;
            var polys = loops.Select(l => l.Select(q => new[] { q.A[0], q.A[1], q.A[2], q.A[0] * ex + q.A[1] * ey, q.A[2], q.Col }).ToList()).ToList();
            var outers = polys.Where(p => Area(p) > 1e-9).ToList(); var holes = polys.Where(p => Area(p) < -1e-9).ToList();
            foreach (var ou in outers)
            {
                var hs = holes.Where(h => Inside(ou, h[0][3], h[0][4])).ToList();
                double margin = (j.Diam > 0 ? j.Diam / 2 : 5) + j.Gap + 1.5;
                double u0 = ou.Min(q => q[3]), u1 = ou.Max(q => q[3]), v0 = ou.Min(q => q[4]), v1 = ou.Max(q => q[4]);
                double step = Math.Max(u1 - u0, v1 - v0) / 36;
                if (step <= 0) continue;
                var cand = new List<double[]>();   // u, v, distance au bord
                for (double u = u0 + step / 2; u < u1; u += step)
                    for (double v = v0 + step / 2; v < v1; v += step)
                    {
                        if (!Inside(ou, u, v) || hs.Any(h => Inside(h, u, v))) continue;
                        double px = u * ex + d * nx / (nl * nl), py = u * ey + d * ny / (nl * nl);   // pas sur une autre coupe : le tenon serait coupé en deux
                        if (all != null && all.Any(q => q != self && Math.Abs(q[0] * px + q[1] * py - q[2]) / Math.Sqrt(q[0] * q[0] + q[1] * q[1]) < margin)) continue;
                        double dm = EdgeDist(ou, u, v); foreach (var h in hs) dm = Math.Min(dm, EdgeDist(h, u, v));
                        cand.Add(new[] { u, v, dm });
                    }
                if (cand.Count == 0) continue;
                var best = cand.OrderByDescending(c => c[2]).First();
                double r = j.Diam > 0 ? j.Diam / 2 : Math.Max(1.5, Math.Min(5, best[2] * 0.3));
                double need = r + j.Gap / 2 + 1.2;   // au moins 1,2 mm de matière autour du trou
                if (best[2] < need) continue;
                double len = Math.Max(4, Math.Min(12, 2 * r + 2));
                var picked = new List<double[]> { best };
                var second = cand.Where(c => c[2] >= need && Math.Sqrt(Sq(c[0] - best[0]) + Sq(c[1] - best[1])) >= 4 * r + 2).OrderByDescending(c => c[2]).FirstOrDefault();
                if (second != null) picked.Add(second);
                foreach (var c in picked)
                    res.Add(new[] { c[0] * ex + d * nx / (nl * nl), c[0] * ey + d * ny / (nl * nl), c[1], r, len, ou[0][5] });
            }
            return res;
        }

        static double EdgeDist(List<double[]> p, double u, double v)
        {
            double best = double.MaxValue;
            for (int i = 0, k = p.Count - 1; i < p.Count; k = i++)
            {
                double ax = p[k][3], ay = p[k][4], bx = p[i][3] - ax, by = p[i][4] - ay, l2 = bx * bx + by * by;
                double t = l2 > 0 ? Math.Max(0, Math.Min(1, ((u - ax) * bx + (v - ay) * by) / l2)) : 0;
                best = Math.Min(best, Sq(u - ax - t * bx) + Sq(v - ay - t * by));
            }
            return Math.Sqrt(best);
        }

        /// <summary>Volume d'un morceau ouvert seulement dans le plan de coupe (p0 sur ce plan).</summary>
        static double Vol(Soup s, double[] p0)
        {
            double vol = 0; var V = s.V;
            for (int t = 0; t < s.Count; t++)
            {
                int o = t * 9;
                double ax = V[o] - p0[0], ay = V[o + 1] - p0[1], az = V[o + 2] - p0[2], bx = V[o + 3] - p0[0], by = V[o + 4] - p0[1], bz = V[o + 5] - p0[2];
                double cx = V[o + 6] - p0[0], cy = V[o + 7] - p0[1], cz = V[o + 8] - p0[2];
                vol += ax * (by * cz - bz * cy) - ay * (bx * cz - bz * cx) + az * (bx * cy - by * cx);
            }
            return Math.Abs(vol) / 6;
        }

        /// <summary>Ajoute un triangle tourné du côté voulu.</summary>
        static void AddO(Soup t, double[] a, double[] b, double[] c, double[] want, int col)
        {
            double ux = b[0] - a[0], uy = b[1] - a[1], uz = b[2] - a[2], vx = c[0] - a[0], vy = c[1] - a[1], vz = c[2] - a[2];
            double n0 = uy * vz - uz * vy, n1 = uz * vx - ux * vz, n2 = ux * vy - uy * vx;
            if (n0 * want[0] + n1 * want[1] + n2 * want[2] < 0) t.Add(a, c, b, col); else t.Add(a, b, c, col);
        }

        static double Sq(double x) { return x * x; }
        [ThreadStatic] public static int Forced;

        static double Area(List<double[]> p)
        {
            double a = 0;
            for (int i = 0, j = p.Count - 1; i < p.Count; j = i++) a += (p[j][3] - p[i][3]) * (p[j][4] + p[i][4]);
            return a / 2;
        }

        static bool Inside(List<double[]> p, double x, double y)
        {
            bool c = false;
            for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
                if ((p[i][4] > y) != (p[j][4] > y) && x < (p[j][3] - p[i][3]) * (y - p[i][4]) / (p[j][4] - p[i][4]) + p[i][3]) c = !c;
            return c;
        }

        static bool Cross(double[] a, double[] b, double[] c, double[] d)
        {
            Func<double[], double[], double[], double> o = (p, q, r) => (q[3] - p[3]) * (r[4] - p[4]) - (q[4] - p[4]) * (r[3] - p[3]);
            double d1 = o(a, b, c), d2 = o(a, b, d), d3 = o(c, d, a), d4 = o(c, d, b);
            return ((d1 > 1e-12 && d2 < -1e-12) || (d1 < -1e-12 && d2 > 1e-12)) && ((d3 > 1e-12 && d4 < -1e-12) || (d3 < -1e-12 && d4 > 1e-12));
        }

        static bool Visible(List<double[]> host, List<List<double[]>> holes, double[] a, double[] b)
        {
            Func<List<double[]>, bool> hits = pg =>
            {
                for (int i = 0, j = pg.Count - 1; i < pg.Count; j = i++)
                {
                    if (pg[i] == a || pg[j] == a || pg[i] == b || pg[j] == b) continue;
                    if (Cross(a, b, pg[j], pg[i])) return true;
                }
                return false;
            };
            if (hits(host)) return false;
            foreach (var h in holes) if (hits(h)) return false;
            return true;
        }

        /// <summary>Découpage en oreilles d'un contour (sens direct dans le plan u, v).</summary>
        static void Triangulate(List<double[]> pg, Soup target)
        {
            int n = pg.Count;
            if (n < 3) return;
            var prev = new int[n]; var next = new int[n];
            for (int i = 0; i < n; i++) { prev[i] = (i + n - 1) % n; next[i] = (i + 1) % n; }
            int left = n, cur = 0, stall = 0;
            Func<int, int, int, double> cross = (a, b, c) => (pg[b][3] - pg[a][3]) * (pg[c][4] - pg[a][4]) - (pg[b][4] - pg[a][4]) * (pg[c][3] - pg[a][3]);
            Func<int, double[]> P3 = i => new[] { pg[i][0], pg[i][1], pg[i][2] };
            Func<double[], double[], bool> same = (p, q) => Math.Abs(p[3] - q[3]) < 1e-9 && Math.Abs(p[4] - q[4]) < 1e-9;
            while (left > 3)
            {
                int a = prev[cur], b = cur, c = next[cur];
                bool ear = cross(a, b, c) > 1e-12;
                if (ear)
                {
                    double minU = Math.Min(pg[a][3], Math.Min(pg[b][3], pg[c][3])), maxU = Math.Max(pg[a][3], Math.Max(pg[b][3], pg[c][3]));
                    double minV = Math.Min(pg[a][4], Math.Min(pg[b][4], pg[c][4])), maxV = Math.Max(pg[a][4], Math.Max(pg[b][4], pg[c][4]));
                    for (int k = next[c]; k != a; k = next[k])
                    {
                        var q = pg[k];
                        if (q[3] < minU || q[3] > maxU || q[4] < minV || q[4] > maxV) continue;
                        if (same(q, pg[a]) || same(q, pg[b]) || same(q, pg[c])) continue;
                        // dedans ou sur le bord du triangle : pas une oreille
                        if (cross(a, b, k) >= -1e-12 && cross(b, c, k) >= -1e-12 && (pg[a][3] - pg[c][3]) * (q[4] - pg[c][4]) - (pg[a][4] - pg[c][4]) * (q[3] - pg[c][3]) >= -1e-12) { ear = false; break; }
                    }
                }
                if (ear || stall > left)
                {
                    if (!ear) Forced++;
                    if (cross(a, b, c) > 1e-12 || !ear) { if (cross(a, b, c) > 0) target.Add(P3(a), P3(b), P3(c), (int)pg[a][5]); }
                    next[a] = c; prev[c] = a; left--; cur = c; stall = 0;
                }
                else { cur = next[cur]; stall++; }
            }
            int x = cur, y = next[x], z = next[y];
            if (cross(x, y, z) > 0) target.Add(P3(x), P3(y), P3(z), (int)pg[x][5]);
        }

        /// <summary>Soupe → maillage indexé (sommets soudés) pour l'écriture en 3MF.</summary>
        public static PlateMesh ToMesh(Soup s, double offX, double offY)
        {
            var map = new Dictionary<Tuple<long, long, long>, int>();
            var P = new List<float>(); var T = new List<int>(s.Count * 3); var col = new List<int>(s.Count);
            var tv = new int[3];
            for (int t = 0; t < s.Count; t++)
            {
                for (int k = 0; k < 3; k++)
                {
                    var p = new[] { s.V[t * 9 + k * 3] + offX, s.V[t * 9 + k * 3 + 1] + offY, s.V[t * 9 + k * 3 + 2] };
                    var key = Key(new[] { s.V[t * 9 + k * 3], s.V[t * 9 + k * 3 + 1], s.V[t * 9 + k * 3 + 2] });
                    int v;
                    if (!map.TryGetValue(key, out v)) { v = P.Count / 3; map[key] = v; P.Add((float)p[0]); P.Add((float)p[1]); P.Add((float)p[2]); }
                    tv[k] = v;
                }
                if (tv[0] == tv[1] || tv[1] == tv[2] || tv[0] == tv[2]) continue;
                T.Add(tv[0]); T.Add(tv[1]); T.Add(tv[2]); col.Add(s.C[t]);
            }
            return new PlateMesh { P = P.ToArray(), T = T.ToArray(), Col = col.ToArray(), Layer = 0 };
        }

        /// <summary>Arêtes qui ne sont pas partagées par exactement 2 triangles (0 = morceau bien fermé).</summary>
        public static int OpenEdges(PlateMesh m)
        {
            var cnt = new Dictionary<long, int>();
            for (int t = 0; t < m.T.Length / 3; t++)
                for (int k = 0; k < 3; k++)
                {
                    long a = m.T[t * 3 + k], b = m.T[t * 3 + (k + 1) % 3];
                    long key = Math.Min(a, b) * 100000000L + Math.Max(a, b);
                    int c; cnt.TryGetValue(key, out c); cnt[key] = c + 1;
                }
            return cnt.Values.Count(v => v != 2);
        }
    }
}
