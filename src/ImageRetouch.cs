// Fenêtre « Retoucher l'image » : recadrage à la souris, luminosité, contraste, saturation, noir et blanc,
// réduction aux couleurs des bobines (ou de la gamme Full Spectrum, ou à N couleurs), aplats simplifiés (effet « vectorisé »)
// et contours. Le résultat devient l'image de référence (envoyée à Claude, couleurs au pinceau) ou le calque photo.
//   MrDuss.exe --retouche entrée.png sortie "#RRGGBB,#RRGGBB,…"   (test : sortie-bobines.png, -contours.png, -nb.png, -8couleurs.png)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Mesh3D;

namespace Viewer3D
{
    /// <summary>Réglages d'une retouche.</summary>
    public sealed class Retouch
    {
        public double Bright, Contrast, Sat = 100;   // -100..100, -100..100, 0..200 %
        public bool Gray;
        public int Reduce;          // 0 : non ; 1 : mes bobines ; 2 : ma gamme Full Spectrum ; 3 : N couleurs
        public int NColors = 8;
        public int Simplify;        // passes de lissage des aplats (0 à 6)
        public int Edges;           // 0 : non ; 1 : contours noirs sur l'image ; 2 : contours seuls (fond blanc)
        public int EdgeWidth = 1;
        public int EdgeLevel = 1;   // 1 : un seul trait (le contour de la découpe) … 10 : beaucoup de traits
        public bool Dither;         // mélange fin des couleurs (tramage) : plus proche de la photo, sans grands aplats
        public int Tone;            // 0 : couleur ; 1 : noir et blanc ; 2 : sépia ; 3 : teinte au choix
        public int ToneRgb = 0x2E6DB4;
        public int LimitN;          // bobines ou gamme : seulement les N teintes les plus utiles (0 = toutes)
    }

    public static class ImageOps
    {
        /// <summary>Photos d'appareil (RAW) : décodées par Windows si l'extension « Raw Image » est installée, sinon par leur aperçu JPEG intégré.</summary>
        public static readonly string[] RawExtensions = { ".cr2", ".cr3", ".nef", ".nrw", ".arw", ".srf", ".sr2", ".dng", ".orf", ".rw2", ".raf", ".pef", ".srw", ".x3f", ".3fr", ".iiq", ".rwl", ".raw" };
        public const string OpenFilter = "Images (JPEG, PNG, SVG, RAW…)|*.svg;*.jpg;*.jpeg;*.jfif;*.png;*.bmp;*.gif;*.webp;*.heic;*.heif;*.tif;*.tiff;*.cr2;*.cr3;*.nef;*.nrw;*.arw;*.srf;*.sr2;*.dng;*.orf;*.rw2;*.raf;*.pef;*.srw;*.x3f;*.3fr;*.iiq;*.rwl;*.raw|Tous les fichiers (*.*)|*.*";

