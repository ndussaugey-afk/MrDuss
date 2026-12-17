using System;
using System.Collections.Generic;
using System.Linq;

namespace Mesh3D
{
    /// <summary>
    /// Parties d'un personnage ou d'un buste repérées par la forme (pas par tranches de hauteur) :
    /// le cou est le niveau le plus étroit entre la tête et les épaules ; dans la tête, le visage est le côté avant
    /// (sous la ligne du front), les cheveux le dessus, les côtés au-dessus des oreilles et l'arrière ;
    /// sous le cou : cou et décolleté en peau, puis vêtements ; le socle repéré à part.
    /// Chaque zone du découpage prend ensuite la partie majoritaire, puis les bords suivent les creux.
    /// </summary>
    public sealed class BodyParts
    {
        public const byte Skin = 0, Hair = 1, Top = 2, Bottom = 3, Shoes = 4, Base = 5;
        public const int Count = 6;
        public static readonly string[] Names = { "visage / peau", "cheveux", "haut / vêtement", "bas / pantalon", "chaussures", "socle" };

        public byte[] Part;          // par triangle
        public bool Found;           // cou et tête trouvés
        public bool Bust;            // buste ou tête seule (pas de jambes)
        public int Main;
        public float NeckZ, NeckBottomZ, TopZ, BodyMinZ;
        public float FrontX = 0, FrontY = -1;
        public double[] Share = new double[Count];   // fraction de l'aire totale
        public string Note = "";
        // détails du visage (par triangle, sur la peau du visage seulement) : blanc des yeux, iris, lèvres
        public const byte EyeWhite = 1, Iris = 2, Lips = 3;
        public byte[] Feature;
        public bool FaceFound;
        public string FaceNote = "";

        public double Of(byte p) { return Share[p]; }

