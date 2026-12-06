using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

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
                            DicomImage img = DicomFile.Parse(path);
                            using (Bitmap bmp = DicomFile.ToBitmap(img))
                            {
                                string tmp = Path.Combine(Path.GetTempPath(), "tv_dcm_" + Guid.NewGuid().ToString("N") + ".png");
                                bmp.Save(tmp, System.Drawing.Imaging.ImageFormat.Png);
                                PFile f = Store.SaveFile(p.Id, "imaging", Path.GetFileNameWithoutExtension(name) + ".png", tmp, null);
                                f.Modality = "autre";
                                Store.UpdateFile(f, p.Id);
                                try { File.Delete(tmp); } catch { }
                            }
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
                            errors.Add(name + " : format non accepte en imagerie (DICOM non compresse, JPG, PNG).");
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
                Form f = new Form();
                f.Text = "Fichiers non importes (" + errors.Count + ")";
                f.Size = new Size(560, 340);
                f.StartPosition = FormStartPosition.CenterParent;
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
                Form ask = new Form();
                ask.Text = "Ouverture du scan";
                ask.Size = new Size(430, 170);
                ask.StartPosition = FormStartPosition.CenterParent;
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
            Form f = new Form();
            f.Text = fdi > 0 ? "Nouvel acte - dent " + fdi : "Nouvel acte";
            f.Size = new Size(470, 380);
            f.StartPosition = FormStartPosition.CenterParent;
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
                if (string.IsNullOrEmpty(lib.Text.Trim())) { Ui.Error(f, "Le libelle de l'acte est obligatoire."); return; }
                int t = 0;
                string raw = tooth.Text.Trim();
                if (raw.Length > 0 && (!int.TryParse(raw, out t) || !Fdi.Valid(t)))
                {
                    Ui.Error(f, "Numero FDI invalide. Exemples : 16, 21, 36, 51.");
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
                Ui.Notify("Acte enregistre.");
                if (onChanged != null) onChanged();
                f.Close();
            };
            row.Controls.Add(cancel);
            row.Controls.Add(ok);
            f.ShowDialog(owner);
        }
    }

    // ------------------------------------------------------------------
    // Fenetre principale : barre laterale + pages.
    // ------------------------------------------------------------------
    public class MainForm : Form
    {
        private Panel _sidebar;
        private Panel _content;
        private Panel _userBox;
        private List<NavItem> _navItems = new List<NavItem>();
        private int _navHover = -1;
        private ActivityFilter _filter = new ActivityFilter();
        private Timer _lockTimer = new Timer();
        public PatientsPage CurrentPatientsPage;

        public MainForm()
        {
            TvApp.Instance = this;
            Text = "ToothVibe - " + Store.Data.Settings.RaisonSociale;
            MinimumSize = new Size(1180, 720);
            StartPosition = FormStartPosition.CenterScreen;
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
            NavTo("patients");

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

            KeyPreview = true;
            KeyDown += GlobalKeys;

            FormClosing += delegate
            {
                Store.Save();
            };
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
            Store.Audit("auth.lock", "user", Store.CurrentUser.Id, auto ? "Verrouillage automatique (inactivite)" : "Verrouillage manuel");
            Store.Save();
            using (LockForm lf = new LockForm(Store.CurrentUser.DisplayName))
            {
                DialogResult r = lf.ShowDialog(this);
                if (r == DialogResult.Abort)
                {
                    Close();
                }
            }
            Store.Audit("auth.unlock", "user", Store.CurrentUser.Id, "Session deverrouillee");
            Store.Save();
        }

        public void RebuildNav()
        {
            _navItems.Clear();
            _navItems.Add(new NavItem("patients", "Patients", "users"));
            _navItems.Add(new NavItem("stock", "Stock", "box"));
            _navItems.Add(new NavItem("suppliers", "Fournisseurs", "truck"));
            _navItems.Add(new NavItem("quotes", "Devis", "quote"));
            _navItems.Add(new NavItem("help", "Aide", "help"));
            if (Store.IsAdmin()) _navItems.Add(new NavItem("settings", "Parametres", "gear"));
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
            if (key == "patients")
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
            else if (key == "help")
            {
                _content.Controls.Add(new HelpPage());
            }
            else if (key == "settings")
            {
                if (!Store.IsAdmin())
                {
                    Ui.Error(this, "Les parametres sont reserves au role administrateur.");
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
            Label legal = Ui.Muted("ToothVibe est un logiciel libre (AGPL-3.0). Aide a la decision : ne constitue pas un diagnostic et ne remplace pas le jugement du praticien. Aucune donnee de sante ne quitte votre ordinateur, sauf envoi explicite au conseiller IA apres consentement.");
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
                "Ou sont mes donnees ?\r\n" +
                "Sur votre ordinateur uniquement, dans le dossier :\r\n" +
                Store.DataDir + "\r\n" +
                "Faites regulierement une copie de ce dossier sur une cle USB ou votre NAS.\r\n\r\n" +
                "Comment sauvegarder ?\r\n" +
                "Fermez ToothVibe, copiez le dossier de donnees, c'est tout.\r\n" +
                "Conservez la sauvegarde hors de la machine principale.\r\n\r\n" +
                "Raccourcis utiles :\r\n" +
                "Ctrl+K : recherche patient   -   L : verrouiller   -   Echap : fermer une visionneuse\r\n\r\n" +
                "Import imagerie : DICOM non compresse, JPG, PNG.\r\n" +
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
            actions.Size = new Size(440, 240);
            actions.Location = new Point(580, 0);
            actions.BackColor = Theme.Panel;
            actions.Padding = new Padding(18);
            cards.Controls.Add(actions);

            Label note = Ui.Muted("L'e-mail au support n'attache jamais de fichier patient. L'assistant d'aide logiciel n'inclut pas le dossier ouvert ; il faut l'autoriser explicitement, et les donnees sont pseudonymisees.");
            note.Dock = DockStyle.Top;
            note.Height = 70;
            note.Padding = new Padding(0, 8, 0, 0);
            actions.Controls.Add(note);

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
                    System.Diagnostics.Process.Start("mailto:" + mail + "?subject=ToothVibe%20-%20demande%20d%27aide");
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
}
