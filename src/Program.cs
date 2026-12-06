using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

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
                MessageBox.Show("ToothVibe est deja ouvert.\nRetrouvez la fenetre dans la barre des taches.",
                    "ToothVibe", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Store.Load();

            if (Store.Data.Users.Count == 0)
            {
                using (WizardForm w = new WizardForm())
                {
                    if (w.ShowDialog() != DialogResult.OK) return;
                }
            }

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
    }

    // ------------------------------------------------------------------
    // Premier lancement : identite du cabinet puis compte administrateur.
    // ------------------------------------------------------------------
    public class WizardForm : Form
    {
        private int _step = 0;
        private Panel _body;
        private FlatButton _next;
        private TextBox _rs, _siret, _mail, _tel, _name, _email, _pw1, _pw2;
        private Label _hint;
        private ComboBox _tva;

        public WizardForm()
        {
            Text = "ToothVibe - premiere utilisation";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            ClientSize = new Size(560, 470);
            Font = new Font("Segoe UI", 9.5f);
            BackColor = UiThemeBg();

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 84;
            header.BackColor = Theme.Primary;
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (SolidBrush b = new SolidBrush(Color.White))
                {
                    string title = "Bienvenue dans ToothVibe";
                    string sub = "Configuration en 2 etapes - moins de 5 minutes. Vos donnees restent sur ce poste.";
                    TextRenderer.DrawText(e.Graphics, title, new Font("Segoe UI", 16f, FontStyle.Bold), new Rectangle(20, 10, 520, 40), Color.White);
                    TextRenderer.DrawText(e.Graphics, sub, new Font("Segoe UI", 9f), new Rectangle(20, 48, 520, 30), Color.FromArgb(197, 225, 235));
                }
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

        private Color UiThemeBg() { return Theme.Bg; }

        private void BuildStep0()
        {
            _step = 0;
            _body.Controls.Clear();
            // empilement : dernier ajoute = place en haut
            _hint = Ui.Muted("Les champs marques * sont obligatoires. Ces informations figureront sur vos devis.");
            _hint.Dock = DockStyle.Top;
            _body.Controls.Add(_hint);

            Label gap = Ui.Muted("");
            gap.Dock = DockStyle.Top;
            gap.Height = 20;
            _body.Controls.Add(gap);

            _rs = Ui.Input(); _siret = Ui.Input(); _mail = Ui.Input(); _tel = Ui.Input();
            _tva = Ui.Combo();
            _tva.Items.Add("Franchise en base TVA (micro-entreprise)");
            _tva.Items.Add("TVA applicable");
            _tva.SelectedIndex = 0;

            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Top;
            t.ColumnCount = 2;
            t.RowCount = 5;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62f));
            t.Height = 210;

            AddField(t, "Raison sociale du cabinet *", _rs);
            AddField(t, "SIRET", _siret);
            AddField(t, "E-mail du cabinet", _mail);
            AddField(t, "Telephone", _tel);
            AddField(t, "Regime TVA (devis)", _tva);
            _body.Controls.Add(t);

            Label sep = new Label(); sep.Height = 12; sep.Dock = DockStyle.Top; _body.Controls.Add(sep);

            Label title = Ui.Caption("Etape 1 sur 2 - Identite du cabinet", true, 12);
            title.Dock = DockStyle.Top;
            _body.Controls.Add(title);

            _next.Text = "Suivant";
            _rs.Focus();
        }

        private void BuildStep1()
        {
            _step = 1;
            _body.Controls.Clear();
            _hint = Ui.Muted("Mot de passe : 10 caracteres minimum, melanger lettres et chiffres. Il protege les dossiers patients.");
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
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62f));
            t.Height = 170;
            AddField(t, "Nom affiche (ex : Dr Martin) *", _name);
            AddField(t, "E-mail (identifiant) *", _email);
            AddField(t, "Mot de passe *", _pw1);
            AddField(t, "Confirmation *", _pw2);
            _body.Controls.Add(t);

            Label sep = new Label(); sep.Height = 12; sep.Dock = DockStyle.Top; _body.Controls.Add(sep);

            Label title = Ui.Caption("Etape 2 sur 2 - Compte administrateur", true, 12);
            title.Dock = DockStyle.Top;
            _body.Controls.Add(title);

            _next.Text = "Terminer";
            _name.Focus();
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
                Store.Data.Settings.TvaMode = _tva.SelectedIndex == 1 ? "tva" : "franchise";
                BuildStep1();
                return;
            }
            // etape finale
            if (string.IsNullOrEmpty(_name.Text.Trim()) || string.IsNullOrEmpty(_email.Text.Trim()))
            {
                Ui.Error(this, "Le nom affiche et l'e-mail sont obligatoires.");
                return;
            }
            string issue = Store.PasswordIssue(_pw1.Text);
            if (issue != null) { Ui.Error(this, "Mot de passe trop faible : " + issue); return; }
            if (_pw1.Text != _pw2.Text) { Ui.Error(this, "Les deux mots de passe ne sont pas identiques."); return; }
            try
            {
                User admin = Store.CreateUser(_email.Text, _name.Text, "admin", _pw1.Text);
                Store.Audit("install.wizard", "cabinet", "", "Installation terminee - cabinet " + Store.Data.Settings.RaisonSociale);
                Store.Save();
                Ui.Info(this, "Le cabinet est configure.\n\nLes donnees sont enregistrees dans :\n" + Store.DataDir + "\n\nPensez a sauvegarder ce dossier regulierement (cle USB ou NAS).");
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
    // Connexion.
    // ------------------------------------------------------------------
    public class LoginForm : Form
    {
        private ComboBox _users;
        private TextBox _pw;

        public LoginForm()
        {
            Text = "ToothVibe - connexion";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false; MinimizeBox = false;
            ClientSize = new Size(420, 330);
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            AcceptButton = null;

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 70;
            header.BackColor = Theme.Primary;
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                TextRenderer.DrawText(e.Graphics, "ToothVibe", new Font("Segoe UI", 16f, FontStyle.Bold), new Rectangle(16, 8, 380, 36), Color.White);
                TextRenderer.DrawText(e.Graphics, "Logiciel de cabinet dentaire - donnees locales", new Font("Segoe UI", 9f), new Rectangle(16, 42, 380, 24), Color.FromArgb(197, 225, 235));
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

            Label info = Ui.Muted("Session verrouillee automatiquement apres " + Store.Data.Settings.LockMinutes + " minutes d'inactivite.");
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
            if (!Store.CheckPassword(_pw.Text, u.PasswordHash))
            {
                Ui.Error(this, "Mot de passe incorrect.");
                _pw.SelectAll();
                _pw.Focus();
                return;
            }
            Store.CurrentUser = u;
            u.LastLoginAt = Store.NowISO();
            Store.Audit("auth.login", "user", u.Id, "Connexion de " + u.DisplayName);
            Store.Save();
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    // Filtre d'activite pour le verrouillage automatique.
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

    // Ecran de deverrouillage.
    public class LockForm : Form
    {
        private TextBox _pw;
        private Label _err;

        public LockForm(string userName)
        {
            Text = "ToothVibe - session verrouillee";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false; MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(400, 250);
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;

            IconBox ic = new IconBox("lock", 44, Theme.Primary);
            ic.Left = 28; ic.Top = 28;
            Controls.Add(ic);

            Label title = Ui.Caption("Session verrouillee", true, 14);
            title.Left = 88; title.Top = 30; title.Width = 280;
            Controls.Add(title);

            Label sub = Ui.Muted("Utilisateur : " + userName);
            sub.Left = 88; sub.Top = 56; sub.Width = 280;
            Controls.Add(sub);

            Label l = Ui.Caption("Mot de passe", false, 9); l.ForeColor = Theme.Muted;
            l.Left = 28; l.Top = 100; l.Width = 340;
            Controls.Add(l);
            _pw = Ui.Input(); _pw.UseSystemPasswordChar = true;
            _pw.Left = 28; _pw.Top = 122; _pw.Width = 344;
            Controls.Add(_pw);
            _err = Ui.Muted("");
            _err.ForeColor = Theme.Danger;
            _err.Left = 28; _err.Top = 154; _err.Width = 340;
            Controls.Add(_err);

            FlatButton ok = FlatButton.PrimaryBtn("Deverrouiller");
            ok.Left = 196; ok.Top = 186; ok.Width = 176;
            ok.Click += TryUnlock;
            Controls.Add(ok);
            FlatButton quit = FlatButton.SecondaryBtn("Fermer la session");
            quit.Left = 28; quit.Top = 186; quit.Width = 160;
            quit.Click += delegate { DialogResult = DialogResult.Abort; Close(); };
            Controls.Add(quit);
            _pw.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) TryUnlock(null, null); };
        }

        private void TryUnlock(object sender, EventArgs e)
        {
            if (Store.CurrentUser == null) { DialogResult = DialogResult.OK; Close(); return; }
            if (Store.CheckPassword(_pw.Text, Store.CurrentUser.PasswordHash))
            {
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                _err.Text = "Mot de passe incorrect.";
                _pw.SelectAll();
                _pw.Focus();
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) return true; // Echap ne ferme pas le verrouillage
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
