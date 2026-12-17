// Fenêtre « Couper / taille » : redimensionner un modèle (STL, 3MF) et le couper en morceaux par des coupes droites
// tracées sur la vue de dessus (ou 4, 6, 8, 9 morceaux, ou selon le plateau), pour une grande déco ou un tableau en peinture 3D couleur.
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
    public sealed class CutWindow : Window
    {
        static readonly Brush Sub = new SolidColorBrush(Color.FromRgb(0x9A, 0xA3, 0xAE));
        static readonly Brush Txt = new SolidColorBrush(Color.FromRgb(0xC9, 0xCE, 0xD6));
        static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");
        const int View = 640;

        readonly MeshModel _m; readonly int[] _col; readonly bool _hasColors; readonly string _name;
        readonly Action<string, bool> _open;
        readonly double _x0, _y0, _z0, _w0, _h0, _t0;      // boîte du modèle d'origine (mm)
        int _iw, _ih; byte[] _cover;                        // vue de dessus : pixels couverts
        readonly List<double[]> _cuts = new List<double[]>(); // coupes : x0, y0, x1, y1 en fraction de la boîte (y vers le bas)
        Point? _from; Point _to;
        readonly Image _view = new Image { Stretch = Stretch.Fill };
        readonly Canvas _canvas = new Canvas { Background = Brushes.Transparent, Cursor = Cursors.Cross };
        readonly Grid _stage = new Grid();
        Slider _width, _bed, _jDiam, _jGap; CheckBox _keepZ, _joints; TextBlock _wLabel, _bedLabel, _cutInfo, _info, _jLabel;
        int _pieces = 1;

        public CutWindow(MeshModel m, int[] colors, bool hasColors, string name, string machineName, Action<string, bool> open)
        {
            _m = m; _col = colors ?? m.C; _hasColors = hasColors; _name = name ?? "modèle"; _open = open;
            float a, b, c, d, e, f; m.GetBounds(out a, out b, out c, out d, out e, out f);
            _x0 = a; _y0 = b; _z0 = c; _w0 = Math.Max(0.01, d - a); _h0 = Math.Max(0.01, e - b); _t0 = Math.Max(0.01, f - c);
            Title = "Couper / redimensionner — « " + _name + " »";
            Width = 1080; Height = 760; WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Background = new SolidColorBrush(Color.FromRgb(0x25, 0x2A, 0x31));
            Resources.Add(typeof(Button), ViewerWindow.ButtonStyle());

            var root = new DockPanel { Margin = new Thickness(12) };
            var side = new StackPanel { Width = 330, Margin = new Thickness(12, 0, 0, 0) };
            var scroll = new ScrollViewer { Content = side, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            DockPanel.SetDock(scroll, Dock.Right);
            Func<string, TextBlock> head = t => { var h = new TextBlock { Text = t, Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 12, 0, 4) }; side.Children.Add(h); return h; };
            Func<string, TextBlock> note = t => { var h = new TextBlock { Text = t, Foreground = Sub, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 2) }; side.Children.Add(h); return h; };

            head("Taille");
            note("D'origine : " + _w0.ToString("0.#", Fr) + " × " + _h0.ToString("0.#", Fr) + " × " + _t0.ToString("0.##", Fr) + " mm (largeur × profondeur × hauteur).");
            _wLabel = new TextBlock { Foreground = Txt, Margin = new Thickness(0, 4, 0, 0) }; side.Children.Add(_wLabel);
            _width = new Slider { Minimum = Math.Max(5, Math.Round(_w0 * 0.1)), Maximum = Math.Max(1500, Math.Round(_w0 * 4)), Value = Math.Round(_w0, 1), IsMoveToPointEnabled = true };
            _width.ValueChanged += delegate { RefreshCuts(); };
            side.Children.Add(_width);
            var sizes = new WrapPanel();
            foreach (var pct in new[] { 50, 100, 150, 200, 300 })
            {
                var bt = new Button { Content = pct + " %", Margin = new Thickness(0, 0, 4, 4), Padding = new Thickness(7, 2, 7, 2) };
                int p = pct; bt.Click += delegate { _width.Value = Math.Min(_width.Maximum, _w0 * p / 100.0); };
                sizes.Children.Add(bt);
            }
            side.Children.Add(sizes);
            _keepZ = new CheckBox { IsChecked = _t0 < 0.15 * Math.Max(_w0, _h0), Margin = new Thickness(0, 2, 0, 2),
                Content = new TextBlock { Text = "Garder l'épaisseur (hauteur) : pour une plaque ou un tableau en peinture 3D couleur, les couches de couleur restent justes", Foreground = Txt, TextWrapping = TextWrapping.Wrap } };
            _keepZ.Checked += delegate { RefreshCuts(); }; _keepZ.Unchecked += delegate { RefreshCuts(); };
            side.Children.Add(_keepZ);

            head("Découpe en morceaux");
            var cutRow = new WrapPanel();
            Action<string, string, Action> cbtn = (t, tip, act) => { var bt = new Button { Content = t, ToolTip = tip, Margin = new Thickness(0, 0, 4, 4), Padding = new Thickness(7, 3, 7, 3) }; bt.Click += delegate { act(); }; cutRow.Children.Add(bt); };
            cbtn("Sans coupe", null, () => { _cuts.Clear(); RefreshCuts(); });
            cbtn("2", null, () => Grid2(2, 1));
            cbtn("4 (2 × 2)", null, () => Grid2(2, 2));
            cbtn("6 (3 × 2)", null, () => Grid2(3, 2));
            cbtn("8 (4 × 2)", null, () => Grid2(4, 2));
            cbtn("9 (3 × 3)", null, () => Grid2(3, 3));
            cbtn("Pour mon plateau", "Le moins de morceaux possible qui tiennent chacun sur le plateau", () => FitBed());
            cbtn("Annuler la dernière coupe", "Aussi : clic droit sur la vue", () => { if (_cuts.Count > 0) { _cuts.RemoveAt(_cuts.Count - 1); RefreshCuts(); } });
            side.Children.Add(cutRow);
            note("Trace une coupe sur la vue de dessus : glisse avec le bouton gauche. La coupe est droite (verticale, horizontale ou en biais) et traverse tout le modèle ; " +
                 "Maj : coupe bien droite (horizontale ou verticale). Clic droit : enlève la dernière.");
            _bedLabel = new TextBlock { Foreground = Txt, Margin = new Thickness(0, 4, 0, 0) }; side.Children.Add(_bedLabel);
            _bed = new Slider { Minimum = 150, Maximum = 500, Value = BedGuess(machineName), IsMoveToPointEnabled = true, IsSnapToTickEnabled = true, TickFrequency = 5 };
            _bed.ValueChanged += delegate { RefreshCuts(); };
            side.Children.Add(_bed);
            // plateaux de mes imprimantes (taille lue dans leur projet ou profil de slicer) : un clic = coupe à la bonne taille
            note("Mes imprimantes (taille du plateau) : clique pour couper pour celle-là.");
            var beds = new WrapPanel(); side.Children.Add(beds);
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
            }).ContinueWith(t => Dispatcher.BeginInvoke(new Action(() =>
            {
                foreach (var bd in t.Result)
                {
                    var b0 = bd;
                    var bt = new Button { Content = b0.Item1 + " · " + Math.Round(b0.Item2).ToString(Fr) + " × " + Math.Round(b0.Item3).ToString(Fr), Margin = new Thickness(0, 0, 4, 4), Padding = new Thickness(6, 2, 6, 2) };
                    bt.Click += delegate { _bed.Value = Math.Max(_bed.Minimum, Math.Min(_bed.Maximum, Math.Min(b0.Item2, b0.Item3))); FitBed(); };
                    beds.Children.Add(bt);
                }
                if (t.Result.Count == 0) beds.Children.Add(new TextBlock { Text = "(aucun projet de slicer trouvé : règle la taille avec le curseur)", Foreground = Sub, FontSize = 11 });
            })));
            _cutInfo = note("");
            head("Dans le slicer");
            var onePer = new RadioButton { Margin = new Thickness(0, 2, 0, 2), IsChecked = ColorExport.OnePiecePerPlate,
                Content = new TextBlock { Text = "Un morceau par plaque (4 morceaux = 4 plaques)", Foreground = Txt, TextWrapping = TextWrapping.Wrap } };
            var fewest = new RadioButton { Margin = new Thickness(0, 2, 0, 2), IsChecked = !ColorExport.OnePiecePerPlate,
                Content = new TextBlock { Text = "Le moins de plaques possible (tout sur une plaque si ça tient)", Foreground = Txt, TextWrapping = TextWrapping.Wrap } };
            onePer.Checked += delegate { ColorExport.OnePiecePerPlate = true; };
            fewest.Checked += delegate { ColorExport.OnePiecePerPlate = false; };
            side.Children.Add(onePer); side.Children.Add(fewest);
            note("À l'envoi au slicer, chaque morceau garde sa vraie taille et va sur sa plaque (Snapmaker Orca, OrcaSlicer, Flash Studio). " +
                 "Anycubic Slicer Next ne lit pas les projets à plusieurs plaques : ouvre plutôt les morceaux un par un.");

            head("Assemblage : parties positives et négatives");
            _joints = new CheckBox { IsChecked = false, Margin = new Thickness(0, 2, 0, 2),
                Content = new TextBlock { Text = "Tenons et trous sur chaque coupe : le tenon (partie positive) sur le plus petit morceau, comme un bras, " +
                                                 "le trou (partie négative) dans le plus gros, comme le tronc. Les morceaux s'emboîtent.", Foreground = Txt, TextWrapping = TextWrapping.Wrap } };
            side.Children.Add(_joints);
            _jLabel = new TextBlock { Foreground = Txt, Margin = new Thickness(0, 4, 0, 0) }; side.Children.Add(_jLabel);
            _jDiam = new Slider { Minimum = 0, Maximum = 20, Value = 0, IsMoveToPointEnabled = true, IsSnapToTickEnabled = true, TickFrequency = 1 };
            side.Children.Add(_jDiam);
            _jGap = new Slider { Minimum = 0.1, Maximum = 0.6, Value = 0.3, IsMoveToPointEnabled = true, IsSnapToTickEnabled = true, TickFrequency = 0.05 };
            side.Children.Add(_jGap);
            Action jl = () => _jLabel.Text = "Diamètre du tenon : " + (_jDiam.Value < 1 ? "automatique (3 à 10 mm selon la coupe)" : _jDiam.Value.ToString("0", Fr) + " mm") +
                                             "\nJeu : " + _jGap.Value.ToString("0.00", Fr) + " mm (0,2 serré · 0,3 normal · 0,4 et plus : facile à emboîter)";
            _jDiam.ValueChanged += delegate { jl(); }; _jGap.ValueChanged += delegate { jl(); }; jl();
            note("Le trou est un peu plus large et plus profond que le tenon. Sur une grande coupe, deux tenons empêchent les morceaux de tourner. " +
                 "Une coupe trop fine (moins de 6 mm d'épaisseur environ) n'en reçoit pas.");

            _info = note("");
            var make = new Button { Content = "Couper et ouvrir", Margin = new Thickness(0, 12, 0, 0), Padding = new Thickness(12, 8, 12, 8),
                                    Background = new SolidColorBrush(Color.FromRgb(0x1F, 0x6F, 0xB2)), Foreground = Brushes.White, FontWeight = FontWeights.SemiBold };
            make.Click += delegate { Make(null); };
            side.Children.Add(make);
            note("Chaque coupe est refermée par une face plate : les morceaux sont fermés, prêts à trancher. Couleurs gardées. " +
                 "Fichiers rangés dans Documents › Mr Duss › Découpes : un 3MF avec tous les morceaux écartés, et un 3MF par morceau.");

            root.Children.Add(scroll);
            BuildTopView();
            _stage.Children.Add(_view); _stage.Children.Add(_canvas);
            _stage.Width = _iw; _stage.Height = _ih; _view.Width = _iw; _view.Height = _ih; _canvas.Width = _iw; _canvas.Height = _ih;
            _canvas.MouseLeftButtonDown += (s, ev) => { _from = ev.GetPosition(_canvas); _to = _from.Value; _canvas.CaptureMouse(); DrawCuts(); ev.Handled = true; };
            _canvas.MouseMove += (s, ev) =>
            {
                if (_from == null) return;
                _to = ev.GetPosition(_canvas);
                if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0)
                {
                    if (Math.Abs(_to.X - _from.Value.X) > Math.Abs(_to.Y - _from.Value.Y)) _to.Y = _from.Value.Y; else _to.X = _from.Value.X;
                }
                DrawCuts();
            };
            _canvas.MouseLeftButtonUp += (s, ev) =>
            {
                if (_from == null) return;
                _canvas.ReleaseMouseCapture();
                var p0 = _from.Value; _from = null;
                if (Math.Abs(_to.X - p0.X) + Math.Abs(_to.Y - p0.Y) > 6) _cuts.Add(new[] { p0.X / _iw, p0.Y / _ih, _to.X / _iw, _to.Y / _ih });
                RefreshCuts();
            };
            _canvas.MouseRightButtonDown += (s, ev) => { if (_cuts.Count > 0) { _cuts.RemoveAt(_cuts.Count - 1); RefreshCuts(); } ev.Handled = true; };
            root.Children.Add(new Border { Background = new SolidColorBrush(Color.FromRgb(0x1A, 0x1E, 0x23)), CornerRadius = new CornerRadius(6), Padding = new Thickness(8),
                                           Child = new Viewbox { Child = _stage, Stretch = Stretch.Uniform } });
            Content = root;
            RefreshCuts();
        }

        static double BedGuess(string machine)
        {
            string n = (machine ?? "").ToLowerInvariant();
            if (n.Contains("kobra 3 max")) return 420;
            if (n.Contains("k2 plus") || n.Contains("k2plus")) return 350;
            if (n.Contains("u1")) return 270;
            return 250;
        }

        double Scale { get { return _width.Value / _w0; } }
        double W { get { return _w0 * Scale; } }
        double H { get { return _h0 * Scale; } }

        /// <summary>Vue de dessus : couleur du triangle le plus haut à chaque pixel, assombrie selon la hauteur.</summary>
        void BuildTopView()
        {
            double k = View / Math.Max(_w0, _h0);
            _iw = Math.Max(8, (int)Math.Ceiling(_w0 * k)); _ih = Math.Max(8, (int)Math.Ceiling(_h0 * k));
            var px = new int[_iw * _ih]; var zb = new float[_iw * _ih]; _cover = new byte[_iw * _ih];
            for (int i = 0; i < zb.Length; i++) { zb[i] = float.MinValue; px[i] = unchecked((int)0xFF1A1E23); }
            var V = _m.V;
            for (int t = 0; t < _m.TriangleCount; t++)
            {
                int o = t * 9;
                double ax = (V[o] - _x0) * k, ay = (_y0 + _h0 - V[o + 1]) * k, bx = (V[o + 3] - _x0) * k, by = (_y0 + _h0 - V[o + 4]) * k, cx = (V[o + 6] - _x0) * k, cy = (_y0 + _h0 - V[o + 7]) * k;
                float z = Math.Max(V[o + 2], Math.Max(V[o + 5], V[o + 8]));
                double sh = 0.55 + 0.45 * (z - _z0) / _t0;
                int col = _col[t];
                int r = (int)(((col >> 16) & 255) * sh), g = (int)(((col >> 8) & 255) * sh), bl = (int)((col & 255) * sh);
                int c2 = unchecked((int)0xFF000000) | (r << 16) | (g << 8) | bl;
                int x0 = Math.Max(0, (int)Math.Floor(Math.Min(ax, Math.Min(bx, cx)))), x1 = Math.Min(_iw - 1, (int)Math.Floor(Math.Max(ax, Math.Max(bx, cx))));
                int y0 = Math.Max(0, (int)Math.Floor(Math.Min(ay, Math.Min(by, cy)))), y1 = Math.Min(_ih - 1, (int)Math.Floor(Math.Max(ay, Math.Max(by, cy))));
                double den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        bool inside;
                        if (x0 == x1 && y0 == y1) inside = true;   // triangle plus petit qu'un pixel
                        else if (Math.Abs(den) < 1e-12) inside = false;
                        else
                        {
                            double px0 = x + 0.5, py0 = y + 0.5;
                            double l1 = ((by - cy) * (px0 - cx) + (cx - bx) * (py0 - cy)) / den, l2 = ((cy - ay) * (px0 - cx) + (ax - cx) * (py0 - cy)) / den;
                            inside = l1 >= -0.02 && l2 >= -0.02 && 1 - l1 - l2 >= -0.02;
                        }
                        if (!inside) continue;
                        int i = y * _iw + x;
                        _cover[i] = 1;
                        if (z > zb[i]) { zb[i] = z; px[i] = c2; }
                    }
            }
            _view.Source = ImageOps.ToBitmap(px, _iw, _ih);
        }

        void Grid2(int a, int b)
        {
            int cols = Math.Max(a, b), rows = Math.Min(a, b);
            if (_h0 > _w0) { int t = cols; cols = rows; rows = t; }
            SetGrid(cols, rows);
        }

        void SetGrid(int cols, int rows)
        {
            _cuts.Clear();
            for (int c = 1; c < cols; c++) _cuts.Add(new[] { c / (double)cols, 0.0, c / (double)cols, 1.0 });
            for (int r = 1; r < rows; r++) _cuts.Add(new[] { 0.0, r / (double)rows, 1.0, r / (double)rows });
            RefreshCuts();
        }

        void FitBed()
        {
            double usable = _bed.Value - 10;
            SetGrid(Math.Max(1, (int)Math.Ceiling(W / usable)), Math.Max(1, (int)Math.Ceiling(H / usable)));
        }

        /// <summary>Plans de coupe dans les coordonnées du modèle mis à l'échelle (nx, ny, d).</summary>
        List<double[]> Planes(double s)
        {
            var r = new List<double[]>();
            foreach (var c in _cuts)
            {
                double x0 = _x0 * s + c[0] * _w0 * s, y0 = (_y0 + _h0) * s - c[1] * _h0 * s, x1 = _x0 * s + c[2] * _w0 * s, y1 = (_y0 + _h0) * s - c[3] * _h0 * s;
                double dx = x1 - x0, dy = y1 - y0, l = Math.Sqrt(dx * dx + dy * dy);
                if (l < 1e-9) continue;
                double nx = -dy / l, ny = dx / l;
                r.Add(new[] { nx, ny, nx * x0 + ny * y0 });
            }
            return r;
        }

        /// <summary>Morceaux d'après la vue de dessus : pixels couverts regroupés par côté de chaque coupe.</summary>
        Dictionary<long, int[]> PieceBoxes()
        {
            var res = new Dictionary<long, int[]>();   // code → x0, y0, x1, y1, n, sx, sy
            var pl = _cuts.Select(c => new[] { c[0] * _iw, c[1] * _ih, c[2] * _iw, c[3] * _ih }).ToList();
            for (int y = 0; y < _ih; y++)
                for (int x = 0; x < _iw; x++)
                {
                    if (_cover[y * _iw + x] == 0) continue;
                    long code = 0;
                    for (int k = 0; k < pl.Count && k < 62; k++)
                    {
                        var c = pl[k];
                        if ((c[2] - c[0]) * (y + 0.5 - c[1]) - (c[3] - c[1]) * (x + 0.5 - c[0]) >= 0) code |= 1L << k;
                    }
                    int[] b;
                    if (!res.TryGetValue(code, out b)) { b = new[] { x, y, x, y, 0, 0, 0 }; res[code] = b; }
                    b[0] = Math.Min(b[0], x); b[1] = Math.Min(b[1], y); b[2] = Math.Max(b[2], x); b[3] = Math.Max(b[3], y); b[4]++; b[5] += x; b[6] += y;
                }
            return res;
        }

        void RefreshCuts()
        {
            if (_cutInfo == null || _iw == 0) return;
            _wLabel.Text = "Largeur : " + W.ToString("0", Fr) + " mm × profondeur " + H.ToString("0", Fr) + " mm × hauteur " +
                           (_keepZ.IsChecked == true ? _t0 : _t0 * Scale).ToString("0.##", Fr) + " mm (" + (Scale * 100).ToString("0", Fr) + " %)";
            _bedLabel.Text = "Plateau : " + _bed.Value.ToString("0", Fr) + " × " + _bed.Value.ToString("0", Fr) + " mm";
            var boxes = PieceBoxes().Values.Where(b => b[4] > 2).ToList();
            _pieces = Math.Max(1, boxes.Count);
            double mmPx = W / _iw;
            int tooBig = 0; double bw = 0, bh = 0;
            foreach (var b in boxes)
            {
                double w = (b[2] - b[0] + 1) * mmPx, h = (b[3] - b[1] + 1) * mmPx;
                if (w * h > bw * bh) { bw = w; bh = h; }
                if (Math.Max(w, h) > _bed.Value - 5) tooBig++;
            }
            _cutInfo.Text = (_pieces == 1 ? "1 morceau (pas de coupe)" : _pieces + " morceaux") + " ; le plus grand : ≈ " + bw.ToString("0", Fr) + " × " + bh.ToString("0", Fr) + " mm." +
                            (tooBig > 0 ? "\n! " + tooBig + " morceau(x) plus grand(s) que le plateau : ajoute des coupes ou « Pour mon plateau »." : "");
            _cutInfo.Foreground = tooBig > 0 ? Brushes.Orange : Sub;
            DrawCuts(boxes);
        }

        void DrawCuts(List<int[]> boxes = null)
        {
            _canvas.Children.Clear();
            double th = Math.Max(1.5, Math.Max(_iw, _ih) / 300.0);
            Action<double, double, double, double, Brush, bool> line = (x0, y0, x1, y1, br, dash) =>
            {
                // prolongée jusqu'aux bords de la vue
                double dx = x1 - x0, dy = y1 - y0, l = Math.Sqrt(dx * dx + dy * dy);
                if (l < 1e-9) return;
                double e = (_iw + _ih) * 2 / l;
                var ln = new Line { X1 = x0 - dx * e, Y1 = y0 - dy * e, X2 = x1 + dx * e, Y2 = y1 + dy * e, Stroke = br, StrokeThickness = th };
                if (dash) ln.StrokeDashArray = new DoubleCollection { 3, 2 };
                _canvas.Children.Add(ln);
            };
            _canvas.ClipToBounds = true;
            foreach (var c in _cuts) line(c[0] * _iw, c[1] * _ih, c[2] * _iw, c[3] * _ih, Brushes.Red, false);
            if (_from != null) line(_from.Value.X, _from.Value.Y, _to.X, _to.Y, Brushes.Orange, true);
            if (boxes != null && boxes.Count > 1)
            {
                int k = 1;
                foreach (var b in boxes.OrderBy(b => Math.Round((b[6] / (double)b[4]) / (_ih / 8.0))).ThenBy(b => b[5] / (double)b[4]))
                {
                    var tb = new TextBlock { Text = (k++).ToString(), Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = Math.Max(10, Math.Max(_iw, _ih) / 22.0),
                                             Background = new SolidColorBrush(Color.FromArgb(0xA0, 0, 0, 0)), Padding = new Thickness(4, 0, 4, 0) };
                    Canvas.SetLeft(tb, b[5] / (double)b[4] - tb.FontSize * 0.35); Canvas.SetTop(tb, b[6] / (double)b[4] - tb.FontSize * 0.65);
                    _canvas.Children.Add(tb);
                }
            }
        }

        /// <summary>Met à l'échelle, coupe, écrit le 3MF de tous les morceaux (écartés) et un 3MF par morceau ; l'ouvre dans Mr Duss.</summary>
        public string Make(string dir)
        {
            Mouse.OverrideCursor = Cursors.Wait;
            try
            {
                double s = Scale; bool keepZ = _keepZ.IsChecked == true;
                var src = new MeshCut.Soup();
                var V = _m.V;
                src.V.Capacity = V.Length; src.C.Capacity = _m.TriangleCount;
                Func<double, double> snap = v => Math.Round(v * 1e4) / 1e4;   // points calés : les copies d'un même sommet restent du même côté des coupes
                for (int i = 0; i < V.Length; i += 3) { src.V.Add(snap(V[i] * s)); src.V.Add(snap(V[i + 1] * s)); src.V.Add(snap(keepZ ? V[i + 2] - _z0 : (V[i + 2] - _z0) * s)); }
                MeshCut.Forced = 0;
                for (int t = 0; t < _m.TriangleCount; t++) src.C.Add(_hasColors ? _col[t] & 0xFFFFFF : 0xB0B0B0);
                int open;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var joints = new MeshCut.Joints { On = _joints.IsChecked == true, Diam = _jDiam.Value < 1 ? 0 : _jDiam.Value, Gap = _jGap.Value };
                var pieces = MeshCut.Cut(src, Planes(s), out open, joints);
                LastJoints = joints;
                if (pieces.Count == 0) { _info.Text = "Rien à couper."; return null; }
                // ordre de lecture (de haut en bas, puis de gauche à droite) et écartement
                var cen = pieces.Select(p => { double sx = 0, sy = 0; int n = p.V.Count / 3; for (int i = 0; i < p.V.Count; i += 3) { sx += p.V[i]; sy += p.V[i + 1]; } return new[] { sx / n, sy / n }; }).ToList();
                double mx = cen.Average(q => q[0]), my = cen.Average(q => q[1]), band = H / 8;
                var order = Enumerable.Range(0, pieces.Count).OrderBy(i => -Math.Round(cen[i][1] / Math.Max(1e-6, band))).ThenBy(i => cen[i][0]).ToList();
                if (dir == null) dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mr Duss", "Découpes");
                Directory.CreateDirectory(dir);
                string baseName = System.IO.Path.GetFileNameWithoutExtension(_name);
                foreach (char ch in System.IO.Path.GetInvalidFileNameChars()) baseName = baseName.Replace(ch, '_');
                string tag = W.ToString("0", Fr) + " mm" + (pieces.Count > 1 ? ", " + pieces.Count + " morceaux" : "");
                string file = System.IO.Path.Combine(dir, baseName + " - " + tag + ".3mf");
                var parts = new List<PlateMesh>(); var names = new List<string>();
                string sub = pieces.Count > 1 ? System.IO.Path.Combine(dir, baseName + " - " + tag) : null;
                if (sub != null) Directory.CreateDirectory(sub);
                int openEdges = 0;
                for (int k = 0; k < order.Count; k++)
                {
                    int i = order[k];
                    double dx = cen[i][0] - mx, dy = cen[i][1] - my, dl = Math.Sqrt(dx * dx + dy * dy);
                    double sp = joints.On ? 19 : 3;   // tenons : écartés davantage, pour que chaque morceau reste une pièce à part
                    double ox = dl > 0 ? dx * 0.08 + dx / dl * sp : 0, oy = dl > 0 ? dy * 0.08 + dy / dl * sp : 0;
                    var pm = MeshCut.ToMesh(pieces[i], ox, oy);
                    openEdges += MeshCut.OpenEdges(pm);
                    string nm = pieces.Count > 1 ? "Morceau " + (k + 1) + " de " + pieces.Count : baseName;
                    parts.Add(pm); names.Add(nm);
                    if (sub != null) Plate.Write3mf(new List<PlateMesh> { MeshCut.ToMesh(pieces[i], 0, 0) }, new List<string> { nm }, System.IO.Path.Combine(sub, baseName + " - morceau " + (k + 1) + ".3mf"), nm);
                }
                Plate.Write3mf(parts, names, file, baseName);
                _info.Text = pieces.Count + " morceau(x) en " + (sw.ElapsedMilliseconds / 1000.0).ToString("0.0", Fr) + " s → " + file +
                             (openEdges > 0 || open > 0 ? "\n! " + (open > 0 ? open + " coupe(s) pas refermée(s)" : openEdges + " arêtes ouvertes") + " : le modèle d'origine n'est pas étanche à cet endroit ; le slicer le répare en général." : "\nMorceaux bien fermés.") +
                             (joints.On ? "\n" + joints.Made + " tenon(s) et autant de trous" + (joints.Skipped > 0 ? " ; " + joints.Skipped + " coupe(s) trop fine(s) pour un tenon" : "") + "." : "");
                LastOpenEdges = openEdges; LastOpenLoops = open; LastPieces = pieces.Count;
                if (_open != null) { _open(file, _hasColors); Close(); }
                return file;
            }
            catch (Exception ex) { _info.Text = "Échec : " + ex.Message; return null; }
            finally { Mouse.OverrideCursor = null; }
        }

        internal int LastOpenEdges, LastOpenLoops, LastPieces;
        internal MeshCut.Joints LastJoints;

        /// <summary>Test : modèle coupé en 2 × 2, puis selon le plateau, puis par une coupe en biais ; fenêtre rendue en PNG.</summary>
        public static int Test(string input, string outDir)
        {
            var log = new List<string>();
            try
            {
                Directory.CreateDirectory(outDir);
                var m = MeshModel.Load(input);
                string nm = System.IO.Path.GetFileName(input);
                var w = new CutWindow(m, m.C, m.HasColors, nm, "Anycubic Kobra 3 Max V2", null)
                { WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000, ShowInTaskbar = false, ShowActivated = false };
                w.Show();
                log.Add(nm + " : " + m.TriangleCount + " triangles, " + w._w0.ToString("0.#") + " × " + w._h0.ToString("0.#") + " × " + w._t0.ToString("0.##") + " mm ; garder Z = " + w._keepZ.IsChecked);
                w.Grid2(2, 2);
                w._joints.IsChecked = true;
                string a = w.Make(outDir);
                log.Add("tenons : " + w.LastJoints.Made + " posés, " + w.LastJoints.Skipped + " coupe(s) trop fine(s)");
                log.Add("2×2 : " + w.LastPieces + " morceaux, oreilles forcées " + MeshCut.Forced + ", arêtes ouvertes " + w.LastOpenEdges + ", coupes ouvertes " + w.LastOpenLoops + " ; " + w._info.Text.Replace("\n", " "));
                w._width.Value = Math.Min(w._width.Maximum, w._w0 * 3);
                w.FitBed();
                log.Add("×3 pour le plateau : " + w._cutInfo.Text.Replace("\n", " "));
                w._cuts.Clear();
                w._cuts.Add(new[] { 0.1, 0.0, 0.8, 1.0 });
                w._cuts.Add(new[] { 0.0, 0.6, 1.0, 0.4 });
                w.RefreshCuts();
                w.UpdateLayout();
                var el = (FrameworkElement)w.Content;
                var rtb = new RenderTargetBitmap((int)el.ActualWidth, (int)el.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen()) { dc.DrawRectangle(w.Background, null, new Rect(0, 0, el.ActualWidth, el.ActualHeight)); dc.DrawRectangle(new VisualBrush(el), null, new Rect(0, 0, el.ActualWidth, el.ActualHeight)); }
                rtb.Render(dv);
                var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
                using (var fs = File.Create(System.IO.Path.Combine(outDir, System.IO.Path.GetFileNameWithoutExtension(input) + "-fenetre.png"))) enc.Save(fs);
                string b = w.Make(outDir);
                log.Add("coupes en biais ×3 : " + w.LastPieces + " morceaux, oreilles forcées " + MeshCut.Forced + ", arêtes ouvertes " + w.LastOpenEdges + ", coupes ouvertes " + w.LastOpenLoops + " ; " + w._info.Text.Replace("\n", " "));
                // ×3, coupé pour un plateau de 270 mm (Snapmaker U1)
                w._cuts.Clear();
                w._bed.Value = 270; w.FitBed();
                log.Add("×3 pour 270 mm : " + w._cutInfo.Text.Replace("\n", " "));
                w.Make(System.IO.Path.Combine(outDir, "plateau270"));
                log.Add("plateau 270 : " + w.LastPieces + " morceaux, arêtes ouvertes " + w.LastOpenEdges + " ; " + w._info.Text.Replace("\n", " "));
                w.Close();
                File.AppendAllLines(System.IO.Path.Combine(outDir, "couper.txt"), log, System.Text.Encoding.UTF8);
                return 0;
            }
            catch (Exception ex) { log.Add("ERREUR : " + ex); File.AppendAllLines(System.IO.Path.Combine(outDir, "couper.txt"), log, System.Text.Encoding.UTF8); return 1; }
        }
    }
}
