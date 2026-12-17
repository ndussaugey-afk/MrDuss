// Lecture des images SVG (logos, dessins vectoriels) en image : tracés, rectangles, cercles, ellipses, lignes, polygones,
// couleurs de remplissage et de contour, styles (attribut style et feuille <style> simple), groupes et transformations.
// Dégradés : leur première couleur. Texte et images incluses : ignorés.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;

namespace Viewer3D
{
    public static class SvgImage
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static bool IsSvg(byte[] data)
        {
            if (data == null || data.Length < 5) return false;
            string head = Encoding.UTF8.GetString(data, 0, Math.Min(data.Length, 2048)).TrimStart('\uFEFF', ' ', '\r', '\n', '\t');
            if (!head.StartsWith("<")) return false;
            return head.IndexOf("<svg", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        sealed class Style
        {
            public string Fill = "#000000", Stroke = "none", FillRule = "nonzero";
            public double StrokeWidth = 1, Opacity = 1, FillOpacity = 1, StrokeOpacity = 1;
            public bool Hidden;
            public Style Copy() { return (Style)MemberwiseClone(); }
        }

        static Dictionary<string, Dictionary<string, string>> _css;
        static Dictionary<string, XmlElement> _ids;

        /// <summary>Image du SVG, le plus grand côté à maxSize pixels, fond transparent.</summary>
        public static BitmapSource Render(byte[] data, int maxSize = 1600)
        {
            var doc = new XmlDocument { XmlResolver = null };
            using (var ms = new System.IO.MemoryStream(data))
            using (var xr = XmlReader.Create(ms, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null }))
                doc.Load(xr);
            var root = doc.DocumentElement;
            if (root == null || root.LocalName != "svg") throw new InvalidOperationException("pas un fichier SVG");
            _css = new Dictionary<string, Dictionary<string, string>>(); _ids = new Dictionary<string, XmlElement>();
            foreach (XmlElement e in root.GetElementsByTagName("*"))
            {
                string id = e.GetAttribute("id"); if (id.Length > 0) _ids[id] = e;
                if (e.LocalName == "style") ParseCss(e.InnerText);
            }
            double vx = 0, vy = 0, vw = Len(root.GetAttribute("width"), 0), vh = Len(root.GetAttribute("height"), 0);
            var vb = Nums(root.GetAttribute("viewBox"));
            if (vb.Count == 4 && vb[2] > 0 && vb[3] > 0) { vx = vb[0]; vy = vb[1]; if (vw <= 0) vw = vb[2]; if (vh <= 0) vh = vb[3]; }
            else { if (vw <= 0) vw = 300; if (vh <= 0) vh = 150; vb = new List<double> { 0, 0, vw, vh }; }
            double k = maxSize / Math.Max(vw, vh);
            int pw = Math.Max(1, (int)Math.Round(vw * k)), ph = Math.Max(1, (int)Math.Round(vh * k));
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                var m = new Matrix();
                m.Translate(-vb[0], -vb[1]);
                m.Scale(pw / vb[2], ph / vb[3]);
                dc.PushTransform(new MatrixTransform(m));
                Walk(dc, root, new Style());
                dc.Pop();
            }
            var rtb = new RenderTargetBitmap(pw, ph, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv); rtb.Freeze();
            return rtb;
        }

        static void ParseCss(string css)
        {
            css = Regex.Replace(css ?? "", @"/\*.*?\*/", "", RegexOptions.Singleline);
            foreach (Match m in Regex.Matches(css, @"([^{}]+)\{([^}]*)\}"))
            {
                var decl = Decls(m.Groups[2].Value);
                foreach (var sel in m.Groups[1].Value.Split(','))
                {
                    string s = sel.Trim(); if (s.Length == 0) continue;
                    Dictionary<string, string> d;
                    if (!_css.TryGetValue(s, out d)) { d = new Dictionary<string, string>(); _css[s] = d; }
                    foreach (var kv in decl) d[kv.Key] = kv.Value;
                }
            }
        }

        static Dictionary<string, string> Decls(string s)
        {
            var d = new Dictionary<string, string>();
            foreach (var part in (s ?? "").Split(';'))
            {
                int i = part.IndexOf(':'); if (i <= 0) continue;
                d[part.Substring(0, i).Trim().ToLowerInvariant()] = part.Substring(i + 1).Trim();
            }
            return d;
        }

