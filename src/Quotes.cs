using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using System.Windows.Forms;

namespace ToothVibe
{
    public class QuotesPage : Panel
    {
        private DataGridView _grid;

        public QuotesPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;
            Padding = new Padding(16);

            Panel head = new Panel();
            head.Dock = DockStyle.Top;
            head.Height = 52;
            Controls.Add(head);
            Label title = Ui.Caption("Devis", true, 16);
            title.Location = new Point(0, 4);
            head.Controls.Add(title);

            FlatButton status = FlatButton.SecondaryBtn("Changer le statut");
            FlatButton dup = FlatButton.SecondaryBtn("Dupliquer");
            FlatButton plan = FlatButton.SecondaryBtn("Planifier les séances");
            FlatButton print = FlatButton.PrimaryBtn("Imprimer / PDF");
            FlatButton edit = FlatButton.SecondaryBtn("Ouvrir");
            FlatButton add = FlatButton.PrimaryBtn("Nouveau devis");
            status.Anchor = dup.Anchor = print.Anchor = edit.Anchor = add.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            plan.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            head.Resize += delegate
            {
                add.Location = new Point(head.Width - 150, 8);
                edit.Location = new Point(head.Width - 230, 8);
                print.Location = new Point(head.Width - 370, 8);
                dup.Location = new Point(head.Width - 490, 8);
                status.Location = new Point(head.Width - 660, 8);
                plan.Location = new Point(head.Width - 830, 8);
            };
            plan.Click += delegate
            {
                Quote q = Selected();
                if (q == null) return;
                if (q.Status != "accepte") { Ui.Notify("Seul un devis accepté peut être planifié en séances."); return; }
                using (PlanSessionsForm f = new PlanSessionsForm(q)) f.ShowDialog(FindForm());
                RefreshGrid();
            };
            add.Click += delegate
            {
                Patient p = PickPatient(FindForm());
                if (p == null) return;
                Quote q = new Quote();
                q.PatientId = p.Id;
                using (QuoteEditorForm ed = new QuoteEditorForm(q)) ed.ShowDialog(FindForm());
                RefreshGrid();
            };
            edit.Click += delegate
            {
                Quote q = Selected();
                if (q == null) return;
                using (QuoteEditorForm ed = new QuoteEditorForm(q)) ed.ShowDialog(FindForm());
                RefreshGrid();
            };
            print.Click += delegate
            {
                Quote q = Selected();
                if (q == null) return;
                QuotePrinter.Print(FindForm(), q);
            };
            dup.Click += delegate
            {
                Quote q = Selected();
                if (q == null) return;
                Quote copy = Store.DuplicateQuote(q);
                Ui.Notify("Devis duplique : " + copy.Number);
                RefreshGrid();
            };
            status.Click += delegate
            {
                Quote q = Selected();
                if (q == null) return;
                ChangeStatus(FindForm(), q);
                RefreshGrid();
            };
            head.Controls.Add(status);
            head.Controls.Add(dup);
            head.Controls.Add(plan);
            head.Controls.Add(print);
            head.Controls.Add(edit);
            head.Controls.Add(add);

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
                Quote q = Selected();
                if (q == null) return;
                using (QuoteEditorForm ed = new QuoteEditorForm(q)) ed.ShowDialog(FindForm());
                RefreshGrid();
            };
            Controls.Add(_grid);
            _grid.BringToFront();

