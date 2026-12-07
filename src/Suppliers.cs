using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace ToothVibe
{
    public class SuppliersPage : Panel
    {
        private DataGridView _grid;

        public SuppliersPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;
            Padding = new Padding(16);

            Panel head = new Panel();
            head.Dock = DockStyle.Top;
            head.Height = 52;
            Controls.Add(head);

            Label title = Ui.Caption("Fournisseurs", true, 16);
            title.Location = new Point(0, 4);
            head.Controls.Add(title);

            FlatButton open = FlatButton.PrimaryBtn("Ouvrir le site web");
            open.Location = new Point(0, 0); open.Visible = false;
            FlatButton vault = FlatButton.SecondaryBtn("Accès (chiffre)");
            FlatButton edit = FlatButton.SecondaryBtn("Modifier");
            FlatButton del = FlatButton.DangerBtn("Désactiver");
            FlatButton add = FlatButton.PrimaryBtn("Nouveau fournisseur");

            head.Resize += delegate
            {
                add.Location = new Point(head.Width - 170, 8);
                del.Location = new Point(head.Width - 320, 8);
                vault.Location = new Point(head.Width - 460, 8);
                edit.Location = new Point(head.Width - 580, 8);
                open.Location = new Point(head.Width - 740, 8);
            };
            add.Anchor = del.Anchor = edit.Anchor = open.Anchor = vault.Anchor = AnchorStyles.Top | AnchorStyles.Right;

            add.Click += delegate
            {
                using (SupplierDialog d = new SupplierDialog(null)) d.ShowDialog(FindForm());
                RefreshGrid();
            };
            edit.Click += delegate
            {
                Supplier s = Selected();
                if (s == null) return;
                using (SupplierDialog d = new SupplierDialog(s)) d.ShowDialog(FindForm());
                RefreshGrid();
            };
            del.Click += delegate
            {
                Supplier s = Selected();
                if (s == null) return;
                if (Ui.Confirm(FindForm(), "Désactiver ce fournisseur ?", s.Nom + " sera retire de l'annuaire (l'historique reste conserve).", true))
                {
                    try
                    {
                        Store.EnsureCan("supplier.write");
                        s.Actif = false;
                        Store.Audit("supplier.deactivate", "supplier", s.Id, "Fournisseur désactivé : " + s.Nom);
                        Store.Save();
                    }
                    catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
                    RefreshGrid();
                }
            };
            vault.Click += delegate
            {
                Supplier s = Selected();
                if (s == null) return;
                using (VaultRevealDialog d = new VaultRevealDialog(s)) d.ShowDialog(FindForm());
            };
            open.Click += delegate
            {
                Supplier s = Selected();
                if (s == null || string.IsNullOrEmpty(s.SiteUrl)) return;
                try { Shell.Open(s.SiteUrl); }
                catch (Exception ex) { Ui.Error(FindForm(), "Impossible d'ouvrir le site : " + ex.Message); }
            };

            head.Controls.Add(open);
            head.Controls.Add(edit);
            head.Controls.Add(vault);
            head.Controls.Add(del);
            head.Controls.Add(add);

            Label hint = Ui.Muted("Double-cliquez sur un fournisseur pour le modifier. Le bouton \u00ab Accès \u00bb affiche les identifiants de son portail (chiffres, masques après 30 s). Astuce : depuis le Stock, le bouton \u00ab Liste a commander \u00bb prepare une commande pre-remplie.");
            hint.Dock = DockStyle.Top;
            hint.Padding = new Padding(0, 4, 0, 4);
            Controls.Add(hint);
            hint.BringToFront();

            _grid = new DataGridView();
            _grid.Dock = DockStyle.Fill;
            _grid.BackgroundColor = Theme.Panel;
            _grid.BorderStyle = BorderStyle.None;
            _grid.RowHeadersVisible = false;
            _grid.AllowUserToAddRows = false;
            _grid.ReadOnly = true;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _grid.DefaultCellStyle.Font = new Font("Segoe UI", 9.5f);
            _grid.DefaultCellStyle.SelectionBackColor = Theme.PrimaryLight;
            _grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
            _grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            _grid.GridColor = Theme.Border;
            _grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Panel;
            _grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
            _grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Panel;
            _grid.EnableHeadersVisualStyles = false;
            _grid.ColumnHeadersHeight = 34;
            _grid.CellDoubleClick += delegate
            {
                Supplier s = Selected();
                if (s == null) return;
                using (SupplierDialog d = new SupplierDialog(s)) d.ShowDialog(FindForm());
                RefreshGrid();
            };
            Controls.Add(_grid);
            _grid.BringToFront();

            RefreshGrid();
        }

        private Supplier Selected()
        {
            if (_grid.SelectedRows.Count == 0) { Ui.Notify("Sélectionnez d'abord un fournisseur dans la liste."); return null; }
            return _grid.SelectedRows[0].Tag as Supplier;
        }

        public void RefreshGrid()
        {
            _grid.Columns.Clear();
            _grid.Columns.Add("nom", "Nom");
            _grid.Columns.Add("contact", "Contact");
            _grid.Columns.Add("email", "E-mail");
            _grid.Columns.Add("tel", "Téléphone");
            _grid.Columns.Add("site", "Site web");
            _grid.Columns.Add("notes", "Notes");
            _grid.Rows.Clear();
            foreach (Supplier s in Store.Suppliers())
            {
                int idx = _grid.Rows.Add(s.Nom, s.Contact, s.Email, s.Telephone, s.SiteUrl, s.Notes);
                _grid.Rows[idx].Tag = s;
            }
        }
    }

    public class SupplierDialog : TvForm
    {
        private Supplier _s;
        private SupplierVaultData _vault;
        private TextBox _vLogin, _vPass, _vUrl, _vNotes;

        public SupplierDialog(Supplier s)
        {
            _s = s != null ? s : new Supplier();
            _vault = s != null ? Store.GetSupplierVault(s) : null;
            if (_vault == null) _vault = new SupplierVaultData();
            Text = s != null ? "Fournisseur : " + s.Nom : "Nouveau fournisseur";
            Size = new Size(520, 560);
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            ShowInTaskbar = false;
            MaximizeBox = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;

            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.ColumnCount = 2;
            t.Padding = new Padding(16, 14, 16, 6);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68f));

            TextBox nom = Ui.Input(), contact = Ui.Input(), mail = Ui.Input(), tel = Ui.Input(), site = Ui.Input(), notes = new TextBox();
            notes.Multiline = true; notes.Height = 50; notes.BorderStyle = BorderStyle.FixedSingle; notes.Font = new Font("Segoe UI", 9.5f);
            nom.Text = _s.Nom; contact.Text = _s.Contact; mail.Text = _s.Email; tel.Text = _s.Telephone; site.Text = _s.SiteUrl; notes.Text = _s.Notes;

            string[] labels = new string[] { "Nom *", "Contact", "E-mail", "Téléphone", "Site web (https://...)", "Notes" };
            Control[] inputs = new Control[] { nom, contact, mail, tel, site, notes };
            for (int i = 0; i < labels.Length; i++)
            {
                Label l = new Label();
                l.Text = labels[i];
                l.ForeColor = Theme.Muted;
                l.Dock = DockStyle.Fill;
                l.TextAlign = ContentAlignment.MiddleLeft;
                t.Controls.Add(l, 0, i);
                inputs[i].Dock = DockStyle.Fill;
                inputs[i].Margin = new Padding(0, 6, 0, 6);
                t.Controls.Add(inputs[i], 1, i);
                t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            }

            Label vTitle = Ui.Caption("Accès au portail (chiffre, facultatif)", true, 10);
            vTitle.ForeColor = Theme.Primary;
            vTitle.Dock = DockStyle.Fill;
            vTitle.TextAlign = ContentAlignment.MiddleLeft;
            t.Controls.Add(vTitle, 0, 6);
            t.SetColumnSpan(vTitle, 2);

            _vLogin = Ui.Input(); _vLogin.Text = _vault.Login;
            _vPass = Ui.Input(); _vPass.UseSystemPasswordChar = true; _vPass.Text = _vault.Password;
            _vUrl = Ui.Input(); _vUrl.Text = _vault.PortalUrl;
            _vNotes = new TextBox(); _vNotes.Multiline = true; _vNotes.Height = 44;
            _vNotes.BorderStyle = BorderStyle.FixedSingle; _vNotes.Font = new Font("Segoe UI", 9.5f); _vNotes.Text = _vault.Notes;
            Control[] vInputs = new Control[] { _vLogin, _vPass, _vUrl, _vNotes };
            string[] vLabels = new string[] { "Identifiant", "Mot de passe", "URL du portail", "Notes d'accès" };
            for (int i = 0; i < vLabels.Length; i++)
            {
                Label l = new Label();
                l.Text = vLabels[i];
                l.ForeColor = Theme.Muted;
                l.Dock = DockStyle.Fill;
                l.TextAlign = ContentAlignment.MiddleLeft;
                t.Controls.Add(l, 0, 7 + i);
                vInputs[i].Dock = DockStyle.Fill;
                vInputs[i].Margin = new Padding(0, 6, 0, 6);
                t.Controls.Add(vInputs[i], 1, 7 + i);
                t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            }
            Label vHint = Ui.Muted("Ces identifiants sont chiffres avec la cle du coffre. Leur affichage demandera votre mot de passe.");
            vHint.Dock = DockStyle.Fill;
            vHint.ForeColor = Theme.Muted;
            vHint.TextAlign = ContentAlignment.MiddleLeft;
            t.Controls.Add(vHint, 0, 11);
            t.SetColumnSpan(vHint, 2);
            Controls.Add(t);

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Enregistrer");
            ok.Click += delegate
            {
                if (string.IsNullOrEmpty(nom.Text.Trim())) { Ui.Error(this, "Le nom du fournisseur est obligatoire."); return; }
                try
                {
                    _s.Nom = nom.Text.Trim();
                    _s.Contact = contact.Text.Trim();
                    _s.Email = mail.Text.Trim();
                    _s.Telephone = tel.Text.Trim();
                    _s.SiteUrl = site.Text.Trim();
                    _s.Notes = notes.Text.Trim();
                    bool isNew = string.IsNullOrEmpty(_s.Id);
                    _vault.Login = _vLogin.Text.Trim();
                    _vault.Password = _vPass.Text;
                    _vault.PortalUrl = _vUrl.Text.Trim();
                    _vault.Notes = _vNotes.Text.Trim();
                    Store.SaveSupplier(_s, isNew);
                    bool hasVault = _vault.Login.Length > 0 || _vault.Password.Length > 0 || _vault.PortalUrl.Length > 0 || _vault.Notes.Length > 0;
                    Store.SetSupplierVault(_s, hasVault ? _vault : null);
                    Store.Save();
                    Ui.Notify("Fournisseur enregistré.");
                    Close();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            row.Controls.Add(cancel);
            row.Controls.Add(ok);
        }
    }

    // Affichage des identifiants d'un fournisseur : exige le mot de passe
    // de la session, se masque après 30 s, presse-papiers vide après 30 s.
    public class VaultRevealDialog : TvForm
    {
        private Supplier _s;
        private TextBox _pwBox;
        private Panel _step1;
        private Panel _step2;
        private TextBox _login, _pass, _url, _notes;
        private Label _countdown;
        private System.Windows.Forms.Timer _hideTimer;
        private System.Windows.Forms.Timer _clipTimer;
        private int _left;

        public VaultRevealDialog(Supplier s)
        {
            _s = s;
            Text = "Accès : " + s.Nom;
            Size = new Size(480, 380);
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            ShowInTaskbar = false;
            MaximizeBox = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;

            // étape 1 : mot de passe de session
            _step1 = new Panel();
            _step1.Dock = DockStyle.Fill;
            Controls.Add(_step1);

            Label ask = Ui.Muted("Par sécurité, confirmez votre mot de passe pour afficher les identifiants de " + s.Nom + ".");
            ask.Dock = DockStyle.Top;
            ask.Height = 40;
            ask.Padding = new Padding(14, 12, 14, 0);
            _step1.Controls.Add(ask);

            _pwBox = Ui.Input();
            _pwBox.UseSystemPasswordChar = true;
            _pwBox.Dock = DockStyle.Top;
            _step1.Controls.Add(_pwBox);

            FlowLayoutRow row1 = new FlowLayoutRow(_step1);
            FlatButton cancel1 = FlatButton.SecondaryBtn("Annuler");
            cancel1.Click += delegate { Close(); };
            FlatButton reveal = FlatButton.PrimaryBtn("Afficher les identifiants");
            reveal.Click += DoReveal;
            row1.Controls.Add(cancel1);
            row1.Controls.Add(reveal);
            _pwBox.KeyDown += delegate(object o, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) DoReveal(null, null); };
            ActiveControl = _pwBox;

            // étape 2 : identifiants
            _step2 = new Panel();
            _step2.Dock = DockStyle.Fill;
            _step2.Visible = false;
            Controls.Add(_step2);

            Label lblLogin = Ui.Caption("Identifiant", false, 9); lblLogin.ForeColor = Theme.Muted; lblLogin.Dock = DockStyle.Top; lblLogin.Padding = new Padding(14, 10, 14, 0);
            _step2.Controls.Add(lblLogin);
            _login = Ui.Input(); _login.Dock = DockStyle.Top; _login.ReadOnly = true;
            _step2.Controls.Add(_login);

            Label lblPass = Ui.Caption("Mot de passe", false, 9); lblPass.ForeColor = Theme.Muted; lblPass.Dock = DockStyle.Top; lblPass.Padding = new Padding(14, 6, 14, 0);
            _step2.Controls.Add(lblPass);
            _pass = Ui.Input(); _pass.Dock = DockStyle.Top; _pass.ReadOnly = true;
            _step2.Controls.Add(_pass);

            Label lblUrl = Ui.Caption("URL du portail", false, 9); lblUrl.ForeColor = Theme.Muted; lblUrl.Dock = DockStyle.Top; lblUrl.Padding = new Padding(14, 6, 14, 0);
            _step2.Controls.Add(lblUrl);
            _url = Ui.Input(); _url.Dock = DockStyle.Top; _url.ReadOnly = true;
            _step2.Controls.Add(_url);

            Label lblNotes = Ui.Caption("Notes", false, 9); lblNotes.ForeColor = Theme.Muted; lblNotes.Dock = DockStyle.Top; lblNotes.Padding = new Padding(14, 6, 14, 0);
            _step2.Controls.Add(lblNotes);
            _notes = new TextBox(); _notes.Multiline = true; _notes.Height = 50; _notes.ReadOnly = true;
            _notes.BorderStyle = BorderStyle.FixedSingle; _notes.Font = new Font("Segoe UI", 9.5f); _notes.Dock = DockStyle.Top;
            _step2.Controls.Add(_notes);

            _countdown = new Label();
            _countdown.Dock = DockStyle.Top;
            _countdown.ForeColor = Theme.Warn;
            _countdown.Height = 24;
            _countdown.Padding = new Padding(14, 4, 14, 0);
            _step2.Controls.Add(_countdown);

            FlowLayoutRow row2 = new FlowLayoutRow(_step2);
            FlatButton close2 = FlatButton.SecondaryBtn("Masquer");
            close2.Click += delegate { HideNow(); Close(); };
            FlatButton copy = FlatButton.SecondaryBtn("Copier le mot de passe (efface après 30 s)");
            copy.Click += delegate
            {
                try { Clipboard.SetText(_pass.Text); Ui.Notify("Mot de passe copie. Le presse-papiers sera vide après 30 s."); } catch { }
                _clipTimer = new System.Windows.Forms.Timer();
                _clipTimer.Interval = 30000;
                _clipTimer.Tick += delegate
                {
                    _clipTimer.Stop();
                    try { if (Clipboard.ContainsText() && Clipboard.GetText() == _pass.Text) Clipboard.Clear(); } catch { }
                };
                _clipTimer.Start();
            };
            FlatButton openPortal = FlatButton.PrimaryBtn("Ouvrir le portail");
            openPortal.Click += delegate
            {
                string url = _url.Text;
                if (url.Length == 0) url = _s.SiteUrl;
                if (url.Length == 0) { Ui.Notify("Aucune URL enregistrée."); return; }
                try { Shell.Open(url); } catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            row2.Controls.Add(close2);
            row2.Controls.Add(copy);
            row2.Controls.Add(openPortal);

            FormClosing += delegate
            {
                if (_hideTimer != null) _hideTimer.Stop();
                if (_clipTimer != null && _clipTimer.Enabled)
                {
                    // laisser le minuteur du presse-papiers vivre après la fermeture est impossible :
                    // on vide immediatement a la fermeture du dialogue pour ne rien laisser trainer
                    _clipTimer.Stop();
                    try { if (Clipboard.ContainsText() && Clipboard.GetText() == _pass.Text) Clipboard.Clear(); } catch { }
                }
            };
        }

        private void DoReveal(object sender, EventArgs e)
        {
            if (Store.CurrentUser == null) return;
            string upgraded;
            if (!Store.CheckPasswordUpgrade(_pwBox.Text, Store.CurrentUser.PasswordHash, out upgraded))
            {
                Ui.Error(this, "Mot de passe incorrect.");
                _pwBox.SelectAll();
                return;
            }
            SupplierVaultData v = Store.GetSupplierVault(_s);
            if (v == null)
            {
                Ui.Info(this, "Aucun identifiant chiffre n'est enregistré pour ce fournisseur.");
                Close();
                return;
            }
            Store.Audit("supplier.vault", "supplier", _s.Id, "Identifiants chiffres affiches : " + _s.Nom);
            Store.Save();
            _login.Text = v.Login;
            _pass.Text = v.Password;
            _url.Text = v.PortalUrl;
            _notes.Text = v.Notes;
            _step1.Visible = false;
            _step2.Visible = true;
            _step2.BringToFront();
            _left = 30;
            _countdown.Text = "Masquage automatique dans " + _left + " s.";
            _hideTimer = new System.Windows.Forms.Timer();
            _hideTimer.Interval = 1000;
            _hideTimer.Tick += delegate
            {
                _left--;
                if (_left <= 0) { HideNow(); }
                else _countdown.Text = "Masquage automatique dans " + _left + " s.";
            };
            _hideTimer.Start();
        }

        private void HideNow()
        {
            if (_hideTimer != null) _hideTimer.Stop();
            _login.Text = "";
            _pass.Text = "";
            _url.Text = "";
            _notes.Text = "";
            _countdown.Text = "Identifiants masques.";
            try { if (Clipboard.ContainsText()) Clipboard.Clear(); } catch { }
        }
    }
}
