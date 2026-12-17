// Fenêtre « Gamme Full Spectrum » : on choisit des bobines (celles d'une imprimante, ou une liste libre de 1 à 16 bobines)
// et Mr Duss montre toutes les teintes qu'elles donnent en Full Spectrum, par familles, avec « ma sélection »,
// ce qui manque et la bobine à ajouter. machines.json n'est jamais modifié ici (copie des bobines).
//   MrDuss.exe --gamme "#C62828=rouge,#2E8B3A=vert,#1A1A1A=noir" sortie.png   (test : image + texte)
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
using Mesh3D;

namespace Viewer3D
{
    public sealed class FsRangeWindow : Window
    {
        static readonly Brush Sub = Frozen(new SolidColorBrush(Color.FromRgb(0x9A, 0xA3, 0xAE)));
        static readonly Brush Text = Frozen(new SolidColorBrush(Color.FromRgb(0xC9, 0xCE, 0xD6)));
        static readonly Brush Good = Frozen(new SolidColorBrush(Color.FromRgb(0x8F, 0xD1, 0x9E)));
        static readonly Brush Bg = Frozen(new SolidColorBrush(Color.FromRgb(0x25, 0x2A, 0x31)));
        static readonly Brush Link = Frozen(new SolidColorBrush(Color.FromRgb(0x7F, 0xB8, 0xFF)));
        const string FreeLabel = "Bobines libres (essai)";

