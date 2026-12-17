// Rendu logiciel (z-buffer, ombrage de Lambert, anticrénelage 2x2) d'un MeshModel vers une image ARGB.
// Utilisé par les miniatures de l'Explorateur / Directory Opus et par l'option --thumb de Mr Duss.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace Mesh3D
{
    public static class SoftRenderer
    {
        /// <summary>Rend le modèle en vue isométrique ; renvoie des pixels ARGB (non prémultipliés), fond transparent.</summary>
        public static int[] Render(MeshModel m, int size, double yawDeg, double pitchDeg)
        {
            return Render(m, m.C, size, yawDeg, pitchDeg, null);
        }

        /// <summary>
        /// Rendu avec des couleurs par triangle au choix. Si triOut (size*size) est fourni, il reçoit
        /// le n° du triangle visible dans chaque pixel (-1 = fond) : sert à placer les étiquettes de zones.
        /// </summary>
        public static int[] Render(MeshModel m, int[] colors, int size, double yawDeg, double pitchDeg, int[] triOut)
        {
            const int SS = 2;
            int W = size * SS, H = size * SS;
            var color = new int[W * H];
            var depth = new float[W * H];
            int[] tbuf = triOut != null ? new int[W * H] : null;
            if (tbuf != null) for (int i = 0; i < tbuf.Length; i++) tbuf[i] = -1;
            for (int i = 0; i < depth.Length; i++) depth[i] = float.MaxValue;

            int n = m.TriangleCount;
            if (n > 0)
            {
                float minX, minY, minZ, maxX, maxY, maxZ;
                m.GetBounds(out minX, out minY, out minZ, out maxX, out maxY, out maxZ);
                double cx = (minX + maxX) / 2, cy = (minY + maxY) / 2, cz = (minZ + maxZ) / 2;
                double a = yawDeg * Math.PI / 180, e = pitchDeg * Math.PI / 180;
                double ca = Math.Cos(a), sa = Math.Sin(a), ce = Math.Cos(e), se = Math.Sin(e);

                // Projection de tous les sommets : écran (sx, sy vers le haut) + profondeur
                int nv = n * 3;
                var px = new float[nv]; var py = new float[nv]; var pz = new float[nv];
                double sminX = double.MaxValue, smaxX = double.MinValue, sminY = double.MaxValue, smaxY = double.MinValue;
                for (int i = 0; i < nv; i++)
                {
                    double x = m.V[i * 3] - cx, y = m.V[i * 3 + 1] - cy, z = m.V[i * 3 + 2] - cz;
                    double x1 = x * ca - y * sa, y1 = x * sa + y * ca;
                    double sx = x1;
                    double sy = y1 * se + z * ce;
                    double d = y1 * ce - z * se;
                    px[i] = (float)sx; py[i] = (float)sy; pz[i] = (float)d;
                    if (sx < sminX) sminX = sx; if (sx > smaxX) smaxX = sx;
                    if (sy < sminY) sminY = sy; if (sy > smaxY) smaxY = sy;
                }
                double ext = Math.Max(smaxX - sminX, smaxY - sminY);
                if (ext <= 0) ext = 1;
                double margin = 0.06 * W;
                double scale = (W - 2 * margin) / ext;
                double offX = W / 2.0 - (sminX + smaxX) / 2 * scale;
                double offY = H / 2.0 + (sminY + smaxY) / 2 * scale;
                for (int i = 0; i < nv; i++)
                {
                    px[i] = (float)(px[i] * scale + offX);
                    py[i] = (float)(offY - py[i] * scale);
                }

                // Lumières (repère écran : x droite, y haut, z vers la scène)
                double l1x = -0.45, l1y = 0.70, l1z = -0.55; Norm(ref l1x, ref l1y, ref l1z);
                double l2x = 0.60, l2y = 0.10, l2z = -0.80; Norm(ref l2x, ref l2y, ref l2z);

                for (int t = 0; t < n; t++)
                {
                    int i0 = t * 3, i1 = i0 + 1, i2 = i0 + 2;
                    // normale en repère écran (y vers le haut => on inverse py)
                    double ax = px[i1] - px[i0], ay = -(py[i1] - py[i0]), az = (pz[i1] - pz[i0]) * scale;
                    double bx = px[i2] - px[i0], by = -(py[i2] - py[i0]), bz = (pz[i2] - pz[i0]) * scale;
                    double nx = ay * bz - az * by, ny = az * bx - ax * bz, nz = ax * by - ay * bx;
                    double len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                    if (len < 1e-12) continue;
                    nx /= len; ny /= len; nz /= len;
                    if (nz > 0) { nx = -nx; ny = -ny; nz = -nz; }   // éclairage double face
                    double d1 = Math.Max(0, nx * l1x + ny * l1y + nz * l1z);
                    double d2 = Math.Max(0, nx * l2x + ny * l2y + nz * l2z);
                    double inten = 0.30 + 0.62 * d1 + 0.22 * d2;
                    double spec = Math.Pow(Math.Max(0, -nz), 24) * 0.10;
                    int baseC = colors[t];
                    int r = Clamp(((baseC >> 16) & 255) * inten + 255 * spec);
                    int g = Clamp(((baseC >> 8) & 255) * inten + 255 * spec);
                    int b = Clamp((baseC & 255) * inten + 255 * spec);
                    int col = unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
                    Raster(px[i0], py[i0], pz[i0], px[i1], py[i1], pz[i1], px[i2], py[i2], pz[i2], col, color, depth, W, H, t, tbuf);
                }
            }
            if (triOut != null)
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                        triOut[y * size + x] = tbuf[(y * SS) * W + x * SS];

            // Réduction 2x2 avec couverture -> alpha
            var outPix = new int[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int sa = 0, sr = 0, sg = 0, sb = 0;
                    for (int dy = 0; dy < SS; dy++)
                        for (int dx = 0; dx < SS; dx++)
                        {
                            int c = color[(y * SS + dy) * W + x * SS + dx];
                            int al = (c >> 24) & 255;
                            if (al == 0) continue;
                            sa += al; sr += (c >> 16) & 255; sg += (c >> 8) & 255; sb += c & 255;
                        }
                    int cnt = SS * SS;
                    int covered = sa / 255;
                    if (covered == 0) { outPix[y * size + x] = 0; continue; }
                    int A = sa / cnt;
                    outPix[y * size + x] = (A << 24) | ((sr / covered) << 16) | ((sg / covered) << 8) | (sb / covered);
                }
            return outPix;
        }

        static void Norm(ref double x, ref double y, ref double z)
        {
            double l = Math.Sqrt(x * x + y * y + z * z); x /= l; y /= l; z /= l;
        }

        static int Clamp(double v) { return v < 0 ? 0 : v > 255 ? 255 : (int)v; }

        static void Raster(float x0, float y0, float z0, float x1, float y1, float z1, float x2, float y2, float z2,
                           int col, int[] color, float[] depth, int W, int H, int tid, int[] tbuf)
        {
            float area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0);
            if (Math.Abs(area) < 1e-9f)
            {
                // triangle dégénéré à l'écran : on dessine au moins un point (les très petits triangles restent visibles)
                int ix = (int)x0, iy = (int)y0;
                if (ix >= 0 && iy >= 0 && ix < W && iy < H) { int k = iy * W + ix; if (z0 < depth[k]) { depth[k] = z0; color[k] = col; if (tbuf != null) tbuf[k] = tid; } }
                return;
            }
            int minX = Math.Max(0, (int)Math.Floor(Math.Min(x0, Math.Min(x1, x2))));
            int maxX = Math.Min(W - 1, (int)Math.Ceiling(Math.Max(x0, Math.Max(x1, x2))));
            int minY = Math.Max(0, (int)Math.Floor(Math.Min(y0, Math.Min(y1, y2))));
            int maxY = Math.Min(H - 1, (int)Math.Ceiling(Math.Max(y0, Math.Max(y1, y2))));
            if (minX > maxX || minY > maxY) return;
            float inv = 1f / area;
            for (int y = minY; y <= maxY; y++)
            {
                float py = y + 0.5f;
                for (int x = minX; x <= maxX; x++)
                {
                    float pxv = x + 0.5f;
                    float w0 = ((x1 - pxv) * (y2 - py) - (x2 - pxv) * (y1 - py)) * inv;
                    float w1 = ((x2 - pxv) * (y0 - py) - (x0 - pxv) * (y2 - py)) * inv;
                    float w2 = 1f - w0 - w1;
                    if (w0 < -1e-4f || w1 < -1e-4f || w2 < -1e-4f) continue;
                    float z = w0 * z0 + w1 * z1 + w2 * z2;
                    int k = y * W + x;
                    if (z < depth[k]) { depth[k] = z; color[k] = col; if (tbuf != null) tbuf[k] = tid; }
                }
            }
        }

        // ------------------------------------------------------------------ conversions
        public static Bitmap ToBitmap(int[] pix, int w, int h)
        {
            var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            for (int y = 0; y < h; y++) Marshal.Copy(pix, y * w, bd.Scan0 + y * bd.Stride, w);
            bmp.UnlockBits(bd);
            return bmp;
        }

        /// <summary>Redimensionne une image (PNG intégré) pour tenir dans un carré, centrée, fond transparent.</summary>
        public static int[] FitImage(byte[] png, int size)
        {
            using (var src = new Bitmap(new MemoryStream(png)))
            using (var dst = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(dst))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.CompositingQuality = CompositingQuality.HighQuality;
                    double s = Math.Min((double)size / src.Width, (double)size / src.Height);
                    int w = Math.Max(1, (int)Math.Round(src.Width * s)), h = Math.Max(1, (int)Math.Round(src.Height * s));
                    g.DrawImage(src, (size - w) / 2, (size - h) / 2, w, h);
                }
                var pix = new int[size * size];
                var bd = dst.LockBits(new Rectangle(0, 0, size, size), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                for (int y = 0; y < size; y++) Marshal.Copy(bd.Scan0 + y * bd.Stride, pix, y * size, size);
                dst.UnlockBits(bd);
                return pix;
            }
        }

        /// <summary>Angle de vue : plus plongeant pour les objets plats (plaques, tableaux, lithophanies).</summary>
        public static double PitchFor(MeshModel m)
        {
            float a, b, c, d, e, f;
            m.GetBounds(out a, out b, out c, out d, out e, out f);
            double flat = (f - c) / Math.Max(1e-6, Math.Max(d - a, e - b));
            return flat < 0.08 ? 72 : flat < 0.2 ? 55 : 30;
        }

        public static long EmbeddedAboveBytes = 40L * 1024 * 1024;

        /// <summary>Miniature d'un fichier : image intégrée du 3MF si elle existe, sinon rendu 3D.</summary>
        public static int[] Thumbnail(byte[] data, string ext, int size, bool preferEmbedded)
        {
            bool isZip = data.Length > 4 && data[0] == 0x50 && data[1] == 0x4B;
            // Gros 3MF : l'image intégrée par le slicer est bien plus rapide ; sinon on fait notre propre rendu (couleurs fidèles)
            if (preferEmbedded && isZip && data.Length > EmbeddedAboveBytes)
            {
                var png = MeshModel.ReadEmbeddedThumbnail(data);
                if (png != null)
                {
                    try { return FitImage(png, size); } catch { }
                }
            }
            var m = MeshModel.Load(new MemoryStream(data), ext);
            if (m.TriangleCount == 0 && m.EmbeddedThumbnail != null) return FitImage(m.EmbeddedThumbnail, size);
            return Render(m, size, 35, PitchFor(m));
        }
    }
}