        public static BodyParts Compute(Segmentation s, bool bustHint, bool bald)
        {
            var r = new BodyParts();
            int n = s.TriangleCount;
            r.Part = new byte[n];
            if (n == 0 || s.TriCluster == null) return r;

            // pièce principale : la plus haute
            int k = Math.Max(1, s.ClusterCount);
            int main = 0; float mainH = -1;
            for (int c = 0; c < k; c++)
            {
                float h = s.ClusterBox == null ? s.MaxZ - s.MinZ : s.ClusterBox[c * 6 + 5] - s.ClusterBox[c * 6 + 2];
                if (h > mainH) { mainH = h; main = c; }
            }
            r.Main = main;
            var ped = new bool[n];
            float z0 = float.MaxValue, z1 = float.MinValue;
            for (int t = 0; t < n; t++)
            {
                ped[t] = s.OnPedestal(t);
                if (s.TriCluster[t] != main || ped[t]) continue;
                float z = s.Cen[t * 3 + 2];
                if (z < z0) z0 = z;
                if (z > z1) z1 = z;
            }
            float H = z1 - z0;
            if (!(H > 0)) { Fallback(s, r, ped, main); return r; }
            r.BodyMinZ = z0; r.TopZ = z1;

            // profil de largeur
            const int B = 64;
            var mnx = new float[B]; var mxx = new float[B]; var mny = new float[B]; var mxy = new float[B];
            var ar = new double[B]; var sx = new double[B]; var sy = new double[B]; var cnt = new int[B];
            for (int b = 0; b < B; b++) { mnx[b] = mny[b] = float.MaxValue; mxx[b] = mxy[b] = float.MinValue; }
            Func<float, int> binOf = z => Math.Min(B - 1, Math.Max(0, (int)((z - z0) / H * B)));
            for (int t = 0; t < n; t++)
            {
                if (s.TriCluster[t] != main || ped[t]) continue;
                int b = binOf(s.Cen[t * 3 + 2]);
                float x = s.Cen[t * 3], y = s.Cen[t * 3 + 1];
                if (x < mnx[b]) mnx[b] = x; if (x > mxx[b]) mxx[b] = x;
                if (y < mny[b]) mny[b] = y; if (y > mxy[b]) mxy[b] = y;
                ar[b] += s.Area[t]; sx[b] += x * s.Area[t]; sy[b] += y * s.Area[t]; cnt[b]++;
            }
            var w = new double[B];
            for (int b = 0; b < B; b++) w[b] = cnt[b] < 4 ? 0 : Math.Max(mxx[b] - mnx[b], mxy[b] - mny[b]);

            // cou : le plus étroit, sous une tête plus large et au-dessus d'épaules nettement plus larges
            int best = -1; double bestScore = 0;
            int lo = (int)(B * (bustHint ? 0.15 : 0.28)), hi = (int)(B * 0.93);
            for (int b = Math.Max(2, lo); b < Math.Min(B - 3, hi); b++)
            {
                if (w[b] <= 0) continue;
                double above = 0, below = 0;
                for (int q = b + 1; q < B; q++) above = Math.Max(above, w[q]);
                for (int q = Math.Max(0, b - (int)(B * 0.22)); q < b; q++) below = Math.Max(below, w[q]);
                if (above < w[b] * 1.12 || below < w[b] * 1.30) continue;
                // la tête doit avoir une hauteur de tête (pas une simple pointe ou un chignon)
                double headH = (B - 1 - b) / (double)B * H;
                if (headH < above * 0.55) continue;
                double score = Math.Min(above / 1.12, below / 1.30) / w[b];
                if (score > bestScore + 1e-6 || (Math.Abs(score - bestScore) < 0.03 && b > best)) { bestScore = score; best = b; }
            }
            if (best < 0) { r.Note = "cou introuvable"; Fallback(s, r, ped, main); return r; }
            r.Found = true;
            float neckZ = z0 + (best + 0.5f) / B * H;
            r.NeckZ = neckZ;
            double neckW = w[best];
            // bas du cou : là où ça s'élargit vers les épaules
            int nb = best;
            for (int q = best - 1; q >= 0; q--) { if (w[q] >= neckW * 1.35) break; nb = q; }
            r.NeckBottomZ = z0 + (float)nb / B * H;
            // centre du cou
            double nax = 0, nay = 0, naa = 0;
            for (int q = Math.Max(0, best - 1); q <= Math.Min(B - 1, best + 1); q++) { nax += sx[q]; nay += sy[q]; naa += ar[q]; }
            double ncx = naa > 0 ? nax / naa : (mnx[best] + mxx[best]) / 2, ncy = naa > 0 ? nay / naa : (mny[best] + mxy[best]) / 2;

            // tête : centre et largeur
            double hx = 0, hy = 0, ha = 0, headW = 0;
            for (int q = best + 1; q < B; q++) headW = Math.Max(headW, w[q]);
            for (int t = 0; t < n; t++)
            {
                if (s.TriCluster[t] != main || ped[t] || s.Cen[t * 3 + 2] <= neckZ) continue;
                hx += s.Cen[t * 3] * s.Area[t]; hy += s.Cen[t * 3 + 1] * s.Area[t]; ha += s.Area[t];
            }
            double hcx = ha > 0 ? hx / ha : ncx, hcy = ha > 0 ? hy / ha : ncy;

            // buste (bas large, coupé net) ou personnage en pied
            double lowW = 0; for (int q = 0; q < Math.Max(1, B / 10); q++) lowW = Math.Max(lowW, w[q]);
            double shoulderW = 0; for (int q = 0; q < best; q++) shoulderW = Math.Max(shoulderW, w[q]);
            double headFrac = (z1 - neckZ) / H;
            r.Bust = bustHint || headFrac > 0.30 && lowW >= shoulderW * 0.7 || headFrac > 0.42;

            // avant du visage : axe court du torse (les épaules sont larges), orienté vers -Y (convention des modèles à imprimer)
            double fx = 0, fy = -1;
            {
                float tz1 = neckZ - 0.04f * H, tz0 = neckZ - 0.22f * H;
                double a = 0, mx = 0, my = 0;
                for (int t = 0; t < n; t++)
                {
                    if (s.TriCluster[t] != main || ped[t]) continue;
                    float z = s.Cen[t * 3 + 2]; if (z < tz0 || z > tz1) continue;
                    a += s.Area[t]; mx += s.Cen[t * 3] * s.Area[t]; my += s.Cen[t * 3 + 1] * s.Area[t];
                }
                if (a > 0)
                {
                    mx /= a; my /= a;
                    double cxx = 0, cyy = 0, cxy = 0;
                    for (int t = 0; t < n; t++)
                    {
                        if (s.TriCluster[t] != main || ped[t]) continue;
                        float z = s.Cen[t * 3 + 2]; if (z < tz0 || z > tz1) continue;
                        double dx = s.Cen[t * 3] - mx, dy = s.Cen[t * 3 + 1] - my;
                        cxx += dx * dx * s.Area[t]; cyy += dy * dy * s.Area[t]; cxy += dx * dy * s.Area[t];
                    }
                    double tr = cxx + cyy, det = cxx * cyy - cxy * cxy;
                    double disc = Math.Sqrt(Math.Max(0, tr * tr / 4 - det));
                    double l1 = tr / 2 + disc, l2 = tr / 2 - disc;
                    if (l2 > 1e-9 && Math.Sqrt(l1 / l2) >= 1.25)
                    {
                        // vecteur propre du petit axe
                        double ex = cxy, ey = l2 - cxx;
                        if (Math.Abs(ex) + Math.Abs(ey) < 1e-12) { ex = l2 - cyy; ey = cxy; }
                        double el = Math.Sqrt(ex * ex + ey * ey);
                        if (el > 1e-12)
                        {
                            ex /= el; ey /= el;
                            if (Math.Abs(ey) >= 0.35) { if (ey > 0) { ex = -ex; ey = -ey; } }
                            else
                            {
                                // modèle tourné de côté : le visage dépasse en avant du cou
                                double v = (hcx - ncx) * ex + (hcy - ncy) * ey;
                                if (v < 0) { ex = -ex; ey = -ey; }
                            }
                            fx = ex; fy = ey;
                        }
                    }
                }
            }
            r.FrontX = (float)fx; r.FrontY = (float)fy;

            // étiquettes par triangle
            float headTop = z1, headH2 = Math.Max(1e-4f, headTop - neckZ);
            double neckR = neckW / 2;
            for (int t = 0; t < n; t++)
            {
                int cl = s.TriCluster[t];
                if (ped[t]) { r.Part[t] = Base; continue; }
                if (cl != main)
                {
                    float ph = s.ClusterBox == null ? 0 : s.ClusterBox[cl * 6 + 5] - s.ClusterBox[cl * 6 + 2];
                    r.Part[t] = ph < mainH * 0.3f ? Skin : Top;
                    continue;
                }
                float z = s.Cen[t * 3 + 2];
                double dx = s.Cen[t * 3] - hcx, dy = s.Cen[t * 3 + 1] - hcy;
                if (z > neckZ)
                {
                    if (bald) { r.Part[t] = Skin; continue; }
                    double u = (z - neckZ) / headH2;
                    double dl = Math.Sqrt(dx * dx + dy * dy);
                    double cosA = dl < 1e-6 ? 1 : (dx * fx + dy * fy) / dl;
                    double ang = Math.Acos(Math.Max(-1, Math.Min(1, cosA))) * 180 / Math.PI;
                    double hair = ang <= 70 ? 0.80 - 0.34 * (ang / 70) * (ang / 70) : ang <= 115 ? 0.44 : 0.24;
                    // près de l'axe (dessus du crâne vu d'en haut) : cheveux au-dessus de la ligne du front
                    if (dl < headW * 0.12) hair = 0.70;
                    r.Part[t] = u > hair ? Hair : Skin;
                    continue;
                }
                // sous le cou : cou et haut du décolleté en peau, le reste en vêtements
                double nx = s.Cen[t * 3] - ncx, ny = s.Cen[t * 3 + 1] - ncy;
                if (z >= r.NeckBottomZ && Math.Sqrt(nx * nx + ny * ny) <= neckR * 1.25) { r.Part[t] = Skin; continue; }
                if (r.Bust) { r.Part[t] = Top; continue; }
                double bb = (z - z0) / Math.Max(1e-4, neckZ - z0);
                r.Part[t] = bb < 0.07 ? Shoes : bb < 0.50 ? Bottom : Top;
            }

            Vote(s, r);
            try { FindFace(s, r, ped, main, hcx, hcy, fx, fy); } catch (Exception ex) { r.FaceNote = "visage : " + ex.Message; }
            return r;
        }

