// Autres machines (laser, impression couleur, découpe) : machines enregistrées (ex. xTool M2, xTool O1 Omni)
// et export de l'image à leur taille, en PNG 300 ppp ou en SVG (image + contour de découpe + traits pour la gravure).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Mesh3D;

namespace Viewer3D
{
    public sealed class OtherMachine
    {
        public string Name = "", Kind = "Laser + impression couleur", Soft = "", Note = "";
        public double W, H, InkW, InkH;
        public override string ToString() { return Name; }
        /// <summary>Zone utilisée pour l'image : zone d'impression couleur si la machine en a une, sinon zone laser.</summary>
        public double AreaW { get { return InkW > 0 && Kind.Contains("couleur") ? InkW : W; } }
        public double AreaH { get { return InkH > 0 && Kind.Contains("couleur") ? InkH : H; } }
    }

    public static class OtherMachineStore
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static readonly string[] Kinds = { "Laser + impression couleur", "Laser (gravure / découpe)", "Impression couleur", "Découpe (lame)", "Autre" };
        public static string FilePath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MrDuss", "autres-machines.json"); } }

        public static List<OtherMachine> Presets()
        {
            return new List<OtherMachine> {
                new OtherMachine { Name = "xTool M2", Kind = "Laser + impression couleur", W = 426, H = 320, InkW = 300, InkH = 294,
                    Note = "Laser 10 / 20 W : 426 × 320 mm ; impression couleur : environ 300 × 294 mm. Logiciel : xTool Studio (SVG, PNG, JPG…)." },
                new OtherMachine { Name = "xTool O1 Omni", Kind = "Impression couleur",
                    Note = "Zone de travail à saisir (fiche de la machine). Logiciel : xTool Studio." } };
        }

