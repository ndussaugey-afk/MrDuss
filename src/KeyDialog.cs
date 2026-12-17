// Fenêtre « Clé API Claude » : l'utilisateur colle sa clé ; elle est vérifiée auprès d'Anthropic
// (requête gratuite sur /v1/models) puis enregistrée dans %APPDATA%\MrDuss\cle-api.txt.
//   MrDuss.exe --cle      ouvre seulement cette fenêtre
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Mesh3D;

namespace Viewer3D
{
    public sealed class KeyDialog : Window
    {
        public const string ConsoleUrl = "https://platform.claude.com/keys/api-keys";
        static readonly Brush Fore = new SolidColorBrush(Color.FromRgb(0xE6, 0xE9, 0xED));
        static readonly Brush Sub = new SolidColorBrush(Color.FromRgb(0x9A, 0xA3, 0xAE));
        static readonly Brush Link = new SolidColorBrush(Color.FromRgb(0x7F, 0xB8, 0xFF));
        static readonly Brush Bad = new SolidColorBrush(Color.FromRgb(0xFF, 0x8A, 0x80));
        static readonly Brush Good = new SolidColorBrush(Color.FromRgb(0x8B, 0xE0, 0x9A));

        readonly PasswordBox _box = new PasswordBox();
        readonly TextBlock _msg = new TextBlock();
        readonly Button _save = new Button(), _cancel = new Button(), _remove = new Button();
        bool _busy;

        public bool Saved { get; private set; }

        /// <summary>Ouvre la fenêtre (modale si owner est donné) ; vrai si une clé a été enregistrée.</summary>
        public static bool Ask(Window owner)
        {
            var d = new KeyDialog();
            if (owner != null && owner.IsVisible) { d.Owner = owner; d.WindowStartupLocation = WindowStartupLocation.CenterOwner; }
            d.ShowDialog();
            return d.Saved;
        }

        public static bool HasSavedKey()
        {
            try
            {
                return File.Exists(ColorAdvisor.KeyFile) &&
                       File.ReadAllLines(ColorAdvisor.KeyFile).Any(l => l.Trim().Length > 20 && !l.Trim().StartsWith("#"));
            }
            catch { return false; }
        }

        public KeyDialog()
        {
            Title = "Clé API Claude – Mr Duss";
            Width = 560; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x22, 0x27));
            var root = new StackPanel { Margin = new Thickness(18) };