        static Style StyleOf(XmlElement e, Style parent)
        {
            var st = parent.Copy();
            st.Hidden = false;
            var props = new Dictionary<string, string>();
            foreach (var a in new[] { "fill", "stroke", "stroke-width", "opacity", "fill-opacity", "stroke-opacity", "fill-rule", "display", "visibility" })
                if (e.HasAttribute(a)) props[a] = e.GetAttribute(a);
            Dictionary<string, string> d;
            if (_css.TryGetValue(e.LocalName, out d)) foreach (var kv in d) props[kv.Key] = kv.Value;
            foreach (var cls in e.GetAttribute("class").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                if (_css.TryGetValue("." + cls, out d) || _css.TryGetValue(e.LocalName + "." + cls, out d)) foreach (var kv in d) props[kv.Key] = kv.Value;
            if (e.HasAttribute("id") && _css.TryGetValue("#" + e.GetAttribute("id"), out d)) foreach (var kv in d) props[kv.Key] = kv.Value;
            foreach (var kv in Decls(e.GetAttribute("style"))) props[kv.Key] = kv.Value;
            string v;
            if (props.TryGetValue("fill", out v)) st.Fill = v;
            if (props.TryGetValue("stroke", out v)) st.Stroke = v;
            if (props.TryGetValue("stroke-width", out v)) st.StrokeWidth = Len(v, st.StrokeWidth);
            if (props.TryGetValue("fill-rule", out v)) st.FillRule = v;
            if (props.TryGetValue("opacity", out v)) st.Opacity = Num(v, 1);   // simplification : multiplie la couleur de l'élément
            if (props.TryGetValue("fill-opacity", out v)) st.FillOpacity = Num(v, 1);
            if (props.TryGetValue("stroke-opacity", out v)) st.StrokeOpacity = Num(v, 1);
            if (props.TryGetValue("display", out v) && v == "none") st.Hidden = true;
            if (props.TryGetValue("visibility", out v) && v == "hidden") st.Hidden = true;
            return st;
        }

        static void Walk(DrawingContext dc, XmlElement e, Style parent)
        {
            foreach (XmlNode n in e.ChildNodes)
            {
                var c = n as XmlElement;
                if (c == null) continue;
                string tag = c.LocalName;
                if (tag == "defs" || tag == "style" || tag == "title" || tag == "desc" || tag == "metadata" || tag == "clipPath" || tag == "mask" ||
                    tag == "linearGradient" || tag == "radialGradient" || tag == "pattern" || tag == "symbol" || tag == "marker" || tag == "text" || tag == "image") continue;
                var st = StyleOf(c, parent);
                if (st.Hidden) continue;
                bool pushed = false;
                var tr = Transform(c.GetAttribute("transform"));
                if (tag == "svg" || tag == "use")
                {
                    double x = Len(c.GetAttribute("x"), 0), y = Len(c.GetAttribute("y"), 0);
                    var t2 = new Matrix(1, 0, 0, 1, x, y); t2.Append(tr); tr = t2;   // décalage x, y d'abord, puis la transformation
                }
                if (!tr.IsIdentity) { dc.PushTransform(new MatrixTransform(tr)); pushed = true; }
                if (tag == "g" || tag == "svg" || tag == "a" || tag == "switch") Walk(dc, c, st);
                else if (tag == "use")
                {
                    string href = c.GetAttribute("href"); if (href.Length == 0) href = c.GetAttribute("xlink:href");
                    XmlElement target;
                    if (href.StartsWith("#") && _ids.TryGetValue(href.Substring(1), out target) && target != c)
                    {
                        if (target.LocalName == "symbol" || target.LocalName == "g") Walk(dc, target, StyleOf(target, st));
                        else { var wrap = target.OwnerDocument.CreateElement("g"); wrap.AppendChild(target.CloneNode(true)); Walk(dc, wrap, st); }
                    }
                }
                else
                {
                    var g = Shape(c);
                    if (g != null)
                    {
                        Brush fill = Paint(st.Fill, st.FillOpacity * st.Opacity);
                        Brush stroke = Paint(st.Stroke, st.StrokeOpacity * st.Opacity);
                        var pg = g as PathGeometry;
                        if (pg != null) pg.FillRule = st.FillRule == "evenodd" ? FillRule.EvenOdd : FillRule.Nonzero;
                        Pen pen = stroke != null && st.StrokeWidth > 0 ? new Pen(stroke, st.StrokeWidth) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round } : null;
                        if (tag == "line" || tag == "polyline") fill = tag == "polyline" ? fill : null;
                        if (fill != null || pen != null) dc.DrawGeometry(fill, pen, g);
                    }
                }
                if (pushed) dc.Pop();
            }
        }

