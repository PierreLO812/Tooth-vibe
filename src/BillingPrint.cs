// Imprimables de facturation (v1.1.0) : facture avec mentions legales
// (TVA / franchise art. 293 B), bordereau de remise en banque, liste des
// debiteurs, courrier de relance.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using System.Windows.Forms;

namespace ToothVibe
{
    // ------------------------------------------------------------------
    // Impression : facture.
    // ------------------------------------------------------------------
    public static class InvoicePrinter
    {
        public static void Print(IWin32Window owner, Invoice inv)
        {
            Patient p = Store.GetPatient(inv.PatientId);
            Settings s = Store.Data.Settings;
            List<InvoiceLine> lines = Store.Data.InvoiceLines.Where(l => l.InvoiceId == inv.Id).OrderBy(l => l.Position).ToList();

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
                using (SolidBrush ok = new SolidBrush(Color.FromArgb(22, 163, 74)))
                using (Pen line = new Pen(Color.FromArgb(203, 213, 225)))
                {
                    g.DrawString(s.RaisonSociale, titleF, dark, left, y);
                    y += 30;
                    g.DrawString((s.Adresse + "   -   " + s.Telephone + "   -   " + s.Email).Trim(), bF, mut, left, y);
                    y += 18;
                    if (!string.IsNullOrEmpty(s.Siret)) { g.DrawString("SIRET : " + s.Siret, sF, mut, left, y); y += 15; }
                    y += 12;

                    string num = "FACTURE " + inv.Number;
                    SizeF nsz = g.MeasureString(num, hF);
                    g.DrawString(num, hF, dark, W - 50 - nsz.Width, y);
                    y += 20;
                    DateTime d;
                    string dateStr = "";
                    if (DateTime.TryParse(inv.Date, out d)) dateStr = "Date : " + d.ToString("dd/MM/yyyy");
                    g.DrawString(dateStr, bF, mut, W - 50 - g.MeasureString(dateStr, bF).Width, y);
                    y += 16;
                    if (inv.Status == "acquittee" && DateTime.TryParse(inv.PaidAt, out d))
                    {
                        string paid = "Acquittée le " + d.ToString("dd/MM/yyyy");
                        g.DrawString(paid, bF, mut, W - 50 - g.MeasureString(paid, bF).Width, y);
                        y += 16;
                    }
                    y += 10;

                    g.DrawLine(line, left, y, W - 50, y);
                    y += 10;
                    g.DrawString("Patient", sF, mut, left, y);
                    g.DrawString(inv.PatientName, hF, dark, left + 70, y - 3);
                    y += 22;
                    if (p != null && !string.IsNullOrEmpty(p.Adresse))
                    { g.DrawString(p.Adresse, bF, mut, left + 70, y); y += 15; }
                    y += 8;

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
                    foreach (InvoiceLine l in lines)
                    {
                        g.DrawString(l.Libelle, bF, dark, colLib, y);
                        if (l.ToothFdi > 0) g.DrawString(l.ToothFdi.ToString(), bF, dark, colDent, y);
                        g.DrawString(l.Qte.ToString("0.#"), bF, dark, colQte, y);
                        g.DrawString(l.PrixUnitaireHt.ToString("0.00") + " EUR", bF, dark, colPu, y);
                        g.DrawString(l.TvaTaux.ToString("0.#"), bF, dark, colTva, y);
                        string tot = l.TotalHt.ToString("0.00") + " EUR";
                        g.DrawString(tot, bF, dark, W - 50 - g.MeasureString(tot, bF).Width, y);
                        y += 19;
                        if (y > e.PageBounds.Height - 300)
                        {
                            e.HasMorePages = true;
                            return;
                        }
                    }
                    g.DrawLine(line, left, y, W - 50, y);
                    y += 10;

                    string t1 = "Total HT : " + inv.TotalHt.ToString("0.00") + " EUR";
                    string t2 = "TVA : " + inv.TotalTva.ToString("0.00") + " EUR";
                    string t3 = "TOTAL TTC : " + inv.TotalTtc.ToString("0.00") + " EUR";
                    g.DrawString(t1, bF, dark, W - 50 - g.MeasureString(t1, bF).Width, y);
                    y += 17;
                    if (s.TvaMode == "tva")
                    {
                        g.DrawString(t2, bF, dark, W - 50 - g.MeasureString(t2, bF).Width, y);
                        y += 20;
                    }
                    g.DrawString(t3, hF, dark, W - 50 - g.MeasureString(t3, hF).Width, y);
                    y += 26;

                    double paidSum = Store.PaidTotal(inv.Id);
                    double creditSum = Store.CreditTotal(inv.Id);
                    if (paidSum > 0 || creditSum > 0)
                    {
                        g.DrawString("Règlements et avoirs :", sF, mut, left, y);
                        y += 14;
                        foreach (Payment pay in Store.Data.Payments.Where(x => x.InvoiceId == inv.Id && !x.Voided).ToList())
                        {
                            g.DrawString(pay.Date + " - " + BillingPage.PayModeLabel(pay.Mode) + " - " +
                                pay.Montant.ToString("0.00") + " EUR", sF, dark, left + 12, y);
                            y += 13;
                        }
                        foreach (Payment allocSource in Store.Data.Payments.ToList())
                        {
                            if (allocSource.Allocations == null) continue;
                            foreach (PayAlloc a in allocSource.Allocations)
                            {
                                if (a.InvoiceId == inv.Id && allocSource.InvoiceId != inv.Id)
                                {
                                    g.DrawString(allocSource.Date + " - " + BillingPage.PayModeLabel(allocSource.Mode) +
                                        " - " + a.Montant.ToString("0.00") + " EUR (affecté)", sF, dark, left + 12, y);
                                    y += 13;
                                }
                            }
                        }
                        foreach (CreditNote c in Store.Data.CreditNotes.Where(x => x.InvoiceId == inv.Id).ToList())
                        {
                            g.DrawString("Avoir " + c.Number + " - " + c.MontantTtc.ToString("0.00") + " EUR (" + c.Motif + ")", sF, dark, left + 12, y);
                            y += 13;
                        }
                        double due = Store.InvoiceDue(inv);
                        string ds = "Reste dû : " + due.ToString("0.00") + " EUR";
                        g.DrawString(ds, bF, dark, W - 50 - g.MeasureString(ds, bF).Width, y);
                        y += 20;
                    }
                    if (inv.Status == "acquittee")
                    {
                        using (Font okF = new Font("Segoe UI", 11f, FontStyle.Bold))
                        {
                            string ack = "FACTURE ACQUITTÉE";
                            g.DrawString(ack, okF, ok, W - 50 - g.MeasureString(ack, okF).Width, y);
                        }
                        y += 24;
                    }

                    if (!string.IsNullOrEmpty(inv.Notes))
                    {
                        g.DrawString("Notes : " + inv.Notes, bF, mut, left, y);
                        y += 24;
                    }

                    if (s.TvaMode != "tva")
                    {
                        // Mention d'exoneration : texte reglable en parametres.
                        // Par defaut selon le regime : actes medicaux (261-4-1°)
                        // ou franchise en base (293 B). A valider avec l'expert-comptable.
                        string mentionTva = s.MentionTvaExoneree;
                        if (string.IsNullOrEmpty(mentionTva))
                            mentionTva = s.TvaMode == "franchise"
                                ? "TVA non applicable, article 293 B du Code général des impôts."
                                : "TVA non applicable, article 261-4-1° du CGI (actes médicaux exonérés de TVA).";
                        g.DrawString(mentionTva, sF, mut, left, y);
                        y += 14;
                    }
                    string mentions = s.LegalInvoiceMentions;
                    if (!string.IsNullOrEmpty(mentions))
                    {
                        g.DrawString(mentions, sF, mut, left, y);
                        y += 14 * (1 + mentions.Length / 90);
                    }

                    g.DrawLine(line, left, e.PageBounds.Height - 60, W - 50, e.PageBounds.Height - 60);
                    g.DrawString("Facture établie avec ToothVibe - logiciel libre de cabinet dentaire (AGPL-3.0)", sF, mut, left, e.PageBounds.Height - 52);
                }
            };

