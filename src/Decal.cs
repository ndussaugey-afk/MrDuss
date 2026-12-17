// Autocollant : une image posée sur l'objet autour d'un point cliqué.
//  - « épouse la forme » : l'image est déroulée sur la surface en suivant ses courbes (distances mesurées SUR la surface,
//    de proche en proche à partir du point cliqué) : sur une casquette, elle garde ses proportions jusque sur les côtés ;
//  - « à plat » : l'image est projetée droit sur la surface, comme par un projecteur (elle s'étire sur les côtés arrondis).
// Chaque triangle prend la couleur de l'image en son centre : la netteté dépend de la finesse des triangles (MeshModel.Subdivided).
using System;
using System.Collections.Generic;

namespace Mesh3D
{
    public static class Decal
    {
        /// <summary>
        /// Couleur (RGB) de l'image pour chaque triangle couvert. (px,py,pz) : point cliqué sur le triangle t0 ;
        /// (upx,upy,upz) : haut de la vue (l'image apparaît droite, vue de face). width : largeur de l'image en mm.
        /// dropBackground : le blanc presque pur n'est pas posé (logo sur fond blanc) ; la transparence ne l'est jamais.
        /// </summary>
        public static Dictionary<int, int> Place(Segmentation seg, int t0, double px, double py, double pz, double upx, double upy, double upz,
                                                 int[] img, int iw, int ih, double width, double rotDeg, bool wrap, bool dropBackground, out double meanEdge)
        {
            var res = new Dictionary<int, int>();
            meanEdge = 0;
            if (seg == null || t0 < 0 || t0 >= seg.TriangleCount || img == null || iw < 1 || ih < 1 || width <= 0) return res;
            var cen = seg.Cen; var nor = seg.Nor;
            double nx = nor[t0 * 3], ny = nor[t0 * 3 + 1], nz = nor[t0 * 3 + 2];
            // repère de l'image sur la surface : V = haut de la vue posé sur la surface, U = droite (U × V = N)
            double dd = upx * nx + upy * ny + upz * nz;
            double vx = upx - dd * nx, vy = upy - dd * ny, vz = upz - dd * nz;
            double vl = Math.Sqrt(vx * vx + vy * vy + vz * vz);
            if (vl < 1e-6) { if (Math.Abs(nx) < 0.9) { vx = 0; vy = -nz; vz = ny; } else { vx = -nz; vy = 0; vz = nx; } vl = Math.Sqrt(vx * vx + vy * vy + vz * vz); }
            vx /= vl; vy /= vl; vz /= vl;
            double ux = vy * nz - vz * ny, uy = vz * nx - vx * nz, uz = vx * ny - vy * nx;
            double a = rotDeg * Math.PI / 180, ca = Math.Cos(a), sa = Math.Sin(a);
            double Ux = ca * ux + sa * vx, Uy = ca * uy + sa * vy, Uz = ca * uz + sa * vz;
            double Vx = -sa * ux + ca * vx, Vy = -sa * uy + ca * vy, Vz = -sa * uz + ca * vz;
            double W = width, H = width * ih / (double)iw;

            Func<double, double, int> sample = (x, y) =>
            {
                if (Math.Abs(x) > W / 2 || Math.Abs(y) > H / 2) return -1;
                int ix = Math.Max(0, Math.Min(iw - 1, (int)((x / W + 0.5) * iw)));
                int iy = Math.Max(0, Math.Min(ih - 1, (int)((0.5 - y / H) * ih)));
                int c = img[iy * iw + ix];
                if (((c >> 24) & 255) < 128) return -1;
                if (dropBackground && ((c >> 16) & 255) > 235 && ((c >> 8) & 255) > 235 && (c & 255) > 235) return -1;
                return c & 0xFFFFFF;
            };
            double edgeSum = 0; int edgeN = 0;
            Action<int> edge = t =>
            {
                if (edgeN >= 400) return;
                // taille du triangle ≈ distance de son centre à ses voisins
                if (seg.Adj == null) return;
                for (int e = 0; e < 3; e++)
                {
                    int u = seg.Adj[t * 3 + e]; if (u < 0) continue;
                    double ex = cen[u * 3] - cen[t * 3], ey = cen[u * 3 + 1] - cen[t * 3 + 1], ez = cen[u * 3 + 2] - cen[t * 3 + 2];
                    edgeSum += Math.Sqrt(ex * ex + ey * ey + ez * ez); edgeN++;
                }
            };

            if (!wrap || seg.Adj == null)
            {
                // à plat : projection droite, seulement les faces tournées vers l'image et pas trop loin en profondeur
                double depth = Math.Max(W, H) * 0.6;
                for (int t = 0; t < seg.TriangleCount; t++)
                {
                    double cx = cen[t * 3] - px, cy = cen[t * 3 + 1] - py, cz = cen[t * 3 + 2] - pz;
                    double z = cx * nx + cy * ny + cz * nz;
                    if (Math.Abs(z) > depth) continue;
                    if (nor[t * 3] * nx + nor[t * 3 + 1] * ny + nor[t * 3 + 2] * nz < 0.05) continue;
                    double x = cx * Ux + cy * Uy + cz * Uz, y = cx * Vx + cy * Vy + cz * Vz;
                    int c = sample(x, y);
                    if (c >= 0) { res[t] = c; edge(t); }
                }
                meanEdge = edgeN > 0 ? edgeSum / edgeN : 0;
                return res;
            }

            // épouse la forme : déroulé de proche en proche (chemin le plus court sur la surface), le repère suit la surface
            double limit = 0.5 * Math.Sqrt(W * W + H * H) * 1.25;
            var dist = new Dictionary<int, double>();
            var st = new Dictionary<int, double[]>();   // x, y, Ux, Uy, Uz
            var done = new HashSet<int>();
            var heap = new SortedSet<Tuple<double, int>>();
            {
                double ox = cen[t0 * 3] - px, oy = cen[t0 * 3 + 1] - py, oz = cen[t0 * 3 + 2] - pz;
                double x0 = ox * Ux + oy * Uy + oz * Uz, y0 = ox * Vx + oy * Vy + oz * Vz;
                st[t0] = new[] { x0, y0, Ux, Uy, Uz };
                dist[t0] = Math.Sqrt(x0 * x0 + y0 * y0);
                heap.Add(Tuple.Create(dist[t0], t0));
            }
            while (heap.Count > 0)
            {
                var top = heap.Min; heap.Remove(top);
                int t = top.Item2;
                if (!done.Add(t)) continue;
                var s = st[t];
                // distance : celle du déroulé (mesurée sur la surface) ; direction : vue depuis le point cliqué (ne tourne pas en route)
                double sx = s[0], sy = s[1];
                {
                    double ox = cen[t * 3] - px, oy = cen[t * 3 + 1] - py, oz = cen[t * 3 + 2] - pz;
                    double ax = ox * Ux + oy * Uy + oz * Uz, ay = ox * Vx + oy * Vy + oz * Vz;
                    double r = Math.Sqrt(sx * sx + sy * sy), al = Math.Sqrt(ax * ax + ay * ay);
                    if (al > 0.15 * r && al > 1e-9) { sx = ax * r / al; sy = ay * r / al; }
                }
                int c = sample(sx, sy);
                if (c >= 0) { res[t] = c; edge(t); }
                double tnx = nor[t * 3], tny = nor[t * 3 + 1], tnz = nor[t * 3 + 2];
                double tux = s[2], tuy = s[3], tuz = s[4];
                double tvx = tny * tuz - tnz * tuy, tvy = tnz * tux - tnx * tuz, tvz = tnx * tuy - tny * tux;   // V = N × U
                for (int e = 0; e < 3; e++)
                {
                    int u = seg.Adj[t * 3 + e];
                    if (u < 0 || done.Contains(u)) continue;
                    double dx = cen[u * 3] - cen[t * 3], dy = cen[u * 3 + 1] - cen[t * 3 + 1], dz = cen[u * 3 + 2] - cen[t * 3 + 2];
                    double step = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    // repère transporté sur le voisin : tourné comme la surface (rotation qui amène la normale du départ sur celle du voisin)
                    double unx = nor[u * 3], uny = nor[u * 3 + 1], unz = nor[u * 3 + 2];
                    double kx = tny * unz - tnz * uny, ky = tnz * unx - tnx * unz, kz = tnx * uny - tny * unx;   // axe = pli
                    double cs = tnx * unx + tny * uny + tnz * unz, s2 = kx * kx + ky * ky + kz * kz;
                    double nux = tux, nuy = tuy, nuz = tuz;
                    if (s2 > 1e-12 && cs > -0.999)
                    {
                        double kd = kx * tux + ky * tuy + kz * tuz, f = (1 - cs) / s2;
                        nux = tux * cs + (ky * tuz - kz * tuy) + kx * kd * f;
                        nuy = tuy * cs + (kz * tux - kx * tuz) + ky * kd * f;
                        nuz = tuz * cs + (kx * tuy - ky * tux) + kz * kd * f;
                    }
                    double kk = nux * unx + nuy * uny + nuz * unz;
                    nux -= kk * unx; nuy -= kk * uny; nuz -= kk * unz;
                    double nl = Math.Sqrt(nux * nux + nuy * nuy + nuz * nuz);
                    if (nl < 1e-6) continue;
                    nux /= nl; nuy /= nl; nuz /= nl;
                    double nvx = uny * nuz - unz * nuy, nvy = unz * nux - unx * nuz, nvz = unx * nuy - uny * nux;
                    // pas « déplié » : moitié vu du départ, moitié vu du voisin, longueur réelle gardée (un pli ne raccourcit pas le chemin)
                    double ex = dx * (tux + nux) + dy * (tuy + nuy) + dz * (tuz + nuz);
                    double ey = dx * (tvx + nvx) + dy * (tvy + nvy) + dz * (tvz + nvz);
                    double l = Math.Sqrt(ex * ex + ey * ey);
                    if (l < 1e-12) continue;
                    ex *= step / l; ey *= step / l;
                    // distance au point cliqué sur l'image dépliée (les zigzags des triangles longs et fins s'annulent)
                    double qx = s[0] + ex, qy = s[1] + ey;
                    double nd = Math.Sqrt(qx * qx + qy * qy);
                    if (nd > limit) continue;
                    double old; if (dist.TryGetValue(u, out old) && old <= nd) continue;
                    if (old > 0 || dist.ContainsKey(u)) heap.Remove(Tuple.Create(dist[u], u));
                    dist[u] = nd;
                    st[u] = new[] { qx, qy, nux, nuy, nuz };
                    heap.Add(Tuple.Create(nd, u));
                }
            }
            meanEdge = edgeN > 0 ? edgeSum / edgeN : 0;
            return res;
        }
    }
}