        static Geometry Shape(XmlElement c)
        {
            switch (c.LocalName)
            {
                case "path": return PathData(c.GetAttribute("d"));
                case "rect":
                    {
                        double x = Len(c.GetAttribute("x"), 0), y = Len(c.GetAttribute("y"), 0), w = Len(c.GetAttribute("width"), 0), h = Len(c.GetAttribute("height"), 0);
                        double rx = Len(c.GetAttribute("rx"), -1), ry = Len(c.GetAttribute("ry"), -1);
                        if (rx < 0) rx = ry < 0 ? 0 : ry; if (ry < 0) ry = rx;
                        if (w <= 0 || h <= 0) return null;
                        return new RectangleGeometry(new Rect(x, y, w, h), Math.Min(rx, w / 2), Math.Min(ry, h / 2));
                    }
                case "circle":
                    {
                        double r = Len(c.GetAttribute("r"), 0);
                        return r > 0 ? new EllipseGeometry(new Point(Len(c.GetAttribute("cx"), 0), Len(c.GetAttribute("cy"), 0)), r, r) : null;
                    }
                case "ellipse":
                    {
                        double rx = Len(c.GetAttribute("rx"), 0), ry = Len(c.GetAttribute("ry"), 0);
                        return rx > 0 && ry > 0 ? new EllipseGeometry(new Point(Len(c.GetAttribute("cx"), 0), Len(c.GetAttribute("cy"), 0)), rx, ry) : null;
                    }
                case "line":
                    return new LineGeometry(new Point(Len(c.GetAttribute("x1"), 0), Len(c.GetAttribute("y1"), 0)), new Point(Len(c.GetAttribute("x2"), 0), Len(c.GetAttribute("y2"), 0)));
                case "polyline":
                case "polygon":
                    {
                        var n = Nums(c.GetAttribute("points"));
                        if (n.Count < 4) return null;
                        var sg = new StreamGeometry();
                        using (var ctx = sg.Open())
                        {
                            ctx.BeginFigure(new Point(n[0], n[1]), true, c.LocalName == "polygon");
                            for (int i = 2; i + 1 < n.Count; i += 2) ctx.LineTo(new Point(n[i], n[i + 1]), true, true);
                        }
                        return PathGeometry.CreateFromGeometry(sg);
                    }
            }
            return null;
        }

