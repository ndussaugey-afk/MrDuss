// Fenêtre « Machines et bobines » : pour chaque imprimante, nombre de bobines et couleur / nom de chaque filament.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Mesh3D;

namespace Viewer3D
{
    public sealed class SpoolDialog : Window
    {
        static readonly Brush Fore = new SolidColorBrush(Color.FromRgb(0xE6, 0xE9, 0xED));
        static readonly Brush Sub = new SolidColorBrush(Color.FromRgb(0x9A, 0xA3, 0xAE));

        // couleurs proposées quand on ajoute des bobines
        static readonly Spool[] Extra = {
            new Spool(0xF5F5F5, "PLA blanc"), new Spool(0x1E1E1E, "PLA noir"), new Spool(0xC62828, "PLA rouge"), new Spool(0x1565C0, "PLA bleu"),
            new Spool(0xF9D71C, "PLA jaune"), new Spool(0x2E7D32, "PLA vert"), new Spool(0xEF6C00, "PLA orange"), new Spool(0x6A1B9A, "PLA violet"),
            new Spool(0x8D8D8D, "PLA gris"), new Spool(0x6B4226, "PLA marron"), new Spool(0xF48FB1, "PLA rose"), new Spool(0x00ACC1, "PLA cyan"),
            new Spool(0xE8D2B0, "PLA beige"), new Spool(0xC9A227, "PLA or"), new Spool(0xB0B7BF, "PLA argent"), new Spool(0xF1C9A5, "PLA chair") };

