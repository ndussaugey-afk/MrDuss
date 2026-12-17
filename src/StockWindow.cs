// Stock de bobines : stock réel (grammes restants) de toutes les marques, et étiquettes RFID / NFC
// lues et écrites avec un lecteur NFC USB (PC/SC, ex. ACR122U), au format ouvert OpenSpool (NTAG215 / NTAG216).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Mesh3D;

namespace Viewer3D
{
    public sealed class StockItem
    {
        public string Brand = "", Name = "", Type = "PLA", Tag = "", Where = "";
        public int Rgb = 0xFFFFFF, MinTemp, MaxTemp;
        public double TotalG = 1000, LeftG = 1000;
        public string Hex { get { return (Rgb & 0xFFFFFF).ToString("X6"); } }
        public string Label { get { string n = string.IsNullOrWhiteSpace(Name) ? Type + " #" + Hex : Name; return string.IsNullOrWhiteSpace(Brand) ? n : Brand + " " + n; } }
    }

    /// <summary>Stock enregistré dans %APPDATA%\MrDuss\stock-bobines.json.</summary>
    public static class SpoolStock
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static string FilePath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MrDuss", "stock-bobines.json"); } }

        public static List<StockItem> Load()
        {
            var l = new List<StockItem>();
            try
            {
                if (!File.Exists(FilePath)) return l;
                var arr = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(FilePath, Encoding.UTF8)) as object[];
                if (arr == null) return l;
                foreach (var o in arr) { var d = o as Dictionary<string, object>; if (d != null) l.Add(FromDict(d)); }
            }
            catch { }
            return l;
        }

        public static void Save(List<StockItem> l)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                var a = l.Select(i => new Dictionary<string, object> {
                    { "marque", i.Brand }, { "nom", i.Name }, { "type", i.Type }, { "couleur", "#" + i.Hex }, { "total_g", i.TotalG }, { "restant_g", i.LeftG },
                    { "etiquette", i.Tag }, { "chargee", i.Where }, { "temp_min", i.MinTemp }, { "temp_max", i.MaxTemp } }).ToArray();
                File.WriteAllText(FilePath, new JavaScriptSerializer().Serialize(a), new UTF8Encoding(false));
            }
            catch { }
        }

        static string S(Dictionary<string, object> d, params string[] keys)
        {
            foreach (var k in keys) { object o; if (d.TryGetValue(k, out o) && o != null) return Convert.ToString(o, Inv); }
            return "";
        }

        public static double D(string s, double def)
        {
            double v; s = (s ?? "").Replace(',', '.').Replace("g", "").Trim();
            return double.TryParse(s, NumberStyles.Float, Inv, out v) ? v : def;
        }

        public static int ParseHex(string s, int def)
        {
            s = (s ?? "").Trim().TrimStart('#'); int v;
            if (s.Length >= 6 && int.TryParse(s.Substring(0, 6), NumberStyles.HexNumber, Inv, out v)) return v;
            return def;
        }

        /// <summary>Bobine depuis le stock enregistré, un objet OpenSpool (étiquette) ou une ligne importée.</summary>
        public static StockItem FromDict(Dictionary<string, object> d)
        {
            var i = new StockItem();
            i.Brand = S(d, "marque", "brand");
            i.Name = S(d, "nom", "name", "subtype");
            string t = S(d, "type", "material"); if (t != "") i.Type = t.ToUpperInvariant();
            i.Rgb = ParseHex(S(d, "couleur", "color_hex", "color"), 0xFFFFFF);
            i.TotalG = D(S(d, "total_g", "weight", "spool_weight"), 1000);
            i.LeftG = D(S(d, "restant_g", "remaining", "remaining_g"), i.TotalG);
            i.Tag = S(d, "etiquette", "uid", "tag");
            i.Where = S(d, "chargee");
            i.MinTemp = (int)D(S(d, "temp_min", "min_temp"), 0);
            i.MaxTemp = (int)D(S(d, "temp_max", "max_temp"), 0);
            return i;
        }

        /// <summary>Texte d'étiquette (JSON OpenSpool, ou tableau JSON) ou fichier CSV « marque;nom;type;couleur;restant;total;etiquette ».</summary>
        public static List<StockItem> ParseText(string text)
        {
            var l = new List<StockItem>();
            text = (text ?? "").Trim();
            if (text.StartsWith("{") || text.StartsWith("["))
            {
                var o = new JavaScriptSerializer().DeserializeObject(text);
                var arr = o as object[] ?? new object[] { o };
                foreach (var x in arr) { var d = x as Dictionary<string, object>; if (d != null) l.Add(FromDict(d)); }
                return l;
            }
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim(); if (line == "") continue;
                var c = line.Split(line.Contains(';') ? ';' : ',');
                if (c.Length < 4 || ParseHex(c[3], -1) < 0) continue;   // en-tête ou ligne sans couleur
                var i = new StockItem { Brand = c[0].Trim(), Name = c[1].Trim(), Type = c[2].Trim().ToUpperInvariant(), Rgb = ParseHex(c[3], 0xFFFFFF) };
                if (c.Length > 5) i.TotalG = D(c[5], 1000);
                i.LeftG = c.Length > 4 ? D(c[4], i.TotalG) : i.TotalG;
                if (c.Length > 6) i.Tag = c[6].Trim();
                l.Add(i);
            }
            return l;
        }

        public static string ToCsv(List<StockItem> l)
        {
            var sb = new StringBuilder("marque;nom;type;couleur;restant_g;total_g;etiquette\r\n");
            foreach (var i in l) sb.Append(i.Brand + ";" + i.Name + ";" + i.Type + ";#" + i.Hex + ";" + i.LeftG.ToString("0", Inv) + ";" + i.TotalG.ToString("0", Inv) + ";" + i.Tag + "\r\n");
            return sb.ToString();
        }

        public static void DefaultTemps(StockItem i)
        {
            if (i.MinTemp > 0 && i.MaxTemp > 0) return;
            string t = (i.Type ?? "").ToUpperInvariant();
            if (t.Contains("PETG")) { i.MinTemp = 220; i.MaxTemp = 250; }
            else if (t.Contains("ABS") || t.Contains("ASA")) { i.MinTemp = 240; i.MaxTemp = 260; }
            else if (t.Contains("TPU")) { i.MinTemp = 210; i.MaxTemp = 230; }
            else { i.MinTemp = 190; i.MaxTemp = 220; }
        }
    }

    /// <summary>
    /// Lecteur NFC USB par PC/SC (winscard, inclus dans Windows) : NTAG213/215/216 lues et écrites en NDEF,
    /// enregistrement « application/json » au format OpenSpool. Les puces MIFARE Classic chiffrées (Bambu Lab,
    /// Creality…) ne donnent que leur numéro : Mr Duss retient la bobine sous ce numéro.
    /// </summary>
    public static class Nfc
    {
        [DllImport("winscard.dll")] static extern int SCardEstablishContext(uint scope, IntPtr r1, IntPtr r2, out IntPtr ctx);
        [DllImport("winscard.dll")] static extern int SCardReleaseContext(IntPtr ctx);
        [DllImport("winscard.dll", EntryPoint = "SCardListReadersW", CharSet = CharSet.Unicode)] static extern int SCardListReaders(IntPtr ctx, string groups, char[] readers, ref int len);
        [DllImport("winscard.dll", EntryPoint = "SCardConnectW", CharSet = CharSet.Unicode)] static extern int SCardConnect(IntPtr ctx, string reader, uint share, uint proto, out IntPtr card, out uint active);
        [DllImport("winscard.dll")] static extern int SCardDisconnect(IntPtr card, uint disp);
        [DllImport("winscard.dll")] static extern int SCardTransmit(IntPtr card, IntPtr sendPci, byte[] send, int sendLen, IntPtr recvPci, byte[] recv, ref int recvLen);

        public sealed class Result { public string Uid = "", Json, Info = ""; public bool Protected; public int Capacity; }

        static string[] Readers(IntPtr ctx)
        {
            int len = 0;
            if (SCardListReaders(ctx, null, null, ref len) != 0 || len <= 0) return new string[0];
            var buf = new char[len];
            if (SCardListReaders(ctx, null, buf, ref len) != 0) return new string[0];
            return new string(buf, 0, len).Split(new[] { '\0' }, StringSplitOptions.RemoveEmptyEntries);
        }

        static T WithCard<T>(Func<IntPtr, IntPtr, T> f)
        {
            IntPtr ctx;
            if (SCardEstablishContext(2, IntPtr.Zero, IntPtr.Zero, out ctx) != 0)
                throw new Exception("Service carte à puce de Windows indisponible.");
            try
            {
                var readers = Readers(ctx);
                if (readers.Length == 0) throw new Exception("Aucun lecteur RFID / NFC USB trouvé. Branche un lecteur PC/SC (ex. ACR122U), puis réessaie.");
                foreach (var r in readers)
                {
                    IntPtr card; uint proto;
                    if (SCardConnect(ctx, r, 2, 3, out card, out proto) != 0) continue;   // partagé, T0|T1
                    IntPtr pci = Marshal.AllocHGlobal(8);
                    try { Marshal.WriteInt32(pci, 0, (int)proto); Marshal.WriteInt32(pci, 4, 8); return f(card, pci); }
                    finally { Marshal.FreeHGlobal(pci); SCardDisconnect(card, 0); }
                }
                throw new Exception("Lecteur trouvé (" + readers[0] + ") mais pas d'étiquette : pose la bobine (son étiquette) sur le lecteur.");
            }
            finally { SCardReleaseContext(ctx); }
        }

        static byte[] Apdu(IntPtr card, IntPtr pci, params byte[] cmd)
        {
            var rec = new byte[300]; int n = rec.Length;
            if (SCardTransmit(card, pci, cmd, cmd.Length, IntPtr.Zero, rec, ref n) != 0 || n < 2) return null;
            if (rec[n - 2] != 0x90 || rec[n - 1] != 0x00) return null;
            var o = new byte[n - 2]; Array.Copy(rec, o, n - 2); return o;
        }

        public static Result Read()
        {
            return WithCard((card, pci) =>
            {
                var res = new Result();
                var uid = Apdu(card, pci, 0xFF, 0xCA, 0x00, 0x00, 0x00);
                if (uid != null) res.Uid = BitConverter.ToString(uid).Replace("-", "");
                var cc = Apdu(card, pci, 0xFF, 0xB0, 0x00, 0x03, 0x10);
                if (cc == null || cc.Length < 4) { res.Protected = true; res.Info = "Étiquette protégée (puce chiffrée, ex. Bambu Lab ou Creality) : seul son numéro est lu."; return res; }
                res.Capacity = cc[2] * 8;
                var data = new List<byte>();
                int need = 16;
                for (int page = 4; page < 4 + 230 && data.Count < need; page += 4)
                {
                    var b = Apdu(card, pci, 0xFF, 0xB0, 0x00, (byte)page, 0x10);
                    if (b == null) break;
                    data.AddRange(b);
                    int start = data.IndexOf(0x03);
                    if (start >= 0 && start + 1 < data.Count)
                    {
                        int len = data[start + 1], hdr = 2;
                        if (len == 0xFF && start + 3 < data.Count) { len = (data[start + 2] << 8) | data[start + 3]; hdr = 4; }
                        need = start + hdr + len + 1;
                    }
                }
                string text;
                res.Json = Ndef(data.ToArray(), out text);
                if (res.Json == null && text != null && text.TrimStart().StartsWith("{")) res.Json = text;
                res.Info = res.Json != null ? "Étiquette OpenSpool lue." : "Étiquette lue, sans données de bobine (vierge ou autre format).";
                return res;
            });
        }

        /// <summary>Premier enregistrement JSON (MIME) d'un message NDEF ; text = premier enregistrement texte.</summary>
        static string Ndef(byte[] d, out string text)
        {
            text = null; string json = null;
            int i = 0;
            while (i < d.Length)
            {
                byte t = d[i++];
                if (t == 0x00) continue;
                if (t == 0xFE || i >= d.Length) break;
                int len = d[i++];
                if (len == 0xFF) { if (i + 1 >= d.Length) break; len = (d[i] << 8) | d[i + 1]; i += 2; }
                if (t == 0x03)
                {
                    int p = i, end = Math.Min(d.Length, i + len);
                    while (p < end)
                    {
                        byte h = d[p++]; if (p >= end) break;
                        int tl = d[p++], pl;
                        if ((h & 0x10) != 0) pl = d[p++]; else { if (p + 3 >= end) break; pl = (d[p] << 24) | (d[p + 1] << 16) | (d[p + 2] << 8) | d[p + 3]; p += 4; }
                        int il = (h & 0x08) != 0 ? d[p++] : 0;
                        if (p + tl + il + pl > end) break;
                        string type = Encoding.ASCII.GetString(d, p, tl); p += tl + il;
                        int tnf = h & 0x07;
                        if (tnf == 2 && type.Contains("json") && json == null) json = Encoding.UTF8.GetString(d, p, pl);
                        if (tnf == 1 && type == "T" && pl > 0 && text == null) { int ll = d[p] & 0x3F; text = Encoding.UTF8.GetString(d, p + 1 + ll, Math.Max(0, pl - 1 - ll)); }
                        p += pl;
                        if ((h & 0x40) != 0) break;   // dernier enregistrement
                    }
                    return json;
                }
                i += len;
            }
            return json;
        }

        /// <summary>Écrit la bobine sur l'étiquette posée (OpenSpool, lisible par d'autres logiciels et imprimantes compatibles).</summary>
        public static string Write(StockItem it)
        {
            SpoolStock.DefaultTemps(it);
            var o = new Dictionary<string, object> {
                { "protocol", "openspool" }, { "version", "1.0" }, { "type", string.IsNullOrWhiteSpace(it.Type) ? "PLA" : it.Type },
                { "color_hex", it.Hex }, { "brand", string.IsNullOrWhiteSpace(it.Brand) ? "Generic" : it.Brand },
                { "min_temp", it.MinTemp.ToString(CultureInfo.InvariantCulture) }, { "max_temp", it.MaxTemp.ToString(CultureInfo.InvariantCulture) } };
            var payload = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(o));
            var type = Encoding.ASCII.GetBytes("application/json");
            var rec = new List<byte>();
            if (payload.Length < 256) { rec.Add(0xD2); rec.Add((byte)type.Length); rec.Add((byte)payload.Length); }
            else { rec.Add(0xC2); rec.Add((byte)type.Length); rec.Add((byte)(payload.Length >> 24)); rec.Add((byte)(payload.Length >> 16)); rec.Add((byte)(payload.Length >> 8)); rec.Add((byte)payload.Length); }
            rec.AddRange(type); rec.AddRange(payload);
            var tlv = new List<byte> { 0x03 };
            if (rec.Count < 0xFF) tlv.Add((byte)rec.Count); else { tlv.Add(0xFF); tlv.Add((byte)(rec.Count >> 8)); tlv.Add((byte)rec.Count); }
            tlv.AddRange(rec); tlv.Add(0xFE);
            while (tlv.Count % 4 != 0) tlv.Add(0x00);
            return WithCard((card, pci) =>
            {
                var cc = Apdu(card, pci, 0xFF, 0xB0, 0x00, 0x03, 0x10);
                if (cc == null || cc.Length < 4) throw new Exception("Cette étiquette est protégée (puce chiffrée) : on ne peut pas écrire dessus. Utilise une étiquette NTAG215 ou NTAG216.");
                int cap = cc[2] * 8;
                if (cap > 0 && tlv.Count > cap) throw new Exception("Étiquette trop petite (" + cap + " octets, il en faut " + tlv.Count + ") : utilise une NTAG215 ou NTAG216.");
                for (int k = 0; k < tlv.Count / 4; k++)
                {
                    var r = Apdu(card, pci, 0xFF, 0xD6, 0x00, (byte)(4 + k), 0x04, tlv[k * 4], tlv[k * 4 + 1], tlv[k * 4 + 2], tlv[k * 4 + 3]);
                    if (r == null) throw new Exception("Écriture refusée à la page " + (4 + k) + " (étiquette verrouillée ou retirée trop tôt).");
                }
                var uid = Apdu(card, pci, 0xFF, 0xCA, 0x00, 0x00, 0x00);
                return uid == null ? "" : BitConverter.ToString(uid).Replace("-", "");
            });
        }
    }

    /// <summary>Fenêtre « Stock de bobines » : bobines chargées, stock réel, lecture / écriture RFID, import du téléphone.</summary>
    public sealed class StockWindow : Window
    {
        readonly List<StockItem> _items;
        readonly Machine _m;
        readonly Action<int, StockItem> _loadInto;
        readonly StackPanel _loaded = new StackPanel(), _list = new StackPanel();
        readonly TextBlock _status = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(0xF2, 0xD8, 0x7A)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 6) };
        StockItem _hilite;
        static readonly Brush Fg = Brushes.White, Dim = new SolidColorBrush(Color.FromRgb(0x9A, 0xA3, 0xAE));

        public StockWindow(Machine m, Action<int, StockItem> loadInto)
        {
            _m = m; _loadInto = loadInto; _items = SpoolStock.Load();
            Title = "Mr Duss — Stock de bobines (RFID)";
            Width = 900; Height = 680; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x1F, 0x24));
            var root = new DockPanel { Margin = new Thickness(12) };

            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            head.Children.Add(RfidBadge());
            head.Children.Add(new TextBlock { Text = "Stock de bobines", Foreground = Fg, FontSize = 18, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) });
            DockPanel.SetDock(head, Dock.Top); root.Children.Add(head);

            var btns = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            btns.Children.Add(B("+ Ajouter une bobine", "Nouvelle bobine dans le stock (toutes marques).", delegate { var i = new StockItem(); _items.Add(i); _hilite = i; Save(); }));
            btns.Children.Add(B("((•)) Lire une étiquette RFID", "Pose la bobine sur le lecteur NFC USB, puis clique.", delegate { ReadTag(); }));
            btns.Children.Add(B("Importer (fichier du téléphone)", "Fichier CSV « marque;nom;type;couleur;restant_g;total_g;etiquette » ou JSON (OpenSpool) envoyé depuis ton téléphone.", delegate { Import(); }));
            btns.Children.Add(B("Coller le texte d'une étiquette", "Texte JSON copié d'une appli NFC du téléphone (OpenSpool), ou lignes CSV.", delegate { Paste(); }));
            btns.Children.Add(B("Exporter (CSV)", "Pour ton téléphone ou un tableur.", delegate { Export(); }));
            DockPanel.SetDock(btns, Dock.Top); root.Children.Add(btns);
            DockPanel.SetDock(_status, Dock.Top); root.Children.Add(_status);

            var help = new TextBlock { Foreground = Dim, TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Margin = new Thickness(0, 8, 0, 0), Text =
                "RFID : lecteur NFC USB (PC/SC, ex. ACR122U) et étiquettes NTAG215 / NTAG216 au format ouvert OpenSpool. " +
                "Les étiquettes Bambu Lab et Creality sont chiffrées : Mr Duss lit leur numéro, tu saisis la couleur une fois et la bobine est reconnue ensuite. " +
                "« Écrire RFID » met la bobine sur une étiquette vierge collée sur la bobine. Le restant (g) est celui du panneau « Option spéciale Mr Duss »." };
            DockPanel.SetDock(help, Dock.Bottom); root.Children.Add(help);

            var body = new StackPanel();
            body.Children.Add(Section(_m == null ? "Bobines chargées" : "Bobines chargées dans « " + _m.Name + " »"));
            body.Children.Add(_loaded);
            body.Children.Add(Section("Mon stock (toutes marques)"));
            body.Children.Add(_list);
            root.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Content = root;
            Rebuild();
            _status.Text = _items.Count == 0 ? "Stock vide : ajoute tes bobines, lis leurs étiquettes RFID ou importe le fichier de ton téléphone." : _items.Count + " bobine(s) en stock · " + (_items.Sum(i => i.LeftG) / 1000).ToString("0.##") + " kg restants.";
        }

        public static FrameworkElement RfidBadge()
        {
            return new Border { CornerRadius = new CornerRadius(9), Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x88, 0xE5)), Padding = new Thickness(7, 1, 7, 2), VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = "((•)) RFID", Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 11 } };
        }

        static TextBlock Section(string t) { return new TextBlock { Text = t, Foreground = Fg, FontWeight = FontWeights.SemiBold, FontSize = 14, Margin = new Thickness(0, 10, 0, 4) }; }

        static Button B(string t, string tip, RoutedEventHandler h)
        {
            var b = new Button { Content = t, ToolTip = tip, Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 6, 4) };
            b.Click += h; return b;
        }

        static Border Dot(int rgb, double size)
        {
            return new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)) };
        }

        void Save() { SpoolStock.Save(_items); Rebuild(); }

        void Rebuild()
        {
            _loaded.Children.Clear();
            if (_m == null || _m.Spools.Count == 0) _loaded.Children.Add(new TextBlock { Text = "Aucune imprimante choisie.", Foreground = Dim });
            else
                for (int k = 0; k < _m.Spools.Count; k++)
                {
                    var s = _m.Spools[k];
                    var it = _items.FirstOrDefault(i => i.Where == _m.Name + "|" + (k + 1));
                    var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 1) };
                    row.Children.Add(Dot(s.Rgb, 14));
                    row.Children.Add(new TextBlock { Text = (k + 1) + ". " + s.Name + " (" + s.Type + ")" + (s.Off ? " — hors service" : ""), Foreground = Fg, Width = 300, VerticalAlignment = VerticalAlignment.Center });
                    row.Children.Add(new TextBlock { Text = it == null ? "pas liée au stock" : "stock : " + it.Label + " · reste " + it.LeftG.ToString("0") + " g", Foreground = it == null ? Dim : Brushes.LightGreen, VerticalAlignment = VerticalAlignment.Center });
                    _loaded.Children.Add(row);
                }

            _list.Children.Clear();
            if (_items.Count == 0) _list.Children.Add(new TextBlock { Text = "Aucune bobine en stock pour l'instant.", Foreground = Dim });
            foreach (var it0 in _items)
            {
                var it = it0;
                var row = new WrapPanel { Margin = new Thickness(0, 2, 0, 2) };
                var frame = new Border { Child = row, Padding = new Thickness(4), CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 1, 0, 1),
                    Background = new SolidColorBrush(it == _hilite ? Color.FromRgb(0x24, 0x4A, 0x6E) : Color.FromRgb(0x24, 0x29, 0x30)) };
                var dot = Dot(it.Rgb, 22); dot.Cursor = System.Windows.Input.Cursors.Hand; dot.ToolTip = "Clic : changer la couleur (#" + it.Hex + ")";
                dot.MouseLeftButtonUp += delegate
                {
                    using (var cd = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(it.Rgb >> 16 & 255, it.Rgb >> 8 & 255, it.Rgb & 255) })
                        if (cd.ShowDialog() == System.Windows.Forms.DialogResult.OK) { it.Rgb = (cd.Color.R << 16) | (cd.Color.G << 8) | cd.Color.B; Save(); }
                };
                row.Children.Add(dot);
                row.Children.Add(Field("Marque", it.Brand, 95, v => it.Brand = v));
                row.Children.Add(Field("Nom / couleur", it.Name, 140, v => it.Name = v));
                row.Children.Add(Field("Type", it.Type, 55, v => it.Type = v.ToUpperInvariant()));
                row.Children.Add(Field("Reste (g)", it.LeftG.ToString("0"), 55, v => it.LeftG = SpoolStock.D(v, it.LeftG)));
                row.Children.Add(Field("Total (g)", it.TotalG.ToString("0"), 55, v => it.TotalG = SpoolStock.D(v, it.TotalG)));
                double pct = it.TotalG > 0 ? Math.Max(0, Math.Min(1, it.LeftG / it.TotalG)) : 0;
                var bar = new Grid { Width = 60, Height = 8, Margin = new Thickness(4, 16, 6, 0), VerticalAlignment = VerticalAlignment.Top, ToolTip = (pct * 100).ToString("0") + " % restant" };
                bar.Children.Add(new Border { Background = new SolidColorBrush(Color.FromRgb(0x3A, 0x40, 0x48)), CornerRadius = new CornerRadius(4) });
                bar.Children.Add(new Border { Background = pct < 0.15 ? Brushes.OrangeRed : Brushes.LimeGreen, CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Left, Width = 60 * pct });
                row.Children.Add(bar);

                var load = new Button { Content = "Mettre en bobine ▾", Padding = new Thickness(6, 2, 6, 2), Margin = new Thickness(0, 12, 4, 0), VerticalAlignment = VerticalAlignment.Top,
                    ToolTip = "La charger dans un emplacement de l'imprimante choisie (couleur, type et reste repris par Mr Duss)." };
                load.Click += delegate
                {
                    if (_m == null) { _status.Text = "Choisis d'abord une imprimante dans Mr Duss."; return; }
                    var menu = new ContextMenu();
                    for (int k = 0; k < _m.Spools.Count; k++)
                    {
                        int slot = k;
                        var mi = new MenuItem { Header = "Bobine " + (k + 1) + " (à la place de " + _m.Spools[k].Name + ")" };
                        mi.Click += delegate
                        {
                            foreach (var o in _items) if (o.Where == _m.Name + "|" + (slot + 1)) o.Where = "";
                            it.Where = _m.Name + "|" + (slot + 1);
                            if (_loadInto != null) _loadInto(slot, it);
                            _status.Text = it.Label + " chargée en bobine " + (slot + 1) + " : les couleurs proposées en tiennent compte.";
                            Save();
                        };
                        menu.Items.Add(mi);
                    }
                    load.ContextMenu = menu; menu.PlacementTarget = load; menu.IsOpen = true;
                };
                row.Children.Add(load);
                var wr = new Button { Content = "Écrire RFID", Padding = new Thickness(6, 2, 6, 2), Margin = new Thickness(0, 12, 4, 0), VerticalAlignment = VerticalAlignment.Top,
                    ToolTip = "Écrit cette bobine (marque, type, couleur, températures) sur l'étiquette posée sur le lecteur (NTAG215 / NTAG216, format OpenSpool)." };
                wr.Click += delegate { WriteTag(it); };
                row.Children.Add(wr);
                var del = new Button { Content = "✕", Padding = new Thickness(6, 2, 6, 2), Margin = new Thickness(0, 12, 0, 0), VerticalAlignment = VerticalAlignment.Top, ToolTip = "Retirer du stock (bobine finie)." };
                del.Click += delegate
                {
                    if (MessageBox.Show(this, "Retirer « " + it.Label + " » du stock ?", "Stock de bobines", MessageBoxButton.YesNo) == MessageBoxResult.Yes) { _items.Remove(it); Save(); }
                };
                row.Children.Add(del);
                if (it.Tag != "" || it.Where != "")
                    row.Children.Add(new TextBlock { Text = (it.Tag != "" ? "((•)) " + it.Tag + "   " : "") + (it.Where != "" ? "chargée : " + it.Where.Replace("|", " · bobine ") : ""), Foreground = Dim, FontSize = 11, Margin = new Thickness(28, 2, 0, 0), Width = 700 });
                _list.Children.Add(frame);
            }
        }

        FrameworkElement Field(string label, string value, double w, Action<string> set)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 6, 0) };
            sp.Children.Add(new TextBlock { Text = label, Foreground = Dim, FontSize = 10.5 });
            var tb = new TextBox { Text = value ?? "", Width = w };
            tb.LostFocus += delegate { if (tb.Text != (value ?? "")) { set(tb.Text.Trim()); SpoolStock.Save(_items); value = tb.Text; } };
            sp.Children.Add(tb);
            return sp;
        }

        void ReadTag()
        {
            try
            {
                Cursor = System.Windows.Input.Cursors.Wait;
                var r = Nfc.Read();
                StockItem fromTag = null;
                if (r.Json != null) { var l = SpoolStock.ParseText(r.Json); if (l.Count > 0) fromTag = l[0]; }
                var known = r.Uid == "" ? null : _items.FirstOrDefault(i => i.Tag == r.Uid);
                if (known != null)
                {
                    if (fromTag != null) { known.Brand = fromTag.Brand; known.Type = fromTag.Type; known.Rgb = fromTag.Rgb; known.MinTemp = fromTag.MinTemp; known.MaxTemp = fromTag.MaxTemp; }
                    _hilite = known; _status.Text = "Bobine reconnue : " + known.Label + " · reste " + known.LeftG.ToString("0") + " g.";
                }
                else
                {
                    var it = fromTag ?? new StockItem { Name = "Bobine à compléter" };
                    it.Tag = r.Uid; _items.Add(it); _hilite = it;
                    _status.Text = r.Info + (fromTag == null ? " Nouvelle bobine ajoutée sous le numéro " + r.Uid + " : choisis sa couleur et sa marque, elle sera reconnue ensuite." : " Bobine ajoutée au stock : " + it.Label + ".");
                }
                Save();
            }
            catch (Exception ex) { _status.Text = ex.Message; }
            finally { Cursor = null; }
        }

        void WriteTag(StockItem it)
        {
            try
            {
                Cursor = System.Windows.Input.Cursors.Wait;
                string uid = Nfc.Write(it);
                foreach (var o in _items) if (o != it && o.Tag == uid && uid != "") o.Tag = "";
                if (uid != "") it.Tag = uid;
                _hilite = it; _status.Text = "Étiquette écrite : " + it.Label + " (" + it.Type + ", #" + it.Hex + ", " + it.MinTemp + "–" + it.MaxTemp + " °C).";
                Save();
            }
            catch (Exception ex) { _status.Text = ex.Message; }
            finally { Cursor = null; }
        }

        void AddAll(List<StockItem> l, string from)
        {
            int added = 0, upd = 0;
            foreach (var n in l)
            {
                var known = n.Tag == "" ? null : _items.FirstOrDefault(i => i.Tag == n.Tag);
                if (known != null) { known.Brand = n.Brand; known.Name = n.Name; known.Type = n.Type; known.Rgb = n.Rgb; known.LeftG = n.LeftG; known.TotalG = n.TotalG; upd++; }
                else { _items.Add(n); added++; }
            }
            _status.Text = from + " : " + added + " bobine(s) ajoutée(s)" + (upd > 0 ? ", " + upd + " mise(s) à jour" : "") + ".";
            Save();
        }

        void Import()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Stock de bobines (*.csv;*.json;*.txt)|*.csv;*.json;*.txt|Tous les fichiers|*.*" };
            if (dlg.ShowDialog(this) != true) return;
            try { AddAll(SpoolStock.ParseText(File.ReadAllText(dlg.FileName, Encoding.UTF8)), Path.GetFileName(dlg.FileName)); }
            catch (Exception ex) { _status.Text = "Fichier illisible : " + ex.Message; }
        }

        void Paste()
        {
            try
            {
                var t = Clipboard.ContainsText() ? Clipboard.GetText() : "";
                var l = SpoolStock.ParseText(t);
                if (l.Count == 0) { _status.Text = "Rien de reconnu dans le presse-papiers : copie le texte JSON de l'étiquette (OpenSpool) ou des lignes CSV."; return; }
                AddAll(l, "Texte collé");
            }
            catch (Exception ex) { _status.Text = "Texte illisible : " + ex.Message; }
        }

        void Export()
        {
            var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "stock-bobines.csv" };
            if (dlg.ShowDialog(this) != true) return;
            try { File.WriteAllText(dlg.FileName, SpoolStock.ToCsv(_items), new UTF8Encoding(true)); _status.Text = "Stock exporté : " + dlg.FileName; }
            catch (Exception ex) { _status.Text = "Export impossible : " + ex.Message; }
        }
    }
}