        static Brush Frozen(SolidColorBrush b) { b.Freeze(); return b; }
        static Brush BrushOf(int rgb) { return Frozen(new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb))); }
        static bool Light(int rgb) { return 0.299 * ((rgb >> 16) & 255) + 0.587 * ((rgb >> 8) & 255) + 0.114 * (rgb & 255) > 150; }

        static readonly object[] Quick = {
            "blanc", 0xF5F5F5, "noir", 0x1A1A1A, "rouge", 0xC62828, "jaune", 0xF2C200, "bleu", 0x1F5FBF, "vert", 0x2E8B3A,
            "cyan", 0x00A0D6, "magenta", 0xD81B8C, "orange", 0xF57C00, "gris", 0x8C8C8C, "beige", 0xE8D2B0, "marron", 0x7B4A2D };
        static readonly string[][] Presets = {
            new[] { "Rouge · vert · noir", "#C62828=PLA rouge,#2E8B3A=PLA vert,#1A1A1A=PLA noir" },
            new[] { "Rouge · vert · blanc · bleu", "#C62828=PLA rouge,#2E8B3A=PLA vert,#F5F5F5=PLA blanc,#1F5FBF=PLA bleu" },
            FullSpectrum.Kits[0], FullSpectrum.Kits[1],
            new[] { "Personnages (blanc, noir, jaune, rouge)", "#F5F5F5=PLA blanc,#1A1A1A=PLA noir,#F2C200=PLA jaune,#C62828=PLA rouge" } };

        readonly List<Machine> _machines;
        readonly ComboBox _src = new ComboBox { MinWidth = 240 };
        readonly WrapPanel _chips = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
        readonly StackPanel _top = new StackPanel { Margin = new Thickness(16, 12, 16, 6) };
        readonly StackPanel _body = new StackPanel { Margin = new Thickness(16, 0, 16, 8) };
        readonly TextBlock _info = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
        readonly TextBlock _pick = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Text, Margin = new Thickness(0, 0, 0, 6) };
        readonly Button _apply = new Button { Content = "★ Proposer ces couleurs pour ce modèle (et les mettre à droite)" };
        readonly Func<Machine, string> _whyNot;     // null = on peut appliquer au modèle ; sinon la raison
        readonly Action<FsReport> _applyAction;
        readonly Action<FsTint, Machine> _pickAction;
        readonly Action<Machine, Action<string>> _paletteAction;   // palette complète → projet Snapmaker Orca
        readonly Button _palette = new Button { Content = "Palette dans Snapmaker Orca" };
        Machine _sim;
        FsReport _rep;
        bool _filling;

        /// <summary>Texte et bulle du bouton « palette » (objet peint + palette, ou nuancier seul).</summary>
        public void SetPaletteButton(string label, string tip) { _palette.Content = FilIcons.Label("send", label); _palette.ToolTip = SendTip + "\n\n" + tip; }

        const string SendTip = "Envoyer toutes les couleurs au slicer.";

        public FsRangeWindow(List<Machine> machines, Machine current, Func<Machine, string> whyNot, Action<FsReport> apply, Action<FsTint, Machine> pick,
                             Action<Machine, Action<string>> palette = null)
        {
            _machines = machines ?? new List<Machine>();
            _whyNot = whyNot; _applyAction = apply; _pickAction = pick; _paletteAction = palette;
            Title = "Gamme Full Spectrum — toutes les teintes de tes bobines";
            Width = 900; Height = 800; Background = Bg;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Resources.Add(typeof(Button), ViewerWindow.ButtonStyle());

            var dock = new DockPanel();
            BuildTop();
            DockPanel.SetDock(_top, Dock.Top); dock.Children.Add(_top);
            var bottom = new StackPanel { Margin = new Thickness(16, 6, 16, 12) };
            bottom.Children.Add(_pick);
            var btns = new WrapPanel();
            _apply.Click += delegate { if (_rep != null && _applyAction != null) _applyAction(_rep); };
            var copy = new Button { Content = "Copier la gamme (texte)", ToolTip = "Copie la liste des teintes et de leurs recettes dans le presse-papiers" };
            copy.Click += delegate { if (_rep != null) { try { Clipboard.SetText(FsRange.Text(_rep)); _pick.Text = "Gamme copiée dans le presse-papiers."; } catch { } } };
            var close = new Button { Content = "Fermer" };
            close.Click += delegate { Close(); };
            // le bouton qui envoie les couleurs : en vert, bien visible
            _palette.Background = new SolidColorBrush(Color.FromRgb(0x2E, 0x9E, 0x4F)); _palette.Foreground = Brushes.White;
            _palette.FontWeight = FontWeights.Bold; _palette.Padding = new Thickness(12, 7, 12, 7);
            _palette.BorderBrush = new SolidColorBrush(Color.FromRgb(0x7F, 0xE0, 0x9A)); _palette.BorderThickness = new Thickness(2);
            _palette.Content = FilIcons.Label("send", "Palette dans Snapmaker Orca");
            _palette.ToolTip = SendTip + "\n\nCrée un projet Snapmaker Orca avec toute la palette de ces bobines (une pastille par teinte, chacune avec son filament mélangé) et l'ouvre.\n" +
                               "Tous les mélanges sont alors dans la liste des filaments du slicer, prêts à peindre.";
            _palette.Click += delegate { if (_paletteAction != null) _paletteAction(Copy(_sim), msg => _pick.Text = msg); };
            _palette.Visibility = _paletteAction != null ? Visibility.Visible : Visibility.Collapsed;
            btns.Children.Add(_palette); btns.Children.Add(_apply); btns.Children.Add(copy); btns.Children.Add(close);
            bottom.Children.Add(btns);
            DockPanel.SetDock(bottom, Dock.Bottom); dock.Children.Add(bottom);
            dock.Children.Add(new ScrollViewer { Content = _body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Content = dock;

            _filling = true;
            foreach (var m in _machines) _src.Items.Add(m.Name);
            _src.Items.Add(FreeLabel);
            _filling = false;
            _src.SelectionChanged += delegate { if (!_filling) LoadSource(); };
            _sim = Copy(current ?? _machines.FirstOrDefault() ?? Parse(Presets[0][1], FreeLabel));
            _filling = true;
            _src.SelectedItem = current != null ? current.Name : _machines.Count > 0 ? _machines[0].Name : FreeLabel;
            _filling = false;
            Recompute();
        }

        static Machine Copy(Machine m)
        {
            var c = new Machine { Name = m.Name };
            foreach (var s in m.Spools) c.Spools.Add(s.Copy());
            return c;
        }

        public static Machine Parse(string list, string name)
        {
            var m = new Machine { Name = name };
            foreach (var part in list.Split(','))
            {
                var kv = part.Split(new[] { '=' }, 2); int rgb;
                if (MachineStore.TryHex(kv[0], out rgb)) m.Spools.Add(new Spool(rgb, kv.Length > 1 ? kv[1].Trim() : MachineStore.AutoName(rgb)));
            }
            return m;
        }

        void LoadSource()
        {
            string sel = _src.SelectedItem as string;
            var m = _machines.FirstOrDefault(x => x.Name == sel);
            if (m != null) _sim = Copy(m);
            else { _sim = Copy(_sim); _sim.Name = FreeLabel; }
            Recompute();
        }

        void SetFree()
        {
            if (_sim.Name != FreeLabel) { _sim.Name = FreeLabel; _filling = true; _src.SelectedItem = FreeLabel; _filling = false; }
        }

        Label Lbl(string t) { return new Label { Content = t, Foreground = Text, Padding = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center }; }

        void BuildTop()
        {
            _top.Children.Clear();
            var row = new WrapPanel();
            row.Children.Add(Lbl("Bobines de :"));
            row.Children.Add(_src);
            _top.Children.Add(row);
            _top.Children.Add(_chips);

            var add = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            add.Children.Add(new TextBlock { Text = "Ajouter :", Foreground = Sub, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            for (int i = 0; i + 1 < Quick.Length; i += 2)
            {
                string w = (string)Quick[i]; int rgb = (int)Quick[i + 1];
                var dot = new Border
                {
                    Width = 20, Height = 20, CornerRadius = new CornerRadius(10), Background = BrushOf(rgb), BorderBrush = Sub, BorderThickness = new Thickness(1),
                    Margin = new Thickness(0, 0, 4, 0), Cursor = Cursors.Hand, ToolTip = "Ajouter une bobine " + w
                };
                dot.MouseLeftButtonUp += delegate { AddSpool(rgb, "PLA " + w); };
                add.Children.Add(dot);
            }
            var other = new Button { Content = "Autre couleur…", Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(6, 0, 0, 0) };
            other.Click += delegate
            {
                using (var dlg = new System.Windows.Forms.ColorDialog { FullOpen = true })
                {
                    if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                    int rgb = (dlg.Color.R << 16) | (dlg.Color.G << 8) | dlg.Color.B;
                    AddSpool(rgb, MachineStore.AutoName(rgb));
                }
            };
            add.Children.Add(other);
            _top.Children.Add(add);

            var pre = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            pre.Children.Add(new TextBlock { Text = "Essayer :", Foreground = Sub, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            foreach (var p in Presets)
            {
                var pp = p;
                var b = new Button { Content = pp[0], Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(0, 0, 6, 4) };
                b.Click += delegate { _sim = Parse(pp[1], FreeLabel); SetFree(); Recompute(); };
                pre.Children.Add(b);
            }
            _top.Children.Add(pre);
            _top.Children.Add(_info);
        }

        void AddSpool(int rgb, string name)
        {
            if (_sim.Spools.Count >= 16) { _pick.Text = "16 bobines au maximum."; return; }
            _sim = Copy(_sim); _sim.Spools.Add(new Spool(rgb, name));
            SetFree(); Recompute();
        }

        void RefreshChips()
        {
            _chips.Children.Clear();
            for (int i = 0; i < _sim.Spools.Count; i++)
            {
                var sp = _sim.Spools[i]; int idx = i;
                var chip = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 10, 4) };
                var g = new Grid { Width = 26, Height = 26, Cursor = Cursors.Hand,
                    ToolTip = "Bobine " + (i + 1) + " : " + sp.Name + " " + ColorExport.Hex(sp.Rgb) + (sp.Off ? "\nRetirée de l'essai — clic pour la remettre" : "\nClic : la retirer de l'essai") };
                g.Children.Add(new Border { CornerRadius = new CornerRadius(13), Background = BrushOf(sp.Rgb), BorderBrush = Sub, BorderThickness = new Thickness(1), Opacity = sp.Off ? 0.3 : 1 });
                g.Children.Add(new TextBlock { Text = (i + 1).ToString(CultureInfo.InvariantCulture), FontSize = 11, FontWeight = FontWeights.Bold,
                    Foreground = !sp.Off && Light(sp.Rgb) ? Brushes.Black : Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                g.MouseLeftButtonUp += delegate
                {
                    var c = Copy(_sim);
                    if (!c.Spools[idx].Off && c.Usable <= 1) return;
                    c.Spools[idx].Off = !c.Spools[idx].Off; _sim = c; SetFree(); Recompute();
                };
                chip.Children.Add(g);
                chip.Children.Add(new TextBlock { Text = sp.Name, Foreground = sp.Off ? Sub : Text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 2, 0),
                    TextDecorations = sp.Off ? TextDecorations.Strikethrough : null });
                var x = new TextBlock { Text = "×", Foreground = Sub, FontSize = 14, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, ToolTip = "Enlever cette bobine de l'essai" };
                x.MouseLeftButtonUp += delegate
                {
                    if (_sim.Spools.Count <= 1) return;
                    var c = Copy(_sim); c.Spools.RemoveAt(idx); _sim = c; SetFree(); Recompute();
                };
                chip.Children.Add(x);
                _chips.Children.Add(chip);
            }
        }

        void Recompute()
        {
            Mouse.OverrideCursor = Cursors.Wait;
            try { _rep = FsRange.Analyze(_sim, true); }
            finally { Mouse.OverrideCursor = null; }
            RefreshChips();
            _info.Inlines.Clear();
            _info.Inlines.Add(new System.Windows.Documents.Run(_sim.Usable + " bobine" + (_sim.Usable > 1 ? "s" : "") + " → ") { Foreground = Text });
            _info.Inlines.Add(new System.Windows.Documents.Run("≈ " + _rep.Distinct + " teintes bien distinctes") { Foreground = Good, FontWeight = FontWeights.SemiBold });
            _info.Inlines.Add(new System.Windows.Documents.Run(" (" + _rep.Pure + " pures, " + _rep.Mixes2 + " mélanges de 2 bobines, " + _rep.Mixes3 + " de 3). " +
                "Comme Snapmaker Orca (mode Ratio) : 2 ou 3 bobines par teinte, 15 % minimum chacune, couches alternées de 0,08 à 0,1 mm. " +
                "Couleurs estimées : imprime le nuancier pour voir les vraies.") { Foreground = Sub });
            string why = _whyNot != null ? _whyNot(_sim) : "Pas de modèle ouvert.";
            _apply.IsEnabled = why == null;
            _apply.ToolTip = why ?? "Met toutes les teintes de cette gamme dans le panneau de droite de Mr Duss (et dans le pinceau) : un clic sur une teinte, et tu peins avec ce mélange Full Spectrum.\nPropose aussi des mises en couleur avec ces teintes : mêmes zones que la proposition affichée (ma sélection, camaïeux, duos).";
            FillBody(_body, _rep, t => OnPick(t));
            if (why != null) _pick.Text = "Pour appliquer au modèle : " + why;
            else if (_pick.Text.StartsWith("Pour appliquer")) _pick.Text = "";
        }

        void OnPick(FsTint t)
        {
            var m = _rep.Machine;
            _pick.Text = t.Name + " " + ColorExport.Hex(t.Rgb) + " = " + FsRange.Short(t.Mix, m) + "\n" +
                (t.Mix.Idx.Length == 1 ? "Bobine pure : rien à mélanger."
                    : "Dans Snapmaker Orca : Gestion des filaments › Mélange de couleurs › + › mode Ratio, choisis ces bobines et règle ces pourcentages " +
                      "(ou mode Match avec le code " + ColorExport.Hex(t.Rgb) + ").");
            if (_pickAction != null) _pickAction(t, m);
        }

        /// <summary>Contenu : ma sélection, familles, ce qui manque, bobine à ajouter.</summary>
        static void FillBody(StackPanel p, FsReport r, Action<FsTint> click)
        {
            p.Children.Clear();
            Action<string, string> head = (t, sub) =>
            {
                var tb = new TextBlock { Margin = new Thickness(0, 12, 0, 4), TextWrapping = TextWrapping.Wrap };
                tb.Inlines.Add(new System.Windows.Documents.Run(t) { Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 14 });
                if (!string.IsNullOrEmpty(sub)) tb.Inlines.Add(new System.Windows.Documents.Run("   " + sub) { Foreground = Sub, FontSize = 11 });
                p.Children.Add(tb);
            };
            Func<IEnumerable<FsTint>, WrapPanel> wrap = list =>
            {
                var wp = new WrapPanel();
                foreach (var t in list) wp.Children.Add(Swatch(t, r.Machine, click));
                return wp;
            };
            if (r.Palette.Count > 1)
            {
                head("Palette du slicer (" + r.Palette.Count + " teintes)",
                     "comme le nuancier officiel de Snapmaker : chaque paire à 20/33/50/67/80 %, trios à parts égales" +
                     (r.Kit ? " — kit officiel : couleurs recalées sur ses pastilles imprimées" : "") + " — envoyée telle quelle à Snapmaker Orca");
                p.Children.Add(wrap(r.Palette));
            }
            head("Ma sélection", "les teintes les plus différentes que tes bobines donnent ensemble — clic : recette");
            p.Children.Add(wrap(r.Selection));
            foreach (var f in r.Families)
            {
                if (f.Picks.Count == 0) continue;
                head(f.Title, "≈ " + f.Distinct + " teinte" + (f.Distinct > 1 ? "s" : ""));
                p.Children.Add(wrap(f.Picks));
            }
            if (r.Missing.Count > 0 || r.Notes.Count > 0)
            {
                head("Impossible avec ces bobines", null);
                foreach (var s in r.Missing) p.Children.Add(new TextBlock { Text = "• " + char.ToUpper(s[0]) + s.Substring(1), Foreground = Brushes.Orange, TextWrapping = TextWrapping.Wrap });
                foreach (var s in r.Notes) p.Children.Add(new TextBlock { Text = "• " + s, Foreground = Brushes.Orange, TextWrapping = TextWrapping.Wrap });
            }
            if (r.Advice.Count > 0)
            {
                head("Pour élargir la gamme", null);
                foreach (var s in r.Advice) p.Children.Add(new TextBlock { Text = "• " + s, Foreground = Good, TextWrapping = TextWrapping.Wrap });
            }
        }

        static FrameworkElement Swatch(FsTint t, Machine m, Action<FsTint> click)
        {
            var sp = new StackPanel { Width = 78, Margin = new Thickness(0, 0, 6, 8), Cursor = Cursors.Hand };
            var box = new Grid { Width = 52, Height = 40 };
            box.Children.Add(new Border { CornerRadius = new CornerRadius(6), Background = BrushOf(t.Rgb), BorderBrush = Frozen(new SolidColorBrush(Color.FromRgb(0x4A, 0x52, 0x5C))), BorderThickness = new Thickness(1) });
            // pastilles des bobines utilisées
            var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 3, 3) };
            foreach (int i in t.Mix.Idx)
                dots.Children.Add(new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = BrushOf(m.Spools[i].Rgb), BorderBrush = Light(t.Rgb) ? Brushes.Black : Brushes.White, BorderThickness = new Thickness(0.7), Margin = new Thickness(1, 0, 0, 0) });
            box.Children.Add(dots);
            sp.Children.Add(box);
            sp.Children.Add(new TextBlock { Text = t.Name, Foreground = Text, FontSize = 10.5, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) });
            sp.Children.Add(new TextBlock { Text = t.Mix.Idx.Length == 1 ? "pure" : string.Join("/", t.Mix.Pct.Select(x => x.ToString(CultureInfo.InvariantCulture))), Foreground = Sub, FontSize = 9.5, HorizontalAlignment = HorizontalAlignment.Center });
            sp.ToolTip = t.Name + " " + ColorExport.Hex(t.Rgb) + "\n" + FsRange.Short(t.Mix, m);
            sp.MouseLeftButtonUp += delegate { click(t); };
            return sp;
        }

        // ------------------------------------------------------------------ test sans fenêtre
        /// <summary>--gamme "&lt;bobines&gt;" sortie.png : image de la gamme et compte rendu texte (même dossier, .txt).</summary>
        public static int Capture(string spools, string png, string[] args)
        {
            try
            {
                int mi = Array.IndexOf(args, "--machine");
                var m = Parse(spools, mi >= 0 && mi + 1 < args.Length ? args[mi + 1] : "Bobines de test");
                if (m.Spools.Count == 0) throw new ArgumentException("aucune bobine lue dans « " + spools + " »");
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var rep = FsRange.Analyze(m, true);
                double secs = sw.Elapsed.TotalSeconds;
                File.WriteAllText(Path.ChangeExtension(png, ".txt"), FsRange.Text(rep) + "\r\n(calcul : " + secs.ToString("0.00", CultureInfo.InvariantCulture) + " s)\r\n", System.Text.Encoding.UTF8);

                var root = new StackPanel { Background = Bg, Width = 880 };
                var title = new TextBlock { Margin = new Thickness(16, 12, 16, 0), TextWrapping = TextWrapping.Wrap };
                title.Inlines.Add(new System.Windows.Documents.Run("Gamme Full Spectrum — ") { Foreground = Brushes.White, FontSize = 15, FontWeight = FontWeights.SemiBold });
                title.Inlines.Add(new System.Windows.Documents.Run(string.Join(" · ", m.Spools.Select(s => s.Name))) { Foreground = Text, FontSize = 14 });
                root.Children.Add(title);
                var chips = new WrapPanel { Margin = new Thickness(16, 6, 16, 0) };
                for (int i = 0; i < m.Spools.Count; i++)
                    chips.Children.Add(new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Background = BrushOf(m.Spools[i].Rgb), BorderBrush = Sub, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 6, 0),
                        Child = new TextBlock { Text = (i + 1).ToString(CultureInfo.InvariantCulture), FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Light(m.Spools[i].Rgb) ? Brushes.Black : Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } });
                root.Children.Add(chips);
                var info = new TextBlock { Margin = new Thickness(16, 6, 16, 0), TextWrapping = TextWrapping.Wrap, Foreground = Good, FontWeight = FontWeights.SemiBold,
                    Text = m.Spools.Count + " bobines → ≈ " + rep.Distinct + " teintes bien distinctes (" + rep.Pure + " pures, " + rep.Mixes2 + " mélanges de 2, " + rep.Mixes3 + " de 3)" };
                root.Children.Add(info);
                var body = new StackPanel { Margin = new Thickness(16, 0, 16, 12) };
                FillBody(body, rep, t => { });
                root.Children.Add(body);
                root.Measure(new Size(880, double.PositiveInfinity));
                root.Arrange(new Rect(root.DesiredSize));
                root.UpdateLayout();
                var rtb = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth), (int)Math.Ceiling(root.ActualHeight), 96, 96, PixelFormats.Pbgra32);
                rtb.Render(root);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                using (var fs = File.Create(png)) enc.Save(fs);
                return 0;
            }
            catch (Exception ex)
            {
                File.WriteAllText(Path.ChangeExtension(png, ".txt"), "ERREUR : " + ex, System.Text.Encoding.UTF8);
                return 1;
            }
        }
    }
}
