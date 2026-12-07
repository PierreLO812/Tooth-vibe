using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace ToothVibe
{
    // ------------------------------------------------------------------
    // Liste des patients.
    // ------------------------------------------------------------------
    public class PatientsPage : Panel
    {
        private MainForm _host;
        private DataGridView _grid;
        private TextBox _search;

        public PatientsPage(MainForm host)
        {
            _host = host;
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;
            Padding = new Padding(16);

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
                Patient p = Selected();
                if (p != null) _host.OpenPatient(p);
            };
            Controls.Add(_grid);

            Panel head = new Panel();
            head.Dock = DockStyle.Top;
            head.Height = 54;
            head.BackColor = Theme.Bg;
            Controls.Add(head);   // ajoute en dernier = place en haut

            Label title = Ui.Caption("Patients", true, 16);
            title.Location = new Point(0, 4);
            head.Controls.Add(title);

            _search = Ui.Input();
            _search.Location = new Point(120, 10);
            _search.Width = 320;
            _search.TextChanged += delegate { RefreshGrid(); };
            head.Controls.Add(_search);
            Label searchHint = Ui.Muted("Rechercher : nom, n" + "\u00b0" + " dossier, téléphone (Ctrl+K)");
            searchHint.Location = new Point(448, 16);
            head.Controls.Add(searchHint);

            FlatButton addBtn = FlatButton.PrimaryBtn("Nouveau patient");
            addBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            head.Resize += delegate
            {
                addBtn.Location = new Point(head.Width - 150, 10);
            };
            addBtn.Click += delegate
            {
                using (PatientDialog d = new PatientDialog(null))
                {
                    if (d.ShowDialog(FindForm()) == DialogResult.OK && d.Saved != null) RefreshGrid();
                }
            };
            head.Controls.Add(addBtn);

            FlatButton csvBtn = FlatButton.SecondaryBtn("Importer CSV");
            csvBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            head.Resize += delegate { csvBtn.Location = new Point(head.Width - 280, 10); };
            csvBtn.Click += delegate { ImportCsv(); RefreshGrid(); };
            head.Controls.Add(csvBtn);

            RefreshGrid();
        }

        public void FocusSearch() { _search.Focus(); _search.SelectAll(); }

        private Patient Selected()
        {
            if (_grid.SelectedRows.Count == 0) return null;
            return _grid.SelectedRows[0].Tag as Patient;
        }

        public void RefreshGrid()
        {
            if (_grid.Columns.Count == 0)
            {
                _grid.Columns.Add("num", "N\u00b0 dossier");
                _grid.Columns.Add("nom", "Nom");
                _grid.Columns.Add("prenom", "Prenom");
                _grid.Columns.Add("naissance", "Naissance");
                _grid.Columns.Add("age", "Age");
                _grid.Columns.Add("tel", "Téléphone");
                _grid.Columns.Add("alertes", "Alertes");
                _grid.Columns["num"].FillWeight = 70;
                _grid.Columns["nom"].FillWeight = 80;
                _grid.Columns["prenom"].FillWeight = 70;
                _grid.Columns["naissance"].FillWeight = 60;
                _grid.Columns["age"].FillWeight = 30;
                _grid.Columns["tel"].FillWeight = 60;
                _grid.Columns["alertes"].FillWeight = 110;
            }
            _grid.Rows.Clear();
            List<Patient> list = Store.SearchPatients(_search.Text);
            foreach (Patient p in list)
            {
                DateTime dob;
                string dobStr = DateTime.TryParse(p.DateNaissance, out dob) ? dob.ToString("dd/MM/yyyy") : "-";
                int age = Store.PatientAge(p);
                string ageStr = age >= 0 ? age + " ans" : "-";
                int idx = _grid.Rows.Add(p.NumeroDossier, p.Nom, p.Prenom, dobStr, ageStr, p.Telephone, p.Alertes);
                _grid.Rows[idx].Tag = p;
                if (!string.IsNullOrEmpty(p.Alertes))
                {
                    _grid.Rows[idx].Cells["alertes"].Style.ForeColor = Theme.Danger;
                    _grid.Rows[idx].Cells["alertes"].Style.SelectionForeColor = Theme.Danger;
                }
            }
        }

        private void ImportCsv()
        {
            using (OpenFileDialog dlg = new OpenFileDialog())
            {
                dlg.Title = "Importer des patients (CSV)";
                dlg.Filter = "Fichiers CSV|*.csv;*.txt|Tous les fichiers|*.*";
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                string[] lines;
                try { lines = File.ReadAllLines(dlg.FileName); }
                catch (Exception ex) { Ui.Error(FindForm(), "Impossible de lire le fichier : " + ex.Message); return; }
                if (lines.Length == 0) { Ui.Error(FindForm(), "Le fichier est vide."); return; }

                // separateur
                char sep = ';';
                if (lines[0].Contains(";")) sep = ';';
                else if (lines[0].Contains(",")) sep = ',';
                else if (lines[0].Contains("\t")) sep = '\t';

                // en-tete ? Les accents sont normalises : « telephone »
                // (notice 1.0.x) et « téléphone » sont tous deux acceptes.
                string[] header = SplitCsv(lines[0], sep);
                Dictionary<string, int> map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                bool hasHeader = header.Length > 0 && header.Any(h => h.Trim().ToLowerInvariant().Contains("nom"));
                if (hasHeader)
                {
                    for (int i = 0; i < header.Length; i++)
                    {
                        string key = Pseudonymizer.StripAccents(header[i].Trim().ToLowerInvariant()).TrimStart('\uFEFF');
                        map[key] = i;
                    }
                }
                string[] cols = new string[] { "nom", "prenom", "date_naissance", "telephone", "email", "adresse" };
                foreach (string col in cols)
                {
                    if (!map.ContainsKey(col))
                    {
                        Ui.Error(FindForm(), "Colonne manquante dans l'en-tete : \"" + col + "\".\n" +
                            "Colonnes attendues : nom;prenom;date_naissance;telephone;email;adresse\n" +
                            "(les accents de l'en-tete sont ignorés : « téléphone » et « prénom » conviennent)");
                        return;
                    }
                }

                List<string> errors = new List<string>();
                int imported = 0;
                for (int i = hasHeader ? 1 : 0; i < lines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i])) continue;
                    string[] f = SplitCsv(lines[i], sep);
                    Func<string, string> get = delegate(string col)
                    {
                        int idx = map[col];
                        return idx < f.Length ? (f[idx] ?? "").Trim() : "";
                    };
                    try
                    {
                        if (string.IsNullOrEmpty(get("nom"))) throw new Exception("nom manquant");
                        Patient p = new Patient();
                        p.Nom = get("nom");
                        p.Prenom = get("prenom");
                        string raw = get("date_naissance");
                        DateTime dob;
                        if (!string.IsNullOrEmpty(raw))
                        {
                            if (!DateTime.TryParseExact(raw, new string[] { "yyyy-MM-dd", "dd/MM/yyyy", "dd/MM/yy", "yyyy/MM/dd" },
                                CultureInfo.InvariantCulture, DateTimeStyles.None, out dob))
                                throw new Exception("date de naissance invalide : \"" + raw + "\"");
                            p.DateNaissance = dob.ToString("yyyy-MM-dd");
                        }
                        p.Telephone = get("telephone");
                        p.Email = get("email");
                        p.Adresse = get("adresse");
                        Store.SavePatient(p);
                        imported++;
                    }
                    catch (Exception ex)
                    {
                        errors.Add("Ligne " + (i + 1) + " : " + ex.Message);
                    }
                }
                string msg = imported + " dossier" + (imported > 1 ? "s" : "") + " importe" + (imported > 1 ? "s" : "") + ".";
                if (errors.Count > 0)
                {
                    Form f = new TvForm();
                    f.Text = "Rapport d'import";
                    f.Size = new Size(520, 360);
                    f.StartPosition = FormStartPosition.CenterParent;
                    f.AutoScaleMode = AutoScaleMode.Dpi;
                    f.Font = new Font("Segoe UI", 9.5f);
                    f.ShowInTaskbar = false;
                    Label l = Ui.Caption(msg + " " + errors.Count + " ligne(s) en erreur :", true, 10);
                    l.Dock = DockStyle.Top;
                    l.Padding = new Padding(12, 12, 12, 6);
                    f.Controls.Add(l);
                    TextBox t = new TextBox();
                    t.Multiline = true; t.ReadOnly = true; t.ScrollBars = ScrollBars.Vertical; t.Dock = DockStyle.Fill;
                    t.Text = string.Join("\r\n", errors.ToArray());
                    f.Controls.Add(t);
                    FlowLayoutRow row = new FlowLayoutRow(f);
                    FlatButton close = FlatButton.SecondaryBtn("Fermer");
                    close.Click += delegate { f.Close(); };
                    row.Controls.Add(close);
                    f.ShowDialog(FindForm());
                }
                else
                {
                    Ui.Notify(msg);
                }
            }
        }

        private static string[] SplitCsv(string line, char sep)
        {
            List<string> parts = new List<string>();
            bool inQuotes = false;
            StringBuilder cur = new StringBuilder();
            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '"')
                {
                    if (inQuotes && i + 1 < line.Length && line[i + 1] == '"') { cur.Append('"'); i++; }
                    else inQuotes = !inQuotes;
                }
                else if (c == sep && !inQuotes)
                {
                    parts.Add(cur.ToString());
                    cur = new StringBuilder();
                }
                else cur.Append(c);
            }
            parts.Add(cur.ToString());
            return parts.ToArray();
        }
    }

    // ------------------------------------------------------------------
    // Formulaire patient (création / modification).
    // ------------------------------------------------------------------
    public class PatientDialog : TvForm
    {
        public Patient Saved;
        private Patient _p;
        private TextBox _nom, _prenom, _tel, _mail, _adr, _med, _allergies, _alertes, _notes, _secu;
        private DateTimePicker _dob;
        private ComboBox _sexe;

        public PatientDialog(Patient existing)
        {
            _p = existing != null ? existing : new Patient();
            Saved = null;
            Text = existing != null ? "Modifier le dossier de " + existing.FullName() : "Nouveau patient";
            Size = new Size(560, 640);
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            ShowInTaskbar = false;
            MaximizeBox = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;

            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.Padding = new Padding(18, 14, 18, 8);
            t.ColumnCount = 2;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62f));

            _nom = Ui.Input(); _prenom = Ui.Input(); _tel = Ui.Input(); _mail = Ui.Input();
            _adr = Multiline(50); _med = Ui.Input(); _allergies = Multiline(40);
            _alertes = Ui.Input(); _notes = Multiline(60); _secu = Ui.Input();
            _sexe = Ui.Combo();
            _sexe.Items.Add("Non renseigné"); _sexe.Items.Add("Féminin"); _sexe.Items.Add("Masculin"); _sexe.Items.Add("Autre");
            _dob = new DateTimePicker();
            _dob.Format = DateTimePickerFormat.Custom;
            _dob.CustomFormat = "dd/MM/yyyy";
            _dob.ShowCheckBox = true;
            _dob.Font = new Font("Segoe UI", 10f);
            _dob.Dock = DockStyle.Fill;

            _nom.Text = _p.Nom; _prenom.Text = _p.Prenom; _tel.Text = _p.Telephone; _mail.Text = _p.Email;
            _adr.Text = _p.Adresse; _med.Text = _p.MedecinTraitant; _allergies.Text = _p.Allergies;
            _alertes.Text = _p.Alertes; _notes.Text = _p.Notes; _secu.Text = _p.NumeroSecu;
            switch (_p.Sexe)
            {
                case "F": _sexe.SelectedIndex = 1; break;
                case "M": _sexe.SelectedIndex = 2; break;
                case "autre": _sexe.SelectedIndex = 3; break;
                default: _sexe.SelectedIndex = 0; break;
            }
            DateTime dob;
            if (DateTime.TryParse(_p.DateNaissance, out dob)) { _dob.Value = dob; _dob.Checked = true; }
            else { _dob.Checked = false; _dob.Value = DateTime.Now.AddYears(-30); }

            AddRow(t, "Nom *", _nom);
            AddRow(t, "Prenom", _prenom);
            AddRow(t, "Date de naissance", _dob);
            AddRow(t, "Sexe", _sexe);
            AddRow(t, "Téléphone", _tel);
            AddRow(t, "E-mail", _mail);
            AddRow(t, "Adresse", _adr);
            AddRow(t, "Medecin traitant", _med);
            AddRow(t, "N. sécurité sociale (facultatif)", _secu);
            AddRow(t, "Allergies", _allergies);
            AddRow(t, "Alerte affichee en bandeau", _alertes);
            AddRow(t, "Notes cliniques", _notes);
            Controls.Add(t);

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Enregistrer");
            ok.Click += delegate
            {
                if (string.IsNullOrEmpty(_nom.Text.Trim())) { Ui.Error(this, "Le nom est obligatoire."); return; }
                _p.Nom = _nom.Text.Trim();
                _p.Prenom = _prenom.Text.Trim();
                _p.DateNaissance = _dob.Checked ? _dob.Value.ToString("yyyy-MM-dd") : "";
                _p.Sexe = new string[] { "non_renseigne", "F", "M", "autre" }[_sexe.SelectedIndex];
                _p.Telephone = _tel.Text.Trim();
                _p.Email = _mail.Text.Trim();
                _p.Adresse = _adr.Text.Trim();
                _p.MedecinTraitant = _med.Text.Trim();
                _p.NumeroSecu = _secu.Text.Trim();
                _p.Allergies = _allergies.Text.Trim();
                _p.Alertes = _alertes.Text.Trim();
                _p.Notes = _notes.Text.Trim();
                try
                {
                    Store.SavePatient(_p);
                    Saved = _p;
                    Ui.Notify("Dossier enregistré (" + _p.NumeroDossier + ").");
                    Close();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            row.Controls.Add(cancel);
            row.Controls.Add(ok);
        }

        private TextBox Multiline(int h)
        {
            TextBox t = new TextBox();
            t.Multiline = true;
            t.Height = h;
            t.BorderStyle = BorderStyle.FixedSingle;
            t.Font = new Font("Segoe UI", 9.5f);
            t.Dock = DockStyle.Fill;
            return t;
        }

        private void AddRow(TableLayoutPanel t, string label, Control input)
        {
            int row = t.RowCount;
            t.RowCount = row + 1;
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Label l = new Label();
            l.Text = label;
            l.ForeColor = Theme.Muted;
            l.Dock = DockStyle.Fill;
            l.TextAlign = ContentAlignment.MiddleLeft;
            t.Controls.Add(l, 0, row);
            input.Margin = new Padding(2, 5, 2, 5);
            t.Controls.Add(input, 1, row);
        }
    }

    // ------------------------------------------------------------------
    // Fiche patient : onglets Aperçu, Schema, Imagerie, Scans, Documents, Devis, Consentements, Audit.
    // ------------------------------------------------------------------
    public class PatientFilePage : Panel
    {
        private MainForm _host;
        private Patient _patient;
        private OdontogramControl _chart;
        private OdontoPanel _toothPanel;
        private FileGallery _imaging, _scans, _docs;
        private DataGridView _quotesGrid, _auditGrid;
        private TableLayoutPanel _overview;
        private Label _alertBar;
        private Label _nameLab, _subLab;

        public PatientFilePage(MainForm host, Patient p)
        {
            _host = host;
            _patient = p;
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;

            // onglets (Fill, ajoutes en premier)
            TabControl tabs = new TabControl();
            tabs.Dock = DockStyle.Fill;
            tabs.Font = new Font("Segoe UI", 10f);
            tabs.Padding = new Point(14, 6);
            tabs.SizeMode = TabSizeMode.Normal;
            tabs.Appearance = TabAppearance.Normal;
            Controls.Add(tabs);

            // bandeau alertes
            _alertBar = new Label();
            _alertBar.Dock = DockStyle.Top;
            _alertBar.Height = 30;
            _alertBar.BackColor = Color.FromArgb(254, 226, 226);
            _alertBar.ForeColor = Color.FromArgb(153, 27, 27);
            _alertBar.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _alertBar.TextAlign = ContentAlignment.MiddleLeft;
            _alertBar.Padding = new Padding(16, 0, 16, 0);
            Controls.Add(_alertBar);

            // en-tete
            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = 78;
            header.BackColor = Theme.Panel;
            header.Paint += delegate(object s, PaintEventArgs e)
            {
                Icons.Paint(e.Graphics, "back", new Rectangle(16, 24, 26, 26), Theme.Primary);
            };
            header.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.X < 52 && e.Y > 16 && e.Y < 60) _host.NavTo("patients");
            };
            header.Cursor = Cursors.Hand;
            Controls.Add(header);   // ajoute en dernier = en haut

            _nameLab = Ui.Caption("", true, 16);
            _nameLab.Location = new Point(58, 12);
            _nameLab.ForeColor = Theme.Text;
            header.Controls.Add(_nameLab);
            _subLab = Ui.Muted("");
            _subLab.Location = new Point(58, 44);
            header.Controls.Add(_subLab);
            FlatButton aiBtn = FlatButton.SecondaryBtn("Conseiller IA");
            aiBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            header.Resize += delegate { aiBtn.Location = new Point(header.Width - 130, 22); };
            aiBtn.Click += delegate
            {
                using (AiCounselorForm ai = new AiCounselorForm(_patient)) ai.ShowDialog(FindForm());
            };
            header.Controls.Add(aiBtn);

            UpdateHeader();

            // ---------------- onglets ----------------
            tabs.TabPages.Add(BuildOverview());
            tabs.TabPages.Add(BuildAppointmentsTab());
            tabs.TabPages.Add(BuildOdonto());
            tabs.TabPages.Add(BuildGallery("Imagerie", "imaging", "Importer des images (DICOM non compresse, JPG, PNG)"));
            tabs.TabPages.Add(BuildGallery("Scans 3D", "scan3d", "Importer des scans (STL, PLY, OBJ)"));
            tabs.TabPages.Add(BuildGallery("Documents", "document", "Importer des documents (PDF, images, courriers)"));
            tabs.TabPages.Add(BuildQuotes());
            tabs.TabPages.Add(ClinicTabs.LettersTab(_patient));
            tabs.TabPages.Add(ClinicTabs.PrescriptionsTab(_patient));
            tabs.TabPages.Add(BuildConsents());
            tabs.TabPages.Add(BuildAudit());
        }

        private void UpdateHeader()
        {
            _nameLab.Text = _patient.FullName();
            DateTime dob;
            string dobStr = DateTime.TryParse(_patient.DateNaissance, out dob) ? dob.ToString("dd/MM/yyyy") : "-";
            int age = Store.PatientAge(_patient);
            string line = "N\u00b0 " + _patient.NumeroDossier + "   -   Ne(e) le " + dobStr +
                (age >= 0 ? " (" + age + " ans)" : "") + "   -   " + Labels.Sexe(_patient.Sexe);
            if (!string.IsNullOrEmpty(_patient.Telephone)) line += "   -   " + _patient.Telephone;
            _subLab.Text = line;
            if (!string.IsNullOrEmpty(_patient.Alertes) || !string.IsNullOrEmpty(_patient.Allergies))
            {
                _alertBar.Visible = true;
                _alertBar.Height = 30;
                string txt = "";
                if (!string.IsNullOrEmpty(_patient.Allergies)) txt += "Allergies : " + _patient.Allergies + "     ";
                if (!string.IsNullOrEmpty(_patient.Alertes)) txt += "Alerte : " + _patient.Alertes;
                _alertBar.Text = txt;
            }
            else
            {
                _alertBar.Visible = false;
                _alertBar.Height = 0;
            }
            // prochain rendez-vous : rappel discret a l'ouverture du dossier
            Appointment next = null;
            foreach (Appointment a in Store.ApptsForPatient(_patient.Id))
            {
                if (!a.Active || a.StartDt < DateTime.Now) continue;
                if (next == null || a.StartDt < next.StartDt) next = a;
            }
            if (next != null && !_alertBar.Visible)
            {
                _alertBar.Visible = true;
                _alertBar.Height = 30;
                _alertBar.BackColor = Theme.PrimaryLight;
                _alertBar.ForeColor = Theme.Primary;
                _alertBar.Text = "Prochain rendez-vous : " + next.StartDt.ToString("dddd dd MMMM à HH:mm", CultureInfo.CurrentCulture) +
                    " (" + Store.ApptTypeLabel(next.TypeId) + ")";
            }
        }

        private void Reload()
        {
            _patient = Store.GetPatient(_patient.Id);
            if (_patient == null) { _host.NavTo("patients"); return; }
            UpdateHeader();
            RefreshOverview();
        }

        // ---------------- Rendez-vous du patient ----------------

        private TabPage BuildAppointmentsTab()
        {
            TabPage page = new TabPage("Rendez-vous");
            page.BackColor = Theme.Bg;
            DataGridView grid = new DataGridView();
            grid.Dock = DockStyle.Fill;
            grid.BackgroundColor = Theme.Panel;
            grid.BorderStyle = BorderStyle.None;
            grid.RowHeadersVisible = false;
            grid.AllowUserToAddRows = false;
            grid.ReadOnly = true;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.DefaultCellStyle.Font = new Font("Segoe UI", 9.5f);
            grid.DefaultCellStyle.SelectionBackColor = Theme.PrimaryLight;
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            grid.GridColor = Theme.Border;
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Panel;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
            grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Panel;
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersHeight = 30;
            grid.Columns.Add("date", "Date");
            grid.Columns.Add("heure", "Heure");
            grid.Columns.Add("type", "Type");
            grid.Columns.Add("praticien", "Praticien");
            grid.Columns.Add("statut", "Statut");
            grid.Columns.Add("motif", "Motif (si annulé/absent)");
            grid.Columns["motif"].FillWeight = 140;
            page.Controls.Add(grid);

            foreach (Appointment a in Store.ApptsForPatient(_patient.Id))
            {
                User pr = Store.Data.Users.Find(u => u.Id == a.PraticienId);
                int idx = grid.Rows.Add(a.StartDt.ToString("dd/MM/yyyy"), a.StartDt.ToString("HH:mm"),
                    Store.ApptTypeLabel(a.TypeId), pr != null ? pr.DisplayName : "-",
                    AgendaPage.StatusLabel(a.Status), a.CancelReason);
                if (!a.Active) grid.Rows[idx].DefaultCellStyle.ForeColor = Theme.Muted;
            }
            if (Store.ApptsForPatient(_patient.Id).Count == 0)
            {
                Label none = Ui.Muted("Aucun rendez-vous enregistré pour ce patient.");
                none.Dock = DockStyle.Top;
                none.Padding = new Padding(18, 8, 18, 0);
                page.Controls.Add(none);
            }
            return page;
        }

        // ---------------- Aperçu ----------------

        private TabPage BuildOverview()
        {
            TabPage page = new TabPage("Aperçu");
            page.BackColor = Theme.Bg;
            page.AutoScroll = true;
            _overview = new TableLayoutPanel();
            _overview.Dock = DockStyle.Fill;
            _overview.Padding = new Padding(14);
            _overview.ColumnCount = 1;
            _overview.AutoScroll = true;
            page.Controls.Add(_overview);
            RefreshOverview();
            return page;
        }

        private void RefreshOverview()
        {
            if (_overview == null) return;
            _overview.SuspendLayout();
            _overview.Controls.Clear();
            _overview.RowCount = 0;
            _overview.RowStyles.Clear();

            AddCardToOverview(OverviewIdentityCard());
            AddCardToOverview(OverviewNotesCard());
            AddCardToOverview(OverviewActesCard());
            AddCardToOverview(OverviewActionsCard());
            _overview.ResumeLayout();
        }

        private void AddCardToOverview(Control card)
        {
            int row = _overview.RowCount;
            _overview.RowCount = row + 1;
            _overview.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            card.Dock = DockStyle.Fill;
            _overview.Controls.Add(card, 0, row);
        }

        private Panel CardBox(string title, int height)
        {
            Panel card = new Panel();
            card.BackColor = Theme.Panel;
            card.Padding = new Padding(14, 10, 14, 10);
            card.Height = height;
            Label t = Ui.Caption(title, true, 10.5f);
            t.ForeColor = Theme.Primary;
            t.Location = new Point(14, 10);
            card.Controls.Add(t);
            return card;
        }

        private Panel OverviewIdentityCard()
        {
            Panel card = CardBox("Identité et coordonnées", 150);
            string lines = "Nom : " + _patient.FullName() +
                "\nN\u00b0 dossier : " + _patient.NumeroDossier +
                "\nSexe : " + Labels.Sexe(_patient.Sexe) +
                (string.IsNullOrEmpty(_patient.MedecinTraitant) ? "" : "\nMedecin traitant : " + _patient.MedecinTraitant);
            Label id = Ui.Muted(lines);
            id.Location = new Point(16, 38);
            id.MaximumSize = new Size(420, 0);
            id.AutoSize = true;
            card.Controls.Add(id);
            Label contact = Ui.Muted(
                (string.IsNullOrEmpty(_patient.Telephone) ? "" : "Téléphone : " + _patient.Telephone + "\n") +
                (string.IsNullOrEmpty(_patient.Email) ? "" : "E-mail : " + _patient.Email + "\n") +
                (string.IsNullOrEmpty(_patient.Adresse) ? "" : "Adresse : " + _patient.Adresse));
            contact.Location = new Point(460, 38);
            contact.MaximumSize = new Size(360, 0);
            contact.AutoSize = true;
            card.Controls.Add(contact);
            FlatButton edit = FlatButton.SecondaryBtn("Modifier");
            edit.Location = new Point(card.Width - 110, 34);
            edit.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            edit.Click += delegate
            {
                using (PatientDialog d = new PatientDialog(_patient))
                {
                    d.ShowDialog(FindForm());
                }
                Reload();
            };
            card.Controls.Add(edit);
            return card;
        }

        private Panel OverviewNotesCard()
        {
            Panel card = CardBox("Notes cliniques", 150);
            TextBox notes = new TextBox();
            notes.Multiline = true;
            notes.Location = new Point(16, 40);
            notes.Width = card.Width - 40;
            notes.Height = 92;
            notes.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            notes.BorderStyle = BorderStyle.FixedSingle;
            notes.Font = new Font("Segoe UI", 10f);
            notes.Text = _patient.Notes;
            notes.Leave += delegate
            {
                if (_patient.Notes != notes.Text)
                {
                    _patient.Notes = notes.Text;
                    Store.SavePatient(_patient);
                    Ui.Notify("Notes enregistrees.");
                }
            };
            card.Controls.Add(notes);
            return card;
        }

        private Panel OverviewActesCard()
        {
            List<Acte> actes = Store.ActesFor(_patient.Id);
            int h = 96 + Math.Min(actes.Count, 6) * 30;
            Panel card = CardBox("Derniers actes (" + actes.Count + ")", h);
            int y = 40;
            foreach (Acte a in actes.Take(6))
            {
                Label l = Ui.Caption("- " + a.Date + " : " + a.Libelle + (a.ToothFdi > 0 ? " (dent " + a.ToothFdi + ")" : "") +
                    (string.IsNullOrEmpty(a.Surfaces) ? "" : " faces " + a.Surfaces), false, 9.5f);
                l.Location = new Point(18, y);
                l.AutoSize = true;
                card.Controls.Add(l);
                y += 30;
            }
            if (actes.Count == 0)
            {
                Label l = Ui.Muted("Aucun acte enregistré.");
                l.Location = new Point(18, y);
                card.Controls.Add(l);
                y += 30;
            }
            FlatButton add = FlatButton.PrimaryBtn("Ajouter un acte");
            add.Location = new Point(16, y + 4);
            add.Click += delegate
            {
                TvApp.OpenActeForm(FindForm(), _patient, 0, RefreshOverview);
            };
            card.Controls.Add(add);
            return card;
        }

        private Panel OverviewActionsCard()
        {
            Panel card = CardBox("Actions sur le dossier", 110);
            FlatButton export = FlatButton.SecondaryBtn("Exporter le dossier (RGPD, archive zip)");
            export.Location = new Point(16, 40);
            export.Click += delegate
            {
                using (SaveFileDialog dlg = new SaveFileDialog())
                {
                    dlg.Filter = "Archive zip|*.zip";
                    string safe = (_patient.Nom + "_" + _patient.Prenom + "_" + _patient.NumeroDossier).Replace(" ", "_");
                    foreach (char c in Path.GetInvalidFileNameChars()) safe = safe.Replace(c, '-');
                    dlg.FileName = "ToothVibe_export_" + safe + ".zip";
                    dlg.Title = "Export RGPD : archive avec données dechiffrees (JSON, résumé PDF, fichiers)";
                    if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                    try
                    {
                        string zip = Store.ExportPatientZip(_patient, dlg.FileName);
                        Ui.Notify(FindForm(), "Archive RGPD exportee :\n" + zip +
                            "\n\nContenu : dossier.json (toutes les données), resume.pdf, fichiers originaux dechiffres.");
                    }
                    catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
                }
            };
            card.Controls.Add(export);

            FlatButton erase = FlatButton.DangerBtn("Effacer (droit a l'oubli RGPD)");
            erase.Location = new Point(300, 40);
            erase.Visible = Store.CanErase();
            erase.Click += delegate
            {
                Ui.Info(FindForm(),
                    "Avant tout effacement :\n" +
                    "Le droit a l'effacement (RGPD) peut entrer en conflit avec l'obligation legale de conserver les dossiers medicaux.\n" +
                    "Verifiez la durée de conservation applicable avant de continuer.");
                if (!Ui.ConfirmTyped(FindForm(), "Effacer definitivement ce dossier",
                    "Toutes les données du dossier " + _patient.FullName() + " (" + _patient.NumeroDossier + ") seront effacees : identité, odontogramme, actes, devis, imagerie, scans, documents, historique IA.\n" +
                    "Les fichiers seront supprimes de facon sécurisée (ecrasement puis suppression). L'historique d'audit est anonymise : seules l'action, la date et l'auteur de chaque evenement sont conserves.\nCette action est journalisee.",
                    (_patient.Nom + " " + _patient.Prenom).Trim()))
                    return;
                try
                {
                    DateTime eraseUtc = DateTime.UtcNow;
                    int n = Store.ErasePatient(_patient);
                    List<string> orphans = Store.SweepOrphanFiles();
                    Ui.Notify("Dossier efface (" + n + " fichier(s) supprimé(s) de facon sécurisée" +
                        (orphans.Count > 0 ? ", " + orphans.Count + " fichier(s) orphelin(s) nettoyes" : "") + ").");
                    // RGPD : les archives chiffrées creees avant l'effacement
                    // contiennent encore le dossier : avertissement obligatoire.
                    // Marge +2 s : toute archive existant a l'instant de
                    // l'effacement est listee (sécurité maximale).
                    List<BackupInfo> stale = BackupEngine.BackupsBefore(BackupEngine.TargetFolder(), eraseUtc.AddSeconds(2));
                    if (stale.Count > 0)
                        WarnStaleBackups(_patient.FullName(), stale);
                    _host.NavTo("patients");
                }
                catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
            };
            card.Controls.Add(erase);
            return card;
        }

        // Avertissement obligatoire après un effacement RGPD : tant qu'une
        // archive anterieure existe, l'oubli n'est pas total. L'admin peut
        // supprimer ces archives de facon sécurisée ou créer une sauvegarde
        // propre post-effacement (les anciennes restant a supprimer).
        private void WarnStaleBackups(string patientName, List<BackupInfo> stale)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("L'oubli n'est PAS total.\n\n");
            sb.Append("Ces archives chiffrées ont ete creees AVANT l'effacement et contiennent encore le dossier ");
            sb.Append(patientName);
            sb.Append(" :\n\n");
            foreach (BackupInfo b in stale)
                sb.Append("  - " + System.IO.Path.GetFileName(b.Path) + "  (" + b.Date.ToString("dd/MM/yyyy HH:mm") + ")\n");
            sb.Append("\nTant qu'une de ces archives existe, les données du dossier restent recuperables.\n");
            sb.Append("Supprimez-les de facon sécurisée, ou créez une sauvegarde propre après effacement.\n");
            sb.Append("(Une sauvegarde post-effacement ne remplace pas la suppression des anciennes.)");

            using (Form f = new TvForm())
            {
                f.Text = "ToothVibe - archives anterieures a l'effacement";
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.StartPosition = FormStartPosition.CenterParent;
                f.AutoScaleMode = AutoScaleMode.Dpi;
                f.MinimizeBox = false;
                f.MaximizeBox = false;
                f.ShowInTaskbar = false;
                f.ClientSize = new Size(660, 300);

                Label txt = new Label();
                txt.Text = sb.ToString();
                txt.Font = new Font("Segoe UI", 9f);
                txt.ForeColor = Theme.Text;
                txt.SetBounds(14, 12, 632, 216);

                FlatButton del = FlatButton.DangerBtn("Supprimer ces archives (sécurisé)");
                del.SetBounds(14, 240, 240, 38);
                del.Click += delegate
                {
                    try
                    {
                        foreach (BackupInfo b in stale) BackupEngine.SecureDeleteBackup(b.Path);
                        Store.Audit("gdpr.archivepurge", "cabinet", "",
                            stale.Count + " archive(s) de sauvegarde anterieure(s) a un effacement RGPD supprimees de facon sécurisée");
                        Store.SaveSettings();
                        Ui.Notify(FindForm(), stale.Count + " archive(s) supprimé(s) de facon sécurisée :\nl'effacement est maintenant complet.");
                        f.Close();
                    }
                    catch (Exception ex) { Ui.Error(f, ex.Message); }
                };

                FlatButton fresh = FlatButton.SecondaryBtn("Créer une sauvegarde après effacement");
                fresh.SetBounds(262, 240, 250, 38);
                fresh.Click += delegate
                {
                    try
                    {
                        string p = BackupEngine.CreatePostEraseBackup(BackupEngine.TargetFolder());
                        Store.Audit("backup.postgdpr", "cabinet", "", "Sauvegarde propre créée après un effacement RGPD : " + System.IO.Path.GetFileName(p));
                        Store.SaveSettings();
                        Ui.Notify(FindForm(), "Sauvegarde post-effacement créée.\nPensez a supprimer les anciennes archives listees.");
                        f.Close();
                    }
                    catch (Exception ex) { Ui.Error(f, ex.Message); }
                };

                FlatButton later = FlatButton.SecondaryBtn("Plus tard");
                later.SetBounds(520, 240, 126, 38);
                later.Click += delegate
                {
                    Ui.Info(f, "Sans suppression des archives listees, l'effacement RGPD du dossier n'est pas complet : les données restent recuperables dans ces archives chiffrées.");
                    f.Close();
                };

                f.Controls.Add(txt);
                f.Controls.Add(del);
                f.Controls.Add(fresh);
                f.Controls.Add(later);
                f.ShowDialog(FindForm());
            }
        }

        // ---------------- Schema ----------------

        private TabPage BuildOdonto()
        {
            TabPage page = new TabPage("Schema dentaire");
            page.BackColor = Theme.Panel;

            Panel host = new Panel();
            host.Dock = DockStyle.Fill;
            host.BackColor = Theme.Panel;
            host.AutoScroll = true;

            _chart = new OdontogramControl();
            _chart.Size = new Size(940, 566);
            _chart.Anchor = AnchorStyles.Top;
            _chart.Location = new Point(0, 46);
            _chart.SetPatient(_patient);
            host.Controls.Add(_chart);
            host.Resize += delegate
            {
                _chart.Location = new Point(Math.Max(0, (host.Width - _chart.Width) / 2), 46);
            };

            _toothPanel = new OdontoPanel();
            _toothPanel.Dock = DockStyle.Right;
            _toothPanel.Width = 340;

            // ordre d'ajout : host (Fill) puis panneau droit puis barre (Top, dernier = en haut)
            page.Controls.Add(host);
            page.Controls.Add(_toothPanel);

            Panel toolbar = new Panel();
            toolbar.Dock = DockStyle.Top;
            toolbar.Height = 44;
            toolbar.BackColor = Theme.Panel;
            page.Controls.Add(toolbar);   // dernier ajoute = en haut

            int x = 10;
            foreach (string mode in new string[] { "adulte", "enfant", "mixte" })
            {
                string label = mode == "adulte" ? "Adulte" : mode == "enfant" ? "Enfant" : "Dentition mixte";
                FlatButton b = FlatButton.SecondaryBtn(label);
                b.Location = new Point(x, 8);
                b.Height = 28;
                b.Tag = mode;
                if (_chart.Mode == mode) b.BaseBackColor = Theme.Primary;
                b.Click += delegate
                {
                    _chart.Mode = (string)b.Tag;
                    foreach (Control c in toolbar.Controls)
                    {
                        FlatButton fb = c as FlatButton;
                        if (fb != null) fb.BaseBackColor = Color.White;
                    }
                    b.BaseBackColor = Theme.Primary;
                    _chart.Invalidate();
                    _toothPanel.ShowTooth(_patient, 0);
                };
                toolbar.Controls.Add(b);
                x += b.Width + 8;
            }
            Label legend = Ui.Muted("Légende : rouge = carie (saisie praticien) - bleu = restauration - gris = absente/extraite - orange = couronne - violet = implant - sarcelle = prothese/bridge - pointilles = incluse");
            legend.Location = new Point(x + 8, 16);
            legend.AutoSize = true;
            toolbar.Controls.Add(legend);

            _toothPanel.ShowTooth(_patient, 0);
            _toothPanel.OnAddActe = delegate(Patient pat, int fdi)
            {
                TvApp.OpenActeForm(FindForm(), pat, fdi, RefreshOverview);
                _chart.Invalidate();
                _toothPanel.ShowTooth(_patient, _chart.SelectedFdi);
            };
            _toothPanel.OnDataChanged = delegate(Patient pat)
            {
                _chart.Invalidate();
            };
            _toothPanel.OnOpenFile = delegate(PFile f)
            {
                if (f.Kind == "scan3d") TvApp.OpenScanViewer(f);
                else
                {
                    try
                    {
                        using (ImagingViewerForm v = new ImagingViewerForm(f)) v.ShowDialog(FindForm());
                    }
                    catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
                }
            };
            _chart.SelectionChanged += delegate
            {
                _toothPanel.ShowTooth(_patient, _chart.SelectedFdi);
            };
            return page;
        }

        // ---------------- Galeries ----------------

        private TabPage BuildGallery(string title, string kind, string hint)
        {
            TabPage page = new TabPage(title);
            page.BackColor = Theme.Bg;
            FileGallery gallery = new FileGallery(kind);
            gallery.SetPatient(_patient);
            page.Controls.Add(gallery);

            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 44;
            bar.BackColor = Theme.Bg;
            page.Controls.Add(bar);   // dernier ajoute = en haut

            FlatButton import = FlatButton.PrimaryBtn("Importer");
            import.Location = new Point(14, 8);
            import.Click += delegate
            {
                using (OpenFileDialog dlg = new OpenFileDialog())
                {
                    dlg.Multiselect = true;
                    if (kind == "imaging") dlg.Filter = "Images|*.dcm;*.dicom;*.jpg;*.jpeg;*.png";
                    else if (kind == "scan3d") dlg.Filter = "Maillages 3D|*.stl;*.ply;*.obj";
                    dlg.Title = hint;
                    if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                    TvApp.ImportFiles(FindForm(), _patient, kind, dlg.FileNames);
                    gallery.RefreshGallery();
                }
            };
            bar.Controls.Add(import);

            if (kind == "scan3d")
            {
                FlatButton compare = FlatButton.SecondaryBtn("Comparer deux scans");
                compare.Location = new Point(110, 8);
                compare.Click += delegate
                {
                    List<PFile> scans = Store.FilesFor(_patient.Id).Where(x => x.Kind == "scan3d").ToList();
                    if (scans.Count < 2) { Ui.Info(FindForm(), "Importez au moins deux scans pour utiliser le comparatif."); return; }
                    Form f = new TvForm();
                    f.Text = "Comparatif de scans";
                    f.Size = new Size(440, 200);
                    f.StartPosition = FormStartPosition.CenterParent;
                    f.AutoScaleMode = AutoScaleMode.Dpi;
                    f.Font = new Font("Segoe UI", 9.5f);
                    f.ShowInTaskbar = false;
                    f.BackColor = Theme.Bg;
                    Label l1 = Ui.Caption("Premier scan", false, 9); l1.ForeColor = Theme.Muted; l1.Dock = DockStyle.Top; l1.Padding = new Padding(12, 10, 12, 2);
                    f.Controls.Add(l1);
                    ComboBox c1 = Ui.Combo(); c1.Dock = DockStyle.Top;
                    foreach (PFile s in scans) c1.Items.Add(s.OriginalName);
                    c1.SelectedIndex = 0;
                    f.Controls.Add(c1);
                    Label l2 = Ui.Caption("Second scan", false, 9); l2.ForeColor = Theme.Muted; l2.Dock = DockStyle.Top; l2.Padding = new Padding(12, 6, 12, 2);
                    f.Controls.Add(l2);
                    ComboBox c2 = Ui.Combo(); c2.Dock = DockStyle.Top;
                    foreach (PFile s in scans) c2.Items.Add(s.OriginalName);
                    c2.SelectedIndex = Math.Min(1, scans.Count - 1);
                    f.Controls.Add(c2);
                    FlowLayoutRow row = new FlowLayoutRow(f);
                    FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
                    cancel.Click += delegate { f.Close(); };
                    FlatButton ok = FlatButton.PrimaryBtn("Ouvrir le comparatif");
                    ok.Click += delegate
                    {
                        f.Close();
                        try
                        {
                            using (ScanViewerForm v = new ScanViewerForm(scans[c1.SelectedIndex], scans[c2.SelectedIndex])) v.ShowDialog(FindForm());
                        }
                        catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
                    };
                    row.Controls.Add(cancel);
                    row.Controls.Add(ok);
                    f.ShowDialog(FindForm());
                };
                bar.Controls.Add(compare);
            }

            Label h = Ui.Muted(hint + " - ou glissez-deposez directement ici.");
            h.Location = new Point(kind == "scan3d" ? 260 : 110, 16);
            h.AutoSize = true;
            bar.Controls.Add(h);

            if (kind == "imaging") _imaging = gallery;
            else if (kind == "scan3d") _scans = gallery;
            else _docs = gallery;
            return page;
        }

        // ---------------- Devis du patient ----------------

        private TabPage BuildQuotes()
        {
            TabPage page = new TabPage("Devis");
            page.BackColor = Theme.Bg;

            _quotesGrid = new DataGridView();
            _quotesGrid.Dock = DockStyle.Fill;
            _quotesGrid.BackgroundColor = Theme.Panel;
            _quotesGrid.BorderStyle = BorderStyle.None;
            _quotesGrid.RowHeadersVisible = false;
            _quotesGrid.AllowUserToAddRows = false;
            _quotesGrid.ReadOnly = true;
            _quotesGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _quotesGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _quotesGrid.DefaultCellStyle.Font = new Font("Segoe UI", 9.5f);
            _quotesGrid.DefaultCellStyle.SelectionBackColor = Theme.PrimaryLight;
            _quotesGrid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            _quotesGrid.GridColor = Theme.Border;
            _quotesGrid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _quotesGrid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Panel;
            _quotesGrid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
            _quotesGrid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Panel;
            _quotesGrid.EnableHeadersVisualStyles = false;
            _quotesGrid.ColumnHeadersHeight = 30;
            _quotesGrid.Columns.Add("num", "Numéro");
            _quotesGrid.Columns.Add("objet", "Objet");
            _quotesGrid.Columns.Add("status", "Statut");
            _quotesGrid.Columns.Add("ttc", "Total TTC");
            page.Controls.Add(_quotesGrid);

            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 44;
            bar.BackColor = Theme.Bg;
            page.Controls.Add(bar);

            FlatButton add = FlatButton.PrimaryBtn("Nouveau devis");
            add.Location = new Point(14, 8);
            add.Click += delegate
            {
                Quote q = new Quote();
                q.PatientId = _patient.Id;
                using (QuoteEditorForm ed = new QuoteEditorForm(q)) ed.ShowDialog(FindForm());
                RefreshQuotes();
            };
            bar.Controls.Add(add);

            FlatButton open = FlatButton.SecondaryBtn("Ouvrir");
            open.Location = new Point(130, 8);
            open.Click += delegate
            {
                Quote q = SelectedQuote();
                if (q == null) return;
                using (QuoteEditorForm ed = new QuoteEditorForm(q)) ed.ShowDialog(FindForm());
                RefreshQuotes();
            };
            bar.Controls.Add(open);

            FlatButton print = FlatButton.SecondaryBtn("Imprimer / PDF");
            print.Location = new Point(202, 8);
            print.Click += delegate
            {
                Quote q = SelectedQuote();
                if (q != null) QuotePrinter.Print(FindForm(), q);
            };
            bar.Controls.Add(print);

            FlatButton status = FlatButton.SecondaryBtn("Statut");
            status.Location = new Point(324, 8);
            status.Click += delegate
            {
                Quote q = SelectedQuote();
                if (q == null) return;
                QuotesPage.ChangeStatus(FindForm(), q);
                RefreshQuotes();
            };
            bar.Controls.Add(status);

            RefreshQuotes();
            return page;
        }

        private Quote SelectedQuote()
        {
            if (_quotesGrid.SelectedRows.Count == 0) { Ui.Notify("Sélectionnez d'abord un devis."); return null; }
            return _quotesGrid.SelectedRows[0].Tag as Quote;
        }

        private void RefreshQuotes()
        {
            if (_quotesGrid == null) return;
            _quotesGrid.Rows.Clear();
            foreach (Quote q in Store.QuotesForPatient(_patient.Id))
            {
                int idx = _quotesGrid.Rows.Add(q.Number, q.Objet, Labels.QuoteStatus(q.Status), q.TotalTtc.ToString("0.00") + " EUR");
                _quotesGrid.Rows[idx].Tag = q;
            }
        }

        // ---------------- Consentements ----------------

        private TabPage BuildConsents()
        {
            TabPage page = new TabPage("Consentements");
            page.BackColor = Theme.Bg;
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.Padding = new Padding(18, 14, 18, 10);
            t.ColumnCount = 2;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 70f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30f));
            page.Controls.Add(t);

            string[] keys = new string[] { "soins", "imagerie", "ia", "autre" };
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i];
                Consent c = Store.GetConsent(_patient.Id, key);
                bool granted = c != null && c.Granted;
                CheckBox cb = new CheckBox();
                cb.Text = Labels.ConsentLabels[i];
                cb.Checked = granted;
                cb.Font = new Font("Segoe UI", 10f);
                cb.AutoSize = true;
                cb.Dock = DockStyle.Fill;
                cb.CheckedChanged += delegate
                {
                    Store.SetConsent(_patient.Id, key, cb.Checked);
                    RefreshConsentDates(t, keys);
                    if (key == "ia" && cb.Checked) Ui.Notify("Consentement IA accorde : le conseiller pourra etre utilise pour ce dossier (données pseudonymisees).");
                };
                t.Controls.Add(cb, 0, i);
                Label date = new Label();
                date.ForeColor = Theme.Muted;
                date.Dock = DockStyle.Fill;
                date.TextAlign = ContentAlignment.MiddleLeft;
                t.Controls.Add(date, 1, i);
                t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            }
            RefreshConsentDates(t, keys);

            Label hint = Ui.Muted("Le consentement IA est requis avant tout envoi au conseiller IA pour ce patient. Sans lui, l'envoi est bloque. Les autres consentements documentent l'accord du patient.");
            hint.Dock = DockStyle.Bottom;
            hint.Height = 50;
            hint.Padding = new Padding(18, 8, 18, 0);
            page.Controls.Add(hint);
            return page;
        }

        private void RefreshConsentDates(TableLayoutPanel t, string[] keys)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                Consent c = Store.GetConsent(_patient.Id, keys[i]);
                Control ctrl = t.GetControlFromPosition(1, i);
                Label date = ctrl as Label;
                if (date == null) continue;
                if (c != null && c.Granted)
                {
                    DateTime d;
                    string s = DateTime.TryParse(c.GrantedAt, out d) ? d.ToString("dd/MM/yyyy") : c.GrantedAt;
                    date.Text = "Accorde le " + s + " par " + c.Proof;
                }
                else if (c != null && !string.IsNullOrEmpty(c.RevokedAt))
                {
                    DateTime d;
                    string s = DateTime.TryParse(c.RevokedAt, out d) ? d.ToString("dd/MM/yyyy") : c.RevokedAt;
                    date.Text = "Retire le " + s;
                }
                else date.Text = "Non accorde";
            }
        }

        // ---------------- Audit du dossier ----------------

        private TabPage BuildAudit()
        {
            TabPage page = new TabPage("Audit du dossier");
            page.BackColor = Theme.Bg;
            _auditGrid = new DataGridView();
            _auditGrid.Dock = DockStyle.Fill;
            _auditGrid.BackgroundColor = Theme.Panel;
            _auditGrid.BorderStyle = BorderStyle.None;
            _auditGrid.RowHeadersVisible = false;
            _auditGrid.AllowUserToAddRows = false;
            _auditGrid.ReadOnly = true;
            _auditGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _auditGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _auditGrid.DefaultCellStyle.Font = new Font("Segoe UI", 9f);
            _auditGrid.DefaultCellStyle.SelectionBackColor = Theme.PrimaryLight;
            _auditGrid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            _auditGrid.GridColor = Theme.Border;
            _auditGrid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _auditGrid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Panel;
            _auditGrid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
            _auditGrid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Panel;
            _auditGrid.EnableHeadersVisualStyles = false;
            _auditGrid.ColumnHeadersHeight = 30;
            _auditGrid.Columns.Add("date", "Date et heure");
            _auditGrid.Columns.Add("user", "Utilisateur");
            _auditGrid.Columns.Add("action", "Action");
            _auditGrid.Columns.Add("détail", "Détail");
            _auditGrid.Columns["date"].FillWeight = 70;
            _auditGrid.Columns["user"].FillWeight = 50;
            _auditGrid.Columns["action"].FillWeight = 60;
            _auditGrid.Columns["détail"].FillWeight = 150;
            page.Controls.Add(_auditGrid);

            foreach (AuditEntry a in Store.AuditForPatient(_patient.Id))
            {
                DateTime d;
                DateTime.TryParse(a.CreatedAt, out d);
                _auditGrid.Rows.Add(d.ToString("dd/MM/yyyy HH:mm"), a.UserName, a.Action, a.Summary);
            }
            Label hint = Ui.Muted("Journal append-only : chaque action sur ce dossier est tracee (qui, quoi, quand). Il n'est pas modifiable depuis l'application.");
            hint.Dock = DockStyle.Top;
            hint.Height = 30;
            hint.Padding = new Padding(18, 6, 18, 0);
            page.Controls.Add(hint);
            return page;
        }
    }
}
