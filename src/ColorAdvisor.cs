// Proposition de couleurs pour un modèle :
//   - avec Claude (si une clé API est configurée) : rendus + zones numérotées envoyés à l'API Messages,
//     Claude reconnaît l'objet (recherche web possible) et renvoie plusieurs palettes zone par zone ;
//   - hors ligne : règles selon le nom du fichier (sapin, personnage, animal, maison, plaque en relief...).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Mesh3D
{
    public sealed class ColorScheme
    {
        public string Name = "", Description = "", Source = "";
        public List<int> Palette = new List<int>();          // RGB (0xRRGGBB)
        public List<string> ColorNames = new List<string>();
        public byte[] Labels;                                 // couleur (index de palette) de chaque triangle
        public bool Refine;                                   // recaler les frontières sur les plis du modèle
        public double IslandFrac = 0.002;                     // au recalage, îlots plus petits absorbés (plus petit : garde les yeux)
        public bool Slots;                                    // palette = bobines de la machine (couleur k = bobine k)
        public ColorScheme Original;                          // proposition avant recalage sur les bobines
        public string MachineName;                            // machine dont les bobines forment la palette
        public bool Mixed;                                    // couleurs obtenues par mélange Full Spectrum des bobines
        public List<int> Targets;                             // (mélange) couleurs voulues, avant estimation du mélange
        public List<int> Wanted;                              // (machine sans mélange) couleurs d'origine voulues, affichées à la place des bobines les plus proches
        public List<string> Recipes;                          // (mélange) recette de chaque couleur
        public List<MixRecipe> Mixes;                         // (mélange) bobines et pourcentages de chaque couleur
        public List<double> MixError;                         // (mélange) écart voulu / estimé (ΔE) de chaque couleur
        public string SourceFile;                             // couleurs d'origine : fichier dont elles viennent
        public string Category = "";                          // (Claude) Référence, Variante, Bobines, Déco
        public string RefUrl;                                 // (Claude) source de la référence

        public ColorScheme Clone()
        {
            var c = (ColorScheme)MemberwiseClone();
            c.Palette = new List<int>(Palette); c.ColorNames = new List<string>(ColorNames);
            if (Targets != null) c.Targets = new List<int>(Targets);
            if (Recipes != null) c.Recipes = new List<string>(Recipes);
            if (Mixes != null) c.Mixes = new List<MixRecipe>(Mixes);
            if (MixError != null) c.MixError = new List<double>(MixError);
            c.Labels = Labels == null ? null : (byte[])Labels.Clone();
            return c;
        }
    }

    public sealed class Credentials
    {
        public string Header, Value, Source;
    }

    public sealed class AiProposal
    {
        public string ObjectName;
        public List<ColorScheme> Schemes = new List<ColorScheme>();
        public string Note;
        public List<RefImage> WebImages = new List<RefImage>();   // images trouvées sur Internet par Claude
        public List<string> Searches = new List<string>();        // recherches web faites par Claude
        public string RawInput;                                   // réponse brute (entrée de propose_colors), pour les tests
        public long InputTokens, OutputTokens, CacheReadTokens, CacheWriteTokens; public int WebSearchCount, Rounds;
        public int Measured;                                      // couleurs mesurées sur les images de référence
        public List<string> PagesRead = new List<string>();       // pages lues par Claude (web_fetch)
    }

    /// <summary>Image de référence envoyée à Claude (photo de l'objet, miniature du fichier, image trouvée sur Internet…).</summary>
    public sealed class RefImage
    {
        public byte[] Data; public string MediaType = "image/jpeg"; public string Caption = "";
        public string SourceUrl, PageUrl;   // image trouvée sur Internet : adresse de l'image et de sa page
        public string SavedPath;            // image gardée pour ce modèle (dossier Images\Mr Duss\<modèle>)
        public int Number;                  // numéro donné à Claude (« image n° 3 ») pour mesurer les couleurs dessus
    }

    /// <summary>Teinte nommée (peau, cheveux, yeux…) proposée au pinceau.</summary>
    public sealed class NamedColor
    {
        public string Group, Name; public int Rgb;
        public NamedColor(string group, string name, int rgb) { Group = group; Name = name; Rgb = rgb; }
    }

    public static class ColorAdvisor
    {
        public const string Model = "claude-opus-5-5";
        /// <summary>
        /// Réglages (%APPDATA%\MrDuss). Tant que l'ancien dossier de l'application (%APPDATA%\Visionneuse3D) n'a pas été repris,
        /// c'est lui qui sert : MigrateConfig le recopie au premier lancement de Mr Duss.
        /// </summary>
        public static string ConfigDir
        {
            get
            {
                string app = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string now = Path.Combine(app, "MrDuss"), old = Path.Combine(app, "Visionneuse3D");
                return !Directory.Exists(now) && Directory.Exists(old) ? old : now;
            }
        }

        /// <summary>Recopie les réglages de l'ancien nom (imprimantes, bobines, slicers, clé API) ; l'ancien dossier reste en sauvegarde.</summary>
        public static void MigrateConfig()
        {
            try
            {
                string app = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string now = Path.Combine(app, "MrDuss"), old = Path.Combine(app, "Visionneuse3D");
                if (Directory.Exists(now) || !Directory.Exists(old)) return;
                string tmp = now + ".copie";
                if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
                Directory.CreateDirectory(tmp);
                foreach (var f in Directory.GetFiles(old)) File.Copy(f, Path.Combine(tmp, Path.GetFileName(f)));
                Directory.Move(tmp, now);   // tout ou rien : l'ancien dossier sert tant que la copie n'est pas complète
            }
            catch { }
        }
        public static string KeyFile { get { return Path.Combine(ConfigDir, "cle-api.txt"); } }

        // ================================================================== identifiants
        /// <summary>Clé API : variable ANTHROPIC_API_KEY, jeton ANTHROPIC_AUTH_TOKEN, fichier cle-api.txt, ou connexion « ant auth login ».</summary>
        public static Credentials FindCredentials()
        {
            string k = Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
            if (!string.IsNullOrWhiteSpace(k)) return new Credentials { Header = "x-api-key", Value = k.Trim(), Source = "variable ANTHROPIC_API_KEY" };
            k = Environment.GetEnvironmentVariable("ANTHROPIC_AUTH_TOKEN");
            if (!string.IsNullOrWhiteSpace(k)) return new Credentials { Header = "Authorization", Value = "Bearer " + k.Trim(), Source = "variable ANTHROPIC_AUTH_TOKEN" };
            try
            {
                if (File.Exists(KeyFile))
                {
                    foreach (var line in File.ReadAllLines(KeyFile))
                    {
                        var t = line.Trim();
                        if (t.Length > 20 && !t.StartsWith("#")) return new Credentials { Header = "x-api-key", Value = t, Source = "fichier cle-api.txt" };
                    }
                }
            }
            catch { }
            string token = AntAccessToken();
            if (token != null) return new Credentials { Header = "Authorization", Value = "Bearer " + token, Source = "connexion « ant auth login »" };
            return null;
        }

        static string AntAccessToken()
        {
            try
            {
                string exe = null;
                foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';'))
                {
                    if (dir.Trim().Length == 0) continue;
                    foreach (var name in new[] { "ant.exe", "ant.cmd" })
                    {
                        string p = Path.Combine(dir.Trim(), name);
                        if (File.Exists(p)) { exe = p; break; }
                    }
                    if (exe != null) break;
                }
                if (exe == null) return null;
                var psi = new ProcessStartInfo(exe, "auth print-credentials --access-token")
                { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
                using (var p = Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd();
                    if (!p.WaitForExit(15000)) { try { p.Kill(); } catch { } return null; }
                    o = o.Trim();
                    if (p.ExitCode == 0 && Regex.IsMatch(o, @"^[A-Za-z0-9_\-\.~+/=]{20,}$")) return o;
                }
            }
            catch { }
            return null;
        }

        // ================================================================== hors ligne
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static string Normalize(string s)
        {
            s = (s ?? "").ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (char c in s)
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(char.IsLetterOrDigit(c) ? c : ' ');
            return " " + Regex.Replace(sb.ToString(), @"\s+", " ").Trim() + " ";
        }

        static bool Has(string n, params string[] words)
        {
            foreach (var w in words) if (n.Contains(" " + w)) return true;   // début de mot (pluriels acceptés)
            return false;
        }

        /// <summary>Nom de fichier d'une œuvre ou d'un personnage historique (souvent une statue en marbre ou en pierre).</summary>
        static bool IsArtwork(string n)
        {
            return Has(n, "cleopat", "nefert", "nofret", "cesar", "caesar", "venus", "david", "apollo", "apollon", "zeus", "athena", "athena", "hermes", "aphrodite",
                       "napoleon", "socrate", "platon", "plato", "pharao", "pharaon", "egypt", "roman", "romain", "grec", "greek", "marbre", "marble",
                       "antique", "michel", "michelangelo", "auguste", "augustus", "alexandre", "alexander", "hercule", "hercules", "poseidon", "neptune", "medus");
        }

        /// <summary>Triangle sur le socle (sous le plateau détecté de sa pièce).</summary>
        static bool OnPedestal(Segmentation seg, int t) { return seg.OnPedestal(t); }


        sealed class Ctx
        {
            public Segmentation S; public int N;
            // hauteur relative dans la pièce du triangle (modèles en plusieurs pièces posées côte à côte)
            public float ZFrac(int t) { return S.LocalFrac(t, 2); }
            public float Nz(int t) { return S.Nor[t * 3 + 2]; }
            public float Ny(int t) { return S.Nor[t * 3 + 1]; }   // > 0 : tourné vers l'arrière (l'avant est le côté -Y)
        }

        delegate int Rule(int t);

        static ColorScheme Make(Ctx c, string name, string desc, bool refine, string[] colorNames, int[] colors, Rule rule)
        {
            var s = new ColorScheme { Name = name, Description = desc, Source = "Hors ligne", Refine = refine };
            s.Palette.AddRange(colors); s.ColorNames.AddRange(colorNames);
            s.Labels = new byte[c.N];
            for (int t = 0; t < c.N; t++) s.Labels[t] = (byte)rule(t);
            return s;
        }

        /// <summary>Hauteur relative où l'objet s'élargit (tronc d'arbre, pied...), mesurée sur la pièce principale.</summary>
        static float TrunkTop(Ctx c)
        {
            bool fromLow;
            return TrunkAlong(c, 2, 0.38f, out fromLow);
        }

        /// <summary>
        /// Profil de largeur le long d'un axe (2 = vertical, largeur radiale ; 1 = profondeur d'un objet à plat, largeur en X).
        /// Renvoie la fraction de longueur occupée par la partie étroite (tronc) et de quel côté elle se trouve.
        /// </summary>
        static float TrunkAlong(Ctx c, int axis, float ratio, out bool fromLow)
        {
            const int B = 40;
            var S = c.S; var r = new float[B];
            float cx = (S.ClusterBox[0] + S.ClusterBox[3]) / 2, cy = (S.ClusterBox[1] + S.ClusterBox[4]) / 2;
            for (int t = 0; t < c.N; t++)
            {
                if (S.TriCluster[t] != 0) continue;
                int b = Math.Min(B - 1, Math.Max(0, (int)(S.LocalFrac(t, axis) * B)));
                float dx = S.Cen[t * 3] - cx, dy = S.Cen[t * 3 + 1] - cy;
                float d = axis == 2 ? (float)Math.Sqrt(dx * dx + dy * dy) : Math.Abs(dx);
                if (d > r[b]) r[b] = d;
            }
            float max = r.Max();
            fromLow = true;
            if (max <= 0) return 0.10f;
            for (int side = 0; side < (axis == 2 ? 1 : 2); side++)
            {
                Func<int, float> at = b => side == 0 ? r[b] : r[B - 1 - b];
                if (at(0) > ratio * max) continue;
                for (int b = 1; b < B; b++)
                    if (at(b) > ratio * max) { fromLow = side == 0; return Math.Max(0.04f, Math.Min(0.35f, b / (float)B)); }
            }
            return 0.10f;
        }

        /// <summary>Plaques, logos, panneaux : hauteur du fond (face supérieure de plus grande aire).</summary>
        static float BaseTopZ(Ctx c, out int levels, out float secondZ)
        {
            var hist = new Dictionary<int, double>();
            var S = c.S;
            for (int t = 0; t < c.N; t++)
                if (c.Nz(t) > 0.95f)
                {
                    int k = (int)Math.Round(S.Cen[t * 3 + 2] / 0.05);
                    double a; hist.TryGetValue(k, out a); hist[k] = a + S.Area[t];
                }
            var lv = hist.Where(kv => kv.Value > S.TotalArea * 0.01).OrderBy(kv => kv.Key).ToList();
            levels = lv.Count;
            if (lv.Count == 0) { secondZ = float.MaxValue; return S.MinZ + (S.MaxZ - S.MinZ) * 0.5f; }
            var best = lv.OrderByDescending(kv => kv.Value).First();
            float z0 = best.Key * 0.05f;
            // il faut du relief au-dessus du fond : sinon (contours, emporte-pièces) on prend le niveau le plus bas, puis la mi-hauteur
            Func<float, double> above = z => { double a = 0; for (int t = 0; t < c.N; t++) if (S.Cen[t * 3 + 2] > z + 0.05f) a += S.Area[t]; return a; };
            if (above(z0) < S.TotalArea * 0.03 && lv.Count >= 2) z0 = lv[0].Key * 0.05f;
            if (above(z0) < S.TotalArea * 0.03) { secondZ = float.MaxValue; levels = 1; return S.MinZ + (S.MaxZ - S.MinZ) * 0.5f; }
            secondZ = float.MaxValue;
            foreach (var kv in lv) if (kv.Key * 0.05f > z0 + 0.1f) { secondZ = kv.Key * 0.05f; break; }
            return z0;
        }

        static int[] Hex(params string[] h)
        {
            var r = new int[h.Length];
            for (int i = 0; i < h.Length; i++) r[i] = int.Parse(h[i].TrimStart('#'), NumberStyles.HexNumber, Inv);
            return r;
        }

        sealed class Animal
        {
            // { nom, couleur principale, ventre / pattes, [truffe / sabots / motif], [« rayures » | « taches »] }
            public string[] Keys; public string Name; public string[][] Looks; public bool Hooves;
            public Animal(string name, string[] keys, params string[][] looks) { Name = name; Keys = keys; Looks = looks; }
            public Animal(string name, bool hooves, string[] keys, params string[][] looks) { Name = name; Keys = keys; Looks = looks; Hooves = hooves; }
        }

        static readonly Animal[] Animals = {
            new Animal("Panthère noire", new[]{"panthere noire","black panther","blackpanther","panthernoire"}, new[]{"Panthère noire","#1A1A1C","#1A1A1C","#2E2E30"}, new[]{"Panthère noire aux reflets bleutés","#1C1E26","#1C1E26","#2A2C34"}),
            new Animal("Léopard", new[]{"panthere","panther","leopard","jaguar","guepard","cheetah","ocelot"}, new[]{"Léopard tacheté","#D9A85B","#F3E6CC","#1E1E1E","taches"}, new[]{"Panthère noire","#1A1A1C","#1A1A1C","#2E2E30"}),
            new Animal("Zèbre", true, new[]{"zebre","zebra"}, new[]{"Zèbre rayé noir et blanc","#F4F4F2","#F4F4F2","#141414","rayures"}),
            new Animal("Dalmatien", new[]{"dalmatien","dalmatian"}, new[]{"Dalmatien","#F4F4F2","#F4F4F2","#1A1A1A","taches"}),
            new Animal("Girafe", true, new[]{"girafe","giraffe"}, new[]{"Girafe","#E8C68A","#F3E6CC","#8B5A2B","taches"}),
            new Animal("Cerf", true, new[]{"cerf","biche","deer","faon","renne","reindeer","elan","moose"}, new[]{"Cerf","#8B5A2B","#E8D8C0","#2A1A10"}),
            new Animal("Chat", new[]{"chat","cat","kitten","chaton"}, new[]{"Chat roux","#E08A3C","#F6E7D2","#E89AA6"}, new[]{"Chat gris","#8D9299","#E9E9E9","#E89AA6"}, new[]{"Chat noir","#232323","#F2F2F2","#3A3A3A"}),
            new Animal("Chien", new[]{"chien","dog","puppy","chiot"}, new[]{"Chien fauve","#B9814A","#F3E7D3","#1A1A1A"}, new[]{"Chien marron","#6B4226","#C9A27A","#1A1A1A"}, new[]{"Chien beige","#D8BE96","#F3E7D3","#1A1A1A"},
                new[]{"Chien noir et feu","#262321","#B8733A","#111111"}, new[]{"Chien blanc","#F2F0EA","#F2F0EA","#1A1A1A"}),
            new Animal("Loutre", new[]{"loutre","otter"}, new[]{"Loutre brune","#7A5233","#CDAA82"}, new[]{"Loutre chocolat","#5A3B25","#E3CBA8"}),
            new Animal("Ours", new[]{"ours","bear","teddy","nounours"}, new[]{"Ours brun","#6D4C2F","#C9A27A"}, new[]{"Ours polaire","#F4F4F2","#2A2A2A"}, new[]{"Panda","#F4F4F2","#1E1E1E"}),
            new Animal("Renard", new[]{"renard","fox"}, new[]{"Renard roux","#E3661B","#F7F3EC"}, new[]{"Renard polaire","#F4F4F2","#3A3A3A"}),
            new Animal("Lapin", new[]{"lapin","rabbit","bunny","lievre"}, new[]{"Lapin blanc","#F5F5F3","#F4B6C2"}, new[]{"Lapin gris","#9E9E9E","#F2F2F2"}, new[]{"Lapin brun","#8D6E63","#EFE4D6"}),
            new Animal("Cheval", true, new[]{"cheval","horse","poney","pony","licorne","unicorn","jument","mare","etalon","stallion"},
                new[]{"Cheval bai (marron, crins et bas noirs)","#7B4A2A","#1E1A18","#141414"}, new[]{"Cheval alezan","#A0522D","#A0522D","#2A1A10"}, new[]{"Cheval noir","#1E1A18","#1E1A18","#0E0E0E"},
                new[]{"Cheval marron clair","#B9814A","#E8D8C0","#2A1A10"}, new[]{"Cheval blanc","#F2F0EA","#E6E2DA","#3A3A3A"}, new[]{"Licorne","#F7F2FA","#F7F2FA","#C58BE0"}),
            new Animal("Lion", new[]{"lion"}, new[]{"Lion","#D9A45A","#F0DDB8","#2A1E18"}),
            new Animal("Tigre", new[]{"tigre","tiger"}, new[]{"Tigre","#E67E22","#F5F0E6","#1C1C1C","rayures"}, new[]{"Tigre blanc","#F4F2EC","#F4F2EC","#2A2A2A","rayures"}),
            new Animal("Oiseau", new[]{"oiseau","bird","perroquet","parrot","hibou","owl","chouette","aigle","eagle"}, new[]{"Plumage brun","#8D6E63","#E8DCCB"}, new[]{"Perroquet","#2E9E4F","#E53935"}, new[]{"Mésange","#3D7DD8","#F4D03F"}),
            new Animal("Poule", new[]{"poule","chicken","coq ","coqs ","rooster","poussin","chick"}, new[]{"Poule blanche","#F5F3EE","#D32F2F"}, new[]{"Poule rousse","#B5652B","#D32F2F"}, new[]{"Poussin","#F6D23C","#F08A24"}),
            new Animal("Canard", new[]{"canard","duck","caneton"}, new[]{"Canard jaune","#F7D038","#F08A24"}, new[]{"Colvert","#2E6B3A","#8D6E63"}),
            new Animal("Manchot", new[]{"pingouin","penguin","manchot"}, new[]{"Manchot","#1E1E1E","#F5F5F5"}),
            new Animal("Grenouille", new[]{"grenouille","frog","crapaud","toad"}, new[]{"Grenouille verte","#4CAF50","#D7E9B4"}, new[]{"Grenouille dorée","#E6B422","#2F2F2F"}),
            new Animal("Cochon", new[]{"cochon","pig","porc","piggy"}, new[]{"Cochon rose","#F4A6B8","#E07A93"}),
            new Animal("Vache", true, new[]{"vache","cow","taureau","bull"}, new[]{"Vache tachetée","#F5F5F3","#F5F5F3","#2B2B2B","taches"}, new[]{"Vache brune","#8B5A2B","#F2E8DA","#2B2B2B"}),
            new Animal("Mouton", true, new[]{"mouton","sheep","agneau","lamb"}, new[]{"Mouton","#F2EFE6","#2B2B2B","#2B2B2B"}),
            new Animal("Souris", new[]{"souris","mouse","rat"}, new[]{"Souris grise","#9E9E9E","#F4B6C2"}),
            new Animal("Éléphant", new[]{"elephant"}, new[]{"Éléphant","#9E9E9E","#F2F2F2"}),
            new Animal("Dragon", new[]{"dragon","dino","dinosaure","dinosaur","trex","raptor","godzilla"}, new[]{"Dragon vert","#2E7D32","#B5D334"}, new[]{"Dragon rouge","#B71C1C","#FFB300"}, new[]{"Dragon de glace","#5FA8D3","#EAF4FB"}),
            new Animal("Poisson", new[]{"poisson","fish","requin","shark","dauphin","dolphin","baleine","whale"}, new[]{"Poisson clown","#F57C00","#F5F5F5"}, new[]{"Requin / dauphin","#6E8191","#EDEFF1"}),
            new Animal("Tortue", new[]{"tortue","turtle","tortoise"}, new[]{"Tortue","#6B8E23","#8B5A2B"}),
            new Animal("Escargot", new[]{"escargot","snail"}, new[]{"Escargot","#C8A27A","#8D5A3B"}),
            new Animal("Abeille", new[]{"abeille","bee","guepe"}, new[]{"Abeille","#F6C21C","#1E1E1E"}),
        };

        /// <summary>
        /// Silhouette d'un animal à quatre pattes (pièce principale) : axe du corps vue de dessus, côté de la tête (le bout le plus haut),
        /// bout du museau (truffe) ; rayures en travers du corps et taches posées au hasard (mais toujours au même endroit).
        /// </summary>
        sealed class BeastShape
        {
            public bool[] Nose; public double Mx, My, Ax = 1, Ay, L = 1;

            public static BeastShape Of(Segmentation seg)
            {
                var b = new BeastShape();
                int n = seg.TriangleCount;
                Func<int, bool> main = t => seg.TriCluster == null || seg.TriCluster[t] == 0;
                double sw = 0, mx = 0, my = 0;
                for (int t = 0; t < n; t++) if (main(t)) { double a = seg.Area[t]; sw += a; mx += a * seg.Cen[t * 3]; my += a * seg.Cen[t * 3 + 1]; }
                if (sw <= 0) return b;
                mx /= sw; my /= sw;
                double sxx = 0, sxy = 0, syy = 0;
                for (int t = 0; t < n; t++)
                    if (main(t)) { double a = seg.Area[t], dx = seg.Cen[t * 3] - mx, dy = seg.Cen[t * 3 + 1] - my; sxx += a * dx * dx; sxy += a * dx * dy; syy += a * dy * dy; }
                double ang = 0.5 * Math.Atan2(2 * sxy, sxx - syy), ax = Math.Cos(ang), ay = Math.Sin(ang);
                double smin = double.MaxValue, smax = double.MinValue, zmin = double.MaxValue, zmax = double.MinValue;
                for (int t = 0; t < n; t++)
                    if (main(t))
                    {
                        double s = (seg.Cen[t * 3] - mx) * ax + (seg.Cen[t * 3 + 1] - my) * ay, z = seg.Cen[t * 3 + 2];
                        smin = Math.Min(smin, s); smax = Math.Max(smax, s); zmin = Math.Min(zmin, z); zmax = Math.Max(zmax, z);
                    }
                double L = smax - smin, H = zmax - zmin;
                b.Mx = mx; b.My = my; b.Ax = ax; b.Ay = ay; b.L = Math.Max(1e-3, L);
                if (L < 1e-3 || H < 1e-3) return b;
                // la tête : le bout du corps qui monte le plus haut
                double topA = zmin, topB = zmin;
                for (int t = 0; t < n; t++)
                    if (main(t))
                    {
                        double s = (seg.Cen[t * 3] - mx) * ax + (seg.Cen[t * 3 + 1] - my) * ay, z = seg.Cen[t * 3 + 2];
                        if (s > smax - 0.25 * L) topA = Math.Max(topA, z);
                        if (s < smin + 0.25 * L) topB = Math.Max(topB, z);
                    }
                if (Math.Abs(topA - topB) < 0.04 * H) return b;   // pas de tête nette (animal assis, de face…) : pas de truffe devinée
                int sign = topA > topB ? 1 : -1;
                int tip = -1; double best = double.MinValue;
                for (int t = 0; t < n; t++)
                    if (main(t) && seg.Cen[t * 3 + 2] > zmin + 0.3 * H)
                    {
                        double v = sign * ((seg.Cen[t * 3] - mx) * ax + (seg.Cen[t * 3 + 1] - my) * ay);
                        if (v > best) { best = v; tip = t; }
                    }
                if (tip < 0) return b;
                double r = 0.04 * L, r2 = r * r;
                b.Nose = new bool[n];
                for (int t = 0; t < n; t++)
                    if (main(t))
                    {
                        double dx = seg.Cen[t * 3] - seg.Cen[tip * 3], dy = seg.Cen[t * 3 + 1] - seg.Cen[tip * 3 + 1], dz = seg.Cen[t * 3 + 2] - seg.Cen[tip * 3 + 2];
                        b.Nose[t] = dx * dx + dy * dy + dz * dz < r2;
                    }
                return b;
            }

            /// <summary>Rayure : bandes en travers du corps (une quinzaine sur la longueur).</summary>
            public bool Stripe(Segmentation seg, int t)
            {
                double s = (seg.Cen[t * 3] - Mx) * Ax + (seg.Cen[t * 3 + 1] - My) * Ay;
                return Math.Sin(2 * Math.PI * s / (L / 16)) > 0.25;
            }

            /// <summary>Tache : une sur deux cases d'une grille 3D, à une place tirée au hasard dans la case.</summary>
            public bool Spot(Segmentation seg, int t)
            {
                double cs = L / 14;
                double x = seg.Cen[t * 3] / cs, y = seg.Cen[t * 3 + 1] / cs, z = seg.Cen[t * 3 + 2] / cs;
                int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y), iz = (int)Math.Floor(z);
                uint h = (uint)(ix * 73856093) ^ (uint)(iy * 19349663) ^ (uint)(iz * 83492791);
                h *= 2654435761u;
                if ((h & 1) == 0) return false;
                double cx = ix + 0.35 + 0.3 * ((h >> 8) & 255) / 255.0, cy = iy + 0.35 + 0.3 * ((h >> 16) & 255) / 255.0, cz = iz + 0.35 + 0.3 * ((h >> 24) & 255) / 255.0;
                double dx = x - cx, dy = y - cy, dz = z - cz;
                return dx * dx + dy * dy + dz * dz < 0.33 * 0.33;
            }
        }

        // ---------- objets de tous les jours, reconnus par leur nom (français ou anglais) ----------
        // Kind : uni (une couleur), libre (une couleur, au choix : variantes en plus), haut / bas (une partie au-dessus / au-dessous de Split),
        // dessus (faces tournées vers le haut, au-dessus de Split), details (grandes surfaces / petits détails), socle.
        // Look : { nom, couleur 1, [couleur 2], [couleur 3], [« taches0 » | « taches1 » | « rayures0 »] }
        sealed class Thing
        {
            public string Name, Kind; public float Split; public string[] Keys; public string[][] Looks;
            public Thing(string name, string kind, float split, string[] keys, params string[][] looks) { Name = name; Kind = kind; Split = split; Keys = keys; Looks = looks; }
        }

        static readonly Thing[] Things = {
            // fruits, légumes, gourmandises
            new Thing("Pomme", "haut", 0.9f, new[]{"pomme","apple"}, new[]{"Pomme rouge","#C62828","#5D4037"}, new[]{"Pomme verte","#7CB342","#5D4037"}, new[]{"Pomme jaune","#F2C94C","#5D4037"}),
            new Thing("Poire", "haut", 0.92f, new[]{"poire","pear"}, new[]{"Poire","#C5CA4A","#5D4037"}),
            new Thing("Banane", "uni", 0, new[]{"banane","banana"}, new[]{"Banane","#F4D03F"}, new[]{"Banane bien mûre","#E8C547"}),
            new Thing("Fraise", "haut", 0.85f, new[]{"fraise","strawberr"}, new[]{"Fraise","#D32F2F","#2E7D32","#F2E08A","taches0"}),
            new Thing("Cerise", "haut", 0.75f, new[]{"cerise","cherr"}, new[]{"Cerise","#B71C1C","#4E7D2E"}),
            new Thing("Agrume", "uni", 0, new[]{"citron","lemon","lime","mandarine","clementine","agrume","pamplemousse"}, new[]{"Citron jaune","#F4E04D"}, new[]{"Citron vert","#8BC34A"}, new[]{"Orange","#F57C00"}),
            new Thing("Ananas", "haut", 0.7f, new[]{"ananas","pineapple"}, new[]{"Ananas","#D9A42B","#2E7D32"}),
            new Thing("Carotte", "haut", 0.85f, new[]{"carotte","carrot"}, new[]{"Carotte","#EF6C00","#388E3C"}),
            new Thing("Tomate", "haut", 0.9f, new[]{"tomate","tomato"}, new[]{"Tomate","#D32F2F","#2E7D32"}),
            new Thing("Champignon", "haut", 0.5f, new[]{"champignon","mushroom","amanite","toadstool"}, new[]{"Amanite (chapeau rouge à pois blancs)","#F2EFE6","#C62828","#F5F5F5","taches1"}, new[]{"Cèpe","#EFE3C8","#7B4A2A"}),
            new Thing("Œuf", "uni", 0, new[]{"oeuf","egg"}, new[]{"Œuf blanc","#F4EFE6"}, new[]{"Œuf roux","#D9B38C"}, new[]{"Œuf de Pâques","#6FA8DC","","#F8BBD0","taches0"}),
            new Thing("Donut", "dessus", 0.45f, new[]{"donut","doughnut","beignet"}, new[]{"Donut glaçage rose","#D8A35D","#F48FB1"}, new[]{"Donut chocolat","#D8A35D","#5D4037"}),
            new Thing("Gâteau", "dessus", 0.5f, new[]{"gateau","cake","cupcake","muffin","patisserie"}, new[]{"Gâteau crème","#E8C690","#FAF3E6"}, new[]{"Gâteau chocolat","#E8C690","#5D4037"}, new[]{"Gâteau fraise","#E8C690","#F8BBD0"}),
            new Thing("Glace", "haut", 0.45f, new[]{"glace","ice cream","icecream","cornet","sorbet"}, new[]{"Cornet vanille","#D9A45B","#F7EBC9"}, new[]{"Cornet fraise","#D9A45B","#F4A6B8"}, new[]{"Cornet chocolat","#D9A45B","#6D4C41"}),
            new Thing("Sucette", "haut", 0.55f, new[]{"sucette","lollipop"}, new[]{"Sucette rouge","#F2F2F2","#E53935"}),
            new Thing("Sucre d'orge", "uni", 0, new[]{"sucre d orge","candy cane","candycane"}, new[]{"Sucre d'orge rayé","#F5F5F5","","#D32F2F","rayures0"}),
            new Thing("Pain d'épices", "details", 0, new[]{"pain d epice","gingerbread"}, new[]{"Pain d'épices, glaçage blanc","#B5651D","#F5F5F5"}),
            // maison, déco, vaisselle (couleur au choix)
            new Thing("Tasse / bol", "libre", 0, new[]{"tasse","mug","bol","bowl","teacup","coffee cup"}, new[]{"Blanc","#F4F4F2"}, new[]{"Bleu","#1F5FBF"}, new[]{"Rouge","#C62828"}),
            new Thing("Vase", "libre", 0, new[]{"vase"}, new[]{"Blanc","#F4F4F2"}, new[]{"Terre cuite","#C1693C"}, new[]{"Vert céladon","#8FB9A8"}),
            new Thing("Lampe", "libre", 0, new[]{"lampe","lamp","abat jour","lampshade","veilleuse"}, new[]{"Blanc","#F4F4F2"}, new[]{"Bois clair","#C9A27A"}),
            new Thing("Bougie", "haut", 0.92f, new[]{"bougie","candle","photophore"}, new[]{"Bougie ivoire, flamme orange","#F3EBD9","#F5A623"}),
            new Thing("Meuble", "uni", 0, new[]{"chaise","chair","table","meuble","furniture","banc","bench","tabouret","stool","etagere","shelf"}, new[]{"Bois clair","#C9A27A"}, new[]{"Bois foncé","#6B4226"}, new[]{"Blanc","#F2F2F2"}),
            new Thing("Bouteille", "haut", 0.85f, new[]{"bouteille","bottle","flacon"}, new[]{"Verre vert, bouchon liège","#2E7D32","#B98A57"}, new[]{"Verre brun","#6D4C2F","#B98A57"}),
            new Thing("Boîte", "libre", 0, new[]{"boite","box","coffret","case","etui","organizer","rangement","tiroir","drawer"}, new[]{"Noir","#1E1E1E"}, new[]{"Blanc","#F2F2F2"}, new[]{"Bois clair","#C9A27A"}),
            new Thing("Support", "libre", 0, new[]{"support","stand","holder","socle","porte "}, new[]{"Noir","#1E1E1E"}, new[]{"Blanc","#F2F2F2"}, new[]{"Gris","#7A7A7A"}),
            new Thing("Horloge", "details", 0, new[]{"horloge","clock","montre","watch","pendule"}, new[]{"Cadran blanc, aiguilles noires","#F2F2F2","#1E1E1E"}, new[]{"Bois et noir","#B98A57","#1E1E1E"}),
            new Thing("Ampoule", "bas", 0.3f, new[]{"ampoule","bulb"}, new[]{"Verre blanc, culot argent","#F4F4F2","#B8BCC2"}),
            new Thing("Cadeau", "details", 0, new[]{"cadeau","gift","present"}, new[]{"Paquet rouge, ruban doré","#C62828","#D4A017"}, new[]{"Paquet vert, ruban rouge","#2E7D32","#C62828"}),
            new Thing("Boule de Noël", "uni", 0, new[]{"boule de noel","bauble","ornament"}, new[]{"Rouge","#C62828"}, new[]{"Or","#D4A017"}, new[]{"Argent","#C0C4CA"}),
            new Thing("Cloche", "uni", 0, new[]{"cloche","bell"}, new[]{"Or","#D4A017"}, new[]{"Argent","#C0C4CA"}),
            new Thing("Ange", "uni", 0, new[]{"ange","angel"}, new[]{"Blanc","#F5F5F5"}, new[]{"Or","#D4A017"}),
            new Thing("Flocon", "uni", 0, new[]{"flocon","snowflake"}, new[]{"Blanc","#F5F5F5"}, new[]{"Bleu glacier","#A7D3F2"}),
            new Thing("Couronne de Noël", "uni", 0, new[]{"wreath","couronne de noel","couronne de l avent"}, new[]{"Vert sapin","#2E7D32"}),
            // formes et symboles
            new Thing("Étoile de mer", "uni", 0, new[]{"etoile de mer","starfish"}, new[]{"Orange","#F57C00"}, new[]{"Rouge corail","#E5533D"}),
            new Thing("Cœur", "uni", 0, new[]{"coeur","heart"}, new[]{"Rouge","#D32F2F"}, new[]{"Rose","#F06292"}),
            new Thing("Étoile", "uni", 0, new[]{"etoile","star"}, new[]{"Or","#F2C200"}, new[]{"Jaune","#F8E04A"}, new[]{"Argent","#C0C4CA"}),
            new Thing("Lune", "uni", 0, new[]{"lune","moon"}, new[]{"Lune claire","#E9E4C9"}, new[]{"Gris lunaire","#A9A9A9"}),
            new Thing("Soleil", "uni", 0, new[]{"soleil","sun "}, new[]{"Jaune","#F8C21C"}, new[]{"Orange","#F57C00"}),
            new Thing("Planète", "uni", 0, new[]{"terre","earth","globe","planete","planet","mappemonde"}, new[]{"Terre : océans bleus, continents verts","#1F5FBF","","#4C8C3A","taches0"}, new[]{"Mars","#C1440E"}),
            new Thing("Nuage", "uni", 0, new[]{"nuage","cloud"}, new[]{"Blanc","#F5F5F5"}),
            new Thing("Montagne", "haut", 0.75f, new[]{"montagne","mountain","mont "}, new[]{"Roche et neige","#7A7A7A","#F5F5F5"}),
            new Thing("Volcan", "haut", 0.8f, new[]{"volcan","volcano"}, new[]{"Roche et lave","#5D4037","#E64A19"}),
            new Thing("Pyramide", "uni", 0, new[]{"pyramide","pyramid"}, new[]{"Sable","#D9B97A"}),
            new Thing("Feuille", "uni", 0, new[]{"feuille","leaf","leaves"}, new[]{"Vert","#4C8C3A"}, new[]{"Automne","#D2691E"}),
            new Thing("Coquillage", "uni", 0, new[]{"coquillage","seashell","shell","conque"}, new[]{"Nacre","#F3E5D8"}, new[]{"Rose","#F4B6C2"}),
            // jeux, sport, objets
            new Thing("Ballon de foot", "uni", 0, new[]{"football","soccer","ballon de foot"}, new[]{"Blanc et noir","#F4F4F4","","#1E1E1E","taches0"}),
            new Thing("Ballon de basket", "uni", 0, new[]{"basketball","ballon de basket"}, new[]{"Orange","#E8641E"}),
            new Thing("Ballon", "uni", 0, new[]{"ballon","ball "}, new[]{"Rouge","#C62828"}, new[]{"Bleu","#1F5FBF"}),
            new Thing("Dé", "details", 0, new[]{"dice","d20","d6","d12","de a jouer","des a jouer","de 6","de 20"}, new[]{"Dé blanc, points noirs","#F4F4F2","#1E1E1E"}, new[]{"Dé rouge, points blancs","#C62828","#F4F4F2"}),
            new Thing("Trophée", "socle", 0, new[]{"trophee","trophy","medaille","medal","coupe du"}, new[]{"Or, socle noir","#D4A017","#1E1E1E"}, new[]{"Argent, socle noir","#C0C4CA","#1E1E1E"}),
            new Thing("Couronne", "details", 0, new[]{"couronne","crown","tiara","diademe"}, new[]{"Or et rubis","#D4A017","#C62828"}, new[]{"Argent et saphir","#C0C4CA","#1F5FBF"}),
            new Thing("Bijou", "uni", 0, new[]{"bague","ring","bijou","jewel","pendentif","pendant","collier","necklace","bracelet","boucle d oreille","earring"}, new[]{"Or","#D4A017"}, new[]{"Argent","#C0C4CA"}),
            new Thing("Clé", "uni", 0, new[]{"cle ","clef","key ","keys ","cadenas","padlock"}, new[]{"Laiton","#B5A642"}, new[]{"Argent","#C0C4CA"}),
            new Thing("Épée", "details", 0, new[]{"epee","sword","sabre","katana","dague","dagger","couteau","knife","hache","axe "}, new[]{"Lame argent, poignée brune","#B8BCC2","#5D4037"}, new[]{"Lame argent, garde dorée","#B8BCC2","#D4A017"}),
            new Thing("Bouclier", "details", 0, new[]{"bouclier","shield"}, new[]{"Métal et rouge","#8A9099","#C62828"}, new[]{"Bois et fer","#8B5A2B","#5A5F66"}),
            new Thing("Casque", "uni", 0, new[]{"casque","helmet","heaume"}, new[]{"Gris métal","#8A9099"}, new[]{"Doré","#C9A227"}),
            new Thing("Masque", "libre", 0, new[]{"masque","mask"}, new[]{"Blanc","#F4F4F2"}, new[]{"Noir","#1E1E1E"}, new[]{"Or","#D4A017"}),
            new Thing("Crâne", "details", 0, new[]{"crane","skull"}, new[]{"Os","#E8DFC8","#1E1E1E"}, new[]{"Os uni","#E8DFC8"}),
            new Thing("Os", "uni", 0, new[]{"os ","bone"}, new[]{"Os","#E8DFC8"}),
            new Thing("Fantôme", "uni", 0, new[]{"fantome","ghost"}, new[]{"Blanc","#F5F5F5"}, new[]{"Vert phosphorescent","#CDEFC4"}),
            new Thing("Robot", "details", 0, new[]{"robot","mecha","droid","android","cyborg"}, new[]{"Gris métal, détails noirs","#8A9099","#1E1E1E"}, new[]{"Blanc et bleu","#F2F2F2","#1F5FBF"}),
            new Thing("Avion", "details", 0, new[]{"avion","plane","airplane","aircraft","jet ","planeur","glider","hydravion"}, new[]{"Blanc et bleu","#F2F2F2","#1F5FBF"}, new[]{"Gris militaire","#7D858C","#1E1E1E"}),
            new Thing("Hélicoptère", "details", 0, new[]{"helicoptere","helicopter"}, new[]{"Rouge et noir","#C62828","#1E1E1E"}),
            new Thing("Bateau", "bas", 0.3f, new[]{"bateau","boat","ship","voilier","sailboat","navire","barque","peniche","paquebot"}, new[]{"Blanc, coque bleu marine","#F2F2F2","#1B2A4A"}, new[]{"Bois","#8B5A2B","#5D4037"}),
            new Thing("Sous-marin", "uni", 0, new[]{"sous marin","submarine"}, new[]{"Jaune","#F2C200"}, new[]{"Gris","#5A5F66"}),
            new Thing("Soucoupe volante", "haut", 0.6f, new[]{"ovni","ufo","soucoupe"}, new[]{"Argent et vert","#B8BCC2","#7CB342"}),
            new Thing("Guitare", "details", 0, new[]{"guitare","guitar","violon","violin","ukulele","basse"}, new[]{"Bois et noir","#B5651D","#1E1E1E"}),
            new Thing("Chaussure", "details", 0, new[]{"chaussure","shoe","sneaker","botte","boot","basket "}, new[]{"Blanc et noir","#F2F2F2","#1E1E1E"}, new[]{"Cuir brun","#6B4226","#2B2B2B"}),
            new Thing("Chapeau", "uni", 0, new[]{"chapeau","hat","casquette","bonnet","beret"}, new[]{"Noir","#1E1E1E"}, new[]{"Rouge","#C62828"}, new[]{"Paille","#E2C98F"}),
            new Thing("Lunettes", "uni", 0, new[]{"lunette","glasses","sunglasses"}, new[]{"Noir","#1E1E1E"}, new[]{"Écaille","#6B4226"}),
            new Thing("Pièce mécanique", "uni", 0, new[]{"engrenage","gear","vis ","screw","ecrou","nut ","boulon","bolt","roulement","bearing","piston","moteur","engine"}, new[]{"Gris métal","#8A9099"}, new[]{"Laiton","#B5A642"}, new[]{"Noir","#1E1E1E"}),
            new Thing("Brique", "uni", 0, new[]{"brique","brick","lego","duplo"}, new[]{"Rouge","#C62828"}, new[]{"Jaune","#F2C200"}, new[]{"Bleu","#1F5FBF"}),
            new Thing("Igloo", "uni", 0, new[]{"igloo"}, new[]{"Blanc","#F5F5F5"}),
            // insectes et petites bêtes
            new Thing("Coccinelle", "uni", 0, new[]{"coccinelle","ladybug","ladybird"}, new[]{"Rouge à points noirs","#D32F2F","","#1E1E1E","taches0"}),
            new Thing("Papillon", "uni", 0, new[]{"papillon","butterfly"}, new[]{"Monarque orange et noir","#F57C00","","#1E1E1E","taches0"}, new[]{"Bleu","#1F5FBF"}),
            new Thing("Araignée", "uni", 0, new[]{"araignee","spider","tarentule","scorpion"}, new[]{"Noir","#1E1E1E"}),
            new Thing("Fourmi", "uni", 0, new[]{"fourmi","ant ","ants "}, new[]{"Noir","#1E1E1E"}, new[]{"Rousse","#8B3A1A"}),
            // monuments
            new Thing("Tour Eiffel", "uni", 0, new[]{"eiffel"}, new[]{"Brun Tour Eiffel","#6B5A4A"}),
            new Thing("Statue de la Liberté", "uni", 0, new[]{"liberty","statue de la liberte"}, new[]{"Vert-de-gris","#7FB8A4"}),
        };

        static Thing FindThing(string n)
        {
            foreach (var x in Things) if (Has(n, x.Keys)) return x;
            return null;
        }

        /// <summary>Grandes surfaces de la pièce principale = couleur 0 ; petits détails et petites pièces à part = couleur 1.</summary>
        static Rule DetailsRule(Segmentation seg)
        {
            var big = new bool[seg.PatchCount];
            for (int p = 0; p < seg.PatchCount; p++) big[p] = seg.PatchArea[p] >= seg.TotalArea * 0.015;
            int mainPiece = 0; double mainA = -1;
            if (seg.ClusterArea != null) for (int p = 0; p < seg.ClusterArea.Length; p++) if (seg.ClusterArea[p] > mainA) { mainA = seg.ClusterArea[p]; mainPiece = p; }
            return t => ((seg.TriCluster == null || seg.TriCluster[t] == mainPiece) && big[seg.TriPatch[t]]) ? 0 : 1;
        }

        static List<ColorScheme> ThingSchemes(Ctx c, Segmentation seg, Thing th)
        {
            var res = new List<ColorScheme>();
            var shape = BeastShape.Of(seg);
            foreach (var look in th.Looks)
            {
                string c2 = look.Length > 2 && look[2].Length > 0 ? look[2] : null, c3 = look.Length > 3 && look[3].Length > 0 ? look[3] : null;
                string pat = look.Length > 4 ? look[4] : "";
                Rule two; string desc;
                int pc = (int)Math.Round(th.Split * 100);
                switch (th.Kind)
                {
                    case "haut": two = t => c.ZFrac(t) > th.Split ? 1 : 0; desc = "Le haut (au-dessus de " + pc + " % de la hauteur, estimé) dans la deuxième couleur."; break;
                    case "bas": two = t => c.ZFrac(t) < th.Split ? 1 : 0; desc = "Le bas (jusqu'à " + pc + " % de la hauteur, estimé) dans la deuxième couleur."; break;
                    case "dessus": two = t => c.Nz(t) > 0.5f && c.ZFrac(t) > th.Split ? 1 : 0; desc = "Le dessus dans la deuxième couleur."; break;
                    case "details": two = DetailsRule(seg); desc = "Grandes surfaces dans la première couleur, petits détails et petites pièces dans la deuxième (retouche au pinceau si besoin)."; break;
                    case "socle": two = t => seg.OnPedestal(t) ? 1 : 0; desc = "Le socle dans la deuxième couleur."; break;
                    default: two = t => 0; desc = "Une seule couleur sur tout l'objet."; break;
                }
                if (c2 == null) { two = t => 0; desc = "Une seule couleur sur tout l'objet."; }
                var names = new List<string> { look[0] }; var cols = new List<string> { look[1] };
                if (c2 != null) { names.Add(MachineStore.ColorWord(Hex(c2)[0])); cols.Add(c2); }
                Rule r = two;
                if (c3 != null)
                {
                    int acc = cols.Count, on = pat == "taches1" ? 1 : 0;
                    names.Add(MachineStore.ColorWord(Hex(c3)[0])); cols.Add(c3);
                    if (pat.StartsWith("taches")) { r = t => { int b = two(t); return b == on && shape.Spot(seg, t) ? acc : b; }; desc += " Taches dans la couleur " + (acc + 1) + "."; }
                    else if (pat == "rayures0") { r = t => { int b = two(t); return b == 0 && shape.Stripe(seg, t) ? acc : b; }; desc += " Rayures dans la couleur " + (acc + 1) + "."; }
                }
                res.Add(Make(c, look[0], desc, c2 != null || c3 != null, names.ToArray(), Hex(cols.ToArray()), r));
            }
            return res;
        }

        /// <summary>
        /// « Couleur définie logiquement » : le nom (donné ou celui du fichier), la forme (là où l'objet s'élargit : chapeau,
        /// feuillage, toit), les petits détails (porte, fenêtres), le socle, et les couleurs d'une photo de référence si on en a une.
        /// </summary>
        public static List<ColorScheme> ProposeLogical(Segmentation seg, string fileName, int[] photo, out string guess)
        {
            var c = new Ctx { S = seg, N = seg.TriangleCount };
            string n = Normalize((GivenName(fileName) ?? "") + " " + Path.GetFileNameWithoutExtension(fileName ?? ""));
            var list = new List<ColorScheme>();
            float top = TrunkTop(c);
            bool widens = top > 0.1f && top < 0.9f;
            float cut = widens ? top : 0.5f;
            Rule cap = t => c.ZFrac(t) > cut ? 1 : 0;
            Rule det = DetailsRule(seg);
            var shape = BeastShape.Of(seg);
            bool pedestal = false; for (int t = 0; t < c.N && !pedestal; t += 7) pedestal = seg.OnPedestal(t);
            bool mush = Has(n, "champignon", "mushroom", "amanite", "toadstool", "schtroumpf", "smurf", "lutin", "gnome", "fee ", "fairy", "cepe", "girolle");
            bool house = Has(n, "maison", "house", "home", "cabane", "hut", "cottage", "chalet", "village");
            bool tree = Has(n, "arbre", "tree", "sapin", "pine", "tronc", "trunk", "souche", "stump", "bonsai", "buche", "log ");
            var th = FindThing(n);
            int pc = (int)Math.Round(cut * 100);
            string where = widens ? "L'objet s'élargit vers " + pc + " % de sa hauteur : au-dessus, c'est le chapeau / le toit / le feuillage ; en dessous, le pied / le tronc / les murs."
                                  : "Pas d'élargissement net : le haut et le bas sont séparés à mi-hauteur.";
            guess = (mush ? "champignon" : tree ? "arbre / tronc" : th != null ? th.Name.ToLowerInvariant() : widens ? "forme de champignon ou d'arbre (d'après la forme)" : "objet") + (house ? ", maison" : "");

            // 1) d'après la photo de référence (si chargée) : le plus clair en bas, le plus vif en haut, le troisième pour les détails
            if (photo != null && photo.Length >= 2)
            {
                var ph = photo.OrderByDescending(q => Lum(q)).ToList();
                int light = ph[0], vivid = photo.Where(q => q != light).OrderByDescending(q => Sat(q)).First();
                var rest = photo.Where(q => q != light && q != vivid).ToList();
                if (rest.Count > 0)
                    list.Add(Make(c, "D'après ta photo : haut, bas et détails", where + " Les couleurs viennent de l'image de référence ; les petits détails prennent la troisième.", true,
                        new[] { MachineStore.ColorWord(light), MachineStore.ColorWord(vivid), MachineStore.ColorWord(rest[0]) }, new[] { light, vivid, rest[0] },
                        t => det(t) == 1 && cap(t) == 0 ? 2 : cap(t)));
                list.Add(Make(c, "D'après ta photo : haut et bas", where + " Les couleurs viennent de l'image de référence.", true,
                    new[] { MachineStore.ColorWord(light), MachineStore.ColorWord(vivid) }, new[] { light, vivid }, cap));
            }

            // 2) champignon, maison-champignon (ou forme qui s'élargit vers le haut sans autre nom)
            if (mush || (widens && !tree && th == null))
            {
                Rule spots = t => { int b = cap(t); return b == 1 && shape.Spot(seg, t) ? 2 : b; };
                if (house)
                {
                    list.Add(Make(c, "Maison-champignon : toit rouge à pois blancs, murs crème, porte et fenêtres en bois", where + " Les petits détails sous le toit (porte, fenêtres) en brun bois.", true,
                        new[] { "Crème", "Rouge", "Blanc", "Brun bois" }, Hex("#F2E6C9", "#C62828", "#F5F5F5", "#7B4A2A"), t => det(t) == 1 && cap(t) == 0 ? 3 : spots(t)));
                    list.Add(Make(c, "Maison-champignon : toit bleu, murs blancs, porte brune", where, true,
                        new[] { "Blanc", "Bleu", "Brun" }, Hex("#F4F4F2", "#2F6FD6", "#6B4226"), t => det(t) == 1 && cap(t) == 0 ? 2 : cap(t)));
                    list.Add(Make(c, "Maison-champignon : toit brun cèpe, murs beige, fenêtres jaunes (lumière)", where, true,
                        new[] { "Beige", "Brun cèpe", "Jaune" }, Hex("#E8D8B5", "#7B4A2A", "#F2C94C"), t => det(t) == 1 && cap(t) == 0 ? 2 : cap(t)));
                }
                list.Add(Make(c, "Amanite : chapeau rouge à pois blancs, pied crème", where, true, new[] { "Crème", "Rouge", "Blanc" }, Hex("#F2E6C9", "#C62828", "#F5F5F5"), spots));
                list.Add(Make(c, "Cèpe : chapeau brun, pied beige", where, true, new[] { "Beige", "Brun cèpe" }, Hex("#E8D8B5", "#7B4A2A"), cap));
                list.Add(Make(c, "Girolle : tout orangé, chapeau plus soutenu", where, true, new[] { "Orange clair", "Orange" }, Hex("#F2B45A", "#D9822B"), cap));
                list.Add(Make(c, "Champignon féerique : chapeau bleu, pied blanc", where, true, new[] { "Blanc", "Bleu" }, Hex("#F4F4F2", "#2F6FD6"), cap));
                list.Add(Make(c, "Champignon magique : chapeau violet à pois jaunes", where, true, new[] { "Crème", "Violet", "Jaune" }, Hex("#F2E6C9", "#7B3FA0", "#F2C94C"),
                    t => { int b = cap(t); return b == 1 && shape.Spot(seg, t) ? 2 : b; }));
                if (pedestal)
                    list.Add(Make(c, "Amanite sur l'herbe : socle vert", where + " Le socle en vert herbe.", true, new[] { "Crème", "Rouge", "Blanc", "Vert herbe" }, Hex("#F2E6C9", "#C62828", "#F5F5F5", "#4E8B3A"),
                        t => seg.OnPedestal(t) ? 3 : spots(t)));
            }

            // 3) arbre, tronc
            if (tree || (widens && !mush && th == null))
            {
                list.Add(Make(c, "Arbre : feuillage vert, tronc brun", where, true, new[] { "Brun tronc", "Vert feuillage" }, Hex("#6B4226", "#2E7D32"), cap));
                list.Add(Make(c, "Arbre d'automne : feuillage orangé, tronc brun", where, true, new[] { "Brun tronc", "Orange automne" }, Hex("#6B4226", "#E07B24"), cap));
                list.Add(Make(c, "Tronc coupé : écorce brune, dessus en bois clair (les cernes)", "Les faces tournées vers le haut, en haut de l'objet, en bois clair.", true,
                    new[] { "Écorce", "Bois clair" }, Hex("#5D4037", "#D9B98A"), t => c.Nz(t) > 0.7f && c.ZFrac(t) > 0.8f ? 1 : 0));
            }

            // 4) ce que Mr Duss connaît déjà par le nom
            if (th != null && !mush) list.AddRange(ThingSchemes(c, seg, th));

            // 5) rien de connu : logique générale (corps clair, détails foncés ; bas et haut)
            if (list.Count == 0)
            {
                list.Add(Make(c, "Corps crème, détails brun foncé", "Les grandes surfaces claires, les petits détails foncés pour qu'ils ressortent.", true, new[] { "Crème", "Brun foncé" }, Hex("#F2E6C9", "#4E342E"), det));
                list.Add(Make(c, "Bas foncé, haut clair", where, true, new[] { "Gris anthracite", "Blanc" }, Hex("#3A3F45", "#F4F4F2"), cap));
                list.Add(Make(c, "Corps bleu, détails blancs", "Contraste net, les détails ressortent.", true, new[] { "Bleu", "Blanc" }, Hex("#1F5FBF", "#F4F4F2"), det));
            }
            return list;
        }

        static double Sat(int rgb) { int r = (rgb >> 16) & 255, g = (rgb >> 8) & 255, b = rgb & 255; int mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)); return mx == 0 ? 0 : (mx - mn) / (double)mx; }

        // ---------- ce qu'est l'objet : nom donné par l'utilisateur, image sur l'ordinateur ou sur Internet ----------
        static string NamesFile { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MrDuss", "noms-objets.txt"); } }

        /// <summary>Ce que l'utilisateur a dit de ce modèle (« c'est quoi ? »), ou null.</summary>
        public static string GivenName(string modelFile)
        {
            try
            {
                if (modelFile == null || !File.Exists(NamesFile)) return null;
                foreach (var line in File.ReadAllLines(NamesFile, Encoding.UTF8))
                {
                    int i = line.IndexOf('\t');
                    if (i > 0 && string.Equals(line.Substring(0, i), modelFile, StringComparison.OrdinalIgnoreCase)) return line.Substring(i + 1);
                }
            }
            catch { }
            return null;
        }

        public static void SetGivenName(string modelFile, string name)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(NamesFile));
                var lines = File.Exists(NamesFile) ? File.ReadAllLines(NamesFile, Encoding.UTF8).Where(l => !l.StartsWith(modelFile + "\t", StringComparison.OrdinalIgnoreCase)).ToList() : new List<string>();
                if (!string.IsNullOrWhiteSpace(name)) lines.Add(modelFile + "\t" + name.Trim().Replace('\t', ' '));
                File.WriteAllLines(NamesFile, lines, new UTF8Encoding(false));
            }
            catch { }
        }

        /// <summary>Recherche d'une image de l'objet sur Wikipédia quand rien n'est reconnu (seuls les mots du nom sont envoyés).</summary>
        public static bool WebLookup = true;
        [ThreadStatic] public static RefImage LastImage;   // image trouvée par la dernière proposition hors ligne (à montrer)

        static readonly HashSet<string> NoiseWords = new HashSet<string>(new[] {
            "stl","3mf","obj","step","final","print","printable","printed","model","modele","remix","fixed","fix","support","supports","supportless","scale","scaled",
            "test","copy","copie","by","the","le","la","les","de","du","des","un","une","et","and","for","pour","with","avec","sans","without","mm","cm","v","ver","version",
            "new","nouveau","part","piece","pieces","parts","body","full","mini","small","big","large","grand","petit","multicolor","multicolour","color","colour","couleur","mmu","ams","hd","lowpoly","low","poly" });

        /// <summary>Les mots utiles du nom (sans chiffres, versions, « final », « remix »…), pour chercher l'objet.</summary>
        public static string SearchWords(string text)
        {
            var w = Normalize(text).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(x => x.Length >= 3 && !x.Any(char.IsDigit) && !NoiseWords.Contains(x)).Take(4);
            return string.Join(" ", w);
        }

        /// <summary>Pour la couleur logique : image gardée, image posée à côté du modèle, sinon Wikipédia (d'après le nom donné).</summary>
        public static RefImage FindRefImage(string fileName, string query, out string source) { return FindImage(fileName, query, out source); }

        /// <summary>Image de l'objet : gardée pour ce modèle, posée à côté du fichier avec un nom proche, sinon Wikipédia.</summary>
        static RefImage FindImage(string fileName, string query, out string source)
        {
            source = null;
            try
            {
                var kept = RefLibrary.Load(fileName);
                if (kept.Count > 0 && kept[0].Data != null) { source = "image gardée pour ce modèle"; return kept[0]; }
            }
            catch { }
            try
            {
                string dir = Path.GetDirectoryName(fileName);
                string stem = Normalize(Path.GetFileNameWithoutExtension(fileName));
                var words = SearchWords(Path.GetFileNameWithoutExtension(fileName)).Split(' ').Where(x => x.Length >= 4).ToList();
                if (dir != null && Directory.Exists(dir))
                    foreach (var f in Directory.GetFiles(dir).Take(400))
                    {
                        string ext = Path.GetExtension(f).ToLowerInvariant();
                        if (ext != ".jpg" && ext != ".jpeg" && ext != ".png" && ext != ".bmp" && ext != ".webp") continue;
                        string fs = Normalize(Path.GetFileNameWithoutExtension(f));
                        if (fs != stem && !words.Any(x => fs.Contains(" " + x))) continue;
                        if (new FileInfo(f).Length > 15 * 1024 * 1024) continue;
                        var jpeg = WebImages.ToJpeg(File.ReadAllBytes(f), 1024);
                        if (jpeg == null) continue;
                        source = "image « " + Path.GetFileName(f) + " » à côté du modèle";
                        return new RefImage { Data = jpeg, Caption = Path.GetFileName(f) };
                    }
            }
            catch { }
            if (!WebLookup || string.IsNullOrEmpty(query)) return null;
            string title;
            var img = WebImages.Wiki(query, out title);
            if (img != null) source = "Wikipédia : « " + title + " »";
            return img;
        }

        /// <summary>Propositions d'après les couleurs dominantes d'une image de l'objet (fond retiré).</summary>
        static List<ColorScheme> PhotoSchemes(Ctx c, Segmentation seg, RefImage img, string source)
        {
            var res = new List<ColorScheme>();
            int w, h;
            var px = WebImages.Pixels(img.Data, 256, out w, out h);
            if (px != null && w >= 20 && h >= 20)
            {
                // l'objet est presque toujours au centre de la photo : on garde le cadre central (le fond part avec les bords)
                int x0 = w / 5, y0 = h / 5, cw = w - 2 * x0, ch = h - 2 * y0;
                var crop = new int[cw * ch];
                for (int y = 0; y < ch; y++) Array.Copy(px, (y0 + y) * w + x0, crop, y * cw, cw);
                px = crop; w = cw; h = ch;
            }
            var cols = px == null ? new List<int>() : DominantColors(px, w, h, 5);
            // une couleur vive passe devant un fond terne (feuillage, ciel gris…) quand elle couvre une bonne part du centre
            if (cols.Count > 1)
            {
                Func<int, double> sat = rgb => { int r = (rgb >> 16) & 255, g = (rgb >> 8) & 255, b = rgb & 255; int mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)); return mx == 0 ? 0 : (mx - mn) / (double)mx; };
                int vivid = cols.Skip(1).Take(2).OrderByDescending(sat).First();
                if (sat(vivid) > 0.55 && sat(cols[0]) < 0.45) { cols.Remove(vivid); cols.Insert(0, vivid); }
            }
            if (cols.Count == 0) return res;
            Func<int, string> word = rgb => { string s = MachineStore.ColorWord(rgb); return s.Length > 0 ? char.ToUpper(s[0]) + s.Substring(1) : s; };
            int c0 = cols[0];
            res.Add(Make(c, word(c0) + " — comme sur l'image", "Couleur principale de l'objet sur l'image trouvée (" + source + "), sur tout l'objet.", false, new[] { word(c0) }, new[] { c0 }, t => 0));
            if (cols.Count > 1)
            {
                int c1 = cols[1];
                res.Add(Make(c, word(c0) + ", détails " + word(c1).ToLowerInvariant(), "Couleurs de l'image (" + source + ") : grandes surfaces en " + word(c0).ToLowerInvariant() +
                    ", petits détails et petites pièces en " + word(c1).ToLowerInvariant() + ".", true, new[] { word(c0), word(c1) }, new[] { c0, c1 }, DetailsRule(seg)));
                bool hasBase = false;
                for (int t = 0; t < c.N && !hasBase; t++) hasBase = seg.OnPedestal(t);
                if (hasBase)
                    res.Add(Make(c, word(c0) + ", socle " + word(c1).ToLowerInvariant(), "Couleurs de l'image (" + source + ").", false, new[] { word(c0), word(c1) }, new[] { c0, c1 }, t => seg.OnPedestal(t) ? 1 : 0));
                for (int i = 1; i < Math.Min(3, cols.Count); i++)
                {
                    int ci = cols[i];
                    res.Add(Make(c, word(ci) + " — comme sur l'image", "Autre couleur de l'image (" + source + "), sur tout l'objet.", false, new[] { word(ci) }, new[] { ci }, t => 0));
                }
            }
            return res;
        }

        static Animal FindAnimal(string n)
        {
            foreach (var a in Animals) if (Has(n, a.Keys)) return a;
            return null;
        }

        /// <summary>Propositions sans Internet, d'après le nom du fichier et la forme.</summary>
        public static List<ColorScheme> ProposeOffline(Segmentation seg, string fileName, int maxColors, out string objectGuess)
        {
            return ProposeOffline(seg, fileName, maxColors, null, false, out objectGuess);
        }

        /// <summary>Idem, avec les bobines de la machine : sans mélange, chaque partie du personnage prend la bobine qui convient à son rôle.</summary>
        public static List<ColorScheme> ProposeOffline(Segmentation seg, string fileName, int maxColors, Machine mach, bool mixing, out string objectGuess)
        {
            var c = new Ctx { S = seg, N = seg.TriangleCount };
            // ce que l'utilisateur a dit de l'objet passe avant le nom du fichier
            string given = GivenName(fileName);
            string n = Normalize((given ?? "") + " " + Path.GetFileNameWithoutExtension(fileName ?? ""));
            var list = new List<ColorScheme>();
            bool flat = SoftRenderer.PitchFor(seg.Model) >= 55;
            objectGuess = null; LastImage = null;

            if (flat && !Has(n, "litho"))
            {
                objectGuess = "Plaque / objet en relief";
                int levels; float z2;
                float zb = BaseTopZ(c, out levels, out z2);
                if (Has(n, "sapin", "arbre", "tree", "pine", "xmas", "christmas", "noel", "conifer", "epicea", "fir"))
                {
                    // sapin posé à plat : le tronc est la partie étroite à une extrémité (vue de dessus)
                    objectGuess = "Sapin à plat";
                    bool low;
                    float tr = TrunkAlong(c, 1, 0.6f, out low);
                    Rule trunk = t => { float f = seg.LocalFrac(t, 1); return (low ? f < tr : f > 1 - tr) ? 1 : 0; };
                    list.Add(Make(c, "Sapin vert, tronc brun", "Le tronc est la partie étroite au pied du sapin.", true, new[] { "Vert sapin", "Brun tronc" }, Hex("#2E7D32", "#6B4226"), trunk));
                    list.Add(Make(c, "Sapin vert, tronc brun, dessus doré", "Le dessus du relief en or pour accrocher la lumière.", true, new[] { "Vert sapin", "Brun tronc", "Or" }, Hex("#2E7D32", "#6B4226", "#D4A017"),
                        t => trunk(t) == 1 ? 1 : seg.Cen[t * 3 + 2] > seg.MaxZ - Math.Max(0.6f, (seg.MaxZ - seg.MinZ) * 0.15f) ? 2 : 0));
                    list.Add(Make(c, "Sapin blanc et rouge", "Style décoration de Noël scandinave.", true, new[] { "Blanc", "Rouge" }, Hex("#F4F4F4", "#C62828"), trunk));
                }
                Rule two = t => seg.Cen[t * 3 + 2] > zb + 0.05f ? 1 : 0;
                Rule three = t => seg.Cen[t * 3 + 2] > z2 + 0.05f ? 2 : seg.Cen[t * 3 + 2] > zb + 0.05f ? 1 : 0;
                if (levels <= 1 && list.Count == 0)
                {
                    // une seule surface (lettre, forme découpée…) sans relief au-dessus d'un fond : vraies couleurs uniques,
                    // jamais coupée à mi-hauteur (pas de noir en bas)
                    objectGuess = "Pièce d'une seule surface";
                    list.AddRange(SingleColors(c));
                }
                else
                {
                list.Add(Make(c, "Fond noir, relief blanc", "Le fond et le relief changent de couleur à la hauteur du relief : un seul changement de filament par couche.", false, new[] { "Noir", "Blanc" }, Hex("#1E1E1E", "#F4F4F4"), two));
                list.Add(Make(c, "Fond blanc, relief bleu", "Contraste doux, lisible de loin.", false, new[] { "Blanc", "Bleu" }, Hex("#F4F4F4", "#1F5FBF"), two));
                list.Add(Make(c, "Bois et noir", "Aspect panneau en bois gravé.", false, new[] { "Bois", "Noir" }, Hex("#B08355", "#1E1E1E"), two));
                if (levels >= 3 && z2 < float.MaxValue)
                    list.Add(Make(c, "Trois niveaux", "Une couleur par niveau de relief.", false, new[] { "Bleu marine", "Blanc", "Or" }, Hex("#1B2A4A", "#F4F4F4", "#D4A017"), three));
                }
            }
            else if (Has(n, "sapin", "arbre", "tree", "pine", "xmas", "christmas", "noel", "conifer", "epicea", "fir"))
            {
                objectGuess = "Sapin / arbre";
                float trunk = TrunkTop(c);
                Rule classic = t => c.ZFrac(t) < trunk ? 1 : 0;
                list.Add(Make(c, "Sapin classique", "Tronc brun, aiguilles vertes.", true, new[] { "Vert sapin", "Brun tronc" }, Hex("#2E7D32", "#6B4226"), classic));
                list.Add(Make(c, "Sapin enneigé", "Neige sur les faces tournées vers le haut.", true, new[] { "Vert foncé", "Brun tronc", "Blanc neige" }, Hex("#1B5E20", "#5D4037", "#F5F5F5"),
                    t => c.ZFrac(t) < trunk ? 1 : c.Nz(t) > 0.55f ? 2 : 0));
                list.Add(Make(c, "Sapin de Noël", "Étoile dorée au sommet.", true, new[] { "Vert sapin", "Brun tronc", "Or" }, Hex("#2E7D32", "#6B4226", "#F2B705"),
                    t => c.ZFrac(t) < trunk ? 1 : c.ZFrac(t) > 0.93f ? 2 : 0));
                list.Add(Make(c, "Sapin bleuté", "Épicéa bleu, tronc gris-brun.", true, new[] { "Vert bleuté", "Gris-brun" }, Hex("#3F6E5A", "#5B4A3F"), classic));
            }
            else if (Has(n, "tete", "visage", "portrait", "buste", "bust", "head ", "heads ", "kopf", "cabeza", "testa")
                  || Has(n, "homme", "femme", "garcon", "fille", "enfant", "man", "men", "woman", "women", "boy", "girl", "person", "people", "guy", "lady", "soldat", "soldier", "chevalier", "knight", "guerrier", "warrior", "hero", "heros", "pirate", "princesse", "princess", "prince", "roi", "king", "reine", "queen", "sorcier", "wizard", "elfe", "elf", "nain", "dwarf", "viking", "ninja", "samurai", "astronaut", "astronaute", "pere", "mere", "grand", "vieux", "vieille", "papy", "mamie", "santa", "lutin", "dobby", "poupee", "doll")
                  || IsArtwork(n)
                  || (FindAnimal(n) == null && Has(n, "figurine", "figure", "personnage", "character", "statue", "sculpt", "chibi", "funko")))
            {
                // personnage ou buste : parties repérées par la forme (cou, tête, visage vers l'avant, cheveux, vêtements, socle)
                bool bustHint = Has(n, "tete", "visage", "portrait", "buste", "bust", "head ", "heads ", "kopf", "cabeza", "testa");
                bool bald = Has(n, "dobby", "chauve", "bald", "gollum", "yoda", "alien", "goblin", "gobelin", "moine", "monk");
                var bp = BodyParts.Compute(seg, bustHint, bald);
                bool named = IsArtwork(n);
                bool material = named || Has(n, "statue", "sculpt", "marbre", "marble", "pierre", "stone", "bronze", "platre");
                objectGuess = named ? "Buste / statue d'une œuvre connue" : bp.Bust ? "Tête / buste" : "Personnage";
                // sans cou repéré (perruque ou cheveux jusqu'aux épaules…), pas de version peinte hors ligne : elle serait fausse ; Claude s'en charge
                var painted = !bp.Found ? new List<ColorScheme>() : (mach != null && !mixing) ? SpoolPersonSchemes(c, bp, mach, bald, 6) : new List<ColorScheme>();
                if (painted.Count == 0 && bp.Found) painted = TintPersonSchemes(c, bp, bald);
                if (!bp.Found) material = true;
                var mats = MaterialSchemes(c, bp);
                // buste de Néfertiti (Neues Museum, Berlin) : calcaire couvert de stuc peint — peau ocre rouge, couronne bleue
                // (bleu égyptien), bandeau doré, collier à fleurs ; les vraies couleurs d'abord, puis les marbres
                if (bp.Found && Has(n, "nefert", "nofret"))
                    list.Add(FromParts(c, bp, "Comme l'original (Néfertiti, Neues Museum)",
                        "Buste peint de Berlin : peau ocre rouge, couronne bleue (bleu égyptien), collier à fleurs vert et bleu" + (bp.Of(BodyParts.Base) > 0.003 ? ", socle noir" : "") +
                        ". Bandeau doré de la couronne, lèvres rouges et yeux : à retoucher au pinceau (or, rouge, noir).",
                        Hex("#B9754A", "#244A8C", "#3F7F6A", "#3F7F6A", "#3F7F6A", "#1E1E1E"),
                        new[] { "Peau ocre rouge", "Couronne bleue", "Collier vert", "Collier vert", "Collier vert", "Socle noir" }));
                // œuvre connue : la vraie est le plus souvent en marbre → matière d'abord ; sinon un humain peint d'abord
                if (named) { list.AddRange(mats); list.AddRange(painted); }
                else { list.AddRange(painted); list.AddRange(material ? mats : mats.Take(1)); }
            }            else if (Has(n, "bonhomme de neige", "snowman", "snow man"))
            {
                objectGuess = "Bonhomme de neige";
                list.Add(Make(c, "Bonhomme de neige", "Corps blanc, chapeau noir.", true, new[] { "Blanc", "Noir" }, Hex("#F7F7F7", "#1E1E1E"), t => c.ZFrac(t) > 0.86f ? 1 : 0));
                list.Add(Make(c, "Bonhomme et écharpe rouge", "Écharpe au niveau du cou (estimé).", true, new[] { "Blanc", "Noir", "Rouge" }, Hex("#F7F7F7", "#1E1E1E", "#C62828"),
                    t => c.ZFrac(t) > 0.86f ? 1 : (c.ZFrac(t) > 0.58f && c.ZFrac(t) < 0.66f) ? 2 : 0));
            }
            else if (Has(n, "maison", "house", "home", "chateau", "castle", "eglise", "church", "chapelle", "tour ", "tower", "building", "immeuble", "cabane", "hut", "chalet", "moulin", "mill", "phare", "lighthouse"))
            {
                objectGuess = "Bâtiment";
                Rule b = t => c.ZFrac(t) < 0.04f ? 2 : ((c.ZFrac(t) > 0.62f && c.Nz(t) > 0.25f) || c.ZFrac(t) > 0.85f) ? 1 : 0;
                list.Add(Make(c, "Toit rouge, murs crème", "Socle gris.", true, new[] { "Crème", "Rouge tuile", "Gris" }, Hex("#E9DCC0", "#A83A2A", "#6E6E6E"), b));
                list.Add(Make(c, "Toit ardoise, murs blancs", "Socle vert pelouse.", true, new[] { "Blanc", "Ardoise", "Vert" }, Hex("#F2F2F2", "#4A505A", "#5E8C3A"), b));
                list.Add(Make(c, "Chalet en bois", "Murs bois clair, toit brun foncé.", true, new[] { "Bois clair", "Brun foncé", "Gris pierre" }, Hex("#B07A45", "#4E3422", "#8A8A8A"), b));
            }
            else if (Has(n, "voiture", "car ", "cars", "auto", "truck", "camion", "vehicule", "vehicle", "tank", "char ", "bus", "train", "locomotive", "tracteur", "tractor", "jeep", "moto", "motorbike"))
            {
                objectGuess = "Véhicule";
                // pas de tranches : la carrosserie = les grandes zones de la pièce principale ; petits détails (calandre, pare-chocs, phares…)
                // et petites pièces à part (roues, rétroviseurs…) d'une autre couleur — à retoucher au pinceau, ou laisser Claude les distinguer
                var big = new bool[seg.PatchCount];
                for (int p = 0; p < seg.PatchCount; p++) big[p] = seg.PatchArea[p] >= seg.TotalArea * 0.015;
                int mainPiece = 0; double mainA = -1;
                if (seg.ClusterArea != null) for (int p = 0; p < seg.ClusterArea.Length; p++) if (seg.ClusterArea[p] > mainA) { mainA = seg.ClusterArea[p]; mainPiece = p; }
                Rule v = t => (seg.TriCluster[t] == mainPiece && big[seg.TriPatch[t]]) ? 0 : 1;
                string dd = "Carrosserie d'une couleur ; petits détails (calandre, pare-chocs, phares…) et petites pièces à part d'une autre. Retouche les phares au pinceau si besoin.";
                // voiture : vitres au-dessus de la ceinture de caisse, roues aux points de contact avec le sol (pneus noirs, jantes alu)
                string carNote = "";
                var cp = Has(n, "voiture", "car ", "cars", "auto", "jeep", "vehicule", "vehicle", "truck", "camion", "pickup", "suv", "taxi", "police") ? CarParts(seg, out carNote) : null;
                if (cp != null)
                {
                    Rule rc = t => cp[t] == 1 ? 2 : cp[t] == 2 ? 1 : cp[t] == 3 ? 3 : v(t);
                    string cd = "Vitres teintées au-dessus de la ceinture de caisse (pare-brise, lunette, vitres de côté), pneus noirs et jantes alu aux roues repérées au sol ; petits détails en noir. " + carNote;
                    foreach (var look in new[] { new[] { "Rouge", "#C62828" }, new[] { "Bleu", "#1F5FBF" }, new[] { "Blanc", "#F2F2F2" }, new[] { "Jaune", "#F2B705" }, new[] { "Gris métal", "#8A9099" }, new[] { "Noir", "#1E1E1E" } })
                        list.Add(Make(c, "Carrosserie " + look[0].ToLowerInvariant() + ", vitres teintées, pneus noirs", cd, true,
                            new[] { look[0], "Noir (pneus, détails)", "Vitres teintées", "Jantes alu" }, Hex(look[1], look[0] == "Noir" ? "#3A3A3A" : "#141414", "#2A3542", "#B8BCC2"), rc));
                }
                list.Add(Make(c, "Carrosserie rouge, détails noirs", dd, true, new[] { "Rouge", "Noir" }, Hex("#C62828", "#1A1A1A"), v));
                list.Add(Make(c, "Carrosserie orange, détails gris", dd, true, new[] { "Orange", "Gris" }, Hex("#E8641E", "#8A8A8A"), v));
                list.Add(Make(c, "Carrosserie bleue, détails gris clair", dd, true, new[] { "Bleu", "Gris clair" }, Hex("#1F5FBF", "#C8C8C8"), v));
                list.Add(Make(c, "Carrosserie blanche, détails noirs", dd, true, new[] { "Blanc", "Noir" }, Hex("#F2F2F2", "#1A1A1A"), v));
                list.Add(Make(c, "Kaki militaire", dd, true, new[] { "Kaki", "Gris foncé" }, Hex("#5B6B3A", "#2E2E2E"), v));
            }
            else if (Has(n, "fleur", "flower", "rose", "tulipe", "tulip", "tournesol", "sunflower", "marguerite", "daisy", "lys", "lily", "orchid"))
            {
                objectGuess = "Fleur";
                bool pot = Has(n, "pot", "vase", "planter");
                Rule f = t => c.ZFrac(t) > 0.70f ? 0 : (pot && c.ZFrac(t) < 0.28f) ? 2 : 1;
                list.Add(Make(c, "Fleur rouge", "Tige verte.", true, new[] { "Rouge", "Vert tige", "Terre cuite" }, Hex("#D81B3C", "#2E7D32", "#C1693C"), f));
                list.Add(Make(c, "Fleur jaune", "Tige verte.", true, new[] { "Jaune", "Vert tige", "Terre cuite" }, Hex("#FDD835", "#388E3C", "#C1693C"), f));
                list.Add(Make(c, "Fleur violette", "Tige verte.", true, new[] { "Violet", "Vert tige", "Blanc" }, Hex("#8E24AA", "#2E7D32", "#F4F4F4"), f));
            }
            else if (Has(n, "cactus", "plante", "plant", "succulent", "bonsai", "pot ", "planter", "cache pot", "jardiniere"))
            {
                objectGuess = "Plante en pot";
                float potTop = TrunkTop(c) < 0.2f ? 0.30f : TrunkTop(c);
                Rule p = t => c.ZFrac(t) < potTop ? 1 : 0;
                list.Add(Make(c, "Plante verte, pot terre cuite", "", true, new[] { "Vert", "Terre cuite" }, Hex("#4C8C3A", "#C1693C"), p));
                list.Add(Make(c, "Plante verte, pot blanc", "", true, new[] { "Vert", "Blanc" }, Hex("#3E7D32", "#F2F2F2"), p));
                list.Add(Make(c, "Cactus fleuri", "Une fleur rose au sommet.", true, new[] { "Vert cactus", "Terre cuite", "Rose" }, Hex("#4C8C3A", "#C1693C", "#F06292"), t => c.ZFrac(t) > 0.95f ? 2 : p(t)));
            }
            else if (Has(n, "citrouille", "pumpkin", "halloween", "potiron"))
            {
                objectGuess = "Citrouille";
                list.Add(Make(c, "Citrouille", "Queue verte.", true, new[] { "Orange", "Vert" }, Hex("#F57C00", "#4E7D2E"), t => c.ZFrac(t) > 0.88f ? 1 : 0));
                list.Add(Make(c, "Citrouille blanche", "", true, new[] { "Blanc cassé", "Vert" }, Hex("#EFE9DC", "#4E7D2E"), t => c.ZFrac(t) > 0.88f ? 1 : 0));
            }
            else if (Has(n, "fusee", "rocket"))
            {
                objectGuess = "Fusée";
                list.Add(Make(c, "Fusée classique", "Nez et ailerons rouges.", true, new[] { "Blanc", "Rouge" }, Hex("#F4F4F4", "#C62828"), t => (c.ZFrac(t) > 0.85f || c.ZFrac(t) < 0.18f) ? 1 : 0));
                list.Add(Make(c, "Fusée spatiale", "", true, new[] { "Gris clair", "Bleu", "Orange" }, Hex("#D9D9D9", "#1F5FBF", "#F57C00"), t => c.ZFrac(t) > 0.85f ? 1 : c.ZFrac(t) < 0.18f ? 2 : 0));
            }
            else
            {
                Animal found = FindAnimal(n);
                if (found != null)
                {
                    objectGuess = found.Name;
                    // ventre / dessous et pattes dans la 2e couleur ; truffe (bout du museau), sabots, rayures ou taches dans la 3e
                    Rule under = t => (c.ZFrac(t) < 0.10f || (c.Nz(t) < -0.35f && c.ZFrac(t) < 0.6f)) ? 1 : 0;
                    var bt = BeastShape.Of(seg);
                    Func<int, bool> hoof = t => found.Hooves && c.ZFrac(t) < 0.045f && !seg.OnPedestal(t);
                    foreach (var look in found.Looks)
                    {
                        string accent = look.Length > 3 ? look[3] : null, pat = look.Length > 4 ? look[4] : "";
                        bool sameUnder = look[1] == look[2];
                        if (accent == null)
                        {
                            list.Add(Make(c, look[0], "Dessous et pattes dans la deuxième couleur.", true, new[] { "Principale", "Secondaire" }, Hex(look[1], look[2]), under));
                            continue;
                        }
                        var parts = new List<string>();
                        if (pat == "rayures") parts.Add("rayures");
                        if (pat == "taches") parts.Add("taches");
                        if (bt.Nose != null) parts.Add("truffe (bout du museau, estimé)");
                        if (found.Hooves) parts.Add("sabots");
                        Rule r = t =>
                        {
                            if (bt.Nose != null && bt.Nose[t]) return 2;
                            if (hoof(t)) return 2;
                            int u0 = under(t);
                            if (pat == "rayures" && bt.Stripe(seg, t) && (u0 == 0 || sameUnder)) return 2;
                            if (pat == "taches" && bt.Spot(seg, t) && (u0 == 0 || sameUnder)) return 2;
                            return u0;
                        };
                        string desc = (sameUnder ? "Une couleur principale" : "Dessous et pattes dans la deuxième couleur") +
                                      (parts.Count > 0 ? " ; " + string.Join(", ", parts) + " dans la troisième." : ".") +
                                      " Les yeux se posent au pinceau en un clic (ou Claude les repère).";
                        list.Add(Make(c, look[0], desc, true,
                            new[] { "Principale", sameUnder ? "Principale (dessous)" : "Ventre / pattes", pat == "rayures" ? "Rayures, truffe" : pat == "taches" ? "Taches, truffe" : found.Hooves ? "Truffe, sabots" : "Truffe" },
                            Hex(look[1], look[2], accent), r));
                    }
                    var l0 = found.Looks[0];
                    list.Add(Make(c, found.Name + " uni", "Une seule couleur (socle plus foncé s'il y en a un).", true, new[] { "Principale", "Socle" }, Hex(l0[1], "#3A3A3A"), t => seg.OnPedestal(t) ? 1 : 0));
                }
                else
                {
                    var th = FindThing(n);
                    if (th != null)
                    {
                        objectGuess = th.Name;
                        list.AddRange(ThingSchemes(c, seg, th));
                    }
                }
            }
            bool libre = false;
            if (objectGuess != null) { var th0 = FindThing(n); libre = th0 != null && th0.Name == objectGuess && th0.Kind == "libre"; }

            // rien de reconnu : une image de l'objet (gardée pour ce modèle, à côté du fichier, ou Wikipédia avec les mots du nom)
            if (list.Count == 0 && !flat)
            {
                string src;
                var img = FindImage(fileName ?? "", SearchWords(given ?? Path.GetFileNameWithoutExtension(fileName ?? "")), out src);
                if (img != null)
                {
                    var ps = PhotoSchemes(c, seg, img, src);
                    if (ps.Count > 0) { list.AddRange(ps); objectGuess = "d'après " + src; LastImage = img; }
                }
            }

            // objets dont la couleur est un choix libre (plaque, bâtiment, véhicule, fusée, objet non reconnu) : variantes de couleur
            // en plus ; pas pour les personnages, animaux, arbres… (leurs couleurs doivent rester réalistes)
            bool free = objectGuess == "Plaque / objet en relief" || objectGuess == "Bâtiment" || objectGuess == "Véhicule" || objectGuess == "Fusée" ||
                        objectGuess == "Pièce d'une seule surface" || libre;
            if (list.Count == 0)
            {
                free = true;
                objectGuess = null;
                // objet non reconnu : teintes sobres et réalistes (jamais de découpage arbitraire en bandes ou en moitiés) ;
                // un socle d'une autre couleur seulement s'il y a vraiment un socle, sinon une seule couleur
                bool hasBase = false;
                for (int t = 0; t < c.N && !hasBase; t++) hasBase = seg.OnPedestal(t);
                if (hasBase)
                {
                    list.Add(Make(c, "Ivoire, socle noir", "Sujet ivoire, socle sombre.", false, new[] { "Ivoire", "Noir" }, Hex("#EFE8D8", "#1E1E1E"), t => seg.OnPedestal(t) ? 1 : 0));
                    list.Add(Make(c, "Pierre (statue)", "Une seule teinte, comme une sculpture.", false, new[] { "Pierre" }, Hex("#B9B4AA"), t => 0));
                    list.Add(Make(c, "Bois naturel", "Bois clair, socle bois foncé.", false, new[] { "Bois clair", "Bois foncé" }, Hex("#B98A57", "#5A3A22"), t => seg.OnPedestal(t) ? 1 : 0));
                }
                else list.AddRange(SingleColors(c));
            }
            bool painted0 = seg.Model != null && seg.Model.HasColors;
            if (painted0)
            {
                var pv = PaintedVariants(seg, maxColors, mach, mixing);
                if (pv.Count > 0) list.InsertRange(0, pv);
            }
            if (free && !painted0)
            {
                // couleur unique : seulement celles que tes bobines donnent vraiment (sinon les bobines pures et leurs mélanges prennent la place)
                if (mach != null && list.Count > 0 && list.All(s => s.Palette.Count == 1))
                {
                    var gm = mixing ? FullSpectrum.Gamut(mach) : null;
                    list.RemoveAll(s =>
                    {
                        int w = s.Palette[0] & 0xFFFFFF; double de;
                        if (gm != null && gm.Count > 0) { var r = FullSpectrum.Closest(w, gm, out de); return r != null && ColorDist(r.Rgb & 0xFFFFFF, w) > 50; }
                        return !Enumerable.Range(0, mach.Spools.Count).Any(i => mach.CanUse(i) && ColorDist(mach.Spools[i].Rgb & 0xFFFFFF, w) < 50);
                    });
                    if (list.Count == 0)
                        for (int i = 0; i < mach.Spools.Count && list.Count == 0; i++)
                            if (mach.CanUse(i))
                            {
                                string w = SpoolWord(mach.Spools[i]); w = char.ToUpper(w[0]) + w.Substring(1);
                                list.Add(Make(c, w + " — couleur unique", "Une seule couleur sur tout l'objet : la bobine " + (i + 1) + ".", false, new[] { w }, new[] { mach.Spools[i].Rgb & 0xFFFFFF }, t => 0));
                            }
                }
                list.AddRange(Recolors(seg, list, mach, mixing, MaxOffline - list.Count));
            }
            foreach (var s in list) LimitColors(s, maxColors);
            return list;
        }

        /// <summary>Une seule couleur sur toute la pièce (les autres couleurs uniques viennent ensuite, voir Recolors).</summary>
        static List<ColorScheme> SingleColors(Ctx c)
        {
            var r = new List<ColorScheme>();
            foreach (var x in new[] { new[] { "Ivoire", "#EFE8D8" }, new[] { "Rouge", "#C62828" }, new[] { "Pierre", "#B9B4AA" } })
                r.Add(Make(c, x[0] + " — couleur unique", "Une seule couleur sur tout l'objet.", false, new[] { x[0] }, Hex(x[1]), t => 0));
            return r;
        }

        static double Lum(int rgb) { return (((rgb >> 16) & 255) * 0.3 + ((rgb >> 8) & 255) * 0.59 + (rgb & 255) * 0.11) / 255.0; }

        /// <summary>
        /// Modèle déjà peint par son créateur (pare-chocs, phares, calandre… dans leurs couleurs) : on garde ses parties.
        /// D'abord ses couleurs, puis d'autres couleurs principales ; un détail qui aurait la couleur de la nouvelle couleur principale
        /// (clignotant orange sur carrosserie orange…) passe dans une teinte qui tranche.
        /// </summary>
        static List<ColorScheme> PaintedVariants(Segmentation seg, int maxColors, Machine mach, bool mixing)
        {
            var res = new List<ColorScheme>();
            var orig = FromModelColors(seg, Math.Max(2, maxColors));
            if (orig == null || orig.Palette.Count < 2) return res;
            int k = orig.Palette.Count, n = seg.TriangleCount;
            var area = new double[k];
            for (int t = 0; t < n; t++) area[orig.Labels[t]] += seg.Area[t];
            int body = 0; for (int i = 1; i < k; i++) if (area[i] > area[body]) body = i;
            Func<int, int, int> contrast = (detail, b) =>
            {
                var opts = Lum(detail) >= 0.45 ? Hex("#F2F2F2", "#B0B0B0", "#1E1E1E") : Hex("#1E1E1E", "#5A5A5A", "#F2F2F2");
                foreach (int o in opts) if (ColorDist(o, b) >= 150) return o;
                return opts[0];
            };
            Func<string, string, int[], string[], ColorScheme> build = (name, desc, pal, names) =>
            {
                var s = new ColorScheme { Name = name, Description = desc, Source = "Hors ligne", Refine = false };
                s.Palette.AddRange(pal); s.ColorNames.AddRange(names);
                s.Labels = (byte[])orig.Labels.Clone();
                return s;
            };
            var idx = new List<int>();
            if (mach != null) for (int i = 0; i < mach.Spools.Count; i++) if (mach.CanUse(i)) idx.Add(i);
            if (mach != null && !mixing && idx.Count >= 2)
            {
                // une vraie bobine pour chaque couleur ; jamais la bobine de la couleur principale pour un détail
                Func<int, int, int> nearestExcept = (rgb, except) =>
                {
                    int bi = -1; double bd = double.MaxValue;
                    foreach (int i in idx) { if (i == except) continue; double d = ColorDist(rgb, mach.Spools[i].Rgb & 0xFFFFFF); if (d < bd) { bd = d; bi = i; } }
                    return bi;
                };
                int origBody = nearestExcept(orig.Palette[body], -1);
                var bodies = new List<int> { origBody };
                bodies.AddRange(idx.Where(i => i != origBody));
                foreach (int b in bodies)
                {
                    var pal = new int[k]; var nm = new string[k];
                    for (int i = 0; i < k; i++)
                    {
                        int sp = i == body ? b : nearestExcept(orig.Palette[i], b);
                        pal[i] = mach.Spools[sp].Rgb & 0xFFFFFF;
                        nm[i] = (i == body ? "Principale : " : orig.ColorNames[i] + " d'origine → ") + (sp + 1).ToString(Inv) + " · " + SpoolWord(mach.Spools[sp]);
                    }
                    bool first = b == origBody;
                    res.Add(build(first ? "Comme le modèle d'origine (avec tes bobines)" : "Principale " + SpoolWord(mach.Spools[b]) + ", détails d'origine",
                        first ? "Les couleurs du créateur, chacune sur ta bobine la plus proche ; les détails (pare-chocs, phares, calandre…) ne prennent jamais la bobine de la couleur principale."
                              : "Même découpage que le modèle d'origine : seule la couleur principale change ; chaque détail garde une bobine différente d'elle.", pal, nm));
                }
                return res;
            }
            // machine à mélanges ou sans machine : les couleurs d'origine, puis d'autres couleurs principales
            res.Add(build("Comme le modèle d'origine", "Les couleurs du créateur, partie par partie (pare-chocs, phares, calandre…).", orig.Palette.ToArray(), orig.ColorNames.ToArray()));
            var mains = FreeColors;
            // machine à mélanges : on compare les teintes réellement obtenues (deux cibles différentes peuvent donner le même mélange)
            List<MixRecipe> gamut = (mach != null && mixing && idx.Count > 0) ? FullSpectrum.Gamut(mach) : null;
            Func<int, int> got = rgb => { if (gamut == null || gamut.Count == 0) return rgb; double de; var r = FullSpectrum.Closest(rgb, gamut, out de); return r == null ? rgb : r.Rgb & 0xFFFFFF; };
            var seenBodies = new List<int> { got(orig.Palette[body]) };
            foreach (var mm in mains)
            {
                int b = Hex(mm[1])[0];
                if (ColorDist(b, orig.Palette[body]) < 120) continue;
                int gb = got(b);
                if (seenBodies.Any(x => ColorDist(x, gb) < 60)) continue;   // même teinte obtenue qu'une variante déjà proposée
                var pal = new int[k]; var nm = new string[k];
                bool ok = true;
                for (int i = 0; i < k; i++)
                {
                    if (i == body) { pal[i] = b; nm[i] = mm[0]; continue; }
                    int d = orig.Palette[i];
                    if (ColorDist(got(d), gb) < 150)
                    {
                        int alt = -1;
                        foreach (int o in Hex("#F2F2F2", "#B0B0B0", "#1E1E1E", "#5A5A5A")) if (ColorDist(got(o), gb) >= 150) { alt = o; break; }
                        if (alt < 0) { ok = false; break; }
                        d = alt; string w = MachineStore.ColorWord(d); nm[i] = char.ToUpper(w[0]) + w.Substring(1);
                    }
                    else nm[i] = orig.ColorNames[i];
                    pal[i] = d;
                }
                if (!ok) continue;
                seenBodies.Add(gb);
                res.Add(build("Principale " + mm[0].ToLowerInvariant() + ", détails d'origine",
                    "Même découpage que le modèle d'origine : seule la couleur principale change ; un détail de la même teinte passe dans une couleur qui tranche.", pal, nm));
                if (res.Count >= MaxOffline) break;
            }
            return res;
        }

        /// <summary>Propositions hors ligne au plus (avec celles de Claude, la liste dépasse la trentaine).</summary>
        public const int MaxOffline = 28;

        /// <summary>Couleurs principales des variantes (objets à couleur libre), dans l'ordre où on les propose.</summary>
        static readonly string[][] FreeColors = {
            new[] { "Orange", "#E8641E" }, new[] { "Rouge", "#B3261E" }, new[] { "Blanc", "#F2F2F2" }, new[] { "Noir", "#1E1E1E" }, new[] { "Bleu", "#1F5FBF" },
            new[] { "Vert", "#2E5E3A" }, new[] { "Jaune", "#F2B705" }, new[] { "Bleu marine", "#1B2A4A" }, new[] { "Turquoise", "#138D90" }, new[] { "Violet", "#6A3D9A" },
            new[] { "Rose", "#E0457B" }, new[] { "Bordeaux", "#6D1A2A" }, new[] { "Gris", "#7A7A7A" }, new[] { "Beige", "#D8C3A0" }, new[] { "Marron", "#6B4226" },
            new[] { "Vert olive", "#6B7A2E" }, new[] { "Bleu ciel", "#5DA9E9" }, new[] { "Vert d'eau", "#7FB8A4" }, new[] { "Lilas", "#B39DDB" }, new[] { "Rose pâle", "#F4B6C2" },
            new[] { "Anthracite", "#3A3D42" }, new[] { "Gris clair", "#C8C8C8" }, new[] { "Or", "#C9A227" }, new[] { "Argent", "#B8BCC2" }, new[] { "Bronze", "#8C6A3F" },
            new[] { "Cuivre", "#B5652B" }, new[] { "Vert pomme", "#7CB342" }, new[] { "Corail", "#F2715A" } };

        /// <summary>
        /// Variantes de couleur d'objets à couleur libre : même découpage que les premières propositions, la couleur principale
        /// (la plus étendue) change ; un détail devenu trop proche d'elle passe en blanc, noir ou gris pour rester lisible.
        /// Avec des bobines sans mélange : une variante par bobine ; avec mélanges : on compare les teintes vraiment obtenues.
        /// </summary>
        static List<ColorScheme> Recolors(Segmentation seg, List<ColorScheme> list, Machine mach, bool mixing, int budget)
        {
            var res = new List<ColorScheme>();
            if (budget <= 0) return res;
            var bases = list.Where(s => s.Labels != null && s.Palette.Count >= 1 && s.Labels.Length == seg.TriangleCount).Take(3).ToList();
            if (bases.Count == 0) return res;
            var cands = new List<string[]>();
            if (mach != null && !mixing)
            {
                for (int i = 0; i < mach.Spools.Count; i++)
                    if (mach.CanUse(i)) { string w = SpoolWord(mach.Spools[i]); cands.Add(new[] { char.ToUpper(w[0]) + w.Substring(1), ColorExport.Hex(mach.Spools[i].Rgb & 0xFFFFFF) }); }
            }
            else cands.AddRange(FreeColors);
            List<MixRecipe> gamut = (mach != null && mixing) ? FullSpectrum.Gamut(mach) : null;
            Func<int, int> got = rgb => { if (gamut == null || gamut.Count == 0) return rgb; double de; var r = FullSpectrum.Closest(rgb, gamut, out de); return r == null ? rgb : r.Rgb & 0xFFFFFF; };
            bool allSingle = bases.All(s => s.Palette.Count == 1);
            if (allSingle && mach != null && mixing)
            {
                // couleurs uniques avec mélanges : d'abord les bobines pures, puis les couleurs que les mélanges donnent vraiment
                var pure = new List<string[]>();
                for (int i = 0; i < mach.Spools.Count; i++)
                    if (mach.CanUse(i)) { string w = SpoolWord(mach.Spools[i]); pure.Add(new[] { char.ToUpper(w[0]) + w.Substring(1), ColorExport.Hex(mach.Spools[i].Rgb & 0xFFFFFF) }); }
                cands = pure.Concat(cands.Where(x => { int w = Hex(x[1])[0]; return ColorDist(got(w), w) <= 50; })).ToList();
            }
            // couleur principale (la plus étendue) de chaque base, et celles déjà proposées
            var mainOf = new int[bases.Count];
            var seen = new List<int>();
            for (int b = 0; b < bases.Count; b++)
            {
                var area = new double[bases[b].Palette.Count];
                var lb = bases[b].Labels;
                for (int t = 0; t < lb.Length; t++) if (lb[t] < area.Length) area[lb[t]] += seg.Area[t];
                int mi = 0; for (int i = 1; i < area.Length; i++) if (area[i] > area[mi]) mi = i;
                mainOf[b] = mi;
            }
            foreach (var s in list)
                if (s.Labels != null && s.Palette.Count > 0 && s.Labels.Length == seg.TriangleCount)
                {
                    var area = new double[s.Palette.Count];
                    for (int t = 0; t < s.Labels.Length; t++) if (s.Labels[t] < area.Length) area[s.Labels[t]] += seg.Area[t];
                    int mi = 0; for (int i = 1; i < area.Length; i++) if (area[i] > area[mi]) mi = i;
                    seen.Add(got(s.Palette[mi] & 0xFFFFFF));
                }
            int k = 0;
            foreach (var cand in cands)
            {
                if (res.Count >= budget) break;
                int col = Hex(cand[1])[0], gc = got(col);
                if (seen.Any(x => ColorDist(x, gc) < 60)) continue;   // teinte (obtenue) déjà proposée
                var b0 = bases[k % bases.Count]; int main = mainOf[k % bases.Count]; k++;
                bool single = b0.Palette.Count == 1;
                var v = new ColorScheme { Name = single ? cand[0] + " — couleur unique" : cand[0] + " (comme « " + b0.Name + " »)", Source = "Hors ligne", Refine = b0.Refine, IslandFrac = b0.IslandFrac };
                v.Description = single ? "Une seule couleur sur tout l'objet : " + cand[0].ToLowerInvariant() + "."
                                       : "Même découpage que « " + b0.Name + " » ; la couleur principale passe en " + cand[0].ToLowerInvariant() + ".";
                v.Labels = (byte[])b0.Labels.Clone();
                bool changed = false;
                for (int i = 0; i < b0.Palette.Count; i++)
                {
                    if (i == main) { v.Palette.Add(col); v.ColorNames.Add(cand[0]); continue; }
                    int d = b0.Palette[i] & 0xFFFFFF;
                    string nm = i < b0.ColorNames.Count ? b0.ColorNames[i] : MachineStore.ColorWord(d);
                    if (ColorDist(got(d), gc) < 110)
                    {
                        foreach (int o in Hex("#F2F2F2", "#1E1E1E", "#8A8A8A"))
                            if (ColorDist(got(o), gc) >= 150) { d = o; string w = MachineStore.ColorWord(o); nm = char.ToUpper(w[0]) + w.Substring(1); changed = true; break; }
                    }
                    v.Palette.Add(d); v.ColorNames.Add(nm);
                }
                if (changed) v.Description += " Un détail trop proche passe dans une couleur qui tranche.";
                seen.Add(gc);
                res.Add(v);
            }
            return res;
        }

        /// <summary>
        /// Proposition faite des couleurs d'origine du fichier (3MF peint ou coloré) : les teintes les plus présentes
        /// deviennent la palette, les autres rejoignent la plus proche. Null si le fichier n'a pas de couleurs.
        /// </summary>
        public static ColorScheme FromModelColors(Segmentation seg, int maxColors)
        {
            var m = seg.Model;
            if (m == null || !m.HasColors) return null;
            int n = seg.TriangleCount;
            Func<int, bool, int> key = (c, q) => q ? ((c & 0xF0F0F0) | 0x080808) : (c & 0xFFFFFF);
            bool quant = false;
            var area = new Dictionary<int, double>();
            for (int t = 0; t < n; t++) { int c = key(m.C[t], false); double a; area.TryGetValue(c, out a); area[c] = a + seg.Area[t]; }
            int distinct = area.Count;
            if (area.Count > 2048)
            {
                quant = true; area.Clear();
                for (int t = 0; t < n; t++) { int c = key(m.C[t], true); double a; area.TryGetValue(c, out a); area[c] = a + seg.Area[t]; }
            }
            var top = area.OrderByDescending(kv => kv.Value).Take(64).Select(kv => kv.Key).ToList();
            var refs = top.Select(c => new Spool(c, "")).ToList();
            var map = new Dictionary<int, int>();
            for (int i = 0; i < top.Count; i++) map[top[i]] = i;
            foreach (int c in area.Keys) if (!map.ContainsKey(c)) map[c] = MachineStore.Nearest(c, refs);
            int none = MeshModel.DefaultColor & 0xFFFFFF;
            var s = new ColorScheme { Name = "Couleurs d'origine du fichier", Source = "Fichier", Refine = false };
            foreach (int c in top)
            {
                s.Palette.Add(c);
                string nm = c == none ? "Sans couleur" : MachineStore.ColorWord(c);
                s.ColorNames.Add(char.ToUpper(nm[0]) + nm.Substring(1));
            }
            s.Labels = new byte[n];
            for (int t = 0; t < n; t++) s.Labels[t] = (byte)map[key(m.C[t], quant)];
            LimitColors(s, maxColors);
            s.Description = distinct.ToString(Inv) + " couleur(s) dans le fichier" +
                            (distinct > s.Palette.Count ? ", regroupées en " + s.Palette.Count.ToString(Inv) + " (réglage « Couleurs max »)" : "") + ".";
            return s;
        }

        /// <summary>Réduit la palette à maxColors en fusionnant les couleurs les plus proches.</summary>
        public static void LimitColors(ColorScheme s, int maxColors)
        {
            // couleurs inutilisées d'abord
            var used = new bool[s.Palette.Count];
            if (s.Labels != null) foreach (var l in s.Labels) if (l < used.Length) used[l] = true;
            while (s.Palette.Count > Math.Max(1, maxColors))
            {
                int a = -1, b = -1;
                for (int i = 0; i < s.Palette.Count; i++) if (!used[i]) { a = i; break; }
                if (a >= 0)
                {
                    b = a == 0 ? 1 : 0;   // couleur inutilisée : on la retire simplement
                }
                else
                {
                    double best = double.MaxValue;
                    for (int i = 0; i < s.Palette.Count; i++)
                        for (int j = i + 1; j < s.Palette.Count; j++)
                        {
                            double d = ColorDist(s.Palette[i], s.Palette[j]);
                            if (d < best) { best = d; a = j; b = i; }
                        }
                }
                // a disparaît au profit de b
                if (s.Labels != null)
                    for (int t = 0; t < s.Labels.Length; t++)
                    {
                        int l = s.Labels[t];
                        if (l == a) l = b;
                        if (l > a) l--;
                        s.Labels[t] = (byte)l;
                    }
                s.Palette.RemoveAt(a); if (a < s.ColorNames.Count) s.ColorNames.RemoveAt(a);
                var u2 = new List<bool>(used); u2[b] = u2[b] || used[a]; u2.RemoveAt(a); used = u2.ToArray();
            }
        }

        public static double ColorDist(int c1, int c2)
        {
            int r1 = (c1 >> 16) & 255, g1 = (c1 >> 8) & 255, b1 = c1 & 255, r2 = (c2 >> 16) & 255, g2 = (c2 >> 8) & 255, b2 = c2 & 255;
            double rm = (r1 + r2) / 2.0;
            return Math.Sqrt((2 + rm / 256) * (r1 - r2) * (r1 - r2) + 4 * (g1 - g2) * (g1 - g2) + (2 + (255 - rm) / 256) * (b1 - b2) * (b1 - b2));
        }

        // ================================================================== teintes naturelles
        /// <summary>Dans la tête (h = 0 au cou, 1 au sommet) : 1 = cheveux (haut et arrière du crâne), 0 = peau (visage, oreilles).</summary>
        static int HairOrSkin(Ctx c, int t, float h, bool bald)
        {
            if (bald) return 0;
            return (h > 0.80f || (h > 0.35f && c.Ny(t) > 0.40f) || (h > 0.55f && c.Nz(t) > 0.35f)) ? 1 : 0;
        }

        /// <summary>
        /// Hauteur relative du cou dans chaque pièce (-1 si aucun) : le niveau le plus étroit, entre lo et hi, sous une partie
        /// nettement plus large (la tête) et au-dessus d'une partie plus large (épaules).
        /// </summary>
        static float[] NeckLevels(Segmentation s, float lo, float hi)
        {
            int k = Math.Max(1, s.ClusterCount);
            const int B = 48;
            var res = new float[k];
            var mnx = new float[k * B]; var mxx = new float[k * B]; var mny = new float[k * B]; var mxy = new float[k * B]; var cnt = new int[k * B];
            for (int i = 0; i < k * B; i++) { mnx[i] = mny[i] = float.MaxValue; mxx[i] = mxy[i] = float.MinValue; }
            for (int t = 0; t < s.TriangleCount; t++)
            {
                int cl = s.TriCluster == null ? 0 : s.TriCluster[t];
                int b = Math.Min(B - 1, Math.Max(0, (int)(s.LocalFrac(t, 2) * B)));
                int i = cl * B + b;
                float x = s.Cen[t * 3], y = s.Cen[t * 3 + 1];
                if (x < mnx[i]) mnx[i] = x;
                if (x > mxx[i]) mxx[i] = x;
                if (y < mny[i]) mny[i] = y;
                if (y > mxy[i]) mxy[i] = y;
                cnt[i]++;
            }
            for (int cl = 0; cl < k; cl++)
            {
                res[cl] = -1;
                var w = new double[B];
                for (int b = 0; b < B; b++) { int i = cl * B + b; w[b] = cnt[i] < 4 ? 0 : Math.Max(mxx[i] - mnx[i], mxy[i] - mny[i]); }
                int best = -1; double bestRatio = 0;
                for (int b = Math.Max(1, (int)(B * lo)); b < Math.Min(B - 2, (int)(B * hi)); b++)
                {
                    if (w[b] <= 0) continue;
                    double above = 0, below = 0;
                    for (int q = b + 1; q < B; q++) above = Math.Max(above, w[q]);
                    for (int q = Math.Max(0, b - B / 6); q < b; q++) below = Math.Max(below, w[q]);
                    double ratio = Math.Min(above, below) / w[b];
                    if (ratio > bestRatio) { bestRatio = ratio; best = b; }
                }
                if (best >= 0 && bestRatio >= 1.25) res[cl] = (best + 0.5f) / B;
            }
            return res;
        }

        // ================================================================== personnages par parties
        /// <summary>Proposition dont chaque partie du corps (peau, cheveux, haut, bas, chaussures, socle) a sa couleur.</summary>
        static ColorScheme FromParts(Ctx c, BodyParts bp, string name, string desc, int[] roleRgb, string[] roleNames)
        {
            var used = new bool[BodyParts.Count];
            foreach (var p in bp.Part) used[p] = true;
            var pal = new List<int>(); var names = new List<string>(); var map = new int[BodyParts.Count];
            for (int q = 0; q < BodyParts.Count; q++)
            {
                if (!used[q]) { map[q] = 0; continue; }
                int i = pal.IndexOf(roleRgb[q]);
                if (i < 0) { i = pal.Count; pal.Add(roleRgb[q]); names.Add(roleNames[q]); }
                map[q] = i;
            }
            if (pal.Count == 0) { pal.Add(roleRgb[BodyParts.Top]); names.Add(roleNames[BodyParts.Top]); }
            var s = Make(c, name, desc, true, names.ToArray(), pal.ToArray(), t => map[bp.Part[t]]);
            return s;
        }

        /// <summary>Yeux (blanc, iris) et lèvres repérés sur le visage : posés par-dessus la peau.</summary>
        static void AddFace(ColorScheme s, BodyParts bp, int white, string whiteName, int iris, string irisName, int lips, string lipsName)
        {
            if (bp == null || !bp.FaceFound || bp.Feature == null) return;
            Func<int, string, int> idx = (rgb, nm) =>
            {
                if (rgb < 0) return -1;
                int i = s.Palette.IndexOf(rgb);
                if (i < 0) { i = s.Palette.Count; s.Palette.Add(rgb); s.ColorNames.Add(nm); }
                return i;
            };
            int iw = idx(white, whiteName), ii = idx(iris, irisName), il = idx(lips, lipsName);
            for (int t = 0; t < s.Labels.Length; t++)
            {
                byte f = bp.Feature[t];
                int k = f == BodyParts.EyeWhite ? iw : f == BodyParts.Iris ? ii : f == BodyParts.Lips ? il : -1;
                if (k >= 0) s.Labels[t] = (byte)k;
            }
            s.IslandFrac = 0.00002;
            s.Description = (s.Description ?? "") + " Yeux et bouche placés comme un dessinateur (nez repéré, creux des orbites et des lèvres) : retouche au pinceau si besoin.";
        }

        static int LipsOf(int skin)
        {
            int r = (skin >> 16) & 255, g = (skin >> 8) & 255, b = skin & 255;
            return ((int)(r * 0.84) << 16) | ((int)(g * 0.56) << 8) | (int)(b * 0.56);
        }

        /// <summary>
        /// Parties d'une voiture par la forme : 1 = vitres (au-dessus de la ceinture de caisse, faces ni dessus ni dessous),
        /// 2 = pneus, 3 = jantes. Les roues sont aux points de contact avec le sol, groupés le long de la voiture (avant, arrière).
        /// </summary>
        static byte[] CarParts(Segmentation seg, out string note)
        {
            note = "";
            int n = seg.TriangleCount; if (n == 0) return null;
            float x0 = float.MaxValue, y0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue, z1 = float.MinValue;
            for (int t = 0; t < n; t++)
            {
                float x = seg.Cen[t * 3], y = seg.Cen[t * 3 + 1], z = seg.Cen[t * 3 + 2];
                if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; if (z < z0) z0 = z; if (z > z1) z1 = z;
            }
            bool alongX = x1 - x0 >= y1 - y0;
            float l0 = alongX ? x0 : y0, L = alongX ? x1 - x0 : y1 - y0, w0 = alongX ? y0 : x0, W = alongX ? y1 - y0 : x1 - x0, H = z1 - z0;
            if (!(H > 0 && L > 0 && W > 0) || L < H * 1.2f) { note = "(forme pas assez allongée pour une voiture)"; return null; }
            float wc = w0 + W / 2;
            const int B = 48; var hit = new bool[B];
            for (int t = 0; t < n; t++)
                if (seg.Cen[t * 3 + 2] < z0 + 0.04f * H)
                    hit[Math.Min(B - 1, Math.Max(0, (int)(((alongX ? seg.Cen[t * 3] : seg.Cen[t * 3 + 1]) - l0) / L * B)))] = true;
            var wheels = new List<float>(); bool flatBottom = false;
            for (int i = 0; i < B; )
            {
                if (!hit[i]) { i++; continue; }
                int j = i; while (j + 1 < B && hit[j + 1]) j++;
                if (j - i + 1 > B * 0.3) flatBottom = true;
                wheels.Add(l0 + (i + j + 1) / 2f / B * L);
                i = j + 1;
            }
            float R = Math.Min(0.25f * H, 0.12f * L);
            bool hasWheels = !flatBottom && wheels.Count >= 2 && wheels.Count <= 4;
            var r = new byte[n];
            int nw = 0, nt = 0;
            for (int t = 0; t < n; t++)
            {
                float z = seg.Cen[t * 3 + 2], l = alongX ? seg.Cen[t * 3] : seg.Cen[t * 3 + 1], w = alongX ? seg.Cen[t * 3 + 1] : seg.Cen[t * 3];
                float nz = seg.Nor[t * 3 + 2], nwv = alongX ? seg.Nor[t * 3 + 1] : seg.Nor[t * 3];
                if (hasWheels && Math.Abs(w - wc) > 0.18f * W)
                {
                    bool done = false;
                    foreach (float lc in wheels)
                    {
                        float dl = l - lc, dz = z - (z0 + R), d = (float)Math.Sqrt(dl * dl + dz * dz);
                        if (d > R * 1.03f) continue;
                        r[t] = (byte)(d < 0.62f * R && Math.Abs(nwv) > 0.6f && Math.Abs(w - wc) > 0.36f * W ? 3 : 2); nt++; done = true; break;
                    }
                    if (done) continue;
                }
                if (z > z0 + 0.58f * H && Math.Abs(nz) < 0.82f && nz > -0.2f) { r[t] = 1; nw++; }
            }
            note = (hasWheels ? wheels.Count + " groupes de roues repérés au sol" : "roues non repérées (dessous plat ou roues invisibles)") + ".";
            return nw + nt > 0 ? r : null;
        }

        static string PartsHow(BodyParts bp)
        {
            if (!bp.Found) return "Le socle à part ; le reste d'une seule couleur (cou introuvable).";
            return bp.Bust
                ? "Parties repérées par la forme : cheveux au-dessus du front et à l'arrière de la tête, visage et cou couleur peau, vêtement sous le col" + (bp.Of(BodyParts.Base) > 0.003 ? ", socle à part." : ".")
                : "Parties repérées par la forme : cheveux, visage et cou, haut, pantalon, chaussures" + (bp.Of(BodyParts.Base) > 0.003 ? ", socle à part." : ".");
        }

        /// <summary>Teintes réalistes (machine à mélanges ou sans machine) : peau, cheveux, haut, bas, chaussures, socle.</summary>
        static List<ColorScheme> TintPersonSchemes(Ctx c, BodyParts bp, bool bald)
        {
            var list = new List<ColorScheme>();
            string how = PartsHow(bp);
            Action<string, string, string[], string[]> add = (name, desc, hex, nm) =>
            {
                var rgb = Hex(hex);
                if (bald) { rgb[BodyParts.Hair] = rgb[BodyParts.Skin]; nm[BodyParts.Hair] = nm[BodyParts.Skin]; }
                var sc = FromParts(c, bp, name, desc + " " + how, rgb, nm);
                // iris : bleu pour les blonds, vert pour les roux, marron sinon
                string hn = nm[BodyParts.Hair].ToLowerInvariant();
                int iris = hn.Contains("blond") ? 0x4F7FB0 : hn.Contains("roux") ? 0x5E8B5A : 0x4A2E1C;
                AddFace(sc, bp, 0xF4F1EA, "Blanc des yeux", iris, iris == 0x4F7FB0 ? "Yeux bleus" : iris == 0x5E8B5A ? "Yeux verts" : "Yeux marron", LipsOf(rgb[BodyParts.Skin]), "Lèvres");
                list.Add(sc);
            };
            add(bald ? "Peau claire · haut noir" : "Peau claire · cheveux châtains · haut noir", "Pantalon jean, chaussures brunes.",
                new[] { "#EBC2A0", "#6B4428", "#1E1E1E", "#2F4A7A", "#3A2619", "#5A3A22" }, new[] { "Peau claire", "Cheveux châtains", "Haut noir", "Jean", "Chaussures brunes", "Socle bois" });
            add(bald ? "Peau claire · gris anthracite" : "Cheveux blancs · peau claire · haut anthracite", "Personne âgée.",
                new[] { "#EBC2A0", "#EDEDEA", "#3A3A3A", "#2B2B2B", "#1E1E1E", "#1E1E1E" }, new[] { "Peau claire", "Cheveux blancs", "Haut anthracite", "Pantalon foncé", "Chaussures noires", "Socle noir" });
            add(bald ? "Peau mate · haut blanc" : "Peau mate · cheveux noirs · haut blanc", "Pantalon et chaussures noirs.",
                new[] { "#B57B52", "#1B1816", "#EFEFEF", "#1E1E1E", "#1E1E1E", "#6B4226" }, new[] { "Peau mate", "Cheveux noirs", "Haut blanc", "Pantalon noir", "Chaussures noires", "Socle marron" });
            add(bald ? "Peau très claire · bleu marine" : "Peau très claire · cheveux blonds · bleu marine", "Pantalon beige.",
                new[] { "#F3D5C0", "#D8B66C", "#1F2A44", "#C8B68E", "#5A3A22", "#1E1E1E" }, new[] { "Peau très claire", "Blond", "Haut bleu marine", "Pantalon beige", "Chaussures brunes", "Socle noir" });
            add(bald ? "Peau foncée · haut beige" : "Peau foncée · cheveux noirs · haut beige", "Pantalon anthracite.",
                new[] { "#5E3A26", "#1B1816", "#C8B68E", "#2E2E2E", "#121212", "#3A3A3A" }, new[] { "Peau foncée", "Cheveux noirs", "Haut beige", "Pantalon anthracite", "Chaussures noires", "Socle gris" });
            add(bald ? "Peau claire · vert sapin" : "Peau claire · cheveux roux · vert sapin", "Pantalon gris.",
                new[] { "#F3D5C0", "#A3461E", "#2E5E3A", "#3A3A3A", "#3A2619", "#5A3A22" }, new[] { "Peau très claire", "Roux", "Haut vert sapin", "Pantalon gris", "Chaussures brunes", "Socle bois" });
            return list;
        }

        /// <summary>Versions « matière » (statue) : tout d'une teinte, socle à part.</summary>
        static List<ColorScheme> MaterialSchemes(Ctx c, BodyParts bp)
        {
            var list = new List<ColorScheme>();
            bool hasBase = bp.Of(BodyParts.Base) > 0.003;
            Action<string, string, string, string, string, string> add = (name, desc, body, bodyName, bse, bseName) =>
            {
                var rgb = new int[BodyParts.Count]; var nm = new string[BodyParts.Count];
                int b = Hex(body)[0], s = Hex(bse)[0];
                for (int q = 0; q < BodyParts.Count; q++) { rgb[q] = q == BodyParts.Base ? s : b; nm[q] = q == BodyParts.Base ? bseName : bodyName; }
                list.Add(FromParts(c, bp, name, desc, rgb, nm));
            };
            add("Marbre blanc", "Comme une statue de musée : tout en blanc cassé" + (hasBase ? ", socle en marbre gris." : "."), "#EEEBE5", "Marbre blanc", "#BDB8AE", "Marbre gris");
            if (hasBase) add("Marbre blanc, socle noir", "Buste blanc cassé, socle noir : contraste de musée.", "#EEEBE5", "Marbre blanc", "#1E1E1E", "Socle noir");
            // giallo antico : marbre jaune de Numidie (Chemtou) des Romains, jaune pâle à doré veiné d'orange
            add("Marbre jaune", "Comme le giallo antico des Romains : jaune doré pâle" + (hasBase ? ", socle du même marbre plus foncé." : "."), "#D9BC76", "Marbre jaune", "#8F6F3E", "Marbre jaune foncé");
            add("Pierre calcaire", "Teinte sable de la pierre" + (hasBase ? ", socle plus sombre." : "."), "#D8CBB0", "Calcaire", "#8D8478", "Pierre sombre");
            add("Bronze", "Bronze patiné" + (hasBase ? " sur socle noir." : "."), "#8C6A3F", "Bronze", "#1E1E1E", "Socle noir");
            return list;
        }

        static readonly int[] SkinTones = { 0xF3D5C0, 0xEBC2A0, 0xD7A27A, 0xB57B52, 0x8D5A3A, 0x5E3A26, 0xE8D5B9, 0xF4E3D3 };
        static readonly int[] HairTones = { 0x1B1816, 0x3A2619, 0x6B4428, 0xA27B48, 0xD8B66C, 0xEADBB0, 0xA3461E, 0x9A9894, 0xEDEDEA };
        static readonly double[] HairPrior = { 0, 0, 0, 8, 10, 14, 22, 14, 14 };

        static double MinDist(int rgb, int[] tones, double[] prior)
        {
            double best = double.MaxValue;
            for (int i = 0; i < tones.Length; i++) best = Math.Min(best, ColorDist(rgb, tones[i]) + (prior == null ? 0 : prior[i]));
            return best;
        }

        static string SpoolWord(Spool sp)
        {
            string w = Regex.Replace(sp.Name ?? "", @"^\s*(PLA\+?|PETG|ABS|ASA|TPU|PA|PC|PLA[- ]?(Silk|Matte|Mat))\s+", "", RegexOptions.IgnoreCase).Trim();
            return w.Length > 0 ? w : MachineStore.ColorWord(sp.Rgb);
        }

        /// <summary>
        /// Machine sans mélange : chaque rôle prend une vraie bobine en service — la peau la plus proche d'une teinte de peau,
        /// des cheveux de couleur naturelle, des vêtements qui tranchent avec la peau, un socle sobre.
        /// </summary>
        static List<ColorScheme> SpoolPersonSchemes(Ctx c, BodyParts bp, Machine m, bool bald, int max)
        {
            var res = new List<ColorScheme>();
            var idx = new List<int>();
            for (int i = 0; i < m.Spools.Count; i++) if (m.CanUse(i)) idx.Add(i);
            if (idx.Count == 0) return res;
            bool needHair = !bald && bp.Of(BodyParts.Hair) > 0.003;
            bool needBottom = !bp.Bust && bp.Of(BodyParts.Bottom) > 0.01;
            bool needBase = bp.Of(BodyParts.Base) > 0.003;
            Func<int, int> rgbOf = i => m.Spools[i].Rgb & 0xFFFFFF;
            Func<int, double> chroma = i => { int v = rgbOf(i); int r = (v >> 16) & 255, g = (v >> 8) & 255, b = v & 255; return (Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b))) / 255.0; };
            Func<int, double> light = i => { int v = rgbOf(i); return (((v >> 16) & 255) * 0.3 + ((v >> 8) & 255) * 0.59 + (v & 255) * 0.11) / 255.0; };
            int darkest = idx.OrderBy(i => light(i)).First();
            var cands = new List<Tuple<double, int[]>>();
            var one = new List<int> { -1 };
            foreach (int s in idx)
            {
                double sk = MinDist(rgbOf(s), SkinTones, null);
                double skinCost = 1.4 * sk + (sk > 120 ? 300 : 0);
                foreach (int h in needHair ? idx : one)
                {
                    double hairCost = h < 0 ? 0 : MinDist(rgbOf(h), HairTones, HairPrior) + (h == s ? 250 : 0);
                    foreach (int top in idx)
                    {
                        double topCost = (top == s ? 300 : 0) + (needHair && top == h ? 40 : 0) - 0.12 * Math.Min(300, ColorDist(rgbOf(top), rgbOf(s)));
                        foreach (int bot in needBottom ? idx : one)
                        {
                            double botCost = bot < 0 ? 0 : (bot == s ? 300 : 0) + (bot == top ? 25 : 0);
                            foreach (int bse in needBase ? idx : one)
                            {
                                double baseCost = bse < 0 ? 0 : (bse == top ? 35 : 0) + (bse == s ? 60 : 0) + chroma(bse) * 80;
                                cands.Add(Tuple.Create(skinCost + hairCost + topCost + botCost + baseCost, new[] { s, h, top, bot, bse }));
                            }
                        }
                    }
                }
            }
            var seen = new HashSet<string>();
            foreach (var cd in cands.OrderBy(x => x.Item1))
            {
                var a = cd.Item2;
                string key = a[0] + "/" + a[1] + "/" + a[2] + "/" + a[3];
                if (!seen.Add(key)) continue;
                int s = a[0], h = a[1] < 0 ? s : a[1], top = a[2], bot = a[3] < 0 ? top : a[3], bse = a[4] < 0 ? top : a[4];
                int shoes = needBottom ? darkest : top;
                var roles = new[] { s, h, top, bot, shoes, bse };
                var rgb = roles.Select(i => rgbOf(i)).ToArray();
                Func<int, string> lab = i => (i + 1).ToString(Inv) + " · " + SpoolWord(m.Spools[i]);
                var nm = new[] { "Peau (" + lab(s) + ")", "Cheveux (" + lab(h) + ")", "Vêtement (" + lab(top) + ")", "Pantalon (" + lab(bot) + ")", "Chaussures (" + lab(shoes) + ")", "Socle (" + lab(bse) + ")" };
                string name = "Peau " + SpoolWord(m.Spools[s]) + (needHair ? " · cheveux " + SpoolWord(m.Spools[h]) : "") + " · vêtement " + SpoolWord(m.Spools[top]);
                string desc = "Avec tes bobines : peau = bobine " + lab(s) + (needHair ? ", cheveux = bobine " + lab(h) : "") + ", vêtement = bobine " + lab(top) +
                              (needBottom ? ", pantalon = bobine " + lab(bot) : "") + (needBase ? ", socle = bobine " + lab(bse) : "") + ". " + PartsHow(bp);
                var sc = FromParts(c, bp, name, desc, rgb, nm);
                if (bp.FaceFound)
                {
                    // yeux et lèvres avec les bobines : la plus blanche, la plus sombre, la plus proche d'une couleur de lèvres
                    int wi = idx.OrderByDescending(i => light(i)).First();
                    int lipT = LipsOf(rgbOf(s));
                    int li = idx.Where(i => i != s).OrderBy(i => ColorDist(rgbOf(i), lipT)).FirstOrDefault();
                    bool lipOk = idx.Count > 1 && ColorDist(rgbOf(li), lipT) < 110;
                    AddFace(sc, bp, light(wi) > 0.75 && wi != s ? rgbOf(wi) : -1, "Blanc des yeux (" + lab(wi) + ")",
                            darkest != s ? rgbOf(darkest) : -1, "Iris (" + lab(darkest) + ")", lipOk ? rgbOf(li) : -1, "Lèvres (" + lab(li) + ")");
                }
                res.Add(sc);
                if (res.Count >= max) break;
            }
            return res;
        }

        /// <summary>Teintes réalistes pour les personnages : peaux, cheveux, yeux, lèvres (et quelques matières).</summary>
        public static readonly NamedColor[] NaturalTints = {
            new NamedColor("Peau", "Peau très claire", 0xF3D5C0), new NamedColor("Peau", "Peau claire", 0xEBC2A0),
            new NamedColor("Peau", "Peau médium", 0xD7A27A), new NamedColor("Peau", "Peau mate", 0xB57B52),
            new NamedColor("Peau", "Peau brune", 0x8D5A3A), new NamedColor("Peau", "Peau foncée", 0x5E3A26),
            new NamedColor("Cheveux", "Cheveux noirs", 0x1B1816), new NamedColor("Cheveux", "Cheveux bruns", 0x3A2619),
            new NamedColor("Cheveux", "Cheveux châtains", 0x6B4428), new NamedColor("Cheveux", "Blond foncé", 0xA27B48),
            new NamedColor("Cheveux", "Blond", 0xD8B66C), new NamedColor("Cheveux", "Blond platine", 0xEADBB0),
            new NamedColor("Cheveux", "Roux", 0xA3461E), new NamedColor("Cheveux", "Gris", 0x9A9894),
            new NamedColor("Cheveux", "Cheveux blancs", 0xEDEDEA),
            new NamedColor("Visage", "Blanc des yeux", 0xF4F1EA), new NamedColor("Visage", "Yeux marron", 0x5A3A22),
            new NamedColor("Visage", "Yeux bleus", 0x4F7FB0), new NamedColor("Visage", "Yeux verts", 0x5E8B5A),
            new NamedColor("Visage", "Lèvres", 0xB8645C), new NamedColor("Visage", "Joues rosées", 0xE3A49A),
            new NamedColor("Matières", "Bois", 0xA0703F), new NamedColor("Matières", "Pierre", 0x8C8A85),
            new NamedColor("Matières", "Feuillage", 0x4A7A3A), new NamedColor("Matières", "Cuir", 0x6E4026),
        };

        /// <summary>Texte pour Claude : les teintes réalistes à utiliser pour un humain.</summary>
        public static string NaturalTintsText()
        {
            Func<string, string> grp = g => string.Join(", ", NaturalTints.Where(c => c.Group == g).Select(c => c.Name.ToLowerInvariant() + " " + ColorExport.Hex(c.Rgb)));
            return "peau : " + grp("Peau") + " ; cheveux : " + grp("Cheveux") + " ; visage : " + grp("Visage");
        }

        // ================================================================== couleurs d'une image
        /// <summary>
        /// Couleurs principales d'une image (k-moyennes en Lab), sans le fond (couleur des bords). Les plus présentes d'abord.
        /// pixels : ARGB, w × h.
        /// </summary>
        public static List<int> DominantColors(int[] pixels, int w, int h, int k)
        {
            var res = new List<int>();
            if (pixels == null || w < 2 || h < 2) return res;
            // fond : couleur la plus fréquente sur le pourtour (quantifiée)
            var border = new Dictionary<int, int>();
            Action<int> vote = p => { if (((p >> 24) & 255) < 128) return; int q = p & 0xF0F0F0; int c; border.TryGetValue(q, out c); border[q] = c + 1; };
            for (int x = 0; x < w; x++) { vote(pixels[x]); vote(pixels[(h - 1) * w + x]); }
            for (int y = 0; y < h; y++) { vote(pixels[y * w]); vote(pixels[y * w + w - 1]); }
            double[] bg = null;
            if (border.Count > 0)
            {
                var top = border.OrderByDescending(kv => kv.Value).First();
                if (top.Value > (w + h) * 0.5) bg = MachineStore.Lab(top.Key | 0x080808);   // fond uni sur plus d'un quart du pourtour
            }
            var pts = new List<double[]>();
            int step = Math.Max(1, (int)Math.Sqrt(w * h / 6000.0));
            for (int y = 0; y < h; y += step)
                for (int x = 0; x < w; x += step)
                {
                    int p = pixels[y * w + x];
                    if (((p >> 24) & 255) < 128) continue;
                    var lab = MachineStore.Lab(p & 0xFFFFFF);
                    if (bg != null && Dist(lab, bg) < 12) continue;
                    pts.Add(lab);
                }
            if (pts.Count < 10) return res;
            k = Math.Max(1, Math.Min(k, pts.Count));
            // départ : points les plus éloignés les uns des autres
            var cen = new List<double[]> { pts[pts.Count / 2] };
            while (cen.Count < k)
            {
                double best = -1; double[] far = null;
                foreach (var p in pts) { double d = cen.Min(c => Dist(p, c)); if (d > best) { best = d; far = p; } }
                if (far == null || best < 6) break;
                cen.Add(far);
            }
            var count = new int[cen.Count];
            for (int it = 0; it < 12; it++)
            {
                var sum = new double[cen.Count, 3]; count = new int[cen.Count];
                foreach (var p in pts)
                {
                    int bi = 0; double bd = double.MaxValue;
                    for (int c = 0; c < cen.Count; c++) { double d = Dist(p, cen[c]); if (d < bd) { bd = d; bi = c; } }
                    count[bi]++; for (int j = 0; j < 3; j++) sum[bi, j] += p[j];
                }
                for (int c = 0; c < cen.Count; c++)
                    if (count[c] > 0) cen[c] = new[] { sum[c, 0] / count[c], sum[c, 1] / count[c], sum[c, 2] / count[c] };
            }
            var order = Enumerable.Range(0, cen.Count).Where(c => count[c] >= pts.Count * 0.02).OrderByDescending(c => count[c]);
            foreach (int c in order) res.Add(LabToRgb(cen[c]));
            return res;
        }

        static double Dist(double[] a, double[] b)
        {
            return Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2]));
        }

        public static int LabToRgb(double[] lab)
        {
            double fy = (lab[0] + 16) / 116, fx = fy + lab[1] / 500, fz = fy - lab[2] / 200;
            Func<double, double> inv = f => f * f * f > 0.008856 ? f * f * f : (f - 16.0 / 116) / 7.787;
            double x = inv(fx) * 0.95047, y = inv(fy), z = inv(fz) * 1.08883;
            double r = 3.2406 * x - 1.5372 * y - 0.4986 * z, g = -0.9689 * x + 1.8758 * y + 0.0415 * z, b = 0.0557 * x - 0.2040 * y + 1.0570 * z;
            Func<double, int> s = v => { v = Math.Max(0, Math.Min(1, v)); v = v <= 0.0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055; return (int)Math.Round(v * 255); };
            return (s(r) << 16) | (s(g) << 8) | s(b);
        }

        /// <summary>Retire les couleurs inutilisées d'une palette libre ou mélangée (pas des bobines : couleur n° = bobine n°).</summary>
        public static void DropUnused(ColorScheme s)
        {
            if (s == null || s.Slots || s.Labels == null || s.Palette.Count == 0) return;
            var used = new bool[s.Palette.Count];
            foreach (var l in s.Labels) if (l < used.Length) used[l] = true;
            if (used.All(u => u)) return;
            var map = new byte[used.Length]; var keep = new List<int>();
            for (int i = 0; i < used.Length; i++) if (used[i]) { map[i] = (byte)keep.Count; keep.Add(i); }
            if (keep.Count == 0) return;
            Func<List<int>, List<int>> ki = l => l == null ? null : keep.Where(i => i < l.Count).Select(i => l[i]).ToList();
            s.Palette = ki(s.Palette);
            s.ColorNames = keep.Where(i => i < s.ColorNames.Count).Select(i => s.ColorNames[i]).ToList();
            s.Targets = ki(s.Targets);
            if (s.Recipes != null) s.Recipes = keep.Where(i => i < s.Recipes.Count).Select(i => s.Recipes[i]).ToList();
            if (s.Mixes != null) s.Mixes = keep.Where(i => i < s.Mixes.Count).Select(i => s.Mixes[i]).ToList();
            if (s.MixError != null) s.MixError = keep.Where(i => i < s.MixError.Count).Select(i => s.MixError[i]).ToList();
            var lab = (byte[])s.Labels.Clone();
            for (int t = 0; t < lab.Length; t++) lab[t] = lab[t] < map.Length ? map[lab[t]] : (byte)0;
            s.Labels = lab;
        }

        // ================================================================== images envoyées à Claude
        public sealed class View { public string Caption; public double Yaw, Pitch; public int Cluster = -1; }

        public static List<View> ViewsFor(Segmentation seg)
        {
            var v = new List<View>();
            bool flat = SoftRenderer.PitchFor(seg.Model) >= 55;
            // pièces posées côte à côte : gros plan sur la pièce principale si elle est petite dans la vue d'ensemble
            bool closeUp = false;
            if (seg.ClusterCount > 1)
            {
                var b = seg.ClusterBox;
                double d0 = Math.Sqrt(Sq(b[3] - b[0]) + Sq(b[4] - b[1]) + Sq(b[5] - b[2]));
                closeUp = d0 < seg.Diag * 0.6;
            }
            if (flat)
            {
                v.Add(new View { Caption = "vue de dessus", Yaw = 0, Pitch = 89 });
                v.Add(new View { Caption = "vue en biais (avant-gauche, de haut)", Yaw = 25, Pitch = 45 });
                if (closeUp) v.Add(new View { Caption = "gros plan de dessus sur la plus grande pièce", Yaw = 0, Pitch = 89, Cluster = 0 });
            }
            else if (closeUp)
            {
                v.Add(new View { Caption = "vue d'ensemble de toutes les pièces posées sur le plateau", Yaw = 25, Pitch = 35 });
                v.Add(new View { Caption = "gros plan de face (côté -Y) sur la pièce principale", Yaw = 20, Pitch = 10, Cluster = 0 });
                v.Add(new View { Caption = "gros plan de dos (côté +Y) sur la pièce principale", Yaw = 200, Pitch = 10, Cluster = 0 });
                v.Add(new View { Caption = "gros plan de profil sur la pièce principale", Yaw = 95, Pitch = 8, Cluster = 0 });
            }
            else
            {
                v.Add(new View { Caption = "vue de face (côté -Y), légèrement à gauche", Yaw = 25, Pitch = 12 });
                v.Add(new View { Caption = "vue de dos (côté +Y)", Yaw = 205, Pitch = 12 });
                v.Add(new View { Caption = "vue de profil", Yaw = 95, Pitch = 8 });
                v.Add(new View { Caption = "vue plongeante avant-droite", Yaw = -45, Pitch = 55 });
            }
            return v;
        }

        static double Sq(double x) { return x * x; }

        /// <summary>Miniature d'une mise en couleur (couleur par triangle) : vue de face, ou gros plan sur la pièce principale.</summary>
        public static int[] RenderThumb(Segmentation seg, int[] triColors, int size)
        {
            var views = ViewsFor(seg);
            bool flat = SoftRenderer.PitchFor(seg.Model) >= 55;
            var v = flat && views.Count > 1 ? views[1] : views.FirstOrDefault(x => x.Cluster >= 0) ?? views[0];
            MeshModel m = seg.Model; int[] cols = triColors;
            if (v.Cluster >= 0)
            {
                var sub = new MeshModel();
                var cl = new List<int>();
                var V = m.V;
                for (int t = 0; t < seg.TriangleCount; t++)
                    if (seg.TriCluster[t] == v.Cluster)
                    {
                        int o = t * 9;
                        sub.AddTriangle(V[o], V[o + 1], V[o + 2], V[o + 3], V[o + 4], V[o + 5], V[o + 6], V[o + 7], V[o + 8], triColors[t]);
                        cl.Add(triColors[t]);
                    }
                m = sub; cols = cl.ToArray();
            }
            return SoftRenderer.Render(m, cols, size, v.Yaw, v.Pitch, null);
        }

        public static int PatchColor(int p)
        {
            double h = (p * 0.618033988749895) % 1.0, s = 0.62, val = (p % 2 == 0) ? 0.95 : 0.72;
            int i = (int)(h * 6); double f = h * 6 - i;
            double pp = val * (1 - s), q = val * (1 - f * s), tt = val * (1 - (1 - f) * s);
            double r, g, b;
            switch (i % 6) { case 0: r = val; g = tt; b = pp; break; case 1: r = q; g = val; b = pp; break; case 2: r = pp; g = val; b = tt; break; case 3: r = pp; g = q; b = val; break; case 4: r = tt; g = pp; b = val; break; default: r = val; g = pp; b = q; break; }
            return unchecked((int)0xFF000000) | ((int)(r * 255) << 16) | ((int)(g * 255) << 8) | (int)(b * 255);
        }

        /// <summary>Rendu ombré + rendu des zones numérotées pour une vue ; visibleCount reçoit le nombre de pixels de chaque zone.</summary>
        public static void RenderView(Segmentation seg, View view, int size, out byte[] shadedPng, out byte[] zonesPng, int[] visibleCount)
        {
            var m = seg.Model;
            int n = seg.TriangleCount;
            int[] map = null;   // triangle du sous-modèle → triangle du modèle (gros plan sur une pièce)
            if (view.Cluster >= 0)
            {
                var sub = new MeshModel();
                var idx = new List<int>();
                var V = m.V;
                for (int t = 0; t < n; t++)
                    if (seg.TriCluster[t] == view.Cluster)
                    {
                        int o = t * 9;
                        sub.AddTriangle(V[o], V[o + 1], V[o + 2], V[o + 3], V[o + 4], V[o + 5], V[o + 6], V[o + 7], V[o + 8], m.C[t]);
                        idx.Add(t);
                    }
                map = idx.ToArray();
                m = sub; n = map.Length;
            }
            bool colored = seg.Model.HasColors;
            var neutral = new int[n];
            for (int t = 0; t < n; t++) neutral[t] = colored ? m.C[t] : unchecked((int)0xFFC9CDD3);
            var shaded = SoftRenderer.Render(m, neutral, size, view.Yaw, view.Pitch, null);
            var zc = new int[n];
            for (int t = 0; t < n; t++) zc[t] = PatchColor(seg.TriPatch[map == null ? t : map[t]]);
            var tri = new int[size * size];
            var zones = SoftRenderer.Render(m, zc, size, view.Yaw, view.Pitch, tri);
            if (map != null) for (int i = 0; i < tri.Length; i++) if (tri[i] >= 0) tri[i] = map[tri[i]];
            shadedPng = ToPng(shaded, size, null);

            // étiquettes : point le plus « intérieur » de chaque zone visible (transformée de distance)
            var pid = new int[size * size];
            for (int i = 0; i < pid.Length; i++) pid[i] = tri[i] < 0 ? -1 : seg.TriPatch[tri[i]];
            var dist = new int[size * size];
            const int INF = 1 << 28;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int i = y * size + x, p = pid[i];
                    bool edge = p < 0 || x == 0 || y == 0 || x == size - 1 || y == size - 1
                        || pid[i - 1] != p || pid[i + 1] != p || pid[i - size] != p || pid[i + size] != p;
                    dist[i] = edge ? 0 : INF;
                }
            for (int y = 1; y < size; y++)
                for (int x = 1; x < size - 1; x++)
                {
                    int i = y * size + x; if (dist[i] == 0) continue;
                    int d = Math.Min(Math.Min(dist[i - 1] + 3, dist[i - size] + 3), Math.Min(dist[i - size - 1] + 4, dist[i - size + 1] + 4));
                    if (d < dist[i]) dist[i] = d;
                }
            for (int y = size - 2; y >= 0; y--)
                for (int x = size - 2; x >= 1; x--)
                {
                    int i = y * size + x; if (dist[i] == 0) continue;
                    int d = Math.Min(Math.Min(dist[i + 1] + 3, dist[i + size] + 3), Math.Min(dist[i + size + 1] + 4, dist[i + size - 1] + 4));
                    if (d < dist[i]) dist[i] = d;
                }
            var bestD = new int[seg.PatchCount]; var bestI = new int[seg.PatchCount];
            for (int i = 0; i < pid.Length; i++)
            {
                int p = pid[i]; if (p < 0) continue;
                if (visibleCount != null) visibleCount[p]++;
                if (dist[i] > bestD[p]) { bestD[p] = dist[i]; bestI[p] = i; }
            }
            var labels = new List<Tuple<int, int, int>>();
            for (int p = 0; p < seg.PatchCount; p++)
                if (bestD[p] >= 9) labels.Add(Tuple.Create(p, bestI[p] % size, bestI[p] / size));
            zonesPng = ToPng(zones, size, labels);
        }

        static byte[] ToPng(int[] pix, int size, List<Tuple<int, int, int>> labels)
        {
            using (var src = SoftRenderer.ToBitmap(pix, size, size))
            using (var bmp = new Bitmap(size, size, PixelFormat.Format24bppRgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.FromArgb(0xF2, 0xF3, 0xF5));
                    g.DrawImage(src, 0, 0, size, size);
                    if (labels != null)
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                        using (var ff = new FontFamily("Arial"))
                        using (var pen = new Pen(Color.Black, 3.5f) { LineJoin = LineJoin.Round })
                        {
                            float em = Math.Max(12f, size / 42f);
                            foreach (var l in labels)
                            {
                                string txt = l.Item1.ToString(Inv);
                                using (var path = new GraphicsPath())
                                {
                                    var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                                    path.AddString(txt, ff, (int)FontStyle.Bold, em, new PointF(l.Item2, l.Item3), sf);
                                    g.DrawPath(pen, path);
                                    g.FillPath(Brushes.White, path);
                                }
                            }
                        }
                    }
                }
                using (var ms = new MemoryStream()) { bmp.Save(ms, ImageFormat.Png); return ms.ToArray(); }
            }
        }

        // ================================================================== appel à Claude
        static Dictionary<string, object> Obj(params object[] kv)
        {
            var d = new Dictionary<string, object>();
            for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
            return d;
        }

        static Dictionary<string, object> ToolSchema()
        {
            var sample = Obj("type", "object", "additionalProperties", false, "required", new[] { "image", "x", "y" },
                "description", "Où mesurer cette couleur : numéro d'une image de référence (« image n° 3 ») et point au milieu d'une partie bien éclairée " +
                               "de cette couleur (x, y de 0 à 1 depuis le coin en haut à gauche), hors reflet, ombre, contour et fond. image = 0 si aucune image ne la montre.",
                "properties", Obj("image", Obj("type", "integer"), "x", Obj("type", "number"), "y", Obj("type", "number")));
            var palette = Obj("type", "array", "description", "Couleurs de filament utilisées par cette proposition.",
                "items", Obj("type", "object", "additionalProperties", false, "required", new[] { "name", "hex", "sample" },
                    "properties", Obj("name", Obj("type", "string", "description", "Nom de la couleur en français (ex. « Vert sapin »)."),
                                      "hex", Obj("type", "string", "description", "Couleur au format #RRGGBB."),
                                      "sample", sample)));
            var assign = Obj("type", "array", "description", "Une entrée par zone : la couleur (index dans palette, à partir de 0).",
                "items", Obj("type", "object", "additionalProperties", false, "required", new[] { "zone", "color" },
                    "properties", Obj("zone", Obj("type", "integer"), "color", Obj("type", "integer"))));
            var scheme = Obj("type", "object", "additionalProperties", false, "required", new[] { "name", "category", "description", "reference", "palette", "assignments" },
                "properties", Obj("name", Obj("type", "string", "description", "Titre court en français."),
                                  "category", Obj("type", "string", "enum", new[] { "Référence", "Variante", "Bobines", "Déco" },
                                                  "description", "Référence = fidèle aux images trouvées ; Variante = autre version réaliste ; Bobines = uniquement les couleurs exactes des bobines chargées ; Déco = statue, bronze, marbre, bois…"),
                                  "description", Obj("type", "string", "description", "Une phrase en français : quelle partie reçoit quelle couleur, et d'après quelle référence."),
                                  "reference", Obj("type", "string", "description", "Adresse (URL) de la page ou de l'image qui a inspiré cette proposition, ou chaîne vide."),
                                  "palette", palette, "assignments", assign));
            return Obj("type", "object", "additionalProperties", false, "required", new[] { "object", "schemes" },
                "properties", Obj("object", Obj("type", "string", "description", "Ce que représente l'objet, en français."),
                                  "schemes", Obj("type", "array", "items", scheme)));
        }

        static string ZoneTable(Segmentation seg, List<int[]> visible)
        {
            var sb = new StringBuilder();
            double h = Math.Max(1e-6, seg.MaxZ - seg.MinZ), w = Math.Max(1e-6, seg.MaxX - seg.MinX), d = Math.Max(1e-6, seg.MaxY - seg.MinY);
            var piece = new int[seg.PatchCount];
            for (int t = seg.TriangleCount - 1; t >= 0; t--) piece[seg.TriPatch[t]] = seg.TriCluster[t];
            if (seg.ClusterCount > 1)
                sb.AppendFormat(Inv, "Le modèle est en {0} pièces séparées posées sur le plateau (pièce 0 = la plus grande). Les hauteurs ci-dessous sont celles de l'ensemble.\n", seg.ClusterCount);
            // zones du socle (sous le plateau horizontal repéré en bas de la pièce)
            var onBase = new double[seg.PatchCount];
            for (int t = 0; t < seg.TriangleCount; t++) if (OnPedestal(seg, t)) onBase[seg.TriPatch[t]] += seg.Area[t];
            if (onBase.Any(a => a > 0))
                sb.Append("Les zones marquées « SOCLE » sont probablement le socle (repéré par la forme : plateau horizontal en bas de la pièce ; vérifie sur les vues) : donne-leur une couleur de socle (marbre, pierre, bois, noir ou marron sobre), pas celle du sujet.\n");
            // parties d'un personnage repérées par la forme (cou, tête, visage vers l'avant) : indication pour chaque zone
            var bp = BodyParts.Compute(seg, false, false);
            var partOf = new int[seg.PatchCount];
            {
                var acc = new double[seg.PatchCount * BodyParts.Count];
                for (int t = 0; t < seg.TriangleCount; t++) acc[seg.TriPatch[t] * BodyParts.Count + bp.Part[t]] += seg.Area[t];
                for (int p = 0; p < seg.PatchCount; p++)
                {
                    partOf[p] = -1;
                    for (int q = 0; q < BodyParts.Count; q++) if (acc[p * BodyParts.Count + q] > seg.PatchArea[p] * 0.6) partOf[p] = q;
                }
            }
            if (bp.Found)
                sb.Append("Si c'est un personnage ou un buste : chaque zone porte entre crochets sa partie probable, repérée par la forme (cou = niveau le plus étroit sous la tête, visage = côté avant de la tête sous la ligne du front, cheveux = dessus, côtés et arrière du crâne, vêtement sous le cou). " +
                          "C'est une indication à vérifier sur les vues ; ignore-la si l'objet n'est pas un personnage. Un humain : peau naturelle sur le visage et le cou, cheveux d'une couleur naturelle, vêtements d'une autre couleur.\n");
            for (int p = 0; p < seg.PatchCount; p++)
            {
                if (seg.ClusterCount > 1) sb.AppendFormat(Inv, "[pièce {0}] ", piece[p]);
                if (onBase[p] > seg.PatchArea[p] * 0.6) sb.Append("SOCLE ");
                else if (bp.Found && partOf[p] >= 0 && partOf[p] != BodyParts.Base) sb.Append("[" + BodyParts.Names[partOf[p]] + "] ");
                double z = (seg.PatchCen[p * 3 + 2] - seg.MinZ) / h, x = (seg.PatchCen[p * 3] - seg.MinX) / w, y = (seg.PatchCen[p * 3 + 1] - seg.MinY) / d;
                var vis = new List<string>();
                for (int v = 0; v < visible.Count; v++) if (visible[v][p] > 30) vis.Add((v + 1).ToString(Inv));
                sb.AppendFormat(Inv, "zone {0}: hauteur {1:0}%, x {2:0}% (gauche→droite), y {3:0}% (avant→arrière), aire {4:0.0}%, normale moyenne ({5:0.00}, {6:0.00}, {7:0.00}), voisines [{8}], visible dans les vues [{9}]\n",
                    p, z * 100, x * 100, y * 100, seg.PatchArea[p] / seg.TotalArea * 100,
                    seg.PatchNor[p * 3], seg.PatchNor[p * 3 + 1], seg.PatchNor[p * 3 + 2],
                    string.Join(", ", seg.PatchNeighbors[p]), string.Join(", ", vis));
            }
            return sb.ToString();
        }

        public static Dictionary<string, object> BuildRequest(Segmentation seg, string fileName, int maxColors, List<Dictionary<string, object>> messagesOut, string filaments = null, List<RefImage> refs = null)
        {
            var views = ViewsFor(seg);
            var visible = new List<int[]>();
            var content = new List<object>();
            var ci = Inv;
            content.Add(Obj("type", "text", "text", string.Format(ci,
                "Fichier : « {0} ». Dimensions : {1:0.#} × {2:0.#} × {3:0.#} mm (X × Y × Z, Z vers le haut, l'avant est le côté -Y). " +
                "La surface est découpée en {4} zones numérotées de 0 à {5}. Nombre maximal de couleurs par proposition : {6}.",
                Path.GetFileName(fileName), seg.MaxX - seg.MinX, seg.MaxY - seg.MinY, seg.MaxZ - seg.MinZ, seg.PatchCount, seg.PatchCount - 1, maxColors) +
                (string.IsNullOrEmpty(filaments) ? "" : "\n" + filaments)));
            int num = 0;
            if (refs != null)
                foreach (var r in refs)
                {
                    if (r == null || r.Data == null || r.Data.Length == 0) continue;
                    r.Number = ++num;
                    content.Add(Obj("type", "text", "text", "Image de référence n° " + num.ToString(ci) + " — " + r.Caption));
                    content.Add(Obj("type", "image", "source", Obj("type", "base64", "media_type", r.MediaType, "data", Convert.ToBase64String(r.Data))));
                }
            for (int i = 0; i < views.Count; i++)
            {
                byte[] shaded, zones; var vis = new int[seg.PatchCount];
                RenderView(seg, views[i], 640, out shaded, out zones, vis);
                visible.Add(vis);
                content.Add(Obj("type", "text", "text", string.Format(ci, "Vue {0} — {1} : rendu du modèle", i + 1, views[i].Caption)));
                content.Add(Obj("type", "image", "source", Obj("type", "base64", "media_type", "image/png", "data", Convert.ToBase64String(shaded))));
                content.Add(Obj("type", "text", "text", string.Format(ci, "Vue {0} — mêmes angles, zones numérotées (couleurs arbitraires)", i + 1)));
                content.Add(Obj("type", "image", "source", Obj("type", "base64", "media_type", "image/png", "data", Convert.ToBase64String(zones))));
            }
            content.Add(Obj("type", "text", "text", "Description des zones :\n" + ZoneTable(seg, visible)));
            messagesOut.Add(Obj("role", "user", "content", content));

            string system =
                "Tu aides une personne qui imprime en 3D en plusieurs couleurs (filaments) à choisir les couleurs d'un modèle avant de l'envoyer au trancheur. " +
                "Tu reçois des rendus du modèle et les mêmes vues où la surface est découpée en zones numérotées. " +
                (seg.PartZones ? "Les zones suivent les creux et les plis du modèle : en général une zone = une partie (cheveux, visage, œil, collier, manche, tronc, feuillage, socle…). " : "") +
                "\n" +
                "1. Identifie précisément ce que représente l'objet d'après les vues (le nom du fichier est un indice fort) : espèce ou race d'animal, personnage, véhicule, objet, etc. " +
                "Si c'est le buste ou la statue d'un personnage historique, mythologique ou d'une œuvre connue (Cléopâtre, Néfertiti, César, Vénus, David…), " +
                "cherche l'œuvre réelle : ta première proposition « Référence » la reproduit telle qu'elle est (le plus souvent du marbre blanc ou de la pierre ; " +
                "certaines sont peintes, comme le buste de Néfertiti), puis propose des versions peintes logiques (peau beige ou mate, cheveux noirs, tenue blanche, bijoux or, socle sobre marron ou noir).\n" +
                "2. Recherche sérieuse sur Internet, avant toute proposition : " +
                "a) fais 3 à 6 recherches web variées, en français ET en anglais, avec le nom exact du sujet et de son œuvre ou de sa marque " +
                "(par exemple « Dobby Harry Potter », « Dobby house-elf official art », « Dobby figure painted », « Dobby fandom wiki », " +
                "« golden retriever coat colors », « Deadpool costume reference ») ; " +
                "b) lis 1 ou 2 pages de référence avec web_fetch (wiki de fans, Wikipédia, fiche officielle) pour connaître les vraies couleurs détail par détail " +
                "(yeux, peau, vêtements, accessoires) ; " +
                "c) appelle l'outil reference_image sur 4 à 8 images différentes et nettes (image officielle ou du film, personnage en pied, figurine peinte officielle, " +
                "photo produit ; de préférence l'adresse directe du fichier image, par exemple upload.wikimedia.org ou static.wikia.nocookie.net) pour VOIR les couleurs. " +
                "Ces images sont montrées à l'utilisateur, qui peut les garder pour la prochaine fois : choisis-les bien. " +
                "Les images de référence fournies dès le départ (photo de l'utilisateur, images qu'il a gardées pour ce modèle) sont déjà validées par lui : " +
                "pars d'elles, et ne cherche que ce qui manque. Base tes couleurs sur ce que tu vois, jamais sur des couleurs inventées.\n" +
                "Mesure des couleurs : chaque image porte un numéro (« image n° 3 »). Pour chaque couleur de chaque proposition, donne dans « sample » " +
                "l'image et le point (x, y de 0 à 1) où Mr Duss mesurera la vraie teinte : au milieu d'une partie bien éclairée de cette couleur, " +
                "loin des reflets, des ombres, des contours et du fond ; image 0 si aucune image ne montre cette couleur (statue, variante inventée…). " +
                "Pour les propositions « Référence », mesure chaque couleur sur l'image la plus fidèle.\n" +
                "3. Propose des mises en couleur réalistes et complètes : chaque partie de l'objet reçoit sa couleur logique, détails compris " +
                "(par exemple un chien : pelage marron, truffe noire, yeux noirs, dents blanches, langue rose ; un sapin : tronc brun, aiguilles vertes ; " +
                "un personnage : peau, cheveux, vêtements et accessoires à leurs couleurs de référence ; un véhicule : carrosserie d'une couleur, " +
                "pare-chocs (chromé, gris ou noir), phares (blanc, argent ou transparent), clignotants (orange), feux arrière (rouge), calandre, vitres et pneus " +
                "chacun à sa couleur, jamais celle de la carrosserie sauf si les images le montrent). " +
                "Ne mets jamais tout l'objet d'une seule couleur quand les images ou le modèle montrent des parties distinctes. " +
                "Ne coupe jamais l'objet en bandes, en moitiés ou en tranches arbitraires : une couleur ne change que là où la partie de l'objet change. " +
                "Un socle ou un support prend une couleur sobre et cohérente avec l'objet.\n" +
                "4. Réalisme avant tout : une tête ou un personnage humain réaliste a une peau couleur chair, des cheveux de couleur naturelle, " +
                "des yeux et des lèvres naturels. Teintes de référence : " + NaturalTintsText() + ". " +
                "N'utilise jamais de bleu, de vert, de violet ou de rouge vif pour la peau ou les cheveux, sauf si le personnage de référence " +
                "ou l'image de référence les a vraiment (Schtroumpf, Hulk, cheveux teints d'un personnage connu…). " +
                "Même logique pour les animaux (pelages naturels), le bois, la pierre, la végétation et les matières : leurs vraies couleurs. " +
                "Si une zone couvre deux parties (par exemple le front et le bas des cheveux), donne-lui la couleur de la partie la plus étendue ; " +
                "l'utilisateur retouchera au pinceau.\n" +
                "5. Si une image de référence est fournie, elle prime sur tout le reste : reproduis ses couleurs partie par partie dans la première proposition " +
                "(une photo de l'utilisateur prime aussi sur la miniature du fichier).\n" +
                "Règles : l'utilisateur veut beaucoup de choix : 20 à 30 propositions toutes différentes, rangées par catégorie : " +
                "« Référence » (1 à 3, fidèles aux images trouvées ; la toute première est la plus fidèle), " +
                "« Variante » (10 à 16 autres versions réalistes : autres robes ou races proches, autres carnations ou couleurs de cheveux naturelles, autres tenues officielles " +
                "ou réalistes, autres saisons, autres éditions ou déclinaisons connues de l'objet, autres coloris vendus dans le commerce), " +
                "« Bobines » (1 à 3 versions qui n'utilisent que les couleurs exactes des bobines chargées, avec leur code hex exact, imprimables tout de suite sans mélange ; " +
                "toujours réalistes, sinon n'en fais pas), " +
                "« Déco » (3 à 8 versions statue ou objet décoratif : bronze, marbre, bois, pierre, or et noir, céramique… ; pour un buste ou une statue, au moins 3 versions « Déco » en matière : " +
                "marbre blanc de Carrare (≈ #E8E7D7), marbre jaune façon giallo antico ou jaune de Sienne (≈ #D9BC76), bronze ou pierre calcaire, socle sobre). " +
                "Pas deux propositions presque identiques : chacune change au moins une couleur bien visible. Jamais de découpages fantaisistes ; " +
                "au plus " + maxColors.ToString(ci) + " couleurs par proposition ; chaque zone de 0 à " + (seg.PatchCount - 1).ToString(ci) +
                " reçoit exactement une couleur dans chaque proposition ; une zone peu visible prend la couleur logique d'après sa position et ses voisines ; " +
                "si une liste de filaments chargés est donnée, respecte ses consignes. " +
                "Dans la description de chaque proposition, cite en quelques mots la référence utilisée (ex. « robe fauve du golden retriever »). " +
                "Écris le nom de l'objet, les titres et les descriptions en français. Termine en appelant l'outil propose_colors une seule fois.";

            var tools = new List<object>();
            tools.Add(Obj("type", "web_search_20260318", "name", "web_search", "max_uses", 8));
            tools.Add(Obj("type", "web_fetch_20260318", "name", "web_fetch", "max_uses", 3));
            tools.Add(Obj("name", "reference_image", "description",
                "Télécharge une image de référence trouvée sur le web et te la montre avec son numéro (elle est aussi affichée à l'utilisateur). " +
                "url = adresse directe d'une image (jpg, png, webp) ou d'une page web : Mr Duss prend alors l'image principale de la page " +
                "(og:image, sinon la première grande image). why = ce que montre l'image, en quelques mots de français.",
                "strict", true, "input_schema", Obj("type", "object", "additionalProperties", false, "required", new[] { "url", "why" },
                    "properties", Obj("url", Obj("type", "string"), "why", Obj("type", "string")))));
            tools.Add(Obj("name", "propose_colors", "description", "Renvoie l'objet reconnu et les propositions de couleurs, zone par zone.",
                "strict", true, "input_schema", ToolSchema()));

            // 20 à 30 propositions zone par zone : réponse longue (≈ 800 jetons par proposition)
            return Obj("model", Model, "max_tokens", 64000, "system", system,
                "output_config", Obj("effort", "high"),
                "cache_control", Obj("type", "ephemeral"),
                "fallbacks", "default",
                "tools", tools, "messages", messagesOut);
        }

        public static AiProposal ProposeWithClaude(Segmentation seg, string fileName, int maxColors, Credentials cred, Action<string> progress, string filaments = null, List<RefImage> refs = null)
        {
            if (cred == null) throw new InvalidOperationException("Aucune clé API configurée.");
            _stop = false;
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)(3072 | 12288); }
            catch { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; }
            var json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 512 };
            var messages = new List<Dictionary<string, object>>();
            if (progress != null) progress("Préparation des vues du modèle…");
            var req = BuildRequest(seg, fileName, maxColors, messages, filaments, refs);
            var webImages = new List<RefImage>(); var searches = new List<string>(); var pagesRead = new List<string>();
            int fetches = 0;
            var usage = new AiProposal();
            for (int round = 0; round < 12; round++)
            {
                usage.Rounds = round + 1;
                if (progress != null)
                    progress(round == 0 ? "Claude analyse le modèle et cherche des images sur Internet (souvent 1 à 3 min)…"
                                        : webImages.Count > 0 ? "Claude regarde " + webImages.Count + " image(s) trouvée(s) sur Internet et prépare les propositions…"
                                                              : "Claude continue ses recherches…");
                var resp = Post(json.Serialize(req), cred, json);
                string stop = resp.ContainsKey("stop_reason") ? resp["stop_reason"] as string : null;
                var content = resp.ContainsKey("content") ? resp["content"] as object[] : null;
                var us = resp.ContainsKey("usage") ? resp["usage"] as Dictionary<string, object> : null;
                if (us != null)
                {
                    Func<string, long> num = k => { object v; return us.TryGetValue(k, out v) && v != null ? Convert.ToInt64(v, Inv) : 0; };
                    usage.InputTokens += num("input_tokens"); usage.OutputTokens += num("output_tokens");
                    usage.CacheReadTokens += num("cache_read_input_tokens"); usage.CacheWriteTokens += num("cache_creation_input_tokens");
                    object stu;
                    if (us.TryGetValue("server_tool_use", out stu) && stu is Dictionary<string, object>)
                    { object ws; if (((Dictionary<string, object>)stu).TryGetValue("web_search_requests", out ws) && ws != null) usage.WebSearchCount += Convert.ToInt32(ws, Inv); }
                }
                if (stop == "refusal") throw new InvalidOperationException("Claude a décliné cette demande. Utilise les propositions hors ligne.");
                var results = new List<object>();
                if (content != null)
                    foreach (var o in content)
                    {
                        var b = o as Dictionary<string, object>;
                        if (b == null) continue;
                        string type = b["type"] as string, name = b.ContainsKey("name") ? b["name"] as string : null;
                        if (type == "server_tool_use" && name == "web_search")
                        {
                            var inp = b["input"] as Dictionary<string, object>;
                            if (inp != null && inp.ContainsKey("query")) searches.Add(Str(inp, "query"));
                        }
                        if (type == "server_tool_use" && name == "web_fetch")
                        {
                            var inp = b["input"] as Dictionary<string, object>;
                            if (inp != null && inp.ContainsKey("url")) pagesRead.Add(Str(inp, "url"));
                            if (progress != null) progress("Claude lit une page de référence…");
                        }
                        if (type == "tool_use" && name == "propose_colors")
                        {
                            var input = b["input"] as Dictionary<string, object>;
                            // vraies teintes mesurées sur les images (celles fournies au départ puis celles trouvées)
                            var all = new List<RefImage>();
                            if (refs != null) all.AddRange(refs.Where(r => r != null && r.Number > 0));
                            all.AddRange(webImages);
                            int measured = MeasureSamples(input, all);
                            var result = ParseProposal(input, seg, maxColors);
                            result.Note = "Analyse : Claude (" + (resp.ContainsKey("model") ? resp["model"] : Model) + ")" +
                                          (measured > 0 ? " ; " + measured + " couleur(s) mesurée(s) sur les images" : "");
                            result.Measured = measured; result.PagesRead = pagesRead;
                            result.WebImages = webImages; result.Searches = searches;
                            result.RawInput = json.Serialize(b["input"]);
                            result.InputTokens = usage.InputTokens; result.OutputTokens = usage.OutputTokens;
                            result.CacheReadTokens = usage.CacheReadTokens; result.CacheWriteTokens = usage.CacheWriteTokens;
                            result.WebSearchCount = usage.WebSearchCount; result.Rounds = usage.Rounds;
                            return result;
                        }
                        if (type == "tool_use" && name == "reference_image")
                        {
                            var inp = b["input"] as Dictionary<string, object>;
                            string url = inp != null ? Str(inp, "url") : "", why = inp != null ? Str(inp, "why") : "";
                            string id = b["id"] as string;
                            if (++fetches > 12 || webImages.Count >= 8) { results.Add(Obj("type", "tool_result", "tool_use_id", id, "is_error", true, "content", "Assez d'images : propose maintenant les couleurs.")); continue; }
                            if (progress != null) progress("Téléchargement d'une image de référence : " + why + "…");
                            string err;
                            var img = WebImages.Fetch(url, out err);
                            if (img != null && webImages.Concat(refs ?? new List<RefImage>()).Any(w => w != null && w.Data != null && w.Data.SequenceEqual(img.Data)))
                            { results.Add(Obj("type", "tool_result", "tool_use_id", id, "is_error", true, "content", "Cette image est déjà dans les références : prends-en une autre.")); continue; }
                            if (img == null) { results.Add(Obj("type", "tool_result", "tool_use_id", id, "is_error", true, "content", "Image non chargée (" + err + "). Essaie une autre adresse.")); continue; }
                            img.Caption = why;
                            img.Number = (refs == null ? 0 : refs.Count(r => r != null && r.Number > 0)) + webImages.Count + 1;
                            webImages.Add(img);
                            results.Add(Obj("type", "tool_result", "tool_use_id", id, "content", new object[] {
                                Obj("type", "text", "text", "Image n° " + img.Number.ToString(Inv) + " chargée (" + img.SourceUrl + ") :"),
                                Obj("type", "image", "source", Obj("type", "base64", "media_type", img.MediaType, "data", Convert.ToBase64String(img.Data))) }));
                        }
                    }
                if (stop == "max_tokens") throw new InvalidOperationException("Réponse de Claude tronquée (limite de longueur).");
                messages.Add(Obj("role", "assistant", "content", content ?? new object[0]));
                if (results.Count > 0) { messages.Add(Obj("role", "user", "content", results)); continue; }
                if (stop != "pause_turn")
                    messages.Add(Obj("role", "user", "content", "Appelle maintenant l'outil propose_colors avec tes propositions."));
            }
            throw new InvalidOperationException("Claude n'a pas renvoyé de proposition.");
        }

        // bouton « Arrêter Claude » : coupe la requête en cours et n'en lance plus
        static volatile bool _stop;
        static volatile HttpWebRequest _live;
        public static void StopClaude()
        {
            _stop = true;
            var r = _live;
            if (r != null) try { r.Abort(); } catch { }
        }

        static Dictionary<string, object> Post(string body, Credentials cred, JavaScriptSerializer json)
        {
            int[] waits = { 0, 6000, 20000 };
            Exception last = null;
            foreach (int w in waits)
            {
                if (w > 0) System.Threading.Thread.Sleep(w);
                if (_stop) throw new OperationCanceledException("Arrêté à ta demande.");
                var rq = (HttpWebRequest)WebRequest.Create("https://api.anthropic.com/v1/messages");
                _live = rq;
                rq.Method = "POST";
                rq.ContentType = "application/json";
                rq.Timeout = 1200000; rq.ReadWriteTimeout = 1200000;   // longue réponse (20 à 30 propositions) : jusqu'à 20 min
                rq.Headers[cred.Header] = cred.Value;
                rq.Headers["anthropic-version"] = "2026-10-21";
                rq.Headers["anthropic-beta"] = "server-side-fallback-2026-07-01";
                rq.UserAgent = "MrDuss/1.0";
                var bytes = Encoding.UTF8.GetBytes(body);
                rq.ContentLength = bytes.Length;
                try
                {
                    using (var s = rq.GetRequestStream()) s.Write(bytes, 0, bytes.Length);
                    using (var r = (HttpWebResponse)rq.GetResponse())
                    using (var sr = new StreamReader(r.GetResponseStream(), Encoding.UTF8))
                        return (Dictionary<string, object>)json.DeserializeObject(sr.ReadToEnd());
                }
                catch (WebException ex)
                {
                    if (_stop) throw new OperationCanceledException("Arrêté à ta demande.");
                    var hr = ex.Response as HttpWebResponse;
                    if (hr == null) { last = new InvalidOperationException("Connexion à l'API impossible : " + ex.Message); continue; }
                    int code = (int)hr.StatusCode;
                    string msg = "";
                    try
                    {
                        using (var sr = new StreamReader(hr.GetResponseStream(), Encoding.UTF8))
                        {
                            var err = json.DeserializeObject(sr.ReadToEnd()) as Dictionary<string, object>;
                            var e = err != null && err.ContainsKey("error") ? err["error"] as Dictionary<string, object> : null;
                            if (e != null && e.ContainsKey("message")) msg = e["message"] as string;
                        }
                    }
                    catch { }
                    if (code == 401 || code == 403) throw new InvalidOperationException("Clé API refusée (" + code + ") : " + msg);
                    last = new InvalidOperationException("Erreur de l'API (" + code + ") : " + msg);
                    if (code != 429 && code != 500 && code != 502 && code != 503 && code != 529) throw last;
                }
            }
            throw last;
        }

        /// <summary>Test : lit une entrée de l'outil propose_colors (JSON) comme si elle venait de Claude.</summary>
        public static AiProposal ProposalFromToolInput(string json, Segmentation seg, int maxColors, List<RefImage> images = null)
        {
            var js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 512 };
            var input = js.DeserializeObject(json) as Dictionary<string, object>;
            int measured = images != null ? MeasureSamples(input, images) : 0;
            var r = ParseProposal(input, seg, maxColors);
            foreach (var s in r.Schemes) s.Source = "Claude (réponse simulée)";
            r.Note = "réponse simulée" + (measured > 0 ? " ; " + measured + " couleur(s) mesurée(s) sur les images" : "");
            r.Measured = measured;
            return r;
        }

        /// <summary>
        /// Couleurs mesurées sur les images de référence : pour chaque couleur dont Claude a indiqué un point de mesure
        /// (« sample » : n° d'image, x, y), la teinte réelle de l'image à cet endroit remplace celle estimée à l'œil,
        /// sauf si elle en est très loin (point mal placé). Renvoie le nombre de couleurs mesurées.
        /// </summary>
        public static int MeasureSamples(Dictionary<string, object> input, List<RefImage> images)
        {
            if (input == null || images == null || images.Count == 0) return 0;
            var schemes = input.ContainsKey("schemes") ? input["schemes"] as object[] : null;
            if (schemes == null) return 0;
            var cache = new Dictionary<string, int>();
            int count = 0;
            foreach (var so in schemes)
            {
                var sd = so as Dictionary<string, object>;
                var pal = sd != null && sd.ContainsKey("palette") ? sd["palette"] as object[] : null;
                if (pal == null) continue;
                foreach (var po in pal)
                {
                    var pd = po as Dictionary<string, object>;
                    var sm = pd != null && pd.ContainsKey("sample") ? pd["sample"] as Dictionary<string, object> : null;
                    if (sm == null) continue;
                    int n = ToInt(sm, "image");
                    var img = images.FirstOrDefault(i => i.Number == n && n > 0);
                    if (img == null || img.Data == null) continue;
                    double x, y;
                    try { x = Convert.ToDouble(sm["x"], Inv); y = Convert.ToDouble(sm["y"], Inv); } catch { continue; }
                    if (x < 0 || x > 1 || y < 0 || y > 1) continue;
                    string key = n + ":" + x.ToString("0.000", Inv) + ":" + y.ToString("0.000", Inv);
                    int got;
                    if (!cache.TryGetValue(key, out got)) cache[key] = got = WebImages.Sample(img.Data, x, y);
                    if (got < 0) continue;
                    int want;
                    string hex = Str(pd, "hex").Trim().TrimStart('#');
                    if (!(hex.Length == 6 && int.TryParse(hex, NumberStyles.HexNumber, Inv, out want))) want = got;
                    double[] a = MachineStore.Lab(got), b = MachineStore.Lab(want);
                    double d = Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2]));
                    if (d > 40) continue;   // point de mesure sur une autre partie, une ombre ou un reflet : on garde l'estimation
                    pd["hex"] = "#" + (got & 0xFFFFFF).ToString("X6");
                    pd["measured"] = true;
                    count++;
                }
            }
            return count;
        }

        static AiProposal ParseProposal(Dictionary<string, object> input, Segmentation seg, int maxColors)
        {
            if (input == null) throw new InvalidOperationException("Proposition vide.");
            var res = new AiProposal { ObjectName = input.ContainsKey("object") ? input["object"] as string : null };
            var schemes = input.ContainsKey("schemes") ? input["schemes"] as object[] : null;
            if (schemes == null) throw new InvalidOperationException("Aucune proposition renvoyée.");
            foreach (var so in schemes)
            {
                var sd = so as Dictionary<string, object>; if (sd == null) continue;
                var s = new ColorScheme { Name = Str(sd, "name"), Description = Str(sd, "description"), Source = "Claude", Refine = true,
                                          Category = Str(sd, "category"), RefUrl = Str(sd, "reference") };
                var pal = sd.ContainsKey("palette") ? sd["palette"] as object[] : null;
                if (pal == null || pal.Length == 0) continue;
                foreach (var po in pal)
                {
                    var pd = po as Dictionary<string, object>;
                    int rgb;
                    string hex = pd == null ? "" : Str(pd, "hex").Trim().TrimStart('#');
                    if (!(hex.Length == 6 && int.TryParse(hex, NumberStyles.HexNumber, Inv, out rgb))) rgb = 0x9E9E9E;
                    s.Palette.Add(rgb); s.ColorNames.Add(pd == null ? "" : Str(pd, "name"));
                }
                var zoneColor = new int[seg.PatchCount];
                for (int p = 0; p < zoneColor.Length; p++) zoneColor[p] = -1;
                var asg = sd.ContainsKey("assignments") ? sd["assignments"] as object[] : null;
                if (asg != null)
                    foreach (var ao in asg)
                    {
                        var ad = ao as Dictionary<string, object>; if (ad == null) continue;
                        int z = ToInt(ad, "zone"), c = ToInt(ad, "color");
                        if (z >= 0 && z < seg.PatchCount && c >= 0 && c < s.Palette.Count) zoneColor[z] = c;
                    }
                // zones oubliées : couleur majoritaire des voisines, sinon la première
                for (int pass = 0; pass < 3; pass++)
                    for (int p = 0; p < seg.PatchCount; p++)
                    {
                        if (zoneColor[p] >= 0) continue;
                        var votes = new Dictionary<int, double>();
                        foreach (int q in seg.PatchNeighbors[p]) if (zoneColor[q] >= 0) { double v; votes.TryGetValue(zoneColor[q], out v); votes[zoneColor[q]] = v + seg.PatchArea[q]; }
                        if (votes.Count > 0) zoneColor[p] = votes.OrderByDescending(kv => kv.Value).First().Key;
                    }
                for (int p = 0; p < seg.PatchCount; p++) if (zoneColor[p] < 0) zoneColor[p] = 0;
                s.Labels = new byte[seg.TriangleCount];
                for (int t = 0; t < seg.TriangleCount; t++) s.Labels[t] = (byte)zoneColor[seg.TriPatch[t]];
                LimitColors(s, maxColors);
                res.Schemes.Add(s);
            }
            if (res.Schemes.Count == 0) throw new InvalidOperationException("Aucune proposition exploitable.");
            return res;
        }

        static string Str(Dictionary<string, object> d, string k) { object o; return d.TryGetValue(k, out o) && o != null ? o.ToString() : ""; }
        static int ToInt(Dictionary<string, object> d, string k)
        {
            object o; if (!d.TryGetValue(k, out o) || o == null) return -1;
            try { return Convert.ToInt32(o, Inv); } catch { return -1; }
        }
    }
}