            PrintPreviewDialog preview = new PrintPreviewDialog();
            preview.Width = 900;
            preview.Height = 750;
            preview.Document = pd;
            try { preview.ShowDialog(owner); }
            catch (Exception ex) { Ui.Error(owner, "Impression impossible : " + ex.Message); }
        }
    }

    // ------------------------------------------------------------------
    // Impression : bordereau de remise en banque.
    // ------------------------------------------------------------------
    public static class BordereauPrinter
    {
        public static void Print(IWin32Window owner, BankDeposit dep)
        {
            List<Payment> payments = new List<Payment>();
            foreach (string id in dep.PaymentIds)
            {
                Payment p = Store.Data.Payments.FirstOrDefault(x => x.Id == id);
                if (p != null) payments.Add(p);
            }
            PrintDocument pd = new PrintDocument();
            pd.DefaultPageSettings.Margins = new Margins(50, 45, 50, 45);
            pd.PrintPage += delegate(object sender, PrintPageEventArgs e)
            {
                Graphics g = e.Graphics;
                float left = 50, y = 45;
                using (Font titleF = new Font("Segoe UI", 15f, FontStyle.Bold))
                using (Font hF = new Font("Segoe UI", 10f, FontStyle.Bold))
                using (Font bF = new Font("Segoe UI", 9.5f))
                using (Font sF = new Font("Segoe UI", 8.5f))
                using (SolidBrush dark = new SolidBrush(Color.FromArgb(15, 23, 42)))
                using (SolidBrush mut = new SolidBrush(Color.FromArgb(100, 116, 139)))
                using (Pen pen = new Pen(Color.FromArgb(203, 213, 225)))
                {
                    g.DrawString("Bordereau de remise " + dep.Number, titleF, dark, left, y);
                    y += 30;
                    g.DrawString("Mode : " + BillingPage.PayModeLabel(dep.Mode) + "    Date : " + dep.Date, bF, mut, left, y);
                    y += 20;
                    g.DrawLine(pen, left, y, e.PageBounds.Width - 50, y);
                    y += 8;
                    g.DrawString("DATE", sF, mut, left, y);
                    g.DrawString("PATIENT", sF, mut, left + 100, y);
                    g.DrawString("MONTANT", sF, mut, e.PageBounds.Width - 170, y);
                    y += 16;
                    foreach (Payment p in payments)
                    {
                        g.DrawString(p.Date, bF, dark, left, y);
                        g.DrawString(p.PatientName, bF, dark, left + 100, y);
                        if (dep.Mode == "cheque" && p.ChequeNumero.Length > 0)
                            g.DrawString("chèque n° " + p.ChequeNumero, sF, mut, left + 330, y);
                        string m = p.Montant.ToString("0.00") + " EUR";
                        g.DrawString(m, bF, dark, e.PageBounds.Width - 50 - g.MeasureString(m, bF).Width, y);
                        y += 18;
                    }
                    g.DrawLine(pen, left, y, e.PageBounds.Width - 50, y);
                    y += 10;
                    string tot = "TOTAL REMIS : " + dep.Total.ToString("0.00") + " EUR (" + payments.Count + " règlements)";
                    g.DrawString(tot, hF, dark, e.PageBounds.Width - 50 - g.MeasureString(tot, hF).Width, y);
                    y += 40;
                    g.DrawLine(pen, e.PageBounds.Width - 350, y + 30, e.PageBounds.Width - 50, y + 30);
                    g.DrawString("Signature / cachet", sF, mut, e.PageBounds.Width - 350, y + 34);
                }
            };
            PrintPreviewDialog preview = new PrintPreviewDialog();
            preview.Width = 900;
            preview.Height = 750;
            preview.Document = pd;
            try { preview.ShowDialog(owner); }
            catch (Exception ex) { Ui.Error(owner, "Impression impossible : " + ex.Message); }
        }
    }

    // ------------------------------------------------------------------
    // Impression : liste des debiteurs (document interne).
    // ------------------------------------------------------------------
    public static class DebtorListPrinter
    {
        public static void Print(IWin32Window owner, List<Store.DebtorInfo> list)
        {
            PrintDocument pd = new PrintDocument();
            pd.DefaultPageSettings.Margins = new Margins(50, 45, 50, 45);
            pd.PrintPage += delegate(object sender, PrintPageEventArgs e)
            {
                Graphics g = e.Graphics;
                float left = 50, y = 45;
                using (Font titleF = new Font("Segoe UI", 15f, FontStyle.Bold))
                using (Font hF = new Font("Segoe UI", 10f, FontStyle.Bold))
                using (Font bF = new Font("Segoe UI", 9.5f))
                using (Font sF = new Font("Segoe UI", 8.5f))
                using (SolidBrush dark = new SolidBrush(Color.FromArgb(15, 23, 42)))
                using (SolidBrush mut = new SolidBrush(Color.FromArgb(100, 116, 139)))
                using (Pen pen = new Pen(Color.FromArgb(203, 213, 225)))
                {
                    g.DrawString("Liste des débiteurs", titleF, dark, left, y);
                    y += 26;
                    g.DrawString("Document interne au cabinet - " + DateTime.Now.ToString("dd/MM/yyyy"), sF, mut, left, y);
                    y += 22;
                    g.DrawString("PATIENT", sF, mut, left, y);
                    g.DrawString("RESTE DÛ", sF, mut, e.PageBounds.Width - 170, y);
                    g.DrawString("ANCIENNE FACTURE", sF, mut, left + 330, y);
                    g.DrawString("RELANCE", sF, mut, left + 480, y);
                    y += 16;
                    g.DrawLine(pen, left, y, e.PageBounds.Width - 50, y);
                    y += 8;
                    double total = 0;
                    foreach (Store.DebtorInfo d in list)
                    {
                        g.DrawString(d.Name, bF, dark, left, y);
                        g.DrawString(d.Due.ToString("0.00") + " EUR", bF, dark, e.PageBounds.Width - 170, y);
                        g.DrawString(d.OldestInvoice == DateTime.MinValue ? "-" : d.OldestInvoice.ToString("dd/MM/yyyy"), bF, dark, left + 330, y);
                        g.DrawString(d.LastReminderAt == DateTime.MinValue ? "-" :
                            ("niv. " + d.LastReminderLevel + " " + d.LastReminderAt.ToString("dd/MM/yyyy")), bF, dark, left + 480, y);
                        total += d.Due;
                        y += 18;
                        if (y > e.PageBounds.Height - 120) { e.HasMorePages = true; return; }
                    }
                    g.DrawLine(pen, left, y, e.PageBounds.Width - 50, y);
                    y += 10;
                    string tot = "TOTAL CRÉANCES : " + total.ToString("0.00") + " EUR";
                    g.DrawString(tot, hF, dark, e.PageBounds.Width - 50 - g.MeasureString(tot, hF).Width, y);
                }
            };
            PrintPreviewDialog preview = new PrintPreviewDialog();
            preview.Width = 900;
            preview.Height = 750;
            preview.Document = pd;
            try { preview.ShowDialog(owner); }
            catch (Exception ex) { Ui.Error(owner, "Impression impossible : " + ex.Message); }
        }
    }

    // ------------------------------------------------------------------
    // Courrier de relance d'un debiteur (niveau 1/2/3, historise).
    // ------------------------------------------------------------------
    public class ReminderLetterForm : TvForm
    {
        private Store.DebtorInfo _debtor;
        private TextBox _body;

        public ReminderLetterForm(Store.DebtorInfo d)
        {
            _debtor = d;
            Text = "Relance - " + d.Name;
            Size = new Size(720, 620);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;

            ComboBox niveau = Ui.Combo();
            niveau.Items.Add("Niveau 1 - rappel courtois");
            niveau.Items.Add("Niveau 2 - rappel ferme");
            niveau.Items.Add("Niveau 3 - dernière demande avant recouvrement");
            int last = d.LastReminderLevel;
            niveau.SelectedIndex = (last >= 1 && last <= 2) ? last : 0;

            Panel bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 40;
            bar.Padding = new Padding(12, 6, 12, 0);
            niveau.Dock = DockStyle.Top;
            niveau.SelectedIndexChanged += delegate { _body.Text = Template(niveau.SelectedIndex + 1); };
            bar.Controls.Add(niveau);
            Controls.Add(bar);

            _body = new TextBox();
            _body.Multiline = true;
            _body.ScrollBars = ScrollBars.Vertical;
            _body.Font = new Font("Segoe UI", 10f);
            _body.BorderStyle = BorderStyle.FixedSingle;
            _body.Text = Template(niveau.SelectedIndex + 1);
            Panel bodyPanel = new Panel();
            bodyPanel.Dock = DockStyle.Fill;
            bodyPanel.Padding = new Padding(12, 4, 12, 8);
            bodyPanel.Controls.Add(_body);
            _body.Dock = DockStyle.Fill;
            Controls.Add(bodyPanel);

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton closeBtn = FlatButton.SecondaryBtn("Fermer");
            closeBtn.Click += delegate { Close(); };
            FlatButton printBtn = FlatButton.SecondaryBtn("Imprimer");
            FlatButton saveBtn = FlatButton.PrimaryBtn("Envoyer et archiver");
            printBtn.Click += delegate { LetterPrinter.Print(FindForm(), "Relance - " + _debtor.Name, _body.Text, true); };
            saveBtn.Click += delegate
            {
                try
                {
                    ReminderLetter r = new ReminderLetter();
                    r.PatientId = _debtor.PatientId;
                    r.Niveau = niveau.SelectedIndex + 1;
                    r.Body = _body.Text;
                    Store.SaveReminderLetter(r);
                    LetterPrinter.Print(FindForm(), "Relance - " + _debtor.Name, _body.Text, true);
                    Ui.Notify("Relance niveau " + r.Niveau + " archivée dans l'historique.");
                    Close();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            row.Controls.Add(closeBtn);
            row.Controls.Add(printBtn);
            row.Controls.Add(saveBtn);
        }

        private string Template(int nivel)
        {
            Settings s = Store.Data.Settings;
            string cabinet = s.RaisonSociale.Length > 0 ? s.RaisonSociale : "Le cabinet";
            string date = DateTime.Now.ToString("dd/MM/yyyy");
            string montant = _debtor.Due.ToString("0.00") + " EUR";
            string tete =
                cabinet + "\n" + (s.Adresse.Length > 0 ? s.Adresse + "\n" : "") + date + "\n\n" +
                _debtor.Name + "\n" + (_debtor.Address.Length > 0 ? _debtor.Address + "\n" : "") + "\n";
            if (nivel == 1)
                return tete +
                    "Objet : rappel - solde de vos soins dentaires\n\n" +
                    "Sauf erreur de notre part, un solde de " + montant + " reste dû au titre de soins réalisés dans notre cabinet.\n" +
                    "Si cette somme a été réglée depuis, merci de nous en excuser et d'ignorer ce message.\n" +
                    "Sinon, nous vous remercions de bien vouloir procéder à son règlement.\n\n" +
                    "Nous restons à votre disposition pour tout arrangement de paiement.\n\n" +
                    "Cordialement,\n" + cabinet;
            if (nivel == 2)
                return tete +
                    "Objet : deuxième rappel - solde de " + montant + "\n\n" +
                    "Malgré notre précédent courrier, le solde de " + montant + " concernant vos soins demeure impayé.\n" +
                    "Nous vous remercions de régulariser cette situation dans les meilleurs délais.\n" +
                    "Si des difficultés de paiement existent, contactez-nous : un échéancier peut être étudié.\n\n" +
                    "Cordialement,\n" + cabinet;
            return tete +
                "Objet : dernière demande avant recouvrement - solde de " + montant + "\n\n" +
                "En l'absence de réponse à nos précédents rappels, le solde de " + montant + " reste impayé.\n" +
                "À défaut de règlement sous huit jours, nous serons contraints de transmettre ce dossier à un service de recouvrement.\n" +
                "Nous souhaitons néanmoins trouver une solution amiable : merci de nous contacter rapidement.\n\n" +
                "Cordialement,\n" + cabinet;
        }
    }

    // ------------------------------------------------------------------
    // Impression generique d'un courrier (relance, attestation...).
    // ------------------------------------------------------------------
    public static class LetterPrinter
    {
        public static void Print(IWin32Window owner, string titre, string body, bool withHeader)
        {
            PrintDocument pd = new PrintDocument();
            pd.DefaultPageSettings.Margins = new Margins(60, 50, 60, 50);
            pd.PrintPage += delegate(object sender, PrintPageEventArgs e)
            {
                Graphics g = e.Graphics;
                float left = 60, y = 50;
                float width = e.PageBounds.Width - 120;
                using (Font bF = new Font("Segoe UI", 10f))
                using (Font sF = new Font("Segoe UI", 8.5f))
                using (SolidBrush dark = new SolidBrush(Color.FromArgb(15, 23, 42)))
                using (SolidBrush mut = new SolidBrush(Color.FromArgb(100, 116, 139)))
                {
                    if (withHeader)
                    {
                        Settings s = Store.Data.Settings;
                        using (Font hf = new Font("Segoe UI", 12f, FontStyle.Bold))
                        {
                            g.DrawString(s.RaisonSociale, hf, dark, left, y);
                            y += 20;
                        }
                        g.DrawString((s.Adresse + "  -  " + s.Telephone).Trim(), sF, mut, left, y);
                        y += 24;
                    }
                    using (Font tf = new Font("Segoe UI", 11f, FontStyle.Bold))
                    {
                        g.DrawString(titre, tf, dark, left, y);
                        y += 26;
                    }
                    foreach (string para in body.Replace("\r", "").Split('\n'))
                    {
                        if (para.Trim().Length == 0) { y += 12; continue; }
                        List<string> wrapped = Wrap(g, para, width, bF);
                        foreach (string w in wrapped)
                        {
                            g.DrawString(w, bF, dark, left, y);
                            y += 16;
                            if (y > e.PageBounds.Height - 80) { e.HasMorePages = true; return; }
                        }
                    }
                }
            };
            PrintPreviewDialog preview = new PrintPreviewDialog();
            preview.Width = 900;
            preview.Height = 750;
            preview.Document = pd;
            try { preview.ShowDialog(owner); }
            catch (Exception ex) { Ui.Error(owner, "Impression impossible : " + ex.Message); }
        }

        private static List<string> Wrap(Graphics g, string text, float width, Font f)
        {
            List<string> lines = new List<string>();
            string[] words = text.Split(' ');
            string cur = "";
            foreach (string w in words)
            {
                string test = cur.Length == 0 ? w : cur + " " + w;
                if (g.MeasureString(test, f).Width > width && cur.Length > 0)
                {
                    lines.Add(cur);
                    cur = w;
                }
                else cur = test;
            }
            if (cur.Length > 0) lines.Add(cur);
            return lines;
        }
    }
}
