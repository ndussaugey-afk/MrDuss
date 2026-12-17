// Gamme Full Spectrum : toutes les teintes qu'on obtient avec les bobines chargées (1, 2, 3, 4… autant qu'on veut),
// en alternant les couches comme Snapmaker Orca (mode Ratio : 2 ou 3 bobines par teinte, 15 % minimum chacune).
// Les teintes sont nommées (framboise, pistache, caramel…), rangées par familles, avec « ma sélection »,
// ce qui est impossible avec ces bobines et la bobine qui élargirait le plus la gamme.
// « Saveurs » : propositions pour le modèle faites uniquement de teintes de la gamme.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Mesh3D
{
    public sealed class FsTint
    {
        public MixRecipe Mix; public string Name = ""; public int Family; public double L, C, H;
        public int Rgb { get { return Mix.Rgb; } }
    }

    public sealed class FsFamily
    {
        public int Index; public string Title = "", Need = ""; public int Distinct; public List<FsTint> Picks = new List<FsTint>();
    }

    public sealed class FsReport
    {
        public Machine Machine;
        public List<MixRecipe> Gamut = new List<MixRecipe>();
        public List<FsTint> All = new List<FsTint>();
        public List<FsFamily> Families = new List<FsFamily>();
        public List<FsTint> Selection = new List<FsTint>();     // « ma sélection » : les teintes les plus différentes et les plus belles
        public List<FsTint> Palette = new List<FsTint>();       // palette envoyée au slicer (structure du nuancier officiel Snapmaker)
        public bool Kit;                                        // bobines du kit officiel : couleurs recalées sur ses pastilles imprimées
        public int Distinct, Pure, Mixes2, Mixes3;
        public List<string> Missing = new List<string>();       // familles impossibles avec ces bobines
        public List<string> Notes = new List<string>();
        public List<string> Advice = new List<string>();        // bobine à ajouter (ou à remplacer)
    }

    public static class FsRange
    {
        public static readonly string[] FamilyTitles = {
            "Rouges et roses", "Oranges et abricots", "Jaunes et ors", "Verts", "Bleus et turquoises",
            "Violets et mauves", "Beiges, chair et pêche", "Marrons, bois et kakis", "Blancs, gris et noirs" };
        static readonly string[] FamilyNeed = {
            "une bobine rouge ou magenta", "rouge + jaune, ou une bobine orange", "une bobine jaune", "une bobine verte, ou jaune + bleu (ou cyan)",
            "une bobine bleue ou cyan", "rouge (ou magenta) + bleu", "blanc + rouge + jaune, ou une bobine beige", "rouge + vert, ou orange + noir, ou une bobine marron", "du blanc ou du noir" };
        public const int Neutral = 8;

        // nuancier de noms (teintes du quotidien, souvent gourmandes)
        static readonly object[] Named = {
            "Rouge vif", 0xD32F2F, "Cerise", 0xB3123C, "Framboise", 0xC2185B, "Bordeaux", 0x6D1A2A, "Fraise", 0xE5404F, "Tomate", 0xE2462C,
            "Corail", 0xF27A61, "Saumon", 0xF4A08A, "Rose", 0xF48FB1, "Rose poudré", 0xE8B4B8, "Vieux rose", 0xC08081, "Fuchsia", 0xD81B8C,
            "Rose pâle", 0xF8D7DD, "Rouge sang", 0x8A1414, "Carmin", 0xA8202A, "Griotte", 0x9E2A3A, "Lie-de-vin", 0x4A1C24, "Sang-de-bœuf", 0x7C2020,
            "Orange", 0xF57C00, "Mandarine", 0xFF8F3A, "Abricot", 0xF7B36B, "Pêche", 0xFFCBA4, "Caramel", 0xC67A2E, "Cuivre", 0xB06A3B,
            "Rouille", 0xA0461E, "Terre cuite", 0xC0623F,
            "Jaune", 0xF2C200, "Citron", 0xF4E04D, "Moutarde", 0xC9A227, "Ocre", 0xC68E17, "Miel", 0xE0A63A, "Vanille", 0xF3E5AB,
            "Crème", 0xF5F0DC, "Sable", 0xD8C39A, "Beige", 0xE8D2B0, "Paille", 0xE9D98B,
            "Chocolat", 0x5D3A1A, "Café", 0x6F4E37, "Noisette", 0x8E6B4A, "Marron", 0x7B4A2D, "Châtaigne", 0x954535, "Taupe", 0x8B7D6B,
            "Kaki", 0x8A7F4A, "Bronze", 0x8C6A30, "Brun olive", 0x5C5226, "Moka", 0x3E2C23,
            "Vert", 0x2E8B3A, "Vert sapin", 0x1E4D2B, "Pistache", 0xA8C66C, "Vert pomme", 0x7CC242, "Menthe", 0x98D8B5, "Olive", 0x708238,
            "Kaki militaire", 0x4B5320, "Vert d'eau", 0xB0E0D0, "Émeraude", 0x1F8F63, "Tilleul", 0xC8D96F, "Sauge", 0x9CAF88, "Vert bouteille", 0x0F3B24,
            "Bleu", 0x1F5FBF, "Bleu marine", 0x1B2A4A, "Bleu ciel", 0x8EC9EE, "Bleu roi", 0x2D4FB0, "Turquoise", 0x2CB5A8, "Bleu canard", 0x1F6F78,
            "Bleu pétrole", 0x1D4E5F, "Azur", 0x3D8FD6, "Lagon", 0x48C2C5, "Ardoise", 0x5A6B7A, "Bleu glacier", 0xCFE6F2, "Bleu nuit", 0x151B3A,
            "Bleu jean", 0x4A6C9B, "Cyan", 0x00A0D6,
            "Violet", 0x6A3FA0, "Prune", 0x6E2A4F, "Lavande", 0xB5A3D8, "Lilas", 0xC8A2C8, "Mauve", 0xA57FB8, "Aubergine", 0x3E1F3D,
            "Pervenche", 0x8E8FD8, "Cassis", 0x5B2346, "Myrtille", 0x4F4A8C, "Indigo", 0x3B2F7A,
            "Blanc", 0xF5F5F5, "Gris perle", 0xD3D3D3, "Gris clair", 0xB5B5B5, "Gris", 0x8C8C8C, "Gris souris", 0x6E6E6E, "Anthracite", 0x3A3D40,
            "Noir", 0x151515, "Grège", 0xB8AE9C, "Gris bleuté", 0x8A97A5 };
        static List<Tuple<string, double[]>> _named;

        static double D(double[] a, double[] b)
        {
            return Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2]));
        }

        /// <summary>Nom de la teinte (« Framboise », « Pistache claire »…).</summary>
        public static string NameOf(int rgb)
        {
            if (_named == null)
            {
                var l = new List<Tuple<string, double[]>>();
                for (int i = 0; i + 1 < Named.Length; i += 2) l.Add(Tuple.Create((string)Named[i], Ok((int)Named[i + 1])));
                _named = l;
            }
            var lab = Ok(rgb);
            Tuple<string, double[]> best = null; double bd = double.MaxValue;
            foreach (var n in _named)
            {
                // OKLab ; la teinte compte un peu plus que la clarté (corrigée ensuite par « clair » / « foncé »)
                double dl = 0.6 * (lab[0] - n.Item2[0]), da = lab[1] - n.Item2[1], db = lab[2] - n.Item2[2];
                double d = Math.Sqrt(dl * dl + da * da + db * db);
                if (d < bd) { bd = d; best = n; }
            }
            string name = best.Item1;
            double dL = lab[0] - best.Item2[0];
            if (dL > 7 && !name.StartsWith("Blanc") && !name.Contains("pâle") && !name.Contains("clair")) name += " clair";
            else if (dL < -7 && !name.StartsWith("Noir") && !name.Contains("sombre") && !name.Contains("nuit")) name += " foncé";
            return name;
        }

        static double Lin(int c) { double v = c / 255.0; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }

        /// <summary>OKLCh (Björn Ottosson) : L et C ×100, teinte en degrés. Les teintes y sont bien plus justes qu'en Lab (le bleu pur n'y est pas violet).</summary>
        public static void OkLch(int rgb, out double L, out double C, out double H)
        {
            var o = Ok(rgb);
            L = o[0];
            C = Math.Sqrt(o[1] * o[1] + o[2] * o[2]);
            H = Math.Atan2(o[2], o[1]) * 180 / Math.PI; if (H < 0) H += 360;
        }

        /// <summary>OKLab ×100 : { L, a, b }.</summary>
        public static double[] Ok(int rgb)
        {
            double r = Lin((rgb >> 16) & 255), g = Lin((rgb >> 8) & 255), b = Lin(rgb & 255);
            double l = Math.Pow(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b, 1.0 / 3);
            double m = Math.Pow(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b, 1.0 / 3);
            double s = Math.Pow(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b, 1.0 / 3);
            return new[] {
                100 * (0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s),
                100 * (1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s),
                100 * (0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s) };
        }

        /// <summary>Famille de couleur (index de FamilyTitles) d'après clarté, saturation et teinte OKLCh.</summary>
        public static int FamilyOf(int rgb)
        {
            double l, c, h;
            OkLch(rgb, out l, out c, out h);
            if (c < 2.6) return Neutral;
            if (h >= 35 && h < 85 && l >= 62 && l <= 93 && c >= 3 && c <= 12) return 6;    // chair, pêche
            if (h >= 40 && h < 125 && c < 8) return l >= 62 ? 6 : 7;                       // beiges, grèges / bruns, kakis
            if (h >= 40 && h < 110 && l < 62 && c < 14) return 7;
            if (h >= 345 || h < 45) return 0;
            if (h < 75) return 1;
            if (h < 115) return 2;
            if (h < 180) return 3;
            if (h < 285) return 4;
            return 5;
        }

        /// <summary>Texte court d'une recette : « 60 % rouge + 40 % blanc ».</summary>
        public static string Short(MixRecipe r, Machine m)
        {
            Func<int, string> w = i =>
            {
                var sp = m.Spools[i];
                string n = (sp.Name ?? "").Trim();
                if (n.Length == 0) return MachineStore.ColorWord(sp.Rgb);
                var parts = n.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                while (parts.Count > 1 && MachineStore.TypeInName(parts[0]) != null) parts.RemoveAt(0);
                return string.Join(" ", parts);
            };
            if (r.Idx.Length == 1) return "bobine " + (r.Idx[0] + 1) + " pure (" + w(r.Idx[0]) + ")";
            var s = new List<string>();
            for (int k = 0; k < r.Idx.Length; k++) s.Add(r.Pct[k].ToString(CultureInfo.InvariantCulture) + " % " + w(r.Idx[k]) + " (" + (r.Idx[k] + 1) + ")");
            return string.Join(" + ", s);
        }

        static FsTint Tint(MixRecipe r)
        {
            double c = Math.Sqrt(r.Lab[1] * r.Lab[1] + r.Lab[2] * r.Lab[2]);
            double h = Math.Atan2(r.Lab[2], r.Lab[1]) * 180 / Math.PI; if (h < 0) h += 360;
            return new FsTint { Mix = r, Family = FamilyOf(r.Rgb), L = r.Lab[0], C = c, H = h, Name = NameOf(r.Rgb) };
        }

        /// <summary>Teintes bien distinctes (écart ΔE ≥ seuil), les plus simples d'abord.</summary>
        static List<FsTint> Spread(IEnumerable<FsTint> src, double threshold, int max, Func<FsTint, double> first)
        {
            var pool = src.ToList();
            var picked = new List<FsTint>();
            if (pool.Count == 0) return picked;
            var start = pool.OrderByDescending(first).First();
            picked.Add(start);
            var minD = pool.Select(t => D(t.Mix.Lab, start.Mix.Lab)).ToArray();
            while (picked.Count < max)
            {
                int bi = -1; double bs = double.MinValue;
                for (int i = 0; i < pool.Count; i++)
                {
                    if (minD[i] < threshold) continue;
                    double s = minD[i] - 2.0 * (pool[i].Mix.Idx.Length - 1);   // à écart égal, la recette la plus simple
                    if (s > bs) { bs = s; bi = i; }
                }
                if (bi < 0) break;
                var p = pool[bi]; picked.Add(p);
                for (int i = 0; i < pool.Count; i++) minD[i] = Math.Min(minD[i], D(pool[i].Mix.Lab, p.Mix.Lab));
            }
            return picked;
        }

        static int CountDistinct(List<MixRecipe> gamut, double threshold)
        {
            var picked = new List<double[]>();
            foreach (var r in gamut.OrderBy(x => x.Idx.Length))
            {
                bool far = true;
                foreach (var p in picked) if (D(p, r.Lab) < threshold) { far = false; break; }
                if (far) picked.Add(r.Lab);
            }
            return picked.Count;
        }

        static HashSet<int> FamiliesIn(List<MixRecipe> gamut)
        {
            var set = new HashSet<int>();
            foreach (var r in gamut) set.Add(FamilyOf(r.Rgb));
            return set;
        }

        /// <summary>Analyse complète de la gamme d'une machine (ou d'une liste de bobines simulée).</summary>
        public static FsReport Analyze(Machine m, bool advice)
        {
            var rep = new FsReport { Machine = m };
            rep.Gamut = FullSpectrum.Gamut(m);
            rep.All = rep.Gamut.Select(Tint).ToList();
            rep.Palette = FullSpectrum.Palette(m).Select(Tint).ToList();
            rep.Kit = FullSpectrum.IsKit(m);
            rep.Pure = rep.Gamut.Count(r => r.Idx.Length == 1);
            rep.Mixes2 = rep.Gamut.Count(r => r.Idx.Length == 2);
            rep.Mixes3 = rep.Gamut.Count(r => r.Idx.Length == 3);
            rep.Distinct = CountDistinct(rep.Gamut, 5);

            for (int f = 0; f < FamilyTitles.Length; f++)
            {
                var fam = new FsFamily { Index = f, Title = FamilyTitles[f], Need = FamilyNeed[f] };
                var members = rep.All.Where(t => t.Family == f).ToList();
                fam.Distinct = CountDistinct(members.Select(t => t.Mix).ToList(), 5);
                fam.Picks = Spread(members, 7, 12, t => f == Neutral ? -Math.Abs(t.L - 50) : t.C).OrderBy(t => t.L).ToList();
                rep.Families.Add(fam);
                if (members.Count == 0) rep.Missing.Add(fam.Title.ToLowerInvariant() + " (il faudrait " + fam.Need + ")");
            }

            // ma sélection : bobines pures + les mélanges les plus différents (et plutôt vifs)
            var sel = rep.All.Where(t => t.Mix.Idx.Length == 1).ToList();
            var rest = rep.All.Where(t => t.Mix.Idx.Length > 1).ToList();
            var minD = rest.Select(t => sel.Count == 0 ? 1000.0 : sel.Min(s => D(s.Mix.Lab, t.Mix.Lab))).ToArray();
            int want = Math.Min(18, Math.Max(sel.Count, sel.Count + 14));
            while (sel.Count < want)
            {
                int bi = -1; double bs = double.MinValue;
                for (int i = 0; i < rest.Count; i++)
                {
                    if (minD[i] < 11) continue;
                    double s = minD[i] + 0.12 * rest[i].C - 2.5 * (rest[i].Mix.Idx.Length - 1);
                    if (s > bs) { bs = s; bi = i; }
                }
                if (bi < 0) break;
                var p = rest[bi]; sel.Add(p);
                for (int i = 0; i < rest.Count; i++) minD[i] = Math.Min(minD[i], D(rest[i].Mix.Lab, p.Mix.Lab));
            }
            rep.Selection = sel.OrderBy(t => t.Family).ThenBy(t => t.L).ToList();
            Dedupe(rep.Selection.Concat(rep.Families.SelectMany(f => f.Picks)).Distinct().ToList());

            double maxL = rep.All.Count > 0 ? rep.All.Max(t => t.L) : 0, minL = rep.All.Count > 0 ? rep.All.Min(t => t.L) : 100;
            if (rep.All.Count > 0 && maxL < 80) rep.Notes.Add("Pas de teintes claires ni pastel : les mélanges de couches ne font qu'assombrir, ajoute du blanc.");
            if (rep.All.Count > 0 && minL > 28) rep.Notes.Add("Pas de teintes très foncées (ombres, contours, pneus) : ajoute du noir ou une couleur sombre.");
            for (int i = 0; i < m.Spools.Count; i++)
            {
                if (!m.CanUse(i)) continue;
                int c = m.Spools[i].Rgb & 0xFFFFFF; int r = (c >> 16) & 255, g = (c >> 8) & 255, b = c & 255;
                bool pure = (r == 0 || r == 255) && (g == 0 || g == 255) && (b == 0 || b == 255) && c != 0 && c != 0xFFFFFF;
                if (pure) rep.Notes.Add("Bobine " + (i + 1) + " (" + m.Spools[i].Name + ") : " + ColorExport.Hex(c) + " est une couleur d'écran pure. " +
                    "Mets le code hex de ta vraie bobine (site du fabricant) : un vrai PLA bleu tire vers le cyan et donne du vert avec le jaune, un « #0000FF » donne du gris.");
            }
            if (m.Usable < 2) rep.Notes.Add("Une seule bobine : pas de mélange possible. Le Full Spectrum commence à 2 bobines.");
            if (advice) rep.Advice = Advise(m, rep);
            return rep;
        }

        /// <summary>Teintes affichées portant le même nom : la plus foncée devient « … foncé », la plus claire « … clair ».</summary>
        static void Dedupe(List<FsTint> shown)
        {
            foreach (var g in shown.GroupBy(t => t.Name).Where(g => g.Count() > 1).ToList())
            {
                if (g.Key.EndsWith(" clair") || g.Key.EndsWith(" foncé")) continue;
                var l = g.OrderBy(t => t.L).ToList();
                // repère : la bobine pure s'il y en a une (elle garde son nom), sinon la teinte du milieu
                var anchor = l.FirstOrDefault(t => t.Mix.Idx.Length == 1) ?? l[l.Count / 2];
                foreach (var t in l)
                {
                    if (t == anchor) continue;
                    if (t.L < anchor.L - 3) t.Name = g.Key + " foncé";
                    else if (t.L > anchor.L + 3) t.Name = g.Key + " clair";
                }
            }
        }

        static readonly object[] Candidates = {
            "blanc", 0xF5F5F5, "noir", 0x1A1A1A, "jaune", 0xF2C200, "rouge", 0xC62828, "bleu", 0x1F5FBF,
            "vert", 0x2E8B3A, "cyan", 0x00A0D6, "magenta", 0xD81B8C, "orange", 0xF57C00 };

        /// <summary>La bobine qui élargirait le plus la gamme (à ajouter, ou à la place d'une autre sur une U1 à 4 têtes).</summary>
        static List<string> Advise(Machine m, FsReport rep)
        {
            var res = new List<string>();
            var usable = Enumerable.Range(0, m.Spools.Count).Where(m.CanUse).ToList();
            if (usable.Count == 0 || usable.Count > 8) return res;
            bool fourHeads = m.Name.IndexOf("U1", StringComparison.OrdinalIgnoreCase) >= 0 && usable.Count >= 4;
            var have = FamiliesIn(rep.Gamut);
            var scored = new List<Tuple<double, string>>();
            for (int c = 0; c + 1 < Candidates.Length; c += 2)
            {
                string word = (string)Candidates[c]; int rgb = (int)Candidates[c + 1];
                var lab = MachineStore.Lab(rgb);
                if (usable.Any(i => D(MachineStore.Lab(m.Spools[i].Rgb), lab) < 25 ||
                                    (FamilyOf(m.Spools[i].Rgb) == FamilyOf(rgb) && MachineStore.ColorWord(m.Spools[i].Rgb) == MachineStore.ColorWord(rgb)))) continue;   // déjà là
                var options = new List<int>();
                if (fourHeads) options.AddRange(usable); else options.Add(-1);
                foreach (int rep_i in options)
                {
                    var sim = new Machine { Name = m.Name };
                    foreach (int i in usable) if (i != rep_i) sim.Spools.Add(m.Spools[i].Copy());
                    sim.Spools.Add(new Spool(rgb, "PLA " + word));
                    var g = FullSpectrum.Gamut(sim);
                    int n = CountDistinct(g, 5);
                    var fams = FamiliesIn(g);
                    var gained = fams.Where(f => !have.Contains(f)).Select(f => FamilyTitles[f].ToLowerInvariant()).ToList();
                    int lost = have.Count(f => !fams.Contains(f));
                    // perdre les teintes claires (seul blanc remplacé) ou très foncées (seul noir remplacé) coûte cher
                    Func<IEnumerable<Spool>, bool> hasWhite = l => l.Any(x => MachineStore.Lab(x.Rgb)[0] >= 90);
                    Func<IEnumerable<Spool>, bool> hasBlack = l => l.Any(x => MachineStore.Lab(x.Rgb)[0] <= 20);
                    var before = usable.Select(i => m.Spools[i]).ToList();
                    bool loseLight = hasWhite(before) && !hasWhite(sim.Spools), loseDark = hasBlack(before) && !hasBlack(sim.Spools);
                    double score = n - rep.Distinct + 30 * gained.Count - 45 * lost - (loseLight ? 60 : 0) - (loseDark ? 40 : 0);
                    if (score < 8) continue;
                    string du = "aeiouy".IndexOf(word[0]) >= 0 ? "de l'" : "du ";
                    string what = rep_i < 0 ? "Ajoute " + du + word
                                            : "Remplace la bobine " + (rep_i + 1) + " (" + m.Spools[rep_i].Name + ") par " + du + word;
                    scored.Add(Tuple.Create(score, what + " : " + rep.Distinct + " → " + n + " teintes distinctes" +
                        (gained.Count > 0 ? ", et tu gagnes : " + string.Join(", ", gained) : "") +
                        (loseLight ? " (mais plus de teintes claires ni pastel)" : "") +
                        (loseDark ? " (mais plus de teintes très foncées)" : "") + "."));
                }
            }
            foreach (var s in scored.OrderByDescending(x => x.Item1).Take(3)) res.Add(s.Item2);
            return res;
        }

        /// <summary>Compte rendu texte de la gamme (tests, bouton « Copier »).</summary>
        public static string Text(FsReport r)
        {
            var m = r.Machine; var sb = new StringBuilder();
            sb.AppendLine("Gamme Full Spectrum — " + m.Name);
            sb.AppendLine("Bobines : " + string.Join(", ", m.Spools.Select((s, i) => (i + 1) + " = " + s.Name + " " + ColorExport.Hex(s.Rgb) + (m.CanUse(i) ? "" : " (hors service)"))));
            sb.AppendLine(r.Pure + " pures + " + r.Mixes2 + " mélanges à 2 + " + r.Mixes3 + " mélanges à 3 = " + r.Gamut.Count + " recettes ; environ " + r.Distinct + " teintes bien distinctes.");
            sb.AppendLine();
            sb.AppendLine("PALETTE DU SLICER (" + r.Palette.Count + " teintes, structure du nuancier officiel Snapmaker" +
                          (r.Kit ? ", couleurs recalées sur ses pastilles imprimées" : "") + ") :");
            for (int i = 0; i < r.Palette.Count; i++)
                sb.AppendLine("  " + (i + 1).ToString("00") + " " + r.Palette[i].Name + " " + ColorExport.Hex(r.Palette[i].Rgb) + " = " + Short(r.Palette[i].Mix, m));
            sb.AppendLine();
            sb.AppendLine("MA SÉLECTION (" + r.Selection.Count + ") :");
            foreach (var t in r.Selection) sb.AppendLine("  " + t.Name + " " + ColorExport.Hex(t.Rgb) + " = " + Short(t.Mix, m));
            foreach (var f in r.Families)
            {
                sb.AppendLine();
                sb.AppendLine(f.Title.ToUpperInvariant() + " : " + (f.Picks.Count == 0 ? "impossible (il faudrait " + f.Need + ")" : "≈ " + f.Distinct + " teintes"));
                foreach (var t in f.Picks) sb.AppendLine("  " + t.Name + " " + ColorExport.Hex(t.Rgb) + " = " + Short(t.Mix, m));
            }
            if (r.Notes.Count > 0) { sb.AppendLine(); foreach (var n in r.Notes) sb.AppendLine("! " + n); }
            if (r.Advice.Count > 0) { sb.AppendLine(); sb.AppendLine("POUR ÉLARGIR LA GAMME :"); foreach (var a in r.Advice) sb.AppendLine("  " + a); }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ saveurs pour le modèle
        /// <summary>
        /// Propositions « saveurs » : les zones de la proposition de base (b) reçoivent uniquement des teintes de la gamme —
        /// ma sélection, camaïeux des familles les plus riches, duos. La peau (zones nommées peau/visage) garde la teinte chair la plus proche.
        /// </summary>
        public static List<ColorScheme> Flavors(ColorScheme b, Segmentation seg, FsReport r, int max)
        {
            var res = new List<ColorScheme>();
            if (b == null || b.Labels == null || seg == null || b.Labels.Length != seg.TriangleCount || r.All.Count < 2) return res;
            var m = r.Machine;
            int P = b.Palette.Count;
            if (P == 0) return res;
            var area = new double[P];
            for (int t = 0; t < b.Labels.Length; t++) { int k = b.Labels[t]; if (k < P) area[k] += seg.Area[t]; }
            var order = Enumerable.Range(0, P).Where(i => area[i] > 0).OrderByDescending(i => area[i]).ToList();
            if (order.Count == 0) return res;
            var wantRgb = b.Targets != null && b.Targets.Count == P ? b.Targets : b.Palette;

            // zones de peau : teinte chair la plus proche de la gamme (si elle existe vraiment)
            var fixedTint = new FsTint[P];
            for (int i = 0; i < P; i++)
            {
                string n = i < b.ColorNames.Count ? (b.ColorNames[i] ?? "").ToLowerInvariant() : "";
                if (!(n.Contains("peau") || n.Contains("visage") || n.Contains("chair") || n.Contains("skin"))) continue;
                double d; var c = FullSpectrum.Closest(wantRgb[i], r.Gamut, out d);
                if (c != null && d <= FullSpectrum.HardDeltaE) fixedTint[i] = Tint(c);
            }

            var chromatic = r.Families.Where(f => f.Index != Neutral && f.Index != 6 && f.Picks.Count >= 2).OrderByDescending(f => f.Distinct).ToList();
            var neutrals = r.Families[Neutral].Picks;
            var flavors = new List<Tuple<string, string, List<FsTint>, List<FsTint>>>();   // titre, texte, teintes de tête, réserve
            Func<List<FsTint>, FsTint> lead = l => l.OrderByDescending(t => t.C - Math.Abs(t.L - 55) * 0.5).First();
            if (r.Selection.Count >= 2)
                flavors.Add(Tuple.Create("Ma sélection", "les teintes les plus différentes de ta gamme", new List<FsTint> { lead(r.Selection) }, r.Selection));
            foreach (var f in chromatic.Take(3))
            {
                var pool = f.Picks.ToList();
                flavors.Add(Tuple.Create("Camaïeu " + f.Title.ToLowerInvariant(), "du plus foncé au plus clair de la famille, détails en neutres",
                    new List<FsTint> { lead(pool) }, pool.Concat(neutrals).ToList()));
            }
            if (chromatic.Count >= 2)
            {
                var a = chromatic[0]; var c2 = chromatic[1];
                flavors.Add(Tuple.Create("Duo " + a.Title.ToLowerInvariant() + " et " + c2.Title.ToLowerInvariant(), "deux familles qui se répondent",
                    new List<FsTint> { lead(a.Picks), lead(c2.Picks) }, a.Picks.Concat(c2.Picks).Concat(neutrals).ToList()));
            }
            if (chromatic.Count >= 1 && neutrals.Count >= 2)
            {
                var a = chromatic.Count >= 3 ? chromatic[2] : chromatic[0];
                flavors.Add(Tuple.Create("Contraste " + a.Title.ToLowerInvariant() + " et neutres", "une couleur forte sur fond neutre",
                    new List<FsTint> { neutrals.OrderBy(t => Math.Abs(t.L - 30)).First(), lead(a.Picks) }, a.Picks.Concat(neutrals).ToList()));
            }

            var seen = new HashSet<string>();
            foreach (var fl in flavors)
            {
                if (res.Count >= max) break;
                var chosen = new FsTint[P];
                var assigned = new List<FsTint>();
                for (int i = 0; i < P; i++) if (fixedTint[i] != null) { chosen[i] = fixedTint[i]; assigned.Add(fixedTint[i]); }
                var used = new HashSet<FsTint>();
                int leadK = 0;
                foreach (int i in order)
                {
                    if (chosen[i] != null) continue;
                    FsTint pick = null;
                    if (leadK < fl.Item3.Count) { pick = fl.Item3[leadK++]; }
                    else
                    {
                        double bd = -1;
                        foreach (var t in fl.Item4)
                        {
                            if (used.Contains(t)) continue;
                            double d = assigned.Count == 0 ? 100 : assigned.Min(a => D(a.Mix.Lab, t.Mix.Lab));
                            if (d > bd) { bd = d; pick = t; }
                        }
                        if (pick == null || bd < 8)
                        {
                            // réserve épuisée : n'importe quelle teinte de la gamme, la plus différente
                            foreach (var t in r.Selection)
                            {
                                double d = assigned.Count == 0 ? 100 : assigned.Min(a => D(a.Mix.Lab, t.Mix.Lab));
                                if (d > bd) { bd = d; pick = t; }
                            }
                        }
                    }
                    chosen[i] = pick; used.Add(pick); assigned.Add(pick);
                }
                // zones vides : même teinte que la plus grande (aucun filament mélangé en trop)
                for (int i = 0; i < P; i++) if (chosen[i] == null) chosen[i] = chosen[order[0]];
                string key = string.Join("|", chosen.Select(t => t.Rgb));
                if (!seen.Add(key)) continue;

                var s = new ColorScheme
                {
                    Name = "Saveur « " + fl.Item1 + " »", Source = "Full Spectrum", Category = "Déco", Refine = b.Refine, IslandFrac = b.IslandFrac,
                    Labels = (byte[])b.Labels.Clone(), Mixed = true, MachineName = m.Name,
                    Recipes = new List<string>(), Mixes = new List<MixRecipe>(), MixError = new List<double>()
                };
                var desc = new List<string>();
                foreach (var t in chosen)
                {
                    s.Palette.Add(t.Rgb); s.ColorNames.Add(t.Name);
                    s.Mixes.Add(t.Mix); s.Recipes.Add(t.Mix.Text(m)); s.MixError.Add(0);
                    string line = t.Name.ToLowerInvariant() + " (" + Short(t.Mix, m) + ")";
                    if (!desc.Contains(line)) desc.Add(line);
                }
                s.Targets = new List<int>(s.Palette);
                s.Description = "Gamme Full Spectrum de « " + m.Name + " », " + fl.Item2 + " : " + string.Join(" ; ", desc) + ".";
                res.Add(s);
            }
            return res;
        }
    }
}
