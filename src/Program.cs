using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ToothVibe
{
    public static class Program
    {
        [STAThread]
        static void Main()
        {
            bool createdNew;
            Mutex mutex = new Mutex(true, "ToothVibe.SingleInstance", out createdNew);
            if (!createdNew)
            {
                MessageBox.Show("ToothVibe est déjà ouvert.\nRetrouvez la fenêtre dans la barre des taches.",
                    "ToothVibe", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            CrashLog.Install();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Boot.Load();
            Store.DataDir = Boot.DataFolder;

            // Nettoyage des restes d'un plantage précédent : le repertoire
            // temporaire prive ne doit jamais conserver de fichiers dechiffres.
            try { Store.SweepTempDir(); } catch { }

            // Verrou mono-ecrivain (dossier local ou NAS) : si un autre
            // poste ecrit, ce poste ouvre en lecture seule.
            string lockReason;
            if (!NasLock.Acquire(out lockReason))
            {
                Store.WritesBlocked = true;
                Store.WritesBlockedReason = lockReason;
                MessageBox.Show(
                    "Le dossier de données est en cours d'utilisation par un autre poste (" + lockReason + ").\n\n" +
                    "ToothVibe s'ouvre en LECTURE SEULE : vos données sont accessibles mais les modifications ne seront pas enregistrees.\n" +
                    "Fermez ToothVibe sur l'autre poste, puis utilisez Paramètres pour reprendre la main.",
                    "ToothVibe - lecture seule", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            // Coffre de cle : déverrouillage (DPAPI ou phrase de recuperation).
            string freshPassphrase = null;
            string keyPath = Vault.KeyPathFor(Store.DataDir);
            if (File.Exists(keyPath))
            {
                if (!Vault.UnlockWithDpapi(Store.DataDir))
                {
                    if (!AskRecoveryPassphrase())
                    {
                        MessageBox.Show(
                            "Le coffre de données ne peut pas etre ouvert sur ce compte Windows.\n" +
                            "Utilisez la phrase de recuperation recue lors de l'installation, ou ouvrez ToothVibe depuis le compte Windows d'origine.",
                            "ToothVibe", MessageBoxButtons.OK, MessageBoxIcon.Stop);
                        return;
                    }
                }
            }
            else
            {
                freshPassphrase = Vault.CreateNew(Store.DataDir);
            }

            Store.Load();

            // Conteneur illisible alors que des archives existent : JAMAIS de
            // base vide ni d'assistant ici -- restauration ou autre dossier.
            if (Store.UnreadableContainer)
            {
                if (!RecoverDataScreen()) return;
            }

            LicenseState.Evaluate();

            if (LicenseState.ReadOnly)
            {
                DialogResult r = MessageBox.Show(
                    "La période d'essai est terminée et aucune licence valide n'est installee.\n\n" +
                    "ToothVibe s'ouvre en LECTURE SEULE : vos données restent accessibles et exportables.\n" +
                    "Pour ecrire a nouveau, installez une licence (Paramètres > Licence et support).\n\n" +
                    "Ouvrir quand meme ?",
                    "ToothVibe - licence", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (r == DialogResult.No) return;
            }
            else if (LicenseState.Mode == "trial" || LicenseState.Mode == "grace")
            {
                MessageBox.Show(LicenseState.StatusText() + ".\n\n" +
                    (LicenseState.Mode == "grace"
                        ? "Pensez a renouveler votre licence (Paramètres > Licence et support) pour conserver l'accès en ecriture."
                        : "Toutes les fonctions sont accessibles pendant l'essai."),
                    "ToothVibe - licence", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }

            if (Store.Data.Users.Count == 0)
            {
                using (WizardForm w = new WizardForm(freshPassphrase))
                {
                    if (w.ShowDialog() != DialogResult.OK) return;
                }
                LicenseState.Evaluate();
            }

            try
            {
                while (true)
                {
                    using (LoginForm login = new LoginForm())
                    {
                        if (login.ShowDialog() != DialogResult.OK) return;
                    }
                    Application.Run(new MainForm());
                    return;
                }
            }
            finally
            {
                BackupEngine.OnExit();
                NasLock.Release();
                Store.CleanupTempFiles();
            }
        }

        // Écran "Données illisibles" : restauration d'une archive, choix d'un
        // autre dossier de données, ou sortie. Le conteneur abime n'est jamais
        // ecrase (une copie .corrupt-<date> a ete conservée au chargement).
        private static bool RecoverDataScreen()
        {
            List<BackupInfo> backups = BackupEngine.ListBackups(BackupEngine.TargetFolder());
            backups.AddRange(BackupEngine.ListBackups(Store.BackupDir));
            List<BackupInfo> unique = new List<BackupInfo>();
            foreach (BackupInfo b in backups)
                if (!unique.Exists(x => x.Path == b.Path)) unique.Add(b);

            using (TvForm f = new TvForm())
            {
                f.Text = "ToothVibe - données illisibles";
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.StartPosition = FormStartPosition.CenterScreen;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.ShowInTaskbar = false;
                f.Font = new Font("Segoe UI", 9.5f);
                f.BackColor = Theme.Bg;
                f.ClientSize = new Size(640, 300);

                Label title = Ui.Caption("Le fichier de données chiffre n'a pas pu etre lu.", true, 13);
                title.ForeColor = Theme.Danger;
                title.Dock = DockStyle.Top;
                title.Padding = new Padding(16, 16, 16, 4);
                f.Controls.Add(title);

                Label body = Ui.Muted(
                    "Ni le fichier de données, ni son instantane de secours n'ont pu etre ouverts (fichier endommage ou cle invalide).\n" +
                    "Aucune donnee n'a ete ecrasee : une copie du fichier abime a ete conservée a côté (*.corrupt-*).\n" +
                    (unique.Count > 0
                        ? unique.Count + " archive(s) de sauvegarde chiffrée(s) peuve" + (unique.Count > 1 ? "nt" : "t") + " etre restauree(s)."
                        : "Aucune archive de sauvegarde n'a ete trouvee."));
                body.Dock = DockStyle.Top;
                body.Padding = new Padding(16, 4, 16, 8);
                f.Controls.Add(body);

                ComboBox list = Ui.Combo();
                list.Dock = DockStyle.Top;
                list.Padding = new Padding(16, 0, 16, 0);
                foreach (BackupInfo b in unique)
                    list.Items.Add(Path.GetFileName(b.Path) + "  (" + b.Date.ToString("dd/MM/yyyy HH:mm") + ")");
                if (list.Items.Count > 0) list.SelectedIndex = 0;
                f.Controls.Add(list);

                FlowLayoutRow row = new FlowLayoutRow(f);

                FlatButton quit = FlatButton.SecondaryBtn("Quitter");
                quit.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
                row.Controls.Add(quit);

                FlatButton folder = FlatButton.SecondaryBtn("Choisir un autre dossier de données...");
                folder.Click += delegate
                {
                    using (FolderBrowserDialog d = new FolderBrowserDialog())
                    {
                        d.Description = "Dossier des données chiffrées (local ou \\\\NAS\\ToothVibe).";
                        d.ShowNewFolderButton = true;
                        if (d.ShowDialog(f) != DialogResult.OK) return;
                        Boot.DataFolder = d.SelectedPath;
                        Boot.Save();
                    }
                    Ui.Info(f, "Dossier enregistré. ToothVibe va redemarrer.");
                    f.DialogResult = DialogResult.Cancel;
                    f.Close();
                    System.Threading.Thread.Sleep(400);
                    try { Application.Restart(); } catch { }
                };
                row.Controls.Add(folder);

                FlatButton restore = FlatButton.PrimaryBtn("Restaurer cette sauvegarde");
                restore.Enabled = unique.Count > 0;
                restore.Click += delegate
                {
                    int idx = Math.Max(0, list.SelectedIndex);
                    if (idx >= unique.Count) return;
                    try
                    {
                        BackupEngine.Restore(unique[idx].Path);
                        Store.Data = new AppData();
                        Store.Load();
                        if (!Store.UnreadableContainer)
                        {
                            Ui.Info(f, "Sauvegarde restauree et vérifiée. ToothVibe continue son démarrage.");
                            f.DialogResult = DialogResult.OK;
                            f.Close();
                        }
                        else
                        {
                            Ui.Error(f, "La restauration n'a pas donne un dossier lisible. Reessayez avec une autre archive.");
                        }
                    }
                    catch (Exception ex) { Ui.Error(f, "Restauration impossible : " + ex.Message); }
                };
                row.Controls.Add(restore);

                return f.ShowDialog() == DialogResult.OK;
            }
        }

        // Demande la phrase de recuperation quand le DPAPI local ne suffit pas
        // (autre poste Windows, autre compte, restauration NAS).
        private static bool AskRecoveryPassphrase()
        {
            for (int attempt = 0; ; attempt++)
            {
                using (RecoveryDialog d = new RecoveryDialog(attempt))
                {
                    if (d.ShowDialog() != DialogResult.OK) return false;
                    if (Vault.UnlockWithPassphrase(Store.DataDir, d.Passphrase)) return true;
                    if (attempt >= 4)
                    {
                        Thread.Sleep(1000 * Math.Min(attempt - 3, 5));
                    }
                }
            }
        }
    }

    // Boite de saisie de la phrase de recuperation.
    public class RecoveryDialog : TvForm
    {
        public string Passphrase = "";
        private TextBox _input;

        public RecoveryDialog(int attempt)
        {
            Text = "ToothVibe - phrase de recuperation";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            MaximizeBox = false; MinimizeBox = false;
            ClientSize = new Size(480, 210);
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;

            Label hint = Ui.Muted(
                "Ce poste Windows n'a pas encore ouvert le coffre de ces données.\n" +
                "Saisissez la phrase de recuperation fournie lors de l'installation.");
            hint.Dock = DockStyle.Top;
            hint.Height = 40;
            hint.Padding = new Padding(16, 12, 16, 0);
            Controls.Add(hint);

            Label l = Ui.Caption("Phrase de recuperation", false, 9);
            l.ForeColor = Theme.Muted; l.Dock = DockStyle.Top; l.Padding = new Padding(16, 6, 16, 0);
            Controls.Add(l);

            _input = new TextBox();
            _input.Dock = DockStyle.Top;
            _input.Font = new Font("Segoe UI", 11f);
            _input.UseSystemPasswordChar = true;
            Controls.Add(_input);

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton ok = FlatButton.PrimaryBtn("Ouvrir le coffre");
            ok.Click += delegate { Passphrase = _input.Text; DialogResult = DialogResult.OK; Close(); };
            FlatButton quit = FlatButton.GhostBtn("Quitter");
            quit.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            row.Controls.Add(ok);
            row.Controls.Add(quit);
            _input.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) ok.PerformClick(); };
            if (attempt > 0)
            {
                Label err = Ui.Muted(attempt >= 5 ? "Phrase incorrecte. Tentatives rapprochees ralenties par sécurité." : "Phrase incorrecte.");
                err.ForeColor = Theme.Danger;
                err.Dock = DockStyle.Top;
                err.Padding = new Padding(16, 2, 16, 0);
                Controls.Add(err);
            }
            ActiveControl = _input;
        }
    }

    // ------------------------------------------------------------------
    // Premier lancement : identité du cabinet, compte administrateur,
    // phrase de recuperation du coffre chiffre.
    // ------------------------------------------------------------------
    public class WizardForm : TvForm
    {
        private int _step = 0;
        private Panel _body;
        private FlatButton _next;
        private TextBox _rs, _siret, _mail, _tel, _name, _email, _pw1, _pw2;
        private Label _hint;
        private ComboBox _tva;
        private string _passphrase;

        public WizardForm(string recoveryPassphrase)
        {
            _passphrase = recoveryPassphrase;
            Text = "ToothVibe - première utilisation";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;   // TvForm gere AutoScaleDimensions + AutoScaleMode.Dpi
            ClientSize = new Size(640, 560);
            MinimumSize = new Size(620, 540);    // jamais plus etroit que la mise en page
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 92;
            header.BackColor = Theme.Primary;
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                string title = "Bienvenue dans ToothVibe";
                string sub = "Configuration en 3 etapes - moins de 5 minutes. Vos données restent sur ce poste, chiffrées.";
                Font fTitle = new Font("Segoe UI", 16f, FontStyle.Bold);
                Font fSub = new Font("Segoe UI", 9f);
                // largeurs calculees sur la fenêtre reelle : plus de texte coupe
                Rectangle rTitle = new Rectangle(24, 8, header.Width - 48, 42);
                Rectangle rSub = new Rectangle(24, 46, header.Width - 48, 40);
                TextRenderer.DrawText(e.Graphics, title, fTitle, rTitle, Color.White,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                TextRenderer.DrawText(e.Graphics, sub, fSub, rSub, Color.FromArgb(197, 225, 235),
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak);
            };
            Controls.Add(header);

            _body = new Panel();
            _body.Dock = DockStyle.Fill;
            _body.BackColor = Theme.Panel;
            _body.Padding = new Padding(28, 20, 28, 10);
            Controls.Add(_body);
            _body.BringToFront();

            FlowLayoutRow row = new FlowLayoutRow(this);
            _next = FlatButton.PrimaryBtn("Suivant");
            _next.Click += Next;
            row.Controls.Add(_next);
            FlatButton quit = FlatButton.GhostBtn("Quitter");
            quit.Click += delegate { Close(); };
            row.Controls.Add(quit);

            BuildStep0();
        }

        private void BuildStep0()
        {
            _step = 0;
            _body.Controls.Clear();
            _hint = Ui.Muted("Les champs marques * sont obligatoires. Ces informations figureront sur vos devis.");
            _hint.Dock = DockStyle.Top;   // AutoSize : retour a la ligne sur la largeur disponible
            _body.Controls.Add(_hint);

            Label gap = Ui.Muted("");
            gap.Dock = DockStyle.Top;
            gap.Height = 20;
            _body.Controls.Add(gap);

            _rs = Ui.Input(); _siret = Ui.Input(); _mail = Ui.Input(); _tel = Ui.Input();
            _tva = Ui.Combo();
            _tva.Items.Add("Exonéré de TVA (art. 261-4-1° du CGI — actes médicaux)");
            _tva.Items.Add("Franchise en base TVA (art. 293 B du CGI — micro-entreprise)");
            _tva.Items.Add("TVA applicable");
            _tva.SelectedIndex = 0;

            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Top;
            t.ColumnCount = 2;
            t.RowCount = 5;
            t.AutoSize = true;   // hauteur calculee, jamais coupee en DPI élevé
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62f));

            AddField(t, "Raison sociale du cabinet *", _rs);
            AddField(t, "SIRET", _siret);
            AddField(t, "E-mail du cabinet", _mail);
            AddField(t, "Téléphone", _tel);
            AddField(t, "Régime TVA (devis et factures)", _tva);
            _body.Controls.Add(t);

            Label sep = new Label(); sep.Height = 12; sep.Dock = DockStyle.Top; _body.Controls.Add(sep);

            Label title = Ui.Caption("Étape 1 sur 3 - Identité du cabinet", true, 12);
            title.Dock = DockStyle.Top;
            _body.Controls.Add(title);

            _next.Text = "Suivant";
            _rs.Focus();
        }

        private void BuildStep1()
        {
            _step = 1;
            _body.Controls.Clear();
            _hint = Ui.Muted("Mot de passe : 10 caractères minimum, melanger lettres et chiffres. Il protege les dossiers patients.");
            _hint.Dock = DockStyle.Top;
            _body.Controls.Add(_hint);

            Label gap = Ui.Muted(""); gap.Dock = DockStyle.Top; gap.Height = 16; _body.Controls.Add(gap);

            _name = Ui.Input(); _email = Ui.Input(); _pw1 = Ui.Input(); _pw2 = Ui.Input();
            _pw1.UseSystemPasswordChar = true; _pw2.UseSystemPasswordChar = true;
            _pw1.TextChanged += CheckPw; _pw2.TextChanged += CheckPw;

            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Top;
            t.ColumnCount = 2;
            t.RowCount = 4;
            t.AutoSize = true;   // hauteur calculee, jamais coupee en DPI élevé
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62f));
            AddField(t, "Nom affiche (ex : Dr Martin) *", _name);
            AddField(t, "E-mail (identifiant) *", _email);
            AddField(t, "Mot de passe *", _pw1);
            AddField(t, "Confirmation *", _pw2);
            _body.Controls.Add(t);

            Label sep = new Label(); sep.Height = 12; sep.Dock = DockStyle.Top; _body.Controls.Add(sep);

            Label title = Ui.Caption("Étape 2 sur 3 - Compte administrateur", true, 12);
            title.Dock = DockStyle.Top;
            _body.Controls.Add(title);

            _next.Text = "Suivant";
            _name.Focus();
        }

        // Étape 3 : phrase de recuperation du coffre chiffre (montree une
        // seule fois ; l'utilisateur confirme qu'il l'a enregistrée).
        private void BuildStep2()
        {
            _step = 2;
            _body.Controls.Clear();
            _next.Enabled = false;

            Label title = Ui.Caption("Étape 3 sur 3 - Phrase de recuperation", true, 12);
            title.Dock = DockStyle.Top;
            _body.Controls.Add(title);

            Label sep = new Label(); sep.Height = 10; sep.Dock = DockStyle.Top; _body.Controls.Add(sep);

            Label intro = Ui.Muted(
                "Vos données sont chiffrées (AES-256). Ce code de recuperation (120 bits d'alea) permet de rouvrir le coffre si ce poste " +
                "Windows est remplace ou si les données sont deplacees. Il n'est montre qu'une seule fois : recopiez-le ou enregistrez-le maintenant.");
            intro.Dock = DockStyle.Top;   // AutoSize : hauteur adaptee, texte retourne a la ligne
            _body.Controls.Add(intro);

            TextBox phrase = new TextBox();
            phrase.ReadOnly = true;
            phrase.Dock = DockStyle.Top;
            phrase.Font = new Font("Consolas", 12f);
            phrase.Text = _passphrase;
            phrase.BackColor = Theme.PrimaryLight;
            phrase.Height = 34;
            _body.Controls.Add(phrase);

            FlowLayoutPanel btns = new FlowLayoutPanel();
            btns.Dock = DockStyle.Top;
            btns.AutoSize = true;
            btns.FlowDirection = FlowDirection.RightToLeft;
            btns.Padding = new Padding(0, 6, 0, 6);
            FlatButton copy = FlatButton.SecondaryBtn("Copier le code");
            copy.AutoSize = true;   // le texte entier reste visible, quel que soit l'échelle
            copy.Click += delegate { try { Clipboard.SetText(_passphrase); Ui.Notify("Code copie."); } catch { } };
            btns.Controls.Add(copy);
            FlatButton print = FlatButton.SecondaryBtn("Enregistrer dans un fichier...");
            print.AutoSize = true;
            print.Click += delegate
            {
                using (SaveFileDialog d = new SaveFileDialog())
                {
                    d.Filter = "Fichier texte|*.txt";
                    d.FileName = "ToothVibe-recuperation.txt";
                    if (d.ShowDialog(this) == DialogResult.OK)
                    {
                        System.IO.File.WriteAllText(d.FileName,
                            "ToothVibe - phrase de recuperation du coffre de données.\r\n\r\n" + _passphrase +
                            "\r\n\r\nGardez ce document hors de l'ordinateur du cabinet (imprimé dans un coffre, par exemple).\r\n" +
                            "Sans elle, les données ne peuvent pas etre restaurees sur un autre poste.\r\n", Encoding.UTF8);
                        Ui.Notify("Phrase enregistrée.");
                    }
                }
            };
            btns.Controls.Add(print);
            _body.Controls.Add(btns);

            Label gap = new Label(); gap.Height = 10; gap.Dock = DockStyle.Top; _body.Controls.Add(gap);

            CheckBox saved = new CheckBox();
            saved.AutoSize = true;
            saved.Text = "J'ai enregistré ce code en lieu sûr (imprimé ou sauvegarde hors du poste)";
            saved.CheckedChanged += delegate { _next.Enabled = saved.Checked; };
            _body.Controls.Add(saved);
            saved.BringToFront();

            _next.Text = "Terminer";
        }

        private void AddField(TableLayoutPanel t, string label, Control input)
        {
            Label l = new Label();
            l.Text = label;
            l.Dock = DockStyle.Fill;
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.ForeColor = Theme.Muted;
            t.Controls.Add(l);
            input.Dock = DockStyle.Fill;
            input.Margin = new Padding(0, 6, 0, 6);
            t.Controls.Add(input);
        }

        private void CheckPw(object sender, EventArgs e)
        {
            string issue = Store.PasswordIssue(_pw1.Text);
            if (issue != null)
            {
                _hint.Text = "Mot de passe : " + issue;
                _hint.ForeColor = Theme.Danger;
                _next.Enabled = false;
                return;
            }
            if (_pw1.Text != _pw2.Text)
            {
                _hint.Text = "Les deux mots de passe ne sont pas identiques.";
                _hint.ForeColor = Theme.Danger;
                _next.Enabled = false;
                return;
            }
            _hint.Text = "Mot de passe valide.";
            _hint.ForeColor = Theme.Ok;
            _next.Enabled = true;
        }

        private void Next(object sender, EventArgs e)
        {
            if (_step == 0)
            {
                if (string.IsNullOrEmpty(_rs.Text.Trim()))
                {
                    Ui.Error(this, "La raison sociale du cabinet est obligatoire.");
                    return;
                }
                Store.Data.Settings.RaisonSociale = _rs.Text.Trim();
                Store.Data.Settings.Siret = _siret.Text.Trim();
                Store.Data.Settings.Email = _mail.Text.Trim();
                Store.Data.Settings.Telephone = _tel.Text.Trim();
                Store.Data.Settings.TvaMode = _tva.SelectedIndex == 2 ? "tva" : (_tva.SelectedIndex == 1 ? "franchise" : "exonere");
                BuildStep1();
                return;
            }
            if (_step == 1)
            {
                if (string.IsNullOrEmpty(_name.Text.Trim()) || string.IsNullOrEmpty(_email.Text.Trim()))
                {
                    Ui.Error(this, "Le nom affiche et l'e-mail sont obligatoires.");
                    return;
                }
                string issue = Store.PasswordIssue(_pw1.Text);
                if (issue != null) { Ui.Error(this, "Mot de passe trop faible : " + issue); return; }
                if (_pw1.Text != _pw2.Text) { Ui.Error(this, "Les deux mots de passe ne sont pas identiques."); return; }
                if (_passphrase != null)
                {
                    BuildStep2();
                    return;
                }
                Finish();
                return;
            }
            // étape 2 : confirmation faite
            Finish();
        }

        private void Finish()
        {
            try
            {
                // Premier administrateur : aucun utilisateur n'existe encore,
                // donc aucune session n'est ouverte. CreateInitialAdmin est
                // autorisee uniquement dans ce cas et ouvre la session.
                Store.CreateInitialAdmin(_email.Text, _name.Text, _pw1.Text);
                Store.Audit("install.wizard", "cabinet", "", "Installation terminée - cabinet " + Store.Data.Settings.RaisonSociale);
                Store.Save();
                BackupEngine.MaybeScheduled(DateTime.Now);
                Ui.Info(this, "Le cabinet est configure.\n\nLes données sont chiffrées et enregistrees dans :\n" + Store.DataDir +
                    "\n\nDes sauvegardes chiffrées sont creees automatiquement dans :\n" + BackupEngine.TargetFolder() +
                    "\n\nPensez a copier les sauvegardes sur un disque externe ou un NAS.");
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
            }
        }
    }

    // ------------------------------------------------------------------
    // Connexion (avec mise a niveau transparente des anciens mots de passe).
    // ------------------------------------------------------------------
    public class LoginForm : TvForm
    {
        private ComboBox _users;
        private TextBox _pw;
        private int _fails = 0;

        public LoginForm()
        {
            Text = "ToothVibe - connexion";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            MaximizeBox = false; MinimizeBox = false;
            ClientSize = new Size(420, 340);
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            AcceptButton = null;

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 70;
            header.BackColor = Theme.Primary;
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                // largeurs calculees sur la largeur reelle : jamais de texte
                // coupe a 125-150 % de mise a l'échelle Windows
                Rectangle rTitle = new Rectangle(16, 6, header.Width - 32, 34);
                TextRenderer.DrawText(e.Graphics, "ToothVibe", new Font("Segoe UI", 16f, FontStyle.Bold), rTitle, Color.White,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                Rectangle rSub = new Rectangle(16, 40, header.Width - 32, 26);
                TextRenderer.DrawText(e.Graphics, "Logiciel de cabinet dentaire - données locales chiffrées", new Font("Segoe UI", 9f), rSub, Color.FromArgb(197, 225, 235),
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak);
            };
            Controls.Add(header);

            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.Padding = new Padding(30, 16, 30, 8);
            body.BackColor = Theme.Bg;
            Controls.Add(body);
            body.BringToFront();

            Label l1 = Ui.Caption("Utilisateur", false, 9); l1.ForeColor = Theme.Muted; l1.Dock = DockStyle.Top;
            _users = Ui.Combo(); _users.Dock = DockStyle.Top;
            List<User> users = Store.Users();
            foreach (User u in users) _users.Items.Add(u.DisplayName + " (" + u.Role + ")");
            if (users.Count > 0) _users.SelectedIndex = 0;

            Label l2 = Ui.Caption("Mot de passe", false, 9); l2.ForeColor = Theme.Muted; l2.Dock = DockStyle.Top;
            _pw = Ui.Input(); _pw.UseSystemPasswordChar = true; _pw.Dock = DockStyle.Top;

            Label gap = Ui.Muted(""); gap.Height = 10; gap.Dock = DockStyle.Top;
            _users.SelectedIndexChanged += delegate { _pw.Focus(); };

            FlatButton ok = FlatButton.PrimaryBtn("Ouvrir la session");
            ok.Dock = DockStyle.Top;
            ok.Click += TryLogin;

            body.Controls.Add(ok);
            body.Controls.Add(gap);
            body.Controls.Add(_pw);
            body.Controls.Add(l2);
            body.Controls.Add(_users);
            body.Controls.Add(l1);

            Label info = Ui.Muted("Session verrouillée automatiquement après " + Store.Data.Settings.LockMinutes + " minutes d'inactivite.");
            info.Dock = DockStyle.Bottom;
            info.Height = 26;
            info.Padding = new Padding(0, 8, 0, 0);
            body.Controls.Add(info);

            _pw.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) TryLogin(null, null); };
        }

        private void TryLogin(object sender, EventArgs e)
        {
            List<User> users = Store.Users();
            if (users.Count == 0) return;
            int idx = Math.Max(0, _users.SelectedIndex);
            User u = users[idx];
            string upgraded;
            bool ok = Store.CheckPasswordUpgrade(_pw.Text, u.PasswordHash, out upgraded);
            if (!ok)
            {
                _fails++;
                Ui.Error(this, "Mot de passe incorrect.");
                if (_fails >= 5)
                {
                    try { Store.Audit("auth.fail", "user", u.Id, "Échec de connexion (" + _fails + " tentatives)"); Store.Save(); } catch { }
                    Thread.Sleep(500 * Math.Min(_fails - 4, 6));
                }
                _pw.SelectAll();
                _pw.Focus();
                return;
            }
            if (upgraded != null)
            {
                u.PasswordHash = upgraded;    // mise a niveau transparente (SHA-1 -> PBKDF2-SHA256)
                try { Store.Save(); } catch { }
            }
            Store.CurrentUser = u;
            u.LastLoginAt = Store.NowISO();
            Store.Audit("auth.login", "user", u.Id, "Connexion de " + u.DisplayName);
            Store.Save();
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    // Filtre d'activité pour le verrouillage automatique.
    public class ActivityFilter : IMessageFilter
    {
        public DateTime LastActivity = DateTime.Now;
        public bool PreFilterMessage(ref Message m)
        {
            const int WM_MOUSEMOVE = 0x0200, WM_LBUTTONDOWN = 0x0201, WM_KEYDOWN = 0x0100, WM_MOUSEWHEEL = 0x020A;
            if (m.Msg == WM_MOUSEMOVE || m.Msg == WM_LBUTTONDOWN || m.Msg == WM_KEYDOWN || m.Msg == WM_MOUSEWHEEL)
                LastActivity = DateTime.Now;
            return false;
        }
    }

    // ------------------------------------------------------------------
    // Verrou plein écran : couvre tout le contenu patient. Seul un mot de
    // passe valide le fait disparaitre ; Echap, Alt+F4 et croix ne font
    // rien. Anti force brute : delai exponentiel après 5 échecs, journalise.
    // ------------------------------------------------------------------
    public class LockOverlay : Panel
    {
        private MainForm _owner;
        private TextBox _pw;
        private Label _err;
        private Label _count;
        private FlatButton _unlock;
        private int _fails = 0;
        private int _delayLeft = 0;
        private System.Windows.Forms.Timer _timer = new System.Windows.Forms.Timer();

        public bool AllowCloseSession;

        public LockOverlay(MainForm owner)
        {
            _owner = owner;
            Dock = DockStyle.None;   // bornes posees par MainForm : tout ClientRectangle
            BackColor = Color.FromArgb(15, 23, 42);
            TabStop = true;

            Panel card = new Panel();
            card.Size = new Size(420, 320);
            card.BackColor = Theme.Bg;
            card.Anchor = AnchorStyles.None;
            card.Padding = new Padding(24);
            Controls.Add(card);

            IconBox ic = new IconBox("lock", 44, Theme.Primary);
            ic.Left = 24; ic.Top = 24;
            card.Controls.Add(ic);

            Label title = Ui.Caption("Session verrouillée", true, 14);
            title.Left = 80; title.Top = 26; title.Width = 320;
            card.Controls.Add(title);

            Label sub = Ui.Muted("Utilisateur : " + (Store.CurrentUser != null ? Store.CurrentUser.DisplayName : ""));
            sub.Left = 80; sub.Top = 52; sub.Width = 320;
            card.Controls.Add(sub);

            Label hidden = Ui.Muted("Tout le contenu patient est masque jusqu'au déverrouillage.");
            hidden.Left = 24; hidden.Top = 84; hidden.Width = 372;
            card.Controls.Add(hidden);

            Label l = Ui.Caption("Mot de passe", false, 9); l.ForeColor = Theme.Muted;
            l.Left = 24; l.Top = 130; l.Width = 372;
            card.Controls.Add(l);

            _pw = new TextBox();
            _pw.UseSystemPasswordChar = true;
            _pw.Font = new Font("Segoe UI", 11f);
            _pw.BorderStyle = BorderStyle.FixedSingle;
            _pw.Left = 24; _pw.Top = 152; _pw.Width = 372;
            card.Controls.Add(_pw);

            _err = new Label(); _err.ForeColor = Theme.Danger; _err.AutoSize = true;
            _err.Left = 24; _err.Top = 180; _err.Width = 372;
            card.Controls.Add(_err);

            _count = new Label(); _count.ForeColor = Theme.Muted; _count.AutoSize = true;
            _count.Left = 24; _count.Top = 198; _count.Width = 372;
            card.Controls.Add(_count);

            _unlock = FlatButton.PrimaryBtn("Déverrouiller");
            _unlock.Left = 220; _unlock.Top = 232; _unlock.Width = 176;
            _unlock.Click += TryUnlock;
            card.Controls.Add(_unlock);

            FlatButton quit = FlatButton.SecondaryBtn("Fermer la session");
            quit.Left = 24; quit.Top = 232; quit.Width = 176;
            quit.Click += delegate
            {
                AllowCloseSession = true;
                if (_owner != null) _owner.Close();
            };
            card.Controls.Add(quit);

            Label legal = Ui.Muted("Verrouillage manuel : touche L. Verrouillage automatique après inactivite ou verrouillage de la session Windows.");
            legal.Dock = DockStyle.Bottom;
            legal.Height = 30;
            legal.Padding = new Padding(0, 10, 0, 0);
            Controls.Add(legal);

            _timer.Interval = 1000;
            _timer.Tick += TickDelay;
            _pw.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) TryUnlock(null, null); };
            _pw.Focus();
        }

        private void TickDelay(object sender, EventArgs e)
        {
            if (_delayLeft > 0)
            {
                _delayLeft--;
                _count.Text = "Nouvelle tentative possible dans " + _delayLeft + " s.";
                if (_delayLeft == 0)
                {
                    _count.Text = "";
                    _unlock.Enabled = true;
                    _pw.Focus();
                }
            }
        }

        private void TryUnlock(object sender, EventArgs e)
        {
            if (_delayLeft > 0) return;
            User u = Store.CurrentUser;
            if (u == null) { OnUnlocked(); return; }
            string upgraded;
            bool ok = Store.CheckPasswordUpgrade(_pw.Text, u.PasswordHash, out upgraded);
            if (ok)
            {
                if (upgraded != null) { u.PasswordHash = upgraded; try { Store.Save(); } catch { } }
                OnUnlocked();
                return;
            }
            _fails++;
            try
            {
                Store.Audit("auth.lockfail", "user", u.Id, "Tentative de déverrouillage échouée (" + _fails + ")");
                Store.Save();
            }
            catch { }
            if (_fails >= 5)
            {
                _delayLeft = Auth.ThrottleSeconds(_fails);
                _unlock.Enabled = false;
                _timer.Start();
            }
            _err.Text = "Mot de passe incorrect.";
            _pw.SelectAll();
            _pw.Focus();
        }

        public event Action Unlocked;

        private void OnUnlocked()
        {
            if (Unlocked != null) Unlocked();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) return true;   // Echap ne fait rien
            if (keyData == (Keys.Alt | Keys.F4)) return true; // Alt+F4 ne fait rien
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
