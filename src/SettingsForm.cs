using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace ToothVibe
{
    public class SettingsPage : Panel
    {
        private TextBox _rs, _adr, _siret, _mail, _tel, _mentions, _taux;
        private ComboBox _tva;
        private TextBox _lockMin, _stockDays, _supportMail;
        private CheckBox _aiEnabled;
        private TextBox _aiUrl, _aiModel, _aiKey;
        private DataGridView _users;

        public SettingsPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;
            AutoScroll = true;
            Padding = new Padding(16);

            Panel head = new Panel();
            head.Dock = DockStyle.Top;
            head.Height = 52;
            Controls.Add(head);
            Label title = Ui.Caption("Parametres", true, 16);
            title.Location = new Point(0, 4);
            head.Controls.Add(title);
            FlatButton save = FlatButton.PrimaryBtn("Enregistrer");
            save.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            head.Resize += delegate { save.Location = new Point(head.Width - 130, 8); };
            save.Click += SaveAll;
            head.Controls.Add(save);

            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.Dock = DockStyle.Fill;
            flow.AutoScroll = true;
            flow.WrapContents = true;
            Controls.Add(flow);
            flow.BringToFront();

            // ---- carte cabinet ----
            TableLayoutPanel c1 = Card(flow, "Identite du cabinet (affichee sur les devis)", 460, 310);
            _rs = AddInput(c1, "Raison sociale");
            _adr = AddInput(c1, "Adresse");
            _siret = AddInput(c1, "SIRET");
            _mail = AddInput(c1, "E-mail");
            _tel = AddInput(c1, "Telephone");
            _tva = Ui.Combo();
            _tva.Items.Add("Franchise en base TVA (micro-entreprise)");
            _tva.Items.Add("TVA applicable");
            AddControl(c1, "Regime TVA (devis)", _tva);
            _taux = AddInput(c1, "Taux de TVA (%) si applicable");
            _mentions = new TextBox();
            _mentions.Multiline = true;
            _mentions.Height = 52;
            _mentions.BorderStyle = BorderStyle.FixedSingle;
            _mentions.Font = new Font("Segoe UI", 9.5f);
            _mentions.Dock = DockStyle.Fill;
            AddControl(c1, "Mentions libres des devis", _mentions);

            // ---- carte securite ----
            TableLayoutPanel c2 = Card(flow, "Securite et alertes", 460, 170);
            _lockMin = AddInput(c2, "Verrouillage auto apres (minutes)");
            _stockDays = AddInput(c2, "Alerte peremption (jours avant)");
            _supportMail = AddInput(c2, "E-mail du support (bouton Aide)");

            // ---- carte IA ----
            TableLayoutPanel c3 = Card(flow, "Conseiller IA (facultatif)", 460, 230);
            _aiEnabled = new CheckBox();
            _aiEnabled.Text = "Activer le conseiller IA (jamais un diagnostic)";
            _aiEnabled.AutoSize = true;
            AddControl(c3, "", _aiEnabled);
            _aiUrl = AddInput(c3, "URL du fournisseur (compatible OpenAI)");
            _aiModel = AddInput(c3, "Modele");
            _aiKey = new TextBox();
            _aiKey.UseSystemPasswordChar = true;
            _aiKey.BorderStyle = BorderStyle.FixedSingle;
            _aiKey.Font = new Font("Segoe UI", 10f);
            _aiKey.Dock = DockStyle.Fill;
            AddControl(c3, "Cle API (stockee uniquement sur ce poste)", _aiKey);

            // ---- carte utilisateurs ----
            TableLayoutPanel c4 = Card(flow, "Utilisateurs et roles", 460, 320);
            _users = new DataGridView();
            _users.Height = 150;
            _users.BackgroundColor = Theme.Panel;
            _users.BorderStyle = BorderStyle.None;
            _users.RowHeadersVisible = false;
            _users.AllowUserToAddRows = false;
            _users.ReadOnly = true;
            _users.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _users.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _users.DefaultCellStyle.Font = new Font("Segoe UI", 9f);
            _users.DefaultCellStyle.SelectionBackColor = Theme.PrimaryLight;
            _users.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            _users.GridColor = Theme.Border;
            _users.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _users.ColumnHeadersDefaultCellStyle.BackColor = Theme.Panel;
            _users.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
            _users.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Panel;
            _users.EnableHeadersVisualStyles = false;
            _users.Columns.Add("name", "Nom");
            _users.Columns.Add("email", "E-mail");
            _users.Columns.Add("role", "Role");
            AddControl(c4, "", _users);
            Panel ub = new Panel();
            ub.Height = 44;
            FlatButton addUser = FlatButton.SecondaryBtn("Ajouter un utilisateur");
            addUser.Location = new Point(0, 6);
            addUser.Click += delegate
            {
                using (NewUserDialog d = new NewUserDialog()) d.ShowDialog(FindForm());
                RefreshUsers();
            };
            ub.Controls.Add(addUser);
            FlatButton pwBtn = FlatButton.SecondaryBtn("Mot de passe");
            pwBtn.Location = new Point(150, 6);
            pwBtn.Click += delegate
            {
                if (_users.SelectedRows.Count == 0) { Ui.Notify("Selectionnez d'abord un utilisateur."); return; }
                User u = _users.SelectedRows[0].Tag as User;
                if (u == null) return;
                string pw = ImagingViewerForm.AskText(FindForm(), "Mot de passe", "Nouveau mot de passe pour " + u.DisplayName + " :");
                if (pw == null) return;
                string issue = Store.PasswordIssue(pw);
                if (issue != null) { Ui.Error(FindForm(), "Mot de passe trop faible : " + issue); return; }
                u.PasswordHash = Store.HashPassword(pw);
                Store.Audit("user.password", "user", u.Id, "Mot de passe reinitialise pour " + u.DisplayName);
                Store.Save();
                Ui.Notify("Mot de passe mis a jour.");
            };
            ub.Controls.Add(pwBtn);
            FlatButton disBtn = FlatButton.DangerBtn("Desactiver");
            disBtn.Location = new Point(262, 6);
            disBtn.Click += delegate
            {
                if (_users.SelectedRows.Count == 0) { Ui.Notify("Selectionnez d'abord un utilisateur."); return; }
                User u = _users.SelectedRows[0].Tag as User;
                if (u == null) return;
                if (u.Id == Store.CurrentUser.Id) { Ui.Error(FindForm(), "Impossible de desactiver votre propre compte."); return; }
                if (Ui.Confirm(FindForm(), "Desactiver cet utilisateur ?", u.DisplayName + " ne pourra plus se connecter. L'historique est conserve.", true))
                {
                    u.Active = false;
                    Store.Audit("user.deactivate", "user", u.Id, "Compte desactive : " + u.DisplayName);
                    Store.Save();
                    RefreshUsers();
                }
            };
            ub.Controls.Add(disBtn);
            AddControl(c4, "", ub);
            Label rolesHint = Ui.Muted("Assistante : dossiers, stock, devis - pas d'effacement definitif ni de parametres. Praticien : suivi clinique et effacement RGPD. Administrateur : tout.");
            rolesHint.AutoSize = true;
            AddControl(c4, "", rolesHint);

            // ---- carte donnees ----
            TableLayoutPanel c5 = Card(flow, "Donnees et demonstration", 460, 240);
            Label dataPath = Ui.Muted("Les donnees sont enregistrees dans :\n" + Store.DataDir);
            dataPath.AutoSize = true;
            AddControl(c5, "", dataPath);
            FlatButton openData = FlatButton.SecondaryBtn("Ouvrir le dossier des donnees");
            openData.Height = 30;
            AddControl(c5, "", openData);
            openData.Click += delegate
            {
                try { System.Diagnostics.Process.Start(Store.DataDir); }
                catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
            };
            FlatButton demo = FlatButton.PrimaryBtn("Charger les donnees de demonstration");
            demo.Height = 30;
            AddControl(c5, "", demo);
            demo.Click += delegate
            {
                if (!Ui.Confirm(FindForm(), "Charger la demonstration ?", "3 patients fictifs (noms TEST), des articles de stock, un fournisseur, un devis, une radio et deux scans fictifs seront ajoutes. Les donnees existantes ne sont pas modifiees."))
                    return;
                try
                {
                    Demo.Seed();
                    Ui.Notify("Donnees de demonstration chargees. Ouvrez la liste des patients.");
                }
                catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
            };
            FlatButton wipe = FlatButton.DangerBtn("Tout effacer (remise a zero)");
            wipe.Height = 30;
            AddControl(c5, "", wipe);
            wipe.Click += delegate
            {
                if (!Ui.ConfirmTyped(FindForm(), "Tout effacer", "TOUTES les donnees (patients, fichiers, devis, stock) seront definitivement effacees de ce poste.\nAssurez-vous d'avoir une sauvegarde avant de continuer.", "EFFACER"))
                    return;
                Store.Data = new AppData();
                Store.Save();
                Ui.Notify("Donnees effacees. L'application doit etre relancee.");
            };

            LoadValues();
        }

        private TableLayoutPanel Card(FlowLayoutPanel parent, string title, int w, int h)
        {
            Panel card = new Panel();
            card.Size = new Size(w, h);
            card.BackColor = Theme.Panel;
            card.Margin = new Padding(0, 0, 14, 14);
            parent.Controls.Add(card);
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.Padding = new Padding(14, 12, 14, 12);
            t.AutoScroll = true;
            t.ColumnCount = 2;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45f));
            card.Controls.Add(t);
            Label titleLabel = Ui.Caption(title, true, 10.5f);
            titleLabel.ForeColor = Theme.Primary;
            titleLabel.AutoSize = true;
            t.Controls.Add(titleLabel, 0, 0);
            t.SetColumnSpan(titleLabel, 2);
            t.RowCount = 1;
            return t;
        }

        private TextBox AddInput(TableLayoutPanel card, string label)
        {
            TextBox t = Ui.Input();
            t.Dock = DockStyle.Fill;
            AddControl(card, label, t);
            return t;
        }

        private void AddControl(TableLayoutPanel card, string label, Control c)
        {
            int row = card.RowCount;
            card.RowCount = row + 1;
            card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            if (label.Length > 0)
            {
                Label l = new Label();
                l.Text = label;
                l.ForeColor = Theme.Muted;
                l.Font = new Font("Segoe UI", 8.5f);
                l.Dock = DockStyle.Fill;
                l.TextAlign = ContentAlignment.MiddleLeft;
                card.Controls.Add(l, 0, row);
            }
            else
            {
                card.SetColumnSpan(c, 2);
            }
            c.Margin = new Padding(2, 4, 2, 4);
            card.Controls.Add(c, 1, row);
        }

        private void LoadValues()
        {
            Settings s = Store.Data.Settings;
            _rs.Text = s.RaisonSociale;
            _adr.Text = s.Adresse;
            _siret.Text = s.Siret;
            _mail.Text = s.Email;
            _tel.Text = s.Telephone;
            _tva.SelectedIndex = s.TvaMode == "tva" ? 1 : 0;
            _taux.Text = s.TauxTva.ToString("0.#");
            _mentions.Text = s.MentionsDevis;
            _lockMin.Text = s.LockMinutes.ToString();
            _stockDays.Text = s.StockAlertDays.ToString();
            _supportMail.Text = s.SupportEmail;
            _aiEnabled.Checked = s.AiEnabled;
            _aiUrl.Text = s.AiBaseUrl;
            _aiModel.Text = s.AiModel;
            _aiKey.Text = s.AiKey;
            RefreshUsers();
        }

        private void RefreshUsers()
        {
            _users.Rows.Clear();
            foreach (User u in Store.Users())
            {
                string role = u.Role == "admin" ? "Administrateur" : u.Role == "praticien" ? "Praticien" : "Assistante";
                int idx = _users.Rows.Add(u.DisplayName, u.Email, role);
                _users.Rows[idx].Tag = u;
            }
        }

        private void SaveAll(object sender, EventArgs e)
        {
            Settings s = Store.Data.Settings;
            s.RaisonSociale = _rs.Text.Trim();
            s.Adresse = _adr.Text.Trim();
            s.Siret = _siret.Text.Trim();
            s.Email = _mail.Text.Trim();
            s.Telephone = _tel.Text.Trim();
            s.TvaMode = _tva.SelectedIndex == 1 ? "tva" : "franchise";
            double taux;
            if (!double.TryParse(_taux.Text.Replace(",", "."), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out taux)) taux = 20;
            s.TauxTva = taux;
            s.MentionsDevis = _mentions.Text;
            int lm;
            if (!int.TryParse(_lockMin.Text, out lm) || lm < 1) lm = 5;
            s.LockMinutes = lm;
            int sd;
            if (!int.TryParse(_stockDays.Text, out sd) || sd < 1) sd = 30;
            s.StockAlertDays = sd;
            s.SupportEmail = _supportMail.Text.Trim();
            s.AiEnabled = _aiEnabled.Checked;
            s.AiBaseUrl = _aiUrl.Text.Trim();
            s.AiModel = _aiModel.Text.Trim();
            s.AiKey = _aiKey.Text.Trim();
            Store.Audit("settings.update", "cabinet", "", "Parametres mis a jour");
            Store.Save();
            Ui.Notify("Parametres enregistres.");
        }
    }

    public class NewUserDialog : Form
    {
        public NewUserDialog()
        {
            Text = "Nouvel utilisateur";
            Size = new Size(430, 330);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            TextBox name = Ui.Input(), mail = Ui.Input(), pw = Ui.Input();
            pw.UseSystemPasswordChar = true;
            ComboBox role = Ui.Combo();
            role.Items.Add("Assistante");
            role.Items.Add("Praticien");
            role.Items.Add("Administrateur");
            role.SelectedIndex = 0;

            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.ColumnCount = 2;
            t.Padding = new Padding(16, 14, 16, 6);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60f));
            string[] labels = new string[] { "Nom affiche *", "E-mail (identifiant) *", "Role", "Mot de passe *" };
            Control[] inputs = new Control[] { name, mail, role, pw };
            for (int i = 0; i < labels.Length; i++)
            {
                Label l = new Label();
                l.Text = labels[i];
                l.ForeColor = Theme.Muted;
                l.Dock = DockStyle.Fill;
                l.TextAlign = ContentAlignment.MiddleLeft;
                t.Controls.Add(l, 0, i);
                inputs[i].Dock = DockStyle.Fill;
                t.Controls.Add(inputs[i], 1, i);
                t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            }
            Controls.Add(t);

            Label hint = Ui.Muted("Role assistante : dossiers, stock, fournisseurs, devis - pas d'effacement definitif, pas de parametres.\nRole praticien : tout le suivi clinique et l'effacement RGPD.\nRole administrateur : tout, y compris parametres et utilisateurs.");
            hint.Dock = DockStyle.Top;
            hint.Height = 52;
            Controls.Add(hint);

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Creer le compte");
            ok.Click += delegate
            {
                if (string.IsNullOrEmpty(name.Text.Trim()) || string.IsNullOrEmpty(mail.Text.Trim()))
                {
                    Ui.Error(this, "Le nom et l'e-mail sont obligatoires.");
                    return;
                }
                string issue = Store.PasswordIssue(pw.Text);
                if (issue != null) { Ui.Error(this, "Mot de passe trop faible : " + issue); return; }
                string roleKey = role.SelectedIndex == 2 ? "admin" : role.SelectedIndex == 1 ? "praticien" : "assistante";
                try
                {
                    Store.CreateUser(mail.Text, name.Text, roleKey, pw.Text);
                    Ui.Notify("Compte cree.");
                    Close();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            row.Controls.Add(cancel);
            row.Controls.Add(ok);
        }
    }
}
