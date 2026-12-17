// Fenêtre « Plaque image » (peinture 3D couleur) : une image → une plaque à imprimer à plat, taille et hauteur de couche au choix,
// couleurs ramenées aux bobines ou à la gamme Full Spectrum de la machine, relief en option.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Threading;
using Mesh3D;

namespace Viewer3D
{
    /// <summary>
    /// Plateaux d'imprimantes : tailles officielles connues (fiches des fabricants) + celles lues dans les projets / profils de slicer
    /// de mes imprimantes. Un bouton par imprimante.
    /// </summary>
    public static class Beds
    {
        public static readonly Tuple<string, double, double>[] Known = {
            Tuple.Create("Snapmaker U1", 270.0, 270.0),
            Tuple.Create("Flashforge Creator 5", 256.0, 256.0),
            Tuple.Create("Creality K2 Plus Combo", 350.0, 350.0),
            Tuple.Create("Anycubic Kobra 3 Max (V2)", 420.0, 420.0),
            Tuple.Create("Anycubic Kobra Max", 400.0, 400.0),
            Tuple.Create("Anycubic Kobra 4", 260.0, 260.0),
            Tuple.Create("Anycubic Kobra 3 / S1", 250.0, 250.0),
            Tuple.Create("Bambu Lab X1 / P1 / H2", 256.0, 256.0),
        };

        public static void Fill(Panel panel, Action<double> pick, System.Windows.Threading.Dispatcher d)
        {
            var fr = CultureInfo.GetCultureInfo("fr-FR");
            Action<string, double, double, bool> add = (name, x, y, mine) =>
            {
                var bt = new Button { Content = name + " · " + Math.Round(x).ToString(fr) + " × " + Math.Round(y).ToString(fr), Margin = new Thickness(0, 0, 4, 4),
                                      Padding = new Thickness(6, 2, 6, 2), FontWeight = mine ? FontWeights.SemiBold : FontWeights.Normal,
                                      ToolTip = mine ? "Taille lue dans le projet ou le profil de slicer de ton imprimante" : "Taille officielle (fiche du fabricant)" };
                bt.Click += delegate { pick(Math.Min(x, y)); };
                panel.Children.Add(bt);
            };
            foreach (var k in Known) add(k.Item1, k.Item2, k.Item3, false);
            System.Threading.Tasks.Task.Run(() =>
            {
                var list = new List<Tuple<string, double, double>>();
                try
                {
                    string sel;
                    foreach (var mc in MachineStore.Load(out sel))
                    {
                        string why; var tp = ColorExport.FindTemplate(null, mc, out why);
                        if (tp != null && tp.BedX1 - tp.BedX0 > 50) list.Add(Tuple.Create(mc.Name, tp.BedX1 - tp.BedX0, tp.BedY1 - tp.BedY0));
                    }
                }
                catch { }
                return list;
            }).ContinueWith(t => d.BeginInvoke(new Action(() => { foreach (var b in t.Result) add(b.Item1, b.Item2, b.Item3, true); })));
        }
    }

    public sealed class PlateWindow : Window
    {
        static readonly Brush Sub = new SolidColorBrush(Color.FromRgb(0x9A, 0xA3, 0xAE));
        static readonly Brush Txt = new SolidColorBrush(Color.FromRgb(0xC9, 0xCE, 0xD6));
        static readonly double[] Layers = { 0.04, 0.06, 0.08, 0.10, 0.12, 0.16, 0.20, 0.24, 0.28 };
        static readonly double[] Cells = { 0.4, 0.6, 0.8, 1.0 };
        static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");
        const int MaxCells = 900;

        BitmapSource _src; string _name;
        readonly List<int> _spools, _range; readonly string _machine;
        readonly Action<string> _open;
        readonly Image _view = new Image { Stretch = Stretch.Uniform };
        readonly TextBlock _info = new TextBlock { Foreground = Sub, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
        readonly List<int[]> _colorModes = new List<int[]>();   // { mode de réduction, nombre }
        Slider _width, _base, _relief; ComboBox _layer, _reliefMode, _colors, _cell;
        TextBlock _wLabel, _bLabel, _rLabel;
        CheckBox _fine, _smooth, _showOrig, _lineRelief; ComboBox _lines; Slider _lineLvl; string _unit = "mm"; BitmapSource _origCells;
        DispatcherTimer _timer;
        int[] _col; double[] _lum; int _nx, _ny;
        bool _ready;
        // découpe : coupes dessinées (points en fraction de l'image), arêtes coupées, morceau de chaque case
        readonly List<List<Point>> _cuts = new List<List<Point>>();
        List<Point> _drawing;
        bool[] _vCut, _hCut; int[] _piece; int _npieces = 1;
        readonly Grid _stage = new Grid();
        readonly Canvas _canvas = new Canvas { Background = Brushes.Transparent, Cursor = Cursors.Pen };
        Slider _bed; TextBlock _bedLabel, _cutInfo;
        ComboBox _kind;
        /// <summary>« Plaquer l'image sur mon objet 3D » : l'image part dans l'autocollant du pinceau de la fenêtre principale.</summary>
        public Action<BitmapSource, string> Decal;
        static readonly string[] KindNames = {
            "Peinture 3D couleur", "Peinture 3D en gris", "Peinture 3D en noir et blanc",
            "Lithophanie noir et blanc (devant une lumière)", "Lithophanie en couleur (devant une lumière)",
            "Plaquer l'image sur mon objet 3D (autocollant)" };

        public PlateWindow(BitmapSource src, string name, IList<int> spools, IList<int> range, string machineName, Action<string> open)
        {
            _spools = spools != null ? spools.ToList() : new List<int>();
            _range = range != null ? range.ToList() : new List<int>();
            _machine = machineName; _open = open;
            Title = "Plaque image (peinture 3D couleur, Full Spectrum)";
            Width = 1060; Height = 740; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x25, 0x2A, 0x31));
            Resources.Add(typeof(Button), ViewerWindow.ButtonStyle());

