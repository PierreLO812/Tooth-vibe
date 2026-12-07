// A6 : plans de traitement. Depuis un devis accepte : sequencage des
// lignes en seances, planification des seances vers l'agenda (RDV lies
// par SessionNo), suivi du statut par ligne (propose / accepte /
// planifie / realise) et passage des actes realises vers la facturation.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace ToothVibe
{
    public class PlanSessionsForm : TvForm
    {
        private Quote _quote;
        private Patient _patient;
        private ComboBox _praticien, _type;
        private DateTimePicker _start;
        private ComboBox _hour;
        private TableLayoutPanel _table;
        private List<QuoteLine> _lines = new List<QuoteLine>();
        private List<NumericUpDown> _sessionInputs = new List<NumericUpDown>();
        private List<PraticienInfo> _praticiens = new List<PraticienInfo>();

        public PlanSessionsForm(Quote q)
        {
            _quote = q;
            _patient = Store.GetPatient(q.PatientId);
            Text = "Planifier les séances - devis " + q.Number;
            Size = new Size(860, 660);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;

            // options de planification
            Panel top = new Panel();
            top.Dock = DockStyle.Top;
            top.Height = 108;
            top.BackColor = Theme.Panel;
            top.Padding = new Padding(14, 8, 14, 0);
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.ColumnCount = 4;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22f));
            t.RowCount = 1;
            _praticiens = Store.Praticiens();
            _praticien = Ui.Combo(); _praticien.Dock = DockStyle.Fill;
            foreach (PraticienInfo u in _praticiens) _praticien.Items.Add(u.DisplayName);
            if (_praticiens.Count > 0) _praticien.SelectedIndex = 0;
            _type = Ui.Combo(); _type.Dock = DockStyle.Fill;
            foreach (ApptType at in Store.Data.ApptTypes) _type.Items.Add(at.Libelle);
            if (_type.Items.Count > 0) _type.SelectedIndex = 0;
            _start = Ui.DatePick(); _start.Dock = DockStyle.Fill;
            _hour = Ui.Combo(); _hour.Dock = DockStyle.Fill;
            for (int h = 8; h <= 18; h++) _hour.Items.Add(h.ToString("00") + ":00");
            _hour.SelectedIndex = 4;   // 12:00
            Label l1 = Ui.Caption("Praticien", false, 8.5f); l1.ForeColor = Theme.Muted; l1.Dock = DockStyle.Bottom;
            Label l2 = Ui.Caption("Type de rendez-vous", false, 8.5f); l2.ForeColor = Theme.Muted; l2.Dock = DockStyle.Bottom;
            Label l3 = Ui.Caption("Première séance le", false, 8.5f); l3.ForeColor = Theme.Muted; l3.Dock = DockStyle.Bottom;
            Label l4 = Ui.Caption("Heure", false, 8.5f); l4.ForeColor = Theme.Muted; l4.Dock = DockStyle.Bottom;
            t.Controls.Add(l1, 0, 0); t.Controls.Add(l2, 1, 0); t.Controls.Add(l3, 2, 0); t.Controls.Add(l4, 3, 0);
            t.Controls.Add(_praticien, 0, 1); t.Controls.Add(_type, 1, 1); t.Controls.Add(_start, 2, 1); t.Controls.Add(_hour, 3, 1);
            top.Controls.Add(t);
            Controls.Add(top);

            Label hint = Ui.Muted("Attribuez un n° de séance (1, 2, 3...) à chaque acte du devis. Les séances sont espacées d'une semaine ; les lignes sans numéro ne sont pas planifiées.");
            hint.Dock = DockStyle.Top;
            hint.Height = 34;
            hint.Padding = new Padding(14, 4, 14, 0);
            Controls.Add(hint);

            _table = new TableLayoutPanel();
            _table.Dock = DockStyle.Top;
            _table.Height = 330;
            _table.BackColor = Theme.Panel;
            _table.AutoScroll = true;
            _table.ColumnCount = 5;
            _table.Padding = new Padding(14, 6, 14, 8);
            _table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42f));
            _table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12f));
            _table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12f));
            _table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 16f));
            _table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120f));
            _table.RowCount = 1;


            foreach (QuoteLine l in Store.LinesFor(q.Id).OrderBy(x => x.Position).ToList())
            {
                _lines.Add(l);
                int row = _table.RowCount;
                _table.RowCount = row + 1;
                _table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                Label lib = Ui.Caption(l.Libelle + (l.ToothFdi > 0 ? "  (dent " + l.ToothFdi + ")" : ""), false, 9.5f);
                lib.Dock = DockStyle.Fill;
                lib.TextAlign = ContentAlignment.MiddleLeft;
                Label statut = Ui.Caption(LineStatusLabel(l.Statut), false, 9f);
                statut.Dock = DockStyle.Fill;
                statut.ForeColor = Theme.Muted;
                statut.TextAlign = ContentAlignment.MiddleLeft;
                NumericUpDown seance = new NumericUpDown();
                seance.Minimum = 0;
                seance.Maximum = 12;
                seance.Value = l.SessionNo;
                seance.Dock = DockStyle.Fill;
                _sessionInputs.Add(seance);
                Label montant = Ui.Caption(l.TotalHt.ToString("0.00") + " EUR", false, 9f);
                montant.Dock = DockStyle.Fill;
                montant.ForeColor = Theme.Muted;
                montant.TextAlign = ContentAlignment.MiddleLeft;
                FlatButton mark = FlatButton.SecondaryBtn("Marquer réalisé");
                mark.Dock = DockStyle.Fill;
                mark.Height = 26;
                mark.Font = new Font("Segoe UI", 8f);
                mark.Click += delegate
                {
                    try
                    {
                        Store.SetQuoteLineStatut(l, "realise");
                        statut.Text = LineStatusLabel(l.Statut);
                        statut.ForeColor = Theme.Ok;
                    }
                    catch (Exception ex) { Ui.Error(this, ex.Message); }
                };
                _table.Controls.Add(lib, 0, row);
                _table.Controls.Add(statut, 1, row);
                _table.Controls.Add(seance, 2, row);
                _table.Controls.Add(montant, 3, row);
                _table.Controls.Add(mark, 4, row);
            }

            FlowLayoutRow brow = new FlowLayoutRow(this);
            FlatButton closeBtn = FlatButton.SecondaryBtn("Fermer");
            closeBtn.Click += delegate { Close(); };
            FlatButton factBtn = FlatButton.SecondaryBtn("Vers facturation");
            FlatButton planBtn = FlatButton.PrimaryBtn("Planifier les séances");
            factBtn.Click += delegate { CreateInvoiceFromRealized(); };
            planBtn.Click += delegate { Plan(); };
            brow.Controls.Add(closeBtn);
            brow.Controls.Add(factBtn);
            brow.Controls.Add(planBtn);
        }

        public static string LineStatusLabel(string s)
        {
            switch (s)
            {
                case "accepte": return "Accepté";
                case "planifie": return "Planifié";
                case "realise": return "Réalisé";
                default: return "Proposé";
            }
        }

        private void Plan()
        {
            if (_praticiens.Count == 0 || _praticien.SelectedIndex < 0) { Ui.Error(this, "Aucun praticien dans le cabinet."); return; }
            if (Store.Data.ApptTypes.Count == 0 || _type.SelectedIndex < 0) { Ui.Error(this, "Aucun type de rendez-vous configuré."); return; }
            try
            {
                // groupes de seances : numero -> lignes
                Dictionary<int, List<QuoteLine>> groups = new Dictionary<int, List<QuoteLine>>();
                for (int i = 0; i < _lines.Count; i++)
                {
                    int n = (int)_sessionInputs[i].Value;
                    if (n < 1) continue;
                    if (!groups.ContainsKey(n)) groups[n] = new List<QuoteLine>();
                    groups[n].Add(_lines[i]);
                }
                if (groups.Count == 0) { Ui.Error(this, "Attribuez au moins un n° de séance."); return; }

                PraticienInfo praticien = _praticiens[_praticien.SelectedIndex];
                ApptType type = Store.Data.ApptTypes[_type.SelectedIndex];
                DateTime baseDate = _start.Value.Date;
                DateTime firstHour = DateTime.ParseExact((string)_hour.SelectedItem, "HH:mm",
                    System.Globalization.CultureInfo.InvariantCulture);
                baseDate = baseDate.AddHours(firstHour.Hour).AddMinutes(firstHour.Minute);

                int created = 0;
                foreach (KeyValuePair<int, List<QuoteLine>> kv in groups.OrderBy(x => x.Key))
                {
                    int duree = 0;
                    foreach (QuoteLine l in kv.Value)
                    {
                        CatalogActe ca = l.Libelle != null ? Store.GetCatalogActeByName(l.Libelle) : null;
                        duree += ca != null && ca.DureeMin > 0 ? ca.DureeMin : 30;
                    }
                    if (duree < 15) duree = 30;
                    Appointment a = new Appointment();
                    a.PatientId = _quote.PatientId;
                    a.PraticienId = praticien.Id;
                    a.TypeId = type.Id;
                    a.Start = baseDate.AddDays(7 * (kv.Key - 1)).ToString("yyyy-MM-ddTHH:mm");
                    a.DurationMin = duree;
                    a.SessionNo = kv.Key;
                    a.Notes = "Séance " + kv.Key + " du plan de traitement (devis " + _quote.Number + ")";
                    try
                    {
                        Store.SaveAppointment(a, false, "");
                    }
                    catch (Exception exAppt)
                    {
                        // conflit detecte : la seance suivante est tentee,
                        // le message du conflit est rappele a la fin
                        if (_conflictMsg.Length == 0) _conflictMsg = exAppt.Message;
                        continue;
                    }
                    foreach (QuoteLine l in kv.Value)
                    {
                        if (l.Statut != "realise") Store.SetQuoteLineStatut(l, "planifie");
                        l.SessionNo = kv.Key;
                    }
                    created++;
                }
                Store.Audit("quote.plan", "quote", _quote.Id,
                    "Plan de traitement : " + created + " séance(s) planifiée(s) depuis le devis " + _quote.Number, _quote.PatientId);
                Store.Save();
                if (created > 0) Ui.Notify(created + " séance(s) créée(s) dans l'agenda (une par n° de séance).");
                if (_conflictMsg.Length > 0)
                    Ui.NotifyError("Séance non créée (conflit) : " + _conflictMsg);
                if (created > 0) Close();
            }
            catch (Exception ex) { Ui.Error(this, ex.Message); }
        }

        private string _conflictMsg = "";

        // Passage des actes realises (ou, a defaut, de tout le devis
        // accepte) vers une facture en brouillon.
        private void CreateInvoiceFromRealized()
        {
            try
            {
                List<QuoteLine> source = _lines.FindAll(l => l.Statut == "realise");
                bool partial = true;
                if (source.Count == 0)
                {
                    source = _lines;
                    partial = false;
                }
                if (source.Count == 0) { Ui.Error(this, "Aucune ligne à facturer."); return; }
                Invoice inv = new Invoice();
                inv.PatientId = _quote.PatientId;
                inv.QuoteId = _quote.Id;
                inv.Notes = "Devis " + _quote.Number + (partial ? " - actes réalisés" : "");
                List<InvoiceLine> lines = new List<InvoiceLine>();
                foreach (QuoteLine l in source)
                {
                    InvoiceLine il = new InvoiceLine();
                    il.Libelle = l.Libelle;
                    il.ToothFdi = l.ToothFdi;
                    il.Qte = l.Qte;
                    il.PrixUnitaireHt = l.PrixUnitaireHt;
                    il.TvaTaux = l.TvaTaux;
                    il.QuoteLineId = l.Id;
                    lines.Add(il);
                }
                Store.SaveInvoiceDraft(inv, lines);
                Ui.Notify("Brouillon de facture créé" + (partial ? " (actes réalisés)" : "") + " - à émettre depuis Facturation.");
                Close();
            }
            catch (Exception ex) { Ui.Error(this, ex.Message); }
        }
    }
}
