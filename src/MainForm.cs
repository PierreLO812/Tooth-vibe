using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ToothVibe
{
    // Helpers statiques partages (imports, visionneuse 3D, actes).
    public static class TvApp
    {
        public static MainForm Instance;

        public static void ImportFiles(IWin32Window owner, Patient p, string kind, string[] paths)
        {
            List<string> errors = new List<string>();
            int imported = 0;
            foreach (string path in paths)
            {
                string name = Path.GetFileName(path);
                string ext = (Path.GetExtension(path) ?? "").ToLowerInvariant();
                try
                {
                    if (kind == "imaging")
                    {
                        if (ext == ".dcm" || ext == ".dicom")
                        {
                            // le fichier DICOM d'origine est conserve tel quel
                            // (chiffre dans le coffre). Si le format est
                            // lisible par ToothVibe, il s'affichera avec
                            // fenetrage ; sinon message clair.
                            PFile f = Store.SaveFile(p.Id, "imaging", name, path, null);
                            f.Modality = "autre";
                            try
                            {
                                DicomImage test = DicomFile.ParseBytes(File.ReadAllBytes(path));
                                if (test != null) f.Modality = "autre";
                            }
                            catch (Exception dex)
                            {
                                errors.Add(name + " : DICOM non affichable (" + dex.Message + "). Le fichier d'origine est tout de meme conserve et chiffre ; exportez un JPG/PNG depuis votre logiciel d'imagerie pour l'afficher.");
                                Store.UpdateFile(f, p.Id);
                                continue;
                            }
                            Store.UpdateFile(f, p.Id);
                        }
                        else if (ext == ".jpg" || ext == ".jpeg" || ext == ".png")
                        {
                            using (Image test = Image.FromFile(path)) { }
                            PFile f = Store.SaveFile(p.Id, "imaging", name, path, null);
                            f.Modality = "photo";
                            Store.UpdateFile(f, p.Id);
                        }
                        else
                        {
                            errors.Add(name + " : format non accepte en imagerie (DICOM, JPG, PNG).");
                            continue;
                        }
                        imported++;
                    }
                    else if (kind == "scan3d")
                    {
                        if (ext != ".stl" && ext != ".ply" && ext != ".obj")
                        {
                            errors.Add(name + " : format non accepte en scan 3D (STL, PLY, OBJ uniquement).");
                            continue;
                        }
                        // validation immediate : le fichier doit etre un vrai maillage
                        Mesh check = MeshIO.Load(path);
                        if (check == null)
                        {
                            errors.Add(name + " : fichier illisible.");
                            continue;
                        }
                        PFile f = Store.SaveFile(p.Id, "scan3d", name, path, null);
                        string low = name.ToLowerInvariant();
                        if (low.Contains("3shape")) f.Source = "3shape";
                        else if (low.Contains("medit")) f.Source = "medit";
                        else if (low.Contains("itero")) f.Source = "itero";
                        else f.Source = "autre";
                        Store.UpdateFile(f, p.Id);
                        imported++;
                    }
                    else
                    {
                        Store.SaveFile(p.Id, "document", name, path, null);
                        imported++;
                    }
                }
                catch (Exception ex)
                {
                    errors.Add(name + " : " + ex.Message);
                }
            }
            if (imported > 0) Ui.Notify(imported + " fichier" + (imported > 1 ? "s" : "") + " importe" + (imported > 1 ? "s" : "") + ".");
            if (errors.Count > 0)
            {
                Form f = new TvForm();
                f.Text = "Fichiers non importes (" + errors.Count + ")";
                f.Size = new Size(560, 340);
                f.StartPosition = FormStartPosition.CenterParent;
                f.AutoScaleMode = AutoScaleMode.Dpi;
                f.Font = new Font("Segoe UI", 9.5f);
                f.ShowInTaskbar = false;
                TextBox t = new TextBox();
                t.Multiline = true; t.ReadOnly = true; t.ScrollBars = ScrollBars.Vertical; t.Dock = DockStyle.Fill;
                t.Text = string.Join("\r\n", errors.ToArray());
                f.Controls.Add(t);
                FlowLayoutRow row = new FlowLayoutRow(f);
                FlatButton close = FlatButton.SecondaryBtn("Fermer");
                close.Click += delegate { f.Close(); };
                row.Controls.Add(close);
                f.ShowDialog(owner);
            }
        }

        public static void OpenScanViewer(PFile f)
        {
            List<PFile> scans = Store.FilesFor(f.PatientId).Where(x => x.Kind == "scan3d").ToList();
            PFile second = null;
            if (scans.Count > 1)
            {
                List<PFile> others = scans.Where(x => x.Id != f.Id).ToList();
                Form ask = new TvForm();
                ask.Text = "Ouverture du scan";
                ask.Size = new Size(430, 170);
                ask.StartPosition = FormStartPosition.CenterParent;
                ask.AutoScaleMode = AutoScaleMode.Dpi;
                ask.ShowInTaskbar = false;
                ask.Font = new Font("Segoe UI", 9.5f);
                ask.BackColor = Theme.Bg;
                Label l = Ui.Caption("Afficher en comparatif avec un autre scan ?", false, 9);
                l.ForeColor = Theme.Muted; l.Dock = DockStyle.Top; l.Padding = new Padding(12, 12, 12, 2);
                ask.Controls.Add(l);
                ComboBox combo = Ui.Combo(); combo.Dock = DockStyle.Top;
                combo.Items.Add("Non, ouvrir seul");
                foreach (PFile o in others) combo.Items.Add(o.OriginalName);
                combo.SelectedIndex = 0;
                ask.Controls.Add(combo);
                FlowLayoutRow row = new FlowLayoutRow(ask);
                FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
                cancel.Click += delegate { ask.DialogResult = DialogResult.Cancel; ask.Close(); };
                FlatButton ok = FlatButton.PrimaryBtn("Ouvrir");
                ok.Click += delegate { ask.DialogResult = DialogResult.OK; ask.Close(); };
                row.Controls.Add(cancel);
                row.Controls.Add(ok);
                if (ask.ShowDialog(TvApp.Instance) == DialogResult.OK && combo.SelectedIndex > 0)
                    second = others[combo.SelectedIndex - 1];
                else if (ask.DialogResult == DialogResult.Cancel) return;
            }
            try
            {
                using (ScanViewerForm v = new ScanViewerForm(f, second)) v.ShowDialog(TvApp.Instance);
            }
            catch (Exception ex) { Ui.Error(TvApp.Instance, ex.Message); }
        }

        public static void OpenActeForm(IWin32Window owner, Patient p, int fdi, Action onChanged)
        {
            Form f = new TvForm();
            f.Text = fdi > 0 ? "Nouvel acte - dent " + fdi : "Nouvel acte";
            f.Size = new Size(470, 380);
            f.StartPosition = FormStartPosition.CenterParent;
            f.AutoScaleMode = AutoScaleMode.Dpi;
            f.ShowInTaskbar = false;
            f.Font = new Font("Segoe UI", 9.5f);
            f.BackColor = Theme.Bg;

            Label dLab = Ui.Caption("Date de l'acte", false, 9); dLab.ForeColor = Theme.Muted; dLab.Dock = DockStyle.Top; dLab.Padding = new Padding(14, 12, 14, 2);
            f.Controls.Add(dLab);
            DateTimePicker dp = Ui.DatePick(); dp.Dock = DockStyle.Top; dp.Value = DateTime.Now;
            f.Controls.Add(dp);

            Label lLab = Ui.Caption("Libelle *", false, 9); lLab.ForeColor = Theme.Muted; lLab.Dock = DockStyle.Top; lLab.Padding = new Padding(14, 8, 14, 2);
            f.Controls.Add(lLab);
            ComboBox lib = new ComboBox();
            lib.Dock = DockStyle.Top;
            lib.DropDownStyle = ComboBoxStyle.DropDown;
            lib.Font = new Font("Segoe UI", 10f);
            foreach (string t in Labels.ActeTemplates) lib.Items.Add(t);
            f.Controls.Add(lib);

            Label tLab = Ui.Caption("Dent concernee (FDI, facultatif)", false, 9); tLab.ForeColor = Theme.Muted; tLab.Dock = DockStyle.Top; tLab.Padding = new Padding(14, 8, 14, 2);
            f.Controls.Add(tLab);
            TextBox tooth = Ui.Input(); tooth.Dock = DockStyle.Top;
            if (fdi > 0) tooth.Text = fdi.ToString();
            f.Controls.Add(tooth);

            Label sLab = Ui.Caption("Faces (ex : MOD, facultatif)", false, 9); sLab.ForeColor = Theme.Muted; sLab.Dock = DockStyle.Top; sLab.Padding = new Padding(14, 8, 14, 2);
            f.Controls.Add(sLab);
            TextBox faces = Ui.Input(); faces.Dock = DockStyle.Top;
            f.Controls.Add(faces);

            Label nLab = Ui.Caption("Notes (facultatif)", false, 9); nLab.ForeColor = Theme.Muted; nLab.Dock = DockStyle.Top; nLab.Padding = new Padding(14, 8, 14, 2);
            f.Controls.Add(nLab);
            TextBox note = new TextBox();
            note.Multiline = true; note.Height = 56; note.Dock = DockStyle.Top; note.BorderStyle = BorderStyle.FixedSingle;
            f.Controls.Add(note);

            FlowLayoutRow row = new FlowLayoutRow(f);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Enregistrer l'acte");
            ok.Click += delegate
            {
                if (string.IsNullOrEmpty(lib.Text.Trim())) { Ui.Error(f, "Le libellé de l'acte est obligatoire."); return; }
                int t = 0;
                string raw = tooth.Text.Trim();
                if (raw.Length > 0 && (!int.TryParse(raw, out t) || !Fdi.Valid(t)))
                {
                    Ui.Error(f, "Numéro FDI invalide. Exemples : 16, 21, 36, 51.");
                    return;
                }
                Acte a = new Acte();
                a.PatientId = p.Id;
                a.ToothFdi = t;
                a.Date = dp.Value.ToString("yyyy-MM-dd");
                a.Libelle = lib.Text.Trim();
                a.Surfaces = faces.Text.Trim().ToUpperInvariant();
                a.Description = note.Text.Trim();
                Store.SaveActe(a);
                Ui.Notify("Acte enregistré.");
                if (onChanged != null) onChanged();
                f.Close();
            };
            row.Controls.Add(cancel);
            row.Controls.Add(ok);
            f.ShowDialog(owner);
        }
    }

    // ------------------------------------------------------------------
    // Fenêtre principale : barre latérale + pages.
    // ------------------------------------------------------------------
    public class MainForm : TvForm
    {
        private Panel _sidebar;
        private Panel _content;
        private Panel _userBox;
        private List<NavItem> _navItems = new List<NavItem>();
        private int _navHover = -1;
        private ActivityFilter _filter = new ActivityFilter();
        private Timer _lockTimer = new Timer();
        private Timer _handoverTimer = new Timer();
        private LockOverlay _overlay;
        private bool _overlayHooked;
        public PatientsPage CurrentPatientsPage;
        private Panel _licenseBanner;

        public MainForm()
        {
            TvApp.Instance = this;
            // Base mise a jour depuis une version anterieure : rappel du
            // regime TVA a verifier (le choix reste a l'expert-comptable).
            Shown += delegate
            {
                if (Store.UpgradedFromOlder > 0)
                {
                    Store.UpgradedFromOlder = 0;
                    MessageBox.Show(this,
                        "Vos données viennent d'être mises à jour (format v3).\n\n" +
                        "Vérifiez le régime TVA dans Paramètres :\n" +
                        "- « Exonéré de TVA, art. 261-4-1° du CGI » : actes médicaux (le plus courant en cabinet dentaire),\n" +
                        "- « Franchise en base TVA, art. 293 B du CGI » : micro-entreprise,\n" +
                        "- « TVA applicable ».\n\n" +
                        "La mention imprimée sur les devis et factures est modifiable dans les Paramètres.\n" +
                        "Faites valider ce choix par votre expert-comptable.",
                        "ToothVibe - mise à jour des données",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            };
            Text = "ToothVibe - " + Store.Data.Settings.RaisonSociale;
            MinimumSize = new Size(1180, 720);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;

            _sidebar = new Panel();
            _sidebar.Dock = DockStyle.Left;
            _sidebar.Width = 210;
            _sidebar.BackColor = Color.FromArgb(15, 23, 42);
            _sidebar.Paint += DrawSidebar;
            _sidebar.MouseMove += delegate(object s, MouseEventArgs e)
            {
                int h = HitNav(e.Location);
                if (h != _navHover) { _navHover = h; _sidebar.Invalidate(); }
            };
            _sidebar.MouseLeave += delegate { _navHover = -1; _sidebar.Invalidate(); };
            _sidebar.MouseClick += delegate(object s, MouseEventArgs e)
            {
                int h = HitNav(e.Location);
                if (h >= 0) NavTo(_navItems[h].Key);
            };
            Controls.Add(_sidebar);

            _content = new Panel();
            _content.Dock = DockStyle.Fill;
            _content.BackColor = Theme.Bg;
            Controls.Add(_content);
            _content.BringToFront();

            _userBox = new Panel();
            _userBox.Dock = DockStyle.Bottom;
            _userBox.Height = 84;
            _userBox.BackColor = Color.FromArgb(15, 23, 42);
            _userBox.Paint += DrawUserBox;
            _userBox.MouseClick += delegate { LockNow(); };
            _userBox.Cursor = Cursors.Hand;
            _sidebar.Controls.Add(_userBox);
            ToolTip tt = new ToolTip();
            tt.SetToolTip(_userBox, "Cliquer pour verrouiller la session (raccourci : touche L)");

            RebuildNav();
            BuildLicenseBanner();
            // page d'accueil : agenda (reglable) ou patients
            if (Store.Data.Settings.AgendaOpenOnStart && Store.Can("agenda.read")) NavTo("agenda");
            else NavTo("patients");

            Application.AddMessageFilter(_filter);
            _lockTimer.Interval = 20000;
            _lockTimer.Tick += delegate
            {
                if ((DateTime.Now - _filter.LastActivity).TotalMinutes >= Store.Data.Settings.LockMinutes)
                {
                    LockNow(true);
                }
            };
            _lockTimer.Start();

            // verrouillage quand la session Windows se verrouille (Win+L)
            SystemEvents.SessionSwitch += delegate(object s, SessionSwitchEventArgs e)
            {
                if (e.Reason == SessionSwitchReason.SessionLock || e.Reason == SessionSwitchReason.SessionLogoff)
                {
                    if (IsHandleCreated) BeginInvoke((Action)delegate { LockNow(true); });
                }
            };

            KeyPreview = true;
            KeyDown += GlobalKeys;

            FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (_overlay != null && !_overlay.AllowCloseSession)
                {
                    e.Cancel = true;   // Alt+F4 / croix ne ferment pas une session verrouillée
                    return;
                }
                Store.Save();
            };

            Shown += delegate { BackupEngine.MaybeScheduled(DateTime.Now); };

            // multi-poste : un poste lecteur peut demander la main (fichier
            // handover.request, nom du poste uniquement). Ce poste ecrit :
            // il sauvegarde puis libre le verrou ; le demandeur le prend.
            _handoverTimer.Interval = 20000;
            _handoverTimer.Tick += delegate
            {
                if (!NasLock.IsWriter || Store.WritesBlocked) return;
                string req = Store.ReadHandoverRequest();
                if (req == null) return;
                try
                {
                    Store.Audit("agenda.handover.grant", "cabinet", "", "Passation d'écriture accordée sur demande d'un autre poste : données enregistrées, verrou libéré");
                    Store.Save();
                }
                catch { }
                NasLock.Release();
                Store.ClearHandoverRequest();
                Store.WritesBlocked = true;
                Store.WritesBlockedReason = "verrou libéré pour un autre poste (passation)";
                Ui.Notify("Un autre poste a demandé la main : les données sont enregistrées et le verrou est libéré.\nCe poste passe en lecture seule ; utilisez la page Agenda pour redemander l'écriture.");
                NavTo(_currentPage);
            };
            _handoverTimer.Start();
        }

        private void GlobalKeys(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.K)
            {
                if (CurrentPatientsPage != null)
                {
                    NavTo("patients");
                    CurrentPatientsPage.FocusSearch();
                }
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.L && !e.Control && !e.Alt)
            {
                Control c = ActiveControl as Control;
                bool typing = c is TextBox || c is ComboBox;
                if (!typing) { LockNow(); e.Handled = true; }
            }
        }

        public void LockNow()
        {
            LockNow(false);
        }

        public void LockNow(bool auto)
        {
            if (Store.CurrentUser == null) return;
            if (_overlay != null) return;
            // Ferme toutes les fenêtres secondaires ouvertes (visionneuses,
            // devis, IA, dialogues) : rien de visible ne doit survivre au
            // verrouillage.
            List<Form> open = new List<Form>();
            foreach (Form o in Application.OpenForms) open.Add(o);
            foreach (Form o in open)
            {
                if (o == null || o == this || o.IsDisposed) continue;
                try { o.Close(); } catch { }
                try { if (!o.IsDisposed) o.Hide(); } catch { }
            }
            Store.Audit("auth.lock", "user", Store.CurrentUser.Id, auto ? "Verrouillage automatique (inactivite)" : "Verrouillage manuel");
            Store.Save();
            _overlay = new LockOverlay(this);
            // Couvre TOUT le ClientRectangle, barre latérale comprise :
            // pas de Dock.Fill (neutralise par un panneau Dock.Left).
            _overlay.Dock = DockStyle.None;
            _overlay.Bounds = this.ClientRectangle;
            if (!_overlayHooked)
            {
                _overlayHooked = true;
                Resize += delegate
                {
                    if (_overlay != null) _overlay.Bounds = this.ClientRectangle;
                };
            }
            _overlay.Unlocked += delegate
            {
                LockOverlay done = _overlay;
                _overlay = null;
                Controls.Remove(done);
                done.Dispose();
                Store.Audit("auth.unlock", "user", Store.CurrentUser.Id, "Session deverrouillee");
                Store.Save();
            };
            Controls.Add(_overlay);
            _overlay.BringToFront();
            _overlay.Focus();
            ActiveControl = _overlay;
        }

        // Bandeau d'etat de licence (essai, courtoisie, lecture seule).
        private void BuildLicenseBanner()
        {
            if (LicenseState.Mode == "licensed")
            {
                DateTime exp;
                bool soon = DateTime.TryParse(LicenseState.Current.Expiry, out exp) && (exp - DateTime.Now.Date).TotalDays <= 30;
                if (!soon) return;
            }
            _licenseBanner = new Panel();
            _licenseBanner.Dock = DockStyle.Top;
            _licenseBanner.Height = 38;
            bool danger = LicenseState.ReadOnly;
            bool warn = LicenseState.Mode != "licensed";
            _licenseBanner.BackColor = danger ? Theme.DangerBg : (warn ? Color.FromArgb(254, 249, 231) : Theme.PrimaryLight);
            _licenseBanner.Padding = new Padding(14, 8, 14, 8);

            Label txt = Ui.Caption(LicenseState.StatusText(), false, 9.5f);
            txt.ForeColor = danger ? Theme.Danger : (warn ? Color.FromArgb(146, 64, 14) : Theme.Primary);
            txt.Dock = DockStyle.Fill;
            txt.TextAlign = ContentAlignment.MiddleLeft;
            _licenseBanner.Controls.Add(txt);

            FlatButton act = FlatButton.SecondaryBtn("Licence et support");
            act.Anchor = AnchorStyles.Right | AnchorStyles.Top;
            act.Height = 24;
            act.Width = 150;
            _licenseBanner.Resize += delegate { act.Location = new Point(_licenseBanner.Width - act.Width - 12, 7); };
            act.Click += delegate
            {
                if (Store.IsAdmin()) NavTo("settings");
                else
                {
                    using (AboutDialog d = new AboutDialog()) d.ShowDialog(this);
                }
            };
            _licenseBanner.Controls.Add(act);
            Controls.Add(_licenseBanner);
            // ordre de docking (inverse de l'ordre d'ajout) :
            // bandeau (Top) puis barre latérale (Left) puis contenu (Fill)
            Controls.SetChildIndex(_licenseBanner, 2);
            Controls.SetChildIndex(_sidebar, 1);
            Controls.SetChildIndex(_content, 0);
        }

        public void RebuildNav()
        {
            _navItems.Clear();
            _navItems.Add(new NavItem("agenda", "Agenda", "calendar"));
            _navItems.Add(new NavItem("patients", "Patients", "users"));
            _navItems.Add(new NavItem("stock", "Stock", "box"));
            _navItems.Add(new NavItem("suppliers", "Fournisseurs", "truck"));
            _navItems.Add(new NavItem("quotes", "Devis", "quote"));
            _navItems.Add(new NavItem("billing", "Facturation", "euro"));
            _navItems.Add(new NavItem("labo", "Prothèse - laboratoires", "truck"));
            if (Store.Can("stats.read")) _navItems.Add(new NavItem("stats", "Tableau de bord", "quote"));
            _navItems.Add(new NavItem("help", "Aide", "help"));
            if (Store.IsAdmin())
            {
                _navItems.Add(new NavItem("rgpd", "Registre RGPD", "check"));
                _navItems.Add(new NavItem("settings", "Paramètres", "gear"));
            }
            _sidebar.Invalidate();
        }

        private int HitNav(Point p)
        {
            for (int i = 0; i < _navItems.Count; i++)
            {
                if (new Rectangle(0, 70 + i * 52, 210, 52).Contains(p)) return i;
            }
            return -1;
        }

        private void DrawSidebar(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // logo
            Icons.Paint(g, "tooth", new Rectangle(18, 18, 30, 30), Color.White);
            TextRenderer.DrawText(g, "ToothVibe", new Font("Segoe UI", 13f, FontStyle.Bold), new Rectangle(54, 16, 150, 36), Color.White);
            for (int i = 0; i < _navItems.Count; i++)
            {
                Rectangle r = new Rectangle(0, 70 + i * 52, 210, 52);
                bool active = _navItems[i].Key == _currentPage;
                bool hover = i == _navHover;
                if (active)
                {
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 30, 41, 59))) g.FillRectangle(b, r);
                    using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, 0, r.Top, 4, r.Height);
                }
                else if (hover)
                {
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(255, 30, 41, 59))) g.FillRectangle(b, r);
                }
                Icons.Paint(g, _navItems[i].Icon, new Rectangle(20, r.Top + 14, 24, 24), active ? Color.White : Color.FromArgb(148, 163, 184));
                TextRenderer.DrawText(g, _navItems[i].Label, new Font("Segoe UI", 10.5f, active ? FontStyle.Bold : FontStyle.Regular),
                    new Rectangle(56, r.Top, 150, r.Height), active ? Color.White : Color.FromArgb(203, 213, 225),
                    TextFormatFlags.VerticalCenter);
            }
        }

        private void DrawUserBox(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.DrawLine(new Pen(Color.FromArgb(51, 65, 85)), 0, 0, 210, 0);
            Icons.Paint(g, "lock", new Rectangle(16, 26, 22, 22), Color.FromArgb(148, 163, 184));
            string who = Store.CurrentUser != null ? Store.CurrentUser.DisplayName : "";
            string role = Store.CurrentUser != null ? (Store.CurrentUser.Role == "admin" ? "Administrateur" : Store.CurrentUser.Role == "praticien" ? "Praticien" : "Assistante") : "";
            TextRenderer.DrawText(g, who, new Font("Segoe UI", 9.5f, FontStyle.Bold), new Rectangle(46, 20, 158, 22), Color.White, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, role + " - verrouiller", new Font("Segoe UI", 8.5f), new Rectangle(46, 44, 158, 20), Color.FromArgb(148, 163, 184));
        }

        private string _currentPage = "";

        public void NavTo(string key)
        {
            _currentPage = key;
            CurrentPatientsPage = null;
            _content.Controls.Clear();
            if (key == "agenda")
            {
                if (!Store.Can("agenda.read")) { Ui.Error(this, "Votre role n'a pas acces a l'agenda."); NavTo("patients"); return; }
                _content.Controls.Add(new AgendaPage());
            }
            else if (key == "patients")
            {
                CurrentPatientsPage = new PatientsPage(this);
                _content.Controls.Add(CurrentPatientsPage);
            }
            else if (key == "stock")
            {
                _content.Controls.Add(new StockPage());
            }
            else if (key == "suppliers")
            {
                _content.Controls.Add(new SuppliersPage());
            }
            else if (key == "quotes")
            {
                _content.Controls.Add(new QuotesPage());
            }
            else if (key == "billing")
            {
                if (!Store.Can("pay.write") && !Store.Can("invoice.issue"))
                {
                    Ui.Error(this, "Votre rôle n'a pas accès à la facturation.");
                    NavTo("patients");
                    return;
                }
                _content.Controls.Add(new BillingPage());
            }
            else if (key == "labo")
            {
                if (!Store.Can("lab.write"))
                {
                    Ui.Error(this, "Votre rôle n'a pas accès aux bons de laboratoire.");
                    NavTo("patients");
                    return;
                }
                _content.Controls.Add(new LabOrdersPage());
            }
            else if (key == "stats")
            {
                if (!Store.Can("stats.read"))
                {
                    Ui.Error(this, "Le tableau de bord est réservé aux rôles praticien et administrateur.");
                    NavTo("patients");
                    return;
                }
                _content.Controls.Add(new StatsPage());
            }
            else if (key == "help")
            {
                _content.Controls.Add(new HelpPage());
            }
            else if (key == "rgpd")
            {
                if (!Store.IsAdmin())
                {
                    Ui.Error(this, "Le registre RGPD est reserve au role administrateur.");
                    NavTo("patients");
                    return;
                }
                _content.Controls.Add(new RgpdPage());
            }
            else if (key == "settings")
            {
                if (!Store.IsAdmin())
                {
                    Ui.Error(this, "Les paramètres sont reserves au role administrateur.");
                    NavTo("patients");
                    return;
                }
                _content.Controls.Add(new SettingsPage());
            }
            _sidebar.Invalidate();
        }

        public void OpenPatient(Patient p)
        {
            _content.Controls.Clear();
            CurrentPatientsPage = null;
            PatientFilePage page = new PatientFilePage(this, p);
            _content.Controls.Add(page);
            _currentPage = "patient";
            _sidebar.Invalidate();
        }
    }

    public class NavItem
    {
        public string Key;
        public string Label;
        public string Icon;
        public NavItem(string key, string label, string icon) { Key = key; Label = label; Icon = icon; }
    }

    // ------------------------------------------------------------------
    // Page Aide.
    // ------------------------------------------------------------------
    public class HelpPage : Panel
    {
        public HelpPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;
            Padding = new Padding(24);
            AutoScroll = true;

            // ordre d'ajout inverse de l'ordre visuel (dernier ajoute = en haut)
            Label legal = Ui.Muted("ToothVibe est un logiciel libre (AGPL-3.0). Aide a la decision : ne constitue pas un diagnostic et ne remplace pas le jugement du praticien. Aucune donnee de sante ne quitte votre ordinateur, sauf envoi explicite au conseiller IA après consentement.");
            legal.Dock = DockStyle.Bottom;
            legal.Height = 60;
            legal.Padding = new Padding(0, 10, 0, 0);
            Controls.Add(legal);

            Panel cards = new Panel();
            cards.Dock = DockStyle.Top;
            cards.Height = 540;
            cards.BackColor = Theme.Bg;
            Controls.Add(cards);

            Label title = Ui.Caption("Aide ToothVibe", true, 16);
            title.Dock = DockStyle.Top;
            title.Padding = new Padding(0, 0, 0, 10);
            Controls.Add(title);

            // carte FAQ
            Panel faq = new Panel();
            faq.Size = new Size(560, 540);
            faq.BackColor = Theme.Panel;
            faq.Padding = new Padding(18);
            cards.Controls.Add(faq);
            TextBox faqBox = new TextBox();
            faqBox.Multiline = true;
            faqBox.ReadOnly = true;
            faqBox.ScrollBars = ScrollBars.Vertical;
            faqBox.Dock = DockStyle.Fill;
            faqBox.BorderStyle = BorderStyle.None;
            faqBox.Font = new Font("Segoe UI", 9.5f);
            faqBox.Text =
                "Ou sont mes données ?\r\n" +
                "Sur votre ordinateur uniquement, CHIFFREES (AES-256), dans le dossier :\r\n" +
                Store.DataDir + "\r\n" +
                "Une phrase de recuperation (donnee lors de l'installation) permet de les rouvrir sur un autre poste.\r\n\r\n" +
                "Comment sauvegarder ?\r\n" +
                "ToothVibe créé automatiquement une sauvegarde chiffrée quotidienne et a la fermeture,\r\n" +
                "avec une rotation de 7 jours / 4 semaines / 12 mois. Verifiez dans Paramètres que le dossier\r\n" +
                "de sauvegarde est un disque distinct (externe ou NAS).\r\n\r\n" +
                "Raccourcis utiles :\r\n" +
                "Ctrl+K : recherche patient   -   L : verrouiller   -   Echap : fermer une visionneuse\r\n\r\n" +
                "Import imagerie : DICOM (le fichier d'origine est conserve), JPG, PNG.\r\n" +
                "Import scans 3D : STL, PLY, OBJ (exports 3Shape, Medit, iTero).\r\n" +
                "Les formats proprietaires fermes (.3ox, etc.) ne sont pas supportes.\r\n\r\n" +
                "Le conseiller IA ne pose jamais de diagnostic et n'analyse aucune image.\r\n" +
                "Les dents et caries sont marquees manuellement par le praticien.";
            faq.Controls.Add(faqBox);
            Label faqTitle = Ui.Caption("Questions frequentes", true, 11);
            faqTitle.ForeColor = Theme.Primary;
            faqTitle.Dock = DockStyle.Top;
            faqTitle.Padding = new Padding(0, 0, 0, 8);
            faq.Controls.Add(faqTitle);

            // carte contact (ordre inverse : dernier ajoute en haut)
            Panel actions = new Panel();
            actions.Size = new Size(440, 330);
            actions.Location = new Point(580, 0);
            actions.BackColor = Theme.Panel;
            actions.Padding = new Padding(18);
            cards.Controls.Add(actions);

            Label note = Ui.Muted("L'e-mail au support n'attache jamais de donnee patient : le journal technique ne contient que des informations logicielles.");
            note.Dock = DockStyle.Top;
            note.Height = 44;
            note.Padding = new Padding(0, 8, 0, 0);
            actions.Controls.Add(note);

            FlatButton about = FlatButton.SecondaryBtn("A propos de ToothVibe (version, licence)");
            about.Dock = DockStyle.Top;
            about.Click += delegate
            {
                using (AboutDialog d = new AboutDialog()) d.ShowDialog(FindForm());
            };
            actions.Controls.Add(about);

            FlatButton crash = FlatButton.SecondaryBtn("Envoyer le journal technique au support");
            crash.Dock = DockStyle.Top;
            crash.Click += delegate { CrashLog.SendToSupport(FindForm()); };
            actions.Controls.Add(crash);

            FlatButton aiHelp = FlatButton.SecondaryBtn("Assistant d'aide logiciel (IA)");
            aiHelp.Dock = DockStyle.Top;
            aiHelp.Click += delegate
            {
                using (AiCounselorForm ai = new AiCounselorForm(null)) ai.ShowDialog(FindForm());
            };
            actions.Controls.Add(aiHelp);

            FlatButton support = FlatButton.PrimaryBtn("Ecrire au support par e-mail");
            support.Dock = DockStyle.Top;
            support.Click += delegate
            {
                string mail = Store.Data.Settings.SupportEmail;
                if (string.IsNullOrEmpty(mail)) mail = "support@toothvibe.example";
                    try
                    {
                        Shell.Open("mailto:" + mail + "?subject=ToothVibe%20-%20demande%20d%27aide");
                    }
                    catch (Exception ex) { Ui.Error(FindForm(), "Impossible d'ouvrir votre messagerie : " + ex.Message); }
            };
            actions.Controls.Add(support);

            Label actTitle = Ui.Caption("Nous joindre", true, 11);
            actTitle.ForeColor = Theme.Primary;
            actTitle.Dock = DockStyle.Top;
            actTitle.Padding = new Padding(0, 0, 0, 8);
            actions.Controls.Add(actTitle);
        }
    }

    // ------------------------------------------------------------------
    // A propos : version, licence, mentions legales et tierces parties.
    // ------------------------------------------------------------------
    public class AboutDialog : TvForm
    {
        public AboutDialog()
        {
            Text = "A propos de ToothVibe";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            MaximizeBox = false; MinimizeBox = false;
            ClientSize = new Size(520, 430);
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;

            Panel head = new Panel();
            head.Dock = DockStyle.Top;
            head.Height = 64;
            head.BackColor = Theme.Primary;
            head.Paint += delegate(object s, PaintEventArgs e)
            {
                Icons.Paint(e.Graphics, "tooth", new Rectangle(16, 16, 30, 30), Color.White);
                TextRenderer.DrawText(e.Graphics, "ToothVibe " + AppVersion.Current, new Font("Segoe UI", 14f, FontStyle.Bold), new Rectangle(56, 12, 420, 34), Color.White);
                TextRenderer.DrawText(e.Graphics, "Logiciel de cabinet dentaire - edition locale chiffrée", new Font("Segoe UI", 9f), new Rectangle(56, 40, 440, 22), Color.FromArgb(197, 225, 235));
            };
            Controls.Add(head);

            TextBox body = new TextBox();
            body.Multiline = true;
            body.ReadOnly = true;
            body.ScrollBars = ScrollBars.Vertical;
            body.BorderStyle = BorderStyle.None;
            body.Dock = DockStyle.Fill;
            body.BackColor = Theme.Bg;
            body.Font = new Font("Segoe UI", 9.5f);
            body.Text =
                "Version : " + AppVersion.Current + " (application autonome, données chiffrées AES-256)\r\n" +
                "Licence logicielle : " + LicenseState.StatusText() + "\r\n" +
                (LicenseState.Current != null ? "Licence accordee a : " + LicenseState.Current.Cabinet + " (plan " + LicenseState.Current.Plan + ")\r\n" : "") +
                "\r\n" +
                "Licence du code source : GNU AGPL-3.0 (fichier LICENSE fourni avec le logiciel).\r\n" +
                "Le code source complet est joignable sur demande - c'est votre garantie d'absence de fonctions cachees.\r\n" +
                "\r\n" +
                "Tierces parties :\r\n" +
                "- Microsoft .NET Framework 4.x (bibliotheques systeme, redistribue avec Windows)\r\n" +
                "- Police Segoe UI (typographie de l'interface, fournie avec Windows)\r\n" +
                "- Aucune autre bibliotheque, aucun service en ligne obligatoire, aucun traceur.\r\n" +
                "\r\n" +
                "Le conseiller IA (facultatif) necessite une connexion vers le fournisseur configure par l'administrateur. Les envois sont pseudonymises et journalises.\r\n" +
                "\r\n" +
                "Support : voir la page Aide de l'application.";
            Controls.Add(body);
            body.BringToFront();

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton close = FlatButton.PrimaryBtn("Fermer");
            close.Click += delegate { Close(); };
            row.Controls.Add(close);
        }
    }
}
