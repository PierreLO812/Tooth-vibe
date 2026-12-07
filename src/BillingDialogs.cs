// Dialogues de facturation (v1.1.0) : facture (brouillon puis emission
// immuable), encaissement, avoir, motif d'annulation, acte du catalogue,
// ecriture de journal, rapprochement de remise.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace ToothVibe
{
    // ------------------------------------------------------------------
    // Facture : brouillon modifiable, emise verrouillee.
    // ------------------------------------------------------------------
    public class InvoiceDialog : TvForm
    {
        private Invoice _invoice;
        private List<InvoiceLine> _lines = new List<InvoiceLine>();
        private TableLayoutPanel _linesTable;
        private ComboBox _patient, _catalog;
        private DateTimePicker _date;
        private TextBox _notes;
        private Label _htLab, _tvaLab, _ttcLab, _dueLab;
        private List<Patient> _patients = new List<Patient>();
        private bool _locked { get { return _invoice.Number.Length > 0; } }

        public InvoiceDialog(Invoice inv)
        {
            _invoice = inv;
            Text = "Facture" + (inv.Number.Length > 0 ? " " + inv.Number : " - brouillon");
            Size = new Size(880, 700);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            MinimumSize = new Size(760, 600);

            _patients = Store.Patients();

            Panel top = new Panel();
            top.Dock = DockStyle.Top;
            top.Height = 74;
            top.BackColor = Theme.Panel;
            top.Padding = new Padding(16, 8, 16, 0);
            TableLayoutPanel tt = new TableLayoutPanel();
            tt.Dock = DockStyle.Fill;
            tt.ColumnCount = 3;
            tt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46f));
            tt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
            tt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34f));
            _patient = Ui.Combo();
            _patient.Dock = DockStyle.Fill;
            foreach (Patient p in _patients) _patient.Items.Add(p.FullName() + "  (n° " + p.NumeroDossier + ")");
            int idx = _patients.FindIndex(p => p.Id == inv.PatientId);
            _patient.SelectedIndex = idx >= 0 ? idx : (_patients.Count > 0 ? 0 : -1);
            _patient.Enabled = !_locked;
            _date = Ui.DatePick();
            _date.Dock = DockStyle.Fill;
            DateTime d;
            if (DateTime.TryParse(inv.Date, out d)) _date.Value = d;
            _catalog = Ui.Combo();
            _catalog.Dock = DockStyle.Fill;
            _catalog.Items.Add("- insérer un acte du catalogue -");
            foreach (CatalogActe c in Store.Catalog())
                _catalog.Items.Add(c.Libelle + (c.PrixHt > 0 ? " (" + c.PrixHt.ToString("0.00") + " EUR)" : ""));
            _catalog.SelectedIndex = 0;
            _catalog.SelectedIndexChanged += delegate
            {
                if (_catalog.SelectedIndex <= 0 || _locked) { if (_catalog.SelectedIndex > 0) _catalog.SelectedIndex = 0; return; }
                List<CatalogActe> cats = Store.Catalog();
                if (_catalog.SelectedIndex - 1 >= cats.Count) { _catalog.SelectedIndex = 0; return; }
                CatalogActe c = cats[_catalog.SelectedIndex - 1];
                InvoiceLine l = new InvoiceLine();
                l.Libelle = c.Libelle;
                l.Qte = 1;
                l.PrixUnitaireHt = c.PrixHt;
                l.ActeId = c.Id;
                l.TvaTaux = -1;
                AddLine(l);
                _catalog.SelectedIndex = 0;
            };
            Label l1 = Ui.Caption("Patient", false, 8.5f); l1.ForeColor = Theme.Muted; l1.Dock = DockStyle.Bottom;
            Label l2 = Ui.Caption("Date de facture", false, 8.5f); l2.ForeColor = Theme.Muted; l2.Dock = DockStyle.Bottom;
            Label l3 = Ui.Caption("Acte du catalogue", false, 8.5f); l3.ForeColor = Theme.Muted; l3.Dock = DockStyle.Bottom;
            tt.Controls.Add(l1, 0, 0); tt.Controls.Add(l2, 1, 0); tt.Controls.Add(l3, 2, 0);
            tt.Controls.Add(_patient, 0, 1); tt.Controls.Add(_date, 1, 1); tt.Controls.Add(_catalog, 2, 1);
            top.Controls.Add(tt);

            _linesTable = new TableLayoutPanel();
            _linesTable.Dock = DockStyle.Top;
            _linesTable.Height = 300;
            _linesTable.BackColor = Theme.Panel;
            _linesTable.AutoScroll = true;
            _linesTable.ColumnCount = 6;
            _linesTable.Padding = new Padding(16, 4, 16, 8);
            _linesTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46f));
            _linesTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12f));
            _linesTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 10f));
            _linesTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16f));
            _linesTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16f));
            _linesTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 40f));
            _linesTable.RowCount = 1;

            Panel totals = new Panel();
            totals.Dock = DockStyle.Top;
            totals.Height = 100;
            totals.BackColor = Theme.Panel;
            totals.Padding = new Padding(14, 4, 14, 0);
            _dueLab = new Label();
            _dueLab.Font = new Font("Segoe UI", 9.5f);
            _dueLab.Dock = DockStyle.Top; _dueLab.Height = 22; _dueLab.TextAlign = ContentAlignment.MiddleRight;
            _htLab = new Label(); _htLab.Font = new Font("Segoe UI", 10f);
            _tvaLab = new Label(); _tvaLab.Font = new Font("Segoe UI", 10f);
            _ttcLab = new Label(); _ttcLab.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
            _ttcLab.ForeColor = Theme.Primary;
            _htLab.Dock = DockStyle.Top; _htLab.Height = 24; _htLab.TextAlign = ContentAlignment.MiddleRight;
            _tvaLab.Dock = DockStyle.Top; _tvaLab.Height = 24; _tvaLab.TextAlign = ContentAlignment.MiddleRight;
            _ttcLab.Dock = DockStyle.Top; _ttcLab.Height = 30; _ttcLab.TextAlign = ContentAlignment.MiddleRight;
            totals.Controls.Add(_dueLab);
            totals.Controls.Add(_ttcLab);
            totals.Controls.Add(_tvaLab);
            totals.Controls.Add(_htLab);

            Panel notes = new Panel();
            notes.Dock = DockStyle.Top;
            notes.Height = 70;
            notes.BackColor = Theme.Bg;
            notes.Padding = new Padding(16, 6, 16, 0);
            _notes = new TextBox();
            _notes.Multiline = true;
            _notes.Height = 40;
            _notes.BorderStyle = BorderStyle.FixedSingle;
            _notes.Text = inv.Notes;
            _notes.Dock = DockStyle.Fill;
            Label nl = Ui.Caption("Notes (facultatif)", false, 8.5f); nl.ForeColor = Theme.Muted; nl.Dock = DockStyle.Top;
            notes.Controls.Add(_notes);
            notes.Controls.Add(nl);

            Controls.Add(notes);
            Controls.Add(totals);
            Controls.Add(_linesTable);
            Controls.Add(top);

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton closeBtn = FlatButton.SecondaryBtn("Fermer");
            closeBtn.Click += delegate { Close(); };
            row.Controls.Add(closeBtn);
            if (_locked)
            {
                Label lockInfo = Ui.Muted("Facture émise : immuable. Toute correction se fait par un avoir.");
                lockInfo.ForeColor = Theme.Warn;
                lockInfo.Width = 360;
                lockInfo.Margin = new Padding(0);
                lockInfo.Dock = DockStyle.Fill;
                lockInfo.TextAlign = ContentAlignment.MiddleLeft;
                row.Controls.Add(lockInfo);
                FlatButton printBtn = FlatButton.PrimaryBtn("Imprimer / PDF");
                printBtn.Click += delegate { InvoicePrinter.Print(this, _invoice); };
                row.Controls.Add(printBtn);
            }
            else
            {
                FlatButton issueBtn = FlatButton.PrimaryBtn("Émettre la facture");
                issueBtn.Click += delegate
                {
                    if (!Persist()) return;
                    try
                    {
                        Store.IssueInvoice(_invoice);
                        Ui.Notify("Facture émise : " + _invoice.Number);
                        LockAfterIssue();
                    }
                    catch (Exception ex) { Ui.Error(this, ex.Message); }
                };
                row.Controls.Add(issueBtn);
                FlatButton saveBtn = FlatButton.SecondaryBtn("Enregistrer le brouillon");
                saveBtn.Click += delegate
                {
                    if (Persist()) { Ui.Notify("Brouillon enregistré."); Close(); }
                };
                row.Controls.Add(saveBtn);
                FlatButton addLineBtn = FlatButton.SecondaryBtn("Ajouter une ligne");
                addLineBtn.Click += delegate { AddLine(new InvoiceLine()); };
                row.Controls.Add(addLineBtn);
            }

            foreach (InvoiceLine l in Store.Data.InvoiceLines.Where(x => x.InvoiceId == _invoice.Id).OrderBy(x => x.Position).ToList())
                _lines.Add(l);
            if (_lines.Count == 0 && !_locked) AddLine(new InvoiceLine());
            foreach (InvoiceLine l in _lines.ToList()) AppendLineRow(l);
            Recalc();
        }

        private void LockAfterIssue()
        {
            Text = "Facture " + _invoice.Number;
            foreach (Control c in _linesTable.Controls) c.Enabled = false;
            _notes.Enabled = false;
            _date.Enabled = false;
            Recalc();
        }

        private void AddLine(InvoiceLine l)
        {
            l.Libelle = l.Libelle ?? "";
            _lines.Add(l);
            AppendLineRow(l);
        }

        private void AppendLineRow(InvoiceLine l)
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

            lib.TextChanged += delegate { l.Libelle = lib.Text; };
            dent.TextChanged += delegate
            {
                int fdi;
                l.ToothFdi = (int.TryParse(dent.Text.Trim(), out fdi) && Fdi.Valid(fdi)) ? fdi : 0;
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
            else
            {
                foreach (Control c in new Control[] { lib, dent, qte, pu, tva }) c.Enabled = false;
            }
        }

        private void Recalc()
        {
            double tht, ttva, tttc;
            bool withTva = Store.Data.Settings.TvaMode == "tva";
            InvoiceMath.Compute(_lines, withTva, Store.Data.Settings.TauxTva, out tht, out ttva, out tttc);
            _htLab.Text = "Total HT : " + tht.ToString("0.00") + " EUR";
            _tvaLab.Text = withTva ? "TVA : " + ttva.ToString("0.00") + " EUR" : "TVA non applicable (franchise)";
            _ttcLab.Text = "TOTAL TTC : " + tttc.ToString("0.00") + " EUR";
            if (_locked)
            {
                double due = QuoteMath.Round2(_invoice.TotalTtc - Store.PaidTotal(_invoice.Id) - Store.CreditTotal(_invoice.Id));
                _dueLab.Text = "Reste dû : " + due.ToString("0.00") + " EUR" + (due <= 0.004 ? "  -  ACQUITTÉE" : "");
                _dueLab.ForeColor = due <= 0.004 ? Theme.Ok : Theme.Text;
            }
            else _dueLab.Text = "";
        }

        private bool Persist()
        {
            try
            {
                if (_patient.SelectedIndex < 0) { Ui.Error(this, "Sélectionnez un patient."); return false; }
                _invoice.PatientId = _patients[_patient.SelectedIndex].Id;
                _invoice.Date = _date.Value.ToString("yyyy-MM-dd");
                _invoice.Notes = _notes.Text;
                Store.SaveInvoiceDraft(_invoice, _lines);
                Recalc();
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
    // Encaissement.
    // ------------------------------------------------------------------
    public class PaymentDialog : TvForm
    {
        private Patient _patient;
        private ComboBox _mode, _invoice;
        private TextBox _montant, _banque, _numero, _notes;
        private DateTimePicker _date, _echeance;
        private CheckBox _acompte;
        private List<Invoice> _openInvoices = new List<Invoice>();

        public PaymentDialog(Patient p, Invoice presetInvoice)
        {
            _patient = p;
            Text = "Règlement - " + p.FullName();
            Size = new Size(580, 540);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;

            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.Padding = new Padding(20, 12, 20, 0);
            Controls.Add(body);

            _montant = Ui.Input();
            if (presetInvoice != null) _montant.Text = Store.InvoiceDue(presetInvoice).ToString("0.00");
            _mode = Ui.Combo();
            foreach (string m in new string[] { "especes", "cheque", "carte", "virement", "prelevement", "autre" })
                _mode.Items.Add(BillingPage.PayModeLabel(m));
            _mode.SelectedIndex = 0;
            _date = Ui.DatePick();
            _echeance = Ui.DatePick();
            _banque = Ui.Input();
            _numero = Ui.Input();
            _notes = Ui.Input();
            _acompte = new CheckBox();
            _acompte.Text = "Acompte / avance (non affecté à une facture)";
            _acompte.Font = new Font("Segoe UI", 9f);
            _acompte.Height = 26;

            double balance = Store.PatientBalance(p.Id);
            Label bal = Ui.Muted("Solde du patient : " + (balance >= 0 ? "+" : "") + balance.ToString("0.00") + " EUR" +
                (balance > 0 ? "  (débiteur)" : balance < 0 ? "  (créditeur)" : "  (à jour)"));
            bal.Dock = DockStyle.Top;
            bal.Padding = new Padding(0, 0, 0, 10);
            body.Controls.Add(bal);

            _openInvoices = Store.InvoicesForPatient(p.Id).FindAll(i => i.Number.Length > 0 && Store.InvoiceDue(i) > 0.004);
            _invoice = Ui.Combo();
            _invoice.Items.Add("- non affecté -");
            foreach (Invoice i in _openInvoices)
                _invoice.Items.Add(i.Number + "  (reste " + Store.InvoiceDue(i).ToString("0.00") + " EUR)");
            if (presetInvoice != null)
            {
                int ix = _openInvoices.FindIndex(i => i.Id == presetInvoice.Id);
                _invoice.SelectedIndex = ix >= 0 ? ix + 1 : 0;
            }
            else _invoice.SelectedIndex = 0;

            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Top;
            t.ColumnCount = 2;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            t.RowCount = 1;
            t.Controls.Add(Ui.Field("Montant (EUR)", _montant), 0, 0);
            t.Controls.Add(Ui.Field("Mode de règlement", _mode), 1, 0);
            t.Controls.Add(Ui.Field("Date du règlement", _date), 0, 1);
            t.Controls.Add(Ui.Field("Facture (affectation)", _invoice), 1, 1);
            t.Controls.Add(Ui.Field("Banque (chèque)", _banque), 0, 2);
            t.Controls.Add(Ui.Field("N° de chèque", _numero), 1, 2);
            t.Controls.Add(Ui.Field("Échéance (chèque différé)", _echeance), 0, 3);
            t.Controls.Add(Ui.Field("Notes", _notes), 1, 3);
            t.Height = 250;
            body.Controls.Add(t);
            Panel a = new Panel();
            a.Dock = DockStyle.Top;
            a.Height = 34;
            a.Controls.Add(_acompte);
            body.Controls.Add(a);
            _mode.SelectedIndexChanged += delegate { ChequeFields(); };
            ChequeFields();

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Enregistrer le règlement");
            ok.Click += delegate
            {
                double montant;
                if (!double.TryParse((_montant.Text ?? "").Trim().Replace(",", "."), System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out montant) || montant <= 0)
                {
                    Ui.Error(this, "Saisissez un montant valide (par ex. 120.00).");
                    return;
                }
                try
                {
                    Payment pay = new Payment();
                    pay.PatientId = _patient.Id;
                    pay.Date = _date.Value.ToString("yyyy-MM-dd");
                    pay.Montant = QuoteMath.Round2(montant);
                    string[] modes = new string[] { "especes", "cheque", "carte", "virement", "prelevement", "autre" };
                    pay.Mode = modes[_mode.SelectedIndex];
                    pay.Acompte = _acompte.Checked;
                    pay.ChequeBanque = _banque.Text.Trim();
                    pay.ChequeNumero = _numero.Text.Trim();
                    pay.ChequeEcheance = pay.Mode == "cheque" ? _echeance.Value.ToString("yyyy-MM-dd") : "";
                    pay.Notes = _notes.Text.Trim();
                    if (_invoice.SelectedIndex > 0) pay.InvoiceId = _openInvoices[_invoice.SelectedIndex - 1].Id;
                    Store.SavePayment(pay);
                    Ui.Notify("Règlement de " + pay.Montant.ToString("0.00") + " EUR enregistré.");
                    DialogResult = DialogResult.OK;
                    Close();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            row.Controls.Add(cancel);
            row.Controls.Add(ok);
        }

        private void ChequeFields()
        {
            bool isCheque = _mode.SelectedIndex == 1;
            foreach (Control c in new Control[] { _banque, _numero, _echeance }) c.Enabled = isCheque;
        }
    }

    // ------------------------------------------------------------------
    // Avoir sur facture emise.
    // ------------------------------------------------------------------
    public class CreditNoteDialog : TvForm
    {
        public CreditNoteDialog(Invoice inv)
        {
            Text = "Avoir - facture " + inv.Number;
            Size = new Size(540, 330);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            FormBorderStyle = FormBorderStyle.FixedDialog;

            double maxAv = QuoteMath.Round2(inv.TotalTtc);
            Label info = Ui.Muted("Facture " + inv.Number + " - " + inv.PatientName + " - total " + inv.TotalTtc.ToString("0.00") + " EUR.\n" +
                "L'avoir est la seule façon de corriger une facture émise : la facture reste immuable.");
            info.Dock = DockStyle.Top;
            info.Height = 60;
            info.Padding = new Padding(16, 10, 16, 0);
            Controls.Add(info);

            TextBox montant = Ui.Input();
            montant.Text = maxAv.ToString("0.00");
            TextBox motif = Ui.Input();
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Top;
            t.Height = 130;
            t.Padding = new Padding(16, 4, 16, 0);
            t.ColumnCount = 2;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            t.RowCount = 1;
            t.Controls.Add(Ui.Field("Montant TTC de l'avoir (max " + maxAv.ToString("0.00") + " EUR)", montant), 0, 0);
            t.Controls.Add(Ui.Field("Motif (obligatoire)", motif), 1, 0);
            Controls.Add(t);

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { Close(); };
            FlatButton ok = FlatButton.DangerBtn("Émettre l'avoir");
            ok.Click += delegate
            {
                double m;
                if (!double.TryParse((montant.Text ?? "").Trim().Replace(",", "."),
                    System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out m) || m <= 0)
                {
                    Ui.Error(this, "Montant invalide.");
                    return;
                }
                try
                {
                    CreditNote note = Store.IssueCreditNote(inv, m, motif.Text);
                    Ui.Notify("Avoir " + note.Number + " émis.");
                    Close();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            row.Controls.Add(cancel);
            row.Controls.Add(ok);
        }
    }

    // ------------------------------------------------------------------
    // Motif d'annulation d'un reglement.
    // ------------------------------------------------------------------
    public class VoidReasonDialog : TvForm
    {
        public string Reason = "";
        public VoidReasonDialog()
        {
            Text = "Motif d'annulation";
            Size = new Size(460, 230);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            FormBorderStyle = FormBorderStyle.FixedDialog;

            TextBox reason = Ui.Input();
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Top;
            t.Height = 110;
            t.Padding = new Padding(16, 10, 16, 0);
            t.RowCount = 1;
            t.Controls.Add(Ui.Field("Motif (obligatoire, conservé dans l'audit)", reason));
            Controls.Add(t);

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { Close(); };
            FlatButton ok = FlatButton.DangerBtn("Confirmer l'annulation");
            ok.Click += delegate
            {
                if (reason.Text.Trim().Length == 0) { Ui.Error(this, "Le motif est obligatoire."); return; }
                Reason = reason.Text.Trim();
                DialogResult = DialogResult.OK;
                Close();
            };
            row.Controls.Add(cancel);
            row.Controls.Add(ok);
        }
    }

    // ------------------------------------------------------------------
    // Acte du catalogue.
    // ------------------------------------------------------------------
    public class CatalogActeDialog : TvForm
    {
        public CatalogActeDialog(CatalogActe c)
        {
            bool isNew = c == null;
            CatalogActe acte = isNew ? new CatalogActe() : c;
            Text = isNew ? "Nouvel acte du catalogue" : "Modifier l'acte";
            Size = new Size(560, 420);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            FormBorderStyle = FormBorderStyle.FixedDialog;

            TextBox code = Ui.Input(); code.Text = acte.Code;
            TextBox lib = Ui.Input(); lib.Text = acte.Libelle;
            TextBox prix = Ui.Input(); prix.Text = acte.PrixHt > 0 ? acte.PrixHt.ToString("0.00") : "";
            TextBox cat = Ui.Input(); cat.Text = acte.Categorie;
            TextBox duree = Ui.Input(); duree.Text = acte.DureeMin.ToString();
            CheckBox dents = new CheckBox();
            dents.Text = "Acte lié à une ou plusieurs dents";
            dents.Font = new Font("Segoe UI", 9f);
            dents.Height = 26;
            dents.Checked = acte.Dents;

            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Top;
            t.Height = 220;
            t.Padding = new Padding(16, 10, 16, 0);
            t.ColumnCount = 2;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            t.RowCount = 1;
            t.Controls.Add(Ui.Field("Code interne (facultatif)", code), 0, 0);
            t.Controls.Add(Ui.Field("Libellé *", lib), 1, 0);
            t.Controls.Add(Ui.Field("Prix HT (EUR)", prix), 0, 1);
            t.Controls.Add(Ui.Field("Catégorie (facultatif)", cat), 1, 1);
            t.Controls.Add(Ui.Field("Durée par défaut (minutes, agenda)", duree), 0, 2);
            Controls.Add(t);
            Panel d = new Panel();
            d.Dock = DockStyle.Top;
            d.Height = 34;
            d.Padding = new Padding(16, 2, 16, 0);
            d.Controls.Add(dents);
            Controls.Add(d);

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Enregistrer");
            ok.Click += delegate
            {
                if (lib.Text.Trim().Length == 0) { Ui.Error(this, "Le libellé est obligatoire."); return; }
                try
                {
                    acte.Code = code.Text.Trim();
                    acte.Libelle = lib.Text.Trim();
                    acte.Categorie = cat.Text.Trim();
                    acte.Dents = dents.Checked;
                    double ph;
                    if (!double.TryParse((prix.Text ?? "").Trim().Replace(",", "."), System.Globalization.NumberStyles.Any,
                        System.Globalization.CultureInfo.InvariantCulture, out ph)) ph = 0;
                    acte.PrixHt = QuoteMath.Round2(ph);
                    int dm;
                    if (!int.TryParse(duree.Text.Trim(), out dm) || dm < 0) dm = 30;
                    acte.DureeMin = dm;
                    Store.SaveCatalogActe(acte, isNew);
                    Ui.Notify("Acte enregistré.");
                    Close();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            row.Controls.Add(cancel);
            row.Controls.Add(ok);
        }
    }

    // ------------------------------------------------------------------
    // Ecriture du journal recettes/depenses.
    // ------------------------------------------------------------------
    public class LedgerEntryDialog : TvForm
    {
        public LedgerEntryDialog()
        {
            Text = "Nouvelle écriture (recette / dépense)";
            Size = new Size(540, 360);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            FormBorderStyle = FormBorderStyle.FixedDialog;

            ComboBox kind = Ui.Combo();
            kind.Items.Add("Dépense");
            kind.Items.Add("Recette");
            kind.SelectedIndex = 0;
            TextBox cat = Ui.Input();
            TextBox lib = Ui.Input();
            TextBox montant = Ui.Input();
            DateTimePicker date = Ui.DatePick();

            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Top;
            t.Height = 240;
            t.Padding = new Padding(16, 10, 16, 0);
            t.ColumnCount = 2;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            t.RowCount = 1;
            t.Controls.Add(Ui.Field("Type", kind), 0, 0);
            t.Controls.Add(Ui.Field("Date", date), 1, 0);
            t.Controls.Add(Ui.Field("Catégorie (ex. loyer, fournitures)", cat), 0, 1);
            t.Controls.Add(Ui.Field("Libellé", lib), 1, 1);
            t.Controls.Add(Ui.Field("Montant (EUR)", montant), 0, 2);
            Controls.Add(t);

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Enregistrer");
            ok.Click += delegate
            {
                double m;
                if (!double.TryParse((montant.Text ?? "").Trim().Replace(",", "."), System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out m) || m <= 0)
                { Ui.Error(this, "Montant invalide."); return; }
                try
                {
                    LedgerEntry e = new LedgerEntry();
                    e.Kind = kind.SelectedIndex == 1 ? "recette" : "depense";
                    e.Date = date.Value.ToString("yyyy-MM-dd");
                    e.Categorie = cat.Text.Trim();
                    e.Libelle = lib.Text.Trim();
                    e.Montant = QuoteMath.Round2(m);
                    Store.SaveLedgerEntry(e);
                    Ui.Notify("Écriture enregistrée.");
                    Close();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            row.Controls.Add(cancel);
            row.Controls.Add(ok);
        }
    }

    // ------------------------------------------------------------------
    // Rapprochement d'une remise en banque.
    // ------------------------------------------------------------------
    public class ReconcileDialog : TvForm
    {
        public ReconcileDialog(BankDeposit dep)
        {
            Text = "Rapprochement - remise " + dep.Number;
            Size = new Size(500, 320);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            FormBorderStyle = FormBorderStyle.FixedDialog;

            Label info = Ui.Muted("Remise " + dep.Number + " : " + dep.Total.ToString("0.00") + " EUR sur " +
                dep.PaymentIds.Count + " règlement(s). Indiquez le montant réellement crédité sur le relevé bancaire.");
            info.Dock = DockStyle.Top;
            info.Height = 52;
            info.Padding = new Padding(16, 10, 16, 0);
            Controls.Add(info);

            TextBox montant = Ui.Input();
            montant.Text = dep.Total.ToString("0.00");
            DateTimePicker date = Ui.DatePick();
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Top;
            t.Height = 120;
            t.Padding = new Padding(16, 4, 16, 0);
            t.ColumnCount = 2;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            t.RowCount = 1;
            t.Controls.Add(Ui.Field("Montant crédité (EUR)", montant), 0, 0);
            t.Controls.Add(Ui.Field("Date du relevé", date), 1, 0);
            Controls.Add(t);

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Rapprocher");
            ok.Click += delegate
            {
                double m;
                if (!double.TryParse((montant.Text ?? "").Trim().Replace(",", "."), System.Globalization.NumberStyles.Any,
                    System.Globalization.CultureInfo.InvariantCulture, out m) || m < 0)
                { Ui.Error(this, "Montant invalide."); return; }
                try
                {
                    Store.ReconcileDeposit(dep, m, date.Value.ToString("yyyy-MM-dd"));
                    if (QuoteMath.Round2(m) != dep.Total)
                        Ui.Notify("Écart enregistré : remise " + dep.Total.ToString("0.00") + " / relevé " + m.ToString("0.00") + " EUR - à vérifier.");
                    else Ui.Notify("Remise rapprochée sans écart.");
                    Close();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            row.Controls.Add(cancel);
            row.Controls.Add(ok);
        }
    }
}
