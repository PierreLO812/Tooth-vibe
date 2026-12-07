// Parametrage de l'agenda (agenda.config) : types de rendez-vous, salles,
// horaires d'ouverture, fermetures et conges. Reserve aux roles autorises.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace ToothVibe
{
    public class AgendaConfigForm : TvForm
    {
        private TabControl _tabs;
        private ListBox _typesList, _roomsList, _hoursList, _closuresList;
        private ComboBox _hoursWho, _closureWho;
        private NumericUpDown _hoursDay, _hoursStartH, _hoursStartM, _hoursEndH, _hoursEndM;

        public AgendaConfigForm()
        {
            Text = "Paramétrage de l'agenda";
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            ClientSize = new Size(760, 520);

            Label warn = Ui.Muted("Les tarifs et horaires sont ceux que vous saisissez : ToothVibe n'embarque aucune base officielle.");
            warn.Dock = DockStyle.Top;
            warn.Padding = new Padding(14, 8, 14, 2);
            Controls.Add(warn);

            _tabs = new TabControl();
            _tabs.Dock = DockStyle.Fill;
            _tabs.Font = new Font("Segoe UI", 10f);
            Controls.Add(_tabs);

            _tabs.TabPages.Add(BuildTypes());
            _tabs.TabPages.Add(BuildRooms());
            _tabs.TabPages.Add(BuildHours());
            _tabs.TabPages.Add(BuildClosures());

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton close = FlatButton.PrimaryBtn("Fermer");
            close.Click += delegate { Close(); };
            row.Controls.Add(close);
        }

        // ---------------- types de rendez-vous ----------------

        private TabPage BuildTypes()
        {
            TabPage page = new TabPage("Types de rendez-vous");
            page.BackColor = Theme.Bg;
            _typesList = new ListBox();
            _typesList.BorderStyle = BorderStyle.FixedSingle;
            _typesList.Dock = DockStyle.Left;
            _typesList.Width = 250;
            _typesList.Font = new Font("Segoe UI", 9.5f);
            page.Controls.Add(_typesList);

            TableLayoutPanel f = new TableLayoutPanel();
            f.Dock = DockStyle.Fill;
            f.Padding = new Padding(12, 10, 12, 6);
            f.ColumnCount = 2;
            f.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40f));
            f.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60f));
            page.Controls.Add(f);

            TextBox libelle = Ui.Input();
            AddCfgField(f, 0, "Libellé", libelle);
            NumericUpDown duree = new NumericUpDown();
            duree.Minimum = 5; duree.Maximum = 480;
            AddCfgField(f, 1, "Durée par défaut (min)", duree);
            ComboBox cat = Ui.Combo();
            cat.Items.Add("normal"); cat.Items.Add("important"); cat.Items.Add("personnel");
            cat.SelectedIndex = 0;
            AddCfgField(f, 2, "Catégorie", cat);
            ComboBox color = Ui.Combo();
            color.Items.Add("Bleu"); color.Items.Add("Teal"); color.Items.Add("Rouge"); color.Items.Add("Orange");
            color.Items.Add("Violet"); color.Items.Add("Gris"); color.Items.Add("Vert");
            color.SelectedIndex = 0;
            AddCfgField(f, 3, "Couleur", color);
            NumericUpDown rappel = new NumericUpDown();
            rappel.Minimum = 0; rappel.Maximum = 30;
            AddCfgField(f, 4, "Rappel automatique (jours avant, 0 = aucun)", rappel);

            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Dock = DockStyle.Bottom;
            bar.Height = 44;
            bar.Padding = new Padding(8, 8, 8, 4);
            bar.FlowDirection = FlowDirection.LeftToRight;
            page.Controls.Add(bar);
            FlatButton add = FlatButton.PrimaryBtn("Ajouter");
            add.Height = 28;
            add.Click += delegate
            {
                ApptType t = new ApptType();
                t.Libelle = libelle.Text.Trim();
                if (t.Libelle.Length == 0) { Ui.Error(this, "Le libellé est obligatoire."); return; }
                t.DureeDefautMin = (int)duree.Value;
                t.Categorie = cat.Text;
                t.Couleur = PaletteColor(color.SelectedIndex);
                t.RappelJours = (int)rappel.Value;
                try
                {
                    SaveType(t, true);
                    RefreshTypes();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            bar.Controls.Add(add);
            FlatButton save = FlatButton.SecondaryBtn("Enregistrer la sélection");
            save.Height = 28;
            save.Click += delegate
            {
                ApptType t = _typesList.SelectedItem as ApptType;
                if (t == null) { Ui.Notify("Sélectionnez un type."); return; }
                t.Libelle = libelle.Text.Trim();
                t.DureeDefautMin = (int)duree.Value;
                t.Categorie = cat.Text;
                t.Couleur = PaletteColor(color.SelectedIndex);
                t.RappelJours = (int)rappel.Value;
                try
                {
                    SaveType(t, false);
                    RefreshTypes();
                    Ui.Notify("Type enregistré.");
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            bar.Controls.Add(save);

            _typesList.SelectedIndexChanged += delegate
            {
                ApptType t = _typesList.SelectedItem as ApptType;
                if (t == null) return;
                libelle.Text = t.Libelle;
                duree.Value = Math.Max(5, t.DureeDefautMin);
                cat.SelectedIndex = Math.Max(0, cat.Items.IndexOf(t.Categorie));
                color.SelectedIndex = PaletteIndex(t.Couleur);
                rappel.Value = t.RappelJours;
            };
            RefreshTypes();
            return page;
        }

        private static int PaletteColor(int i)
        {
            return new int[] { 0x2563EB, 0x0E7490, 0xDC2626, 0xEA580C, 0x9333EA, 0x64748B, 0x16A34A }[Math.Max(0, Math.Min(6, i))];
        }

        private static int PaletteIndex(int argb)
        {
            int[] palette = new int[] { 0x2563EB, 0x0E7490, 0xDC2626, 0xEA580C, 0x9333EA, 0x64748B, 0x16A34A };
            for (int i = 0; i < palette.Length; i++) if (palette[i] == argb) return i;
            return 1;
        }

        private void SaveType(ApptType t, bool isNew)
        {
            Store.EnsureCan("agenda.config");
            if (isNew)
            {
                t.Id = Store.NewId();
                Store.Data.ApptTypes.Add(t);
            }
            Store.Audit(isNew ? "agendacfg.type.create" : "agendacfg.type.update", "appttype", t.Id,
                "Type de rendez-vous " + t.Libelle + " (" + t.DureeDefautMin + " min)");
            Store.Save();
        }

        private void RefreshTypes()
        {
            _typesList.Items.Clear();
            foreach (ApptType t in Store.Data.ApptTypes) _typesList.Items.Add(t);
            if (_typesList.Items.Count > 0) _typesList.SelectedIndex = 0;
        }

        // ---------------- salles ----------------

        private TabPage BuildRooms()
        {
            TabPage page = new TabPage("Salles / fauteuils");
            page.BackColor = Theme.Bg;
            _roomsList = new ListBox();
            _roomsList.BorderStyle = BorderStyle.FixedSingle;
            _roomsList.Dock = DockStyle.Left;
            _roomsList.Width = 250;
            _roomsList.Font = new Font("Segoe UI", 9.5f);
            page.Controls.Add(_roomsList);

            TableLayoutPanel f = new TableLayoutPanel();
            f.Dock = DockStyle.Fill;
            f.Padding = new Padding(12, 10, 12, 6);
            f.ColumnCount = 2;
            f.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40f));
            f.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60f));
            page.Controls.Add(f);

            TextBox nom = Ui.Input();
            AddCfgField(f, 0, "Nom de la salle", nom);
            ComboBox color = Ui.Combo();
            color.Items.Add("Teal"); color.Items.Add("Bleu"); color.Items.Add("Rouge"); color.Items.Add("Orange"); color.Items.Add("Violet");
            color.SelectedIndex = 0;
            AddCfgField(f, 1, "Couleur", color);

            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Dock = DockStyle.Bottom;
            bar.Height = 44;
            bar.Padding = new Padding(8, 8, 8, 4);
            page.Controls.Add(bar);
            FlatButton add = FlatButton.PrimaryBtn("Ajouter");
            add.Height = 28;
            add.Click += delegate
            {
                Room r = new Room();
                r.Nom = nom.Text.Trim();
                if (r.Nom.Length == 0) { Ui.Error(this, "Le nom est obligatoire."); return; }
                r.Couleur = PaletteColor(Math.Max(0, color.SelectedIndex));
                try
                {
                    Store.EnsureCan("agenda.config");
                    r.Id = Store.NewId();
                    Store.Data.Rooms.Add(r);
                    Store.Audit("agendacfg.room.create", "room", r.Id, "Salle créée : " + r.Nom);
                    Store.Save();
                    RefreshRooms();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            bar.Controls.Add(add);
            FlatButton desactiv = FlatButton.DangerBtn("Désactiver la sélection");
            desactiv.Height = 28;
            desactiv.Click += delegate
            {
                Room r = _roomsList.SelectedItem as Room;
                if (r == null) return;
                try
                {
                    Store.EnsureCan("agenda.config");
                    r.Actif = false;
                    Store.Audit("agendacfg.room.deactivate", "room", r.Id, "Salle désactivée : " + r.Nom);
                    Store.Save();
                    RefreshRooms();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            bar.Controls.Add(desactiv);
            RefreshRooms();
            return page;
        }

        private void RefreshRooms()
        {
            _roomsList.Items.Clear();
            foreach (Room r in Store.Data.Rooms.FindAll(r => r.Actif)) _roomsList.Items.Add(r);
            if (_roomsList.Items.Count > 0) _roomsList.SelectedIndex = 0;
        }

        // ---------------- horaires ----------------

        private TabPage BuildHours()
        {
            TabPage page = new TabPage("Horaires d'ouverture");
            page.BackColor = Theme.Bg;

            _hoursWho = Ui.Combo();
            _hoursWho.Items.Add("Cabinet (tous praticiens)");
            foreach (PraticienInfo p in Store.Praticiens()) _hoursWho.Items.Add(p.DisplayName);
            _hoursWho.SelectedIndex = 0;
            _hoursWho.Dock = DockStyle.Top;
            _hoursWho.SelectedIndexChanged += delegate { RefreshHours(); };
            page.Controls.Add(_hoursWho);

            _hoursList = new ListBox();
            _hoursList.BorderStyle = BorderStyle.FixedSingle;
            _hoursList.Dock = DockStyle.Fill;
            _hoursList.Font = new Font("Segoe UI", 9.5f);
            page.Controls.Add(_hoursList);

            TableLayoutPanel f = new TableLayoutPanel();
            f.Dock = DockStyle.Top;
            f.Height = 96;
            f.Padding = new Padding(12, 4, 12, 4);
            f.ColumnCount = 4;
            for (int i = 0; i < 4; i++) f.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            page.Controls.Add(f);

            _hoursDay = new NumericUpDown();
            _hoursDay.Minimum = 0; _hoursDay.Maximum = 6;
            Label d0 = Ui.Muted("Jour (0=dim, 1=lun...)");
            d0.Dock = DockStyle.Top; f.Controls.Add(d0);
            _hoursDay.Dock = DockStyle.Top; f.Controls.Add(_hoursDay);
            _hoursStartH = new NumericUpDown(); _hoursStartH.Minimum = 0; _hoursStartH.Maximum = 23;
            Label d1 = Ui.Muted("Début (heure)"); d1.Dock = DockStyle.Top; f.Controls.Add(d1);
            _hoursStartH.Dock = DockStyle.Top; f.Controls.Add(_hoursStartH);
            _hoursStartM = new NumericUpDown(); _hoursStartM.Minimum = 0; _hoursStartM.Maximum = 59;
            Label d1b = Ui.Muted("Début (minutes)"); d1b.Dock = DockStyle.Top; f.Controls.Add(d1b);
            _hoursStartM.Dock = DockStyle.Top; f.Controls.Add(_hoursStartM);
            _hoursEndH = new NumericUpDown(); _hoursEndH.Minimum = 0; _hoursEndH.Maximum = 23;
            Label d2 = Ui.Muted("Fin (heure)"); d2.Dock = DockStyle.Top; f.Controls.Add(d2);
            _hoursEndH.Dock = DockStyle.Top; f.Controls.Add(_hoursEndH);
            _hoursEndM = new NumericUpDown(); _hoursEndM.Minimum = 0; _hoursEndM.Maximum = 59;
            Label d2b = Ui.Muted("Fin (minutes)"); d2b.Dock = DockStyle.Top; f.Controls.Add(d2b);
            _hoursEndM.Dock = DockStyle.Top; f.Controls.Add(_hoursEndM);

            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Dock = DockStyle.Bottom;
            bar.Height = 44;
            bar.Padding = new Padding(8, 8, 8, 4);
            page.Controls.Add(bar);
            FlatButton add = FlatButton.PrimaryBtn("Ajouter la plage");
            add.Height = 28;
            add.Click += delegate
            {
                try
                {
                    Store.EnsureCan("agenda.config");
                    WorkHours w = new WorkHours();
                    w.Id = Store.NewId();
                    w.PraticienId = _hoursWho.SelectedIndex == 0 ? "" : Store.Praticiens()[_hoursWho.SelectedIndex - 1].Id;
                    w.DayOfWeek = (int)_hoursDay.Value;
                    w.StartMin = (int)(_hoursStartH.Value * 60 + _hoursStartM.Value);
                    w.EndMin = (int)(_hoursEndH.Value * 60 + _hoursEndM.Value);
                    if (w.EndMin <= w.StartMin) throw new Exception("La fin doit être après le début.");
                    Store.Data.WorkHours.Add(w);
                    Store.Audit("agendacfg.hours.create", "workhours", w.Id, "Plage d'ouverture ajoutée (jour " + w.DayOfWeek + ")");
                    Store.Save();
                    RefreshHours();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            bar.Controls.Add(add);
            FlatButton del = FlatButton.DangerBtn("Supprimer la plage");
            del.Height = 28;
            del.Click += delegate
            {
                WorkHours w = _hoursList.SelectedItem as WorkHours;
                if (w == null) return;
                try
                {
                    Store.EnsureCan("agenda.config");
                    Store.Data.WorkHours.Remove(w);
                    Store.Audit("agendacfg.hours.delete", "workhours", w.Id, "Plage d'ouverture supprimée (jour " + w.DayOfWeek + ")");
                    Store.Save();
                    RefreshHours();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            bar.Controls.Add(del);
            RefreshHours();
            return page;
        }

        private void RefreshHours()
        {
            if (_hoursList == null) return;
            _hoursList.Items.Clear();
            string pid = _hoursWho.SelectedIndex == 0 ? "" : Store.Praticiens()[_hoursWho.SelectedIndex - 1].Id;
            foreach (WorkHours w in Store.Data.WorkHours.FindAll(w => w.PraticienId == pid))
                _hoursList.Items.Add(DayName(w.DayOfWeek) + " : " + MinToHm(w.StartMin) + " - " + MinToHm(w.EndMin));
        }

        private static string DayName(int d)
        {
            switch (d)
            {
                case 0: return "dimanche";
                case 1: return "lundi";
                case 2: return "mardi";
                case 3: return "mercredi";
                case 4: return "jeudi";
                case 5: return "vendredi";
                default: return "samedi";
            }
        }

        private static string MinToHm(int m)
        {
            return (m / 60).ToString("00") + ":" + (m % 60).ToString("00");
        }

        // ---------------- fermetures / conges ----------------

        private TabPage BuildClosures()
        {
            TabPage page = new TabPage("Fermetures et congés");
            page.BackColor = Theme.Bg;

            Label intro = Ui.Muted("Jours fériés français préchargés (modifiables). Ajoutez vos congés, fermetures ou vacances scolaires : les plages sont grisées dans l'agenda.");
            intro.Dock = DockStyle.Top;
            intro.Padding = new Padding(12, 8, 12, 2);
            page.Controls.Add(intro);

            _closuresList = new ListBox();
            _closuresList.BorderStyle = BorderStyle.FixedSingle;
            _closuresList.Dock = DockStyle.Fill;
            _closuresList.Font = new Font("Segoe UI", 9f);
            page.Controls.Add(_closuresList);

            TableLayoutPanel f = new TableLayoutPanel();
            f.Dock = DockStyle.Top;
            f.Height = 92;
            f.Padding = new Padding(12, 4, 12, 4);
            f.ColumnCount = 4;
            for (int i = 0; i < 4; i++) f.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));
            page.Controls.Add(f);

            DateTimePicker date = Ui.DatePick();
            Label d0 = Ui.Muted("Date"); d0.Dock = DockStyle.Top; f.Controls.Add(d0);
            date.Dock = DockStyle.Top; f.Controls.Add(date);
            TextBox lib = Ui.Input();
            Label d1 = Ui.Muted("Libellé"); d1.Dock = DockStyle.Top; f.Controls.Add(d1);
            lib.Dock = DockStyle.Top; f.Controls.Add(lib);
            _closureWho = Ui.Combo();
            _closureWho.Items.Add("Cabinet (tous)");
            foreach (PraticienInfo p in Store.Praticiens()) _closureWho.Items.Add(p.DisplayName);
            _closureWho.SelectedIndex = 0;
            Label d2 = Ui.Muted("Concerne"); d2.Dock = DockStyle.Top; f.Controls.Add(d2);
            _closureWho.Dock = DockStyle.Top; f.Controls.Add(_closureWho);

            FlowLayoutPanel bar = new FlowLayoutPanel();
            bar.Dock = DockStyle.Bottom;
            bar.Height = 44;
            bar.Padding = new Padding(8, 8, 8, 4);
            page.Controls.Add(bar);
            FlatButton add = FlatButton.PrimaryBtn("Ajouter la fermeture");
            add.Height = 28;
            add.Click += delegate
            {
                try
                {
                    Store.EnsureCan("agenda.config");
                    Closure c = new Closure();
                    c.Id = Store.NewId();
                    c.PraticienId = _closureWho.SelectedIndex == 0 ? "" : Store.Praticiens()[_closureWho.SelectedIndex - 1].Id;
                    c.Date = date.Value.ToString("yyyy-MM-dd");
                    c.AllDay = true;
                    c.Libelle = lib.Text.Trim().Length == 0 ? "Fermeture" : lib.Text.Trim();
                    Store.Data.Closures.Add(c);
                    Store.Audit("agendacfg.closure.create", "closure", c.Id, "Fermeture ajoutée : " + c.Date + " " + c.Libelle);
                    Store.Save();
                    RefreshClosures();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            bar.Controls.Add(add);
            FlatButton del = FlatButton.DangerBtn("Supprimer la sélection");
            del.Height = 28;
            del.Click += delegate
            {
                Closure c = _closuresList.SelectedItem as Closure;
                if (c == null) return;
                try
                {
                    Store.EnsureCan("agenda.config");
                    Store.Data.Closures.Remove(c);
                    Store.Audit("agendacfg.closure.delete", "closure", c.Id, "Fermeture supprimée : " + c.Date);
                    Store.Save();
                    RefreshClosures();
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            bar.Controls.Add(del);
            RefreshClosures();
            return page;
        }

        private void RefreshClosures()
        {
            _closuresList.Items.Clear();
            foreach (Closure c in Store.Data.Closures.OrderBy(c => c.Date))
                _closuresList.Items.Add(c.Date + "  " + (c.PraticienId.Length == 0 ? "(cabinet)" : PraticienName(c.PraticienId)) + "  " + c.Libelle);
        }

        private static string PraticienName(string id)
        {
            User u = Store.Data.Users.Find(x => x.Id == id);
            return u != null ? u.DisplayName : "?";
        }

        private void AddCfgField(TableLayoutPanel t, int r, string label, Control c)
        {
            Label l = Ui.Muted(label);
            l.Dock = DockStyle.Fill;
            l.TextAlign = ContentAlignment.MiddleLeft;
            t.Controls.Add(l, 0, r);
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            c.Dock = DockStyle.Fill;
            c.Margin = new Padding(2, 2, 2, 4);
            t.Controls.Add(c, 1, r);
        }
    }
}
