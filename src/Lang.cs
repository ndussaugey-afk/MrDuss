// Langue de l'interface : français, anglais, espagnol, chinois. Le texte est écrit en français dans le code ;
// un passage régulier sur les fenêtres ouvertes remplace les textes connus (boutons, titres, cases, cadres)
// et des morceaux de phrases des textes calculés (coût…). Choix gardé dans %APPDATA%\MrDuss\langue.txt.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Threading;

namespace Viewer3D
{
    public static class Lang
    {
        public static readonly string[] Codes = { "fr", "en", "es", "zh" };
        public static readonly string[] Names = { "Français", "English", "Español", "中文" };
        public static int Current;
        static Dictionary<string, string>[] _fwd, _rev;
        static List<KeyValuePair<string, string>>[] _ffwd, _frev;
        static DispatcherTimer _timer;
        static int _backPasses;
        sealed class Box { public string S; public int L; }
        static readonly ConditionalWeakTable<object, Box> _done = new ConditionalWeakTable<object, Box>();

        static string FilePath { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MrDuss", "langue.txt"); } }

        public static void Load()
        {
            try { if (File.Exists(FilePath)) { int i = Array.IndexOf(Codes, File.ReadAllText(FilePath).Trim()); if (i >= 0) Current = i; } } catch { }
        }

        public static void Set(int i)
        {
            if (i < 0 || i >= Codes.Length || i == Current) return;
            Current = i;
            try { Directory.CreateDirectory(Path.GetDirectoryName(FilePath)); File.WriteAllText(FilePath, Codes[i]); } catch { }
            if (i == 0) _backPasses = 3;
            Tick();
        }

        /// <summary>Traduit tout de suite un morceau d'interface qui vient d'être refait en français.</summary>
        public static void Now(DependencyObject o) { if (Current == 0 || o == null) return; Build(); try { Apply(o); } catch { } }

        /// <summary>Test : écrit les textes affichés pas encore traduits (MRDUSS_TEXTES=1 avec --capture).</summary>
        public static void Dump(DependencyObject root, string file)
        {
            Build();
            var seen = new HashSet<string>(); var tips = new HashSet<string>();
            Action<string, HashSet<string>> keep = (s, set) =>
            {
                if (string.IsNullOrWhiteSpace(s)) return;
                foreach (var line in s.Split('\n'))
                {
                    var q = line.Trim();
                    if (q.Length < 2 || !q.Any(char.IsLetter) || _fwd[1].ContainsKey(q)) continue;
                    set.Add(q);
                }
            };
            Action<DependencyObject> walk = null;
            Action<InlineCollection> inl = null;
            inl = ic => { foreach (var i in ic) { var r = i as Run; if (r != null) keep(r.Text, seen); var sp = i as Span; if (sp != null) inl(sp.Inlines); } };
            walk = o =>
            {
                if (o == null || o is TextBox || o is PasswordBox) return;
                var cb = o as ComboBox; if (cb != null) { foreach (var it in cb.Items) if (it is string) keep((string)it, seen); return; }
                var tb = o as TextBlock; if (tb != null) { inl(tb.Inlines); if (tb.ToolTip is string) keep((string)tb.ToolTip, tips); return; }
                var cc = o as ContentControl; if (cc != null && cc.Content is string) keep((string)cc.Content, seen);
                var hc = o as HeaderedContentControl; if (hc != null && hc.Header is string) keep((string)hc.Header, seen);
                var fe = o as FrameworkElement; if (fe != null && fe.ToolTip is string) keep((string)fe.ToolTip, tips);
                foreach (var c in LogicalTreeHelper.GetChildren(o)) { var d = c as DependencyObject; if (d != null) walk(d); }
            };
            walk(root);
            File.WriteAllText(file, "# textes\n" + string.Join("\n", seen.OrderBy(x => x)) + "\n# bulles\n" + string.Join("\n", tips.OrderBy(x => x)), new UTF8Encoding(false));
        }

        public static void Start()
        {
            if (_timer != null) return;
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
            _timer.Tick += delegate { Tick(); };
            _timer.Start();
            Tick();
        }

        static void Tick()
        {
            if (Current == 0 && _backPasses <= 0) return;
            if (Current == 0) _backPasses--;
            Build();
            try { foreach (Window w in Application.Current.Windows) Apply(w); } catch { }
        }

        static void Build()
        {
            if (_fwd != null) return;
            _fwd = new Dictionary<string, string>[4]; _rev = new Dictionary<string, string>[4];
            _ffwd = new List<KeyValuePair<string, string>>[4]; _frev = new List<KeyValuePair<string, string>>[4];
            for (int l = 1; l < 4; l++) { _fwd[l] = new Dictionary<string, string>(); _rev[l] = new Dictionary<string, string>(); _ffwd[l] = new List<KeyValuePair<string, string>>(); _frev[l] = new List<KeyValuePair<string, string>>(); }
            foreach (var raw in Data.Split('\n'))
            {
                var line = raw.TrimEnd('\r'); if (line.Trim() == "") continue;
                bool frag = line.StartsWith("~"); if (frag) line = line.Substring(1);
                var c = line.Split('|'); if (c.Length < 4) continue;
                for (int l = 1; l < 4; l++)
                {
                    if (frag) { _ffwd[l].Add(new KeyValuePair<string, string>(c[0], c[l])); _frev[l].Add(new KeyValuePair<string, string>(c[l], c[0])); }
                    else { _fwd[l][c[0].Trim()] = c[l].Trim(); _rev[l][c[l].Trim()] = c[0].Trim(); }
                }
            }
            for (int l = 1; l < 4; l++) { _ffwd[l] = _ffwd[l].OrderByDescending(p => p.Key.Length).ToList(); _frev[l] = _frev[l].OrderByDescending(p => p.Key.Length).ToList(); }
        }

        static string Keep(string orig, string trimmed, string repl)
        {
            int a = orig.IndexOf(trimmed, StringComparison.Ordinal);
            return a < 0 ? repl : orig.Substring(0, a) + repl + orig.Substring(a + trimmed.Length);
        }

        static string Exact(string s, Dictionary<string, string> d)
        {
            string t = s.Trim(), r;
            return t.Length > 0 && d.TryGetValue(t, out r) ? Keep(s, t, r) : null;
        }

        static string Frags(string s, List<KeyValuePair<string, string>> f)
        {
            foreach (var p in f) if (p.Key.Length > 0 && s.IndexOf(p.Key, StringComparison.Ordinal) >= 0) s = s.Replace(p.Key, p.Value);
            return s;
        }

        static string ByLines(string s, Func<string, string> one)
        {
            if (s.IndexOf('\n') < 0) return one(s);
            return string.Join("\n", s.Split('\n').Select(one));
        }

        /// <summary>Texte dans la langue choisie (depuis le français, ou depuis une autre langue déjà mise).</summary>
        public static string Tr(string s, bool fragments)
        {
            if (string.IsNullOrEmpty(s)) return s;
            Build();
            // retour au français
            string fr = s;
            for (int l = 1; l < 4; l++) { var x = Exact(s, _rev[l]); if (x != null) { fr = x; break; } }
            if (fr == s)
                fr = ByLines(s, line => { for (int l = 1; l < 4; l++) { var x = Exact(line, _rev[l]); if (x != null) return x; } if (fragments) for (int l = 1; l < 4; l++) line = Frags(line, _frev[l]); return line; });
            if (Current == 0) return fr;
            var y = Exact(fr, _fwd[Current]); if (y != null) return y;
            // ligne par ligne (bulles d'aide sur plusieurs lignes) ; morceaux de phrases seulement pour les textes affichés
            return ByLines(fr, line => Exact(line, _fwd[Current]) ?? (fragments ? Frags(line, _ffwd[Current]) : line));
        }

        static void Set(object key, string cur, bool fragments, Action<string> apply)
        {
            if (string.IsNullOrEmpty(cur)) return;
            Box b;
            if (_done.TryGetValue(key, out b) && b.S == cur && b.L == Current) return;
            var t = Tr(cur, fragments);
            if (t != cur) apply(t);
            if (b == null) { b = new Box(); _done.Add(key, b); }
            b.S = t; b.L = Current;
        }

        static void Inlines(InlineCollection ic)
        {
            foreach (var inl in ic.ToList())
            {
                var r = inl as Run; if (r != null) { var rr = r; Set(rr, rr.Text, true, v => rr.Text = v); continue; }
                var sp = inl as Span; if (sp != null) Inlines(sp.Inlines);
            }
        }

        // Listes déroulantes : le texte affiché est traduit, la valeur (en français) reste la même pour le programme.
        static readonly ConditionalWeakTable<ComboBox, int[]> _cbLang = new ConditionalWeakTable<ComboBox, int[]>();
        static DataTemplate _cbTpl;
        class TrConv : System.Windows.Data.IValueConverter
        {
            public object Convert(object v, Type t, object p, System.Globalization.CultureInfo c) { var s = v as string; return s == null ? v : Tr(s, true); }
            public object ConvertBack(object v, Type t, object p, System.Globalization.CultureInfo c) { return v; }
        }
        static void Combo(ComboBox cb)
        {
            if (cb.IsEditable) return;
            // éléments riches (icône + texte) : on traduit les textes à l'intérieur
            foreach (var it in cb.Items) { var d = it as DependencyObject; if (d != null) Apply(d); }
            int[] st;
            if (_cbLang.TryGetValue(cb, out st))
            {
                if (st[0] != Current) { st[0] = Current; st[1] = 0; cb.Items.Refresh(); }
                if (st[1] == 0 && FixBox(cb)) st[1] = 1;
                return;
            }
            if (cb.ItemTemplate != null || cb.ItemTemplateSelector != null || !string.IsNullOrEmpty(cb.DisplayMemberPath)) return;
            bool any = false; foreach (var it in cb.Items) { if (!(it is string)) return; any = true; }
            if (!any) return;
            if (_cbTpl == null)
            {
                var f = new FrameworkElementFactory(typeof(TextBlock));
                f.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding(".") { Converter = new TrConv() });
                _cbTpl = new DataTemplate { VisualTree = f }; _cbTpl.Seal();
            }
            var st2 = new int[] { Current, 0 }; _cbLang.Add(cb, st2);
            cb.ItemTemplate = _cbTpl; cb.Items.Refresh();
            if (FixBox(cb)) st2[1] = 1;
        }

        // la case fermée garde le texte choisi avant : on lui donne le modèle traduit (refait à chaque changement de langue)
        static bool FixBox(ComboBox cb)
        {
            if (cb.SelectionBoxItem == null) return false;
            cb.ApplyTemplate();
            var cp = FindBox(cb, cb.SelectionBoxItem);
            if (cp == null) return false;
            cp.ContentTemplate = null; cp.ContentTemplate = _cbTpl;
            return true;
        }
        static ContentPresenter FindBox(DependencyObject o, object content)
        {
            int n = System.Windows.Media.VisualTreeHelper.GetChildrenCount(o);
            for (int i = 0; i < n; i++)
            {
                var c = System.Windows.Media.VisualTreeHelper.GetChild(o, i);
                var cp = c as ContentPresenter;
                if (cp != null && Equals(cp.Content, content)) return cp;
                var r = FindBox(c, content); if (r != null) return r;
            }
            return null;
        }

        public static void Apply(DependencyObject o)
        {
            var cbx = o as ComboBox; if (cbx != null) { try { Combo(cbx); } catch { } return; }
            if (o == null || o is TextBox || o is PasswordBox) return;
            var tb = o as TextBlock;
            if (tb != null) { Inlines(tb.Inlines); Tip(tb); return; }
            var w = o as Window; if (w != null) Set(w, w.Title, true, v => w.Title = v);
            var cc = o as ContentControl;
            if (cc != null && !(o is ComboBoxItem) && cc.Content is string) Set(cc, (string)cc.Content, true, v => cc.Content = v);
            var hc = o as HeaderedContentControl; if (hc != null && hc.Header is string) Set(HeaderKey(hc), (string)hc.Header, true, v => hc.Header = v);
            var hi = o as HeaderedItemsControl; if (hi != null && hi.Header is string) Set(HeaderKey(hi), (string)hi.Header, true, v => hi.Header = v);
            var fe = o as FrameworkElement; if (fe != null) Tip(fe);
            foreach (var c in LogicalTreeHelper.GetChildren(o)) { var d = c as DependencyObject; if (d != null) Apply(d); }
        }

        static readonly ConditionalWeakTable<object, object> _hdrKeys = new ConditionalWeakTable<object, object>();
        static object HeaderKey(object ctl) { return _hdrKeys.GetValue(ctl, k => new object()); }

        static void Tip(FrameworkElement fe)
        {
            var s = fe.ToolTip as string;
            if (s != null) Set(fe.ToolTip, s, false, v => fe.ToolTip = v);
        }