        /// <summary>Données d'un tracé SVG (M L H V C S Q T A Z, absolues et relatives).</summary>
        static Geometry PathData(string d)
        {
            if (string.IsNullOrWhiteSpace(d)) return null;
            var tok = new List<string>();
            int i = 0;
            while (i < d.Length)
            {
                char ch = d[i];
                if (char.IsLetter(ch) && ch != 'e' && ch != 'E') { tok.Add(ch.ToString()); i++; continue; }
                if (char.IsWhiteSpace(ch) || ch == ',') { i++; continue; }
                var m = Regex.Match(d.Substring(i, Math.Min(64, d.Length - i)), @"^[-+]?(\d*\.\d+|\d+\.?)([eE][-+]?\d+)?");
                if (!m.Success) { i++; continue; }
                tok.Add(m.Value); i += m.Length;
            }
            var sg = new StreamGeometry();
            using (var ctx = sg.Open())
            {
                Point cur = new Point(), start = new Point(), lastCtl = new Point(); char last = ' ';
                bool open = false;
                int p = 0; char cmd = ' ';
                Func<double> num = () => p < tok.Count ? double.Parse(tok[p++], Inv) : 0;
                Func<bool> hasNum = () => p < tok.Count && !(tok[p].Length == 1 && char.IsLetter(tok[p][0]));
                while (p < tok.Count)
                {
                    if (!hasNum()) { cmd = tok[p++][0]; if (char.ToUpperInvariant(cmd) == 'Z') { if (open) { ctx.LineTo(start, true, true); open = false; } cur = start; last = 'Z'; continue; } }
                    else if (cmd == ' ') { p++; continue; }
                    bool rel = char.IsLower(cmd); char C = char.ToUpperInvariant(cmd);
                    Func<Point, Point> abs = q => rel ? new Point(cur.X + q.X, cur.Y + q.Y) : q;
                    try
                    {
                        switch (C)
                        {
                            case 'M':
                                {
                                    var q = abs(new Point(num(), num()));
                                    ctx.BeginFigure(q, true, false); open = true; cur = start = q;
                                    cmd = rel ? 'l' : 'L';   // paires suivantes : lignes
                                    break;
                                }
                            case 'L': { var q = abs(new Point(num(), num())); if (!open) { ctx.BeginFigure(cur, true, false); open = true; } ctx.LineTo(q, true, true); cur = q; break; }
                            case 'H': { double x = num(); var q = new Point(rel ? cur.X + x : x, cur.Y); if (!open) { ctx.BeginFigure(cur, true, false); open = true; } ctx.LineTo(q, true, true); cur = q; break; }
                            case 'V': { double y = num(); var q = new Point(cur.X, rel ? cur.Y + y : y); if (!open) { ctx.BeginFigure(cur, true, false); open = true; } ctx.LineTo(q, true, true); cur = q; break; }
                            case 'C':
                                {
                                    var a = abs(new Point(num(), num())); var b = abs(new Point(num(), num())); var q = abs(new Point(num(), num()));
                                    if (!open) { ctx.BeginFigure(cur, true, false); open = true; }
                                    ctx.BezierTo(a, b, q, true, true); lastCtl = b; cur = q; break;
                                }
                            case 'S':
                                {
                                    var a = "CS".IndexOf(char.ToUpperInvariant(last)) >= 0 ? new Point(2 * cur.X - lastCtl.X, 2 * cur.Y - lastCtl.Y) : cur;
                                    var b = abs(new Point(num(), num())); var q = abs(new Point(num(), num()));
                                    if (!open) { ctx.BeginFigure(cur, true, false); open = true; }
                                    ctx.BezierTo(a, b, q, true, true); lastCtl = b; cur = q; break;
                                }
                            case 'Q':
                                {
                                    var a = abs(new Point(num(), num())); var q = abs(new Point(num(), num()));
                                    if (!open) { ctx.BeginFigure(cur, true, false); open = true; }
                                    ctx.QuadraticBezierTo(a, q, true, true); lastCtl = a; cur = q; break;
                                }
                            case 'T':
                                {
                                    var a = "QT".IndexOf(char.ToUpperInvariant(last)) >= 0 ? new Point(2 * cur.X - lastCtl.X, 2 * cur.Y - lastCtl.Y) : cur;
                                    var q = abs(new Point(num(), num()));
                                    if (!open) { ctx.BeginFigure(cur, true, false); open = true; }
                                    ctx.QuadraticBezierTo(a, q, true, true); lastCtl = a; cur = q; break;
                                }
                            case 'A':
                                {
                                    double rx = Math.Abs(num()), ry = Math.Abs(num()), rot = num();
                                    // drapeaux : parfois collés (« 011 ») : un caractère chacun
                                    Func<bool> flag = () =>
                                    {
                                        string t = tok[p];
                                        if (t.Length > 1 && (t[0] == '0' || t[0] == '1') && t[1] != '.') { tok[p] = t.Substring(1); return t[0] == '1'; }
                                        p++; return t == "1";
                                    };
                                    bool large = flag(), sweep = flag();
                                    var q = abs(new Point(num(), num()));
                                    if (!open) { ctx.BeginFigure(cur, true, false); open = true; }
                                    if (rx == 0 || ry == 0) ctx.LineTo(q, true, true);
                                    else ctx.ArcTo(q, new Size(rx, ry), rot, large, sweep ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, true, true);
                                    cur = q; break;
                                }
                            default: p++; break;
                        }
                    }
                    catch { p++; }
                    last = C;
                }
            }
            return PathGeometry.CreateFromGeometry(sg);
        }