            root.Children.Add(Para("Pour reconnaître l'objet, Mr Duss envoie quelques images du modèle à l'API Claude d'Anthropic. " +
                                   "Il faut une clé API d'un compte Console Anthropic (distinct de l'abonnement claude.ai), facturée à l'usage : " +
                                   "environ 0,10 à 0,30 $ par proposition.", Fore));
            var tl = Para("Créer ou copier une clé : ", Fore);
            var h = new Hyperlink(new Run(ConsoleUrl)) { NavigateUri = new Uri(ConsoleUrl), Foreground = Link };
            h.RequestNavigate += (s, e) => { try { Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true }); } catch { } };
            tl.Inlines.Add(h);
            root.Children.Add(tl);

            root.Children.Add(Para("Colle ta clé ici (elle commence par sk-ant-) :", Fore));
            _box.Height = 28; _box.FontSize = 13; _box.Margin = new Thickness(0, 2, 0, 8); _box.VerticalContentAlignment = VerticalAlignment.Center;
            _box.PasswordChanged += delegate { _msg.Text = ""; };
            root.Children.Add(_box);

            bool has = HasSavedKey();
            root.Children.Add(Para((has ? "Une clé est déjà enregistrée : la nouvelle la remplacera.\n" : "") +
                                   "La clé reste sur ce PC, dans " + ColorAdvisor.KeyFile + ". Ne la partage pas.", Sub));
            _msg.TextWrapping = TextWrapping.Wrap; _msg.Margin = new Thickness(0, 4, 0, 8);
            root.Children.Add(_msg);

            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            _remove.Content = "Supprimer la clé enregistrée"; _remove.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
            _save.Content = "Vérifier et enregistrer"; _save.IsDefault = true;
            _cancel.Content = "Fermer"; _cancel.IsCancel = true;
            foreach (var b in new[] { _remove, _save, _cancel }) { b.Padding = new Thickness(12, 5, 12, 5); b.Margin = new Thickness(8, 0, 0, 0); row.Children.Add(b); }
            _save.Click += delegate { SaveClicked(); };
            _remove.Click += delegate { RemoveClicked(); };
            root.Children.Add(row);

            Content = root;
            Loaded += delegate { _box.Focus(); };
        }

        static TextBlock Para(string text, Brush fg)
        {
            return new TextBlock { Text = text, Foreground = fg, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        }

        void Say(string text, Brush b) { _msg.Text = text; _msg.Foreground = b; }

        void SaveClicked()
        {
            if (_busy) return;
            string key = new string(_box.Password.Where(c => !char.IsWhiteSpace(c)).ToArray());
            if (key.Length == 0) { Say("Colle d'abord ta clé dans le champ.", Bad); return; }
            if (!key.StartsWith("sk-ant-") || key.Length < 40)
            {
                Say("Ce texte ne ressemble pas à une clé API Claude : elle commence par sk-ant- et fait une centaine de caractères. " +
                     "Recopie-la entière depuis la Console (bouton de copie à côté de la clé).", Bad);
                return;
            }
            _busy = true; _save.IsEnabled = false; Mouse.OverrideCursor = Cursors.Wait;
            Say("Vérification auprès d'Anthropic…", Sub);
            Task.Run(() => Check(key)).ContinueWith(t =>
            {
                Mouse.OverrideCursor = null; _busy = false; _save.IsEnabled = true;
                int code = t.IsFaulted ? -1 : t.Result;
                if (code == 401 || code == 403)
                {
                    Say("Anthropic refuse cette clé (" + code + "). Vérifie qu'elle est copiée entière et qu'elle n'a pas été révoquée.", Bad);
                    return;
                }
                try { Write(key); }
                catch (Exception ex) { Say("Impossible d'enregistrer la clé : " + ex.Message, Bad); return; }
                Saved = true;
                _box.Clear();
                _remove.Visibility = Visibility.Visible;
                if (code == 200) Say("Clé acceptée par Anthropic et enregistrée. Tu peux fermer cette fenêtre.", Good);
                else Say("Clé enregistrée, mais Anthropic n'a pas pu être joint pour la vérifier (" + (code < 0 ? "pas de connexion" : "code " + code) + ").", Sub);
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        void RemoveClicked()
        {
            if (MessageBox.Show(this, "Supprimer la clé enregistrée sur ce PC ?\nLa reconnaissance par Claude ne fonctionnera plus tant qu'aucune clé n'est remise.",
                                "Clé API Claude", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            try { File.Delete(ColorAdvisor.KeyFile); _remove.Visibility = Visibility.Collapsed; Saved = false; Say("Clé supprimée.", Sub); }
            catch (Exception ex) { Say("Impossible de supprimer : " + ex.Message, Bad); }
        }

        static void Write(string key)
        {
            Directory.CreateDirectory(ColorAdvisor.ConfigDir);
            File.WriteAllText(ColorAdvisor.KeyFile, "# Clé API Claude de Mr Duss - ne pas partager\r\n" + key + "\r\n", new UTF8Encoding(false));
        }

        /// <summary>Requête gratuite (liste des modèles) : 200 = clé valide, 401/403 = refusée, -1 = pas de réponse.</summary>
        static int Check(string key)
        {
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)(3072 | 12288); }
            catch { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; }
            var rq = (HttpWebRequest)WebRequest.Create("https://api.anthropic.com/v1/models?limit=1");
            rq.Method = "GET";
            rq.Timeout = 20000;
            rq.Headers["x-api-key"] = key;
            rq.Headers["anthropic-version"] = "2026-10-21";
            rq.UserAgent = "MrDuss/1.0";
            try
            {
                using (var r = (HttpWebResponse)rq.GetResponse()) return (int)r.StatusCode;
            }
            catch (WebException ex)
            {
                var hr = ex.Response as HttpWebResponse;
                return hr == null ? -1 : (int)hr.StatusCode;
            }
        }
    }
}