        // français | english | español | 中文   (~ en tête : morceau de phrase remplacé dans les textes calculés)
        const string Data = @"
Ouvrir…|Open…|Abrir…|打开…
Iso|Iso|Iso|等轴
Face|Front|Frente|正面
Dessus|Top|Arriba|顶部
Côté|Side|Lado|侧面
Arrière|Back|Atrás|背面
Recentrer|Recenter|Recentrar|居中
Plateau|Bed|Cama|打印平台
Ouvrir dans le slicer ▾|Open in slicer ▾|Abrir en el laminador ▾|在切片软件中打开 ▾
Dossier|Folder|Carpeta|文件夹
Couper / taille…|Cut / size…|Cortar / tamaño…|切割 / 尺寸…
Enregistrer en couleurs…|Save in colour…|Guardar en color…|彩色保存…
Envoyer au slicer ▾|Send to slicer ▾|Enviar al laminador ▾|发送到切片软件 ▾
Enregistrer…|Save…|Guardar…|保存…
Enregistrer|Save|Guardar|保存
Annuler|Cancel|Cancelar|取消
Fermer|Close|Cerrar|关闭
OK|OK|OK|确定
Ajouter|Add|Añadir|添加
Ajouter :|Add:|Añadir:|添加：
Supprimer|Delete|Eliminar|删除
Parcourir…|Browse…|Examinar…|浏览…
Chercher…|Search…|Buscar…|搜索…
Recherche…|Searching…|Buscando…|搜索中…
Chargement…|Loading…|Cargando…|加载中…
Nom|Name|Nombre|名称
Type|Type|Tipo|类型
Taille|Size|Tamaño|尺寸
Taille :|Size:|Tamaño:|尺寸：
Image|Image|Imagen|图像
Image :|Image:|Imagen:|图像：
Objets|Objects|Objetos|对象
Couleurs|Colours|Colores|颜色
Rendu|Render|Renderizado|渲染
Origine|Original|Original|原始
Pinceau|Brush|Pincel|画笔
Gras|Bold|Negrita|粗体
Italique|Italic|Cursiva|斜体
mm|mm|mm|毫米
kg|kg|kg|千克
Je ne sais pas|I don't know|No lo sé|我不知道
C'est quoi ?|What is it?|¿Qué es?|这是什么？
Machine :|Machine:|Máquina:|机器：
Tes bobines :|Your spools:|Tus bobinas:|你的耗材：
Dimensions en :|Dimensions in:|Dimensiones en:|尺寸单位：
Tailles en :|Sizes in:|Tamaños en:|尺寸单位：
↶ Annuler|↶ Undo|↶ Deshacer|↶ 撤销
↶ Annuler (Ctrl+Z)|↶ Undo (Ctrl+Z)|↶ Deshacer (Ctrl+Z)|↶ 撤销 (Ctrl+Z)
↷ Rétablir|↷ Redo|↷ Rehacer|↷ 重做
↷ Rétablir (Ctrl+Y)|↷ Redo (Ctrl+Y)|↷ Rehacer (Ctrl+Y)|↷ 重做 (Ctrl+Y)
★ Option Mr Duss commerciale|★ Mr Duss commercial option|★ Opción comercial Mr Duss|★ Mr Duss 商业选项
★ Option spéciale Mr Duss|★ Mr Duss special option|★ Opción especial Mr Duss|★ Mr Duss 特别选项
✥ Dimensions et coût de l'impression|✥ Print size and cost|✥ Dimensiones y coste de impresión|✥ 打印尺寸和成本
Coût de l'impression|Print cost|Coste de impresión|打印成本
Remplir ▾|Fill in ▾|Rellenar ▾|填写 ▾
Masquer ▴|Hide ▴|Ocultar ▴|隐藏 ▴
📝 Notes|📝 Notes|📝 Notas|📝 笔记
Notes|Notes|Notas|笔记
+ Nouvelle note|+ New note|+ Nueva nota|+ 新笔记
Ouvrir le dossier des notes|Open the notes folder|Abrir la carpeta de notas|打开笔记文件夹
Prix de la bobine|Spool price|Precio de la bobina|耗材价格
Poids de la bobine|Spool weight|Peso de la bobina|耗材重量
Électricité|Electricity|Electricidad|电费
Ton temps (heures)|Your time (hours)|Tu tiempo (horas)|你的时间（小时）
Ton temps (minutes)|Your time (minutes)|Tu tiempo (minutos)|你的时间（分钟）
Ton temps (secondes)|Your time (seconds)|Tu tiempo (segundos)|你的时间（秒）
Ton temps en jours|Your time in days|Tu tiempo en días|你的时间（天）
Taux horaire|Hourly rate|Tarifa por hora|时薪
Prix divers fournitures HT|Supplies (excl. VAT)|Suministros (sin IVA)|耗材杂费（不含税）
Autres frais HT|Other costs (excl. VAT)|Otros gastos (sin IVA)|其他费用（不含税）
Prix de vente HT|Selling price (excl. VAT)|Precio de venta (sin IVA)|售价（不含税）
TVA|VAT|IVA|增值税
Taxe / cotisations|Tax / contributions|Impuestos / cotizaciones|税费 / 社保
Rentabilité avec TVA (TVA à déclarer)|Profit with VAT (VAT to declare)|Rentabilidad con IVA (IVA a declarar)|含增值税收益（需申报增值税）
Rentabilité sans TVA (pas de TVA à déclarer, selon ton statut)|Profit without VAT (no VAT to declare, depending on your status)|Rentabilidad sin IVA (sin IVA a declarar, según tu estatus)|不含增值税收益（无需申报，视身份而定）
Prix TTC (client)|Price incl. VAT (customer)|Precio con IVA (cliente)|含税价（客户）
Matière + électricité|Material + electricity|Material + electricidad|材料 + 电费
Fournitures + autres|Supplies + other|Suministros + otros|耗材 + 其他
Rentabilité (ce que tu gagnes)|Profit (what you earn)|Rentabilidad (lo que ganas)|收益（你赚的钱）
dont ton temps|of which your time|de ello tu tiempo|其中你的时间
Stock de bobines|Spool stock|Stock de bobinas|耗材库存
Stock de bobines  ›|Spool stock  ›|Stock de bobinas  ›|耗材库存  ›
Mon stock (toutes marques)|My stock (all brands)|Mi stock (todas las marcas)|我的库存（所有品牌）
+ Ajouter une bobine|+ Add a spool|+ Añadir una bobina|+ 添加耗材
((•)) Lire une étiquette RFID|((•)) Read an RFID tag|((•)) Leer una etiqueta RFID|((•)) 读取 RFID 标签
Importer (fichier du téléphone)|Import (phone file)|Importar (archivo del teléfono)|导入（手机文件）
Coller le texte d'une étiquette|Paste a tag's text|Pegar el texto de una etiqueta|粘贴标签文本
Exporter (CSV)|Export (CSV)|Exportar (CSV)|导出（CSV）
Mettre en bobine ▾|Load as spool ▾|Cargar como bobina ▾|装入耗材位 ▾
Écrire RFID|Write RFID|Escribir RFID|写入 RFID
Aucune bobine en stock pour l'instant.|No spool in stock yet.|Aún no hay bobinas en stock.|库存中暂无耗材。
Aucune imprimante choisie.|No printer selected.|Ninguna impresora elegida.|未选择打印机。
Mr Duss — Stock de bobines (RFID)|Mr Duss — Spool stock (RFID)|Mr Duss — Stock de bobinas (RFID)|Mr Duss — 耗材库存 (RFID)
Autres machines  ›|Other machines  ›|Otras máquinas  ›|其他机器  ›
Autres machines : export de Mr Duss|Other machines: Mr Duss export|Otras máquinas: exportación de Mr Duss|其他机器：Mr Duss 导出
Mr Duss — Autres machines (laser, impression couleur)|Mr Duss — Other machines (laser, colour printing)|Mr Duss — Otras máquinas (láser, impresión en color)|Mr Duss — 其他机器（激光、彩色打印）
+ Enregistrer une machine|+ Save a machine|+ Guardar una máquina|+ 保存机器
Zone de travail|Work area|Área de trabajo|工作区域
Zone impression couleur|Colour print area|Área de impresión en color|彩色打印区域
Logiciel de la machine|Machine software|Software de la máquina|机器软件
Trouver xTool Studio|Find xTool Studio|Buscar xTool Studio|查找 xTool Studio
▶ Lancer le logiciel de la machine|▶ Launch the machine software|▶ Abrir el software de la máquina|▶ 启动机器软件
~ lancé pour | launched for | abierto para | 已启动，用于 
Exporter vers cette machine|Export to this machine|Exportar a esta máquina|导出到此机器
Vue 3D actuelle|Current 3D view|Vista 3D actual|当前 3D 视图
Choisir une image…|Choose an image…|Elegir una imagen…|选择图像…
Exporter en SVG (taille exacte)|Export as SVG (exact size)|Exportar en SVG (tamaño exacto)|导出 SVG（精确尺寸）
Exporter en PNG 300 ppp|Export as 300 dpi PNG|Exportar en PNG 300 ppp|导出 300 dpi PNG
Exporter et ouvrir dans le logiciel ›|Export and open in the software ›|Exportar y abrir en el software ›|导出并在软件中打开 ›
Ajouter le contour de découpe (rouge)|Add the cut outline (red)|Añadir el contorno de corte (rojo)|添加切割轮廓（红色）
Ajouter les traits du dessin (gravure laser)|Add the drawing lines (laser engraving)|Añadir los trazos del dibujo (grabado láser)|添加图案线条（激光雕刻）
Affichage des couleurs|Colour display|Visualización de colores|颜色显示
Rendu estimé avec mes bobines|Estimated render with my spools|Render estimado con mis bobinas|用我的耗材估算的效果
Vraies couleurs voulues|True wanted colours|Colores reales deseados|期望的真实颜色
Proposer|Suggest|Proponer|推荐
Proposer des couleurs|Suggest colours|Proponer colores|推荐颜色
Synchroniser|Sync|Sincronizar|同步
Synchro des bobines…|Syncing spools…|Sincronizando bobinas…|正在同步耗材…
Synchro des bobines en place…|Syncing loaded spools…|Sincronizando bobinas cargadas…|正在同步已装耗材…
Mettre ces bobines en place|Load these spools|Cargar estas bobinas|装上这些耗材
Revenir aux bobines d'avant|Back to previous spools|Volver a las bobinas anteriores|恢复之前的耗材
Couleurs d'origine|Original colours|Colores originales|原始颜色
Couleurs proches|Close colours|Colores cercanos|相近颜色
Couleur unique|Single colour|Color único|单一颜色
Couleurs max :|Max colours:|Colores máx.:|最多颜色：
Couleurs avant le slicer|Colours before the slicer|Colores antes del laminador|切片前的颜色
Couleur définie logiquement|Logically defined colour|Color definido lógicamente|按逻辑定义的颜色
Autre couleur…|Other colour…|Otro color…|其他颜色…
Autre teinte…|Other tint…|Otro tono…|其他色调…
Teinte au choix|Custom tint|Tono a elegir|自选色调
Gamme Full Spectrum|Full Spectrum range|Gama Full Spectrum|Full Spectrum 色域
Gamme Full Spectrum…|Full Spectrum range…|Gama Full Spectrum…|Full Spectrum 色域…
Dégradés Full Spectrum|Full Spectrum gradients|Degradados Full Spectrum|Full Spectrum 渐变
Copier la gamme (texte)|Copy the range (text)|Copiar la gama (texto)|复制色域（文本）
Gamme copiée dans le presse-papiers.|Range copied to the clipboard.|Gama copiada al portapapeles.|色域已复制到剪贴板。
Palette dans Snapmaker Orca|Palette in Snapmaker Orca|Paleta en Snapmaker Orca|Snapmaker Orca 中的调色板
Palette de la proposition affichée|Palette of the shown suggestion|Paleta de la propuesta mostrada|当前推荐的调色板
Nuancier seul (pastilles)|Swatches only|Solo muestrario|仅色卡
Envoyer à plusieurs imprimantes|Send to several printers|Enviar a varias impresoras|发送到多台打印机
Envoyer à plusieurs imprimantes…|Send to several printers…|Enviar a varias impresoras…|发送到多台打印机…
Préparer et ouvrir|Prepare and open|Preparar y abrir|准备并打开
Prix…|Prices…|Precios…|价格…
Prix pour le coût des impressions|Prices for print cost|Precios para el coste de impresión|打印成本价格
Retoucher…|Retouch…|Retocar…|修图…
Peinture 3D couleur|3D colour painting|Pintura 3D en color|3D 彩色绘画
Peindre au pinceau|Paint with the brush|Pintar con pincel|用画笔绘制
Lithophanie|Lithophane|Litofanía|浮雕灯画
Logo sur l'objet|Logo on the object|Logo en el objeto|物体上的标志
Texte sur l'objet|Text on the object|Texto en el objeto|物体上的文字
Choisis ton logo|Choose your logo|Elige tu logo|选择你的标志
Taille du logo :|Logo size:|Tamaño del logo:|标志尺寸：
Logo prêt|Logo ready|Logo listo|标志已就绪
En couleurs, comme le logo|In colour, like the logo|En color, como el logo|彩色，与标志一致
D'une seule couleur (choisis-la ci-dessous)|Single colour (choose it below)|De un solo color (elígelo abajo)|单色（在下方选择）
Calquer une photo ▾|Trace a photo ▾|Calcar una foto ▾|描摹照片 ▾
Fermer le calque|Close the tracing|Cerrar el calco|关闭描摹
Appliquer la photo|Apply the photo|Aplicar la foto|应用照片
Choisir une photo…|Choose a photo…|Elegir una foto…|选择照片…
Choisir une image (photo, capture d'écran)…|Choose an image (photo, screenshot)…|Elegir una imagen (foto, captura)…|选择图像（照片、截图）…
Coller l'image copiée|Paste the copied image|Pegar la imagen copiada|粘贴已复制的图像
Coller l'image copiée (Ctrl+V)|Paste the copied image (Ctrl+V)|Pegar la imagen copiada (Ctrl+V)|粘贴已复制的图像 (Ctrl+V)
Image de référence ▾|Reference image ▾|Imagen de referencia ▾|参考图像 ▾
Garder cette image pour ce modèle|Keep this image for this model|Guardar esta imagen para este modelo|为此模型保留此图像
Ne plus garder cette image (corbeille)|Stop keeping this image (bin)|Dejar de guardar esta imagen (papelera)|不再保留此图像（回收站）
Ouvrir le dossier des images gardées|Open the kept images folder|Abrir la carpeta de imágenes guardadas|打开已保留图像文件夹
Retirer l'image|Remove the image|Quitar la imagen|移除图像
Recadrer|Crop|Recortar|裁剪
Image entière|Whole image|Imagen entera|整张图像
Enregistrer l'image sous…|Save the image as…|Guardar la imagen como…|图像另存为…
Ouvrir une autre image (JPEG, PNG, RAW…)…|Open another image (JPEG, PNG, RAW…)…|Abrir otra imagen (JPEG, PNG, RAW…)…|打开其他图像（JPEG、PNG、RAW…）…
Remettre les réglages à zéro|Reset settings|Restablecer ajustes|重置设置
Tout remettre à zéro|Reset everything|Restablecer todo|全部重置
✎ Détourer à main levée|✎ Freehand cut-out|✎ Recortar a mano alzada|✎ 手绘抠图
Garder la partie détourée|Keep the cut-out part|Conservar la parte recortada|保留抠出的部分
Créer la plaque et l'ouvrir|Create the plate and open it|Crear la placa y abrirla|创建并打开画板
Aperçu du rendu final (vu de loin)|Final render preview (seen from afar)|Vista previa final (vista de lejos)|最终效果预览（远看）
Voir la photo d'origine (pour comparer)|See the original photo (to compare)|Ver la foto original (para comparar)|查看原始照片（对比）
Traits en relief (en haut de la plaque)|Raised lines (on top of the plate)|Trazos en relieve (arriba de la placa)|凸起线条（画板顶部）
Un morceau par plaque (4 morceaux = 4 plaques)|One piece per plate (4 pieces = 4 plates)|Una pieza por placa (4 piezas = 4 placas)|每个画板一块（4 块 = 4 个画板）
Nombre de traits (1 = seulement le contour)|Number of lines (1 = outline only)|Número de trazos (1 = solo el contorno)|线条数量（1 = 仅轮廓）
Dessin :|Drawing:|Dibujo:|线条：
Couper et ouvrir|Cut and open|Cortar y abrir|切割并打开
Rien à couper.|Nothing to cut.|Nada que cortar.|无需切割。
Diamètre du tenon : |Peg diameter: |Diámetro de la espiga: |销钉直径：
Affiner les triangles (image plus nette)|Refine triangles (sharper image)|Refinar triángulos (imagen más nítida)|细分三角形（图像更清晰）
Caler sur les reliefs|Snap to the relief|Ajustar al relieve|贴合浮雕
Art libre|Free art|Arte libre|自由创作
Je regarde aussi ce qui manque à ta gamme…|I'm also checking what your range is missing…|También miro qué le falta a tu gama…|我也在看你的色域缺少什么…
Patiente : un calcul de couleurs est en cours.|Please wait: colours are being computed.|Espera: se están calculando los colores.|请稍候：正在计算颜色。
Préparation du modèle…|Preparing the model…|Preparando el modelo…|正在准备模型…
Préparation du modèle pour la peinture…|Preparing the model for painting…|Preparando el modelo para pintar…|正在为绘画准备模型…
Découpage du modèle en zones…|Splitting the model into zones…|Dividiendo el modelo en zonas…|正在将模型分区…
Export en cours…|Exporting…|Exportando…|正在导出…
Il faut garder au moins une bobine en service.|At least one spool must stay in use.|Hay que mantener al menos una bobina en uso.|至少要保留一个耗材在用。
Aucune bobine utilisable sur cette machine.|No usable spool on this machine.|Ninguna bobina utilizable en esta máquina.|此机器上没有可用的耗材。
hors service|out of service|fuera de servicio|停用
g restants|g left|g restantes|克剩余
Machines et bobines – Mr Duss|Machines and spools – Mr Duss|Máquinas y bobinas – Mr Duss|机器和耗材 – Mr Duss
Clé API Claude – Mr Duss|Claude API key – Mr Duss|Clave API de Claude – Mr Duss|Claude API 密钥 – Mr Duss
Supprimer la clé enregistrée|Delete the saved key|Eliminar la clave guardada|删除已保存的密钥
Vérifier et enregistrer|Check and save|Verificar y guardar|检查并保存
Reconnaissance de l'objet par Claude (IA)|Object recognition by Claude (AI)|Reconocimiento del objeto por Claude (IA)|Claude（AI）识别物体
Mr Duss — c'est quoi ?|Mr Duss — what is it?|Mr Duss — ¿qué es?|Mr Duss — 这是什么？
Mr Duss — notes|Mr Duss — notes|Mr Duss — notas|Mr Duss — 笔记
Mr Duss — logo sur l'objet|Mr Duss — logo on the object|Mr Duss — logo en el objeto|Mr Duss — 物体上的标志
Mr Duss — texte sur l'objet|Mr Duss — text on the object|Mr Duss — texto en el objeto|Mr Duss — 物体上的文字
Mr Duss — couleurs les plus ressemblantes|Mr Duss — closest colours|Mr Duss — colores más parecidos|Mr Duss — 最相近的颜色
Mr Duss — couleur définie logiquement|Mr Duss — logically defined colour|Mr Duss — color definido lógicamente|Mr Duss — 按逻辑定义的颜色
Synchronisation|Sync|Sincronización|同步
des bobines et choix|of spools and choice|de bobinas y elección|耗材与选择
Durée et coût estimés du plateau|Estimated plate time and cost|Duración y coste estimados de la placa|画板预计时间和成本
~Prix de revient (chargé) HT : |Production cost (loaded, excl. VAT): |Coste de producción (cargado, sin IVA): |成本（全部，不含税）：
~(estimation rapide d'après le volume ; « Envoyer au slicer » donne le vrai temps, changements de couleur compris)|(quick estimate from the volume; ""Send to slicer"" gives the real time, colour changes included)|(estimación rápida según el volumen; «Enviar al laminador» da el tiempo real, cambios de color incluidos)|（按体积快速估算；“发送到切片软件”可得到真实时间，含换色）
~(calculé par le slicer de cette machine)|(computed by this machine's slicer)|(calculado por el laminador de esta máquina)|（由此机器的切片软件计算）
~ m de filament (| m of filament (| m de filamento (| 米耗材（
~ changements de filament| filament changes| cambios de filamento| 次换料
~ · électricité | · electricity | · electricidad | · 电费
~ · ton temps | · your time | · tu tiempo | · 你的时间
~ jour de 7 h) | day of 7 h) | día de 7 h) | 个 7 小时工作日）
~ · fournitures | · supplies | · suministros | · 耗材
~ · autres | · other | · otros | · 其他
~Matière |Material |Material |材料
~ €/kg : bon prix| €/kg: good price| €/kg: buen precio| 欧元/千克：价格合适
~ €/kg : cher, cherche des lots ou des promos (≈ 15 à 20 €/kg)| €/kg: expensive, look for bundles or deals (≈ 15 to 20 €/kg)| €/kg: caro, busca lotes o promociones (≈ 15 a 20 €/kg)| 欧元/千克：偏贵，找套装或促销（约 15–20 欧元/千克）
~ €/kWh : au tarif réglementé ou moins| €/kWh: at the regulated rate or less| €/kWh: tarifa regulada o menos| 欧元/千瓦时：等于或低于管制电价
~ €/kWh : plus cher que le tarif réglementé (0,2001 €/kWh, option Base) ; imprime en heures creuses si tu as cette option| €/kWh: more than the regulated rate (0.2001 €/kWh, Base option); print at off-peak hours if you have that option| €/kWh: más caro que la tarifa regulada (0,2001 €/kWh, opción Base); imprime en horas valle si tienes esa opción| 欧元/千瓦时：高于管制电价（0.2001 欧元/千瓦时，基础选项）；如有峰谷电价请在低谷时段打印
~✓ Bobine |✓ Spool |✓ Bobina |✓ 耗材
~✗ Bobine |✗ Spool |✗ Bobina |✗ 耗材
~✓ Électricité |✓ Electricity |✓ Electricidad |✓ 电费
~✗ Électricité |✗ Electricity |✗ Electricidad |✗ 电费
~✗ Ton temps n'est pas payé : mets ton taux horaire dans « Remplir ▾ »|✗ Your time is not paid: set your hourly rate in ""Fill in ▾""|✗ Tu tiempo no se paga: pon tu tarifa por hora en «Rellenar ▾»|✗ 你的时间没有计费：在“填写 ▾”中设置时薪
~✓ Taux horaire |✓ Hourly rate |✓ Tarifa por hora |✓ 时薪
~✗ Taux horaire |✗ Hourly rate |✗ Tarifa por hora |✗ 时薪
~/h : bas, un artisan compte souvent 20 à 40 €/h|/h: low, a craftsperson often charges 20 to 40 €/h|/h: baja, un artesano suele cobrar 20 a 40 €/h|/小时：偏低，手工艺人通常按每小时 20–40 欧元计
~✓ Rentable : marge |✓ Profitable: margin |✓ Rentable: margen |✓ 盈利：利润
~✗ Marge faible : |✗ Low margin: |✗ Margen bajo: |✗ 利润低：
~✗ Vendu à perte : prix de vente HT |✗ Sold at a loss: selling price excl. VAT |✗ Vendido con pérdida: precio de venta sin IVA |✗ 亏本出售：不含税售价
~ % du prix de revient| % of production cost| % del coste de producción| % 的成本
~, taux de marque |, markup rate |, tasa de margen |，毛利率
~. Prix conseillé : au moins |. Suggested price: at least |. Precio aconsejado: al menos |。建议价格：至少
~. Prix conseillé : |. Suggested price: |. Precio aconsejado: |。建议价格：
~ HT ou plus| excl. VAT or more| sin IVA o más| 不含税或更高
~ gagnés par heure (moins que ton taux horaire)| earned per hour (less than your hourly rate)| ganados por hora (menos que tu tarifa por hora)| 每小时收入（低于你的时薪）
~ gagnés par heure (impression + ton temps)| earned per hour (printing + your time)| ganados por hora (impresión + tu tiempo)| 每小时收入（打印 + 你的时间）
~✓ Ce que tu gagnes réellement : |✓ What you really earn: |✓ Lo que ganas realmente: |✓ 你实际赚到：
~✗ Ce que tu gagnes réellement : |✗ What you really earn: |✗ Lo que ganas realmente: |✗ 你实际赚到：
~ pour ton temps, | for your time, | por tu tiempo, | 为你的时间，
~ en plus)| extra)| de más)| 额外）
~ (dont | (of which | (de ello | （其中
~ par heure de ton temps| per hour of your time| por hora de tu tiempo| 每小时你的时间
~Détail TVA, cotisations et rentabilité dans le tableau ci-dessous.|VAT, contributions and profit details in the table below.|Detalle de IVA, cotizaciones y rentabilidad en la tabla de abajo.|增值税、社保和收益详情见下表。
~ℹ Information : clique sur « Remplir ▾ » et remplis tous les coûts (bobine, électricité, ton temps, prix de vente HT…) pour avoir ta rentabilité.|ℹ Info: click ""Fill in ▾"" and fill in all costs (spool, electricity, your time, selling price excl. VAT…) to see your profit.|ℹ Información: pulsa «Rellenar ▾» y rellena todos los costes (bobina, electricidad, tu tiempo, precio de venta sin IVA…) para ver tu rentabilidad.|ℹ 提示：点击“填写 ▾”，填写所有成本（耗材、电费、你的时间、不含税售价…）即可看到收益。
~Aucune machine choisie|No machine selected|Ninguna máquina elegida|未选择机器
~Autres machines : |Other machines: |Otras máquinas: |其他机器：
~ matière et électricité| material and electricity| material y electricidad| 材料和电费
~Avec TVA|With VAT|Con IVA|含增值税
~Sans TVA|Without VAT|Sin IVA|不含增值税
~ à reverser| to pay back| a ingresar| 需缴纳
~Cotisations |Contributions |Cotizaciones |社保
~ % du HT| % of excl. VAT| % del precio sin IVA| % 的不含税价
~ HT| excl. VAT| sin IVA| 不含税
~ TTC| incl. VAT| con IVA| 含税
~Prix TTC : |Price incl. VAT: |Precio con IVA: |含税价：
~ (dont TVA | (of which VAT | (de ello IVA | （其中增值税
~ (sans TVA)| (no VAT)| (sin IVA)| （不含增值税）
~entre un prix de vente HT|enter a selling price excl. VAT|introduce un precio de venta sin IVA|请输入不含税售价
~TVA|VAT|IVA|增值税
~ bobine en stock| spool in stock| bobina en stock| 个耗材在库
~ bobines en stock| spools in stock| bobinas en stock| 个耗材在库
~ kg restants| kg left| kg restantes| 千克剩余
~ presque finie(s)| almost empty| casi vacía(s)| 个快用完
~Stock vide : clique pour ajouter tes bobines ou lire leurs étiquettes.|Empty stock: click to add your spools or read their tags.|Stock vacío: pulsa para añadir tus bobinas o leer sus etiquetas.|库存为空：点击添加耗材或读取标签。
~Édition Mr Duss : export vers laser et impression couleur (xTool M2, xTool O1 Omni…), enregistre tes machines.|Mr Duss edition: export to laser and colour printing (xTool M2, xTool O1 Omni…), save your machines.|Edición Mr Duss: exportar a láser e impresión en color (xTool M2, xTool O1 Omni…), guarda tus máquinas.|Mr Duss 版：导出到激光和彩色打印（xTool M2、xTool O1 Omni…），保存你的机器。
~Durée d'impression : |Print time: |Duración de impresión: |打印时间：
~Changements de tête / filament : |Head / filament changes: |Cambios de cabezal / filamento: |换头 / 换料：
~connus après « Envoyer au slicer »|known after ""Send to slicer""|conocidos tras «Enviar al laminador»|“发送到切片软件”后可知
~Filament : |Filament: |Filamento: |耗材：
~ couleur de filament :| filament colour:| color de filamento:| 种耗材颜色：
~ couleurs de filament :| filament colours:| colores de filamento:| 种耗材颜色：
~ : il faut ≈ |: needs ≈ |: necesita ≈ |：需要约
~Indique ce qui reste sur la bobine (en g) pour savoir s'il faudra en changer.|Enter what is left on the spool (in g) to know if it must be changed.|Indica lo que queda en la bobina (en g) para saber si habrá que cambiarla.|输入耗材剩余量（克），以判断是否需要更换。
~ (estimation)| (estimate)| (estimación)| （估算）
Mr Duss — dégradés Full Spectrum|Mr Duss — Full Spectrum gradients|Mr Duss — degradados Full Spectrum|Mr Duss — Full Spectrum 渐变
Bobines à mélanger dans les dégradés (coche celles que tu veux) :|Spools to blend in the gradients (tick the ones you want):|Bobinas que mezclar en los degradados (marca las que quieras):|渐变中要混合的耗材（勾选你想要的）：
Nombre de bobines dans chaque dégradé :|Number of spools in each gradient:|Número de bobinas en cada degradado:|每个渐变使用的耗材数量：
toutes les bobines cochées ensemble|all ticked spools together|todas las bobinas marcadas juntas|所有勾选的耗材一起
Avec une seule bobine, pas de dégradé : c'est une couleur unie (bouton « Couleur unique »). Chaque palier du dégradé est un mélange Full Spectrum (100 %, 85/15, 70/30…) ; « Couleurs max » règle le nombre de paliers.|With a single spool there is no gradient: it is a plain colour (“Single colour” button). Each step of the gradient is a Full Spectrum mix (100 %, 85/15, 70/30…); “Max colours” sets the number of steps.|Con una sola bobina no hay degradado: es un color liso (botón «Color único»). Cada escalón del degradado es una mezcla Full Spectrum (100 %, 85/15, 70/30…); «Colores máx.» ajusta el número de escalones.|只有一卷耗材时无法渐变：那是纯色（“单一颜色”按钮）。渐变的每一级都是 Full Spectrum 混色（100 %、85/15、70/30…）；“最多颜色”设置级数。
Coche au moins deux bobines pour faire un dégradé.|Tick at least two spools to make a gradient.|Marca al menos dos bobinas para hacer un degradado.|请至少勾选两卷耗材来生成渐变。
Coche au moins un nombre de bobines par dégradé.|Tick at least one number of spools per gradient.|Marca al menos un número de bobinas por degradado.|请至少勾选一个每个渐变的耗材数量。
Dégradés Full Spectrum : choisis une machine et coche « Mélanges Full Spectrum ».|Full Spectrum gradients: choose a machine and tick “Full Spectrum mixes”.|Degradados Full Spectrum: elige una máquina y marca «Mezclas Full Spectrum».|Full Spectrum 渐变：请选择一台机器并勾选“Full Spectrum 混色”。
Propose des dégradés entre les bobines que tu choisis : 2, 3, 4 bobines ou plus (100 %, 85/15, 70/30… 100 %).|Suggests gradients between the spools you choose: 2, 3, 4 spools or more (100 %, 85/15, 70/30… 100 %).|Propone degradados entre las bobinas que elijas: 2, 3, 4 bobinas o más (100 %, 85/15, 70/30… 100 %).|在你选择的耗材之间生成渐变：2、3、4 卷或更多（100 %、85/15、70/30… 100 %）。
~ (hors service)| (out of service)| (fuera de servicio)|（停用）
Fabriquer un monde en couleur|Making a world in colour|Fabricar un mundo en color|打造多彩世界
Peindre l'objet 3D au pinceau, avec les couleurs Full Spectrum|Paint the 3D object with the brush, in Full Spectrum colours|Pintar el objeto 3D con el pincel, con los colores Full Spectrum|用画笔绘制 3D 物体，使用 Full Spectrum 颜色
Faire une plaque peinte à partir d'une photo…|Make a painted plate from a photo…|Hacer una placa pintada a partir de una foto…|用照片制作彩色板…
ℹ Pas encore de proposition de couleurs affichée : tout est compté sur la bobine 1. Clique sur « Couleurs d'origine » ou choisis une proposition pour voir la part de chaque bobine.|ℹ No colour suggestion shown yet: everything is counted on spool 1. Click “Original colours” or choose a suggestion to see each spool's share.|ℹ Todavía no se muestra ninguna propuesta de colores: todo se cuenta en la bobina 1. Haz clic en «Colores originales» o elige una propuesta para ver la parte de cada bobina.|ℹ 尚未显示配色方案：全部计入耗材 1。点击“原始颜色”或选择一个方案，即可查看每个耗材的用量。
~ » (|” (|» (|”（
1 (sans coupe)|1 (no cut)|1 (sin corte)|1（不切割）
1 : un seul trait, le contour du sujet (la découpe). Vers la droite : de plus en plus de traits (yeux, bouche, plis…).|1: a single line, the subject's outline (the cut). To the right: more and more lines (eyes, mouth, folds…).|1: un solo trazo, el contorno del sujeto (el corte). Hacia la derecha: cada vez más trazos (ojos, boca, pliegues…).|1：只有一条线，即主体轮廓（切割线）。向右：线条越来越多（眼睛、嘴、褶皱…）。
Aplats|Flat colours|Colores planos|色块
Aucun|None|Ninguno|无
Aucun (plaque plate)|None (flat plate)|Ninguno (placa plana)|无（平板）
Aussi : clic droit sur l'image|Also: right-click on the image|También: clic derecho en la imagen|也可以：在图像上右键
Annuler la dernière coupe|Undo the last cut|Deshacer el último corte|撤销上一次切割
Basse — 0,8 mm|Low — 0.8 mm|Baja — 0,8 mm|低 — 0.8 mm
Blancs (bobine la plus claire)|Whites (lightest spool)|Blancos (bobina más clara)|白色（最浅的耗材）
Calquer sur le modèle|Trace onto the model|Calcar sobre el modelo|描摹到模型上
Changer la teinte|Change the hue|Cambiar el tono|更改色调
Clair en haut (peinture 3D couleur, lithophanie)|Light on top (3D colour painting, lithophane)|Claro arriba (pintura 3D en color, litofanía)|浅色在上（3D 彩色绘画、浮雕灯画）
Coché : l'aperçu montre la plaque comme on la verra. Décoché : chaque point de couleur, en gros.|Ticked: the preview shows the plate as it will look. Unticked: each colour dot, enlarged.|Marcado: la vista previa muestra la placa como se verá. Desmarcado: cada punto de color, ampliado.|勾选：预览显示画板的实际效果。不勾选：放大显示每个色点。
Contours|Outlines|Contornos|轮廓
Contours noirs sur l'image|Black outlines on the image|Contornos negros en la imagen|图像上的黑色轮廓
Contours seuls (dessin au trait)|Outlines only (line drawing)|Solo contornos (dibujo de líneas)|仅轮廓（线稿）
Contraste|Contrast|Contraste|对比度
Couches|Layers|Capas|层
Couleur|Colour|Color|颜色
Couleurs (N)|Colours (N)|Colores (N)|颜色 (N)
Couleurs de la photo (inchangées)|Photo colours (unchanged)|Colores de la foto (sin cambios)|照片颜色（不变）
Couleurs pour l'impression|Colours for printing|Colores para imprimir|打印用颜色
Découpe en morceaux (grande déco murale)|Cut into pieces (large wall decoration)|Cortar en piezas (gran decoración de pared)|切成若干块（大型墙面装饰）
Dessine tes coupes sur l'image : glisse avec le bouton gauche, la coupe suit ton trait (Maj : trait droit). Clic droit : enlève la dernière.|Draw your cuts on the image: drag with the left button, the cut follows your line (Shift: straight line). Right-click: removes the last one.|Dibuja tus cortes en la imagen: arrastra con el botón izquierdo, el corte sigue tu trazo (Mayús: línea recta). Clic derecho: quita el último.|在图像上画切线：按住左键拖动，切线跟随你的笔迹（Shift：直线）。右键：删除最后一条。
Deux morceaux|Two pieces|Dos piezas|两块
Elle s'ouvre dans Mr Duss avec ses couleurs : « Ouvrir dans le slicer » l'envoie avec les mélanges et la hauteur de couche. Fichier rangé dans Documents › Mr Duss › Plaques.|It opens in Mr Duss with its colours: “Open in slicer” sends it with the mixes and the layer height. File stored in Documents › Mr Duss › Plaques.|Se abre en Mr Duss con sus colores: «Abrir en el laminador» la envía con las mezclas y la altura de capa. Archivo guardado en Documentos › Mr Duss › Plaques.|它会带着颜色在 Mr Duss 中打开：“在切片软件中打开”会连同混色和层高一起发送。文件保存在 文档 › Mr Duss › Plaques。
Enregistre l'image retouchée en PNG.|Saves the edited image as PNG.|Guarda la imagen retocada en PNG.|将修改后的图像保存为 PNG。
Enregistrer l'image…|Save the image…|Guardar la imagen…|保存图像…
Entoure à la souris exactement ce que tu veux garder (un visage, un personnage…), puis « Garder la partie détourée » : le reste devient blanc.|Circle with the mouse exactly what you want to keep (a face, a character…), then “Keep the outlined part”: the rest turns white.|Rodea con el ratón exactamente lo que quieres conservar (una cara, un personaje…) y luego «Conservar la parte recortada»: el resto se vuelve blanco.|用鼠标圈出你想保留的部分（脸、人物…），然后点“保留抠出的部分”：其余部分变白。
Épaisseur du trait, de fin à épais (pas la hauteur) : ex. une ou deux couches imprimées pour un t-shirt.|Line thickness, from thin to thick (not the height): e.g. one or two printed layers for a T-shirt.|Grosor del trazo, de fino a grueso (no la altura): ej. una o dos capas impresas para una camiseta.|线条粗细，从细到粗（不是高度）：例如 T 恤用一到两层打印。
Épaisseur trait|Line thickness|Grosor del trazo|线条粗细
Foncé en haut|Dark on top|Oscuro arriba|深色在上
Glisse sur l'image pour choisir la partie à garder.|Drag on the image to choose the part to keep.|Arrastra sobre la imagen para elegir la parte a conservar.|在图像上拖动以选择要保留的部分。
Haute — 0,4 mm (buse 0,4)|High — 0.4 mm (0.4 nozzle)|Alta — 0,4 mm (boquilla 0,4)|高 — 0.4 mm（0.4 喷嘴）
Hauteur de couche|Layer height|Altura de capa|层高
JPEG, PNG, WebP, HEIC, TIFF et photos RAW d'appareil (CR2, CR3, NEF, ARW, DNG, ORF, RW2, RAF…)|JPEG, PNG, WebP, HEIC, TIFF and camera RAW photos (CR2, CR3, NEF, ARW, DNG, ORF, RW2, RAF…)|JPEG, PNG, WebP, HEIC, TIFF y fotos RAW de cámara (CR2, CR3, NEF, ARW, DNG, ORF, RW2, RAF…)|JPEG、PNG、WebP、HEIC、TIFF 和相机 RAW 照片（CR2、CR3、NEF、ARW、DNG、ORF、RW2、RAF…）
JPEG, PNG, WebP, HEIC, TIFF, RAW d'appareil photo|JPEG, PNG, WebP, HEIC, TIFF, camera RAW|JPEG, PNG, WebP, HEIC, TIFF, RAW de cámara|JPEG、PNG、WebP、HEIC、TIFF、相机 RAW
La hauteur de couche part dans le projet envoyé au slicer ; socle et relief tombent pile sur des couches.|The layer height goes into the project sent to the slicer; base and relief fall exactly on layers.|La altura de capa va en el proyecto enviado al laminador; base y relieve caen justo en capas.|层高会写入发送到切片软件的项目；底座和浮雕正好落在层上。
Le moins de morceaux possible qui tiennent chacun sur le plateau|As few pieces as possible, each fitting on the bed|El menor número de piezas posible, cada una cabe en la cama|尽可能少的块数，每块都能放在打印平台上
Les points de couleur se mélangent comme sur une photo imprimée : un visage ou un tableau reste reconnaissable. Décoché : grands aplats.|Colour dots blend like in a printed photo: a face or a painting stays recognisable. Unticked: large flat colours.|Los puntos de color se mezclan como en una foto impresa: una cara o un cuadro sigue siendo reconocible. Desmarcado: grandes colores planos.|色点像印刷照片一样混合：人脸或画作仍可辨认。不勾选：大色块。
Les points de couleur se mélangent comme sur une photo imprimée : un visage reste reconnaissable, sans grandes taches.|Colour dots blend like in a printed photo: a face stays recognisable, without big blotches.|Los puntos de color se mezclan como en una foto impresa: una cara sigue siendo reconocible, sin grandes manchas.|色点像印刷照片一样混合：人脸仍可辨认，没有大色斑。
Les traits montent en haut du relief : ils restent visibles même si tu recolores la plaque. Il faut un relief (section « Relief »).|Lines rise to the top of the relief: they stay visible even if you recolour the plate. A relief is needed (“Relief” section).|Los trazos suben a lo alto del relieve: siguen visibles aunque recolorees la placa. Hace falta un relieve (sección «Relieve»).|线条升到浮雕顶部：即使重新上色也仍然可见。需要浮雕（“浮雕”部分）。
Lisse les zones de couleur (effet « vectorisé ») : efface les petites taches, garde des formes nettes.|Smooths colour zones (“vectorised” effect): removes small specks, keeps clean shapes.|Suaviza las zonas de color (efecto «vectorizado»): borra las manchitas, mantiene formas nítidas.|平滑颜色区域（“矢量化”效果）：去除小斑点，保持清晰形状。
Lumière et couleurs|Light and colours|Luz y colores|光线与颜色
Luminosité|Brightness|Brillo|亮度
Mélange fin des couleurs (plus précis, proche de la photo)|Fine colour blending (more precise, close to the photo)|Mezcla fina de colores (más precisa, cercana a la foto)|精细混色（更精确，接近照片）
Mélange fin des couleurs (précis, proche de la photo)|Fine colour blending (precise, close to the photo)|Mezcla fina de colores (precisa, cercana a la foto)|精细混色（精确，接近照片）
Moyenne — 0,6 mm|Medium — 0.6 mm|Media — 0,6 mm|中 — 0.6 mm
Noir et blanc|Black and white|Blanco y negro|黑白
Noirs (bobine la plus foncée)|Blacks (darkest spool)|Negros (bobina más oscura)|黑色（最深的耗材）
Nombre de couleurs au choix|Number of colours of your choice|Número de colores a elegir|自选颜色数量
Nombre de couleurs gardées : avec ta gamme Full Spectrum, jusqu'à toutes ses teintes (les plus utiles pour cette image d'abord).|Number of colours kept: with your Full Spectrum range, up to all its tints (the most useful for this image first).|Número de colores conservados: con tu gama Full Spectrum, hasta todos sus tonos (primero los más útiles para esta imagen).|保留的颜色数：使用 Full Spectrum 色域时最多可用全部色调（优先用于此图像最有用的）。
Pas de contours|No outlines|Sin contornos|无轮廓
Pas de gamme : il faut une machine avec au moins 2 bobines.|No range: a machine with at least 2 spools is needed.|Sin gama: hace falta una máquina con al menos 2 bobinas.|没有色域：需要至少有 2 个耗材的机器。
Peinture 3D couleur : l'image en couches de couleurs, à regarder de face (gris ou noir et blanc possibles). Lithophanie : plaque fine posée devant une lumière, c'est l'épaisseur qui fait l'image. Plaquer : l'image se colle sur ton objet 3D et en épouse la forme.|3D colour painting: the image in colour layers, viewed from the front (grey or black and white possible). Lithophane: thin plate in front of a light, the thickness makes the image. Wrap: the image sticks onto your 3D object and follows its shape.|Pintura 3D en color: la imagen en capas de color, para ver de frente (gris o blanco y negro posibles). Litofanía: placa fina delante de una luz, el grosor crea la imagen. Aplicar: la imagen se pega a tu objeto 3D y sigue su forma.|3D 彩色绘画：图像分成彩色层，从正面观看（可灰度或黑白）。浮雕灯画：放在灯前的薄板，由厚度形成图像。贴图：图像贴在 3D 物体上并贴合其形状。
Plateau de l'imprimante (clique pour couper à sa taille) :|Printer bed (click to cut to its size):|Cama de la impresora (haz clic para cortar a su tamaño):|打印机平台（点击按其尺寸切割）：
Pose l'image retouchée par-dessus la vue 3D, puis « Appliquer la photo » colorie le modèle.|Puts the edited image over the 3D view, then “Apply the photo” colours the model.|Pone la imagen retocada sobre la vista 3D y luego «Aplicar la foto» colorea el modelo.|把修改后的图像叠在 3D 视图上，然后“应用照片”给模型上色。
Pour mon plateau|For my bed|Para mi cama|适合我的平台
Que veux-tu faire avec l'image ?|What do you want to do with the image?|¿Qué quieres hacer con la imagen?|你想用这张图像做什么？
Recadrage|Cropping|Recorte|裁剪
Recadrer, contraste, couleurs, contours… puis revenir ici|Crop, contrast, colours, outlines… then come back here|Recortar, contraste, colores, contornos… y volver aquí|裁剪、对比度、颜色、轮廓…然后回到这里
Relief|Relief|Relieve|浮雕
Remplace l'image de référence : envoyée à Claude à la prochaine proposition, et ses couleurs vont dans le pinceau.|Replaces the reference image: sent to Claude with the next suggestion, and its colours go to the brush.|Sustituye la imagen de referencia: se envía a Claude en la próxima propuesta y sus colores van al pincel.|替换参考图像：下次推荐时发送给 Claude，其颜色进入画笔。
Résolution|Resolution|Resolución|分辨率
Saturation %|Saturation %|Saturación %|饱和度 %
Sépia|Sepia|Sepia|棕褐色
Taille officielle (fiche du fabricant)|Official size (manufacturer's spec)|Tamaño oficial (ficha del fabricante)|官方尺寸（厂商参数）
Teinte au choix…|Hue of your choice…|Tono a elegir…|自选色调…
Traits|Lines|Trazos|线条
Traits du dessin|Drawing lines|Trazos del dibujo|线稿线条
Très basse — 1,0 mm|Very low — 1.0 mm|Muy baja — 1,0 mm|很低 — 1.0 mm
Une seule plaque|A single plate|Una sola placa|单块画板
Utiliser comme image de référence|Use as reference image|Usar como imagen de referencia|用作参考图像
~ couleurs de l'image| image colours| colores de la imagen| 种图像颜色
~ morceaux ; le plus grand : | pieces; the largest: | piezas; la más grande: | 块；最大的：
~ morceau(x) plus grand(s) que le plateau : ajoute des coupes ou « Pour mon plateau ».| piece(s) larger than the bed: add cuts or “For my bed”.| pieza(s) más grande(s) que la cama: añade cortes o «Para mi cama».| 块大于打印平台：请添加切线或选“适合我的平台”。
~Largeur : |Width: |Ancho: |宽：
~ × hauteur | × height | × alto | × 高
~Plateau : |Bed: |Cama: |平台：
~ px · | px · | px · | px ·
~Relief : jusqu'à |Relief: up to |Relieve: hasta |浮雕：最高
~ couches| layers| capas| 层
~Socle : |Base: |Base: |底座：
~Machine : « |Machine: “|Máquina: «|机器：“
~Test de l'imprimante « |Printer test “|Prueba de la impresora «|打印机测试“
~Mes bobines (|My spools (|Mis bobinas (|我的耗材（
~Ma gamme Full Spectrum (|My Full Spectrum range (|Mi gama Full Spectrum (|我的 Full Spectrum 色域（
~ teintes)| tints)| tonos)| 种色调）
~Plaque créée : |Plate created: |Placa creada: |已创建画板：
~Un fichier par morceau aussi, dans le dossier « |Also one file per piece, in the folder “|También un archivo por pieza, en la carpeta «|每块也各有一个文件，位于文件夹“
~PLA noir|black PLA|PLA negro|黑色 PLA
~PLA blanc|white PLA|PLA blanco|白色 PLA
~PLA marron|brown PLA|PLA marrón|棕色 PLA
~PLA rouge|red PLA|PLA rojo|红色 PLA
~PLA bleu|blue PLA|PLA azul|蓝色 PLA
~PLA jaune|yellow PLA|PLA amarillo|黄色 PLA
~PLA vert|green PLA|PLA verde|绿色 PLA
~PLA gris|grey PLA|PLA gris|灰色 PLA
~PLA orange|orange PLA|PLA naranja|橙色 PLA
~PLA rose|pink PLA|PLA rosa|粉色 PLA
~PLA violet|purple PLA|PLA violeta|紫色 PLA
~PLA or|gold PLA|PLA dorado|金色 PLA
Sans proposition choisie : Mr Duss prend les couleurs d'origine du fichier (3MF peint, plaque faite depuis une image) et les envoie.|Without a chosen suggestion: Mr Duss takes the file's original colours (painted 3MF, plate made from an image) and sends them.|Sin propuesta elegida: Mr Duss toma los colores originales del archivo (3MF pintado, placa hecha desde una imagen) y los envía.|未选择方案时：Mr Duss 使用文件的原始颜色（上色 3MF、由图像生成的画板）并发送。
Ce fichier n'a pas de couleurs (un STL par exemple) : choisis d'abord une proposition de couleurs dans la liste en dessous, puis clique sur « Envoyer au slicer avec toutes les couleurs Full Spectrum ».|This file has no colours (an STL for example): first choose a colour suggestion in the list below, then click “Send to the slicer with all Full Spectrum colours”.|Este archivo no tiene colores (un STL, por ejemplo): elige primero una propuesta de colores en la lista de abajo y luego haz clic en «Enviar al laminador con todos los colores Full Spectrum».|此文件没有颜色（例如 STL）：请先在下方列表中选择配色方案，然后点击“连同所有 Full Spectrum 颜色发送到切片软件”。
Choisis d'abord une proposition de couleurs dans la liste en dessous, puis clique sur « Envoyer au slicer avec toutes les couleurs Full Spectrum ».|First choose a colour suggestion in the list below, then click “Send to the slicer with all Full Spectrum colours”.|Elige primero una propuesta de colores en la lista de abajo y luego haz clic en «Enviar al laminador con todos los colores Full Spectrum».|请先在下方列表中选择配色方案，然后点击“连同所有 Full Spectrum 颜色发送到切片软件”。
! IMPORTANT|! IMPORTANT|! IMPORTANTE|! 重要
Auto|Auto|Auto|自动
relire|re-read|releer|重新读取
Rétablir|Redo|Rehacer|重做
Clé API Claude…|Claude API key…|Clave API de Claude…|Claude API 密钥…
Couleur logique|Logical colour|Color lógico|逻辑颜色
Couleurs :|Colours:|Colores:|颜色：
Photo :|Photo:|Foto:|照片：
couleurs à transférer au slicer|colours to transfer to the slicer|colores para transferir al laminador|要传到切片软件的颜色
Proposer des couleurs (Full Spectrum)|Suggest colours (Full Spectrum)|Proponer colores (Full Spectrum)|推荐颜色（Full Spectrum）
Envoyer au slicer avec toutes les couleurs Full Spectrum|Send to the slicer with all Full Spectrum colours|Enviar al laminador con todos los colores Full Spectrum|连同所有 Full Spectrum 颜色发送到切片软件
Comment imprimer en Full Spectrum ? (guide + nuancier de test)|How to print in Full Spectrum? (guide + test swatches)|¿Cómo imprimir en Full Spectrum? (guía + muestrario de prueba)|如何用 Full Spectrum 打印？（指南 + 测试色卡）
Mélanges Full Spectrum : vraies couleurs de l'objet, obtenues en mélangeant les bobines|Full Spectrum mixes: the object's true colours, obtained by mixing the spools|Mezclas Full Spectrum: colores reales del objeto, obtenidos mezclando las bobinas|Full Spectrum 混色：通过混合耗材得到物体的真实颜色
Mélanges Full Spectrum : il faut au moins 2 bobines en service sur cette imprimante. Ici, chaque couleur prend la bobine la plus proche.|Full Spectrum mixes: this printer needs at least 2 spools in use. Here, each colour takes the closest spool.|Mezclas Full Spectrum: esta impresora necesita al menos 2 bobinas en uso. Aquí, cada color toma la bobina más cercana.|Full Spectrum 混色：此打印机至少需要 2 个在用耗材。这里每种颜色取最接近的耗材。
Peinture artistique : peignez vous-même|Artistic painting: paint it yourself|Pintura artística: pinta tú mismo|艺术绘画：自己动手画
« Proposer des couleurs » : le modèle est découpé virtuellement en zones (sans le couper), puis plusieurs mises en couleur sont proposées.|“Suggest colours”: the model is virtually split into zones (without cutting it), then several colourings are suggested.|«Proponer colores»: el modelo se divide virtualmente en zonas (sin cortarlo) y se proponen varias coloraciones.|“推荐颜色”：模型被虚拟分区（不切割），然后给出多种配色方案。
Clic gauche : tourner · Clic droit / molette appuyée : déplacer · Molette : zoom · Double-clic : recentrer|Left click: rotate · Right click / wheel pressed: move · Wheel: zoom · Double click: recenter|Clic izquierdo: girar · Clic derecho / rueda pulsada: mover · Rueda: zoom · Doble clic: recentrar|左键：旋转 · 右键 / 按下滚轮：移动 · 滚轮：缩放 · 双击：居中
Aucune (couleurs libres)|None (free colours)|Ninguna (colores libres)|无（自由颜色）
~Chargé en |Loaded in |Cargado en |加载用时
~Dimensions : |Dimensions: |Dimensiones: |尺寸：
~Triangles : |Triangles: |Triángulos: |三角形：
~Objets : |Objects: |Objetos: |对象：
~Volume : |Volume: |Volumen: |体积：
~ g de PLA si plein)| g of PLA if solid)| g de PLA si es macizo)| 克 PLA（实心时）)
~Format : |Format: |Formato: |格式：
~Taille du fichier : |File size: |Tamaño del archivo: |文件大小：
~ dégradés| gradients| degradados| 种渐变
~✓ Bobines du moment de « |✓ Current spools of “|✓ Bobinas actuales de «|✓ 当前耗材：“
~ » : lues sur l'imprimante (|”: read from the printer (|»: leídas en la impresora (|”：从打印机读取（
~ » : réglées dans |”: set in |»: configuradas en |”：设置于
~ pour « | for “| para «| 用于“
~Bobine |Spool |Bobina |耗材
(« Annuler » peut encore revenir en arrière.)|(“Undo” can still go back.)|(«Deshacer» todavía puede volver atrás.)|（“撤销”仍可返回。）
(chapeau, toit, feuillage, tronc), les petits détails (porte, fenêtres), et ta photo ou une image trouvée sur Internet.|(hat, roof, leaves, trunk), the small details (door, windows), and your photo or an image found online.|(sombrero, tejado, follaje, tronco), los pequeños detalles (puerta, ventanas) y tu foto o una imagen de Internet.|（帽子、屋顶、树叶、树干）、小细节（门、窗），以及你的照片或网上找到的图片。
(en couleur, en gris ou en noir et blanc), avec les couleurs de tes bobines et la découpe à la taille du plateau.|(in colour, grey or black and white), with your spools' colours and cutting to the bed size.|(en color, gris o blanco y negro), con los colores de tus bobinas y el corte al tamaño de la cama.|（彩色、灰度或黑白），使用你的耗材颜色，并按打印平台尺寸切割。
(Même chose que le bouton « Palette / Objet peint + palette » en bas de la fenêtre « Gamme Full Spectrum ».)|(Same as the “Palette / Painted object + palette” button at the bottom of the “Full Spectrum range” window.)|(Igual que el botón «Paleta / Objeto pintado + paleta» abajo en la ventana «Gama Full Spectrum».)|（与“Full Spectrum 色域”窗口底部的“调色板 / 上色物体 + 调色板”按钮相同。）
(proposition choisie, coup de pinceau, calque photo, retour à l'origine…). Ctrl+Z|(chosen suggestion, brush stroke, photo tracing, back to original…). Ctrl+Z|(propuesta elegida, pincelada, calco de foto, vuelta al original…). Ctrl+Z|（所选方案、笔刷、照片描摹、恢复原始…）。Ctrl+Z
20 % en France. Mets 0 si tu ne factures pas la TVA (franchise en base de TVA).|20 % in France. Enter 0 if you don't charge VAT (VAT exemption).|20 % en Francia. Pon 0 si no facturas IVA (franquicia de IVA).|法国为 20 %。如不开增值税发票（增值税免税），填 0。
Affiche ou cache les cases à remplir (bobine, électricité, temps, prix…).|Shows or hides the fields to fill in (spool, electricity, time, price…).|Muestra u oculta los campos a rellenar (bobina, electricidad, tiempo, precio…).|显示或隐藏要填写的栏目（耗材、电费、时间、价格…）。
Afficher / masquer le plateau (P)|Show / hide the bed (P)|Mostrar / ocultar la cama (P)|显示 / 隐藏打印平台 (P)
Afficher le fichier dans son dossier|Show the file in its folder|Mostrar el archivo en su carpeta|在文件夹中显示文件
Agrandir / remettre|Enlarge / restore|Ampliar / restaurar|放大 / 还原
Arrête tout ce qui tourne (calcul, Claude), vide la liste des propositions|Stops everything running (computation, Claude), clears the suggestion list|Detiene todo lo que está en marcha (cálculo, Claude), vacía la lista de propuestas|停止所有运行中的任务（计算、Claude），清空方案列表
Autres slicers : chaque couleur est ramenée à la bobine la plus proche de la machine.|Other slicers: each colour is brought to the machine's closest spool.|Otros laminadores: cada color se lleva a la bobina más cercana de la máquina.|其他切片软件：每种颜色取机器上最接近的耗材。
Avec « Mélanges Full Spectrum », Mr Duss montre le mélange de bobines de chaque couleur et Orca les recrée.|With “Full Spectrum mixes”, Mr Duss shows the spool mix of each colour and Orca recreates them.|Con «Mezclas Full Spectrum», Mr Duss muestra la mezcla de bobinas de cada color y Orca las recrea.|启用“Full Spectrum 混色”时，Mr Duss 显示每种颜色的耗材配比，Orca 会重建它们。
avec tes bobines, les mélanges du modèle et toute la palette Full Spectrum déjà créés comme filaments supplémentaires.|with your spools, the model's mixes and the whole Full Spectrum palette already created as extra filaments.|con tus bobinas, las mezclas del modelo y toda la paleta Full Spectrum ya creadas como filamentos adicionales.|包含你的耗材、模型的混色和整个 Full Spectrum 调色板，已作为额外耗材创建。
bandes, vagues, damier, rayons, taches, spirale. Idéal pour un pot, un vase, une déco.|stripes, waves, checkerboard, rays, spots, spiral. Ideal for a pot, a vase, a decoration.|bandas, olas, damero, rayos, manchas, espiral. Ideal para una maceta, un jarrón, una decoración.|条纹、波浪、棋盘、射线、斑点、螺旋。适合花盆、花瓶、装饰品。
Ce que tu reverses sur ton prix de vente HT : cotisations, impôt… (taux à vérifier sur urssaf.fr). 0 = rien.|What you pay on your selling price excl. VAT: contributions, tax… (check the rate with your authorities). 0 = nothing.|Lo que pagas sobre tu precio de venta sin IVA: cotizaciones, impuestos… (verifica la tasa). 0 = nada.|你按不含税售价缴纳的部分：社保、税…（请核实税率）。0 = 无。
C'est elle qu'on importe dans le slicer : ses couleurs y arrivent comme filaments supplémentaires.|This is what you import into the slicer: its colours arrive as extra filaments.|Es la que se importa en el laminador: sus colores llegan como filamentos adicionales.|这就是导入切片软件的内容：其颜色作为额外耗材出现。
c'est l'épaisseur qui fait l'image (noir et blanc, ou en couleur).|the thickness makes the image (black and white, or in colour).|el grosor crea la imagen (blanco y negro, o en color).|由厚度形成图像（黑白或彩色）。
Chaque partie visible prend la couleur de la photo à sa place ; le dos et le dessous prolongent les couleurs voisines.|Each visible part takes the photo's colour at its place; the back and underside extend the neighbouring colours.|Cada parte visible toma el color de la foto en su lugar; la espalda y la parte inferior prolongan los colores vecinos.|每个可见部分取照片对应位置的颜色；背面和底部延续相邻颜色。
Choisir le slicer (Snapmaker Orca, OrcaSlicer, Anycubic, Flashforge…) et y ouvrir ce fichier tel quel|Choose the slicer (Snapmaker Orca, OrcaSlicer, Anycubic, Flashforge…) and open this file in it as is|Elegir el laminador (Snapmaker Orca, OrcaSlicer, Anycubic, Flashforge…) y abrir este archivo tal cual|选择切片软件（Snapmaker Orca、OrcaSlicer、Anycubic、Flashforge…）并原样打开此文件
Choisis le slicer, puis le modèle colorié (entier, sans découpe) s'y ouvre.|Choose the slicer, then the coloured model (whole, uncut) opens in it.|Elige el laminador y el modelo coloreado (entero, sin cortar) se abre en él.|选择切片软件，彩色模型（完整、未切割）会在其中打开。
Choisis une photo : elle devient une plaque en couches de couleurs, à regarder de face|Choose a photo: it becomes a plate in colour layers, to look at from the front|Elige una foto: se convierte en una placa en capas de color, para mirar de frente|选择照片：它会变成分层彩色画板，从正面观看
Choisis une photo : elle devient une plaque fine à poser devant une lumière ;|Choose a photo: it becomes a thin plate to put in front of a light;|Elige una foto: se convierte en una placa fina para poner delante de una luz;|选择照片：它会变成放在灯前的薄板；
Claude reproduit ses couleurs, et ses couleurs principales sont proposées au pinceau.|Claude reproduces its colours, and its main colours are offered for the brush.|Claude reproduce sus colores y sus colores principales se proponen para el pincel.|Claude 还原其颜色，并把主要颜色提供给画笔。
Clic : la mettre hors service (emplacement en panne, filament absent…) : les propositions se refont sans elle|Click: put it out of service (broken slot, missing filament…): suggestions are redone without it|Clic: ponerla fuera de servicio (ranura averiada, sin filamento…): las propuestas se rehacen sin ella|点击：停用该耗材（槽位故障、缺料…）：方案将在没有它的情况下重新生成
Coché : les couleurs sont obtenues en mélangeant les bobines (Full Spectrum). Décoché : chaque couleur prend la bobine la plus proche.|Ticked: colours are obtained by mixing the spools (Full Spectrum). Unticked: each colour takes the closest spool.|Marcado: los colores se obtienen mezclando las bobinas (Full Spectrum). Desmarcado: cada color toma la bobina más cercana.|勾选：通过混合耗材得到颜色（Full Spectrum）。不勾选：每种颜色取最接近的耗材。
Couleur définie logiquement : Des couleurs qui ont du sens : d'après le nom (« mushroom » = champignon), la forme|Logically defined colour: colours that make sense: from the name (“mushroom”), the shape|Color definido lógicamente: colores con sentido: según el nombre («mushroom» = seta), la forma|按逻辑定义的颜色：有意义的颜色：依据名称（“mushroom” = 蘑菇）、形状
Couleur du modèle (STL)|Model colour (STL)|Color del modelo (STL)|模型颜色（STL）
Couleurs d'origine non retouchées : le fichier d'origine tel quel. Mélanges Full Spectrum (Snapmaker Orca, Anycubic Slicer Next, Flash Studio, OrcaSlicer) : un projet avec tes bobines, les mélanges du modèle et toute la palette de tes bobines, déjà créés.|Untouched original colours: the original file as is. Full Spectrum mixes (Snapmaker Orca, Anycubic Slicer Next, Flash Studio, OrcaSlicer): a project with your spools, the model's mixes and your spools' whole palette, already created.|Colores originales sin retocar: el archivo original tal cual. Mezclas Full Spectrum (Snapmaker Orca, Anycubic Slicer Next, Flash Studio, OrcaSlicer): un proyecto con tus bobinas, las mezclas del modelo y toda la paleta de tus bobinas, ya creados.|未修改的原始颜色：原样的原始文件。Full Spectrum 混色（Snapmaker Orca、Anycubic Slicer Next、Flash Studio、OrcaSlicer）：包含你的耗材、模型混色和全部调色板的项目，已创建好。
Coût indicatif : 0,10 à 0,30 $ par proposition, facturé sur ton compte API.|Indicative cost: $0.10 to $0.30 per suggestion, billed to your API account.|Coste orientativo: 0,10 a 0,30 $ por propuesta, facturado en tu cuenta API.|参考费用：每个方案 0.10–0.30 美元，计入你的 API 账户。
Dis à Mr Duss ce qu'est l'objet (tasse, cheval, voiture…) : il propose les bonnes couleurs,|Tell Mr Duss what the object is (mug, horse, car…): it suggests the right colours,|Dile a Mr Duss qué es el objeto (taza, caballo, coche…): propone los colores adecuados,|告诉 Mr Duss 物体是什么（杯子、马、汽车…）：它会推荐合适的颜色，
Disponible dès qu'une mise en couleur est affichée (proposition, couleurs d'origine, pinceau ou calque photo).|Available as soon as a colouring is shown (suggestion, original colours, brush or photo tracing).|Disponible en cuanto se muestra una coloración (propuesta, colores originales, pincel o calco de foto).|显示配色后即可使用（方案、原始颜色、画笔或照片描摹）。
Emballage, port, etc.|Packaging, shipping, etc.|Embalaje, envío, etc.|包装、运费等。
Enregistre en 3MF peint (filaments 1, 2, 3…), en OBJ coloré, ou en STL (une pièce par couleur)|Saves as painted 3MF (filaments 1, 2, 3…), coloured OBJ, or STL (one part per colour)|Guarda en 3MF pintado (filamentos 1, 2, 3…), OBJ coloreado o STL (una pieza por color)|保存为上色 3MF（耗材 1、2、3…）、彩色 OBJ 或 STL（每种颜色一个部件）
Enregistre en 3MF peint, en OBJ coloré, ou en STL (une pièce par couleur).|Saves as painted 3MF, coloured OBJ, or STL (one part per colour).|Guarda en 3MF pintado, OBJ coloreado o STL (una pieza por color).|保存为上色 3MF、彩色 OBJ 或 STL（每种颜色一个部件）。
Envoie à l'API Claude (Anthropic) des images du modèle et le nom du fichier pour reconnaître l'objet.|Sends images of the model and the file name to the Claude API (Anthropic) to recognise the object.|Envía a la API de Claude (Anthropic) imágenes del modelo y el nombre del archivo para reconocer el objeto.|将模型图像和文件名发送到 Claude API（Anthropic）以识别物体。
et règle le nombre de bobines et la couleur de chaque filament, pour chaque imprimante.|and sets the number of spools and the colour of each filament, for each printer.|y ajusta el número de bobinas y el color de cada filamento, para cada impresora.|并为每台打印机设置耗材数量和每种耗材颜色。
et remet les couleurs d'origine du fichier : tous les boutons redeviennent utilisables.|and restores the file's original colours: all buttons become usable again.|y restaura los colores originales del archivo: todos los botones vuelven a estar disponibles.|并恢复文件的原始颜色：所有按钮重新可用。
Ex. 20 €/h, ou le SMIC horaire (à vérifier sur service-public.fr).|E.g. 20 €/h, or the minimum hourly wage.|Ej. 20 €/h, o el salario mínimo por hora.|例如每小时 20 欧元，或最低时薪。
Export de Mr Duss vers d'autres machines (laser, impression couleur, découpe : xTool M2, xTool O1 Omni…) et enregistrement de tes machines.|Mr Duss export to other machines (laser, colour printing, cutting: xTool M2, xTool O1 Omni…) and saving your machines.|Exportación de Mr Duss a otras máquinas (láser, impresión en color, corte: xTool M2, xTool O1 Omni…) y registro de tus máquinas.|Mr Duss 导出到其他机器（激光、彩色打印、切割：xTool M2、xTool O1 Omni…）并保存你的机器。
Fermer le calque (Échap)|Close the tracing (Esc)|Cerrar el calco (Esc)|关闭描摹 (Esc)
Fichier précédent du dossier (←)|Previous file in the folder (←)|Archivo anterior de la carpeta (←)|文件夹中的上一个文件 (←)
Fichier suivant du dossier (→)|Next file in the folder (→)|Archivo siguiente de la carpeta (→)|文件夹中的下一个文件 (→)
Fournitures pour cet objet : fichier 3D acheté, pièces, aimants, colle, peinture…|Supplies for this object: bought 3D file, parts, magnets, glue, paint…|Suministros para este objeto: archivo 3D comprado, piezas, imanes, pegamento, pintura…|此物体的耗材：购买的 3D 文件、零件、磁铁、胶水、颜料…
Franchise en base de TVA (ex. micro-entreprise sous le seuil) : pas de TVA sur ta facture, mais tes fournitures te coûtent TTC.|VAT exemption (e.g. micro-business under the threshold): no VAT on your invoice, but your supplies cost you VAT included.|Franquicia de IVA (ej. microempresa bajo el umbral): sin IVA en tu factura, pero tus suministros te cuestan con IVA.|增值税免税（如低于门槛的微型企业）：发票不含增值税，但你的耗材按含税价支付。
Glisse cette barre pour déplacer le cadre ; — pour le réduire, ▢ pour l'agrandir ou le remettre|Drag this bar to move the panel; — to minimise it, ▢ to enlarge or restore it|Arrastra esta barra para mover el panel; — para reducirlo, ▢ para ampliarlo o restaurarlo|拖动此栏移动面板；— 最小化，▢ 放大或还原
il se pose en couleur sur l'objet, puis tu le déplaces, l'agrandis et le tournes avec le cadre à poignées.|it is placed in colour on the object, then you move, enlarge and rotate it with the handle frame.|se coloca en color sobre el objeto, luego lo mueves, amplías y giras con el marco de asas.|它以彩色贴在物体上，然后用手柄框移动、放大和旋转。
IMPORTANT : c'est ce bouton qui envoie les couleurs au slicer.|IMPORTANT: this is the button that sends the colours to the slicer.|IMPORTANTE: este es el botón que envía los colores al laminador.|重要：这个按钮会把颜色发送到切片软件。
Jours de travail en plus : 1 jour = 7 h de travail (35 h par semaine).|Extra working days: 1 day = 7 h of work (35 h per week).|Días de trabajo extra: 1 día = 7 h de trabajo (35 h por semana).|额外工作日：1 天 = 7 小时（每周 35 小时）。
La gamme de couleurs Full Spectrum de tes bobines.|The Full Spectrum colour range of your spools.|La gama de colores Full Spectrum de tus bobinas.|你的耗材的 Full Spectrum 色域。
Lance xTool Studio pour la xTool M2.|Launches xTool Studio for the xTool M2.|Abre xTool Studio para la xTool M2.|为 xTool M2 启动 xTool Studio。
Lance xTool Studio pour la xTool O1 Omni.|Launches xTool Studio for the xTool O1 Omni.|Abre xTool Studio para la xTool O1 Omni.|为 xTool O1 Omni 启动 xTool Studio。
Le dos et le dessous prolongent les couleurs voisines. Photo : celle du dossier du modèle, du fichier 3MF, une image gardée, ou une autre.|The back and underside extend the neighbouring colours. Photo: the one from the model's folder, the 3MF file, a kept image, or another.|La espalda y la parte inferior prolongan los colores vecinos. Foto: la de la carpeta del modelo, del archivo 3MF, una imagen guardada u otra.|背面和底部延续相邻颜色。照片：模型文件夹中的、3MF 文件中的、已保留的图像或其他图像。
Le prix que tu demandes, sans TVA : Mr Duss calcule la marge.|The price you ask, without VAT: Mr Duss computes the margin.|El precio que pides, sin IVA: Mr Duss calcula el margen.|你的要价（不含增值税）：Mr Duss 计算利润。
Lecture et écriture des étiquettes RFID / NFC des bobines (lecteur NFC USB).|Reading and writing spool RFID / NFC tags (USB NFC reader).|Lectura y escritura de etiquetas RFID / NFC de bobinas (lector NFC USB).|读写耗材 RFID / NFC 标签（USB NFC 读卡器）。
Les couleurs les plus ressemblantes : chaque couleur du modèle (peinture 3D couleur, lithophanie, 3MF peint)|The closest colours: each colour of the model (3D colour painting, lithophane, painted 3MF)|Los colores más parecidos: cada color del modelo (pintura 3D en color, litofanía, 3MF pintado)|最相近的颜色：模型的每种颜色（3D 彩色绘画、浮雕灯画、上色 3MF）
Les couleurs marquées « ! » ne sont pas vraiment atteignables avec les bobines chargées : le rendu estimé montre ce que donnerait le mélange.|Colours marked “!” can't really be reached with the loaded spools: the estimated render shows what the mix would give.|Los colores marcados «!» no se alcanzan realmente con las bobinas cargadas: el render estimado muestra lo que daría la mezcla.|标有“!”的颜色用已装耗材无法真正达到：估算效果显示混色的结果。
Les limites de couleur suivent les creux du modèle (contour des yeux, collier…) plutôt que la photo au pixel près|Colour borders follow the model's hollows (eye outline, collar…) rather than the photo pixel by pixel|Los límites de color siguen los huecos del modelo (contorno de ojos, collar…) en lugar de la foto píxel a píxel|颜色边界沿模型凹处（眼睛轮廓、项圈…）而不是逐像素照搬照片
Les teintes de ta gamme mélangées comme elles veulent et dans le sens qu'elles veulent :|The tints of your range mixed freely, in any direction:|Los tonos de tu gama mezclados libremente, en cualquier dirección:|你色域中的色调自由混合、任意方向：
Lit d'abord les bobines chargées en ce moment dans l'imprimante choisie,|First reads the spools currently loaded in the chosen printer,|Primero lee las bobinas cargadas ahora en la impresora elegida,|先读取所选打印机当前装的耗材，
L'objet peint avec la proposition choisie part dans le slicer Full Spectrum de ta machine (Snapmaker Orca, Anycubic Slicer Next…),|The object painted with the chosen suggestion goes to your machine's Full Spectrum slicer (Snapmaker Orca, Anycubic Slicer Next…),|El objeto pintado con la propuesta elegida va al laminador Full Spectrum de tu máquina (Snapmaker Orca, Anycubic Slicer Next…),|用所选方案上色的物体会发送到你机器的 Full Spectrum 切片软件（Snapmaker Orca、Anycubic Slicer Next…），
même hors ligne (ce qu'il connaît, une image à côté du fichier ou sur Wikipédia), et s'en souvient pour ce fichier.|even offline (what it knows, an image next to the file or on Wikipedia), and remembers it for this file.|incluso sin conexión (lo que conoce, una imagen junto al archivo o en Wikipedia), y lo recuerda para este archivo.|即使离线（它已知的、文件旁的图像或维基百科），并为此文件记住。
Minutes en plus des heures.|Minutes on top of the hours.|Minutos además de las horas.|小时之外的分钟。
Montre ce que donneront vraiment les bobines chargées (mélanges Full Spectrum compris).|Shows what the loaded spools will really give (Full Spectrum mixes included).|Muestra lo que darán realmente las bobinas cargadas (mezclas Full Spectrum incluidas).|显示已装耗材的真实效果（含 Full Spectrum 混色）。
Montre les couleurs choisies pour l'objet, même si les bobines ne les atteignent pas exactement (marquées « ! »).|Shows the colours chosen for the object, even if the spools don't reach them exactly (marked “!”).|Muestra los colores elegidos para el objeto, aunque las bobinas no los alcancen exactamente (marcados «!»).|显示为物体选择的颜色，即使耗材无法完全达到（标有“!”）。
Mr Duss dit aussi quelle bobine changer pour s'en rapprocher encore.|Mr Duss also says which spool to change to get even closer.|Mr Duss también dice qué bobina cambiar para acercarse aún más.|Mr Duss 还会告诉你更换哪个耗材能更接近。
Nombre de paliers = « Couleurs max par proposition ». Nécessite une machine et les mélanges Full Spectrum.|Number of steps = “Max colours per suggestion”. Needs a machine and Full Spectrum mixes.|Número de escalones = «Colores máx. por propuesta». Necesita una máquina y las mezclas Full Spectrum.|层级数 = “每个方案最多颜色”。需要机器和 Full Spectrum 混色。
Nombre maximum de couleurs par proposition (1 à 30)|Maximum number of colours per suggestion (1 to 30)|Número máximo de colores por propuesta (1 a 30)|每个方案的最多颜色数（1 到 30）
ou de l'image de référence, et la plus proche que tes bobines donnent, seules ou mélangées en Full Spectrum.|or of the reference image, and the closest your spools give, alone or mixed in Full Spectrum.|o de la imagen de referencia, y la más cercana que dan tus bobinas, solas o mezcladas en Full Spectrum.|或参考图像的颜色，以及你的耗材单独或 Full Spectrum 混合能得到的最接近颜色。
ou toute ta gamme Full Spectrum. Ensuite : cadre à poignées, pinceau, et relief si tu veux.|or your whole Full Spectrum range. Then: handle frame, brush, and relief if you want.|o toda tu gama Full Spectrum. Después: marco de asas, pincel y relieve si quieres.|或你的整个 Full Spectrum 色域。然后：手柄框、画笔，需要的话还有浮雕。
ou une teinte mélangée de ta gamme Full Spectrum. Pas de trait noir en bas.|or a mixed tint from your Full Spectrum range. No black line at the bottom.|o un tono mezclado de tu gama Full Spectrum. Sin trazo negro abajo.|或你 Full Spectrum 色域中的混合色调。底部没有黑线。
Ouvre tes notes : tout ce que tu veux garder (réglages, clients, prix, idées…), enregistré tout seul.|Opens your notes: everything you want to keep (settings, customers, prices, ideas…), saved automatically.|Abre tus notas: todo lo que quieras guardar (ajustes, clientes, precios, ideas…), guardado automáticamente.|打开你的笔记：想保存的一切（设置、客户、价格、想法…），自动保存。
Ouvre ton stock réel de bobines (toutes marques) : reste en grammes, lecture / écriture RFID, import du téléphone, mise en place dans l'imprimante.|Opens your real spool stock (all brands): grams left, RFID read / write, phone import, loading into the printer.|Abre tu stock real de bobinas (todas las marcas): gramos restantes, lectura / escritura RFID, importación del teléfono, carga en la impresora.|打开你的真实耗材库存（所有品牌）：剩余克数、RFID 读写、手机导入、装入打印机。
Ouvrir un fichier (Ctrl+O)|Open a file (Ctrl+O)|Abrir un archivo (Ctrl+O)|打开文件 (Ctrl+O)
peau, cheveux, yeux…). Pinceau, zone, même couleur, pièce entière ; Ctrl+Z pour annuler.|skin, hair, eyes…). Brush, zone, same colour, whole part; Ctrl+Z to undo.|piel, pelo, ojos…). Pincel, zona, mismo color, pieza entera; Ctrl+Z para deshacer.|皮肤、头发、眼睛…）。画笔、区域、同色、整个部件；Ctrl+Z 撤销。
Peins le modèle toi-même avec les couleurs de tes bobines (et, sur une Snapmaker U1, les mélanges Full Spectrum :|Paint the model yourself with your spools' colours (and, on a Snapmaker U1, Full Spectrum mixes:|Pinta tú mismo el modelo con los colores de tus bobinas (y, en una Snapmaker U1, las mezclas Full Spectrum:|用你的耗材颜色亲手给模型上色（在 Snapmaker U1 上还可用 Full Spectrum 混色：
Pendant que Claude réfléchit, tu peux peindre et tout le reste ; ce bouton devient « Arrêter Claude ».|While Claude thinks, you can paint and do everything else; this button becomes “Stop Claude”.|Mientras Claude piensa, puedes pintar y todo lo demás; este botón pasa a ser «Detener Claude».|Claude 思考时，你可以绘画和做其他事；此按钮会变成“停止 Claude”。
Poids de filament dans la bobine (souvent 1 kg).|Weight of filament on the spool (often 1 kg).|Peso del filamento en la bobina (a menudo 1 kg).|耗材卷中的耗材重量（通常 1 千克）。
Pose un logo (image) sur l'objet : en couleurs, ou d'une seule couleur choisie parmi tes bobines|Puts a logo (image) on the object: in colour, or in a single colour chosen from your spools|Pone un logo (imagen) en el objeto: en color o de un solo color elegido entre tus bobinas|在物体上放置标志（图像）：彩色，或从你的耗材中选一种颜色
Pose une photo de l'objet par-dessus la vue 3D : tu alignes le modèle dessus (tourner, déplacer, zoomer),|Puts a photo of the object over the 3D view: you align the model on it (rotate, move, zoom),|Pone una foto del objeto sobre la vista 3D: alineas el modelo encima (girar, mover, zoom),|把物体照片叠在 3D 视图上：将模型与之对齐（旋转、移动、缩放），
pour une grande déco ou un tableau en peinture 3D couleur plus grand que le plateau. Couleurs gardées, coupes refermées.|for a big decoration or a 3D colour painting larger than the bed. Colours kept, cuts closed.|para una gran decoración o un cuadro en pintura 3D en color más grande que la cama. Colores conservados, cortes cerrados.|用于大型装饰或大于打印平台的 3D 彩色画。保留颜色，切口封闭。
Prix du kWh (tarif bleu EDF Base : 0,2001 € TTC). La puissance de chaque machine se règle dans « Prix… ».|Price per kWh (French regulated rate: 0.2001 € incl. VAT). Each machine's power is set in “Prices…”.|Precio del kWh (tarifa regulada francesa: 0,2001 € con IVA). La potencia de cada máquina se ajusta en «Precios…».|每千瓦时电价（法国管制电价：含税 0.2001 欧元）。每台机器的功率在“价格…”中设置。
Prix du kWh, du kilo de filament et puissance moyenne de chaque imprimante|Price per kWh, per kilo of filament and average power of each printer|Precio del kWh, del kilo de filamento y potencia media de cada impresora|每千瓦时电价、每千克耗材价格和每台打印机的平均功率
Prix du kWh, du kilo de filament et puissance moyenne de chaque imprimante.|Price per kWh, per kilo of filament and average power of each printer.|Precio del kWh, del kilo de filamento y potencia media de cada impresora.|每千瓦时电价、每千克耗材价格和每台打印机的平均功率。
Prix d'une bobine (ex. 6,99 €). Avec son poids, Mr Duss calcule le prix du filament utilisé.|Price of a spool (e.g. 6.99 €). With its weight, Mr Duss computes the price of the filament used.|Precio de una bobina (ej. 6,99 €). Con su peso, Mr Duss calcula el precio del filamento usado.|一卷耗材的价格（如 6.99 欧元）。结合重量，Mr Duss 计算所用耗材的价格。
Propose des dégradés de bas en haut entre deux bobines de la machine (100 %, 85/15, 70/30… 100 %).|Suggests bottom-to-top gradients between two of the machine's spools (100 %, 85/15, 70/30… 100 %).|Propone degradados de abajo arriba entre dos bobinas de la máquina (100 %, 85/15, 70/30… 100 %).|推荐机器上两种耗材之间自下而上的渐变（100 %、85/15、70/30… 100 %）。
puis chaque partie visible prend la couleur de la photo à sa place (yeux, truffe, collier…).|then each visible part takes the photo's colour at its place (eyes, nose, collar…).|luego cada parte visible toma el color de la foto en su lugar (ojos, hocico, collar…).|然后每个可见部分取照片对应位置的颜色（眼睛、鼻子、项圈…）。
puis découpe virtuellement le modèle en zones et propose plusieurs mises en couleur avec ces bobines.|then virtually splits the model into zones and suggests several colourings with these spools.|luego divide virtualmente el modelo en zonas y propone varias coloraciones con estas bobinas.|然后虚拟分区并用这些耗材给出多种配色方案。
Recentrer et ajuster (F / double-clic)|Recenter and fit (F / double click)|Recentrar y ajustar (F / doble clic)|居中并适配（F / 双击）
Redimensionner le modèle et le couper en morceaux (4, 6, 8… ou tes propres coupes tracées sur la vue de dessus),|Resize the model and cut it into pieces (4, 6, 8… or your own cuts drawn on the top view),|Redimensionar el modelo y cortarlo en piezas (4, 6, 8… o tus propios cortes trazados en la vista superior),|调整模型尺寸并切成若干块（4、6、8…或你在顶视图上画的切线），
Réduire|Minimise|Reducir|最小化
Reprend les couleurs du fichier (3MF peint ou coloré) comme proposition, à envoyer au slicer.|Takes the file's colours (painted or coloured 3MF) as a suggestion, to send to the slicer.|Toma los colores del archivo (3MF pintado o coloreado) como propuesta, para enviar al laminador.|把文件的颜色（上色或彩色 3MF）作为方案，以便发送到切片软件。
Revenir aux couleurs d'origine du fichier|Back to the file's original colours|Volver a los colores originales del archivo|恢复文件的原始颜色
Revenir en arrière : annule la dernière opération de couleurs|Go back: undoes the last colour operation|Volver atrás: deshace la última operación de color|返回：撤销上一次颜色操作
Revenir en avant : refait l'opération que tu viens d'annuler. Ctrl+Y|Go forward: redoes the operation you just undid. Ctrl+Y|Avanzar: rehace la operación que acabas de deshacer. Ctrl+Y|前进：重做你刚撤销的操作。Ctrl+Y
Sans clé API : propositions hors ligne d'après le nom et la forme.|Without an API key: offline suggestions from the name and shape.|Sin clave API: propuestas sin conexión según el nombre y la forma.|没有 API 密钥：根据名称和形状离线推荐。
Secondes en plus.|Extra seconds.|Segundos adicionales.|额外的秒数。
Synchronisation des bobines et choix : relit les bobines chargées dans le slicer de la machine,|Spool sync and choice: re-reads the spools loaded in the machine's slicer,|Sincronización de bobinas y elección: vuelve a leer las bobinas cargadas en el laminador de la máquina,|耗材同步与选择：重新读取机器切片软件中的已装耗材，
Tape un texte (« I love you »…), choisis la police, gras, italique et la couleur :|Type a text (“I love you”…), choose the font, bold, italic and the colour:|Escribe un texto («I love you»…), elige la fuente, negrita, cursiva y el color:|输入文字（“I love you”…），选择字体、粗体、斜体和颜色：
Temps que tu passes toi-même : préparation, finition, emballage (vide = pas compté).|Time you spend yourself: preparation, finishing, packaging (empty = not counted).|Tiempo que dedicas tú: preparación, acabado, embalaje (vacío = no se cuenta).|你自己花的时间：准备、后处理、包装（留空 = 不计）。
Tout l'objet d'une seule couleur, de la tête aux pieds : tout noir, tout rouge, tout bleu…|The whole object in one colour, head to toe: all black, all red, all blue…|Todo el objeto de un solo color, de la cabeza a los pies: todo negro, todo rojo, todo azul…|整个物体一种颜色，从头到脚：全黑、全红、全蓝…
Transparence de la photo : à gauche on voit le modèle, à droite la photo|Photo transparency: left shows the model, right shows the photo|Transparencia de la foto: a la izquierda se ve el modelo, a la derecha la foto|照片透明度：左边看模型，右边看照片
Tu factures la TVA au client et tu la reverses : tu gardes le prix HT ; la TVA de tes fournitures se récupère.|You charge VAT to the customer and pay it back: you keep the price excl. VAT; the VAT on your supplies is recovered.|Facturas el IVA al cliente y lo ingresas: te quedas el precio sin IVA; el IVA de tus suministros se recupera.|你向客户收取增值税并上缴：保留不含税价；耗材的增值税可抵扣。
Une photo ou une capture de l'objet en couleurs (site du créateur, personnage…) :|A photo or screenshot of the object in colour (creator's site, character…):|Una foto o captura del objeto en color (web del creador, personaje…):|物体的彩色照片或截图（创作者网站、角色…）：
Vue arrière (5)|Back view (5)|Vista trasera (5)|后视图 (5)
Vue de dessus (3)|Top view (3)|Vista superior (3)|顶视图 (3)
Vue de droite (4)|Right view (4)|Vista derecha (4)|右视图 (4)
Vue de face (2)|Front view (2)|Vista frontal (2)|前视图 (2)
Vue isométrique (1)|Isometric view (1)|Vista isométrica (1)|等轴视图 (1)
";
    }
}