        static Matrix Transform(string s)
        {
            var m = new Matrix();
            if (string.IsNullOrWhiteSpace(s)) return m;
            foreach (Match t in Regex.Matches(s, @"(matrix|translate|scale|rotate|skewX|skewY)\s*\(([^)]*)\)"))
            {
                var n = Nums(t.Groups[2].Value);
                var k = new Matrix();
                switch (t.Groups[1].Value)
                {
                    case "matrix": if (n.Count == 6) k = new Matrix(n[0], n[1], n[2], n[3], n[4], n[5]); break;
                    case "translate": k.Translate(n.Count > 0 ? n[0] : 0, n.Count > 1 ? n[1] : 0); break;
                    case "scale": k.Scale(n.Count > 0 ? n[0] : 1, n.Count > 1 ? n[1] : (n.Count > 0 ? n[0] : 1)); break;
                    case "rotate": if (n.Count >= 3) k.RotateAt(n[0], n[1], n[2]); else if (n.Count > 0) k.Rotate(n[0]); break;
                    case "skewX": if (n.Count > 0) k.Skew(n[0], 0); break;
                    case "skewY": if (n.Count > 0) k.Skew(0, n[0]); break;
                }
                // la transformation écrite à droite s'applique d'abord
                k.Append(m); m = k;
            }
            return m;
        }

        static Brush Paint(string v, double opacity)
        {
            if (v == null) return null;
            v = v.Trim();
            if (v.Length == 0 || v == "none" || v == "transparent") return null;
            if (v == "currentColor") v = "#000000";
            Color c;
            var mu = Regex.Match(v, @"url\(\s*#([^)\s]+)\s*\)");
            if (mu.Success)
            {
                // dégradé : sa première couleur
                XmlElement g;
                if (!_ids.TryGetValue(mu.Groups[1].Value, out g)) return null;
                for (int guard = 0; guard < 4; guard++)
                {
                    var stop = g.GetElementsByTagName("stop").Cast<XmlElement>().FirstOrDefault();
                    if (stop != null)
                    {
                        string sc = stop.GetAttribute("stop-color"); string so;
                        Decls(stop.GetAttribute("style")).TryGetValue("stop-color", out so);
                        if (!string.IsNullOrEmpty(so)) sc = so;
                        return Paint(string.IsNullOrEmpty(sc) ? "#000000" : sc, opacity);
                    }
                    string href = g.GetAttribute("xlink:href"); if (href.Length == 0) href = g.GetAttribute("href");
                    if (!href.StartsWith("#") || !_ids.TryGetValue(href.Substring(1), out g)) break;
                }
                return null;
            }
            var rgb = Regex.Match(v, @"rgba?\(\s*([\d.]+)(%?)\s*,?\s*([\d.]+)(%?)\s*,?\s*([\d.]+)(%?)\s*(?:[,/]\s*([\d.]+))?");
            if (rgb.Success)
            {
                Func<int, byte> ch = g => { double x = double.Parse(rgb.Groups[g].Value, Inv); if (rgb.Groups[g + 1].Value == "%") x = x * 2.55; return (byte)Math.Max(0, Math.Min(255, Math.Round(x))); };
                c = Color.FromRgb(ch(1), ch(3), ch(5));
                if (rgb.Groups[7].Success) opacity *= double.Parse(rgb.Groups[7].Value, Inv);
            }
            else
            {
                if (Regex.IsMatch(v, "^#[0-9a-fA-F]{3}$")) v = "#" + v[1] + v[1] + v[2] + v[2] + v[3] + v[3];
                try { c = (Color)ColorConverter.ConvertFromString(v); } catch { return null; }
            }
            c.A = (byte)Math.Max(0, Math.Min(255, Math.Round(c.A * opacity)));
            var b = new SolidColorBrush(c); b.Freeze();
            return b;
        }

        static List<double> Nums(string s)
        {
            var r = new List<double>();
            foreach (Match m in Regex.Matches(s ?? "", @"[-+]?(\d*\.\d+|\d+\.?)([eE][-+]?\d+)?")) r.Add(double.Parse(m.Value, Inv));
            return r;
        }

        static double Num(string s, double def)
        {
            var n = Nums(s); if (n.Count == 0) return def;
            return s.Trim().EndsWith("%") ? n[0] / 100 : n[0];
        }

        /// <summary>Longueur (px, mm, cm, pt, in ; % non géré → valeur par défaut).</summary>
        static double Len(string s, double def)
        {
            if (string.IsNullOrWhiteSpace(s) || s.Contains("%")) return def;
            var n = Nums(s); if (n.Count == 0) return def;
            string u = s.Trim().ToLowerInvariant();
            if (u.EndsWith("mm")) return n[0] * 96 / 25.4;
            if (u.EndsWith("cm")) return n[0] * 96 / 2.54;
            if (u.EndsWith("in")) return n[0] * 96;
            if (u.EndsWith("pt")) return n[0] * 96 / 72;
            return n[0];
        }
    }
}
