// Interface des modules cliniques (v1.1.0) : courriers types avec fusion
// de champs (A7), ordonnances en redaction libre (A8), bons de
// laboratoire avec suivi des retours (A9). Onglets du dossier patient.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace ToothVibe
{
    // Fabrique les onglets ajoutes au dossier patient.
    public static class ClinicTabs
    {
        // ---------------- A7 : courriers ----------------

        public static TabPage LettersTab(Patient p)
        {
            TabPage tab = new TabPage("Courriers");
            tab.BackColor = Theme.Panel;

            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 44;
            tab.Controls.Add(bar);
            FlatButton novo = FlatButton.PrimaryBtn("Nouveau courrier");
            novo.Click += delegate
            {
                using (LetterEditorForm f = new LetterEditorForm(p, null)) f.ShowDialog(novo.FindForm());
                RefreshLetters(tab, p);
            };
            novo.Location = new Point(10, 6);
            bar.Controls.Add(novo);

            DataGridView grid = new DataGridView();
            BillingPage.StyleGrid(grid);
            grid.Name = "lettersGrid";
            tab.Controls.Add(grid);
            grid.BringToFront();
            grid.CellDoubleClick += delegate
            {
                Letter l = SelectedLetter(grid);
                if (l == null) return;
                using (LetterEditorForm f = new LetterEditorForm(p, l)) f.ShowDialog(grid.FindForm());
                RefreshLetters(tab, p);
            };
            RefreshLetters(tab, p);
            return tab;
        }

        private static Letter SelectedLetter(DataGridView g)
        {
            if (g.SelectedRows.Count == 0) { Ui.Notify("Sélectionnez d'abord un courrier."); return null; }
            return g.SelectedRows[0].Tag as Letter;
        }

        private static void RefreshLetters(TabPage tab, Patient p)
        {
            DataGridView grid = null;
            foreach (Control c in tab.Controls) if (c is DataGridView) grid = (DataGridView)c;
            if (grid == null) return;
            grid.Columns.Clear();
            grid.Columns.Add("date", "Date");
            grid.Columns.Add("kind", "Type");
            grid.Columns.Add("titre", "Titre");
            grid.Columns.Add("arch", "Archivé dans Documents");
            foreach (Letter l in Store.LettersFor(p.Id))
            {
                DateTime d = DateTime.MinValue;
                DateTime.TryParse(l.CreatedAt, out d);
                int r = grid.Rows.Add(
                    d == DateTime.MinValue ? l.CreatedAt : d.ToString("dd/MM/yyyy HH:mm"),
                    KindLabel(l.Kind), l.Titre,
                    l.PFileId.Length > 0 ? "Oui" : "Non");
                grid.Rows[r].Tag = l;
            }
        }

        public static string KindLabel(string kind)
        {
            switch (kind)
            {
                case "attestation": return "Attestation";
                case "certificat": return "Certificat";
                case "convocation": return "Convocation";
                case "relance": return "Relance";
                case "consentement": return "Consentement";
                default: return "Courrier";
            }
        }

        // ---------------- A8 : ordonnances ----------------

        public static TabPage PrescriptionsTab(Patient p)
        {
            TabPage tab = new TabPage("Ordonnances");
            tab.BackColor = Theme.Panel;

            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 44;
            tab.Controls.Add(bar);
            FlatButton novo = FlatButton.PrimaryBtn("Nouvelle ordonnance");
            novo.Click += delegate
            {
                if (!Store.Can("rx.write")) { Ui.Error(novo.FindForm(), "Seuls les rôles praticien et administrateur rédigent des ordonnances."); return; }
                using (RxForm f = new RxForm(p)) f.ShowDialog(novo.FindForm());
                RefreshRx(tab, p);
            };
            novo.Location = new Point(10, 6);
            bar.Controls.Add(novo);

            DataGridView grid = new DataGridView();
            BillingPage.StyleGrid(grid);
            grid.Name = "rxGrid";
            tab.Controls.Add(grid);
            grid.BringToFront();
            RefreshRx(tab, p);
            return tab;
        }

        private static void RefreshRx(TabPage tab, Patient p)
        {
            DataGridView grid = null;
            foreach (Control c in tab.Controls) if (c is DataGridView) grid = (DataGridView)c;
            if (grid == null) return;
            grid.Columns.Clear();
            grid.Columns.Add("date", "Date");
            grid.Columns.Add("lines", "Médicaments");
            grid.Columns.Add("by", "Rédigée par");
            foreach (Prescription rx in Store.PrescriptionsFor(p.Id))
            {
                int r = grid.Rows.Add(rx.Date, rx.Lines.Count + " ligne(s)", rx.CreatedBy);
                grid.Rows[r].Tag = rx;
            }
            grid.CellDoubleClick += delegate
            {
                if (grid.SelectedRows.Count == 0) return;
                Prescription rx = grid.SelectedRows[0].Tag as Prescription;
                if (rx == null) return;
                RxPrinter.Print(grid.FindForm(), rx, p, false);
            };
        }
    }

    // ------------------------------------------------------------------
    // Editeur de courrier : modele, fusion de champs, archivage chiffre.
    // ------------------------------------------------------------------
    public class LetterEditorForm : TvForm
    {
        private Patient _patient;
        private Letter _letter;
        private RichTextBox _body;
        private TextBox _titre;
        private ComboBox _kind;
        private ComboBox _signataire;

        public LetterEditorForm(Patient p, Letter existing)
        {
            _patient = p;
            _letter = existing;
            bool isNew = existing == null;
            Text = isNew ? "Nouveau courrier - " + p.FullName() : "Courrier - " + existing.Titre;
            Size = new Size(780, 660);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;

            Panel top = new Panel();
            top.Dock = DockStyle.Top;
            top.Height = 70;
            top.BackColor = Theme.Panel;
            top.Padding = new Padding(12, 8, 12, 0);
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.ColumnCount = 4;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18f));
            t.RowCount = 1;
            _titre = Ui.Input();
            _titre.Dock = DockStyle.Fill;
            _kind = Ui.Combo();
            _kind.Dock = DockStyle.Fill;
            _kind.Items.Add("Courrier");
            _kind.Items.Add("Attestation");
            _kind.Items.Add("Certificat");
            _kind.Items.Add("Convocation");
            _kind.Items.Add("Relance");
            _kind.Items.Add("Consentement");
            // Signataire : uniquement praticien ou administrateur — une
            // assistante peut PREPARER un courrier mais l'attestation est
            // émise au nom du praticien, jamais au sien.
            _signataire = Ui.Combo();
            _signataire.Dock = DockStyle.Fill;
            List<string> signataires = new List<string>();
            foreach (User u in (Store.Data.Users ?? new List<User>()))
            {
                if (!u.Active) continue;
                if (u.Role == "praticien" || u.Role == "admin")
                    if (!signataires.Contains(u.DisplayName)) signataires.Add(u.DisplayName);
            }
            foreach (string n in signataires) _signataire.Items.Add(n);
            string wantSign = existing != null && existing.Signataire.Length > 0 ? existing.Signataire
                : (Store.CurrentUser != null &&
                   (Store.CurrentUser.Role == "praticien" || Store.CurrentUser.Role == "admin")
                   ? Store.CurrentUser.DisplayName : "");
            int si = _signataire.Items.IndexOf(wantSign);
            if (si < 0 && _signataire.Items.Count > 0) si = 0;   // assistante : premier praticien
            _signataire.SelectedIndex = si;
            // Changer le signataire met a jour le corps du courrier (le nom
            // de l'ancien signataire est remplace) sans toucher au reste.
            string prevSign = _signataire.Text;
            _signataire.SelectedIndexChanged += delegate
            {
                string nowSign = _signataire.Text;
                if (prevSign.Trim().Length > 0 && nowSign.Trim().Length > 0 &&
                    _body.Text.Contains(prevSign))
                    _body.Text = _body.Text.Replace(prevSign, nowSign);
                prevSign = nowSign;
            };
            ComboBox tpl = Ui.Combo();
            tpl.Dock = DockStyle.Fill;
            tpl.Items.Add("- à partir de rien -");
            foreach (string s in Templates.Keys) tpl.Items.Add(s);
            tpl.SelectedIndex = 0;
            tpl.SelectedIndexChanged += delegate
            {
                if (tpl.SelectedIndex <= 0) return;
                _body.Text = Merge(Templates[(string)tpl.SelectedItem]);
                if (_titre.Text.Trim().Length == 0) _titre.Text = (string)tpl.SelectedItem;
            };
            if (!isNew)
            {
                _titre.Text = existing.Titre;
                _kind.SelectedIndex = Math.Max(0, _kind.Items.IndexOf(KindLabelOf(existing.Kind)));
                _bodyText = existing.Body;
            }
            Label l1 = Ui.Caption("Titre", false, 8.5f); l1.ForeColor = Theme.Muted; l1.Dock = DockStyle.Bottom;
            Label l2 = Ui.Caption("Type", false, 8.5f); l2.ForeColor = Theme.Muted; l2.Dock = DockStyle.Bottom;
            Label l3 = Ui.Caption("Modèle fourni (modifiable)", false, 8.5f); l3.ForeColor = Theme.Muted; l3.Dock = DockStyle.Bottom;
            Label l4 = Ui.Caption("Signataire (praticien)", false, 8.5f); l4.ForeColor = Theme.Muted; l4.Dock = DockStyle.Bottom;
            t.Controls.Add(l1, 0, 0); t.Controls.Add(l2, 1, 0); t.Controls.Add(l3, 2, 0); t.Controls.Add(l4, 3, 0);
            t.Controls.Add(_titre, 0, 1); t.Controls.Add(_kind, 1, 1); t.Controls.Add(tpl, 2, 1); t.Controls.Add(_signataire, 3, 1);
            top.Controls.Add(t);

            _body = new RichTextBox();
            _body.Dock = DockStyle.Fill;
            _body.Font = new Font("Segoe UI", 10.5f);
            _body.BorderStyle = BorderStyle.FixedSingle;
            if (_bodyText != null) _body.Text = _bodyText;
            else _body.Text = Merge(Templates["Courrier au correspondant"]);

            Controls.Add(_body);
            Controls.Add(top);

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton closeBtn = FlatButton.SecondaryBtn("Fermer");
            closeBtn.Click += delegate { Close(); };
            FlatButton printBtn = FlatButton.SecondaryBtn("Imprimer");
            FlatButton saveBtn = FlatButton.PrimaryBtn("Enregistrer et archiver");
            printBtn.Click += delegate
            {
                LetterPrinter.Print(FindForm(), _titre.Text, _body.Text, true);
            };
            saveBtn.Click += delegate
            {
                try
                {
                    Letter l = _letter != null ? _letter : new Letter();
                    l.PatientId = _patient.Id;
                    l.Titre = _titre.Text.Trim().Length > 0 ? _titre.Text.Trim() : "Courrier";
                    l.Kind = KindOf(_kind.SelectedIndex);
                    l.Body = _body.Text;
                    l.Signataire = _signataire.Text.Trim();
                    Store.SaveLetter(l);
                    Ui.Notify("Courrier enregistré et archivé (chiffré) dans les Documents du patient.");
                    DialogResult = DialogResult.OK;
                    Close();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            row.Controls.Add(closeBtn);
            row.Controls.Add(printBtn);
            row.Controls.Add(saveBtn);
        }

        private string _bodyText;

        private static string KindOf(int idx)
        {
            switch (idx)
            {
                case 1: return "attestation";
                case 2: return "certificat";
                case 3: return "convocation";
                case 4: return "relance";
                case 5: return "consentement";
                default: return "courrier";
            }
        }

        private static string KindLabelOf(string kind)
        {
            return ClinicTabs.KindLabel(kind);
        }

        // Fusion des champs patient / cabinet / praticien / rendez-vous.
        private string Merge(string tpl)
        {
            Settings s = Store.Data.Settings;
            Appointment next = null;
            foreach (Appointment a in (Store.Data.Appointments ?? new List<Appointment>()))
            {
                if (a.PatientId == _patient.Id && a.Active && a.StartDt > DateTime.Now)
                {
                    if (next == null || a.StartDt < next.StartDt) next = a;
                }
            }
            string txt = tpl;
            txt = txt.Replace("{cabinet}", s.RaisonSociale);
            txt = txt.Replace("{adresse_cabinet}", s.Adresse);
            txt = txt.Replace("{telephone_cabinet}", s.Telephone);
            txt = txt.Replace("{patient}", _patient.FullName());
            txt = txt.Replace("{prenom}", _patient.Prenom);
            txt = txt.Replace("{nom}", _patient.Nom);
            txt = txt.Replace("{date_naissance}", _patient.DateNaissance);
            txt = txt.Replace("{adresse_patient}", _patient.Adresse);
            txt = txt.Replace("{numero_dossier}", _patient.NumeroDossier);
            txt = txt.Replace("{date}", DateTime.Now.ToString("dd/MM/yyyy"));
            string signataire = _signataire != null && _signataire.Text.Trim().Length > 0
                ? _signataire.Text.Trim()
                : (Store.CurrentUser != null ? Store.CurrentUser.DisplayName : "");
            txt = txt.Replace("{praticien}", signataire);
            if (next != null)
            {
                txt = txt.Replace("{rdv_date}", next.StartDt.ToString("dd/MM/yyyy"));
                txt = txt.Replace("{rdv_heure}", next.StartDt.ToString("HH:mm"));
            }
            else
            {
                txt = txt.Replace("{rdv_date}", "[date de rendez-vous]");
                txt = txt.Replace("{rdv_heure}", "[heure]");
            }
            return txt;
        }

        // Modeles fournis : neutres, relus, modifiables par l'utilisateur.
        public static Dictionary<string, string> Templates
        {
            get
            {
                Dictionary<string, string> d = new Dictionary<string, string>();
                d["Courrier au correspondant"] =
                    "{cabinet}\n{adresse_cabinet}\nTél. : {telephone_cabinet}\n\nLe {date}\n\n" +
                    "Objet : {patient} (dossier n° {numero_dossier})\n\n" +
                    "Cher(e) confrère,\n\n" +
                    "Je vous adresse le dossier de {patient} afin de poursuivre la prise en charge.\n" +
                    "Vous trouverez ci-joint les éléments cliniques utiles.\n\n" +
                    "Je reste à votre disposition pour tout complément d'information.\n\n" +
                    "Je vous prie d'agréer, cher(e) confrère, l'expression de mes salutations distinguées.\n\n" +
                    "{praticien}";
                d["Attestation de présence"] =
                    "{cabinet}\n{adresse_cabinet}\n\nLe {date}\n\n" +
                    "ATTESTATION DE PRÉSENCE\n\n" +
                    "Je soussigné(e) {praticien} atteste que {patient} (né(e) le {date_naissance}) " +
                    "s'est présenté(e) dans ce cabinet dentaire le {date}.\n\n" +
                    "Attestation délivrée à la demande de l'intéressé(e) pour faire valoir ce que de droit.\n\n" +
                    "{praticien}";
                d["Attestation de soins"] =
                    "{cabinet}\n{adresse_cabinet}\n\nLe {date}\n\n" +
                    "ATTESTATION DE SOINS\n\n" +
                    "Je soussigné(e) {praticien} atteste que {patient} (dossier n° {numero_dossier}) " +
                    "a bénéficié de soins dentaires dans ce cabinet.\n\n" +
                    "Délivrée à la demande de l'intéressé(e) pour faire valoir ce que de droit.\n\n" +
                    "{praticien}";
                d["Certificat de rendez-vous"] =
                    "{cabinet}\n\nLe {date}\n\n" +
                    "CERTIFICAT DE RENDEZ-VOUS\n\n" +
                    "Je soussigné(e) {praticien} certifie que {patient} a un rendez-vous dans ce cabinet " +
                    "le {rdv_date} à {rdv_heure}.\n\n" +
                    "Délivré à la demande de l'intéressé(e).\n\n{praticien}";
                d["Convocation"] =
                    "{cabinet}\n{adresse_cabinet}\n\nLe {date}\n\n" +
                    "{patient}\n{adresse_patient}\n\n" +
                    "Objet : convocation en consultation\n\n" +
                    "Nous avons le plaisir de vous convoquer dans notre cabinet le {rdv_date} à {rdv_heure}.\n" +
                    "En cas d'empêchement, merci de nous prévenir au {telephone_cabinet} le plus tôt possible.\n\n" +
                    "{praticien}";
                d["Relance de devis"] =
                    "{cabinet}\n\nLe {date}\n\n" +
                    "{patient}\n{adresse_patient}\n\n" +
                    "Objet : votre devis dentaire\n\n" +
                    "Sauf erreur de notre part, le devis qui vous a été remis n'a pas encore reçu de réponse de votre part.\n" +
                    "Nous restons à votre disposition pour en discuter et planifier les soins à votre convenance.\n\n" +
                    "Cordialement,\n\n{praticien}";
                d["Consentement éclairé"] =
                    "{cabinet}\n\nLe {date}\n\n" +
                    "CONSENTEMENT ÉCLAIRÉ\n\n" +
                    "Je soussigné(e) {patient} (dossier n° {numero_dossier}) reconnais avoir reçu " +
                    "du praticien des informations claires sur les soins proposés, leurs alternatives, " +
                    "leurs risques et leurs conséquences en l'absence de traitement.\n" +
                    "J'ai pu poser toutes mes questions et ai compris les réponses qui m'ont été apportées.\n\n" +
                    "Fait à _________ le _________\nSignature :";
                return d;
            }
        }
    }

    // ------------------------------------------------------------------
    // Ordonnance : redaction libre, aucune base de medicaments, aucun
    // controle d'interaction. Responsabilite du praticien.
    // ------------------------------------------------------------------
    public class RxForm : TvForm
    {
        private Patient _patient;
        private List<RxLine> _lines = new List<RxLine>();
        private TableLayoutPanel _table;

        public RxForm(Patient p)
        {
            _patient = p;
            Text = "Ordonnance - " + p.FullName();
            Size = new Size(820, 620);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;

            // bandeau allergies / antecedents
            Panel banner = new Panel();
            banner.Dock = DockStyle.Top;
            banner.Height = 34;
            banner.BackColor = Theme.DangerBg;
            Label all = new Label();
            all.Dock = DockStyle.Fill;
            all.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            all.ForeColor = Theme.Danger;
            all.TextAlign = ContentAlignment.MiddleLeft;
            all.Padding = new Padding(12, 0, 12, 0);
            string al = ((p.Allergies ?? "").Trim() + "  " + (p.Alertes ?? "").Trim()).Trim();
            all.Text = "Attention - Allergies / antécédents du dossier : " + (al.Length > 0 ? al : "aucun renseigné") +
                       "   -   Rédaction libre sous la responsabilité du praticien (aucun contrôle d'interaction).";
            banner.Controls.Add(all);
            Controls.Add(banner);

            _table = new TableLayoutPanel();
            _table.Dock = DockStyle.Top;
            _table.Height = 380;
            _table.BackColor = Theme.Panel;
            _table.AutoScroll = true;
            _table.ColumnCount = 4;
            _table.Padding = new Padding(12, 8, 12, 8);
            _table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40f));
            _table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
            _table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18f));
            _table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 40f));
            _table.RowCount = 1;

            Label h1 = Ui.Caption("Médicament", true, 8.5f);
            Label h2 = Ui.Caption("Posologie", true, 8.5f);
            Label h3 = Ui.Caption("Durée", true, 8.5f);
            for (int i = 0; i < 3; i++)
            {
                h1.Dock = h2.Dock = h3.Dock = DockStyle.Fill;
                _table.Controls.Add(h1, 0, 0);
                _table.Controls.Add(h2, 1, 0);
                _table.Controls.Add(h3, 2, 0);
            }

            AddLine();

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton closeBtn = FlatButton.SecondaryBtn("Fermer");
            closeBtn.Click += delegate { Close(); };
            FlatButton addBtn = FlatButton.SecondaryBtn("Ajouter une ligne");
            // Toute impression ENREGISTRE d'abord l'ordonnance : jamais de
            // pièce imprimée sans trace dans le dossier, ni sans RPPS
            // (vérifié dans SavePrescription).
            FlatButton printBtn = FlatButton.SecondaryBtn("Enregistrer et imprimer");
            FlatButton bizoneBtn = FlatButton.SecondaryBtn("Enregistrer et imprimer (deux volets)");
            FlatButton saveBtn = FlatButton.PrimaryBtn("Enregistrer");
            addBtn.Click += delegate { AddLine(); };
            printBtn.Click += delegate
            {
                if (!Valid()) return;
                try
                {
                    Prescription rx = Build();
                    Store.SavePrescription(rx);
                    RxPrinter.Print(this, rx, _patient);
                    DialogResult = DialogResult.OK;
                    Close();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            bizoneBtn.Click += delegate
            {
                if (!Valid()) return;
                try
                {
                    Prescription rx = Build();
                    Store.SavePrescription(rx);
                    RxPrinter.Print(this, rx, _patient, true);
                    DialogResult = DialogResult.OK;
                    Close();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            saveBtn.Click += delegate
            {
                if (!Valid()) return;
                try
                {
                    Prescription rx = Build();
                    Store.SavePrescription(rx);
                    Ui.Notify("Ordonnance enregistrée dans le dossier (chiffrée).");
                    DialogResult = DialogResult.OK;
                    Close();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            row.Controls.Add(closeBtn);
            row.Controls.Add(addBtn);
            row.Controls.Add(printBtn);
            row.Controls.Add(bizoneBtn);
            row.Controls.Add(saveBtn);
        }

        private void AddLine()
        {
            RxLine l = new RxLine();
            _lines.Add(l);
            int row = _table.RowCount;
            _table.RowCount = row + 1;
            _table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            TextBox med = Ui.Input(); med.Dock = DockStyle.Fill;
            TextBox pos = Ui.Input(); pos.Dock = DockStyle.Fill;
            TextBox dur = Ui.Input(); dur.Dock = DockStyle.Fill;
            med.TextChanged += delegate { l.Medicament = med.Text; };
            pos.TextChanged += delegate { l.Posologie = pos.Text; };
            dur.TextChanged += delegate { l.Duree = dur.Text; };
            _table.Controls.Add(med, 0, row);
            _table.Controls.Add(pos, 1, row);
            _table.Controls.Add(dur, 2, row);
            FlatButton del = FlatButton.DangerBtn("X");
            del.Dock = DockStyle.Fill;
            del.Height = 24;
            del.Font = new Font("Segoe UI", 8f);
            del.Click += delegate
            {
                foreach (Control c in new Control[] { med, pos, dur, del }) _table.Controls.Remove(c);
                _lines.Remove(l);
            };
            _table.Controls.Add(del, 3, row);
        }

        private bool Valid()
        {
            int count = 0;
            foreach (RxLine l in _lines) if ((l.Medicament ?? "").Trim().Length > 0) count++;
            if (count == 0) { Ui.Error(this, "Saisissez au moins un médicament."); return false; }
            return true;
        }

        private Prescription Build()
        {
            Prescription rx = new Prescription();
            rx.PatientId = _patient.Id;
            foreach (RxLine l in _lines)
            {
                if ((l.Medicament ?? "").Trim().Length == 0) continue;
                RxLine copy = new RxLine();
                copy.Medicament = l.Medicament.Trim();
                copy.Posologie = l.Posologie;
                copy.Duree = l.Duree;
                rx.Lines.Add(copy);
            }
            return rx;
        }
    }
}