            var root = new DockPanel { Margin = new Thickness(12) };
            var side = new StackPanel { Width = 330, Margin = new Thickness(12, 0, 0, 0) };
            var scroll = new ScrollViewer { Content = side, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            DockPanel.SetDock(scroll, Dock.Right);
            Func<string, TextBlock> head = t =>
            {
                // titre de section avec sa petite icône en filament
                string ic = t.StartsWith("Que veux") ? "hueforge" : t.StartsWith("Taille") ? "cut" : t.StartsWith("Couches") ? "litho" :
                            t.StartsWith("Relief") ? "refimage" : t.StartsWith("Découpe") ? "cut" : t.StartsWith("Couleurs") ? "range" : "spool";
                var h = new TextBlock { Text = t, Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 4) };
                var icon = FilIcons.Icon(ic); icon.Margin = new Thickness(0, 0, 6, 0);
                row.Children.Add(icon); row.Children.Add(h);
                side.Children.Add(row); return h;
            };
            Func<string, TextBlock> note = t => { var h = new TextBlock { Text = t, Foreground = Sub, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) }; side.Children.Add(h); return h; };
            Func<double, double, double, double, TextBlock, Slider> slider = (min, max, val, step, lbl) =>
            {
                lbl.Foreground = Txt; lbl.Margin = new Thickness(0, 4, 0, 0);
                side.Children.Add(lbl);
                var s = new Slider { Minimum = min, Maximum = max, Value = val, IsMoveToPointEnabled = true, IsSnapToTickEnabled = true, TickFrequency = step };
                s.ValueChanged += delegate { Schedule(); };
                side.Children.Add(s);
                return s;
            };
            Func<string, ComboBox> combo = label =>
            {
                var r = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
                var l = new TextBlock { Text = label, Foreground = Txt, Width = 130, VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(l, Dock.Left); r.Children.Add(l);
                var c = new ComboBox();
                c.SelectionChanged += delegate { Schedule(); };
                r.Children.Add(c); side.Children.Add(r);
                return c;
            };

            var imgRow = new WrapPanel();
            var bOpen = new Button { Content = "Choisir une image…", Margin = new Thickness(0, 0, 6, 4), ToolTip = "JPEG, PNG, WebP, HEIC, TIFF, RAW d'appareil photo" };
            bOpen.Click += delegate { ChooseImage(); };
            var bRet = new Button { Content = "Retoucher…", Margin = new Thickness(0, 0, 6, 4), ToolTip = "Recadrer, contraste, couleurs, contours… puis revenir ici" };
            bRet.Click += delegate { Retouch(); };
            bOpen.Content = FilIcons.Label("photo", "Choisir une image…"); bRet.Content = FilIcons.Label("retouch", "Retoucher…");
            imgRow.Children.Add(bOpen); imgRow.Children.Add(bRet);
            side.Children.Add(imgRow);

            head("Que veux-tu faire avec l'image ?");
            _kind = combo("Type");
            for (int ki = 0; ki < KindNames.Length; ki++) _kind.Items.Add(FilIcons.Label(ki < 3 ? "hueforge" : ki < 5 ? "litho" : "decal", KindNames[ki]));
            _kind.SelectedIndex = 0;
            _kind.SelectionChanged += delegate { ApplyKind(); };
            note("Peinture 3D couleur : l'image en couches de couleurs, à regarder de face (gris ou noir et blanc possibles). " +
                 "Lithophanie : plaque fine posée devant une lumière, c'est l'épaisseur qui fait l'image. " +
                 "Plaquer : l'image se colle sur ton objet 3D et en épouse la forme.");

            head("Taille");
            _wLabel = new TextBlock();
            _width = slider(20, 1500, 100, 1, _wLabel);
            // unité des tailles affichées : mm, cm ou m
            var unitRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 2) };
            unitRow.Children.Add(new TextBlock { Text = "Tailles en :", Foreground = Sub, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            foreach (var un in new[] { "mm", "cm", "m" })
            {
                string u0 = un;
                var rb = new RadioButton { Content = un, GroupName = "unitePlaque", Foreground = Brushes.White, Margin = new Thickness(0, 0, 10, 0), IsChecked = un == "mm" };
                rb.Checked += delegate { _unit = u0; Refresh(); };
                unitRow.Children.Add(rb);
            }
            side.Children.Add(unitRow);
            _cell = combo("Résolution");
            foreach (var c in Cells) _cell.Items.Add((c <= 0.4 ? "Haute" : c <= 0.6 ? "Moyenne" : c <= 0.8 ? "Basse" : "Très basse") + " — " + c.ToString("0.0", Fr) + " mm" + (c == 0.4 ? " (buse 0,4)" : ""));
            _cell.SelectedIndex = 0;
            _cell.ToolTip = "Taille d'un point de couleur : haute = 0,4 mm, la largeur de la buse (le plus précis qu'on puisse imprimer).";

            head("Couches");
            _layer = combo("Hauteur de couche");
            foreach (var l in Layers) _layer.Items.Add(l.ToString("0.00", Fr) + " mm");
            _layer.SelectedIndex = 2;
            _bLabel = new TextBlock();
            _base = slider(0.2, 5, 1.2, 0.1, _bLabel);
            note("La hauteur de couche part dans le projet envoyé au slicer ; socle et relief tombent pile sur des couches.");

            head("Relief");
            _reliefMode = combo("Relief");
            _reliefMode.Items.Add("Aucun (plaque plate)");
            _reliefMode.Items.Add("Clair en haut (peinture 3D couleur, lithophanie)");
            _reliefMode.Items.Add("Foncé en haut");
            _reliefMode.SelectedIndex = 0;
            _rLabel = new TextBlock();
            _relief = slider(0, 6, 1.6, 0.1, _rLabel);

            head("Découpe en morceaux (grande déco murale)");
            var cutRow = new WrapPanel();
            Action<string, string, Action> cbtn = (t, tip, a) => { var b = new Button { Content = t, ToolTip = tip, Margin = new Thickness(0, 0, 4, 4), Padding = new Thickness(7, 3, 7, 3) }; b.Click += delegate { a(); }; cutRow.Children.Add(b); };
            cbtn("1 (sans coupe)", "Une seule plaque", () => { _cuts.Clear(); RefreshCuts(); });
            cbtn("2 (2 × 1)", "Deux morceaux", () => Grid2(2, 1));
            cbtn("4 (2 × 2)", null, () => Grid2(2, 2));
            cbtn("6 (3 × 2)", null, () => Grid2(3, 2));
            cbtn("8 (4 × 2)", null, () => Grid2(4, 2));
            cbtn("9 (3 × 3)", null, () => Grid2(3, 3));
            cbtn("Pour mon plateau", "Le moins de morceaux possible qui tiennent chacun sur le plateau", () => FitBed());
            cbtn("Annuler la dernière coupe", "Aussi : clic droit sur l'image", () => { if (_cuts.Count > 0) { _cuts.RemoveAt(_cuts.Count - 1); RefreshCuts(); } });
            side.Children.Add(cutRow);
            note("Dessine tes coupes sur l'image : glisse avec le bouton gauche, la coupe suit ton trait (Maj : trait droit). Clic droit : enlève la dernière.");
            _bedLabel = new TextBlock();
            _bed = slider(150, 500, BedGuess(machineName), 5, _bedLabel);
            note("Plateau de l'imprimante (clique pour couper à sa taille) :");
            var beds = new WrapPanel(); side.Children.Add(beds);
            Beds.Fill(beds, b => { _bed.Value = Math.Max(_bed.Minimum, Math.Min(_bed.Maximum, b)); FitBed(); }, Dispatcher);
            // plateau réglé tout seul d'après l'imprimante choisie, avec une confirmation bien visible
            var auto = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(0x7F, 0xE0, 0x9A)), FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap,
                                       Margin = new Thickness(0, 2, 0, 6) };
            side.Children.Insert(side.Children.IndexOf(beds), auto);
            string mname = machineName;
            if (string.IsNullOrEmpty(mname)) auto.Text = "Choisis ta machine dans la fenêtre principale : le plateau se réglera tout seul.";
            else
            {
                auto.Text = "Test de l'imprimante « " + mname + " »…";
                System.Threading.Tasks.Task.Run(() =>
                {
                    double x = 0, y = 0; string how = null;
                    try
                    {
                        string sel; var mc = MachineStore.Load(out sel).FirstOrDefault(q => q.Name == mname);
                        if (mc != null)
                        {
                            string why; var tp = ColorExport.FindTemplate(null, mc, out why);
                            if (tp != null && tp.BedX1 - tp.BedX0 > 50) { x = tp.BedX1 - tp.BedX0; y = tp.BedY1 - tp.BedY0; how = "lu dans le profil de slicer de cette imprimante"; }
                        }
                    }
                    catch { }
                    if (how == null) { x = y = BedGuess(mname); how = "taille officielle du fabricant"; }
                    return Tuple.Create(x, y, how);
                }).ContinueWith(t => Dispatcher.BeginInvoke(new Action(() =>
                {
                    var r = t.Result;
                    _bed.Value = Math.Max(_bed.Minimum, Math.Min(_bed.Maximum, Math.Min(r.Item1, r.Item2)));
                    auto.Text = "✓ Plateau réglé tout seul pour ta « " + mname + " » : " + Math.Round(r.Item1).ToString(Fr) + " × " + Math.Round(r.Item2).ToString(Fr) +
                                " mm (" + r.Item3 + "). Clique sur un autre bouton si tu changes d'imprimante.";
                })));
            }
            _cutInfo = note("");

            head("Couleurs");
            _colors = combo("Couleurs");
            if (_range.Count > 0) { _colors.Items.Add("Gamme Full Spectrum (" + _range.Count + " teintes)"); _colorModes.Add(new[] { 2, 0 }); }
            if (_spools.Count > 0) { _colors.Items.Add("Mes bobines seules (" + _spools.Count + ")"); _colorModes.Add(new[] { 1, 0 }); }
            foreach (int n in new[] { 4, 6, 8, 12, 16, 24, 32 }) { _colors.Items.Add(n + " couleurs de l'image"); _colorModes.Add(new[] { 3, n }); }
            _colors.SelectedIndex = 0;
            _fine = new CheckBox { Content = new TextBlock { Text = "Mélange fin des couleurs (précis, proche de la photo)", Foreground = Txt, TextWrapping = TextWrapping.Wrap }, IsChecked = true, Margin = new Thickness(0, 4, 0, 2),
                                   ToolTip = "Les points de couleur se mélangent comme sur une photo imprimée : un visage ou un tableau reste reconnaissable. Décoché : grands aplats." };
            _fine.Checked += delegate { Schedule(); }; _fine.Unchecked += delegate { Schedule(); };
            side.Children.Add(_fine);
            _smooth = new CheckBox { Content = new TextBlock { Text = "Aperçu du rendu final (vu de loin)", Foreground = Txt }, IsChecked = true, Margin = new Thickness(0, 2, 0, 2),
                                     ToolTip = "Coché : l'aperçu montre la plaque comme on la verra. Décoché : chaque point de couleur, en gros." };
            _smooth.Checked += delegate { Schedule(); }; _smooth.Unchecked += delegate { Schedule(); };
            side.Children.Add(_smooth);
            _showOrig = new CheckBox { Content = new TextBlock { Text = "Voir la photo d'origine (pour comparer)", Foreground = Txt }, Margin = new Thickness(0, 2, 0, 2) };
            _showOrig.Checked += delegate { Schedule(); }; _showOrig.Unchecked += delegate { Schedule(); };
            side.Children.Add(_showOrig);

            head("Traits du dessin");
            _lines = combo("Traits");
            _lines.Items.Add("Aucun"); _lines.Items.Add("Noirs (bobine la plus foncée)"); _lines.Items.Add("Blancs (bobine la plus claire)");
            _lines.SelectedIndex = 0;
            _lines.ToolTip = "Fait ressortir les traits du personnage (contour, yeux, bouche…) pour les distinguer du fond, même après un dégradé ou un art libre.";
            var lvLabel = new TextBlock { Text = "Nombre de traits (1 = seulement le contour)" };
            _lineLvl = slider(1, 10, 2, 1, lvLabel);
            _lineRelief = new CheckBox { Content = new TextBlock { Text = "Traits en relief (en haut de la plaque)", Foreground = Txt, TextWrapping = TextWrapping.Wrap }, Margin = new Thickness(0, 2, 0, 2),
                                         ToolTip = "Les traits montent en haut du relief : ils restent visibles même si tu recolores la plaque. Il faut un relief (section « Relief »)." };
            _lineRelief.Checked += delegate { Schedule(); }; _lineRelief.Unchecked += delegate { Schedule(); };
            side.Children.Add(_lineRelief);
            note(_machine != null ? "Machine : « " + _machine + " »" + (_range.Count > 0 ? " (mélanges Full Spectrum)" : "") + "." : "Aucune machine choisie : couleurs de l'image.");

            side.Children.Add(_info);
            var make = new Button { Content = "Créer la plaque et l'ouvrir", Margin = new Thickness(0, 12, 0, 0), Padding = new Thickness(12, 8, 12, 8),
                                    Background = new SolidColorBrush(Color.FromRgb(0x1F, 0x6F, 0xB2)), Foreground = Brushes.White, FontWeight = FontWeights.SemiBold };
            make.Content = FilIcons.Label("send", "Créer la plaque et l'ouvrir");
            make.Click += delegate { Make(); };
            side.Children.Add(make);
            note("Elle s'ouvre dans Mr Duss avec ses couleurs : « Ouvrir dans le slicer » l'envoie avec les mélanges et la hauteur de couche. " +
                 "Fichier rangé dans Documents › Mr Duss › Plaques.");

            root.Children.Add(scroll);
            RenderOptions.SetBitmapScalingMode(_view, BitmapScalingMode.HighQuality);
            _view.Stretch = Stretch.Fill;
            _stage.Children.Add(_view); _stage.Children.Add(_canvas);
            _canvas.MouseLeftButtonDown += (s, e) => { if (_nx == 0) return; _drawing = new List<Point> { Norm(e.GetPosition(_canvas)) }; _canvas.CaptureMouse(); DrawCuts(); e.Handled = true; };
            _canvas.MouseMove += (s, e) =>
            {
                if (_drawing == null) return;
                var p = Norm(e.GetPosition(_canvas));
                if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) { _drawing = new List<Point> { _drawing[0], p }; }
                else _drawing.Add(p);
                DrawCuts();
            };
            _canvas.MouseLeftButtonUp += (s, e) =>
            {
                if (_drawing == null) return;
                _canvas.ReleaseMouseCapture();
                if (_drawing.Count >= 2) _cuts.Add(_drawing);
                _drawing = null; RefreshCuts();
            };
            _canvas.MouseRightButtonDown += (s, e) => { if (_cuts.Count > 0) { _cuts.RemoveAt(_cuts.Count - 1); RefreshCuts(); } e.Handled = true; };
            root.Children.Add(new Border { Background = new SolidColorBrush(Color.FromRgb(0x1A, 0x1E, 0x23)), CornerRadius = new CornerRadius(6), Padding = new Thickness(8),
                                           Child = new Viewbox { Child = _stage, Stretch = Stretch.Uniform } });
            Content = root;
            _ready = true;
            SetImage(src, name);
        }

        /// <summary>Ouvre directement sur un type (boutons peinture 3D couleur / Lithophanie de la fenêtre principale), réglages compris.</summary>
        public void StartKind(int k)
        {
            if (k < 0 || k >= _kind.Items.Count) return;
            if (_kind.SelectedIndex == k) ApplyKind(); else _kind.SelectedIndex = k;
        }

        public void SetImage(BitmapSource src, string name)
        {
            if (src == null) { _info.Text = "Choisis une image."; return; }
            _src = ImageOps.Scaled(src, 1600); _name = name ?? "image";
            Title = "Plaque image — « " + _name + " »";
            Refresh();
        }

        void ChooseImage()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = ImageOps.OpenFilter };
            if (dlg.ShowDialog(this) != true) return;
            try { SetImage(ImageOps.Decode(File.ReadAllBytes(dlg.FileName)), System.IO.Path.GetFileName(dlg.FileName)); }
            catch (Exception ex) { MessageBox.Show(this, "Image illisible : " + ex.Message, "Mr Duss"); }
        }

        void Retouch()
        {
            if (_src == null) { ChooseImage(); return; }
            var w = new ImageRetouchWindow(_src, _name, _spools, _range, _machine, (b, n) => SetImage(b, n), null, "Utiliser pour la plaque") { Owner = this };
            w.Show();
        }

        void Schedule()
        {
            if (!_ready) return;
            if (_timer == null) { _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; _timer.Tick += delegate { _timer.Stop(); Refresh(); }; }
            _timer.Stop(); _timer.Start();
        }

        double LayerH { get { return Layers[Math.Max(0, _layer.SelectedIndex)]; } }

        void Refresh()
        {
            double lh = LayerH, W = _width.Value;
            int bl = Math.Max(1, (int)Math.Round(_base.Value / lh)), rl = _reliefMode.SelectedIndex == 0 ? 0 : (int)Math.Round(_relief.Value / lh);
            _bLabel.Text = "Socle : " + (bl * lh).ToString("0.00", Fr) + " mm = " + bl + " couches";
            _rLabel.Text = _reliefMode.SelectedIndex == 0 ? "Relief : aucun" : "Relief : jusqu'à " + (rl * lh).ToString("0.00", Fr) + " mm = " + rl + " couches";
            _relief.IsEnabled = _reliefMode.SelectedIndex != 0;
            if (_src == null) { _wLabel.Text = "Largeur : " + U(W); return; }
            double cell = Cells[Math.Max(0, _cell.SelectedIndex)];
            int nx = Math.Max(8, (int)Math.Round(W / cell));
            int ny = Math.Max(4, (int)Math.Round(nx * _src.PixelHeight / (double)_src.PixelWidth));
            if (nx > MaxCells || ny > MaxCells) { double k = MaxCells / (double)Math.Max(nx, ny); nx = Math.Max(8, (int)(nx * k)); ny = Math.Max(4, (int)(ny * k)); }
            _wLabel.Text = "Largeur : " + U(W) + " × hauteur " + U(W * ny / nx);
            // image ramenée à une case par point (moyenne des pixels de chaque case)
            int sw, sh; var sp = ImageOps.Pixels(_src, out sw, out sh);
            var px = new int[nx * ny]; _lum = new double[nx * ny];
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int x0 = i * sw / nx, x1 = Math.Max(x0 + 1, (i + 1) * sw / nx), y0 = j * sh / ny, y1 = Math.Max(y0 + 1, (j + 1) * sh / ny);
                    long r = 0, g = 0, b = 0, n = 0;
                    for (int y = y0; y < y1 && y < sh; y++)
                        for (int x = x0; x < x1 && x < sw; x++) { int c = sp[y * sw + x]; r += (c >> 16) & 255; g += (c >> 8) & 255; b += c & 255; n++; }
                    if (n == 0) n = 1;
                    int R = (int)(r / n), G = (int)(g / n), B = (int)(b / n);
                    px[j * nx + i] = unchecked((int)0xFF000000) | (R << 16) | (G << 8) | B;
                    _lum[j * nx + i] = (0.2126 * R + 0.7152 * G + 0.0722 * B) / 255.0;
                }
            int kind = _kind == null ? 0 : Math.Max(0, _kind.SelectedIndex);
            // gris, noir et blanc, lithophanie noir et blanc : l'image passe en niveaux de gris
            if (kind == 1 || kind == 2 || kind == 3)
                for (int i = 0; i < px.Length; i++) { int g = (int)Math.Round(_lum[i] * 255); px[i] = unchecked((int)0xFF000000) | (g << 16) | (g << 8) | g; }
            var mode = _colorModes[Math.Max(0, _colors.SelectedIndex)];
            bool fine = _fine == null || _fine.IsChecked == true;
            var rt = new Retouch { Reduce = mode[0], NColors = Math.Max(2, mode[1]), Simplify = fine ? 0 : 1, Dither = fine };
            int ncol;
            string kindNote = "";
            Func<int, bool> neutral = c => { int r0 = (c >> 16) & 255, g0 = (c >> 8) & 255, b0 = c & 255; return Math.Max(r0, Math.Max(g0, b0)) - Math.Min(r0, Math.Min(g0, b0)) < 30; };
            var useRange = _range;
            if (kind == 1)
            {
                // vrai dégradé de gris : seulement des teintes neutres (mélanges de noir et de blanc), jamais de jaune ou de rouge
                var greys = _range.Concat(_spools).Select(c => c & 0xFFFFFF).Where(neutral).Distinct().ToList();
                if (greys.Count < 3)
                {
                    greys = Enumerable.Range(0, 9).Select(k => { int g = 0x15 + k * (0xF2 - 0x15) / 8; return (g << 16) | (g << 8) | g; }).ToList();
                    kindNote = "\n! Pas assez de gris avec tes bobines : charge du noir et du blanc pour imprimer ce dégradé de gris.";
                }
                rt = new Retouch { Reduce = 2, NColors = greys.Count, Simplify = fine ? 0 : 1, Dither = fine };
                useRange = greys;
            }
            var red = ImageOps.Process(px, nx, ny, rt, _spools, useRange, 1.0, out ncol);
            if (kind == 2 || kind == 3)
            {
                // noir et blanc : un vrai noir et un vrai blanc (bien contrastés) ; lithophanie : la plus claire partout (l'épaisseur fait l'image)
                var bw = _spools.Count > 0 ? _spools : new List<int> { 0x1E1E1E, 0xF2F2F2 };
                Func<int, double> L = c => (0.2126 * ((c >> 16) & 255) + 0.7152 * ((c >> 8) & 255) + 0.0722 * (c & 255)) / 255.0;
                var neu = bw.Select(c => c & 0xFFFFFF).Where(neutral).ToList();
                int light = neu.Count > 0 && L(neu.OrderByDescending(L).First()) >= 0.75 ? neu.OrderByDescending(L).First() : 0xF2F2F2;
                int dark = neu.Count > 0 && L(neu.OrderBy(L).First()) <= 0.3 ? neu.OrderBy(L).First() : 0x151515;
                if (kind == 3) light = bw.OrderByDescending(L).First() & 0xFFFFFF;
                double mid = 0.5;
                if (kind == 2) { var sorted = _lum.OrderBy(v => v).ToArray(); mid = Math.Max(0.25, Math.Min(0.75, sorted[sorted.Length / 2])); }   // contraste : moitié noir, moitié blanc
                for (int i = 0; i < red.Length; i++)
                    red[i] = unchecked((int)0xFF000000) | (kind == 3 ? light : (_lum[i] < mid ? dark : light));
                bool hasWhite = bw.Any(c => neutral(c & 0xFFFFFF) && L(c & 0xFFFFFF) >= 0.75), hasBlack = bw.Any(c => neutral(c & 0xFFFFFF) && L(c & 0xFFFFFF) <= 0.3);
                if (kind == 3 && L(light) < 0.75) kindNote = "\n! Pas de bobine blanche chargée : la plus claire (" + MachineStore.ColorWord(light) + ") est utilisée. Charge du blanc pour une vraie lithophanie.";
                if (kind == 2 && (!hasWhite || !hasBlack)) kindNote = "\n! Pour imprimer ce noir et blanc, charge " + (!hasWhite && !hasBlack ? "du noir et du blanc" : !hasWhite ? "du blanc" : "du noir") + ".";
            }
            // traits du dessin : noirs ou blancs, et en haut du relief si demandé
            int lineMode = _lines != null ? _lines.SelectedIndex : 0, nLines = 0;
            if (lineMode > 0)
            {
                var edge = ImageOps.EdgeMask(px, nx, ny, (int)_lineLvl.Value, 1);
                var pal0 = _spools.Count > 0 ? _spools : new List<int> { 0x151515, 0xF2F2F2 };
                Func<int, double> L0 = c => 0.2126 * ((c >> 16) & 255) + 0.7152 * ((c >> 8) & 255) + 0.0722 * (c & 255);
                int ink = (lineMode == 1 ? pal0.OrderBy(L0).First() : pal0.OrderByDescending(L0).First()) & 0xFFFFFF;
                bool up = _lineRelief.IsChecked == true && _reliefMode.SelectedIndex != 0;
                for (int i = 0; i < red.Length; i++)
                {
                    if (!edge[i]) continue;
                    red[i] = unchecked((int)0xFF000000) | ink; nLines++;
                    if (up) _lum[i] = _reliefMode.SelectedIndex == 2 ? 0 : 1;
                }
                if (_lineRelief.IsChecked == true && _reliefMode.SelectedIndex == 0) kindNote += "\nTraits en relief : choisis d'abord un relief (section « Relief »).";
            }
            _col = red.Select(c => c & 0xFFFFFF).ToArray();
            _nx = nx; _ny = ny;
            RenderOptions.SetBitmapScalingMode(_view, _smooth == null || _smooth.IsChecked == true ? BitmapScalingMode.HighQuality : BitmapScalingMode.NearestNeighbor);
            _view.Source = _showOrig != null && _showOrig.IsChecked == true ? ImageOps.ToBitmap(px, nx, ny) : ImageOps.ToBitmap(red, nx, ny);
            _stage.Width = nx; _stage.Height = ny; _view.Width = nx; _view.Height = ny; _canvas.Width = nx; _canvas.Height = ny;
            RefreshCuts();
            long tris = 4L * nx * ny + 4L * (nx + ny);
            _info.Text = nx + " × " + ny + " points de " + (W / nx).ToString("0.00", Fr) + " mm" + (nLines > 0 ? " (" + nLines + " points de trait)" : "") + " ; " + _col.Distinct().Count() + " couleurs ; " +
                         tris.ToString("N0", Fr) + " triangles ; épaisseur " + (bl * lh).ToString("0.00", Fr) + (rl > 0 ? " à " + ((bl + rl) * lh).ToString("0.00", Fr) : "") + " mm." + kindNote;
        }

        /// <summary>Réglages tout prêts pour le type choisi (peinture 3D couleur, lithophanie) ; « Plaquer » envoie l'image à l'autocollant.</summary>
        void ApplyKind()
        {
            if (!_ready || _kind == null) return;
            int k = _kind.SelectedIndex;
            if (k == 5)
            {
                if (_src != null && Decal != null) { Decal(_src, _name); Close(); return; }
                MessageBox.Show(this, _src == null ? "Choisis d'abord une image." : "Ouvre d'abord un objet 3D dans Mr Duss, puis reviens ici.", "Mr Duss");
                _kind.SelectedIndex = 0; return;
            }
            _ready = false;
            if (k <= 2) { _reliefMode.SelectedIndex = 1; _base.Value = 0.6; _relief.Value = 1.6; _layer.SelectedIndex = 2; }   // clair en haut, couches de 0,08 mm
            else { _reliefMode.SelectedIndex = 2; _base.Value = 0.8; _relief.Value = 2.4; _layer.SelectedIndex = 4; }          // lithophanie : foncé = épais, 0,8 à 3,2 mm
            _ready = true;
            Refresh();
        }

        static double BedGuess(string machine)
        {
            string n = (machine ?? "").ToLowerInvariant();
            if (n.Contains("kobra 3 max")) return 420;
            if (n.Contains("k2 plus") || n.Contains("k2plus")) return 350;
            if (n.Contains("u1")) return 270;
            if (n.Contains("creator 5")) return 256;
            if (n.Contains("kobra 4")) return 260;
            return 250;
        }

        /// <summary>Taille en mm affichée dans l'unité choisie (mm, cm ou m).</summary>
        string U(double mm)
        {
            if (_unit == "cm") return (mm / 10).ToString("0.#", Fr) + " cm";
            if (_unit == "m") return (mm / 1000).ToString("0.###", Fr) + " m";
            return mm.ToString("0", Fr) + " mm";
        }

        Point Norm(Point p) { return new Point(Math.Max(0, Math.Min(1, p.X / Math.Max(1, _nx))), Math.Max(0, Math.Min(1, p.Y / Math.Max(1, _ny)))); }

        internal void Grid2(int a, int b)
        {
            // le plus grand nombre de colonnes sur le côté le plus long
            int cols = Math.Max(a, b), rows = Math.Min(a, b);
            if (_src != null && _src.PixelHeight > _src.PixelWidth) { int t = cols; cols = rows; rows = t; }
            SetGrid(cols, rows);
        }

        void SetGrid(int cols, int rows)
        {
            _cuts.Clear();
            for (int c = 1; c < cols; c++) _cuts.Add(new List<Point> { new Point(c / (double)cols, 0), new Point(c / (double)cols, 1) });
            for (int r = 1; r < rows; r++) _cuts.Add(new List<Point> { new Point(0, r / (double)rows), new Point(1, r / (double)rows) });
            RefreshCuts();
        }

        void FitBed()
        {
            if (_nx == 0) return;
            double W = _width.Value, H = W * _ny / _nx, usable = _bed.Value - 10;
            SetGrid(Math.Max(1, (int)Math.Ceiling(W / usable)), Math.Max(1, (int)Math.Ceiling(H / usable)));
        }

        /// <summary>Coupes dessinées → arêtes coupées (sur le quadrillage des cases), puis morceaux.</summary>
        internal void RefreshCuts()
        {
            if (_bedLabel != null) _bedLabel.Text = "Plateau : " + _bed.Value.ToString("0", Fr) + " × " + _bed.Value.ToString("0", Fr) + " mm";
            if (_nx == 0) return;
            int nx = _nx, ny = _ny;
            _vCut = new bool[(nx + 1) * ny]; _hCut = new bool[nx * (ny + 1)];
            foreach (var cut in _cuts)
            {
                int ci = (int)Math.Round(cut[0].X * nx), cj = (int)Math.Round(cut[0].Y * ny);
                for (int k = 1; k < cut.Count; k++)
                {
                    int ti = (int)Math.Round(cut[k].X * nx), tj = (int)Math.Round(cut[k].Y * ny);
                    int si = ci, sj = cj;
                    while (ci != ti || cj != tj)
                    {
                        // pas d'un coin au coin voisin, au plus près du trait
                        int dx = Math.Sign(ti - ci), dy = Math.Sign(tj - cj);
                        double lx = ti - si, ly = tj - sj, ll = lx * lx + ly * ly;
                        Func<int, int, double> off = (a, b) => ll == 0 ? 0 : Math.Abs((a - si) * ly - (b - sj) * lx);
                        bool stepX = dx != 0 && (dy == 0 || off(ci + dx, cj) <= off(ci, cj + dy));
                        if (stepX)
                        {
                            int i = Math.Min(ci, ci + dx);
                            if (i >= 0 && i < nx && cj >= 0 && cj <= ny) _hCut[cj * nx + i] = true;
                            ci += dx;
                        }
                        else
                        {
                            int j = Math.Min(cj, cj + dy);
                            if (j >= 0 && j < ny && ci >= 0 && ci <= nx) _vCut[j * (nx + 1) + ci] = true;
                            cj += dy;
                        }
                    }
                }
            }
            _piece = Plate.Pieces(nx, ny, _vCut, _hCut, out _npieces);
            // taille de chaque morceau
            double cs = _width.Value / nx, bed = _bed.Value;
            var lines = new List<string>(); int tooBig = 0; double bigW = 0, bigH = 0;
            foreach (var b in PieceBoxes())
            {
                double w = (b[2] - b[0] + 1) * cs, h = (b[3] - b[1] + 1) * cs;
                if (w * h > bigW * bigH) { bigW = w; bigH = h; }
                if (Math.Min(w, h) > bed - 5 || Math.Max(w, h) > bed - 5) tooBig++;
            }
            _cutInfo.Text = (_npieces == 1 ? "1 morceau (pas de coupe)" : _npieces + " morceaux") + " ; le plus grand : " + U(bigW) + " × " + U(bigH) + "." +
                            (tooBig > 0 ? "\n! " + tooBig + " morceau(x) plus grand(s) que le plateau : ajoute des coupes ou « Pour mon plateau »." : "");
            _cutInfo.Foreground = tooBig > 0 ? Brushes.Orange : Sub;
            DrawCuts();
        }

        /// <summary>Boîte (i0, j0, i1, j1) de chaque morceau, en cases.</summary>
        List<int[]> PieceBoxes()
        {
            var r = new List<int[]>();
            for (int p = 0; p < _npieces; p++) r.Add(new[] { int.MaxValue, int.MaxValue, -1, -1 });
            for (int j = 0; j < _ny; j++)
                for (int i = 0; i < _nx; i++)
                {
                    var b = r[_piece[j * _nx + i]];
                    b[0] = Math.Min(b[0], i); b[1] = Math.Min(b[1], j); b[2] = Math.Max(b[2], i); b[3] = Math.Max(b[3], j);
                }
            return r;
        }

        void DrawCuts()
        {
            _canvas.Children.Clear();
            if (_nx == 0 || _vCut == null) return;
            double th = Math.Max(1, Math.Max(_nx, _ny) / 250.0);
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                for (int j = 0; j < _ny; j++)
                    for (int i = 1; i < _nx; i++)
                        if (_vCut[j * (_nx + 1) + i] && _piece[j * _nx + i - 1] != _piece[j * _nx + i]) { c.BeginFigure(new Point(i, j), false, false); c.LineTo(new Point(i, j + 1), true, false); }
                for (int j = 1; j < _ny; j++)
                    for (int i = 0; i < _nx; i++)
                        if (_hCut[j * _nx + i] && _piece[(j - 1) * _nx + i] != _piece[j * _nx + i]) { c.BeginFigure(new Point(i, j), false, false); c.LineTo(new Point(i + 1, j), true, false); }
            }
            g.Freeze();
            _canvas.Children.Add(new System.Windows.Shapes.Path { Data = g, Stroke = Brushes.Red, StrokeThickness = th });
            // numéro de chaque morceau
            if (_npieces > 1)
            {
                var boxes = PieceBoxes();
                var order = Order(boxes);
                for (int k = 0; k < order.Count; k++)
                {
                    var b = boxes[order[k]];
                    var tb = new TextBlock { Text = (k + 1).ToString(), Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = Math.Max(8, Math.Max(_nx, _ny) / 18.0),
                                             Background = new SolidColorBrush(Color.FromArgb(0xA0, 0, 0, 0)), Padding = new Thickness(th * 2, 0, th * 2, 0) };
                    Canvas.SetLeft(tb, (b[0] + b[2]) / 2.0 - tb.FontSize * 0.3); Canvas.SetTop(tb, (b[1] + b[3]) / 2.0 - tb.FontSize * 0.6);
                    _canvas.Children.Add(tb);
                }
            }
            if (_drawing != null && _drawing.Count >= 2)
            {
                var pl = new System.Windows.Shapes.Polyline { Stroke = Brushes.Orange, StrokeThickness = th, StrokeDashArray = new DoubleCollection { 3, 2 } };
                foreach (var p in _drawing) pl.Points.Add(new Point(p.X * _nx, p.Y * _ny));
                _canvas.Children.Add(pl);
            }
        }

        /// <summary>Ordre de lecture des morceaux : de haut en bas, puis de gauche à droite.</summary>
        List<int> Order(List<int[]> boxes)
        {
            double tol = _ny / 8.0;
            return Enumerable.Range(0, boxes.Count).OrderBy(p => Math.Round(((boxes[p][1] + boxes[p][3]) / 2.0) / tol)).ThenBy(p => boxes[p][0] + boxes[p][2]).ToList();
        }

        /// <summary>Crée la plaque (3MF en couleurs) dans Documents\Mr Duss\Plaques et l'ouvre dans Mr Duss.</summary>
        public string Make(string dir = null)
        {
            if (_col == null) { _info.Text = "Choisis d'abord une image."; return null; }
            Mouse.OverrideCursor = Cursors.Wait;
            try
            {
                double lh = LayerH;
                if (dir == null) dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mr Duss", "Plaques");
                Directory.CreateDirectory(dir);
                string baseName = System.IO.Path.GetFileNameWithoutExtension(_name);
                foreach (char ch in System.IO.Path.GetInvalidFileNameChars()) baseName = baseName.Replace(ch, '_');
                string file = System.IO.Path.Combine(dir, baseName + " - plaque " + _width.Value.ToString("0", Fr) + " mm" + (_npieces > 1 ? ", " + _npieces + " morceaux" : "") + ", couche " + lh.ToString("0.00", CultureInfo.InvariantCulture) + " mm.3mf");
                string title = baseName + " (plaque image)";
                if (_npieces <= 1)
                    Plate.Write3mf(Plate.Build(_col, _lum, _nx, _ny, _width.Value, lh, _base.Value, _reliefMode.SelectedIndex, _relief.Value), file, title);
                else
                {
                    // morceaux écartés les uns des autres (objets séparés dans le slicer), numérotés dans l'ordre de lecture
                    var boxes = PieceBoxes(); var order = Order(boxes);
                    double cs = _width.Value / _nx, cx = _nx / 2.0, cy = _ny / 2.0;
                    var parts = new List<PlateMesh>(); var names = new List<string>();
                    string sub = System.IO.Path.Combine(dir, baseName + " - " + _npieces + " morceaux");
                    Directory.CreateDirectory(sub);
                    for (int k = 0; k < order.Count; k++)
                    {
                        var b = boxes[order[k]];
                        double dx = (b[0] + b[2] + 1) / 2.0 - cx, dy = cy - (b[1] + b[3] + 1) / 2.0, dl = Math.Sqrt(dx * dx + dy * dy);
                        double ox = dl > 0 ? (dx * 0.08 + dx / dl * 3 / cs) * cs : 0, oy = dl > 0 ? (dy * 0.08 + dy / dl * 3 / cs) * cs : 0;
                        var pm = Plate.Build(_col, _lum, _nx, _ny, _width.Value, lh, _base.Value, _reliefMode.SelectedIndex, _relief.Value, _piece, order[k], ox, oy);
                        if (pm == null) continue;
                        string nm = "Morceau " + (k + 1) + " de " + order.Count;
                        parts.Add(pm); names.Add(nm);
                        Plate.Write3mf(Plate.Build(_col, _lum, _nx, _ny, _width.Value, lh, _base.Value, _reliefMode.SelectedIndex, _relief.Value, _piece, order[k]),
                                       System.IO.Path.Combine(sub, baseName + " - morceau " + (k + 1) + ", couche " + lh.ToString("0.00", CultureInfo.InvariantCulture) + " mm.3mf"), nm);
                    }
                    Plate.Write3mf(parts, names, file, title);
                }
                _info.Text = "Plaque créée : " + file + (_npieces > 1 ? "\nUn fichier par morceau aussi, dans le dossier « " + baseName + " - " + _npieces + " morceaux »." : "");
                if (_open != null) { _open(file); Close(); }
                return file;
            }
            catch (Exception ex) { _info.Text = "Échec : " + ex.Message; return null; }
            finally { Mouse.OverrideCursor = null; }
        }

        /// <summary>Test : plaque sans coupe, puis 6 morceaux en relief, puis une coupe dessinée ; fenêtre rendue en PNG.</summary>
        public static int Test(string input, string outDir, string spools)
        {
            var log = new List<string>();
            try
            {
                Directory.CreateDirectory(outDir);
                var src = ImageOps.Decode(File.ReadAllBytes(input));
                var sp = new List<int>();
                foreach (var part in (spools ?? "").Split(',')) { int rgb; if (MachineStore.TryHex(part.Trim(), out rgb)) sp.Add(rgb); }
                var m = new Machine { Name = "test" };
                foreach (int c in sp) m.Spools.Add(new Spool(c, MachineStore.AutoName(c)));
                var range = sp.Count >= 2 ? FullSpectrum.Palette(m).Where(r => r.Idx.Length >= 1).Select(r => r.Rgb & 0xFFFFFF).ToList() : sp;
                var w = new PlateWindow(src, System.IO.Path.GetFileName(input), sp, range, "Anycubic Kobra 3 Max V2", null)
                { WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000, ShowInTaskbar = false, ShowActivated = false };
                w.Show();
                var sw = System.Diagnostics.Stopwatch.StartNew();
                string a = w.TestMake(150, 2, 0, 0, outDir);
                log.Add("plaque : " + a + " (" + sw.ElapsedMilliseconds + " ms) ; couche lue = " + Plate.LayerOf(a) + " ; " + w._info.Text);
                sw.Restart();
                w.Grid2(3, 2);
                string b = w.TestMake(800, 2, 1, 0, outDir);
                log.Add("6 morceaux : " + b + " (" + sw.ElapsedMilliseconds + " ms) ; " + w._npieces + " morceaux ; " + w._cutInfo.Text.Replace("\n", " ") + " ; " + w._info.Text.Replace("\n", " "));
                w._cuts.Clear();
                w._cuts.Add(new List<Point> { new Point(0.5, 0), new Point(0.45, 0.3), new Point(0.6, 0.6), new Point(0.5, 1) });
                w._cuts.Add(new List<Point> { new Point(0, 0.5), new Point(1, 0.5) });
                w.RefreshCuts();
                log.Add("coupes dessinées : " + w._npieces + " morceaux ; " + w._cutInfo.Text.Replace("\n", " "));
                Lang.Load(); Lang.Now(w);
                w.UpdateLayout();
                var el = (FrameworkElement)w.Content;
                var rtb = new RenderTargetBitmap((int)el.ActualWidth, (int)el.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen()) { dc.DrawRectangle(w.Background, null, new Rect(0, 0, el.ActualWidth, el.ActualHeight)); dc.DrawRectangle(new VisualBrush(el), null, new Rect(0, 0, el.ActualWidth, el.ActualHeight)); }
                rtb.Render(dv);
                var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
                using (var fs = File.Create(System.IO.Path.Combine(outDir, "fenetre-plaque.png"))) enc.Save(fs);
                if (Environment.GetEnvironmentVariable("MRDUSS_TEXTES") == "1") try { Lang.Dump(w, System.IO.Path.Combine(outDir, "fenetre-plaque.textes.txt")); } catch { }
                string c2 = w.TestMake(800, 2, 0, 0, outDir);
                log.Add("plaque coupes dessinées : " + c2);
                w.Close();
                File.WriteAllLines(System.IO.Path.Combine(outDir, "plaque.txt"), log, System.Text.Encoding.UTF8);
                return 0;
            }
            catch (Exception ex) { log.Add("ERREUR : " + ex); File.WriteAllLines(System.IO.Path.Combine(outDir, "plaque.txt"), log, System.Text.Encoding.UTF8); return 1; }
        }

        /// <summary>Test : réglages imposés puis plaque créée dans dir.</summary>
        internal string TestMake(int width, int layerIndex, int reliefMode, int colorIndex, string dir)
        {
            _ready = false;
            _width.Value = width; _layer.SelectedIndex = layerIndex; _reliefMode.SelectedIndex = reliefMode; _colors.SelectedIndex = Math.Min(colorIndex, _colors.Items.Count - 1);
            _ready = true;
            Refresh();
            return Make(dir);
        }
    }
}
