// Agenda : page principale (barre d'outils, mini-calendrier, volet
// Aujourd'hui), fiche de rendez-vous, liste d'attente, recherche de creneau,
// parametrage (types/salles/horaires/fermetures), impression et export .ics.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace ToothVibe
{
    // ------------------------------------------------------------------
    // Page Agenda.
    // ------------------------------------------------------------------
    public class AgendaPage : Panel
    {
        private AgendaGrid _grid;
        private MonthCalendar _cal;
        private ComboBox _view, _group, _zoom, _praticien;
        private CheckBox _hideNames;
        private Label _roBanner;
        private Timer _refreshTimer = new Timer();
        private Panel _todayPanel;

        public AgendaPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;

            _grid = new AgendaGrid();
            _grid.View = Store.Data.Settings.AgendaDefaultView;
            _grid.HideNames = Store.Data.Settings.AgendaHideNames;
            _grid.DataChanged += delegate { RefreshTodayPanel(); };
            _grid.RequestNew += delegate(DateTime slot, string resId) { OpenNewAppt(slot, resId); };
            _grid.RequestOpen += delegate(Appointment a) { OpenAppt(a); };

            _todayPanel = new Panel();
            _todayPanel.Dock = DockStyle.Bottom;
            _todayPanel.Height = 132;
            _todayPanel.BackColor = Theme.Panel;
            _todayPanel.AutoScroll = true;

            Controls.Add(_grid);
            Controls.Add(_todayPanel);

            // bandeau lecture seule multi-poste
            _roBanner = new Label();
            _roBanner.Dock = DockStyle.Top;
            _roBanner.Height = 0;
            _roBanner.Visible = false;
            _roBanner.BackColor = Color.FromArgb(254, 249, 231);
            _roBanner.ForeColor = Color.FromArgb(146, 64, 14);
            _roBanner.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _roBanner.TextAlign = ContentAlignment.MiddleLeft;
            _roBanner.Padding = new Padding(16, 0, 16, 0);
            Controls.Add(_roBanner);

            Panel head = new Panel();
            head.Dock = DockStyle.Top;
            head.Height = 52;
            head.BackColor = Theme.Bg;
            Controls.Add(head);

            int x = 8;
            FlatButton today = FlatButton.SecondaryBtn("Aujourd'hui");
            today.Location = new Point(x, 10); today.Height = 30;
            today.Click += delegate { _grid.AnchorDate = DateTime.Today; SyncCalendar(); _grid.Invalidate(); RefreshTodayPanel(); };
            head.Controls.Add(today); x += today.Width + 4;

            FlatButton prev = FlatButton.GhostBtn("<");
            prev.Location = new Point(x, 10); prev.Width = 34; prev.Height = 30;
            prev.Click += delegate { MoveAnchor(-1); };
            head.Controls.Add(prev); x += 38;
            FlatButton next = FlatButton.GhostBtn(">");
            next.Location = new Point(x, 10); next.Width = 34; next.Height = 30;
            next.Click += delegate { MoveAnchor(1); };
            head.Controls.Add(next); x += 38;

            _view = Ui.Combo();
            _view.Items.Add("Jour"); _view.Items.Add("Semaine"); _view.Items.Add("Mois");
            _view.SelectedIndex = _grid.View == "jour" ? 0 : (_grid.View == "mois" ? 2 : 1);
            _view.Location = new Point(x, 11); _view.Width = 96; _view.DropDownStyle = ComboBoxStyle.DropDownList;
            _view.SelectedIndexChanged += delegate
            {
                _grid.View = new string[] { "jour", "semaine", "mois" }[_view.SelectedIndex];
                _grid.Invalidate();
            };
            head.Controls.Add(_view); x += 102;

            _group = Ui.Combo();
            _group.Items.Add("Par praticien"); _group.Items.Add("Par salle");
            _group.SelectedIndex = 0;
            _group.Location = new Point(x, 11); _group.Width = 110;
            _group.SelectedIndexChanged += delegate
            {
                _grid.GroupBy = _group.SelectedIndex == 1 ? "salle" : "praticien";
                _grid.Invalidate();
            };
            head.Controls.Add(_group); x += 116;

            _praticien = Ui.Combo();
            _praticien.Items.Add("Tous les praticiens");
            foreach (PraticienInfo p in Store.Praticiens()) _praticien.Items.Add(p.DisplayName);
            _praticien.SelectedIndex = 0;
            _praticien.Location = new Point(x, 11); _praticien.Width = 150;
            _praticien.SelectedIndexChanged += delegate
            {
                int i = Math.Max(0, _praticien.SelectedIndex);
                _grid.PraticienFilter = i == 0 ? "" : Store.Praticiens()[i - 1].Id;
                _grid.Invalidate();
            };
            head.Controls.Add(_praticien); x += 156;

            _zoom = Ui.Combo();
            _zoom.Items.Add("Zoom 100 %"); _zoom.Items.Add("Zoom 150 %"); _zoom.Items.Add("Zoom 200 %"); _zoom.Items.Add("Zoom 300 %");
            _zoom.SelectedIndex = 0;
            _zoom.Location = new Point(x, 11); _zoom.Width = 100;
            _zoom.SelectedIndexChanged += delegate
            {
                _grid.Zoom = new float[] { 1.0f, 1.5f, 2.0f, 3.0f }[_zoom.SelectedIndex];
                _grid.Invalidate();
            };
            head.Controls.Add(_zoom); x += 106;

            _hideNames = new CheckBox();
            _hideNames.Text = "Masquer les noms";
            _hideNames.AutoSize = true;
            _hideNames.Location = new Point(x, 15);
            _hideNames.Checked = Store.Data.Settings.AgendaHideNames;
            _hideNames.CheckedChanged += delegate
            {
                _grid.HideNames = _hideNames.Checked;
                _grid.Invalidate();
            };
            head.Controls.Add(_hideNames); x += _hideNames.Width + 10;

            FlatButton newAppt = FlatButton.PrimaryBtn("Nouveau rendez-vous");
            newAppt.Location = new Point(x, 10); newAppt.Height = 30;
            newAppt.Click += delegate { OpenNewAppt(DateTime.Today.AddHours(DateTime.Now.Hour + 1), ""); };
            head.Controls.Add(newAppt); x += newAppt.Width + 4;

            FlatButton waiting = FlatButton.SecondaryBtn("Liste d'attente");
            waiting.Location = new Point(x, 10); waiting.Height = 30;
            waiting.Click += delegate
            {
                using (WaitingListForm f = new WaitingListForm()) f.ShowDialog(FindForm());
                _grid.Invalidate();
            };
            head.Controls.Add(waiting); x += waiting.Width + 4;

            FlatButton slotBtn = FlatButton.SecondaryBtn("Créneau libre");
            slotBtn.Location = new Point(x, 10); slotBtn.Height = 30;
            slotBtn.Click += delegate
            {
                using (FindSlotForm f = new FindSlotForm()) f.ShowDialog(FindForm());
                _grid.Invalidate();
            };
            head.Controls.Add(slotBtn); x += slotBtn.Width + 4;

            FlatButton print = FlatButton.SecondaryBtn("Imprimer");
            print.Location = new Point(x, 10); print.Height = 30;
            print.Click += delegate { AgendaPrinter.Print(FindForm(), _grid); };
            head.Controls.Add(print); x += print.Width + 4;

            FlatButton ics = FlatButton.SecondaryBtn("Export .ics");
            ics.Location = new Point(x, 10); ics.Height = 30;
            ics.Click += delegate { ExportIcs(); };
            head.Controls.Add(ics); x += ics.Width + 4;

            FlatButton cfg = FlatButton.SecondaryBtn("Paramétrer l'agenda");
            cfg.Location = new Point(x, 10); cfg.Height = 30;
            cfg.Visible = Store.Can("agenda.config");
            cfg.Click += delegate
            {
                using (AgendaConfigForm f = new AgendaConfigForm()) f.ShowDialog(FindForm());
                RefreshPraticienCombo();
                _grid.Invalidate();
            };
            head.Controls.Add(cfg); x += cfg.Width + 4;

            FlatButton handover = FlatButton.SecondaryBtn("Demander la main");
            handover.Location = new Point(x, 10); handover.Height = 30;
            handover.Visible = false;
            handover.Click += delegate
            {
                try
                {
                    Store.WriteHandoverRequest();
                    Store.Audit("agenda.handover.request", "cabinet", "", "Demande de passation d'écriture déposée (poste " + Environment.MachineName + ")");
                    Store.Save();
                    Ui.Notify("Demande déposée : le poste qui écrit verra la demande et libérera le verrou. La reprise est automatique.");
                }
                catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
            };
            head.Controls.Add(handover);
            head.Resize += delegate { handover.Location = new Point(head.Width - handover.Width - 8, 10); };

            // mini-calendrier
            _cal = new MonthCalendar();
            _cal.Location = new Point(8, 58);
            _cal.MaxSelectionCount = 1;
            _cal.DateSelected += delegate
            {
                _grid.AnchorDate = _cal.SelectionStart.Date;
                if (_grid.View == "mois") _grid.Invalidate();
                RefreshTodayPanel();
                _grid.Invalidate();
            };
            Controls.Add(_cal);
            _grid.Margin = new Padding(0);
            SyncCalendar();

            // rafraichissement automatique en lecture seule (multi-poste) :
            // surveille l'horodatage du conteneur toutes les 25 s.
            _refreshTimer.Interval = 25000;
            _refreshTimer.Tick += delegate
            {
                if (Store.WritesBlocked)
                {
                    DateTime stamp = Store.ContainerStampUtc();
                    // reprise de la main apres passation
                    string reason;
                    if (!NasLock.IsWriter)
                    {
                        if (NasLock.Acquire(out reason))
                        {
                            Store.WritesBlocked = false;
                            Store.WritesBlockedReason = "";
                            Store.ClearHandoverRequest();
                            UpdateRoBanner();
                            Ui.Notify("Verrou d'écriture récupéré : ce poste écrit maintenant.");
                        }
                    }
                    if (Store.ReloadFromDisk())
                    {
                        _grid.Invalidate();
                        RefreshTodayPanel();
                        RefreshPraticienCombo();
                    }
                }
            };
            _refreshTimer.Start();

            UpdateRoBanner();
            RefreshTodayPanel();
        }

        private void MoveAnchor(int dir)
        {
            if (_grid.View == "jour") _grid.AnchorDate = _grid.AnchorDate.AddDays(dir);
            else if (_grid.View == "semaine") _grid.AnchorDate = _grid.AnchorDate.AddDays(7 * dir);
            else _grid.AnchorDate = _grid.AnchorDate.AddMonths(dir);
            SyncCalendar();
            _grid.Invalidate();
        }

        private void SyncCalendar()
        {
            try { _cal.SetDate(_grid.AnchorDate.Date); } catch { }
        }

        private void RefreshPraticienCombo()
        {
            int sel = Math.Max(0, _praticien.SelectedIndex);
            _praticien.Items.Clear();
            _praticien.Items.Add("Tous les praticiens");
            foreach (PraticienInfo p in Store.Praticiens()) _praticien.Items.Add(p.DisplayName);
            _praticien.SelectedIndex = Math.Min(sel, _praticien.Items.Count - 1);
        }

        private void UpdateRoBanner()
        {
            if (Store.WritesBlocked)
            {
                _roBanner.Visible = true;
                _roBanner.Height = 30;
                _roBanner.Text = "  Lecture seule — " + Store.WritesBlockedReason + ". L'agenda se rafraîchit automatiquement.";
            }
            else
            {
                _roBanner.Visible = false;
                _roBanner.Height = 0;
            }
        }

        // Volet Aujourd'hui : arrivee, salle, soins, termine + attente calculee.
        private void RefreshTodayPanel()
        {
            _todayPanel.Controls.Clear();
            Label title = Ui.Caption("Aujourd'hui - " + DateTime.Today.ToString("dddd dd MMMM", CultureInfo.CurrentCulture), true, 10);
            title.ForeColor = Theme.Primary;
            title.Dock = DockStyle.Top;
            title.Padding = new Padding(12, 6, 12, 2);
            _todayPanel.Controls.Add(title);

            List<Appointment> list = Store.ApptsForDay(DateTime.Today).FindAll(a => a.Active);
            FlowLayoutPanel flow = new FlowLayoutPanel();
            flow.Dock = DockStyle.Fill;
            flow.AutoScroll = true;
            flow.Padding = new Padding(10, 0, 10, 6);
            flow.WrapContents = true;
            _todayPanel.Controls.Add(flow);
            flow.BringToFront();

            if (list.Count == 0)
            {
                Label none = Ui.Muted("Aucun rendez-vous aujourd'hui.");
                flow.Controls.Add(none);
                return;
            }
            foreach (Appointment a in list)
            {
                Patient p = Store.GetPatient(a.PatientId);
                Panel card = new Panel();
                card.BackColor = Color.White;
                card.Padding = new Padding(8);
                card.Margin = new Padding(4);
                card.Size = new Size(232, 64);
                ApptType t = Store.GetApptType(a.TypeId);
                Color c = t != null ? Color.FromArgb(t.Couleur) : Theme.Primary;
                card.Paint += delegate(object s, PaintEventArgs e)
                {
                    e.Graphics.DrawRectangle(new Pen(c, 3), 0, 0, 4, 64);
                };
                Label l1 = Ui.Caption(a.StartDt.ToString("HH:mm") + "  " + (a.Status == "prevu" || a.Status == "confirme" ? "" : StatusLabel(a.Status)), true, 9);
                l1.Location = new Point(10, 4);
                card.Controls.Add(l1);
                Label l2 = Ui.Muted(a.DisplayContact(p) + " - " + Store.ApptTypeLabel(a.TypeId));
                l2.Location = new Point(10, 24);
                l2.Width = 215;
                card.Controls.Add(l2);
                FlatButton b = FlatButton.SecondaryBtn(NextStatusButton(a.Status));
                b.Location = new Point(10, 42);
                b.Height = 22;
                b.Width = 210;
                b.Font = new Font("Segoe UI", 8f);
                b.Click += delegate
                {
                    TryQuickStatus(a);
                    RefreshTodayPanel();
                    _grid.Invalidate();
                };
                card.Controls.Add(b);
                flow.Controls.Add(card);
            }
        }

        internal static string StatusLabel(string s)
        {
            return Store.ApptStatusLabel(s);
        }

        private static string NextStatusButton(string s)
        {
            switch (s)
            {
                case "prevu": return "Marquer arrivé";
                case "confirme": return "Marquer arrivé";
                case "arrive": return "En salle";
                case "en_salle": return "En soins";
                case "en_soins": return "Terminé";
                default: return "Rétablir (prévu)";
            }
        }

        private static string NextStatus(string s)
        {
            switch (s)
            {
                case "prevu": return "arrive";
                case "confirme": return "arrive";
                case "arrive": return "en_salle";
                case "en_salle": return "en_soins";
                case "en_soins": return "termine";
                default: return "prevu";
            }
        }

        private void TryQuickStatus(Appointment a)
        {
            try
            {
                Store.SetApptStatus(a, NextStatus(a.Status), "");
                Ui.Notify("Statut : " + StatusLabel(a.Status));
            }
            catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
        }

        // Annulation avec motif obligatoire (utilisee aussi par la grille).
        public static void AskCancel(IWin32Window owner, Appointment a, Action onChanged)
        {
            TvForm f = new TvForm();
            f.Text = "Annuler / absenter le rendez-vous";
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.MaximizeBox = false; f.MinimizeBox = false;
            f.ShowInTaskbar = false;
            f.Font = new Font("Segoe UI", 9.5f);
            f.BackColor = Theme.Bg;
            f.ClientSize = new Size(460, 260);

            Label l = Ui.Muted("Le rendez-vous reste en base (consultable, statistiques) avec son statut et son motif.");
            l.Dock = DockStyle.Top;
            l.Padding = new Padding(14, 10, 14, 4);
            f.Controls.Add(l);

            ComboBox status = Ui.Combo();
            status.Dock = DockStyle.Top;
            status.Items.Add("Annulé (annulation du cabinet)");
            status.Items.Add("Absent (patient ne s'est pas présenté)");
            status.Items.Add("Excusé (annulé pour raison valable)");
            status.Items.Add("Reporté (replacé ailleurs)");
            status.SelectedIndex = 0;
            f.Controls.Add(status);

            Label l2 = Ui.Muted("Motif (obligatoire, tracé dans le journal)");
            l2.Dock = DockStyle.Top;
            l2.Padding = new Padding(14, 8, 14, 2);
            f.Controls.Add(l2);
            TextBox reason = Ui.Input();
            reason.Dock = DockStyle.Top;
            f.Controls.Add(reason);

            FlowLayoutRow row = new FlowLayoutRow(f);
            FlatButton cancel = FlatButton.SecondaryBtn("Fermer");
            cancel.Click += delegate { f.Close(); };
            row.Controls.Add(cancel);
            FlatButton ok = FlatButton.DangerBtn("Appliquer");
            ok.Click += delegate
            {
                if (reason.Text.Trim().Length == 0) { Ui.Error(f, "Le motif est obligatoire."); return; }
                string key = new string[] { "annule", "absent", "excuse", "reporte" }[status.SelectedIndex];
                try
                {
                    Store.SetApptStatus(a, key, reason.Text.Trim());
                    Ui.Notify("Rendez-vous " + StatusLabel(key) + ".");
                    if (onChanged != null) onChanged();
                    f.Close();
                }
                catch (Exception ex) { Ui.Error(f, ex.Message); }
            };
            row.Controls.Add(ok);
            f.ShowDialog(owner);
        }

        private void OpenNewAppt(DateTime slot, string resId)
        {
            Appointment a = new Appointment();
            a.Start = slot.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
            ApptType t = Store.ApptTypes().FirstOrDefault();
            if (t != null) { a.TypeId = t.Id; a.DurationMin = t.DureeDefautMin; }
            if (resId.Length > 0)
            {
                if (_grid.GroupBy == "salle") a.RoomId = resId;
                else a.PraticienId = resId;
            }
            else
            {
                List<PraticienInfo> pr = Store.Praticiens();
                if (pr.Count > 0) a.PraticienId = pr[0].Id;
            }
            using (ApptDialog d = new ApptDialog(a, true))
            {
                d.ShowDialog(FindForm());
            }
            _grid.Invalidate();
            RefreshTodayPanel();
        }

        private void OpenAppt(Appointment a)
        {
            using (ApptDialog d = new ApptDialog(a, false))
            {
                d.ShowDialog(FindForm());
            }
            _grid.Invalidate();
            RefreshTodayPanel();
        }

        private void ExportIcs()
        {
            DateTime from, to;
            if (_grid.View == "jour") { from = _grid.AnchorDate.Date; to = from; }
            else if (_grid.View == "semaine")
            {
                List<DateTime> days = new List<DateTime>();
                DateTime monday = _grid.AnchorDate.Date.AddDays(-(int)_grid.AnchorDate.DayOfWeek + 1);
                from = monday; to = monday.AddDays(_grid.WeekDays - 1);
            }
            else { from = new DateTime(_grid.AnchorDate.Year, _grid.AnchorDate.Month, 1); to = from.AddMonths(1).AddDays(-1); }
            List<Appointment> appts = Store.ApptsBetween(from, to);
            if (_grid.PraticienFilter.Length > 0)
                appts = appts.FindAll(a => a.PraticienId == _grid.PraticienFilter);
            using (SaveFileDialog dlg = new SaveFileDialog())
            {
                dlg.Filter = "Calendrier iCalendar|*.ics";
                dlg.FileName = "ToothVibe-agenda-" + from.ToString("yyyy-MM-dd") + ".ics";
                dlg.Title = "Export .ics (fichier local, sans détail de soins)";
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                File.WriteAllText(dlg.FileName, AgendaIcs.Build(appts, Store.Data.Settings.RaisonSociale), Encoding.UTF8);
                Ui.Notify("Export créé : " + dlg.FileName + "\nImportez-le dans votre calendrier habituel.");
            }
        }
    }

    // ------------------------------------------------------------------
    // Fiche de rendez-vous.
    // ------------------------------------------------------------------
    public class ApptDialog : TvForm
    {
        private Appointment _a;
        private bool _isNew;
        private TextBox _search, _contactName, _contactPhone, _notes;
        private ListBox _results;
        private ComboBox _type, _praticien, _room, _status;
        private DateTimePicker _date;
        private NumericUpDown _hour, _minute, _duration, _recurCount;
        private ComboBox _recur;
        private Label _patientLabel, _conflicts;
        private Patient _patient;
        private ListBox _history;
        private string _statusReason = "";

        public ApptDialog(Appointment a, bool isNew)
        {
            // COPIE DE TRAVAIL : le dialogue ne modifie jamais le rendez-vous
            // stocke. « Fermer » ne change rien ; seul « Enregistrer »
            // applique la copie, sous audit (appt.create/update/move).
            _a = isNew ? a : Store.CloneAppt(a);
            _isNew = isNew;
            _patient = Store.GetPatient(a.PatientId);
            Text = isNew ? "Nouveau rendez-vous" : "Rendez-vous du " + a.StartDt.ToString("dd/MM/yyyy HH:mm");
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            ClientSize = new Size(700, 620);
            AutoScroll = true;

            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.Padding = new Padding(14, 12, 14, 8);
            t.ColumnCount = 2;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52f));
            Controls.Add(t);

            // --- colonne gauche : patient + details ---
            Label pl = Ui.Caption("Patient", true, 10);
            pl.ForeColor = Theme.Primary;
            t.Controls.Add(pl, 0, 0);

            _patientLabel = Ui.Muted(_patient != null ? _patient.FullName() + "  (n° " + _patient.NumeroDossier + ")" : "Aucun patient (contact hors patientèle)");
            t.Controls.Add(_patientLabel, 0, 1);

            _search = Ui.Input();
            Label sl = Ui.Muted("Rechercher un patient (nom, n° dossier, téléphone) :");
            t.Controls.Add(sl, 0, 2);
            t.Controls.Add(_search, 0, 3);
            _search.TextChanged += delegate { SearchPatients(); };
            _search.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; PickSelected(); } };

            _results = new ListBox();
            _results.Height = 88;
            _results.BorderStyle = BorderStyle.FixedSingle;
            _results.Font = new Font("Segoe UI", 9f);
            _results.DoubleClick += delegate { PickSelected(); };
            t.Controls.Add(_results, 0, 4);

            FlowLayoutPanel pbtns = new FlowLayoutPanel();
            pbtns.AutoSize = true;
            pbtns.Margin = new Padding(0);
            FlatButton newPat = FlatButton.SecondaryBtn("Nouveau patient...");
            newPat.Height = 26;
            newPat.Click += delegate
            {
                using (PatientDialog d = new PatientDialog(null))
                {
                    if (d.ShowDialog(this) == DialogResult.OK && d.Saved != null)
                    {
                        _patient = d.Saved;
                        _a.PatientId = _patient.Id;
                        UpdatePatientLabel();
                    }
                }
            };
            pbtns.Controls.Add(newPat);
            FlatButton horsPat = FlatButton.SecondaryBtn("Hors patientèle...");
            horsPat.Height = 26;
            horsPat.Click += delegate
            {
                _patient = null;
                _a.PatientId = "";
                UpdatePatientLabel();
            };
            pbtns.Controls.Add(horsPat);
            t.Controls.Add(pbtns, 0, 5);

            _contactName = Ui.Input();
            _contactPhone = Ui.Input();
            AddField(t, 0, 6, "Nom du contact (hors patientèle)", _contactName);
            AddField(t, 0, 7, "Téléphone du contact", _contactPhone);

            _type = Ui.Combo();
            foreach (ApptType at in Store.ApptTypes()) _type.Items.Add(at.Libelle);
            _type.SelectedIndexChanged += delegate
            {
                ApptType at = Store.ApptTypes()[Math.Max(0, _type.SelectedIndex)];
                if (_isNew) { _duration.Value = at.DureeDefautMin; if (_a.RoomId.Length == 0 && at.RoomIdPref.Length > 0) { _a.RoomId = at.RoomIdPref; SyncRoomCombo(); } }
                RefreshConflicts();
            };
            AddField(t, 0, 8, "Type de rendez-vous", _type);

            _date = Ui.DatePick();
            AddField(t, 0, 9, "Date", _date);

            Panel time = new Panel();
            time.AutoSize = true;
            _hour = new NumericUpDown();
            _hour.Minimum = 0; _hour.Maximum = 23; _hour.Width = 46;
            _minute = new NumericUpDown();
            _minute.Minimum = 0; _minute.Maximum = 59; _minute.Width = 46; _minute.Increment = 5;
            _duration = new NumericUpDown();
            _duration.Minimum = 5; _duration.Maximum = 720; _duration.Width = 56;
            Label h1 = Ui.Muted("h"); h1.AutoSize = true;
            Label h2 = Ui.Muted("Durée (min)");
            time.Controls.Add(new Label()); // placeholder
            FlowLayoutPanel fl = new FlowLayoutPanel();
            fl.AutoSize = true; fl.Margin = new Padding(0);
            fl.Controls.Add(_hour); fl.Controls.Add(Ui.Muted("h")); fl.Controls.Add(_minute);
            fl.Controls.Add(Ui.Muted("     Durée (min)")); fl.Controls.Add(_duration);
            foreach (Control c in new Control[] { _hour, _minute, _duration }) c.TextChanged += delegate { RefreshConflicts(); };
            AddField(t, 0, 10, "Heure", fl);

            // --- colonne droite : praticien, salle, statut, notes, recurrence ---
            Label rl = Ui.Caption("Détails", true, 10);
            rl.ForeColor = Theme.Primary;
            t.Controls.Add(rl, 1, 0);

            _praticien = Ui.Combo();
            foreach (PraticienInfo p in Store.Praticiens()) _praticien.Items.Add(p.DisplayName);
            _praticien.SelectedIndexChanged += delegate { RefreshConflicts(); };
            AddField(t, 1, 1, "Praticien", _praticien);

            _room = Ui.Combo();
            foreach (Room r in Store.Rooms()) _room.Items.Add(r.Nom);
            _room.SelectedIndexChanged += delegate { RefreshConflicts(); };
            AddField(t, 1, 2, "Salle / fauteuil", _room);

            _status = Ui.Combo();
            string[] statuses = new string[] { "prevu", "confirme", "arrive", "en_salle", "en_soins", "termine", "absent", "excuse", "annule", "reporte" };
            foreach (string s in statuses) _status.Items.Add(AgendaPage.StatusLabel(s));
            AddField(t, 1, 3, "Statut", _status);
            _statusReason = _a != null ? _a.CancelReason : "";
            _status.SelectedIndexChanged += delegate
            {
                // motif obligatoire pour annuler / absenter : demande a la
                // selection, verifie aussi par le Store a l'enregistrement.
                string st = statuses[Math.Max(0, _status.SelectedIndex)];
                if (st == "absent" || st == "annule" || st == "excuse" || st == "reporte")
                {
                    if (string.IsNullOrEmpty((_statusReason ?? "").Trim()))
                    {
                        string r = ImagingViewerForm.AskText(this, "Motif obligatoire",
                            "Motif d'annulation / d'absence (tracé dans le journal) :");
                        if (!string.IsNullOrEmpty(r)) _statusReason = r.Trim();
                    }
                }
            };

            _notes = new TextBox();
            _notes.Multiline = true;
            _notes.Height = 56;
            _notes.BorderStyle = BorderStyle.FixedSingle;
            AddField(t, 1, 4, "Notes (jamais de détail de soin : affiché sur les rappels)", _notes);

            if (_isNew)
            {
                _recur = Ui.Combo();
                _recur.Items.Add("Rendez-vous unique");
                _recur.Items.Add("Chaque semaine (même jour)");
                _recur.Items.Add("Tous les N mois (ex : contrôle à 6 mois)");
                _recur.SelectedIndex = 0;
                AddField(t, 1, 5, "Récurrence", _recur);
                _recurCount = new NumericUpDown();
                _recurCount.Minimum = 1; _recurCount.Maximum = 24; _recurCount.Value = 4;
                AddField(t, 1, 6, "Nombre d'occurrences (récurrent)", _recurCount);
            }

            _conflicts = Ui.Muted("");
            _conflicts.ForeColor = Theme.Warn;
            _conflicts.AutoSize = true;
            _conflicts.MaximumSize = new Size(360, 0);
            t.Controls.Add(_conflicts, 1, 7);

            // historique (rendez-vous existant)
            if (!_isNew)
            {
                Label hl = Ui.Muted("Historique des changements (qui, quand) :");
                t.Controls.Add(hl, 1, 8);
                _history = new ListBox();
                _history.Height = 100;
                _history.BorderStyle = BorderStyle.FixedSingle;
                _history.Font = new Font("Segoe UI", 8.5f);
                foreach (ApptChange c in Store.Data.ApptChanges.FindAll(c => c.ApptId == _a.Id).OrderBy(c => c.At))
                {
                    DateTime d;
                    DateTime.TryParse(c.At, out d);
                    _history.Items.Add(d.ToString("dd/MM HH:mm") + "  " + c.UserName + " : " + FieldLabel(c.Field) + " " + c.OldValue + " -> " + c.NewValue);
                }
                if (_history.Items.Count == 0) _history.Items.Add("Aucun changement enregistré.");
                t.Controls.Add(_history, 1, 9);

                FlatButton callNote = FlatButton.SecondaryBtn("Fiche d'appel...");
                callNote.Height = 28;
                callNote.Click += delegate
                {
                    using (CallNoteDialog d = new CallNoteDialog(_a)) d.ShowDialog(this);
                };
                t.Controls.Add(callNote, 1, 10);
            }

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton close = FlatButton.SecondaryBtn("Fermer");
            close.Click += delegate { Close(); };
            row.Controls.Add(close);
            if (!_isNew)
            {
                FlatButton cancelAppt = FlatButton.DangerBtn("Annuler / absent");
                cancelAppt.Click += delegate
                {
                    AgendaPage.AskCancel(this, _a, null);
                    Close();
                };
                row.Controls.Add(cancelAppt);
            }
            FlatButton save = FlatButton.PrimaryBtn("Enregistrer");
            save.Click += delegate { TrySave(); };
            row.Controls.Add(save);

            LoadValues();
        }

        private static string FieldLabel(string f)
        {
            switch (f)
            {
                case "Start": return "date/heure";
                case "RoomId": return "salle";
                case "PraticienId": return "praticien";
                case "DurationMin": return "durée";
                case "Status": return "statut";
                default: return f;
            }
        }

        private void AddField(TableLayoutPanel t, int col, int r, string label, Control c)
        {
            Label l = Ui.Muted(label);
            l.Dock = DockStyle.Fill;
            l.TextAlign = ContentAlignment.MiddleLeft;
            t.Controls.Add(l, col, r);
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            if (c != null)
            {
                c.Dock = DockStyle.Fill;
                c.Margin = new Padding(2, 2, 2, 4);
                t.Controls.Add(c, col, r + 1);
            }
        }

        private void LoadValues()
        {
            ApptType at = Store.GetApptType(_a.TypeId);
            int ti = 0;
            List<ApptType> types = Store.ApptTypes();
            for (int i = 0; i < types.Count; i++) if (types[i].Id == _a.TypeId) ti = i;
            if (types.Count > 0) _type.SelectedIndex = Math.Min(ti, types.Count - 1);
            if (!_isNew) _duration.Value = Math.Max(5, _a.DurationMin);

            List<PraticienInfo> pr = Store.Praticiens();
            int pi = pr.FindIndex(p => p.Id == _a.PraticienId);
            if (pr.Count > 0) _praticien.SelectedIndex = pi < 0 ? 0 : pi;

            SyncRoomCombo();

            int si = Array.IndexOf(new string[] { "prevu", "confirme", "arrive", "en_salle", "en_soins", "termine", "absent", "excuse", "annule", "reporte" }, _a.Status);
            _status.SelectedIndex = si < 0 ? 0 : si;

            DateTime s = _a.StartDt;
            if (s == DateTime.MinValue) s = DateTime.Today.AddHours(9);
            _date.Value = s.Date;
            _hour.Value = s.Hour;
            _minute.Value = s.Minute;
            _notes.Text = _a.Notes;
            _contactName.Text = _a.ContactName;
            _contactPhone.Text = _a.ContactPhone;
            RefreshConflicts();
        }

        private void SyncRoomCombo()
        {
            List<Room> rooms = Store.Rooms();
            int ri = rooms.FindIndex(r => r.Id == _a.RoomId);
            if (_room.Items.Count != rooms.Count)
            {
                _room.Items.Clear();
                foreach (Room r in rooms) _room.Items.Add(r.Nom);
            }
            if (rooms.Count > 0) _room.SelectedIndex = ri < 0 ? 0 : ri;
        }

        private void SearchPatients()
        {
            _results.Items.Clear();
            foreach (Patient p in Store.SearchPatients(_search.Text).Take(8))
                _results.Items.Add(p);
            if (_results.Items.Count > 0) _results.SelectedIndex = 0;
        }

        private void PickSelected()
        {
            Patient p = _results.SelectedItem as Patient;
            if (p == null) return;
            _patient = p;
            _a.PatientId = p.Id;
            _a.ContactName = ""; _a.ContactPhone = "";
            UpdatePatientLabel();
            RefreshConflicts();
        }

        private void UpdatePatientLabel()
        {
            _patientLabel.Text = _patient != null
                ? _patient.FullName() + "  (n° " + _patient.NumeroDossier + ")"
                : "Contact hors patientèle : " + (string.IsNullOrEmpty(_a.ContactName) ? "(nom à saisir)" : _a.ContactName);
        }

        private void Gather()
        {
            List<ApptType> types = Store.ApptTypes();
            if (types.Count > 0 && _type.SelectedIndex >= 0) _a.TypeId = types[_type.SelectedIndex].Id;
            List<PraticienInfo> pr = Store.Praticiens();
            if (pr.Count > 0 && _praticien.SelectedIndex >= 0) _a.PraticienId = pr[_praticien.SelectedIndex].Id;
            List<Room> rooms = Store.Rooms();
            if (rooms.Count > 0 && _room.SelectedIndex >= 0) _a.RoomId = rooms[_room.SelectedIndex].Id;
            _a.Start = _date.Value.Date.AddHours((int)_hour.Value).AddMinutes((int)_minute.Value).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
            _a.DurationMin = (int)_duration.Value;
            _a.Status = new string[] { "prevu", "confirme", "arrive", "en_salle", "en_soins", "termine", "absent", "excuse", "annule", "reporte" }[_status.SelectedIndex];
            _a.CancelReason = (_statusReason ?? "").Trim();
            _a.Notes = _notes.Text.Trim();
            _a.ContactName = _patient == null ? _contactName.Text.Trim() : "";
            _a.ContactPhone = _patient == null ? _contactPhone.Text.Trim() : "";
        }

        private void RefreshConflicts()
        {
            try
            {
                Gather();
            }
            catch { return; }
            if (_a.StartDt == DateTime.MinValue) return;
            List<string> conflicts = Store.CheckApptConflicts(_a);
            _conflicts.Text = conflicts.Count == 0
                ? "Aucun conflit détecté."
                : "Conflits :\n- " + string.Join("\n- ", conflicts.ToArray());
            _conflicts.ForeColor = conflicts.Count == 0 ? Theme.Ok : Theme.Danger;
        }

        private void TrySave()
        {
            Gather();
            if (_a.PatientId.Length == 0 && _a.ContactName.Trim().Length == 0)
            {
                Ui.Error(this, "Indiquez un patient ou un nom de contact hors patientèle.");
                return;
            }
            try
            {
                if (_isNew && _recur != null && _recur.SelectedIndex > 0)
                {
                    RecurrenceRule rule = new RecurrenceRule();
                    if (_recur.SelectedIndex == 1) { rule.Kind = "weekly"; rule.Interval = 1; }
                    else { rule.Kind = "everynmonths"; rule.Interval = 6; }
                    rule.Count = (int)_recurCount.Value;
                    List<DateTime> skipped;
                    List<Appointment> created = Store.CreateSeries(_a, rule, out skipped);
                    Ui.Notify(created.Count + " rendez-vous créés." +
                        (skipped.Count > 0 ? "\n" + skipped.Count + " occurrence(s) sautée(s) (jour férié, fermeture ou conflit) : décalez-les manuellement." : ""));
                }
                else
                {
                    Store.SaveAppointment(_a, false, null);
                    Ui.Notify("Rendez-vous enregistré.");
                }
                Close();
            }
            catch (Exception ex)
            {
                // conflit : derogation proposee aux roles autorises
                if (Store.Can("agenda.override") && Ui.Confirm(this, "Conflit détecté", ex.Message + "\n\nEnregistrer quand même avec dérogation tracée ?", true))
                {
                    OverrideForm f = new OverrideForm(ex.Message, true);
                    if (f.ShowDialog(this) == DialogResult.OK)
                    {
                        try
                        {
                            if (_isNew && _recur != null && _recur.SelectedIndex > 0)
                            {
                                RecurrenceRule rule = new RecurrenceRule();
                                if (_recur.SelectedIndex == 1) { rule.Kind = "weekly"; rule.Interval = 1; }
                                else { rule.Kind = "everynmonths"; rule.Interval = 6; }
                                rule.Count = (int)_recurCount.Value;
                                List<DateTime> skipped;
                                Store.CreateSeries(_a, rule, out skipped, f.Reason);
                            }
                            else
                            {
                                Store.SaveAppointment(_a, true, f.Reason);
                            }
                            Ui.Notify("Enregistré avec dérogation tracée.");
                            Close();
                        }
                        catch (Exception ex2) { Ui.Error(this, ex2.Message); }
                    }
                }
                else
                {
                    Ui.Error(this, ex.Message);
                }
            }
        }
    }

    // ------------------------------------------------------------------
    // Fiche d'appel.
    // ------------------------------------------------------------------
    public class CallNoteDialog : TvForm
    {
        public CallNoteDialog(Appointment a)
        {
            Text = "Fiche d'appel";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            ClientSize = new Size(440, 330);

            Patient p = Store.GetPatient(a.PatientId);
            Label who = Ui.Caption(p != null ? "Appel de " + p.FullName() : "Appel (contact : " + a.ContactName + ")", true, 10);
            who.ForeColor = Theme.Primary;
            who.Dock = DockStyle.Top;
            who.Padding = new Padding(14, 10, 14, 2);
            Controls.Add(who);

            TextBox motif = Ui.Input();
            AddL("Motif de l'appel", motif);
            CheckBox douleur = new CheckBox();
            douleur.Text = "Douleur signalée";
            douleur.AutoSize = true;
            AddL("", douleur);
            TextBox suite = new TextBox();
            suite.Multiline = true; suite.Height = 60; suite.BorderStyle = BorderStyle.FixedSingle;
            AddL("Suite donnée", suite);
            DateTimePicker rappel = Ui.DatePick();
            rappel.ShowCheckBox = true;
            rappel.Checked = false;
            AddL("Rappeler le (facultatif)", rappel);

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton close = FlatButton.SecondaryBtn("Fermer");
            close.Click += delegate { Close(); };
            row.Controls.Add(close);
            FlatButton save = FlatButton.PrimaryBtn("Enregistrer la fiche");
            save.Click += delegate
            {
                CallNote n = new CallNote();
                n.PatientId = a.PatientId;
                n.ApptId = a.Id;
                n.Motif = motif.Text.Trim();
                n.Douleur = douleur.Checked;
                n.Suite = suite.Text.Trim();
                n.RappelLe = rappel.Checked ? rappel.Value.ToString("yyyy-MM-dd") : "";
                try
                {
                    Store.SaveCallNote(n);
                    if (rappel.Checked)
                    {
                        Task t = new Task();
                        t.Title = "Rappeler " + (p != null ? p.FullName() : a.ContactName);
                        t.PatientId = a.PatientId;
                        t.DueDate = n.RappelLe;
                        t.Source = "agenda";
                        Store.SaveTask(t);
                    }
                    Ui.Notify("Fiche d'appel enregistrée.");
                    Close();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            row.Controls.Add(save);
        }

        private void AddL(string label, Control c)
        {
            if (label.Length > 0)
            {
                Label l = Ui.Muted(label);
                l.Dock = DockStyle.Top;
                l.Padding = new Padding(14, 6, 14, 2);
                Controls.Add(l);
            }
            c.Dock = DockStyle.Top;
            if (c is CheckBox) { c.Padding = new Padding(14, 2, 0, 2); }
            c.Margin = new Padding(14, 2, 14, 2);
            Controls.Add(c);
        }
    }

    // ------------------------------------------------------------------
    // Liste d'attente.
    // ------------------------------------------------------------------
    public class WaitingListForm : TvForm
    {
        private DataGridView _grid;

        public WaitingListForm()
        {
            Text = "Liste d'attente";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            ClientSize = new Size(760, 440);

            Label intro = Ui.Muted("Patients souhaitant un créneau plus tôt, urgences. L'ancienneté est calculée en jours. Quand un créneau se libère, proposez-le.");
            intro.Dock = DockStyle.Top;
            intro.Padding = new Padding(14, 10, 14, 2);
            Controls.Add(intro);

            _grid = new DataGridView();
            _grid.Dock = DockStyle.Fill;
            _grid.BackgroundColor = Theme.Panel;
            _grid.BorderStyle = BorderStyle.None;
            _grid.RowHeadersVisible = false;
            _grid.AllowUserToAddRows = false;
            _grid.ReadOnly = true;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _grid.DefaultCellStyle.Font = new Font("Segoe UI", 9f);
            _grid.DefaultCellStyle.SelectionBackColor = Theme.PrimaryLight;
            _grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            _grid.GridColor = Theme.Border;
            _grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Panel;
            _grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
            _grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Panel;
            _grid.EnableHeadersVisualStyles = false;
            _grid.ColumnHeadersHeight = 30;
            _grid.Columns.Add("patient", "Patient");
            _grid.Columns.Add("age", "Ancienneté");
            _grid.Columns.Add("praticien", "Praticien");
            _grid.Columns.Add("duree", "Durée");
            _grid.Columns.Add("note", "Note");
            _grid.Columns["note"].FillWeight = 160;
            Controls.Add(_grid);

            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Dock = DockStyle.Top;
            bar.Height = 44;
            bar.Padding = new Padding(10, 8, 10, 4);
            bar.FlowDirection = FlowDirection.LeftToRight;
            Controls.Add(bar);
            _grid.BringToFront();

            FlatButton add = FlatButton.PrimaryBtn("Ajouter");
            add.Height = 28;
            add.Click += delegate
            {
                using (WaitingEntryDialog d = new WaitingEntryDialog())
                {
                    if (d.ShowDialog(this) == DialogResult.OK) RefreshGrid();
                }
            };
            bar.Controls.Add(add);

            FlatButton propose = FlatButton.SecondaryBtn("Proposer un créneau");
            propose.Height = 28;
            propose.Click += delegate { Propose(); };
            bar.Controls.Add(propose);

            FlatButton remove = FlatButton.DangerBtn("Retirer");
            remove.Height = 28;
            remove.Click += delegate
            {
                if (_grid.SelectedRows.Count == 0) return;
                WaitingEntry w = _grid.SelectedRows[0].Tag as WaitingEntry;
                if (w == null) return;
                if (Ui.Confirm(this, "Retirer de la liste d'attente ?", "L'entrée de " + PatientName(w) + " sera retirée.", true))
                {
                    Store.RemoveWaiting(w);
                    RefreshGrid();
                }
            };
            bar.Controls.Add(remove);

            RefreshGrid();
        }

        private string PatientName(WaitingEntry w)
        {
            Patient p = Store.GetPatient(w.PatientId);
            return p != null ? p.FullName() : "?";
        }

        private void RefreshGrid()
        {
            _grid.Rows.Clear();
            foreach (WaitingEntry w in Store.Data.WaitingList.FindAll(w => w.Status != "conclu"))
            {
                Patient p = Store.GetPatient(w.PatientId);
                DateTime created;
                DateTime.TryParse(w.CreatedAt, out created);
                int days = (int)(DateTime.Now.Date - created.Date).TotalDays;
                User pr = Store.Data.Users.Find(u => u.Id == w.PraticienId);
                int idx = _grid.Rows.Add(PatientName(w) + (w.Urgent ? "  (URGENT)" : ""),
                    days + " j", pr != null ? pr.DisplayName : "-", w.DurationMin + " min", w.Note);
                _grid.Rows[idx].Tag = w;
                if (w.Urgent) _grid.Rows[idx].Cells[0].Style.ForeColor = Theme.Danger;
            }
        }

        private void Propose()
        {
            if (_grid.SelectedRows.Count == 0) { Ui.Notify("Sélectionnez d'abord une entrée."); return; }
            WaitingEntry w = _grid.SelectedRows[0].Tag as WaitingEntry;
            if (w == null) return;
            List<string> pids = new List<string>();
            if (w.PraticienId.Length > 0) pids.Add(w.PraticienId);
            List<FreeSlot> slots = Store.FindFreeSlots(w.DurationMin, pids, DateTime.Today, DateTime.Today.AddDays(30), 12);
            if (slots.Count == 0) { Ui.Info(this, "Aucun créneau libre trouvé dans les 30 prochains jours pour cette durée."); return; }
            TvForm f = new TvForm();
            f.Text = "Créneaux libres proposables";
            f.StartPosition = FormStartPosition.CenterParent;
            f.ShowInTaskbar = false;
            f.Font = new Font("Segoe UI", 9.5f);
            f.BackColor = Theme.Bg;
            f.ClientSize = new Size(420, 330);
            ListBox list = new ListBox();
            list.Dock = DockStyle.Fill;
            list.BorderStyle = BorderStyle.FixedSingle;
            foreach (FreeSlot s in slots)
            {
                User pr = Store.Data.Users.Find(u => u.Id == s.PraticienId);
                list.Items.Add(s.Date.ToString("ddd dd/MM") + " à " + (s.StartMin / 60).ToString("00") + ":" + (s.StartMin % 60).ToString("00") +
                    (pr != null ? " avec " + pr.DisplayName : ""));
            }
            list.SelectedIndex = 0;
            f.Controls.Add(list);
            FlowLayoutRow row = new FlowLayoutRow(f);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.Close(); };
            row.Controls.Add(cancel);
            FlatButton ok = FlatButton.PrimaryBtn("Placer le rendez-vous");
            ok.Click += delegate
            {
                try
                {
                    Store.ProposeWaiting(w, slots[list.SelectedIndex]);
                    Ui.Notify("Rendez-vous créé depuis la liste d'attente.");
                    f.Close();
                    RefreshGrid();
                }
                catch (Exception ex) { Ui.Error(f, ex.Message); }
            };
            row.Controls.Add(ok);
            f.ShowDialog(this);
        }
    }

    public class WaitingEntryDialog : TvForm
    {
        public WaitingEntry Saved;

        public WaitingEntryDialog()
        {
            Text = "Nouvelle entrée en liste d'attente";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            ClientSize = new Size(440, 300);

            ComboBox patient = Ui.Combo();
            patient.DropDownStyle = ComboBoxStyle.DropDown;
            foreach (Patient p in Store.Patients().Take(300)) patient.Items.Add(p.FullName() + "  (n° " + p.NumeroDossier + ")");
            if (patient.Items.Count > 0) patient.SelectedIndex = 0;
            AddL("Patient", patient);

            ComboBox praticien = Ui.Combo();
            praticien.Items.Add("Tous");
            foreach (PraticienInfo p in Store.Praticiens()) praticien.Items.Add(p.DisplayName);
            praticien.SelectedIndex = 0;
            AddL("Praticien souhaité", praticien);

            NumericUpDown duree = new NumericUpDown();
            duree.Minimum = 5; duree.Maximum = 240; duree.Value = 30;
            AddL("Durée souhaitée (min)", duree);

            CheckBox urgent = new CheckBox();
            urgent.Text = "Urgent";
            urgent.AutoSize = true;
            AddL("", urgent);

            TextBox note = Ui.Input();
            AddL("Note (facultatif)", note);

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { Close(); };
            row.Controls.Add(cancel);
            FlatButton ok = FlatButton.PrimaryBtn("Ajouter");
            ok.Click += delegate
            {
                int pi = Math.Max(0, patient.SelectedIndex);
                List<Patient> patients = Store.Patients().Take(300).ToList();
                if (patients.Count == 0) { Ui.Error(this, "Créez d'abord un patient."); return; }
                WaitingEntry w = new WaitingEntry();
                w.PatientId = patients[pi].Id;
                w.PraticienId = praticien.SelectedIndex == 0 ? "" : Store.Praticiens()[praticien.SelectedIndex - 1].Id;
                w.DurationMin = (int)duree.Value;
                w.Urgent = urgent.Checked;
                w.Note = note.Text.Trim();
                try
                {
                    Store.SaveWaiting(w);
                    Saved = w;
                    Ui.Notify("Entrée ajoutée à la liste d'attente.");
                    Close();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            row.Controls.Add(ok);
        }

        private void AddL(string label, Control c)
        {
            if (label.Length > 0)
            {
                Label l = Ui.Muted(label);
                l.Dock = DockStyle.Top;
                l.Padding = new Padding(14, 6, 14, 2);
                Controls.Add(l);
            }
            c.Dock = DockStyle.Top;
            Controls.Add(c);
        }
    }

    // ------------------------------------------------------------------
    // Recherche de creneau libre.
    // ------------------------------------------------------------------
    public class FindSlotForm : TvForm
    {
        public FindSlotForm()
        {
            Text = "Rechercher un créneau libre";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            ClientSize = new Size(480, 430);

            NumericUpDown duree = new NumericUpDown();
            duree.Minimum = 5; duree.Maximum = 240; duree.Value = 30;
            AddL("Durée demandée (min)", duree);

            ComboBox praticien = Ui.Combo();
            praticien.Items.Add("Tous les praticiens");
            foreach (PraticienInfo p in Store.Praticiens()) praticien.Items.Add(p.DisplayName);
            praticien.SelectedIndex = 0;
            AddL("Praticien", praticien);

            DateTimePicker from = Ui.DatePick();
            from.Value = DateTime.Today;
            AddL("À partir du", from);
            DateTimePicker to = Ui.DatePick();
            to.Value = DateTime.Today.AddDays(21);
            AddL("Jusqu'au", to);

            ListBox results = new ListBox();
            results.BorderStyle = BorderStyle.FixedSingle;
            results.Dock = DockStyle.Fill;
            results.Font = new Font("Segoe UI", 9f);
            results.DoubleClick += delegate { Place(results); };

            FlatButton search = FlatButton.PrimaryBtn("Rechercher");
            search.Dock = DockStyle.Top;
            search.Height = 32;
            search.Click += delegate
            {
                results.Items.Clear();
                List<string> pids = new List<string>();
                if (praticien.SelectedIndex > 0) pids.Add(Store.Praticiens()[praticien.SelectedIndex - 1].Id);
                List<FreeSlot> slots = Store.FindFreeSlots((int)duree.Value, pids, from.Value, to.Value, 30);
                foreach (FreeSlot s in slots)
                    results.Items.Add(s);
                if (slots.Count == 0) Ui.Notify("Aucun créneau libre sur cette période.");
                else results.SelectedIndex = 0;
            };
            Controls.Add(results);
            Controls.Add(search);

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton close = FlatButton.SecondaryBtn("Fermer");
            close.Click += delegate { Close(); };
            row.Controls.Add(close);
            FlatButton place = FlatButton.PrimaryBtn("Placer un rendez-vous");
            place.Click += delegate { Place(results); };
            row.Controls.Add(place);
        }

        private void Place(ListBox results)
        {
            FreeSlot s = results.SelectedItem as FreeSlot;
            if (s == null) { Ui.Notify("Cherchez puis sélectionnez un créneau."); return; }
            Appointment a = new Appointment();
            a.PraticienId = s.PraticienId;
            a.RoomId = s.RoomId;
            a.Start = s.Date.AddMinutes(s.StartMin).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
            ApptType t = Store.ApptTypes().FirstOrDefault();
            if (t != null) { a.TypeId = t.Id; a.DurationMin = t.DureeDefautMin; }
            using (ApptDialog d = new ApptDialog(a, true))
            {
                if (d.ShowDialog(this) == DialogResult.OK) Close();
            }
        }

        private void AddL(string label, Control c)
        {
            Label l = Ui.Muted(label);
            l.Dock = DockStyle.Top;
            l.Padding = new Padding(14, 6, 14, 2);
            Controls.Add(l);
            c.Dock = DockStyle.Top;
            Controls.Add(c);
        }
    }

    // ------------------------------------------------------------------
    // Impression du planning (jour / semaine, A4 portrait, aperçu).
    // ------------------------------------------------------------------
    public static class AgendaPrinter
    {
        public static void Print(IWin32Window owner, AgendaGrid grid)
        {
            List<Appointment> appts;
            string title;
            if (grid.View == "jour")
            {
                appts = Store.ApptsForDay(grid.AnchorDate);
                title = "Planning du " + grid.AnchorDate.ToString("dddd dd MMMM yyyy", CultureInfo.CurrentCulture);
            }
            else
            {
                DateTime monday = grid.AnchorDate.Date.AddDays(-(int)grid.AnchorDate.DayOfWeek + 1);
                appts = Store.ApptsBetween(monday, monday.AddDays(6));
                title = "Planning semaine du " + monday.ToString("dd/MM/yyyy") + " au " + monday.AddDays(6).ToString("dd/MM/yyyy");
            }
            appts = appts.FindAll(a => a.Active);

            PrintDocument pd = new PrintDocument();
            pd.DefaultPageSettings.Margins = new Margins(45, 45, 45, 45);
            pd.PrintPage += delegate(object sender, PrintPageEventArgs e)
            {
                float y = 45;
                using (Font tf = new Font("Segoe UI", 15f, FontStyle.Bold))
                using (Font bf = new Font("Segoe UI", 9.5f))
                using (Font hf = new Font("Segoe UI", 10f, FontStyle.Bold))
                using (SolidBrush dark = new SolidBrush(Color.FromArgb(15, 23, 42)))
                using (SolidBrush mut = new SolidBrush(Color.FromArgb(100, 116, 139)))
                using (Pen line = new Pen(Color.FromArgb(203, 213, 225)))
                {
                    e.Graphics.DrawString(title, tf, dark, 45, y);
                    y += 30;
                    e.Graphics.DrawString(Store.Data.Settings.RaisonSociale + " - imprimé le " + DateTime.Now.ToString("dd/MM/yyyy HH:mm"), bf, mut, 45, y);
                    y += 26;
                    e.Graphics.DrawLine(line, 45, y, e.PageBounds.Width - 45, y);
                    y += 8;
                    foreach (Appointment a in appts)
                    {
                        Patient p = Store.GetPatient(a.PatientId);
                        User pr = Store.Data.Users.Find(u => u.Id == a.PraticienId);
                        string l = a.StartDt.ToString("ddd dd/MM HH:mm", CultureInfo.CurrentCulture) +
                            " - " + a.StartDt.AddMinutes(a.DurationMin).ToString("HH:mm") +
                            "  " + a.DisplayContact(p) +
                            "  (" + Store.ApptTypeLabel(a.TypeId) + (pr != null ? ", " + pr.DisplayName : "") + ")" +
                            (a.Notes.Length > 0 ? "  " + a.Notes : "");
                        e.Graphics.DrawString(l, bf, dark, 45, y);
                        y += 18;
                        if (y > e.PageBounds.Height - 80) { e.HasMorePages = true; return; }
                    }
                    e.Graphics.DrawLine(line, 45, e.PageBounds.Height - 60, e.PageBounds.Width - 45, e.PageBounds.Height - 60);
                    e.Graphics.DrawString("Planning établi avec ToothVibe", new Font("Segoe UI", 8f), mut, 45, e.PageBounds.Height - 52);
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
}
