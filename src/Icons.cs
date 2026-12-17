// Petites icônes « en filament » à la Mr Duss : traits épais et arrondis aux couleurs des bobines, avec un reflet clair
// (comme un fil de filament sorti de la buse). Pour les boutons (Label) et la barre de titre des fenêtres (Decorate).
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Viewer3D
{
    public static class FilIcons
    {
        const string B = "#1E88E5", R = "#E72F1D", Y = "#F8C81C", G = "#43B05C", O = "#F3973B", M = "#FF2BD6", C = "#00C8E0", W = "#E8ECF0", S = "#9AA3AD";

        // chaque icône : traits « chemin|couleur » (24 × 24) ; « * » devant la couleur = forme pleine
        static readonly Dictionary<string, string[]> Defs = new Dictionary<string, string[]>
        {
            { "spool", new[] { "M4,12 A8,8 0 1,1 20,12 A8,8 0 1,1 4,12|" + B, "M9,12 A3,3 0 1,1 15,12 A3,3 0 1,1 9,12|" + W, "M20,12 C22,15 21,19 17,21|" + B } },
            { "propose", new[] { "M4,20 L14,10|" + O, "M17,3 L17.8,6.2 L21,7 L17.8,7.8 L17,11 L16.2,7.8 L13,7 L16.2,6.2 Z|*" + Y, "M7,4 V7 M5.5,5.5 H8.5|" + C, "M20,15 V18 M18.5,16.5 H21.5|" + M } },
            { "origin", new[] { "M12,3 L20,7.5 L12,12 L4,7.5 Z|" + Y, "M4,7.5 V16.5 L12,21 V12|" + B, "M20,7.5 V16.5 L12,21|" + R } },
            { "gradient", new[] { "M3,8 Q7.5,4 12,8 T21,8|" + B, "M3,13 Q7.5,9 12,13 T21,13|" + G, "M3,18 Q7.5,14 12,18 T21,18|" + Y } },
            { "range", new[] { "M4,9 A5,5 0 1,1 14,9 A5,5 0 1,1 4,9|" + R, "M10,9 A5,5 0 1,1 20,9 A5,5 0 1,1 10,9|" + B, "M7,15 A5,5 0 1,1 17,15 A5,5 0 1,1 7,15|" + Y } },
            { "refimage", new[] { "M3,5 H21 V19 H3 Z|" + W, "M5,17 L10,11 L13,14 L16,10 L19,17|" + G, "M14.4,8 A1.6,1.6 0 1,1 17.6,8 A1.6,1.6 0 1,1 14.4,8|*" + Y } },
            { "photo", new[] { "M3,8 H8 L9.5,5.5 H14.5 L16,8 H21 V19 H3 Z|" + W, "M8.5,13.5 A3.5,3.5 0 1,1 15.5,13.5 A3.5,3.5 0 1,1 8.5,13.5|" + C, "M18,10.5 H19|" + R } },
            { "undo", new[] { "M9,7 L4,11 L9,15|" + O, "M4,11 H14 C17.5,11 20,13.5 20,17|" + O } },
            { "redo", new[] { "M15,7 L20,11 L15,15|" + G, "M20,11 H10 C6.5,11 4,13.5 4,17|" + G } },
            { "what", new[] { "M8.5,8.5 C8.5,4.5 15.5,4.5 15.5,9 C15.5,11.5 12,11.8 12,14.5|" + M, "M10.6,18.6 A1.4,1.4 0 1,1 13.4,18.6 A1.4,1.4 0 1,1 10.6,18.6|*" + M } },
            { "hueforge", new[] { "M3,19.5 H21|" + S, "M5,16 H19|" + B, "M7.5,12.5 H16.5|" + G, "M10,9 H14|" + Y, "M17,3.5 L18,5 M20.5,5 L19,6 M14.5,5 L16,6|" + O } },
            { "litho", new[] { "M3,6 H10|" + W, "M3,10 H10|" + "#C9CED4", "M3,14 H10|" + S, "M3,18 H10|" + "#6B737C", "M14,12 A4,4 0 1,1 22,12 A4,4 0 1,1 14,12|*" + Y, "M18,3 V5 M18,19 V21 M12.5,7 L13.8,8.2|" + Y } },
            { "decal", new[] { "M5,5 H19 V14 L14,19 H5 Z|" + C, "M14,19 V14 H19|" + M, "M8.5,9 L10,11 L13.5,7.5|" + Y } },
            { "cut", new[] { "M4.4,17 A2.6,2.6 0 1,1 9.6,17 A2.6,2.6 0 1,1 4.4,17|" + R, "M14.4,17 A2.6,2.6 0 1,1 19.6,17 A2.6,2.6 0 1,1 14.4,17|" + R, "M8.8,15.2 L17,4|" + W, "M15.2,15.2 L7,4|" + W } },
            { "send", new[] { "M8,3 H16 V8 L13,12 H11 L8,8 Z|" + S, "M12,12 V15 C12,19 15,20.5 19,20.5|" + O } },
            { "retouch", new[] { "M4,8 H20|" + W, "M4,16 H20|" + W, "M7,8 A2,2 0 1,1 11,8 A2,2 0 1,1 7,8|*" + B, "M13,16 A2,2 0 1,1 17,16 A2,2 0 1,1 13,16|*" + O } },
            { "key", new[] { "M3.5,12 A4,4 0 1,1 11.5,12 A4,4 0 1,1 3.5,12|" + Y, "M11.5,12 H21 M18,12 V15.5 M15,12 V14.5|" + Y } },
            { "price", new[] { "M3,12 L12,3 H20 V11 L11,20 Z|" + G, "M15,8 A1.3,1.3 0 1,1 17.6,8 A1.3,1.3 0 1,1 15,8|*" + W } },
            { "logic", new[] { "M9,6.5 A3,3 0 1,1 15,6.5 A3,3 0 1,1 9,6.5|*#F2C29B", "M9,5.2 C10,3.2 14,3.2 15,5.2|#6D4328", "M7,21 V15 C7,11.5 17,11.5 17,15 V21|" + B, "M10.2,6.6 H10.8 M13.2,6.6 H13.8|#2B2B2B" } },
            { "art", new[] { "M12,3 C6,3 3,7.5 3,12 C3,17 7,21 12,21 C13.5,21 14,20 13.5,18.8 C13,17.5 13.8,16.5 15.2,16.5 H17 C19.5,16.5 21,14.8 21,12 C21,7 17,3 12,3 Z|" + W,
                             "M6.5,10 A1.6,1.6 0 1,1 9.7,10 A1.6,1.6 0 1,1 6.5,10|*" + R, "M10.4,6.8 A1.6,1.6 0 1,1 13.6,6.8 A1.6,1.6 0 1,1 10.4,6.8|*" + Y,
                             "M14.4,10 A1.6,1.6 0 1,1 17.6,10 A1.6,1.6 0 1,1 14.4,10|*" + B, "M6.6,14.6 A1.6,1.6 0 1,1 9.8,14.6 A1.6,1.6 0 1,1 6.6,14.6|*" + G } },
            { "unique", new[] { "M5,12 A7,7 0 1,1 19,12 A7,7 0 1,1 5,12|*" + R, "M5,12 A7,7 0 1,1 19,12 A7,7 0 1,1 5,12|" + "#FF6B5B", "M9,9.5 A3.5,3.5 0 0,1 12,8|" + W } },
            { "stop", new[] { "M8,3 H16 L21,8 V16 L16,21 H8 L3,16 V8 Z|*" + R, "M8,3 H16 L21,8 V16 L16,21 H8 L3,16 V8 Z|#FF6B5B", "M8.5,12 H15.5|" + W } },
            { "text", new[] { "M5,20 L12,4 L19,20|" + R, "M8.2,14 H15.8|" + B, "M3,22 H21|" + Y } },
            { "idea", new[] { "M7.5,13.5 A5.5,5.5 0 1,1 16.5,13.5 L15,16.5 H9 Z|*" + Y, "M9.5,19 H14.5|" + S, "M10.5,21.5 H13.5|" + S } },
            { "printers", new[] { "M3,4 H21 V20 H3 Z|" + S, "M3,8 H21|" + S, "M9,8 V11 L12,13.5 L15,11 V8|" + O, "M7,17.5 H17|" + B } },
        };

        static Brush Br(string hex) { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); }

        public static FrameworkElement Icon(string kind, double size = 18)
        {
            var c = new Canvas { Width = 24, Height = 24 };
            string[] defs;
            if (!Defs.TryGetValue(kind, out defs)) defs = Defs["spool"];
            foreach (var d in defs)
            {
                var parts = d.Split('|');
                bool fill = parts[1].StartsWith("*");
                string col = parts[1].TrimStart('*');
                var g = Geometry.Parse(parts[0]);
                if (fill) { c.Children.Add(new Path { Data = g, Fill = Br(col) }); continue; }
                // le fil : trait épais et rond, puis un reflet clair décalé, comme un filament bien rond
                c.Children.Add(new Path { Data = g, Stroke = Br(col), StrokeThickness = 2.7, StrokeStartLineCap = PenLineCap.Round,
                                          StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round });
                c.Children.Add(new Path { Data = g, Stroke = Brushes.White, Opacity = 0.45, StrokeThickness = 0.8, StrokeStartLineCap = PenLineCap.Round,
                                          StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                                          RenderTransform = new TranslateTransform(-0.5, -0.55) });
            }
            return new Viewbox { Width = size, Height = size, Child = c, VerticalAlignment = VerticalAlignment.Center,
                                 Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, BlurRadius = 3, ShadowDepth = 1, Opacity = 0.45 } };
        }

        /// <summary>Contenu de bouton : icône en filament + texte.</summary>
        public static object Label(string kind, string text)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            var ic = Icon(kind); ic.Margin = new Thickness(0, 0, 6, 0);
            sp.Children.Add(ic);
            sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
            return sp;
        }

        /// <summary>
        /// Cadre « filament déroulé » : un fil de filament FDM bien rond (dégradé + reflet + petites stries d'extrusion) fait le tour de la case,
        /// part d'une petite icône dans le coin et finit par une boucle libre en bas à droite.
        /// </summary>
        public static FrameworkElement Frame(UIElement child, string hex, string icon)
        {
            var c = (Color)ColorConverter.ConvertFromString(hex);
            Func<double, Color> light = t => Color.FromRgb((byte)(c.R + (255 - c.R) * t), (byte)(c.G + (255 - c.G) * t), (byte)(c.B + (255 - c.B) * t));
            Func<double, Color> dark = t => Color.FromRgb((byte)(c.R * (1 - t)), (byte)(c.G * (1 - t)), (byte)(c.B * (1 - t)));
            var g = new Grid { Margin = new Thickness(0, 4, 4, 12) };
            var fil = new LinearGradientBrush(new GradientStopCollection { new GradientStop(light(0.45), 0), new GradientStop(c, 0.45), new GradientStop(dark(0.35), 1) }, 45);
            g.Children.Add(new Border { Child = child, BorderBrush = fil, BorderThickness = new Thickness(3.5), CornerRadius = new CornerRadius(12),
                                        Padding = new Thickness(9, 13, 9, 9), Margin = new Thickness(5, 7, 0, 0), Background = new SolidColorBrush(Color.FromArgb(0x16, c.R, c.G, c.B)) });
            // stries d'extrusion et reflet : le fil a l'air rond
            g.Children.Add(new Rectangle { RadiusX = 10.5, RadiusY = 10.5, Stroke = new SolidColorBrush(Color.FromArgb(0x50, 0, 0, 0)), StrokeThickness = 3.5,
                                           StrokeDashArray = new DoubleCollection { 0.3, 1.4 }, Margin = new Thickness(6.75, 8.75, 1.75, 1.75), IsHitTestVisible = false });
            g.Children.Add(new Border { BorderBrush = new SolidColorBrush(Color.FromArgb(0x80, 255, 255, 255)), BorderThickness = new Thickness(1, 1, 0, 0),
                                        CornerRadius = new CornerRadius(11), Margin = new Thickness(5.6, 7.6, 1, 1), IsHitTestVisible = false });
            // le bout du fil qui se déroule, en bas à droite
            var tail = new Path { Data = Geometry.Parse("M0,2 C6,2 10,6 8,11 C7,14 2,13 3,9"), Stroke = fil, StrokeThickness = 3.5,
                                  StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                                  HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, -6, -10), IsHitTestVisible = false };
            g.Children.Add(tail);
            // la petite icône d'où part le fil
            var ic = Icon(icon, 22); ic.HorizontalAlignment = HorizontalAlignment.Left; ic.VerticalAlignment = VerticalAlignment.Top;
            ic.Margin = new Thickness(-3, -3, 0, 0); ic.IsHitTestVisible = false;
            g.Children.Add(new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = new SolidColorBrush(Color.FromRgb(0x23, 0x28, 0x30)),
                                        BorderBrush = fil, BorderThickness = new Thickness(2), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                                        Margin = new Thickness(-4, -4, 0, 0), IsHitTestVisible = false, Child = Icon(icon, 16) });
            return g;
        }

        static bool _hooked;

        /// <summary>Chaque fenêtre de Mr Duss reçoit son icône en filament à l'ouverture, d'après son titre.</summary>
        public static void HookAllWindows()
        {
            if (_hooked) return;
            _hooked = true;
            EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((s, e) =>
            {
                var w = s as Window;
                if (w != null && w.Icon == null) Decorate(w, KindOfTitle(w.Title ?? ""));
            }));
        }

        static string KindOfTitle(string t)
        {
            t = t.ToLowerInvariant();
            if (t.Contains("quoi")) return "what";
            if (t.Contains("plaque image")) return "hueforge";
            if (t.Contains("couper")) return "cut";
            if (t.Contains("gamme")) return "range";
            if (t.Contains("retouch")) return "retouch";
            if (t.Contains("clé api")) return "key";
            if (t.Contains("prix")) return "price";
            if (t.Contains("plusieurs imprimantes")) return "printers";
            if (t.Contains("imprimer") || t.Contains("slicer") || t.Contains("envoyer")) return "send";
            return "spool";
        }

        /// <summary>Icône de la fenêtre (barre de titre et barre des tâches).</summary>
        public static void Decorate(Window w, string kind)
        {
            try
            {
                var fe = Icon(kind, 64); fe.Effect = null;
                var host = new Border { Width = 64, Height = 64, Child = fe };
                host.Measure(new Size(64, 64)); host.Arrange(new Rect(0, 0, 64, 64)); host.UpdateLayout();
                var bmp = new RenderTargetBitmap(64, 64, 96, 96, PixelFormats.Pbgra32);
                bmp.Render(host); bmp.Freeze();
                w.Icon = bmp;
            }
            catch { }
        }
    }
}