        /// <summary>
        /// Yeux et bouche, comme un dessinateur : le nez est le point le plus en avant du visage ; l'échelle vient de la tête
        /// (sommet → nez ≈ 0,72 et nez → cou ≈ 0,40 de la hauteur menton-sommet) ; les yeux sont dans les creux des orbites
        /// au-dessus du nez (écartés de ≈ 0,27 de cette hauteur) ; la bouche entre le creux sous le nez et celui au-dessus du menton.
        /// </summary>
        static void FindFace(Segmentation s, BodyParts r, bool[] ped, int main, double hcx, double hcy, double fx, double fy)
        {
            int n = s.TriangleCount;
            float neckZ = r.NeckZ, top = r.TopZ, hh = top - neckZ;
            if (!(hh > 0)) return;
            double lx = -fy, ly = fx;
            int nose = -1; double best = double.MinValue;
            for (int t = 0; t < n; t++)
            {
                if (s.TriCluster[t] != main || ped[t]) continue;
                float z = s.Cen[t * 3 + 2];
                if (z < neckZ + 0.12f * hh || z > neckZ + 0.75f * hh) continue;
                double dx = s.Cen[t * 3] - hcx, dy = s.Cen[t * 3 + 1] - hcy;
                double fwd = dx * fx + dy * fy, lat = dx * lx + dy * ly;
                if (fwd <= 0 || Math.Abs(lat) > fwd * 0.6) continue;
                if (fwd > best) { best = fwd; nose = t; }
            }
            if (nose < 0) { r.FaceNote = "visage : nez introuvable"; return; }
            float nz = s.Cen[nose * 3 + 2];
            double nLat = (s.Cen[nose * 3] - hcx) * lx + (s.Cen[nose * 3 + 1] - hcy) * ly;
            double S = 0.5 * ((top - nz) / 0.72 + (nz - neckZ) / 0.40);
            if (!(S > 0) || best < 0.18 * S) { r.FaceNote = "visage : pas de nez net"; return; }

            // profil de la surface avant (le plus en avant par tranche de hauteur) dans une bande verticale
            Func<double, double, double, double, int, double[]> profile = (latC, latHalf, zTop, zBot, bins) =>
            {
                var f = new double[bins];
                for (int i = 0; i < bins; i++) f[i] = double.NaN;
                for (int t = 0; t < n; t++)
                {
                    if (s.TriCluster[t] != main || ped[t]) continue;
                    float z = s.Cen[t * 3 + 2]; if (z > zTop || z < zBot) continue;
                    if (s.Nor[t * 3] * fx + s.Nor[t * 3 + 1] * fy < 0.15) continue;
                    double dx = s.Cen[t * 3] - hcx, dy = s.Cen[t * 3 + 1] - hcy;
                    if (Math.Abs(dx * lx + dy * ly - latC) > latHalf) continue;
                    int b = Math.Min(bins - 1, Math.Max(0, (int)((zTop - z) / (zTop - zBot) * bins)));
                    double fwd = dx * fx + dy * fy;
                    if (double.IsNaN(f[b]) || fwd > f[b]) f[b] = fwd;
                }
                return f;
            };
            Func<double[], List<int>> minima = f =>
            {
                var m = new List<int>();
                for (int i = 1; i < f.Length - 1; i++)
                    if (!double.IsNaN(f[i]) && !double.IsNaN(f[i - 1]) && !double.IsNaN(f[i + 1]) && f[i] < f[i - 1] && f[i] <= f[i + 1]) m.Add(i);
                return m;
            };

            // yeux : creux le plus profond de chaque orbite
            double eyeOff = 0.137 * S, ez = 0; int found = 0;
            for (int side = -1; side <= 1; side += 2)
            {
                double zTop = nz + 0.34 * S, zBot = nz + 0.06 * S; const int B = 14;
                var f = profile(nLat + side * eyeOff, 0.035 * S, zTop, zBot, B);
                int bi = -1;
                foreach (int i in minima(f)) if (bi < 0 || f[i] < f[bi]) bi = i;
                if (bi < 0) continue;
                double up = double.MinValue, dn = double.MinValue;
                for (int i = 0; i < bi; i++) if (!double.IsNaN(f[i])) up = Math.Max(up, f[i]);
                for (int i = bi + 1; i < B; i++) if (!double.IsNaN(f[i])) dn = Math.Max(dn, f[i]);
                if (up - f[bi] < 0.008 * S || dn - f[bi] < 0.004 * S) continue;
                ez += zTop - (bi + 0.5) / B * (zTop - zBot); found++;
            }
            ez = found > 0 ? ez / found : nz + 0.20 * S;

            // bouche : au milieu, entre le creux sous le nez et celui au-dessus du menton
            double mz = nz - 0.16 * S; bool mouthFound = false;
            {
                double zTop = nz - 0.03 * S, zBot = nz - 0.34 * S; const int B = 16;
                var mm = minima(profile(nLat, 0.025 * S, zTop, zBot, B));
                if (mm.Count >= 2)
                {
                    double z1 = zTop - (mm[0] + 0.5) / B * (zTop - zBot), z2 = zTop - (mm[mm.Count - 1] + 0.5) / B * (zTop - zBot);
                    if (z1 - z2 >= 0.05 * S && z1 - z2 <= 0.24 * S) { mz = (z1 + z2) / 2; mouthFound = true; }
                }
            }

            r.Feature = new byte[n];
            int cw = 0, ci = 0, cl = 0;
            double ea = 0.062 * S, eb = 0.026 * S, ir = 0.022 * S, ma = 0.095 * S, mb = 0.035 * S;
            for (int t = 0; t < n; t++)
            {
                if (s.TriCluster[t] != main || ped[t] || r.Part[t] != Skin) continue;
                float z = s.Cen[t * 3 + 2]; if (z <= neckZ) continue;
                if (s.Nor[t * 3] * fx + s.Nor[t * 3 + 1] * fy < 0.10) continue;
                double dx = s.Cen[t * 3] - hcx, dy = s.Cen[t * 3 + 1] - hcy;
                if (dx * fx + dy * fy < best - 0.45 * S) continue;
                double lat = dx * lx + dy * ly;
                for (int side = -1; side <= 1; side += 2)
                {
                    double ex = nLat + side * eyeOff, u = (lat - ex) / ea, v = (z - ez) / eb;
                    if (u * u + v * v > 1) continue;
                    if ((lat - ex) * (lat - ex) + (z - ez) * (z - ez) <= ir * ir) { r.Feature[t] = Iris; ci++; }
                    else { r.Feature[t] = EyeWhite; cw++; }
                }
                double mu = (lat - nLat) / ma, mv = (z - mz) / mb;
                if (r.Feature[t] == 0 && mu * mu + mv * mv <= 1) { r.Feature[t] = Lips; cl++; }
            }
            r.FaceFound = ci + cw > 0;
            r.FaceNote = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "visage : nez à {0:0.0} mm (échelle {1:0.0} mm) ; yeux à +{2:0.0} mm ({3}) ; bouche à -{4:0.0} mm ({5}) ; triangles yeux {6}+{7}, lèvres {8}",
                nz, S, ez - nz, found == 2 ? "orbites trouvées" : found == 1 ? "une orbite" : "proportions", nz - mz, mouthFound ? "creux trouvés" : "proportions", cw, ci, cl);
        }

