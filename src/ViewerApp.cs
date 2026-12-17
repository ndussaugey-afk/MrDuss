// Mr Duss STL / 3MF (WPF, sans dépendance externe).
//   MrDuss.exe [fichier]                     ouvre Mr Duss
//   MrDuss.exe --thumb entrée sortie.png [taille]   génère une miniature PNG (même rendu que l'Explorateur)
//   MrDuss.exe --capture sortie.png fichier   capture la fenêtre après chargement (tests)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using Mesh3D;

[assembly: System.Reflection.AssemblyTitle("Mr Duss")]
[assembly: System.Reflection.AssemblyProduct("Mr Duss")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]

namespace Viewer3D
{
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            if (args.Length >= 3 && args[0] == "--thumb")
            {
                int size = args.Length >= 4 ? int.Parse(args[3], CultureInfo.InvariantCulture) : 256;
                byte[] data = File.ReadAllBytes(args[1]);
                bool embedded = !(args.Length >= 5 && args[4] == "--render");
                int[] pix = SoftRenderer.Thumbnail(data, Path.GetExtension(args[1]), size, embedded);
                using (var bmp = SoftRenderer.ToBitmap(pix, size, size)) bmp.Save(args[2], System.Drawing.Imaging.ImageFormat.Png);
                return 0;
            }
            if (args.Length >= 3 && args[0] == "--colors")
                return ColorTest.Run(args[1], args[2], args);
            if (args.Length >= 3 && args[0] == "--gamme")
                return FsRangeWindow.Capture(args[1], args[2], args);
            if (args.Length >= 3 && args[0] == "--couper")
                return CutWindow.Test(args[1], args[2]);
            if (args.Length >= 3 && args[0] == "--plaque")
                return PlateWindow.Test(args[1], args[2], args.Length >= 4 ? args[3] : "");
            if (args.Length >= 3 && args[0] == "--retouche-fenetre")
                return ImageOps.TestWindow(args[1], args[2], args.Length >= 4 ? args[3] : "");
            if (args.Length >= 3 && args[0] == "--retouche")
                return ImageOps.Test(args[1], args[2], args.Length >= 4 ? args[3] : "");
            if (args.Length >= 2 && args[0] == "--test-synchro")
            {
                // lecture seule : synchro de chaque imprimante enregistrée (machines.json n'est pas modifié) ; --chercher : recherche des U1 sur le réseau
                var o = new System.Text.StringBuilder();
                string sel0;
                var all0 = MachineStore.Load(out sel0);
                foreach (var m in all0)
                {
                    string why; var src = SpoolImport.Sync(m, all0, out why);
                    o.AppendLine(m.Name + (string.IsNullOrEmpty(m.Address) ? "" : " [" + m.Address + "]"));
                    o.AppendLine("  en place : " + string.Join(", ", m.Spools.Select(x => ColorExport.Hex(x.Rgb) + " " + x.Name + (x.Off ? " (HS)" : ""))));
                    if (src == null) o.AppendLine("  synchro  : aucune — " + why);
                    else
                    {
                        o.AppendLine("  synchro  : " + SpoolImport.Describe(src) + (src.Sure ? " [sûre]" : " [à vérifier]"));
                        o.AppendLine("             " + string.Join(", ", src.Spools.Select(x => ColorExport.Hex(x.Rgb) + " " + x.Name)));
                        if (src.Note.Length > 0) o.AppendLine("  note     : " + src.Note);
                        bool same = m.Spools.Count == src.Spools.Count && !m.Spools.Where((x, k) => (x.Rgb & 0xFFFFFF) != (src.Spools[k].Rgb & 0xFFFFFF)).Any();
                        o.AppendLine("  moment T : " + (same ? "identiques" : src.Key != m.SyncKey && (src.Sure || src.When > m.SetAt)
                                                                         ? "mises en place d'office (synchro du " + src.When.ToString("dd/MM HH:mm") + ", bobines enregistrées " + (m.SetAt > DateTime.MinValue ? m.SetAt.ToString("dd/MM HH:mm") : "sans date") + ")"
                                                                         : "gardées (synchro " + (src.Key == m.SyncKey ? "déjà écartée" : "plus ancienne") + ")"));
                    }
                }
                if (args.Contains("--chercher"))
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var found = SpoolImport.FindU1();
                    o.AppendLine("Recherche des U1 (" + sw.ElapsedMilliseconds + " ms) : " + found.Count + " trouvée(s)");
                    foreach (var f in found) o.AppendLine("  " + f.Label);
                }
                File.WriteAllText(args[1], o.ToString(), System.Text.Encoding.UTF8);
                return 0;
            }
            if (args.Length >= 3 && args[0] == "--palette")
            {
                // test : projet « palette Full Spectrum » ; --machine : imprimante du projet modèle ; --hs n : bobine n hors service ;
                // --slicer nom : slicer visé (sinon celui qui fait les mélanges pour cette imprimante)
                int pmi = Array.IndexOf(args, "--machine"), phs = Array.IndexOf(args, "--hs"), psl = Array.IndexOf(args, "--slicer");
                var pm = FsRangeWindow.Parse(args[1], pmi >= 0 && pmi + 1 < args.Length ? args[pmi + 1] : "Snapmaker U1");
                int off;
                if (phs >= 0 && phs + 1 < args.Length && int.TryParse(args[phs + 1], out off) && off >= 1 && off <= pm.Spools.Count) pm.Spools[off - 1].Off = true;
                var psli = psl >= 0 && psl + 1 < args.Length ? Slicers.Installed().FirstOrDefault(x => x.Name.StartsWith(args[psl + 1], StringComparison.OrdinalIgnoreCase))
                                                             : Slicers.Default(pm.Name, true);
                try
                {
                    List<string> leg;
                    string p = ViewerWindow.WriteSwatchChart(pm, null, psli, out leg);
                    File.Copy(p, args[2], true);
                    File.WriteAllText(Path.ChangeExtension(args[2], ".txt"), string.Join("\r\n", leg), System.Text.Encoding.UTF8);
                    return 0;
                }
                catch (Exception ex)
                {
                    File.WriteAllText(Path.ChangeExtension(args[2], ".txt"), "ERREUR : " + ex, System.Text.Encoding.UTF8);
                    return 1;
                }
            }
            if (args.Length >= 2 && args[0] == "--full-spectrum-slicer")
            {
                // réglage d'impression « Full Spectrum (Mr Duss) » de chaque imprimante dans Snapmaker Orca ; --dossier X : écrit dans X (essai)
                string sel1; var ms1 = MachineStore.Load(out sel1);
                int di1 = Array.IndexOf(args, "--dossier");
                var lines = PrinterPresets.InstallFullSpectrum(ms1, di1 >= 0 && di1 + 1 < args.Length ? args[di1 + 1] : null);
                File.WriteAllText(args[1], string.Join("\r\n", lines) + "\r\n", new System.Text.UTF8Encoding(true));
                return 0;
            }
            if (args.Length >= 2 && args[0] == "--imprimantes-slicers")
            {
                // bilan (et ajout) des imprimantes dans chaque slicer ; --ecrire : ajoute les absentes ; --dossier X : les écrit dans X (essai)
                string sel0; var ms = MachineStore.Load(out sel0);
                var items = PrinterPresets.Check(ms);
                var sb = new System.Text.StringBuilder(PrinterPresets.Report(items));
                int di = Array.IndexOf(args, "--dossier");
                bool write = Array.IndexOf(args, "--ecrire") >= 0 || di >= 0;
                if (write)
                    foreach (var it in items.Where(x => x.ToAdd))
                    {
                        string why;
                        string dir = di >= 0 && di + 1 < args.Length ? Path.Combine(args[di + 1], it.Slicer.Brand) : null;
                        var files = PrinterPresets.Install(it, dir, out why);
                        sb.AppendLine((why == null ? "écrit : " : "ÉCHEC (" + why + ") : ") + it.Slicer.Name + " / " + it.NewName + (files.Count > 0 ? "\r\n    " + string.Join("\r\n    ", files) : ""));
                    }
                File.WriteAllText(args[1], sb.ToString(), System.Text.Encoding.UTF8);
                return 0;
            }
            if (args.Length >= 3 && args[0] == "--estimer")
            {
                // test : durée et coût d'un projet ; MrDuss.exe --estimer projet.3mf sortie.txt --machine "nom" --slicer "nom"
                int emi = Array.IndexOf(args, "--machine"), esl = Array.IndexOf(args, "--slicer");
                string mname = emi >= 0 && emi + 1 < args.Length ? args[emi + 1] : "";
                var esli = esl >= 0 && esl + 1 < args.Length ? Slicers.Installed().FirstOrDefault(x => x.Name.StartsWith(args[esl + 1], StringComparison.OrdinalIgnoreCase))
                                                             : Slicers.Default(mname, true);
                var sw0 = Stopwatch.StartNew();
                var est = Estimator.Run(esli, Path.GetFullPath(args[1]), mname);
                var cs = CostSettings.Load();
                File.WriteAllText(args[2], mname + " (" + (esli != null ? esli.Name : "?") + ") : " + cs.Line(est) +
                    string.Format(CultureInfo.InvariantCulture, "\r\nbrut : {0:0} s, {1:0.0} g, {2:0.00} m, {3} changements ; calcul en {4:0} s", est.Seconds, est.Grams, est.Meters, est.Changes, sw0.Elapsed.TotalSeconds),
                    System.Text.Encoding.UTF8);
                return est.Error == null ? 0 : 1;
            }
            if (args.Length >= 3 && args[0] == "--test-images")
            {
                // test : --test-images <dossier bibliothèque> <rapport.txt> [url…] : téléchargement, garde, relecture, mesure des couleurs
                RefLibrary.RootOverride = args[1];
                var o = new System.Text.StringBuilder();
                string model = Path.Combine(args[1], "Dobby test.3mf");
                var got = new List<RefImage>();
                for (int i = 3; i < args.Length; i++)
                {
                    string err; var sw = System.Diagnostics.Stopwatch.StartNew();
                    RefImage r = null;
                    try { r = WebImages.Fetch(args[i], out err); } catch (Exception ex) { err = ex.Message; }
                    if (r == null) { o.AppendLine("ÉCHEC " + args[i] + " — " + err); continue; }
                    r.Caption = "image " + (got.Count + 1) + " de " + new Uri(args[i]).Host;
                    got.Add(r);
                    int c = WebImages.Sample(r.Data, 0.5, 0.5);
                    o.AppendLine("OK " + args[i] + " (" + sw.ElapsedMilliseconds + " ms)\n   image : " + r.SourceUrl + "\n   " + r.Data.Length / 1024 + " Ko, centre " + ColorExport.Hex(c));
                }
                foreach (var r in got) o.AppendLine("gardée : " + RefLibrary.Save(model, r));
                if (got.Count > 0) o.AppendLine("2e garde de la 1re (doublon attendu) : " + RefLibrary.Save(model, new RefImage { Data = got[0].Data, SourceUrl = got[0].SourceUrl, Caption = "doublon" }));
                var back = RefLibrary.Load(model);
                o.AppendLine("relues : " + back.Count);
                foreach (var b in back) o.AppendLine("   " + Path.GetFileName(b.SavedPath) + " | " + b.Caption + " | " + b.PageUrl);
                if (back.Count > 0)
                {
                    // mesure : une couleur pointée au centre de l'image 1, une autre très loin de l'estimation (gardée telle quelle), une sans image
                    for (int i = 0; i < back.Count; i++) back[i].Number = i + 1;
                    int center = WebImages.Sample(back[0].Data, 0.5, 0.5);
                    string json = "{\"schemes\":[{\"palette\":[" +
                        "{\"name\":\"a\",\"hex\":\"" + ColorExport.Hex(center ^ 0x080808) + "\",\"sample\":{\"image\":1,\"x\":0.5,\"y\":0.5}}," +
                        "{\"name\":\"b\",\"hex\":\"" + ColorExport.Hex(0xFFFFFF - center) + "\",\"sample\":{\"image\":1,\"x\":0.5,\"y\":0.5}}," +
                        "{\"name\":\"c\",\"hex\":\"#123456\",\"sample\":{\"image\":0,\"x\":0,\"y\":0}}]}]}";
                    var js = new System.Web.Script.Serialization.JavaScriptSerializer();
                    var input = js.DeserializeObject(json) as Dictionary<string, object>;
                    int n = ColorAdvisor.MeasureSamples(input, back);
                    o.AppendLine("mesure : " + n + " couleur(s) remplacée(s) (1 attendue) → " + js.Serialize(input));
                    RefLibrary.Remove(back[back.Count - 1]);
                    o.AppendLine("après retrait de la dernière : " + RefLibrary.Load(model).Count);
                }
                File.WriteAllText(args[2], o.ToString(), System.Text.Encoding.UTF8);
                return 0;
            }
            if (args.Length >= 3 && args[0] == "--calibrer-fs")
            {
                File.WriteAllText(args[2], FullSpectrum.Calibrate(args[1]), System.Text.Encoding.UTF8);
                return 0;
            }
            if (args.Length >= 2 && args[0] == "--test-melanges")
            {
                File.WriteAllText(args[1], FullSpectrum.ClassicMixes(), System.Text.Encoding.UTF8);
                return 0;
            }
            if (args.Length >= 3 && args[0] == "--test-stl")
            {
                // --test-stl <modèle> <base de sortie> : couleurs du fichier, sinon 3 zones artificielles (haut, boule, reste)
                var m = MeshModel.Load(args[1]);
                int n = m.TriangleCount; var lab = new byte[n]; var pal = new List<int>();
                var cols = new Dictionary<int, byte>();
                if (m.HasColors) for (int t = 0; t < n; t++) { int c = m.C[t] & 0xFFFFFF; byte b; if (!cols.TryGetValue(c, out b)) { b = (byte)Math.Min(255, cols.Count); cols[c] = b; pal.Add(c); } lab[t] = b; }
                if (cols.Count < 2)
                {
                    pal = new List<int> { 0xF0F0F0, 0x151515, 0xD32F2F };
                    float zmin = float.MaxValue, zmax = float.MinValue, xs = 0, ys = 0, zs = 0;
                    for (int i = 2; i < n * 9; i += 3) { zmin = Math.Min(zmin, m.V[i]); zmax = Math.Max(zmax, m.V[i]); }
                    for (int t = 0; t < n; t++) { xs += m.V[t * 9]; ys += m.V[t * 9 + 1]; zs += m.V[t * 9 + 2]; }
                    float cx = xs / n, cy = ys / n, cz = zs / n, r = (zmax - zmin) * 0.18f;
                    for (int t = 0; t < n; t++)
                    {
                        float x = (m.V[t * 9] + m.V[t * 9 + 3] + m.V[t * 9 + 6]) / 3, y = (m.V[t * 9 + 1] + m.V[t * 9 + 4] + m.V[t * 9 + 7]) / 3, z = (m.V[t * 9 + 2] + m.V[t * 9 + 5] + m.V[t * 9 + 8]) / 3;
                        lab[t] = (byte)(z > zmin + (zmax - zmin) * 0.8f ? 1 : (x - cx) * (x - cx) + (y - cy) * (y - cy) + (z - cz) * (z - cz) < r * r ? 2 : 0);
                    }
                }
                double depth = ColorStl.DefaultDepth(m);
                var parts = ColorStl.Write(m, lab, pal, pal.Select(c => MachineStore.ColorWord(c)).ToList(), args[2] + ".stl", depth);
                var o = new System.Text.StringBuilder();
                o.AppendLine("épaisseur " + depth.ToString("0.00", CultureInfo.InvariantCulture) + " mm ; modèle " + n + " triangles");
                foreach (var p in parts)
                {
                    var back = MeshModel.Load(p.File);
                    o.AppendLine((p.Index + 1) + " " + p.Name + (p.Main ? " [principale]" : "") + " : " + p.Triangles + " tri, relu " + back.TriangleCount + ", volume " + p.Volume.ToString("0.000", CultureInfo.InvariantCulture) + " cm3, arêtes ouvertes " + p.OpenEdges + " | " + Path.GetFileName(p.File));
                }
                o.AppendLine("somme des volumes " + parts.Sum(p => p.Volume).ToString("0.000", CultureInfo.InvariantCulture) + " cm3");
                File.WriteAllText(args[2] + ".txt", o.ToString(), System.Text.Encoding.UTF8);
                return 0;
            }
            if (args.Length >= 3 && args[0] == "--test-depot")
            {
                File.WriteAllText(args[1], ViewerWindow.TestDrop(args.Skip(2).ToArray()), System.Text.Encoding.UTF8);
                return 0;
            }
            if (args.Length >= 1 && args[0] == "--cle")
            {
                ColorAdvisor.MigrateConfig();
                var kapp = new Application();
                var kd = new KeyDialog();
                kapp.Run(kd);
                return kd.Saved ? 0 : 1;
            }
            string file = null, capture = null;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--capture" && i + 1 < args.Length) { capture = args[++i]; continue; }
                if (args[i] == "--propose") { ViewerWindow.CaptureWithColors = true; continue; }
                if (args[i] == "--propose-origine") { ViewerWindow.CaptureWithColors = true; ViewerWindow.CaptureOrigin = true; continue; }
                if (args[i] == "--peindre") { ViewerWindow.CapturePaint = true; continue; }
                if (args[i] == "--autocollant" && i + 2 < args.Length) { ViewerWindow.CapturePaint = true; ViewerWindow.CaptureDecal = args[++i]; ViewerWindow.CaptureDecalMode = args[++i]; continue; }
                if (args[i] == "--panneau" && i + 1 < args.Length) { ViewerWindow.CapturePanel = args[++i]; continue; }
                if (args[i] == "--estimation-test" && i + 1 < args.Length) { ViewerWindow.CaptureEstimates = args[++i]; ViewerWindow.CaptureWithColors = true; continue; }
                if (args[i] == "--calque" && i + 6 < args.Length)
                {
                    // --calque <photo> <yaw> <pitch> <zoom> <droite> <haut> [couleurs | -1 = calage seul]
                    ViewerWindow.CapturePhoto = args[++i];
                    var pv = new List<double>();
                    for (int k = 0; k < 5; k++) pv.Add(double.Parse(args[++i], CultureInfo.InvariantCulture));
                    int pc;
                    if (i + 1 < args.Length && int.TryParse(args[i + 1], out pc)) { i++; if (pc < 0) pv.Add(-1); else ViewerWindow.CapturePhotoColors = pc; }
                    ViewerWindow.CapturePhotoView = pv.ToArray();
                    ViewerWindow.CaptureWithColors = true;
                    continue;
                }
                if (args[i] == "--machine-test" && i + 1 < args.Length) { ViewerWindow.CaptureMachine = args[++i]; continue; }
                if (args[i] == "--demo" && i + 1 < args.Length) { ViewerWindow.DemoDir = args[++i]; continue; }
                if (args[i] == "--envoi-test" && i + 1 < args.Length) { ViewerWindow.CaptureSend = args[++i]; ViewerWindow.CaptureWithColors = true; continue; }
                if (args[i] == "--simuler-ia" && i + 1 < args.Length) { ViewerWindow.CaptureSimulated = args[++i]; continue; }
                if (args[i] == "--images-test" && i + 1 < args.Length) { ViewerWindow.CaptureImagesDir = args[++i]; continue; }
                if (args[i] == "--hors-service" && i + 1 < args.Length) { int.TryParse(args[++i], out ViewerWindow.CaptureOff); continue; }
                if (!args[i].StartsWith("--")) file = args[i];
            }
            // ancien nom de l'application (Visionneuse 3D) : réglages repris une fois, hors modes de test
            if (capture == null) ColorAdvisor.MigrateConfig();
            else MachineStore.ReadOnly = true;
            var app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            // erreur imprévue : on l'affiche et on la note dans %TEMP%\MrDuss\plantage.txt au lieu de fermer la fenêtre
            app.DispatcherUnhandledException += (s, e) =>
            {
                LogCrash(e.Exception);
                MessageBox.Show("Erreur inattendue (Mr Duss reste ouvert) :\n\n" + e.Exception.Message, "Mr Duss", MessageBoxButton.OK, MessageBoxImage.Warning);
                e.Handled = true;
            };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => LogCrash(e.ExceptionObject as Exception);
            TaskScheduler.UnobservedTaskException += (s, e) => { LogCrash(e.Exception); e.SetObserved(); };
            var w = new ViewerWindow(file, capture);
            return app.Run(w);
        }

        public static void LogCrash(Exception ex)
        {
            try
            {
                string dir = Path.Combine(Path.GetTempPath(), "MrDuss");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "plantage.txt"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\r\n" + (ex == null ? "(inconnue)" : ex.ToString()) + "\r\n\r\n");
            }
            catch { }
        }
    }

    public sealed class ViewerWindow : Window
    {
        static readonly string[] Extensions = { ".stl", ".3mf" };
        static readonly Color[] Palette = {
            Color.FromRgb(0x8F, 0xA9, 0xC4), Color.FromRgb(0xE0, 0xE0, 0xE0), Color.FromRgb(0xF2, 0x8C, 0x28),
            Color.FromRgb(0x3B, 0xA7, 0x5F), Color.FromRgb(0xD9, 0x3A, 0x3A), Color.FromRgb(0x2E, 0x6F, 0xD8), Color.FromRgb(0x3A, 0x3A, 0x3A) };

        readonly Viewport3D _viewport = new Viewport3D();
        readonly PerspectiveCamera _camera = new PerspectiveCamera();
        readonly ModelVisual3D _modelVisual = new ModelVisual3D();
        readonly ModelVisual3D _plateVisual = new ModelVisual3D();
        readonly DirectionalLight _key = new DirectionalLight(Color.FromRgb(200, 200, 200), new Vector3D(0, 0, -1));
        readonly DirectionalLight _fill = new DirectionalLight(Color.FromRgb(90, 90, 100), new Vector3D(0, 0, -1));
        readonly TextBlock _title = new TextBlock(), _info = new TextBlock(), _status = new TextBlock(), _hint = new TextBlock();
        readonly Image _thumb = new Image();
        readonly Border _thumbBorder = new Border();
        readonly ListBox _objects = new ListBox();
        readonly StackPanel _colorBar = new StackPanel();
        readonly Grid _viewHost = new Grid();
        readonly StackPanel _leftInfo = new StackPanel();   // en haut à gauche de la vue : dimensions + coût
        readonly TextBlock _infoFile = new TextBlock();      // à droite, sous le nom : format et taille
        readonly TextBlock _overlay = new TextBlock();
        readonly Border _dropHint = new Border();
        readonly Image _photoLayer = new Image();      // calque photo (par-dessus la vue 3D)
        Border _photoBar; Slider _photoOpacity; ComboBox _photoColors; CheckBox _photoSnap; TextBlock _photoInfo; Button _btnPhoto;
        BitmapSource _photoSrc; string _photoName;
        Button _btnSaveTop;                           // « Enregistrer en couleurs… » dans la barre du haut
        string _loadNote;   // remplace le chemin dans la barre d'état au prochain chargement (ex. « ouvert depuis l'archive… »)
        readonly TextBlock _dropText = new TextBlock();

        string _file, _capture;
        Point3D _center; double _radius = 50, _dist = 200, _yaw = -55, _pitch = 28; Vector3D _pan;
        Point _lastMouse; bool _rotating, _panning;
        List<Tuple<MeshGeometry3D, Color>> _parts = new List<Tuple<MeshGeometry3D, Color>>();
        Dictionary<MeshGeometry3D, int[]> _partTris = new Dictionary<MeshGeometry3D, int[]>();

        // proposition de couleurs
        MeshModel _model;
        Segmentation _seg;
        readonly List<ColorScheme> _schemes = new List<ColorScheme>();
        ColorScheme _current;
        int _activeColor;
        int _loadId;
        readonly StackPanel _schemePanel = new StackPanel(), _palettePanel = new StackPanel { Orientation = Orientation.Horizontal };
        readonly TextBlock _colorStatus = new TextBlock(), _paletteHint = new TextBlock();
        readonly ComboBox _maxColors = new ComboBox();
        readonly CheckBox _useAi = new CheckBox();
        // machine choisie et ses bobines (la palette des propositions devient la liste des bobines)
        readonly ComboBox _machineCombo = new ComboBox();
        readonly WrapPanel _spoolStrip = new WrapPanel();
        FrameworkElement _maxRow;
        List<Machine> _machines = new List<Machine>();
        string _machineSel;
        bool _fillingMachines;
        ColorScheme _currentSource;
        readonly CheckBox _mixing = new CheckBox();      // mélanges Full Spectrum des bobines
        List<MixRecipe> _gamut;                          // teintes atteignables avec la machine choisie
        bool _offlineGeneric;                            // propositions hors ligne génériques (retirées si Claude répond)
        Button _btnOrigin, _btnGradient;                 // couleurs d'origine → slicer ; dégradés Full Spectrum
        Border _colorShowBox;
        CheckBox _showEstimate;                          // mélanges : afficher le rendu estimé avec les bobines (sinon la couleur voulue)
        bool ShowEstimate { get { return _showEstimate != null && _showEstimate.IsChecked == true; } }
        Button _btnPropose, _btnSend, _btnSave, _btnReset, _btnSendFs;
        Border _paletteBox;
        bool _hasColors; Color _monoColor = Palette[0];
        bool _showPlate = true;
        double _defaultPitch = 28;
        float _minZ;

        // peinture au pinceau (couleurs des bobines, mélanges Full Spectrum, teintes naturelles, couleurs d'une image)
        sealed class PaintChoice
        {
            public string Name = ""; public int Spool = -1; public int PaletteIndex = -1; public bool IsTarget; public int Target;
        }
        bool _paintMode, _painting, _applyingScheme;
        Button _btnPaint, _btnRefImage;
        Border _paintBox;
        readonly StackPanel _paintPanel = new StackPanel();
        readonly WrapPanel _toolRow = new WrapPanel();
        Slider _brushSize; TextBlock _brushLabel;
        string _tool = "brush";                                 // brush | pencil | charcoal | blend | airbrush | fill | zone | region | piece | all
        // outils de dessin (au curseur) : pinceau, crayon, fusain, estompe, aérographe — chacun garde sa taille
        static readonly string[] BrushTools = { "brush", "pencil", "charcoal", "blend", "airbrush" };
        bool IsBrushTool { get { return Array.IndexOf(BrushTools, _tool) >= 0; } }
        readonly Dictionary<string, double> _toolMm = new Dictionary<string, double>();   // rayon choisi (mm) par outil
        bool _settingSize;
        readonly Dictionary<int, double> _strokeP = new Dictionary<int, double>();      // fusain, aérographe : probabilité déjà tirée
        readonly Dictionary<int, byte> _strokeOrig = new Dictionary<int, byte>();       // estompe : couleur d'avant le trait
        readonly Dictionary<int, int> _strokeLevel = new Dictionary<int, int>();        // estompe : palier déjà posé (1 à 4)
        readonly Dictionary<long, int> _blendIdx = new Dictionary<long, int>();         // estompe : (dessous, pinceau, palier) → couleur
        readonly Random _rng = new Random();
        // autocollant : image posée sur l'objet (outil « decal » du pinceau)
        int[] _decalPx; int _decalW, _decalH; string _decalName;
        ColorScheme _decalBefore, _decalAfter; int _decalTri = -1; Point3D _decalHit; Vector3D _decalUp; int _decalStroke;
        StackPanel _decalRow; Slider _decalSize, _decalRot; ComboBox _decalMode, _decalColors; CheckBox _decalBg; TextBlock _decalInfo, _decalSizeLabel, _decalRotLabel; Image _decalThumb;
        DispatcherTimer _decalTimer; List<int> _decalPal; int _decalPalKey = -1;
        PaintChoice _paintColor;
        readonly List<ColorScheme> _undo = new List<ColorScheme>();   // null = couleurs du fichier
        readonly List<ColorScheme> _redo = new List<ColorScheme>();
        Button _btnUndo, _btnRedo;
        bool _claudeRunning; int _aiGen;   // Claude réfléchit : le reste de Mr Duss reste utilisable
        HashSet<int> _stroke; readonly List<int> _strokePending = new List<int>();
        byte _strokeIdx; Color _strokeColor; Point _lastPaintPt; int _strokeId, _rebuildSeq;
        readonly ModelVisual3D _strokeVisual = new ModelVisual3D();
        readonly Model3DGroup _strokeGroup = new Model3DGroup();
        readonly List<Tuple<int, GeometryModel3D>> _strokeModels = new List<Tuple<int, GeometryModel3D>>();
        readonly Canvas _cursorCanvas = new Canvas { IsHitTestVisible = false };
        readonly System.Windows.Shapes.Ellipse _brushCursor = new System.Windows.Shapes.Ellipse
        { Stroke = Brushes.White, StrokeThickness = 1.5, Fill = new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)), Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        // image de référence (photo de l'objet) : envoyée à Claude, ses couleurs servent au pinceau
        RefImage _refImage; string _refImageName; List<int> _imageColors = new List<int>(); BitmapSource _refPreview;
        TextBlock _mixNote; TextBlock _fsGuideLine;
        readonly Image _refThumb = new Image { MaxHeight = 90, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 0, 6) };
        StackPanel _sizeRow, _fillRow;
        Slider _fillAngle;
        const string DefaultHint = "Clic gauche : tourner · Clic droit / molette appuyée : déplacer · Molette : zoom · Double-clic : recentrer";
        const string PaintHint = "Peinture : clic gauche = peindre · Ctrl+clic = pipette · clic droit glissé = tourner · molette appuyée = déplacer · molette = zoom · [ ] = taille · Ctrl+Z = annuler · Échap = fin";

        public ViewerWindow(string file, string capture)
        {
            FilIcons.HookAllWindows();
            _file = file; _capture = capture;
            Title = "Mr Duss";
            Width = 1180; Height = 760; MinWidth = 640; MinHeight = 420;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            if (capture != null)   // test : fenêtre hors de l'écran, rien ne s'affiche
            { WindowStartupLocation = WindowStartupLocation.Manual; Left = -20000; Top = -20000; ShowInTaskbar = false; ShowActivated = false; }
            Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x22, 0x27));
            AllowDrop = true;
            Resources.Add(typeof(Button), ButtonStyle());
            Content = BuildLayout();
            SetupScene();
            // glisser-déposer : en « Preview » pour que rien (champ de texte, liste…) ne bloque le dépôt
            PreviewDragEnter += OnDragOver;
            PreviewDragOver += OnDragOver;
            PreviewDragLeave += delegate { _dropHint.Visibility = Visibility.Collapsed; };
            PreviewDrop += OnDrop;
            KeyDown += OnKey;
            Loaded += delegate
            {
                if (!string.IsNullOrEmpty(_file) && (IsZip(_file) || Directory.Exists(_file)))
                {
                    string f = _file; _file = null;   // « Ouvrir avec » sur un .zip ou un dossier
                    try { DropFiles(new[] { f }); }
                    catch (Exception ex) { ShowOverlay("Impossible d'ouvrir « " + Path.GetFileName(f) + " » :\n" + ex.Message); if (_capture != null) Close(); }
                }
                else if (!string.IsNullOrEmpty(_file)) LoadFile(_file);
                else ShowOverlay("Glisse ici un fichier STL ou 3MF\n(ou un .zip qui en contient, ou un dossier)\nou clique sur « Ouvrir… »");
            };
        }

        // ------------------------------------------------------------------ interface
        internal static Style ButtonStyle()
        {
            const string xaml =
@"<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
  <Setter Property='Foreground' Value='#E8EAED'/>
  <Setter Property='Background' Value='#2D333B'/>
  <Setter Property='Padding' Value='10,5'/>
  <Setter Property='Margin' Value='0,0,6,0'/>
  <Setter Property='Cursor' Value='Hand'/>
  <Setter Property='BorderBrush' Value='#3B434D'/>
  <Setter Property='BorderThickness' Value='1'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='Button'>
        <Border x:Name='b' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' Background='{TemplateBinding Background}' CornerRadius='5' Padding='{TemplateBinding Padding}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'>
          <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'><ContentPresenter.Resources><Style TargetType='TextBlock'><Setter Property='TextWrapping' Value='Wrap'/><Setter Property='TextAlignment' Value='Center'/></Style></ContentPresenter.Resources></ContentPresenter>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='#7FB8FF'/></Trigger>
          <Trigger Property='IsPressed' Value='True'><Setter TargetName='b' Property='Background' Value='#1F6FB2'/></Trigger>
          <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='0.4'/></Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>";
            return (Style)XamlReader.Parse(xaml);
        }

        Button Btn(string text, string tip, RoutedEventHandler click)
        {
            var b = new Button { Content = text, ToolTip = tip };
            if (click != null) b.Click += click;   // un bouton sans action (branchée ensuite) ne doit pas planter (v2.34)
            return b;
        }

        UIElement BuildLayout()
        {
            var root = new DockPanel();

            // Barre d'outils
            var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 2) };
            bar.Children.Add(Btn("Ouvrir…", "Ouvrir un fichier (Ctrl+O)", delegate { OpenDialog(); }));
            bar.Children.Add(Btn("◀", "Fichier précédent du dossier (←)", delegate { Navigate(-1); }));
            bar.Children.Add(Btn("▶", "Fichier suivant du dossier (→)", delegate { Navigate(1); }));
            bar.Children.Add(new Border { Width = 12 });
            bar.Children.Add(Btn("Iso", "Vue isométrique (1)", delegate { SetView(-55, _defaultPitch); }));
            bar.Children.Add(Btn("Face", "Vue de face (2)", delegate { SetView(-90, 0); }));
            bar.Children.Add(Btn("Dessus", "Vue de dessus (3)", delegate { SetView(-90, 89); }));
            bar.Children.Add(Btn("Côté", "Vue de droite (4)", delegate { SetView(0, 0); }));
            bar.Children.Add(Btn("Arrière", "Vue arrière (5)", delegate { SetView(90, 15); }));
            bar.Children.Add(Btn("Recentrer", "Recentrer et ajuster (F / double-clic)", delegate { FitView(); }));
            bar.Children.Add(Btn("Plateau", "Afficher / masquer le plateau (P)", delegate { _showPlate = !_showPlate; UpdatePlate(); }));
            bar.Children.Add(new Border { Width = 12 });
            bar.Children.Add(Btn("Ouvrir dans le slicer ▾", "Choisir le slicer (Snapmaker Orca, OrcaSlicer, Anycubic, Flashforge…) et y ouvrir ce fichier tel quel",
                (o, e) => OpenInSlicer((FrameworkElement)o)));
            bar.Children.Add(Btn("Dossier", "Afficher le fichier dans son dossier", delegate { ShowInFolder(); }));
            bar.Children.Add(Btn("Couper / taille…", "Redimensionner le modèle et le couper en morceaux (4, 6, 8… ou tes propres coupes tracées sur la vue de dessus),\n" +
                                 "pour une grande déco ou un tableau en peinture 3D couleur plus grand que le plateau. Couleurs gardées, coupes refermées.", delegate { OpenCut(); }));
            _btnSaveTop = Btn("Enregistrer en couleurs…",
                "Enregistre le modèle avec les couleurs affichées :\n" +
                "• 3MF peint (filaments 1, 2, 3…) : s'ouvre dans Orca / Snapmaker Orca avec ses couleurs ;\n" +
                "• OBJ coloré + MTL ;\n" +
                "• STL : une pièce par couleur (le STL ne garde pas de couleur), à charger ensemble dans le slicer.", delegate { SaveColored(); });
            _btnSaveTop.Margin = new Thickness(6, 0, 0, 0);
            _btnSaveTop.IsEnabled = false;
            bar.Children.Add(_btnSaveTop);
            _colorBar.Orientation = Orientation.Horizontal;
            _colorBar.Margin = new Thickness(12, 0, 0, 0);
            _colorBar.VerticalAlignment = VerticalAlignment.Center;
            foreach (var c in Palette)
            {
                var cc = c;
                var sw = new Button { Width = 22, Height = 22, Padding = new Thickness(0), Background = new SolidColorBrush(c), ToolTip = "Couleur du modèle (STL)" };
                sw.Click += delegate { _monoColor = cc; ApplyMaterials(); };
                _colorBar.Children.Add(sw);
            }
            bar.Children.Add(_colorBar);
            // barre du haut qu'on fait défiler (molette ou barre), langue toujours visible à droite
            var topBar = new DockPanel { Margin = new Thickness(10, 6, 10, 6) };
            var langSp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top };
            Lang.Load();
            var langBox = new ComboBox { Width = 125, VerticalAlignment = VerticalAlignment.Center, ToolTip = "Langue · Language · Idioma · 语言" };
            foreach (var ln in Lang.Names) langBox.Items.Add("🌐 " + ln);
            langBox.SelectedIndex = Lang.Current;
            langBox.SelectionChanged += delegate { Lang.Set(langBox.SelectedIndex); };
            _langBoxRef = langBox;
            langBox.SelectionChanged += delegate { if (_brandTag != null) _brandTag.Refresh(); };
            langSp.Children.Add(langBox);
            DockPanel.SetDock(langSp, Dock.Right); topBar.Children.Add(langSp);
            var barScroll = new ScrollViewer { Content = bar, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
            barScroll.PreviewMouseWheel += (o0, w0) => { if (barScroll.ScrollableWidth > 0) { barScroll.ScrollToHorizontalOffset(barScroll.HorizontalOffset - w0.Delta); w0.Handled = true; } };
            topBar.Children.Add(barScroll);
            DockPanel.SetDock(topBar, Dock.Top);
            root.Children.Add(topBar);
            Lang.Start();

            // Barre d'état
            var statusBar = new DockPanel { Background = new SolidColorBrush(Color.FromRgb(0x17, 0x1A, 0x1E)) };
            _status.Margin = new Thickness(10, 4, 10, 4); _status.Foreground = new SolidColorBrush(Color.FromRgb(0xB8, 0xBE, 0xC6));
            _hint.Margin = new Thickness(10, 4, 10, 4); _hint.Foreground = new SolidColorBrush(Color.FromRgb(0x80, 0x88, 0x92));
            _hint.Text = DefaultHint; _hint.TextTrimming = TextTrimming.CharacterEllipsis;
            DockPanel.SetDock(_hint, Dock.Right);
            statusBar.Children.Add(_hint);
            statusBar.Children.Add(_status);
            DockPanel.SetDock(statusBar, Dock.Bottom);
            root.Children.Add(statusBar);

            // Panneau d'informations
            var side = new StackPanel { Width = 300, Margin = new Thickness(0, 0, 10, 10) }; _side = side;
            var sideBorder = new Border { Background = new SolidColorBrush(Color.FromRgb(0x25, 0x2A, 0x31)), CornerRadius = new CornerRadius(8), Padding = new Thickness(12), Child = new ScrollViewer { Content = side, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, Margin = new Thickness(0, 0, 10, 10) };
            _title.Foreground = Brushes.White; _title.FontSize = 15; _title.FontWeight = FontWeights.SemiBold; _title.TextWrapping = TextWrapping.Wrap;
            _info.Foreground = new SolidColorBrush(Color.FromRgb(0xC9, 0xCE, 0xD6)); _info.Margin = new Thickness(0, 8, 0, 8); _info.TextWrapping = TextWrapping.Wrap; _info.LineHeight = 20;
            _thumbBorder.Child = _thumb; _thumbBorder.Background = new SolidColorBrush(Color.FromRgb(0x1B, 0x1F, 0x24)); _thumbBorder.CornerRadius = new CornerRadius(6);
            _thumbBorder.Padding = new Thickness(6); _thumbBorder.Margin = new Thickness(0, 4, 0, 8); _thumbBorder.Visibility = Visibility.Collapsed;
            _thumb.MaxHeight = 200; _thumb.Stretch = Stretch.Uniform;
            _objects.Background = Brushes.Transparent; _objects.BorderThickness = new Thickness(0); _objects.Foreground = new SolidColorBrush(Color.FromRgb(0xC9, 0xCE, 0xD6));
            _objects.MaxHeight = 220;
            {
                // à droite : seulement le nom du fichier, le format et la taille (les couleurs remontent)
                _infoFile.Foreground = _info.Foreground; _infoFile.Margin = new Thickness(0, 6, 0, 0); _infoFile.TextWrapping = TextWrapping.Wrap; _infoFile.LineHeight = 20;
                // case « Mr Duss » à part, juste au-dessus du nom du fichier : petit logo + texte écrit au filament (v2.31)
                {
                    var brand = new Grid();
                    brand.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    brand.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    try
                    {
                        var logoSt = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("MrDuss.logo.png");
                        if (logoSt != null)
                        {
                            var bi = new BitmapImage(); bi.BeginInit(); bi.StreamSource = logoSt; bi.CacheOption = BitmapCacheOption.OnLoad; bi.EndInit(); bi.Freeze();
                            brand.Children.Add(new System.Windows.Controls.Image { Source = bi, Width = 48, Height = 48, VerticalAlignment = VerticalAlignment.Center });
                        }
                    }
                    catch { }
                    brand.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    brand.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    var name = new FilamentLabel("Mr Duss", 32) { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                    Grid.SetColumn(name, 1); brand.Children.Add(name);
                    _brandTag = new FilamentLabel("Fabriquer un monde en couleur", 16) { Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
                    Grid.SetRow(_brandTag, 1); Grid.SetColumnSpan(_brandTag, 2); brand.Children.Add(_brandTag);
                    var edge = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
                    foreach (var gs in FilamentLabel.Colors) edge.GradientStops.Add(new GradientStop(gs.Key, gs.Value));
                    side.Children.Add(new Border { Child = brand, CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 0, 8),
                                                   BorderBrush = edge, BorderThickness = new Thickness(2),
                                                   Background = new SolidColorBrush(Color.FromRgb(0x1A, 0x1F, 0x25)) });
                }
                var fileSp = new StackPanel();
                fileSp.Children.Add(_title); fileSp.Children.Add(_infoFile);
                side.Children.Add(FilIcons.Frame(fileSp, "#00C8E0", "what"));
                // à gauche, en haut de la vue 3D : dimensions (mm, cm, m) puis coût de l'impression
                _info.Margin = new Thickness(0, 0, 0, 6);
                var infoSp = new StackPanel(); infoSp.Children.Add(_info);
                // unité des dimensions : mm, cm ou m (retenue pour la prochaine fois)
                var unitRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
                unitRow.Children.Add(new TextBlock { Text = "Dimensions en :", Foreground = SubBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
                foreach (var un in new[] { "mm", "cm", "m" })
                {
                    string u0 = un;
                    var rb = new RadioButton { Content = un, GroupName = "unite", Foreground = Brushes.White, Margin = new Thickness(0, 0, 10, 0), IsChecked = _unit == un, VerticalAlignment = VerticalAlignment.Center };
                    rb.Checked += delegate { _unit = u0; SaveUnit(); UpdateInfoText(); };
                    unitRow.Children.Add(rb);
                }
                infoSp.Children.Add(unitRow);
                _leftInfo.Children.Add(FilIcons.Frame(infoSp, "#00C8E0", "what"));
            }
            _leftInfo.Children.Add(BuildDussPanel());
            _leftInfo.Children.Add(BuildCostBox());
            _leftInfo.Children.Add(BuildStockBox());
            _leftInfo.Children.Add(BuildOtherBox());
            side.Children.Add(BuildColorSection());
            side.Children.Add(_thumbBorder);
            side.Children.Add(new TextBlock { Text = "Objets", Foreground = new SolidColorBrush(Color.FromRgb(0x9A, 0xA3, 0xAE)), Margin = new Thickness(0, 4, 0, 2) });
            side.Children.Add(_objects);
            DockPanel.SetDock(sideBorder, Dock.Right);
            root.Children.Add(sideBorder);

            // Vue 3D
            var viewBorder = new Border { CornerRadius = new CornerRadius(8), Margin = new Thickness(10, 0, 10, 10), ClipToBounds = true };
            viewBorder.Background = new LinearGradientBrush(Color.FromRgb(0x3A, 0x41, 0x4B), Color.FromRgb(0x16, 0x19, 0x1D), 90);
            _viewHost.Children.Add(_viewport);
            // calque photo : la photo par-dessus la vue, en transparence, pour y aligner le modèle
            _photoLayer.Stretch = Stretch.Uniform; _photoLayer.IsHitTestVisible = false; _photoLayer.Visibility = Visibility.Collapsed; _photoLayer.Opacity = 0.5;
            _viewHost.Children.Add(_photoLayer);
            _overlay.Foreground = new SolidColorBrush(Color.FromRgb(0xC9, 0xCE, 0xD6)); _overlay.FontSize = 18; _overlay.TextAlignment = TextAlignment.Center;
            _overlay.HorizontalAlignment = HorizontalAlignment.Center; _overlay.VerticalAlignment = VerticalAlignment.Center; _overlay.IsHitTestVisible = false;
            _viewHost.Children.Add(_overlay);
            _dropHint.Child = _dropText;
            _dropText.Foreground = Brushes.White; _dropText.FontSize = 17; _dropText.TextAlignment = TextAlignment.Center; _dropText.TextWrapping = TextWrapping.Wrap;
            _dropHint.Background = new SolidColorBrush(Color.FromArgb(0xD8, 0x1F, 0x4E, 0x79)); _dropHint.BorderBrush = new SolidColorBrush(Color.FromRgb(0x5B, 0xA7, 0xE6));
            _dropHint.BorderThickness = new Thickness(2); _dropHint.CornerRadius = new CornerRadius(10); _dropHint.Padding = new Thickness(24, 16, 24, 16);
            _dropHint.MaxWidth = 560; _dropHint.HorizontalAlignment = HorizontalAlignment.Center; _dropHint.VerticalAlignment = VerticalAlignment.Center;
            _dropHint.IsHitTestVisible = false; _dropHint.Visibility = Visibility.Collapsed;
            _viewHost.Children.Add(_dropHint);
            _viewHost.Children.Add(BuildPhotoBar());
            // dimensions et coût : en haut à gauche, par-dessus la vue (un clic dessus ne tourne pas le modèle)
            // barre du cadre, comme une fenêtre : glisser pour déplacer, — pour réduire, ▢ pour agrandir
            var ovHead = new DockPanel { Background = new SolidColorBrush(Color.FromRgb(0x2B, 0x31, 0x39)), Cursor = Cursors.SizeAll, Margin = new Thickness(0, 0, 0, 4),
                                         ToolTip = "Glisse cette barre pour déplacer le cadre ; — pour le réduire, ▢ pour l'agrandir ou le remettre" };
            var ovMax = new Button { Content = "▢", Width = 24, Padding = new Thickness(0), Margin = new Thickness(2, 1, 1, 1), ToolTip = "Agrandir / remettre" };
            var ovMin = new Button { Content = "—", Width = 24, Padding = new Thickness(0), Margin = new Thickness(2, 1, 0, 1), ToolTip = "Réduire" };
            DockPanel.SetDock(ovMax, Dock.Right); DockPanel.SetDock(ovMin, Dock.Right);
            ovHead.Children.Add(ovMax); ovHead.Children.Add(ovMin);
            ovHead.Children.Add(new TextBlock { Text = "✥ Dimensions et coût de l'impression", Foreground = SubBrush, FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) });
            var ovBody = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(ovHead, Dock.Top); ovBody.Children.Add(ovHead); ovBody.Children.Add(_leftInfo);
            var leftScroll = new ScrollViewer { Content = new Border { Child = ovBody, Background = new SolidColorBrush(Color.FromArgb(0xE6, 0x1D, 0x22, 0x29)), CornerRadius = new CornerRadius(10), Padding = new Thickness(4) }, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Width = 345,
                                                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(8, 8, 0, 8) };
            leftScroll.MouseDown += (s0, e0) => e0.Handled = true;
            leftScroll.MouseUp += (s0, e0) => e0.Handled = true;
            leftScroll.MouseWheel += (s0, e0) => e0.Handled = true;
            ovMin.Click += delegate { _leftInfo.Visibility = Visibility.Collapsed; };
            ovMax.Click += delegate
            {
                if (_leftInfo.Visibility != Visibility.Visible) _leftInfo.Visibility = Visibility.Visible;
                else leftScroll.Width = leftScroll.Width > 400 ? 345 : 470;
            };
            Point? ovDrag = null; var ovStart = new Thickness();
            ovHead.MouseLeftButtonDown += (s1, e1) => { ovDrag = e1.GetPosition(_viewHost); ovStart = leftScroll.Margin; ovHead.CaptureMouse(); e1.Handled = true; };
            ovHead.MouseMove += (s1, e1) =>
            {
                if (ovDrag == null) return;
                var ovP = e1.GetPosition(_viewHost);
                double ovX = Math.Max(0, Math.Min(_viewHost.ActualWidth - 80, ovStart.Left + ovP.X - ovDrag.Value.X));
                double ovY = Math.Max(0, Math.Min(_viewHost.ActualHeight - 30, ovStart.Top + ovP.Y - ovDrag.Value.Y));
                leftScroll.Margin = new Thickness(ovX, ovY, 0, 8);
            };
            ovHead.MouseLeftButtonUp += (s1, e1) => { if (ovDrag == null) return; ovDrag = null; ovHead.ReleaseMouseCapture(); };
            _viewHost.Children.Add(leftScroll);
            _cursorCanvas.Children.Add(_brushCursor);
            _viewHost.Children.Add(_cursorCanvas);
            _viewHost.MouseLeave += delegate { _brushCursor.Visibility = Visibility.Collapsed; };
            _viewHost.Background = Brushes.Transparent;
            viewBorder.Child = _viewHost;
            root.Children.Add(viewBorder);

            _viewHost.MouseDown += OnMouseDown;
            _viewHost.MouseUp += OnMouseUp;
            _viewHost.MouseMove += OnMouseMove;
            _viewHost.MouseWheel += OnWheel;
            return root;
        }

        void SetupScene()
        {
            _camera.FieldOfView = 35;
            _camera.NearPlaneDistance = 0.5;
            _camera.FarPlaneDistance = 1e6;
            _camera.UpDirection = new Vector3D(0, 0, 1);
            _viewport.Camera = _camera;
            var lights = new Model3DGroup();
            lights.Children.Add(new AmbientLight(Color.FromRgb(70, 70, 76)));
            lights.Children.Add(_key);
            lights.Children.Add(_fill);
            _viewport.Children.Add(new ModelVisual3D { Content = lights });
            _viewport.Children.Add(_plateVisual);
            _viewport.Children.Add(_modelVisual);
            _strokeVisual.Content = _strokeGroup;
            _viewport.Children.Add(_strokeVisual);
            RenderOptions.SetEdgeMode(_viewport, EdgeMode.Unspecified);
        }

        void ShowOverlay(string text) { _overlay.Text = text; _overlay.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible; }

        // ------------------------------------------------------------------ chargement
        sealed class LoadResult
        {
            public MeshModel Model;
            public List<Tuple<MeshGeometry3D, Color>> Parts;
            public Dictionary<MeshGeometry3D, int[]> Map = new Dictionary<MeshGeometry3D, int[]>();
            public double MinX, MinY, MinZ, MaxX, MaxY, MaxZ, Volume;
            public BitmapImage Thumb;
            public long Bytes; public double Seconds;
        }

        void LoadFile(string path)
        {
            if (!File.Exists(path)) { ShowOverlay("Fichier introuvable :\n" + path); return; }
            if (PhotoExtensions.Contains(Path.GetExtension(path).ToLowerInvariant()))
            {
                try { OpenPlate(DecodeImage(File.ReadAllBytes(path)), Path.GetFileName(path)); }
                catch (Exception ex) { MessageBox.Show(this, "Image illisible : " + ex.Message, "Mr Duss"); }
                return;
            }
            _file = path;
            Title = Path.GetFileName(path) + " — Mr Duss";
            _title.Text = Path.GetFileName(path);
            _info.Text = "Chargement…";
            _status.Text = path;
            ShowOverlay("Chargement…");
            Mouse.OverrideCursor = Cursors.AppStarting;
            var sw = Stopwatch.StartNew();
            Task.Run(() =>
            {
                var r = new LoadResult();
                r.Bytes = new FileInfo(path).Length;
                r.Model = MeshModel.Load(path);
                float a, b, c, d, e, f;
                r.Model.GetBounds(out a, out b, out c, out d, out e, out f);
                r.MinX = a; r.MinY = b; r.MinZ = c; r.MaxX = d; r.MaxY = e; r.MaxZ = f;
                r.Volume = r.Model.ComputeVolume();
                r.Parts = BuildGeometry(r.Model, r.Model.C, r.Map);
                if (r.Model.EmbeddedThumbnail != null)
                {
                    try
                    {
                        var bi = new BitmapImage();
                        bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.StreamSource = new MemoryStream(r.Model.EmbeddedThumbnail); bi.EndInit(); bi.Freeze();
                        r.Thumb = bi;
                    }
                    catch { }
                }
                r.Seconds = sw.Elapsed.TotalSeconds;
                return r;
            }).ContinueWith(t =>
            {
                Mouse.OverrideCursor = null;
                if (t.IsFaulted)
                {
                    var ex = t.Exception.InnerException ?? t.Exception;
                    _loadNote = null;
                    ShowOverlay("Impossible de lire ce fichier :\n" + ex.Message);
                    _info.Text = ""; _infoFile.Text = "";
                    _modelVisual.Content = null;
                    if (_capture != null) Close();
                    return;
                }
                OnLoaded(t.Result);
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        static List<Tuple<MeshGeometry3D, Color>> BuildGeometry(MeshModel m, int[] colors, Dictionary<MeshGeometry3D, int[]> map)
        {
            var groups = new Dictionary<int, List<int>>();
            for (int t = 0; t < m.TriangleCount; t++)
            {
                List<int> l;
                if (!groups.TryGetValue(colors[t], out l)) { l = new List<int>(); groups[colors[t]] = l; }
                l.Add(t);
            }
            var result = new List<Tuple<MeshGeometry3D, Color>>();
            foreach (var kv in groups)
            {
                var pos = new Point3DCollection(kv.Value.Count * 3);
                var nor = new Vector3DCollection(kv.Value.Count * 3);
                var v = m.V;
                foreach (int t in kv.Value)
                {
                    int o = t * 9;
                    var p0 = new Point3D(v[o], v[o + 1], v[o + 2]);
                    var p1 = new Point3D(v[o + 3], v[o + 4], v[o + 5]);
                    var p2 = new Point3D(v[o + 6], v[o + 7], v[o + 8]);
                    var n = Vector3D.CrossProduct(p1 - p0, p2 - p0);
                    if (n.LengthSquared > 0) n.Normalize();
                    pos.Add(p0); pos.Add(p1); pos.Add(p2);
                    nor.Add(n); nor.Add(n); nor.Add(n);
                }
                pos.Freeze(); nor.Freeze();
                var g = new MeshGeometry3D { Positions = pos, Normals = nor };
                g.Freeze();
                if (map != null) map[g] = kv.Value.ToArray();
                int c = kv.Key;
                result.Add(Tuple.Create(g, Color.FromRgb((byte)(c >> 16), (byte)(c >> 8), (byte)c)));
            }
            return result;
        }

        void OnLoaded(LoadResult r)
        {
            var m = r.Model;
            _parts = r.Parts;
            _partTris = r.Map;
            _hasColors = m.HasColors;
            _model = m;
            ResetColorState();
            _colorBar.Visibility = _hasColors ? Visibility.Collapsed : Visibility.Visible;
            ApplyMaterials();
            _center = new Point3D((r.MinX + r.MaxX) / 2, (r.MinY + r.MaxY) / 2, (r.MinZ + r.MaxZ) / 2);
            double dx = r.MaxX - r.MinX, dy = r.MaxY - r.MinY, dz = r.MaxZ - r.MinZ;
            _radius = Math.Max(0.5, Math.Sqrt(dx * dx + dy * dy + dz * dz) / 2);
            _minZ = (float)r.MinZ;
            _plateSize = Math.Max(dx, dy);
            _plateCx = _center.X; _plateCy = _center.Y;
            UpdatePlate();
            _defaultPitch = SoftRenderer.PitchFor(m) > 30 ? SoftRenderer.PitchFor(m) : 28;
            SetView(-55, _defaultPitch);
            ShowOverlay(m.TriangleCount == 0 ? "Aucun triangle dans ce fichier" : null);

            var ci = CultureInfo.GetCultureInfo("fr-FR");
            string vol = r.Volume > 0 ? string.Format(ci, "{0:N2} cm³  (≈ {1:N0} g de PLA si plein)", r.Volume / 1000, r.Volume / 1000 * 1.24) : "—";
            _infoDims = new[] { dx, dy, dz };
            _infoHead = string.Format(ci, "Format : {0}\nTaille du fichier : {1}\n", m.Format, FormatBytes(r.Bytes, ci));
            _infoTail = string.Format(ci, "\nTriangles : {0:N0}\nObjets : {1}\nVolume : {2}\nChargé en {3:N2} s", m.TriangleCount, Math.Max(1, m.ObjectCount), vol, r.Seconds);
            UpdateInfoText();
            _objects.Items.Clear();
            foreach (var n in m.ObjectNames) _objects.Items.Add(n);
            if (m.ObjectNames.Count == 0) _objects.Items.Add(Path.GetFileNameWithoutExtension(_file));
            _thumb.Source = r.Thumb;
            _thumbBorder.Visibility = r.Thumb != null ? Visibility.Visible : Visibility.Collapsed;
            _status.Text = _loadNote ?? _file;
            _loadNote = null;
            if (_autoOrigin == _file) { _autoOrigin = null; if (_capture == null) AddOriginSchemes(); }

            if (_capture != null && CaptureMachine != null)
            {
                // test : machine choisie sans rien enregistrer dans machines.json
                var mm = _machines.FirstOrDefault(x => x.Name == CaptureMachine);
                if (mm != null)
                {
                    if (CaptureOff > 0 && CaptureOff <= mm.Spools.Count) mm.Spools[CaptureOff - 1].Off = true;   // en mémoire seulement
                    _fillingMachines = true; _machineCombo.SelectedItem = mm; _mixing.IsChecked = true; _fillingMachines = false; RefreshSpoolStrip();
                }
            }
            if (_capture != null && CapturePhoto != null) { _useAi.IsChecked = false; TestPhoto(); }
            else if (_capture != null && CapturePaint) { _useAi.IsChecked = false; TogglePaint(); }
            else if (_capture != null && CaptureSimulated != null) { _useAi.IsChecked = false; ProposeColors(); }
            else if (_capture != null && CaptureWithColors && Environment.GetEnvironmentVariable("MRDUSS_TEST_DEGRADES") != null)
            {
                // test : --propose avec MRDUSS_TEST_DEGRADES="2,3,4" → fenêtre des bobines capturée, puis dégradés
                _useAi.IsChecked = false;
                try { _gradSizes = Environment.GetEnvironmentVariable("MRDUSS_TEST_DEGRADES").Split(',').Select(x => int.Parse(x.Trim())).ToList(); } catch { }
                AddGradientSchemes(true);
            }
            else if (_capture != null && CaptureWithColors) { _useAi.IsChecked = false; if (CaptureOrigin) AddOriginSchemes(); else ProposeColors(); }
            else if (_capture != null && DemoDir != null) { _useAi.IsChecked = false; Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(StartDemo)); }
            else if (_capture != null)
                Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(SaveCaptureAndClose));
        }

        public static bool CaptureWithColors;   // test : --capture ... --propose
        public static bool CaptureOrigin;       // test : --capture ... --propose-origine
        public static bool CapturePaint;        // test : --capture ... --peindre (coups de pinceau simulés)
        public static string CaptureDecal, CaptureDecalMode;   // test : --capture sortie.png modèle --autocollant image.png forme|plat|fin (fin = affiné puis forme)
        public static string CaptureMachine;    // test : --machine-test "<nom>"
        public static string CaptureSend;       // test : --envoi-test "machine 1;machine 2" (envoi à plusieurs imprimantes, slicers non lancés)
        readonly List<string> _testOpened = new List<string>();
        bool _paintTested;

        /// <summary>Test : quelques coups de pinceau simulés (peau, cheveux, bobine), puis capture et compte rendu texte.</summary>
        void TestPaint()
        {
            var log = new List<string>();
            try
            {
                // points de l'écran qui touchent le modèle (grille de 24 px)
                var hits = new List<Point>();
                for (double y = 12; y < _viewport.ActualHeight; y += 24)
                    for (double x = 12; x < _viewport.ActualWidth; x += 24)
                        if (HitTriangle(new Point(x, y)) >= 0) hits.Add(new Point(x, y));
                log.Add("points touchant le modèle : " + hits.Count + " ; applyingScheme=" + _applyingScheme + " ; current=" + (_current != null) + " ; seg=" + (_seg != null));
                if (hits.Count < 3) throw new InvalidOperationException("modèle introuvable à l'écran");
                double mx = hits.Average(q => q.X), my = hits.Average(q => q.Y);
                Func<double, double, Point> near = (px, py) => hits.OrderBy(q => (q.X - px) * (q.X - px) + (q.Y - py) * (q.Y - py)).First();
                double top = hits.Min(q => q.Y), bottom = hits.Max(q => q.Y);
                if (CaptureDecal != null)
                {
                    _tool = "decal"; RefreshPaintPanel();
                    if (CaptureDecalMode == "fin")
                    {
                        var sm = _model.Subdivided(); var sg = Segmentation.Build(sm, 30);
                        int n0 = _model.TriangleCount; var l4 = new byte[n0 * 4];
                        for (int i = 0; i < n0; i++) for (int k = 0; k < 4; k++) l4[i * 4 + k] = _current.Labels[i];
                        _current.Labels = l4; _model = sm; _seg = sg; _undo.Clear(); _redo.Clear(); var mp = new Dictionary<MeshGeometry3D, int[]>(); _parts = BuildGeometry(sm, TriangleColors(_current, ShowEstimate), mp); _partTris = mp; ApplyMaterials();
                        log.Add("affiné : " + n0 + " → " + sm.TriangleCount);
                    }
                    SetDecalImage(DecodeImage(File.ReadAllBytes(CaptureDecal)), Path.GetFileName(CaptureDecal));
                    _decalMode.SelectedIndex = CaptureDecalMode == "plat" ? 1 : 0;
                    _decalSize.Value = Math.Round(_seg.Diag * 0.55);
                    Point3D hd; int td = HitTriangle(near(mx, my), out hd);
                    if (CaptureDecalMode == "precis" && td >= 0)
                    {
                        // comme un clic : triangles redécoupés autour du logo (≈ 100 sur la largeur), puis pose
                        var swr = System.Diagnostics.Stopwatch.StartNew();
                        double dw = _decalSize.Value; int n0 = _model.TriangleCount; int[] pr;
                        var sm = _model.RefinedTo(Math.Max(0.15, dw / 100), hd.X, hd.Y, hd.Z, dw * 0.9, Math.Max(n0, 2500000), out pr);
                        if (pr != null)
                        {
                            var lr = new byte[pr.Length]; for (int i = 0; i < pr.Length; i++) lr[i] = _current.Labels[pr[i]];
                            int tt = td; double bd = double.MaxValue;
                            for (int i = 0; i < pr.Length; i++)
                            {
                                if (pr[i] != td) continue; int o = i * 9;
                                double dx = (sm.V[o] + sm.V[o + 3] + sm.V[o + 6]) / 3 - hd.X, dy = (sm.V[o + 1] + sm.V[o + 4] + sm.V[o + 7]) / 3 - hd.Y, dz = (sm.V[o + 2] + sm.V[o + 5] + sm.V[o + 8]) / 3 - hd.Z;
                                if (dx * dx + dy * dy + dz * dz < bd) { bd = dx * dx + dy * dy + dz * dz; tt = i; }
                            }
                            td = tt; _current.Labels = lr; _model = sm; _seg = Segmentation.Build(sm, 30); _undo.Clear(); _redo.Clear();
                            var mp = new Dictionary<MeshGeometry3D, int[]>(); _parts = BuildGeometry(sm, TriangleColors(_current, ShowEstimate), mp); _partTris = mp; ApplyMaterials();
                        }
                        log.Add("précis : " + n0 + " → " + _model.TriangleCount + " triangles en " + swr.ElapsedMilliseconds + " ms");
                    }
                    var swd = System.Diagnostics.Stopwatch.StartNew();
                    PlaceDecal(td, hd, true);
                    log.Add("autocollant " + CaptureDecalMode + " (" + swd.ElapsedMilliseconds + " ms) : " + _decalInfo.Text);
                    goto decalDone;
                }
                var skin = ColorAdvisor.NaturalTints.First(c => c.Name == "Peau claire");
                var hair = ColorAdvisor.NaturalTints.First(c => c.Name == "Cheveux châtains");
                _brushSize.Value = 6;
                _tool = "brush"; _paintColor = new PaintChoice { IsTarget = true, Target = skin.Rgb, Name = skin.Name };
                var p0 = near(mx, my);
                BeginStroke(p0);
                log.Add("pinceau peau : painting=" + _painting + " triangles=" + (_stroke != null ? _stroke.Count : -1));
                for (int k = 1; k <= 6; k++) ContinueStroke(near(p0.X + k * 10, p0.Y + k * 3));
                log.Add("après glissé : triangles=" + (_stroke != null ? _stroke.Count : -1) + " calques=" + _strokeModels.Count);
                if (_painting) EndStroke();
                _tool = "region"; _paintColor = new PaintChoice { IsTarget = true, Target = hair.Rgb, Name = hair.Name };
                BeginStroke(near(mx, top + (bottom - top) * 0.15));
                var m = CurrentMachine;
                if (m != null) { _tool = "zone"; _paintColor = new PaintChoice { Spool = 1, Name = m.Spools[1].Name }; BeginStroke(near(mx, top + (bottom - top) * 0.85)); }
                // crayon, fusain, estompe, aérographe : un trait chacun, à des hauteurs différentes
                var outils = new[] { "pencil", "charcoal", "blend", "airbrush" };
                var teintes = new[] { 0x1A1A1A, 0x6B3E26, 0xE8B89A, 0xC0392B };
                for (int k0 = 0; k0 < outils.Length; k0++)
                {
                    _tool = outils[k0]; _toolMm.Clear(); ApplyToolSize();
                    if (_tool == "blend" || _tool == "airbrush") SetBrushMm(_seg.Diag * 0.06);
                    if (_tool == "charcoal") SetBrushMm(_seg.Diag * 0.04);
                    _paintColor = new PaintChoice { IsTarget = true, Target = teintes[k0], Name = "Essai " + _tool };
                    var q0 = near(mx - 40, top + (bottom - top) * (0.3 + 0.13 * k0));
                    int pal0 = _current.Palette.Count;
                    BeginStroke(q0);
                    for (int k = 1; k <= 8; k++) ContinueStroke(near(q0.X + k * 10, q0.Y + (k % 2) * 2));
                    log.Add(_tool + " (rayon " + BrushRadius.ToString("0.0", CultureInfo.InvariantCulture) + " mm) : triangles=" + (_stroke != null ? _stroke.Count : -1) +
                            " couleurs ajoutées=" + (_current.Palette.Count - pal0) + " calques=" + _strokeModels.Count);
                    if (_painting) EndStroke();
                }
                // autocollant : image d'essai (rouge | bleu, bande noire en biais), posée en épousant la forme, puis à plat, puis de nouveau
                {
                    int dw = 120, dh = 60; var dpx = new int[dw * dh];
                    for (int y = 0; y < dh; y++)
                        for (int x = 0; x < dw; x++)
                            dpx[y * dw + x] = Math.Abs(x - y * 2) < 8 ? unchecked((int)0xFF111111) : x < dw / 2 ? unchecked((int)0xFFD32F2F) : unchecked((int)0xFF1565C0);
                    _tool = "decal"; RefreshPaintPanel();
                    SetDecalImage(ImageOps.ToBitmap(dpx, dw, dh), "essai");
                    var q1 = near(mx, top + (bottom - top) * 0.5);
                    Point3D h1; int t1 = HitTriangle(q1, out h1);
                    _decalSize.Value = Math.Round(_seg.Diag * 0.25);
                    var sw0 = System.Diagnostics.Stopwatch.StartNew();
                    PlaceDecal(t1, h1, true);
                    log.Add("autocollant (forme, " + sw0.ElapsedMilliseconds + " ms) : " + _decalInfo.Text);
                    _decalMode.SelectedIndex = 1; PlaceDecal(t1, h1, false);
                    log.Add("autocollant (à plat) : " + _decalInfo.Text);
                    _decalMode.SelectedIndex = 0; PlaceDecal(t1, h1, false);
                    var sw1 = System.Diagnostics.Stopwatch.StartNew();
                    var sm = _model.Subdivided(); var sg = Segmentation.Build(sm, 30);
                    log.Add("affinage : " + _model.TriangleCount + " → " + sm.TriangleCount + " triangles en " + sw1.ElapsedMilliseconds + " ms ; arêtes libres " +
                            (_seg.Adj != null ? _seg.Adj.Count(a => a < 0) : -1) + " → " + (sg.Adj != null ? sg.Adj.Count(a => a < 0) : -1));
                    foreach (var rq in new[] { Tuple.Create(_seg.Diag / 250, 0.0, "partout Diag/250"), Tuple.Create(_seg.Diag * 0.25 / 100, _seg.Diag * 0.25 * 0.9, "autour du logo") })
                    {
                        var sw2 = System.Diagnostics.Stopwatch.StartNew(); int[] pr2;
                        var rm = _model.RefinedTo(Math.Max(0.15, rq.Item1), h1.X, h1.Y, h1.Z, rq.Item2, Math.Max(_model.TriangleCount, 2500000), out pr2);
                        long tr = sw2.ElapsedMilliseconds; var rg = Segmentation.Build(rm, 30);
                        log.Add("affinage ciblé " + rq.Item3 + " (arête max " + rq.Item1.ToString("0.00", CultureInfo.InvariantCulture) + " mm) : " + _model.TriangleCount + " → " + rm.TriangleCount +
                                " triangles en " + tr + " ms (+ découpage " + (sw2.ElapsedMilliseconds - tr) + " ms) ; arêtes libres " +
                                (_seg.Adj != null ? _seg.Adj.Count(a => a < 0) : -1) + " → " + (rg.Adj != null ? rg.Adj.Count(a => a < 0) : -1) +
                                " ; volume " + _model.ComputeVolume().ToString("0", CultureInfo.InvariantCulture) + " → " + rm.ComputeVolume().ToString("0", CultureInfo.InvariantCulture));
                    }
                }
                log.Add("annulations possibles : " + _undo.Count);
                {
                    Func<string> sig = () => _current == null ? "origine" : _current.Labels.Select((b, i) => (long)b * (i % 977 + 1)).Sum().ToString();
                    string s0 = sig(); int u0 = _undo.Count;
                    Undo(); string s1 = sig(); int u1 = _undo.Count, r1 = _redo.Count;
                    Redo(); string s2 = sig();
                    log.Add("annuler/rétablir : annuler " + u0 + "→" + u1 + " (rétablir " + r1 + ") ; changé après annuler : " + (s1 != s0) + " ; revenu après rétablir : " + (s2 == s0) +
                            " ; boutons : annuler " + _btnUndo.IsEnabled + ", rétablir " + _btnRedo.IsEnabled);
                }
                log.Add("machine : " + (m != null ? m.Name : "(aucune)") + " ; mélanges : " + Mixing + " ; mode : " + (_current.Mixed ? "mélanges" : _current.Slots ? "bobines" : "libre"));
                var used = MachineStore.UsedSlots(_current);
                for (int i = 0; i < _current.Palette.Count; i++)
                    log.Add((used.Contains(i) ? "  utilisée " : "  inutilisée ") + i + " : " + (i < _current.ColorNames.Count ? _current.ColorNames[i] : "") + " voulue " +
                            ColorExport.Hex(Shown(_current, i, false)) + " estimée " + ColorExport.Hex(_current.Palette[i]) +
                            (_current.Recipes != null && i < _current.Recipes.Count ? " = " + _current.Recipes[i] : ""));
            }
            catch (Exception ex) { log.Add("ERREUR : " + ex); }
            decalDone:
            File.WriteAllText(Path.ChangeExtension(_capture, ".txt"), string.Join("\r\n", log), System.Text.Encoding.UTF8);
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
            timer.Tick += delegate
            {
                timer.Stop(); RefreshPaintPanel();
                _paintBox.BringIntoView();
                // le guide Full Spectrum, capturé à part
                var g = ShowFsGuide();
                Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
                {
                    try
                    {
                        var el = (FrameworkElement)((ScrollViewer)g.Content).Content;
                        el.Measure(new Size(g.ActualWidth - 20, double.PositiveInfinity));
                        el.Arrange(new Rect(el.DesiredSize));
                        var rtb = new RenderTargetBitmap((int)el.ActualWidth, (int)el.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                        var dv = new DrawingVisual();
                        using (var dc = dv.RenderOpen()) { dc.DrawRectangle(g.Background, null, new Rect(0, 0, el.ActualWidth, el.ActualHeight)); dc.DrawRectangle(new VisualBrush(el), null, new Rect(0, 0, el.ActualWidth, el.ActualHeight)); }
                        rtb.Render(dv);
                        var enc = new PngBitmapEncoder();
                        enc.Frames.Add(BitmapFrame.Create(rtb));
                        using (var fs = File.Create(Path.ChangeExtension(_capture, ".guide.png"))) enc.Save(fs);
                    }
                    catch (Exception ex) { File.AppendAllText(Path.ChangeExtension(_capture, ".txt"), "\r\nERREUR guide : " + ex); }
                    g.Close();
                    SaveCaptureAndClose();
                }));
            };
            timer.Start();
        }

        static string FormatBytes(long b, CultureInfo ci)
        {
            if (b > 1 << 20) return string.Format(ci, "{0:N1} Mo", b / 1048576.0);
            return string.Format(ci, "{0:N0} Ko", Math.Max(1, b / 1024));
        }

        void ApplyMaterials()
        {
            var group = new Model3DGroup();
            foreach (var p in _parts)
            {
                var color = _hasColors ? p.Item2 : _monoColor;
                var mat = new MaterialGroup();
                mat.Children.Add(new DiffuseMaterial(new SolidColorBrush(color)));
                mat.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)), 40));
                var back = new DiffuseMaterial(new SolidColorBrush(Color.FromRgb((byte)(color.R * 0.6), (byte)(color.G * 0.6), (byte)(color.B * 0.6))));
                var gm = new GeometryModel3D(p.Item1, mat) { BackMaterial = back };
                gm.Freeze();
                group.Children.Add(gm);
            }
            group.Freeze();
            _modelVisual.Content = group;
        }

        double _plateSize, _plateCx, _plateCy;
        void UpdatePlate()
        {
            if (!_showPlate || _parts.Count == 0) { _plateVisual.Content = null; return; }
            double size = Math.Max(60, Math.Ceiling(_plateSize * 1.4 / 10) * 10);
            double step = size > 600 ? 50 : 10;
            double x0 = _plateCx - size / 2, y0 = _plateCy - size / 2, z = _minZ - 0.05;
            var plate = new MeshGeometry3D();
            AddQuad(plate, x0, y0, x0 + size, y0 + size, z);
            var grid = new MeshGeometry3D();
            double w = Math.Max(0.15, size / 900);
            for (double s = 0; s <= size + 1e-6; s += step)
            {
                AddQuad(grid, x0 + s - w, y0, x0 + s + w, y0 + size, z + 0.02);
                AddQuad(grid, x0, y0 + s - w, x0 + size, y0 + s + w, z + 0.02);
            }
            var g = new Model3DGroup();
            var plateMat = new DiffuseMaterial(new SolidColorBrush(Color.FromArgb(200, 0x4A, 0x52, 0x5E)));
            g.Children.Add(new GeometryModel3D(plate, plateMat) { BackMaterial = plateMat });
            var gridMat = new EmissiveMaterial(new SolidColorBrush(Color.FromArgb(110, 0xA0, 0xAA, 0xB8)));
            var gridGroup = new MaterialGroup(); gridGroup.Children.Add(new DiffuseMaterial(Brushes.Black)); gridGroup.Children.Add(gridMat);
            g.Children.Add(new GeometryModel3D(grid, gridGroup) { BackMaterial = gridGroup });
            g.Freeze();
            _plateVisual.Content = g;
        }

        static void AddQuad(MeshGeometry3D m, double x0, double y0, double x1, double y1, double z)
        {
            int i = m.Positions.Count;
            m.Positions.Add(new Point3D(x0, y0, z)); m.Positions.Add(new Point3D(x1, y0, z));
            m.Positions.Add(new Point3D(x1, y1, z)); m.Positions.Add(new Point3D(x0, y1, z));
            m.TriangleIndices.Add(i); m.TriangleIndices.Add(i + 1); m.TriangleIndices.Add(i + 2);
            m.TriangleIndices.Add(i); m.TriangleIndices.Add(i + 2); m.TriangleIndices.Add(i + 3);
        }

        // ------------------------------------------------------------------ caméra
        void SetView(double yaw, double pitch) { _yaw = yaw; _pitch = pitch; _pan = new Vector3D(); FitDistance(); UpdateCamera(); }
        void FitView() { _pan = new Vector3D(); FitDistance(); UpdateCamera(); }
        void FitDistance() { _dist = _radius / Math.Sin(_camera.FieldOfView * Math.PI / 360) * 1.12; }

        void UpdateCamera()
        {
            double y = _yaw * Math.PI / 180, p = _pitch * Math.PI / 180;
            var off = new Vector3D(Math.Cos(p) * Math.Cos(y), Math.Cos(p) * Math.Sin(y), Math.Sin(p)) * _dist;
            var target = _center + _pan;
            _camera.Position = target + off;
            var look = -off; look.Normalize();
            _camera.LookDirection = look * _dist;
            _camera.UpDirection = Math.Abs(_pitch) > 88.5 ? new Vector3D(-Math.Cos(y), -Math.Sin(y), 0) * Math.Sign(_pitch) : new Vector3D(0, 0, 1);
            _camera.NearPlaneDistance = Math.Max(0.01, _dist / 1000);
            _camera.FarPlaneDistance = _dist * 20 + _radius * 20;
            var right = Vector3D.CrossProduct(look, _camera.UpDirection); right.Normalize();
            var up = Vector3D.CrossProduct(right, look); up.Normalize();
            _key.Direction = look - right * 0.55 - up * 0.65;
            _fill.Direction = look + right * 0.8 + up * 0.2;
        }

        void OnMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (_paintMode)
            {
                if (e.ChangedButton == MouseButton.Left && (Keyboard.Modifiers & ModifierKeys.Alt) == 0)
                {
                    if (_current != null && _seg != null)
                    {
                        var pt = e.GetPosition(_viewport);
                        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) Pipette(pt); else BeginStroke(pt);
                    }
                    e.Handled = true;
                    return;
                }
                if (e.ChangedButton == MouseButton.Right || (e.ChangedButton == MouseButton.Left))
                {
                    _lastMouse = e.GetPosition(_viewHost); _rotating = true; _viewHost.CaptureMouse(); e.Handled = true; return;
                }
            }
            if (e.ChangedButton == MouseButton.Left && _current != null && (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) != 0)
            {
                PaintAt(e.GetPosition(_viewport), (Keyboard.Modifiers & ModifierKeys.Shift) != 0);
                e.Handled = true;
                return;
            }
            if (e.ClickCount == 2 && e.ChangedButton == MouseButton.Left) { FitView(); return; }
            _lastMouse = e.GetPosition(_viewHost);
            if (e.ChangedButton == MouseButton.Left) _rotating = true;
            else if (e.ChangedButton == MouseButton.Right || e.ChangedButton == MouseButton.Middle) _panning = true;
            _viewHost.CaptureMouse();
        }

        void OnMouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_painting) EndStroke();
            _rotating = _panning = false;
            _viewHost.ReleaseMouseCapture();
        }

        void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (_paintMode) MoveBrushCursor(e.GetPosition(_viewHost));
            if (_painting) { ContinueStroke(e.GetPosition(_viewport)); return; }
            if (!_rotating && !_panning) return;
            var pos = e.GetPosition(_viewHost);
            var d = pos - _lastMouse;
            _lastMouse = pos;
            if (_rotating)
            {
                _yaw -= d.X * 0.45;
                _pitch = Math.Max(-89.5, Math.Min(89.5, _pitch + d.Y * 0.45));
            }
            else
            {
                var look = _camera.LookDirection; look.Normalize();
                var right = Vector3D.CrossProduct(look, _camera.UpDirection); right.Normalize();
                var up = Vector3D.CrossProduct(right, look); up.Normalize();
                double h = Math.Max(1, _viewHost.ActualHeight);
                double unitsPerPixel = 2 * _dist * Math.Tan(_camera.FieldOfView * Math.PI / 360) / h;
                _pan += (-right * d.X + up * d.Y) * unitsPerPixel;
            }
            UpdateCamera();
        }

        void OnWheel(object sender, MouseWheelEventArgs e)
        {
            _dist *= e.Delta > 0 ? 0.88 : 1 / 0.88;
            _dist = Math.Max(_radius * 0.05, Math.Min(_radius * 60, _dist));
            UpdateCamera();
            if (_paintMode) MoveBrushCursor(e.GetPosition(_viewHost));
        }

        void OnKey(object sender, KeyEventArgs e)
        {
            if (e.OriginalSource is TextBox) return;
            if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control) { if (Clipboard.ContainsImage()) { PasteRefImage(); e.Handled = true; } return; }
            // annuler / rétablir : partout, pas seulement en peinture
            if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control) { Undo(); e.Handled = true; return; }
            if ((e.Key == Key.Y && Keyboard.Modifiers == ModifierKeys.Control) || (e.Key == Key.Z && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))) { Redo(); e.Handled = true; return; }
            if (_paintMode)
            {
                if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control) { Undo(); e.Handled = true; return; }
                if (e.Key == Key.Escape) { TogglePaint(); e.Handled = true; return; }
                if (e.Key == Key.OemOpenBrackets || e.Key == Key.Subtract || e.Key == Key.OemMinus) { _brushSize.Value = Math.Max(_brushSize.Minimum, _brushSize.Value / 1.25); e.Handled = true; return; }
                if (e.Key == Key.Oem6 || e.Key == Key.Add || e.Key == Key.OemPlus) { _brushSize.Value = Math.Min(_brushSize.Maximum, _brushSize.Value * 1.25); e.Handled = true; return; }
                // 1 à 9 : filament n° (comme dans le slicer)
                int num = e.Key >= Key.D1 && e.Key <= Key.D9 ? e.Key - Key.D1 + 1 : e.Key >= Key.NumPad1 && e.Key <= Key.NumPad9 ? e.Key - Key.NumPad1 + 1 : 0;
                if (num > 0 && (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt)) == 0) { SelectFilamentNumber(num); e.Handled = true; return; }
                // pas de changement de fichier pendant la peinture (on perdrait le travail)
                if (e.Key == Key.Left || e.Key == Key.Right || e.Key == Key.PageUp || e.Key == Key.PageDown) { e.Handled = true; return; }
            }
            if (e.Key == Key.O && Keyboard.Modifiers == ModifierKeys.Control) OpenDialog();
            else if (e.Key == Key.Left || e.Key == Key.PageUp) Navigate(-1);
            else if (e.Key == Key.Right || e.Key == Key.PageDown) Navigate(1);
            else if (e.Key == Key.F || e.Key == Key.Home) FitView();
            else if (e.Key == Key.P) { _showPlate = !_showPlate; UpdatePlate(); }
            else if (e.Key == Key.D1 || e.Key == Key.NumPad1) SetView(-55, _defaultPitch);
            else if (e.Key == Key.D2 || e.Key == Key.NumPad2) SetView(-90, 0);
            else if (e.Key == Key.D3 || e.Key == Key.NumPad3) SetView(-90, 89);
            else if (e.Key == Key.D4 || e.Key == Key.NumPad4) SetView(0, 0);
            else if (e.Key == Key.D5 || e.Key == Key.NumPad5) SetView(90, 15);
            else if (e.Key == Key.Escape) { if (_photoBar != null && _photoBar.Visibility == Visibility.Visible) ClosePhoto(); else Close(); }
        }

        // ------------------------------------------------------------------ fichiers
        void OpenDialog()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Modèles 3D (*.stl;*.3mf;*.zip)|*.stl;*.3mf;*.zip|Image → plaque (JPEG, PNG, SVG, RAW…)|*.svg;*.jpg;*.jpeg;*.png;*.webp;*.bmp;*.heic;*.tif;*.tiff;*.cr2;*.cr3;*.nef;*.arw;*.dng|Tous les fichiers (*.*)|*.*" };
            if (_file != null) dlg.InitialDirectory = Path.GetDirectoryName(_file);
            if (dlg.ShowDialog(this) != true) return;
            if (IsZip(dlg.FileName))
            {
                try { DropFiles(new[] { dlg.FileName }); }
                catch (Exception ex) { DropMessage("Impossible d'ouvrir l'archive : " + ex.Message); }
            }
            else LoadFile(dlg.FileName);
        }

        // ------------------------------------------------------------------ glisser-déposer
        static bool IsModel(string p) { return Extensions.Contains(Path.GetExtension(p).ToLowerInvariant()); }
        static bool IsZip(string p) { return string.Equals(Path.GetExtension(p), ".zip", StringComparison.OrdinalIgnoreCase); }

        /// <summary>Ce que contient le glisser, sans rien lire : texte affiché pendant le glisser, et si on peut lâcher.</summary>
        string DropLabel(IDataObject d, out bool ok)
        {
            ok = false;
            try
            {
                var files = d.GetDataPresent(DataFormats.FileDrop) ? d.GetData(DataFormats.FileDrop) as string[] : null;
                if (files != null && files.Length > 0)
                {
                    string m = files.FirstOrDefault(IsModel);
                    if (m != null) { ok = true; return "Lâche pour ouvrir « " + Path.GetFileName(m) + " »" + (files.Length > 1 ? "\n(" + files.Length + " fichiers : ← → pour passer de l'un à l'autre)" : ""); }
                    string z = files.FirstOrDefault(IsZip);
                    if (z != null) { ok = true; return "Lâche pour ouvrir les modèles de l'archive « " + Path.GetFileName(z) + " »"; }
                    string dir = files.FirstOrDefault(Directory.Exists);
                    if (dir != null) { ok = true; return "Lâche pour ouvrir les modèles du dossier « " + Path.GetFileName(dir.TrimEnd('\\')) + " »"; }
                    return "Mr Duss ouvre les fichiers STL et 3MF (ou un .zip, un dossier qui en contient).\n« " + Path.GetFileName(files[0]) + " » n'en fait pas partie.";
                }
                var names = VirtualFiles(d);
                if (names.Count > 0)
                {
                    var v = names.FirstOrDefault(n => IsModel(n.Item1) || IsZip(n.Item1));
                    if (v != null) { ok = true; return "Lâche pour ouvrir « " + Path.GetFileName(v.Item1) + " »"; }
                    return "Mr Duss ouvre les fichiers STL et 3MF : « " + Path.GetFileName(names[0].Item1) + " » n'en est pas un.";
                }
            }
            catch { }
            return "Mr Duss ouvre les fichiers STL et 3MF.\nCe que tu glisses n'est pas un fichier (lien, texte…) : enregistre-le d'abord sur le PC.";
        }

        void OnDragOver(object sender, DragEventArgs e)
        {
            bool ok;
            _dropText.Text = DropLabel(e.Data, out ok);
            _dropHint.Background = new SolidColorBrush(ok ? Color.FromArgb(0xD8, 0x1F, 0x4E, 0x79) : Color.FromArgb(0xD8, 0x5A, 0x2A, 0x22));
            _dropHint.BorderBrush = new SolidColorBrush(ok ? Color.FromRgb(0x5B, 0xA7, 0xE6) : Color.FromRgb(0xE0, 0x7A, 0x5F));
            _dropHint.Visibility = Visibility.Visible;
            e.Effects = ok ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        }

        void OnDrop(object sender, DragEventArgs e)
        {
            _dropHint.Visibility = Visibility.Collapsed;
            e.Handled = true;
            bool ok;
            string label = DropLabel(e.Data, out ok);
            if (!ok) { DropMessage(label); return; }
            try
            {
                var files = e.Data.GetDataPresent(DataFormats.FileDrop) ? e.Data.GetData(DataFormats.FileDrop) as string[] : null;
                if (files != null && files.Length > 0) { DropFiles(files); return; }
                // fichiers « virtuels » : glissés depuis un .zip ouvert dans l'Explorateur, une pièce jointe…
                var names = VirtualFiles(e.Data);
                string dir = DropFolder("glissé");
                var got = new List<string>();
                for (int i = 0; i < names.Count; i++)
                {
                    if (!IsModel(names[i].Item1) && !IsZip(names[i].Item1)) continue;
                    byte[] data = VirtualContents(e.Data, i, names[i].Item2);
                    if (data == null || data.Length == 0) continue;
                    string p = UniquePath(dir, Path.GetFileName(names[i].Item1));
                    File.WriteAllBytes(p, data);
                    got.Add(p);
                }
                if (got.Count == 0) { DropMessage("Impossible de lire le fichier glissé. Copie-le d'abord dans un dossier (ou ouvre-le avec « Ouvrir… »)."); return; }
                DropFiles(got.ToArray());
            }
            catch (Exception ex) { DropMessage("Impossible d'ouvrir ce qui a été déposé : " + ex.Message); }
        }

        void DropFiles(string[] files)
        {
            var models = new List<string>();
            string from = null;
            foreach (var f in files)
            {
                if (IsModel(f) && File.Exists(f)) models.Add(f);
                else if (IsZip(f) && File.Exists(f)) { var x = ModelsFromZip(f); if (x.Count > 0 && from == null) from = "archive « " + Path.GetFileName(f) + " »"; models.AddRange(x); }
                else if (Directory.Exists(f)) { var x = ModelsInFolder(f); if (x.Count > 0 && from == null) from = "dossier « " + Path.GetFileName(f.TrimEnd('\\')) + " »"; models.AddRange(x); }
            }
            if (models.Count > 0)
            {
                // un .3mf d'abord (il garde couleurs et pièces), sinon le premier
                string first = models.FirstOrDefault(m => m.EndsWith(".3mf", StringComparison.OrdinalIgnoreCase)) ?? models[0];
                _loadNote = from != null || models.Count > 1
                    ? (from != null ? "Ouvert depuis l'" + from + " : " : "") + models.Count + " modèle" + (models.Count > 1 ? "s — ← → pour passer de l'un à l'autre." : ".") +
                      (from != null && from.StartsWith("archive") ? "  (copie temporaire : bouton « Dossier » pour la voir)" : "")
                    : null;
                LoadFile(first);
                return;
            }
            DropMessage(files.Any(IsZip) ? "Cette archive ne contient aucun fichier STL ou 3MF." : files.Any(Directory.Exists) ? "Ce dossier ne contient aucun fichier STL ou 3MF." : "Rien à ouvrir dans ce qui a été déposé.");
        }

        /// <summary>Test sans écran : ce que donnerait le dépôt de ces chemins (archives, dossiers), et le décodage des fichiers virtuels.</summary>
        internal static string TestDrop(string[] paths)
        {
            var o = new System.Text.StringBuilder();
            foreach (var p in paths)
            {
                try
                {
                    if (IsZip(p)) { var l = ModelsFromZip(p); o.AppendLine("ZIP " + Path.GetFileName(p) + " : " + l.Count + " modèle(s) " + string.Join(" | ", l.Select(x => Path.GetFileName(x) + " " + new FileInfo(x).Length + " o"))); }
                    else if (Directory.Exists(p)) { var l = ModelsInFolder(p); o.AppendLine("DOSSIER " + p + " : " + l.Count + " modèle(s), premier : " + (l.Count > 0 ? Path.GetFileName(l[0]) : "-")); }
                    else o.AppendLine((IsModel(p) ? "MODÈLE " : "REFUSÉ ") + Path.GetFileName(p));
                }
                catch (Exception ex) { o.AppendLine("ÉCHEC " + Path.GetFileName(p) + " : " + ex.Message); }
            }
            // fichiers virtuels : descripteur fabriqué comme celui de l'Explorateur (2 fichiers)
            try
            {
                var desc = new byte[4 + 2 * 592];
                BitConverter.GetBytes(2).CopyTo(desc, 0);
                string[] names = { "Modèle\\Dragon é.3mf", "lisez-moi.txt" };
                for (int i = 0; i < 2; i++)
                {
                    int s = 4 + i * 592;
                    BitConverter.GetBytes(0x40u).CopyTo(desc, s);
                    BitConverter.GetBytes(0u).CopyTo(desc, s + 64);
                    BitConverter.GetBytes((uint)(1234 + i)).CopyTo(desc, s + 68);
                    System.Text.Encoding.Unicode.GetBytes(names[i]).CopyTo(desc, s + 72);
                }
                var d = new DataObject();
                d.SetData("FileGroupDescriptorW", new MemoryStream(desc));
                var v = VirtualFiles(d);
                o.AppendLine("VIRTUELS : " + string.Join(" | ", v.Select(x => x.Item1 + " (" + x.Item2 + " o)")));
            }
            catch (Exception ex) { o.AppendLine("ÉCHEC virtuels : " + ex.Message); }
            return o.ToString();
        }

        void DropMessage(string msg)
        {
            if (_file == null) ShowOverlay(msg);
            else MessageBox.Show(this, msg, "Mr Duss", MessageBoxButton.OK, MessageBoxImage.Information);
        }


        static string DropFolder(string name)
        {
            string dir = Path.Combine(Path.GetTempPath(), "MrDuss", "depots", SafeName(name) + " " + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
            Directory.CreateDirectory(dir);
            return dir;
        }

        static string UniquePath(string dir, string name)
        {
            string p = Path.Combine(dir, SafeName(Path.GetFileNameWithoutExtension(name)) + Path.GetExtension(name));
            for (int k = 2; File.Exists(p); k++) p = Path.Combine(dir, SafeName(Path.GetFileNameWithoutExtension(name)) + " (" + k + ")" + Path.GetExtension(name));
            return p;
        }

        /// <summary>Copie les STL / 3MF d'une archive .zip dans un dossier temporaire (sans les sous-dossiers) et renvoie leurs chemins.</summary>
        static List<string> ModelsFromZip(string zip)
        {
            var list = new List<string>();
            using (var za = System.IO.Compression.ZipFile.OpenRead(zip))
            {
                var entries = za.Entries.Where(en => !string.IsNullOrEmpty(en.Name) && IsModel(en.Name) && en.FullName.IndexOf("__MACOSX", StringComparison.OrdinalIgnoreCase) < 0)
                                        .OrderBy(en => en.FullName, StringComparer.CurrentCultureIgnoreCase).ToList();
                if (entries.Count == 0) return list;
                string dir = DropFolder(Path.GetFileNameWithoutExtension(zip));
                long total = 0;
                foreach (var en in entries)
                {
                    total += en.Length;
                    if (total > 4L * 1024 * 1024 * 1024) break;   // garde-fou : 4 Go au plus
                    string p = UniquePath(dir, en.Name);
                    using (var s = en.Open()) using (var o = File.Create(p)) s.CopyTo(o);
                    list.Add(p);
                }
            }
            return list;
        }

        /// <summary>Les STL / 3MF d'un dossier, ou à défaut de ses sous-dossiers (2 niveaux).</summary>
        static List<string> ModelsInFolder(string dir)
        {
            for (int depth = 0; depth <= 2; depth++)
            {
                try
                {
                    IEnumerable<string> dirs = new[] { dir };
                    for (int k = 0; k < depth; k++) dirs = dirs.SelectMany(x => { try { return Directory.GetDirectories(x); } catch { return new string[0]; } }).ToList();
                    var found = dirs.SelectMany(x => { try { return Directory.GetFiles(x); } catch { return new string[0]; } })
                                    .Where(IsModel).OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase).ToList();
                    if (found.Count > 0) return found;
                }
                catch { }
            }
            return new List<string>();
        }

        /// <summary>Noms (et tailles) des fichiers « virtuels » glissés (FileGroupDescriptorW) : depuis un .zip de l'Explorateur, une pièce jointe…</summary>
        static List<Tuple<string, long>> VirtualFiles(IDataObject d)
        {
            var list = new List<Tuple<string, long>>();
            try
            {
                if (!d.GetDataPresent("FileGroupDescriptorW")) return list;
                var ms = d.GetData("FileGroupDescriptorW") as MemoryStream;
                if (ms == null) return list;
                byte[] b = ms.ToArray();
                int n = BitConverter.ToInt32(b, 0);
                for (int i = 0; i < n && i < 500; i++)
                {
                    int start = 4 + i * 592;                       // FILEDESCRIPTORW = 592 octets
                    if (start + 592 > b.Length) break;
                    uint flags = BitConverter.ToUInt32(b, start);
                    long size = (flags & 0x40) != 0 ? ((long)BitConverter.ToUInt32(b, start + 64) << 32) | BitConverter.ToUInt32(b, start + 68) : -1;
                    string name = System.Text.Encoding.Unicode.GetString(b, start + 72, 520);
                    int z = name.IndexOf('\0'); if (z >= 0) name = name.Substring(0, z);
                    list.Add(Tuple.Create(name, size));
                }
            }
            catch { }
            return list;
        }

        [System.Runtime.InteropServices.DllImport("ole32.dll")] static extern void ReleaseStgMedium(ref System.Runtime.InteropServices.ComTypes.STGMEDIUM medium);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr h);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr h);
        [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern UIntPtr GlobalSize(IntPtr h);

        /// <summary>Contenu du fichier virtuel n° index (format « FileContents », en flux ou en mémoire).</summary>
        static byte[] VirtualContents(IDataObject d, int index, long size)
        {
            var com = d as System.Runtime.InteropServices.ComTypes.IDataObject;
            if (com == null) return null;
            var fmt = new System.Runtime.InteropServices.ComTypes.FORMATETC
            {
                cfFormat = (short)DataFormats.GetDataFormat("FileContents").Id,
                dwAspect = System.Runtime.InteropServices.ComTypes.DVASPECT.DVASPECT_CONTENT,
                lindex = index, ptd = IntPtr.Zero,
                tymed = System.Runtime.InteropServices.ComTypes.TYMED.TYMED_ISTREAM | System.Runtime.InteropServices.ComTypes.TYMED.TYMED_HGLOBAL
            };
            System.Runtime.InteropServices.ComTypes.STGMEDIUM med;
            com.GetData(ref fmt, out med);
            try
            {
                if (med.tymed == System.Runtime.InteropServices.ComTypes.TYMED.TYMED_ISTREAM)
                {
                    var st = (System.Runtime.InteropServices.ComTypes.IStream)System.Runtime.InteropServices.Marshal.GetObjectForIUnknown(med.unionmember);
                    var res = new MemoryStream();
                    var buf = new byte[1 << 16];
                    IntPtr pRead = System.Runtime.InteropServices.Marshal.AllocCoTaskMem(4);
                    try
                    {
                        while (true)
                        {
                            st.Read(buf, buf.Length, pRead);
                            int r = System.Runtime.InteropServices.Marshal.ReadInt32(pRead);
                            if (r <= 0) break;
                            res.Write(buf, 0, r);
                        }
                    }
                    finally { System.Runtime.InteropServices.Marshal.FreeCoTaskMem(pRead); System.Runtime.InteropServices.Marshal.ReleaseComObject(st); }
                    return res.ToArray();
                }
                if (med.tymed == System.Runtime.InteropServices.ComTypes.TYMED.TYMED_HGLOBAL)
                {
                    IntPtr p = GlobalLock(med.unionmember);
                    try
                    {
                        long len = (long)GlobalSize(med.unionmember).ToUInt64();
                        if (size >= 0 && size < len) len = size;
                        var b = new byte[len];
                        System.Runtime.InteropServices.Marshal.Copy(p, b, 0, (int)len);
                        return b;
                    }
                    finally { GlobalUnlock(med.unionmember); }
                }
                return null;
            }
            finally { ReleaseStgMedium(ref med); }
        }

        void Navigate(int dir)
        {
            if (_file == null) return;
            string folder = Path.GetDirectoryName(_file);
            List<string> list;
            try
            {
                list = Directory.EnumerateFiles(folder).Where(f => Extensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
                    .OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase).ToList();
            }
            catch { return; }
            if (list.Count < 2) return;
            int i = list.FindIndex(f => string.Equals(f, _file, StringComparison.OrdinalIgnoreCase));
            i = ((i < 0 ? 0 : i) + dir + list.Count) % list.Count;
            LoadFile(list[i]);
        }

        /// <summary>
        /// Menu des slicers installés sous le bouton : ★ = conseillé pour la machine choisie, coche = dernier choix
        /// pour cette machine (mémorisé). Les slicers de marque absents du PC sont signalés.
        /// </summary>
        void ChooseSlicer(FrameworkElement anchor, bool fileAsIs, Action<SlicerApp> go)
        {
            var list = Slicers.Installed();
            if (list.Count == 0)
            {
                MessageBox.Show(this, "Aucun slicer trouvé sur ce PC (Snapmaker Orca, OrcaSlicer, Anycubic Slicer Next, Flash Studio, Creality Print…).", "Mr Duss");
                return;
            }
            var mach = CurrentMachine;
            string mname = mach != null ? mach.Name : null;
            bool mixed = !fileAsIs && _current != null && _current.Mixed;
            var rec = Slicers.Default(mname, mixed);
            var last = Slicers.LastChoice(mname);
            var menu = new ContextMenu { PlacementTarget = anchor, Placement = PlacementMode.Bottom };
            menu.Items.Add(new MenuItem
            {
                Header = (fileAsIs ? "Ouvrir le fichier avec quel slicer ?" : "Imprimer avec quel slicer ?") + (mach != null ? "   (machine : " + mach.Name + ")" : ""),
                IsEnabled = false, FontWeight = FontWeights.SemiBold
            });
            var ordered = list.OrderBy(s => s == last ? 0 : s == rec ? 1 : 2).ThenBy(s => list.IndexOf(s)).ToList();
            foreach (var s in ordered)
            {
                var sl = s;
                string note = SlicerNote(sl, fileAsIs, mixed, mach, sl == rec);
                var item = new MenuItem
                {
                    Header = (sl == rec ? "★ " : "") + sl.Name + (note.Length > 0 ? "   —  " + note : ""),
                    IsChecked = sl == last, FontWeight = sl == rec ? FontWeights.SemiBold : FontWeights.Normal, ToolTip = sl.Exe
                };
                item.Click += delegate { Slicers.Remember(mname, sl); go(sl); };
                menu.Items.Add(item);
            }
            // slicers de marque pas installés : on le dit, avec le slicer qui les remplace
            bool sep = false;
            foreach (var g in _machines.Where(m => m == CurrentMachine).GroupBy(m => Slicers.BrandOf(m.Name)))
            {
                if (g.Key.Length == 0 || list.Any(s => s.Brand == g.Key)) continue;
                string n = Slicers.BrandSlicerName(g.Key); if (n == null) continue;
                var alt = Slicers.Recommended(g.First().Name, false);
                if (!sep) { menu.Items.Add(new Separator()); sep = true; }
                menu.Items.Add(new MenuItem
                {
                    Header = n + " : pas installé sur ce PC (" + string.Join(", ", g.Select(m => m.Name)) + ")" + (alt != null ? " → utilise " + alt.Name : ""),
                    IsEnabled = false
                });
            }
            if (!fileAsIs && _machines.Count > 1)
            {
                menu.Items.Add(new Separator());
                var many = new MenuItem { Header = "Envoyer à plusieurs imprimantes…", ToolTip = "Coche les imprimantes : pour chacune, couleurs recalées sur ses bobines (et ses mélanges), 3MF ouvert dans son slicer" };
                many.Click += delegate { SendToMany(); };
                menu.Items.Add(many);
            }
            menu.IsOpen = true;
        }

        /// <summary>Ce que le slicer recevra, en quelques mots.</summary>
        string SlicerNote(SlicerApp s, bool fileAsIs, bool mixed, Machine mach, bool recommended)
        {
            var parts = new List<string>();
            if (recommended && mach != null && Slicers.BrandOf(mach.Name) == s.Brand) parts.Add("slicer de la marque");
            else if (recommended) parts.Add("conseillé");
            if (fileAsIs)
            {
                if (_model != null && _model.ProjectMixedColors.Count > 0 && !s.FullSpectrum) parts.Add("ne lit pas les mélanges Full Spectrum du fichier");
            }
            else if (mixed) parts.Add(s.MixFormat == "slots" ? "mélanges « Mixed Filament »" : s.FullSpectrum ? "mélanges Full Spectrum" : mach != null ? "chaque couleur → bobine la plus proche" : "vraies couleurs, à associer");
            else if (!s.ReadsPaint) parts.Add("en OBJ coloré");
            return string.Join(" · ", parts);
        }

        void OpenInSlicer(FrameworkElement anchor)
        {
            if (_file == null) return;
            ChooseSlicer(anchor, true, s =>
            {
                OpenFileInSlicer(_file, s);
                if (_colorStatus != null)
                    _colorStatus.Text = "Fichier ouvert tel quel dans " + s.Name + "." +
                        (_model != null && _model.ProjectMixedColors.Count > 0 && !s.FullSpectrum
                            ? "\n! Ce fichier contient des mélanges Full Spectrum (" + string.Join(", ", _model.ProjectMixedColors.Select(c => MachineStore.ColorWord(c))) +
                              ") que " + s.Name + " ne sait pas lire : ces zones y prendront un autre filament."
                            : "");
            });
        }

        void OpenFileInSlicer(string path, SlicerApp s)
        {
            if (s == null) s = Slicers.Default(CurrentMachine != null ? CurrentMachine.Name : null, false);
            if (s == null) { MessageBox.Show(this, "Aucun slicer trouvé sur ce PC.", "Mr Duss"); return; }
            if (_capture != null) { _testOpened.Add(s.Name + "  <-  " + path); return; }   // test : on note, sans lancer le slicer
            try { Process.Start(s.Exe, "\"" + path + "\""); }
            catch (Exception ex) { MessageBox.Show(this, "Impossible de lancer " + s.Name + " : " + ex.Message, "Mr Duss"); }
        }

        // ------------------------------------------------------------------ proposition de couleurs
        static readonly Brush SubBrush = new SolidColorBrush(Color.FromRgb(0x9A, 0xA3, 0xAE));
        bool _aiRunning, _applyBusy, _autoApplied, _edited;

        UIElement BuildColorSection()
        {
            var box = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            box.Children.Add(new TextBlock { Text = "Couleurs avant le slicer", Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 14, Margin = new Thickness(0, 2, 0, 6) });
            var mrow = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            mrow.Children.Add(new TextBlock { Text = "Machine :", Foreground = SubBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            // gros bouton à côté des pastilles des bobines : synchroniser avec le slicer et choisir les bobines
            var spoolLbl = new StackPanel { Orientation = Orientation.Horizontal };
            var spIco = FilIcons.Icon("spool", 26); spIco.Margin = new Thickness(0, 0, 6, 0); spoolLbl.Children.Add(spIco);
            spoolLbl.Children.Add(new TextBlock { Text = "Synchronisation\ndes bobines et choix", FontWeight = FontWeights.SemiBold, FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
            var spoolBtn = new Button { Content = spoolLbl, Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                                        BorderBrush = new SolidColorBrush(Color.FromRgb(0x3D, 0x8B, 0xFD)), BorderThickness = new Thickness(2),
                                        ToolTip = "Synchronisation des bobines et choix : relit les bobines chargées dans le slicer de la machine,\n" +
                                                  "et règle le nombre de bobines et la couleur de chaque filament, pour chaque imprimante." };
            _machineCombo.ToolTip = "Imprimante utilisée : les propositions n'utilisent que ses bobines (bobine 1 = filament 1 dans le slicer)";
            mrow.Children.Add(_machineCombo);
            box.Children.Add(mrow);
            _spoolStrip.Margin = new Thickness(0, 0, 0, 0); _spoolStrip.VerticalAlignment = VerticalAlignment.Center;
            var srow = new DockPanel { Margin = new Thickness(0, 2, 0, 6) };
            DockPanel.SetDock(spoolBtn, Dock.Right); srow.Children.Add(spoolBtn);
            srow.Children.Add(_spoolStrip);
            box.Children.Add(srow);
            _syncLine.Margin = new Thickness(0, 0, 0, 6);
            box.Children.Add(_syncLine);
            _mixing.Content = new TextBlock { Text = "Mélanges Full Spectrum : vraies couleurs de l'objet, obtenues en mélangeant les bobines", TextWrapping = TextWrapping.Wrap };
            _mixing.Foreground = new SolidColorBrush(Color.FromRgb(0xC9, 0xCE, 0xD6));
            _mixing.Margin = new Thickness(0, 0, 0, 4);
            _mixing.ToolTip = "Coché : Claude choisit les vraies couleurs de l'objet (marron, rose, beige…) et Mr Duss montre le mélange de bobines le plus proche.\n" +
                              "« Envoyer au slicer » : le slicer de l'imprimante (Snapmaker Orca, Anycubic Slicer Next, Flash Studio, OrcaSlicer) reçoit ces mélanges déjà créés,\n" +
                              "Décoché : uniquement les couleurs pures des bobines.";
            box.Children.Add(_mixing);
            _mixNote = new TextBlock { Foreground = SubBrush, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4), Visibility = Visibility.Collapsed,
                Text = "Mélanges Full Spectrum : il faut au moins 2 bobines en service sur cette imprimante. Ici, chaque couleur prend la bobine la plus proche." };
            box.Children.Add(_mixNote);
            _fsGuideLine = new TextBlock { Margin = new Thickness(22, 0, 0, 4), FontSize = 11, TextWrapping = TextWrapping.Wrap };
            var fsLink = new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run("Comment imprimer en Full Spectrum ? (guide + nuancier de test)"))
            { Foreground = new SolidColorBrush(Color.FromRgb(0x7F, 0xB8, 0xFF)), ToolTip = "Étapes dans le slicer de ton imprimante, bobines conseillées, teintes atteignables avec tes bobines, nuancier à imprimer" };
            fsLink.Click += delegate { WithSpoolsOfTheMoment(delegate { ShowFsGuide(); }); };
            _fsGuideLine.Inlines.Add(fsLink);
            box.Children.Add(_fsGuideLine);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            row.Children.Add(new TextBlock { Text = "Couleurs max :", ToolTip = "Nombre maximum de couleurs par proposition (1 à 30)", Foreground = SubBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            for (int i = 1; i <= 30; i++) _maxColors.Items.Add(i);
            _maxColors.SelectedItem = 6; _maxColors.Width = 52;
            row.Children.Add(_maxColors);
            box.Children.Add(row);
            _maxRow = row;
            bool mixingPref = true;
            try { _machines = MachineStore.Load(out _machineSel, out mixingPref); } catch { _machines = new List<Machine>(); _machineSel = null; }
            _mixing.IsChecked = mixingPref;
            FillMachineCombo();
            _machineCombo.SelectionChanged += delegate { if (!_fillingMachines) MachineChanged(); };
            Loaded += delegate { SyncCurrent(false); };
            RoutedEventHandler mixChanged = delegate
            {
                if (_fillingMachines) return;
                try { MachineStore.Save(_machines, _machineSel, _mixing.IsChecked == true); } catch { }
                RefreshSpoolStrip();
                ResnapSchemes();
                // passage en Full Spectrum : les bobines chargées en ce moment
                if (_mixing.IsChecked == true) SyncCurrent(false);
            };
            _mixing.Checked += mixChanged; _mixing.Unchecked += mixChanged;
            spoolBtn.Click += delegate { EditSpools(); };
            _useAi.Content = "Reconnaissance de l'objet par Claude (IA)";
            _useAi.Foreground = new SolidColorBrush(Color.FromRgb(0xC9, 0xCE, 0xD6));
            _useAi.IsChecked = true;
            _useAi.Margin = new Thickness(0, 2, 0, 2);
            _useAi.ToolTip = "Envoie à l'API Claude (Anthropic) des images du modèle et le nom du fichier pour reconnaître l'objet.\n" +
                             "Coût indicatif : 0,10 à 0,30 $ par proposition, facturé sur ton compte API.\n" +
                             "Sans clé API : propositions hors ligne d'après le nom et la forme.";
            box.Children.Add(_useAi);
            var keyLine = new TextBlock { Margin = new Thickness(22, 0, 0, 2), FontSize = 11 };
            var keyLink = new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run("Clé API Claude…"))
            { Foreground = new SolidColorBrush(Color.FromRgb(0x7F, 0xB8, 0xFF)), ToolTip = "Saisir, vérifier ou supprimer la clé API utilisée pour la reconnaissance" };
            keyLink.Click += delegate { KeyDialog.Ask(this); };
            keyLine.Inlines.Add(keyLink);
            box.Children.Add(keyLine);
            _btnPropose = Btn("Proposer des couleurs", "Lit d'abord les bobines chargées en ce moment dans l'imprimante choisie,\n" +
                "puis découpe virtuellement le modèle en zones et propose plusieurs mises en couleur avec ces bobines.\n" +
                "Pendant que Claude réfléchit, tu peux peindre et tout le reste ; ce bouton devient « Arrêter Claude ».",
                delegate { if (_claudeRunning) StopAi(); else WithSpoolsOfTheMoment(ProposeColors); });
            _btnPropose.Margin = new Thickness(0, 6, 0, 8); _btnPropose.Padding = new Thickness(10, 8, 10, 8);
            _btnPropose.Background = new SolidColorBrush(Color.FromRgb(0x1F, 0x6F, 0xB2)); _btnPropose.FontWeight = FontWeights.SemiBold;
            box.Children.Add(_btnPropose);
            var quick = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 6) };
            _btnOrigin = Btn("Couleurs d'origine",
                "Reprend les couleurs du fichier (3MF peint ou coloré) comme proposition, à envoyer au slicer.\n" +
                "Avec « Mélanges Full Spectrum », Mr Duss montre le mélange de bobines de chaque couleur et Orca les recrée.",
                delegate { AddOriginSchemes(); });
            _btnGradient = Btn("Dégradés Full Spectrum",
                "Propose des dégradés entre les bobines que tu choisis : 2, 3, 4 bobines ou plus (100 %, 85/15, 70/30… 100 %).\n" +
                "Nombre de paliers = « Couleurs max par proposition ». Nécessite une machine et les mélanges Full Spectrum.",
                delegate { WithSpoolsOfTheMoment(() => AddGradientSchemes(true)); });
            var btnRange = Btn("Gamme Full Spectrum…",
                "Toutes les teintes que tes bobines donnent ensemble en Full Spectrum (1, 2, 3, 4 bobines ou plus), rangées par familles,\n" +
                "avec ma sélection, ce qui est impossible et la bobine à ajouter. Essaie aussi d'autres bobines sans rien changer.\n" +
                "« Proposer ces saveurs » recolore le modèle uniquement avec des teintes de la gamme.",
                delegate { if (_rangeWin != null && _rangeWin.IsLoaded) ShowFsRange(); else WithSpoolsOfTheMoment(ShowFsRange); });
            _btnOrigin.Margin = new Thickness(0, 0, 3, 5); _btnGradient.Margin = new Thickness(3, 0, 0, 5); btnRange.Margin = new Thickness(0, 0, 3, 5);
            quick.Children.Add(_btnOrigin); quick.Children.Add(_btnGradient); quick.Children.Add(btnRange);
            _btnPaint = Btn("Peindre au pinceau",
                "Peins le modèle toi-même avec les couleurs de tes bobines (et, sur une Snapmaker U1, les mélanges Full Spectrum :\n" +
                "peau, cheveux, yeux…). Pinceau, zone, même couleur, pièce entière ; Ctrl+Z pour annuler.", delegate { TogglePaint(); });
            _btnRefImage = Btn("Image de référence ▾",
                "Une photo ou une capture de l'objet en couleurs (site du créateur, personnage…) :\n" +
                "Claude reproduit ses couleurs, et ses couleurs principales sont proposées au pinceau.", (o, e) => RefImageMenu((FrameworkElement)o));
            _btnPhoto = Btn("Calquer une photo ▾",
                "Pose une photo de l'objet par-dessus la vue 3D : tu alignes le modèle dessus (tourner, déplacer, zoomer),\n" +
                "puis chaque partie visible prend la couleur de la photo à sa place (yeux, truffe, collier…).\n" +
                "Le dos et le dessous prolongent les couleurs voisines. Photo : celle du dossier du modèle, du fichier 3MF, une image gardée, ou une autre.",
                (o, e) => PhotoMenu((FrameworkElement)o));
            _btnPaint.Content = PaintLabel("Peinture artistique : peignez vous-même");
            _btnPaint.Margin = new Thickness(3, 0, 0, 5); _btnRefImage.Margin = new Thickness(0, 0, 3, 5); _btnPhoto.Margin = new Thickness(3, 0, 0, 5);
            foreach (var qb in new[] { _btnOrigin, _btnGradient, btnRange, _btnPaint, _btnRefImage, _btnPhoto }) qb.Padding = new Thickness(6, 6, 6, 6);
            quick.Children.Add(_btnPaint); quick.Children.Add(_btnRefImage); quick.Children.Add(_btnPhoto);
            _btnUndo = Btn("↶ Annuler", "Revenir en arrière : annule la dernière opération de couleurs\n(proposition choisie, coup de pinceau, calque photo, retour à l'origine…). Ctrl+Z", delegate { Undo(); });
            _btnRedo = Btn("↷ Rétablir", "Revenir en avant : refait l'opération que tu viens d'annuler. Ctrl+Y", delegate { Redo(); });
            _btnUndo.Margin = new Thickness(0, 0, 3, 5); _btnRedo.Margin = new Thickness(3, 0, 0, 5);
            _btnUndo.Padding = _btnRedo.Padding = new Thickness(6, 4, 6, 4);
            quick.Children.Add(_btnUndo); quick.Children.Add(_btnRedo);
            var btnZero = Btn("Tout remettre à zéro", "Arrête tout ce qui tourne (calcul, Claude), vide la liste des propositions\n" +
                "et remet les couleurs d'origine du fichier : tous les boutons redeviennent utilisables.\n(« Annuler » peut encore revenir en arrière.)", delegate { ResetAll(); });
            btnZero.Margin = new Thickness(0, 0, 3, 5); btnZero.Padding = new Thickness(6, 4, 6, 4);
            btnZero.Content = FilIcons.Label("stop", "Tout remettre à zéro");
            quick.Children.Add(btnZero);
            var btnWhat = Btn("C'est quoi ?", "Dis à Mr Duss ce qu'est l'objet (tasse, cheval, voiture…) : il propose les bonnes couleurs,\n" +
                "même hors ligne (ce qu'il connaît, une image à côté du fichier ou sur Wikipédia), et s'en souvient pour ce fichier.", delegate { AskWhatItIs(); });
            btnWhat.Margin = new Thickness(0, 0, 3, 5); btnWhat.Padding = new Thickness(6, 4, 6, 4);
            quick.Children.Add(btnWhat);
            // peinture 3D couleur et lithophanie : un clic, on choisit la photo, et elle s'ouvre directement dans la fenêtre « Plaque image »
            var btnHue = Btn("Peinture 3D couleur", "Choisis une photo : elle devient une plaque en couches de couleurs, à regarder de face\n" +
                "(en couleur, en gris ou en noir et blanc), avec les couleurs de tes bobines et la découpe à la taille du plateau.", null);
            btnHue.Click += delegate { PaintOrPlate(btnHue); };
            var btnLitho = Btn("Lithophanie", "Choisis une photo : elle devient une plaque fine à poser devant une lumière ;\n" +
                "c'est l'épaisseur qui fait l'image (noir et blanc, ou en couleur).", delegate { ImportForPlate(3); });
            btnHue.Margin = new Thickness(3, 0, 0, 5); btnLitho.Margin = new Thickness(0, 0, 3, 5);
            btnHue.Padding = btnLitho.Padding = new Thickness(6, 4, 6, 4);
            quick.Children.Add(btnHue); quick.Children.Add(btnLitho);
            var btnText = Btn("Texte sur l'objet", "Tape un texte (« I love you »…), choisis la police, gras, italique et la couleur :\n" +
                "il se pose en couleur sur l'objet, puis tu le déplaces, l'agrandis et le tournes avec le cadre à poignées.", delegate { TextDecal(); });
            btnText.Margin = new Thickness(0, 0, 3, 5); btnText.Padding = new Thickness(6, 4, 6, 4);
            btnText.Content = FilIcons.Label("text", "Texte sur l'objet");
            quick.Children.Add(btnText);
            var btnLogic = Btn("Couleur définie logiquement", "Des couleurs qui ont du sens : d'après le nom (« mushroom » = champignon), la forme\n" +
                "(chapeau, toit, feuillage, tronc), les petits détails (porte, fenêtres), et ta photo ou une image trouvée sur Internet.", delegate { LogicalColors(); });
            btnLogic.Margin = new Thickness(0, 0, 3, 5); btnLogic.Padding = new Thickness(6, 6, 6, 6);
            btnLogic.Content = FilIcons.Label("idea", "Couleur logique");
            btnLogic.ToolTip = "Couleur définie logiquement : " + btnLogic.ToolTip;
            var btnLogo = Btn("Logo sur l'objet", "Pose un logo (image) sur l'objet : en couleurs, ou d'une seule couleur choisie parmi tes bobines\n" +
                "ou toute ta gamme Full Spectrum. Ensuite : cadre à poignées, pinceau, et relief si tu veux.", delegate { LogoDecal(); });
            btnLogo.Margin = new Thickness(0, 0, 3, 5); btnLogo.Padding = new Thickness(6, 4, 6, 4);
            btnLogo.Content = FilIcons.Label("decal", "Logo sur l'objet");
            quick.Children.Add(btnLogo);
            // petites icônes en filament sur chaque bouton
            _btnOrigin.Content = FilIcons.Label("origin", "Couleurs d'origine");
            _btnGradient.Content = FilIcons.Label("gradient", "30 dégradés (artistique)");
            // les 4 façons de colorer, côte à côte : logique (Proposer), 30 dégradés, couleur unique, art libre
            var btnUnique = Btn("Couleur unique", "Tout l'objet d'une seule couleur, de la tête aux pieds : tout noir, tout rouge, tout bleu…\nou une teinte mélangée de ta gamme Full Spectrum. Pas de trait noir en bas.",
                delegate { WithSpoolsOfTheMoment(AddUniqueSchemes); });
            var btnArt = Btn("Art libre", "Les teintes de ta gamme mélangées comme elles veulent et dans le sens qu'elles veulent :\n" +
                "bandes, vagues, damier, rayons, taches, spirale. Idéal pour un pot, un vase, une déco.", delegate { WithSpoolsOfTheMoment(AddArtSchemes); });
            btnUnique.Margin = new Thickness(3, 0, 0, 5); btnArt.Margin = new Thickness(0, 0, 3, 5);
            var btnClosest = Btn("Couleurs proches", "Les couleurs les plus ressemblantes : chaque couleur du modèle (peinture 3D couleur, lithophanie, 3MF peint)\n" +
                "ou de l'image de référence, et la plus proche que tes bobines donnent, seules ou mélangées en Full Spectrum.\n" +
                "Mr Duss dit aussi quelle bobine changer pour s'en rapprocher encore.", delegate { WithSpoolsOfTheMoment(ShowClosestColors); });
            btnClosest.Margin = new Thickness(3, 0, 0, 5); btnClosest.Padding = new Thickness(6, 6, 6, 6);
            btnClosest.Content = FilIcons.Label("range", "Couleurs proches");
            btnUnique.Padding = btnArt.Padding = new Thickness(6, 6, 6, 6);
            btnUnique.Content = FilIcons.Label("unique", "Couleur unique");
            btnArt.Content = FilIcons.Label("art", "Art libre");
            // Couleurs d'origine | 30 dégradés / Couleur logique | Couleur unique / Art libre | Couleurs ressemblantes
            quick.Children.Insert(2, btnLogic); quick.Children.Insert(3, btnUnique); quick.Children.Insert(4, btnArt); quick.Children.Insert(5, btnClosest);
            {
                // bouton important : plus grand, entouré de rouge, avec un petit pictogramme « vers le slicer »
                var top = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
                var ri = FilIcons.Icon("range", 26); ri.Margin = new Thickness(0, 0, 6, 0);
                top.Children.Add(ri);
                top.Children.Add(new TextBlock { Text = "Gamme Full Spectrum", FontSize = 14, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center });
                var sub = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) };
                var si = FilIcons.Icon("send", 14); si.Margin = new Thickness(0, 0, 4, 0);
                sub.Children.Add(si);
                sub.Children.Add(new TextBlock { Text = "couleurs à transférer au slicer", FontSize = 11, Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xC8, 0xC8)), VerticalAlignment = VerticalAlignment.Center });
                var all = new StackPanel(); all.Children.Add(top); all.Children.Add(sub);
                btnRange.Content = all;
                btnRange.BorderBrush = new SolidColorBrush(Color.FromRgb(0xE5, 0x1C, 0x23)); btnRange.BorderThickness = new Thickness(3);
                btnRange.Background = new SolidColorBrush(Color.FromRgb(0x4A, 0x16, 0x1A));
                btnRange.Padding = new Thickness(6, 8, 6, 8);
                btnRange.ToolTip = "La gamme de couleurs Full Spectrum de tes bobines.\n" +
                                   "C'est elle qu'on importe dans le slicer : ses couleurs y arrivent comme filaments supplémentaires.";
            }
            _btnPhoto.Content = FilIcons.Label("photo", "Calquer une photo ▾");
            _btnUndo.Content = FilIcons.Label("undo", "Annuler");
            _btnRedo.Content = FilIcons.Label("redo", "Rétablir");
            btnWhat.Content = FilIcons.Label("what", "C'est quoi ?");
            btnHue.Content = FilIcons.Label("hueforge", "Peinture 3D couleur");
            btnLitho.Content = FilIcons.Label("litho", "Lithophanie");
            _btnGradient.Content = FilIcons.Label("gradient", "30 dégradés");
            // la gamme Full Spectrum prend toute la largeur, à sa place dans la grille (sans agrandir les autres boutons)
            int ri0 = quick.Children.IndexOf(btnRange);
            var quick2 = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2, Margin = new Thickness(0, 0, 0, 6) };
            var after = new List<UIElement>();
            for (int qi = ri0 + 1; qi < quick.Children.Count; qi++) after.Add(quick.Children[qi]);
            foreach (var el in after) quick.Children.Remove(el);
            quick.Children.Remove(btnRange);
            if (quick.Children.Count % 2 == 1) { var last = quick.Children[quick.Children.Count - 1]; quick.Children.Remove(last); after.Insert(0, last); }
            foreach (var el in after) quick2.Children.Add(el);
            quick.Margin = new Thickness(0, 0, 0, 0);
            btnRange.Margin = new Thickness(0, 0, 0, 5); btnRange.HorizontalAlignment = HorizontalAlignment.Stretch;
            box.Children.Add(quick);
            box.Children.Add(btnRange);
            box.Children.Add(quick2);
            box.Children.Add(_refThumb);
            _paintPanel.Margin = new Thickness(0);
            _paintBox = new Border
            {
                Child = _paintPanel, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(8),
                CornerRadius = new CornerRadius(6), Background = new SolidColorBrush(Color.FromRgb(0x1D, 0x22, 0x29)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x1F, 0x6F, 0xB2)), BorderThickness = new Thickness(1)
            };
            box.Children.Add(_paintBox);
            _colorStatus.Foreground = new SolidColorBrush(Color.FromRgb(0xC9, 0xCE, 0xD6)); _colorStatus.TextWrapping = TextWrapping.Wrap; _colorStatus.Margin = new Thickness(0, 0, 0, 6);
            _colorStatus.Margin = new Thickness(0);
            box.Children.Add(new Border { Child = _colorStatus, Background = new SolidColorBrush(Color.FromRgb(0x1D, 0x22, 0x29)), CornerRadius = new CornerRadius(6), Padding = new Thickness(9, 7, 9, 7), Margin = new Thickness(0, 0, 0, 8),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x33, 0x3A, 0x44)), BorderThickness = new Thickness(1) });
            // durée et coût estimés par imprimante (après chaque envoi d'un projet au slicer)
            {
                var eh = new DockPanel();
                var prix = new Button { Content = "Prix…", Padding = new Thickness(8, 1, 8, 1), Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Top,
                                        ToolTip = "Prix du kWh, du kilo de filament et puissance moyenne de chaque imprimante" };
                prix.Click += delegate { EditCosts(); };
                DockPanel.SetDock(prix, Dock.Right);
                eh.Children.Add(prix);
                _estimateText.Foreground = new SolidColorBrush(Color.FromRgb(0xC9, 0xCE, 0xD6)); _estimateText.TextWrapping = TextWrapping.Wrap;
                eh.Children.Add(_estimateText);
                _estimateBox.Children.Add(eh);
                _estimateBox.Margin = new Thickness(0, 0, 0, 6);
                _estimateBox.Visibility = Visibility.Collapsed;
                box.Children.Add(_estimateBox);
            }

            var pal = new StackPanel();
            pal.Children.Add(new TextBlock { Text = "Palette de la proposition affichée", Foreground = SubBrush, Margin = new Thickness(0, 2, 0, 4) });
            pal.Children.Add(_palettePanel);
            _paletteHint.Foreground = SubBrush; _paletteHint.TextWrapping = TextWrapping.Wrap; _paletteHint.FontSize = 11; _paletteHint.Margin = new Thickness(0, 4, 0, 6);
            pal.Children.Add(_paletteHint);
            _showEstimate = new CheckBox
            {
                Content = new TextBlock { Text = "Voir le rendu estimé avec mes bobines (sinon : les vraies couleurs voulues)", TextWrapping = TextWrapping.Wrap, Foreground = SubBrush, FontSize = 11 },
                Margin = new Thickness(0, 0, 0, 6), Visibility = Visibility.Collapsed,
                ToolTip = "Les couleurs marquées « ! » ne sont pas vraiment atteignables avec les bobines chargées : le rendu estimé montre ce que donnerait le mélange."
            };
            _showEstimate.Checked += delegate { if (_current != null && !_applyBusy) { RebuildFromCurrent(); RefreshSchemeList(); } };
            _showEstimate.Unchecked += delegate { if (_current != null && !_applyBusy) { RebuildFromCurrent(); RefreshSchemeList(); } };
            // choix encadré, avec pictogramme : rendu estimé avec mes bobines, ou vraies couleurs voulues
            if (_colorShowBox != null) _colorShowBox.Visibility = Visibility.Visible;
            var rbEst = new RadioButton { GroupName = "affichageCouleurs", Foreground = Brushes.White, Margin = new Thickness(0, 2, 0, 1),
                                          Content = new TextBlock { Text = "Rendu estimé avec mes bobines", TextWrapping = TextWrapping.Wrap },
                                          ToolTip = "Montre ce que donneront vraiment les bobines chargées (mélanges Full Spectrum compris)." };
            var rbWant = new RadioButton { GroupName = "affichageCouleurs", Foreground = Brushes.White, Margin = new Thickness(0, 1, 0, 1), IsChecked = true,
                                           Content = new TextBlock { Text = "Vraies couleurs voulues", TextWrapping = TextWrapping.Wrap },
                                           ToolTip = "Montre les couleurs choisies pour l'objet, même si les bobines ne les atteignent pas exactement (marquées « ! »)." };
            rbEst.Checked += delegate { _showEstimate.IsChecked = true; };
            rbWant.Checked += delegate { _showEstimate.IsChecked = false; };
            _showEstimate.Checked += delegate { rbEst.IsChecked = true; };
            _showEstimate.Unchecked += delegate { rbWant.IsChecked = true; };
            var estHead = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 2) };
            estHead.Children.Add(FilIcons.Icon("range", 20));
            estHead.Children.Add(new TextBlock { Text = "Affichage des couleurs", Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            var estSp = new StackPanel();
            estSp.Children.Add(estHead); estSp.Children.Add(rbEst); estSp.Children.Add(rbWant);
            _colorShowBox = new Border { Child = estSp, BorderBrush = new SolidColorBrush(Color.FromRgb(0x3D, 0x8B, 0xFD)), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(8),
                                        Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 0, 0, 8), Background = new SolidColorBrush(Color.FromRgb(0x23, 0x2B, 0x36)),
                                        Visibility = Visibility.Collapsed, ToolTip = _showEstimate.ToolTip };
            pal.Children.Add(_colorShowBox);
            var btns = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3 };
            _btnSend = Btn("Envoyer au slicer ▾", "Choisis le slicer, puis le modèle colorié (entier, sans découpe) s'y ouvre.\n" +
                "Couleurs d'origine non retouchées : le fichier d'origine tel quel. Mélanges Full Spectrum (Snapmaker Orca, Anycubic Slicer Next, Flash Studio, OrcaSlicer) : un projet avec tes bobines, les mélanges du modèle et toute la palette de tes bobines, déjà créés.\n" +
                "Autres slicers : chaque couleur est ramenée à la bobine la plus proche de la machine.", (o, e) => ChooseSlicer(_btnSend, false, SendToSlicer));
            _btnSave = Btn("Enregistrer…", "Enregistre en 3MF peint (filaments 1, 2, 3…), en OBJ coloré, ou en STL (une pièce par couleur)", delegate { SaveColored(); });
            _btnReset = Btn("Origine", "Revenir aux couleurs d'origine du fichier", delegate { ResetToOriginal(); });
            _btnSend.Margin = new Thickness(0, 0, 3, 6); _btnSave.Margin = new Thickness(3, 0, 3, 6); _btnReset.Margin = new Thickness(3, 0, 0, 6);
            foreach (var qb in new[] { _btnSend, _btnSave, _btnReset }) qb.Padding = new Thickness(4, 6, 4, 6);
            _btnSend.Background = new SolidColorBrush(Color.FromRgb(0x1F, 0x6F, 0xB2)); _btnSend.FontWeight = FontWeights.SemiBold;
            btns.Children.Add(_btnSend); btns.Children.Add(_btnSave); btns.Children.Add(_btnReset);
            pal.Children.Add(btns);
            _paletteBox = new Border { Child = pal, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 4, 0, 4) };
            box.Children.Add(_paletteBox);
            // la gamme Full Spectrum, rangée ici à droite : un clic sur une teinte = le pinceau prend ce mélange
            {
                _fsRangeWrap = new WrapPanel();
                _fsRangeHead = new TextBlock { Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 12, Margin = new Thickness(0, 0, 0, 5), TextWrapping = TextWrapping.Wrap };
                var fsp = new StackPanel(); fsp.Children.Add(_fsRangeHead); fsp.Children.Add(_fsRangeWrap);
                _fsRangeBox = new Border { Child = fsp, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 4, 0, 4), Padding = new Thickness(7), CornerRadius = new CornerRadius(7),
                                           BorderBrush = new SolidColorBrush(Color.FromRgb(0xE5, 0x39, 0x35)), BorderThickness = new Thickness(2), Background = new SolidColorBrush(Color.FromArgb(0x30, 0xE5, 0x39, 0x35)) };
                box.Children.Add(_fsRangeBox);
            }
            // LE bouton important, juste au-dessus des propositions : l'objet peint part dans le slicer AVEC toutes les couleurs Full Spectrum
            {
                var txt = new TextBlock { Text = "Envoyer au slicer avec toutes les couleurs Full Spectrum", TextWrapping = TextWrapping.Wrap,
                                          VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.Bold, Foreground = Brushes.White };
                var badge = new Border { Background = new SolidColorBrush(Color.FromRgb(0xE5, 0x1C, 0x23)), CornerRadius = new CornerRadius(8),
                                         Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                                         BorderBrush = Brushes.White, BorderThickness = new Thickness(1),
                                         Child = new TextBlock { Text = "! IMPORTANT", FontSize = 10, FontWeight = FontWeights.Bold, Foreground = Brushes.White } };
                var fsRow = new DockPanel { LastChildFill = true };
                // badge IMPORTANT enleve (v2.29)
                var ic = FilIcons.Icon("send", 22); ic.Margin = new Thickness(0, 0, 8, 0);
                DockPanel.SetDock(ic, Dock.Left); row.Children.Add(ic);
                row.Children.Add(txt);
                _btnSendFs = new Button { Content = fsRow, Padding = new Thickness(8, 8, 8, 8), Margin = new Thickness(0, 4, 0, 6),
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Background = new LinearGradientBrush(Color.FromRgb(0xFF, 0x7A, 0x00), Color.FromRgb(0xE7, 0x2F, 0x8D), 0),
                    ToolTip = "IMPORTANT : c'est ce bouton qui envoie les couleurs au slicer.\n" +
                              "L'objet peint avec la proposition choisie part dans le slicer Full Spectrum de ta machine (Snapmaker Orca, Anycubic Slicer Next…),\n" +
                              "avec tes bobines, les mélanges du modèle et toute la palette Full Spectrum déjà créés comme filaments supplémentaires.\n" +
                              "(Même chose que le bouton « Palette / Objet peint + palette » en bas de la fenêtre « Gamme Full Spectrum ».)\n" + "Sans proposition choisie : Mr Duss prend les couleurs d'origine du fichier (3MF peint, plaque faite depuis une image) et les envoie." };
                _btnSendFs.Click += delegate { SendFsNow(true); };

                box.Children.Add(_btnSendFs);
            }
            box.Children.Add(_schemePanel);

            // cases entourées d'un filament déroulé, chacune sa couleur ; le coût remonte, dans un cadre vert
            Func<UIElement, UIElement, string, string, FrameworkElement> wrap = (from, to, hex, icon) =>
            {
                int a = box.Children.IndexOf(from), b = box.Children.IndexOf(to);
                if (a < 0 || b < a) return null;
                var items = new List<UIElement>();
                for (int k = a; k <= b; k++) items.Add(box.Children[k]);
                foreach (var it in items) box.Children.Remove(it);
                var inner = new StackPanel();
                foreach (var it in items) inner.Children.Add(it);
                var f = FilIcons.Frame(inner, hex, icon);
                box.Children.Insert(a, f);
                return f;
            };
            int keyAt = box.Children.IndexOf(_useAi) + 1;
            var machineFrame = wrap(box.Children[1], box.Children[Math.Min(keyAt, box.Children.Count - 1)], "#1E88E5", "spool");
            box.Children.Remove(_estimateBox);
            _estimateBox.Margin = new Thickness(0);
            var costFrame = FilIcons.Frame(_estimateBox, "#2E9E4F", "price");
            costFrame.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding("Visibility") { Source = _estimateBox });
            box.Children.Insert(machineFrame != null ? box.Children.IndexOf(machineFrame) + 1 : 1, costFrame);
            wrap(_btnPropose, quick2, "#F3973B", "propose");
            wrap(_paletteBox, _schemePanel, "#E72F8D", "range");
            return box;
        }

        // ------------------------------------------------------------------ machines et bobines
        Machine CurrentMachine { get { return _machineCombo.SelectedItem as Machine; } }
        bool Mixing { get { return CanMix(CurrentMachine) && _mixing.IsChecked == true; } }

        /// <summary>
        /// Full Spectrum (Snapmaker Orca) : il faut au moins 2 bobines en service. Prévu pour la U1 (4 têtes) ; les autres
        /// imprimantes passent aussi par Snapmaker Orca, avec un avertissement (une seule buse : un changement de filament par couche).
        /// </summary>
        static bool CanMix(Machine m)
        {
            return m != null && m.Spools.Count >= 2 && m.Usable >= 2;
        }

        /// <summary>Imprimante à une seule buse (changeur de filament) : le Full Spectrum y change de filament à chaque couche mélangée.</summary>
        static bool SingleNozzle(Machine m)
        {
            if (m == null) return false;
            string b = Slicers.BrandOf(m.Name);
            // Flashforge Creator 5 Pro : 4 têtes, comme la U1
            if (System.Text.RegularExpressions.Regex.IsMatch(m.Name.ToLowerInvariant(), @"creator\s*5")) return false;
            return b != "" && b != "snapmaker";
        }

        static string SingleNozzleWarning(Machine m)
        {
            return "« " + m.Name + " » n'a qu'une buse : chaque couche mélangée demande un changement de filament et une purge " +
                   "(beaucoup de temps et de déchets ; Anycubic le signale aussi dans son slicer). Les imprimantes à 4 têtes (U1, Creator 5 Pro) " +
                   "le font sans purge ; garde les mélanges pour de petites pièces et vérifie l'aperçu du slicer avant d'imprimer.";
        }

        void FillMachineCombo()
        {
            _fillingMachines = true;
            _machineCombo.Items.Clear();
            _machineCombo.Items.Add(MachineStore.FreeName);
            foreach (var m in _machines) _machineCombo.Items.Add(m);
            object sel = _machines.FirstOrDefault(m => m.Name == _machineSel);
            _machineCombo.SelectedItem = sel ?? MachineStore.FreeName;
            _fillingMachines = false;
            RefreshSpoolStrip();
        }

        void RefreshSpoolStrip()
        {
            _spoolStrip.Children.Clear();
            var m = CurrentMachine;
            bool can = CanMix(m);
            // les cases et réglages restent toujours à leur place (grisés quand ils ne s'appliquent pas) : rien ne disparaît
            _mixing.Visibility = Visibility.Visible;
            _mixing.IsEnabled = can;
            _mixing.ToolTip = can ? "Coché : les couleurs sont obtenues en mélangeant les bobines (Full Spectrum). Décoché : chaque couleur prend la bobine la plus proche."
                                  : (m == null ? "Choisis d'abord une machine (ses bobines servent aux mélanges)." : "Il faut au moins 2 bobines en service sur cette imprimante.");
            if (_mixNote != null) _mixNote.Visibility = m != null && !can ? Visibility.Visible : Visibility.Collapsed;
            if (_fsGuideLine != null) _fsGuideLine.Visibility = Visibility.Visible;
            if (_maxRow != null) _maxRow.Visibility = Visibility.Visible;
            _gamut = m != null ? FullSpectrum.Gamut(m) : null;
            if (_btnPropose != null) _btnPropose.Content = FilIcons.Label("logic", Mixing ? "Proposer des couleurs (Full Spectrum)" : "Proposer des couleurs");
            UpdateColorButtons();
            if (m == null) return;
            for (int i = 0; i < m.Spools.Count; i++)
            {
                var sp = m.Spools[i]; int idx = i;
                int r = (sp.Rgb >> 16) & 255, g = (sp.Rgb >> 8) & 255, b = sp.Rgb & 255;
                var cell = new Grid
                {
                    Width = 24, Height = 24, Margin = new Thickness(0, 0, 4, 4), Cursor = Cursors.Hand,
                    ToolTip = "Bobine " + (i + 1) + " : " + sp.Name + " " + ColorExport.Hex(sp.Rgb) +
                              (sp.Off ? "\nHORS SERVICE : aucune proposition ne l'utilise (elle garde son n° " + (i + 1) + " dans le slicer).\nClic : la remettre en service"
                                      : "\nClic : la mettre hors service (emplacement en panne, filament absent…) : les propositions se refont sans elle")
                };
                cell.Children.Add(new Border { CornerRadius = new CornerRadius(12), Background = BrushOf(sp.Rgb), BorderBrush = SubBrush, BorderThickness = new Thickness(1), Opacity = sp.Off ? 0.35 : 1 });
                cell.Children.Add(new TextBlock
                {
                    Text = (i + 1).ToString(CultureInfo.InvariantCulture), FontSize = 10, FontWeight = FontWeights.Bold,
                    Foreground = sp.Off ? Brushes.White : 0.299 * r + 0.587 * g + 0.114 * b > 140 ? Brushes.Black : Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                });
                if (sp.Off)
                    cell.Children.Add(new System.Windows.Shapes.Line { X1 = 3, Y1 = 21, X2 = 21, Y2 = 3, Stroke = Brushes.OrangeRed, StrokeThickness = 2.5, IsHitTestVisible = false });
                cell.MouseLeftButtonUp += delegate { ToggleSpoolOff(m, idx); };
                _spoolStrip.Children.Add(cell);
            }
            int offCount = m.Spools.Count - m.Usable;
            if (offCount > 0)
                _spoolStrip.Children.Add(new TextBlock
                {
                    Text = m.Usable + " bobine" + (m.Usable > 1 ? "s" : "") + " utilisée" + (m.Usable > 1 ? "s" : "") + " sur " + m.Spools.Count,
                    Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xAB, 0x91)), FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2, 0, 0, 4)
                });
        }

        /// <summary>Met une bobine hors service (ou la remet) : les propositions sont refaites sans elle.</summary>
        void ToggleSpoolOff(Machine m, int i)
        {
            if (m == null || i < 0 || i >= m.Spools.Count || _applyBusy) return;
            var sp = m.Spools[i];
            if (!sp.Off && m.Usable <= 1) { _colorStatus.Text = "Il faut garder au moins une bobine en service."; return; }
            sp.Off = !sp.Off;
            try { MachineStore.Save(_machines, _machineSel, _mixing.IsChecked == true); } catch { }
            _gamuts.Clear();
            RefreshSpoolStrip();
            ResnapSchemes();
            if (_paintMode) RefreshPaintPanel();
            _colorStatus.Text = sp.Off
                ? "Bobine " + (i + 1) + " (" + sp.Name + ") hors service : les propositions n'utilisent plus que " + m.Usable + " bobine" + (m.Usable > 1 ? "s" : "") + ". Clic sur la pastille pour la remettre."
                : "Bobine " + (i + 1) + " (" + sp.Name + ") remise en service.";
        }

        void MachineChanged()
        {
            var m = CurrentMachine;
            _machineSel = m == null ? null : m.Name;
            try { MachineStore.Save(_machines, _machineSel, _mixing.IsChecked == true); } catch { }
            // nouvelle machine : on garde l'image d'origine à l'écran (« Vraies couleurs voulues ») ; le badge dit ce que ses bobines donnent
            if (_showEstimate != null) _showEstimate.IsChecked = false;
            RefreshSpoolStrip();
            ResnapSchemes();
            SyncCurrent(false);
        }

        void EditSpools()
        {
            string sel = _machineSel;
            var fileSrc = _model != null && _file != null ? SpoolImport.FromModel(_model, Path.GetFileName(_file)) : null;
            if (!SpoolDialog.Edit(this, _machines, ref sel, fileSrc)) return;
            _machineSel = sel;
            _gamuts.Clear();
            FillMachineCombo();
            ResnapSchemes();
            SyncCurrent(false);
        }

        // ------------------------------------------------------------------ synchro des bobines de l'imprimante choisie
        readonly StackPanel _syncLine = new StackPanel();
        int _syncGen;

        /// <summary>
        /// Synchro de l'imprimante choisie (lue sur l'U1 si son adresse est connue, sinon d'après le slicer) :
        /// si elle indique d'autres bobines, elles sont proposées sous la rangée de bobines, à mettre en place ou à corriger.
        /// </summary>
        void SyncCurrent(bool manual)
        {
            int gen = ++_syncGen;
            _syncLine.Children.Clear();
            var m = CurrentMachine;
            if (m == null) return;
            var allCopy = _machines.Select(x => x.CopyAll()).ToList();
            var probe = allCopy[_machines.IndexOf(m)];
            if (manual) _syncLine.Children.Add(new TextBlock { Text = "Synchro des bobines…", Foreground = SubBrush, FontSize = 11 });
            System.Threading.Tasks.Task.Run(() =>
            {
                string why;
                var src = SpoolImport.Sync(probe, allCopy, out why);
                return Tuple.Create(src, why);
            }).ContinueWith(t =>
            {
                if (gen != _syncGen || CurrentMachine != m) return;
                _syncLine.Children.Clear();
                var src = t.IsFaulted ? null : t.Result.Item1;
                string why = t.IsFaulted ? "erreur de lecture" : t.Result.Item2;
                bool applied;
                string note = ShowSyncResult(m, src, why, manual, out applied);
                if (applied || manual) _colorStatus.Text = note;
            }, System.Threading.Tasks.TaskScheduler.FromCurrentSynchronizationContext());
        }

        static bool SameSpoolColors(List<Spool> a, List<Spool> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if ((a[i].Rgb & 0xFFFFFF) != (b[i].Rgb & 0xFFFFFF)) return false;
            return true;
        }

        /// <summary>
        /// Bobines du moment : lues sur l'imprimante (toujours), ou synchro du slicer plus récente que les bobines enregistrées
        /// (et pas déjà écartée). Une synchro écartée ou plus ancienne n'est mise en place que sur demande.
        /// </summary>
        static bool SyncIsNewer(Machine m, SpoolSource src)
        {
            return src.Key != m.SyncKey && (src.Sure || src.When > m.SetAt);
        }

        static string At(DateTime d)
        {
            return d.Date == DateTime.Today ? "aujourd'hui à " + d.ToString("HH:mm", CultureInfo.GetCultureInfo("fr-FR"))
                                            : "le " + d.ToString("dd/MM 'à' HH:mm", CultureInfo.GetCultureInfo("fr-FR"));
        }

        /// <summary>
        /// Résultat de la relecture des bobines, sous la rangée de bobines : bobines du moment mises en place d'office (avec retour
        /// possible), ou bobines enregistrées gardées. Renvoie une phrase pour la barre d'état.
        /// </summary>
        string ShowSyncResult(Machine m, SpoolSource src, string why, bool manual, out bool applied)
        {
            applied = false;
            _syncLine.Children.Clear();
            var good = new SolidColorBrush(Color.FromRgb(0x9B, 0xE0, 0xA8));
            var warn = new SolidColorBrush(Color.FromRgb(0xFF, 0xAB, 0x91));
            Func<string, Brush, TextBlock> txt = (s, b) => new TextBlock { Text = s, Foreground = b, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 2) };
            Func<string, string, Action, Button> btn = (s, tip, a) =>
            {
                var b = new Button { Content = s, Padding = new Thickness(6, 0, 6, 1), Margin = new Thickness(0, 2, 6, 0), FontSize = 11, ToolTip = tip };
                b.Click += delegate { a(); };
                return b;
            };
            Func<string, Action, TextBlock> link = (s, a) =>
            {
                var tb = new TextBlock { Margin = new Thickness(6, 0, 0, 0), FontSize = 11 };
                var h = new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run(s)) { Foreground = new SolidColorBrush(Color.FromRgb(0x7F, 0xB8, 0xFF)) };
                h.Click += delegate { a(); };
                tb.Inlines.Add(h);
                return tb;
            };
            var row = new WrapPanel();
            if (src == null)
            {
                string kept = "« " + m.Name + " » : bobines enregistrées" + (m.SetAt > DateTime.MinValue ? " " + At(m.SetAt) : "") + " (pas de lecture possible : " + why + ")";
                var t0 = txt(kept + ".", manual ? warn : SubBrush); t0.Margin = new Thickness(0);
                row.Children.Add(t0);
                row.Children.Add(link("relire", delegate { SyncCurrent(true); }));
                row.Children.Add(link("corriger…", delegate { EditSpools(); }));
                _syncLine.Children.Add(row);
                return kept + ". Adresse IP d'une U1 ou synchro dans le slicer de la marque : « Synchronisation des bobines et choix ».";
            }
            string from = SpoolImport.Describe(src);
            if (SameSpoolColors(src.Spools, m.Spools))
            {
                // mêmes bobines : l'adresse trouvée sur le réseau est la bonne, on la garde
                bool addr = string.IsNullOrWhiteSpace(m.Address) && src.Address.Length > 0;
                if (addr) m.Address = src.Address;
                if (src.Sure) m.SetAt = src.When;
                if (m.SyncKey != src.Key || addr || src.Sure) { m.SyncKey = src.Key; try { MachineStore.Save(_machines, _machineSel, _mixing.IsChecked == true); } catch { } }
                var ok = txt("✓ Bobines du moment de « " + m.Name + " » : " + from, good);
                ok.Margin = new Thickness(0);
                row.Children.Add(ok);
                row.Children.Add(link("relire", delegate { SyncCurrent(true); }));
                _syncLine.Children.Add(row);
                return "✓ Bobines vérifiées : " + from + ".";
            }
            var chips = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
            Action<List<Spool>> fill = l =>
            {
                chips.Children.Clear();
                for (int i = 0; i < l.Count; i++)
                    chips.Children.Add(new Border
                    {
                        Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Margin = new Thickness(0, 0, 3, 2), Background = BrushOf(l[i].Rgb),
                        BorderBrush = SubBrush, BorderThickness = new Thickness(1), ToolTip = "Bobine " + (i + 1) + " : " + l[i].Name + " " + ColorExport.Hex(l[i].Rgb)
                    });
            };
            if (manual || SyncIsNewer(m, src))
            {
                // bobines du moment : mises en place d'office, propositions recalées dessus ; retour possible en un clic
                var before = m.Spools.Select(x => x.Copy()).ToList();
                var beforeAt = m.SetAt; var beforeKey = m.SyncKey;
                string changes = ApplySync(m, src);
                applied = true;
                _syncLine.Children.Add(txt("✓ Bobines du moment de « " + m.Name + " » mises en place, " + from + " : " + changes + ".", good));
                if (!src.Sure && src.Note.Length > 0) _syncLine.Children.Add(txt(src.Note, Brushes.Khaki));
                row.Children.Add(btn("Revenir aux bobines d'avant", "Remet les bobines enregistrées avant cette synchro ; elle ne sera plus mise en place d'office tant qu'elle ne change pas.", delegate
                {
                    m.Spools = before; m.SyncKey = src.Key; m.SetAt = DateTime.Now;
                    try { MachineStore.Save(_machines, _machineSel, _mixing.IsChecked == true); } catch { }
                    _gamuts.Clear(); _gamut = null;
                    RefreshSpoolStrip(); ResnapSchemes();
                    if (_paintMode) RefreshPaintPanel();
                    _syncLine.Children.Clear();
                    _syncLine.Children.Add(txt("Bobines d'avant remises (synchro de " + src.Origin + " écartée).", SubBrush));
                    _colorStatus.Text = "Bobines d'avant remises pour « " + m.Name + " ».";
                }));
                row.Children.Add(btn("Corriger…", "Ouvre les bobines de cette imprimante, modifiables une par une.", delegate { EditSpools(); }));
                _syncLine.Children.Add(row);
                return "Bobines du moment mises en place pour « " + m.Name + " » (" + from + ") : " + changes + ". Les propositions sont recalées dessus.";
            }
            // synchro du slicer plus ancienne que les bobines enregistrées, ou déjà écartée : on garde, mise en place sur demande
            _syncLine.Children.Add(txt("« " + m.Name + " » : " + (src.Key == m.SyncKey ? "synchro écartée" : "synchro plus ancienne que tes bobines enregistrées " + At(m.SetAt)) +
                                       " — " + from + " :", SubBrush));
            fill(src.Spools);
            _syncLine.Children.Add(chips);
            row.Children.Add(btn("Mettre en place", "Ces bobines deviennent celles de « " + m.Name + " » ; les propositions sont recalées.", delegate
            {
                bool a2; _colorStatus.Text = ShowSyncResult(m, src, null, true, out a2);
            }));
            row.Children.Add(btn("Corriger…", "Ouvre les bobines de cette imprimante, modifiables une par une.", delegate { EditSpools(); }));
            _syncLine.Children.Add(row);
            return "Bobines enregistrées gardées pour « " + m.Name + " » (" + At(m.SetAt) + ").";
        }

        /// <summary>Propositions recalées sur les bobines de la machine choisie (inchangées en couleurs libres).</summary>
        List<ColorScheme> ForMachine(IEnumerable<ColorScheme> list)
        {
            var m = CurrentMachine; bool mix = Mixing;
            if (mix && _gamut == null) _gamut = FullSpectrum.Gamut(m);
            return list.Select(s => m == null ? (s.Original ?? s)
                                  : mix ? FullSpectrum.MixToSpools(s.Original ?? s, m, _gamut)
                                  : KeepWanted(MachineStore.SnapToSpools(s.Original ?? s, m), s.Original ?? s)).ToList();
        }

        /// <summary>
        /// Imprimante sans mélange : la proposition passe aux bobines les plus proches pour l'export, mais on garde les couleurs
        /// d'origine voulues pour l'affichage (« Vraies couleurs voulues ») : changer d'imprimante ne rend plus l'image verte.
        /// </summary>
        static ColorScheme KeepWanted(ColorScheme snapped, ColorScheme orig)
        {
            if (snapped != null && snapped != orig && orig.Palette != null && orig.Labels != null && snapped.Labels != null && orig.Labels.Length == snapped.Labels.Length)
                snapped.Wanted = orig.Palette.Select(c => c & 0xFFFFFF).ToList();
            return snapped;
        }

        /// <summary>Machine ou bobines changées : on recale toutes les propositions et celle qui est affichée.</summary>
        void ResnapSchemes()
        {
            if (_schemes.Count > 0)
            {
                var again = ForMachine(_schemes);
                _schemes.Clear(); _schemes.AddRange(again);
                RefreshSchemeList();
            }
            if (_pendingApply != null)
            {
                // pastille d'une machine cliquée sur une carte : on affiche cette proposition-là
                var want = _pendingApply; _pendingApply = null;
                var pm = _schemes.FirstOrDefault(s => (s.Original ?? s) == want);
                if (pm != null && _seg != null && !_applyBusy) { ApplyScheme(pm, false); return; }
            }
            if (_current == null || _applyBusy || _seg == null) return;
            var m = CurrentMachine;
            if (_edited)
            {
                // retouches à la main : on les garde
                _current = MachineStore.RemapEdited(_current, m, Mixing, _gamut);
                _activeColor = Math.Min(_activeColor, _current.Palette.Count - 1);
                RebuildFromCurrent();
                return;
            }
            var src = _currentSource != null ? (_currentSource.Original ?? _currentSource) : null;
            var match = _schemes.FirstOrDefault(s => (s.Original ?? s) == src);
            if (match != null) ApplyScheme(match, _autoApplied);
        }

        void ResetColorState()
        {
            _loadId++;
            _seg = null; _current = null; _schemes.Clear();
            _decalBefore = _decalAfter = null; _decalTri = -1;
            _webImages = new List<RefImage>(); _webSearches = new List<string>(); _thumbGen++; _pendingApply = null;
            _thumbImages.Clear(); _cards.Clear();
            _schemePanel.Children.Clear(); _palettePanel.Children.Clear();
            // images gardées pour ce modèle : montrées tout de suite et renvoyées à Claude à chaque proposition
            try { _savedImages = RefLibrary.Load(_file); } catch { _savedImages = new List<RefImage>(); }
            if (_savedImages.Count > 0) _schemePanel.Children.Add(WebImagesStrip());
            if (_paletteBox != null) _paletteBox.Visibility = Visibility.Collapsed;
            _aiRunning = _applyBusy = _applyingScheme = _painting = false;
            if (_claudeRunning) ColorAdvisor.StopClaude();   // autre fichier : la réponse ne servirait plus (et coûterait)
            _claudeRunning = false; _aiGen++;
            _undo.Clear(); _redo.Clear(); ClearStrokeOverlay(int.MaxValue);
            if (_photoBar != null && _photoBar.Visibility == Visibility.Visible && _capture == null) ClosePhoto();
            if (_paintMode) { _paintMode = false; _paintBox.Visibility = Visibility.Collapsed; _hint.Text = DefaultHint; _brushCursor.Visibility = Visibility.Collapsed; _btnPaint.ClearValue(Control.BackgroundProperty); }
            UpdateColorButtons();
            _colorStatus.Text = _model != null && _model.TriangleCount > 0
                ? "« Proposer des couleurs » : le modèle est découpé virtuellement en zones (sans le couper), puis plusieurs mises en couleur sont proposées."
                : "";
        }

        void UpdateColorButtons()
        {
            bool has = _model != null && _model.TriangleCount > 0;
            if (_btnPropose != null)
            {
                _btnPropose.IsEnabled = has && (_claudeRunning || (!_aiRunning && !_applyBusy));
                _btnPropose.Content = FilIcons.Label("logic", _claudeRunning ? "■ Arrêter Claude (garder ce qui est déjà proposé)" : Mixing ? "Proposer des couleurs (Full Spectrum)" : "Proposer des couleurs");
            }
            if (_btnUndo != null) _btnUndo.IsEnabled = _undo.Count > 0 && !_painting && !_applyingScheme;
            if (_btnRedo != null) _btnRedo.IsEnabled = _redo.Count > 0 && !_painting && !_applyingScheme;
            if (_btnOrigin != null) _btnOrigin.IsEnabled = has && _model.HasColors && !_aiRunning && !_applyBusy;
            if (_btnGradient != null) _btnGradient.IsEnabled = has && Mixing && !_aiRunning && !_applyBusy;
            if (_btnPaint != null) _btnPaint.IsEnabled = has;   // le pinceau reste toujours disponible
            foreach (UIElement c in _schemePanel.Children) c.IsEnabled = !_applyBusy;
            if (_btnSend != null) { _btnSend.IsEnabled = _btnSave.IsEnabled = _btnReset.IsEnabled = _current != null && !_applyBusy; }
            if (_btnSendFs != null) _btnSendFs.Opacity = _current != null && !_applyBusy ? 1 : 0.6;
            if (_btnSaveTop != null)
            {
                _btnSaveTop.IsEnabled = _current != null && !_applyBusy;
                _btnSaveTop.ToolTip = _current != null
                    ? "Enregistre le modèle avec les couleurs affichées (« " + _current.Name + " ») :\n• 3MF peint (filaments 1, 2, 3…) : s'ouvre dans Orca / Snapmaker Orca avec ses couleurs ;\n• OBJ coloré + MTL ;\n• STL : une pièce par couleur, à charger ensemble dans le slicer."
                    : "Disponible dès qu'une mise en couleur est affichée (proposition, couleurs d'origine, pinceau ou calque photo).\nEnregistre en 3MF peint, en OBJ coloré, ou en STL (une pièce par couleur).";
                ToolTipService.SetShowOnDisabled(_btnSaveTop, true);
            }
        }

        void StopAi()
        {
            if (!_claudeRunning) return;
            _aiGen++; _claudeRunning = false;
            ColorAdvisor.StopClaude();
            _colorStatus.Text = "Claude arrêté. Les propositions déjà affichées restent ; « Proposer des couleurs » pour relancer.";
            LogAi(Path.GetFileName(_file) + " : arrêté à la demande");
            UpdateColorButtons();
        }

        void ProposeColors()
        {
            if (_model == null || _aiRunning || _applyBusy || _claudeRunning) return;
            var mach = CurrentMachine; bool mixing = Mixing;
            // sans mélanges, pas plus de couleurs que de bobines utilisables
            int maxC = mach != null && !mixing ? Math.Max(1, Math.Min((int)_maxColors.SelectedItem, Math.Min(16, mach.Usable))) : (int)_maxColors.SelectedItem;
            string filaments = mach != null ? MachineStore.Describe(mach, mixing) : null;
            // couleurs d'origine peintes par le créateur : la première proposition doit les reprendre
            // (seulement si le modèle est vraiment peint : une liste de filaments sur un modèle d'une seule couleur ne compte pas,
            //  et une photo fournie par l'utilisateur passe avant)
            if (_model.ProjectFilamentColors.Count > 0 && _model.HasColors && PaintedColors(_model) >= 2)
            {
                var orig = _model.ProjectFilamentColors.Select(c => MachineStore.ColorWord(c) + " " + ColorExport.Hex(c)).ToList();
                orig.AddRange(_model.ProjectMixedColors.Select(c => MachineStore.ColorWord(c) + " " + ColorExport.Hex(c) + " (mélange)"));
                string hint = "Le fichier contient déjà la mise en couleur d'origine faite par son créateur (visible sur les vues) : " + string.Join(", ", orig) +
                              (_refImage != null
                                  ? ". Mais l'utilisateur a fourni une photo : c'est elle qui prime, ta première proposition doit la suivre ; une autre peut reprendre ces couleurs d'origine."
                                  : ". Ta première proposition doit reproduire fidèlement ces couleurs d'origine, zone par zone ; les suivantes sont des variantes réalistes.");
                filaments = string.IsNullOrEmpty(filaments) ? hint : filaments + "\n" + hint;
            }
            bool ai = _useAi.IsChecked == true;
            var refs = ReferenceImages();
            string file = _file; var model = _model; var seg0 = _seg; int loadId = _loadId;
            _aiRunning = true; UpdateColorButtons();
            _colorStatus.Text = "Découpage du modèle en zones…";
            Mouse.OverrideCursor = Cursors.AppStarting;
            Task.Run(() =>
            {
                var seg = seg0 ?? Segmentation.Build(model, 30);
                string guess;
                var offline = ColorAdvisor.ProposeOffline(seg, file, maxC, mach, mixing, out guess);
                return Tuple.Create(seg, offline, guess);
            }).ContinueWith(t =>
            {
                Mouse.OverrideCursor = null;
                if (loadId != _loadId) return;
                if (t.IsFaulted)
                {
                    _aiRunning = false; UpdateColorButtons();
                    _colorStatus.Text = "Échec du découpage : " + (t.Exception.InnerException ?? t.Exception).Message;
                    return;
                }
                _seg = t.Result.Item1;
                // on garde les couleurs d'origine et les dégradés déjà proposés
                _schemes.RemoveAll(s => { string src = (s.Original ?? s).Source; return src != "Fichier" && src != "Full Spectrum"; });
                _schemes.AddRange(ForMachine(t.Result.Item2));
                RefreshSchemeList();
                string g0 = t.Result.Item3, given = ColorAdvisor.GivenName(file);
                string head = g0 == null ? "Hors ligne : objet pas reconnu, propositions simples. Dis-moi ce que c'est avec « C'est quoi ? »."
                            : g0.StartsWith("d'après ") ? "Hors ligne : couleurs " + g0 + ". Pas ça ? Dis-moi ce que c'est avec « C'est quoi ? »."
                            : "Hors ligne : « " + g0 + " » d'après " + (given != null ? "ce que tu m'as dit (« " + given + " »)." : "le nom du fichier.");
                if (mach != null) head += mixing ? " Mélanges Full Spectrum des bobines de « " + mach.Name + " »." : " Bobines de « " + mach.Name + " ».";
                _offlineGeneric = t.Result.Item3 == null;
                _colorStatus.Text = head + " " + _seg.PatchCount + " zones.";
                if (_refImage != null) head += " Image de référence « " + _refImageName + " » : " + (ai ? "envoyée à Claude." : "ses couleurs sont au pinceau.");
                if (_schemes.Count > 0) ApplyScheme(_schemes[0], true);
                if (ai) { _aiRunning = false; StartAi(_seg, file, maxC, loadId, head, filaments, refs); }
                else if (_capture != null && CaptureSimulated != null) { _aiRunning = false; SimulateAiForCapture(maxC); }
                else
                {
                    _aiRunning = false; UpdateColorButtons();
                    // objet inconnu, sans Claude : Mr Duss demande ce que c'est (une fois par fichier)
                    if (g0 == null && given == null && _capture == null && file != null && _askedWhat.Add(file))
                        Dispatcher.BeginInvoke(new Action(AskWhatItIs), DispatcherPriority.Background);
                }
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        readonly HashSet<string> _askedWhat = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>« C'est quoi ? » : l'utilisateur dit ce qu'est l'objet ; Mr Duss s'en souvient pour ce fichier et relance les propositions.</summary>
        void AskWhatItIs()
        {
            if (_model == null || _file == null) return;
            string cur = ColorAdvisor.GivenName(_file) ?? ColorAdvisor.SearchWords(Path.GetFileNameWithoutExtension(_file));
            var w = new Window
            {
                Title = "Mr Duss — c'est quoi ?", Owner = this, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false
            };
            var sp = new StackPanel { Margin = new Thickness(16) };
            sp.Children.Add(new TextBlock
            {
                Text = "C'est quoi, « " + Path.GetFileNameWithoutExtension(_file) + " » ?\n" +
                       "Dis-le en un ou deux mots (ex. : tasse, cheval, zèbre, panthère noire, voiture, pomme, dragon, vase, robot…).\n" +
                       "Mr Duss cherche dans ce qu'il connaît, puis une image à côté du fichier ou sur Wikipédia (seuls ces mots partent sur Internet).\n" +
                       "Il s'en souviendra pour ce fichier.",
                TextWrapping = TextWrapping.Wrap, MaxWidth = 440
            });
            var tb = new TextBox { Text = cur ?? "", Margin = new Thickness(0, 10, 0, 10), MinWidth = 320, FontSize = 14 };
            sp.Children.Add(tb);
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(8, 3, 8, 3) };
            var no = new Button { Content = "Je ne sais pas", IsCancel = true, MinWidth = 100, Padding = new Thickness(8, 3, 8, 3) };
            ok.Click += delegate { w.DialogResult = true; };
            row.Children.Add(ok); row.Children.Add(no); sp.Children.Add(row);
            w.Content = sp;
            w.Loaded += delegate { tb.Focus(); tb.SelectAll(); };
            if (w.ShowDialog() != true || tb.Text.Trim().Length == 0) return;
            ColorAdvisor.SetGivenName(_file, tb.Text.Trim());
            if (!_aiRunning && !_applyBusy && !_claudeRunning) WithSpoolsOfTheMoment(ProposeColors);
        }

        /// <summary>Nombre de couleurs vraiment peintes sur le modèle (0, 1, ou 2 = plusieurs).</summary>
        static int PaintedColors(MeshModel m)
        {
            if (m == null || !m.HasColors || m.TriangleCount == 0) return 0;
            int first = m.C[0] & 0xFFFFFF;
            for (int t = 1; t < m.TriangleCount; t++) if ((m.C[t] & 0xFFFFFF) != first) return 2;
            return 1;
        }

        /// <summary>Calcule des propositions locales (sans IA) en arrière-plan et les place en tête de liste.</summary>
        void AddLocalSchemes(string working, Func<Segmentation, List<ColorScheme>> make, Func<List<ColorScheme>, string> done)
        {
            if (_model == null || _aiRunning || _applyBusy) return;
            var model = _model; var seg0 = _seg; int loadId = _loadId;
            _aiRunning = true; UpdateColorButtons();
            _colorStatus.Text = working;
            Mouse.OverrideCursor = Cursors.AppStarting;
            Task.Run(() =>
            {
                var seg = seg0 ?? Segmentation.Build(model, 30);
                return Tuple.Create(seg, make(seg));
            }).ContinueWith(t =>
            {
                Mouse.OverrideCursor = null;
                _aiRunning = false;
                if (loadId != _loadId) return;
                UpdateColorButtons();
                if (t.IsFaulted) { _colorStatus.Text = "Échec : " + (t.Exception.InnerException ?? t.Exception).Message; return; }
                _seg = t.Result.Item1;
                var list = ForMachine(t.Result.Item2);
                // une seule version de chaque : on remplace les précédentes de même nom
                _schemes.RemoveAll(s => list.Any(n => n.Name == s.Name && n.Source == s.Source));
                _schemes.InsertRange(0, list);
                RefreshSchemeList();
                if (list.Count > 0) ApplyScheme(list[0], true);   // « auto » : garde le message ci-dessous
                _colorStatus.Text = (list.Count > 1 ? "▼ Les " + list.Count + " propositions s'affichent plus bas, dans la liste : la page descend toute seule pour te les montrer.\n" : "") + done(list);
                if (list.Count > 0) ShowSchemeList();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        /// <summary>Fait descendre le panneau de droite jusqu'aux propositions (sinon on ne voit pas qu'elles sont arrivées).</summary>
        void ShowSchemeList()
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                try { _schemePanel.BringIntoView(new Rect(0, 0, Math.Max(1, _schemePanel.ActualWidth), Math.Max(1, Math.Min(_schemePanel.ActualHeight, 420)))); } catch { }
            }), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        /// <summary>« Tout remettre à zéro » : arrête les calculs en cours, vide les propositions, remet les couleurs d'origine.</summary>
        void ResetAll()
        {
            if (_model == null) return;
            try { if (_claudeRunning) StopAi(); } catch { }
            _loadId++;                       // les calculs encore en route n'afficheront plus rien
            _aiRunning = false;
            Mouse.OverrideCursor = null;
            _schemes.Clear();
            RefreshSchemeList();
            if (!_applyBusy) ResetToOriginal();
            UpdateColorButtons();
            _colorStatus.Text = "Tout est remis à zéro : propositions effacées, couleurs d'origine du fichier, boutons prêts. (« Annuler » peut revenir en arrière.)";
        }

        /// <summary>Envoie l'objet (3MF, STL, OBJ, plaque faite d'une image) avec ses couleurs au slicer de la machine choisie.
        /// Sans proposition choisie : prend d'abord les couleurs d'origine du fichier, puis envoie.</summary>
        void SendFsNow(bool tryOrigin)
        {
            var cm = CurrentMachine;
            if (_current == null)
            {
                if (tryOrigin && _model != null && !_aiRunning && !_applyBusy)
                {
                    AddOriginSchemes();
                    var wait = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) }; int ticks = 0;
                    wait.Tick += delegate
                    {
                        ticks++;
                        if ((_aiRunning || _applyBusy) && ticks < 400) return;
                        wait.Stop();
                        if (_current != null) SendFsNow(false);
                        else _colorStatus.Text = "Ce fichier n'a pas de couleurs (un STL par exemple) : choisis d'abord une proposition de couleurs dans la liste en dessous, puis clique sur « Envoyer au slicer avec toutes les couleurs Full Spectrum ».";
                    };
                    wait.Start();
                    return;
                }
                _colorStatus.Text = "Choisis d'abord une proposition de couleurs dans la liste en dessous, puis clique sur « Envoyer au slicer avec toutes les couleurs Full Spectrum ».";
                return;
            }
            if (cm != null && CanMix(cm)) SendObjectWithPalette(SlicerFor(cm, true), msg => _colorStatus.Text = msg);
            else ChooseSlicer(_btnSend, false, SendToSlicer);
        }

        void AddOriginSchemes()
        {
            int maxC = Math.Max(12, (int)_maxColors.SelectedItem);   // toutes les couleurs du fichier
            string file = _file;
            AddLocalSchemes("Lecture des couleurs d'origine du fichier…",
                seg => { var s = ColorAdvisor.FromModelColors(seg, maxC); if (s != null) s.SourceFile = file; return s == null ? new List<ColorScheme>() : new List<ColorScheme> { s }; },
                list => list.Count == 0 ? "Ce fichier n'a pas de couleurs d'origine."
                    : "Couleurs d'origine du fichier : " + list[0].Palette.Count + " couleur(s), affichées telles quelles. " +
                      "« Envoyer au slicer » : choisis le slicer, le fichier d'origine s'y ouvre tel quel (mélanges du créateur lus seulement par les slicers Full Spectrum)." +
                      (Mixing && list[0].MixError != null && list[0].MixError.Any(d => d > FullSpectrum.HardDeltaE)
                          ? "\n! Certaines ne sont pas atteignables avec les bobines de « " + CurrentMachine.Name + " » : " + FullSpectrum.MissingAdvice(list[0], CurrentMachine) + "."
                          : ""));
        }

        // dégradés : bobines choisies par machine, et nombre de bobines par dégradé (2, 3, 4… toutes) — v2.32
        static readonly Dictionary<string, List<int>> _gradPick = new Dictionary<string, List<int>>();
        static List<int> _gradSizes = new List<int> { 2, 3, 4 };
        static bool _gradAll;

        void AddGradientSchemes() { AddGradientSchemes(false); }

        void AddGradientSchemes(bool ask)
        {
            var m = CurrentMachine;
            if (m == null || !Mixing) { _colorStatus.Text = "Dégradés Full Spectrum : choisis une machine et coche « Mélanges Full Spectrum »."; return; }
            var usable = Enumerable.Range(0, m.Spools.Count).Where(i => m.CanUse(i)).ToList();
            if (ask && !AskGradientSpools(m, usable)) return;
            List<int> prev; _gradPick.TryGetValue(m.Name ?? "", out prev);
            var chosen = (prev ?? usable).Where(i => usable.Contains(i)).ToList();
            if (chosen.Count < 2) chosen = usable;
            var sizes = _gradSizes.ToList();
            if (_gradAll) sizes.Add(chosen.Count);
            int steps = (int)_maxColors.SelectedItem;
            AddLocalSchemes("Calcul des dégradés Full Spectrum…",
                seg => FullSpectrum.Gradients(seg, m, steps, 30, chosen, sizes),
                list => list.Count == 0 ? "Il faut au moins deux bobines de couleurs différentes pour un dégradé."
                    : list.Count + " dégradés différents entre tes bobines : à plat, en vagues, en zigzag, en spirale, en biais, tout autour, ombré… (" +
                      steps + " paliers maximum, réglage « Couleurs max »). " +
                      "Clique sur un dégradé pour l'afficher, puis « Envoyer au slicer » : Orca crée les mélanges (Color Mixing Match).");
        }

        /// <summary>Petite fenêtre : quelles bobines mélanger, et combien de bobines dans chaque dégradé.</summary>
        bool AskGradientSpools(Machine m, List<int> usable)
        {
            List<int> prev; _gradPick.TryGetValue(m.Name ?? "", out prev);
            var w = new Window { Title = "Mr Duss — dégradés Full Spectrum", Owner = this, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize,
                                 WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false };
            var sp = new StackPanel { Margin = new Thickness(16), MaxWidth = 540 };
            sp.Children.Add(new TextBlock { Text = "Bobines à mélanger dans les dégradés (coche celles que tu veux) :", FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            var wp = new WrapPanel { Margin = new Thickness(0, 6, 0, 12) };
            var boxes = new List<Tuple<int, CheckBox>>();
            for (int i = 0; i < m.Spools.Count; i++)
            {
                var s = m.Spools[i]; bool can = usable.Contains(i);
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(new Border { Width = 15, Height = 15, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 5, 0), BorderBrush = Brushes.Gray, BorderThickness = new Thickness(1),
                                              Background = new SolidColorBrush(Color.FromRgb((byte)(s.Rgb >> 16), (byte)(s.Rgb >> 8), (byte)s.Rgb)) });
                row.Children.Add(new TextBlock { Text = (i + 1) + ". " + s.Name + (can ? "" : " (hors service)") });
                var cb = new CheckBox { Content = row, IsEnabled = can, IsChecked = can && (prev == null || prev.Contains(i)), Margin = new Thickness(0, 3, 16, 3), VerticalContentAlignment = VerticalAlignment.Center };
                wp.Children.Add(cb);
                if (can) boxes.Add(Tuple.Create(i, cb));
            }
            sp.Children.Add(wp);
            sp.Children.Add(new TextBlock { Text = "Nombre de bobines dans chaque dégradé :", FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            var wp2 = new WrapPanel { Margin = new Thickness(0, 6, 0, 6) };
            var sizeBoxes = new List<Tuple<int, CheckBox>>();
            for (int z = 2; z <= Math.Max(4, usable.Count) && z <= 8; z++)
            {
                var cb = new CheckBox { Content = z.ToString(), IsChecked = _gradSizes.Contains(z), Margin = new Thickness(0, 3, 16, 3) };
                wp2.Children.Add(cb); sizeBoxes.Add(Tuple.Create(z, cb));
            }
            var all = new CheckBox { Content = "toutes les bobines cochées ensemble", IsChecked = _gradAll, Margin = new Thickness(0, 3, 0, 3) };
            wp2.Children.Add(all);
            sp.Children.Add(wp2);
            sp.Children.Add(new TextBlock { Text = "Avec une seule bobine, pas de dégradé : c'est une couleur unie (bouton « Couleur unique »). " +
                                                   "Chaque palier du dégradé est un mélange Full Spectrum (100 %, 85/15, 70/30…) ; « Couleurs max » règle le nombre de paliers.",
                                            Foreground = Brushes.Gray, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 10) });
            var warn = new TextBlock { Foreground = Brushes.IndianRed, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed };
            sp.Children.Add(warn);
            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var ok = new Button { Content = "Proposer", IsDefault = true, MinWidth = 90, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(8, 3, 8, 3) };
            var no = new Button { Content = "Annuler", IsCancel = true, MinWidth = 80, Padding = new Thickness(8, 3, 8, 3) };
            ok.Click += delegate
            {
                if (boxes.Count(b => b.Item2.IsChecked == true) < 2) { warn.Text = "Coche au moins deux bobines pour faire un dégradé."; warn.Visibility = Visibility.Visible; return; }
                if (all.IsChecked != true && sizeBoxes.All(b => b.Item2.IsChecked != true)) { warn.Text = "Coche au moins un nombre de bobines par dégradé."; warn.Visibility = Visibility.Visible; return; }
                w.DialogResult = true;
            };
            btns.Children.Add(ok); btns.Children.Add(no); sp.Children.Add(btns);
            w.Content = sp;
            Lang.Now(w);
            if (_capture != null)
            {
                // test : fenêtre hors de l'écran, capturée puis validée telle quelle
                w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = -20000; w.Top = -20000; w.ShowActivated = false;
                w.Loaded += delegate
                {
                    try
                    {
                        w.UpdateLayout();
                        var dv = new DrawingVisual();
                        using (var dc = dv.RenderOpen()) dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, sp.ActualWidth + 32, sp.ActualHeight + 32));
                        var rtb = new RenderTargetBitmap((int)sp.ActualWidth + 32, (int)sp.ActualHeight + 32, 96, 96, PixelFormats.Pbgra32);
                        rtb.Render(dv); rtb.Render((Visual)w.Content);
                        var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
                        using (var fs = File.Create(Path.ChangeExtension(_capture, ".degrades.png"))) enc.Save(fs);
                    }
                    catch { }
                    w.DialogResult = true;
                };
            }
            if (w.ShowDialog() != true) return false;
            _gradPick[m.Name ?? ""] = boxes.Where(b => b.Item2.IsChecked == true).Select(b => b.Item1).ToList();
            _gradSizes = sizeBoxes.Where(b => b.Item2.IsChecked == true).Select(b => b.Item1).ToList();
            _gradAll = all.IsChecked == true;
            return true;
        }

        /// <summary>Couleurs uniques : une bobine pure par zone, voisines différentes.</summary>
        void AddUniqueSchemes()
        {
            var m = CurrentMachine;
            if (m == null) { _colorStatus.Text = "Couleur unique : choisis d'abord une machine (ses bobines donnent les couleurs)."; return; }
            bool mix = Mixing;
            AddLocalSchemes("Couleurs uniques…",
                seg => FullSpectrum.UniqueColors(seg, m, 30, mix),
                list => list.Count + " couleurs uniques : tout l'objet d'une seule couleur, de la tête aux pieds (sans trait noir en bas) ; tes bobines pures d'abord" +
                        (mix ? ", puis les teintes mélangées de ta gamme Full Spectrum." : ".") + " Clique sur une couleur de la liste pour la mettre sur l'objet.");        }

        /// <summary>« Couleur définie logiquement » : on confirme ce qu'est l'objet, puis des propositions logiques (nom, forme, détails, photo).</summary>
        void LogicalColors()
        {
            if (_model == null || _file == null) { _colorStatus.Text = "Couleur logique : ouvre d'abord un objet 3D."; return; }
            string cur = ColorAdvisor.GivenName(_file) ?? ColorAdvisor.SearchWords(Path.GetFileNameWithoutExtension(_file));
            var w = new Window { Title = "Mr Duss — couleur définie logiquement", Owner = this, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize,
                                 WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false };
            var sp = new StackPanel { Margin = new Thickness(16) };
            sp.Children.Add(new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = 460,
                Text = "Mr Duss cherche des couleurs logiques : d'après le nom, la forme (là où l'objet s'élargit : chapeau, toit, feuillage), " +
                       "les petits détails (porte, fenêtres), le socle, et l'image de référence si tu en as chargé une (photo ou Internet, bouton « Image de référence »).\n\n" +
                       "C'est quoi ? (ex. : maison champignon, champignon, tronc d'arbre, arbre…)" });
            var tb = new TextBox { Text = cur ?? "", Margin = new Thickness(0, 10, 0, 10), MinWidth = 340, FontSize = 14 };
            sp.Children.Add(tb);
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var ok = new Button { Content = "Proposer", IsDefault = true, MinWidth = 90, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(8, 3, 8, 3) };
            var no = new Button { Content = "Annuler", IsCancel = true, MinWidth = 80, Padding = new Thickness(8, 3, 8, 3) };
            ok.Click += delegate { w.DialogResult = true; };
            row.Children.Add(ok); row.Children.Add(no); sp.Children.Add(row);
            w.Content = sp;
            w.Loaded += delegate { tb.Focus(); tb.SelectAll(); };
            if (w.ShowDialog() != true) return;
            string name = tb.Text.Trim();
            if (name.Length > 0) ColorAdvisor.SetGivenName(_file, name);
            int[] photo = null;
            try { if (_refImage != null && _refImage.Data != null) photo = DominantColors(DecodeImage(_refImage.Data), 3); } catch { }
            string file = _file, guess = null, imgSrc = null;
            // avec une clé API Claude (celle de la personne qui utilise Mr Duss) : Claude regarde l'objet et dit ses vraies couleurs
            var cred = ColorAdvisor.FindCredentials();
            var mach = CurrentMachine; bool mixing = Mixing; int maxC = (int)_maxColors.SelectedItem;
            AddLocalSchemes("Couleurs logiques…",
                seg =>
                {
                    int[] ph = photo;
                    // sans photo chargée : une image posée à côté du modèle (JPEG, PNG…), sinon Wikipédia d'après le nom
                    if (ph == null)
                        try
                        {
                            string src; var img = ColorAdvisor.FindRefImage(file, name.Length > 0 ? name : ColorAdvisor.SearchWords(Path.GetFileNameWithoutExtension(file)), out src);
                            if (img != null && img.Data != null) { ph = DominantColors(DecodeImage(img.Data), 3); if (ph != null) imgSrc = src; }
                        }
                        catch { }
                    return ColorAdvisor.ProposeLogical(seg, file, ph, out guess);
                },
                list =>
                {
                    string msg = list.Count + " propositions logiques pour « " + (guess ?? "l'objet") + " »" +
                                 (photo != null ? ", dont celles tirées de ta photo" : imgSrc != null ? ", dont celles tirées de l'" + imgSrc : "") + ".";
                    if (cred != null && _seg != null)
                    {
                        string fil = mach != null ? MachineStore.Describe(mach, mixing) : null;
                        string hint = "L'utilisateur dit que cet objet est : « " + (name.Length > 0 ? name : Path.GetFileNameWithoutExtension(file)) + " ». " +
                                      "Il veut des couleurs LOGIQUES, c'est-à-dire les vraies couleurs de ce personnage ou de cet objet tel qu'on le connaît " +
                                      "(peau ou fourrure, cheveux, yeux, tenue, chaussures, accessoires, socle…), zone par zone. " +
                                      "Ta première proposition doit être la plus fidèle possible ; les suivantes, des variantes réalistes.";
                        fil = string.IsNullOrEmpty(fil) ? hint : fil + "\n" + hint;
                        string head = msg; var segNow = _seg; int lid = _loadId;
                        Dispatcher.BeginInvoke(new Action(() => { if (lid == _loadId) StartAi(segNow, file, maxC, lid, head, fil, ReferenceImages(), true); }));
                        return msg + "\nClaude (ta clé API) regarde aussi l'objet pour ses vraies couleurs…";
                    }
                    return msg + " Clique sur une proposition pour la mettre sur l'objet ; les couleurs sont ensuite faites avec tes bobines." +
                           "\nAstuce : avec une clé API Claude (menu Démarrer › « Mr Duss - clé API Claude »), Claude regarde l'objet et donne ses vraies couleurs.";
                });
        }

        /// <summary>Couleurs dominantes d'une image (fond presque blanc ignoré), par regroupement simple.</summary>
        static int[] DominantColors(BitmapSource src, int k)
        {
            if (src == null) return null;
            var b = new FormatConvertedBitmap(new TransformedBitmap(src, new ScaleTransform(64.0 / src.PixelWidth, 64.0 / src.PixelHeight)), PixelFormats.Bgra32, null, 0);
            int w = b.PixelWidth, h = b.PixelHeight; var px = new int[w * h]; b.CopyPixels(px, w * 4, 0);
            var pts = px.Where(p => ((p >> 24) & 255) > 128 && !(((p >> 16) & 255) > 235 && ((p >> 8) & 255) > 235 && (p & 255) > 235)).Select(p => p & 0xFFFFFF).ToList();
            if (pts.Count < 20) return null;
            var cen = new List<int>(); for (int i = 0; i < k; i++) cen.Add(pts[(int)((i + 0.5) * pts.Count / k)]);
            for (int it = 0; it < 8; it++)
            {
                var sr = new long[k]; var sg = new long[k]; var sb = new long[k]; var cn = new int[k];
                foreach (int p in pts)
                {
                    int best = 0; long bd = long.MaxValue;
                    for (int i = 0; i < k; i++) { long dr = ((p >> 16) & 255) - ((cen[i] >> 16) & 255), dg = ((p >> 8) & 255) - ((cen[i] >> 8) & 255), db = (p & 255) - (cen[i] & 255); long d = dr * dr + dg * dg + db * db; if (d < bd) { bd = d; best = i; } }
                    sr[best] += (p >> 16) & 255; sg[best] += (p >> 8) & 255; sb[best] += p & 255; cn[best]++;
                }
                for (int i = 0; i < k; i++) if (cn[i] > 0) cen[i] = (int)(sr[i] / cn[i]) << 16 | (int)(sg[i] / cn[i]) << 8 | (int)(sb[i] / cn[i]);
            }
            return cen.Distinct().ToArray();
        }

        /// <summary>Art libre : les teintes de la gamme mélangées dans tous les sens.</summary>
        void AddArtSchemes()
        {
            var m = CurrentMachine;
            if (m == null || !Mixing) { _colorStatus.Text = "Art libre : choisis une machine et coche les mélanges Full Spectrum."; return; }
            int steps = (int)_maxColors.SelectedItem;
            AddLocalSchemes("Art libre : mélange des teintes dans tous les sens…",
                seg => FullSpectrum.ArtFree(seg, m, steps, 30),
                list => list.Count == 0 ? "Pas assez de teintes dans ta gamme pour l'art libre."
                    : list.Count + " propositions « art libre » : les teintes de ta gamme mélangées comme elles veulent (bandes, vagues, damier, rayons, taches, spirale) et art moderne (pop et néon, glitch, façon Mondrian, pois et trame).");
        }

        void StartAi(Segmentation seg, string file, int maxC, int loadId, string offlineHead, string filaments, List<RefImage> refs, bool keyAsked = false)
        {
            _colorStatus.Text = offlineHead + "\nRecherche d'une clé API pour Claude…";
            _claudeRunning = true; int gen = ++_aiGen; UpdateColorButtons();
            Task.Run(() =>
            {
                var cred = ColorAdvisor.FindCredentials();
                LogAi(Path.GetFileName(file) + " : " + (cred == null ? "aucune clé trouvée" : "clé trouvée (" + cred.Source + "), appel de Claude") +
                      (filaments != null ? "\r\n   " + filaments : "") +
                      (refs.Count > 0 ? "\r\n   Images de référence : " + string.Join(" ; ", refs.Select(r => r.Caption)) : ""));
                if (cred == null) return (AiProposal)null;
                var sw = Stopwatch.StartNew();
                var res = ColorAdvisor.ProposeWithClaude(seg, file, maxC, cred, msg =>
                    Dispatcher.BeginInvoke(new Action(() => { if (loadId == _loadId && _claudeRunning && gen == _aiGen && !_paintMode) _colorStatus.Text = offlineHead + "\n" + msg; })), filaments, refs);
                var sb = new System.Text.StringBuilder();
                sb.AppendFormat("{0} : objet « {1} » en {2:0} s ; {3}", Path.GetFileName(file), res.ObjectName, sw.Elapsed.TotalSeconds, res.Note);
                if (res.Searches.Count > 0) sb.Append("\r\n   Recherches : " + string.Join(" | ", res.Searches));
                foreach (var w in res.WebImages) sb.Append("\r\n   Image trouvée : " + w.Caption + " — " + w.SourceUrl);
                foreach (var s in res.Schemes)
                {
                    sb.Append("\r\n   [" + s.Category + "] « " + s.Name + " » :");
                    for (int i = 0; i < s.Palette.Count; i++) sb.Append(" " + (i < s.ColorNames.Count ? s.ColorNames[i] : "") + " " + ColorExport.Hex(s.Palette[i]) + (i + 1 < s.Palette.Count ? "," : ""));
                    if (!string.IsNullOrEmpty(s.Description)) sb.Append("\r\n      " + s.Description);
                }
                LogAi(sb.ToString());
                return res;
            }).ContinueWith(t =>
            {
                if (t.IsFaulted && gen == _aiGen) LogAi(Path.GetFileName(file) + " : erreur : " + (t.Exception.InnerException ?? t.Exception).Message);
                if (loadId != _loadId || gen != _aiGen) return;   // autre fichier, ou arrêté à la demande
                _claudeRunning = false; UpdateColorButtons();
                if (t.IsFaulted)
                {
                    _colorStatus.Text = offlineHead + "\nClaude indisponible : " + (t.Exception.InnerException ?? t.Exception).Message;
                    return;
                }
                if (t.Result == null)
                {
                    // aucune clé : on propose de la saisir, puis on relance la reconnaissance
                    if (!keyAsked && KeyDialog.Ask(this) && loadId == _loadId)
                    {
                        StartAi(seg, file, maxC, loadId, offlineHead, filaments, refs, true);
                        return;
                    }
                    _colorStatus.Text = offlineHead + "\nPour la reconnaissance par Claude, il faut une clé API : lien « Clé API Claude… » ci-dessus, puis relance la proposition.";
                    return;
                }
                AcceptAi(t.Result);
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        /// <summary>Réponse de Claude reçue : ses propositions en tête, les images trouvées au-dessus de la galerie.</summary>
        List<ColorScheme> AcceptAi(AiProposal res)
        {
            var aiSchemes = ForMachine(res.Schemes);
            // les propositions hors ligne (découpage par hauteur) n'ont plus d'intérêt quand Claude a répondu
            _schemes.RemoveAll(s => (s.Original ?? s).Source == "Hors ligne");
            _schemes.InsertRange(0, aiSchemes);
            _webImages = res.WebImages ?? new List<RefImage>();
            _webSearches = res.Searches ?? new List<string>();
            RefreshSchemeList();
            _colorStatus.Text = "Objet reconnu par Claude : « " + (res.ObjectName ?? "?") + " ». " + aiSchemes.Count + " propositions" +
                                (_webImages.Count > 0 ? " d'après " + _webImages.Count + " image(s) trouvée(s) sur Internet (en haut de la liste : clic droit → « Garder »)" : " d'après ses recherches en ligne") +
                                (_savedImages.Count > 0 ? " et tes " + _savedImages.Count + " image(s) gardée(s)" : "") +
                                (res.PagesRead.Count > 0 ? ", " + res.PagesRead.Count + " page(s) de référence lue(s)" : "") +
                                (res.Measured > 0 ? " ; " + res.Measured + " couleur(s) mesurée(s) directement sur les images." : ".") +
                                (CurrentMachine == null ? "" : Mixing ? " Teintes estimées en mélangeant les bobines de « " + CurrentMachine.Name + " » (Full Spectrum)."
                                                                      : " Couleurs prises parmi les bobines de « " + CurrentMachine.Name + " »" +
                                                                        (CurrentMachine.Usable < CurrentMachine.Spools.Count ? " en service." : "."));
            if (_autoApplied && !_edited && aiSchemes.Count > 0) ApplyScheme(aiSchemes[0], true);
            return aiSchemes;
        }

        // ---- test sans appel payant : --simuler-ia <réponse.json> [--images-test <dossier>] [--hors-service <n°>]
        public static string CaptureSimulated, CaptureImagesDir;
        public static int CaptureOff;

        void SimulateAiForCapture(int maxC)
        {
            var log = new List<string>();
            try
            {
                // images numérotées comme pour Claude : d'abord celles fournies (photo, images gardées, miniature), puis celles « trouvées »
                var given = ReferenceImages();
                for (int i = 0; i < given.Count; i++) given[i].Number = i + 1;
                var imgs = new List<RefImage>();
                if (CaptureImagesDir != null && Directory.Exists(CaptureImagesDir))
                    foreach (var f in Directory.GetFiles(CaptureImagesDir, "*.jpg").OrderBy(x => x))
                        imgs.Add(new RefImage { Data = File.ReadAllBytes(f), MediaType = "image/jpeg", Caption = Path.GetFileNameWithoutExtension(f), SourceUrl = "https://example.org/" + Path.GetFileName(f), Number = given.Count + imgs.Count + 1 });
                var res = ColorAdvisor.ProposalFromToolInput(File.ReadAllText(CaptureSimulated, System.Text.Encoding.UTF8), _seg, maxC, given.Concat(imgs).ToList());
                res.WebImages.AddRange(imgs);
                res.Searches.Add("test hors ligne");
                log.Add("images : " + given.Count + " fournie(s) (dont " + _savedImages.Count + " gardée(s)), " + imgs.Count + " « trouvée(s) » ; " + res.Note);
                var list = AcceptAi(res);
                var m = CurrentMachine;
                log.Add("machine : " + (m == null ? "aucune" : m.Name + " · bobines en service " + m.Usable + "/" + m.Spools.Count + " · Full Spectrum " + Mixing));
                foreach (var s in _schemes)
                {
                    var used = MachineStore.UsedSlots(s).OrderBy(x => x).ToList();
                    log.Add("[" + CategoryOf(s) + "] " + s.Name + " · couleurs " + string.Join(",", used.Select(u => (u + 1).ToString(CultureInfo.InvariantCulture))) +
                            (s.Mixes != null ? " · bobines des mélanges " + string.Join(",", used.Where(u => u < s.Mixes.Count && s.Mixes[u] != null).SelectMany(u => s.Mixes[u].Idx).Distinct().OrderBy(x => x).Select(x => (x + 1).ToString(CultureInfo.InvariantCulture))) : ""));
                    if (m != null)
                        foreach (var mm in _machines) { string tip; int v = MachineVerdict(s, mm, out tip); log.Add("     " + (v == 0 ? "✓" : v == 1 ? "≈" : "!") + " " + tip.Split('\n')[0]); }
                }
                if (list.Count > 0) _autoApplied = true;
            }
            catch (Exception ex) { log.Add("ERREUR : " + ex); }
            try { File.WriteAllLines(_capture + ".txt", log, System.Text.Encoding.UTF8); } catch { }
            // on laisse le temps à l'application de la 1re proposition et aux miniatures, puis capture
            int ticks = 0;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            timer.Tick += delegate
            {
                ticks++;
                if (ticks == 3 && !_applyBusy && _schemes.Count > 0) ApplyScheme(_schemes[0], false);
                if (ticks < 14 || _applyBusy) return;
                timer.Stop();
                try
                {
                    _schemePanel.UpdateLayout();
                    int w = (int)Math.Ceiling(_schemePanel.ActualWidth), h = (int)Math.Ceiling(_schemePanel.ActualHeight);
                    if (w > 0 && h > 0)
                    {
                        var rtb = new RenderTargetBitmap(w + 16, h + 16, 96, 96, PixelFormats.Pbgra32);
                        var dv = new DrawingVisual();
                        using (var dc = dv.RenderOpen())
                        {
                            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x1E, 0x23, 0x29)), null, new Rect(0, 0, w + 16, h + 16));
                            dc.DrawRectangle(new VisualBrush(_schemePanel), null, new Rect(8, 8, w, h));
                        }
                        rtb.Render(dv);
                        var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
                        using (var fs = File.Create(_capture + ".galerie.png")) enc.Save(fs);
                    }
                }
                catch (Exception ex) { try { File.AppendAllText(_capture + ".txt", "capture galerie : " + ex.Message + "\r\n"); } catch { } }
                if (CaptureSend != null) { TestMultiSend(); return; }
                SaveCaptureAndClose();
            };
            timer.Start();
        }

        /// <summary>Journal des reconnaissances par Claude : %TEMP%\MrDuss\ia-journal.txt (jamais la clé).</summary>
        static void LogAi(string text)
        {
            try
            {
                string dir = Path.Combine(Path.GetTempPath(), "MrDuss");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "ia-journal.txt"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + text + "\r\n", System.Text.Encoding.UTF8);
            }
            catch { }
        }

        static Brush BrushOf(int rgb) { var b = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)); b.Freeze(); return b; }

        // ------------------------------------------------------------------ galerie des propositions
        List<RefImage> _webImages = new List<RefImage>();
        List<string> _webSearches = new List<string>();
        readonly Dictionary<ColorScheme, Image> _thumbImages = new Dictionary<ColorScheme, Image>();
        readonly Dictionary<ColorScheme, Border> _cards = new Dictionary<ColorScheme, Border>();
        readonly Dictionary<string, List<MixRecipe>> _gamuts = new Dictionary<string, List<MixRecipe>>();
        int _thumbGen;
        ColorScheme _pendingApply;

        static readonly string[][] SchemeGroups =
        {
            new[] { "Référence", "★ D'après les images trouvées sur Internet", "#F2B705" },
            new[] { "Variante", "Variantes réalistes", "#4FC3F7" },
            new[] { "Bobines", "Avec tes bobines, sans rien changer", "#81C784" },
            new[] { "Déco", "Statue, déco", "#CE93D8" },
            new[] { "Fichier", "Couleurs d'origine du fichier", "#FFB74D" },
            new[] { "Dégradé", "Dégradés Full Spectrum", "#F06292" },
            new[] { "Peinture", "Peinture à la main", "#B0BEC5" },
            new[] { "Hors ligne", "Sans IA (approximatif, d'après le nom du fichier)", "#90A4AE" },
            new[] { "", "Autres propositions", "#90A4AE" }
        };

        static string CategoryOf(ColorScheme s)
        {
            var o = s.Original ?? s;
            if (!string.IsNullOrEmpty(o.Category) && SchemeGroups.Any(g => g[0] == o.Category)) return o.Category;
            switch (o.Source)
            {
                case "Fichier": return "Fichier";
                case "Full Spectrum": return "Dégradé";
                case "Hors ligne": return "Hors ligne";
                case "Peinture": return "Peinture";
                default: return o.Source != null && o.Source.StartsWith("Claude") ? "Variante" : "";
            }
        }

        static Brush HexBrush(string hex)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze(); return b;
        }

        static string ShortMachineName(string name)
        {
            string[] brands = { "Snapmaker", "Anycubic", "Creality", "Bambu", "Bambu Lab", "Prusa", "Elegoo", "Flashforge", "FlashForge", "Qidi", "QIDI", "Sovol", "Artillery" };
            foreach (var b in brands)
                if (name.StartsWith(b + " ", StringComparison.OrdinalIgnoreCase) && name.Length > b.Length + 1) return name.Substring(b.Length + 1);
            return name;
        }

        List<MixRecipe> GamutOf(Machine m)
        {
            string key = m.Name + "|" + string.Join(",", m.Spools.Select(x => x.Rgb.ToString(CultureInfo.InvariantCulture) + (x.Off ? "x" : "")));
            List<MixRecipe> g;
            if (!_gamuts.TryGetValue(key, out g)) { g = FullSpectrum.Gamut(m); _gamuts[key] = g; }
            return g;
        }

        /// <summary>Ce que donne la proposition sur cette machine : 0 = tout est bon, 1 = presque, 2 = bobine(s) à charger.</summary>
        int MachineVerdict(ColorScheme s, Machine m, out string text)
        {
            var o = s.Original ?? s;
            var used = MachineStore.UsedSlots(o);
            var targets = new List<int>();
            foreach (int i in used.OrderBy(x => x)) if (i < o.Palette.Count && !targets.Contains(o.Palette[i] & 0xFFFFFF)) targets.Add(o.Palette[i] & 0xFFFFFF);
            bool fs = CanMix(m) && _mixing.IsChecked == true;
            var missing = new List<string>(); var okW = new List<string>(); var lines = new List<string>();
            var useCount = new int[m.Spools.Count];
            foreach (int c in targets)
            {
                double d;
                if (fs) FullSpectrum.Closest(c, GamutOf(m), out d);
                else { double d2; MachineStore.Nearest(c, m.Spools, out d2); d = Math.Sqrt(d2); }
                if (m.Spools.Count > 0) { int k = MachineStore.Nearest(c, m.Spools); if (k >= 0 && k < useCount.Length) useCount[k]++; }
                string w = MachineStore.ColorWord(c);
                bool ok = d <= (fs ? FullSpectrum.HardDeltaE : 14);
                if (ok) { if (!okW.Contains(w)) okW.Add(w); } else if (!missing.Contains(w)) missing.Add(w);
                lines.Add((ok ? "✓ " : "✗ ") + w + " " + ColorExport.Hex(c) + (ok ? (fs ? " : obtenue en mélangeant tes bobines" : " : bobine en place") : " : bobine à charger"));
            }
            string head = m.Name + (fs ? " (Full Spectrum)" : "") + " : ";
            string detail = "\n" + string.Join("\n", lines);
            if (missing.Count == 0)
            {
                text = head + (fs ? "toutes les teintes s'obtiennent avec les bobines en place" : "toutes les bobines sont en place") + "." + detail +
                       "\nClic : afficher cette proposition sur cette machine.";
                return 0;
            }
            // bobines à remplacer : celles en place qui ne servent à aucune couleur de l'image
            var useless = new List<string>();
            for (int k = 0; k < m.Spools.Count; k++)
                if (!m.Spools[k].Off && useCount[k] == 0) useless.Add((string.IsNullOrEmpty(m.Spools[k].Name) ? MachineStore.ColorWord(m.Spools[k].Rgb) : m.Spools[k].Name) + " (emplacement " + (k + 1) + ")");
            string swap = "\nÀ remplacer pour retrouver l'image d'origine : charge " + string.Join(", ", missing) +
                          (useless.Count > 0 && !fs ? " à la place de " + string.Join(", ", useless.Take(missing.Count)) : "") + ".";
            text = head + (okW.Count > 0 ? okW.Count + " couleur(s) sur " + (okW.Count + missing.Count) + " en place ; " : "aucune bobine en place pour ces couleurs ; ") +
                   "charge une bobine " + string.Join(", ", missing) + " pour la reproduire fidèlement" +
                   (fs ? "" : (targets.Count > m.Usable ? " (" + targets.Count + " couleurs pour " + m.Usable + " bobines en service)" : "")) +
                   "." + detail + swap + "\nClic : afficher cette proposition sur cette machine (couleurs les plus proches).";
            return okW.Count > 0 ? 1 : 2;
        }

        void UseSchemeOnMachine(ColorScheme s, Machine m)
        {
            var orig = s.Original ?? s;
            if (CurrentMachine == m)
            {
                var match = _schemes.FirstOrDefault(x => (x.Original ?? x) == orig);
                if (match != null) ApplyScheme(match, false);
                return;
            }
            _pendingApply = orig;
            _machineCombo.SelectedItem = m;   // → recalage de toutes les propositions, puis application de celle-ci
        }

        FrameworkElement SchemeCard(ColorScheme s, string accent)
        {
            var sc = s;
            bool est = ShowEstimate;
            var sp = new StackPanel();
            var img = new Image { Width = 127, Height = 118, Stretch = Stretch.Uniform };
            _thumbImages[s] = img;
            var thumbBox = new Border { Background = new SolidColorBrush(Color.FromRgb(0xE9, 0xEB, 0xEE)), CornerRadius = new CornerRadius(6), Child = img, Margin = new Thickness(0, 0, 0, 4) };
            sp.Children.Add(thumbBox);
            sp.Children.Add(new TextBlock { Text = s.Name, Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 12, TextWrapping = TextWrapping.Wrap });
            var sw = new WrapPanel { Margin = new Thickness(0, 4, 0, 3) };
            var used = MachineStore.UsedSlots(s);
            for (int i = 0; i < s.Palette.Count; i++)
            {
                if (!used.Contains(i)) continue;
                int shown = Shown(s, i, est);
                bool hard = Hard(s, i);
                sw.Children.Add(new Border
                {
                    Width = 16, Height = 16, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 3, 3), Background = BrushOf(shown),
                    BorderBrush = hard ? Brushes.Orange : new SolidColorBrush(Color.FromRgb(0x5A, 0x63, 0x6E)), BorderThickness = new Thickness(hard ? 2 : 1),
                    ToolTip = (i < s.ColorNames.Count ? s.ColorNames[i] + " " : "") + ColorExport.Hex(shown) +
                              (s.Mixed && s.Recipes != null && i < s.Recipes.Count ? "\nMélange : " + s.Recipes[i] + " (estimé " + ColorExport.Hex(s.Palette[i]) + ")" : "") +
                              (hard ? "\n! Difficile avec les bobines chargées" : "")
                });
            }
            sp.Children.Add(sw);
            // une seule pastille : ce que donne la proposition avec les bobines en place sur l'imprimante choisie
            var cm = CurrentMachine;
            if (cm != null)
            {
                string tip; int v = MachineVerdict(s, cm, out tip);
                string missing = null;
                if (v > 0)
                {
                    int a = tip.IndexOf("charge une bobine", StringComparison.Ordinal), b = tip.IndexOf(" pour la reproduire", StringComparison.Ordinal);
                    if (a >= 0 && b > a) missing = tip.Substring(a, b - a);
                    int n0 = tip.IndexOf(" couleur(s) sur ", StringComparison.Ordinal);
                    if (v == 1 && n0 > 0)
                    {
                        int st = tip.LastIndexOf(' ', n0 - 1) + 1, en = tip.IndexOf(" en place", n0, StringComparison.Ordinal);
                        if (en > n0) missing = tip.Substring(st, n0 - st) + "/" + tip.Substring(n0 + 16, en - n0 - 16) + " en place · " + (missing ?? "");
                    }
                }
                sp.Children.Add(new Border
                {
                    CornerRadius = new CornerRadius(6), Padding = new Thickness(4, 0, 4, 1), Margin = new Thickness(0, 1, 0, 2), HorizontalAlignment = HorizontalAlignment.Left,
                    Background = v == 0 ? new SolidColorBrush(Color.FromRgb(0x23, 0x4A, 0x2E)) : v == 1 ? new SolidColorBrush(Color.FromRgb(0x4A, 0x45, 0x23)) : new SolidColorBrush(Color.FromRgb(0x52, 0x2E, 0x22)),
                    ToolTip = tip,
                    Child = new TextBlock
                    {
                        Text = v == 0 ? "✓ bobines en place" : v == 1 ? "◐ " + (missing ?? "certaines bobines en place") : "✗ pas en place · " + (missing ?? "bobine à charger"), FontSize = 9.5, TextWrapping = TextWrapping.Wrap,
                        Foreground = v == 0 ? new SolidColorBrush(Color.FromRgb(0x9B, 0xE0, 0xA8)) : v == 1 ? new SolidColorBrush(Color.FromRgb(0xF0, 0xD8, 0x7A)) : new SolidColorBrush(Color.FromRgb(0xFF, 0xAB, 0x91))
                    }
                });
            }
            string desc = (s.Original ?? s).Description;
            string refUrl = (s.Original ?? s).RefUrl;
            var card = new Border
            {
                Width = 143, Margin = new Thickness(0, 0, 5, 6), Padding = new Thickness(6, 6, 6, 5), CornerRadius = new CornerRadius(8), Cursor = Cursors.Hand,
                Background = new SolidColorBrush(Color.FromRgb(0x2B, 0x31, 0x39)), BorderThickness = new Thickness(2),
                BorderBrush = new SolidColorBrush(Color.FromRgb(0x3A, 0x42, 0x4C)), Child = sp,
                ToolTip = s.Name + (string.IsNullOrEmpty(desc) ? "" : "\n" + desc) + (string.IsNullOrEmpty(refUrl) ? "" : "\nRéférence : " + refUrl) + "\nClic : afficher sur le modèle"
            };
            card.MouseEnter += delegate { if (!IsCurrentCard(sc)) card.BorderBrush = HexBrush(accent); };
            card.MouseLeave += delegate { HighlightCards(); };
            card.MouseLeftButtonUp += delegate { if (!_applyBusy) ApplyScheme(sc, false); };
            _cards[s] = card;
            return card;
        }

        bool IsCurrentCard(ColorScheme s)
        {
            if (_currentSource == null) return false;
            return (s.Original ?? s) == (_currentSource.Original ?? _currentSource);
        }

        void HighlightCards()
        {
            foreach (var kv in _cards)
                kv.Value.BorderBrush = IsCurrentCard(kv.Key) ? Brushes.White : new SolidColorBrush(Color.FromRgb(0x3A, 0x42, 0x4C));
        }

        FrameworkElement GroupHeader(string text, string accent, int count)
        {
            var dp = new DockPanel { Margin = new Thickness(0, 8, 0, 5) };
            dp.Children.Add(new Border { Width = 4, Background = HexBrush(accent), CornerRadius = new CornerRadius(2), Margin = new Thickness(0, 0, 7, 0) });
            dp.Children.Add(new TextBlock { Text = text + "  (" + count + ")", Foreground = HexBrush(accent), FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            return dp;
        }

        List<RefImage> _savedImages = new List<RefImage>();   // images gardées pour ce modèle (Images\Mr Duss\<modèle>)

        static bool SameImage(RefImage a, RefImage b)
        {
            return a != null && b != null && ((a.SourceUrl != null && a.SourceUrl == b.SourceUrl) || (a.Data != null && b.Data != null && a.Data.SequenceEqual(b.Data)));
        }

        /// <summary>
        /// Bande des images de référence : celles gardées pour ce modèle (✓), puis celles que Claude vient de trouver.
        /// Clic : ouvrir la page · clic droit : garder, retirer, enregistrer sous, couleurs au pinceau.
        /// </summary>
        FrameworkElement WebImagesStrip()
        {
            var sp = new StackPanel();
            var found = _webImages.Where(w => !_savedImages.Any(s => SameImage(s, w))).ToList();
            var all = _savedImages.Concat(found).ToList();
            var head = new DockPanel();
            var links = new TextBlock { FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 8, 0, 5) };
            DockPanel.SetDock(links, Dock.Right);
            Action<string, Action> link = (text, act) =>
            {
                var h = new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run(text)) { Foreground = new SolidColorBrush(Color.FromRgb(0x7F, 0xB8, 0xFF)) };
                h.Click += delegate { act(); };
                if (links.Inlines.Count > 0) links.Inlines.Add(new System.Windows.Documents.Run("  ·  ") { Foreground = SubBrush });
                links.Inlines.Add(h);
            };
            if (found.Count > 0) link("Tout garder (" + found.Count + ")", delegate { foreach (var f in found) KeepImage(f, false); AfterImagesChanged("Images gardées pour ce modèle : " + _savedImages.Count + "."); });
            link("Ouvrir le dossier", delegate { OpenImagesFolder(); });
            head.Children.Add(links);
            head.Children.Add(GroupHeader(_savedImages.Count > 0 && found.Count == 0 ? "Images de référence gardées pour ce modèle"
                                        : _savedImages.Count > 0 ? "Images de référence (✓ = gardées pour ce modèle)" : "Images trouvées sur Internet par Claude", "#F2B705", all.Count));
            sp.Children.Add(head);
            var wp = new WrapPanel();
            foreach (var r in all)
            {
                var rr = r;
                bool kept = _savedImages.Contains(r);
                BitmapImage bi = null;
                try
                {
                    bi = new BitmapImage();
                    bi.BeginInit(); bi.StreamSource = new MemoryStream(r.Data); bi.DecodePixelHeight = 180; bi.CacheOption = BitmapCacheOption.OnLoad; bi.EndInit(); bi.Freeze();
                }
                catch { continue; }
                string host = "";
                try { host = new Uri(r.PageUrl ?? r.SourceUrl).Host; } catch { }
                var grid = new Grid();
                grid.Children.Add(new Image { Source = bi, Height = 90, Stretch = Stretch.Uniform });
                if (kept)
                    grid.Children.Add(new Border
                    {
                        Background = new SolidColorBrush(Color.FromArgb(0xD0, 0x1B, 0x5E, 0x20)), CornerRadius = new CornerRadius(8), Padding = new Thickness(5, 0, 5, 1),
                        HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 3, 3, 0),
                        Child = new TextBlock { Text = "✓ gardée", Foreground = Brushes.White, FontSize = 10 }
                    });
                var b = new Border
                {
                    Height = 92, Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(6), ClipToBounds = true, Cursor = Cursors.Hand,
                    BorderBrush = kept ? new SolidColorBrush(Color.FromRgb(0x66, 0xBB, 0x6A)) : new SolidColorBrush(Color.FromRgb(0x5A, 0x63, 0x6E)), BorderThickness = new Thickness(kept ? 2 : 1),
                    Child = grid,
                    ToolTip = r.Caption + (host.Length > 0 ? "\n" + host : "") + (kept ? "\nGardée pour ce modèle : renvoyée à Claude à chaque proposition." : "") +
                              "\nClic : " + (host.Length > 0 ? "ouvrir la page" : "ouvrir l'image") + " · Clic droit : garder, enregistrer, couleurs au pinceau"
                };
                b.MouseLeftButtonUp += delegate
                {
                    if (rr.PageUrl != null || rr.SourceUrl != null) OpenUrl(rr.PageUrl ?? rr.SourceUrl);
                    else if (rr.SavedPath != null) { try { Process.Start(new ProcessStartInfo(rr.SavedPath) { UseShellExecute = true }); } catch { } }
                };
                var menu = new ContextMenu();
                if (!kept)
                {
                    var mk = new MenuItem { Header = "Garder cette image pour ce modèle", FontWeight = FontWeights.SemiBold };
                    mk.Click += delegate { KeepImage(rr, true); };
                    menu.Items.Add(mk);
                }
                else
                {
                    var mr = new MenuItem { Header = "Ne plus garder cette image (corbeille)" };
                    mr.Click += delegate
                    {
                        try { RefLibrary.Remove(rr); _savedImages.Remove(rr); AfterImagesChanged("Image retirée (mise à la corbeille)."); }
                        catch (Exception ex) { MessageBox.Show(this, "Impossible de retirer l'image : " + ex.Message, "Mr Duss"); }
                    };
                    menu.Items.Add(mr);
                }
                var ms = new MenuItem { Header = "Enregistrer l'image sous…" }; ms.Click += delegate { SaveImageAs(rr); };
                var m2 = new MenuItem { Header = "Prendre ses couleurs pour le pinceau (image de référence)" }; m2.Click += delegate { UseWebImage(rr); };
                menu.Items.Add(ms); menu.Items.Add(m2);
                if (host.Length > 0) { var m1 = new MenuItem { Header = "Ouvrir la page (" + host + ")" }; m1.Click += delegate { OpenUrl(rr.PageUrl ?? rr.SourceUrl); }; menu.Items.Add(m1); }
                b.ContextMenu = menu;
                wp.Children.Add(b);
            }
            sp.Children.Add(wp);
            if (_webSearches.Count > 0)
                sp.Children.Add(new TextBlock { Text = "Recherches : « " + string.Join(" », « ", _webSearches) + " »", Foreground = SubBrush, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) });
            return sp;
        }

        void KeepImage(RefImage r, bool refresh)
        {
            try
            {
                RefLibrary.Save(_file, r);
                if (!_savedImages.Contains(r)) _savedImages.Add(r);
                if (refresh) AfterImagesChanged("Image gardée pour ce modèle (" + _savedImages.Count + " en tout) : elle sera renvoyée à Claude à chaque proposition. Dossier : " + RefLibrary.Folder(_file));
            }
            catch (Exception ex) { MessageBox.Show(this, "Impossible de garder l'image : " + ex.Message, "Mr Duss"); }
        }

        void AfterImagesChanged(string msg)
        {
            if (_schemes.Count > 0) RefreshSchemeList();
            else
            {
                _schemePanel.Children.Clear();
                if (_savedImages.Count > 0 || _webImages.Count > 0) _schemePanel.Children.Add(WebImagesStrip());
            }
            if (msg != null) _colorStatus.Text = msg;
        }

        void OpenImagesFolder()
        {
            try
            {
                string dir = RefLibrary.Folder(_file);
                Directory.CreateDirectory(dir);
                Process.Start("explorer.exe", "\"" + dir + "\"");
            }
            catch (Exception ex) { MessageBox.Show(this, "Impossible d'ouvrir le dossier : " + ex.Message, "Mr Duss"); }
        }

        void SaveImageAs(RefImage r)
        {
            string cap = SafeName(string.IsNullOrWhiteSpace(r.Caption) ? "image de référence" : r.Caption);
            var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "Image JPEG (*.jpg)|*.jpg", FileName = SafeName(Path.GetFileNameWithoutExtension(_file) + " - " + cap) };
            if (dlg.ShowDialog(this) != true) return;
            try { File.WriteAllBytes(dlg.FileName, r.Data); _colorStatus.Text = "Image enregistrée : " + dlg.FileName; }
            catch (Exception ex) { MessageBox.Show(this, "Impossible d'enregistrer l'image : " + ex.Message, "Mr Duss"); }
        }

        static void OpenUrl(string url)
        {
            Uri u;
            if (url == null || !Uri.TryCreate(url, UriKind.Absolute, out u) || (u.Scheme != "https" && u.Scheme != "http")) return;
            try { Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true }); } catch { }
        }

        void UseWebImage(RefImage r)
        {
            try
            {
                BitmapSource src;
                using (var ms = new MemoryStream(r.Data)) src = BitmapFrame.Create(ms, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                string host = "";
                try { host = new Uri(r.PageUrl ?? r.SourceUrl).Host; } catch { }
                SetRefImage(src, "Internet — " + (string.IsNullOrEmpty(r.Caption) ? host : r.Caption));
            }
            catch (Exception ex) { MessageBox.Show(this, "Image illisible : " + ex.Message, "Mr Duss"); }
        }

        void RefreshSchemeList()
        {
            _schemePanel.Children.Clear();
            _thumbImages.Clear(); _cards.Clear();
            if (_webImages.Count > 0 || _savedImages.Count > 0) _schemePanel.Children.Add(WebImagesStrip());
            if (_schemes.Count > 0)
                _schemePanel.Children.Add(new TextBlock
                {
                    Text = "Clic sur une carte : afficher · pastilles = résultat sur chaque machine (✓ prêt, ≈ approché, ! bobine à charger ; clic = choisir la machine)",
                    Foreground = SubBrush, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0)
                });
            foreach (var g in SchemeGroups)
            {
                var list = _schemes.Where(s => CategoryOf(s) == g[0]).ToList();
                if (list.Count == 0) continue;
                _schemePanel.Children.Add(GroupHeader(g[1], g[2], list.Count));
                var wp = new WrapPanel();
                foreach (var s in list) wp.Children.Add(SchemeCard(s, g[2]));
                _schemePanel.Children.Add(wp);
            }
            HighlightCards();
            RenderThumbs();
            UpdateColorButtons();
        }

        /// <summary>Miniatures colorées des propositions, calculées en arrière-plan une par une.</summary>
        void RenderThumbs()
        {
            var seg = _seg;
            if (seg == null || _thumbImages.Count == 0) return;
            int gen = ++_thumbGen;
            bool est = ShowEstimate;
            var todo = _thumbImages.Keys.ToList();
            Task.Run(() =>
            {
                foreach (var s in todo)
                {
                    if (gen != _thumbGen) return;
                    if (s.Labels == null || s.Labels.Length != seg.TriangleCount) continue;
                    int[] pix;
                    try { pix = ColorAdvisor.RenderThumb(seg, TriangleColors(s, est), 128); }
                    catch { continue; }
                    var bmp = BitmapSource.Create(128, 128, 96, 96, PixelFormats.Bgra32, null, pix, 128 * 4);
                    bmp.Freeze();
                    var sc = s;
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        Image im;
                        if (gen == _thumbGen && _thumbImages.TryGetValue(sc, out im)) im.Source = bmp;
                    }));
                }
            });
        }

        /// <summary>Couleur affichée : pour un mélange, la vraie couleur voulue (ou le rendu estimé si demandé).</summary>
        static int Shown(ColorScheme s, int i, bool estimate)
        {
            return s.Mixed && s.Targets != null && !estimate && i < s.Targets.Count ? s.Targets[i] : s.Palette[i];
        }

        static string RecipeOf(ColorScheme s, int i)
        {
            return s.Recipes != null && i >= 0 && i < s.Recipes.Count ? s.Recipes[i] : "mélange à recalculer";
        }

        static bool Hard(ColorScheme s, int i)
        {
            return s.Mixed && s.MixError != null && i < s.MixError.Count && s.MixError[i] > FullSpectrum.HardDeltaE;
        }

        static int[] TriangleColors(ColorScheme s, bool estimate)
        {
            // imprimante sans mélange, « Vraies couleurs voulues » : l'image d'origine, pas les bobines les plus proches
            if (!estimate && !s.Mixed && s.Wanted != null && s.Original != null && s.Original.Labels != null && s.Labels != null && s.Original.Labels.Length == s.Labels.Length)
            {
                var o = s.Original; var w = new int[s.Wanted.Count];
                for (int i = 0; i < w.Length; i++) w[i] = unchecked((int)0xFF000000) | s.Wanted[i];
                var cw = new int[o.Labels.Length];
                for (int t = 0; t < cw.Length; t++) cw[t] = w[Math.Min(w.Length - 1, (int)o.Labels[t])];
                return cw;
            }
            var pal = new int[s.Palette.Count];
            for (int i = 0; i < pal.Length; i++) pal[i] = unchecked((int)0xFF000000) | Shown(s, i, estimate);
            var c = new int[s.Labels.Length];
            for (int t = 0; t < c.Length; t++) c[t] = pal[Math.Min(pal.Length - 1, (int)s.Labels[t])];
            return c;
        }

        void ApplyScheme(ColorScheme scheme, bool auto, bool edited = false)
        {
            if (_seg == null || _applyBusy || _painting) return;
            _applyBusy = _applyingScheme = true; UpdateColorButtons();
            var seg = _seg; int loadId = _loadId; bool est = ShowEstimate;
            // ce qui était affiché reste récupérable (« Annuler » / Ctrl+Z), y compris les couleurs du fichier
            PushUndo(true);
            if (!_aiRunning && !_claudeRunning) _colorStatus.Text = "Application de « " + scheme.Name + " »…";
            Task.Run(() =>
            {
                var cur = scheme.Clone();
                if (scheme.Refine) cur.Labels = seg.RefineLabels(scheme.Labels, scheme.IslandFrac);
                var map = new Dictionary<MeshGeometry3D, int[]>();
                var parts = BuildGeometry(seg.Model, TriangleColors(cur, est), map);
                return Tuple.Create(cur, parts, map);
            }).ContinueWith(t =>
            {
                _applyBusy = _applyingScheme = false;
                if (loadId != _loadId) return;
                if (t.IsFaulted) { _colorStatus.Text = "Erreur : " + (t.Exception.InnerException ?? t.Exception).Message; UpdateColorButtons(); return; }
                _current = t.Result.Item1; _currentSource = scheme; _parts = t.Result.Item2; _partTris = t.Result.Item3;
                _hasColors = true; _colorBar.Visibility = Visibility.Collapsed;
                _activeColor = 0; _autoApplied = auto; _edited = edited;
                ClearStrokeOverlay(int.MaxValue);
                ApplyMaterials();
                // une erreur d'affichage ne doit pas laisser l'écran à moitié à jour sans rien dire
                try { RefreshPalette(); }
                catch (Exception ex) { Program.LogCrash(ex); _colorStatus.Text = "Couleurs appliquées, mais la palette n'a pas pu s'afficher : " + ex.Message; }
                HighlightCards();
                UpdateColorButtons();
                if (!_aiRunning && !_claudeRunning && !auto) _colorStatus.Text = "« " + _current.Name + " » affichée. Retouche au besoin, puis « Envoyer au slicer ».";
                if (_capture != null && CaptureSend != null)
                {
                    // test d'envoi à plusieurs imprimantes : une seule fois (les recalages réappliquent la proposition)
                    if (!_sendTestStarted) { _sendTestStarted = true; Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(TestMultiSend)); }
                }
                else if (_capture != null && CaptureWithColors)
                    Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(SaveCaptureAndClose));
                if (_capture != null && CapturePaint && !_paintTested)
                {
                    _paintTested = true;
                    Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(TestPaint));
                }
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        void RefreshPalette()
        {
            _palettePanel.Children.Clear();
            if (_current == null) { _paletteBox.Visibility = Visibility.Collapsed; if (_colorShowBox != null) _colorShowBox.Visibility = Visibility.Collapsed; return; }
            _paletteBox.Visibility = Visibility.Visible;
            // toujours à sa place ; grisée pour une proposition sans mélange (rien à estimer)
            if (_colorShowBox != null) _colorShowBox.Visibility = Visibility.Visible;
            _showEstimate.IsEnabled = _current.Mixed;
            bool slots = _current.Slots, est = ShowEstimate;
            var used = slots ? MachineStore.UsedSlots(_current) : null;
            if (_activeColor >= _current.Palette.Count) _activeColor = 0;
            _palettePanel.Children.Clear();
            var hardNames = new List<string>();
            var pm = CurrentMachine;
            Func<int, bool> offSlot = k => pm != null && _current.MachineName == pm.Name && k < pm.Spools.Count && !pm.CanUse(k);
            for (int i = 0; i < _current.Palette.Count; i++)
            {
                int idx = i;
                int rgb = Shown(_current, i, est);
                int r = (rgb >> 16) & 255, g = (rgb >> 8) & 255, b = rgb & 255;
                bool hard = Hard(_current, i);
                if (hard) hardNames.Add(i < _current.ColorNames.Count ? _current.ColorNames[i] : ColorExport.Hex(rgb));
                var sw = new Border
                {
                    Width = 30, Height = 30, CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 0, 6, 0), Background = BrushOf(rgb),
                    BorderBrush = i == _activeColor ? Brushes.White : hard ? Brushes.Orange : new SolidColorBrush(Color.FromRgb(0x5A, 0x63, 0x6E)),
                    BorderThickness = new Thickness(i == _activeColor || hard ? 3 : 1), Cursor = Cursors.Hand,
                    Opacity = slots && offSlot(i) ? 0.25 : slots && !used.Contains(i) ? 0.45 : 1.0,
                    ToolTip = slots && offSlot(i) ? "Bobine " + (i + 1) + " : HORS SERVICE (clic sur sa pastille, à côté de « Machine », pour la remettre)" :
                              _current.Mixed
                        ? "Couleur " + (i + 1) + " : " + (i < _current.ColorNames.Count ? _current.ColorNames[i] + " " : "") +
                          "\nVoulue : " + ColorExport.Hex(_current.Targets != null && i < _current.Targets.Count ? _current.Targets[i] : _current.Palette[i]) + " · estimée avec tes bobines : " + ColorExport.Hex(_current.Palette[i]) +
                          "\nMélange : " + RecipeOf(_current, i) +
                          (hard ? "\n! Pas vraiment atteignable avec les bobines chargées (charge une bobine " + MachineStore.ColorWord(_current.Targets[i]) + ")" : "") +
                          "\nClic : couleur active · Clic droit : changer la couleur voulue"
                        : (slots ? "Bobine " : "Filament ") + (i + 1) + " : " + (i < _current.ColorNames.Count ? _current.ColorNames[i] + " " : "") + ColorExport.Hex(rgb) +
                          (slots && !used.Contains(i) ? " (pas utilisée par cette proposition)" : "") +
                          (slots ? "\nClic : couleur active · Clic droit : modifier les bobines de la machine" : "\nClic : couleur active · Clic droit : changer la teinte")
                };
                if (slots || hard)
                    sw.Child = new TextBlock
                    {
                        Text = slots ? (i + 1).ToString(CultureInfo.InvariantCulture) : "!", FontSize = slots ? 11 : 14, FontWeight = FontWeights.Bold,
                        Foreground = 0.299 * r + 0.587 * g + 0.114 * b > 140 ? Brushes.Black : Brushes.White,
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                    };
                sw.MouseLeftButtonUp += delegate { _activeColor = idx; RefreshPalette(); };
                sw.MouseRightButtonUp += delegate { if (_current != null && _current.Slots) EditSpools(); else ChangePaletteColor(idx); };
                _palettePanel.Children.Add(sw);
            }
            if (_current.Palette.Count == 0) { _paletteHint.Text = ""; return; }
            string act = _activeColor < _current.ColorNames.Count ? _current.ColorNames[_activeColor] : ColorExport.Hex(_current.Palette[_activeColor]);
            var mach = CurrentMachine;
            _paletteHint.Text = _current.Mixed
                ? "Couleur active : " + act + " = " + RecipeOf(_current, _activeColor) + " (Orca calcule la recette exacte)." +
                  (hardNames.Count > 0 ? "\n! " + string.Join(", ", hardNames) + " : pas vraiment atteignable avec les bobines chargées" +
                      (mach != null ? " — " + FullSpectrum.MissingAdvice(_current, mach) : "") + "." : "") +
                  "\nCtrl+clic sur le modèle : repeindre toute la région de même couleur · Maj+clic : repeindre une seule zone."
                : "Couleur active : " + act + (slots ? " (bobine " : " (filament ") + (_activeColor + 1) + ")." +
                                (slots ? " Machine : " + _current.MachineName + "." : "") +
                                "\nCtrl+clic sur le modèle : repeindre toute la région de même couleur · Maj+clic : repeindre une seule zone.";
            if (_paintMode) { _paletteHint.Text = "Mode peinture : choisis la couleur dans le panneau « Pinceau » ci-dessus."; RefreshPaintPanel(); }
        }

        void ChangePaletteColor(int i)
        {
            if (_current == null || _applyBusy) return;
            bool mixed = _current.Mixed && _current.Targets != null && CurrentMachine != null && _gamut != null;
            int c = mixed ? _current.Targets[i] : _current.Palette[i];
            using (var dlg = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb((c >> 16) & 255, (c >> 8) & 255, c & 255) })
            {
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                int rgb = (dlg.Color.R << 16) | (dlg.Color.G << 8) | dlg.Color.B;
                if (mixed) FullSpectrum.SetTarget(_current, i, rgb, CurrentMachine, _gamut);
                else _current.Palette[i] = rgb;
                if (i < _current.ColorNames.Count) _current.ColorNames[i] = "Personnalisée";
            }
            _edited = true;
            RebuildFromCurrent();
        }

        int HitTriangle(Point pt)
        {
            Point3D p; return HitTriangle(pt, out p);
        }

        /// <summary>Triangle du modèle sous le point de l'écran (et point touché en 3D) ; -1 si rien.</summary>
        int HitTriangle(Point pt, out Point3D hit)
        {
            int found = -1; var hp = new Point3D();
            VisualTreeHelper.HitTest(_viewport, null, r =>
            {
                var rr = r as RayMeshGeometry3DHitTestResult;
                int[] tris;
                if (rr != null && rr.MeshHit != null && _partTris.TryGetValue(rr.MeshHit, out tris))
                {
                    int local = rr.VertexIndex1 / 3;
                    if (local >= 0 && local < tris.Length) { found = tris[local]; hp = rr.PointHit; return HitTestResultBehavior.Stop; }
                }
                return HitTestResultBehavior.Continue;
            }, new PointHitTestParameters(pt));
            hit = hp;
            return found;
        }

        void PaintAt(Point pt, bool singleZone)
        {
            if (_current == null || _seg == null || _applyBusy) return;
            int t = HitTriangle(pt);
            if (t < 0) return;
            PushUndo();
            if (singleZone)
            {
                int p = _seg.TriPatch[t];
                for (int i = 0; i < _seg.TriangleCount; i++) if (_seg.TriPatch[i] == p) _current.Labels[i] = (byte)_activeColor;
            }
            else
                foreach (int i in _seg.FloodSameLabel(_current.Labels, t)) _current.Labels[i] = (byte)_activeColor;
            _edited = true;
            RebuildFromCurrent();
        }

        void RebuildFromCurrent()
        {
            RefreshDussPanel();
            if (_current == null) return;
            // instantané pris ici : le pinceau peut continuer pendant le calcul
            var colors = TriangleColors(_current, ShowEstimate);
            var m = _model; int loadId = _loadId; int seq = ++_rebuildSeq; int upto = _strokeId;
            _applyBusy = true; UpdateColorButtons();
            RefreshPalette();
            Task.Run(() =>
            {
                var map = new Dictionary<MeshGeometry3D, int[]>();
                return Tuple.Create(BuildGeometry(m, colors, map), map);
            }).ContinueWith(t =>
            {
                if (seq != _rebuildSeq) return;   // un calcul plus récent est en route
                _applyBusy = false;
                if (loadId != _loadId || t.IsFaulted) { UpdateColorButtons(); return; }
                _parts = t.Result.Item1; _partTris = t.Result.Item2;
                ApplyMaterials(); ClearStrokeOverlay(upto); RefreshPalette(); UpdateColorButtons();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        void ResetToOriginal(bool fromHistory = false)
        {
            if (_model == null || _applyBusy) return;
            if (!fromHistory && _current != null) PushUndo(true);
            _current = null;
            _hasColors = _model.HasColors;
            _colorBar.Visibility = _hasColors ? Visibility.Collapsed : Visibility.Visible;
            var m = _model; int loadId = _loadId;
            _applyBusy = true; UpdateColorButtons();
            Task.Run(() =>
            {
                var map = new Dictionary<MeshGeometry3D, int[]>();
                return Tuple.Create(BuildGeometry(m, m.C, map), map);
            }).ContinueWith(t =>
            {
                _applyBusy = false;
                if (loadId != _loadId || t.IsFaulted) { UpdateColorButtons(); return; }
                _parts = t.Result.Item1; _partTris = t.Result.Item2;
                ApplyMaterials(); RefreshPalette(); UpdateColorButtons();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        // ------------------------------------------------------------------ peinture au pinceau
        static readonly Brush AccentBrush = new SolidColorBrush(Color.FromRgb(0x1F, 0x6F, 0xB2));

        /// <summary>Petit pinceau fluo (déco) devant le texte du bouton de peinture.</summary>
        static object PaintLabel(string text)
        {
            Func<string, Brush> fb = h => new SolidColorBrush((Color)ColorConverter.ConvertFromString(h));
            var c = new Canvas { Width = 24, Height = 24 };
            c.Children.Add(new System.Windows.Shapes.Line { X1 = 20.5, Y1 = 3.5, X2 = 12.2, Y2 = 11.8, Stroke = fb("#FF2BD6"), StrokeThickness = 3.6, StrokeStartLineCap = PenLineCap.Round });
            c.Children.Add(new System.Windows.Shapes.Line { X1 = 12.6, Y1 = 11.4, X2 = 9.8, Y2 = 14.2, Stroke = fb("#00F0FF"), StrokeThickness = 4.4 });
            c.Children.Add(new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M10.4 15.0 C9.0 13.4 6.4 13.6 5.4 15.5 C4.6 17.0 4.9 19.2 2.8 21.0 C6.2 21.7 9.5 20.6 10.7 18.3 C11.3 17.2 11.2 15.9 10.4 15.0 Z"),
                Fill = fb("#39FF14")
            });
            foreach (var d in new[] { new { X = 15.0, Y = 17.0, S = 3.2, C = "#FFF200" }, new { X = 19.0, Y = 13.0, S = 2.4, C = "#FF2BD6" }, new { X = 18.6, Y = 19.4, S = 2.2, C = "#00F0FF" } })
            {
                var e = new System.Windows.Shapes.Ellipse { Width = d.S, Height = d.S, Fill = fb(d.C) };
                Canvas.SetLeft(e, d.X); Canvas.SetTop(e, d.Y); c.Children.Add(e);
            }
            var icon = new Viewbox
            {
                Width = 20, Height = 20, Child = c, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
                Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(0x39, 0xFF, 0x14), BlurRadius = 9, ShadowDepth = 0, Opacity = 0.85 }
            };
            var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(icon);
            sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            return sp;
        }

        DispatcherTimer _paintWait;

        void TogglePaint()
        {
            if (_model == null || _model.TriangleCount == 0) return;
            if (_painting) EndStroke();
            _paintMode = !_paintMode;
            if (_paintMode) _btnPaint.Background = AccentBrush; else _btnPaint.ClearValue(Control.BackgroundProperty);
            _btnPaint.Content = PaintLabel(_paintMode ? "Peinture artistique (clique pour finir)" : "Peinture artistique : peignez vous-même");
            _paintBox.Visibility = _paintMode ? Visibility.Visible : Visibility.Collapsed;
            _hint.Text = _paintMode ? PaintHint : DefaultHint;
            _brushCursor.Visibility = Visibility.Collapsed;
            if (_paintMode)
            {
                if (_current == null && (_applyBusy || _aiRunning))
                {
                    // un calcul est en cours : le pinceau s'ouvre tout de suite, le modèle est préparé dès que le calcul finit
                    _colorStatus.Text = "Le pinceau se prépare (un calcul de couleurs finit)…";
                    if (_paintWait == null)
                    {
                        _paintWait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
                        _paintWait.Tick += delegate
                        {
                            if (!_paintMode || _current != null) { _paintWait.Stop(); if (_paintMode) RefreshPaintPanel(); return; }
                            if (!_applyBusy && !_aiRunning) { _paintWait.Stop(); EnsurePaintScheme(); }
                        };
                    }
                    _paintWait.Start();
                }
                else if (_current == null) EnsurePaintScheme();
                else _colorStatus.Text = "Peinture sur « " + _current.Name + " » : choisis une couleur dans le panneau « Pinceau », puis peins directement sur le modèle.";
            }
            else if (_current != null && _edited)
                _colorStatus.Text = "Peinture terminée. « Envoyer au slicer » envoie le modèle tel que tu l'as peint.";
            RefreshPalette();
            RefreshPaintPanel();
            UpdateColorButtons();
        }

        /// <summary>Pas encore de mise en couleur : on part des couleurs du fichier, sinon de la bobine 1 partout.</summary>
        void EnsurePaintScheme()
        {
            if (_current != null || _applyBusy || _aiRunning) return;
            var model = _model; var seg0 = _seg; int loadId = _loadId;
            var mach = CurrentMachine;
            int first = mach != null ? Enumerable.Range(0, mach.Spools.Count).FirstOrDefault(i => mach.CanUse(i)) : 0;
            int baseRgb = mach != null && mach.Spools.Count > 0 ? mach.Spools[first].Rgb & 0xFFFFFF : 0xD9D4CC;
            string baseName = mach != null && mach.Spools.Count > 0 ? mach.Spools[first].Name : "Gris clair";
            _aiRunning = true; UpdateColorButtons();
            _colorStatus.Text = "Préparation du modèle pour la peinture…";
            Mouse.OverrideCursor = Cursors.AppStarting;
            Task.Run(() =>
            {
                var seg = seg0 ?? Segmentation.Build(model, 30);
                ColorScheme b = model.HasColors ? ColorAdvisor.FromModelColors(seg, 16) : null;
                if (b == null)
                {
                    b = new ColorScheme();
                    b.Palette.Add(baseRgb); b.ColorNames.Add(baseName);
                    b.Labels = new byte[seg.TriangleCount];
                }
                b.Name = "Peinture à la main"; b.Source = "Peinture"; b.Refine = false;
                b.Description = model.HasColors ? "Couleurs d'origine du fichier, retouchées au pinceau." : "Modèle peint au pinceau.";
                return Tuple.Create(seg, b);
            }).ContinueWith(t =>
            {
                Mouse.OverrideCursor = null;
                _aiRunning = false;
                if (loadId != _loadId) return;
                UpdateColorButtons();
                if (t.IsFaulted) { _colorStatus.Text = "Échec : " + (t.Exception.InnerException ?? t.Exception).Message; return; }
                _seg = t.Result.Item1;
                var s = ForMachine(new[] { t.Result.Item2 })[0];
                ApplyScheme(s, true, true);
                _colorStatus.Text = "Peinture : choisis une couleur dans le panneau « Pinceau », puis peins directement sur le modèle (clic gauche maintenu)." +
                    (Mixing ? " Les teintes de peau, de cheveux… sont des mélanges Full Spectrum de tes bobines." : "");
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        double BrushRadius { get { return _seg == null || _brushSize == null ? 1 : _seg.Diag * _brushSize.Value / 100; } }

        double BrushScreenRadius()
        {
            double w = Math.Max(1, _viewHost.ActualWidth);
            double unitsPerPixel = 2 * _dist * Math.Tan(_camera.FieldOfView * Math.PI / 360) / w;   // champ de vision horizontal
            return BrushRadius / Math.Max(1e-9, unitsPerPixel);
        }

        void MoveBrushCursor(Point p)
        {
            if (!_paintMode || !IsBrushTool || _current == null || _seg == null) { _brushCursor.Visibility = Visibility.Collapsed; return; }
            double r = Math.Max(2, BrushScreenRadius());
            _brushCursor.Width = _brushCursor.Height = 2 * r;
            Canvas.SetLeft(_brushCursor, p.X - r); Canvas.SetTop(_brushCursor, p.Y - r);
            _brushCursor.Visibility = Visibility.Visible;
        }

        void UpdateBrushLabel()
        {
            if (_brushLabel == null) return;
            _brushLabel.Text = _seg != null ? "rayon " + BrushRadius.ToString(BrushRadius < 10 ? "0.0" : "0", CultureInfo.GetCultureInfo("fr-FR")) + " mm" : "";
        }

        static bool SameChoice(PaintChoice a, PaintChoice b)
        {
            if (a == null || b == null) return false;
            if (a.Spool >= 0 || b.Spool >= 0) return a.Spool == b.Spool;
            if (a.PaletteIndex >= 0 || b.PaletteIndex >= 0) return a.PaletteIndex == b.PaletteIndex;
            return a.IsTarget && b.IsTarget && a.Target == b.Target;
        }

        /// <summary>Couleur du pinceau, ramenée à un choix valable pour la mise en couleur affichée.</summary>
        PaintChoice CurrentPaintChoice()
        {
            var m = CurrentMachine; var pc = _paintColor; var s = _current;
            bool ok = pc != null && s != null &&
                      (pc.IsTarget ||
                       (pc.Spool >= 0 && m != null && pc.Spool < m.Spools.Count && m.CanUse(pc.Spool)) ||
                       (pc.PaletteIndex >= 0 && pc.PaletteIndex < s.Palette.Count));
            if (!ok)
            {
                int first = m != null ? Enumerable.Range(0, m.Spools.Count).FirstOrDefault(i => m.CanUse(i)) : 0;
                if (s != null && m != null && m.Spools.Count > 0 && (s.Slots || s.Mixed)) pc = new PaintChoice { Spool = first, Name = m.Spools[first].Name };
                else pc = new PaintChoice { PaletteIndex = 0, Name = s != null && s.ColorNames.Count > 0 ? s.ColorNames[0] : "" };
                _paintColor = pc;
            }
            return pc;
        }

        static void EnsureMixLists(ColorScheme s)
        {
            int n = s.Palette.Count;
            if (s.Targets == null) s.Targets = new List<int>(s.Palette);
            if (s.Recipes == null) s.Recipes = new List<string>();
            if (s.Mixes == null) s.Mixes = new List<MixRecipe>();
            if (s.MixError == null) s.MixError = new List<double>();
            while (s.Targets.Count < n) s.Targets.Add(s.Palette[s.Targets.Count]);
            while (s.Recipes.Count < n) s.Recipes.Add("");
            while (s.Mixes.Count < n) s.Mixes.Add(null);
            while (s.MixError.Count < n) s.MixError.Add(0);
            while (s.ColorNames.Count < n) s.ColorNames.Add("");
        }

        static int AddEntry(ColorScheme s, int shown, string name, int target, MixRecipe mix, string recipe, double err)
        {
            if (s.Mixed) EnsureMixLists(s);
            while (s.ColorNames.Count < s.Palette.Count) s.ColorNames.Add("");
            s.Palette.Add(shown); s.ColorNames.Add(name ?? "");
            if (s.Mixed) { s.Targets.Add(target); s.Recipes.Add(recipe ?? ""); s.Mixes.Add(mix); s.MixError.Add(err); }
            return s.Palette.Count - 1;
        }

        /// <summary>
        /// N° de couleur (dans la mise en couleur affichée) à peindre pour ce choix : bobine n° k, mélange Full Spectrum
        /// le plus proche d'une teinte voulue (ajouté au besoin), ou couleur libre. -1 si impossible.
        /// </summary>
        int PaintIndex(PaintChoice pc)
        {
            var s = _current; var m = CurrentMachine;
            if (s == null || pc == null) return -1;
            if (pc.PaletteIndex >= 0) return pc.PaletteIndex < s.Palette.Count ? pc.PaletteIndex : -1;
            bool sameMachine = m != null && s.MachineName == m.Name;
            if (s.Slots)
            {
                if (!sameMachine) return -1;
                if (pc.Spool >= 0) return pc.Spool < s.Palette.Count ? pc.Spool : -1;
                return MachineStore.Nearest(pc.Target, m.Spools);
            }
            if (s.Mixed && sameMachine)
            {
                if (_gamut == null) _gamut = FullSpectrum.Gamut(m);
                EnsureMixLists(s);
                if (pc.Spool >= 0)
                {
                    if (pc.Spool >= m.Spools.Count) return -1;
                    for (int i = 0; i < s.Palette.Count; i++)
                        if (s.Mixes[i] != null && s.Mixes[i].Idx.Length == 1 && s.Mixes[i].Idx[0] == pc.Spool) return i;
                    if (s.Palette.Count >= 250) return -1;
                    int rgb = m.Spools[pc.Spool].Rgb & 0xFFFFFF;
                    var rec = new MixRecipe { Idx = new[] { pc.Spool }, Pct = new[] { 100 }, Rgb = rgb, Lab = MachineStore.Lab(rgb) };
                    return AddEntry(s, rgb, m.Spools[pc.Spool].Name, rgb, rec, rec.Text(m), 0);
                }
                for (int i = 0; i < s.Palette.Count; i++) if ((s.Targets[i] & 0xFFFFFF) == pc.Target) return i;
                if (s.Palette.Count >= 250) return -1;
                double d; var r = FullSpectrum.Closest(pc.Target, _gamut, out d);
                return AddEntry(s, r.Rgb, pc.Name, pc.Target, r, r.Text(m), d);
            }
            // couleurs libres (pas de machine)
            int c = pc.IsTarget ? pc.Target : (m != null && pc.Spool >= 0 && pc.Spool < m.Spools.Count ? m.Spools[pc.Spool].Rgb & 0xFFFFFF : -1);
            if (c < 0) return -1;
            for (int i = 0; i < s.Palette.Count; i++) if ((s.Palette[i] & 0xFFFFFF) == c) return i;
            if (s.Palette.Count >= 250) return -1;
            return AddEntry(s, c, pc.Name, c, null, null, 0);
        }

        static Color ColorOf(int rgb) { return Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb); }

        void BeginStroke(Point pt)
        {
            if (_current == null || _seg == null || _applyingScheme) return;
            Point3D hp;
            int t = HitTriangle(pt, out hp);
            if (t < 0) return;
            if (_refining) { _colorStatus.Text = "Un instant : je redécoupe les grands triangles pour un trait plus précis…"; return; }
            if (_tool == "decal" && _decalPx == null) { PlaceDecal(t, hp, true); return; }   // pas d'image : le message seulement
            if (_tool == "decal")
            {
                // autour du logo, triangles redécoupés (≈ 100 sur la largeur) avant de le poser : bords nets, pas « en escalier »
                double dw = _decalSize != null ? _decalSize.Value : _seg.Diag * 0.3;
                int t0 = t; var hp0 = hp;
                RefineAround(Math.Max(0.15, dw / 100), hp, dw * 0.9, 2500000, par =>
                {
                    int tt = t0;
                    if (par != null)
                    {
                        var V = _model.V; double bd = double.MaxValue;
                        for (int i = 0; i < par.Length; i++)
                        {
                            if (par[i] != t0) continue;
                            int o = i * 9;
                            double dx = (V[o] + V[o + 3] + V[o + 6]) / 3 - hp0.X, dy = (V[o + 1] + V[o + 4] + V[o + 7]) / 3 - hp0.Y, dz = (V[o + 2] + V[o + 5] + V[o + 8]) / 3 - hp0.Z;
                            double d = dx * dx + dy * dy + dz * dz;
                            if (d < bd) { bd = d; tt = i; }
                        }
                    }
                    PlaceDecal(tt, hp0, true);
                });
                return;
            }
            var pc = CurrentPaintChoice();
            PushUndo();
            int count0 = _current.Palette.Count;
            int idx = PaintIndex(pc);
            if (idx < 0 || idx > 255)
            {
                _undo.RemoveAt(_undo.Count - 1);
                _colorStatus.Text = "Impossible d'ajouter cette couleur (trop de couleurs dans cette mise en couleur).";
                return;
            }
            _strokeIdx = (byte)idx; _activeColor = idx;
            _strokeColor = ColorOf(Shown(_current, idx, ShowEstimate));
            _strokeId++;
            _stroke = new HashSet<int>();
            if (IsBrushTool)
            {
                _painting = true; _viewHost.CaptureMouse();
                _lastPaintPt = pt;
                _strokeP.Clear(); _strokeOrig.Clear(); _strokeLevel.Clear(); _blendIdx.Clear();
                DabAt(t, hp); _lastDabHit = hp; _hasLastDab = true;
                FlushStrokeOverlay();
                if (_current.Palette.Count != count0) RefreshPalette();
                return;
            }
            List<int> tris;
            if (_tool == "zone") { tris = new List<int>(); int p = _seg.TriPatch[t]; for (int i = 0; i < _seg.TriangleCount; i++) if (_seg.TriPatch[i] == p) tris.Add(i); }
            else if (_tool == "fill")
            {
                double ang = _fillAngle != null ? _fillAngle.Value : 30;
                tris = _seg.SmartFill(t, ang, (float)(0.35 + ang / 60.0 * 1.3));
            }
            else if (_tool == "region") tris = _seg.FloodSameLabel(_current.Labels, t);
            else if (_tool == "piece") tris = _seg.Piece(t);
            else tris = Enumerable.Range(0, _seg.TriangleCount).ToList();
            foreach (int i in tris) _current.Labels[i] = _strokeIdx;
            _edited = true;
            RebuildFromCurrent();
        }

        void PaintTris(List<int> tris)
        {
            var lab = _current.Labels;
            foreach (int t in tris)
                if (lab[t] != _strokeIdx) { lab[t] = _strokeIdx; _stroke.Add(t); _strokePending.Add(t); }
        }

        void ContinueStroke(Point pt)
        {
            if (_current == null || _seg == null || _stroke == null) return;
            var d = pt - _lastPaintPt;
            double len = d.Length;
            bool fine = _tool == "pencil";
            if (len < (fine ? 1 : 2)) return;
            // crayon : pas serrés, pour un trait continu même très fin
            double step = Math.Max(fine ? 1.5 : 3, BrushScreenRadius() * (fine ? 0.4 : 0.6));
            // assez de touches pour un trait continu, même quand la souris va vite (avant : 8 au plus → trait en pointillés)
            int n = Math.Min(fine ? 400 : 200, Math.Max(1, (int)Math.Ceiling(len / step)));
            // un trait reste sur la surface où il a commencé : un point touché trop loin du précédent (bord de l'objet,
            // autre pièce derrière, fond) est ignoré au lieu de faire une tache ailleurs
            double mmPerPx = BrushRadius / Math.Max(0.5, BrushScreenRadius());
            double jump = Math.Max(BrushRadius * 3, step * mmPerPx * 4) + 0.5;
            int count0 = _current.Palette.Count;
            for (int k = 1; k <= n; k++)
            {
                var q = _lastPaintPt + d * (k / (double)n);
                Point3D hp; int t = HitTriangle(q, out hp);
                if (t < 0) continue;
                if (_hasLastDab && (hp - _lastDabHit).Length > jump) continue;
                DabAt(t, hp); _lastDabHit = hp; _hasLastDab = true;
            }
            _lastPaintPt = pt;
            FlushStrokeOverlay();
            if (_current.Palette.Count != count0) RefreshPalette();
        }

        /// <summary>
        /// Une touche de l'outil de dessin autour du point touché : pinceau et crayon = disque plein ; fusain = plein au centre,
        /// grain sur les bords ; aérographe = pluie de points ; estompe = fondu de la couleur dans celle du dessous (paliers 25 à 100 %).
        /// </summary>
        void DabAt(int t, Point3D hp)
        {
            double R = BrushRadius;
            var tris = _seg.Brush(t, hp.X, hp.Y, hp.Z, R);
            if (_tool == "brush" || _tool == "pencil") { PaintTris(tris); return; }
            var cen = _seg.Cen; var lab = _current.Labels;
            foreach (int u in tris)
            {
                double dx = cen[u * 3] - hp.X, dy = cen[u * 3 + 1] - hp.Y, dz = cen[u * 3 + 2] - hp.Z;
                double f = Math.Min(1, Math.Sqrt(dx * dx + dy * dy + dz * dz) / Math.Max(1e-9, R));   // 0 au centre, 1 au bord
                if (_tool == "blend")
                {
                    int level = Math.Max(1, (int)Math.Ceiling((1 - f) * 4 - 1e-9));
                    if (f > 0.92) continue;
                    int prev; if (_strokeLevel.TryGetValue(u, out prev) && prev >= level) continue;
                    byte orig; if (!_strokeOrig.TryGetValue(u, out orig)) { orig = lab[u]; _strokeOrig[u] = orig; }
                    _strokeLevel[u] = level;
                    int idx;
                    if (level >= 4 || orig == _strokeIdx) idx = _strokeIdx;
                    else if (_current.Slots) idx = _rng.NextDouble() < level / 4.0 ? _strokeIdx : orig;   // une bobine par couleur : fondu en points
                    else idx = BlendIndex(orig, level);
                    if (idx >= 0 && idx <= 255) SetLabel(u, (byte)idx);
                    continue;
                }
                // fusain : 90 % au centre → 25 % au bord ; aérographe : 30 % au centre → 0 au bord (repasser pour charger)
                double p = _tool == "charcoal" ? 0.9 - 0.65 * f : 0.3 * (1 - f * f);
                double pOld; _strokeP.TryGetValue(u, out pOld);
                if (p <= pOld) continue;
                _strokeP[u] = p;
                if (_rng.NextDouble() < (p - pOld) / Math.Max(1e-9, 1 - pOld)) SetLabel(u, _strokeIdx);
            }
        }

        Point3D _lastDabHit; bool _hasLastDab;

        void SetLabel(int u, byte idx)
        {
            var lab = _current.Labels;
            if (lab[u] != idx) { lab[u] = idx; _stroke.Add(u); _strokePending.Add(u); }
        }

        int TargetOf(int i)
        {
            var s = _current;
            return (s.Mixed && s.Targets != null && i < s.Targets.Count ? s.Targets[i] : s.Palette[i]) & 0xFFFFFF;
        }

        /// <summary>Estompe : couleur (mélange Full Spectrum, ou couleur libre) entre celle du pinceau et celle du dessous, palier 1 à 3 (25 à 75 %).</summary>
        int BlendIndex(byte orig, int level)
        {
            long key = ((long)orig << 16) | ((long)_strokeIdx << 8) | (long)level;
            int idx;
            if (_blendIdx.TryGetValue(key, out idx) && idx < _current.Palette.Count) return idx;
            if (orig >= _current.Palette.Count) return -1;
            int rgb = MixRgb(TargetOf(_strokeIdx), TargetOf(orig), level / 4.0);
            string nm = _strokeIdx < _current.ColorNames.Count ? _current.ColorNames[_strokeIdx] : "";
            idx = PaintIndex(new PaintChoice { IsTarget = true, Target = rgb, Name = "Estompe " + (level * 25) + " %" + (nm.Length > 0 ? " " + nm : "") });
            if (idx >= 0) _blendIdx[key] = idx;
            return idx;
        }

        /// <summary>Mélange de deux couleurs (part wa de a) en lumière linéaire, comme l'œil voit des couches alternées.</summary>
        static int MixRgb(int a, int b, double wa)
        {
            Func<int, int, double> lin = (c, sh) => { double v = ((c >> sh) & 255) / 255.0; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); };
            Func<double, int> back = v => { v = v <= 0.0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055; return Math.Max(0, Math.Min(255, (int)Math.Round(v * 255))); };
            int r = back(lin(a, 16) * wa + lin(b, 16) * (1 - wa)), g = back(lin(a, 8) * wa + lin(b, 8) * (1 - wa)), bl = back(lin(a, 0) * wa + lin(b, 0) * (1 - wa));
            return (r << 16) | (g << 8) | bl;
        }

        static double ToolDefaultMm(string tool)
        {
            switch (tool) { case "pencil": return 0.5; case "charcoal": return 3; case "blend": return 4; case "airbrush": return 6; default: return 2.5; }
        }

        static double[] ToolPresetsMm(string tool)
        {
            switch (tool)
            {
                case "pencil": return new[] { 0.3, 0.5, 0.8, 1.2, 2.0 };
                case "charcoal": return new[] { 1.5, 3.0, 5.0, 8.0, 12.0 };
                case "blend": return new[] { 2.0, 4.0, 6.0, 10.0, 15.0 };
                case "airbrush": return new[] { 3.0, 6.0, 10.0, 15.0, 25.0 };
                default: return new[] { 1.0, 2.0, 3.0, 5.0, 8.0, 12.0 };
            }
        }

        /// <summary>Remet le curseur de taille sur la taille gardée pour l'outil choisi.</summary>
        void ApplyToolSize()
        {
            if (!IsBrushTool || _seg == null || _brushSize == null) return;
            double mm; if (!_toolMm.TryGetValue(_tool, out mm)) mm = ToolDefaultMm(_tool);
            SetBrushMm(mm);
        }

        // ------------------------------------------------------------------ autocollant (image posée sur l'objet)
        /// <summary>Image de l'autocollant (transparence gardée), 800 px au plus.</summary>
        /// <summary>
        /// Case texte : on tape un texte, on choisit police, gras, italique et couleur (une bobine) ; il devient un autocollant
        /// à poser sur l'objet, puis à déplacer / agrandir / tourner avec le cadre à poignées.
        /// </summary>
        void TextDecal()
        {
            if (_model == null) { _colorStatus.Text = "Texte : ouvre d'abord un objet 3D."; return; }
            var dark = new SolidColorBrush(Color.FromRgb(0x22, 0x27, 0x2E));
            var w = new Window { Title = "Mr Duss — texte sur l'objet", Owner = this, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize,
                                 WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = dark };
            w.Resources.Add(typeof(Button), ButtonStyle());
            var sp = new StackPanel { Margin = new Thickness(14), Width = 420 };
            Func<string, TextBlock> lbl = t => new TextBlock { Text = t, Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 3) };
            sp.Children.Add(lbl("Ton texte :"));
            var txt = new TextBox { Text = _lastText ?? "I love you", FontSize = 16, AcceptsReturn = true, Padding = new Thickness(4) };
            sp.Children.Add(txt);
            sp.Children.Add(lbl("Police :"));
            var fonts = new ComboBox { MaxDropDownHeight = 360 };
            foreach (var ff in Fonts.SystemFontFamilies.OrderBy(f => f.Source))
                fonts.Items.Add(new TextBlock { Text = ff.Source, FontFamily = ff, FontSize = 15, Tag = ff });
            fonts.SelectedIndex = 0;
            string want = _lastFont ?? "Arial Black";
            for (int i = 0; i < fonts.Items.Count; i++) if (((TextBlock)fonts.Items[i]).Text == want) { fonts.SelectedIndex = i; break; }
            sp.Children.Add(fonts);
            var opts = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            var bold = new CheckBox { Content = "Gras", Foreground = Brushes.White, Margin = new Thickness(0, 0, 16, 0), IsChecked = _lastBold };
            var ital = new CheckBox { Content = "Italique", Foreground = Brushes.White, IsChecked = _lastItalic };
            opts.Children.Add(bold); opts.Children.Add(ital);
            sp.Children.Add(opts);
            sp.Children.Add(lbl("Couleur :"));
            int col = _lastTextColor >= 0 ? _lastTextColor : DefaultInkColor();
            var preview = new TextBlock { FontSize = 40, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
            Action refresh = null;
            sp.Children.Add(ColorPicker(col, cc => { col = cc; refresh(); }));
            sp.Children.Add(lbl("Aperçu :"));
            sp.Children.Add(new Border { Background = new SolidColorBrush(Color.FromRgb(0xEE, 0xEE, 0xEE)), CornerRadius = new CornerRadius(6), Padding = new Thickness(10), Child = preview, MinHeight = 70 });
            refresh = () =>
            {
                preview.Text = txt.Text;
                var tbf = fonts.SelectedItem as TextBlock; if (tbf != null) preview.FontFamily = (FontFamily)tbf.Tag;
                preview.FontWeight = bold.IsChecked == true ? FontWeights.Bold : FontWeights.Normal;
                preview.FontStyle = ital.IsChecked == true ? FontStyles.Italic : FontStyles.Normal;
                preview.Foreground = new SolidColorBrush(ColorOf(col));
            };
            txt.TextChanged += delegate { refresh(); }; fonts.SelectionChanged += delegate { refresh(); };
            bold.Click += delegate { refresh(); }; ital.Click += delegate { refresh(); };
            refresh();
            sp.Children.Add(new TextBlock { Foreground = SubBrush, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0),
                Text = "Le texte se pose en couleur sur l'objet : clique où tu veux le mettre, puis déplace-le, agrandis-le par les coins et tourne-le avec le cadre. " +
                       "Pour un texte en relief ou enfoncé (en mm), utilise l'outil Texte du slicer (clic droit sur l'objet › Ajouter une pièce › Texte)." });
            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            var ok = new Button { Content = FilIcons.Label("decal", "Poser sur l'objet"), IsDefault = true, Padding = new Thickness(12, 6, 12, 6),
                                  Background = new SolidColorBrush(Color.FromRgb(0x2E, 0x9E, 0x4F)), FontWeight = FontWeights.Bold };
            var cancel = new Button { Content = "Annuler", IsCancel = true, Padding = new Thickness(12, 6, 12, 6) };
            ok.Click += delegate { w.DialogResult = true; };
            btns.Children.Add(cancel); btns.Children.Add(ok);
            sp.Children.Add(btns);
            w.Content = sp;
            txt.Focus(); txt.SelectAll();
            if (w.ShowDialog() != true || string.IsNullOrWhiteSpace(txt.Text)) return;
            _lastText = txt.Text; _lastBold = bold.IsChecked == true; _lastItalic = ital.IsChecked == true; _lastTextColor = col;
            var fsel = fonts.SelectedItem as TextBlock; if (fsel != null) _lastFont = fsel.Text;
            // rendu net (sans anticrénelage) : seulement la couleur du texte sur fond blanc, le blanc est ignoré à la pose
            var big = new TextBlock { Text = txt.Text, FontFamily = preview.FontFamily, FontSize = 180, FontWeight = preview.FontWeight, FontStyle = preview.FontStyle,
                                      Foreground = new SolidColorBrush(ColorOf(col)), TextAlignment = TextAlignment.Center };
            TextOptions.SetTextRenderingMode(big, TextRenderingMode.Aliased);
            RenderOptions.SetEdgeMode(big, EdgeMode.Aliased);
            var host = new Border { Background = Brushes.White, Padding = new Thickness(24, 10, 24, 10), Child = big };
            host.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            host.Arrange(new Rect(host.DesiredSize)); host.UpdateLayout();
            int pw = Math.Max(8, (int)Math.Ceiling(host.ActualWidth)), ph = Math.Max(8, (int)Math.Ceiling(host.ActualHeight));
            var rtb = new RenderTargetBitmap(pw, ph, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(host); rtb.Freeze();
            if (!_paintMode) TogglePaint();
            _tool = "decal"; RefreshPaintPanel();
            if (_decalBg != null) _decalBg.IsChecked = true;
            if (_decalColors != null) _decalColors.SelectedIndex = 0;
            SetDecalImage(rtb, "Texte « " + (txt.Text.Length > 20 ? txt.Text.Substring(0, 20) + "…" : txt.Text) + " »");
            _colorStatus.Text = "Texte prêt : clique sur l'objet à l'endroit où tu veux le poser, puis ajuste-le avec le cadre (coins = taille, ↻ = rotation, glisser = déplacer).";
        }
        string _lastText, _lastFont; bool _lastBold, _lastItalic; int _lastTextColor = -1;

        // ---------- unité des dimensions (mm, cm, m) ----------
        static string UnitFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MrDuss", "unite.txt"); } }
        static string _unit = LoadUnit();
        double[] _infoDims; string _infoHead, _infoTail;
        static string LoadUnit() { try { string u = File.ReadAllText(UnitFile).Trim(); if (u == "cm" || u == "m" || u == "mm") return u; } catch { } return "mm"; }
        static void SaveUnit() { try { Directory.CreateDirectory(Path.GetDirectoryName(UnitFile)); File.WriteAllText(UnitFile, _unit); } catch { } }

        /// <summary>Une longueur (en mm) dans l'unité choisie, avec son unité.</summary>
        public static string Len(double mm)
        {
            var ci = CultureInfo.GetCultureInfo("fr-FR");
            if (_unit == "cm") return (mm / 10).ToString("0.##", ci) + " cm";
            if (_unit == "m") return (mm / 1000).ToString("0.###", ci) + " m";
            return mm.ToString("0.##", ci) + " mm";
        }

        void UpdateInfoText()
        {
            RefreshCost();
            if (_infoDims == null) return;
            var ci = CultureInfo.GetCultureInfo("fr-FR");
            double k = _unit == "cm" ? 0.1 : _unit == "m" ? 0.001 : 1;
            string fmt = _unit == "m" ? "0.###" : "0.##";
            string dims = (_infoDims[0] * k).ToString(fmt, ci) + " × " + (_infoDims[1] * k).ToString(fmt, ci) + " × " + (_infoDims[2] * k).ToString(fmt, ci) + " " + _unit;
            string other = _unit == "mm" ? "  (" + (_infoDims[0] / 10).ToString("0.#", ci) + " × " + (_infoDims[1] / 10).ToString("0.#", ci) + " × " + (_infoDims[2] / 10).ToString("0.#", ci) + " cm)"
                                         : "  (" + _infoDims[0].ToString("0.#", ci) + " × " + _infoDims[1].ToString("0.#", ci) + " × " + _infoDims[2].ToString("0.#", ci) + " mm)";
            _info.Text = "Dimensions : " + dims + other + _infoTail;
            _infoFile.Text = (_infoHead ?? "").TrimEnd('\n');
        }

        int DefaultInkColor()
        {
            var m = CurrentMachine;
            if (m != null) for (int i = 0; i < m.Spools.Count; i++) if (m.CanUse(i) && (m.Spools[i].Rgb & 0xFFFFFF) != 0xFFFFFF) return m.Spools[i].Rgb & 0xFFFFFF;
            return 0x1E1E1E;
        }

        /// <summary>Choix d'une couleur : les bobines de la machine, puis toute la gamme Full Spectrum (mélanges) si les mélanges sont cochés.</summary>
        StackPanel ColorPicker(int initial, Action<int> changed)
        {
            var m = CurrentMachine;
            var spools = m != null ? Enumerable.Range(0, m.Spools.Count).Where(i => m.CanUse(i)).Select(i => m.Spools[i].Rgb & 0xFFFFFF).Distinct().ToList() : new List<int>();
            if (spools.Count == 0) spools = new List<int> { 0x1E1E1E, 0xE72F1D, 0x1E88E5, 0xF8F81C };
            var fs = new List<int>();
            try { if (m != null && Mixing) fs = FullSpectrum.Palette(m, 64).Where(r => r.Idx.All(j => m.CanUse(j))).Select(r => r.Rgb & 0xFFFFFF).Where(q => !spools.Contains(q)).Distinct().ToList(); } catch { }
            var all = new List<Border>(); var sp = new StackPanel();
            int cur = initial;
            Action mark = () => { foreach (var bd in all) bd.BorderThickness = new Thickness((int)bd.Tag == cur ? 3 : 1); };
            Func<List<int>, double, WrapPanel> row = (list, size) =>
            {
                var wp = new WrapPanel();
                foreach (int c0 in list)
                {
                    int cc = c0; bool hard;
                    var bd = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size / 4), Margin = new Thickness(0, 0, 5, 5), Cursor = Cursors.Hand,
                                          Background = new SolidColorBrush(ColorOf(cc)), BorderBrush = Brushes.White, Tag = cc,
                                          ToolTip = m != null ? TargetTip(MachineStore.ColorWord(cc), cc, m, Mixing, out hard) : ColorExport.Hex(cc) };
                    bd.MouseLeftButtonDown += delegate { cur = cc; mark(); changed(cc); };
                    all.Add(bd); wp.Children.Add(bd);
                }
                return wp;
            };
            sp.Children.Add(new TextBlock { Text = "Tes bobines :", Foreground = SubBrush, FontSize = 11, Margin = new Thickness(0, 0, 0, 3) });
            sp.Children.Add(row(spools, 28));
            if (fs.Count > 0)
            {
                sp.Children.Add(new TextBlock { Text = "★ Toute ta gamme Full Spectrum (" + fs.Count + " mélanges de tes bobines) :", Foreground = SubBrush, FontSize = 11, Margin = new Thickness(0, 4, 0, 3) });
                sp.Children.Add(row(fs, 20));
            }
            else sp.Children.Add(new TextBlock { Text = "Coche les mélanges Full Spectrum dans la fenêtre principale pour avoir toute la gamme ici.", Foreground = SubBrush, FontSize = 11, TextWrapping = TextWrapping.Wrap });
            mark();
            return sp;
        }

        /// <summary>Logo sur l'objet : une image posée comme un autocollant, en couleurs ou d'une seule couleur (bobine ou mélange Full Spectrum).</summary>
        void LogoDecal()
        {
            if (_model == null) { _colorStatus.Text = "Logo : ouvre d'abord un objet 3D."; return; }
            var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Choisis ton logo", Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.tif;*.tiff|Tous les fichiers|*.*" };
            if (dlg.ShowDialog(this) != true) return;
            BitmapSource src;
            try { src = DecodeImage(File.ReadAllBytes(dlg.FileName)); }
            catch (Exception ex) { MessageBox.Show(this, "Image illisible : " + ex.Message, "Mr Duss"); return; }
            if (src == null) return;
            if (src.PixelWidth > 1000 || src.PixelHeight > 1000)
            {
                double sc = 1000.0 / Math.Max(src.PixelWidth, src.PixelHeight);
                src = new TransformedBitmap(src, new ScaleTransform(sc, sc));
            }
            var b32 = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
            int w = b32.PixelWidth, h = b32.PixelHeight; var px = new int[w * h]; b32.CopyPixels(px, w * 4, 0);
            var win = new Window { Title = "Mr Duss — logo sur l'objet", Owner = this, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize,
                                   WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = new SolidColorBrush(Color.FromRgb(0x22, 0x27, 0x2E)) };
            win.Resources.Add(typeof(Button), ButtonStyle());
            var sp = new StackPanel { Margin = new Thickness(14), Width = 440 };
            var img = new Image { Height = 170, Stretch = Stretch.Uniform, Margin = new Thickness(0, 0, 0, 8) };
            sp.Children.Add(new Border { Background = Brushes.White, CornerRadius = new CornerRadius(6), Padding = new Thickness(8), Child = img });
            var rbCol = new RadioButton { Content = "En couleurs, comme le logo", IsChecked = true, Foreground = Brushes.White, Margin = new Thickness(0, 4, 0, 2),
                                          ToolTip = "Chaque couleur du logo devient une bobine ou un mélange Full Spectrum de tes bobines (multicolore dans le slicer)." };
            var nb = new ComboBox { Width = 70, Margin = new Thickness(8, 0, 0, 0) };
            for (int k = 2; k <= 8; k++) nb.Items.Add(k.ToString(CultureInfo.InvariantCulture));
            nb.SelectedIndex = 2;
            var colRow = new StackPanel { Orientation = Orientation.Horizontal }; colRow.Children.Add(rbCol);
            colRow.Children.Add(new TextBlock { Text = "  couleurs gardées :", Foreground = SubBrush, VerticalAlignment = VerticalAlignment.Center }); colRow.Children.Add(nb);
            sp.Children.Add(colRow);
            var rbOne = new RadioButton { Content = "D'une seule couleur (choisis-la ci-dessous)", Foreground = Brushes.White, Margin = new Thickness(0, 4, 0, 6) };
            sp.Children.Add(rbOne);
            int one = DefaultInkColor();
            Action upd = () => { img.Source = rbOne.IsChecked == true ? OneColorLogo(px, w, h, one) : src; };
            sp.Children.Add(ColorPicker(one, cc => { one = cc; rbOne.IsChecked = true; upd(); }));
            rbCol.Checked += delegate { upd(); }; rbOne.Checked += delegate { upd(); };
            upd();
            sp.Children.Add(new TextBlock { Foreground = SubBrush, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0),
                Text = "Le fond blanc ou transparent du logo est ignoré. Ensuite : clique sur l'objet pour le poser, et ajuste-le avec le cadre (coins = taille, ↻ = rotation, glisser = déplacer). " +
                       "Tu peux le repeindre au pinceau avec n'importe quelle teinte de ta gamme, et le mettre en relief (Pinceau › Autocollant › « Mettre en relief »)." });
            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            var ok = new Button { Content = FilIcons.Label("decal", "Poser sur l'objet"), IsDefault = true, Padding = new Thickness(12, 6, 12, 6),
                                  Background = new SolidColorBrush(Color.FromRgb(0x2E, 0x9E, 0x4F)), FontWeight = FontWeights.Bold };
            var cancel = new Button { Content = "Annuler", IsCancel = true, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 8, 0) };
            ok.Click += delegate { win.DialogResult = true; };
            btns.Children.Add(cancel); btns.Children.Add(ok); sp.Children.Add(btns);
            win.Content = sp;
            if (win.ShowDialog() != true) return;
            bool single = rbOne.IsChecked == true;
            var final = single ? OneColorLogo(px, w, h, one) : src;
            if (!_paintMode) TogglePaint();
            _tool = "decal"; RefreshPaintPanel();
            if (_decalBg != null) _decalBg.IsChecked = true;
            if (_decalColors != null) _decalColors.SelectedIndex = single ? 0 : Math.Max(0, nb.SelectedIndex);
            SetDecalImage(final, "Logo « " + Path.GetFileNameWithoutExtension(dlg.FileName) + " »");
            _colorStatus.Text = "Logo prêt" + (single ? " (une seule couleur)" : " (en couleurs)") + " : clique sur l'objet pour le poser, puis ajuste-le avec le cadre.";
        }

        static BitmapSource OneColorLogo(int[] px, int w, int h, int rgb)
        {
            var o = new int[px.Length];
            for (int i = 0; i < px.Length; i++)
            {
                int p = px[i], a = (p >> 24) & 255, r = (p >> 16) & 255, g = (p >> 8) & 255, b = p & 255;
                bool bg = a < 128 || (r > 235 && g > 235 && b > 235);
                o[i] = bg ? unchecked((int)0xFFFFFFFF) : unchecked((int)0xFF000000) | (rgb & 0xFFFFFF);
            }
            var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, o, w * 4); bmp.Freeze();
            return bmp;
        }
        Slider _reliefDepth;

        /// <summary>
        /// Embosser : l'autocollant posé (texte ou image) devient un vrai relief 3D. Chaque point de l'image est une petite colonne
        /// qui part un peu sous la surface et ressort de la hauteur choisie, dans la couleur de l'image ; le tout est ajouté à l'objet
        /// dans un nouveau 3MF coloré, qui s'ouvre (le fichier d'origine n'est pas touché).
        /// </summary>
        void EmbossDecal()
        {
            Point3D c; Vector3D U, V; double hw, hh;
            if (_model == null || _seg == null || _decalPx == null || _decalBefore == null || !DecalFrame(out c, out U, out V, out hw, out hh))
            { _colorStatus.Text = "Relief : pose d'abord le texte ou l'image sur l'objet (un clic sur l'objet), puis « Mettre en relief »."; return; }
            var N = Vector3D.CrossProduct(U, V); N.Normalize();
            double depth = _reliefDepth != null ? _reliefDepth.Value : 1.0;
            bool bg = _decalBg == null || _decalBg.IsChecked == true;
            var pal = DecalPalette(DecalColorCount(), bg);
            int gx = (int)Math.Max(20, Math.Min(280, hw * 2 / 0.25)), gy = Math.Max(4, (int)Math.Round(gx * hh / hw));
            var cell = new int[gx * gy];   // 0 = vide, sinon couleur RGB | 0x1000000
            for (int j = 0; j < gy; j++)
                for (int i = 0; i < gx; i++)
                {
                    int px = Math.Min(_decalW - 1, (int)((i + 0.5) / gx * _decalW)), py = Math.Min(_decalH - 1, (int)((j + 0.5) / gy * _decalH));
                    int a = _decalPx[py * _decalW + px], rgb = a & 0xFFFFFF;
                    if (((a >> 24) & 255) < 128) continue;
                    if (bg && ((rgb >> 16) & 255) > 235 && ((rgb >> 8) & 255) > 235 && (rgb & 255) > 235) continue;
                    int best = pal[0]; long bd = long.MaxValue;
                    foreach (int q in pal)
                    {
                        long dr = ((q >> 16) & 255) - ((rgb >> 16) & 255), dg = ((q >> 8) & 255) - ((rgb >> 8) & 255), db = (q & 255) - (rgb & 255);
                        long d = dr * dr * 3 + dg * dg * 4 + db * db * 2; if (d < bd) { bd = d; best = q; }
                    }
                    cell[j * gx + i] = (best & 0xFFFFFF) | 0x1000000;
                }
            if (!cell.Any(v => v != 0)) { _colorStatus.Text = "Relief : rien à mettre en relief (image vide ou fond seul)."; return; }
            // l'objet tel qu'il est affiché (ses couleurs actuelles)
            var model = _model; var cur = _current; int n = model.TriangleCount;
            string baseName = Path.GetFileNameWithoutExtension(_file ?? "objet");
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mr Duss - reliefs");
            string outPath = Path.Combine(dir, baseName + " - relief " + DateTime.Now.ToString("HHmmss") + ".3mf");
            _colorStatus.Text = "Relief de " + depth.ToString("0.0", CultureInfo.GetCultureInfo("fr-FR")) + " mm en cours de création…";
            Mouse.OverrideCursor = Cursors.Wait;
            System.Threading.Tasks.Task.Run(() =>
            {
                var P = new List<float>(n * 9 + 200000); var Tl = new List<int>(n * 3 + 100000); var Cl = new List<int>(n + 50000);
                for (int t = 0; t < n; t++)
                {
                    for (int k = 0; k < 9; k++) P.Add(model.V[t * 9 + k]);
                    int b = P.Count / 3 - 3; Tl.Add(b); Tl.Add(b + 1); Tl.Add(b + 2);
                    Cl.Add(cur != null && cur.Labels != null && t < cur.Labels.Length ? cur.Palette[cur.Labels[t]] & 0xFFFFFF : model.C[t] & 0xFFFFFF);
                }
                double csx = 2 * hw / gx, csy = 2 * hh / gy, z0 = -0.6, z1 = depth;
                Func<double, double, double, Point3D> at = (x, y, z) => c + U * x + V * y + N * z;
                Action<Point3D, Point3D, Point3D, Point3D, Vector3D, int> quad = (a, b2, c2, d, outw, col) =>
                {
                    var nn = Vector3D.CrossProduct(b2 - a, c2 - a);
                    if (Vector3D.DotProduct(nn, outw) < 0) { var tmp = b2; b2 = d; d = tmp; }
                    int s = P.Count / 3;
                    foreach (var q in new[] { a, b2, c2, d }) { P.Add((float)q.X); P.Add((float)q.Y); P.Add((float)q.Z); }
                    Tl.Add(s); Tl.Add(s + 1); Tl.Add(s + 2); Tl.Add(s); Tl.Add(s + 2); Tl.Add(s + 3);
                    Cl.Add(col); Cl.Add(col);
                };
                Func<int, int, bool> on = (i, j) => i >= 0 && j >= 0 && i < gx && j < gy && cell[j * gx + i] != 0;
                for (int j = 0; j < gy; j++)
                    for (int i = 0; i < gx; i++)
                    {
                        if (!on(i, j)) continue;
                        int col = cell[j * gx + i] & 0xFFFFFF;
                        double x0 = -hw + i * csx, x1 = x0 + csx, y0 = hh - j * csy, y1 = y0 - csy;
                        quad(at(x0, y0, z1), at(x1, y0, z1), at(x1, y1, z1), at(x0, y1, z1), N, col);
                        quad(at(x0, y0, z0), at(x1, y0, z0), at(x1, y1, z0), at(x0, y1, z0), -N, col);
                        if (!on(i - 1, j)) quad(at(x0, y0, z0), at(x0, y1, z0), at(x0, y1, z1), at(x0, y0, z1), -U, col);
                        if (!on(i + 1, j)) quad(at(x1, y0, z0), at(x1, y1, z0), at(x1, y1, z1), at(x1, y0, z1), U, col);
                        if (!on(i, j - 1)) quad(at(x0, y0, z0), at(x1, y0, z0), at(x1, y0, z1), at(x0, y0, z1), V, col);
                        if (!on(i, j + 1)) quad(at(x0, y1, z0), at(x1, y1, z0), at(x1, y1, z1), at(x0, y1, z1), -V, col);
                    }
                Directory.CreateDirectory(dir);
                var pm = new PlateMesh { P = P.ToArray(), T = Tl.ToArray(), Col = Cl.ToArray(), Layer = 0.2 };
                Plate.Write3mf(pm, outPath, baseName + " (relief)");
                return outPath;
            }).ContinueWith(t =>
            {
                Mouse.OverrideCursor = null;
                if (t.IsFaulted) { _colorStatus.Text = "Relief impossible : " + (t.Exception.InnerException ?? t.Exception).Message; return; }
                _autoOrigin = t.Result; LoadFile(t.Result);
                _colorStatus.Text = "✓ Relief créé (" + depth.ToString("0.0", CultureInfo.GetCultureInfo("fr-FR")) + " mm) et ouvert : « " + Path.GetFileName(t.Result) +
                                    " », dans Documents › Mr Duss - reliefs. « Envoyer au slicer » pour l'imprimer.";
            }, System.Threading.Tasks.TaskScheduler.FromCurrentSynchronizationContext());
        }

        void SetDecalImage(BitmapSource src, string name)
        {
            if (src == null) return;
            var b = ImageOps.Scaled(src, 800);
            var c = new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0);
            int w = c.PixelWidth, h = c.PixelHeight;
            var px = new int[w * h];
            c.CopyPixels(px, w * 4, 0);
            _decalPx = px; _decalW = w; _decalH = h; _decalName = name ?? "image";
            _decalPal = null; _decalPalKey = -1;
            if (_decalThumb != null) _decalThumb.Source = ImageOps.ToBitmap(px, w, h);
            if (_decalInfo != null) _decalInfo.Text = "Image « " + _decalName + " » (" + w + " × " + h + " px). Clique sur l'objet pour la poser.";
            ScheduleDecalUpdate();
        }

        MeshModel _flatSetFor;

        /// <summary>Plaque (peinture 3D couleur, lithophanie…) : le logo est posé « à plat », plaqué droit, et pas plus large que 8 cm au départ.</summary>
        void FlatDecalDefault()
        {
            if (_decalMode == null || _model == null || _flatSetFor == _model) return;
            _flatSetFor = _model;
            float x0, y0, z0, x1, y1, z1; _model.GetBounds(out x0, out y0, out z0, out x1, out y1, out z1);
            double thin = Math.Min(x1 - x0, Math.Min(y1 - y0, z1 - z0)), big = Math.Max(x1 - x0, Math.Max(y1 - y0, z1 - z0));
            if (big <= 0 || thin > big * 0.08) return;
            _decalMode.SelectedIndex = 1;
            if (_decalSize != null && _decalSize.Value > 80) _decalSize.Value = Math.Max(_decalSize.Minimum, Math.Min(80, Math.Round(big * 0.25)));
        }

        StackPanel DecalRow()
        {
            double diag = _seg != null ? _seg.Diag : 100;
            if (_decalRow != null)
            {
                _decalSize.Maximum = Math.Max(20, Math.Round(diag * 1.2));
                if (_decalSize.Value > _decalSize.Maximum) _decalSize.Value = _decalSize.Maximum;
                FlatDecalDefault();
                return _decalRow;
            }
            var p = new StackPanel { Margin = new Thickness(0, 2, 0, 4) };
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            _decalThumb = new Image { Width = 56, Height = 56, Stretch = Stretch.Uniform };
            var tb = new Border { Child = _decalThumb, Background = new SolidColorBrush(Color.FromRgb(0x3A, 0x41, 0x4B)), CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(2) };
            DockPanel.SetDock(tb, Dock.Left); top.Children.Add(tb);
            var bs = new WrapPanel();
            Func<string, string, Action, Button> sb = (t, tip, a) => { var b = new Button { Content = t, ToolTip = tip, Padding = new Thickness(7, 2, 7, 2), Margin = new Thickness(0, 0, 4, 4), FontSize = 11 }; b.Click += delegate { a(); }; bs.Children.Add(b); return b; };
            sb("Choisir une image…", "Logo, motif, photo : JPEG, PNG (transparence gardée), RAW…", () =>
            {
                var dlg = new Microsoft.Win32.OpenFileDialog { Filter = ImageOps.OpenFilter };
                if (_file != null) dlg.InitialDirectory = Path.GetDirectoryName(_file);
                if (dlg.ShowDialog(this) != true) return;
                try { SetDecalImage(DecodeImage(File.ReadAllBytes(dlg.FileName)), Path.GetFileName(dlg.FileName)); }
                catch (Exception ex) { MessageBox.Show(this, "Image illisible : " + ex.Message, "Mr Duss"); }
            });
            sb("Texte…", "Tape un texte (police, gras, italique, couleur) et pose-le sur l'objet", () => TextDecal());
            sb("Logo…", "Pose un logo sur l'objet, en couleurs ou d'une seule couleur (bobine ou mélange Full Spectrum)", () => LogoDecal());
            sb("Image de référence", "Prend l'image de référence actuelle", () =>
            {
                if (_refImage == null) { _colorStatus.Text = "Pas d'image de référence : « Image de référence ▾ » ou « Choisir une image… »."; return; }
                try { SetDecalImage(DecodeImage(_refImage.Data), _refImageName); } catch (Exception ex) { MessageBox.Show(this, "Image illisible : " + ex.Message, "Mr Duss"); }
            });
            sb("Retoucher…", "Recadrer, réduire aux couleurs de tes bobines, contours… puis l'utiliser comme autocollant", () =>
            {
                if (_decalPx == null) { _colorStatus.Text = "Choisis d'abord une image pour l'autocollant."; return; }
                var m = CurrentMachine;
                var spools = m != null ? Enumerable.Range(0, m.Spools.Count).Where(i => m.CanUse(i)).Select(i => m.Spools[i].Rgb & 0xFFFFFF).ToList() : new List<int>();
                var range = m != null && CanMix(m) ? FullSpectrum.Palette(m).Where(r => r.Idx.All(i => m.CanUse(i))).Select(r => r.Rgb & 0xFFFFFF).ToList() : new List<int>();
                var w = new ImageRetouchWindow(ImageOps.ToBitmap(_decalPx, _decalW, _decalH), _decalName, spools, range, m != null ? m.Name : null,
                                               (b, n) => SetDecalImage(b, n), null, "Utiliser pour l'autocollant") { Owner = this };
                w.Show();
            });
            top.Children.Add(bs);
            p.Children.Add(top);
            _decalInfo = new TextBlock { Foreground = SubBrush, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4),
                                         Text = "Choisis une image, puis clique sur l'objet pour la poser." };
            p.Children.Add(_decalInfo);
            _decalMode = new ComboBox { Margin = new Thickness(0, 0, 0, 4) };
            _decalMode.Items.Add("Épouse la forme (autocollant : casquette, sphère…)");
            _decalMode.Items.Add("À plat (projetée droit, comme un projecteur)");
            _decalMode.SelectedIndex = 0;
            _decalMode.SelectionChanged += delegate { ScheduleDecalUpdate(); };
            p.Children.Add(_decalMode);
            Func<string, double, double, double, TextBlock, Slider> row = (label, min, max, val, lbl) =>
            {
                var r = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
                lbl.Foreground = SubBrush; lbl.Width = 108; lbl.VerticalAlignment = VerticalAlignment.Center; lbl.FontSize = 11;
                var s = new Slider { Minimum = min, Maximum = max, Value = val, IsMoveToPointEnabled = true, VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(lbl, Dock.Left); r.Children.Add(lbl); r.Children.Add(s);
                p.Children.Add(r);
                return s;
            };
            _decalSizeLabel = new TextBlock(); _decalRotLabel = new TextBlock();
            _decalSize = row("Largeur", 2, Math.Max(20, Math.Round(diag * 1.2)), Math.Max(5, Math.Round(Math.Min(diag * 0.3, 80))), _decalSizeLabel);
            // taille du logo au millimètre près : à taper, ou en un clic
            var szRow = new WrapPanel { Margin = new Thickness(0, 1, 0, 3) };
            szRow.Children.Add(new TextBlock { Text = "Taille du logo :", Foreground = SubBrush, FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
            var szBox = new TextBox { Width = 52, Text = _decalSize.Value.ToString("0", CultureInfo.InvariantCulture), VerticalAlignment = VerticalAlignment.Center,
                                      ToolTip = "Largeur du logo en mm : tape la valeur puis Entrée" };
            szRow.Children.Add(szBox);
            szRow.Children.Add(new TextBlock { Text = "mm", Foreground = SubBrush, FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(3, 0, 6, 0) });
            bool szSync = false;
            Action applySz = () =>
            {
                double v;
                if (!double.TryParse(szBox.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) || v <= 0) return;
                szSync = true;
                if (v > _decalSize.Maximum) _decalSize.Maximum = v;
                if (v < _decalSize.Minimum) _decalSize.Minimum = Math.Max(0.5, v);
                _decalSize.Value = v;
                szSync = false;
            };
            szBox.KeyDown += (o2, e2) => { if (e2.Key == Key.Enter) applySz(); };
            szBox.LostFocus += delegate { applySz(); };
            foreach (var q in new[] { 20, 50, 100 })
            {
                int q0 = q;
                var qb = new Button { Content = (q0 / 10) + " cm", Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(0, 0, 3, 0), FontSize = 11, ToolTip = "Logo de " + (q0 / 10) + " cm de large" };
                qb.Click += delegate { if (q0 > _decalSize.Maximum) _decalSize.Maximum = q0; _decalSize.Value = q0; };
                szRow.Children.Add(qb);
            }
            p.Children.Add(szRow);
            _decalRot = row("Rotation", -180, 180, 0, _decalRotLabel);
            _decalRot.TickFrequency = 5; _decalRot.IsSnapToTickEnabled = true;
            _decalSize.ValueChanged += delegate { if (!szSync) szBox.Text = _decalSize.Value.ToString("0.#", CultureInfo.InvariantCulture); ScheduleDecalUpdate(); };
            _decalRot.ValueChanged += delegate { ScheduleDecalUpdate(); };
            var cr = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            var cl = new TextBlock { Text = "Couleurs", Foreground = SubBrush, Width = 108, FontSize = 11, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(cl, Dock.Left); cr.Children.Add(cl);
            _decalColors = new ComboBox { ToolTip = "Nombre de couleurs gardées de l'image ; chacune devient une bobine, ou un mélange Full Spectrum de tes bobines." };
            for (int k = 2; k <= 8; k++) _decalColors.Items.Add(k.ToString(CultureInfo.InvariantCulture));
            _decalColors.Items.Add("16 (détaillé)");
            _decalColors.SelectedIndex = 2;
            _decalColors.SelectionChanged += delegate { ScheduleDecalUpdate(); };
            cr.Children.Add(_decalColors);
            p.Children.Add(cr);
            _decalBg = new CheckBox { IsChecked = true, Margin = new Thickness(0, 2, 0, 4),
                                      Content = new TextBlock { Text = "Ne pas poser le fond blanc ou transparent (logo seul)", Foreground = SubBrush, FontSize = 11, TextWrapping = TextWrapping.Wrap } };
            _decalBg.Checked += delegate { ScheduleDecalUpdate(); }; _decalBg.Unchecked += delegate { ScheduleDecalUpdate(); };
            p.Children.Add(_decalBg);
            var refine = new Button { Content = "Affiner les triangles (image plus nette)", HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(8, 2, 8, 2), FontSize = 11,
                                      ToolTip = "Coupe chaque triangle du modèle en 4 (même forme) : les détails de l'image ressortent mieux. Repasse si besoin ; le fichier envoyé au slicer est plus lourd." };
            refine.Click += delegate { RefineModel(); };
            p.Children.Add(refine);
            p.Children.Add(new TextBlock { Foreground = SubBrush, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0),
                Text = "Clic sur l'objet : pose l'image à cet endroit, droite comme tu la vois. Les réglages ajustent le dernier autocollant posé. Ctrl+Z : annuler." });
            UpdateDecalLabels();
            // relief (embosser) : le texte ou l'image posé ressort de l'objet, de la hauteur choisie
            {
                var fr = CultureInfo.GetCultureInfo("fr-FR");
                var rl = new TextBlock { Foreground = SubBrush, FontSize = 11, Margin = new Thickness(0, 6, 0, 0) };
                _reliefDepth = new Slider { Minimum = 0.4, Maximum = 3, Value = 1.0, SmallChange = 0.1, LargeChange = 0.2, IsSnapToTickEnabled = true, TickFrequency = 0.1 };
                Action upd = () => rl.Text = "Relief : le texte ou l'image ressort de " + _reliefDepth.Value.ToString("0.0", fr) + " mm";
                _reliefDepth.ValueChanged += delegate { upd(); }; upd();
                p.Children.Add(rl); p.Children.Add(_reliefDepth);
                var emb = new Button { Content = FilIcons.Label("text", "Mettre en relief (embosser)"), Margin = new Thickness(0, 4, 0, 4), Padding = new Thickness(8, 5, 8, 5),
                                       Background = new SolidColorBrush(Color.FromRgb(0x2E, 0x9E, 0x4F)), FontWeight = FontWeights.SemiBold,
                                       ToolTip = "Le texte ou l'image posé ressort vraiment de l'objet (en 3D), dans ses couleurs.\n" +
                                                 "Idéal sur une face plate (cube, plaque, boîte). Un nouveau fichier 3MF est créé et s'ouvre ;\n" +
                                                 "ton fichier d'origine n'est pas modifié." };
                emb.Click += delegate { EmbossDecal(); };
                p.Children.Add(emb);
            }
            _decalRow = p; FlatDecalDefault();
            return p;
        }

        // ------------------------------------------------------------------ cadre à poignées de l'autocollant (façon Inkscape)
        Canvas _gizmo; System.Windows.Shapes.Polygon _gzBox; Border[] _gzCorners; Border _gzRot, _gzMove; System.Windows.Shapes.Line _gzRotLine;
        string _gzDrag; double _gzStartW, _gzStartRot, _gzStartDist, _gzStartAng; Point _gzC;

        /// <summary>Repère de l'autocollant sur la surface, comme Decal.Place : centre, axes U (largeur) et V (hauteur), demi-tailles.</summary>
        bool DecalFrame(out Point3D c, out Vector3D U, out Vector3D V, out double hw, out double hh)
        {
            c = _decalHit; U = new Vector3D(); V = new Vector3D(); hw = hh = 0;
            if (_seg == null || _decalTri < 0 || _decalTri >= _seg.TriangleCount || _decalW < 1 || _decalSize == null) return false;
            var n = new Vector3D(_seg.Nor[_decalTri * 3], _seg.Nor[_decalTri * 3 + 1], _seg.Nor[_decalTri * 3 + 2]);
            var up = _decalUp; var v = up - Vector3D.DotProduct(up, n) * n;
            if (v.Length < 1e-6) v = Math.Abs(n.X) < 0.9 ? new Vector3D(0, -n.Z, n.Y) : new Vector3D(-n.Z, 0, n.X);
            v.Normalize();
            var u = Vector3D.CrossProduct(v, n);
            double a = (_decalRot != null ? _decalRot.Value : 0) * Math.PI / 180, ca = Math.Cos(a), sa = Math.Sin(a);
            U = ca * u + sa * v; V = -sa * u + ca * v;
            hw = _decalSize.Value / 2; hh = hw * _decalH / (double)_decalW;
            return true;
        }

        void EnsureGizmo()
        {
            if (_gizmo != null) return;
            _gizmo = new Canvas { IsHitTestVisible = true, Background = null };
            var line = new LinearGradientBrush(Color.FromRgb(0xF3, 0x97, 0x3B), Color.FromRgb(0xE7, 0x2F, 0x8D), 0);
            _gzBox = new System.Windows.Shapes.Polygon { Stroke = line, StrokeThickness = 2.5, StrokeDashArray = new DoubleCollection { 4, 2 },
                                   Fill = new SolidColorBrush(Color.FromArgb(0x22, 0xF3, 0x97, 0x3B)), Cursor = Cursors.SizeAll,
                                   ToolTip = "Glisse pour déplacer l'image sur l'objet (elle reste collée à la surface)" };
            _gzRotLine = new System.Windows.Shapes.Line { Stroke = line, StrokeThickness = 2, IsHitTestVisible = false };
            _gizmo.Children.Add(_gzBox); _gizmo.Children.Add(_gzRotLine);
            Func<string, string, Cursor, string, double, Border> handle = (kind, txt, cur, tip, size) =>
            {
                var b = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(kind == "corner" ? 3 : size / 2), Cursor = cur, ToolTip = tip,
                                     Background = kind == "rot" ? new SolidColorBrush(Color.FromRgb(0x00, 0xC8, 0xE0)) : kind == "move" ? new SolidColorBrush(Color.FromRgb(0xE7, 0x2F, 0x8D)) : new SolidColorBrush(Color.FromRgb(0xF3, 0x97, 0x3B)),
                                     BorderBrush = Brushes.White, BorderThickness = new Thickness(1.5),
                                     Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 4, ShadowDepth = 1, Opacity = 0.5 },
                                     Child = txt == null ? null : new TextBlock { Text = txt, Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = size * 0.6,
                                                                                  HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
                b.Tag = kind; HookGizmo(b); _gizmo.Children.Add(b); return b;
            };
            _gzCorners = new Border[4];
            for (int i = 0; i < 4; i++) _gzCorners[i] = handle("corner", null, (i % 2 == 0) ? Cursors.SizeNWSE : Cursors.SizeNESW, "Tire un coin pour agrandir ou rétrécir l'image", 13);
            _gzRot = handle("rot", "↻", Cursors.Hand, "Tourne l'image (elle se cale toute seule à 0°, 90°, 180°…)", 20);
            _gzMove = handle("move", "✥", Cursors.SizeAll, "Glisse pour déplacer l'image sur l'objet", 22);
            _gzBox.Tag = "move"; HookGizmo(_gzBox);
            _viewHost.Children.Add(_gizmo);
            CompositionTarget.Rendering += delegate { UpdateGizmo(); };
        }

        void HookGizmo(FrameworkElement el)
        {
            el.MouseLeftButtonDown += (s, e) =>
            {
                var p = e.GetPosition(_viewHost);
                _gzDrag = (string)el.Tag; _gzStartW = _decalSize.Value; _gzStartRot = _decalRot != null ? _decalRot.Value : 0;
                _gzStartDist = Math.Max(1, (p - _gzC).Length); _gzStartAng = Math.Atan2(p.Y - _gzC.Y, p.X - _gzC.X) * 180 / Math.PI;
                el.CaptureMouse(); e.Handled = true;
            };
            el.MouseMove += (s, e) =>
            {
                if (_gzDrag == null || !el.IsMouseCaptured) return;
                var p = e.GetPosition(_viewHost); e.Handled = true;
                if (_gzDrag == "move")
                {
                    Point3D hp; int t = HitTriangle(p, out hp);
                    if (t >= 0) { _decalTri = t; _decalHit = hp; ScheduleDecalUpdate(); }
                }
                else if (_gzDrag == "corner")
                    _decalSize.Value = Math.Max(_decalSize.Minimum, Math.Min(_decalSize.Maximum, _gzStartW * (p - _gzC).Length / _gzStartDist));
                else if (_gzDrag == "rot" && _decalRot != null)
                {
                    double ang = Math.Atan2(p.Y - _gzC.Y, p.X - _gzC.X) * 180 / Math.PI;
                    double r = _gzStartRot - (ang - _gzStartAng);
                    while (r > 180) r -= 360; while (r < -180) r += 360;
                    double snap = Math.Round(r / 90) * 90; if (Math.Abs(r - snap) < 6) r = snap;   // se cale à 0°, 90°, 180°
                    _decalRot.Value = Math.Max(_decalRot.Minimum, Math.Min(_decalRot.Maximum, r));
                }
            };
            el.MouseLeftButtonUp += (s, e) =>
            {
                if (_gzDrag == null) return;
                _gzDrag = null; el.ReleaseMouseCapture(); e.Handled = true;
                if (_decalTimer != null) _decalTimer.Stop();
                if (_decalTri >= 0 && _decalBefore != null) PlaceDecal(_decalTri, _decalHit, false);
            };
        }

        void UpdateGizmo()
        {
            if (_gizmo == null) return;
            Point3D c; Vector3D U, V; double hw, hh;
            bool show = _paintMode && _tool == "decal" && _decalBefore != null && (_current == _decalAfter || _gzDrag != null) && DecalFrame(out c, out U, out V, out hw, out hh);
            GeneralTransform3DTo2D tr = null;
            if (show) { try { tr = _modelVisual.TransformToAncestor(_viewport); } catch { tr = null; } }
            if (!show || tr == null) { _gizmo.Visibility = Visibility.Collapsed; return; }
            DecalFrame(out c, out U, out V, out hw, out hh);
            var pts = new[] { c - U * hw + V * hh, c + U * hw + V * hh, c + U * hw - V * hh, c - U * hw - V * hh };
            var sp = new PointCollection(); Point q;
            foreach (var p3 in pts) { if (!tr.TryTransform(p3, out q)) { _gizmo.Visibility = Visibility.Collapsed; return; } sp.Add(q); }
            Point cc, top;
            if (!tr.TryTransform(c, out cc) || !tr.TryTransform(c + V * (hh + Math.Max(hw, hh) * 0.35), out top)) { _gizmo.Visibility = Visibility.Collapsed; return; }
            _gizmo.Visibility = Visibility.Visible;
            if (_gzDrag == null || _gzDrag == "move") _gzC = cc;
            _gzBox.Points = sp;
            for (int i = 0; i < 4; i++) { Canvas.SetLeft(_gzCorners[i], sp[i].X - 6.5); Canvas.SetTop(_gzCorners[i], sp[i].Y - 6.5); }
            var mid = new Point((sp[0].X + sp[1].X) / 2, (sp[0].Y + sp[1].Y) / 2);
            _gzRotLine.X1 = mid.X; _gzRotLine.Y1 = mid.Y; _gzRotLine.X2 = top.X; _gzRotLine.Y2 = top.Y;
            Canvas.SetLeft(_gzRot, top.X - 10); Canvas.SetTop(_gzRot, top.Y - 10);
            Canvas.SetLeft(_gzMove, cc.X - 11); Canvas.SetTop(_gzMove, cc.Y - 11);
        }

        void UpdateDecalLabels()
        {
            if (_decalSizeLabel == null) return;
            var fr = CultureInfo.GetCultureInfo("fr-FR");
            _decalSizeLabel.Text = "Largeur : " + _decalSize.Value.ToString("0", fr) + " mm";
            _decalRotLabel.Text = "Rotation : " + _decalRot.Value.ToString("0", fr) + "°";
        }

        /// <summary>Réglage changé : le dernier autocollant posé est reposé (après une courte pause, pour ne pas recalculer à chaque pixel).</summary>
        void ScheduleDecalUpdate()
        {
            UpdateDecalLabels();
            if (_decalTimer == null)
            {
                _decalTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
                _decalTimer.Tick += delegate { _decalTimer.Stop(); if (_decalTri >= 0 && _decalBefore != null) PlaceDecal(_decalTri, _decalHit, false); };
            }
            _decalTimer.Stop(); _decalTimer.Start();
        }

        int DecalColorCount() { return _decalColors == null ? 4 : _decalColors.SelectedIndex >= 7 ? 16 : _decalColors.SelectedIndex + 2; }

        /// <summary>Couleurs principales de l'image (sans le fond s'il est ignoré), calculées sur une petite version.</summary>
        List<int> DecalPalette(int k, bool bg)
        {
            int key = k * 2 + (bg ? 1 : 0);
            if (_decalPal != null && _decalPalKey == key) return _decalPal;
            int step = Math.Max(1, Math.Max(_decalW, _decalH) / 200);
            int sw = (_decalW + step - 1) / step, sh = (_decalH + step - 1) / step;
            int w = sw + 2, h = sh + 2;
            var px = new int[w * h];   // pourtour transparent : aucune couleur n'est prise pour le fond
            for (int y = 0; y < sh; y++)
                for (int x = 0; x < sw; x++)
                {
                    int c = _decalPx[Math.Min(_decalH - 1, y * step) * _decalW + Math.Min(_decalW - 1, x * step)];
                    if (bg && ((c >> 16) & 255) > 235 && ((c >> 8) & 255) > 235 && (c & 255) > 235) c = 0;
                    px[(y + 1) * w + x + 1] = c;
                }
            _decalPal = ColorAdvisor.DominantColors(px, w, h, k);
            if (_decalPal.Count == 0) _decalPal = new List<int> { 0x808080 };
            _decalPalKey = key;
            return _decalPal;
        }

        /// <summary>Pose (fresh) ou repose (réglage changé) l'autocollant centré sur le point cliqué.</summary>
        void PlaceDecal(int t, Point3D hp, bool fresh)
        {
            if (_current == null || _seg == null) return;
            if (_decalPx == null) { _colorStatus.Text = "Autocollant : choisis d'abord une image (panneau Pinceau › Autocollant › « Choisir une image… »)."; return; }
            if (fresh)
            {
                PushUndo();
                _decalBefore = _current.Clone();
                _decalTri = t; _decalHit = hp; _decalUp = _camera.UpDirection;
                _strokeId++; _decalStroke = _strokeId;
            }
            else
            {
                // reposer seulement si rien d'autre n'a changé depuis (trait de pinceau, annulation, autre proposition)
                if (_decalBefore == null || _current != _decalAfter || _decalStroke != _strokeId) return;
                _current = _decalBefore.Clone();
            }
            bool wrap = _decalMode == null || _decalMode.SelectedIndex == 0, bg = _decalBg == null || _decalBg.IsChecked == true;
            double width = _decalSize != null ? _decalSize.Value : _seg.Diag * 0.3, rot = _decalRot != null ? _decalRot.Value : 0;
            double meanEdge;
            var map = Decal.Place(_seg, _decalTri, _decalHit.X, _decalHit.Y, _decalHit.Z, _decalUp.X, _decalUp.Y, _decalUp.Z,
                                  _decalPx, _decalW, _decalH, width, rot, wrap, bg, out meanEdge);
            var pal = DecalPalette(DecalColorCount(), bg);
            var idxOf = new Dictionary<int, int>();
            var lab = _current.Labels; int skipped = 0;
            foreach (var kv in map)
            {
                int c = kv.Value, best = pal[0]; long bd = long.MaxValue;
                foreach (int q in pal)
                {
                    long dr = ((q >> 16) & 255) - ((c >> 16) & 255), dg = ((q >> 8) & 255) - ((c >> 8) & 255), db = (q & 255) - (c & 255);
                    long d = dr * dr * 3 + dg * dg * 4 + db * db * 2;
                    if (d < bd) { bd = d; best = q; }
                }
                int idx;
                if (!idxOf.TryGetValue(best, out idx))
                {
                    string w = MachineStore.ColorWord(best);
                    idx = PaintIndex(new PaintChoice { IsTarget = true, Target = best, Name = "Autocollant " + w });
                    idxOf[best] = idx;
                }
                if (idx < 0 || idx > 255) { skipped++; continue; }
                lab[kv.Key] = (byte)idx;
            }
            _decalAfter = _current;
            _edited = true;
            RebuildFromCurrent();
            EnsureGizmo();
            var fr = CultureInfo.GetCultureInfo("fr-FR");
            double across = meanEdge > 0 ? width / meanEdge : 0;
            string detail = across <= 0 ? "" : across < 40 ? " Détail grossier (≈ " + across.ToString("0", fr) + " triangles sur la largeur) : « Affiner les triangles » pour une image plus nette."
                                           : " ≈ " + across.ToString("0", fr) + " triangles sur la largeur.";
            string msg = map.Count == 0 ? "Autocollant : rien de posé ici (image vide, ou fond seul)."
                : "Autocollant « " + _decalName + " » " + (wrap ? "épousant la forme" : "à plat") + " : " + map.Count + " triangles, " + idxOf.Count + " couleur(s)." + detail +
                  (skipped > 0 ? " ! " + skipped + " triangles non peints (trop de couleurs)." : "");
            if (_decalInfo != null) _decalInfo.Text = msg;
            _colorStatus.Text = msg;
        }

        /// <summary>Chaque triangle du modèle coupé en 4 : même forme, peinture et propositions gardées.</summary>
        void RefineModel()
        {
            if (_model == null || _seg == null || _applyBusy || _aiRunning || _painting) return;
            if (_model.TriangleCount > 1500000) { _colorStatus.Text = "Le modèle a déjà " + _model.TriangleCount.ToString("N0", CultureInfo.GetCultureInfo("fr-FR")) + " triangles : assez fin."; return; }
            var m = _model; int loadId = _loadId; int n0 = m.TriangleCount;
            _aiRunning = true; UpdateColorButtons();
            Mouse.OverrideCursor = Cursors.Wait;
            _colorStatus.Text = "Affinage du modèle (" + n0.ToString("N0", CultureInfo.GetCultureInfo("fr-FR")) + " → " + (n0 * 4).ToString("N0", CultureInfo.GetCultureInfo("fr-FR")) + " triangles)…";
            // nouvelle forme, découpage et affichage préparés ensemble : un clic ne vise jamais l'ancien maillage
            var colors = _current != null ? TriangleColors(_current, ShowEstimate) : m.C;
            var map = new Dictionary<MeshGeometry3D, int[]>();
            Task.Run(() =>
            {
                var sm = m.Subdivided();
                var c4 = new int[n0 * 4];
                for (int i = 0; i < n0; i++) { c4[i * 4] = c4[i * 4 + 1] = c4[i * 4 + 2] = c4[i * 4 + 3] = colors[i]; }
                var parts = BuildGeometry(sm, c4, map);
                return Tuple.Create(sm, Segmentation.Build(sm, 30), parts);
            }).ContinueWith(t =>
            {
                Mouse.OverrideCursor = null; _aiRunning = false;
                if (loadId != _loadId) return;
                if (t.IsFaulted) { UpdateColorButtons(); _colorStatus.Text = "Échec de l'affinage : " + (t.Exception.InnerException ?? t.Exception).Message; return; }
                Func<byte[], byte[]> rep = l =>
                {
                    if (l == null || l.Length != n0) return l;
                    var r = new byte[n0 * 4];
                    for (int i = 0; i < n0; i++) { byte b = l[i]; int o = i * 4; r[o] = b; r[o + 1] = b; r[o + 2] = b; r[o + 3] = b; }
                    return r;
                };
                foreach (var s in _schemes) { s.Labels = rep(s.Labels); if (s.Original != null) s.Original.Labels = rep(s.Original.Labels); }
                if (_current != null) _current.Labels = rep(_current.Labels);
                foreach (var u in _undo) if (u != null) u.Labels = rep(u.Labels);
                foreach (var u in _redo) if (u != null) u.Labels = rep(u.Labels);
                _decalBefore = _decalAfter = null; _decalTri = -1;
                _model = t.Result.Item1; _seg = t.Result.Item2;
                _parts = t.Result.Item3; _partTris = map;
                ApplyMaterials(); RefreshPalette();
                UpdateColorButtons(); UpdateBrushLabel();
                _colorStatus.Text = "Modèle affiné : " + _model.TriangleCount.ToString("N0", CultureInfo.GetCultureInfo("fr-FR")) + " triangles (même forme). Repose l'autocollant pour une image plus nette.";
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        /// <summary>
        /// « Couleurs ressemblantes » : chaque couleur du modèle (peinture 3D couleur, lithophanie, 3MF peint) ou de l'image de référence,
        /// et la plus proche que les bobines donnent, seules ou en Full Spectrum ; puis la bobine à changer pour s'en rapprocher.
        /// </summary>
        void ShowClosestColors()
        {
            var m = CurrentMachine;
            if (_model == null) { _colorStatus.Text = "Ouvre d'abord un modèle, une plaque en peinture 3D couleur ou une lithophanie."; return; }
            if (m == null || m.Spools.Count == 0) { _colorStatus.Text = "Choisis d'abord la machine et ses bobines (« Synchronisation des bobines et choix »)."; return; }
            var fr = CultureInfo.GetCultureInfo("fr-FR");
            List<int> src; string from;
            if (_model.HasColors)
            {
                src = _model.C.Select(c0 => c0 & 0xFFFFFF).GroupBy(c0 => c0).OrderByDescending(g => g.Count()).Select(g => g.Key).Take(24).ToList();
                from = "les couleurs du fichier";
            }
            else if (_imageColors != null && _imageColors.Count > 0) { src = _imageColors.Select(c0 => c0 & 0xFFFFFF).Distinct().Take(24).ToList(); from = "l'image de référence"; }
            else { _colorStatus.Text = "Ce modèle n'a pas de couleurs : ouvre une plaque en peinture 3D couleur / lithophanie ou un 3MF peint, ou choisis une « Image de référence »."; return; }

            // ce que les bobines donnent : chaque bobine seule, puis la gamme Full Spectrum si les mélanges sont cochés
            var cand = new List<Tuple<int, string, int[]>>();
            for (int i = 0; i < m.Spools.Count; i++)
                if (m.CanUse(i)) cand.Add(Tuple.Create(m.Spools[i].Rgb & 0xFFFFFF, "bobine " + (i + 1) + " pure (" + m.Spools[i].Name + ")", new[] { i }));
            if (Mixing)
                try { foreach (var r in FullSpectrum.Palette(m, 64)) if (r.Idx.Length > 1 && r.Idx.All(j => m.CanUse(j))) cand.Add(Tuple.Create(r.Rgb & 0xFFFFFF, "mélange " + FsRange.Short(r, m), r.Idx)); }
                catch { }
            if (cand.Count == 0) { _colorStatus.Text = "Aucune bobine utilisable sur cette machine."; return; }
            var candLab = cand.Select(c0 => FsRange.Ok(c0.Item1)).ToList();

            var win = new Window { Title = "Mr Duss — couleurs les plus ressemblantes", Owner = this, Width = 660, Height = 620, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                                   Background = new SolidColorBrush(Color.FromRgb(0x1D, 0x22, 0x29)) };
            var dock = new DockPanel { Margin = new Thickness(12) };
            var headRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            headRow.Children.Add(FilIcons.Icon("range", 26));
            headRow.Children.Add(new TextBlock { Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, MaxWidth = 590, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                Text = "Pour " + from + " : la couleur la plus proche avec tes bobines" + (Mixing ? ", seules ou mélangées en Full Spectrum (" + cand.Count + " teintes)." : " seules (mélanges Full Spectrum non cochés).") });
            DockPanel.SetDock(headRow, Dock.Top); dock.Children.Add(headRow);
            var bottom = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            var advice = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xD5, 0x80)), TextWrapping = TextWrapping.Wrap };
            var advice2 = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xD5, 0x80)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0), Text = "Je regarde aussi ce qui manque à ta gamme…" };
            bottom.Children.Add(advice); bottom.Children.Add(advice2);
            var btns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            var bApply = new Button { Content = FilIcons.Label("origin", "Appliquer ces couleurs au modèle"), Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 0, 8, 0), IsEnabled = _model.HasColors,
                                      ToolTip = "Les couleurs du fichier, chacune remplacée par la plus proche de ta gamme (proposition « Couleurs d'origine »)." };
            bApply.Click += delegate { win.Close(); AddOriginSchemes(); };
            var bRange = new Button { Content = FilIcons.Label("range", "Gamme Full Spectrum…"), Padding = new Thickness(8, 4, 8, 4) };
            bRange.Click += delegate { win.Close(); ShowFsRange(); };
            btns.Children.Add(bApply); btns.Children.Add(bRange); bottom.Children.Add(btns);
            DockPanel.SetDock(bottom, Dock.Bottom); dock.Children.Add(bottom);

            var list = new StackPanel();
            double sum = 0; var use = new int[m.Spools.Count]; var far = new List<Tuple<int, double>>();
            Func<int, Border> swatch = rgb => new Border { Width = 30, Height = 22, CornerRadius = new CornerRadius(4), Background = new SolidColorBrush(ColorOf(rgb)),
                                                           BorderBrush = Brushes.White, BorderThickness = new Thickness(1), ToolTip = ColorExport.Hex(rgb) };
            foreach (int c in src)
            {
                var l0 = FsRange.Ok(c); int best = 0; double bd = double.MaxValue;
                for (int k = 0; k < cand.Count; k++)
                {
                    var l1 = candLab[k];
                    double d = Math.Sqrt((l0[0] - l1[0]) * (l0[0] - l1[0]) + (l0[1] - l1[1]) * (l0[1] - l1[1]) + (l0[2] - l1[2]) * (l0[2] - l1[2])) * 100;
                    if (d < bd) { bd = d; best = k; }
                }
                sum += bd;
                foreach (int j in cand[best].Item3) if (j >= 0 && j < use.Length) use[j]++;
                if (bd >= 10) far.Add(Tuple.Create(c, bd));
                string q = bd < 3 ? "très proche" : bd < 7 ? "proche" : bd < 10 ? "assez proche" : "éloignée";
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
                row.Children.Add(swatch(c));
                row.Children.Add(new TextBlock { Text = " → ", Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
                row.Children.Add(swatch(cand[best].Item1));
                row.Children.Add(new TextBlock { Text = "  " + MachineStore.ColorWord(c) + " → " + cand[best].Item2 + " · " + q + " (écart " + bd.ToString("0.0", fr) + ")",
                                                 Foreground = bd < 7 ? new SolidColorBrush(Color.FromRgb(0xC9, 0xF0, 0xC9)) : bd < 10 ? Brushes.White : new SolidColorBrush(Color.FromRgb(0xFF, 0xB0, 0xA0)),
                                                 VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 500 });
                list.Children.Add(row);
            }
            dock.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            // la bobine à changer pour CE modèle : la moins utile ici, remplacée par la couleur la plus mal rendue
            if (far.Count > 0)
            {
                var worst = far.OrderByDescending(x => x.Item2).First();
                int least = Enumerable.Range(0, m.Spools.Count).Where(i => m.CanUse(i)).OrderBy(i => use[i]).First();
                advice.Text = "Pour te rapprocher : remplace la bobine " + (least + 1) + " (" + m.Spools[least].Name + ", " + (use[least] == 0 ? "inutile" : "peu utile") + " ici) par une bobine " +
                              MachineStore.ColorWord(worst.Item1) + " (" + ColorExport.Hex(worst.Item1) + ") : " + far.Count + " couleur(s) restent éloignées.";
            }
            else advice.Text = "Toutes les couleurs ont une teinte proche dans ta gamme : pas besoin de changer de bobine pour ce modèle.";
            win.Content = dock;
            win.Show();
            _colorStatus.Text = "Couleurs ressemblantes : écart moyen " + (sum / Math.Max(1, src.Count)).ToString("0.0", fr) + " (moins de 3 = très proche, plus de 10 = éloignée).";
            Task.Run(() => FsRange.Analyze(m, true)).ContinueWith(t =>
            {
                var adv = !t.IsFaulted && t.Result != null ? t.Result.Advice : null;
                advice2.Text = adv != null && adv.Count > 0 ? "Pour toute ta gamme : " + string.Join("\n", adv) : "";
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        bool _refining; MeshModel _refinedFor;

        /// <summary>
        /// Redécoupe les grands triangles (arêtes > maxEdge) partout (radius ≤ 0) ou autour de c, en tâche de fond ;
        /// propositions, peinture et annulations suivent. then(parent) sur le fil de l'interface (parent = null : rien à couper).
        /// </summary>
        void RefineAround(double maxEdge, Point3D c, double radius, int maxTris, Action<int[]> then)
        {
            if (_model == null || _seg == null || _refining || _applyBusy || _aiRunning || _painting) { then(null); return; }
            var m = _model; int loadId = _loadId; int n0 = m.TriangleCount;
            int cap = Math.Max(n0, 2500000);
            var colors = _current != null ? TriangleColors(_current, ShowEstimate) : m.C;
            var map = new Dictionary<MeshGeometry3D, int[]>();
            _refining = true;
            Mouse.OverrideCursor = Cursors.Wait;
            Task.Run(() =>
            {
                int[] pr;
                var sm = m.RefinedTo(maxEdge, c.X, c.Y, c.Z, radius, cap, out pr);
                if (pr == null) return null;
                var c2 = new int[sm.TriangleCount];
                for (int i = 0; i < c2.Length; i++) c2[i] = colors[pr[i]];
                var parts = BuildGeometry(sm, c2, map);
                return Tuple.Create(sm, Segmentation.Build(sm, 30), parts, pr);
            }).ContinueWith(t =>
            {
                Mouse.OverrideCursor = null; _refining = false;
                if (loadId != _loadId || m != _model) return;
                if (t.IsFaulted || t.Result == null) { then(null); return; }
                if (_painting) EndStroke();
                var par = t.Result.Item4; int n1 = par.Length;
                Func<byte[], byte[]> rep = l =>
                {
                    if (l == null || l.Length != n0) return l;
                    var r = new byte[n1];
                    for (int i = 0; i < n1; i++) r[i] = l[par[i]];
                    return r;
                };
                foreach (var s in _schemes) { s.Labels = rep(s.Labels); if (s.Original != null) s.Original.Labels = rep(s.Original.Labels); }
                if (_current != null) _current.Labels = rep(_current.Labels);
                foreach (var u in _undo) if (u != null) u.Labels = rep(u.Labels);
                foreach (var u in _redo) if (u != null) u.Labels = rep(u.Labels);
                _decalBefore = _decalAfter = null; _decalTri = -1;
                _model = t.Result.Item1; _seg = t.Result.Item2;
                _parts = t.Result.Item3; _partTris = map;
                if (m == _refinedFor) _refinedFor = _model;
                ApplyMaterials(); RefreshPalette();
                UpdateColorButtons(); UpdateBrushLabel();
                then(par);
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        /// <summary>En peinture : une fois par modèle, les grands triangles sont redécoupés (≈ Diag/250, 1,5 million de triangles au plus) pour que le pinceau suive le trait.</summary>
        void AutoRefineForPaint()
        {
            if (!_paintMode || _model == null || _seg == null || _current == null || _model == _refinedFor || _refining || _applyBusy || _aiRunning || _painting) return;
            var fr = CultureInfo.GetCultureInfo("fr-FR");
            int n0 = _model.TriangleCount;
            _colorStatus.Text = "Pinceau plus précis : je redécoupe les grands triangles (même forme)…";
            RefineAround(Math.Max(0.3, _seg.Diag / 250), new Point3D(), 0, 1500000, par =>
            {
                _refinedFor = _model;
                if (par != null)
                    _colorStatus.Text = "Pinceau plus précis : " + n0.ToString("N0", fr) + " → " + _model.TriangleCount.ToString("N0", fr) +
                                        " triangles (même forme). Pinceau, remplissage et autocollant suivent mieux ton trait.";
                else _colorStatus.Text = "Peinture sur « " + (_current != null ? _current.Name : "") + " » : le maillage est déjà assez fin pour un trait précis.";
            });
        }

        void SetBrushMm(double mm)
        {
            if (_seg == null || _brushSize == null) return;
            _settingSize = true;
            _brushSize.Value = Math.Max(_brushSize.Minimum, Math.Min(_brushSize.Maximum, mm * 100 / Math.Max(1e-9, _seg.Diag)));
            _settingSize = false;
            if (IsBrushTool) _toolMm[_tool] = mm;
            UpdateBrushLabel();
        }

        void EndStroke()
        {
            _painting = false;
            _viewHost.ReleaseMouseCapture();
            if (_stroke == null || _stroke.Count == 0)
            {
                if (_undo.Count > 0) _undo.RemoveAt(_undo.Count - 1);   // rien n'a changé
                ClearStrokeOverlay(_strokeId);
                return;
            }
            _edited = true;
            RebuildFromCurrent();
        }

        /// <summary>Affichage immédiat du coup de pinceau (triangles peints, légèrement décollés de la surface).</summary>
        void FlushStrokeOverlay()
        {
            if (_strokePending.Count == 0) return;
            var v = _model.V; var nor = _seg.Nor;
            double eps = _seg.Diag * 0.0006;
            // une couleur par groupe (l'estompe pose plusieurs paliers dans le même trait)
            foreach (var grp in _strokePending.GroupBy(t => _current.Labels[t]))
            {
                var pos = new Point3DCollection();
                var nrm = new Vector3DCollection();
                foreach (int t in grp)
                {
                    int o = t * 9;
                    double nx = nor[t * 3], ny = nor[t * 3 + 1], nz = nor[t * 3 + 2];
                    var n = new Vector3D(nx, ny, nz);
                    for (int k = 0; k < 3; k++)
                    {
                        pos.Add(new Point3D(v[o + k * 3] + nx * eps, v[o + k * 3 + 1] + ny * eps, v[o + k * 3 + 2] + nz * eps));
                        nrm.Add(n);
                    }
                }
                var g = new MeshGeometry3D { Positions = pos, Normals = nrm };
                var col = grp.Key == _strokeIdx ? _strokeColor : ColorOf(Shown(_current, grp.Key, ShowEstimate));
                var mat = new DiffuseMaterial(new SolidColorBrush(col));
                var gm = new GeometryModel3D(g, mat) { BackMaterial = mat };
                _strokeGroup.Children.Add(gm);
                _strokeModels.Add(Tuple.Create(_strokeId, gm));
            }
            _strokePending.Clear();
        }

        void ClearStrokeOverlay(int upto)
        {
            for (int i = _strokeModels.Count - 1; i >= 0; i--)
                if (_strokeModels[i].Item1 <= upto) { _strokeGroup.Children.Remove(_strokeModels[i].Item2); _strokeModels.RemoveAt(i); }
            _strokePending.Clear();
        }

        /// <summary>N° de filament de chaque couleur de la mise en couleur affichée, comme dans le projet du slicer (0 = pas encore utilisée).</summary>
        int[] FilamentNumbersOfCurrent()
        {
            var s = _current; var m = CurrentMachine;
            if (s == null) return new int[0];
            if (s.Mixed && m != null && s.MachineName == m.Name) return ColorExport.FilamentNumbers(s, m);
            var r = new int[s.Palette.Count];
            for (int i = 0; i < r.Length; i++) r[i] = i + 1;
            return r;
        }

        void SelectFilamentNumber(int num)
        {
            var m = CurrentMachine; var s = _current;
            if (s == null) return;
            PaintChoice pc = null;
            if (m != null && (s.Slots || s.Mixed) && num <= m.Spools.Count)
            {
                if (!m.CanUse(num - 1)) { _colorStatus.Text = "La bobine " + num + " est hors service (clic sur sa pastille pour la remettre)."; return; }
                pc = new PaintChoice { Spool = num - 1, Name = m.Spools[num - 1].Name };
            }
            else
            {
                int i = Array.IndexOf(FilamentNumbersOfCurrent(), num);
                if (i >= 0) pc = new PaintChoice { PaletteIndex = i, Name = i < s.ColorNames.Count ? s.ColorNames[i] : "" };
            }
            if (pc == null) { _colorStatus.Text = "Pas de filament n° " + num + " dans cette mise en couleur."; return; }
            _paintColor = pc;
            RefreshPaintPanel();
            _colorStatus.Text = "Pinceau : filament " + num + (string.IsNullOrEmpty(pc.Name) ? "" : " (" + pc.Name + ")") + ".";
        }

        void Pipette(Point pt)
        {
            int t = HitTriangle(pt);
            if (t < 0 || _current == null) return;
            int i = _current.Labels[t];
            if (i >= _current.Palette.Count) return;
            string name = i < _current.ColorNames.Count ? _current.ColorNames[i] : "";
            PaintChoice pc;
            if (_current.Slots) pc = new PaintChoice { Spool = i, Name = name };
            else if (_current.Mixed && _current.Mixes != null && i < _current.Mixes.Count && _current.Mixes[i] != null && _current.Mixes[i].Idx.Length == 1)
                pc = new PaintChoice { Spool = _current.Mixes[i].Idx[0], Name = name };
            else pc = new PaintChoice { PaletteIndex = i, Name = name };
            _paintColor = pc;
            RefreshPaintPanel();
        }

        /// <summary>Garde ce qui est affiché avant une opération (orIginal = aussi « couleurs du fichier », notées null). Vide « Rétablir ».</summary>
        void PushUndo(bool orOriginal = false)
        {
            if (_current == null && (!orOriginal || _model == null)) return;
            _undo.Add(_current == null ? null : _current.Clone());
            if (_undo.Count > 30) _undo.RemoveAt(0);
            _redo.Clear();
            UpdateColorButtons();
        }

        void Undo() { StepHistory(_undo, _redo, "Annulé"); }
        void Redo() { StepHistory(_redo, _undo, "Rétabli"); }

        /// <summary>Annuler / rétablir : reprend l'état gardé dans « from » et garde l'état actuel dans « to ».</summary>
        void StepHistory(List<ColorScheme> from, List<ColorScheme> to, string what)
        {
            if (from.Count == 0 || _painting || _applyingScheme) return;
            var target = from[from.Count - 1];
            if (target == null && _applyBusy) return;   // retour aux couleurs du fichier : après le calcul en cours
            from.RemoveAt(from.Count - 1);
            to.Add(_current == null ? null : _current.Clone());
            if (to.Count > 30) to.RemoveAt(0);
            if (target == null) { ResetToOriginal(true); _edited = false; }
            else
            {
                _current = target; _edited = true;
                _hasColors = true; _colorBar.Visibility = Visibility.Collapsed;
                // retour à une version faite pour une autre machine (ou sans les mélanges) : on la recale
                var m = CurrentMachine;
                bool stale = m != null ? (_current.MachineName != m.Name || _current.Mixed != Mixing) : (_current.Slots || _current.Mixed);
                if (stale) _current = MachineStore.RemapEdited(_current, m, Mixing, _gamut);
                RebuildFromCurrent();
            }
            _colorStatus.Text = what + (target == null ? " : couleurs du fichier." : " : « " + _current.Name + " ».") +
                                (_undo.Count > 0 ? " Annuler encore : " + _undo.Count + " fois (Ctrl+Z)." : "") +
                                (_redo.Count > 0 ? " Rétablir : " + _redo.Count + " fois (Ctrl+Y)." : "");
            if (_paintMode) RefreshPaintPanel();
            UpdateColorButtons();
        }

        // ---- panneau du pinceau
        FrameworkElement PaintSwatch(PaintChoice pc, int rgb, string tip, bool hard, string label, double size)
        {
            bool sel = SameChoice(_paintColor, pc);
            int r = (rgb >> 16) & 255, g = (rgb >> 8) & 255, b = rgb & 255;
            var bd = new Border
            {
                Width = size, Height = size, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 4, 4), Background = BrushOf(rgb),
                BorderBrush = sel ? Brushes.White : hard ? Brushes.Orange : new SolidColorBrush(Color.FromRgb(0x5A, 0x63, 0x6E)),
                BorderThickness = new Thickness(sel ? 3 : hard ? 2 : 1), Cursor = Cursors.Hand, ToolTip = tip + "\nClic : peindre avec cette couleur"
            };
            if (label != null || hard)
                bd.Child = new TextBlock
                {
                    Text = label ?? "!", FontSize = 10, FontWeight = FontWeights.Bold,
                    Foreground = 0.299 * r + 0.587 * g + 0.114 * b > 140 ? Brushes.Black : Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                };
            bd.MouseLeftButtonUp += delegate { _paintColor = pc; RefreshPaintPanel(); };
            return bd;
        }

        readonly HashSet<string> _paintHidden = new HashSet<string>();   // groupes de pastilles masqués (case décochée)

        /// <summary>Titre d'un groupe de pastilles avec sa case à cocher : décochée, les pastilles sont masquées (la case reste).</summary>
        void PaintGroup(StackPanel p, string key, string title, WrapPanel wp)
        {
            bool shown = !_paintHidden.Contains(key);
            var cb = new CheckBox { IsChecked = shown, Margin = new Thickness(0, 5, 0, 2), Cursor = Cursors.Hand,
                Content = new TextBlock { Text = title, Foreground = SubBrush, FontSize = 11, TextWrapping = TextWrapping.Wrap },
                ToolTip = "Cocher : afficher ces pastilles · décocher : les masquer (la case reste ici)" };
            wp.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            cb.Checked += delegate { _paintHidden.Remove(key); wp.Visibility = Visibility.Visible; };
            cb.Unchecked += delegate { _paintHidden.Add(key); wp.Visibility = Visibility.Collapsed; };
            p.Children.Add(cb); p.Children.Add(wp);
        }

        TextBlock PaintTitle(string text)
        {
            return new TextBlock { Text = text, Foreground = SubBrush, FontSize = 11, Margin = new Thickness(0, 4, 0, 2), TextWrapping = TextWrapping.Wrap };
        }

        /// <summary>Teinte voulue → mélange estimé avec les bobines (pour l'infobulle et le « ! »).</summary>
        string TargetTip(string name, int rgb, Machine m, bool mixing, out bool hard)
        {
            hard = false;
            string tip = name + " " + ColorExport.Hex(rgb);
            if (!mixing || m == null) return tip;
            if (_gamut == null) _gamut = FullSpectrum.Gamut(m);
            double d; var r = FullSpectrum.Closest(rgb, _gamut, out d);
            hard = d > FullSpectrum.HardDeltaE;
            return tip + "\nMélange Full Spectrum : " + r.Text(m) + " (estimé " + ColorExport.Hex(r.Rgb) + ")" +
                   (hard ? "\n! Pas vraiment atteignable avec ces bobines : charge une bobine " + MachineStore.ColorWord(rgb) + " (ou du blanc pour les teintes claires)" : "");
        }

        void RefreshPaintPanel()
        {
            if (_paintBox == null) return;
            if (_paintMode && _model != _refinedFor && !_refining) Dispatcher.BeginInvoke(new Action(AutoRefineForPaint), DispatcherPriority.Background);
            var p = _paintPanel; p.Children.Clear();
            if (!_paintMode) return;
            p.Children.Add(new TextBlock { Text = "Pinceau", Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });
            if (_current == null || _seg == null) { p.Children.Add(new TextBlock { Text = "Préparation du modèle…", Foreground = SubBrush }); return; }
            var m = CurrentMachine; var s = _current;
            bool mixing = s.Mixed && m != null && s.MachineName == m.Name;
            bool slots = s.Slots;

            // outils : dessin au curseur, puis remplissages
            Func<string, string[][], WrapPanel> toolRow = (label, list) =>
            {
                var row = new WrapPanel { Margin = new Thickness(0, 0, 0, 2) };
                row.Children.Add(new TextBlock { Text = label, Foreground = SubBrush, FontSize = 11, Width = 52, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 4) });
                foreach (var tl in list)
                {
                    string id = tl[0];
                    var b = new Button { Content = tl[1], ToolTip = tl[2], Padding = new Thickness(7, 2, 7, 2), Margin = new Thickness(0, 0, 4, 4) };
                    if (_tool == id) b.Background = AccentBrush;
                    b.Click += delegate { _tool = id; ApplyToolSize(); RefreshPaintPanel(); };
                    row.Children.Add(b);
                }
                return row;
            };
            p.Children.Add(toolRow("Dessin :", new[] {
                new[] { "brush", "Pinceau", "Pinceau rond : disque plein, bord net. Maintiens le clic et glisse." },
                new[] { "pencil", "Crayon", "Crayon de couleur : trait fin et net (contours, sourcils, tour des yeux, détails).\nLa finesse dépend des triangles du modèle, et la buse (≈ 0,4 mm) n'imprime pas plus fin." },
                new[] { "charcoal", "Fusain", "Fusain : trait granuleux, plein au centre, grain sur les bords. Repasse pour foncer." },
                new[] { "blend", "Estompe", "Estompe : fond la couleur choisie dans celle du dessous, 100 % au centre → 25 % au bord (joues, ombres, dégradés).\n" +
                                            "Avec les mélanges Full Spectrum : chaque palier devient un mélange de tes bobines. Sinon : des points des deux couleurs." },
                new[] { "airbrush", "Aérographe", "Aérographe : fine pluie de points, plus dense au centre. Repasse pour charger la couleur." } }));
            p.Children.Add(toolRow("Remplir :", new[] {
                new[] { "fill", "Remplissage", "Comme le remplissage du slicer : remplit la surface cliquée jusqu'aux arêtes vives et aux creux (réglage « Arrêt »)" },
                new[] { "zone", "Partie", "Peint une partie entière du modèle (découpée le long des creux : visage, œil, manche, tronc…)" },
                new[] { "region", "Même couleur", "Peint toute la région de même couleur reliée au point cliqué" },
                new[] { "piece", "Pièce", "Peint toute la pièce cliquée (morceau d'un seul tenant)" },
                new[] { "all", "Tout", "Peint tout le modèle (couleur de fond)" } }));
            p.Children.Add(toolRow("Image :", new[] {
                new[] { "decal", "Autocollant", "Pose une image (logo, motif, photo) sur l'objet, centrée sur le point cliqué.\n" +
                                                "« Épouse la forme » : elle suit les courbes (casquette, sphère…) sans se déformer ; « À plat » : projetée droit, comme par un projecteur." } }));
            if (_tool == "decal") p.Children.Add(DecalRow());
            if (_sizeRow == null)
            {
                _brushSize = new Slider { Minimum = 0.05, Maximum = 25, Value = 2.5, Width = 140, VerticalAlignment = VerticalAlignment.Center, IsMoveToPointEnabled = true,
                                          ToolTip = "Taille de l'outil (touches [ et ]) — chaque outil garde la sienne" };
                _brushLabel = new TextBlock { Foreground = SubBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
                _brushSize.ValueChanged += delegate { UpdateBrushLabel(); if (!_settingSize && IsBrushTool && _seg != null) _toolMm[_tool] = BrushRadius; };
                _sizeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
                _sizeRow.Children.Add(new TextBlock { Text = "Taille :", Foreground = SubBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
                _sizeRow.Children.Add(_brushSize); _sizeRow.Children.Add(_brushLabel);
                ApplyToolSize();
            }
            UpdateBrushLabel();
            if (IsBrushTool)
            {
                p.Children.Add(_sizeRow);
                // tailles toutes prêtes pour l'outil choisi (rayon)
                var pre = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
                double cur = BrushRadius;
                var presets = ToolPresetsMm(_tool);
                double best = presets.OrderBy(x => Math.Abs(x - cur)).First();
                foreach (double mm in presets)
                {
                    double v0 = mm;
                    var b = new Button { Content = mm.ToString("0.#", CultureInfo.GetCultureInfo("fr-FR")) + " mm", Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(0, 0, 4, 2), FontSize = 11,
                                         ToolTip = "Rayon " + mm.ToString("0.#", CultureInfo.GetCultureInfo("fr-FR")) + " mm" };
                    if (Math.Abs(best - cur) < 0.05 * Math.Max(0.1, best) && v0 == best) b.Background = AccentBrush;
                    b.Click += delegate { SetBrushMm(v0); RefreshPaintPanel(); };
                    pre.Children.Add(b);
                }
                p.Children.Add(pre);
            }
            if (_fillRow == null)
            {
                _fillAngle = new Slider { Minimum = 5, Maximum = 60, Value = 30, Width = 140, VerticalAlignment = VerticalAlignment.Center, IsMoveToPointEnabled = true,
                                          ToolTip = "Petit = s'arrête au moindre pli ; grand = ne s'arrête qu'aux arêtes et creux marqués" };
                var fl = new TextBlock { Foreground = SubBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) };
                _fillAngle.ValueChanged += delegate { fl.Text = ((int)_fillAngle.Value).ToString(CultureInfo.InvariantCulture) + "°"; };
                fl.Text = "30°";
                _fillRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
                _fillRow.Children.Add(new TextBlock { Text = "Arrêt :", Foreground = SubBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
                _fillRow.Children.Add(_fillAngle); _fillRow.Children.Add(fl);
            }
            if (_tool == "fill") p.Children.Add(_fillRow);

            // couleur active
            var pc0 = CurrentPaintChoice();
            int idx0 = -1; string nm0 = pc0.Name; int rgb0;
            if (pc0.Spool >= 0 && m != null && pc0.Spool < m.Spools.Count) { rgb0 = m.Spools[pc0.Spool].Rgb & 0xFFFFFF; nm0 = "bobine " + (pc0.Spool + 1) + " · " + m.Spools[pc0.Spool].Name; }
            else if (pc0.PaletteIndex >= 0 && pc0.PaletteIndex < s.Palette.Count) { idx0 = pc0.PaletteIndex; rgb0 = Shown(s, idx0, false); }
            else rgb0 = pc0.Target;
            var curRow = new DockPanel { Margin = new Thickness(0, 2, 0, 4) };
            var big = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(5), Background = BrushOf(rgb0), BorderBrush = Brushes.White, BorderThickness = new Thickness(2), Margin = new Thickness(0, 0, 8, 0) };
            curRow.Children.Add(big);
            string recipe = "";
            if (mixing && pc0.IsTarget) { bool h; recipe = TargetTip("", rgb0, m, true, out h); recipe = recipe.Substring(recipe.IndexOf('\n') + 1); }
            else if (mixing && idx0 >= 0 && s.Recipes != null && idx0 < s.Recipes.Count) recipe = "Mélange Full Spectrum : " + s.Recipes[idx0];
            curRow.Children.Add(new TextBlock { Text = "Couleur du pinceau : " + (string.IsNullOrEmpty(nm0) ? ColorExport.Hex(rgb0) : nm0) + (recipe.Length > 0 ? "\n" + recipe : ""),
                                                Foreground = Brushes.White, FontSize = 11, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
            p.Children.Add(curRow);

            // bobines
            if (m != null)
            {
                var wp = new WrapPanel();
                for (int i = 0; i < m.Spools.Count; i++)
                {
                    var sp = m.Spools[i];
                    if (!m.CanUse(i)) continue;   // hors service
                    wp.Children.Add(PaintSwatch(new PaintChoice { Spool = i, Name = sp.Name }, sp.Rgb & 0xFFFFFF,
                        "Bobine " + (i + 1) + " : " + sp.Name + " " + ColorExport.Hex(sp.Rgb) + (i < 9 ? " (touche " + (i + 1) + ")" : ""), false, (i + 1).ToString(CultureInfo.InvariantCulture), 26));
                }
                PaintGroup(p, "bobines", "Bobines de « " + m.Name + " »", wp);
            }
            // la gamme Full Spectrum envoyée depuis la fenêtre « Gamme Full Spectrum »
            if (_fsRangeTints != null && _fsRangeTints.Count > 0)
            {
                var wp = new WrapPanel();
                foreach (var t in _fsRangeTints)
                {
                    int rgb = t.Rgb & 0xFFFFFF; bool hd; string tip = TargetTip(t.Name, rgb, m, mixing, out hd);
                    wp.Children.Add(PaintSwatch(new PaintChoice { IsTarget = true, Target = rgb, Name = t.Name }, rgb, tip, hd, null, 22));
                }
                PaintGroup(p, "gammefs", "★ Gamme Full Spectrum (" + _fsRangeTints.Count + " teintes)", wp);
            }
            // couleurs de la mise en couleur (mélanges déjà utilisés, ou couleurs libres)
            if (!slots)
            {
                var wp = new WrapPanel();
                var fil = FilamentNumbersOfCurrent();
                for (int i = 0; i < s.Palette.Count; i++)
                {
                    if (mixing && s.Mixes != null && i < s.Mixes.Count && s.Mixes[i] != null && s.Mixes[i].Idx.Length == 1) continue;   // = une bobine, déjà au-dessus
                    string name = i < s.ColorNames.Count ? s.ColorNames[i] : "";
                    int shown = Shown(s, i, false);
                    int num = i < fil.Length ? fil[i] : 0;
                    wp.Children.Add(PaintSwatch(new PaintChoice { PaletteIndex = i, Name = name }, shown,
                        (num > 0 ? "Filament " + num + " dans le slicer" + (num <= 9 ? " (touche " + num + ")" : "") + "\n" : "") +
                        (name.Length > 0 ? name + " " : "") + ColorExport.Hex(shown) + (mixing && s.Recipes != null && i < s.Recipes.Count ? "\nMélange Full Spectrum : " + s.Recipes[i] : "") +
                        (Hard(s, i) ? "\n! Pas vraiment atteignable avec ces bobines" : ""), Hard(s, i), num > 0 ? num.ToString(CultureInfo.InvariantCulture) : null, 24));
                }
                if (wp.Children.Count > 0) PaintGroup(p, "mise", mixing ? "Mélanges de cette mise en couleur" : "Couleurs de cette mise en couleur", wp);
            }
            // teintes naturelles et couleurs de l'image : toujours là — mélanges Full Spectrum, bobine la plus proche, ou couleurs libres
            {
                foreach (var grp in ColorAdvisor.NaturalTints.GroupBy(c => c.Group))
                {
                    var wp = new WrapPanel();
                    foreach (var nc in grp)
                    {
                        bool hard; string tip = TargetTip(nc.Name, nc.Rgb, m, mixing, out hard);
                        wp.Children.Add(PaintSwatch(new PaintChoice { IsTarget = true, Target = nc.Rgb, Name = nc.Name }, nc.Rgb, tip, hard, null, 22));
                    }
                    PaintGroup(p, "teinte:" + grp.Key, grp.Key + (mixing && grp.Key == "Peau" ? " (mélanges Full Spectrum de tes bobines ; « ! » = bobine manquante)" : slots && grp.Key == "Peau" ? " (sans mélange : la bobine la plus proche)" : ""), wp);
                }
                if (_imageColors.Count > 0)
                {
                    var wp = new WrapPanel();
                    foreach (int c in _imageColors)
                    {
                        bool hard; string nm = "Image : " + MachineStore.ColorWord(c);
                        string tip = TargetTip(nm, c, m, mixing, out hard);
                        wp.Children.Add(PaintSwatch(new PaintChoice { IsTarget = true, Target = c, Name = nm }, c, tip, hard, null, 22));
                    }
                    PaintGroup(p, "image", "Couleurs de l'image de référence « " + _refImageName + " »", wp);
                }
            }
            if (slots)
                p.Children.Add(new TextBlock
                {
                    Foreground = SubBrush, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 2),
                    Text = CanMix(m) ? "Peau, cheveux, yeux… : coche « Mélanges Full Spectrum » plus haut pour peindre avec des teintes mélangées à partir de tes bobines."
                                     : "Ici chaque couleur est une bobine. Pour la peau, les cheveux… charge des bobines de ces couleurs (bouton « Synchronisation des bobines et choix »)."
                });

            var btns = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            var other = new Button { Content = "Autre teinte…", Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(0, 0, 6, 0),
                                     ToolTip = slots ? "Choisir une teinte : la bobine la plus proche sera utilisée" : mixing ? "Choisir une teinte : Orca la mélangera avec tes bobines" : "Choisir une teinte libre" };
            other.Click += delegate
            {
                using (var dlg = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb((rgb0 >> 16) & 255, (rgb0 >> 8) & 255, rgb0 & 255) })
                {
                    if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                    int rgb = (dlg.Color.R << 16) | (dlg.Color.G << 8) | dlg.Color.B;
                    _paintColor = new PaintChoice { IsTarget = true, Target = rgb, Name = "Teinte " + MachineStore.ColorWord(rgb) };
                    RefreshPaintPanel();
                }
            };
            var undo = new Button { Content = "↶ Annuler (Ctrl+Z)", Padding = new Thickness(8, 2, 8, 2), IsEnabled = _undo.Count > 0 };
            undo.Click += delegate { Undo(); };
            var redo = new Button { Content = "↷ Rétablir (Ctrl+Y)", Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(4, 0, 0, 0), IsEnabled = _redo.Count > 0 };
            redo.Click += delegate { Redo(); };
            btns.Children.Add(other); btns.Children.Add(undo); btns.Children.Add(redo);
            p.Children.Add(btns);
            p.Children.Add(new TextBlock
            {
                Foreground = SubBrush, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0),
                Text = "Clic gauche : peindre · Ctrl+clic : prendre la couleur du modèle · clic droit glissé : tourner · molette : zoom · [ ] : taille. " +
                       "Ensuite « Envoyer au slicer »" + (mixing ? " : le slicer reçoit les mélanges déjà créés, plus toute la palette de tes bobines." : ".")
            });
        }

        // ------------------------------------------------------------------ image de référence
        void RefImageMenu(FrameworkElement anchor)
        {
            var menu = new ContextMenu { PlacementTarget = anchor, Placement = PlacementMode.Bottom };
            var a = new MenuItem { Header = "Choisir une image (photo, capture d'écran)…" };
            a.Click += delegate { ChooseRefImage(); };
            bool clip = false; try { clip = Clipboard.ContainsImage(); } catch { }
            var b = new MenuItem { Header = "Coller l'image copiée (Ctrl+V)", IsEnabled = clip };
            b.Click += delegate { PasteRefImage(); };
            var c = new MenuItem { Header = "Retirer l'image" + (_refImageName != null ? " « " + _refImageName + " »" : ""), IsEnabled = _refImage != null };
            c.Click += delegate { _refImage = null; _refImageName = null; _imageColors = new List<int>(); _refPreview = null; UpdateRefImageUi(); };
            bool keptAlready = _refImage != null && _savedImages.Any(s => s.Data.SequenceEqual(_refImage.Data));
            var k = new MenuItem { Header = keptAlready ? "Image déjà gardée pour ce modèle ✓" : "Garder cette image pour ce modèle (sauvegarde)", IsEnabled = _refImage != null && !keptAlready && _file != null };
            k.Click += delegate
            {
                var copy = new RefImage { Data = _refImage.Data, MediaType = _refImage.MediaType, Caption = _refImageName ?? "image de référence" };
                KeepImage(copy, true);
            };
            var f = new MenuItem { Header = "Ouvrir le dossier des images gardées" + (_savedImages.Count > 0 ? " (" + _savedImages.Count + ")" : ""), IsEnabled = _file != null };
            f.Click += delegate { OpenImagesFolder(); };
            var rt = new MenuItem { Header = _refImage != null ? "Retoucher l'image (bobines, contraste, contours, recadrage)…" : "Retoucher une image (bobines, contraste, contours, recadrage)…" };
            rt.Click += delegate
            {
                if (_refImage != null) { try { OpenRetouch(DecodeImage(_refImage.Data), _refImageName); } catch (Exception ex) { MessageBox.Show(this, "Image illisible : " + ex.Message, "Mr Duss"); } return; }
                var dlg = new Microsoft.Win32.OpenFileDialog { Filter = ImageOps.OpenFilter };
                if (_file != null) dlg.InitialDirectory = Path.GetDirectoryName(_file);
                if (dlg.ShowDialog(this) != true) return;
                try { OpenRetouch(DecodeImage(File.ReadAllBytes(dlg.FileName)), Path.GetFileName(dlg.FileName)); }
                catch (Exception ex) { MessageBox.Show(this, "Image illisible : " + ex.Message, "Mr Duss"); }
            };
            menu.Items.Add(a); menu.Items.Add(b); menu.Items.Add(c);
            menu.Items.Add(new Separator()); menu.Items.Add(rt);
            menu.Items.Add(new Separator()); menu.Items.Add(k); menu.Items.Add(f);
            menu.IsOpen = true;
        }

        void ChooseRefImage()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = ImageOps.OpenFilter };
            if (_file != null) dlg.InitialDirectory = Path.GetDirectoryName(_file);
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                SetRefImage(DecodeImage(File.ReadAllBytes(dlg.FileName)), Path.GetFileName(dlg.FileName));
            }
            catch (Exception ex) { MessageBox.Show(this, "Image illisible : " + ex.Message, "Mr Duss"); }
        }

        void PasteRefImage()
        {
            try { var img = Clipboard.GetImage(); if (img != null) SetRefImage(img, "image collée"); }
            catch (Exception ex) { MessageBox.Show(this, "Impossible de coller l'image : " + ex.Message, "Mr Duss"); }
        }

        void SetRefImage(BitmapSource src, string name)
        {
            // pour Claude : 1024 px au plus, en JPEG
            double sc = Math.Min(1.0, 1024.0 / Math.Max(src.PixelWidth, src.PixelHeight));
            BitmapSource big = sc < 1 ? (BitmapSource)new TransformedBitmap(src, new ScaleTransform(sc, sc)) : src;
            var conv = new FormatConvertedBitmap(big, PixelFormats.Bgr24, null, 0);
            var enc = new JpegBitmapEncoder { QualityLevel = 90 };
            enc.Frames.Add(BitmapFrame.Create(conv));
            byte[] data;
            using (var ms = new MemoryStream()) { enc.Save(ms); data = ms.ToArray(); }
            // couleurs principales, sur une petite version
            double s2 = Math.Min(1.0, 160.0 / Math.Max(src.PixelWidth, src.PixelHeight));
            BitmapSource small = new FormatConvertedBitmap(s2 < 1 ? (BitmapSource)new TransformedBitmap(src, new ScaleTransform(s2, s2)) : src, PixelFormats.Bgra32, null, 0);
            int w = small.PixelWidth, h = small.PixelHeight;
            var px = new int[w * h];
            small.CopyPixels(px, w * 4, 0);
            int opaque = px.Count(q => ((q >> 24) & 255) >= 128);
            if (opaque < px.Length / 20) for (int i = 0; i < px.Length; i++) px[i] |= unchecked((int)0xFF000000);   // copie sans transparence valable
            _imageColors = ColorAdvisor.DominantColors(px, w, h, 8);
            _refImage = new RefImage { Data = data, MediaType = "image/jpeg", Caption = "image fournie par l'utilisateur (« " + name + " ») : ses couleurs priment sur tout le reste" };
            _refImageName = name;
            var prev = new FormatConvertedBitmap(big, PixelFormats.Bgr24, null, 0); prev.Freeze();
            _refPreview = prev;
            UpdateRefImageUi();
            _colorStatus.Text = "Image de référence « " + name + " » : couleurs principales " + string.Join(", ", _imageColors.Select(c => MachineStore.ColorWord(c)).Distinct()) + ".\n" +
                "« Proposer des couleurs » l'envoie à Claude, qui reproduit ses couleurs partie par partie ; ses couleurs sont aussi dans le pinceau.";
        }

        void UpdateRefImageUi()
        {
            _btnRefImage.Content = _refImage != null ? "Image de référence ✓ ▾" : "Image de référence ▾";
            _refThumb.Source = _refPreview;
            _refThumb.Visibility = _refPreview != null ? Visibility.Visible : Visibility.Collapsed;
            _refThumb.ToolTip = _refImageName;
            RefreshPaintPanel();
        }

        /// <summary>Images envoyées à Claude : celle de l'utilisateur, puis la miniature enregistrée dans le fichier.</summary>
        List<RefImage> ReferenceImages()
        {
            var list = new List<RefImage>();
            if (_refImage != null) list.Add(_refImage);
            // images gardées pour ce modèle (6 au plus, les dernières gardées), sans redonner celle déjà choisie comme référence
            foreach (var s in _savedImages.Where(x => _refImage == null || !x.Data.SequenceEqual(_refImage.Data)).Reverse().Take(6).Reverse())
                list.Add(new RefImage { Data = s.Data, MediaType = s.MediaType, SourceUrl = s.SourceUrl, PageUrl = s.PageUrl,
                    Caption = "image gardée par l'utilisateur pour ce modèle, déjà validée (" + (string.IsNullOrWhiteSpace(s.Caption) ? "référence" : s.Caption) + ")" +
                              (s.PageUrl != null ? " — " + s.PageUrl : "") });
            var th = _model != null ? _model.EmbeddedThumbnail : null;
            if (th != null && th.Length > 100 && th.Length < 4000000)
            {
                string mt = th[0] == 0x89 && th[1] == 0x50 ? "image/png" : th[0] == 0xFF && th[1] == 0xD8 ? "image/jpeg" : null;
                if (mt != null)
                    list.Add(new RefImage { Data = th, MediaType = mt,
                        Caption = "miniature enregistrée dans le fichier par son créateur (aperçu de ses couleurs ; elle peut être d'une seule couleur si le modèle n'a pas été peint)" });
            }
            return list;
        }

        // ------------------------------------------------------------------ gamme Full Spectrum
        FsRangeWindow _rangeWin;

        static bool SameSpools(Machine a, Machine b)
        {
            if (a == null || b == null || a.Spools.Count != b.Spools.Count) return false;
            for (int i = 0; i < a.Spools.Count; i++)
                if (a.Spools[i].Rgb != b.Spools[i].Rgb || a.Spools[i].Off != b.Spools[i].Off) return false;
            return true;
        }

        /// <summary>Pourquoi la gamme essayée ne peut pas recolorer le modèle (null = c'est possible).</summary>
        string RangeWhyNot(Machine sim)
        {
            if (_model == null || _model.TriangleCount == 0) return "ouvre d'abord un modèle.";
            var m = CurrentMachine;
            if (m == null || !CanMix(m)) return "choisis une imprimante avec au moins 2 bobines en service dans la liste « Machine ».";
            if (_mixing.IsChecked != true) return "coche « Mélanges Full Spectrum » dans la fenêtre principale.";
            if (!SameSpools(m, sim)) return "ces bobines sont un essai ; choisis « " + m.Name + " » en haut de cette fenêtre (ou charge ces bobines sur la machine avec « Synchronisation des bobines et choix »).";
            if (_aiRunning || _applyBusy) return "attends la fin du calcul en cours, puis rouvre la gamme.";
            return null;
        }

        void ShowFsRange()
        {
            if (_rangeWin != null && _rangeWin.IsLoaded) { _rangeWin.Activate(); return; }
            _rangeWin = new FsRangeWindow(_machines, CurrentMachine, RangeWhyNot, AddFlavorSchemes, (t, sim) =>
            {
                // pinceau ouvert sur cette machine : la teinte cliquée devient la couleur du pinceau
                if (_paintMode && Mixing && SameSpools(CurrentMachine, sim))
                {
                    _paintColor = new PaintChoice { IsTarget = true, Target = t.Rgb, Name = t.Name };
                    RefreshPaintPanel();
                }
            }, (sim, rep) =>
            {
                // objet ouvert et bobines de la machine choisie : l'objet peint part avec la palette ; sinon le nuancier seul
                var cm = CurrentMachine;
                if (_current != null && _seg != null && cm != null && CanMix(cm) && SameSpools(cm, sim)) SendObjectWithPalette(SlicerFor(cm, true), rep);
                else MakePalette(sim, rep);
            }) { Owner = this };
            {
                var cm = CurrentMachine; var fs = cm != null ? SlicerFor(cm, true) : null;
                string sn = fs != null ? fs.Name : "le slicer";
                if (_current != null && _seg != null)
                    _rangeWin.SetPaletteButton("★ Objet peint + palette dans " + sn,
                        "Envoie l'objet ouvert, peint avec la proposition affichée, dans " + sn + " avec toute la palette (liste des filaments" +
                        (ColorExport.SwatchPlatesOk(fs) ? " et une pastille par teinte sur le plateau 2" : "") + ").\n" +
                        "Bobines d'essai (pas celles de la machine) : le nuancier seul, sans objet.");
                else _rangeWin.SetPaletteButton("★ Nuancier dans " + sn, "Projet avec une pastille par teinte de ces bobines, et tous les mélanges dans la liste des filaments.");
            }
            _rangeWin.Closed += delegate { _rangeWin = null; };
            _rangeWin.Show();
        }

        /// <summary>« Saveurs » : les zones de la proposition affichée (ou de la 1re proposition hors ligne) recolorées avec la gamme.</summary>
        WrapPanel _fsRangeWrap; TextBlock _fsRangeHead; Border _fsRangeBox; List<FsTint> _fsRangeTints;

        /// <summary>Les teintes de la gamme arrivent dans le panneau de droite (et dans le pinceau) : un clic = on peint avec ce mélange.</summary>
        void ShowRangeColors(FsReport rep)
        {
            if (_fsRangeWrap == null || rep == null) return;
            var src = rep.Palette.Count > 0 ? rep.Palette : rep.Selection.Count > 0 ? rep.Selection : rep.All;
            _fsRangeTints = src.GroupBy(t => t.Rgb & 0xFFFFFF).Select(g => g.First()).Take(100).ToList();
            _fsRangeWrap.Children.Clear();
            foreach (var t in _fsRangeTints)
            {
                var tt = t; int rgb = tt.Rgb & 0xFFFFFF; bool hard;
                string tip = TargetTip(tt.Name, rgb, rep.Machine, true, out hard);
                var sw = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 0, 4, 4), Background = BrushOf(rgb), Cursor = Cursors.Hand,
                                      BorderBrush = Brushes.White, BorderThickness = new Thickness(1), ToolTip = tip + "\n\nClic : le pinceau prend ce mélange Full Spectrum." };
                sw.MouseLeftButtonDown += delegate
                {
                    if (_current == null || _seg == null) { _colorStatus.Text = "Ouvre d'abord un objet 3D (et une proposition), puis clique une teinte."; return; }
                    if (!_paintMode) TogglePaint();
                    _paintColor = new PaintChoice { IsTarget = true, Target = rgb, Name = tt.Name.Length > 0 ? tt.Name : "Gamme Full Spectrum" };
                    RefreshPaintPanel();
                    _colorStatus.Text = "Pinceau : " + (tt.Name.Length > 0 ? tt.Name : ColorExport.Hex(rgb)) + ", mélange Full Spectrum de tes bobines. Peins, remplis ou clique une partie de l'objet.";
                };
                _fsRangeWrap.Children.Add(sw);
            }
            _fsRangeHead.Text = "★ Ta gamme Full Spectrum (" + _fsRangeTints.Count + " teintes de « " + rep.Machine.Name + " ») : clique une teinte pour peindre avec.";
            _fsRangeBox.Visibility = _fsRangeTints.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (_paintMode) RefreshPaintPanel();
            Dispatcher.BeginInvoke(new Action(() => _fsRangeBox.BringIntoView()), System.Windows.Threading.DispatcherPriority.Background);
        }

        void AddFlavorSchemes(FsReport rep)
        {
            string why = RangeWhyNot(rep.Machine);
            if (why != null) { _colorStatus.Text = "Saveurs Full Spectrum : " + why; return; }
            ShowRangeColors(rep);
            ColorScheme baseS = null;
            if (_current != null && _current.Labels != null)
            {
                baseS = _current.Clone();
                baseS.Refine = false;   // frontières déjà recalées
            }
            int maxC = (int)_maxColors.SelectedItem; string file = _file;
            AddLocalSchemes("Saveurs Full Spectrum : recoloration avec ta gamme…",
                seg =>
                {
                    var b = baseS;
                    if (b == null || b.Labels.Length != seg.TriangleCount)
                    {
                        string g;
                        b = ColorAdvisor.ProposeOffline(seg, file, maxC, null, false, out g).FirstOrDefault();
                    }
                    return FsRange.Flavors(b, seg, rep, 6);
                },
                list => list.Count == 0 ? "Pas assez de teintes différentes dans cette gamme pour faire des saveurs."
                    : list.Count + " saveurs Full Spectrum en tête de liste : mêmes zones" + (baseS != null ? " que la proposition affichée" : "") +
                      ", uniquement des teintes de ta gamme (ma sélection, camaïeux, duos). « Envoyer au slicer » : le slicer reçoit les mélanges déjà créés, plus toute la palette.");
        }

        // ------------------------------------------------------------------ guide Full Spectrum
        Window ShowFsGuide()
        {
            var m = CurrentMachine;
            // slicer de cette imprimante qui fait les mélanges
            var gs = m != null ? SlicerFor(m, true) : Slicers.SnapmakerOrca();
            if (gs != null && !gs.FullSpectrum) gs = Slicers.SnapmakerOrca() ?? gs;
            string gsn = gs != null ? gs.Name : "Snapmaker Orca";
            bool gslots = gs != null && gs.MixFormat == "slots", gsnap = gs == null || gs.Brand == "snapmaker";
            string where = gslots ? "dans la liste des filaments, après tes bobines (« Mixed Filament »)" : "sous la liste des filaments (« Mixed Filaments »)";
            var w = new Window
            {
                Title = "Imprimer en Full Spectrum (" + gsn + ")", Width = 640, Height = 720, Owner = this, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = new SolidColorBrush(Color.FromRgb(0x25, 0x2A, 0x31))
            };
            w.Resources.Add(typeof(Button), ButtonStyle());
            var sp = new StackPanel { Margin = new Thickness(16) };
            Action<string> h = t => sp.Children.Add(new TextBlock { Text = t, Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 14, Margin = new Thickness(0, 10, 0, 4) });
            Action<string, Brush> para = (t, br) => sp.Children.Add(new TextBlock { Text = t, Foreground = br ?? new SolidColorBrush(Color.FromRgb(0xC9, 0xCE, 0xD6)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4), LineHeight = 19 });

            h("Ce que fait le Full Spectrum");
            para(gsn + " alterne les couches de 2 ou 3 bobines (par exemple 1 couche de blanc, 1 de marron) : vues de loin, elles se fondent en une teinte " +
                 "intermédiaire. Avec 4 bobines bien choisies, on obtient la peau, les cheveux, le bois… Ces « filaments mélangés » apparaissent " + where +
                 " et se peignent comme des filaments normaux. Snapmaker Orca, Anycubic Slicer Next, Flash Studio et OrcaSlicer (2.5 et suivants) savent les lire.", null);

            if (m != null && CanMix(m))
            {
                h("Tes bobines : « " + m.Name + " »");
                para(string.Join("   ", m.Spools.Select((x, i) => (i + 1) + " = " + x.Name + " " + ColorExport.Hex(x.Rgb))), null);
                var gam = _gamut ?? FullSpectrum.Gamut(m);
                var ok = new List<string>(); var ko = new List<string>();
                foreach (var nc in ColorAdvisor.NaturalTints.Where(c => c.Group == "Peau" || c.Group == "Cheveux"))
                {
                    double d; FullSpectrum.Closest(nc.Rgb, gam, out d);
                    (d > FullSpectrum.HardDeltaE ? ko : ok).Add(nc.Name.ToLowerInvariant());
                }
                para("Atteignables : " + (ok.Count > 0 ? string.Join(", ", ok) : "aucune teinte de peau ou de cheveux") + ".", new SolidColorBrush(Color.FromRgb(0x8F, 0xD1, 0x9E)));
                if (ko.Count > 0) para("Pas vraiment atteignables : " + string.Join(", ", ko) + ".", Brushes.Orange);
                Func<Func<double[], bool>, bool> any = f => m.Spools.Any(x => f(MachineStore.Lab(x.Rgb)));
                bool white = any(l => l[0] > 88 && Math.Abs(l[1]) < 10 && Math.Abs(l[2]) < 14);
                bool black = any(l => l[0] < 22);
                bool warm = any(l => l[2] > 25 || l[1] > 25);
                var adv = new List<string>();
                if (!white) adv.Add("Pas de bobine blanche : les teintes claires (peau claire, beige, rose, blond) sont impossibles, car les mélanges ne font qu'assombrir. Remplace une bobine (par exemple le bleu) par du blanc.");
                if (!black) adv.Add("Pas de noir : pas de cheveux noirs, de pupilles ni d'ombres foncées.");
                if (!warm) adv.Add("Pas de couleur chaude (jaune, beige, rouge, marron) : la peau et les cheveux bruns ou blonds sont impossibles.");
                if (adv.Count > 0) para("! " + string.Join("\n! ", adv), Brushes.Orange);
                else para("Bonne combinaison pour des personnages réalistes.", new SolidColorBrush(Color.FromRgb(0x8F, 0xD1, 0x9E)));
            }
            para("Pour des têtes et des personnages réalistes, charge : blanc + noir + jaune (ou beige) + rouge (ou marron).", null);
            var rangeBtn = new Button { Content = "Voir toute la gamme de tes bobines (et en essayer d'autres)…", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 4) };
            rangeBtn.Click += delegate { ShowFsRange(); };
            sp.Children.Add(rangeBtn);

            h("Étapes");
            para("1. Ici : choisis ta machine (" + (m != null ? "« " + m.Name + " »" : "U1, Kobra, Creator 5 Pro, K2…") + "), coche « Mélanges Full Spectrum », puis « Proposer des couleurs » " +
                 "(ou « Image de référence » avec une photo de l'objet) et retouche avec « Peindre au pinceau ».", null);
            para("2. « Envoyer au slicer » → " + gsn + ". Mr Duss crée un projet complet : tes bobines (filaments 1 à " + (m != null ? m.Spools.Count.ToString(CultureInfo.InvariantCulture) : "4") +
                 "), les mélanges du modèle déjà créés et le modèle déjà peint, puis toute la palette Full Spectrum de tes bobines, prête à peindre. " +
                 "Réglages de l'imprimante : un projet récent de cette imprimante dans " + gsn + ", sinon les profils d'origine fournis avec le slicer." +
                 (gsnap ? " Process « " + ColorExport.ColorMixingProcess + " » pour la U1." : "") +
                 " Avec « Envoyer à plusieurs imprimantes… », chaque imprimante reçoit le sien.", null);
            para("3. Dans " + gsn + " : vérifie l'ordre des bobines (filament 1 = emplacement 1…) et la liste des filaments mélangés " + where + ". " +
                 (gslots ? "Tu peux en ajouter d'autres toi-même avec « Add Mixed Filament » (2 ou 3 bobines de même type, ici du PLA, et leurs %)."
                         : "Tu peux y ajouter des mélanges toi-même : Ratio Mix (2 ou 3 bobines et leurs %), Cycle Mix (motif de couches, ex. 1224) ou Match Mix (tu tapes le code hex de la couleur voulue)."), null);
            para("4. Tranche, puis regarde l'aperçu de côté : les couches alternées doivent apparaître dans les zones mélangées.", null);

            h("Pour que ça marche");
            para("• Mélanges les plus réussis : entre 33 et 67 % de chaque bobine (15 % au minimum).\n" +
                 "• Couches fines : 0,1 mm (0,08 mm si tu vois des rayures).\n" +
                 "• Même matière pour toutes les bobines (PLA) ; les filaments un peu translucides se mélangent mieux, le noir est très couvrant.\n" +
                 "• Couleurs décalées d'une tête à l'autre (U1, Creator 5 Pro) : lance la calibration automatique du décalage XY des têtes.\n" +
                 "• Le noir pur ne s'obtient qu'avec la bobine noire seule. L'aperçu du slicer et le rendu réel diffèrent : imprime d'abord le nuancier ci-dessous.\n" +
                 "• Fichier d'un autre slicer : dans " + gsn + ", utilise Importer plutôt qu'Ouvrir, puis resélectionne les couleurs des filaments.", null);

            h("Palette complète dans le slicer (nuancier)");
            int palN = 0;
            if (m != null && CanMix(m))
            {
                var gp = FullSpectrum.Palette(m);
                if (gslots) gp = gp.Where(r => r.Idx.Length <= 3).ToList();
                int mixN = gp.Count(r => r.Idx.Length > 1);
                int gcap = gs == null ? 0 : gs.Brand == "anycubic" ? 20 : gs.MaxFilaments;   // même limite que le nuancier (WriteSwatchChart)
                if (gcap > 0) mixN = Math.Min(mixN, Math.Max(0, gcap - m.Spools.Count));
                palN = gp.Count(r => r.Idx.Length == 1) + mixN;
            }
            para("Comme le nuancier officiel de Snapmaker (39 teintes avec 4 bobines) : tes bobines en service pures, chaque paire à 20, 33, 50, 67 et 80 %, " +
                 "chaque trio à parts égales" + (gslots ? "" : " et les 4 bobines à 25 %") + (palN > 0 ? " — " + palN + " teintes avec « " + m.Name + " » dans " + gsn : "") + ". " +
                 "Une bobine hors service est laissée de côté." +
                 (gs != null && gs.MaxFilaments > 0 ? " " + gsn + " accepte " + gs.MaxFilaments + " filaments au plus (mélanges compris) : au-delà, les teintes trop voisines sont laissées de côté." : "") +
                 (gs != null && gs.Brand == "anycubic" ? " Le nuancier s'y limite à 20 filaments : Anycubic Slicer Next ralentit puis plante au-delà d'une vingtaine de filaments différents dans une même impression " +
                                                         "(garde aussi tes modèles sous une vingtaine de couleurs différentes)." : "") +
                 " Chaque envoi au slicer met toute la palette dans la liste des filaments, prête à peindre" +
                 (ColorExport.SwatchPlatesOk(gs) ? ", et une pastille par teinte sur le plateau 2, à côté de ton objet (plateau 1), comme la palette d'un peintre : " +
                                                   "tranche le plateau 1 pour l'objet, imprime une fois le plateau 2 pour voir les vraies couleurs."
                                                 : ". " + gsn + " plante sur les projets à 2 plateaux : les pastilles s'ouvrent à part avec « Nuancier seul (pastilles) ».") +
                 (m != null && FullSpectrum.IsKit(m) ? " Kit officiel reconnu : les couleurs affichées sont recalées sur les pastilles imprimées par Snapmaker." : ""), null);
            var status = new TextBlock { Foreground = SubBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
            bool hasObject = _current != null && _seg != null;
            var row = new WrapPanel();
            var send = new Button { Content = "Envoyer l'objet peint + la palette dans " + gsn, IsEnabled = hasObject && m != null && CanMix(m), Margin = new Thickness(0, 0, 8, 0),
                                    ToolTip = hasObject ? "L'objet ouvert, peint avec la proposition affichée (et tes retouches au pinceau), avec toute la palette Full Spectrum."
                                                        : "Ouvre d'abord un objet dans Mr Duss." };
            var mk = new Button { Content = "Nuancier seul (pastilles)", IsEnabled = m != null && CanMix(m),
                                  ToolTip = "Projet avec une pastille par teinte de la palette, sans objet : à imprimer une fois pour voir les vraies couleurs." };
            send.Click += delegate { SendObjectWithPalette(gs, msg => status.Text = msg); };
            mk.Click += delegate { MakeSwatchChart(m, status, mk); };
            row.Children.Add(send); row.Children.Add(mk);
            sp.Children.Add(row);
            sp.Children.Add(status);
            if (m == null || !CanMix(m)) para("Choisis d'abord une imprimante avec au moins 2 bobines en service dans la liste « Machine ».", Brushes.Orange);
            else if (SingleNozzle(m)) para("! " + SingleNozzleWarning(m), Brushes.Orange);
            w.Content = new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            if (_capture != null) { w.WindowStartupLocation = WindowStartupLocation.Manual; w.Left = -20000; w.Top = -20000; w.ShowInTaskbar = false; w.ShowActivated = false; }
            w.Show();
            return w;
        }

        /// <summary>Bouton du guide : palette Full Spectrum complète de la machine (une pastille par teinte), ouverte dans Snapmaker Orca.</summary>
        void MakeSwatchChart(Machine m, TextBlock status, Button btn)
        {
            if (m == null || !CanMix(m) || _sending) return;
            btn.IsEnabled = false;
            Action<string> rep = msg => { status.Text = msg; if (!msg.StartsWith("Création") && !msg.StartsWith("Relecture")) btn.IsEnabled = true; };
            if (m != CurrentMachine) { MakePalette(m, rep); return; }
            // palette de la machine choisie : d'abord ses bobines vraiment en place
            CheckSpoolsThen(rep, note =>
            {
                var cm = CurrentMachine;
                if (cm == null || !CanMix(cm)) { rep((note != null ? note + "\n" : "") + "Il faut au moins 2 bobines en service pour la palette."); return; }
                MakePalette(cm, msg => rep(note != null && !msg.StartsWith("Création") ? note + "\n" + msg : msg));
            });
        }

        /// <summary>
        /// Palette Full Spectrum complète des bobines données → projet Snapmaker Orca ouvert. Bobines d'essai (fenêtre Gamme) :
        /// l'imprimante du projet est la machine choisie dans la fenêtre principale.
        /// </summary>
        void MakePalette(Machine spools, Action<string> report)
        {
            if (spools == null || spools.Usable < 2) { report("Il faut au moins 2 bobines en service pour une palette Full Spectrum."); return; }
            var known = _machines.FirstOrDefault(x => x.Name == spools.Name) ?? CurrentMachine;
            if (known == null) { report("Choisis d'abord ton imprimante dans la liste « Machine » de la fenêtre principale (le projet en reprend les réglages)."); return; }
            var m = new Machine { Name = known.Name };
            foreach (var s in spools.Spools) m.Spools.Add(s.Copy());
            string file = _file;
            var fs = SlicerFor(known, true);   // slicer de l'imprimante qui fait les mélanges (Anycubic Slicer Next, Flash Studio, Snapmaker Orca…)
            report("Création de la palette Full Spectrum…");
            Task.Run(() =>
            {
                List<string> leg;
                string path = WriteSwatchChart(m, file, fs, out leg);
                return Tuple.Create(path, leg);
            }).ContinueWith(t =>
            {
                if (t.IsFaulted) { report("Palette impossible : " + (t.Exception.InnerException ?? t.Exception).Message); return; }
                OpenFileInSlicer(t.Result.Item1, fs);
                int mixes = t.Result.Item2.Count(x => x.StartsWith("Pastille") && x.Contains(" % "));
                report("Palette ouverte dans " + (fs != null ? fs.Name : "le slicer") + " : " + mixes + " mélanges dans la liste des filaments" +
                       (fs != null && fs.MixFormat == "slots" ? " (« Mixed Filament »)" : " (« Mixed Filaments »)") + ", prêts à peindre, " +
                       "et une pastille par teinte (leur nom est dans la liste des objets ; pastille 1 = à côté de l'ergot, avant gauche)." +
                       (SingleNozzle(m) ? "\n! " + SingleNozzleWarning(m) : "") +
                       "\nFichier : " + t.Result.Item1 + "\n" + string.Join("\n", t.Result.Item2));
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        /// <summary>Écrit le projet « palette Full Spectrum » (dossier temporaire) et renvoie son chemin ; legend = contenu de chaque pastille.</summary>
        public static string WriteSwatchChart(Machine m, string file, SlicerApp slicer, out List<string> legend)
        {
            var sl = slicer != null && slicer.FullSpectrum ? slicer : Slicers.SnapmakerOrca();
            string fmt = sl != null && sl.MixFormat.Length > 0 ? sl.MixFormat : "definitions";
            var pal = FullSpectrum.Palette(m);
            if (fmt == "slots") pal = pal.Where(r => r.Idx.Length <= 3).ToList();   // « Mixed Filament » : 3 bobines au plus
            int cap = sl != null ? sl.MaxFilaments : 0;
            // Anycubic Slicer Next (2.0.0.7) : au-delà de ~25 filaments différents dans une même impression, le découpage
            // dure des minutes puis plante (essais en ligne de commande) ; 20 filaments passent en quelques secondes
            bool anyCap = sl != null && sl.Brand == "anycubic";
            if (anyCap) cap = Math.Min(cap > 0 ? cap : 20, 20);
            int budget = cap - m.Spools.Count;
            var mixes = pal.Where(r => r.Idx.Length > 1).ToList();
            int allMixes = mixes.Count;
            if (cap > 0 && mixes.Count > budget)
            {
                // slicer limité : les teintes les plus différentes
                var keep = ColorExport.Spread(mixes, pal.Where(r => r.Idx.Length == 1).Select(r => r.Rgb), Math.Max(0, budget));
                pal = pal.Where(r => r.Idx.Length == 1 || keep.Contains(r)).ToList();
            }
            string why;
            var tpl = ColorExport.FindTemplate(file, m, out why, sl);
            if (tpl == null)
                throw new InvalidOperationException("pas de projet modèle : " + why + ". Crée une fois dans " + (sl != null ? sl.Name : "ton slicer") + " un projet avec « " + m.Name +
                                                    " » et ses " + m.Spools.Count + " filaments, enregistre-le (.3mf), puis recommence.");
            string dir = Path.Combine(Path.GetTempPath(), "MrDuss");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, SafeName("Palette Full Spectrum - " + m.Name) + ".3mf");
            var info = ColorExport.WritePaletteProject(m, pal, tpl, path, "Palette Full Spectrum", fmt, ColorExport.FilamentKeys(sl));
            int shownMixes = pal.Count(r => r.Idx.Length > 1);
            if (shownMixes < allMixes)
                info.Add("Nuancier limité à " + shownMixes + " mélanges sur " + allMixes + " (les plus différents)" +
                         (anyCap ? " : Anycubic Slicer Next ralentit puis plante au-delà d'une vingtaine de filaments différents dans une même impression."
                                 : " : " + sl.Name + " accepte " + cap + " filaments au plus.") +
                         " Les projets envoyés au slicer gardent, eux, toute la palette pour peindre.");
            if (SingleNozzle(m)) info.Add("! " + SingleNozzleWarning(m));
            File.WriteAllText(Path.ChangeExtension(path, ".couleurs.txt"),
                "Palette Full Spectrum — " + m.Name + " (structure du nuancier officiel Snapmaker)" + (sl != null ? " — pour " + sl.Name : "") + "\n" +
                "Pastille 1 = à côté de l'ergot (avant gauche) ; rangée 1 = avant, de gauche à droite.\n" +
                "Modèle repris de : " + (tpl.FromProfiles ? "profils d'origine de l'imprimante" : Path.GetFileName(tpl.File)) + " (" + tpl.Printer + ")\n" + string.Join("\n", info), System.Text.Encoding.UTF8);
            legend = info;
            return path;
        }

        static string SafeName(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '-');
            return s.Length > 90 ? s.Substring(0, 90) : s;
        }

        void ExportAsync(string path, bool open, SlicerApp slicer = null, bool withPalette = false)
        {
            if (_current == null || _seg == null || _applyBusy || _painting) { FinishedExport(false); return; }
            var cur = _current.Clone(); var seg = _seg; string title = Path.GetFileNameWithoutExtension(_file);
            ColorAdvisor.DropUnused(cur);   // couleurs ajoutées puis recouvertes au pinceau
            string file = _file; var mach = CurrentMachine;
            if (open && slicer == null) slicer = Slicers.Default(mach != null ? mach.Name : null, cur.Mixed);
            string sname = slicer != null ? slicer.Name : "le slicer";
            // couleurs d'origine non retouchées : on ouvre le fichier d'origine tel quel (couleurs et mélanges du créateur)
            var origin = _currentSource != null ? (_currentSource.Original ?? _currentSource) : null;
            // projet réglé pour une autre imprimante (ex. Kobra 3 Max, grand plateau, une tête) : pas ouvert tel quel,
            // sinon le slicer garde le plateau, les têtes et le G-code de l'autre machine
            bool foreign = mach != null && _model != null && !string.IsNullOrEmpty(_model.ProjectPrinter) && !ColorExport.SameFamily(mach.Name, _model.ProjectPrinter);
            if (foreign && open && !_edited && !withPalette && origin != null && origin.Source == "Fichier")
                _sendNote = (_sendNote != null ? _sendNote + "\n" : "") + "Ce fichier était réglé pour « " + _model.ProjectPrinter + " » : refait pour « " + mach.Name +
                            " » (son plateau, ses têtes, son G-code).";
            // « tel quel » seulement pour un vrai projet de slicer : un fichier de Mr Duss (photo, découpe) n'a ni bobines ni palette,
            // le slicer mettrait tout sur le filament 1 (souvent noir). Mélanges Full Spectrum cochés : toujours le projet avec la palette.
            bool slicerProject = _model != null && (_model.ProjectFilamentColors.Count > 0 || !string.IsNullOrEmpty(_model.ProjectPrinter));
            if (open && Mixing && mach != null && CanMix(mach) && (slicer == null || slicer.FullSpectrum)) withPalette = true;
            if (open && !_edited && !withPalette && !foreign && slicerProject && origin != null && origin.Source == "Fichier" && file != null &&
                file.EndsWith(".3mf", StringComparison.OrdinalIgnoreCase) && File.Exists(file))
            {
                OpenFileInSlicer(file, slicer);
                var fil = _model.ProjectFilamentColors.Select((c, i) => (i + 1) + " = " + MachineStore.ColorWord(c) + " " + ColorExport.Hex(c)).ToList();
                fil.AddRange(_model.ProjectMixedColors.Select((c, i) => (_model.ProjectFilamentColors.Count + i + 1) + " = " + MachineStore.ColorWord(c) + " (mélange)"));
                bool lostMix = _model.ProjectMixedColors.Count > 0 && slicer != null && !slicer.FullSpectrum;
                _colorStatus.Text = "Fichier d'origine ouvert tel quel dans " + sname + " : couleurs du créateur, rien n'est modifié." +
                    (fil.Count > 0 ? "\nFilaments du fichier : " + string.Join(" · ", fil) + ". Charge ces bobines dans cet ordre (ou synchronise les filaments avec l'imprimante)." : "") +
                    (lostMix ? "\n! " + sname + " ne lit pas les mélanges Full Spectrum : ces zones y prendront un autre filament." : "");
                if (_sendNote != null) { _colorStatus.Text = _sendNote + "\n" + _colorStatus.Text; _sendNote = null; }
                FinishedExport(true);
                return;
            }
            var shown = cur.Clone();
            if (cur.Mixed && cur.Targets != null) cur.Palette = new List<int>(cur.Targets);
            // slicer sans Full Spectrum : chaque couleur voulue est ramenée à la bobine la plus proche de la machine
            bool snapped = false;
            if (open && slicer != null && !slicer.FullSpectrum && cur.Mixed)
            {
                if (mach != null)
                {
                    cur.Mixed = false; cur.Mixes = null; cur.Recipes = null;
                    cur = MachineStore.SnapToSpools(cur, mach); cur.Mixed = false;
                    snapped = true;
                    path = Path.ChangeExtension(path, ".3mf");
                }
                else path = Path.ChangeExtension(path, ".obj");
            }
            if (open && slicer != null && !slicer.ReadsPaint) path = Path.ChangeExtension(path, ".obj");
            // mélange Full Spectrum : projet complet (bobines + mélanges + peinture) si un projet de la même imprimante sert de modèle ;
            // « Mélanges Full Spectrum » coché : toujours, même pour une proposition sans mélange (la palette complète est ajoutée)
            bool mixedScheme = cur.Mixed && cur.Mixes != null;
            bool tryProject = (mixedScheme || ((Mixing || withPalette) && mach == CurrentMachine && CanMix(mach))) && mach != null && (slicer == null || slicer.FullSpectrum) &&
                              (open || path.EndsWith(".3mf", StringComparison.OrdinalIgnoreCase));
            _applyBusy = true; UpdateColorButtons();
            _colorStatus.Text = "Export en cours…";
            Mouse.OverrideCursor = Cursors.AppStarting;
            var chosen = slicer;
            Task.Run(() =>
            {
                string why = null, moved = null;
                var use = chosen;
                if (tryProject)
                {
                    var tpl = ColorExport.FindTemplate(file, mach, out why, use);
                    // slicer de la marque (Anycubic, Flashforge) sans projet de cette imprimante : Snapmaker Orca fait les mélanges
                    if (tpl == null && use != null && use.Brand != "snapmaker" && open)
                    {
                        var so = Slicers.SnapmakerOrca();
                        if (so != null)
                        {
                            string why2; var tpl2 = ColorExport.FindTemplate(file, mach, out why2, so);
                            moved = use.Name + " : " + why + ". Envoyé dans " + so.Name + ", qui fait aussi les mélanges. Pour l'avoir dans " + use.Name +
                                    ", enregistre une fois un projet de « " + mach.Name + " » dans " + use.Name + " : Mr Duss s'en servira de modèle.";
                            use = so; tpl = tpl2; why = why2;
                        }
                    }
                    if (tpl != null)
                    {
                        string p3 = Path.ChangeExtension(path, ".3mf");
                        string fmt = use != null && use.MixFormat.Length > 0 ? use.MixFormat : "definitions";
                        var info = ColorExport.WriteFullSpectrum3mf(seg, shown, mach, tpl, p3, title, FullSpectrum.Palette(mach), fmt, ColorExport.FilamentKeys(use), use != null ? use.MaxFilaments : 0,
                                                                    ColorExport.SwatchPlatesOk(use), 0, Plate.LayerOf(file), ColorExport.SwatchPlatesOk(use));   // palette du peintre : pastilles sur le plateau 2 ; couche d'une plaque image
                        if (!ColorExport.SwatchPlatesOk(use))
                            info.Add("Pastilles de la palette : pas dans ce projet (" + use.Name + " plante sur les projets à 2 plateaux) ; " +
                                     "toutes les teintes sont dans la liste des filaments, et le nuancier seul s'ouvre avec « Comment imprimer en Full Spectrum ? » → « Nuancier seul (pastilles) ».");
                        if (SingleNozzle(mach)) info.Add("! " + SingleNozzleWarning(mach));
                        if (moved != null) info.Insert(0, moved);
                        File.WriteAllText(Path.ChangeExtension(p3, ".couleurs.txt"), ColorExport.Legend(cur, title) + "\n" + string.Join("\n", info), System.Text.Encoding.UTF8);
                        string from = tpl.FromProfiles ? "profils d'origine de l'imprimante dans " + tpl.File.Split('—')[0].Trim() : Path.GetFileName(tpl.File);
                        return Tuple.Create(p3, "projet", tpl.Printer + "|" + from + "|" + string.Join(" · ", info), use);
                    }
                    if (moved != null) why = moved + " " + why;
                    if (open && mixedScheme) path = Path.ChangeExtension(path, ".obj");
                }
                if (path.EndsWith(".3mf", StringComparison.OrdinalIgnoreCase)) ColorExport.WritePainted3mf(seg, cur, path, title);
                else ColorExport.WriteObj(seg, cur, path);
                File.WriteAllText(Path.ChangeExtension(path, ".couleurs.txt"), ColorExport.Legend(cur, title), System.Text.Encoding.UTF8);
                return Tuple.Create(path, "", why ?? "", use);
            }).ContinueWith(t =>
            {
                Mouse.OverrideCursor = null;
                _applyBusy = false; UpdateColorButtons();
                if (t.IsFaulted) { _colorStatus.Text = "Échec de l'export : " + (t.Exception.InnerException ?? t.Exception).Message; FinishedExport(false); return; }
                if (t.Result.Item4 != null) { slicer = t.Result.Item4; sname = slicer.Name; }
                path = t.Result.Item1;
                var names = new List<string>();
                var usedSlots = cur.Slots ? MachineStore.UsedSlots(cur) : null;
                for (int i = 0; i < cur.Palette.Count; i++)
                    if (usedSlots == null || usedSlots.Contains(i))
                        names.Add((i + 1) + " = " + (i < cur.ColorNames.Count ? cur.ColorNames[i] : ColorExport.Hex(cur.Palette[i])));
                bool obj = path.EndsWith(".obj", StringComparison.OrdinalIgnoreCase);
                if (t.Result.Item2 == "projet")
                {
                    var parts = t.Result.Item3.Split('|');
                    if (open) { OpenFileInSlicer(path, slicer); StartEstimate(mach, slicer, path); }
                    _colorStatus.Text = (open ? "Envoyé à " + sname : "Enregistré : " + path) + (slicer != null && slicer.MixFormat == "slots" ? " — projet « Mixed Filament » prêt" : " — projet Full Spectrum prêt") + " : filaments 1 à " + mach.Spools.Count +
                        " = tes bobines de « " + mach.Name + " », filaments suivants = mélanges déjà créés, modèle déjà peint (rien à associer dans le slicer).\n" +
                        "Imprimante et réglages repris de « " + parts[1] + " » (" + parts[0] + "). Vérifie que les bobines chargées sont dans cet ordre.\n" + parts[2];
                }
                else if (open && cur.Mixed && slicer != null && slicer.FullSpectrum)
                {
                    OpenFileInSlicer(path, slicer);
                    var mixNames = new List<string>();
                    for (int i = 0; i < cur.Palette.Count; i++)
                        mixNames.Add((i < cur.ColorNames.Count ? cur.ColorNames[i] : ColorExport.Hex(cur.Palette[i])) + " ≈ " + shown.Recipes[i]);
                    _colorStatus.Text = "Envoyé à " + sname + " avec les vraies couleurs (modèle entier, non découpé)" +
                        (t.Result.Item3.Length > 0 ? " — pas de projet tout prêt : " + t.Result.Item3 + "." : ".") + "\n" +
                        "Dans la fenêtre des couleurs qu'Orca ouvre, choisis la correspondance des mélanges de couleurs (« Color Mixing Match ») avec les filaments de la machine « " +
                        cur.MachineName + " » : Orca crée les filaments mélangés (Full Spectrum). Prends le process « " + ColorExport.ColorMixingProcess + " ».\nMélanges estimés : " + string.Join(" · ", mixNames);
                }
                else if (open && cur.Slots)
                {
                    OpenFileInSlicer(path, slicer);
                    _colorStatus.Text = "Envoyé à " + sname + (obj ? " en OBJ coloré" : " en 3MF peint") + " (modèle entier, non découpé) : filament n° = bobine n° de « " + cur.MachineName + " ».\n" +
                        (snapped ? sname + " ne fait pas les mélanges Full Spectrum : chaque couleur est ramenée à la bobine la plus proche (" +
                                   (cur.Description ?? "").Substring(Math.Max(0, (cur.Description ?? "").IndexOf("Bobines utilisées", StringComparison.Ordinal))) + ")\n" : "") +
                        "Dans le slicer, choisis cette imprimante avec ses " + cur.Palette.Count + " filaments (ou synchronise-les avec l'imprimante).\nBobines utilisées : " + string.Join(" · ", names);
                }
                else if (open)
                {
                    OpenFileInSlicer(path, slicer);
                    _colorStatus.Text = "Envoyé à " + sname + " (modèle entier, non découpé).\nLe slicer ouvre sa fenêtre d'association des couleurs : garde " + cur.Palette.Count +
                        " couleurs et associe chacune à un filament (ou ajoute-les comme nouveaux filaments).\nCouleurs : " + string.Join(" · ", names);
                }
                else
                    _colorStatus.Text = "Enregistré : " + path + (path.EndsWith(".3mf", StringComparison.OrdinalIgnoreCase)
                        ? "\nDans le slicer, règle les filaments dans cet ordre : " + string.Join(" · ", names) : "");
                if (open && _sendNote != null) _colorStatus.Text = _sendNote + "\n" + _colorStatus.Text;
                _sendNote = null;
                FinishedExport(true);
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        // ------------------------------------------------------------------ durée et coût par imprimante
        sealed class EstimateRow { public string Machine, Slicer; public PrintEstimate Result; public int Gen; }
        readonly StackPanel _estimateBox = new StackPanel();
        readonly TextBlock _estimateText = new TextBlock();
        readonly List<EstimateRow> _estRows = new List<EstimateRow>();
        string _estimateFile;
        CostSettings _costs = CostSettings.Load();
        Task _estimateChain = Task.FromResult(0);   // une estimation à la fois (le slicer tranche en arrière-plan)

        /// <summary>Après l'envoi d'un projet : son slicer le tranche en arrière-plan (plateau 1) pour la durée, le filament et le coût.</summary>
        void StartEstimate(Machine m, SlicerApp s, string project)
        {
            if (m == null || s == null || _capture != null || !File.Exists(project)) return;
            if (_estimateFile != _file) { _estRows.Clear(); _estimateFile = _file; }
            var row = _estRows.FirstOrDefault(r => r.Machine == m.Name);
            if (row == null) { row = new EstimateRow { Machine = m.Name }; _estRows.Add(row); }
            row.Slicer = s.Name; row.Result = null;
            int gen = ++row.Gen;
            // copie à part : le projet d'origine peut être réécrit par un nouvel envoi pendant le calcul
            string copy = Path.Combine(Path.GetTempPath(), "MrDuss", "estimation", Guid.NewGuid().ToString("N").Substring(0, 10) + ".3mf");
            try { Directory.CreateDirectory(Path.GetDirectoryName(copy)); File.Copy(project, copy, true); } catch { copy = project; }
            RefreshEstimates();
            string name = m.Name;
            var ui = TaskScheduler.FromCurrentSynchronizationContext();
            _estimateChain = _estimateChain
                .ContinueWith(_ => { try { return Estimator.Run(s, copy, name); } finally { if (copy != project) try { File.Delete(copy); } catch { } } }, TaskScheduler.Default)
                .ContinueWith(t =>
                {
                    if (row.Gen != gen) return;
                    row.Result = t.IsFaulted ? new PrintEstimate { Machine = name, Error = "estimation impossible : " + (t.Exception.InnerException ?? t.Exception).Message } : t.Result;
                    RefreshEstimates();
                }, ui);
        }

        void RefreshEstimates()
        {
            if (_estRows.Count == 0) { _estimateBox.Visibility = Visibility.Collapsed; return; }
            var fr = CultureInfo.GetCultureInfo("fr-FR");
            _estimateText.Text = "Durée et coût estimés (plateau 1, calculés par le slicer de chaque imprimante) :\n" +
                string.Join("\n", _estRows.Select(r => "• " + r.Machine + " (" + r.Slicer + ") : " +
                    (r.Result == null ? "calcul en cours… (le slicer tranche en arrière-plan, 1 à 3 min)" : _costs.Line(r.Result)))) +
                "\nPrix : " + _costs.EurPerKwh.ToString("0.0000", fr) + " €/kWh, " + _costs.EurPerKg.ToString("0.00", fr) + " €/kg de filament (« Prix… » pour les changer).";
            _estimateBox.Visibility = Visibility.Collapsed;   // regroupé dans « ★ Option Mr Duss commerciale » (à gauche)
            RefreshCost();
        }

        // ------------------------------------------------------------------ case « Coût de l'impression »
        TextBlock _costText;
        TextBox _cSpool, _cSpoolKg, _cKwh, _cHours, _cMin, _cSec, _cDays, _cRate, _cBuy, _cOther, _cSell, _cVat, _cTax; TextBlock _cTtc; CheckBox _cWithVat, _cNoVat; Grid _costTable;
        bool _costReady;
        MeshModel _volModel; double _volCm3;

        FrameworkElement BuildCostBox()
        {
            var fr = CultureInfo.GetCultureInfo("fr-FR");
            var sp = new StackPanel();
            // en haut : le titre, et à côté le bouton des notes
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
            var notesBtn = new Button { Content = "📝 Notes", Padding = new Thickness(8, 2, 8, 2), ToolTip = "Ouvre tes notes : tout ce que tu veux garder (réglages, clients, prix, idées…), enregistré tout seul." };
            notesBtn.Click += delegate { OpenNotes(); };
            DockPanel.SetDock(notesBtn, Dock.Right); head.Children.Add(notesBtn);
            var fieldsBtn = new Button { Padding = new Thickness(6, 2, 6, 2), Margin = new Thickness(0, 0, 4, 0), ToolTip = "Affiche ou cache les cases à remplir (bobine, électricité, temps, prix…)." };
            DockPanel.SetDock(fieldsBtn, Dock.Right); head.Children.Add(fieldsBtn);
            var prixBtn = new Button { Content = "Prix…", Padding = new Thickness(6, 2, 6, 2), Margin = new Thickness(0, 0, 4, 0), ToolTip = "Prix du kWh, du kilo de filament et puissance moyenne de chaque imprimante." };
            prixBtn.Click += delegate { EditCosts(); };
            DockPanel.SetDock(prixBtn, Dock.Right); head.Children.Add(prixBtn);
            sp.Children.Add(new TextBlock { Text = "★ Option Mr Duss commerciale", FontWeight = FontWeights.SemiBold, FontSize = 13, Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 2) });
            head.Children.Add(new TextBlock { Text = "Coût de l'impression", FontSize = 12, Foreground = new SolidColorBrush(Color.FromRgb(0xF2, 0xD8, 0x7A)), VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(head);
            _costText = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xEA, 0xED)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };
            sp.Children.Add(_costText);
            _costTable = new Grid { Margin = new Thickness(0, 2, 0, 6) };
            sp.Children.Add(_costTable);
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Func<string, double, string, string, TextBox> add = (label, v, unit, tip) =>
            {
                int r = grid.RowDefinitions.Count; grid.RowDefinitions.Add(new RowDefinition());
                var l = new TextBlock { Text = label, Foreground = SubBrush, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 8, 2), ToolTip = tip };
                var tb = new TextBox { Text = v == 0 ? "" : v.ToString("0.####", fr), Margin = new Thickness(0, 2, 6, 2), ToolTip = tip };
                var u = new TextBlock { Text = unit, Foreground = SubBrush, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetRow(l, r); Grid.SetRow(tb, r); Grid.SetRow(u, r); Grid.SetColumn(tb, 1); Grid.SetColumn(u, 2);
                grid.Children.Add(l); grid.Children.Add(tb); grid.Children.Add(u);
                tb.TextChanged += delegate { RefreshCost(); };
                return tb;
            };
            _cSpool = add("Prix de la bobine", _costs.SpoolPrice, "€", "Prix d'une bobine (ex. 6,99 €). Avec son poids, Mr Duss calcule le prix du filament utilisé.");
            _cSpoolKg = add("Poids de la bobine", _costs.SpoolKg, "kg", "Poids de filament dans la bobine (souvent 1 kg).");
            _cKwh = add("Électricité", _costs.EurPerKwh, "€/kWh", "Prix du kWh (tarif bleu EDF Base : 0,2001 € TTC). La puissance de chaque machine se règle dans « Prix… ».");
            _cHours = add("Ton temps (heures)", 0, "h", "Temps que tu passes toi-même : préparation, finition, emballage (vide = pas compté).");
            _cMin = add("Ton temps (minutes)", 0, "min", "Minutes en plus des heures.");
            _cSec = add("Ton temps (secondes)", 0, "s", "Secondes en plus.");
            _cDays = add("Ton temps en jours", 0, "j", "Jours de travail en plus : 1 jour = 7 h de travail (35 h par semaine).");
            _cRate = add("Taux horaire", _costs.LaborRate, "€/h", "Ex. 20 €/h, ou le SMIC horaire (à vérifier sur service-public.fr).");
            _cBuy = add("Prix divers fournitures HT", 0, "€", "Fournitures pour cet objet : fichier 3D acheté, pièces, aimants, colle, peinture…");
            _cOther = add("Autres frais HT", 0, "€", "Emballage, port, etc.");
            _cSell = add("Prix de vente HT", 0, "€", "Le prix que tu demandes, sans TVA : Mr Duss calcule la marge.");
            _cVat = add("TVA", _costs.VatPct, "%", "20 % en France. Mets 0 si tu ne factures pas la TVA (franchise en base de TVA).");
            _cTax = add("Taxe / cotisations", _costs.TaxPct, "%", "Ce que tu reverses sur ton prix de vente HT : cotisations, impôt… (taux à vérifier sur urssaf.fr). 0 = rien.");
            sp.Children.Add(grid);
            // sous TVA et taxe : le prix TTC, puis le statut (TVA à déclarer ou non) qui choisit la rentabilité retenue
            var vatSp = new StackPanel { Margin = new Thickness(0, 2, 0, 2) };
            _cTtc = new TextBlock { Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 3) };
            vatSp.Children.Add(_cTtc);
            _cWithVat = new CheckBox { IsChecked = _costs.VatDeclared, Margin = new Thickness(0, 1, 0, 1), Foreground = Brushes.White,
                                       Content = new TextBlock { Text = "Rentabilité avec TVA (TVA à déclarer)", TextWrapping = TextWrapping.Wrap },
                                       ToolTip = "Tu factures la TVA au client et tu la reverses : tu gardes le prix HT ; la TVA de tes fournitures se récupère." };
            _cNoVat = new CheckBox { IsChecked = !_costs.VatDeclared, Margin = new Thickness(0, 1, 0, 1), Foreground = Brushes.White,
                                     Content = new TextBlock { Text = "Rentabilité sans TVA (pas de TVA à déclarer, selon ton statut)", TextWrapping = TextWrapping.Wrap },
                                     ToolTip = "Franchise en base de TVA (ex. micro-entreprise sous le seuil) : pas de TVA sur ta facture, mais tes fournitures te coûtent TTC." };
            _cWithVat.Checked += delegate { _cNoVat.IsChecked = false; _costs.VatDeclared = true; try { _costs.Save(); } catch { } RefreshCost(); };
            _cNoVat.Checked += delegate { _cWithVat.IsChecked = false; _costs.VatDeclared = false; try { _costs.Save(); } catch { } RefreshCost(); };
            _cWithVat.Unchecked += delegate { if (_cNoVat.IsChecked != true) _cWithVat.IsChecked = true; };
            _cNoVat.Unchecked += delegate { if (_cWithVat.IsChecked != true) _cNoVat.IsChecked = true; };
            vatSp.Children.Add(_cWithVat); vatSp.Children.Add(_cNoVat);
            sp.Children.Add(vatSp);
            Action showFields = () =>
            {
                grid.Visibility = vatSp.Visibility = _costs.ShowFields ? Visibility.Visible : Visibility.Collapsed;
                fieldsBtn.Content = _costs.ShowFields ? "Masquer ▴" : "Remplir ▾";
            };
            fieldsBtn.Click += delegate { _costs.ShowFields = !_costs.ShowFields; try { _costs.Save(); } catch { } showFields(); };
            showFields();
            _costReady = true;
            _machineCombo.SelectionChanged += delegate { RefreshCost(); };
            RefreshCost();
            return FilIcons.Frame(sp, "#F2B300", "idea");
        }

        // ------------------------------------------------------------------ autres machines (laser, impression couleur)
        FrameworkElement BuildOtherBox()
        {
            var sp = new StackPanel();
            var b = new Button { Padding = new Thickness(10, 3, 10, 3), HorizontalAlignment = HorizontalAlignment.Left,
                ToolTip = "Export de Mr Duss vers d'autres machines (laser, impression couleur, découpe : xTool M2, xTool O1 Omni…) et enregistrement de tes machines." };
            var c = new StackPanel { Orientation = Orientation.Horizontal };
            c.Children.Add(new Border { CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(Color.FromRgb(0xFF, 0x70, 0x43)), Padding = new Thickness(6, 0, 6, 1), Margin = new Thickness(0, 0, 8, 0),
                Child = new TextBlock { Text = "⚡ ✂ 🖨", Foreground = Brushes.White, FontWeight = FontWeights.Bold } });
            c.Children.Add(new TextBlock { Text = "Autres machines  ›", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            b.Content = c;
            b.Click += delegate { OpenOtherMachines(); };
            sp.Children.Add(b);
            var quick = new WrapPanel { Margin = new Thickness(0, 5, 0, 0) };
            foreach (var mn in new[] { "xTool M2", "xTool O1 Omni" })
            {
                string mn0 = mn;
                var qb = new Button { Content = "▶ " + mn, Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(0, 0, 6, 0), ToolTip = "Lance xTool Studio pour la " + mn + "." };
                qb.Click += delegate { string msg; OtherMachinesWindow.LaunchSoftware(mn0, out msg); _colorStatus.Text = msg; };
                quick.Children.Add(qb);
            }
            sp.Children.Add(quick);
            sp.Children.Add(new TextBlock { Text = "Édition Mr Duss : export vers laser et impression couleur (xTool M2, xTool O1 Omni…), enregistre tes machines.",
                Foreground = new SolidColorBrush(Color.FromRgb(0xC8, 0xD0, 0xDA)), TextWrapping = TextWrapping.Wrap, FontSize = 11.5, Margin = new Thickness(0, 4, 0, 0) });
            return FilIcons.Frame(sp, "#FF7043", "what");
        }

        void OpenOtherMachines()
        {
            BitmapSource view = null;
            try
            {
                int w = (int)Math.Max(1, _viewport.ActualWidth), h = (int)Math.Max(1, _viewport.ActualHeight);
                var rtb = new RenderTargetBitmap(w * 2, h * 2, 192, 192, PixelFormats.Pbgra32);
                rtb.Render(_viewport); rtb.Freeze(); view = rtb;
            }
            catch { }
            var win = new OtherMachinesWindow(view, string.IsNullOrEmpty(_file) ? "Mr Duss" : Path.GetFileNameWithoutExtension(_file)) { Owner = this };
            win.ShowDialog();
        }

        // ------------------------------------------------------------------ stock de bobines (RFID)
        TextBlock _stockSum;

        FrameworkElement BuildStockBox()
        {
            var sp = new StackPanel();
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var badge = StockWindow.RfidBadge(); badge.Margin = new Thickness(0, 0, 8, 0);
            badge.ToolTip = "Lecture et écriture des étiquettes RFID / NFC des bobines (lecteur NFC USB).";
            row.Children.Add(badge);
            var b = new Button { Content = "Stock de bobines  ›", Padding = new Thickness(10, 3, 10, 3), FontWeight = FontWeights.SemiBold,
                ToolTip = "Ouvre ton stock réel de bobines (toutes marques) : reste en grammes, lecture / écriture RFID, import du téléphone, mise en place dans l'imprimante." };
            b.Click += delegate { OpenStock(); };
            row.Children.Add(b);
            sp.Children.Add(row);
            _stockSum = new TextBlock { Foreground = new SolidColorBrush(Color.FromRgb(0xC8, 0xD0, 0xDA)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0), FontSize = 11.5 };
            sp.Children.Add(_stockSum);
            RefreshStockSum();
            return FilIcons.Frame(sp, "#1E88E5", "spool");
        }

        void RefreshStockSum()
        {
            if (_stockSum == null) return;
            var l = SpoolStock.Load();
            _stockSum.Text = l.Count == 0 ? "Stock vide : clique pour ajouter tes bobines ou lire leurs étiquettes."
                : l.Count + " bobine" + (l.Count > 1 ? "s" : "") + " en stock · " + (l.Sum(i => i.LeftG) / 1000).ToString("0.##") + " kg restants" +
                  (l.Count(i => i.TotalG > 0 && i.LeftG / i.TotalG < 0.15) > 0 ? " · " + l.Count(i => i.TotalG > 0 && i.LeftG / i.TotalG < 0.15) + " presque finie(s)" : "");
        }

        void OpenStock()
        {
            var w = new StockWindow(CurrentMachine, LoadFromStock) { Owner = this };
            w.ShowDialog();
            RefreshStockSum();
        }

        /// <summary>Bobine du stock mise dans un emplacement de l'imprimante choisie : couleur, type et reste repris.</summary>
        void LoadFromStock(int slot, StockItem it)
        {
            var m = CurrentMachine;
            if (m == null || slot < 0 || slot >= m.Spools.Count) return;
            m.Spools[slot] = new Spool(it.Rgb, string.IsNullOrWhiteSpace(it.Name) ? it.Label : it.Name, it.Type);
            try { MachineStore.Save(_machines, _machineSel, _mixing.IsChecked == true); } catch { }
            if (_spoolLeft == null) LoadSpoolLeft();
            _spoolLeft[SpoolKey(m, slot)] = it.LeftG; SaveSpoolLeft();
            _gamuts.Clear();
            RefreshSpoolStrip();
            ResnapSchemes();
            RefreshDussPanel();
        }

        // ------------------------------------------------------------------ option spéciale Mr Duss : durée, changements, couleurs, reste des bobines
        StackPanel _dussSp; PrintEstimate _dussEst; bool _dussExact; Dictionary<string, double> _spoolLeft;

        FrameworkElement BuildDussPanel()
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = "★ Option spéciale Mr Duss", Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 13, Margin = new Thickness(0, 0, 0, 4) });
            _dussSp = new StackPanel();
            sp.Children.Add(_dussSp);
            return FilIcons.Frame(sp, "#B57BFF", "spool");
        }

        static string SpoolLeftFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MrDuss", "reste-bobines.txt"); } }

        void LoadSpoolLeft()
        {
            _spoolLeft = new Dictionary<string, double>();
            try
            {
                if (!File.Exists(SpoolLeftFile)) return;
                foreach (var l in File.ReadAllLines(SpoolLeftFile, System.Text.Encoding.UTF8))
                {
                    int k = l.LastIndexOf('='); double g;
                    if (k > 0 && double.TryParse(l.Substring(k + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out g)) _spoolLeft[l.Substring(0, k)] = g;
                }
            }
            catch { }
        }

        void SaveSpoolLeft()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SpoolLeftFile));
                File.WriteAllLines(SpoolLeftFile, _spoolLeft.Select(kv => kv.Key + "=" + kv.Value.ToString(CultureInfo.InvariantCulture)).ToArray(), System.Text.Encoding.UTF8);
            }
            catch { }
        }

        /// <summary>Une bobine = imprimante + emplacement + couleur : une autre couleur sur l'emplacement, c'est une autre bobine (reste à redire).</summary>
        static string SpoolKey(Machine m, int k) { return m.Name + "|" + (k + 1) + "|" + ColorExport.Hex(m.Spools[k].Rgb); }

        void RefreshDussPanel()
        {
            if (_dussSp == null) return;
            if (_spoolLeft == null) LoadSpoolLeft();
            _dussSp.Children.Clear();
            var fr = CultureInfo.GetCultureInfo("fr-FR");
            Func<string, TextBlock> line = t =>
            {
                var tb = new TextBlock { Text = t, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 1) };
                _dussSp.Children.Add(tb); return tb;
            };
            var est = _dussEst; var mach = CurrentMachine;
            if (_model == null || est == null) { line("Ouvre un objet : durée, changements de tête, couleurs et filament restant dans les bobines."); return; }
            line("⏱ Durée d'impression : " + CostSettings.Duration(est.Seconds) + (_dussExact ? " (calculée par le slicer)" : " (estimation)"));
            line("🔄 Changements de tête / filament : " + (est.Changes > 0 ? est.Changes.ToString(fr) : _dussExact ? "aucun" : "connus après « Envoyer au slicer »"));
            line("🧵 Filament : " + est.Meters.ToString("0.0", fr) + " m · " + est.Grams.ToString("0", fr) + " g");
            if (mach == null || mach.Spools.Count == 0) { line("Choisis une machine pour voir ses bobines."); return; }
            // part de chaque bobine : surface de chaque couleur de la proposition affichée (estimation, purge non comptée)
            var need = new double[mach.Spools.Count];
            var sc = _current;
            if (sc != null && sc.Labels != null && sc.Palette.Count > 0)
            {
                var cnt = new double[sc.Palette.Count];
                foreach (byte b in sc.Labels) if (b < cnt.Length) cnt[b]++;
                double tot = cnt.Sum();
                for (int i = 0; i < cnt.Length; i++)
                {
                    if (cnt[i] == 0 || tot == 0) continue;
                    List<int> idx;
                    if (sc.Mixed && sc.Mixes != null && i < sc.Mixes.Count && sc.Mixes[i] != null && sc.Mixes[i].Idx != null && sc.Mixes[i].Idx.Length > 0) idx = sc.Mixes[i].Idx.ToList();
                    else idx = new List<int> { MachineStore.Nearest(sc.Palette[i] & 0xFFFFFF, mach.Spools) };
                    foreach (int k in idx) if (k >= 0 && k < need.Length) need[k] += est.Grams * cnt[i] / tot / idx.Count;
                }
            }
            else need[0] = est.Grams;
            int used = need.Count(x => x > 0.5);
            line("🎨 " + used + " couleur" + (used > 1 ? "s" : "") + " de filament" + (sc != null && sc.Mixed ? " (mélangées en Full Spectrum)" : "") + " :");
            if (sc == null) line("ℹ Pas encore de proposition de couleurs affichée : tout est compté sur la bobine 1. Clique sur « Couleurs d'origine » ou choisis une proposition pour voir la part de chaque bobine.");
            // barre de couleurs : la part de chaque bobine
            var bar = new Grid { Height = 14 };
            for (int k = 0; k < need.Length; k++)
            {
                if (need[k] <= 0.5) continue;
                bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(need[k], GridUnitType.Star) });
                var seg = new Border { Background = new SolidColorBrush(Color.FromRgb((byte)(mach.Spools[k].Rgb >> 16), (byte)(mach.Spools[k].Rgb >> 8), (byte)mach.Spools[k].Rgb)),
                                       ToolTip = (k + 1) + ". " + mach.Spools[k].Name + " : ≈ " + need[k].ToString("0", fr) + " g" };
                Grid.SetColumn(seg, bar.ColumnDefinitions.Count - 1); bar.Children.Add(seg);
            }
            _dussSp.Children.Add(new Border { Child = bar, CornerRadius = new CornerRadius(5), ClipToBounds = true, BorderBrush = new SolidColorBrush(Color.FromRgb(0x5A, 0x63, 0x6E)), BorderThickness = new Thickness(1), Margin = new Thickness(0, 2, 0, 4) });
            var summary = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0), FontWeight = FontWeights.SemiBold };
            var good = new SolidColorBrush(Color.FromRgb(0x9B, 0xE0, 0xA8)); var warn = new SolidColorBrush(Color.FromRgb(0xFF, 0xAB, 0x91)); var unk = SubBrush;
            Action updSummary = () =>
            {
                var toChange = new List<string>(); int unknown = 0;
                for (int k = 0; k < need.Length; k++)
                {
                    if (need[k] <= 0.5) continue;
                    double lf;
                    if (!_spoolLeft.TryGetValue(SpoolKey(mach, k), out lf)) unknown++;
                    else if (lf < need[k]) toChange.Add((k + 1) + ". " + mach.Spools[k].Name);
                }
                if (toChange.Count > 0) { summary.Text = "⚠ Bobine à changer pendant l'impression : " + string.Join(", ", toChange) + "."; summary.Foreground = warn; }
                else if (unknown > 0) { summary.Text = "Indique ce qui reste sur " + (unknown > 1 ? "les bobines" : "la bobine") + " (en g) pour savoir s'il faudra en changer."; summary.Foreground = unk; }
                else { summary.Text = "✓ Aucune bobine à changer : il reste assez de filament partout."; summary.Foreground = good; }
            };
            for (int k = 0; k < need.Length; k++)
            {
                if (need[k] <= 0.5) continue;
                int kk = k; string key = SpoolKey(mach, k);
                var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
                var dot = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), BorderBrush = Brushes.White, BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
                                       Background = new SolidColorBrush(Color.FromRgb((byte)(mach.Spools[k].Rgb >> 16), (byte)(mach.Spools[k].Rgb >> 8), (byte)mach.Spools[k].Rgb)) };
                DockPanel.SetDock(dot, Dock.Left); row.Children.Add(dot);
                var gl = new TextBlock { Text = "g restants", Foreground = SubBrush, FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(3, 0, 0, 0) };
                var box = new TextBox { Width = 48, Margin = new Thickness(4, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                                        ToolTip = "Ce qui reste sur cette bobine, en grammes (pèse-la, ou lis son étiquette). Gardé jusqu'au changement de bobine." };
                double left0;
                if (_spoolLeft.TryGetValue(key, out left0)) box.Text = left0.ToString("0", fr);
                DockPanel.SetDock(gl, Dock.Right); DockPanel.SetDock(box, Dock.Right);
                row.Children.Add(gl); row.Children.Add(box);
                var st = new TextBlock { Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, FontSize = 11.5 };
                row.Children.Add(st);
                Action updRow = () =>
                {
                    double lf; string nm = (kk + 1) + ". " + mach.Spools[kk].Name + " : il faut ≈ " + need[kk].ToString("0", fr) + " g";
                    if (!_spoolLeft.TryGetValue(key, out lf)) { st.Text = nm; st.Foreground = Brushes.White; }
                    else if (lf >= need[kk]) { st.Text = nm + " → ✓ assez (reste ≈ " + (lf - need[kk]).ToString("0", fr) + " g)"; st.Foreground = good; }
                    else { st.Text = nm + " → ⚠ à changer (il manque ≈ " + (need[kk] - lf).ToString("0", fr) + " g)"; st.Foreground = warn; }
                };
                box.TextChanged += delegate
                {
                    double v;
                    string tx = box.Text.Trim().Replace(',', '.');
                    if (tx.Length == 0) _spoolLeft.Remove(key);
                    else if (double.TryParse(tx, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v >= 0) _spoolLeft[key] = v;
                    else return;
                    updRow(); updSummary();
                };
                box.LostFocus += delegate { SaveSpoolLeft(); };
                updRow();
                _dussSp.Children.Add(row);
            }
            updSummary();
            _dussSp.Children.Add(summary);
        }

        /// <summary>Notes libres (Documents\Mr Duss - notes\*.txt) : plusieurs notes, enregistrées toutes seules ; « Supprimer » range dans « Corbeille ».</summary>
        void OpenNotes()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mr Duss - notes");
            try { Directory.CreateDirectory(dir); } catch (Exception ex) { MessageBox.Show(this, "Dossier des notes impossible à créer : " + ex.Message, "Mr Duss"); return; }
            var win = new Window { Title = "Mr Duss — notes", Owner = this, Width = 780, Height = 540, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                                   Background = new SolidColorBrush(Color.FromRgb(0x1D, 0x22, 0x29)) };
            var dock = new DockPanel { Margin = new Thickness(10) };
            var left = new DockPanel { Width = 230, Margin = new Thickness(0, 0, 10, 0) };
            var btns = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 6) };
            var bNew = new Button { Content = "+ Nouvelle note", Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 0, 6, 0) };
            var bDel = new Button { Content = "Supprimer", Padding = new Thickness(8, 3, 8, 3), ToolTip = "Range la note dans le sous-dossier « Corbeille » : rien n'est effacé." };
            btns.Children.Add(bNew); btns.Children.Add(bDel);
            DockPanel.SetDock(btns, Dock.Top); left.Children.Add(btns);
            var bFolder = new Button { Content = "Ouvrir le dossier des notes", Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(0, 6, 0, 0) };
            DockPanel.SetDock(bFolder, Dock.Bottom); left.Children.Add(bFolder);
            var list = new ListBox();
            left.Children.Add(list);
            DockPanel.SetDock(left, Dock.Left); dock.Children.Add(left);
            var right = new DockPanel();
            var title = new TextBox { FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6), ToolTip = "Titre de la note (c'est aussi le nom du fichier)" };
            DockPanel.SetDock(title, Dock.Top); right.Children.Add(title);
            var status = new TextBlock { Foreground = SubBrush, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap };
            DockPanel.SetDock(status, Dock.Bottom); right.Children.Add(status);
            var body = new TextBox { AcceptsReturn = true, AcceptsTab = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FontSize = 14 };
            right.Children.Add(body);
            dock.Children.Add(right);
            win.Content = dock;

            var paths = new List<string>();
            string cur = null; bool loading = false, dirty = false;
            var enc = new System.Text.UTF8Encoding(true);
            var bad = Path.GetInvalidFileNameChars();
            Func<string, string> clean = s => { string t0 = new string((s ?? "").Where(ch => !bad.Contains(ch)).ToArray()).Trim(); return t0.Length == 0 ? "Note" : t0; };
            Action fill = () =>
            {
                loading = true;
                paths.Clear(); list.Items.Clear();
                foreach (var f in Directory.GetFiles(dir, "*.txt").OrderByDescending(f0 => File.GetLastWriteTime(f0))) { paths.Add(f); list.Items.Add(Path.GetFileNameWithoutExtension(f)); }
                list.SelectedIndex = cur == null ? -1 : paths.FindIndex(p0 => string.Equals(p0, cur, StringComparison.OrdinalIgnoreCase));
                loading = false;
            };
            Action save = () =>
            {
                if (cur == null || !dirty) return;
                dirty = false;
                try
                {
                    string want = Path.Combine(dir, clean(title.Text) + ".txt");
                    if (!string.Equals(want, cur, StringComparison.OrdinalIgnoreCase))
                    {
                        if (File.Exists(want)) want = Path.Combine(dir, clean(title.Text) + " (" + DateTime.Now.ToString("HHmmss") + ").txt");
                        if (File.Exists(cur)) File.Move(cur, want);
                        cur = want;
                    }
                    File.WriteAllText(cur, body.Text, enc);
                    status.Text = "✓ Enregistré tout seul à " + DateTime.Now.ToString("HH:mm:ss") + " — " + cur;
                    fill();
                }
                catch (Exception ex) { status.Text = "Note non enregistrée : " + ex.Message; }
            };
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            timer.Tick += delegate { timer.Stop(); save(); };
            body.TextChanged += delegate { if (loading) return; dirty = true; timer.Stop(); timer.Start(); };
            title.TextChanged += delegate { if (loading) return; dirty = true; timer.Stop(); timer.Start(); };
            Action<string> open = p =>
            {
                timer.Stop(); save();
                loading = true;
                cur = p;
                title.Text = Path.GetFileNameWithoutExtension(p);
                try { body.Text = File.Exists(p) ? File.ReadAllText(p, System.Text.Encoding.UTF8) : ""; } catch { body.Text = ""; }
                loading = false; dirty = false;
                status.Text = "Tes notes s'enregistrent toutes seules dans « " + dir + " ».";
            };
            list.SelectionChanged += delegate
            {
                if (loading || list.SelectedIndex < 0 || list.SelectedIndex >= paths.Count) return;
                string p = paths[list.SelectedIndex];
                if (!string.Equals(p, cur, StringComparison.OrdinalIgnoreCase)) { open(p); fill(); }
            };
            Action<string, string> create = (nm, text) =>
            {
                timer.Stop(); save();
                string p = Path.Combine(dir, clean(nm) + ".txt");
                if (File.Exists(p)) p = Path.Combine(dir, clean(nm) + " (" + DateTime.Now.ToString("HHmmss") + ").txt");
                try { File.WriteAllText(p, text, enc); } catch (Exception ex) { status.Text = "Note impossible à créer : " + ex.Message; return; }
                open(p); fill();
                body.Focus(); body.CaretIndex = body.Text.Length;
            };
            string objName = _file != null ? Path.GetFileNameWithoutExtension(_file) : null;
            string objFile = _file != null ? Path.GetFileName(_file) : null;
            bNew.Click += delegate
            {
                create("Note " + DateTime.Now.ToString("yyyy-MM-dd HH'h'mm") + (objName != null ? " - " + objName : ""),
                       (objFile != null ? "Objet : " + objFile + "\r\n" : "") + "Date : " + DateTime.Now.ToString("dd/MM/yyyy HH:mm") + "\r\n\r\n");
            };
            bDel.Click += delegate
            {
                if (cur == null) return;
                if (MessageBox.Show(win, "Ranger la note « " + Path.GetFileNameWithoutExtension(cur) + " » dans la corbeille des notes ?\n(Rien n'est effacé : elle va dans le sous-dossier « Corbeille ».)",
                                    "Mr Duss", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                timer.Stop(); save();
                try
                {
                    string bin = Path.Combine(dir, "Corbeille"); Directory.CreateDirectory(bin);
                    string dest = Path.Combine(bin, Path.GetFileName(cur));
                    if (File.Exists(dest)) dest = Path.Combine(bin, Path.GetFileNameWithoutExtension(cur) + " (" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ").txt");
                    File.Move(cur, dest);
                }
                catch (Exception ex) { status.Text = "Impossible : " + ex.Message; return; }
                loading = true; cur = null; title.Text = ""; body.Text = ""; loading = false; dirty = false;
                fill();
                if (paths.Count > 0) { open(paths[0]); fill(); }
            };
            bFolder.Click += delegate { try { Process.Start("explorer.exe", "\"" + dir + "\""); } catch { } };
            win.Closing += delegate { timer.Stop(); save(); };
            fill();
            if (paths.Count == 0) create("Mes notes", "Mes notes Mr Duss\r\n\r\n");
            else { open(paths[0]); fill(); }
            win.Show();
        }

        static string Eur(double x) { return x.ToString("0.00", CultureInfo.GetCultureInfo("fr-FR")) + " €"; }

        /// <summary>Sans calcul du slicer : filament d'après le volume (parois + remplissage ≈ 35 % du plein), ~12 g/h, plus long en multicolore.</summary>
        PrintEstimate QuickEstimate(string machine)
        {
            if (_volModel != _model)
            {
                double vol = 0; var v = _model.V;
                for (int t = 0; t < _model.TriangleCount; t++)
                {
                    int o = t * 9;
                    vol += v[o] * (v[o + 4] * v[o + 8] - v[o + 5] * v[o + 7]) - v[o + 1] * (v[o + 3] * v[o + 8] - v[o + 5] * v[o + 6]) + v[o + 2] * (v[o + 3] * v[o + 7] - v[o + 4] * v[o + 6]);
                }
                _volCm3 = Math.Abs(vol) / 6.0 / 1000.0; _volModel = _model;
            }
            double grams = _volCm3 * 1.24 * 0.35;
            int colors = _current != null ? _current.Palette.Count : 1;
            double hours = grams / 12.0 * (colors > 1 ? 1.6 : 1.0);
            return new PrintEstimate { Machine = machine, Grams = grams, Meters = grams / 2.98, Seconds = hours * 3600 };
        }

        void RefreshCost()
        {
            if (!_costReady) return;
            var fr = CultureInfo.GetCultureInfo("fr-FR");
            Func<TextBox, double> num = tb =>
            {
                double x;
                return double.TryParse(tb.Text.Trim().Replace(" ", "").Replace(',', '.').Replace("€", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out x) && x >= 0 ? x : 0;
            };
            double spool = num(_cSpool), kg = num(_cSpoolKg), kwh = num(_cKwh), hours = num(_cHours) + num(_cMin) / 60.0 + num(_cSec) / 3600.0 + num(_cDays) * 7.0, rate = num(_cRate), buy = num(_cBuy), other = num(_cOther), sell = num(_cSell);
            // réglages gardés pour la prochaine fois (bobine, électricité, taux horaire)
            bool changed = false;
            if (spool > 0 && spool != _costs.SpoolPrice) { _costs.SpoolPrice = spool; changed = true; }
            if (kg > 0 && kg != _costs.SpoolKg) { _costs.SpoolKg = kg; changed = true; }
            if (kwh > 0 && kwh != _costs.EurPerKwh) { _costs.EurPerKwh = kwh; changed = true; }
            if (_cRate.Text.Trim().Length > 0 && rate != _costs.LaborRate) { _costs.LaborRate = rate; changed = true; }
            double vat = num(_cVat), tax = num(_cTax);
            if (_cTtc != null) _cTtc.Text = "Prix TTC : " + (sell > 0 ? Eur(_costs.VatDeclared ? sell * (1 + vat / 100) : sell) + (_costs.VatDeclared ? " (dont TVA " + Eur(sell * vat / 100) + ")" : " (sans TVA)") : "entre un prix de vente HT");
            if (_cVat.Text.Trim().Length > 0 && vat != _costs.VatPct) { _costs.VatPct = vat; changed = true; }
            if (_cTax.Text.Trim().Length > 0 && tax != _costs.TaxPct) { _costs.TaxPct = tax; changed = true; }
            if (spool > 0 && kg > 0 && Math.Abs(spool / kg - _costs.EurPerKg) > 1e-9) { _costs.EurPerKg = spool / kg; changed = true; }
            if (changed) try { _costs.Save(); } catch { }
            if (_model == null) { _dussEst = null; RefreshDussPanel(); _costText.Text ="Ouvre un objet : Mr Duss calcule le temps, le filament et le prix de revient pour la machine choisie."; return; }
            var m = CurrentMachine; string mname = m != null ? m.Name : null;
            bool sameFile = _estimateFile == _file;
            var row = mname == null || !sameFile ? null : _estRows.FirstOrDefault(r => r.Machine == mname && r.Result != null && r.Result.Error == null);
            bool exact = row != null;
            var e = exact ? row.Result : QuickEstimate(mname);
            _dussEst = e; _dussExact = exact; RefreshDussPanel();
            double mat = _costs.Material(e), pow = _costs.Power(e), labor = hours * rate;
            double cost = mat + pow + labor + buy + other;
            // texte du coût : vert = ce qui va bien, rouge = ce qu'on peut améliorer pour gagner plus
            var runs = new List<System.Windows.Documents.Run>();
            Brush okB = new SolidColorBrush(Color.FromRgb(0x5C, 0xD6, 0x7A)), badB = new SolidColorBrush(Color.FromRgb(0xFF, 0x6B, 0x6B));
            Action<string> T = q => runs.Add(new System.Windows.Documents.Run(q));
            Action<string> G = q => runs.Add(new System.Windows.Documents.Run(q) { Foreground = okB });
            Action<string> Rd = q => runs.Add(new System.Windows.Documents.Run(q) { Foreground = badB });
            T((mname ?? "Aucune machine choisie") + " : " + CostSettings.Duration(e.Seconds) + " · " + e.Meters.ToString("0.0", fr) + " m de filament (" + e.Grams.ToString("0", fr) + " g)");
            if (e.Changes > 0)
            {
                if (e.Changes > 60) Rd(", " + e.Changes + " changements de filament (beaucoup : moins de couleurs ou tour de purge plus petite = moins de perte)");
                else G(", " + e.Changes + " changements de filament");
            }
            T(exact ? "\n(calculé par le slicer de cette machine)"
                    : "\n(estimation rapide d'après le volume ; « Envoyer au slicer » donne le vrai temps, changements de couleur compris)");
            T("\nMatière " + Eur(mat) + " · électricité " + Eur(pow) + " (" + _costs.WattsFor(mname).ToString("0", fr) + " W)");
            if (labor > 0)
            {
                // ton temps en heures, minutes, secondes, et en jours de travail de 7 h
                long secs = (long)Math.Round(hours * 3600);
                string hms = (secs / 3600) + " h " + ((secs % 3600) / 60).ToString("00") + " min" + (secs % 60 > 0 ? " " + (secs % 60).ToString("00") + " s" : "");
                T(" · ton temps " + hms + " (≈ " + (hours / 7.0).ToString("0.##", fr) + " jour de 7 h) " + Eur(labor));
            }
            if (buy > 0) T(" · fournitures " + Eur(buy));
            if (other > 0) T(" · autres " + Eur(other));
            T("\nPrix de revient (chargé) HT : " + Eur(cost));
            // points à vérifier : bobine, électricité, taux horaire
            double perKg = _costs.EurPerKg;
            if (perKg <= 20) G("\n✓ Bobine " + perKg.ToString("0.00", fr) + " €/kg : bon prix");
            else Rd("\n✗ Bobine " + perKg.ToString("0.00", fr) + " €/kg : cher, cherche des lots ou des promos (≈ 15 à 20 €/kg)");
            if (_costs.EurPerKwh <= 0.2001 + 1e-6) G("\n✓ Électricité " + _costs.EurPerKwh.ToString("0.0000", fr) + " €/kWh : au tarif réglementé ou moins");
            else Rd("\n✗ Électricité " + _costs.EurPerKwh.ToString("0.0000", fr) + " €/kWh : plus cher que le tarif réglementé (0,2001 €/kWh, option Base) ; imprime en heures creuses si tu as cette option");
            if (rate <= 0) Rd("\n✗ Ton temps n'est pas payé : mets ton taux horaire dans « Remplir ▾ »");
            else if (rate < 15) Rd("\n✗ Taux horaire " + Eur(rate) + "/h : bas, un artisan compte souvent 20 à 40 €/h");
            else G("\n✓ Taux horaire " + Eur(rate) + "/h");
            if (sell > 0)
            {
                double marg = sell - cost;
                double h = e.Seconds / 3600.0 + hours;
                string pct = (cost > 0 ? " (" + (marg / cost * 100).ToString("0", fr) + " % du prix de revient" : " (") + ", taux de marque " + (marg / sell * 100).ToString("0", fr) + " %)";
                if (marg < 0) Rd("\n✗ Vendu à perte : prix de vente HT " + Eur(sell) + " → " + Eur(marg) + pct + ". Prix conseillé : au moins " + Eur(cost * 1.5) + " HT");
                else if (marg / sell < 0.2) Rd("\n✗ Marge faible : " + Eur(marg) + pct + ". Prix conseillé : " + Eur(cost * 1.5) + " HT ou plus");
                else G("\n✓ Rentable : marge " + Eur(marg) + pct);
                if (h > 0)
                {
                    double perH = marg / h;
                    if (rate > 0 && perH < rate) Rd(" · " + Eur(perH) + " gagnés par heure (moins que ton taux horaire)");
                    else T(" · " + Eur(perH) + " gagnés par heure (impression + ton temps)");
                }
                double vatEur = sell * vat / 100, taxEur = sell * tax / 100;
                bool declared = _costs.VatDeclared;
                double real = declared ? sell - mat - pow - buy - other - taxEur : sell - mat - pow - (buy + other) * (1 + vat / 100) - taxEur;
                if (real < 0) Rd("\n✗ Ce que tu gagnes réellement : " + Eur(real));
                else G("\n✓ Ce que tu gagnes réellement : " + Eur(real) + (labor > 0 ? " (dont " + Eur(labor) + " pour ton temps, " + Eur(real - labor) + " en plus)" : ""));
                if (hours > 0) T(" · " + Eur(real / hours) + " par heure de ton temps");
                T("\nDétail TVA, cotisations et rentabilité dans le tableau ci-dessous.");
                FillCostTable(sell, vat, tax, mat + pow, buy + other, labor);
            }
            else
            {
                T("\nℹ Information : clique sur « Remplir ▾ » et remplis tous les coûts (bobine, électricité, ton temps, prix de vente HT…) pour avoir ta rentabilité.");
                FillCostTable(0, 0, 0, 0, 0, 0);
            }
            // les autres machines déjà calculées par leur slicer : pour comparer les heures
            if (sameFile)
            {
                // durée et coût de chaque imprimante calculés par son slicer (ancienne case « Durée et coût estimés du plateau »)
                if (_estRows.Count > 0)
                {
                    T("\nPar imprimante (plateau 1, calculé par son slicer) :");
                    foreach (var er in _estRows)
                        T("\n• " + er.Machine + " (" + er.Slicer + ") : " + (er.Result == null ? "calcul en cours… (le slicer tranche en arrière-plan, 1 à 3 min)" : _costs.Line(er.Result)));
                }
            }
            _costText.Inlines.Clear();
            foreach (var run1 in runs) _costText.Inlines.Add(run1);
            Lang.Now(_costText); Lang.Now(_dussSp); Lang.Now(_costTable);
        }

        /// <summary>
        /// Tableau façon Excel sous le coût : prix HT, TVA, prix TTC, cotisations et rentabilité,
        /// avec TVA (à déclarer) et sans TVA (franchise), la colonne cochée en avant.
        /// </summary>
        void FillCostTable(double sell, double vat, double tax, double matPow, double supplies, double labor)
        {
            if (_costTable == null) return;
            _costTable.Children.Clear(); _costTable.RowDefinitions.Clear(); _costTable.ColumnDefinitions.Clear();
            if (sell <= 0) return;
            bool declared = _costs.VatDeclared;
            double vatEur = sell * vat / 100, taxEur = sell * tax / 100;
            double realVat = sell - matPow - supplies - taxEur, realNoVat = sell - matPow - supplies * (1 + vat / 100) - taxEur;
            var fr = CultureInfo.GetCultureInfo("fr-FR");
            var rows = new List<string[]> {
                new[] { "", (declared ? "☒ " : "☐ ") + "Avec TVA", (declared ? "☐ " : "☒ ") + "Sans TVA" },
                new[] { "Prix de vente HT", Eur(sell), Eur(sell) },
                new[] { "TVA " + vat.ToString("0.#", fr) + " %", Eur(vatEur) + " à reverser", "—" },
                new[] { "Prix TTC (client)", Eur(sell + vatEur), Eur(sell) },
                new[] { "Cotisations " + tax.ToString("0.#", fr) + " % du HT", "− " + Eur(taxEur), "− " + Eur(taxEur) },
                new[] { "Matière + électricité", "− " + Eur(matPow), "− " + Eur(matPow) },
                new[] { "Fournitures + autres", "− " + Eur(supplies) + " HT", "− " + Eur(supplies * (1 + vat / 100)) + " TTC" },
                new[] { "Rentabilité (ce que tu gagnes)", Eur(realVat), Eur(realNoVat) },
                new[] { "  dont ton temps", Eur(labor), Eur(labor) } };
            for (int c = 0; c < 3; c++) _costTable.ColumnDefinitions.Add(new ColumnDefinition { Width = c == 0 ? new GridLength(1.25, GridUnitType.Star) : new GridLength(1, GridUnitType.Star) });
            var line = new SolidColorBrush(Color.FromRgb(0x4A, 0x52, 0x5C));
            for (int r = 0; r < rows.Count; r++)
            {
                _costTable.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                for (int c = 0; c < 3; c++)
                {
                    bool head = r == 0, total = r == rows.Count - 2, chosen = c == (declared ? 1 : 2);
                    Brush fg = Brushes.White;
                    if (total && c > 0) fg = (c == 1 ? realVat : realNoVat) >= 0 ? new SolidColorBrush(Color.FromRgb(0x5C, 0xD6, 0x7A)) : new SolidColorBrush(Color.FromRgb(0xFF, 0x6B, 0x6B));
                    else if (c == 0 || r == rows.Count - 1) fg = new SolidColorBrush(Color.FromRgb(0xC8, 0xD0, 0xDA));
                    var cell = new Border { BorderBrush = line, BorderThickness = new Thickness(c == 0 ? 1 : 0, r == 0 ? 1 : 0, 1, 1), Padding = new Thickness(4, 1, 4, 1),
                        Background = new SolidColorBrush(head ? Color.FromRgb(0x2E, 0x4A, 0x66) : chosen && c > 0 ? Color.FromRgb(0x24, 0x34, 0x28) : (r % 2 == 0 ? Color.FromRgb(0x22, 0x26, 0x2C) : Color.FromRgb(0x1C, 0x20, 0x25))),
                        Child = new TextBlock { Text = rows[r][c], Foreground = fg, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, FontWeight = head || total ? FontWeights.SemiBold : FontWeights.Normal,
                            TextAlignment = c == 0 ? TextAlignment.Left : TextAlignment.Right } };
                    Grid.SetRow(cell, r); Grid.SetColumn(cell, c);
                    _costTable.Children.Add(cell);
                }
            }
        }

        /// <summary>Prix du kWh, du kilo de filament et puissance moyenne de chaque imprimante.</summary>
        void EditCosts()
        {
            var fore = new SolidColorBrush(Color.FromRgb(0xE8, 0xEA, 0xED));
            var win = new Window
            {
                Title = "Prix pour le coût des impressions", Owner = this, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = new SolidColorBrush(Color.FromRgb(0x1D, 0x22, 0x29))
            };
            var fr = CultureInfo.GetCultureInfo("fr-FR");
            var sp = new StackPanel { Margin = new Thickness(16), MaxWidth = 560 };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var boxes = new List<Tuple<string, TextBox>>();
            Action<string, string, string, double> add = (key, label, unit, v) =>
            {
                int r = grid.RowDefinitions.Count;
                grid.RowDefinitions.Add(new RowDefinition());
                var l = new TextBlock { Text = label, Foreground = fore, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 3, 10, 3) };
                var tb = new TextBox { Text = v.ToString("0.####", fr), Margin = new Thickness(0, 3, 6, 3) };
                var u = new TextBlock { Text = unit, Foreground = SubBrush, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetRow(l, r); Grid.SetRow(tb, r); Grid.SetRow(u, r); Grid.SetColumn(tb, 1); Grid.SetColumn(u, 2);
                grid.Children.Add(l); grid.Children.Add(tb); grid.Children.Add(u);
                boxes.Add(Tuple.Create(key, tb));
            };
            add("kwh", "Prix du kWh", "€ (tarif bleu EDF Base : 0,2001 € TTC)", _costs.EurPerKwh);
            add("kg", "Prix du kilo de filament", "€/kg", _costs.EurPerKg);
            foreach (var m in _machines) add("w:" + m.Name, "Puissance moyenne : " + m.Name, "W pendant l'impression", _costs.WattsFor(m.Name));
            sp.Children.Add(grid);
            sp.Children.Add(new TextBlock
            {
                Foreground = SubBrush, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0),
                Text = "Puissance moyenne : 50 à 250 W pendant une impression PLA selon les fabricants (le plateau chauffant consomme le plus ; plus grand plateau ou caisson chauffé = plus). " +
                       "Pour la vraie valeur : une prise wattmètre, la consommation d'une impression divisée par sa durée."
            });
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            var ok = new Button { Content = "Enregistrer", IsDefault = true, Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 8, 0) };
            var cancel = new Button { Content = "Annuler", IsCancel = true, Padding = new Thickness(12, 4, 12, 4) };
            ok.Click += delegate { win.DialogResult = true; };
            row.Children.Add(ok); row.Children.Add(cancel);
            sp.Children.Add(row);
            win.Content = sp;
            if (win.ShowDialog() != true) return;
            foreach (var b in boxes)
            {
                double v;
                if (!double.TryParse(b.Item2.Text.Trim().Replace(',', '.').Replace("€", "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) || v < 0) continue;
                if (b.Item1 == "kwh") _costs.EurPerKwh = v;
                else if (b.Item1 == "kg") _costs.EurPerKg = v;
                else _costs.Watts[b.Item1.Substring(2)] = v;
            }
            try { _costs.Save(); } catch (Exception ex) { MessageBox.Show(this, "Prix non enregistrés : " + ex.Message, "Mr Duss"); }
            RefreshEstimates();
        }

        // ------------------------------------------------------------------ envoi à plusieurs imprimantes
        Action<bool> _afterExport;          // appelé quand un export se termine (file d'envoi à plusieurs imprimantes)
        Queue<Machine> _multiQueue;
        Machine _multiBack;
        List<string> _multiReport;
        Action _multiDone;   // test : fin de la file
        bool _sendTestStarted;

        /// <summary>Test : envoi à plusieurs imprimantes (--envoi-test), slicers non lancés ; compte rendu dans &lt;capture&gt;.envoi.txt.</summary>
        void TestMultiSend()
        {
            var names = CaptureSend.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToList();
            var chosen = names.Select(n => _machines.FirstOrDefault(m => m.Name == n)).Where(m => m != null).ToList();
            var log = new List<string> { "proposition : " + (_current != null ? _current.Name : "(aucune)") + " ; machines : " + string.Join(", ", chosen.Select(m => m.Name)) };
            var sw = Stopwatch.StartNew();
            var guard = new DispatcherTimer { Interval = TimeSpan.FromSeconds(300) };
            Action finish = () =>
            {
                guard.Stop();
                log.Add(string.Format(CultureInfo.InvariantCulture, "durée {0:0.0} s ; machine affichée à la fin : {1}", sw.Elapsed.TotalSeconds, CurrentMachine != null ? CurrentMachine.Name : "-"));
                log.Add("--- message affiché :"); log.Add(_colorStatus.Text);
                log.Add("--- fichiers « ouverts » :"); log.AddRange(_testOpened);
                try { File.WriteAllText(_capture + ".envoi.txt", string.Join("\r\n", log), System.Text.Encoding.UTF8); } catch { }
                SaveCaptureAndClose();
            };
            guard.Tick += delegate { log.Add("DÉLAI DÉPASSÉ (file restante : " + (_multiQueue != null ? _multiQueue.Count : 0) + ")"); _multiDone = null; finish(); };
            guard.Start();
            _multiQueue = new Queue<Machine>(chosen);
            _multiBack = CurrentMachine;
            _multiReport = new List<string>();
            _multiDone = finish;
            NextMulti();
        }

        void FinishedExport(bool ok)
        {
            var a = _afterExport; _afterExport = null;
            if (a != null) Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => a(ok)));
        }

        /// <summary>Slicer utilisé pour une imprimante : celui de la marque, ou Snapmaker Orca pour les mélanges.</summary>
        SlicerApp SlicerFor(Machine m, bool mixed)
        {
            // mélanges : le slicer de la marque qui les fait (Anycubic Slicer Next, Flash Studio), sinon Snapmaker Orca
            if (mixed) return Slicers.Default(m.Name, true);
            return Slicers.Default(m.Name, false);
        }

        /// <summary>Fenêtre : coche les imprimantes ; pour chacune, la proposition est recalée sur ses bobines et ouverte dans son slicer.</summary>
        void SendToMany()
        {
            if (_current == null || _multiQueue != null) return;
            var fore = new SolidColorBrush(Color.FromRgb(0xE8, 0xEA, 0xED));
            var win = new Window
            {
                Title = "Envoyer à plusieurs imprimantes", Owner = this, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = new SolidColorBrush(Color.FromRgb(0x1D, 0x22, 0x29))
            };
            var sp = new StackPanel { Margin = new Thickness(16), MaxWidth = 620 };
            sp.Children.Add(new TextBlock
            {
                Foreground = fore, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10),
                Text = "« " + (_current.Original ?? _current).Name + " » : pour chaque imprimante cochée, Mr Duss relit ses bobines, recale les couleurs dessus" +
                       (_mixing.IsChecked == true ? " (avec les mélanges si l'imprimante en a au moins 2)" : "") +
                       ", prépare le 3MF et l'ouvre dans son slicer. Tu lances l'impression depuis chaque slicer.\n" +
                       "Ensuite, sous le message : durée, longueur de filament et coût (matière et électricité) pour chaque imprimante, calculés par son slicer en arrière-plan."
            });
            var boxes = new List<Tuple<CheckBox, Machine>>();
            foreach (var m in _machines)
            {
                bool mix = _mixing.IsChecked == true && CanMix(m);
                var sl = SlicerFor(m, mix);
                string how = sl == null ? "aucun slicer installé" : sl.Name + (mix ? (sl.MixFormat == "slots" ? " — mélanges « Mixed Filament »" : sl.FullSpectrum ? " — mélanges Full Spectrum" : " — bobine la plus proche") : " — bobines");
                if (mix && sl != null && Slicers.BrandOf(m.Name) == "creality" && sl.Brand != "creality") how += " (Creality Print n'est pas installé)";
                var cb = new CheckBox { IsChecked = m == CurrentMachine, Margin = new Thickness(0, 3, 0, 3),
                    Content = new TextBlock { Foreground = fore, Text = m.Name + "  →  " + how + "   (" + m.Spools.Count + " bobines : " + string.Join(", ", m.Spools.Select(x => MachineStore.ColorWord(x.Rgb))) + ")" } };
                boxes.Add(Tuple.Create(cb, m));
                sp.Children.Add(cb);
            }
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            var go = new Button { Content = "Préparer et ouvrir", IsDefault = true, Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0, 0, 8, 0) };
            var cancel = new Button { Content = "Annuler", IsCancel = true, Padding = new Thickness(12, 4, 12, 4) };
            go.Click += delegate { win.DialogResult = true; };
            row.Children.Add(go); row.Children.Add(cancel);
            sp.Children.Add(row);
            win.Content = sp;
            if (win.ShowDialog() != true) return;
            var chosen = boxes.Where(b => b.Item1.IsChecked == true).Select(b => b.Item2).ToList();
            if (chosen.Count == 0) return;
            _multiQueue = new Queue<Machine>(chosen);
            _multiBack = CurrentMachine;
            _multiReport = new List<string>();
            NextMulti();
        }

        void NextMulti()
        {
            if (_multiQueue == null) return;
            if (_multiQueue.Count == 0 || _current == null)
            {
                var report = _multiReport; var back = _multiBack; var done = _multiDone;
                _multiQueue = null; _multiReport = null; _multiBack = null; _multiDone = null;
                if (back != null && CurrentMachine != back) _machineCombo.SelectedItem = back;
                _colorStatus.Text = "Envoi à " + report.Count + " imprimante(s) :\n" + string.Join("\n", report);
                if (done != null) done();
                return;
            }
            var m = _multiQueue.Dequeue();
            if (CurrentMachine != m) _machineCombo.SelectedItem = m;   // recale la proposition affichée sur ses bobines
            WhenIdle(() =>
            {
                if (_current == null) { _multiReport.Add("• " + m.Name + " : pas de couleurs à envoyer"); NextMulti(); return; }
                var sl = SlicerFor(m, _current.Mixed);
                _afterExport = ok =>
                {
                    string first = (_colorStatus.Text ?? "").Split('\n').FirstOrDefault(x => x.StartsWith("Envoyé") || x.StartsWith("Fichier d'origine") || x.StartsWith("Échec")) ?? "";
                    _multiReport.Add("• " + m.Name + " : " + (ok ? (first.Length > 0 ? first : "ouvert dans " + (sl != null ? sl.Name : "le slicer")) : "échec — " + _colorStatus.Text));
                    NextMulti();
                };
                SendToSlicer(sl);
            });
        }

        /// <summary>Attend que le recalage des couleurs soit fini (60 s au plus), puis act().</summary>
        void WhenIdle(Action act)
        {
            int ticks = 0, calm = 0;
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            timer.Tick += delegate
            {
                ticks++;
                calm = _applyBusy || _painting || _sending ? 0 : calm + 1;
                if (calm < 3 && ticks < 300) return;
                timer.Stop();
                act();
            };
            timer.Start();
        }

        void SendToSlicer(SlicerApp slicer) { SendToSlicer(slicer, false); }

        /// <summary>
        /// Bouton « palette » (guide, gamme) : l'objet peint avec la proposition affichée part dans le slicer de l'imprimante,
        /// avec toute la palette (liste des filaments + pastilles sur le plateau 2), même si « Mélanges » n'est pas coché.
        /// </summary>
        void SendObjectWithPalette(SlicerApp slicer, Action<string> report)
        {
            if (_current == null || _seg == null || _sending || _applyBusy) { report("Ouvre d'abord un objet et choisis une proposition de couleurs."); return; }
            string sname = slicer != null ? slicer.Name : "le slicer";
            report("Envoi de l'objet peint (« " + _current.Name + " ») et de la palette dans " + sname + "…");
            if (_multiQueue == null)
                _afterExport = ok => report(ok ? "Objet peint envoyé dans " + sname + " avec la palette. Détails dans la fenêtre principale."
                                               : "Envoi impossible : " + _colorStatus.Text);
            SendToSlicer(slicer, true);
        }

        void SendToSlicer(SlicerApp slicer, bool withPalette)
        {
            if (_current == null || _sending) { FinishedExport(false); return; }
            // d'abord les bobines vraiment en place : la proposition est recalée dessus avant l'export
            CheckSpoolsThen(msg => _colorStatus.Text = msg, note =>
            {
                if (_current == null) { FinishedExport(false); return; }
                _sendNote = note;
                string dir = Path.Combine(Path.GetTempPath(), "MrDuss");
                Directory.CreateDirectory(dir);
                // avec une machine : 3MF peint, chaque triangle porte directement son numéro de bobine
                var mm = CurrentMachine;
                string stem = Path.GetFileNameWithoutExtension(_file) + " - " + _current.Name + (_multiQueue != null && mm != null ? " - " + mm.Name : "");
                ExportAsync(Path.Combine(dir, SafeName(stem) + (_current.Slots || _current.Mixed || withPalette ? ".3mf" : ".obj")), true, slicer, withPalette);
            });
        }

        // ------------------------------------------------------------------ bobines relues avant chaque envoi au slicer
        bool _sending;
        string _sendNote;   // résultat de la relecture des bobines, ajouté au message de l'envoi

        /// <summary>Met en place les bobines d'une synchro (un emplacement marqué en panne le reste), enregistre et recale les propositions.</summary>
        string ApplySync(Machine m, SpoolSource src)
        {
            var old = m.Spools;
            var changes = new List<string>();
            int n = Math.Max(old.Count, src.Spools.Count);
            for (int k = 0; k < n; k++)
            {
                if (k >= src.Spools.Count) { changes.Add("bobine " + (k + 1) + " retirée"); continue; }
                if (k >= old.Count) { changes.Add("bobine " + (k + 1) + " = " + src.Spools[k].Name); continue; }
                if ((old[k].Rgb & 0xFFFFFF) != (src.Spools[k].Rgb & 0xFFFFFF))
                    changes.Add("bobine " + (k + 1) + " : " + (old[k].Name == src.Spools[k].Name
                        ? old[k].Name + " " + ColorExport.Hex(old[k].Rgb) + " → " + ColorExport.Hex(src.Spools[k].Rgb)
                        : old[k].Name + " → " + src.Spools[k].Name));
                else if (src.Spools[k].Off && !old[k].Off) changes.Add("bobine " + (k + 1) + " vide");
            }
            m.Spools = src.Spools.Select(x => x.Copy()).ToList();
            for (int k = 0; k < m.Spools.Count && k < old.Count; k++) m.Spools[k].Off |= old[k].Off;
            m.SyncKey = src.Key;
            m.SetAt = src.Sure ? DateTime.Now : src.When;
            if (string.IsNullOrWhiteSpace(m.Address) && src.Address.Length > 0) m.Address = src.Address;
            try { MachineStore.Save(_machines, _machineSel, _mixing.IsChecked == true); } catch { }
            _gamuts.Clear(); _gamut = null;
            RefreshSpoolStrip();
            ResnapSchemes();
            if (_paintMode) RefreshPaintPanel();
            return changes.Count == 0 ? "teintes affinées" : string.Join(" ; ", changes);
        }

        /// <summary>
        /// Relit les bobines de l'imprimante choisie (U1 : par le réseau ; autres marques : dernière synchro du slicer de la marque).
        /// Lues sur l'imprimante et différentes : mises en place d'office. D'après un slicer : on demande. Puis go() quand la
        /// proposition est recalée.
        /// </summary>
        void CheckSpoolsThen(Action<string> report, Action<string> go)
        {
            var m = CurrentMachine;
            if (m == null) { go(null); return; }
            var allCopy = _machines.Select(x => x.CopyAll()).ToList();
            var probe = allCopy[_machines.IndexOf(m)];
            _sending = true;
            int gen = ++_syncGen;   // une relecture déjà en route ne s'affiche plus par-dessus
            report("Lecture des bobines du moment de « " + m.Name + " » " +
                   (SpoolImport.ReadsOverNetwork(m) && !string.IsNullOrWhiteSpace(m.Address) ? "sur l'imprimante (" + m.Address.Trim() + ")" : "(synchro du slicer de la marque)") + "…");
            Mouse.OverrideCursor = Cursors.AppStarting;
            Task.Run(() =>
            {
                string why;
                var src = SpoolImport.Sync(probe, allCopy, out why);
                return Tuple.Create(src, why);
            }).ContinueWith(t =>
            {
                Mouse.OverrideCursor = null;
                _sending = false;
                if (CurrentMachine != m) { FinishedExport(false); return; }
                var src = t.IsFaulted ? null : t.Result.Item1;
                string why = t.IsFaulted ? (t.Exception.InnerException ?? t.Exception).Message : t.Result.Item2;
                bool resnapped;
                string note = ShowSyncResult(m, src, why, false, out resnapped);
                if (src == null) note = "Bobines non relues (" + why + ") : celles enregistrées pour « " + m.Name + " » sont utilisées.";
                if (!resnapped) { go(note); return; }
                // recalage en cours (application de la proposition) : on attend qu'il finisse, 20 s au plus
                int ticks = 0;
                var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
                timer.Tick += delegate
                {
                    if ((_applyBusy || _painting) && ++ticks < 133) return;
                    timer.Stop();
                    go(note);
                };
                timer.Start();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        /// <summary>Avant d'utiliser les bobines (Full Spectrum, propositions, gamme) : bobines du moment d'abord, puis l'action.</summary>
        void WithSpoolsOfTheMoment(Action go)
        {
            if (CurrentMachine == null || _sending) { if (!_sending) go(); return; }
            CheckSpoolsThen(msg => _colorStatus.Text = msg, note => { go(); if (note != null && (_colorStatus.Text ?? "").StartsWith("Lecture des bobines")) _colorStatus.Text = note; });
        }

        void SaveColored()
        {
            if (_current == null) return;
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "3MF peint – filaments 1, 2, 3… (*.3mf)|*.3mf|OBJ coloré + MTL (*.obj)|*.obj|STL – une pièce par couleur (*.stl)|*.stl",
                FileName = SafeName(Path.GetFileNameWithoutExtension(_file) + " - couleurs"),
                InitialDirectory = Path.GetDirectoryName(_file)
            };
            if (dlg.ShowDialog(this) != true) return;
            if (dlg.FilterIndex == 3 || dlg.FileName.EndsWith(".stl", StringComparison.OrdinalIgnoreCase)) ExportStlAsync(dlg.FileName);
            else ExportAsync(dlg.FileName, false);
        }

        /// <summary>Couleurs à exporter de la proposition affichée : n° de couleur par triangle, couleurs et noms.</summary>
        ColorScheme ExportScheme()
        {
            var cur = _current.Clone();
            ColorAdvisor.DropUnused(cur);
            if (cur.Mixed && cur.Targets != null) cur.Palette = new List<int>(cur.Targets);
            return cur;
        }

        /// <summary>Un STL par couleur (pièces fermées qui s'emboîtent), avec une notice.</summary>
        void ExportStlAsync(string path)
        {
            if (_current == null || _model == null || _applyBusy || _painting) return;
            var cur = ExportScheme(); var model = _model; string title = Path.GetFileNameWithoutExtension(_file);
            if (cur.Labels == null || cur.Labels.Length != model.TriangleCount) { _colorStatus.Text = "Export STL impossible : la mise en couleur ne correspond pas au modèle."; return; }
            var names = Enumerable.Range(0, cur.Palette.Count).Select(i => i < cur.ColorNames.Count && !string.IsNullOrWhiteSpace(cur.ColorNames[i]) ? cur.ColorNames[i] : MachineStore.ColorWord(cur.Palette[i])).ToList();
            double depth = ColorStl.DefaultDepth(model);
            _applyBusy = true; UpdateColorButtons(); Mouse.OverrideCursor = Cursors.Wait;
            _colorStatus.Text = "Export STL : une pièce par couleur…";
            Task.Run(() =>
            {
                var parts = ColorStl.Write(model, cur.Labels, cur.Palette, names, path, depth);
                string notice = Path.Combine(Path.GetDirectoryName(path), SafeName(Path.GetFileNameWithoutExtension(path) + " - pièces STL.txt"));
                File.WriteAllText(notice, ColorStl.Notice(parts, title, depth), System.Text.Encoding.UTF8);
                return parts;
            }).ContinueWith(t =>
            {
                Mouse.OverrideCursor = null; _applyBusy = false; UpdateColorButtons();
                if (t.IsFaulted) { _colorStatus.Text = "Échec de l'export STL : " + (t.Exception.InnerException ?? t.Exception).Message; return; }
                var parts = t.Result;
                var ci = CultureInfo.GetCultureInfo("fr-FR");
                bool open = parts.Any(p => p.OpenEdges > 0);
                _colorStatus.Text = "Enregistré : " + parts.Count + " pièce(s) STL dans " + Path.GetDirectoryName(path) + "\n" +
                    string.Join(" · ", parts.Select(p => "filament " + (p.Index + 1) + " = " + p.Name + (p.Main ? " (avec l'intérieur)" : ""))) + "\n" +
                    "Dans le slicer : glisse toutes les pièces ensemble, réponds Oui à « un seul objet en plusieurs pièces », puis donne à chaque pièce son filament. " +
                    "Les autres couleurs forment une peau de " + depth.ToString("0.0#", ci) + " mm. Notice : « … - pièces STL.txt »." +
                    (open ? "\n! Le modèle d'origine a des trous : certaines pièces ne sont pas parfaitement fermées (le slicer les répare en général)." : "");
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        void ShowInFolder()
        {
            if (_file != null) Process.Start("explorer.exe", "/select,\"" + _file + "\"");
        }

        StackPanel _side;                         // panneau de droite (capture --panneau)
        public static string CapturePanel;        // test : --panneau image.png (tout le panneau de droite, sur toute sa hauteur)
        public static string CaptureEstimates;   // test : --estimation-test "machine|slicer|fichier.gcode;;…" (cadre Durée et coût d'après de vrais G-code)

        void SaveCaptureAndClose()
        {
            if (CaptureEstimates != null)
            {
                _estRows.Clear(); _estimateFile = _file;
                foreach (var part in CaptureEstimates.Split(new[] { ";;" }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var f = part.Split('|');
                    if (f.Length < 3) continue;
                    var e = new PrintEstimate { Machine = f[0], Slicer = f[1] };
                    if (f[2] == "-") e = null;   // « calcul en cours »
                    else if (!File.Exists(f[2]) || !Estimator.Parse(f[2], e)) e.Error = "pas de durée dans le G-code";
                    _estRows.Add(new EstimateRow { Machine = f[0], Slicer = f[1], Result = e });
                }
                RefreshEstimates();
                UpdateLayout();
                _estimateBox.BringIntoView();
                UpdateLayout();
            }
            if (CapturePanel != null && _side != null)
            {
                try
                {
                    UpdateLayout();
                    int w = (int)Math.Ceiling(_side.ActualWidth) + 24, h = (int)Math.Ceiling(_side.ActualHeight) + 24;
                    var dv = new DrawingVisual();
                    using (var dc = dv.RenderOpen())
                    {
                        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x25, 0x2A, 0x31)), null, new Rect(0, 0, w, h));
                        dc.DrawRectangle(new VisualBrush(_side) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(12, 12, w - 24, h - 24));
                    }
                    var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); bmp.Render(dv);
                    var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(bmp));
                    using (var fs = File.Create(CapturePanel)) enc.Save(fs);
                }
                catch (Exception ex) { Program.LogCrash(ex); }
            }
            try { RenderTo(_capture); }
            finally { Close(); }
        }

        void RenderTo(string path)
        {
            var el = (FrameworkElement)Content;
            if (Environment.GetEnvironmentVariable("MRDUSS_TEXTES") == "1") try { Lang.Dump(this, Path.ChangeExtension(path, ".textes.txt")); } catch { }
            var rtb = new RenderTargetBitmap((int)el.ActualWidth, (int)el.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(el);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(path)) enc.Save(fs);
        }

        // ------------------------------------------------------------------ démo filmée (v2.31)
        // MrDuss.exe --capture x.png modèle.3mf --demo <dossier>   (ffmpeg : variable MRDUSS_FFMPEG)
        // Mr Duss se pilote seul, hors de l'écran, et filme chaque image (1920×1080, 25 im/s) dans <dossier>\demo-images.mp4.
        // <dossier>\durees.txt : « scène secondes » par ligne (longueur de la voix de chaque scène).
        public static string DemoDir;
        ComboBox _langBoxRef;
        FilamentLabel _brandTag;
        sealed class DemoStep { public string Id; public Action Act; public Func<FrameworkElement> Target; public bool Click = true; public Action<int, int> OnFrame; }
        List<DemoStep> _demoSteps; Dictionary<string, double> _demoDur;
        System.Diagnostics.Process _demoFf; Stream _demoIn; byte[] _demoBuf;
        int _demoFrame, _dsIdx = -1, _dsFrame, _dsTotal, _dsIdle, _dsClickFrame = -1000, _demoLang0;
        bool _dsWaiting, _dsClicked; DemoStep _ds; FrameworkElement _dsTarget;
        Point _demoCursor = new Point(1700, 980), _dsFrom, _dsTo;
        ColorScheme _demoPick; DateTime _demoStart;
        readonly List<string> _demoLog = new List<string>();

        void StartDemo()
        {
            try
            {
                var root = (FrameworkElement)Content;
                Width = 1600; Height = 960; root.Width = 1536; root.Height = 864; root.HorizontalAlignment = HorizontalAlignment.Left; root.VerticalAlignment = VerticalAlignment.Top;   // 1536×864 à 120 ppp = 1920×1080
                UpdateLayout();
                SetView(-30, 55); _dist *= 1.45; UpdateCamera();
                _demoDur = new Dictionary<string, double>();
                var df = Path.Combine(DemoDir, "durees.txt");
                if (File.Exists(df))
                    foreach (var l in File.ReadAllLines(df))
                    {
                        var p = l.Trim().Split(' ');
                        double d;
                        if (p.Length == 2 && double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out d)) _demoDur[p[0]] = d;
                    }
                _demoLang0 = Lang.Current;
                _demoSteps = new List<DemoStep>
                {
                    new DemoStep { Id = "intro", Target = () => _title, Click = false },
                    new DemoStep { Id = "origine", Act = AddOriginSchemes, Target = () => _btnOrigin },
                    new DemoStep { Id = "proposer", Act = ProposeColors, Target = () => _btnPropose },
                    new DemoStep { Id = "choisir", Act = () => { if (_demoPick != null) ApplyScheme(_demoPick, false); },
                                   Target = () => { _demoPick = _schemes.Where(s => s != _currentSource).Skip(1).FirstOrDefault() ?? _schemes.FirstOrDefault(s => s != _currentSource);
                                                    Border b; return _demoPick != null && _cards.TryGetValue(_demoPick, out b) ? (FrameworkElement)b : _btnPropose; } },
                    new DemoStep { Id = "degrades", Act = AddGradientSchemes, Target = () => _btnGradient },
                    new DemoStep { Id = "degrade2", Act = () => { if (_demoPick != null) ApplyScheme(_demoPick, false); },
                                   Target = () => { _demoPick = _schemes.LastOrDefault(s => s != _currentSource);
                                                    Border b; return _demoPick != null && _cards.TryGetValue(_demoPick, out b) ? (FrameworkElement)b : _btnGradient; } },
                    new DemoStep { Id = "bobines", Target = () => _spoolStrip, Click = false },
                    new DemoStep { Id = "langues", Target = () => _langBoxRef,
                                   Act = () => { _langBoxRef.SelectedIndex = 1; },
                                   OnFrame = (f, n) => { if (f == n * 2 / 5) _langBoxRef.SelectedIndex = 3; if (f == n * 3 / 4) _langBoxRef.SelectedIndex = 0; } },
                    new DemoStep { Id = "envoyer", Target = () => _btnSend },
                };
                var ff = Environment.GetEnvironmentVariable("MRDUSS_FFMPEG");
                var psi = new System.Diagnostics.ProcessStartInfo(ff,
                    "-hide_banner -loglevel error -y -f rawvideo -pix_fmt bgra -s 1920x1080 -framerate 12.5 -i - -r 25 -c:v libx264 -preset veryfast -crf 18 -pix_fmt yuv420p \"" +
                    Path.Combine(DemoDir, "demo-images.mp4") + "\"")
                { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true };
                _demoFf = System.Diagnostics.Process.Start(psi);
                _demoIn = _demoFf.StandardInput.BaseStream;
                _demoBuf = new byte[1920 * 1080 * 4];
                _demoStart = DateTime.Now;
                var t = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(30) };
                t.Tick += delegate { if (!DemoTick()) { t.Stop(); EndDemo(); } };
                t.Start();
            }
            catch (Exception ex) { _demoLog.Add("erreur démarrage : " + ex.Message); EndDemo(); }
        }

        Point DemoCenter(FrameworkElement t, out Rect r)
        {
            r = Rect.Empty;
            var root = (FrameworkElement)Content;
            try
            {
                if (t == null || !t.IsVisible) return _demoCursor;
                r = t.TransformToAncestor(root).TransformBounds(new Rect(0, 0, t.ActualWidth, t.ActualHeight));
                return new Point(r.X + Math.Min(r.Width / 2, 60), r.Y + r.Height / 2);
            }
            catch { return _demoCursor; }
        }

        /// <summary>Une image de la démo ; false = fini.</summary>
        bool DemoTick()
        {
            if ((DateTime.Now - _demoStart).TotalMinutes > 75) { _demoLog.Add("délai dépassé"); return false; }
            Rect r;
            if (_dsWaiting)
            {
                if (_applyBusy || _aiRunning || _applyingScheme) { _dsIdle = 0; return true; }
                if (++_dsIdle < 10) return true;
                _dsWaiting = false;
                UpdateLayout();
                if (_dsTarget != null) { try { _dsTarget.BringIntoView(); } catch { } UpdateLayout(); }
                _demoCursor = _dsTo = DemoCenter(_dsTarget, out r);
            }
            if (_ds == null || _dsFrame >= _dsTotal)
            {
                _dsIdx++;
                if (_dsIdx >= _demoSteps.Count) return false;
                _ds = _demoSteps[_dsIdx];
                double sec; if (!_demoDur.TryGetValue(_ds.Id, out sec)) sec = 6;
                _dsTotal = Math.Max(15, (int)Math.Round(sec * 12.5)); _dsFrame = 0; _dsClicked = false;
                _demoLog.Add(_ds.Id + " " + _demoFrame + " " + _dsTotal);
                UpdateLayout();
                try { _dsTarget = _ds.Target(); } catch { _dsTarget = null; }
                if (_dsTarget != null) { try { _dsTarget.BringIntoView(); } catch { } UpdateLayout(); }
                _dsFrom = _demoCursor; _dsTo = DemoCenter(_dsTarget, out r);
            }
            if (_ds.OnFrame != null) { try { _ds.OnFrame(_dsFrame, _dsTotal); } catch { } }
            double k = Math.Min(1.0, _dsFrame / 9.0); k = k * k * (3 - 2 * k);
            if (!_dsWaiting) _demoCursor = new Point(_dsFrom.X + (_dsTo.X - _dsFrom.X) * k, _dsFrom.Y + (_dsTo.Y - _dsFrom.Y) * k);
            bool clickNow = _ds.Click && !_dsClicked && _dsFrame == 10;
            if (clickNow) _dsClickFrame = _demoFrame;
            if (!_ds.Click && _dsFrame == 10) _dsClickFrame = _demoFrame - 1000;   // pas de clic : seulement le cadre
            _yaw += 0.3; UpdateCamera();
            WriteDemoFrame(_ds.Click ? _demoFrame - _dsClickFrame : _dsFrame - 10);
            _dsFrame++;
            if (clickNow)
            {
                _dsClicked = true;
                if (_ds.Act != null)
                {
                    try { _ds.Act(); } catch (Exception ex) { _demoLog.Add(_ds.Id + " : " + ex.Message); }
                    _dsWaiting = true; _dsIdle = 0;
                }
            }
            return true;
        }

        void WriteDemoFrame(int sinceClick)
        {
            var root = (FrameworkElement)Content;
            root.UpdateLayout();
            Rect tr; DemoCenter(_dsTarget, out tr);
            var rtb = new RenderTargetBitmap(1920, 1080, 120, 120, PixelFormats.Pbgra32);
            var bg = new DrawingVisual();
            using (var dc = bg.RenderOpen()) dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x1E, 0x22, 0x27)), null, new Rect(0, 0, 1536, 864));
            rtb.Render(bg);
            rtb.Render(root);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var gold = Color.FromRgb(0xFF, 0xD1, 0x66);
                if (!tr.IsEmpty && sinceClick >= 0 && sinceClick < 38)
                {
                    byte a = (byte)(sinceClick < 30 ? 230 : 230 * (38 - sinceClick) / 8);
                    var rr = tr; rr.Inflate(5, 5);
                    dc.DrawRoundedRectangle(null, new Pen(new SolidColorBrush(Color.FromArgb(a, gold.R, gold.G, gold.B)), 3), rr, 7, 7);
                }
                if (_ds != null && _ds.Click && sinceClick >= 0 && sinceClick < 9)
                {
                    double q = sinceClick / 8.0;
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)(90 * (1 - q)), gold.R, gold.G, gold.B)),
                                   new Pen(new SolidColorBrush(Color.FromArgb((byte)(255 * (1 - q)), gold.R, gold.G, gold.B)), 3),
                                   _demoCursor, 6 + 26 * q, 6 + 26 * q);
                }
                // curseur (flèche blanche bordée de noir)
                var c = _demoCursor; double s = 1.35;
                var g = new StreamGeometry();
                using (var gc = g.Open())
                {
                    gc.BeginFigure(new Point(c.X, c.Y), true, true);
                    gc.PolyLineTo(new[] { new Point(c.X, c.Y + 17 * s), new Point(c.X + 4.5 * s, c.Y + 13 * s), new Point(c.X + 7.5 * s, c.Y + 20 * s),
                                          new Point(c.X + 10 * s, c.Y + 19 * s), new Point(c.X + 7 * s, c.Y + 12.5 * s), new Point(c.X + 12.5 * s, c.Y + 12.5 * s) }, true, true);
                }
                dc.DrawGeometry(Brushes.White, new Pen(Brushes.Black, 1.3), g);
            }
            rtb.Render(dv);
            rtb.CopyPixels(_demoBuf, 1920 * 4, 0);
            _demoIn.Write(_demoBuf, 0, _demoBuf.Length);
            if (_demoFrame % 50 == 0)
            {
                try
                {
                    var enc = new JpegBitmapEncoder { QualityLevel = 85 }; enc.Frames.Add(BitmapFrame.Create(rtb));
                    using (var fs = File.Create(Path.Combine(DemoDir, string.Format("verif-{0:D4}.jpg", _demoFrame)))) enc.Save(fs);
                }
                catch { }
            }
            _demoFrame++;
        }

        void EndDemo()
        {
            try { if (_demoIn != null) _demoIn.Close(); } catch { }
            try { if (_demoFf != null) _demoFf.WaitForExit(180000); } catch { }
            try { if (_langBoxRef != null) _langBoxRef.SelectedIndex = _demoLang0; } catch { }
            _demoLog.Add("fin " + _demoFrame);
            try { File.WriteAllLines(Path.Combine(DemoDir, "demo-log.txt"), _demoLog); } catch { }
            Close();
        }

        // ------------------------------------------------------------------ calque photo
        public static string CapturePhoto;          // test : --calque <photo> <yaw> <pitch> <zoom> <droite> <haut> [couleurs]
        public static double[] CapturePhotoView;
        public static int CapturePhotoColors;

        /// <summary>Test : vue réglée (angles, zoom, décalage en rayons du modèle), photo posée, capture du calage, puis calque et capture.</summary>
        void TestPhoto()
        {
            var v = CapturePhotoView;
            SetView(v[0], v[1]); _dist *= v[2]; UpdateCamera();
            var look = _camera.LookDirection; look.Normalize();
            var right = Vector3D.CrossProduct(look, _camera.UpDirection); right.Normalize();
            var up = Vector3D.CrossProduct(right, look); up.Normalize();
            _pan = right * (v[3] * _radius) + up * (v[4] * _radius);
            UpdateCamera();
            StartPhoto(DecodeImage(File.ReadAllBytes(CapturePhoto)), Path.GetFileName(CapturePhoto));
            if (CapturePhotoColors > 0) _photoColors.SelectedIndex = CapturePhotoColors - 1;
            var guard = new DispatcherTimer { Interval = TimeSpan.FromSeconds(150) };
            guard.Tick += delegate { guard.Stop(); try { File.WriteAllText(Path.ChangeExtension(_capture, ".txt"), "délai dépassé ; état : " + _colorStatus.Text, System.Text.Encoding.UTF8); } catch { } SaveCaptureAndClose(); };
            guard.Start();
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                try { RenderTo(Path.ChangeExtension(_capture, ".calage.png")); } catch { }
                if (CapturePhotoView.Length > 5 && CapturePhotoView[5] < 0) { SaveCaptureAndClose(); return; }   // calage seul
                ApplyPhoto();
            }));
        }

        static readonly string[] PhotoExtensions = new[] { ".svg", ".jpg", ".jpeg", ".jfif", ".png", ".webp", ".bmp", ".heic", ".heif", ".tif", ".tiff" }.Concat(ImageOps.RawExtensions).ToArray();

        Border BuildPhotoBar()
        {
            var fore = new SolidColorBrush(Color.FromRgb(0xE8, 0xEA, 0xED));
            _photoInfo = new TextBlock { Foreground = fore, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };
            _photoOpacity = new Slider { Minimum = 0, Maximum = 1, Value = 0.5, Width = 110, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 12, 0),
                ToolTip = "Transparence de la photo : à gauche on voit le modèle, à droite la photo" };
            _photoOpacity.ValueChanged += delegate { _photoLayer.Opacity = _photoOpacity.Value; };
            _photoColors = new ComboBox { Width = 70, Margin = new Thickness(4, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Nombre de couleurs reprises sur la photo (« Auto » : regroupe les teintes proches ; les ombres ne comptent pas comme une couleur)" };
            _photoColors.Items.Add("Auto");
            for (int i = 2; i <= 10; i++) _photoColors.Items.Add(i.ToString(CultureInfo.InvariantCulture));
            _photoColors.SelectedIndex = 0;
            _photoSnap = new CheckBox { Content = new TextBlock { Text = "Caler sur les reliefs", Foreground = fore }, IsChecked = true, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0),
                ToolTip = "Les limites de couleur suivent les creux du modèle (contour des yeux, collier…) plutôt que la photo au pixel près" };
            var apply = Btn("Appliquer la photo", "Chaque partie visible prend la couleur de la photo à sa place ; le dos et le dessous prolongent les couleurs voisines.", delegate { ApplyPhoto(); });
            var close = Btn("Fermer", "Fermer le calque (Échap)", delegate { ClosePhoto(); });
            var row = new WrapPanel();
            Func<string, TextBlock> lab = s => new TextBlock { Text = s, Foreground = fore, VerticalAlignment = VerticalAlignment.Center };
            row.Children.Add(lab("Photo :")); row.Children.Add(_photoOpacity);
            row.Children.Add(lab("Couleurs :")); row.Children.Add(_photoColors);
            row.Children.Add(_photoSnap); row.Children.Add(apply); row.Children.Add(close);
            var sp = new StackPanel(); sp.Children.Add(_photoInfo); sp.Children.Add(row);
            _photoBar = new Border
            {
                Child = sp, Visibility = Visibility.Collapsed, Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(10), MaxWidth = 680,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(Color.FromArgb(0xE6, 0x1D, 0x22, 0x29)), BorderBrush = new SolidColorBrush(Color.FromRgb(0x1F, 0x6F, 0xB2)), BorderThickness = new Thickness(1)
            };
            // les clics sur la barre ne font pas tourner le modèle
            _photoBar.MouseDown += (s, e) => e.Handled = true;
            _photoBar.MouseUp += (s, e) => e.Handled = true;
            _photoBar.MouseWheel += (s, e) => e.Handled = true;
            return _photoBar;
        }

        void PhotoMenu(FrameworkElement anchor)
        {
            if (_model == null || _model.TriangleCount == 0) return;
            var menu = new ContextMenu { PlacementTarget = anchor, Placement = PlacementMode.Bottom };
            Action<string, string, Func<byte[]>> add = (header, name, load) =>
            {
                var mi = new MenuItem { Header = header };
                mi.Click += delegate
                {
                    try { StartPhoto(DecodeImage(load()), name); }
                    catch (Exception ex) { MessageBox.Show(this, "Image illisible « " + name + " » : " + ex.Message, "Mr Duss"); }
                };
                menu.Items.Add(mi);
            };
            if (_refImage != null) { var d = _refImage.Data; add("Image de référence actuelle (« " + _refImageName + " »)", _refImageName ?? "image de référence", () => d); }
            // photos posées à côté du modèle (ex. la photo du vendeur dans le même dossier)
            try
            {
                foreach (var f in Directory.GetFiles(Path.GetDirectoryName(_file)).Where(f => PhotoExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
                                           .OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase).Take(10))
                { string ff = f; add("Photo du dossier : " + Path.GetFileName(f), Path.GetFileName(f), () => File.ReadAllBytes(ff)); }
            }
            catch { }
            // photos rangées dans le 3MF par le créateur
            foreach (var p in ModelPictures(_file)) { var pp = p; add("Photo dans le fichier 3MF : " + pp.Item1, pp.Item1, () => pp.Item2); }
            foreach (var r in _savedImages.Take(10)) { var rr = r; add("Image gardée : " + (string.IsNullOrEmpty(rr.Caption) ? "image" : rr.Caption), rr.Caption ?? "image gardée", () => rr.Data); }
            foreach (var r in _webImages.Where(w => !_savedImages.Any(s => SameImage(s, w))).Take(8)) { var rr = r; add("Image trouvée sur Internet : " + (string.IsNullOrEmpty(rr.Caption) ? "image" : rr.Caption), rr.Caption ?? "image trouvée", () => rr.Data); }
            if (menu.Items.Count > 0) menu.Items.Add(new Separator());
            var choose = new MenuItem { Header = "Choisir une photo…" };
            choose.Click += delegate
            {
                var dlg = new Microsoft.Win32.OpenFileDialog { Filter = ImageOps.OpenFilter };
                if (_file != null) dlg.InitialDirectory = Path.GetDirectoryName(_file);
                if (dlg.ShowDialog(this) != true) return;
                try { StartPhoto(DecodeImage(File.ReadAllBytes(dlg.FileName)), Path.GetFileName(dlg.FileName)); }
                catch (Exception ex) { MessageBox.Show(this, "Image illisible : " + ex.Message, "Mr Duss"); }
            };
            menu.Items.Add(choose);
            bool clip = false; try { clip = Clipboard.ContainsImage(); } catch { }
            var paste = new MenuItem { Header = "Coller l'image copiée", IsEnabled = clip };
            paste.Click += delegate { try { var img = Clipboard.GetImage(); if (img != null) StartPhoto(img, "image collée"); } catch (Exception ex) { MessageBox.Show(this, "Impossible de coller l'image : " + ex.Message, "Mr Duss"); } };
            menu.Items.Add(paste);
            if (_photoBar.Visibility == Visibility.Visible && _photoSrc != null)
            {
                var src0 = _photoSrc; string nm0 = _photoName;
                var rt = new MenuItem { Header = "Retoucher la photo du calque (bobines, contraste, contours, recadrage)…" };
                rt.Click += delegate { OpenRetouch(src0, nm0); };
                menu.Items.Add(rt);
            }
            if (_photoBar.Visibility == Visibility.Visible) { var cl = new MenuItem { Header = "Fermer le calque" }; cl.Click += delegate { ClosePhoto(); }; menu.Items.Add(cl); }
            menu.Items.Add(new Separator());
            menu.Items.Add(PlateMenuItem(_photoBar.Visibility == Visibility.Visible ? _photoSrc : null, _photoName));
            menu.IsOpen = true;
        }

        string _autoOrigin;   // plaque image qu'on vient de créer : ses couleurs sont reprises dès l'ouverture

        /// <summary>Fenêtre « Couper / taille » : le résultat s'ouvre dans Mr Duss (couleurs affichées gardées).</summary>
        void OpenCut()
        {
            if (_model == null || _model.TriangleCount == 0) { ShowOverlay("Ouvre d'abord un modèle (STL, 3MF)."); return; }
            int[] cols = _current != null ? TriangleColors(_current, ShowEstimate) : _model.C;
            bool has = _current != null || _model.HasColors;
            var w = new CutWindow(_model, cols, has, _file != null ? Path.GetFileName(_file) : "modèle", CurrentMachine != null ? CurrentMachine.Name : null,
                                  (p, colored) => { if (colored) _autoOrigin = p; LoadFile(p); }) { Owner = this };
            w.Show();
        }

        /// <summary>Fenêtre « Plaque image » : la plaque créée s'ouvre dans Mr Duss avec ses couleurs.</summary>
        /// <summary>Boutons peinture 3D couleur / Lithophanie : choisir la photo, puis la fenêtre « Plaque image » sur ce type.</summary>
        /// <summary>« Peinture 3D couleur » : avec un objet ouvert, propose d'abord le pinceau (couleurs Full Spectrum), puis la plaque photo (v2.33).</summary>
        void PaintOrPlate(Button b)
        {
            if (_model == null || _model.TriangleCount == 0) { ImportForPlate(0); return; }
            var cm = new ContextMenu { PlacementTarget = b, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            var miPaint = new MenuItem { Header = Lang.Tr("Peindre l'objet 3D au pinceau, avec les couleurs Full Spectrum", false), FontWeight = FontWeights.Bold };
            miPaint.Click += delegate
            {
                if (!_paintMode) TogglePaint();
                _tool = "brush"; RefreshPaintPanel();
                if (_paintBox != null) _paintBox.BringIntoView();
            };
            var miPlate = new MenuItem { Header = Lang.Tr("Faire une plaque peinte à partir d'une photo…", false) };
            miPlate.Click += delegate { ImportForPlate(0); };
            cm.Items.Add(miPaint); cm.Items.Add(miPlate);
            cm.IsOpen = true;
        }

        void ImportForPlate(int kind)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = ImageOps.OpenFilter, Title = kind >= 3 ? "Photo pour la lithophanie" : "Photo pour la peinture 3D couleur" };
            if (_file != null) try { dlg.InitialDirectory = Path.GetDirectoryName(_file); } catch { }
            if (dlg.ShowDialog(this) != true) return;
            try { OpenPlate(DecodeImage(File.ReadAllBytes(dlg.FileName)), Path.GetFileName(dlg.FileName), kind); }
            catch (Exception ex) { MessageBox.Show(this, "Image illisible : " + ex.Message, "Mr Duss"); }
        }

        void OpenPlate(BitmapSource src, string name) { OpenPlate(src, name, -1); }

        void OpenPlate(BitmapSource src, string name, int kind)
        {
            var m = CurrentMachine;
            var spools = m != null ? Enumerable.Range(0, m.Spools.Count).Where(i => m.CanUse(i)).Select(i => m.Spools[i].Rgb & 0xFFFFFF).ToList() : new List<int>();
            var range = m != null && CanMix(m) ? FullSpectrum.Palette(m).Where(r => r.Idx.All(i => m.CanUse(i))).Select(r => r.Rgb & 0xFFFFFF).ToList() : new List<int>();
            var w = new PlateWindow(src, name, spools, range, m != null ? m.Name : null, p => { _autoOrigin = p; LoadFile(p); }) { Owner = this };
            if (_model != null && _model.TriangleCount > 0)
                w.Decal = (b, n) =>
                {
                    // plaquer l'image sur l'objet ouvert : pinceau › autocollant, l'image est prête, un clic sur l'objet la pose
                    SetDecalImage(b, n);
                    if (!_paintMode) TogglePaint();
                    _tool = "decal"; RefreshPaintPanel();
                    Activate();
                };
            w.Show();
            if (kind >= 0) w.StartKind(kind);
        }

        MenuItem PlateMenuItem(BitmapSource src, string name)
        {
            var it = new MenuItem { Header = "Plaque image (peinture 3D couleur, Full Spectrum, découpe en morceaux)…",
                                    ToolTip = "L'image devient une plaque à imprimer à plat : taille, hauteur de couche, relief, couleurs de tes bobines, coupée en morceaux pour une grande déco." };
            it.Click += delegate
            {
                if (src != null) { OpenPlate(src, name); return; }
                var dlg = new Microsoft.Win32.OpenFileDialog { Filter = ImageOps.OpenFilter };
                if (dlg.ShowDialog(this) != true) return;
                try { OpenPlate(DecodeImage(File.ReadAllBytes(dlg.FileName)), Path.GetFileName(dlg.FileName)); }
                catch (Exception ex) { MessageBox.Show(this, "Image illisible : " + ex.Message, "Mr Duss"); }
            };
            return it;
        }

        /// <summary>Fenêtre de retouche : le résultat devient l'image de référence ou le calque photo.</summary>
        void OpenRetouch(BitmapSource src, string name)
        {
            if (src == null) return;
            var m = CurrentMachine;
            var spools = m != null ? Enumerable.Range(0, m.Spools.Count).Where(i => m.CanUse(i)).Select(i => m.Spools[i].Rgb & 0xFFFFFF).ToList() : new List<int>();
            var range = m != null && CanMix(m) ? FullSpectrum.Palette(m).Where(r => r.Idx.All(i => m.CanUse(i))).Select(r => r.Rgb & 0xFFFFFF).ToList() : new List<int>();
            var w = new ImageRetouchWindow(src, name, spools, range, m != null ? m.Name : null,
                (b, n) => SetRefImage(b, n),
                (b, n) => { if (_model != null && _model.TriangleCount > 0) StartPhoto(b, n); }) { Owner = this };
            w.Show();
        }

        static BitmapSource DecodeImage(byte[] data)
        {
            return ImageOps.Decode(data);   // JPEG, PNG, WebP, HEIC, TIFF, RAW d'appareil photo
        }

        /// <summary>Photos rangées dans un 3MF par son créateur (Auxiliaries/Model Pictures, Profile Pictures).</summary>
        static List<Tuple<string, byte[]>> ModelPictures(string file)
        {
            var list = new List<Tuple<string, byte[]>>();
            if (file == null || !file.EndsWith(".3mf", StringComparison.OrdinalIgnoreCase)) return list;
            try
            {
                using (var za = System.IO.Compression.ZipFile.OpenRead(file))
                    foreach (var en in za.Entries.Where(en => en.FullName.StartsWith("Auxiliaries/", StringComparison.OrdinalIgnoreCase) && en.FullName.IndexOf("Pictures/", StringComparison.OrdinalIgnoreCase) >= 0
                                                          && PhotoExtensions.Contains(Path.GetExtension(en.Name).ToLowerInvariant()) && en.Length > 0 && en.Length < 30 * 1024 * 1024))
                    {
                        if (list.Any(x => x.Item1 == en.Name) || list.Count >= 12) continue;
                        using (var s = en.Open()) using (var ms = new MemoryStream()) { s.CopyTo(ms); list.Add(Tuple.Create(en.Name, ms.ToArray())); }
                    }
            }
            catch { }
            return list;
        }

        void StartPhoto(BitmapSource src, string name)
        {
            if (src == null) return;
            if (_paintMode) TogglePaint();
            double sc = Math.Min(1.0, 1600.0 / Math.Max(src.PixelWidth, src.PixelHeight));
            BitmapSource b = sc < 1 ? (BitmapSource)new TransformedBitmap(src, new ScaleTransform(sc, sc)) : src;
            var conv = new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0); conv.Freeze();
            _photoSrc = conv; _photoName = name;
            _photoLayer.Source = conv; _photoLayer.Visibility = Visibility.Visible;
            _photoOpacity.Value = 0.5; _photoLayer.Opacity = 0.5;
            _photoBar.Visibility = Visibility.Visible;
            _photoInfo.Text = "Calque « " + name + " » : aligne le modèle sur la photo (clic gauche : tourner · clic droit : déplacer · molette : zoom), " +
                              "puis « Appliquer la photo ». Les parties vues prennent la couleur de la photo, le dos et le dessous prolongent les couleurs voisines.";
            _hint.Text = "Calque photo : clic gauche = tourner · clic droit / molette appuyée = déplacer · molette = zoom · Échap = fermer le calque";
        }

        void ClosePhoto()
        {
            _photoLayer.Visibility = Visibility.Collapsed; _photoLayer.Source = null;
            _photoBar.Visibility = Visibility.Collapsed;
            _photoSrc = null;
            if (!_paintMode) _hint.Text = DefaultHint;
        }

        void ApplyPhoto()
        {
            if (_photoSrc == null || _model == null) return;
            if (_aiRunning || _applyBusy) { _colorStatus.Text = "Patiente : un calcul de couleurs est en cours."; return; }
            double vw = _viewport.ActualWidth, vh = _viewport.ActualHeight;
            int pw = _photoSrc.PixelWidth, ph = _photoSrc.PixelHeight;
            var px = new int[pw * ph];
            _photoSrc.CopyPixels(px, pw * 4, 0);
            double s = Math.Min(vw / pw, vh / ph);
            var view = new PhotoView
            {
                PosX = _camera.Position.X, PosY = _camera.Position.Y, PosZ = _camera.Position.Z,
                LookX = _camera.LookDirection.X, LookY = _camera.LookDirection.Y, LookZ = _camera.LookDirection.Z,
                UpX = _camera.UpDirection.X, UpY = _camera.UpDirection.Y, UpZ = _camera.UpDirection.Z,
                FovDeg = _camera.FieldOfView, ViewW = (int)vw, ViewH = (int)vh,
                Photo = px, PhotoW = pw, PhotoH = ph, PhotoScale = s, PhotoX = (vw - pw * s) / 2, PhotoY = (vh - ph * s) / 2
            };
            int colors = _photoColors.SelectedIndex <= 0 ? 0 : int.Parse((string)_photoColors.SelectedItem, CultureInfo.InvariantCulture);
            bool snap = _photoSnap.IsChecked == true;
            string name = _photoName ?? "photo";
            PhotoResult info = null;
            AddLocalSchemes("Calque de la photo « " + name + " » sur le modèle…",
                seg =>
                {
                    var r = PhotoProjection.Project(seg, view, colors, snap);
                    info = r;
                    var sc = new ColorScheme
                    {
                        Name = "Calque photo", Source = "Photo", Category = "Référence", Labels = r.Labels,
                        Description = "Couleurs prises sur « " + (name.Length > 40 ? name.Substring(0, 40) + "…" : name) + " », là où tu as aligné le modèle ; le dos et le dessous prolongent les couleurs vues."
                    };
                    sc.Palette = new List<int>(r.Palette);
                    sc.ColorNames = r.Palette.Select(c => { string w = MachineStore.ColorWord(c); return w.Length > 0 ? char.ToUpper(w[0]) + w.Substring(1) : w; }).ToList();
                    return new List<ColorScheme> { sc };
                },
                list =>
                {
                    if (list.Count == 0 || info == null) return "Le calque n'a rien donné.";
                    _photoOpacity.Value = 0;   // on voit le résultat ; remonte le curseur pour comparer avec la photo
                    var ci = CultureInfo.GetCultureInfo("fr-FR");
                    if (_capture != null)
                        try
                        {
                            File.WriteAllText(Path.ChangeExtension(_capture, ".txt"),
                                "couleurs : " + string.Join(" ", info.Palette.Select(c => ColorExport.Hex(c))) + "\r\nvus : " + info.SeenTriangles + " triangles, " + string.Format(ci, "{0:P1}", info.SeenArea) +
                                "\r\nhors photo : " + string.Format(ci, "{0:P1}", info.OutsidePhoto) + "\r\nreliefs fermés : " + info.Reliefs + ", recolorés d'un bloc : " + info.ReliefsRecolored, System.Text.Encoding.UTF8);
                        }
                        catch { }
                    return "Calque photo appliqué : " + info.Palette.Count + " couleur(s) (" + string.Join(", ", info.Palette.Select(c => MachineStore.ColorWord(c)).Distinct()) + "). " +
                           string.Format(ci, "{0:P0}", info.SeenArea) + " de la surface est vue sur la photo ; le reste (dos, dessous) prolonge les couleurs voisines." +
                           (info.OutsidePhoto > 0.15 ? "\n! Une partie du modèle dépasse de la photo : recentre-le ou dézoome, puis applique à nouveau." : "") +
                           "\nCurseur « Photo » : comparer. Retouche au pinceau si besoin, puis « Enregistrer… » (3MF avec les couleurs) ou « Envoyer au slicer ».";
                });
        }
    }

    /// <summary>Texte « écrit au filament » : couleurs de bobines, lignes de couches, reflet du fil (v2.31). Traduit selon la langue choisie.</summary>
    public sealed class FilamentLabel : FrameworkElement
    {
        public static readonly KeyValuePair<Color, double>[] Colors =
        {
            new KeyValuePair<Color, double>(Color.FromRgb(0xFF, 0x5A, 0x5F), 0.0),
            new KeyValuePair<Color, double>(Color.FromRgb(0xFF, 0xA6, 0x3D), 0.2),
            new KeyValuePair<Color, double>(Color.FromRgb(0xFF, 0xE0, 0x66), 0.4),
            new KeyValuePair<Color, double>(Color.FromRgb(0x5C, 0xD6, 0x7A), 0.6),
            new KeyValuePair<Color, double>(Color.FromRgb(0x4F, 0xC3, 0xF7), 0.8),
            new KeyValuePair<Color, double>(Color.FromRgb(0xB3, 0x88, 0xFF), 1.0),
        };
        readonly string _fr; readonly double _size; Geometry _geo; int _lang = -1; double _scale = 1;
        public FilamentLabel(string fr, double size) { _fr = fr; _size = size; }
        public void Refresh() { _lang = -1; InvalidateMeasure(); InvalidateVisual(); }

        Geometry Geo()
        {
            if (_geo != null && _lang == Lang.Current) return _geo;
            _lang = Lang.Current;
            string s = _fr;
            if (Lang.Current != 0) { try { s = Lang.Tr(_fr, false) ?? _fr; } catch { } }
            var ft = new FormattedText(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe Script, Microsoft YaHei UI, Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), _size, Brushes.White);
            _geo = ft.BuildGeometry(new Point(2, 1));
            _geo.Freeze();
            return _geo;
        }

        protected override Size MeasureOverride(Size available)
        {
            var b = Geo().Bounds;
            if (b.IsEmpty) return new Size(0, 0);
            double w = b.Right + 4, h = b.Bottom + 4;
            _scale = (!double.IsInfinity(available.Width) && available.Width > 10 && available.Width < w) ? available.Width / w : 1;   // trop long : réduit pour tenir
            return new Size(w * _scale, h * _scale);
        }

        protected override void OnRender(DrawingContext dc)
        {
            var g = Geo(); var b = g.Bounds;
            if (b.IsEmpty) return;
            dc.PushTransform(new ScaleTransform(_scale, _scale));
            // ombre portée
            dc.PushTransform(new TranslateTransform(1.2, 1.8));
            dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(130, 0, 0, 0)), null, g);
            dc.Pop();
            // le fil : dégradé des bobines, bord plus sombre
            var fill = new LinearGradientBrush { StartPoint = new Point(b.Left, 0), EndPoint = new Point(b.Right, 0), MappingMode = BrushMappingMode.Absolute };
            foreach (var c in Colors) fill.GradientStops.Add(new GradientStop(c.Key, c.Value));
            dc.DrawGeometry(fill, new Pen(new SolidColorBrush(Color.FromArgb(160, 0x12, 0x12, 0x12)), _size > 20 ? 1.1 : 0.7) { LineJoin = PenLineJoin.Round }, g);
            // lignes de couches, comme une pièce imprimée
            dc.PushClip(g);
            var layer = new Pen(new SolidColorBrush(Color.FromArgb(55, 0, 0, 0)), 0.6);
            double step = _size > 20 ? 2.4 : 1.8;
            for (double y = b.Top + step; y < b.Bottom; y += step) dc.DrawLine(layer, new Point(b.Left, y), new Point(b.Right, y));
            // reflet du fil en haut, plus sombre en bas
            var gloss = new LinearGradientBrush { StartPoint = new Point(0, b.Top), EndPoint = new Point(0, b.Bottom), MappingMode = BrushMappingMode.Absolute };
            gloss.GradientStops.Add(new GradientStop(Color.FromArgb(150, 255, 255, 255), 0));
            gloss.GradientStops.Add(new GradientStop(Color.FromArgb(45, 255, 255, 255), 0.42));
            gloss.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.55));
            gloss.GradientStops.Add(new GradientStop(Color.FromArgb(60, 0, 0, 0), 1));
            dc.DrawRectangle(gloss, null, b);
            dc.Pop();
            dc.Pop();
        }
    }
}
