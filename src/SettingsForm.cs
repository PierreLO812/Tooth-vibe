using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace ToothVibe
{
    public class SettingsPage : Panel
    {
        private TextBox _rs, _adr, _siret, _mail, _tel, _mentions, _taux, _mentionTva;
        private ComboBox _tva;
        private TextBox _lockMin, _stockDays, _supportMail, _manifestUrl, _retention;
        private CheckBox _aiEnabled, _backupOnExit;
        private TextBox _aiUrl, _aiModel, _aiKey;
        private DataGridView _users;
        private TextBox _backupFolder;
        private Label _licenseStatus;
        private Label _writerStatus;
        private Label _backupResult;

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
            Label title = Ui.Caption("Paramètres", true, 16);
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
            TableLayoutPanel c1 = Card(flow, "Identité du cabinet (affichee sur les devis)", 460, 330);
            _rs = AddInput(c1, "Raison sociale");
            _adr = AddInput(c1, "Adresse");
            _siret = AddInput(c1, "SIRET");
            _mail = AddInput(c1, "E-mail");
            _tel = AddInput(c1, "Téléphone");
            _tva = Ui.Combo();
            _tva.Items.Add("Exonéré de TVA (art. 261-4-1° du CGI — actes médicaux)");
            _tva.Items.Add("Franchise en base TVA (art. 293 B du CGI — micro-entreprise)");
            _tva.Items.Add("TVA applicable");
            AddControl(c1, "Régime TVA (devis et factures)", _tva);
            _mentionTva = AddInput(c1, "Mention d'exonération TVA affichée (à valider avec votre expert-comptable)");
            _taux = AddInput(c1, "Taux de TVA (%) si applicable");
            _mentions = new TextBox();
            _mentions.Multiline = true;
            _mentions.Height = 52;
            _mentions.BorderStyle = BorderStyle.FixedSingle;
            _mentions.Font = new Font("Segoe UI", 9.5f);
            _mentions.Dock = DockStyle.Fill;
            AddControl(c1, "Mentions libres des devis", _mentions);

            // ---- carte sécurité ----
            TableLayoutPanel c2 = Card(flow, "Sécurité et alertes", 460, 230);
            _lockMin = AddInput(c2, "Verrouillage auto après (minutes)");
            _stockDays = AddInput(c2, "Alerte peremption (jours avant)");
            _supportMail = AddInput(c2, "E-mail du support (bouton Aide)");
            FlatButton recovery = FlatButton.SecondaryBtn("Changer la phrase de recuperation...");
            recovery.Height = 30;
            AddControl(c2, "", recovery);
            recovery.Click += delegate { ChangeRecovery(); };
            Label recHint = Ui.Muted("La phrase de recuperation ouvre le coffre chiffre sur un autre poste Windows (ou après remplacement du poste). Gardez-la hors du poste, imprimee.");
            recHint.AutoSize = true;
            AddControl(c2, "", recHint);

            // ---- carte IA ----
            TableLayoutPanel c3 = Card(flow, "Conseiller IA (facultatif)", 460, 240);
            _aiEnabled = new CheckBox();
            _aiEnabled.Text = "Activer le conseiller IA (jamais un diagnostic)";
            _aiEnabled.AutoSize = true;
            AddControl(c3, "", _aiEnabled);
            _aiUrl = AddInput(c3, "URL du fournisseur (compatible OpenAI)");
            _aiModel = AddInput(c3, "Modèle");
            _aiKey = new TextBox();
            _aiKey.UseSystemPasswordChar = true;
            _aiKey.BorderStyle = BorderStyle.FixedSingle;
            _aiKey.Font = new Font("Segoe UI", 10f);
            _aiKey.Dock = DockStyle.Fill;
            AddControl(c3, "Cle API (chiffrée avec la cle du coffre)", _aiKey);

            // ---- carte licence ----
            TableLayoutPanel c6 = Card(flow, "Licence et support", 460, 260);
            _licenseStatus = new Label();
            _licenseStatus.AutoSize = true;
            _licenseStatus.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _licenseStatus.ForeColor = LicenseState.ReadOnly ? Theme.Danger : Theme.Ok;
            AddControl(c6, "Etat", _licenseStatus);
            FlatButton install = FlatButton.PrimaryBtn("Installer un fichier de licence...");
            install.Height = 30;
            AddControl(c6, "", install);
            install.Click += delegate { InstallLicense(); };
            _manifestUrl = AddInput(c6, "URL du manifeste de mise a jour (vide = désactivé)");
            FlatButton upd = FlatButton.SecondaryBtn("Vérifier maintenant les mises a jour");
            upd.Height = 30;
            AddControl(c6, "", upd);
            upd.Click += delegate { CheckForUpdate(true); };
            FlatButton crash = FlatButton.SecondaryBtn("Envoyer le journal technique au support");
            crash.Height = 30;
            AddControl(c6, "", crash);
            crash.Click += delegate { CrashLog.SendToSupport(FindForm()); };

            // ---- carte données / sauvegardes / réseau ----
            TableLayoutPanel c5 = Card(flow, "Données, sauvegardes et réseau", 460, 400);
            Label dataPath = Ui.Muted("Dossier des données chiffrées :\n" + Store.DataDir);
            dataPath.AutoSize = true;
            AddControl(c5, "", dataPath);
            _writerStatus = new Label();
            _writerStatus.AutoSize = true;
            AddControl(c5, "Accès au dossier", _writerStatus);
            FlatButton move = FlatButton.SecondaryBtn("Changer de dossier de données (NAS, D:)...");
            move.Height = 30;
            AddControl(c5, "", move);
            move.Click += delegate { MoveData(); };
            _backupFolder = AddInput(c5, "Dossier des sauvegardes (vide = sous-dossier backups)");
            _backupOnExit = new CheckBox();
            _backupOnExit.Text = "Sauvegarde automatique quotidienne et a la fermeture";
            _backupOnExit.AutoSize = true;
            AddControl(c5, "", _backupOnExit);
            FlatButton bkNow = FlatButton.PrimaryBtn("Sauvegarder maintenant");
            bkNow.Height = 30;
            AddControl(c5, "", bkNow);
            bkNow.Click += delegate
            {
                try
                {
                    string p = BackupEngine.CreateBackup(BackupEngine.TargetFolder(), "manual");
                    BackupEngine.Rotate(BackupEngine.TargetFolder());
                    Store.Audit("backup.manual", "cabinet", "", "Sauvegarde chiffrée manuelle créée");
                    Store.SaveSettings();
                    RefreshBackupLabel();
                    Ui.Notify("Sauvegarde chiffrée créée.");
                }
                catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
            };
            FlatButton restore = FlatButton.SecondaryBtn("Restaurer une sauvegarde...");
            restore.Height = 30;
            AddControl(c5, "", restore);
            restore.Click += delegate { RestoreBackup(); };
            _backupResult = new Label();
            _backupResult.AutoSize = true;
            _backupResult.ForeColor = Theme.Muted;
            AddControl(c5, "Sauvegardes", _backupResult);
            _retention = AddInput(c5, "Durée de conservation des dossiers (annees, RGPD)");

            // ---- carte utilisateurs ----
            TableLayoutPanel c4 = Card(flow, "Utilisateurs et roles", 460, 360);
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
            ub.Height = 72;
            FlatButton addUser = FlatButton.SecondaryBtn("Ajouter un utilisateur");
            addUser.Location = new Point(0, 6);
            addUser.Click += delegate
            {
                using (NewUserDialog d = new NewUserDialog()) d.ShowDialog(FindForm());
                RefreshUsers();
            };
            ub.Controls.Add(addUser);
            FlatButton rppsBtn = FlatButton.SecondaryBtn("N° RPPS");
            rppsBtn.Location = new Point(150, 6);            rppsBtn.Click += delegate
            {
                if (_users.SelectedRows.Count == 0) { Ui.Notify("Sélectionnez d'abord un utilisateur."); return; }
                User u = _users.SelectedRows[0].Tag as User;
                if (u == null) return;
                string rpps = ImagingViewerForm.AskText(FindForm(), "N° RPPS de " + u.DisplayName,
                    "Numéro RPPS (imprimé sur les ordonnances) :");
                if (rpps == null) return;
                try
                {
                    Store.SaveUserRpps(u, rpps);
                    Ui.Notify("Numéro RPPS enregistré.");
                }
                catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
            };
            ub.Controls.Add(rppsBtn);
            FlatButton pwBtn = FlatButton.SecondaryBtn("Mot de passe");
            pwBtn.Location = new Point(0, 38);
            pwBtn.Click += delegate
            {
                if (_users.SelectedRows.Count == 0) { Ui.Notify("Sélectionnez d'abord un utilisateur."); return; }
                User u = _users.SelectedRows[0].Tag as User;
                if (u == null) return;
                using (PasswordPromptDialog d = new PasswordPromptDialog(
                    "Mot de passe de " + u.DisplayName,
                    "Nouveau mot de passe (12 caractères minimum, au moins un chiffre) :"))
                {
                    if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
                    try
                    {
                        Store.SaveUserPassword(u, d.Password);
                        Ui.Notify("Mot de passe mis a jour.");
                    }
                    catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
                }
            };
            ub.Controls.Add(pwBtn);
            FlatButton disBtn = FlatButton.DangerBtn("Désactiver");
            disBtn.Location = new Point(150, 38);
            disBtn.Click += delegate
            {
                if (_users.SelectedRows.Count == 0) { Ui.Notify("Sélectionnez d'abord un utilisateur."); return; }
                User u = _users.SelectedRows[0].Tag as User;
                if (u == null) return;
                if (Ui.Confirm(FindForm(), "Désactiver cet utilisateur ?", u.DisplayName + " ne pourra plus se connecter. L'historique est conserve.", true))
                {
                    try { Store.DeactivateUser(u); }
                    catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
                    RefreshUsers();
                }
            };
            ub.Controls.Add(disBtn);
            AddControl(c4, "", ub);
            Label rolesHint = Ui.Muted("Assistante : dossiers, stock, devis - pas d'effacement definitif ni de paramètres. Praticien : suivi clinique et effacement RGPD. Administrateur : tout. Les habilitations sont verifiees au niveau des données, pas seulement des menus.");
            rolesHint.AutoSize = true;
            AddControl(c4, "", rolesHint);

            // ---- carte maintenance (remise a zero) ----
            // Les données de demonstration ne font plus partie du parcours
            // utilisateur : Demo.cs n'est compile que derriere TV_DEMO (tests).
            TableLayoutPanel c7 = Card(flow, "Maintenance", 460, 170);
            Label demoHint = Ui.Muted("Remise a zero integrale du dossier de données (patients, fichiers, devis, stock, agenda). Les sauvegardes chiffrées existantes sont conservees : restaurez-en une après si besoin.");
            demoHint.AutoSize = true;
            AddControl(c7, "", demoHint);
            FlatButton wipe = FlatButton.DangerBtn("Tout effacer (remise a zero)");
            wipe.Height = 30;
            AddControl(c7, "", wipe);
            wipe.Click += delegate
            {
                if (!Ui.ConfirmTyped(FindForm(), "Tout effacer", "TOUTES les données (patients, fichiers, devis, stock) seront definitivement effacees de ce poste, de facon sécurisée.\nAssurez-vous d'avoir une sauvegarde avant de continuer.", "EFFACER"))
                    return;
                try
                {
                    Store.WipeAllData();
                    Ui.Notify("Données effacees. Fermez puis rouvrez ToothVibe pour reconfigurer.");
                }
                catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
            };

            LoadValues();
        }

        private void ChangeRecovery()
        {
            Form f = new TvForm();
            f.Text = "Phrase de recuperation";
            f.Size = new Size(520, 300);
            f.StartPosition = FormStartPosition.CenterParent;
            f.AutoScaleMode = AutoScaleMode.Dpi;
            f.ShowInTaskbar = false;
            f.Font = new Font("Segoe UI", 9.5f);
            f.BackColor = Theme.Bg;

            Label warn = Ui.Muted("La nouvelle phrase remplacera l'ancienne. L'ancienne phrase ne fonctionnera plus.\nNotez-la et gardez-la hors du poste (impression dans un coffre, par exemple).");
            warn.Dock = DockStyle.Top;
            warn.Height = 48;
            warn.Padding = new Padding(14, 12, 14, 0);
            f.Controls.Add(warn);

            TextBox pw1 = Ui.Input(); pw1.UseSystemPasswordChar = true; pw1.Dock = DockStyle.Top;
            TextBox pw2 = Ui.Input(); pw2.UseSystemPasswordChar = true; pw2.Dock = DockStyle.Top;
            Label l1 = Ui.Caption("Nouvelle phrase (24 caractères minimum, comme le code généré)", false, 9); l1.ForeColor = Theme.Muted; l1.Dock = DockStyle.Top;
            Label l2 = Ui.Caption("Confirmation", false, 9); l2.ForeColor = Theme.Muted; l2.Dock = DockStyle.Top;
            f.Controls.Add(pw2);
            f.Controls.Add(l2);
            f.Controls.Add(pw1);
            f.Controls.Add(l1);

            FlowLayoutRow row = new FlowLayoutRow(f);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.Close(); };
            FlatButton gen = FlatButton.SecondaryBtn("Generer une phrase forte");
            gen.Click += delegate
            {
                string phrase = Vault.GeneratePassphrase();
                pw1.Text = phrase;
                pw2.Text = phrase;
                try { Clipboard.SetText(phrase); Ui.Notify("Phrase générée et copiee dans le presse-papiers."); } catch { }
            };
            FlatButton ok = FlatButton.PrimaryBtn("Enregistrer la phrase");
            ok.Click += delegate
            {
                if (pw1.Text != pw2.Text) { Ui.Error(f, "Les deux phrases ne sont pas identiques."); return; }
                try
                {
                    Store.EnsureCan("settings.write");
                    Vault.ChangeRecoveryPassphrase(Store.DataDir, pw1.Text);
                    Store.Audit("vault.recovery", "cabinet", "", "Phrase de recuperation du coffre changee");
                    Store.SaveSettings();
                    Ui.Notify("Phrase de recuperation enregistrée.");
                    f.Close();
                }
                catch (Exception ex) { Ui.Error(f, ex.Message); }
            };
            row.Controls.Add(cancel);
            row.Controls.Add(gen);
            row.Controls.Add(ok);
            f.ShowDialog(FindForm());
        }

        private void InstallLicense()
        {
            using (OpenFileDialog d = new OpenFileDialog())
            {
                d.Filter = "Fichier de licence ToothVibe|*.tvlic|Tous les fichiers|*.*";
                d.Title = "Sélectionner le fichier de licence fourni par l'editeur";
                if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
                try
                {
                    string content = System.IO.File.ReadAllText(d.FileName);
                    string cabinet = LicenseState.Install(content);
                    Store.Audit("license.install", "cabinet", "", "Licence installee : " + LicenseState.StatusText());
                    Store.SaveSettings();
                    Ui.Notify("Licence valide pour " + cabinet + ".");
                    _licenseStatus.Text = LicenseState.StatusText();
                    _licenseStatus.ForeColor = Theme.Ok;
                }
                catch (Exception ex)
                {
                    Ui.Error(FindForm(), ex.Message);
                }
            }
        }

        private void CheckForUpdate(bool manual)
        {
            string url = Store.Data.Settings.UpdateManifestUrl;
            if (string.IsNullOrEmpty(url))
            {
                if (manual) Ui.Error(FindForm(), "Aucune URL de manifeste configuree. Indiquez-la ci-dessus (elle est fournie par l'editeur).");
                return;
            }
            UpdateCheck.Manifest m = UpdateCheck.Fetch(url);
            if (m == null)
            {
                if (manual) Ui.Error(FindForm(), "Impossible de vérifier les mises a jour (réseau ou manifeste indisponible).");
                return;
            }
            if (UpdateCheck.IsNewer(m.latest, AppVersion.Current))
            {
                DialogResult r = MessageBox.Show(FindForm(),
                    "Une mise a jour est disponible : version " + m.latest + " (vous avez la " + AppVersion.Current + ").\n" +
                    (string.IsNullOrEmpty(m.notes) ? "" : m.notes + "\n\n") +
                    "Ouvrir la page de téléchargement ?",
                    "ToothVibe - mise a jour", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
                if (r == DialogResult.Yes && !string.IsNullOrEmpty(m.url))
                {
                    try { Shell.Open(m.url); } catch { }
                }
            }
            else if (manual)
            {
                Ui.Notify("Vous avez déjà la dernière version (" + AppVersion.Current + ").");
            }
        }

        private void MoveData()
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = "Choisissez le dossier des données chiffrées (disque local ou réseau \\\\NAS\\ToothVibe).";
                d.ShowNewFolderButton = true;
                if (d.ShowDialog(FindForm()) != DialogResult.OK) return;
                if (!Ui.Confirm(FindForm(), "Deplacer les données ?",
                    "Les données chiffrées seront copiees vers :\n" + d.SelectedPath +
                    "\n\nSur un dossier réseau (NAS), ToothVibe utilise un verrou mono-ecrivain : un seul poste ecrit a la fois." +
                    "\nApres la copie, ToothVibe devra etre relance.", true))
                    return;
                try
                {
                    Store.MoveDataFolder(d.SelectedPath);
                    Store.Audit("data.moved", "cabinet", "", "Dossier de données déplacé vers " + d.SelectedPath);
                    try { Store.SaveSettings(); } catch { }
                    Ui.Notify("Données deplacees. Fermez puis rouvrez ToothVibe.");
                    RefreshWriterStatus();
                }
                catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
            }
        }

        private void RestoreBackup()
        {
            List<BackupInfo> list = BackupEngine.ListBackups(BackupEngine.TargetFolder());
            if (list.Count == 0)
            {
                Ui.Notify("Aucune sauvegarde trouvee dans " + BackupEngine.TargetFolder());
                return;
            }
            Form f = new TvForm();
            f.Text = "Restaurer une sauvegarde";
            f.Size = new Size(640, 380);
            f.StartPosition = FormStartPosition.CenterParent;
            f.AutoScaleMode = AutoScaleMode.Dpi;
            f.ShowInTaskbar = false;
            f.Font = new Font("Segoe UI", 9.5f);
            f.BackColor = Theme.Bg;

            Label warn = Ui.Muted("La restauration remplace les données actuelles par le contenu de la sauvegarde choisie (après vérification d'integrite et création d'une sauvegarde de sécurité).");
            warn.Dock = DockStyle.Top;
            warn.Height = 44;
            warn.Padding = new Padding(14, 12, 14, 0);
            f.Controls.Add(warn);

            DataGridView grid = new DataGridView();
            grid.Dock = DockStyle.Fill;
            grid.BackgroundColor = Theme.Panel;
            grid.BorderStyle = BorderStyle.None;
            grid.RowHeadersVisible = false;
            grid.AllowUserToAddRows = false;
            grid.ReadOnly = true;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.DefaultCellStyle.Font = new Font("Segoe UI", 9f);
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            grid.Columns.Add("kind", "Type");
            grid.Columns.Add("date", "Date");
            grid.Columns.Add("size", "Taille (Ko)");
            foreach (BackupInfo b in list)
                grid.Rows.Add(b.Kind, b.Date.ToString("dd/MM/yyyy HH:mm"), (b.Size / 1024).ToString("n0"));
            f.Controls.Add(grid);
            grid.BringToFront();

            FlowLayoutRow row = new FlowLayoutRow(f);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.Close(); };
            FlatButton ok = FlatButton.DangerBtn("Restaurer cette sauvegarde");
            ok.Click += delegate
            {
                if (grid.SelectedRows.Count == 0) { Ui.Notify("Sélectionnez une sauvegarde."); return; }
                int idx = grid.SelectedRows[0].Index;
                if (!Ui.ConfirmTyped(f, "Confirmer la restauration",
                    "Les données actuelles seront remplacees par la sauvegarde du " + list[idx].Date.ToString("dd/MM/yyyy HH:mm") + ".\nToothVibe devra ensuite etre relance.",
                    "RESTAURER"))
                    return;
                try
                {
                    BackupEngine.Restore(list[idx].Path);
                    // RECHARGER l'état restauré AVANT toute écriture : sinon
                    // l'audit réenregistrerait les données d'avant restauration
                    // et écraserait la sauvegarde restaurée.
                    if (Store.ReloadFromDisk())
                    {
                        Store.EnsureAgendaDefaults();
                        if (Store.CurrentUser != null)
                            Store.Audit("data.restored", "cabinet", "", "Restauration depuis " + list[idx].Path);
                    }
                    try { Store.SaveSettings(); } catch { }
                    Ui.Notify("Sauvegarde restauree et vérifiée. Fermez puis rouvrez ToothVibe.");
                    f.Close();
                }
                catch (Exception ex) { Ui.Error(f, ex.Message); }
            };
            row.Controls.Add(cancel);
            row.Controls.Add(ok);
            f.ShowDialog(FindForm());
        }

        private void RefreshBackupLabel()
        {
            List<BackupInfo> list = BackupEngine.ListBackups(BackupEngine.TargetFolder());
            int daily = list.Count(b => b.Kind == "daily");
            int weekly = list.Count(b => b.Kind == "weekly");
            int monthly = list.Count(b => b.Kind == "monthly");
            _backupResult.Text = list.Count + " archive(s) chiffrée(s) dans " + BackupEngine.TargetFolder() +
                "\nRotation : 7 quotidiennes, 4 hebdomadaires, 12 mensuelles. Actuel : " + daily + " q / " + weekly + " h / " + monthly + " m.";
        }

        private void RefreshWriterStatus()
        {
            if (Store.WritesBlocked)
            {
                _writerStatus.Text = "LECTURE SEULE - " + Store.WritesBlockedReason;
                _writerStatus.ForeColor = Theme.Danger;
            }
            else
            {
                _writerStatus.Text = "Lecture et ecriture (poste titulaire du verrou)";
                _writerStatus.ForeColor = Theme.Ok;
            }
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
            _tva.SelectedIndex = s.TvaMode == "tva" ? 2 : (s.TvaMode == "franchise" ? 1 : 0);
            _mentionTva.Text = s.MentionTvaExoneree;
            _taux.Text = s.TauxTva.ToString("0.#");
            _mentions.Text = s.MentionsDevis;
            _lockMin.Text = s.LockMinutes.ToString();
            _stockDays.Text = s.StockAlertDays.ToString();
            _supportMail.Text = s.SupportEmail;
            _aiEnabled.Checked = s.AiEnabled;
            _aiUrl.Text = s.AiBaseUrl;
            _aiModel.Text = s.AiModel;
            _aiKey.Text = Store.GetAiKey();
            _manifestUrl.Text = s.UpdateManifestUrl;
            _backupFolder.Text = s.BackupFolder;
            _backupOnExit.Checked = s.BackupOnExit;
            _retention.Text = s.RetentionYears.ToString();
            _licenseStatus.Text = LicenseState.StatusText();
            RefreshUsers();
            RefreshWriterStatus();
            RefreshBackupLabel();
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
            try
            {
                Store.EnsureCan("settings.write");
            }
            catch (Exception ex) { Ui.Error(FindForm(), ex.Message); return; }
            Settings s = Store.Data.Settings;
            s.RaisonSociale = _rs.Text.Trim();
            s.Adresse = _adr.Text.Trim();
            s.Siret = _siret.Text.Trim();
            s.Email = _mail.Text.Trim();
            s.Telephone = _tel.Text.Trim();
            s.TvaMode = _tva.SelectedIndex == 2 ? "tva" : (_tva.SelectedIndex == 1 ? "franchise" : "exonere");
            s.MentionTvaExoneree = _mentionTva.Text.Trim();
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
            Store.SetAiKey(_aiKey.Text.Trim());
            s.UpdateManifestUrl = _manifestUrl.Text.Trim();
            s.BackupFolder = _backupFolder.Text.Trim();
            s.BackupOnExit = _backupOnExit.Checked;
            int ry;
            if (!int.TryParse(_retention.Text, out ry) || ry < 1) ry = 10;
            s.RetentionYears = ry;
            Store.Audit("settings.update", "cabinet", "", "Paramètres mis a jour");
            Store.SaveSettings();
            Ui.Notify("Paramètres enregistres.");
        }
    }

    // ------------------------------------------------------------------
    // Registre RGPD (admin) : integrite du journal d'audit, evenements
    // de consentement / export / effacement, durée de conservation.
    // ------------------------------------------------------------------
    public class RgpdPage : Panel
    {
        private DataGridView _grid;
        private Label _integrity;

        public RgpdPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;
            Padding = new Padding(16);
            AutoScroll = true;

            Panel head = new Panel();
            head.Dock = DockStyle.Top;
            head.Height = 52;
            Controls.Add(head);
            Label title = Ui.Caption("Registre RGPD", true, 16);
            title.Location = new Point(0, 4);
            head.Controls.Add(title);
            FlatButton check = FlatButton.PrimaryBtn("Vérifier l'integrite du journal");
            check.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            head.Resize += delegate { check.Location = new Point(head.Width - 250, 8); };
            check.Width = 235;
            check.Click += delegate { VerifyNow(); };
            head.Controls.Add(check);

            Label intro = Ui.Muted(
                "Registre des traitements RGPD : consentements accordes et retires, exports de dossiers, effacements (droit a l'oubli) et evenements de sécurité. " +
                "Durée de conservation conseillee : " + Store.Data.Settings.RetentionYears + " ans (parametrable).");
            intro.Dock = DockStyle.Top;
            intro.Padding = new Padding(0, 4, 0, 4);
            intro.Height = 40;
            Controls.Add(intro);

            _integrity = new Label();
            _integrity.Dock = DockStyle.Top;
            _integrity.Height = 26;
            _integrity.ForeColor = Theme.Muted;
            _integrity.Text = "Journal d'audit : chaine d'empreintes SHA-256 - cliquez sur Vérifier pour controler l'integralite.";
            Controls.Add(_integrity);

            _grid = new DataGridView();
            _grid.Dock = DockStyle.Fill;
            _grid.BackgroundColor = Theme.Panel;
            _grid.BorderStyle = BorderStyle.None;
            _grid.RowHeadersVisible = false;
            _grid.AllowUserToAddRows = false;
            _grid.ReadOnly = true;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _grid.DefaultCellStyle.Font = new Font("Segoe UI", 9f);
            _grid.DefaultCellStyle.SelectionBackColor = Theme.PrimaryLight;
            _grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            _grid.GridColor = Theme.Border;
            _grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Panel;
            _grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
            _grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Panel;
            _grid.EnableHeadersVisualStyles = false;
            _grid.Columns.Add("date", "Date");
            _grid.Columns.Add("user", "Utilisateur");
            _grid.Columns.Add("action", "Evenement");
            _grid.Columns.Add("détail", "Détail");
            Controls.Add(_grid);
            _grid.BringToFront();

            RefreshGrid();
        }

        private void VerifyNow()
        {
            try
            {
                int brokenAt;
                bool ok = Store.VerifyAuditChain(out brokenAt);
                if (ok)
                {
                    _integrity.Text = "Journal d'audit INTEGRE : " + Store.Data.Audit.Count + " entrees verifiees, chaine d'empreintes conforme.";
                    _integrity.ForeColor = Theme.Ok;
                    Ui.Notify("Integrite du journal vérifiée : conforme.");
                }
                else
                {
                    _integrity.Text = "ALERTE : rupture de la chaine d'empreintes a l'entree n." + brokenAt + ". Conservez une copie et contactez le support.";
                    _integrity.ForeColor = Theme.Danger;
                    Store.Audit("audit.integrityfail", "cabinet", "", "Rupture detectee dans la chaine d'audit a l'entree " + brokenAt);
                    Store.SaveSettings();
                }
            }
            catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
        }

        private void RefreshGrid()
        {
            _grid.Rows.Clear();
            string[] watched = new string[] { "consent.grant", "consent.revoke", "patient.export", "patient.erase", "data.migrated", "data.restored", "auth.lockfail", "license.install" };
            List<AuditEntry> entries = Store.Data.Audit
                .Where(a => watched.Contains(a.Action))
                .OrderByDescending(a => a.CreatedAt)
                .Take(400)
                .ToList();
            foreach (AuditEntry a in entries)
            {
                DateTime d;
                DateTime.TryParse(a.CreatedAt, out d);
                _grid.Rows.Add(d.ToString("dd/MM/yyyy HH:mm"), a.UserName, a.Action, a.Summary);
            }
        }
    }

    public class NewUserDialog : TvForm
    {
        public NewUserDialog()
        {
            Text = "Nouveau utilisateur";
            Size = new Size(430, 400);
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            TextBox name = Ui.Input(), mail = Ui.Input(), pw = Ui.Input(), rpps = Ui.Input();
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
            string[] labels = new string[] { "Nom affiche *", "E-mail (identifiant) *", "Role", "Mot de passe *", "N° RPPS (praticien)" };
            Control[] inputs = new Control[] { name, mail, role, pw, rpps };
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

            Label hint = Ui.Muted("Role assistante : dossiers, stock, fournisseurs, devis - pas d'effacement definitif, pas de paramètres.\nRole praticien : tout le suivi clinique et l'effacement RGPD.\nRole administrateur : tout, y compris paramètres et utilisateurs.\nLes interdits sont verifies par la couche de données, pas seulement par les menus.");
            hint.Dock = DockStyle.Top;
            hint.Height = 66;
            Controls.Add(hint);

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Créer le compte");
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
                    Store.CreateUser(mail.Text, name.Text, roleKey, pw.Text, rpps.Text);
                    Ui.Notify("Compte créé.");
                    Close();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            row.Controls.Add(cancel);
            row.Controls.Add(ok);
        }
    }

    // Saisie d'un nouveau mot de passe : champs MASQUES + confirmation.
    // Le mot de passe n'est jamais affiche en clair (plus de AskText).
    public class PasswordPromptDialog : TvForm
    {
        private TextBox _pw1;
        private TextBox _pw2;
        private Label _err;

        public string Password { get { return _pw1.Text; } }

        public PasswordPromptDialog(string title, string label)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            ClientSize = new Size(440, 220);

            Label l = Ui.Caption(label, false, 9.5f);
            l.SetBounds(16, 14, 408, 34);
            Controls.Add(l);

            Label l1 = Ui.Caption("Nouveau mot de passe", false, 9);
            l1.ForeColor = Theme.Muted;
            l1.SetBounds(16, 52, 408, 18);
            Controls.Add(l1);

            _pw1 = Ui.Input();
            _pw1.UseSystemPasswordChar = true;
            _pw1.SetBounds(16, 72, 408, 26);
            Controls.Add(_pw1);

            Label l2 = Ui.Caption("Confirmation (retaper le meme mot de passe)", false, 9);
            l2.ForeColor = Theme.Muted;
            l2.SetBounds(16, 104, 408, 18);
            Controls.Add(l2);

            _pw2 = Ui.Input();
            _pw2.UseSystemPasswordChar = true;
            _pw2.SetBounds(16, 124, 408, 26);
            Controls.Add(_pw2);

            _err = new Label();
            _err.ForeColor = Theme.Danger;
            _err.AutoSize = false;
            _err.SetBounds(16, 152, 408, 18);
            Controls.Add(_err);

            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.SetBounds(232, 176, 96, 32);
            cancel.DialogResult = DialogResult.Cancel;
            Controls.Add(cancel);

            FlatButton ok = FlatButton.PrimaryBtn("Enregistrer");
            ok.SetBounds(336, 176, 88, 32);
            ok.Click += delegate
            {
                if (_pw1.Text.Length == 0) { _err.Text = "Le mot de passe est obligatoire."; return; }
                if (_pw1.Text != _pw2.Text) { _err.Text = "Les deux mots de passe ne sont pas identiques."; return; }
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(ok);

            AcceptButton = ok;
            CancelButton = cancel;
        }
    }
}