        /// <summary>Sans cou repéré : socle à part, le reste en un seul « sujet » (jamais de tranches).</summary>
        static void Fallback(Segmentation s, BodyParts r, bool[] ped, int main)
        {
            for (int t = 0; t < s.TriangleCount; t++) r.Part[t] = ped[t] ? Base : Top;
            Vote(s, r);
        }

        /// <summary>Chaque zone du découpage prend la partie qui couvre au moins 60 % de sa surface.</summary>
        static void Vote(Segmentation s, BodyParts r)
        {
            int n = s.TriangleCount;
            if (s.TriPatch != null && s.PatchCount > 0)
            {
                var acc = new double[s.PatchCount * Count];
                for (int t = 0; t < n; t++) acc[s.TriPatch[t] * Count + r.Part[t]] += s.Area[t];
                var win = new int[s.PatchCount];
                for (int p = 0; p < s.PatchCount; p++)
                {
                    double tot = 0, mx = 0; int bi = -1;
                    for (int q = 0; q < Count; q++) { double a = acc[p * Count + q]; tot += a; if (a > mx) { mx = a; bi = q; } }
                    win[p] = tot > 0 && mx >= tot * 0.6 ? bi : -1;
                }
                for (int t = 0; t < n; t++) { int wv = win[s.TriPatch[t]]; if (wv >= 0) r.Part[t] = (byte)wv; }
            }
            var share = new double[Count];
            for (int t = 0; t < n; t++) share[r.Part[t]] += s.Area[t];
            for (int q = 0; q < Count; q++) r.Share[q] = s.TotalArea > 0 ? share[q] / s.TotalArea : 0;
        }
    }
}