        public static List<OtherMachine> Load()
        {
            var l = new List<OtherMachine>();
            try
            {
                if (!File.Exists(FilePath)) return Presets();
                var arr = new JavaScriptSerializer().DeserializeObject(File.ReadAllText(FilePath, Encoding.UTF8)) as object[];
                if (arr != null)
                    foreach (var o in arr)
                    {
                        var d = o as Dictionary<string, object>; if (d == null) continue;
                        Func<string, string> s = k => { object v; return d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, Inv) : ""; };
                        l.Add(new OtherMachine { Name = s("nom"), Kind = s("type") == "" ? Kinds[0] : s("type"), Soft = s("logiciel"), Note = s("note"),
                            W = SpoolStock.D(s("largeur"), 0), H = SpoolStock.D(s("hauteur"), 0), InkW = SpoolStock.D(s("couleur_largeur"), 0), InkH = SpoolStock.D(s("couleur_hauteur"), 0) });
                    }
            }
            catch { }
            return l;
        }

        public static void Save(List<OtherMachine> l)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                var a = l.Select(m => new Dictionary<string, object> { { "nom", m.Name }, { "type", m.Kind }, { "logiciel", m.Soft }, { "note", m.Note },
                    { "largeur", m.W }, { "hauteur", m.H }, { "couleur_largeur", m.InkW }, { "couleur_hauteur", m.InkH } }).ToArray();
                File.WriteAllText(FilePath, new JavaScriptSerializer().Serialize(a), new UTF8Encoding(false));
            }
            catch { }
        }

        /// <summary>xTool Studio / xTool Creative Space installé (dossiers habituels).</summary>
        public static string FindXTool()
        {
            var roots = new[] { Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + "\\Programs",
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) };
            foreach (var r in roots)
            {
                try
                {
                    if (string.IsNullOrEmpty(r) || !Directory.Exists(r)) continue;
                    foreach (var d in Directory.GetDirectories(r, "xTool*"))
                    {
                        var exe = Directory.GetFiles(d, "*.exe").Where(f => !Path.GetFileName(f).ToLowerInvariant().Contains("unins")).OrderBy(f => f.Length).FirstOrDefault();
                        if (exe != null) return exe;
                    }
                }
                catch { }
            }
            return "";
        }
    }

    public sealed class OtherMachinesWindow : Window
    {
        readonly List<OtherMachine> _list;
        readonly ListBox _box = new ListBox { Width = 190, Margin = new Thickness(0, 0, 10, 0) };
        readonly TextBox _name = new TextBox(), _w = new TextBox { Width = 60 }, _h = new TextBox { Width = 60 }, _iw = new TextBox { Width = 60 }, _ih = new TextBox { Width = 60 }, _soft = new TextBox { Width = 320 }, _size = new TextBox { Width = 60 };
        readonly ComboBox _kind = new ComboBox { Width = 230 };
        readonly TextBlock _note = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) }, _status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) }, _srcInfo = new TextBlock { Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        readonly CheckBox _traits = new CheckBox { Content = "Ajouter les traits du dessin (gravure laser)", Margin = new Thickness(0, 6, 0, 0) };
        readonly CheckBox _cut = new CheckBox { Content = "Ajouter le contour de découpe (rouge)", IsChecked = true, Margin = new Thickness(0, 4, 0, 0) };
        readonly BitmapSource _view; readonly string _baseName;
        BitmapSource _src; bool _loading;
        static readonly Brush Fg = Brushes.White, Dim = new SolidColorBrush(Color.FromRgb(0x9A, 0xA3, 0xAE));

        public OtherMachinesWindow(BitmapSource view3d, string baseName)
        {
            _view = view3d; _src = view3d; _baseName = string.IsNullOrWhiteSpace(baseName) ? "Mr Duss" : baseName;
            _list = OtherMachineStore.Load();
            // machines xTool : leur logiciel (xTool Studio) est trouvé tout seul s'il est installé
            string xt = null;
            foreach (var m0 in _list)
                if (m0.Soft == "" && m0.Name.ToLowerInvariant().Contains("xtool")) { if (xt == null) xt = OtherMachineStore.FindXTool(); if (xt != "") m0.Soft = xt; }
            Title = "Mr Duss — Autres machines (laser, impression couleur)";
            Width = 860; Height = 640; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x1F, 0x24));
            foreach (var t in new[] { _note, _status, _srcInfo }) t.Foreground = Dim;
            _status.Foreground = new SolidColorBrush(Color.FromRgb(0xF2, 0xD8, 0x7A));
            foreach (var c in new[] { _traits, _cut }) c.Foreground = Fg;
            foreach (var k in OtherMachineStore.Kinds) _kind.Items.Add(k);

            var root = new DockPanel { Margin = new Thickness(12) };
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            head.Children.Add(new Border { CornerRadius = new CornerRadius(9), Background = new SolidColorBrush(Color.FromRgb(0xFF, 0x70, 0x43)), Padding = new Thickness(8, 1, 8, 2), VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = "⚡ ✂ 🖨", Foreground = Brushes.White, FontWeight = FontWeights.Bold } });
            head.Children.Add(new TextBlock { Text = "Autres machines : export de Mr Duss", Foreground = Fg, FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            DockPanel.SetDock(head, Dock.Top); root.Children.Add(head);

            // liste des machines
            var left = new DockPanel();
            var lb = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            lb.Children.Add(Btn("+ Enregistrer une machine", delegate { var m = new OtherMachine { Name = "Nouvelle machine" }; _list.Add(m); Refill(m); Save(); }));
            lb.Children.Add(Btn("✕", delegate
            {
                var m = _box.SelectedItem as OtherMachine; if (m == null) return;
                if (MessageBox.Show(this, "Retirer « " + m.Name + " » ?", "Autres machines", MessageBoxButton.YesNo) == MessageBoxResult.Yes) { _list.Remove(m); Refill(_list.FirstOrDefault()); Save(); }
            }));
            DockPanel.SetDock(lb, Dock.Bottom); left.Children.Add(lb);
            left.Children.Add(_box);
            DockPanel.SetDock(left, Dock.Left); root.Children.Add(left);

            // fiche de la machine + export
            var sp = new StackPanel();
            sp.Children.Add(Row("Nom", _name));
            sp.Children.Add(Row("Type", _kind));
            var area = new StackPanel { Orientation = Orientation.Horizontal };
            area.Children.Add(_w); area.Children.Add(L(" × ")); area.Children.Add(_h); area.Children.Add(L(" mm"));
            sp.Children.Add(Row("Zone de travail", area));
            var ink = new StackPanel { Orientation = Orientation.Horizontal };
            ink.Children.Add(_iw); ink.Children.Add(L(" × ")); ink.Children.Add(_ih); ink.Children.Add(L(" mm (vide si pas d'impression couleur)"));
            sp.Children.Add(Row("Zone impression couleur", ink));
            var soft = new StackPanel { Orientation = Orientation.Horizontal };
            soft.Children.Add(_soft);
            soft.Children.Add(Btn("Parcourir…", delegate { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Programme (*.exe)|*.exe" }; if (d.ShowDialog(this) == true) { _soft.Text = d.FileName; Store(); } }));
            soft.Children.Add(Btn("Trouver xTool Studio", delegate { var x = OtherMachineStore.FindXTool(); if (x == "") _status.Text = "xTool Studio n'est pas trouvé sur ce PC (installe-le, ou choisis son programme avec « Parcourir… »)."; else { _soft.Text = x; Store(); _status.Text = "Logiciel trouvé : " + x; } }));
            sp.Children.Add(Row("Logiciel de la machine", soft));
            var launch = new Button { Content = "▶ Lancer le logiciel de la machine", Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(170, 4, 0, 4), HorizontalAlignment = HorizontalAlignment.Left, FontWeight = FontWeights.SemiBold,
                ToolTip = "Ouvre le logiciel de la machine choisie (xTool Studio pour la xTool M2 et la xTool O1 Omni)." };
            launch.Click += delegate { var m = _box.SelectedItem as OtherMachine; string msg; LaunchSoftware(m == null ? "" : m.Name, out msg); _status.Text = msg; };
            sp.Children.Add(launch);
            sp.Children.Add(_note);

            sp.Children.Add(new TextBlock { Text = "Exporter vers cette machine", Foreground = Fg, FontWeight = FontWeights.SemiBold, FontSize = 14, Margin = new Thickness(0, 14, 0, 4) });
            var src = new StackPanel { Orientation = Orientation.Horizontal };
            src.Children.Add(Btn("Vue 3D actuelle", delegate { _src = _view; ShowSrc(); }));
            src.Children.Add(Btn("Choisir une image…", delegate
            {
                var d = new Microsoft.Win32.OpenFileDialog { Filter = "Images (*.png;*.jpg;*.jpeg;*.bmp;*.webp)|*.png;*.jpg;*.jpeg;*.bmp;*.webp" };
                if (d.ShowDialog(this) != true) return;
                try { var bi = new BitmapImage(); bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.UriSource = new Uri(d.FileName); bi.EndInit(); bi.Freeze(); _src = bi; ShowSrc(); }
                catch (Exception ex) { _status.Text = "Image illisible : " + ex.Message; }
            }));
            src.Children.Add(_srcInfo);
            sp.Children.Add(Row("Image", src));
            var size = new StackPanel { Orientation = Orientation.Horizontal };
            size.Children.Add(_size); size.Children.Add(L(" mm de large (vide = la plus grande taille qui tient dans la zone)"));
            sp.Children.Add(Row("Taille", size));
            sp.Children.Add(_cut); sp.Children.Add(_traits);
            var ex2 = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            ex2.Children.Add(Btn("Exporter en SVG (taille exacte)", delegate { Export(true, false); }));
            ex2.Children.Add(Btn("Exporter en PNG 300 ppp", delegate { Export(false, false); }));
            ex2.Children.Add(Btn("Exporter et ouvrir dans le logiciel ›", delegate { Export(true, true); }));
            sp.Children.Add(ex2);
            sp.Children.Add(_status);
            root.Children.Add(new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Content = root;

            _box.SelectionChanged += delegate { Show(_box.SelectedItem as OtherMachine); };
            foreach (var t in new[] { _name, _w, _h, _iw, _ih, _soft }) t.LostFocus += delegate { Store(); };
            _kind.SelectionChanged += delegate { Store(); };
            Refill(_list.FirstOrDefault());
            ShowSrc();
            if (!File.Exists(OtherMachineStore.FilePath)) Save();
        }

        /// <summary>Lance le logiciel de la machine (réglé dans la fiche, sinon xTool Studio s'il est installé).</summary>
        public static bool LaunchSoftware(string machineName, out string msg)
        {
            var m = OtherMachineStore.Load().FirstOrDefault(x => x.Name == machineName);
            string exe = m != null && m.Soft != "" && File.Exists(m.Soft) ? m.Soft : OtherMachineStore.FindXTool();
            if (exe == "") { msg = "Logiciel introuvable : installe xTool Studio, ou choisis le programme de la machine avec « Parcourir… »."; return false; }
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = true });
                msg = Path.GetFileNameWithoutExtension(exe) + " lancé" + (machineName != "" ? " pour " + machineName : "") + ".";
                return true;
            }
            catch (Exception ex) { msg = "Lancement impossible : " + ex.Message; return false; }
        }

        static TextBlock L(string t) { return new TextBlock { Text = t, Foreground = Fg, VerticalAlignment = VerticalAlignment.Center }; }

        static FrameworkElement Row(string label, FrameworkElement c)
        {
            var dp = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            var l = new TextBlock { Text = label, Foreground = Dim, Width = 170, VerticalAlignment = VerticalAlignment.Center };
            dp.Children.Add(l); dp.Children.Add(c); return dp;
        }

        static Button Btn(string t, RoutedEventHandler h)
        {
            var b = new Button { Content = t, Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(4, 0, 4, 4) };
            b.Click += h; return b;
        }

        void ShowSrc() { _srcInfo.Text = _src == null ? "aucune image" : (_src == _view ? "vue 3D, " : "image, ") + _src.PixelWidth + " × " + _src.PixelHeight + " px"; }

        void Refill(OtherMachine sel)
        {
            _loading = true;
            _box.Items.Clear(); foreach (var m in _list) _box.Items.Add(m);
            _loading = false;
            _box.SelectedItem = sel;
            Show(sel);
        }

        void Show(OtherMachine m)
        {
            _loading = true;
            Func<double, string> f = v => v > 0 ? v.ToString("0.#", CultureInfo.InvariantCulture) : "";
            _name.Text = m == null ? "" : m.Name; _kind.SelectedItem = m == null ? null : m.Kind;
            _w.Text = m == null ? "" : f(m.W); _h.Text = m == null ? "" : f(m.H); _iw.Text = m == null ? "" : f(m.InkW); _ih.Text = m == null ? "" : f(m.InkH);
            _soft.Text = m == null ? "" : m.Soft; _note.Text = m == null ? "" : m.Note;
            _loading = false;
        }

        void Store()
        {
            var m = _box.SelectedItem as OtherMachine;
            if (_loading || m == null) return;
            m.Name = _name.Text.Trim(); if (_kind.SelectedItem != null) m.Kind = (string)_kind.SelectedItem;
            m.W = SpoolStock.D(_w.Text, 0); m.H = SpoolStock.D(_h.Text, 0); m.InkW = SpoolStock.D(_iw.Text, 0); m.InkH = SpoolStock.D(_ih.Text, 0);
            m.Soft = _soft.Text.Trim();
            Save();
            _loading = true; int i = _box.SelectedIndex; _box.Items[i] = m; _box.SelectedIndex = i; _loading = false;
        }

        void Save() { OtherMachineStore.Save(_list); }

        void Export(bool svg, bool open)
        {
            var m = _box.SelectedItem as OtherMachine;
            if (m == null) { _status.Text = "Choisis ou enregistre d'abord une machine."; return; }
            if (_src == null) { _status.Text = "Pas d'image : ouvre un modèle ou choisis une image."; return; }
            double aw = m.AreaW, ah = m.AreaH;
            if (aw <= 0 || ah <= 0) { _status.Text = "Saisis la zone de travail de « " + m.Name + " » (en mm) pour exporter à la bonne taille."; return; }
            double ratio = (double)_src.PixelHeight / _src.PixelWidth;
            double wmm = SpoolStock.D(_size.Text, 0);
            if (wmm <= 0) wmm = Math.Min(aw, ah / ratio);
            double hmm = wmm * ratio;
            if (wmm > aw + 0.01 || hmm > ah + 0.01) { _status.Text = "Trop grand pour " + m.Name + " : " + wmm.ToString("0") + " × " + hmm.ToString("0") + " mm, la zone fait " + aw.ToString("0") + " × " + ah.ToString("0") + " mm."; return; }

            var dlg = new Microsoft.Win32.SaveFileDialog { Filter = svg ? "SVG (*.svg)|*.svg" : "PNG (*.png)|*.png", FileName = _baseName + " - " + m.Name + (svg ? ".svg" : ".png") };
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                // image à 300 ppp à la taille voulue (5000 px au plus)
                int pw = (int)Math.Round(wmm / 25.4 * 300), ph = (int)Math.Round(hmm / 25.4 * 300);
                double k = Math.Min(1, 5000.0 / Math.Max(pw, ph)); pw = Math.Max(1, (int)(pw * k)); ph = Math.Max(1, (int)(ph * k));
                var conv = new FormatConvertedBitmap(_src, PixelFormats.Bgra32, null, 0);
                var tb = new TransformedBitmap(conv, new ScaleTransform((double)pw / conv.PixelWidth, (double)ph / conv.PixelHeight));
                pw = tb.PixelWidth; ph = tb.PixelHeight;
                var px = new int[pw * ph]; tb.CopyPixels(px, pw * 4, 0);
                double dpi = pw / (wmm / 25.4);
                var bmp = BitmapSource.Create(pw, ph, dpi, dpi, PixelFormats.Bgra32, null, px, pw * 4);
                var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp));
                byte[] png; using (var ms = new MemoryStream()) { enc.Save(ms); png = ms.ToArray(); }
                if (!svg) File.WriteAllBytes(dlg.FileName, png);
                else
                {
                    var inv = CultureInfo.InvariantCulture;
                    string W = wmm.ToString("0.###", inv), H = hmm.ToString("0.###", inv);
                    var sb = new StringBuilder();
                    sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<svg xmlns=\"http://www.w3.org/2000/svg\" xmlns:xlink=\"http://www.w3.org/1999/xlink\" width=\"" + W + "mm\" height=\"" + H + "mm\" viewBox=\"0 0 " + W + " " + H + "\">\n");
                    sb.Append("<title>" + System.Security.SecurityElement.Escape(_baseName) + " - Mr Duss</title>\n");
                    sb.Append("<g id=\"image-couleur\"><image x=\"0\" y=\"0\" width=\"" + W + "\" height=\"" + H + "\" preserveAspectRatio=\"none\" xlink:href=\"data:image/png;base64," + Convert.ToBase64String(png) + "\"/></g>\n");
                    if (_traits.IsChecked == true)
                    {
                        // traits sur une image réduite (900 px au plus) : rangées de pixels, en mm
                        int tw = Math.Min(900, pw), th = Math.Max(1, (int)Math.Round(tw * (double)ph / pw));
                        var small = new TransformedBitmap(bmp, new ScaleTransform((double)tw / pw, (double)th / ph));
                        tw = small.PixelWidth; th = small.PixelHeight;
                        var sp = new int[tw * th]; new FormatConvertedBitmap(small, PixelFormats.Bgra32, null, 0).CopyPixels(sp, tw * 4, 0);
                        var mask = ImageOps.EdgeMask(sp, tw, th, 3, 1);
                        double u = wmm / tw;
                        sb.Append("<g id=\"traits-gravure\" transform=\"scale(" + u.ToString("0.######", inv) + ")\"><path fill=\"#000000\" d=\"");
                        for (int y = 0; y < th; y++)
                            for (int x = 0; x < tw; x++)
                            {
                                if (!mask[y * tw + x]) continue;
                                int x0 = x; while (x < tw && mask[y * tw + x]) x++;
                                sb.Append("M" + x0 + " " + y + "h" + (x - x0) + "v1h-" + (x - x0) + "z");
                            }
                        sb.Append("\"/></g>\n");
                    }
                    if (_cut.IsChecked == true)
                        sb.Append("<g id=\"contour-decoupe\"><rect x=\"0\" y=\"0\" width=\"" + W + "\" height=\"" + H + "\" fill=\"none\" stroke=\"#FF0000\" stroke-width=\"0.1\"/></g>\n");
                    sb.Append("</svg>\n");
                    File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(false));
                }
                _status.Text = "Exporté pour " + m.Name + " : " + wmm.ToString("0.#") + " × " + hmm.ToString("0.#") + " mm → " + dlg.FileName;
                if (open)
                {
                    if (m.Soft != "" && File.Exists(m.Soft)) System.Diagnostics.Process.Start(m.Soft, "\"" + dlg.FileName + "\"");
                    else { System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + dlg.FileName + "\""); _status.Text += "\nLogiciel de la machine non réglé : le dossier est ouvert, importe le fichier dans xTool Studio."; }
                }
            }
            catch (Exception ex) { _status.Text = "Export impossible : " + ex.Message; }
        }
    }
}