            RefreshGrid();
        }

        public static Patient PickPatient(IWin32Window owner)
        {
            List<Patient> patients = Store.Patients();
            if (patients.Count == 0) { Ui.Error(owner, "Créez d'abord un patient."); return null; }
            Form f = new TvForm();
            f.Text = "Nouveau devis - choisir le patient";
            f.Size = new Size(460, 160);
            f.StartPosition = FormStartPosition.CenterParent;
            f.AutoScaleMode = AutoScaleMode.Dpi;
            f.ShowInTaskbar = false;
            f.Font = new Font("Segoe UI", 9.5f);
            f.BackColor = Theme.Bg;
            Label l = Ui.Caption("Patient concerne", false, 9); l.ForeColor = Theme.Muted; l.Dock = DockStyle.Top; l.Padding = new Padding(12, 12, 12, 2);
            f.Controls.Add(l);
            ComboBox combo = Ui.Combo(); combo.Dock = DockStyle.Top;
            foreach (Patient p in patients) combo.Items.Add(p.FullName() + "  (n" + "\u00b0 " + p.NumeroDossier + ")");
            combo.SelectedIndex = 0;
            f.Controls.Add(combo);
            FlowLayoutRow row = new FlowLayoutRow(f);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Continuer");
            ok.Click += delegate { f.DialogResult = DialogResult.OK; f.Close(); };
            row.Controls.Add(cancel);
            row.Controls.Add(ok);
            if (f.ShowDialog(owner) == DialogResult.OK) return patients[combo.SelectedIndex];
            return null;
        }

        public static void ChangeStatus(IWin32Window owner, Quote q)
        {
            Form f = new TvForm();
            f.Text = "Statut du devis " + q.Number;
            f.Size = new Size(420, 170);
            f.StartPosition = FormStartPosition.CenterParent;
            f.AutoScaleMode = AutoScaleMode.Dpi;
            f.ShowInTaskbar = false;
            f.Font = new Font("Segoe UI", 9.5f);
            f.BackColor = Theme.Bg;
            Label l = Ui.Caption("Nouveau statut", false, 9); l.ForeColor = Theme.Muted; l.Dock = DockStyle.Top; l.Padding = new Padding(12, 12, 12, 2);
            f.Controls.Add(l);
            ComboBox combo = Ui.Combo(); combo.Dock = DockStyle.Top;
            string[] keys = new string[] { "brouillon", "envoye", "accepte", "refuse", "expire" };
            foreach (string k in keys) combo.Items.Add(Labels.QuoteStatus(k));
            combo.SelectedIndex = Array.IndexOf(keys, q.Status);
            f.Controls.Add(combo);
            FlowLayoutRow row = new FlowLayoutRow(f);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Appliquer");
            ok.Click += delegate
            {
                Store.SetQuoteStatus(q, keys[combo.SelectedIndex]);
                if (q.Status == "accepte") Ui.Notify("Devis accepte : il n'est plus editable (dupliquez-le si besoin).");
                f.DialogResult = DialogResult.OK;
                f.Close();
            };
            row.Controls.Add(cancel);
            row.Controls.Add(ok);
            f.ShowDialog(owner);
        }

        private Quote Selected()
        {
            if (_grid.SelectedRows.Count == 0) { Ui.Notify("Sélectionnez d'abord un devis dans la liste."); return null; }
            return _grid.SelectedRows[0].Tag as Quote;
        }

        public void RefreshGrid()
        {
            if (_grid.Columns.Count == 0)
            {
                _grid.Columns.Add("num", "Numéro");
                _grid.Columns.Add("patient", "Patient");
                _grid.Columns.Add("objet", "Objet");
                _grid.Columns.Add("status", "Statut");
                _grid.Columns.Add("ttc", "Total TTC");
                _grid.Columns.Add("date", "Émis le");
            }
            _grid.Rows.Clear();
            foreach (Quote q in Store.Quotes())
            {
                Patient p = Store.GetPatient(q.PatientId);
                DateTime d;
                DateTime.TryParse(q.IssuedAt, out d);
                int idx = _grid.Rows.Add(q.Number, p != null ? p.FullName() : "-", q.Objet,
                    Labels.QuoteStatus(q.Status), q.TotalTtc.ToString("0.00") + " EUR",
                    q.IssuedAt != "" ? d.ToString("dd/MM/yyyy") : "-");
                _grid.Rows[idx].Tag = q;
            }
        }
    }

    // ------------------------------------------------------------------
    // Editeur de devis.
    // ------------------------------------------------------------------
    public class QuoteEditorForm : TvForm
    {
        private Quote _quote;
        private List<QuoteLine> _lines = new List<QuoteLine>();
        private TableLayoutPanel _linesTable;
        private Label _htLab, _tvaLab, _ttcLab;
        private TextBox _objet, _notesP, _notesPat, _signatory;
        private DateTimePicker _sigDate;
        private DateTimePicker _valid;
        private bool _locked;

        public QuoteEditorForm(Quote q)
        {
            _quote = q;
            _locked = (q.Status == "accepte" || q.Status == "refuse");
            Text = "Devis " + q.Number + " - " + Labels.QuoteStatus(q.Status);
            Size = new Size(860, 680);
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            ShowInTaskbar = false;

            Patient p = Store.GetPatient(q.PatientId);
            Label patLab = Ui.Caption(p != null ? p.FullName() + "  -  n\u00b0 " + p.NumeroDossier : "-", true, 12);
            patLab.Dock = DockStyle.Top;
            patLab.Padding = new Padding(16, 14, 16, 2);
            patLab.ForeColor = Theme.Primary;

            Panel top = new Panel();
            top.Dock = DockStyle.Top;
            top.Height = 70;
            top.Padding = new Padding(16, 6, 16, 0);
            top.BackColor = Theme.Bg;
            Label o1 = Ui.Caption("Objet du devis", false, 9); o1.ForeColor = Theme.Muted; o1.Dock = DockStyle.Top; o1.Padding = new Padding(0, 6, 0, 2);
            _objet = Ui.Input(); _objet.Dock = DockStyle.Top; _objet.Text = q.Objet;
            top.Controls.Add(_objet);
            top.Controls.Add(o1);

            Panel validPanel = new Panel();
            validPanel.Dock = DockStyle.Top;
            validPanel.Height = 56;
            validPanel.BackColor = Theme.Bg;
            validPanel.Padding = new Padding(16, 2, 16, 0);
            Label v1 = Ui.Caption("Valide jusqu'au", false, 9); v1.ForeColor = Theme.Muted;
            v1.Location = new Point(0, 12);
            validPanel.Controls.Add(v1);
            _valid = Ui.DatePick();
            _valid.Location = new Point(100, 8);
            DateTime vd;
            if (DateTime.TryParse(q.ValidUntil, out vd)) _valid.Value = vd;
            validPanel.Controls.Add(_valid);

            // lignes
            Panel linesHead = new Panel();
            linesHead.Dock = DockStyle.Top;
            linesHead.Height = 30;
            linesHead.BackColor = Theme.Panel;
            linesHead.Padding = new Padding(16, 6, 16, 0);
            Label lt = Ui.Caption("Lignes du devis", true, 10);
            lt.Dock = DockStyle.Left;
            linesHead.Controls.Add(lt);
            FlatButton addLine = FlatButton.SecondaryBtn("Ajouter une ligne");
            addLine.Dock = DockStyle.Right;
            addLine.Width = 130;
            addLine.Height = 24;
            addLine.Click += delegate { AddLine(new QuoteLine()); };
            linesHead.Controls.Add(addLine);

            _linesTable = new TableLayoutPanel();
            _linesTable.Dock = DockStyle.Top;
            _linesTable.Height = 280;
            _linesTable.AutoScroll = true;
            _linesTable.BackColor = Theme.Panel;
            _linesTable.ColumnCount = 6;
            _linesTable.Padding = new Padding(14, 4, 14, 4);
            _linesTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 44f));
            _linesTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 10f));
            _linesTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 9f));
            _linesTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 15f));
            _linesTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 10f));
            _linesTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12f));
            string[] heads = new string[] { "Libelle", "Dent (FDI)", "Qte", "Prix unitaire HT", "TVA %", "" };
            for (int i = 0; i < 6; i++)
            {
                Label l = new Label();
                l.Text = heads[i];
                l.ForeColor = Theme.Muted;
                l.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
                l.Dock = DockStyle.Fill;
                l.TextAlign = ContentAlignment.MiddleLeft;
                _linesTable.Controls.Add(l, i, 0);
            }
            _linesTable.RowCount = 1;

            Panel totals = new Panel();
            totals.Dock = DockStyle.Top;
            totals.Height = 84;
            totals.BackColor = Theme.Panel;
            totals.Padding = new Padding(14, 4, 14, 0);
            _htLab = new Label(); _tvaLab = new Label(); _ttcLab = new Label();
            _htLab.Font = new Font("Segoe UI", 10f); _tvaLab.Font = new Font("Segoe UI", 10f);
            _ttcLab.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
            _ttcLab.ForeColor = Theme.Primary;
            _htLab.Dock = DockStyle.Top; _htLab.Height = 24; _htLab.TextAlign = ContentAlignment.MiddleRight;
            _tvaLab.Dock = DockStyle.Top; _tvaLab.Height = 24; _tvaLab.TextAlign = ContentAlignment.MiddleRight;
            _ttcLab.Dock = DockStyle.Top; _ttcLab.Height = 30; _ttcLab.TextAlign = ContentAlignment.MiddleRight;
            totals.Controls.Add(_ttcLab);
            totals.Controls.Add(_tvaLab);
            totals.Controls.Add(_htLab);

            Panel notes = new Panel();
            notes.Dock = DockStyle.Top;
            notes.Height = 110;
            notes.BackColor = Theme.Bg;
            notes.Padding = new Padding(16, 6, 16, 0);
            TableLayoutPanel nt = new TableLayoutPanel();
            nt.Dock = DockStyle.Fill;
            nt.ColumnCount = 2;
            nt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            nt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            _notesP = new TextBox(); _notesP.Multiline = true; _notesP.Height = 58; _notesP.BorderStyle = BorderStyle.FixedSingle;
            _notesPat = new TextBox(); _notesPat.Multiline = true; _notesPat.Height = 58; _notesPat.BorderStyle = BorderStyle.FixedSingle;
            _notesP.Text = q.NotesPraticien; _notesPat.Text = q.NotesPatient;
            _notesP.Dock = DockStyle.Fill; _notesPat.Dock = DockStyle.Fill;
            Label n1 = Ui.Caption("Notes praticien", false, 8.5f); n1.ForeColor = Theme.Muted; n1.Dock = DockStyle.Top;
            Label n2 = Ui.Caption("Notes a destination du patient", false, 8.5f); n2.ForeColor = Theme.Muted; n2.Dock = DockStyle.Top;
            nt.Controls.Add(n1, 0, 0); nt.Controls.Add(n2, 1, 0);
            nt.Controls.Add(_notesP, 0, 1); nt.Controls.Add(_notesPat, 1, 1);

            // signataire (case signature imprimee sur le devis)
            TableLayoutPanel sig = new TableLayoutPanel();
            sig.Dock = DockStyle.Top;
            sig.ColumnCount = 2;
            sig.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            sig.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            sig.Padding = new Padding(16, 4, 16, 0);
            _signatory = Ui.Input(); _signatory.Text = q.Signatory;
            DateTime sigd;
            DateTimePicker sigDate = Ui.DatePick();
            if (DateTime.TryParse(q.SignatureAt, out sigd)) sigDate.Value = sigd; else sigDate.Value = DateTime.Now;
            Label sl1 = Ui.Caption("Signataire (patient ou responsable legal)", false, 8.5f); sl1.ForeColor = Theme.Muted; sl1.Dock = DockStyle.Top;
            Label sl2 = Ui.Caption("Date de signature", false, 8.5f); sl2.ForeColor = Theme.Muted; sl2.Dock = DockStyle.Top;
            sig.Controls.Add(sl1, 0, 0); sig.Controls.Add(sl2, 1, 0);
            sig.Controls.Add(_signatory, 0, 1); sig.Controls.Add(sigDate, 1, 1);
            sig.Height = 74;
            notes.Controls.Add(sig);
            _sigDate = sigDate;
            notes.Controls.Add(nt);

            // empilement : ordre d'ajout inverse de l'ordre visuel (dernier ajoute = en haut)
            Controls.Add(notes);
            Controls.Add(totals);
            Controls.Add(_linesTable);
            Controls.Add(linesHead);
            Controls.Add(validPanel);
            Controls.Add(top);
            Controls.Add(patLab);

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton close = FlatButton.SecondaryBtn("Fermer");
            close.Click += delegate { Close(); };
            row.Controls.Add(close);
            if (_locked)
            {
                Label lockInfo = Ui.Muted("Devis accepte ou refuse : verrouille. Dupliquez-le pour créer une nouvelle version.");
                lockInfo.ForeColor = Theme.Warn;
                lockInfo.Dock = DockStyle.Fill;
                lockInfo.TextAlign = ContentAlignment.MiddleLeft;
                lockInfo.Width = 380;
                lockInfo.Margin = new Padding(0);
                row.Controls.Add(lockInfo);
                FlatButton dupl = FlatButton.PrimaryBtn("Dupliquer");
                dupl.Click += delegate
                {
                    Quote copy = Store.DuplicateQuote(_quote);
                    Ui.Notify("Nouveau devis : " + copy.Number);
                    Close();
                };
                row.Controls.Add(dupl);
            }
            else
            {
                FlatButton statusBtn = FlatButton.SecondaryBtn("Statut");
                statusBtn.Click += delegate
                {
                    Save(true);
                    QuotesPage.ChangeStatus(this, _quote);
                    Text = "Devis " + _quote.Number + " - " + Labels.QuoteStatus(_quote.Status);
                };
                row.Controls.Add(statusBtn);
                FlatButton printBtn = FlatButton.SecondaryBtn("Imprimer / PDF");
                printBtn.Click += delegate
                {
                    if (Save(true)) QuotePrinter.Print(this, _quote);
                };
                row.Controls.Add(printBtn);
                FlatButton saveBtn = FlatButton.PrimaryBtn("Enregistrer");
                saveBtn.Click += delegate { if (Save(true)) Close(); };
                row.Controls.Add(saveBtn);
            }

            // chargement des lignes existantes
            foreach (QuoteLine l in Store.LinesFor(q.Id)) _lines.Add(l);
            if (_lines.Count == 0 && !_locked) AddLine(new QuoteLine());
            foreach (QuoteLine l in _lines.ToList()) AppendLineRow(l);
            Recalc();

            if (_locked)
            {
                foreach (Control c in new Control[] { _objet, _valid, _notesP, _notesPat }) c.Enabled = false;
                addLine.Visible = false;
            }
        }

        private void AddLine(QuoteLine l)
        {
            l.Libelle = l.Libelle ?? "";
            _lines.Add(l);
            AppendLineRow(l);
        }

        private void AppendLineRow(QuoteLine l)
        {
            int row = _linesTable.RowCount;
            _linesTable.RowCount = row + 1;
            _linesTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            TextBox lib = Ui.Input(); lib.Dock = DockStyle.Fill; lib.Text = l.Libelle;
            TextBox dent = Ui.Input(); dent.Dock = DockStyle.Fill; dent.Text = l.ToothFdi > 0 ? l.ToothFdi.ToString() : "";
            TextBox qte = Ui.Input(); qte.Dock = DockStyle.Fill; qte.Text = l.Qte <= 0 ? "1" : l.Qte.ToString();
            TextBox pu = Ui.Input(); pu.Dock = DockStyle.Fill; pu.Text = l.PrixUnitaireHt > 0 ? l.PrixUnitaireHt.ToString("0.00") : "";
            TextBox tva = Ui.Input(); tva.Dock = DockStyle.Fill;
            double defRate = Store.Data.Settings.TvaMode == "tva" ? Store.Data.Settings.TauxTva : 0;
            tva.Text = (l.TvaTaux >= 0 ? l.TvaTaux : defRate).ToString("0.#");

            lib.TextChanged += delegate { l.Libelle = lib.Text; Recalc(); };
            dent.TextChanged += delegate
            {
                int fdi;
                l.ToothFdi = (int.TryParse(dent.Text.Trim(), out fdi) && Fdi.Valid(fdi)) ? fdi : 0;
                if (dent.Text.Trim().Length > 0 && l.ToothFdi == 0) dent.ForeColor = Theme.Danger;
                else dent.ForeColor = Theme.Text;
            };
            EventHandler h = delegate { Recalc(); };
            qte.TextChanged += h; pu.TextChanged += h; tva.TextChanged += h;
            _linesTable.Controls.Add(lib, 0, row);
            _linesTable.Controls.Add(dent, 1, row);
            _linesTable.Controls.Add(qte, 2, row);
            _linesTable.Controls.Add(pu, 3, row);
            _linesTable.Controls.Add(tva, 4, row);
            if (!_locked)
            {
                FlatButton del = FlatButton.DangerBtn("X");
                del.Dock = DockStyle.Fill;
                del.Height = 24;
                del.Font = new Font("Segoe UI", 8f);
                del.Click += delegate
                {
                    foreach (Control c in new Control[] { lib, dent, qte, pu, tva, del }) _linesTable.Controls.Remove(c);
                    _lines.Remove(l);
                    Recalc();
                };
                _linesTable.Controls.Add(del, 5, row);
            }
            _lineInputs[l] = new Control[] { lib, dent, qte, pu, tva };
        }

        private Dictionary<QuoteLine, Control[]> _lineInputs = new Dictionary<QuoteLine, Control[]>();

        private void Gather()
        {
            foreach (KeyValuePair<QuoteLine, Control[]> kv in _lineInputs)
            {
                QuoteLine l = kv.Key;
                Control[] c = kv.Value;
                double q, pu, tv;
                double.TryParse(((TextBox)c[2]).Text.Replace(",", "."), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out q);
                double.TryParse(((TextBox)c[3]).Text.Replace(",", "."), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out pu);
                double.TryParse(((TextBox)c[4]).Text.Replace(",", "."), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out tv);
                l.Qte = q; l.PrixUnitaireHt = pu;
                l.TvaTaux = Store.Data.Settings.TvaMode == "tva" ? tv : 0;
            }
        }

        private void Recalc()
        {
            Gather();
            double tht, ttva, tttc;
            QuoteMath.Compute(_lines, Store.Data.Settings.TvaMode == "tva", Store.Data.Settings.TauxTva, out tht, out ttva, out tttc);
            _htLab.Text = "Total HT : " + tht.ToString("0.00") + " EUR";
            _tvaLab.Text = "TVA : " + ttva.ToString("0.00") + " EUR" + (Store.Data.Settings.TvaMode == "franchise" ? "  (franchise en base TVA)" : "");
            _ttcLab.Text = "Total TTC : " + tttc.ToString("0.00") + " EUR";
        }

        private bool Save(bool silent)
        {
            if (_locked) return true;
            Gather();
            foreach (QuoteLine l in _lines)
            {
                if (string.IsNullOrEmpty(l.Libelle)) { if (!silent) Ui.Error(this, "Chaque ligne doit avoir un libellé."); return false; }
            }
            _quote.Objet = _objet.Text.Trim();
            _quote.ValidUntil = _valid.Value.ToString("yyyy-MM-dd");
            _quote.NotesPraticien = _notesP.Text;
            _quote.NotesPatient = _notesPat.Text;
            _quote.Signatory = _signatory.Text.Trim();
            _quote.SignatureAt = string.IsNullOrEmpty(_quote.Signatory) ? "" : _sigDate.Value.ToString("yyyy-MM-dd");
            try
            {
                Store.SaveQuote(_quote, _lines.Where(l => !string.IsNullOrEmpty(l.Libelle)).ToList());
                Ui.Notify("Devis " + _quote.Number + " enregistré.");
                return true;
            }
            catch (Exception ex)
            {
                Ui.Error(this, ex.Message);
                return false;
            }
        }
    }

    // ------------------------------------------------------------------
    // Impression / PDF (Microsoft Print to PDF inclus).
    // ------------------------------------------------------------------
    public static class QuotePrinter
    {
        public static void Print(IWin32Window owner, Quote q)
        {
            Patient p = Store.GetPatient(q.PatientId);
            Settings s = Store.Data.Settings;
            List<QuoteLine> lines = Store.LinesFor(q.Id);

            PrintDocument pd = new PrintDocument();
            pd.DefaultPageSettings.Margins = new Margins(50, 45, 50, 45);
            pd.PrintPage += delegate(object sender, PrintPageEventArgs e)
            {
                Graphics g = e.Graphics;
                float W = e.PageBounds.Width;
                float left = 50, y = 45;
                using (Font titleF = new Font("Segoe UI", 17f, FontStyle.Bold))
                using (Font hF = new Font("Segoe UI", 10f, FontStyle.Bold))
                using (Font bF = new Font("Segoe UI", 9.5f))
                using (Font sF = new Font("Segoe UI", 8.5f))
                using (SolidBrush dark = new SolidBrush(Color.FromArgb(15, 23, 42)))
                using (SolidBrush mut = new SolidBrush(Color.FromArgb(100, 116, 139)))
                using (Pen line = new Pen(Color.FromArgb(203, 213, 225)))
                {
                    // en-tete cabinet
                    g.DrawString(s.RaisonSociale, titleF, dark, left, y);
                    y += 30;
                    g.DrawString((s.Adresse + "   -   " + s.Telephone + "   -   " + s.Email).Trim(), bF, mut, left, y);
                    y += 18;
                    if (!string.IsNullOrEmpty(s.Siret)) { g.DrawString("SIRET : " + s.Siret, sF, mut, left, y); y += 15; }
                    y += 12;

                    // bloc devis
                    string num = "DEVIS " + q.Number;
                    SizeF nsz = g.MeasureString(num, hF);
                    g.DrawString(num, hF, dark, W - 50 - nsz.Width, y);
                    y += 20;
                    DateTime d;
                    string dateStr = "";
                    if (DateTime.TryParse(q.IssuedAt, out d)) dateStr = "Émis le " + d.ToString("dd/MM/yyyy");
                    else if (DateTime.TryParse(q.CreatedAt, out d)) dateStr = "Date : " + d.ToString("dd/MM/yyyy");
                    g.DrawString(dateStr, bF, mut, W - 50 - g.MeasureString(dateStr, bF).Width, y);
                    y += 16;
                    if (DateTime.TryParse(q.ValidUntil, out d))
                    {
                        string vs = "Valide jusqu'au " + d.ToString("dd/MM/yyyy");
                        g.DrawString(vs, bF, mut, W - 50 - g.MeasureString(vs, bF).Width, y);
                        y += 16;
                    }
                    y += 10;

                    // patient
                    g.DrawLine(line, left, y, W - 50, y);
                    y += 10;
                    g.DrawString("Patient", sF, mut, left, y);
                    if (p != null)
                    {
                        g.DrawString(p.FullName() + "  (dossier n\u00b0 " + p.NumeroDossier + ")", hF, dark, left + 70, y - 3);
                        y += 20;
                        if (!string.IsNullOrEmpty(p.Adresse)) { g.DrawString(p.Adresse, bF, mut, left + 70, y); y += 15; }
                        if (!string.IsNullOrEmpty(p.DateNaissance))
                        {
                            DateTime dob;
                            if (DateTime.TryParse(p.DateNaissance, out dob)) { g.DrawString("Ne(e) le " + dob.ToString("dd/MM/yyyy"), bF, mut, left + 70, y); y += 15; }
                        }
                    }
                    y += 8;
                    if (!string.IsNullOrEmpty(q.Objet))
                    {
                        g.DrawString("Objet : " + q.Objet, hF, dark, left, y);
                        y += 22;
                    }
                    y += 6;

                    // tableau
                    float colLib = left, colDent = left + 300, colQte = left + 360, colPu = left + 410, colTva = left + 480, colTot = left + 530;
                    g.DrawString("LIBELLÉ", sF, mut, colLib, y);
                    g.DrawString("DENT", sF, mut, colDent, y);
                    g.DrawString("QTE", sF, mut, colQte, y);
                    g.DrawString("PU HT", sF, mut, colPu, y);
                    g.DrawString("TVA %", sF, mut, colTva, y);
                    g.DrawString("TOTAL HT", sF, mut, colTot, y);
                    y += 14;
                    g.DrawLine(line, left, y, W - 50, y);
                    y += 8;
                    foreach (QuoteLine l in lines)
                    {
                        g.DrawString(l.Libelle, bF, dark, colLib, y);
                        if (l.ToothFdi > 0) g.DrawString(l.ToothFdi.ToString(), bF, dark, colDent, y);
                        g.DrawString(l.Qte.ToString("0.#"), bF, dark, colQte, y);
                        g.DrawString(l.PrixUnitaireHt.ToString("0.00") + " EUR", bF, dark, colPu, y);
                        g.DrawString(l.TvaTaux.ToString("0.#"), bF, dark, colTva, y);
                        string tot = l.TotalHt.ToString("0.00") + " EUR";
                        g.DrawString(tot, bF, dark, W - 50 - g.MeasureString(tot, bF).Width, y);
                        y += 19;
                        if (y > e.PageBounds.Height - 260)
                        {
                            e.HasMorePages = true;
                            return;
                        }
                    }
                    g.DrawLine(line, left, y, W - 50, y);
                    y += 10;
                    // totaux alignes a droite
                    string t1 = "Total HT : " + q.TotalHt.ToString("0.00") + " EUR";
                    string t2 = "TVA : " + q.TotalTva.ToString("0.00") + " EUR";
                    string t3 = "TOTAL TTC : " + q.TotalTtc.ToString("0.00") + " EUR";
                    g.DrawString(t1, bF, dark, W - 50 - g.MeasureString(t1, bF).Width, y);
                    y += 17;
                    g.DrawString(t2, bF, dark, W - 50 - g.MeasureString(t2, bF).Width, y);
                    y += 20;
                    g.DrawString(t3, hF, dark, W - 50 - g.MeasureString(t3, hF).Width, y);
                    y += 30;

                    if (!string.IsNullOrEmpty(q.NotesPatient))
                    {
                        g.DrawString("Notes : " + q.NotesPatient, bF, mut, left, y);
                        y += 30;
                    }
                    if (s.TvaMode != "tva")
                    {
                        // Mention d'exoneration reglable (actes medicaux
                        // 261-4-1° ou franchise 293 B), cf. parametres.
                        string mentionTva = s.MentionTvaExoneree;
                        if (string.IsNullOrEmpty(mentionTva))
                            mentionTva = s.TvaMode == "franchise"
                                ? "TVA non applicable, article 293 B du Code général des impôts."
                                : "TVA non applicable, article 261-4-1° du CGI (actes médicaux exonérés de TVA).";
                        g.DrawString(mentionTva, sF, mut, left, y);
                        y += 14;
                    }
                    if (!string.IsNullOrEmpty(s.MentionsDevis))
                    {
                        g.DrawString(s.MentionsDevis, sF, mut, left, y);
                        y += 14 * (1 + s.MentionsDevis.Length / 90);
                    }

                    // bloc signature
                    y = Math.Max(y + 16, e.PageBounds.Height - 170);
                    g.DrawString("Bon pour accord - " + (string.IsNullOrEmpty(q.Signatory) ? "signature du patient (ou du responsable legal)" : q.Signatory), sF, mut, left, y);
                    g.DrawLine(line, W - 300, y + 42, W - 50, y + 42);
                    g.DrawString("Signature et date" + (string.IsNullOrEmpty(q.SignatureAt) ? "" : " : " + q.SignatureAt), sF, mut, W - 300, y + 46);
                    if (!string.IsNullOrEmpty(q.SignatureHash))
                        g.DrawString("Empreinte d'intégrité : " + q.SignatureHash.Substring(0, Math.Min(16, q.SignatureHash.Length)), sF, mut, W - 300, y + 60);
                    g.DrawLine(line, left, e.PageBounds.Height - 60, W - 50, e.PageBounds.Height - 60);
                    g.DrawString("Devis etabli avec ToothVibe - logiciel libre de cabinet dentaire (AGPL-3.0)", sF, mut, left, e.PageBounds.Height - 52);
                }
            };

            PrintPreviewDialog preview = new PrintPreviewDialog();
            preview.Width = 900;
            preview.Height = 750;
            preview.Document = pd;
            try
            {
                preview.ShowDialog(owner);
            }
            catch (Exception ex)
            {
                Ui.Error(owner, "Impression impossible : " + ex.Message);
            }
        }
    }
}
