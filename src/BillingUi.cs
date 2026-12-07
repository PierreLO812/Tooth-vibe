// Page Facturation (v1.1.0) : factures, reglements, catalogue d'actes,
// debiteurs, remises en banque, journal, cloture mensuelle. Les dialogues
// vivent dans BillingDialogs.cs, les imprimables dans BillingPrint.cs.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace ToothVibe
{
    public class BillingPage : Panel
    {
        private TabControl _tabs;
        private DataGridView _invGrid, _payGrid, _catGrid, _debGrid, _depGrid, _ledGrid;
        private DataGridView _toDepositGrid;
        private ComboBox _depMode;
        private Label _toDepositTotal;
        private TextBox _filter;
        private ComboBox _closeMonth;
        private ListBox _closedList;

        public BillingPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;
            Padding = new Padding(16);

            Panel head = new Panel();
            head.Dock = DockStyle.Top;
            head.Height = 52;
            Controls.Add(head);
            Label title = Ui.Caption("Facturation", true, 16);
            title.Location = new Point(0, 4);
            head.Controls.Add(title);

            Label fl = Ui.Caption("Rechercher un patient", false, 8.5f);
            fl.ForeColor = Theme.Muted;
            fl.Dock = DockStyle.Right;
            fl.Width = 140;
            fl.TextAlign = ContentAlignment.MiddleRight;
            head.Controls.Add(fl);
            _filter = Ui.Input();
            _filter.Dock = DockStyle.Right;
            _filter.Width = 180;
            _filter.TextChanged += delegate { RefreshAll(); };
            head.Controls.Add(_filter);

            FlatButton newPay = FlatButton.SecondaryBtn("Nouveau règlement");
            FlatButton newInv = FlatButton.PrimaryBtn("Nouvelle facture");
            newPay.Anchor = newInv.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            head.Resize += delegate
            {
                newInv.Location = new Point(head.Width - 150, 8);
                newPay.Location = new Point(head.Width - 300, 8);
            };
            newInv.Click += delegate
            {
                Patient p = QuotesPage.PickPatient(FindForm());
                if (p == null) return;
                Invoice inv = new Invoice();
                inv.PatientId = p.Id;
                inv.PatientName = p.FullName();
                using (InvoiceDialog d = new InvoiceDialog(inv)) d.ShowDialog(FindForm());
                RefreshAll();
            };
            newPay.Click += delegate
            {
                Patient p = QuotesPage.PickPatient(FindForm());
                if (p == null) return;
                using (PaymentDialog d = new PaymentDialog(p, null)) d.ShowDialog(FindForm());
                RefreshAll();
            };
            head.Controls.Add(newPay);
            head.Controls.Add(newInv);

            _tabs = new TabControl();
            _tabs.Dock = DockStyle.Fill;
            _tabs.Font = new Font("Segoe UI", 9.5f);
            Controls.Add(_tabs);
            _tabs.BringToFront();

            _tabs.TabPages.Add(BuildInvoicesTab());
            _tabs.TabPages.Add(BuildPaymentsTab());
            _tabs.TabPages.Add(BuildCatalogTab());
            _tabs.TabPages.Add(BuildDebtorsTab());
            _tabs.TabPages.Add(BuildDepositsTab());
            _tabs.TabPages.Add(BuildLedgerTab());
            _tabs.TabPages.Add(BuildCloseTab());

            RefreshAll();
        }

        public static void StyleGrid(DataGridView g)
        {
            g.Dock = DockStyle.Fill;
            g.BackgroundColor = Theme.Panel;
            g.BorderStyle = BorderStyle.None;
            g.RowHeadersVisible = false;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.MultiSelect = false;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            g.DefaultCellStyle.SelectionBackColor = Theme.PrimaryLight;
            g.DefaultCellStyle.SelectionForeColor = Theme.Text;
            g.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            g.GridColor = Theme.Border;
            g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            g.ColumnHeadersDefaultCellStyle.BackColor = Theme.Panel;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Panel;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersHeight = 34;
        }

        public static string PayModeLabel(string mode)
        {
            switch (mode)
            {
                case "especes": return "Espèces";
                case "cheque": return "Chèque";
                case "carte": return "Carte";
                case "virement": return "Virement";
                case "prelevement": return "Prélèvement";
                default: return "Autre";
            }
        }

        private string PatientFilter() { return (_filter.Text ?? "").Trim().ToLowerInvariant(); }

        private bool PassFilter(string name)
        {
            string f = PatientFilter();
            return f.Length == 0 || (name ?? "").ToLowerInvariant().Contains(f);
        }

        // ---------------- factures ----------------

        private TabPage BuildInvoicesTab()
        {
            TabPage tab = new TabPage("Factures");
            tab.BackColor = Theme.Panel;

            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 44;
            tab.Controls.Add(bar);
            FlatButton open = FlatButton.SecondaryBtn("Ouvrir");
            FlatButton print = FlatButton.SecondaryBtn("Imprimer");
            FlatButton pay = FlatButton.PrimaryBtn("Encaisser");
            FlatButton credit = FlatButton.SecondaryBtn("Avoir");
            open.Click += delegate
            {
                Invoice inv = SelectedInvoice();
                if (inv == null) return;
                using (InvoiceDialog d = new InvoiceDialog(inv)) d.ShowDialog(FindForm());
                RefreshAll();
            };
            print.Click += delegate
            {
                Invoice inv = SelectedInvoice();
                if (inv == null) return;
                if (inv.Number.Length == 0) { Ui.Notify("Brouillon : émettez la facture avant de l'imprimer."); return; }
                InvoicePrinter.Print(FindForm(), inv);
            };
            pay.Click += delegate
            {
                Invoice inv = SelectedInvoice();
                if (inv == null) return;
                Patient p = Store.GetPatient(inv.PatientId);
                if (p == null) { Ui.Notify("Dossier patient effacé : encaissement impossible."); return; }
                using (PaymentDialog d = new PaymentDialog(p, inv)) d.ShowDialog(FindForm());
                RefreshAll();
            };
            credit.Click += delegate
            {
                Invoice inv = SelectedInvoice();
                if (inv == null) return;
                if (inv.Number.Length == 0) { Ui.Notify("Un avoir ne concerne qu'une facture émise."); return; }
                CreditNoteDialog d = new CreditNoteDialog(inv);
                d.ShowDialog(FindForm());
                RefreshAll();
            };
            open.Location = new Point(10, 6);
            print.Location = new Point(120, 6);
            pay.Location = new Point(230, 6);
            credit.Location = new Point(340, 6);
            bar.Controls.Add(open);
            bar.Controls.Add(print);
            bar.Controls.Add(pay);
            bar.Controls.Add(credit);

            _invGrid = new DataGridView();
            StyleGrid(_invGrid);
            _invGrid.CellDoubleClick += delegate
            {
                Invoice inv = SelectedInvoice();
                if (inv == null) return;
                using (InvoiceDialog d = new InvoiceDialog(inv)) d.ShowDialog(FindForm());
                RefreshAll();
            };
            tab.Controls.Add(_invGrid);
            _invGrid.BringToFront();
            return tab;
        }

        private Invoice SelectedInvoice()
        {
            if (_invGrid.SelectedRows.Count == 0) { Ui.Notify("Sélectionnez d'abord une facture."); return null; }
            return _invGrid.SelectedRows[0].Tag as Invoice;
        }

        private void RefreshInvoices()
        {
            _invGrid.Columns.Clear();
            _invGrid.Columns.Add("num", "Numéro");
            _invGrid.Columns.Add("date", "Date");
            _invGrid.Columns.Add("patient", "Patient");
            _invGrid.Columns.Add("total", "Total TTC");
            _invGrid.Columns.Add("paid", "Réglé");
            _invGrid.Columns.Add("due", "Reste dû");
            _invGrid.Columns.Add("status", "Statut");
            foreach (Invoice inv in Store.Data.Invoices.OrderByDescending(i => i.CreatedAt))
            {
                if (!PassFilter(inv.PatientName)) continue;
                double paid = Store.PaidTotal(inv.Id) + Store.CreditTotal(inv.Id);
                double due = Store.InvoiceDue(inv);
                int r = _invGrid.Rows.Add(
                    inv.Number.Length > 0 ? inv.Number : "(brouillon)",
                    inv.Date.Length > 0 ? inv.Date : inv.CreatedAt.Substring(0, 10),
                    inv.PatientName,
                    inv.TotalTtc.ToString("0.00") + " EUR",
                    paid.ToString("0.00") + " EUR",
                    due.ToString("0.00") + " EUR",
                    inv.Number.Length == 0 ? "Brouillon" : (due <= 0.004 ? "Acquitée" : "Émise"));
                _invGrid.Rows[r].Tag = inv;
            }
        }

        // ---------------- reglements ----------------

        private TabPage BuildPaymentsTab()
        {
            TabPage tab = new TabPage("Règlements");
            tab.BackColor = Theme.Panel;
            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 44;
            tab.Controls.Add(bar);
            FlatButton add = FlatButton.PrimaryBtn("Nouveau");
            FlatButton cancel = FlatButton.DangerBtn("Annuler (contre-passation)");
            FlatButton alloc = FlatButton.SecondaryBtn("Répartir sur les factures");
            add.Click += delegate
            {
                Patient p = QuotesPage.PickPatient(FindForm());
                if (p == null) return;
                using (PaymentDialog d = new PaymentDialog(p, null)) d.ShowDialog(FindForm());
                RefreshAll();
            };
            cancel.Click += delegate
            {
                Payment p = SelectedPayment();
                if (p == null) return;
                if (Ui.Confirm(FindForm(), "Annuler le règlement",
                    "Le règlement de " + p.Montant.ToString("0.00") + " EUR ne sera PAS supprimé :\n" +
                    "une écriture inverse (contre-passation) sera créée, l'historique comptable reste complet.\n\nContinuer ?", true))
                {
                    VoidReasonDialog d = new VoidReasonDialog();
                    if (d.ShowDialog(FindForm()) == DialogResult.OK)
                    {
                        try
                        {
                            Store.VoidPayment(p, d.Reason);
                            Ui.Notify("Règlement annulé par contre-passation.");
                        }
                        catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
                    }
                }
                RefreshAll();
            };
            alloc.Click += delegate
            {
                Payment p = SelectedPayment();
                if (p == null) return;
                if (p.Voided) { Ui.Notify("Ce règlement est annulé."); return; }
                try
                {
                    List<PayAlloc> allocs = Store.AutoAllocate(p);
                    Ui.Notify("Règlement réparti sur " + allocs.Count + " facture(s) ouverte(s).");
                }
                catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
                RefreshAll();
            };
            add.Location = new Point(10, 6);
            alloc.Location = new Point(120, 6);
            cancel.Location = new Point(300, 6);
            bar.Controls.Add(add);
            bar.Controls.Add(alloc);
            bar.Controls.Add(cancel);

            _payGrid = new DataGridView();
            StyleGrid(_payGrid);
            tab.Controls.Add(_payGrid);
            _payGrid.BringToFront();
            return tab;
        }

        private Payment SelectedPayment()
        {
            if (_payGrid.SelectedRows.Count == 0) { Ui.Notify("Sélectionnez d'abord un règlement."); return null; }
            return _payGrid.SelectedRows[0].Tag as Payment;
        }

        private void RefreshPayments()
        {
            _payGrid.Columns.Clear();
            _payGrid.Columns.Add("date", "Date");
            _payGrid.Columns.Add("patient", "Patient");
            _payGrid.Columns.Add("montant", "Montant");
            _payGrid.Columns.Add("mode", "Mode");
            _payGrid.Columns.Add("facture", "Facture");
            _payGrid.Columns.Add("remise", "Remise");
            _payGrid.Columns.Add("statut", "Statut");
            foreach (Payment p in Store.Data.Payments.OrderByDescending(x => x.CreatedAt))
            {
                if (!PassFilter(p.PatientName)) continue;
                Invoice inv = p.InvoiceId.Length > 0 ? Store.Data.Invoices.FirstOrDefault(i => i.Id == p.InvoiceId) : null;
                BankDeposit dep = p.DepositId.Length > 0 ? Store.Data.Deposits.FirstOrDefault(d => d.Id == p.DepositId) : null;
                int r = _payGrid.Rows.Add(
                    p.Date,
                    p.PatientName,
                    (p.Voided ? "- " : "") + p.Montant.ToString("0.00") + " EUR",
                    PayModeLabel(p.Mode),
                    inv != null ? inv.Number : "",
                    dep != null ? dep.Number : "",
                    p.Voided ? "Annulé" + (p.VoidReason.Length > 0 ? " (" + p.VoidReason + ")" : "") : "Validé");
                _payGrid.Rows[r].Tag = p;
            }
        }

        // ---------------- catalogue ----------------

        private TabPage BuildCatalogTab()
        {
            TabPage tab = new TabPage("Catalogue d'actes");
            tab.BackColor = Theme.Panel;
            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 44;
            tab.Controls.Add(bar);
            FlatButton deact = FlatButton.SecondaryBtn("Retirer");
            FlatButton edit = FlatButton.SecondaryBtn("Modifier");
            FlatButton add = FlatButton.PrimaryBtn("Ajouter un acte");
            add.Click += delegate
            {
                using (CatalogActeDialog d = new CatalogActeDialog(null)) d.ShowDialog(FindForm());
                RefreshAll();
            };
            edit.Click += delegate
            {
                CatalogActe c = SelectedActe();
                if (c == null) return;
                using (CatalogActeDialog d = new CatalogActeDialog(c)) d.ShowDialog(FindForm());
                RefreshAll();
            };
            deact.Click += delegate
            {
                CatalogActe c = SelectedActe();
                if (c == null) return;
                if (Ui.Confirm(FindForm(), "Retirer l'acte", "Retirer « " + c.Libelle + " » du catalogue ?\nLes factures existantes restent inchangées.", true))
                {
                    try { Store.DeactivateCatalogActe(c); }
                    catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
                    RefreshAll();
                }
            };
            add.Location = new Point(10, 6);
            edit.Location = new Point(150, 6);
            deact.Location = new Point(260, 6);
            bar.Controls.Add(add);
            bar.Controls.Add(edit);
            bar.Controls.Add(deact);

            _catGrid = new DataGridView();
            StyleGrid(_catGrid);
            _catGrid.CellDoubleClick += delegate
            {
                CatalogActe c = SelectedActe();
                if (c == null) return;
                using (CatalogActeDialog d = new CatalogActeDialog(c)) d.ShowDialog(FindForm());
                RefreshAll();
            };
            tab.Controls.Add(_catGrid);
            _catGrid.BringToFront();
            return tab;
        }

        private CatalogActe SelectedActe()
        {
            if (_catGrid.SelectedRows.Count == 0) { Ui.Notify("Sélectionnez d'abord un acte."); return null; }
            return _catGrid.SelectedRows[0].Tag as CatalogActe;
        }

        private void RefreshCatalog()
        {
            _catGrid.Columns.Clear();
            _catGrid.Columns.Add("code", "Code");
            _catGrid.Columns.Add("lib", "Libellé");
            _catGrid.Columns.Add("prix", "Prix HT");
            _catGrid.Columns.Add("cat", "Catégorie");
            _catGrid.Columns.Add("duree", "Durée (agenda)");
            foreach (CatalogActe c in Store.Catalog())
            {
                int r = _catGrid.Rows.Add(c.Code, c.Libelle, c.PrixHt.ToString("0.00") + " EUR",
                    c.Categorie.Length > 0 ? c.Categorie : "-", c.DureeMin + " min");
                _catGrid.Rows[r].Tag = c;
            }
        }

        // ---------------- debiteurs ----------------

        private TabPage BuildDebtorsTab()
        {
            TabPage tab = new TabPage("Débiteurs");
            tab.BackColor = Theme.Panel;
            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 44;
            tab.Controls.Add(bar);
            FlatButton printList = FlatButton.SecondaryBtn("Imprimer la liste");
            FlatButton remind = FlatButton.PrimaryBtn("Relancer (courrier)");
            remind.Click += delegate
            {
                Store.DebtorInfo d = SelectedDebtor();
                if (d == null) return;
                using (ReminderLetterForm f = new ReminderLetterForm(d)) f.ShowDialog(FindForm());
                RefreshAll();
            };
            printList.Click += delegate
            {
                List<Store.DebtorInfo> list = Store.Debtors().FindAll(x => PassFilter(x.Name));
                DebtorListPrinter.Print(FindForm(), list);
            };
            remind.Location = new Point(10, 6);
            printList.Location = new Point(200, 6);
            bar.Controls.Add(remind);
            bar.Controls.Add(printList);

            _debGrid = new DataGridView();
            StyleGrid(_debGrid);
            tab.Controls.Add(_debGrid);
            _debGrid.BringToFront();
            return tab;
        }

        private Store.DebtorInfo SelectedDebtor()
        {
            if (_debGrid.SelectedRows.Count == 0) { Ui.Notify("Sélectionnez d'abord un débiteur."); return null; }
            return _debGrid.SelectedRows[0].Tag as Store.DebtorInfo;
        }

        private void RefreshDebtors()
        {
            _debGrid.Columns.Clear();
            _debGrid.Columns.Add("name", "Patient");
            _debGrid.Columns.Add("due", "Reste dû");
            _debGrid.Columns.Add("oldest", "Facture la plus ancienne");
            _debGrid.Columns.Add("last", "Dernière relance");
            foreach (Store.DebtorInfo d in Store.Debtors())
            {
                if (!PassFilter(d.Name)) continue;
                string last = "Jamais";
                if (d.LastReminderAt != DateTime.MinValue)
                    last = "Niveau " + d.LastReminderLevel + " - " + d.LastReminderAt.ToString("dd/MM/yyyy");
                int r = _debGrid.Rows.Add(d.Name, d.Due.ToString("0.00") + " EUR",
                    d.OldestInvoice == DateTime.MinValue ? "-" : d.OldestInvoice.ToString("dd/MM/yyyy"), last);
                _debGrid.Rows[r].Tag = d;
            }
        }

        // ---------------- remises en banque ----------------

        private TabPage BuildDepositsTab()
        {
            TabPage tab = new TabPage("Remises en banque");
            tab.BackColor = Theme.Panel;

            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 44;
            tab.Controls.Add(bar);
            Label modeLab = Ui.Caption("Mode : ", false, 9f);
            modeLab.Dock = DockStyle.Left;
            modeLab.Width = 60;
            modeLab.TextAlign = ContentAlignment.MiddleLeft;
            modeLab.Padding = new Padding(10, 0, 0, 0);
            bar.Controls.Add(modeLab);
            _depMode = Ui.Combo();
            _depMode.Dock = DockStyle.Left;
            _depMode.Width = 130;
            _depMode.Items.Add("Chèque");
            _depMode.Items.Add("Espèces");
            _depMode.SelectedIndex = 0;
            _depMode.SelectedIndexChanged += delegate { RefreshAll(); };
            bar.Controls.Add(_depMode);
            FlatButton create = FlatButton.PrimaryBtn("Créer la remise");
            FlatButton reconcile = FlatButton.SecondaryBtn("Rapprocher");
            create.Click += delegate
            {
                string mode = _depMode.SelectedIndex == 0 ? "cheque" : "especes";
                List<Payment> list = Store.UndepositedPayments(mode);
                if (list.Count == 0) { Ui.Notify("Aucun règlement " + (_depMode.SelectedIndex == 0 ? "par chèque" : "en espèces") + " à remettre."); return; }
                double total = 0;
                foreach (Payment p in list) total += p.Montant;
                if (!Ui.Confirm(FindForm(), "Remise en banque",
                    "Créer une remise de " + list.Count + " règlement(s) " +
                    (_depMode.SelectedIndex == 0 ? "par chèque" : "en espèces") +
                    " pour un total de " + total.ToString("0.00") + " EUR ?", false)) return;
                try
                {
                    BankDeposit dep = Store.CreateDeposit(mode, list);
                    Ui.Notify("Remise " + dep.Number + " créée.");
                    if (Ui.Confirm(FindForm(), "Bordereau", "Imprimer le bordereau de remise " + dep.Number + " ?", false))
                        BordereauPrinter.Print(FindForm(), dep);
                }
                catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
                RefreshAll();
            };
            reconcile.Click += delegate
            {
                BankDeposit dep = SelectedDeposit();
                if (dep == null) return;
                using (ReconcileDialog d = new ReconcileDialog(dep)) d.ShowDialog(FindForm());
                RefreshAll();
            };
            create.Dock = DockStyle.Left;
            create.Width = 150;
            reconcile.Dock = DockStyle.Left;
            reconcile.Width = 120;
            bar.Controls.Add(create);
            bar.Controls.Add(reconcile);

            _toDepositTotal = Ui.Muted("");
            _toDepositTotal.Dock = DockStyle.Top;
            _toDepositTotal.Height = 26;
            _toDepositTotal.Padding = new Padding(12, 6, 12, 2);
            tab.Controls.Add(_toDepositTotal);

            _toDepositGrid = new DataGridView();
            StyleGrid(_toDepositGrid);
            _toDepositGrid.Height = 150;
            _toDepositGrid.Dock = DockStyle.Top;
            tab.Controls.Add(_toDepositGrid);

            _depGrid = new DataGridView();
            StyleGrid(_depGrid);
            tab.Controls.Add(_depGrid);
            _depGrid.BringToFront();
            return tab;
        }

        private BankDeposit SelectedDeposit()
        {
            if (_depGrid.SelectedRows.Count == 0) { Ui.Notify("Sélectionnez d'abord une remise."); return null; }
            return _depGrid.SelectedRows[0].Tag as BankDeposit;
        }

        private void RefreshDeposits()
        {
            string mode = _depMode.SelectedIndex == 0 ? "cheque" : "especes";
            _toDepositGrid.Columns.Clear();
            _toDepositGrid.Columns.Add("date", "Date");
            _toDepositGrid.Columns.Add("patient", "Patient");
            _toDepositGrid.Columns.Add("montant", "Montant");
            _toDepositGrid.Columns.Add("num", "N° chèque");
            double tot = 0;
            foreach (Payment p in Store.UndepositedPayments(mode))
            {
                tot += p.Montant;
                _toDepositGrid.Rows.Add(p.Date, p.PatientName, p.Montant.ToString("0.00") + " EUR", p.ChequeNumero);
            }
            _toDepositTotal.Text = "À remettre (" + (_depMode.SelectedIndex == 0 ? "chèques" : "espèces") + ") : " +
                _toDepositGrid.Rows.Count + " règlement(s) - " + tot.ToString("0.00") + " EUR";

            _depGrid.Columns.Clear();
            _depGrid.Columns.Add("num", "N° remise");
            _depGrid.Columns.Add("date", "Date");
            _depGrid.Columns.Add("mode", "Mode");
            _depGrid.Columns.Add("count", "Règlements");
            _depGrid.Columns.Add("total", "Total");
            _depGrid.Columns.Add("reconc", "Rapprochement (relevé)");
            foreach (BankDeposit d in Store.Data.Deposits.OrderByDescending(x => x.CreatedAt))
            {
                int r = _depGrid.Rows.Add(d.Number, d.Date, PayModeLabel(d.Mode), d.PaymentIds.Count,
                    d.Total.ToString("0.00") + " EUR",
                    d.ReconciledAmount > 0 ? d.ReconciledAmount.ToString("0.00") + " EUR le " + d.ReconciledAt : "-");
                _depGrid.Rows[r].Tag = d;
            }
        }

        // ---------------- journal ----------------

        private TabPage BuildLedgerTab()
        {
            TabPage tab = new TabPage("Journal recettes/dépenses");
            tab.BackColor = Theme.Panel;
            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 44;
            tab.Controls.Add(bar);
            FlatButton csv = FlatButton.SecondaryBtn("Export CSV");
            FlatButton add = FlatButton.PrimaryBtn("Nouvelle écriture");
            add.Click += delegate
            {
                using (LedgerEntryDialog d = new LedgerEntryDialog()) d.ShowDialog(FindForm());
                RefreshAll();
            };
            csv.Click += delegate { ExportLedgerCsv(); };
            add.Location = new Point(10, 6);
            csv.Location = new Point(180, 6);
            bar.Controls.Add(add);
            bar.Controls.Add(csv);

            _ledGrid = new DataGridView();
            StyleGrid(_ledGrid);
            tab.Controls.Add(_ledGrid);
            _ledGrid.BringToFront();
            return tab;
        }

        private void RefreshLedger()
        {
            _ledGrid.Columns.Clear();
            _ledGrid.Columns.Add("date", "Date");
            _ledGrid.Columns.Add("kind", "Type");
            _ledGrid.Columns.Add("cat", "Catégorie");
            _ledGrid.Columns.Add("lib", "Libellé");
            _ledGrid.Columns.Add("montant", "Montant");
            foreach (LedgerEntry e in Store.Data.Ledger.OrderByDescending(x => x.Date))
            {
                _ledGrid.Rows.Add(e.Date, e.Kind == "recette" ? "Recette" : "Dépense", e.Categorie, e.Libelle,
                    (e.Kind == "recette" ? "+" : "-") + e.Montant.ToString("0.00") + " EUR");
            }
        }

        private void ExportLedgerCsv()
        {
            SaveFileDialog dlg = new SaveFileDialog();
            dlg.Filter = "Fichier CSV|*.csv";
            dlg.FileName = "journal-toothvibe.csv";
            if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("date;type;categorie;libelle;montant");
            foreach (LedgerEntry e in Store.Data.Ledger.OrderBy(x => x.Date))
            {
                sb.AppendLine(e.Date + ";" + e.Kind + ";" + e.Categorie.Replace(';', ',') + ";" +
                    e.Libelle.Replace(';', ',') + ";" + (e.Kind == "recette" ? "" : "-") +
                    e.Montant.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
            }
            try { File.WriteAllText(dlg.FileName, sb.ToString(), Encoding.UTF8); Ui.Notify("Journal exporté : " + dlg.FileName); }
            catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
        }

        // ---------------- cloture mensuelle ----------------

        private TabPage BuildCloseTab()
        {
            TabPage tab = new TabPage("Clôture mensuelle");
            tab.BackColor = Theme.Panel;

            Panel top = new Panel();
            top.Dock = DockStyle.Top;
            top.Height = 110;
            top.BackColor = Theme.Panel;
            tab.Controls.Add(top);
            Label warn = Ui.Muted("La clôture verrouille définitivement une période : plus aucune facture ni règlement ne peut y être enregistré. Les pièces existantes restent consultables et imprimables.");
            warn.Dock = DockStyle.Top;
            warn.Height = 44;
            warn.Padding = new Padding(16, 10, 16, 0);
            top.Controls.Add(warn);
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.ColumnCount = 3;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            t.Padding = new Padding(12, 4, 12, 4);
            _closeMonth = Ui.Combo();
            _closeMonth.DropDownStyle = ComboBoxStyle.DropDownList;
            for (int i = 0; i < 18; i++)
            {
                DateTime m = new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1).AddMonths(-i);
                _closeMonth.Items.Add(m.ToString("yyyy-MM"));
            }
            _closeMonth.SelectedIndex = 0;
            Label mlab = Ui.Caption("Mois à clôturer", false, 9f);
            mlab.ForeColor = Theme.Muted;
            mlab.Dock = DockStyle.Bottom;
            FlatButton closeBtn = FlatButton.DangerBtn("Clôturer");
            closeBtn.Dock = DockStyle.Top;
            closeBtn.Height = 30;
            closeBtn.Click += delegate
            {
                string ym = (string)_closeMonth.SelectedItem;
                if (ym == null) return;
                if (!Ui.Confirm(FindForm(), "Clôture de " + ym,
                    "Clôturer définitivement la période " + ym + " ?\nAucune écriture ne pourra plus y être ajoutée.", true)) return;
                try { Store.CloseMonth(ym); Ui.Notify("Période " + ym + " clôturée."); }
                catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
                RefreshAll();
            };
            t.Controls.Add(mlab, 0, 0);
            t.Controls.Add(_closeMonth, 0, 1);
            t.Controls.Add(closeBtn, 1, 1);
            top.Controls.Add(t);

            Label closedTitle = Ui.Caption("Périodes clôturées", true, 10f);
            closedTitle.Dock = DockStyle.Top;
            closedTitle.Height = 32;
            closedTitle.Padding = new Padding(16, 8, 0, 4);
            tab.Controls.Add(closedTitle);

            _closedList = new ListBox();
            _closedList.Dock = DockStyle.Fill;
            _closedList.Font = new Font("Segoe UI", 10f);
            _closedList.BorderStyle = BorderStyle.FixedSingle;
            tab.Controls.Add(_closedList);
            _closedList.BringToFront();
            return tab;
        }

        private void RefreshClosed()
        {
            _closedList.Items.Clear();
            foreach (string ym in Store.Data.ClosedMonths.OrderByDescending(x => x))
            {
                DateTime d;
                if (DateTime.TryParse(ym + "-01", out d))
                    _closedList.Items.Add(d.ToString("MMMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")) + " (" + ym + ")");
                else _closedList.Items.Add(ym);
            }
            if (_closedList.Items.Count == 0) _closedList.Items.Add("Aucune période clôturée.");
        }

        public void RefreshAll()
        {
            RefreshInvoices();
            RefreshPayments();
            RefreshCatalog();
            RefreshDebtors();
            RefreshDeposits();
            RefreshLedger();
            RefreshClosed();
        }
    }
}
