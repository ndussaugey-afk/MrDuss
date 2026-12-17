// Découpage « virtuel » d'un modèle en zones de couleur, sans jamais couper le maillage :
//   1. soudure des sommets et voisinage des triangles (arêtes partagées) ;
//   2. sur-segmentation en ~30 zones compactes (k-moyennes position + normale, puis connexité) ;
//   3. une fois chaque zone colorée, recalage des frontières de couleur sur les arêtes creuses
//      (plis du modèle : col, ceinture, base du tronc...) par une propagation de type Dijkstra.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Mesh3D
{
    public sealed class Segmentation
    {
        public MeshModel Model;
        public int TriangleCount;
        public float[] Cen;          // centre de chaque triangle (3 par triangle)
        public float[] Nor;          // normale unitaire (3 par triangle)
        public float[] Area;         // aire (mm²)
        public double TotalArea, Diag;
        public float MinX, MinY, MinZ, MaxX, MaxY, MaxZ;

        public int[] VertexId;       // sommet soudé de chaque coin (3 par triangle) ; null si modèle trop gros
        public float[] WeldedPos;    // positions des sommets soudés (3 par sommet)
        public int VertexCount;
        public int[] Adj;            // voisin de chaque arête (3 par triangle), -1 si aucun ; null si modèle trop gros

        public int[] TriPatch;       // zone de chaque triangle
        public int PatchCount;
        public double[] PatchArea;
        public double[] PatchCen;    // 3 par zone
        public double[] PatchNor;    // 3 par zone (normale moyenne pondérée)
        public List<int>[] PatchNeighbors;

        // pièces : morceaux du maillage (connexes) regroupés quand ils se chevauchent ; 0 = la plus grande
        public int[] TriCluster;
        public int ClusterCount;
        public float[] ClusterBox;   // 6 par pièce : minX, minY, minZ, maxX, maxY, maxZ
        public double[] ClusterArea;

        public const int MaxTrianglesForTopology = 5000000;

        // ------------------------------------------------------------------ construction
        public static Segmentation Build(MeshModel m, int targetPatches)
        {
            var s = new Segmentation();
            s.Model = m;
            int n = s.TriangleCount = m.TriangleCount;
            m.GetBounds(out s.MinX, out s.MinY, out s.MinZ, out s.MaxX, out s.MaxY, out s.MaxZ);
            double dx = s.MaxX - s.MinX, dy = s.MaxY - s.MinY, dz = s.MaxZ - s.MinZ;
            s.Diag = Math.Max(1e-6, Math.Sqrt(dx * dx + dy * dy + dz * dz));
            s.Cen = new float[n * 3]; s.Nor = new float[n * 3]; s.Area = new float[n];
            var v = m.V;
            double total = 0;
            for (int t = 0; t < n; t++)
            {
                int o = t * 9;
                double ax = v[o + 3] - v[o], ay = v[o + 4] - v[o + 1], az = v[o + 5] - v[o + 2];
                double bx = v[o + 6] - v[o], by = v[o + 7] - v[o + 1], bz = v[o + 8] - v[o + 2];
                double nx = ay * bz - az * by, ny = az * bx - ax * bz, nz = ax * by - ay * bx;
                double len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                s.Area[t] = (float)(len / 2); total += len / 2;
                if (len > 0) { nx /= len; ny /= len; nz /= len; }
                s.Nor[t * 3] = (float)nx; s.Nor[t * 3 + 1] = (float)ny; s.Nor[t * 3 + 2] = (float)nz;
                s.Cen[t * 3] = (v[o] + v[o + 3] + v[o + 6]) / 3f;
                s.Cen[t * 3 + 1] = (v[o + 1] + v[o + 4] + v[o + 7]) / 3f;
                s.Cen[t * 3 + 2] = (v[o + 2] + v[o + 5] + v[o + 8]) / 3f;
            }
            s.TotalArea = Math.Max(1e-12, total);
            if (n <= MaxTrianglesForTopology) { s.Weld(); s.BuildAdjacency(); }
            s.BuildClusters();
            bool parts = false;
            if (s.Adj != null && n >= 200)
            {
                try { s.PartSegment(Math.Max(12, targetPatches * 2 / 3), Math.Max(24, targetPatches * 2)); parts = true; }
                catch (Exception) { parts = false; }
            }
            if (!parts) s.OverSegment(targetPatches);
            return s;
        }

        // ------------------------------------------------------------------ découpage en parties, le long des creux
        /// <summary>Creux de chaque triangle à l'échelle du modèle : 0 = plat ou bombé, 1 = creux net (sillon, pli, jonction).</summary>
        public float[] Valley;
        /// <summary>true si les zones suivent les creux du modèle (découpage en parties), false si ce sont des blocs compacts.</summary>
        public bool PartZones;

        void ComputeValleys()
        {
            int n = TriangleCount;
            // échelle : environ 0,7 % de la diagonale, en nombre d'anneaux de triangles
            double edge = Math.Sqrt(2 * TotalArea / Math.Max(1, n));
            double rings = Diag * 0.007 / Math.Max(1e-9, edge);
            int iters = (int)Math.Max(6, Math.Min(160, rings * rings));
            var P = (float[])Cen.Clone(); var Q = new float[n * 3];
            var adj = Adj;
            for (int it = 0; it < iters; it++)
            {
                var src = P; var dst = Q;
                Parallel.For(0, n, t =>
                {
                    float sx = src[t * 3], sy = src[t * 3 + 1], sz = src[t * 3 + 2]; int c = 1;
                    for (int e = 0; e < 3; e++)
                    {
                        int u = adj[t * 3 + e]; if (u < 0) continue;
                        sx += src[u * 3]; sy += src[u * 3 + 1]; sz += src[u * 3 + 2]; c++;
                    }
                    dst[t * 3] = sx / c; dst[t * 3 + 1] = sy / c; dst[t * 3 + 2] = sz / c;
                });
                P = dst; Q = src;
            }
            // normales lissées (quelques passes), pour ne pas dépendre du bruit des petits triangles
            var N = (float[])Nor.Clone(); var M = new float[n * 3];
            for (int it = 0; it < 4; it++)
            {
                var src = N; var dst = M;
                Parallel.For(0, n, t =>
                {
                    float sx = src[t * 3], sy = src[t * 3 + 1], sz = src[t * 3 + 2];
                    for (int e = 0; e < 3; e++)
                    {
                        int u = adj[t * 3 + e]; if (u < 0) continue;
                        sx += src[u * 3]; sy += src[u * 3 + 1]; sz += src[u * 3 + 2];
                    }
                    float l = (float)Math.Sqrt(sx * sx + sy * sy + sz * sz) + 1e-12f;
                    dst[t * 3] = sx / l; dst[t * 3 + 1] = sy / l; dst[t * 3 + 2] = sz / l;
                });
                N = dst; M = src;
            }
            // la surface lissée passe « au-dessus » d'un creux (côté normale) et « en dessous » d'une bosse
            var conc = new float[n];
            for (int t = 0; t < n; t++)
                conc[t] = (P[t * 3] - Cen[t * 3]) * N[t * 3] + (P[t * 3 + 1] - Cen[t * 3 + 1]) * N[t * 3 + 1] + (P[t * 3 + 2] - Cen[t * 3 + 2]) * N[t * 3 + 2];
            // normalisation : 90e centile des creux (échantillon)
            var pos = new List<float>();
            int step = Math.Max(1, n / 200000);
            for (int t = 0; t < n; t += step) if (conc[t] > 0) pos.Add(conc[t]);
            float p90 = 1e-9f;
            if (pos.Count > 10) { pos.Sort(); p90 = Math.Max(1e-9f, pos[(int)(pos.Count * 0.9)]); }
            Valley = new float[n];
            for (int t = 0; t < n; t++) Valley[t] = conc[t] <= 0 ? 0 : Math.Min(2f, conc[t] / p90);
        }

        /// <summary>
        /// Zones = parties du modèle : graines réparties sur la surface, croissance concurrente qui s'arrête dans les creux,
        /// puis fusion des zones voisines séparées par une frontière sans creux. Entre minZones et maxZones zones.
        /// </summary>
        void PartSegment(int minZones, int maxZones)
        {
            int n = TriangleCount;
            ComputeValleys();
            var rnd = new Random(4242);
            // candidats graines : hors des creux, tirés selon l'aire
            int S = Math.Min(n, 30000);
            var cum = new double[n]; double acc = 0;
            for (int t = 0; t < n; t++) { acc += Area[t] + 1e-12; cum[t] = acc; }
            var cand = new List<int>();
            for (int i = 0; i < S * 2 && cand.Count < S; i++)
            {
                int t;
                if (S == n) t = i; else { double r = rnd.NextDouble() * acc; t = Array.BinarySearch(cum, r); if (t < 0) t = ~t; if (t >= n) t = n - 1; }
                if (t < n && Valley[t] < 0.35f) cand.Add(t);
            }
            if (cand.Count < 4) for (int t = 0; t < n; t += Math.Max(1, n / 1000)) cand.Add(t);
            // tirage du point le plus éloigné : graines bien réparties, au moins une par pièce
            int K = Math.Max(maxZones * 3, 96);
            var seeds = new List<int>();
            var dmin = new double[cand.Count];
            for (int i = 0; i < dmin.Length; i++) dmin[i] = double.MaxValue;
            var hasSeed = new bool[Math.Max(1, ClusterCount)];
            int next = 0;
            for (int s = 0; s < K && s < cand.Count; s++)
            {
                int t0 = cand[next]; seeds.Add(t0); hasSeed[TriCluster[t0]] = true;
                double best = -1; int bi = 0;
                for (int i = 0; i < cand.Count; i++)
                {
                    int t = cand[i];
                    double dx = Cen[t * 3] - Cen[t0 * 3], dy = Cen[t * 3 + 1] - Cen[t0 * 3 + 1], dz = Cen[t * 3 + 2] - Cen[t0 * 3 + 2];
                    double d = dx * dx + dy * dy + dz * dz;
                    if (d < dmin[i]) dmin[i] = d;
                    if (dmin[i] > best) { best = dmin[i]; bi = i; }
                }
                if (best <= 0) break;
                next = bi;
            }
            // chaque morceau d'un seul tenant reçoit au moins une graine (sinon il ne serait jamais atteint)
            int ccount; var compAll = ConnectedRegions(new int[n], out ccount);
            var compSeeded = new bool[ccount];
            foreach (int t in seeds) compSeeded[compAll[t]] = true;
            for (int t = 0; t < n; t++) if (!compSeeded[compAll[t]]) { compSeeded[compAll[t]] = true; seeds.Add(t); }

            // croissance concurrente : franchir un creux ou une arête vive (bord d'un socle, ourlet, bord de bijou) coûte cher
            var lab = new int[n]; var cost = new float[n];
            for (int t = 0; t < n; t++) { lab[t] = -1; cost[t] = float.MaxValue; }
            var heap = new MinHeap(Math.Max(16, n / 8));
            for (int i = 0; i < seeds.Count; i++) { int t = seeds[i]; if (lab[t] >= 0) continue; lab[t] = i; cost[t] = 0; heap.Push(0, t); }
            const float beta = 40f;
            float edgeJump = (float)(Diag * 0.03);   // une arête vive « vaut » 3 % de la taille du modèle, quelle que soit la finesse du maillage
            while (heap.Count > 0)
            {
                float d; int t = heap.Pop(out d);
                if (d > cost[t]) continue;
                for (int e = 0; e < 3; e++)
                {
                    int u = Adj[t * 3 + e]; if (u < 0) continue;
                    float v = Math.Max(Valley[t], Valley[u]);
                    float nd = d + CenDist(t, u) * (1f + beta * v * v) + edgeJump * Sharp(t, u);
                    if (nd < cost[u]) { cost[u] = nd; lab[u] = lab[t]; heap.Push(nd, u); }
                }
            }
            // triangles isolés (non reliés) : leur propre zone
            int R = seeds.Count;
            for (int t = 0; t < n; t++) if (lab[t] < 0) lab[t] = R++;
            // fusion hiérarchique : frontière la plus faible (creux moyen le plus bas) d'abord
            var area = new double[R];
            for (int t = 0; t < n; t++) area[lab[t]] += Area[t];
            var nb = new Dictionary<int, double[]>[R];   // voisine → { longueur, somme des creux }
            for (int i = 0; i < R; i++) nb[i] = new Dictionary<int, double[]>();
            for (int t = 0; t < n; t++)
                for (int e = 0; e < 3; e++)
                {
                    int u = Adj[t * 3 + e]; if (u < 0) continue;
                    int a = lab[t], b = lab[u]; if (a == b) continue;
                    double len = CenDist(t, u);
                    double[] st; if (!nb[a].TryGetValue(b, out st)) { st = new double[2]; nb[a][b] = st; }
                    st[0] += len; st[1] += len * Math.Max(Math.Max(Valley[t], Valley[u]), Sharp(t, u));
                }
            var parent = new int[R]; for (int i = 0; i < R; i++) parent[i] = i;
            var alive = new HashSet<int>(); for (int i = 0; i < R; i++) alive.Add(i);
            double tiny = TotalArea * 0.0004, small = TotalArea * 0.004;
            while (alive.Count > 1)
            {
                int ba = -1, bb = -1; double bs = double.MaxValue;
                foreach (int a in alive)
                    foreach (var kv in nb[a])
                    {
                        int b = kv.Key; if (b < a && nb[b].ContainsKey(a)) continue;   // chaque paire une fois
                        double strength = kv.Value[1] / Math.Max(1e-12, kv.Value[0]);
                        // zones minuscules : fusionnées d'abord ; petites : seulement si la frontière n'est pas un vrai creux
                        double smallest = Math.Min(area[a], area[b]);
                        double score = smallest < tiny ? -1 + strength * 1e-3 : smallest < small ? strength * 0.6 : strength;
                        if (score < bs) { bs = score; ba = a; bb = b; }
                    }
                if (ba < 0) break;
                bool must = alive.Count > maxZones || bs < 0;
                bool weak = bs < 0.32 && alive.Count > minZones;
                if (!must && !weak) break;
                // fusion de bb dans ba
                if (area[bb] > area[ba]) { int tmp = ba; ba = bb; bb = tmp; }
                parent[bb] = ba; area[ba] += area[bb]; alive.Remove(bb);
                foreach (var kv in nb[bb])
                {
                    int c = kv.Key; if (c == ba) continue;
                    double[] st; if (!nb[ba].TryGetValue(c, out st)) { st = new double[2]; nb[ba][c] = st; }
                    st[0] += kv.Value[0]; st[1] += kv.Value[1];
                    double[] back; if (nb[c].TryGetValue(bb, out back)) { nb[c].Remove(bb); double[] st2; if (!nb[c].TryGetValue(ba, out st2)) { st2 = new double[2]; nb[c][ba] = st2; } st2[0] += back[0]; st2[1] += back[1]; }
                }
                nb[ba].Remove(bb); nb[bb].Clear();
            }
            Func<int, int> find = x => { while (parent[x] != x) x = parent[x]; return x; };
            var remap = new Dictionary<int, int>();
            TriPatch = new int[n];
            // numérotation de haut en bas (zone 0 = la plus haute), plus facile à lire pour l'IA
            var roots = new List<int>(alive);
            var rz = new Dictionary<int, double>(); var ra = new Dictionary<int, double>();
            for (int t = 0; t < n; t++) { int r = find(lab[t]); double a; ra.TryGetValue(r, out a); ra[r] = a + Area[t]; double z; rz.TryGetValue(r, out z); rz[r] = z + Cen[t * 3 + 2] * Area[t]; }
            roots.Sort((x, y) => (rz[y] / Math.Max(1e-12, ra[y])).CompareTo(rz[x] / Math.Max(1e-12, ra[x])));
            for (int i = 0; i < roots.Count; i++) remap[roots[i]] = i;
            for (int t = 0; t < n; t++) TriPatch[t] = remap[find(lab[t])];
            PatchCount = roots.Count;
            // socle : séparé du personnage même si son bord est arrondi (pas d'arête vive ni de creux net)
            SplitPedestals();
            // beaucoup de pièces séparées (vis, petits éléments) : trop de zones, on regroupe les plus petites
            if (PatchCount > maxZones + 16) EnforceConnectivity(maxZones);
            PartZones = true;
            FinishPatches();
        }

        /// <summary>Niveau (Z) du dessus du socle de chaque grande pièce, ou NaN s'il n'y en a pas.</summary>
        public float[] PedestalTop;
        /// <summary>Emprise du socle de chaque pièce (minX, minY, maxX, maxY) : le dessous plat posé sur le plateau.</summary>
        public float[] PedestalBox;
        /// <summary>Cercle (centre X, Y, rayon) des surfaces plates du socle de chaque pièce.</summary>
        public float[] PedestalCircle;

        /// <summary>Triangle sur le socle : sous le dessus du socle et au-dessus de son emprise.</summary>
        public bool OnPedestal(int t)
        {
            if (PedestalTop == null || PedestalBox == null || TriCluster == null) return false;
            int k = TriCluster[t];
            if (k < 0 || k >= PedestalTop.Length) return false;
            float zt = PedestalTop[k];
            if (float.IsNaN(zt) || Cen[t * 3 + 2] > zt) return false;
            float x = Cen[t * 3], y = Cen[t * 3 + 1];
            if (!(x >= PedestalBox[k * 4] && y >= PedestalBox[k * 4 + 1] && x <= PedestalBox[k * 4 + 2] && y <= PedestalBox[k * 4 + 3])) return false;
            if (PedestalCircle == null) return true;
            float dx = x - PedestalCircle[k * 3], dy = y - PedestalCircle[k * 3 + 1], rr = PedestalCircle[k * 3 + 2];
            return dx * dx + dy * dy <= rr * rr;
        }

        /// <summary>
        /// Socle d'une figurine ou d'un buste : grand plateau horizontal tourné vers le haut dans le bas de la pièce
        /// (dessus du socle). Toute zone qui passe ce niveau est coupée en deux : le socle d'un côté, le sujet de l'autre.
        /// Les zones sont ensuite renumérotées de haut en bas.
        /// </summary>
        void SplitPedestals()
        {
            int n = TriangleCount;
            PedestalTop = new float[Math.Max(1, ClusterCount)];
            PedestalBox = new float[Math.Max(1, ClusterCount) * 4];
            PedestalCircle = new float[Math.Max(1, ClusterCount) * 3];
            for (int c = 0; c < PedestalTop.Length; c++) PedestalTop[c] = float.NaN;
            var pieceArea = new double[Math.Max(1, ClusterCount)];
            for (int t = 0; t < n; t++) pieceArea[TriCluster[t]] += Area[t];
            bool any = false;
            for (int c = 0; c < ClusterCount; c++)
            {
                if (pieceArea[c] < TotalArea * 0.2) continue;
                float z0 = ClusterBox[c * 6 + 2], z1 = ClusterBox[c * 6 + 5], h = z1 - z0;
                if (h <= 0) continue;
                const int B = 200;
                var up = new double[B]; double down = 0;
                float bx0 = float.MaxValue, by0 = float.MaxValue, bx1 = float.MinValue, by1 = float.MinValue;
                for (int t = 0; t < n; t++)
                {
                    if (TriCluster[t] != c) continue;
                    float nz = Nor[t * 3 + 2], z = Cen[t * 3 + 2];
                    if (nz > 0.97f) { int b = (int)((z - z0) / h * B); if (b >= 0 && b < B) up[b] += Area[t]; }
                    else if (nz < -0.97f && z < z0 + h * 0.02f)
                    {
                        down += Area[t];
                        float x = Cen[t * 3], y = Cen[t * 3 + 1];
                        if (x < bx0) bx0 = x; if (x > bx1) bx1 = x; if (y < by0) by0 = y; if (y > by1) by1 = y;
                    }
                }
                // il faut un dessous plat (le socle est posé sur le plateau)
                if (down < pieceArea[c] * 0.01) continue;
                // le plus haut plateau du bas de la pièce (40 % de la hauteur) assez grand
                int best = -1;
                for (int b = (int)(B * 0.40); b >= 2; b--)
                {
                    double a = up[b] + up[b - 1] + (b + 1 < B ? up[b + 1] : 0);
                    if (a >= pieceArea[c] * 0.012) { best = b; break; }
                }
                if (best < 0) continue;
                // il faut aussi de la matière au-dessus du plateau (sinon c'est la pièce entière, pas un socle)
                float zt = z0 + (best + 1.5f) / B * h + h * 0.004f;
                double above = 0;
                for (int t = 0; t < n; t++) if (TriCluster[t] == c && Cen[t * 3 + 2] > zt) above += Area[t];
                if (above < pieceArea[c] * 0.3) continue;
                // emprise : dessous plat + plateaux tournés vers le haut sous le dessus du socle (marches, bord biseauté)
                for (int t = 0; t < n; t++)
                {
                    if (TriCluster[t] != c || Nor[t * 3 + 2] <= 0.97f || Cen[t * 3 + 2] > zt) continue;
                    float x = Cen[t * 3], y = Cen[t * 3 + 1];
                    if (x < bx0) bx0 = x; if (x > bx1) bx1 = x; if (y < by0) by0 = y; if (y > by1) by1 = y;
                }
                float mg = Math.Max(bx1 - bx0, by1 - by0) * 0.06f;
                // socle rond : le cercle des surfaces plates (les coins du rectangle n'en font pas partie)
                float cx = (bx0 + bx1) / 2, cy = (by0 + by1) / 2; double r2 = 0;
                for (int t = 0; t < n; t++)
                {
                    if (TriCluster[t] != c) continue;
                    float nz = Nor[t * 3 + 2], z = Cen[t * 3 + 2];
                    if (!((nz > 0.97f && z <= zt) || (nz < -0.97f && z < z0 + h * 0.02f))) continue;
                    double dx = Cen[t * 3] - cx, dy = Cen[t * 3 + 1] - cy;
                    r2 = Math.Max(r2, dx * dx + dy * dy);
                }
                PedestalCircle[c * 3] = cx; PedestalCircle[c * 3 + 1] = cy; PedestalCircle[c * 3 + 2] = (float)(Math.Sqrt(r2) * 1.04 + mg * 0.25);
                PedestalBox[c * 4] = bx0 - mg; PedestalBox[c * 4 + 1] = by0 - mg; PedestalBox[c * 4 + 2] = bx1 + mg; PedestalBox[c * 4 + 3] = by1 + mg;
                PedestalTop[c] = zt; any = true;
            }
            if (!any) return;
            // coupe des zones à cheval sur le dessus du socle
            var below = new double[PatchCount]; var aboveA = new double[PatchCount];
            Func<int, bool> isBase = OnPedestal;
            for (int t = 0; t < n; t++) { if (isBase(t)) below[TriPatch[t]] += Area[t]; else aboveA[TriPatch[t]] += Area[t]; }
            var newId = new int[PatchCount]; int count = PatchCount;
            for (int p = 0; p < PatchCount; p++)
                newId[p] = below[p] > TotalArea * 0.003 && aboveA[p] > TotalArea * 0.003 ? count++ : -1;
            if (count == PatchCount) return;
            for (int t = 0; t < n; t++) { int p = TriPatch[t]; if (newId[p] >= 0 && isBase(t)) TriPatch[t] = newId[p]; }
            // renumérotation de haut en bas
            var za = new double[count]; var aa = new double[count];
            for (int t = 0; t < n; t++) { za[TriPatch[t]] += Cen[t * 3 + 2] * Area[t]; aa[TriPatch[t]] += Area[t]; }
            var order = Enumerable.Range(0, count).Where(p => aa[p] > 0).OrderByDescending(p => za[p] / aa[p]).ToList();
            var map = new int[count];
            for (int i = 0; i < order.Count; i++) map[order[i]] = i;
            for (int t = 0; t < n; t++) TriPatch[t] = map[TriPatch[t]];
            PatchCount = order.Count;
        }

        /// <summary>Arête vive entre deux triangles voisins : 0 sous 25° d'angle entre les faces, 1 à partir de 70°.</summary>
        float Sharp(int t, int u)
        {
            float dot = Nor[t * 3] * Nor[u * 3] + Nor[t * 3 + 1] * Nor[u * 3 + 1] + Nor[t * 3 + 2] * Nor[u * 3 + 2];
            // cos 25° = 0,906 ; cos 70° = 0,342
            if (dot >= 0.906f) return 0f;
            if (dot <= 0.342f) return 1f;
            return (0.906f - dot) / (0.906f - 0.342f);
        }

        /// <summary>Remplissage « intelligent » (comme dans le slicer) : s'étend depuis t0 et s'arrête aux arêtes vives et aux creux.</summary>
        public List<int> SmartFill(int t0, double maxAngleDeg, float maxValley)
        {
            var res = new List<int>();
            if (t0 < 0 || t0 >= TriangleCount) return res;
            if (Adj == null) { for (int t = 0; t < TriangleCount; t++) if (TriPatch[t] == TriPatch[t0]) res.Add(t); return res; }
            float cosMax = (float)Math.Cos(maxAngleDeg * Math.PI / 180);
            var seen = new bool[TriangleCount];
            var st = new Stack<int>(); st.Push(t0); seen[t0] = true;
            while (st.Count > 0)
            {
                int t = st.Pop(); res.Add(t);
                for (int e = 0; e < 3; e++)
                {
                    int u = Adj[t * 3 + e];
                    if (u < 0 || seen[u]) continue;
                    float dot = Nor[t * 3] * Nor[u * 3] + Nor[t * 3 + 1] * Nor[u * 3 + 1] + Nor[t * 3 + 2] * Nor[u * 3 + 2];
                    if (dot < cosMax) continue;
                    if (Valley != null && Valley[u] > maxValley && Valley[u] > Valley[t0] + 0.25f) continue;
                    seen[u] = true; st.Push(u);
                }
            }
            return res;
        }

        void BuildClusters()
        {
            int n = TriangleCount;
            TriCluster = new int[n];
            var v = Model.V;
            int cc = 1;
            int[] comp = TriCluster;
            if (Adj != null && n > 0) comp = ConnectedRegions(new int[n], out cc);
            var box = new float[cc * 6]; var area = new double[cc];
            for (int i = 0; i < cc; i++) { box[i * 6] = box[i * 6 + 1] = box[i * 6 + 2] = float.MaxValue; box[i * 6 + 3] = box[i * 6 + 4] = box[i * 6 + 5] = float.MinValue; }
            for (int t = 0; t < n; t++)
            {
                int c = comp[t]; area[c] += Area[t];
                for (int k = 0; k < 9; k++)
                {
                    int a = k % 3; float x = v[t * 9 + k];
                    if (x < box[c * 6 + a]) box[c * 6 + a] = x;
                    if (x > box[c * 6 + 3 + a]) box[c * 6 + 3 + a] = x;
                }
            }
            // regroupement des morceaux qui se chevauchent (tête + oreilles, corps + accessoires...)
            // morceaux d'une découpe de Mr Duss (« Morceau 1 de 4 »…) : jamais recollés entre eux, même si leurs cadres se chevauchent
            int[] compObj = null;
            var os = Model.ObjectStart;
            if (os.Count > 1 && Model.ObjectNames.Count == os.Count)
            {
                bool cut = true;
                foreach (var nm in Model.ObjectNames) if (nm == null || !nm.StartsWith("Morceau ", StringComparison.Ordinal)) { cut = false; break; }
                if (cut)
                {
                    compObj = new int[cc]; for (int i = 0; i < cc; i++) compObj[i] = -1;
                    int ob = 0;
                    for (int t = 0; t < n; t++)
                    {
                        while (ob + 1 < os.Count && t >= os[ob + 1]) ob++;
                        if (compObj[comp[t]] < 0) compObj[comp[t]] = ob;
                    }
                }
            }
            var parent = new int[cc]; for (int i = 0; i < cc; i++) parent[i] = i;
            Func<int, int> find = x => { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; };
            var big = new List<int>(); var small = new List<int>();
            for (int i = 0; i < cc; i++) (area[i] >= TotalArea * 0.0005 || cc < 400 ? big : small).Add(i);
            float pad = (float)(Diag * 0.01);
            for (int pass = 0; pass < 4; pass++)
            {
                bool changed = false;
                for (int i = 0; i < big.Count; i++)
                    for (int j = i + 1; j < big.Count; j++)
                    {
                        int a = find(big[i]), b = find(big[j]); if (a == b) continue;
                        if (compObj != null && compObj[a] != compObj[b]) continue;
                        bool overlap = true;
                        for (int k = 0; k < 3; k++)
                            if (box[a * 6 + k] - pad > box[b * 6 + 3 + k] || box[b * 6 + k] - pad > box[a * 6 + 3 + k]) { overlap = false; break; }
                        if (!overlap) continue;
                        parent[b] = a; area[a] += area[b];
                        for (int k = 0; k < 3; k++) { box[a * 6 + k] = Math.Min(box[a * 6 + k], box[b * 6 + k]); box[a * 6 + 3 + k] = Math.Max(box[a * 6 + 3 + k], box[b * 6 + 3 + k]); }
                        changed = true;
                    }
                if (!changed) break;
            }
            // miettes : rattachées à la pièce la plus proche
            foreach (int s in small)
            {
                float cx = (box[s * 6] + box[s * 6 + 3]) / 2, cy = (box[s * 6 + 1] + box[s * 6 + 4]) / 2, cz = (box[s * 6 + 2] + box[s * 6 + 5]) / 2;
                int best = -1; double bd = double.MaxValue;
                foreach (int b0 in big)
                {
                    int b = find(b0);
                    if (compObj != null && compObj[b] != compObj[s]) continue;
                    double d = 0;
                    for (int k = 0; k < 3; k++)
                    {
                        float p = k == 0 ? cx : k == 1 ? cy : cz;
                        float lo = box[b * 6 + k], hi = box[b * 6 + 3 + k];
                        double e = p < lo ? lo - p : p > hi ? p - hi : 0; d += e * e;
                    }
                    if (d < bd) { bd = d; best = b; }
                }
                if (best >= 0) { parent[s] = best; area[best] += area[s]; }
            }
            // numérotation par aire décroissante
            var roots = new List<int>();
            for (int i = 0; i < cc; i++) if (find(i) == i) roots.Add(i);
            roots.Sort((a, b) => area[b].CompareTo(area[a]));
            var id = new int[cc];
            for (int i = 0; i < roots.Count; i++) id[roots[i]] = i;
            ClusterCount = roots.Count;
            for (int t = 0; t < n; t++) TriCluster[t] = id[find(comp[t])];
            ClusterArea = new double[ClusterCount];
            ClusterBox = new float[ClusterCount * 6];
            for (int i = 0; i < ClusterCount; i++) { ClusterBox[i * 6] = ClusterBox[i * 6 + 1] = ClusterBox[i * 6 + 2] = float.MaxValue; ClusterBox[i * 6 + 3] = ClusterBox[i * 6 + 4] = ClusterBox[i * 6 + 5] = float.MinValue; }
            for (int t = 0; t < n; t++)
            {
                int c = TriCluster[t]; ClusterArea[c] += Area[t];
                for (int k = 0; k < 9; k++)
                {
                    int a = k % 3; float x = v[t * 9 + k];
                    if (x < ClusterBox[c * 6 + a]) ClusterBox[c * 6 + a] = x;
                    if (x > ClusterBox[c * 6 + 3 + a]) ClusterBox[c * 6 + 3 + a] = x;
                }
            }
        }

        /// <summary>Position relative (0..1) du triangle dans sa pièce, selon l'axe donné (0 = X, 1 = Y, 2 = Z).</summary>
        public float LocalFrac(int t, int axis)
        {
            int c = TriCluster[t];
            float lo = ClusterBox[c * 6 + axis], hi = ClusterBox[c * 6 + 3 + axis];
            return (Cen[t * 3 + axis] - lo) / Math.Max(1e-6f, hi - lo);
        }

        void Weld()
        {
            int n = TriangleCount, nc = n * 3;
            var v = Model.V;
            double ext = Math.Max(MaxX - MinX, Math.Max(MaxY - MinY, MaxZ - MinZ));
            double q = Math.Max(1e-4, ext / 2000000.0);
            var keys = new long[nc]; var idx = new int[nc];
            for (int i = 0; i < nc; i++)
            {
                long ix = (long)Math.Round((v[i * 3] - MinX) / q), iy = (long)Math.Round((v[i * 3 + 1] - MinY) / q), iz = (long)Math.Round((v[i * 3 + 2] - MinZ) / q);
                keys[i] = (ix << 42) | (iy << 21) | iz;
                idx[i] = i;
            }
            Array.Sort(keys, idx);
            VertexId = new int[nc];
            var pos = new List<float>();
            int id = -1;
            for (int i = 0; i < nc; i++)
            {
                if (i == 0 || keys[i] != keys[i - 1])
                {
                    id++;
                    int c = idx[i];
                    pos.Add(v[c * 3]); pos.Add(v[c * 3 + 1]); pos.Add(v[c * 3 + 2]);
                }
                VertexId[idx[i]] = id;
            }
            VertexCount = id + 1;
            WeldedPos = pos.ToArray();
        }

        void BuildAdjacency()
        {
            int n = TriangleCount, ne = n * 3;
            var keys = new long[ne]; var idx = new int[ne];
            for (int t = 0; t < n; t++)
                for (int k = 0; k < 3; k++)
                {
                    int a = VertexId[t * 3 + k], b = VertexId[t * 3 + (k + 1) % 3];
                    if (a > b) { int tmp = a; a = b; b = tmp; }
                    keys[t * 3 + k] = ((long)a << 32) | (uint)b;
                    idx[t * 3 + k] = t * 3 + k;
                }
            Array.Sort(keys, idx);
            Adj = new int[ne];
            for (int i = 0; i < ne; i++) Adj[i] = -1;
            int start = 0;
            for (int i = 1; i <= ne; i++)
            {
                if (i < ne && keys[i] == keys[start]) continue;
                // groupe [start, i) : même arête ; on relie les paires successives (arêtes non-manifold tolérées)
                if (i - start >= 2)
                    for (int j = start; j + 1 < i; j += 2)
                    {
                        int e1 = idx[j], e2 = idx[j + 1];
                        if (e1 / 3 == e2 / 3) continue;      // triangle dégénéré
                        Adj[e1] = e2 / 3; Adj[e2] = e1 / 3;
                    }
                start = i;
            }
        }

        // ------------------------------------------------------------------ sur-segmentation
        void OverSegment(int k)
        {
            int n = TriangleCount;
            TriPatch = new int[n];
            if (n == 0) { PatchCount = 0; FinishPatches(); return; }
            k = Math.Max(2, Math.Min(k, Math.Max(2, n / 20)));
            const double wn = 0.22;                  // poids de la normale par rapport à la position
            double inv = 1.0 / Diag;
            var rnd = new Random(12345);

            // échantillon pondéré par l'aire
            int S = Math.Min(n, 60000);
            var cum = new double[n];
            double acc = 0;
            for (int t = 0; t < n; t++) { acc += Area[t] + 1e-12; cum[t] = acc; }
            var sample = new int[S];
            for (int i = 0; i < S; i++)
            {
                double r = rnd.NextDouble() * acc;
                int lo = Array.BinarySearch(cum, r); if (lo < 0) lo = ~lo; if (lo >= n) lo = n - 1;
                sample[i] = S == n ? i : lo;
            }
            var F = new double[S * 6];
            for (int i = 0; i < S; i++)
            {
                int t = sample[i];
                F[i * 6] = (Cen[t * 3] - MinX) * inv; F[i * 6 + 1] = (Cen[t * 3 + 1] - MinY) * inv; F[i * 6 + 2] = (Cen[t * 3 + 2] - MinZ) * inv;
                F[i * 6 + 3] = Nor[t * 3] * wn; F[i * 6 + 4] = Nor[t * 3 + 1] * wn; F[i * 6 + 5] = Nor[t * 3 + 2] * wn;
            }
            // k-means++
            var C = new double[k * 6];
            int first = rnd.Next(S);
            Array.Copy(F, first * 6, C, 0, 6);
            var dmin = new double[S];
            for (int i = 0; i < S; i++) dmin[i] = Dist2(F, i, C, 0);
            for (int c = 1; c < k; c++)
            {
                double sum = 0; for (int i = 0; i < S; i++) sum += dmin[i];
                double r = rnd.NextDouble() * sum; int pick = S - 1;
                for (int i = 0; i < S; i++) { r -= dmin[i]; if (r <= 0) { pick = i; break; } }
                Array.Copy(F, pick * 6, C, c * 6, 6);
                for (int i = 0; i < S; i++) { double d = Dist2(F, i, C, c); if (d < dmin[i]) dmin[i] = d; }
            }
            var lab = new int[S];
            for (int it = 0; it < 14; it++)
            {
                for (int i = 0; i < S; i++) lab[i] = Nearest(F, i, C, k);
                var sumC = new double[k * 6]; var cnt = new int[k];
                for (int i = 0; i < S; i++) { int c = lab[i]; cnt[c]++; for (int j = 0; j < 6; j++) sumC[c * 6 + j] += F[i * 6 + j]; }
                for (int c = 0; c < k; c++) if (cnt[c] > 0) for (int j = 0; j < 6; j++) C[c * 6 + j] = sumC[c * 6 + j] / cnt[c];
            }
            // affectation de tous les triangles
            var tp = TriPatch;
            float mnx = MinX, mny = MinY, mnz = MinZ;
            var cen = Cen; var nor = Nor;
            Parallel.For(0, n, t =>
            {
                double f0 = (cen[t * 3] - mnx) * inv, f1 = (cen[t * 3 + 1] - mny) * inv, f2 = (cen[t * 3 + 2] - mnz) * inv;
                double f3 = nor[t * 3] * wn, f4 = nor[t * 3 + 1] * wn, f5 = nor[t * 3 + 2] * wn;
                int best = 0; double bd = double.MaxValue;
                for (int c = 0; c < k; c++)
                {
                    int o = c * 6;
                    double d = (f0 - C[o]) * (f0 - C[o]) + (f1 - C[o + 1]) * (f1 - C[o + 1]) + (f2 - C[o + 2]) * (f2 - C[o + 2])
                             + (f3 - C[o + 3]) * (f3 - C[o + 3]) + (f4 - C[o + 4]) * (f4 - C[o + 4]) + (f5 - C[o + 5]) * (f5 - C[o + 5]);
                    if (d < bd) { bd = d; best = c; }
                }
                tp[t] = best;
            });
            PatchCount = k;
            if (Adj != null) EnforceConnectivity(48);
            FinishPatches();
        }

        static double Dist2(double[] F, int i, double[] C, int c)
        {
            double d = 0; for (int j = 0; j < 6; j++) { double e = F[i * 6 + j] - C[c * 6 + j]; d += e * e; } return d;
        }

        static int Nearest(double[] F, int i, double[] C, int k)
        {
            int best = 0; double bd = double.MaxValue;
            for (int c = 0; c < k; c++) { double d = Dist2(F, i, C, c); if (d < bd) { bd = d; best = c; } }
            return best;
        }

        /// <summary>Chaque zone devient d'un seul tenant ; les miettes sont fusionnées avec leur voisine principale.</summary>
        void EnforceConnectivity(int maxPatches)
        {
            int n = TriangleCount;
            var comp = ConnectedRegions(TriPatch, out PatchCount);
            Array.Copy(comp, TriPatch, n);
            // fusion des petites zones
            var parent = new int[PatchCount]; for (int i = 0; i < PatchCount; i++) parent[i] = i;
            Func<int, int> find = null;
            find = x => { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; };
            var area = new double[PatchCount];
            for (int t = 0; t < n; t++) area[TriPatch[t]] += Area[t];
            double minArea = TotalArea * 0.006;
            int alive = PatchCount;
            for (int pass = 0; pass < 6; pass++)
            {
                // bordures entre zones (après fusions)
                var border = new Dictionary<long, int>();
                for (int t = 0; t < n; t++)
                {
                    int a = find(TriPatch[t]);
                    for (int e = 0; e < 3; e++)
                    {
                        int u = Adj[t * 3 + e]; if (u < 0) continue;
                        int b = find(TriPatch[u]); if (a == b) continue;
                        long key = ((long)a << 32) | (uint)b;
                        int c; border.TryGetValue(key, out c); border[key] = c + 1;
                    }
                }
                var bestNb = new Dictionary<int, int>(); var bestCnt = new Dictionary<int, int>();
                foreach (var kv in border)
                {
                    int a = (int)(kv.Key >> 32), b = (int)(kv.Key & 0xFFFFFFFF);
                    int c; if (!bestCnt.TryGetValue(a, out c) || kv.Value > c) { bestCnt[a] = kv.Value; bestNb[a] = b; }
                }
                var roots = new List<int>();
                for (int p = 0; p < PatchCount; p++) if (find(p) == p) roots.Add(p);
                roots.Sort((x, y) => area[x].CompareTo(area[y]));
                bool changed = false;
                foreach (int p in roots)
                {
                    if (find(p) != p) continue;
                    if (!(area[p] < minArea || alive > maxPatches)) break;
                    if (alive <= 2) break;
                    int nb; if (!bestNb.TryGetValue(p, out nb)) continue;
                    nb = find(nb); if (nb == p) continue;
                    parent[p] = nb; area[nb] += area[p]; alive--; changed = true;
                }
                if (!changed) break;
            }
            // pièces séparées minuscules et sans voisine : rattachées à la zone la plus proche (de la même pièce si possible).
            // Les très petites le sont toujours (elles encombrent la description envoyée à l'IA), les autres s'il y a trop de zones.
            {
                var cx = new double[PatchCount * 3];
                for (int t = 0; t < n; t++) { int p = TriPatch[t]; for (int j = 0; j < 3; j++) cx[p * 3 + j] += Cen[t * 3 + j] * (Area[t] + 1e-12); }
                var rootsBig = new List<int>(); var rootsSmall = new List<int>();
                for (int p = 0; p < PatchCount; p++) if (find(p) == p) { if (area[p] >= minArea) rootsBig.Add(p); else rootsSmall.Add(p); }
                // centre de gravité de chaque zone (racine)
                var rc = new double[PatchCount * 3]; var ra = new double[PatchCount];
                for (int p = 0; p < PatchCount; p++)
                {
                    int r = find(p);
                    for (int j = 0; j < 3; j++) rc[r * 3 + j] += cx[p * 3 + j];
                }
                for (int t = 0; t < n; t++) ra[find(TriPatch[t])] += Area[t] + 1e-12;
                var piece = new int[PatchCount];
                if (TriCluster != null) for (int t = 0; t < n; t++) piece[find(TriPatch[t])] = TriCluster[t];
                if (rootsBig.Count == 0 && rootsSmall.Count > 0 && alive > maxPatches) { rootsSmall.Sort((x, y) => area[x].CompareTo(area[y])); rootsBig.Add(rootsSmall[rootsSmall.Count - 1]); rootsSmall.RemoveAt(rootsSmall.Count - 1); }
                rootsSmall.Sort((x, y) => area[x].CompareTo(area[y]));
                foreach (int p in rootsSmall)
                {
                    bool tiny = area[p] < minArea / 3;
                    if (!tiny && alive <= maxPatches) continue;
                    int best = -1; double bd = double.MaxValue;
                    foreach (int q in rootsBig)
                    {
                        double d = 0;
                        for (int j = 0; j < 3; j++) { double e = rc[p * 3 + j] / ra[p] - rc[q * 3 + j] / ra[q]; d += e * e; }
                        if (piece[q] != piece[p]) d = d * 4 + Diag * Diag;   // une autre pièce seulement en dernier recours
                        if (d < bd) { bd = d; best = q; }
                    }
                    if (best >= 0) { parent[p] = best; alive--; }
                }
            }
            var remap = new Dictionary<int, int>();
            for (int t = 0; t < n; t++)
            {
                int r = find(TriPatch[t]); int id;
                if (!remap.TryGetValue(r, out id)) { id = remap.Count; remap[r] = id; }
                TriPatch[t] = id;
            }
            PatchCount = remap.Count;
        }

        /// <summary>Régions connexes (triangles voisins de même étiquette).</summary>
        public int[] ConnectedRegions(int[] labels, out int count)
        {
            int n = TriangleCount;
            var comp = new int[n]; for (int i = 0; i < n; i++) comp[i] = -1;
            var stack = new Stack<int>();
            count = 0;
            for (int s = 0; s < n; s++)
            {
                if (comp[s] >= 0) continue;
                int id = count++;
                comp[s] = id; stack.Push(s);
                while (stack.Count > 0)
                {
                    int t = stack.Pop();
                    if (Adj == null) continue;
                    for (int e = 0; e < 3; e++)
                    {
                        int u = Adj[t * 3 + e];
                        if (u >= 0 && comp[u] < 0 && labels[u] == labels[t]) { comp[u] = id; stack.Push(u); }
                    }
                }
            }
            return comp;
        }

        void FinishPatches()
        {
            int P = PatchCount, n = TriangleCount;
            PatchArea = new double[P]; PatchCen = new double[P * 3]; PatchNor = new double[P * 3];
            for (int t = 0; t < n; t++)
            {
                int p = TriPatch[t]; double a = Area[t] + 1e-12;
                PatchArea[p] += a;
                for (int j = 0; j < 3; j++) { PatchCen[p * 3 + j] += Cen[t * 3 + j] * a; PatchNor[p * 3 + j] += Nor[t * 3 + j] * a; }
            }
            for (int p = 0; p < P; p++)
            {
                for (int j = 0; j < 3; j++) PatchCen[p * 3 + j] /= Math.Max(1e-12, PatchArea[p]);
                double l = Math.Sqrt(PatchNor[p * 3] * PatchNor[p * 3] + PatchNor[p * 3 + 1] * PatchNor[p * 3 + 1] + PatchNor[p * 3 + 2] * PatchNor[p * 3 + 2]);
                if (l > 1e-12) for (int j = 0; j < 3; j++) PatchNor[p * 3 + j] /= l;
            }
            PatchNeighbors = new List<int>[P];
            for (int p = 0; p < P; p++) PatchNeighbors[p] = new List<int>();
            if (Adj == null) return;
            var seen = new HashSet<long>();
            for (int t = 0; t < n; t++)
                for (int e = 0; e < 3; e++)
                {
                    int u = Adj[t * 3 + e]; if (u < 0) continue;
                    int a = TriPatch[t], b = TriPatch[u]; if (a == b) continue;
                    if (seen.Add(((long)a << 32) | (uint)b)) PatchNeighbors[a].Add(b);
                }
            foreach (var l in PatchNeighbors) l.Sort();
        }

        // ------------------------------------------------------------------ recalage des frontières
        /// <summary>
        /// Déplace les frontières entre couleurs vers les plis creux du modèle (dans une bande autour de la
        /// frontière d'origine). Les régions trop fines pour avoir un « cœur » gardent leur forme.
        /// </summary>
        /// <summary>
        /// Supprime les îlots de couleur trop petits (mouchetures dues aux détails fins : fourrure, écailles...)
        /// en leur donnant la couleur du voisin avec qui ils partagent la plus longue frontière.
        /// </summary>
        public byte[] RemoveSmallIslands(byte[] labels, double minAreaFrac)
        {
            int n = TriangleCount;
            var res = (byte[])labels.Clone();
            if (Adj == null || n == 0) return res;
            double minArea = TotalArea * minAreaFrac;
            for (int pass = 0; pass < 3; pass++)
            {
                var lab = new int[n];
                for (int t = 0; t < n; t++) lab[t] = res[t];
                int count;
                var comp = ConnectedRegions(lab, out count);
                if (count <= 1) break;
                var area = new double[count];
                for (int t = 0; t < n; t++) area[comp[t]] += Area[t];
                // longueur de frontière (en arêtes) entre chaque petit îlot et chaque couleur voisine
                var border = new Dictionary<long, int>();
                for (int t = 0; t < n; t++)
                {
                    int c = comp[t];
                    if (area[c] >= minArea) continue;
                    for (int e = 0; e < 3; e++)
                    {
                        int u = Adj[t * 3 + e];
                        if (u < 0 || comp[u] == c) continue;
                        long key = ((long)c << 8) | res[u];
                        int k; border.TryGetValue(key, out k); border[key] = k + 1;
                    }
                }
                var target = new int[count];
                var bestLen = new int[count];
                for (int i = 0; i < count; i++) target[i] = -1;
                foreach (var kv in border)
                {
                    int c = (int)(kv.Key >> 8), l = (int)(kv.Key & 255);
                    if (kv.Value > bestLen[c]) { bestLen[c] = kv.Value; target[c] = l; }
                }
                // les plus petits îlots d'abord ; un îlot plus grand que son voisin reste tel quel
                bool changed = false;
                for (int t = 0; t < n; t++)
                {
                    int c = comp[t];
                    if (area[c] < minArea && target[c] >= 0 && target[c] != res[t]) { res[t] = (byte)target[c]; changed = true; }
                }
                if (!changed) break;
            }
            return res;
        }

        public byte[] RefineLabels(byte[] labels) { return RefineLabels(labels, 0.002); }

        /// <param name="islandFrac">îlots de couleur plus petits que cette part de la surface : absorbés avant le recalage
        /// (0,2 % par défaut ; plus petit pour garder de petits détails comme des yeux).</param>
        public byte[] RefineLabels(byte[] labels, double islandFrac)
        {
            int n = TriangleCount;
            if (Adj == null || n == 0) return (byte[])labels.Clone();
            labels = RemoveSmallIslands(labels, islandFrac);
            // 1) distance (géodésique approchée) de chaque triangle à la frontière de couleur la plus proche
            var dist = new float[n];
            var heap = new MinHeap(Math.Max(16, n / 8));
            for (int t = 0; t < n; t++)
            {
                dist[t] = float.MaxValue;
                for (int e = 0; e < 3; e++)
                {
                    int u = Adj[t * 3 + e];
                    if (u >= 0 && labels[u] != labels[t]) { dist[t] = 0; heap.Push(0, t); break; }
                }
            }
            if (heap.Count == 0) return (byte[])labels.Clone();      // une seule couleur
            while (heap.Count > 0)
            {
                float d; int t = heap.Pop(out d);
                if (d > dist[t]) continue;
                for (int e = 0; e < 3; e++)
                {
                    int u = Adj[t * 3 + e]; if (u < 0 || labels[u] != labels[t]) continue;
                    float nd = d + CenDist(t, u);
                    if (nd < dist[u]) { dist[u] = nd; heap.Push(nd, u); }
                }
            }
            // 2) graines : cœur de chaque région (à plus de r de la frontière, ou la moitié intérieure si la région est fine)
            int regionCount;
            var region = ConnectedRegions(ToInt(labels), out regionCount);
            var regionMax = new float[regionCount];
            for (int t = 0; t < n; t++) if (dist[t] != float.MaxValue && dist[t] > regionMax[region[t]]) regionMax[region[t]] = dist[t];
            float r = (float)(Diag * 0.035);
            var outLab = new byte[n];
            var cost = new float[n];
            for (int t = 0; t < n; t++) cost[t] = float.MaxValue;
            for (int t = 0; t < n; t++)
            {
                float thr = Math.Min(r, regionMax[region[t]] * 0.55f);
                if (dist[t] >= thr) { cost[t] = 0; outLab[t] = labels[t]; heap.Push(0, t); }
            }
            // 3) propagation concurrente : traverser un pli creux coûte cher, donc les fronts s'y arrêtent
            const float beta = 28f;
            while (heap.Count > 0)
            {
                float d; int t = heap.Pop(out d);
                if (d > cost[t]) continue;
                for (int e = 0; e < 3; e++)
                {
                    int u = Adj[t * 3 + e]; if (u < 0) continue;
                    float w = CenDist(t, u) * (1f + beta * Crease(t, u));
                    float nd = d + w;
                    if (nd < cost[u]) { cost[u] = nd; outLab[u] = outLab[t]; heap.Push(nd, u); }
                }
            }
            for (int t = 0; t < n; t++) if (cost[t] == float.MaxValue) outLab[t] = labels[t];
            return outLab;
        }

        static int[] ToInt(byte[] b) { var r = new int[b.Length]; for (int i = 0; i < b.Length; i++) r[i] = b[i]; return r; }

        float CenDist(int a, int b)
        {
            float dx = Cen[a * 3] - Cen[b * 3], dy = Cen[a * 3 + 1] - Cen[b * 3 + 1], dz = Cen[a * 3 + 2] - Cen[b * 3 + 2];
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz) + 1e-6f;
        }

        /// <summary>« Distance angulaire » : forte pour un pli creux, faible pour une arête vive bombée.</summary>
        float Crease(int a, int b)
        {
            float dot = Nor[a * 3] * Nor[b * 3] + Nor[a * 3 + 1] * Nor[b * 3 + 1] + Nor[a * 3 + 2] * Nor[b * 3 + 2];
            float ang = 1f - dot; if (ang < 0) ang = 0;
            float vx = Cen[b * 3] - Cen[a * 3], vy = Cen[b * 3 + 1] - Cen[a * 3 + 1], vz = Cen[b * 3 + 2] - Cen[a * 3 + 2];
            bool concave = vx * Nor[a * 3] + vy * Nor[a * 3 + 1] + vz * Nor[a * 3 + 2] > 1e-9f;
            return concave ? ang : ang * 0.15f;
        }

        /// <summary>Remplissage : triangles reliés au triangle t ayant la même couleur.</summary>
        public List<int> FloodSameLabel(byte[] labels, int t0)
        {
            var res = new List<int>();
            if (t0 < 0 || t0 >= TriangleCount) return res;
            if (Adj == null) { for (int t = 0; t < TriangleCount; t++) if (TriPatch[t] == TriPatch[t0]) res.Add(t); return res; }
            var seen = new bool[TriangleCount];
            var st = new Stack<int>(); st.Push(t0); seen[t0] = true;
            while (st.Count > 0)
            {
                int t = st.Pop(); res.Add(t);
                for (int e = 0; e < 3; e++)
                {
                    int u = Adj[t * 3 + e];
                    if (u >= 0 && !seen[u] && labels[u] == labels[t0]) { seen[u] = true; st.Push(u); }
                }
            }
            return res;
        }

        /// <summary>
        /// Pinceau : triangles reliés au triangle t0 (par la surface, sans traverser vers l'autre face d'une pièce fine)
        /// dont le centre est à moins de radius du point touché (cx, cy, cz).
        /// </summary>
        public List<int> Brush(int t0, double cx, double cy, double cz, double radius)
        {
            var res = new List<int>();
            if (t0 < 0 || t0 >= TriangleCount) return res;
            double r2 = radius * radius;
            Func<int, bool> inside = t =>
            {
                double dx = Cen[t * 3] - cx, dy = Cen[t * 3 + 1] - cy, dz = Cen[t * 3 + 2] - cz;
                return dx * dx + dy * dy + dz * dz <= r2;
            };
            // même côté que la surface touchée : le pinceau ne traverse pas une paroi fine et ne passe pas derrière un bord
            Func<int, float> facing = t => Nor[t * 3] * Nor[t0 * 3] + Nor[t * 3 + 1] * Nor[t0 * 3 + 1] + Nor[t * 3 + 2] * Nor[t0 * 3 + 2];
            if (Adj == null)
            {
                // modèle trop gros pour le voisinage : triangles proches, de la même pièce, tournés du même côté
                int piece = TriCluster != null ? TriCluster[t0] : -1;
                for (int t = 0; t < TriangleCount; t++)
                    if (inside(t) && facing(t) > 0.3f && (piece < 0 || TriCluster[t] == piece)) res.Add(t);
                if (!res.Contains(t0)) res.Add(t0);
                return res;
            }
            var seen = new HashSet<int>();
            var st = new Stack<int>(); st.Push(t0); seen.Add(t0);
            while (st.Count > 0)
            {
                int t = st.Pop(); res.Add(t);
                for (int e = 0; e < 3; e++)
                {
                    int u = Adj[t * 3 + e];
                    if (u >= 0 && !seen.Contains(u) && inside(u) && facing(u) > -0.3f) { seen.Add(u); st.Push(u); }
                }
            }
            return res;
        }

        /// <summary>Pièce : tous les triangles reliés au triangle t0 (morceau d'un seul tenant).</summary>
        public List<int> Piece(int t0)
        {
            var res = new List<int>();
            if (t0 < 0 || t0 >= TriangleCount) return res;
            if (Adj == null) { int c = TriCluster[t0]; for (int t = 0; t < TriangleCount; t++) if (TriCluster[t] == c) res.Add(t); return res; }
            var seen = new bool[TriangleCount];
            var st = new Stack<int>(); st.Push(t0); seen[t0] = true;
            while (st.Count > 0)
            {
                int t = st.Pop(); res.Add(t);
                for (int e = 0; e < 3; e++)
                {
                    int u = Adj[t * 3 + e];
                    if (u >= 0 && !seen[u]) { seen[u] = true; st.Push(u); }
                }
            }
            return res;
        }

        // ------------------------------------------------------------------ tas binaire (file de priorité)
        sealed class MinHeap
        {
            float[] _k; int[] _v; int _n;
            public MinHeap(int cap) { _k = new float[cap]; _v = new int[cap]; }
            public int Count { get { return _n; } }
            public void Push(float k, int v)
            {
                if (_n == _k.Length) { Array.Resize(ref _k, _n * 2); Array.Resize(ref _v, _n * 2); }
                int i = _n++;
                while (i > 0)
                {
                    int p = (i - 1) >> 1;
                    if (_k[p] <= k) break;
                    _k[i] = _k[p]; _v[i] = _v[p]; i = p;
                }
                _k[i] = k; _v[i] = v;
            }
            public int Pop(out float key)
            {
                key = _k[0]; int res = _v[0];
                _n--;
                if (_n > 0)
                {
                    float k = _k[_n]; int v = _v[_n];
                    int i = 0;
                    while (true)
                    {
                        int c = 2 * i + 1; if (c >= _n) break;
                        if (c + 1 < _n && _k[c + 1] < _k[c]) c++;
                        if (_k[c] >= k) break;
                        _k[i] = _k[c]; _v[i] = _v[c]; i = c;
                    }
                    _k[i] = k; _v[i] = v;
                }
                return res;
            }
        }
    }
}