        /// <summary>
        /// Décode JPEG, PNG, WebP, HEIC, TIFF… et les RAW d'appareil photo. Si Windows ne sait pas lire le fichier (RAW sans
        /// extension), on prend le plus grand aperçu JPEG rangé dedans (les RAW en ont presque tous un en pleine taille).
        /// L'orientation de l'appareil (photo prise en hauteur) est respectée.
        /// </summary>
        public static BitmapSource Decode(byte[] data)
        {
            if (SvgImage.IsSvg(data)) return SvgImage.Render(data);   // logo, dessin vectoriel
            BitmapSource best = null; Exception first = null;
            try
            {
                var bf = BitmapFrame.Create(new MemoryStream(data), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                best = Oriented(bf);
            }
            catch (Exception ex) { first = ex; }
            if (best == null || best.PixelWidth * best.PixelHeight < 640 * 480)
            {
                // aperçus JPEG intégrés : FF D8 FF … ; on garde le plus grand
                int tried = 0;
                for (int i = 0; i + 3 < data.Length && tried < 40; i++)
                {
                    if (data[i] != 0xFF || data[i + 1] != 0xD8 || data[i + 2] != 0xFF) continue;
                    tried++;
                    try
                    {
                        var bf = BitmapFrame.Create(new MemoryStream(data, i, data.Length - i), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                        if (bf.PixelWidth >= 16 && bf.PixelHeight >= 16 && (best == null || bf.PixelWidth * bf.PixelHeight > best.PixelWidth * best.PixelHeight)) best = Oriented(bf);
                    }
                    catch { }
                }
            }
            if (best == null) throw new InvalidDataException("format d'image non reconnu" + (first != null ? " (" + first.Message + ")" : ""));
            if (!best.IsFrozen) best.Freeze();
            return best;
        }

        static BitmapSource Oriented(BitmapFrame bf)
        {
            int o = 1;
            try
            {
                var md = bf.Metadata as BitmapMetadata;
                if (md != null)
                {
                    object v = null;
                    foreach (var q in new[] { "System.Photo.Orientation", "/app1/ifd/{ushort=274}" })
                    {
                        try { if (md.ContainsQuery(q)) { v = md.GetQuery(q); if (v != null) break; } } catch { }
                    }
                    if (v != null) o = Convert.ToInt32(v, CultureInfo.InvariantCulture);
                }
            }
            catch { }
            double ang = o == 6 ? 90 : o == 3 ? 180 : o == 8 ? 270 : 0;
            if (ang == 0) return bf;
            var t = new TransformedBitmap(bf, new RotateTransform(ang)); t.Freeze();
            return t;
        }
        public static int[] Pixels(BitmapSource src, out int w, out int h)
        {
            var c = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
            w = c.PixelWidth; h = c.PixelHeight;
            var px = new int[w * h];
            c.CopyPixels(px, w * 4, 0);
            // transparence : posée sur du blanc
            for (int i = 0; i < px.Length; i++)
            {
                int a = (px[i] >> 24) & 255;
                if (a == 255) continue;
                int r = (px[i] >> 16) & 255, g = (px[i] >> 8) & 255, b = px[i] & 255;
                r = (r * a + 255 * (255 - a)) / 255; g = (g * a + 255 * (255 - a)) / 255; b = (b * a + 255 * (255 - a)) / 255;
                px[i] = unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b;
            }
            return px;
        }

        public static BitmapSource ToBitmap(int[] px, int w, int h)
        {
            var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
            bmp.Freeze();
            return bmp;
        }

        public static BitmapSource Scaled(BitmapSource src, int max)
        {
            double sc = Math.Min(1.0, max / (double)Math.Max(src.PixelWidth, src.PixelHeight));
            if (sc >= 1) return src;
            var t = new TransformedBitmap(src, new ScaleTransform(sc, sc)); t.Freeze();
            return t;
        }

        static void Lab(int rgb, out double L, out double A, out double B)
        {
            Func<int, double> lin = c => { double v = c / 255.0; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); };
            double r = lin((rgb >> 16) & 255), g = lin((rgb >> 8) & 255), b = lin(rgb & 255);
            double x = (0.4124 * r + 0.3576 * g + 0.1805 * b) / 0.95047, y = 0.2126 * r + 0.7152 * g + 0.0722 * b, z = (0.0193 * r + 0.1192 * g + 0.9505 * b) / 1.08883;
            Func<double, double> f = t => t > 0.008856 ? Math.Pow(t, 1 / 3.0) : 7.787 * t + 16 / 116.0;
            double fx = f(x), fy = f(y), fz = f(z);
            L = 116 * fy - 16; A = 500 * (fx - fy); B = 200 * (fy - fz);
        }

        static int Clamp(double v) { return v < 0 ? 0 : v > 255 ? 255 : (int)(v + 0.5); }

        /// <summary>Applique la retouche ; scale = taille de l'image par rapport à l'aperçu (lissage et contours suivent).</summary>
        public static int[] Process(int[] src, int w, int h, Retouch s, IList<int> spools, IList<int> range, double scale, out int colors)
        {
            var px = (int[])src.Clone();
            colors = 0;
            // 1. luminosité, contraste, saturation, noir et blanc
            double cf = (100 + s.Contrast) / 100.0; cf *= cf;
            double sat = s.Gray ? 0 : s.Sat / 100.0;
            if (s.Bright != 0 || s.Contrast != 0 || Math.Abs(sat - 1) > 1e-6)
                for (int i = 0; i < px.Length; i++)
                {
                    double r = (px[i] >> 16) & 255, g = (px[i] >> 8) & 255, b = px[i] & 255;
                    double l = 0.299 * r + 0.587 * g + 0.114 * b;
                    r = l + (r - l) * sat; g = l + (g - l) * sat; b = l + (b - l) * sat;
                    r = (r - 128) * cf + 128 + s.Bright * 1.28; g = (g - 128) * cf + 128 + s.Bright * 1.28; b = (b - 128) * cf + 128 + s.Bright * 1.28;
                    px[i] = unchecked((int)0xFF000000) | (Clamp(r) << 16) | (Clamp(g) << 8) | Clamp(b);
                }
            // 1 bis. sépia, ou une seule teinte au choix (les ombres dans la teinte, les lumières vers le blanc)
            if (s.Tone == 2 || s.Tone == 3)
            {
                int tr = (s.ToneRgb >> 16) & 255, tg = (s.ToneRgb >> 8) & 255, tb = s.ToneRgb & 255;
                for (int i = 0; i < px.Length; i++)
                {
                    double r = (px[i] >> 16) & 255, g = (px[i] >> 8) & 255, b = px[i] & 255, R, G, B;
                    if (s.Tone == 2) { R = 0.393 * r + 0.769 * g + 0.189 * b; G = 0.349 * r + 0.686 * g + 0.168 * b; B = 0.272 * r + 0.534 * g + 0.131 * b; }
                    else
                    {
                        double l = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0;
                        if (l < 0.5) { R = tr * l * 2; G = tg * l * 2; B = tb * l * 2; }
                        else { double k = (l - 0.5) * 2; R = tr + (255 - tr) * k; G = tg + (255 - tg) * k; B = tb + (255 - tb) * k; }
                    }
                    px[i] = unchecked((int)0xFF000000) | (Clamp(R) << 16) | (Clamp(G) << 8) | Clamp(B);
                }
            }
            var pre = (int[])px.Clone();   // avant réduction : sert aux contours
            // 2. réduction des couleurs
            List<int> pal = null;
            if (s.Reduce == 1 && spools != null && spools.Count > 0) pal = spools.Select(c => c & 0xFFFFFF).Distinct().ToList();
            else if (s.Reduce == 2 && range != null && range.Count > 0) pal = range.Select(c => c & 0xFFFFFF).Distinct().ToList();
            else if (s.Reduce == 3) pal = ColorAdvisor.DominantColors(px, w, h, Math.Max(2, Math.Min(64, s.NColors)));
            if (s.Gray && pal != null) pal = pal.Select(c => { int l = Clamp(0.299 * ((c >> 16) & 255) + 0.587 * ((c >> 8) & 255) + 0.114 * (c & 255)); return (l << 16) | (l << 8) | l; }).Distinct().ToList();
            if (pal != null && pal.Count > 0)
            {
                Func<List<int>, Func<int, int>> nearestOf = pl =>
                {
                    var labs = pl.Select(c => { double L, A, B; Lab(c, out L, out A, out B); return new[] { L, A, B }; }).ToArray();
                    var cache = new Dictionary<int, int>();
                    return c =>
                    {
                        int best;
                        if (cache.TryGetValue(c, out best)) return best;
                        double L, A, B; Lab(c, out L, out A, out B);
                        double bd = double.MaxValue; best = pl[0];
                        for (int k = 0; k < labs.Length; k++)
                        {
                            double d = (labs[k][0] - L) * (labs[k][0] - L) + (labs[k][1] - A) * (labs[k][1] - A) + (labs[k][2] - B) * (labs[k][2] - B);
                            if (d < bd) { bd = d; best = pl[k]; }
                        }
                        cache[c] = best;
                        return best;
                    };
                };
                var nearest = nearestOf(pal);
                // bobines ou gamme : seulement les N teintes les plus utiles pour cette image
                if ((s.Reduce == 1 || s.Reduce == 2) && s.LimitN >= 2 && s.LimitN < pal.Count)
                {
                    var use = new Dictionary<int, int>();
                    for (int i = 0; i < px.Length; i++) { int b0 = nearest(px[i] & 0xFFFFFF), n0; use.TryGetValue(b0, out n0); use[b0] = n0 + 1; }
                    pal = use.OrderByDescending(kv => kv.Value).Take(s.LimitN).Select(kv => kv.Key).ToList();
                    nearest = nearestOf(pal);
                }
                if (s.Dither)
                {
                    // mélange fin (Floyd-Steinberg, en serpentin) : l'écart de chaque point est reporté sur ses voisins
                    var e = new float[px.Length * 3];
                    for (int i = 0; i < px.Length; i++) { e[i * 3] = (px[i] >> 16) & 255; e[i * 3 + 1] = (px[i] >> 8) & 255; e[i * 3 + 2] = px[i] & 255; }
                    for (int y = 0; y < h; y++)
                    {
                        bool rev = (y & 1) == 1; int dir = rev ? -1 : 1;
                        for (int xi = 0; xi < w; xi++)
                        {
                            int x = rev ? w - 1 - xi : xi, i = y * w + x;
                            int R = Clamp(e[i * 3]), G = Clamp(e[i * 3 + 1]), B = Clamp(e[i * 3 + 2]);
                            int best = nearest((R << 16) | (G << 8) | B);
                            px[i] = unchecked((int)0xFF000000) | best;
                            float er = (R - ((best >> 16) & 255)) * 0.85f, eg = (G - ((best >> 8) & 255)) * 0.85f, eb = (B - (best & 255)) * 0.85f;
                            Action<int, int, float> push = (xx, yy, f) =>
                            {
                                if (xx < 0 || xx >= w || yy >= h) return;
                                int j = (yy * w + xx) * 3; e[j] += er * f; e[j + 1] += eg * f; e[j + 2] += eb * f;
                            };
                            push(x + dir, y, 7f / 16); push(x - dir, y + 1, 3f / 16); push(x, y + 1, 5f / 16); push(x + dir, y + 1, 1f / 16);
                        }
                    }
                }
                else
                {
                    for (int i = 0; i < px.Length; i++) px[i] = unchecked((int)0xFF000000) | nearest(px[i] & 0xFFFFFF);
                    // 3. aplats : chaque point prend la couleur la plus fréquente autour de lui (taches et bruit effacés)
                    int passes = (int)Math.Round(s.Simplify * scale);
                    for (int p = 0; p < passes; p++) px = ModeFilter(px, w, h);
                }
            }
            var used = new HashSet<int>();
            foreach (int c in px) { used.Add(c); if (used.Count > 512) break; }
            colors = used.Count;
            // 4. contours : 1 = un seul trait (le contour de la découpe), puis de plus en plus de traits ; épaisseur à part
            if (s.Edges > 0)
            {
                var edge = EdgeMask(pre, w, h, s.EdgeLevel, Math.Max(1, (int)Math.Round(s.EdgeWidth * scale)), pal != null && !s.Dither ? px : null);
                int ink = unchecked((int)0xFF151515), paper = unchecked((int)0xFFFFFFFF);
                for (int i = 0; i < px.Length; i++)
                    px[i] = edge[i] ? ink : s.Edges == 2 ? paper : px[i];
                if (s.Edges == 2) colors = 2;
            }
            return px;
        }

        /// <summary>
        /// Traits de l'image. Niveau 1 : seulement le contour du sujet (là où il touche le fond, couleur du bord de l'image) ;
        /// niveaux 2 à 10 : en plus les traits intérieurs, de plus en plus nombreux. width = épaisseur en points.
        /// flats (image en aplats) : à partir du niveau 8, les frontières entre aplats aussi.
        /// </summary>
        public static bool[] EdgeMask(int[] px, int w, int h, int level, int width, int[] flats = null)
        {
            level = Math.Max(1, Math.Min(10, level));
            var edge = new bool[w * h];
            // contour du sujet : le fond est la couleur la plus fréquente sur le bord, gagnée de proche en proche
            var bg = Background(px, w, h); int nbg = bg.Count(b => b);
            bool sil = nbg > px.Length * 0.03 && nbg < px.Length * 0.97; var silm = new bool[w * h];
            if (sil)
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        if (bg[i]) continue;
                        if ((x > 0 && bg[i - 1]) || (x + 1 < w && bg[i + 1]) || (y > 0 && bg[i - w]) || (y + 1 < h && bg[i + w])) silm[i] = true;
                    }
            {
                var lum = new double[w * h];
                for (int i = 0; i < px.Length; i++) lum[i] = 0.299 * ((px[i] >> 16) & 255) + 0.587 * ((px[i] >> 8) & 255) + 0.114 * (px[i] & 255);
                // léger flou : les textures (tissu, poils) ne font pas de faux traits
                var bl = (double[])lum.Clone();
                for (int y = 1; y < h - 1; y++)
                    for (int x = 1; x < w - 1; x++)
                    {
                        int i = y * w + x;
                        bl[i] = (lum[i - w - 1] + 2 * lum[i - w] + lum[i - w + 1] + 2 * lum[i - 1] + 4 * lum[i] + 2 * lum[i + 1] + lum[i + w - 1] + 2 * lum[i + w] + lum[i + w + 1]) / 16;
                    }
                lum = bl;
                // traits comme un dessin vectoriel (SVG) : une ligne fine au milieu de chaque bord marqué, pas le cadre de l'image
                double thr = 620 - (level - 1) * 56;   // niveau 1 : les traits principaux ; 10 : beaucoup de traits
                var mag = new double[w * h]; var dir = new byte[w * h];
                for (int y = 1; y < h - 1; y++)
                    for (int x = 1; x < w - 1; x++)
                    {
                        int i = y * w + x;
                        double gx = lum[i - w + 1] + 2 * lum[i + 1] + lum[i + w + 1] - lum[i - w - 1] - 2 * lum[i - 1] - lum[i + w - 1];
                        double gy = lum[i + w - 1] + 2 * lum[i + w] + lum[i + w + 1] - lum[i - w - 1] - 2 * lum[i - w] - lum[i - w + 1];
                        mag[i] = Math.Sqrt(gx * gx + gy * gy);
                        double ax = Math.Abs(gx), ay = Math.Abs(gy);
                        dir[i] = (byte)(ay <= ax * 0.414 ? 0 : ax <= ay * 0.414 ? 1 : gx * gy > 0 ? 2 : 3);
                    }
                var ln = new bool[w * h];
                for (int y = 2; y < h - 2; y++)
                    for (int x = 2; x < w - 2; x++)
                    {
                        int i = y * w + x; double mg = mag[i];
                        if (mg <= thr) continue;
                        int o = dir[i] == 0 ? 1 : dir[i] == 1 ? w : dir[i] == 2 ? w + 1 : w - 1;
                        if (mg >= mag[i - o] && mg >= mag[i + o]) ln[i] = true;
                    }
                // contour du sujet : gardé seulement là où il y a un vrai bord (pas dans un fond dégradé)
                if (sil)
                    for (int i = 0; i < ln.Length; i++)
                        if (silm[i] && mag[i] > 90) ln[i] = true;
                // petits bouts isolés effacés : des traits nets
                int minLen = 3 + (10 - level) * 2;
                var seen = new bool[w * h]; var comp = new List<int>(); var q = new Queue<int>();
                for (int s0 = 0; s0 < ln.Length; s0++)
                {
                    if (!ln[s0] || seen[s0]) continue;
                    comp.Clear(); q.Enqueue(s0); seen[s0] = true;
                    while (q.Count > 0)
                    {
                        int i = q.Dequeue(); comp.Add(i); int x = i % w, y = i / w;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int xx = x + dx, yy = y + dy; if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                                int j = yy * w + xx; if (ln[j] && !seen[j]) { seen[j] = true; q.Enqueue(j); }
                            }
                    }
                    if (comp.Count >= minLen) foreach (int i in comp) edge[i] = true;
                }
            }
            if (flats != null && level >= 8)
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        if ((x + 1 < w && flats[i + 1] != flats[i]) || (y + 1 < h && flats[i + w] != flats[i])) edge[i] = true;
                    }
            if (width > 1) edge = Dilate(edge, w, h, width - 1);
            return edge;
        }

        /// <summary>Fond de l'image : la couleur la plus fréquente sur le bord, et tout ce qui la touche de proche en proche.</summary>
        public static bool[] Background(int[] px, int w, int h)
        {
            var cnt = new Dictionary<int, int>();
            Action<int> add = c => { int k = (((c >> 20) & 15) << 8) | (((c >> 12) & 15) << 4) | ((c >> 4) & 15), n; cnt.TryGetValue(k, out n); cnt[k] = n + 1; };
            for (int x = 0; x < w; x++) { add(px[x]); add(px[(h - 1) * w + x]); }
            for (int y = 0; y < h; y++) { add(px[y * w]); add(px[y * w + w - 1]); }
            int key = cnt.OrderByDescending(kv => kv.Value).First().Key;
            int br = ((key >> 8) & 15) * 16 + 8, bgc = ((key >> 4) & 15) * 16 + 8, bb = (key & 15) * 16 + 8;
            Func<int, bool> near = i => { int c = px[i]; int dr = ((c >> 16) & 255) - br, dg = ((c >> 8) & 255) - bgc, db = (c & 255) - bb; return dr * dr + dg * dg + db * db < 46 * 46; };
            var m = new bool[w * h]; var q = new Queue<int>();
            Action<int> seed = i => { if (!m[i] && near(i)) { m[i] = true; q.Enqueue(i); } };
            for (int x = 0; x < w; x++) { seed(x); seed((h - 1) * w + x); }
            for (int y = 0; y < h; y++) { seed(y * w); seed(y * w + w - 1); }
            while (q.Count > 0)
            {
                int i = q.Dequeue(), x = i % w, y = i / w;
                if (x > 0) seed(i - 1); if (x + 1 < w) seed(i + 1); if (y > 0) seed(i - w); if (y + 1 < h) seed(i + w);
            }
            return m;
        }

        static int[] ModeFilter(int[] px, int w, int h)
        {
            var o = (int[])px.Clone();
            var cnt = new Dictionary<int, int>();
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                {
                    int i = y * w + x;
                    cnt.Clear();
                    int bestC = px[i], bestN = 0;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int c = px[i + dy * w + dx], n;
                            cnt.TryGetValue(c, out n); n++; cnt[c] = n;
                            if (n > bestN) { bestN = n; bestC = c; }
                        }
                    if (bestN >= 5) o[i] = bestC;
                }
            return o;
        }

        static bool[] Dilate(bool[] e, int w, int h, int r)
        {
            var o = new bool[e.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (!e[y * w + x]) continue;
                    for (int dy = -r; dy <= r; dy++)
                    {
                        int yy = y + dy; if (yy < 0 || yy >= h) continue;
                        for (int dx = -r; dx <= r; dx++)
                        {
                            int xx = x + dx; if (xx < 0 || xx >= w) continue;
                            o[yy * w + xx] = true;
                        }
                    }
                }
            return o;
        }

        /// <summary>Test de la fenêtre : ouverte hors écran avec quelques réglages, puis rendue en PNG.</summary>
        public static int TestWindow(string input, string png, string spools)
        {
            try
            {
                BitmapSource src;
                src = Decode(File.ReadAllBytes(input));
                var sp = new List<int>();
                foreach (var part in (spools ?? "").Split(',')) { int rgb; if (MachineStore.TryHex(part.Trim(), out rgb)) sp.Add(rgb); }
                var m = new Machine { Name = "test" };
                foreach (int c in sp) m.Spools.Add(new Spool(c, MachineStore.AutoName(c)));
                var range = sp.Count >= 2 ? FullSpectrum.Palette(m).Select(r => r.Rgb).ToList() : sp;
                var w = new ImageRetouchWindow(src, System.IO.Path.GetFileName(input), sp, range, "Snapmaker U1 #2", null, null)
                { WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000, ShowInTaskbar = false, ShowActivated = false };
                w.Show();
                w.TestSettings();
                w.UpdateLayout();
                var el = (FrameworkElement)w.Content;
                var rtb = new RenderTargetBitmap((int)el.ActualWidth, (int)el.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen()) { dc.DrawRectangle(w.Background, null, new Rect(0, 0, el.ActualWidth, el.ActualHeight)); dc.DrawRectangle(new VisualBrush(el), null, new Rect(0, 0, el.ActualWidth, el.ActualHeight)); }
                rtb.Render(dv);
                var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
                using (var fs = File.Create(png)) enc.Save(fs);
                if (Environment.GetEnvironmentVariable("MRDUSS_TEXTES") == "1") try { Lang.Dump(w, System.IO.Path.ChangeExtension(png, ".textes.txt")); } catch { }
                w.Close();
                return 0;
            }
            catch (Exception ex) { File.WriteAllText(System.IO.Path.ChangeExtension(png, ".txt"), "ERREUR : " + ex, System.Text.Encoding.UTF8); return 1; }
        }

        /// <summary>Test sans fenêtre : quelques retouches d'une image, en PNG.</summary>
        public static int Test(string input, string outPrefix, string spools)
        {
            try
            {
                BitmapSource src;
                src = Decode(File.ReadAllBytes(input));
                src = Scaled(src, 1024);
                int w, h; var px = Pixels(src, out w, out h);
                var sp = new List<int>();
                foreach (var part in (spools ?? "").Split(',')) { int rgb; if (MachineStore.TryHex(part.Trim(), out rgb)) sp.Add(rgb); }
                var m = new Machine { Name = "test" };
                foreach (int c in sp) m.Spools.Add(new Spool(c, MachineStore.AutoName(c)));
                var range = sp.Count >= 2 ? FullSpectrum.Palette(m).Select(r => r.Rgb).ToList() : sp;
                var log = new List<string>();
                Action<string, Retouch> run = (name, s) =>
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew(); int n;
                    var o = Process(px, w, h, s, sp, range, 1, out n);
                    var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(ToBitmap(o, w, h)));
                    using (var fs = File.Create(outPrefix + "-" + name + ".png")) enc.Save(fs);
                    log.Add(name + " : " + n + " couleurs, " + sw.ElapsedMilliseconds + " ms");
                };
                run("bobines", new Retouch { Reduce = 1, Simplify = 2 });
                run("gamme", new Retouch { Reduce = 2, Simplify = 2, Edges = 1, EdgeWidth = 2 });
                run("8couleurs", new Retouch { Reduce = 3, NColors = 8, Simplify = 3 });
                run("contours", new Retouch { Edges = 2, EdgeWidth = 2, Contrast = 20 });
                run("nb", new Retouch { Gray = true, Contrast = 30 });
                File.WriteAllText(outPrefix + ".txt", w + " x " + h + " ; gamme " + range.Count + " teintes\r\n" + string.Join("\r\n", log), System.Text.Encoding.UTF8);
                return 0;
            }
            catch (Exception ex) { File.WriteAllText(outPrefix + ".txt", "ERREUR : " + ex, System.Text.Encoding.UTF8); return 1; }
        }
    }

    public sealed class ImageRetouchWindow : Window
    {
        const int PreviewMax = 512, FinalMax = 1024;
        static readonly Brush Sub = new SolidColorBrush(Color.FromRgb(0x9A, 0xA3, 0xAE));
        static readonly Brush Text = new SolidColorBrush(Color.FromRgb(0xC9, 0xCE, 0xD6));

        BitmapSource _orig, _src;
        int[] _wpx; int _ww, _wh;
        string _name;
        readonly List<int> _spools, _range;
        readonly Action<BitmapSource, string> _asRef, _asPhoto;
        readonly Image _view = new Image { Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        readonly Canvas _overlay = new Canvas { Background = Brushes.Transparent, Cursor = Cursors.Cross };
        readonly Rectangle _selRect = new Rectangle { Stroke = Brushes.Orange, StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 4, 3 },
                                                       Fill = new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0xA5, 0x00)), Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        readonly TextBlock _info = new TextBlock { Foreground = Sub, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
        Slider _bright, _contrast, _sat, _simplify, _ncolors, _edgeW, _edgeLvl;
        CheckBox _dither; ComboBox _reduce, _edges, _tone; int _toneRgb = 0x2E6DB4; Border _toneSwatch;
        bool _lassoMode; List<Point> _lasso; readonly Polyline _lassoLine = new Polyline { Stroke = Brushes.Orange, StrokeThickness = 2, IsHitTestVisible = false };
        Point? _dragStart; Rect _sel = Rect.Empty;   // sélection, en fraction de l'image affichée
        bool _ready;

        public ImageRetouchWindow(BitmapSource src, string name, IList<int> spools, IList<int> range, string machineName,
                                  Action<BitmapSource, string> asRef, Action<BitmapSource, string> asPhoto, string refLabel = null)
        {
            _orig = src; _src = src; _name = name ?? "image";
            _spools = spools != null ? spools.ToList() : new List<int>();
            _range = range != null ? range.ToList() : new List<int>();
            _asRef = asRef; _asPhoto = asPhoto;
            Title = "Retoucher l'image — « " + _name + " »";
            Width = 1040; Height = 720; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x25, 0x2A, 0x31));
            Resources.Add(typeof(Button), ViewerWindow.ButtonStyle());

            var root = new DockPanel { Margin = new Thickness(12) };
            // réglages à droite
            var side = new StackPanel { Width = 300, Margin = new Thickness(12, 0, 0, 0) };
            Func<string, TextBlock> head = t => new TextBlock { Text = t, Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 4) };
            Func<string, double, double, double, Slider> slider = (label, min, max, val) =>
            {
                var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
                var lb = new TextBlock { Text = label, Foreground = Text, Width = 96, VerticalAlignment = VerticalAlignment.Center };
                var vb = new TextBlock { Foreground = Sub, Width = 36, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                var sl = new Slider { Minimum = min, Maximum = max, Value = val, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center, IsSnapToTickEnabled = true, TickFrequency = 1 };
                vb.Text = val.ToString("0", CultureInfo.InvariantCulture);
                sl.ValueChanged += delegate { vb.Text = sl.Value.ToString("0", CultureInfo.InvariantCulture); Refresh(); };
                DockPanel.SetDock(lb, Dock.Left); DockPanel.SetDock(vb, Dock.Right);
                row.Children.Add(lb); row.Children.Add(vb); row.Children.Add(sl);
                side.Children.Add(row);
                return sl;
            };
            var open = new Button { Content = "Ouvrir une autre image (JPEG, PNG, RAW…)…", HorizontalAlignment = HorizontalAlignment.Left,
                                    ToolTip = "JPEG, PNG, WebP, HEIC, TIFF et photos RAW d'appareil (CR2, CR3, NEF, ARW, DNG, ORF, RW2, RAF…)" };
            open.Click += delegate { OpenOther(); };
            side.Children.Add(open);
            side.Children.Add(head("Recadrage"));
            side.Children.Add(new TextBlock { Text = "Glisse sur l'image pour choisir la partie à garder.", Foreground = Sub, FontSize = 11, TextWrapping = TextWrapping.Wrap });
            var crop = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            var bCrop = new Button { Content = "Recadrer", Margin = new Thickness(0, 0, 6, 0) }; bCrop.Click += delegate { CropToSelection(); };
            var bFull = new Button { Content = "Image entière" }; bFull.Click += delegate { _src = _orig; _sel = Rect.Empty; LoadWorking(); };
            var bLasso = new System.Windows.Controls.Primitives.ToggleButton { Content = "✎ Détourer à main levée", Margin = new Thickness(0, 4, 6, 0), Padding = new Thickness(8, 3, 8, 3),
                                    ToolTip = "Entoure à la souris exactement ce que tu veux garder (un visage, un personnage…), puis « Garder la partie détourée » : le reste devient blanc." };
            bLasso.Checked += delegate { _lassoMode = true; _overlay.Cursor = Cursors.Pen; _sel = Rect.Empty; DrawSel(); _info.Text = "Entoure la partie à garder en maintenant le bouton gauche."; };
            bLasso.Unchecked += delegate { _lassoMode = false; _overlay.Cursor = Cursors.Cross; };
            var bKeep = new Button { Content = "Garder la partie détourée", Margin = new Thickness(0, 4, 0, 0) }; bKeep.Click += delegate { KeepLasso(); bLasso.IsChecked = false; };
            crop.Children.Add(bCrop); crop.Children.Add(bFull); crop.Children.Add(bLasso); crop.Children.Add(bKeep);
            side.Children.Add(crop);

            side.Children.Add(head("Lumière et couleurs"));
            _bright = slider("Luminosité", -100, 100, 0);
            _contrast = slider("Contraste", -100, 100, 0);
            _sat = slider("Saturation %", 0, 200, 100);
            // rendu : couleur, noir et blanc, sépia, ou une seule teinte au choix (fenêtre de couleurs)
            var toneRow = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
            var toneLbl = new TextBlock { Text = "Rendu", Foreground = Text, Width = 96, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(toneLbl, Dock.Left); toneRow.Children.Add(toneLbl);
            _toneSwatch = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(4), Margin = new Thickness(6, 0, 0, 0), BorderBrush = Brushes.White, BorderThickness = new Thickness(1),
                                       Background = new SolidColorBrush(Color.FromRgb(0x2E, 0x6D, 0xB4)), Visibility = Visibility.Collapsed, Cursor = Cursors.Hand, ToolTip = "Changer la teinte" };
            _toneSwatch.MouseLeftButtonUp += delegate { PickTone(); };
            DockPanel.SetDock(_toneSwatch, Dock.Right); toneRow.Children.Add(_toneSwatch);
            _tone = new ComboBox();
            _tone.Items.Add("Couleur"); _tone.Items.Add("Noir et blanc"); _tone.Items.Add("Sépia"); _tone.Items.Add("Teinte au choix…");
            _tone.SelectedIndex = 0;
            _tone.SelectionChanged += delegate { if (_ready && _tone.SelectedIndex == 3) PickTone(); _toneSwatch.Visibility = _tone.SelectedIndex == 3 ? Visibility.Visible : Visibility.Collapsed; Refresh(); };
            toneRow.Children.Add(_tone);
            side.Children.Add(toneRow);

            side.Children.Add(head("Couleurs pour l'impression"));
            _reduce = new ComboBox { Margin = new Thickness(0, 0, 0, 4) };
            _reduce.Items.Add("Couleurs de la photo (inchangées)");
            _reduce.Items.Add("Mes bobines" + (machineName != null ? " (" + machineName + ", " + _spools.Count + ")" : " (" + _spools.Count + ")"));
            _reduce.Items.Add("Ma gamme Full Spectrum (" + _range.Count + " teintes)");
            _reduce.Items.Add("Nombre de couleurs au choix");
            _reduce.SelectedIndex = 0;
            _reduce.ToolTip = "Ramène chaque point de l'image à la couleur la plus proche : tes bobines, toutes les teintes de ta gamme Full Spectrum, ou les N couleurs principales de l'image.";
            _reduce.SelectionChanged += delegate
            {
                // nombre de couleurs : toutes les teintes de la gamme (ou des bobines) au départ, puis moins si tu veux
                bool was = _ready; _ready = false;
                int k = _reduce.SelectedIndex, all = k == 1 ? _spools.Count : k == 2 ? _range.Count : 39;
                _ncolors.Maximum = Math.Max(2, all);
                _ncolors.Value = k == 3 ? 8 : _ncolors.Maximum;
                _ready = was; Refresh();
            };
            side.Children.Add(_reduce);
            _ncolors = slider("Couleurs (N)", 2, Math.Max(39, _range.Count), 8);
            _ncolors.ToolTip = "Nombre de couleurs gardées : avec ta gamme Full Spectrum, jusqu'à toutes ses teintes (les plus utiles pour cette image d'abord).";
            _dither = new CheckBox { Content = new TextBlock { Text = "Mélange fin des couleurs (plus précis, proche de la photo)", Foreground = Text, TextWrapping = TextWrapping.Wrap }, Margin = new Thickness(0, 4, 0, 2), IsChecked = true,
                                     ToolTip = "Les points de couleur se mélangent comme sur une photo imprimée : un visage reste reconnaissable, sans grandes taches." };
            _dither.Checked += delegate { Refresh(); }; _dither.Unchecked += delegate { Refresh(); };
            side.Children.Add(_dither);
            _simplify = slider("Aplats", 0, 6, 2);
            _simplify.ToolTip = "Lisse les zones de couleur (effet « vectorisé ») : efface les petites taches, garde des formes nettes.";

            side.Children.Add(head("Contours"));
            _edges = new ComboBox { Margin = new Thickness(0, 0, 0, 4) };
            _edges.Items.Add("Pas de contours"); _edges.Items.Add("Contours noirs sur l'image"); _edges.Items.Add("Contours seuls (dessin au trait)");
            _edges.SelectedIndex = 0;
            _edges.ToolTip = "Trace les limites entre les zones (yeux, bouche, cheveux…) : utile pour peindre les contours au crayon, ou pour un dessin au trait.";
            _edges.SelectionChanged += delegate { Refresh(); };
            side.Children.Add(_edges);
            _edgeLvl = slider("Traits", 1, 10, 1);
            _edgeLvl.ToolTip = "1 : un seul trait, le contour du sujet (la découpe). Vers la droite : de plus en plus de traits (yeux, bouche, plis…).";
            _edgeW = slider("Épaisseur trait", 1, 8, 1);
            _edgeW.ToolTip = "Épaisseur du trait, de fin à épais (pas la hauteur) : ex. une ou deux couches imprimées pour un t-shirt.";

            var reset = new Button { Content = "Remettre les réglages à zéro", Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
            reset.Click += delegate
            {
                _ready = false;
                _bright.Value = 0; _contrast.Value = 0; _sat.Value = 100; _tone.SelectedIndex = 0; _reduce.SelectedIndex = 0; _ncolors.Value = 8; _simplify.Value = 2; _edges.SelectedIndex = 0; _edgeW.Value = 1; _edgeLvl.Value = 1; _dither.IsChecked = true;
                _ready = true; Refresh();
            };
            side.Children.Add(reset);
            side.Children.Add(_info);
            var sideScroll = new ScrollViewer { Content = side, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            DockPanel.SetDock(sideScroll, Dock.Right);

            // boutons du bas
            var btns = new WrapPanel { Margin = new Thickness(0, 10, 0, 0), HorizontalAlignment = HorizontalAlignment.Right };
            Func<string, string, Action, Button> btn = (t, tip, a) => { var b = new Button { Content = t, ToolTip = tip, Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(12, 6, 12, 6) }; b.Click += delegate { a(); }; btns.Children.Add(b); return b; };
            var bRef = btn(refLabel ?? "Utiliser comme image de référence", refLabel != null ? null : "Remplace l'image de référence : envoyée à Claude à la prochaine proposition, et ses couleurs vont dans le pinceau.", () => Finish(_asRef));
            bRef.Background = new SolidColorBrush(Color.FromRgb(0x1F, 0x6F, 0xB2));
            var bPhoto = btn("Calquer sur le modèle", "Pose l'image retouchée par-dessus la vue 3D, puis « Appliquer la photo » colorie le modèle.", () => Finish(_asPhoto));
            if (asPhoto == null && refLabel != null) bPhoto.Visibility = Visibility.Collapsed;
            btn("Enregistrer l'image…", "Enregistre l'image retouchée en PNG.", SaveAs);
            btn("Fermer", null, Close);
            DockPanel.SetDock(btns, Dock.Bottom);

            // aperçu
            var holder = new Grid { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            holder.Children.Add(_view);
            _overlay.Children.Add(_selRect);
            holder.Children.Add(_overlay);
            var frame = new Border { Background = new SolidColorBrush(Color.FromRgb(0x1A, 0x1E, 0x23)), CornerRadius = new CornerRadius(6), Padding = new Thickness(8), Child = holder };
            _overlay.Children.Add(_lassoLine);
            _overlay.MouseLeftButtonDown += (o, e) =>
            {
                _dragStart = e.GetPosition(_overlay); _overlay.CaptureMouse();
                if (_lassoMode) { _lasso = new List<Point> { _dragStart.Value }; _lassoLine.Points.Clear(); _lassoLine.Points.Add(_dragStart.Value); }
                else UpdateSel(_dragStart.Value);
            };
            _overlay.MouseMove += (o, e) =>
            {
                if (_dragStart == null) return;
                if (_lassoMode && _lasso != null) { var p = e.GetPosition(_overlay); _lasso.Add(p); _lassoLine.Points.Add(p); }
                else UpdateSel(e.GetPosition(_overlay));
            };
            _overlay.MouseLeftButtonUp += (o, e) =>
            {
                if (_dragStart == null) return;
                if (_lassoMode && _lasso != null) { if (_lasso.Count > 2) _lassoLine.Points.Add(_lasso[0]); }
                else UpdateSel(e.GetPosition(_overlay));
                _dragStart = null; _overlay.ReleaseMouseCapture();
            };
            _view.SizeChanged += delegate { DrawSel(); };

            root.Children.Add(btns);
            root.Children.Add(sideScroll);
            root.Children.Add(frame);
            Content = root;
            _ready = true;
            LoadWorking();
        }

        /// <summary>Test : sélection, gamme Full Spectrum, aplats et contours.</summary>
        internal void TestSettings()
        {
            _reduce.SelectedIndex = 2; _simplify.Value = 2; _edges.SelectedIndex = 1; _contrast.Value = 15; _edgeLvl.Value = 3;
            _sel = new Rect(0.1, 0.05, 0.8, 0.5); UpdateLayout(); DrawSel();
        }

        void LoadWorking()
        {
            var small = ImageOps.Scaled(_src, PreviewMax);
            _wpx = ImageOps.Pixels(small, out _ww, out _wh);
            _selRect.Visibility = Visibility.Collapsed; _sel = Rect.Empty;
            Refresh();
        }

        Retouch Current()
        {
            return new Retouch
            {
                Bright = _bright.Value, Contrast = _contrast.Value, Sat = _sat.Value, Gray = _tone.SelectedIndex == 1, Tone = _tone.SelectedIndex, ToneRgb = _toneRgb,
                Reduce = _reduce.SelectedIndex, NColors = (int)_ncolors.Value, Simplify = (int)_simplify.Value,
                LimitN = _reduce.SelectedIndex == 1 || _reduce.SelectedIndex == 2 ? (int)_ncolors.Value : 0, Dither = _dither.IsChecked == true,
                Edges = _edges.SelectedIndex, EdgeWidth = (int)_edgeW.Value, EdgeLevel = (int)_edgeLvl.Value
            };
        }

        void Refresh()
        {
            if (!_ready || _wpx == null) return;
            var s = Current();
            _ncolors.IsEnabled = s.Reduce > 0;
            _simplify.IsEnabled = s.Reduce > 0 && !s.Dither;
            _dither.IsEnabled = s.Reduce > 0;
            _edgeW.IsEnabled = _edgeLvl.IsEnabled = s.Edges > 0;
            int n;
            var o = ImageOps.Process(_wpx, _ww, _wh, s, _spools, _range, 1, out n);
            _view.Source = ImageOps.ToBitmap(o, _ww, _wh);
            _view.MaxWidth = 680; _view.MaxHeight = 560;
            _info.Text = _src.PixelWidth + " × " + _src.PixelHeight + " px" + (_src != _orig ? " (recadrée)" : "") + " · " + (n > 512 ? "plus de 500" : n.ToString(CultureInfo.InvariantCulture)) + " couleurs" +
                         (s.Reduce == 1 && _spools.Count == 0 ? "\nAucune bobine : choisis d'abord une machine." : "") +
                         (s.Reduce == 2 && _range.Count == 0 ? "\nPas de gamme : il faut une machine avec au moins 2 bobines." : "");
        }

        void UpdateSel(Point p)
        {
            if (_dragStart == null || _overlay.ActualWidth < 1) return;
            double w = _overlay.ActualWidth, h = _overlay.ActualHeight;
            var a = _dragStart.Value;
            double x0 = Math.Max(0, Math.Min(a.X, p.X)) / w, y0 = Math.Max(0, Math.Min(a.Y, p.Y)) / h;
            double x1 = Math.Min(w, Math.Max(a.X, p.X)) / w, y1 = Math.Min(h, Math.Max(a.Y, p.Y)) / h;
            _sel = x1 - x0 > 0.02 && y1 - y0 > 0.02 ? new Rect(x0, y0, x1 - x0, y1 - y0) : Rect.Empty;
            DrawSel();
        }

        void DrawSel()
        {
            if (_sel.IsEmpty) { _selRect.Visibility = Visibility.Collapsed; return; }
            double w = _overlay.ActualWidth, h = _overlay.ActualHeight;
            Canvas.SetLeft(_selRect, _sel.X * w); Canvas.SetTop(_selRect, _sel.Y * h);
            _selRect.Width = _sel.Width * w; _selRect.Height = _sel.Height * h;
            _selRect.Visibility = Visibility.Visible;
        }

        /// <summary>Teinte au choix : les bobines, la gamme Full Spectrum et quelques teintes classiques.</summary>
        void PickTone()
        {
            var w = new Window { Title = "Teinte au choix", Owner = this, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize,
                                 WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = new SolidColorBrush(Color.FromRgb(0x25, 0x2A, 0x31)) };
            var sp = new StackPanel { Margin = new Thickness(12), MaxWidth = 420 };
            Action<string, IEnumerable<int>> row = (title, list) =>
            {
                var l = list.Select(c => c & 0xFFFFFF).Distinct().ToList(); if (l.Count == 0) return;
                sp.Children.Add(new TextBlock { Text = title, Foreground = Brushes.White, Margin = new Thickness(0, 6, 0, 4) });
                var wp = new WrapPanel();
                foreach (int c0 in l)
                {
                    int c = c0;
                    var b = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 0, 5, 5), Cursor = Cursors.Hand, BorderBrush = Brushes.White,
                                         BorderThickness = new Thickness(c == _toneRgb ? 3 : 1), Background = new SolidColorBrush(Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c)),
                                         ToolTip = MachineStore.ColorWord(c) };
                    b.MouseLeftButtonUp += delegate { _toneRgb = c; _toneSwatch.Background = b.Background; w.Close(); Refresh(); };
                    wp.Children.Add(b);
                }
                sp.Children.Add(wp);
            };
            row("Mes bobines", _spools);
            row("Ma gamme Full Spectrum", _range);
            row("Teintes classiques", new[] { 0x2E6DB4, 0x1B4F8A, 0x2E8B57, 0x8B1E3F, 0xB22222, 0x6A3D9A, 0x8B5A2B, 0xC07A2C, 0x37474F, 0x00838F });
            w.Content = sp; w.ShowDialog();
        }

        /// <summary>Détourage : seul l'intérieur du tracé est gardé (le reste en blanc), recadré au plus près.</summary>
        void KeepLasso()
        {
            if (_lasso == null || _lasso.Count < 3 || _overlay.ActualWidth < 1) { _info.Text = "Clique d'abord sur « ✎ Détourer à main levée » et entoure la partie à garder."; return; }
            double ow = _overlay.ActualWidth, oh = _overlay.ActualHeight;
            int W, H; var px = ImageOps.Pixels(_src, out W, out H);
            var poly = _lasso.Select(p => new Point(Math.Max(0, Math.Min(1, p.X / ow)) * W, Math.Max(0, Math.Min(1, p.Y / oh)) * H)).ToList();
            int x0 = Math.Max(0, (int)poly.Min(p => p.X)), x1 = Math.Min(W - 1, (int)Math.Ceiling(poly.Max(p => p.X)));
            int y0 = Math.Max(0, (int)poly.Min(p => p.Y)), y1 = Math.Min(H - 1, (int)Math.Ceiling(poly.Max(p => p.Y)));
            int cw = x1 - x0 + 1, ch = y1 - y0 + 1;
            if (cw < 8 || ch < 8) { _info.Text = "Partie détourée trop petite."; return; }
            var o = new int[cw * ch];
            for (int i = 0; i < o.Length; i++) o[i] = unchecked((int)0xFFFFFFFF);
            var xs = new List<double>();
            for (int y = y0; y <= y1; y++)
            {
                double yc = y + 0.5; xs.Clear();
                for (int k = 0; k < poly.Count; k++)
                {
                    var a = poly[k]; var b = poly[(k + 1) % poly.Count];
                    if ((a.Y <= yc && b.Y > yc) || (b.Y <= yc && a.Y > yc)) xs.Add(a.X + (yc - a.Y) / (b.Y - a.Y) * (b.X - a.X));
                }
                xs.Sort();
                for (int k = 0; k + 1 < xs.Count; k += 2)
                    for (int x = Math.Max(x0, (int)Math.Ceiling(xs[k] - 0.5)); x <= Math.Min(x1, (int)Math.Floor(xs[k + 1] - 0.5)); x++)
                        o[(y - y0) * cw + (x - x0)] = px[y * W + x];
            }
            var bmp = ImageOps.ToBitmap(o, cw, ch); bmp.Freeze();
            _src = bmp; _lasso = null; _lassoLine.Points.Clear();
            LoadWorking();
        }

        void CropToSelection()
        {
            if (_sel.IsEmpty) { _info.Text = "Glisse d'abord sur l'image pour choisir la partie à garder."; return; }
            int x = (int)(_sel.X * _src.PixelWidth), y = (int)(_sel.Y * _src.PixelHeight);
            int w = Math.Max(8, Math.Min(_src.PixelWidth - x, (int)(_sel.Width * _src.PixelWidth))), h = Math.Max(8, Math.Min(_src.PixelHeight - y, (int)(_sel.Height * _src.PixelHeight)));
            var c = new CroppedBitmap(_src, new Int32Rect(x, y, w, h)); c.Freeze();
            _src = c;
            LoadWorking();
        }

        void OpenOther()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = ImageOps.OpenFilter };
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                Mouse.OverrideCursor = Cursors.Wait;
                BitmapSource b;
                try { b = ImageOps.Decode(File.ReadAllBytes(dlg.FileName)); } finally { Mouse.OverrideCursor = null; }
                _orig = _src = b; _name = System.IO.Path.GetFileName(dlg.FileName);
                Title = "Retoucher l'image — « " + _name + " »";
                LoadWorking();
            }
            catch (Exception ex) { MessageBox.Show(this, "Image illisible : " + ex.Message + (ImageOps.RawExtensions.Contains(System.IO.Path.GetExtension(dlg.FileName).ToLowerInvariant())
                ? "\n\nPour les RAW, installe l'extension gratuite « Raw Image Extension » de Microsoft (Microsoft Store)." : ""), "Mr Duss"); }
        }

        BitmapSource Final()
        {
            var big = ImageOps.Scaled(_src, FinalMax);
            int w, h; var px = ImageOps.Pixels(big, out w, out h);
            double scale = Math.Max(w, h) / (double)Math.Max(_ww, _wh);
            int n;
            return ImageOps.ToBitmap(ImageOps.Process(px, w, h, Current(), _spools, _range, scale, out n), w, h);
        }

        void Finish(Action<BitmapSource, string> a)
        {
            if (a == null) return;
            BitmapSource r;
            Mouse.OverrideCursor = Cursors.Wait;
            try { r = Final(); } finally { Mouse.OverrideCursor = null; }
            a(r, _name + " (retouchée)");
            Close();
        }

        void SaveAs()
        {
            var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "Image PNG (*.png)|*.png", FileName = System.IO.Path.GetFileNameWithoutExtension(_name) + " - retouchée" };
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(Final()));
                using (var fs = File.Create(dlg.FileName)) enc.Save(fs);
                _info.Text = "Image enregistrée : " + dlg.FileName;
            }
            catch (Exception ex) { MessageBox.Show(this, "Impossible d'enregistrer : " + ex.Message, "Mr Duss"); }
        }
    }
}