        readonly List<Machine> _work;
        readonly ComboBox _machineBox = new ComboBox(), _countBox = new ComboBox();
        readonly TextBox _nameBox = new TextBox(), _addrBox = new TextBox();
        readonly StackPanel _rows = new StackPanel(), _syncPanel = new StackPanel();
        readonly Border _syncBox = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 0, 8),
                                                Background = new SolidColorBrush(Color.FromRgb(0x24, 0x33, 0x2A)) };
        bool _loading;
        int _syncGen;

        public bool Saved { get; private set; }
        public List<Machine> Result { get { return _work; } }
        public string SelectedName { get; private set; }

        static readonly string[] Types = { "PLA", "PLA Matte", "PLA Silk", "PLA Basic", "PLA+", "PLA-CF", "PETG", "PETG HF", "PETG-CF", "ABS", "ASA", "TPU", "PA", "PA-CF", "PC", "PVA" };

        readonly SpoolSource _fileSource;

        /// <summary>Ouvre l'éditeur ; renvoie vrai si l'utilisateur a enregistré (les machines sont alors modifiées et enregistrées).</summary>
        public static bool Edit(Window owner, List<Machine> machines, ref string selected, SpoolSource fileSource = null)
        {
            var d = new SpoolDialog(machines, selected, fileSource);
            if (owner != null && owner.IsVisible) { d.Owner = owner; d.WindowStartupLocation = WindowStartupLocation.CenterOwner; }
            d.ShowDialog();
            if (!d.Saved) return false;
            // bobines changées et enregistrées ici : c'est l'état du moment (une synchro du slicer plus ancienne ne le remplace plus)
            foreach (var nm in d.Result)
            {
                var old = machines.FirstOrDefault(x => x.Name == nm.Name);
                if (old == null || old.Spools.Count != nm.Spools.Count ||
                    old.Spools.Where((s, i) => (s.Rgb & 0xFFFFFF) != (nm.Spools[i].Rgb & 0xFFFFFF) || s.Off != nm.Spools[i].Off).Any())
                    nm.SetAt = DateTime.Now;
            }
            machines.Clear(); machines.AddRange(d.Result);
            selected = d.SelectedName;
            MachineStore.Save(machines, selected);
            return true;
        }

        SpoolDialog(List<Machine> machines, string selected, SpoolSource fileSource)
        {
            _fileSource = fileSource;
            _work = machines.Select(m => m.CopyAll()).ToList();
            Title = "Machines et bobines – Mr Duss";
            Width = 720; Height = 560; ResizeMode = ResizeMode.CanResize; MinWidth = 600; MinHeight = 420;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x22, 0x27));

            var root = new DockPanel { Margin = new Thickness(16) };
            var top = new StackPanel();
            top.Children.Add(Text("Indique pour chaque imprimante les bobines chargées, dans l'ordre des emplacements (bobine 1 = filament 1 dans le slicer). " +
                                  "Les propositions de couleurs utiliseront uniquement ces filaments.", Fore));

            var r1 = new DockPanel { Margin = new Thickness(0, 4, 0, 6) };
            r1.Children.Add(Label("Machine :"));
            var addBtn = new Button { Content = "Ajouter", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(6, 0, 0, 0) };
            var delBtn = new Button { Content = "Supprimer", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(6, 0, 0, 0) };
            DockPanel.SetDock(delBtn, Dock.Right); DockPanel.SetDock(addBtn, Dock.Right);
            r1.Children.Add(delBtn); r1.Children.Add(addBtn);
            r1.Children.Add(_machineBox);
            top.Children.Add(r1);

            var r2 = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            r2.Children.Add(Label("Nom :"));
            r2.Children.Add(_nameBox);
            top.Children.Add(r2);

            var r3 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            r3.Children.Add(Label("Nombre de bobines :"));
            for (int i = 1; i <= 16; i++) _countBox.Items.Add(i);
            _countBox.Width = 60;
            r3.Children.Add(_countBox);
            r3.Children.Add(new TextBlock { Text = "  (ex. ACE Pro / CFS : 4 par module ; U1 : 4 têtes)", Foreground = Sub, VerticalAlignment = VerticalAlignment.Center });
            top.Children.Add(r3);
            var r4 = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            r4.Children.Add(Label("Adresse IP :"));
            _addrBox.Width = 150; _addrBox.VerticalContentAlignment = VerticalAlignment.Center;
            _addrBox.ToolTip = "Snapmaker U1 : adresse IP de l'imprimante (réglages réseau de l'écran de l'U1), pour lire directement les bobines chargées dans chaque tête.\n" +
                               "Vide : synchro d'après les filaments réglés pour cette imprimante dans Snapmaker Orca.";
            _addrBox.TextChanged += delegate { var m = Current; if (m != null && !_loading) m.Address = _addrBox.Text.Trim(); };
            r4.Children.Add(_addrBox);
            var syncBtn = new Button { Content = "Synchroniser", Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(8, 0, 0, 0),
                ToolTip = "Relit les bobines en place : sur l'imprimante (adresse IP d'une U1), sinon dans le slicer de sa marque" };
            syncBtn.Click += delegate { DoSync(true); };
            var findBtn = new Button { Content = "Chercher…", Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(6, 0, 0, 0),
                ToolTip = "Cherche les Snapmaker U1 allumées sur le réseau local et montre les bobines chargées dans chacune, pour choisir la bonne adresse" };
            findBtn.Click += delegate { FindPrinters(findBtn); };
            r4.Children.Add(syncBtn);
            r4.Children.Add(findBtn);
            var other = new TextBlock { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var otherLink = new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run("Autre source…")) { Foreground = new SolidColorBrush(Color.FromRgb(0x7F, 0xB8, 0xFF)),
                ToolTip = "Reprendre les filaments d'un autre réglage du slicer ou du fichier 3MF ouvert" };
            otherLink.Click += delegate { ShowImportMenu(other); };
            other.Inlines.Add(otherLink);
            r4.Children.Add(other);
            top.Children.Add(r4);
            _syncBox.Child = _syncPanel;
            top.Children.Add(_syncBox);
            top.Children.Add(Text("Clic sur une pastille : choisir la couleur · ou tape le code hex (#RRGGBB) indiqué par le fabricant du filament.", Sub));
            DockPanel.SetDock(top, Dock.Top);
            root.Children.Add(top);

            var bottom = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            var ok = new Button { Content = "Enregistrer", IsDefault = true, Padding = new Thickness(14, 5, 14, 5) };
            var cancel = new Button { Content = "Annuler", IsCancel = true, Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(8, 0, 0, 0) };
            bottom.Children.Add(ok); bottom.Children.Add(cancel);
            DockPanel.SetDock(bottom, Dock.Bottom);
            root.Children.Add(bottom);

            root.Children.Add(new ScrollViewer { Content = _rows, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Content = root;

            foreach (var m in _work) _machineBox.Items.Add(m);
            var sel = _work.FirstOrDefault(m => m.Name == selected) ?? _work.FirstOrDefault();
            _machineBox.SelectionChanged += delegate { ShowMachine(); };
            _nameBox.TextChanged += delegate
            {
                var m = Current; if (m == null || _loading) return;
                m.Name = _nameBox.Text.Trim(); _machineBox.Items.Refresh();
            };
            _countBox.SelectionChanged += delegate { if (!_loading) SetCount((int)_countBox.SelectedItem); };
            addBtn.Click += delegate
            {
                var m = new Machine { Name = "Nouvelle imprimante " + (_work.Count + 1), Spools = MachineStore.DefaultSpools() };
                _work.Add(m); _machineBox.Items.Add(m); _machineBox.SelectedItem = m;
                _nameBox.Focus(); _nameBox.SelectAll();
            };
            delBtn.Click += delegate
            {
                var m = Current; if (m == null || _work.Count <= 1) return;
                if (MessageBox.Show(this, "Supprimer « " + m.Name + " » de la liste ?", "Machines et bobines", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                _work.Remove(m); _machineBox.Items.Remove(m); _machineBox.SelectedIndex = 0;
            };
            ok.Click += delegate
            {
                foreach (var m in _work) if (string.IsNullOrWhiteSpace(m.Name)) m.Name = "Imprimante";
                var names = _work.Select(m => m.Name).ToList();
                if (names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Count)
                { MessageBox.Show(this, "Deux imprimantes ont le même nom : renomme l'une d'elles.", "Machines et bobines"); return; }
                Saved = true; SelectedName = Current != null ? Current.Name : null; Close();
            };
            _machineBox.SelectedItem = sel;
        }

        Machine Current { get { return _machineBox.SelectedItem as Machine; } }

        static TextBlock Text(string s, Brush b) { return new TextBlock { Text = s, Foreground = b, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) }; }
        static TextBlock Label(string s) { return new TextBlock { Text = s, Foreground = Fore, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), MinWidth = 70 }; }

        void ShowMachine()
        {
            var m = Current; if (m == null) return;
            _loading = true;
            _nameBox.Text = m.Name;
            _addrBox.Text = m.Address ?? "";
            _countBox.SelectedItem = Math.Min(16, Math.Max(1, m.Spools.Count));
            _loading = false;
            BuildRows();
            DoSync(false);
        }

        static bool SameColors(List<Spool> a, List<Spool> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if ((a[i].Rgb & 0xFFFFFF) != (b[i].Rgb & 0xFFFFFF)) return false;
            return true;
        }

        static WrapPanel Chips(List<Spool> l)
        {
            var w = new WrapPanel { Margin = new Thickness(0, 4, 0, 2) };
            for (int i = 0; i < l.Count; i++)
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 10, 2) };
                sp.Children.Add(new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(8), Background = BrushOf(l[i].Rgb), BorderBrush = Sub, BorderThickness = new Thickness(1) });
                sp.Children.Add(new TextBlock { Text = " " + (i + 1) + " " + l[i].Name, Foreground = Fore, VerticalAlignment = VerticalAlignment.Center });
                w.Children.Add(sp);
            }
            return w;
        }

        /// <summary>
        /// Synchro de l'imprimante affichée. Une synchro nouvelle (jamais proposée) est mise en place tout de suite dans la liste,
        /// modifiable ; rien n'est enregistré avant « Enregistrer ». Une synchro déjà proposée et écartée reste seulement proposée.
        /// </summary>
        void DoSync(bool manual)
        {
            var m = Current; if (m == null) return;
            int gen = ++_syncGen;
            _syncPanel.Children.Clear();
            _syncPanel.Children.Add(new TextBlock { Text = "Synchro des bobines en place…", Foreground = Sub });
            var allCopy = _work.Select(x => x.CopyAll()).ToList();
            var probe = allCopy[_work.IndexOf(m)];
            System.Threading.Tasks.Task.Run(() =>
            {
                string why;
                var src = SpoolImport.Sync(probe, allCopy, out why);
                return Tuple.Create(src, why);
            }).ContinueWith(t =>
            {
                if (gen != _syncGen || Current != m) return;
                _syncPanel.Children.Clear();
                var src = t.IsFaulted ? null : t.Result.Item1;
                string why = t.IsFaulted ? (t.Exception.InnerException ?? t.Exception).Message : t.Result.Item2;
                Action<string, Brush> line = (s, b) => _syncPanel.Children.Add(new TextBlock { Text = s, Foreground = b, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 2) });
                var good = new SolidColorBrush(Color.FromRgb(0x9B, 0xE0, 0xA8));
                if (src == null)
                {
                    line("Pas de synchro pour « " + m.Name + " » : " + why + ".", Brushes.Orange);
                    line("Règle les bobines en place ci-dessous (clic sur une pastille). Pour une synchro automatique : adresse IP d'une U1, " +
                         "ou synchronise les filaments avec l'imprimante dans le slicer de sa marque.", Sub);
                    return;
                }
                string from = SpoolImport.Describe(src);
                if (SameColors(src.Spools, m.Spools))
                {
                    m.SyncKey = src.Key;
                    SetAddress(m, src);
                    line("✓ Bobines en place à jour : " + from + ".", good);
                    if (src.Note.Length > 0) line(src.Note, Sub);
                    return;
                }
                // bobines du moment : lues sur l'imprimante, ou synchro du slicer plus récente que les bobines enregistrées
                if (manual || (src.Key != m.SyncKey && (src.Sure || src.When > m.SetAt)))
                {
                    var before = m.Spools.Select(x => x.Copy()).ToList();
                    Apply(m, src);
                    line("Bobines en place proposées, " + from + " :", good);
                    _syncPanel.Children.Add(Chips(m.Spools));
                    if (src.Note.Length > 0) line(src.Note, Brushes.Orange);
                    line("Vérifie et corrige si c'est faux (clic sur une pastille, type, hors service), puis « Enregistrer ».", Sub);
                    var undo = new Button { Content = "Revenir aux bobines d'avant", Padding = new Thickness(8, 1, 8, 1), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 0) };
                    undo.Click += delegate
                    {
                        m.Spools = before; ShowMachineRows();
                        _syncPanel.Children.Clear();
                        line("Bobines d'avant gardées. La synchro (" + from + ") ne sera plus proposée d'office tant qu'elle ne change pas.", Sub);
                    };
                    _syncPanel.Children.Add(undo);
                    return;
                }
                line(src.Key == m.SyncKey ? "La synchro indique d'autres bobines (" + from + "), déjà écartées :"
                                          : "Le slicer indique d'autres bobines (" + from + "), mais tes bobines enregistrées sont plus récentes (" +
                                            m.SetAt.ToString("dd/MM 'à' HH:mm", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")) + ") :", Sub);
                _syncPanel.Children.Add(Chips(src.Spools));
                if (src.Note.Length > 0) line(src.Note, Brushes.Orange);
                var use = new Button { Content = "Mettre ces bobines en place", Padding = new Thickness(8, 1, 8, 1), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 0) };
                use.Click += delegate { DoSync(true); };
                _syncPanel.Children.Add(use);
            }, System.Threading.Tasks.TaskScheduler.FromCurrentSynchronizationContext());
        }

        /// <summary>Recherche des U1 sur le réseau local : menu « adresse — bobines », clic = adresse retenue + synchro.</summary>
        void FindPrinters(Button anchor)
        {
            var m = Current; if (m == null) return;
            if (!SpoolImport.ReadsOverNetwork(m))
            {
                // la recherche ne trouve que des U1 : leur adresse donnerait à cette imprimante les bobines d'une U1
                var info = new ContextMenu { PlacementTarget = anchor, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
                info.Items.Add(new MenuItem { Header = "Lecture par le réseau : Snapmaker U1 seulement. Pour « " + m.Name + " », synchronise les filaments dans le slicer de sa marque : Mr Duss les y reprend.", IsEnabled = false });
                info.IsOpen = true;
                return;
            }
            anchor.IsEnabled = false; anchor.Content = "Recherche…";
            System.Threading.Tasks.Task.Run(() => SpoolImport.FindU1()).ContinueWith(t =>
            {
                anchor.IsEnabled = true; anchor.Content = "Chercher…";
                var list = t.IsFaulted ? new List<SpoolSource>() : t.Result;
                var menu = new ContextMenu { PlacementTarget = anchor, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
                if (list.Count == 0)
                    menu.Items.Add(new MenuItem { Header = "Aucune Snapmaker U1 trouvée sur le réseau (allumée ? même réseau que ce PC ?)", IsEnabled = false });
                foreach (var s0 in list)
                {
                    var s = s0;
                    var used = _work.FirstOrDefault(x => x != m && string.Equals((x.Address ?? "").Trim(), s.Printer, StringComparison.OrdinalIgnoreCase));
                    var item = new MenuItem { Header = s.Printer + " — " + string.Join(", ", s.Spools.Select(x => x.Name)) + (used != null ? "   (déjà : " + used.Name + ")" : "") };
                    var sw = new StackPanel { Orientation = Orientation.Horizontal };
                    foreach (var sp in s.Spools.Take(16)) sw.Children.Add(new Border { Width = 12, Height = 12, Margin = new Thickness(0, 0, 2, 0), Background = BrushOf(sp.Rgb), BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1) });
                    item.Icon = sw;
                    item.Click += delegate
                    {
                        if (Current != m) return;
                        m.Address = s.Printer; _loading = true; _addrBox.Text = s.Printer; _loading = false;
                        DoSync(true);
                    };
                    menu.Items.Add(item);
                }
                menu.IsOpen = true;
            }, System.Threading.Tasks.TaskScheduler.FromCurrentSynchronizationContext());
        }

        void Apply(Machine m, SpoolSource src)
        {
            var old = m.Spools;
            m.Spools = src.Spools.Select(x => x.Copy()).ToList();
            for (int k = 0; k < m.Spools.Count && k < old.Count; k++) m.Spools[k].Off |= old[k].Off;   // un emplacement en panne le reste
            m.SyncKey = src.Key;
            SetAddress(m, src);
            ShowMachineRows();
        }

        /// <summary>Adresse trouvée sur le réseau : retenue pour cette imprimante (enregistrée avec « Enregistrer »).</summary>
        void SetAddress(Machine m, SpoolSource src)
        {
            if (!string.IsNullOrWhiteSpace(m.Address) || string.IsNullOrEmpty(src.Address)) return;
            m.Address = src.Address;
            if (Current == m) { _loading = true; _addrBox.Text = m.Address; _loading = false; }
        }

        void ShowMachineRows()
        {
            var m = Current; if (m == null) return;
            _loading = true;
            _countBox.SelectedItem = Math.Min(16, Math.Max(1, m.Spools.Count));
            _loading = false;
            BuildRows();
        }

        void SetCount(int n)
        {
            var m = Current; if (m == null) return;
            while (m.Spools.Count > n) m.Spools.RemoveAt(m.Spools.Count - 1);
            while (m.Spools.Count < n)
            {
                var next = Extra.FirstOrDefault(e => !m.Spools.Any(s => s.Rgb == e.Rgb)) ?? Extra[m.Spools.Count % Extra.Length];
                m.Spools.Add(next.Copy());
            }
            BuildRows();
        }

        /// <summary>Menu des listes de bobines importables : fichier ouvert, puis slicers (la plus proche de la machine en premier).</summary>
        void ShowImportMenu(FrameworkElement anchor)
        {
            var m = Current; if (m == null) return;
            var sources = new List<SpoolSource>();
            // seulement les réglages qui ressemblent à cette imprimante (pas toute la liste des slicers), le plus récent d'abord ;
            // les couleurs du fichier ouvert en dernier : ce sont celles de son auteur, pas les bobines chargées aujourd'hui
            var all = SpoolImport.FromSlicers().Where(s => !s.Project).ToList();
            var near = all.Where(s => SpoolImport.Score(m.Name, s.Printer) > 0)
                          .OrderByDescending(s => s.Selected).ThenByDescending(s => s.When).ThenByDescending(s => SpoolImport.Score(m.Name, s.Printer)).ToList();
            sources.AddRange(near.Count > 0 ? near : all.OrderByDescending(s => s.When).ToList());
            if (_fileSource != null) sources.Add(_fileSource);
            var menu = new ContextMenu { PlacementTarget = anchor, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            if (sources.Count == 0)
                menu.Items.Add(new MenuItem { Header = "Aucun slicer de la famille Orca trouvé, et le fichier ouvert n'a pas de filaments.", IsEnabled = false });
            bool first = true;
            foreach (var src in sources)
            {
                var s = src;
                bool best = first && s.Origin != "Fichier" && SpoolImport.Score(m.Name, s.Printer) > 0;
                var item = new MenuItem { Header = (best ? "★ " : "") + s.Label +
                                                   (s.Origin == "Fichier" ? "   (couleurs de l'auteur du fichier, pas tes bobines)"
                                                                          : "   — " + s.When.ToString("dd/MM/yyyy HH:mm", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")) + (s.Selected ? ", imprimante choisie dans le slicer" : "")),
                                          FontWeight = best ? FontWeights.SemiBold : FontWeights.Normal };
                var sw = new StackPanel { Orientation = Orientation.Horizontal };
                foreach (var sp in s.Spools.Take(16)) sw.Children.Add(new Border { Width = 12, Height = 12, Margin = new Thickness(0, 0, 2, 0), Background = BrushOf(sp.Rgb), BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1) });
                item.Icon = sw;
                item.Click += delegate
                {
                    var old = m.Spools;
                    m.Spools = s.Spools.Select(x => x.Copy()).ToList();
                    // un emplacement en panne le reste après l'import
                    for (int k = 0; k < m.Spools.Count && k < old.Count; k++) m.Spools[k].Off = old[k].Off;
                    ShowMachine();
                };
                menu.Items.Add(item);
                if (s.Origin != "Fichier") first = false;
            }
            menu.IsOpen = true;
        }

        void BuildRows()
        {
            _rows.Children.Clear();
            var m = Current; if (m == null) return;
            for (int i = 0; i < m.Spools.Count; i++)
            {
                var sp = m.Spools[i];
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
                row.Children.Add(new TextBlock { Text = "Bobine " + (i + 1), Foreground = Fore, Width = 70, VerticalAlignment = VerticalAlignment.Center });
                var swatch = new Button { Width = 34, Height = 26, Background = BrushOf(sp.Rgb), Margin = new Thickness(0, 0, 8, 0), ToolTip = "Choisir la couleur", Cursor = Cursors.Hand };
                var hex = new TextBox { Width = 80, Text = ColorExport.Hex(sp.Rgb), Margin = new Thickness(0, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center };
                var type = new ComboBox { Width = 110, IsEditable = true, Margin = new Thickness(0, 0, 8, 0), ToolTip = "Type de filament (PLA, PETG…)" };
                foreach (var t in Types) type.Items.Add(t);
                type.Text = sp.Type;
                var name = new TextBox { Text = sp.Name, VerticalContentAlignment = VerticalAlignment.Center, ToolTip = "Nom du filament (ex. PLA Silk or, PETG blanc…)" };
                Action<int> setColor = rgb =>
                {
                    sp.Rgb = rgb; swatch.Background = BrushOf(rgb);
                    if (MachineStore.IsAutoName(sp.Name))
                    {
                        string nn = MachineStore.Rename(sp.Name, rgb, sp.Type);
                        if (nn != sp.Name) name.Text = nn;
                    }
                };
                swatch.Click += delegate
                {
                    int c = sp.Rgb;
                    using (var dlg = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb((c >> 16) & 255, (c >> 8) & 255, c & 255) })
                    {
                        if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                        setColor((dlg.Color.R << 16) | (dlg.Color.G << 8) | dlg.Color.B);
                        hex.Text = ColorExport.Hex(sp.Rgb);
                    }
                };
                hex.TextChanged += delegate
                {
                    int rgb;
                    if (MachineStore.TryHex(hex.Text, out rgb)) { hex.Foreground = Brushes.Black; if (rgb != sp.Rgb) setColor(rgb); }
                    else hex.Foreground = Brushes.Red;
                };
                Action typeChanged = () =>
                {
                    string nt = (type.Text ?? "").Trim();
                    if (nt.Length == 0 || nt == sp.Type) return;
                    string old = sp.Type; sp.Type = nt;
                    // nom automatique « PLA noir » → « PETG noir »
                    if (MachineStore.IsAutoName(sp.Name) && (sp.Name.StartsWith(old + " ", StringComparison.OrdinalIgnoreCase) || sp.Name.Trim().Length == 0))
                        name.Text = MachineStore.AutoName(sp.Rgb, nt);
                };
                type.SelectionChanged += delegate { if (type.SelectedItem != null) { type.Text = (string)type.SelectedItem; typeChanged(); } };
                type.LostFocus += delegate { typeChanged(); };
                name.TextChanged += delegate { sp.Name = name.Text; };
                var off = new CheckBox
                {
                    Content = "hors service", IsChecked = sp.Off, Foreground = Fore, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0),
                    ToolTip = "Emplacement en panne ou filament absent : la bobine garde son numéro, mais aucune proposition ne l'utilise"
                };
                Action showOff = () => { swatch.Opacity = hex.Opacity = type.Opacity = name.Opacity = sp.Off ? 0.4 : 1; };
                off.Checked += delegate { sp.Off = true; showOff(); };
                off.Unchecked += delegate { sp.Off = false; showOff(); };
                showOff();
                DockPanel.SetDock(off, Dock.Right);
                row.Children.Add(swatch); row.Children.Add(hex); row.Children.Add(type); row.Children.Add(off); row.Children.Add(name);
                _rows.Children.Add(row);
            }
        }

        static Brush BrushOf(int rgb) { var b = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)); b.Freeze(); return b; }
    }
}
