// A10 : tableau de bord et statistiques. Acces stats.read (praticien et
// admin ; l'assistante ne voit pas les chiffres du cabinet sauf reglage
// admin). Graphiques GDI+ maison, export CSV, impression. Aucune donnee
// envoyee ailleurs : tout se calcule localement.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace ToothVibe
{
    public class StatsPage : Panel
    {
        private ComboBox _period;
        private Panel _kpiPanel;
        private ComboBox _chart;
        private List<string> _chartLabels = new List<string>();
        private List<double> _chartValues = new List<double>();

        public StatsPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;
            Padding = new Padding(16);

            Panel head = new Panel();
            head.Dock = DockStyle.Top;
            head.Height = 52;
            Controls.Add(head);
            Label title = Ui.Caption("Tableau de bord", true, 16);
            title.Location = new Point(0, 4);
            head.Controls.Add(title);

            Label pl = Ui.Caption("Période : ", false, 9f);
            pl.Dock = DockStyle.Right;
            pl.Width = 80;
            pl.TextAlign = ContentAlignment.MiddleRight;
            head.Controls.Add(pl);
            _period = Ui.Combo();
            _period.Dock = DockStyle.Right;
            _period.Width = 160;
            _period.Items.Add("Ce mois");
            _period.Items.Add("Cette année");
            _period.Items.Add("Année précédente");
            _period.Items.Add("Tout l'historique");
            _period.SelectedIndex = 1;
            _period.SelectedIndexChanged += delegate { RefreshAll(); };
            head.Controls.Add(_period);

            _kpiPanel = new Panel();
            _kpiPanel.Dock = DockStyle.Top;
            _kpiPanel.Height = 120;
            _kpiPanel.BackColor = Theme.Bg;
            Controls.Add(_kpiPanel);

            Panel chartBar = new Panel();
            chartBar.Dock = DockStyle.Top;
            chartBar.Height = 44;
            Label cl = Ui.Caption("Graphique : ", false, 9f);
            cl.Dock = DockStyle.Left;
            cl.Width = 80;
            cl.TextAlign = ContentAlignment.MiddleRight;
            chartBar.Controls.Add(cl);
            _chart = Ui.Combo();
            _chart.Dock = DockStyle.Left;
            _chart.Width = 220;
            _chart.Items.Add("CA encaissé (cabinet)");
            _chart.Items.Add("Rendez-vous par praticien");
            _chart.Items.Add("Répartition des actes facturés");
            _chart.SelectedIndex = 0;
            _chart.SelectedIndexChanged += delegate { RefreshAll(); };
            chartBar.Controls.Add(_chart);
            FlatButton csv = FlatButton.SecondaryBtn("Export CSV");
            csv.Dock = DockStyle.Left;
            csv.Width = 120;
            csv.Click += delegate { ExportCsv(); };
            chartBar.Controls.Add(csv);
            Controls.Add(chartBar);

            Panel chartPanel = new Panel();
            chartPanel.Dock = DockStyle.Fill;
            chartPanel.BackColor = Theme.Panel;
            chartPanel.Padding = new Padding(16);
            chartPanel.Paint += DrawChart;
            Controls.Add(chartPanel);
            chartPanel.BringToFront();

            RefreshAll();
        }

        private DateTime FromDate()
        {
            DateTime now = DateTime.Now;
            switch (_period.SelectedIndex)
            {
                case 0: return new DateTime(now.Year, now.Month, 1);
                case 2: return new DateTime(now.Year - 1, 1, 1);
                case 3: return DateTime.MinValue;
                default: return new DateTime(now.Year, 1, 1);
            }
        }

        private DateTime ToDate()
        {
            DateTime now = DateTime.Now;
            switch (_period.SelectedIndex)
            {
                case 0: return new DateTime(now.Year, now.Month, 1).AddMonths(1);
                case 2: return new DateTime(now.Year, 1, 1);
                case 3: return DateTime.MaxValue;
                default: return new DateTime(now.Year + 1, 1, 1);
            }
        }

        private bool InPeriod(string dateStr)
        {
            DateTime d;
            if (!DateTime.TryParse(dateStr, out d)) return false;
            return d >= FromDate() && d < ToDate();
        }

        private void RefreshAll()
        {
            _kpiPanel.Controls.Clear();
            _kpiX = 8;

            // CA facture / encaisse / a encaisser sur la periode
            double caFacture = 0, caEncaisse = 0, aEncaisser = 0;
            foreach (Invoice i in (Store.Data.Invoices ?? new List<Invoice>()))
            {
                if (i.Number.Length == 0 || !InPeriod(i.Date)) continue;
                caFacture += i.TotalTtc;
                double due = Store.InvoiceDue(i);
                aEncaisser += due;
            }
            foreach (Payment p in (Store.Data.Payments ?? new List<Payment>()))
            {
                if (p.Voided || !InPeriod(p.Date)) continue;
                caEncaisse += p.Montant;
            }

            int nbFactures = (Store.Data.Invoices ?? new List<Invoice>()).Count(i => i.Number.Length > 0 && InPeriod(i.Date));
            int nbPatients = (Store.Data.Patients ?? new List<Patient>()).Count(p => !p.Deleted && InPeriod(p.CreatedAt));
            double panier = nbFactures > 0 ? QuoteMath.Round2(caFacture / nbFactures) : 0;

            // devis : taux de conversion
            int devisProposes = 0, devisAcceptes = 0;
            foreach (Quote q in (Store.Data.Quotes ?? new List<Quote>()))
            {
                if (!InPeriod(q.CreatedAt)) continue;
                devisProposes++;
                if (q.Status == "accepte") devisAcceptes++;
            }
            double conversion = devisProposes > 0 ? Math.Round(devisAcceptes * 100.0 / devisProposes) : 0;

            // rendez-vous : taux d'absence
            int rdvTotal = 0, rdvAbsents = 0;
            foreach (Appointment a in (Store.Data.Appointments ?? new List<Appointment>()))
            {
                if (!InPeriod(a.Start)) continue;
                if (!a.Active && a.Status != "annule") { rdvTotal++; rdvAbsents++; }
                else if (a.Active) rdvTotal++;
            }
            double absence = rdvTotal > 0 ? Math.Round(rdvAbsents * 100.0 / rdvTotal) : 0;

            // tresorerie : echeances a venir (30 jours)
            double echeances = 0;
            foreach (PayPlanEntry e in (Store.Data.PayPlan ?? new List<PayPlanEntry>()))
            {
                DateTime dd;
                if (!e.Regle && DateTime.TryParse(e.DueDate, out dd) && dd >= DateTime.Today && dd < DateTime.Today.AddDays(30))
                    echeances += e.Montant;
            }

            AddKpi("CA facturé", caFacture.ToString("0.00") + " EUR");
            AddKpi("CA encaissé", caEncaisse.ToString("0.00") + " EUR");
            AddKpi("Reste à encaisser", aEncaisser.ToString("0.00") + " EUR");
            AddKpi("Panier moyen", panier.ToString("0.00") + " EUR");
            AddKpi("Factures", nbFactures.ToString());
            AddKpi("Nouveaux patients", nbPatients.ToString());
            AddKpi("Devis acceptés", conversion.ToString("0") + " %");
            AddKpi("Absence RDV", absence.ToString("0") + " %");
            AddKpi("Échéances 30 j", echeances.ToString("0.00") + " EUR");

            BuildChartData();
            Invalidate(true);
        }

        private int _kpiX = 8;
        private void AddKpi(string label, string value)
        {
            Panel card = new Panel();
            card.Size = new Size(150, 96);
            card.Location = new Point(_kpiX, 12);
            card.BackColor = Theme.Panel;
            card.BorderStyle = BorderStyle.FixedSingle;
            Label v = Ui.Caption(value, true, 13f);
            v.Dock = DockStyle.Top;
            v.Height = 40;
            v.TextAlign = ContentAlignment.MiddleCenter;
            v.ForeColor = Theme.Primary;
            Label l = Ui.Caption(label, false, 8.5f);
            l.Dock = DockStyle.Fill;
            l.ForeColor = Theme.Muted;
            l.TextAlign = ContentAlignment.MiddleCenter;
            card.Controls.Add(l);
            card.Controls.Add(v);
            _kpiPanel.Controls.Add(card);
            _kpiX += 158;
        }

        private void BuildChartData()
        {
            _chartLabels.Clear();
            _chartValues.Clear();
            if (_chart.SelectedIndex == 2)
            {
                Dictionary<string, double> perAct = new Dictionary<string, double>();
                foreach (InvoiceLine l in (Store.Data.InvoiceLines ?? new List<InvoiceLine>()))
                {
                    Invoice inv = (Store.Data.Invoices ?? new List<Invoice>()).FirstOrDefault(i => i.Id == l.InvoiceId);
                    if (inv == null || inv.Number.Length == 0 || !InPeriod(inv.Date)) continue;
                    string key = l.Libelle.Length > 0 ? l.Libelle : "(sans libellé)";
                    if (key.Length > 28) key = key.Substring(0, 28) + "...";
                    if (!perAct.ContainsKey(key)) perAct[key] = 0;
                    perAct[key] += l.TotalHt;
                }
                foreach (KeyValuePair<string, double> kv in perAct.OrderByDescending(x => x.Value).Take(10))
                {
                    _chartLabels.Add(kv.Key);
                    _chartValues.Add(kv.Value);
                }
                return;
            }
            if (_chart.SelectedIndex == 1)
            {
                foreach (PraticienInfo u in Store.Praticiens())
                {
                    int count = (Store.Data.Appointments ?? new List<Appointment>())
                        .Count(a => a.PraticienId == u.Id && a.Active && InPeriod(a.Start));
                    _chartLabels.Add(u.DisplayName);
                    _chartValues.Add(count);
                }
                return;
            }
            // CA encaisse du cabinet : les encaissements ne sont pas lies a un
            // praticien, aucune attribution indirecte (qui serait inexacte).
            double total = 0;
            foreach (Payment p in (Store.Data.Payments ?? new List<Payment>()))
                if (!p.Voided && InPeriod(p.Date)) total += p.Montant;
            _chartLabels.Add("CA encaissé (cabinet)");
            _chartValues.Add(total);
        }

        // Graphique a barres maison (GDI+), aucune bibliotheque.
        private void DrawChart(object sender, PaintEventArgs e)
        {
            Panel p = sender as Panel;
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Theme.Panel);
            if (_chartLabels.Count == 0)
            {
                TextRenderer.DrawText(g, "Aucune donnée sur la période.", new Font("Segoe UI", 10f),
                    new Rectangle(0, 0, p.Width, p.Height), Theme.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }
            double max = 0;
            foreach (double v in _chartValues) if (v > max) max = v;
            if (max <= 0) max = 1;
            int left = 170;
            int bottom = p.Height - 46;
            int top = 26;
            int w = Math.Max(60, (p.Width - left - 40) / _chartLabels.Count);
            using (Font bF = new Font("Segoe UI", 9f))
            using (Font sF = new Font("Segoe UI", 8f))
            using (SolidBrush dark = new SolidBrush(Theme.Text))
            using (SolidBrush mut = new SolidBrush(Theme.Muted))
            using (SolidBrush bar = new SolidBrush(Theme.Primary))
            using (SolidBrush barAlt = new SolidBrush(Theme.Accent))
            using (Pen grid = new Pen(Color.FromArgb(226, 232, 240)))
            {
                // grille horizontale
                for (int i = 0; i <= 4; i++)
                {
                    int y = top + (bottom - top) * i / 4;
                    g.DrawLine(grid, left - 8, y, p.Width - 20, y);
                    double val = max * (4 - i) / 4;
                    TextRenderer.DrawText(g, val >= 1000 ? (val / 1000).ToString("0.#") + "k" : val.ToString("0"),
                        sF, new Rectangle(40, y - 8, left - 52, 16), Theme.Muted,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
                }
                for (int i = 0; i < _chartLabels.Count; i++)
                {
                    double v = _chartValues[i];
                    int h = (int)Math.Round((bottom - top) * v / max);
                    if (h < 2) h = 2;
                    Rectangle r = new Rectangle(left + i * w + 6, bottom - h, w - 14, h);
                    using (System.Drawing.Drawing2D.GraphicsPath path = Ui.RoundPath(r, 4))
                        g.FillPath(i % 2 == 0 ? bar : barAlt, path);
                    TextRenderer.DrawText(g, v >= 1000 ? (v / 1000).ToString("0.#") + "k" : v.ToString("0"),
                        sF, new Rectangle(r.X - 10, r.Y - 18, r.Width + 20, 14), Theme.Text,
                        TextFormatFlags.HorizontalCenter);
                    TextRenderer.DrawText(g, _chartLabels[i], sF,
                        new Rectangle(left + i * w - 10, bottom + 8, w + 20, 30), Theme.Muted,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
                }
            }
        }

        private void ExportCsv()
        {
            SaveFileDialog dlg = new SaveFileDialog();
            dlg.Filter = "Fichier CSV|*.csv";
            dlg.FileName = "statistiques-toothvibe.csv";
            if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("indicateur;valeur");
            double caFacture = 0, caEncaisse = 0;
            foreach (Invoice i in (Store.Data.Invoices ?? new List<Invoice>()))
                if (i.Number.Length > 0 && InPeriod(i.Date)) caFacture += i.TotalTtc;
            foreach (Payment pay in (Store.Data.Payments ?? new List<Payment>()))
                if (!pay.Voided && InPeriod(pay.Date)) caEncaisse += pay.Montant;
            sb.AppendLine("ca_facture_eur;" + caFacture.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
            sb.AppendLine("ca_encaisse_eur;" + caEncaisse.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
            sb.AppendLine("reste_a_encaisser_eur;" + QuoteMath.Round2(caFacture - caEncaisse).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
            int nbFact = (Store.Data.Invoices ?? new List<Invoice>()).Count(i => i.Number.Length > 0 && InPeriod(i.Date));
            sb.AppendLine("factures;" + nbFact);
            if (nbFact > 0)
                sb.AppendLine("panier_moyen_eur;" + QuoteMath.Round2(caFacture / nbFact).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture));
            try { File.WriteAllText(dlg.FileName, sb.ToString(), Encoding.UTF8); Ui.Notify("Statistiques exportées : " + dlg.FileName); }
            catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
        }
    }
}
