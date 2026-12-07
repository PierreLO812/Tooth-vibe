// Imprimables cliniques (v1.1.0) : ordonnance simple et bizone,
// bon de commande de travail pour laboratoire de prothese.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using System.Windows.Forms;

namespace ToothVibe
{
    // ------------------------------------------------------------------
    // Impression d'une ordonnance. Redaction libre : aucune base de
    // medicaments, aucun controle d'interaction, aucune mention de
    // certification. Responsabilite du praticien.
    // ------------------------------------------------------------------
    public static class RxPrinter
    {
        // Date affichable : yyyy-MM-dd -> jj/MM/yyyy (tel quel si non parsable).
        private static string PrettyDate(string iso)
        {
            DateTime d;
            if (DateTime.TryParseExact((iso ?? "").Trim(), "yyyy-MM-dd",
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out d))
                return d.ToString("dd/MM/yyyy");
            return iso;
        }

        public static void Print(IWin32Window owner, Prescription rx, Patient p)
        {
            Print(owner, rx, p, false);
        }

        public static void Print(IWin32Window owner, Prescription rx, Patient p, bool bizone)
        {
            PrintDocument pd = new PrintDocument();
            pd.DefaultPageSettings.Margins = new Margins(60, 50, 60, 45);
            pd.PrintPage += delegate(object sender, PrintPageEventArgs e)
            {
                Graphics g = e.Graphics;
                float W = e.PageBounds.Width;
                float left = 60, y = 50;
                using (Font hF = new Font("Segoe UI", 13f, FontStyle.Bold))
                using (Font bF = new Font("Segoe UI", 10.5f))
                using (Font sF = new Font("Segoe UI", 8.5f))
                using (SolidBrush dark = new SolidBrush(Color.FromArgb(15, 23, 42)))
                using (SolidBrush mut = new SolidBrush(Color.FromArgb(100, 116, 139)))
                using (Pen pen = new Pen(Color.FromArgb(203, 213, 225)))
                {
                    Settings s = Store.Data.Settings;
                    // en-tete cabinet (partie 1 de la bizone)
                    g.DrawString(s.RaisonSociale, hF, dark, left, y);
                    y += 24;
                    g.DrawString((s.Adresse + "   -   " + s.Telephone).Trim(), sF, mut, left, y);
                    y += 14;
                    if (!string.IsNullOrEmpty(s.Siret)) { g.DrawString("SIRET : " + s.Siret, sF, mut, left, y); y += 13; }
                    y += 14;

                    string who = rx.CreatedBy.Length > 0 ? rx.CreatedBy : (Store.CurrentUser != null ? Store.CurrentUser.DisplayName : "");
                    g.DrawString("Ordonnance du " + rx.Date + (bizone ? "   (impression à deux volets)" : ""), bF, mut, left, y);
                    y += 20;
                    if (!string.IsNullOrEmpty(rx.PrescriberRpps))
                    {
                        g.DrawString("Praticien : " + who + "   -   RPPS : " + rx.PrescriberRpps, sF, mut, left, y);
                        y += 16;
                    }
                    if (!bizone)
                    {
                        g.DrawString(p != null ? p.FullName() : "", bF, mut, left, y);
                        y += 16;
                        if (p != null && !string.IsNullOrEmpty(p.DateNaissance))
                        {
                            g.DrawString("Né(e) le : " + PrettyDate(p.DateNaissance), sF, mut, left, y);
                            y += 16;
                        }
                        y += 4;
                    }

                    g.DrawLine(pen, left, y, W - 60, y);
                    y += 16;
                    foreach (RxLine l in rx.Lines)
                    {
                        g.DrawString(l.Medicament, bF, dark, left, y);
                        y += 18;
                        string detail = l.Posologie.Trim();
                        if (l.Duree.Trim().Length > 0) detail += (detail.Length > 0 ? "   -   " : "") + "Durée : " + l.Duree.Trim();
                        if (detail.Length > 0) { g.DrawString(detail, bF, mut, left + 20, y); y += 17; }
                        y += 6;
                    }

                    // zone 2 de la bizone : identification (aucun detail de
                    // prescription), plus zone de securite pre-imprimee
                    if (bizone)
                    {
                        y += 10;
                        g.DrawLine(pen, left, y, W - 60, y);
                        y += 14;
                        g.DrawString("Partie 2 - identification (à conserver par le patient)", sF, mut, left, y);
                        y += 18;
                        g.DrawString(p != null ? p.FullName() : "", bF, dark, left, y);
                        y += 16;
                        if (p != null && !string.IsNullOrEmpty(p.DateNaissance))
                        {
                            g.DrawString("Né(e) le : " + PrettyDate(p.DateNaissance), sF, mut, left, y);
                            y += 16;
                        }
                        y += 16;
                        g.DrawString("Ce document est une impression à deux volets : il ne constitue pas une", sF, mut, left, y); y += 13;
                        g.DrawString("ordonnance sécurisée au sens réglementaire (pas de numérotation ni de", sF, mut, left, y); y += 13;
                        g.DrawString("mentions pré-imprimées de sécurité). La conformité réglementaire de", sF, mut, left, y); y += 13;
                        g.DrawString("l'ordonnance reste à la charge du praticien.", sF, mut, left, y); y += 13;
                        g.DrawString("La partie 2 ne comporte volontairement aucun détail de prescription.", sF, mut, left, y); y += 13;
                    }

                    // pied : signature
                    y = Math.Max(y + 26, e.PageBounds.Height - 150);
                    g.DrawLine(pen, W - 320, y, W - 60, y);
                    g.DrawString("Signature et cachet" + (who.Length > 0 ? " : " + who : ""), sF, mut, W - 320, y + 5);

                    if (!string.IsNullOrEmpty(rx.Notes))
                        g.DrawString("Notes : " + rx.Notes, sF, mut, left, e.PageBounds.Height - 70);

                    g.DrawString("Ordonnance rédigée en rédaction libre sous la responsabilité du praticien - ToothVibe (AGPL-3.0)",
                        sF, mut, left, e.PageBounds.Height - 50);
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
    // Impression d'un bon de commande de travail pour laboratoire.
    // Fiche de traconabilite : champs saisis par l'utilisateur, aucune
    // declaration de conformite generee par ToothVibe.
    // ------------------------------------------------------------------
    public static class LabOrderPrinter
    {
        public static void Print(IWin32Window owner, LabOrder o)
        {
            Patient p = Store.GetPatient(o.PatientId);
            PrintDocument pd = new PrintDocument();
            pd.DefaultPageSettings.Margins = new Margins(50, 45, 50, 45);
            pd.PrintPage += delegate(object sender, PrintPageEventArgs e)
            {
                Graphics g = e.Graphics;
                float W = e.PageBounds.Width;
                float left = 50, y = 45;
                using (Font hF = new Font("Segoe UI", 14f, FontStyle.Bold))
                using (Font bF = new Font("Segoe UI", 10f))
                using (Font sF = new Font("Segoe UI", 8.5f))
                using (SolidBrush dark = new SolidBrush(Color.FromArgb(15, 23, 42)))
                using (SolidBrush mut = new SolidBrush(Color.FromArgb(100, 116, 139)))
                using (Pen pen = new Pen(Color.FromArgb(203, 213, 225)))
                {
                    Settings s = Store.Data.Settings;
                    g.DrawString(s.RaisonSociale, hF, dark, left, y);
                    y += 26;
                    g.DrawString((s.Adresse + "   -   " + s.Telephone).Trim(), sF, mut, left, y);
                    y += 14;

                    string num = "BON DE TRAVAIL " + o.Number;
                    SizeF nsz = g.MeasureString(num, hF);
                    g.DrawString(num, hF, dark, W - 50 - nsz.Width, y - 20);
                    y += 20;
                    g.DrawString("Laboratoire : " + o.LabName, bF, dark, W - 50 - g.MeasureString("Laboratoire : " + o.LabName, bF).Width, y);
                    y += 24;

                    g.DrawLine(pen, left, y, W - 50, y);
                    y += 12;
                    string patientLine = p != null ? (p.FullName() + "  (dossier n° " + p.NumeroDossier + ")") : "Patient effacé (RGPD)";
                    g.DrawString("Patient : " + patientLine, bF, dark, left, y); y += 18;
                    Draw(g, ref y, "Type de travail", o.WorkType, bF, mut, left);
                    Draw(g, ref y, "Dents", o.Teeth, bF, mut, left);
                    Draw(g, ref y, "Teinte", o.Shade, bF, mut, left);
                    Draw(g, ref y, "Matériau", o.Material, bF, mut, left);
                    Draw(g, ref y, "Empreinte remise", o.Impression, bF, mut, left);
                    Draw(g, ref y, "Date d'envoi", o.SentAt, bF, mut, left);
                    Draw(g, ref y, "Essayage prévu", o.TryDate, bF, mut, left);
                    Draw(g, ref y, "Livraison prévue", o.DueDate, bF, mut, left);
                    y += 8;
                    if (!string.IsNullOrEmpty(o.Instructions))
                    {
                        g.DrawString("Instructions :", sF, mut, left, y);
                        y += 14;
                        foreach (string para in o.Instructions.Replace("\r", "").Split('\n'))
                        {
                            g.DrawString(para, bF, dark, left + 10, y);
                            y += 15;
                            if (y > e.PageBounds.Height - 160) { e.HasMorePages = true; return; }
                        }
                    }

                    y = Math.Max(y + 20, e.PageBounds.Height - 150);
                    g.DrawLine(pen, left, y, W - 50, y);
                    y += 10;
                    g.DrawString("Fiche de traçabilité des dispositifs sur mesure : champs saisis par le cabinet.", sF, mut, left, y);
                    y += 13;
                    g.DrawString("ToothVibe ne génère aucune déclaration de conformité.", sF, mut, left, y);
                    y += 22;
                    g.DrawLine(pen, W - 320, y, W - 50, y);
                    g.DrawString("Signature / cachet", sF, mut, W - 320, y + 5);
                }
            };
            PrintPreviewDialog preview = new PrintPreviewDialog();
            preview.Width = 900;
            preview.Height = 750;
            preview.Document = pd;
            try { preview.ShowDialog(owner); }
            catch (Exception ex) { Ui.Error(owner, "Impression impossible : " + ex.Message); }
        }

        private static void Draw(Graphics g, ref float y, string label, string value, Font bF, SolidBrush mut, float left)
        {
            if (string.IsNullOrEmpty(value)) return;
            g.DrawString(label + " : ", bF, mut, left, y);
            g.DrawString(value, bF, mut, left + 120, y);
            y += 17;
        }
    }
}
