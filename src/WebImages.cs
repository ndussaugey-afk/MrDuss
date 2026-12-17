// Images de référence prises sur Internet pour Claude : adresse directe d'une image, ou page web dont on prend
// l'image principale (balise og:image). Rien n'est exécuté : l'image est seulement décodée, réduite et réencodée en JPEG.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;

namespace Mesh3D
{
    public static class WebImages
    {
        const int MaxBytes = 15 * 1024 * 1024;
        const string Agent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36 MrDuss/1.0";

        /// <summary>Télécharge l'image (ou l'image principale de la page) ; null et error si impossible.</summary>
        public static RefImage Fetch(string url, out string error)
        {
            error = null;
            try
            {
                Uri u;
                if (!Uri.TryCreate((url ?? "").Trim(), UriKind.Absolute, out u) || (u.Scheme != "https" && u.Scheme != "http"))
                { error = "adresse invalide (http ou https seulement)"; return null; }
                try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)(3072 | 12288); }
                catch { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; }
                string ctype; Uri final;
                byte[] data = Get(u, out ctype, out final);
                if (LooksLikeImage(data, ctype))
                {
                    byte[] jpeg = ToJpeg(data, 1024);
                    if (jpeg == null) { error = "format d'image non pris en charge (SVG, AVIF…)"; return null; }
                    int side = Side(jpeg);
                    if (side < 200) { error = "image trop petite (" + side + " px, sûrement un logo ou une icône) : donne l'adresse directe d'une vraie photo"; return null; }
                    return new RefImage { Data = jpeg, MediaType = "image/jpeg", SourceUrl = final.ToString(), PageUrl = final.ToString() };
                }
                // page web : image principale (og:image…), sinon les grandes images de la page, la première assez grande
                string html = Encoding.UTF8.GetString(data, 0, Math.Min(data.Length, 3 * 1024 * 1024));
                var cands = MainImages(html);
                if (cands.Count == 0) { error = "aucune image trouvée sur cette page"; return null; }
                string page = final.ToString(); string last = "image de la page illisible";
                foreach (var img in cands.Take(6))
                {
                    Uri iu;
                    if (!Uri.TryCreate(final, WebUtility.HtmlDecode(img), out iu) || (iu.Scheme != "https" && iu.Scheme != "http")) continue;
                    try
                    {
                        Uri f2; byte[] d2 = Get(iu, out ctype, out f2);
                        if (!LooksLikeImage(d2, ctype)) { last = "l'image de la page n'est pas une image lisible"; continue; }
                        byte[] jpeg = ToJpeg(d2, 1024);
                        if (jpeg == null) { last = "format d'image non pris en charge (SVG, AVIF…)"; continue; }
                        if (Side(jpeg) < 200) { last = "images de la page trop petites (logos, icônes)"; continue; }
                        return new RefImage { Data = jpeg, MediaType = "image/jpeg", SourceUrl = f2.ToString(), PageUrl = page };
                    }
                    catch (WebException) { last = "image de la page injoignable"; }
                }
                error = last + " : donne l'adresse directe d'une vraie image";
                return null;
            }
            catch (WebException ex)
            {
                var hr = ex.Response as HttpWebResponse;
                error = hr != null ? "le site a répondu " + (int)hr.StatusCode : "site injoignable (" + ex.Status + ")";
                return null;
            }
            catch (Exception ex) { error = ex.Message; return null; }
        }

        /// <summary>
        /// Image principale du premier article Wikipédia trouvé pour ces mots (français, puis anglais) ; null si rien.
        /// Seuls les mots de la recherche partent sur Internet.
        /// </summary>
        public static RefImage Wiki(string query, out string title)
        {
            title = null;
            if (string.IsNullOrWhiteSpace(query)) return null;
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)(3072 | 12288); }
            catch { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; }
            foreach (var lang in new[] { "fr", "en" })
            {
                try
                {
                    var u = new Uri("https://" + lang + ".wikipedia.org/w/api.php?action=query&format=json&generator=search&gsrlimit=1&prop=pageimages&piprop=thumbnail&pithumbsize=800&gsrsearch=" +
                                    Uri.EscapeDataString(query.Trim()));
                    string ct; Uri fin;
                    string js = Encoding.UTF8.GetString(Get(u, out ct, out fin));
                    var ms = Regex.Match(js, "\"source\":\"([^\"]+)\"");
                    if (!ms.Success) continue;
                    var mt = Regex.Match(js, "\"title\":\"((?:[^\"\\\\]|\\\\.)*)\"");
                    string err;
                    var img = Fetch(Regex.Unescape(ms.Groups[1].Value), out err);
                    if (img == null) continue;
                    title = mt.Success ? Regex.Unescape(mt.Groups[1].Value) : query;
                    img.PageUrl = "https://" + lang + ".wikipedia.org/wiki/" + Uri.EscapeDataString(title.Replace(' ', '_'));
                    img.Caption = "Wikipédia : " + title;
                    return img;
                }
                catch { }
            }
            return null;
        }

        /// <summary>Pixels ARGB de l'image réduite (côté le plus long = maxSide) ; null si illisible.</summary>
        public static int[] Pixels(byte[] data, int maxSide, out int w, out int h)
        {
            w = h = 0;
            try
            {
                using (var ms = new MemoryStream(data))
                using (var src = Image.FromStream(ms))
                {
                    double sc = Math.Min(1.0, (double)maxSide / Math.Max(src.Width, src.Height));
                    w = Math.Max(2, (int)(src.Width * sc)); h = Math.Max(2, (int)(src.Height * sc));
                    using (var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                    {
                        using (var g = Graphics.FromImage(bmp)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.DrawImage(src, 0, 0, w, h); }
                        var bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                        var px = new int[w * h];
                        for (int y = 0; y < h; y++) System.Runtime.InteropServices.Marshal.Copy(bd.Scan0 + y * bd.Stride, px, y * w, w);
                        bmp.UnlockBits(bd);
                        return px;
                    }
                }
            }
            catch { return null; }
        }

        // Wikipédia / Wikimedia demandent un identifiant d'outil honnête (pas de faux navigateur) : sinon réponse 429
        const string ToolAgent = "MrDuss/1.0 (application 3D locale ; images de reference pour la mise en couleur) .NET/4";

        static bool IsWikimedia(Uri u)
        {
            string h = u.Host.ToLowerInvariant();
            return h.EndsWith("wikipedia.org") || h.EndsWith("wikimedia.org") || h.EndsWith("wikidata.org") || h.EndsWith("wiktionary.org");
        }

        static byte[] Get(Uri u, out string contentType, out Uri final)
        {
            try { return GetOnce(u, out contentType, out final); }
            catch (WebException ex)
            {
                var hr = ex.Response as HttpWebResponse;
                if (hr == null || (int)hr.StatusCode != 429) throw;
                // trop de requêtes : un seul nouvel essai après le délai demandé (5 s au plus)
                int wait; if (!int.TryParse(hr.Headers["Retry-After"] ?? "", out wait)) wait = 2;
                System.Threading.Thread.Sleep(Math.Max(1, Math.Min(5, wait)) * 1000);
                return GetOnce(u, out contentType, out final);
            }
        }

        static byte[] GetOnce(Uri u, out string contentType, out Uri final)
        {
            var rq = (HttpWebRequest)WebRequest.Create(u);
            rq.UserAgent = IsWikimedia(u) ? ToolAgent : Agent;
            rq.Accept = "image/avif,image/webp,image/png,image/jpeg,image/*;q=0.9,text/html;q=0.8,*/*;q=0.5";
            rq.Headers["Accept-Language"] = "fr-FR,fr;q=0.9,en;q=0.8";
            rq.Timeout = 20000; rq.ReadWriteTimeout = 20000;
            rq.AllowAutoRedirect = true; rq.MaximumAutomaticRedirections = 5;
            rq.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (var r = (HttpWebResponse)rq.GetResponse())
            using (var s = r.GetResponseStream())
            using (var ms = new MemoryStream())
            {
                contentType = r.ContentType ?? "";
                final = r.ResponseUri ?? u;
                var buf = new byte[65536]; int n;
                while ((n = s.Read(buf, 0, buf.Length)) > 0)
                {
                    ms.Write(buf, 0, n);
                    if (ms.Length > MaxBytes) throw new InvalidOperationException("fichier trop gros");
                }
                return ms.ToArray();
            }
        }

        static bool LooksLikeImage(byte[] d, string ctype)
        {
            if (d == null || d.Length < 16) return false;
            if (d[0] == 0xFF && d[1] == 0xD8) return true;                                   // JPEG
            if (d[0] == 0x89 && d[1] == 0x50 && d[2] == 0x4E && d[3] == 0x47) return true;     // PNG
            if (d[0] == 'G' && d[1] == 'I' && d[2] == 'F') return true;                       // GIF
            if (d[0] == 'R' && d[1] == 'I' && d[2] == 'F' && d[3] == 'F' && d[8] == 'W' && d[9] == 'E' && d[10] == 'B' && d[11] == 'P') return true;
            if (d[0] == 'B' && d[1] == 'M') return true;
            return ctype.StartsWith("image/", StringComparison.OrdinalIgnoreCase) && ctype.IndexOf("svg", StringComparison.OrdinalIgnoreCase) < 0;
        }

        static int Side(byte[] jpeg)
        {
            using (var ms = new MemoryStream(jpeg))
            using (var chk = Image.FromStream(ms)) return Math.Max(chk.Width, chk.Height);
        }

        /// <summary>
        /// Images d'une page, la plus probable d'abord : og:image, twitter:image, image_src, puis les images du contenu
        /// (srcset : la plus grande version), sans logos, icônes ni SVG.
        /// </summary>
        static List<string> MainImages(string html)
        {
            var res = new List<string>();
            Action<string> add = s =>
            {
                if (string.IsNullOrWhiteSpace(s) || s.Length < 5 || s.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) return;
                string low = s.ToLowerInvariant();
                if (low.Contains(".svg") || Regex.IsMatch(low, @"(logo|icon|sprite|avatar|favicon|badge|pixel|blank|spacer)")) return;
                if (!res.Contains(s)) res.Add(s);
            };
            string[] meta =
            {
                "<meta[^>]+property\\s*=\\s*[\"']og:image(?::secure_url|:url)?[\"'][^>]*content\\s*=\\s*[\"']([^\"']+)[\"']",
                "<meta[^>]+content\\s*=\\s*[\"']([^\"']+)[\"'][^>]*property\\s*=\\s*[\"']og:image(?::secure_url|:url)?[\"']",
                "<meta[^>]+name\\s*=\\s*[\"']twitter:image(?::src)?[\"'][^>]*content\\s*=\\s*[\"']([^\"']+)[\"']",
                "<meta[^>]+content\\s*=\\s*[\"']([^\"']+)[\"'][^>]*name\\s*=\\s*[\"']twitter:image(?::src)?[\"']",
                "<link[^>]+rel\\s*=\\s*[\"']image_src[\"'][^>]*href\\s*=\\s*[\"']([^\"']+)[\"']"
            };
            foreach (var p in meta) foreach (Match m in Regex.Matches(html, p, RegexOptions.IgnoreCase)) add(m.Groups[1].Value);
            foreach (Match m in Regex.Matches(html, "<img\\b[^>]*>", RegexOptions.IgnoreCase))
            {
                string tag = m.Value;
                // srcset / data-srcset : la version la plus large
                var ss = Regex.Match(tag, "(?:data-)?srcset\\s*=\\s*[\"']([^\"']+)[\"']", RegexOptions.IgnoreCase);
                if (ss.Success)
                {
                    string best = null; int bw = -1;
                    foreach (var part in ss.Groups[1].Value.Split(','))
                    {
                        var pm = Regex.Match(part.Trim(), @"^(\S+)\s+(\d+)w$");
                        if (pm.Success) { int w = int.Parse(pm.Groups[2].Value); if (w > bw) { bw = w; best = pm.Groups[1].Value; } }
                    }
                    if (best != null) add(best);
                }
                var src = Regex.Match(tag, "\\b(?:data-src|src)\\s*=\\s*[\"']([^\"']+\\.(?:jpe?g|png|webp)(?:[/?][^\"']*)?)[\"']", RegexOptions.IgnoreCase);
                if (!src.Success) continue;
                // petites images déclarées (largeur < 150) : vignettes, icônes
                var wm = Regex.Match(tag, "\\bwidth\\s*=\\s*[\"']?(\\d+)", RegexOptions.IgnoreCase);
                if (wm.Success && int.Parse(wm.Groups[1].Value) < 150) continue;
                add(src.Groups[1].Value);
            }
            return res;
        }

        /// <summary>Décodage (GDI+, sinon WIC pour le WebP), réduction à maxSide pixels, JPEG qualité 88.</summary>
        public static byte[] ToJpeg(byte[] data, int maxSide)
        {
            try
            {
                using (var ms = new MemoryStream(data))
                using (var img = Image.FromStream(ms))
                    return Encode(img, maxSide);
            }
            catch { }
            try
            {
                using (var ms = new MemoryStream(data))
                {
                    var dec = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                    BitmapSource f = dec.Frames[0];
                    double sc = Math.Min(1.0, (double)maxSide / Math.Max(f.PixelWidth, f.PixelHeight));
                    if (sc < 1) f = new TransformedBitmap(f, new System.Windows.Media.ScaleTransform(sc, sc));
                    var enc = new JpegBitmapEncoder { QualityLevel = 88 };
                    enc.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(f, System.Windows.Media.PixelFormats.Bgr24, null, 0)));
                    using (var o = new MemoryStream()) { enc.Save(o); return o.ToArray(); }
                }
            }
            catch { return null; }
        }

        /// <summary>
        /// Couleur mesurée sur une image : médiane de chaque composante dans un petit carré autour du point (x, y de 0 à 1,
        /// depuis le coin haut gauche). -1 si l'image est illisible.
        /// </summary>
        public static int Sample(byte[] data, double x, double y)
        {
            try
            {
                using (var ms = new MemoryStream(data))
                using (var src = Image.FromStream(ms))
                using (var bmp = new Bitmap(src))
                {
                    int w = bmp.Width, h = bmp.Height;
                    int cx = (int)Math.Round(Math.Max(0, Math.Min(1, x)) * (w - 1)), cy = (int)Math.Round(Math.Max(0, Math.Min(1, y)) * (h - 1));
                    int r = Math.Max(2, (int)(Math.Min(w, h) * 0.02));
                    var rs = new System.Collections.Generic.List<int>(); var gs = new System.Collections.Generic.List<int>(); var bs = new System.Collections.Generic.List<int>();
                    for (int j = Math.Max(0, cy - r); j <= Math.Min(h - 1, cy + r); j++)
                        for (int i = Math.Max(0, cx - r); i <= Math.Min(w - 1, cx + r); i++)
                        {
                            var c = bmp.GetPixel(i, j);
                            if (c.A < 128) continue;
                            rs.Add(c.R); gs.Add(c.G); bs.Add(c.B);
                        }
                    if (rs.Count == 0) return -1;
                    rs.Sort(); gs.Sort(); bs.Sort();
                    int k = rs.Count / 2;
                    return (rs[k] << 16) | (gs[k] << 8) | bs[k];
                }
            }
            catch { return -1; }
        }

        static byte[] Encode(Image img, int maxSide)
        {
            double sc = Math.Min(1.0, (double)maxSide / Math.Max(img.Width, img.Height));
            int w = Math.Max(1, (int)(img.Width * sc)), h = Math.Max(1, (int)(img.Height * sc));
            using (var bmp = new Bitmap(w, h, PixelFormat.Format24bppRgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.White);   // fond transparent → blanc
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(img, 0, 0, w, h);
                }
                var codec = Array.Find(ImageCodecInfo.GetImageEncoders(), c => c.MimeType == "image/jpeg");
                var ep = new EncoderParameters(1);
                ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 88L);
                using (var o = new MemoryStream()) { bmp.Save(o, codec, ep); return o.ToArray(); }
            }
        }
    }

    /// <summary>
    /// Images de référence gardées par modèle : Images\Mr Duss\&lt;nom du modèle&gt;\ (fichiers JPEG + images.txt
    /// avec la légende et la provenance). Toute image déposée à la main dans ce dossier est reprise aussi.
    /// Elles sont renvoyées à Claude à chaque proposition, comme références validées.
    /// </summary>
    public static class RefLibrary
    {
        const string Index = "images.txt";

        public static string RootOverride;   // tests : bibliothèque ailleurs que dans Images
        public static string Root { get { return RootOverride ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Mr Duss"); } }

        static string Safe(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '-');
            s = s.Trim().TrimEnd('.');
            return s.Length > 80 ? s.Substring(0, 80).Trim() : s;
        }

        public static string Folder(string modelFile)
        {
            return Path.Combine(Root, Safe(Path.GetFileNameWithoutExtension(modelFile ?? "modèle")));
        }

        static Dictionary<string, string[]> ReadIndex(string dir)
        {
            var d = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            string f = Path.Combine(dir, Index);
            if (!File.Exists(f)) return d;
            foreach (var line in File.ReadAllLines(f, Encoding.UTF8))
            {
                var p = line.Split('\t');
                if (p.Length >= 1 && p[0].Length > 0) d[p[0]] = p;
            }
            return d;
        }

        static void WriteIndex(string dir, Dictionary<string, string[]> d)
        {
            File.WriteAllLines(Path.Combine(dir, Index), d.Values.Select(p => string.Join("\t", p.Select(x => (x ?? "").Replace('\t', ' ').Replace('\n', ' ')))), new UTF8Encoding(false));
        }

        /// <summary>Images gardées pour ce modèle (les plus anciennes d'abord).</summary>
        public static List<RefImage> Load(string modelFile)
        {
            var res = new List<RefImage>();
            if (modelFile == null) return res;
            string dir = Folder(modelFile);
            if (!Directory.Exists(dir)) return res;
            var idx = ReadIndex(dir);
            foreach (var f in Directory.GetFiles(dir).Where(x => Regex.IsMatch(x, @"\.(jpe?g|png|webp|bmp|gif)$", RegexOptions.IgnoreCase))
                                                     .OrderBy(x => File.GetCreationTime(x)).ThenBy(x => x))
            {
                try
                {
                    byte[] raw = File.ReadAllBytes(f);
                    byte[] jpeg = raw.Length > 2 && raw[0] == 0xFF && raw[1] == 0xD8 && raw.Length < 2500000 ? raw : WebImages.ToJpeg(raw, 1024);
                    if (jpeg == null) continue;
                    string[] p; idx.TryGetValue(Path.GetFileName(f), out p);
                    res.Add(new RefImage
                    {
                        Data = jpeg, MediaType = "image/jpeg", SavedPath = f,
                        Caption = p != null && p.Length > 1 && p[1].Length > 0 ? p[1] : Path.GetFileNameWithoutExtension(f),
                        SourceUrl = p != null && p.Length > 2 && p[2].Length > 0 ? p[2] : null,
                        PageUrl = p != null && p.Length > 3 && p[3].Length > 0 ? p[3] : null
                    });
                }
                catch { }
            }
            return res;
        }

        /// <summary>Garde l'image pour ce modèle (rien si elle y est déjà) ; renvoie son chemin.</summary>
        public static string Save(string modelFile, RefImage img)
        {
            if (img == null || img.Data == null) return null;
            if (img.SavedPath != null && File.Exists(img.SavedPath)) return img.SavedPath;
            string dir = Folder(modelFile);
            Directory.CreateDirectory(dir);
            foreach (var old in Load(modelFile))
                if ((img.SourceUrl != null && img.SourceUrl == old.SourceUrl) || old.Data.SequenceEqual(img.Data)) { img.SavedPath = old.SavedPath; return old.SavedPath; }
            int n = Directory.GetFiles(dir).Count(x => !x.EndsWith(Index, StringComparison.OrdinalIgnoreCase)) + 1;
            string cap = Safe(string.IsNullOrWhiteSpace(img.Caption) ? "image" : img.Caption);
            if (cap.Length > 50) cap = cap.Substring(0, 50).Trim();
            string name = n.ToString("00") + " - " + cap + ".jpg";
            while (File.Exists(Path.Combine(dir, name))) name = (++n).ToString("00") + " - " + cap + ".jpg";
            string path = Path.Combine(dir, name);
            File.WriteAllBytes(path, img.Data);
            var idx = ReadIndex(dir);
            idx[name] = new[] { name, img.Caption ?? "", img.SourceUrl ?? "", img.PageUrl ?? "" };
            WriteIndex(dir, idx);
            img.SavedPath = path;
            return path;
        }

        /// <summary>Retire l'image gardée (envoyée à la corbeille de Windows).</summary>
        public static void Remove(RefImage img)
        {
            if (img == null || img.SavedPath == null || !File.Exists(img.SavedPath)) return;
            string dir = Path.GetDirectoryName(img.SavedPath);
            if (RootOverride != null) File.Delete(img.SavedPath);   // tests : pas de passage par la corbeille
            else Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(img.SavedPath, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                                                                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            var idx = ReadIndex(dir);
            if (idx.Remove(Path.GetFileName(img.SavedPath))) WriteIndex(dir, idx);
            img.SavedPath = null;
        }
    }
}
