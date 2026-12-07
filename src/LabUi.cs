// Module laboratoires (A9) : annuaire des bons de travail, suivi des
// retours (envoye / recu / a refaire), tache automatique de retour,
// impression du bon, fiche de traconabilite.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace ToothVibe
{
    public class LabOrdersPage : Panel
    {
        private DataGridView _grid;

        public LabOrdersPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;
            Padding = new Padding(16);

            Panel head = new Panel();
            head.Dock = DockStyle.Top;
            head.Height = 52;
            Controls.Add(head);
            Label title = Ui.Caption("Prothèse - laboratoires", true, 16);
            title.Location = new Point(0, 4);
            head.Controls.Add(title);

            FlatButton novo = FlatButton.PrimaryBtn("Nouveau bon de travail");
            novo.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            head.Resize += delegate { novo.Location = new Point(head.Width - 170, 8); };
            novo.Click += delegate
            {
                using (LabOrderForm f = new LabOrderForm(null)) f.ShowDialog(FindForm());
                RefreshGrid();
            };
            head.Controls.Add(novo);

            _grid = new DataGridView();
            BillingPage.StyleGrid(_grid);
            _grid.CellDoubleClick += delegate
            {
                LabOrder o = Selected();
                if (o == null) return;
                using (LabOrderForm f = new LabOrderForm(o)) f.ShowDialog(FindForm());
                RefreshGrid();
            };
            Controls.Add(_grid);
            _grid.BringToFront();
            RefreshGrid();
        }

        private LabOrder Selected()
        {
            if (_grid.SelectedRows.Count == 0) { Ui.Notify("Sélectionnez d'abord un bon de travail."); return null; }
            return _grid.SelectedRows[0].Tag as LabOrder;
        }

        private void RefreshGrid()
        {
            _grid.Columns.Clear();
            _grid.Columns.Add("num", "N° bon");
            _grid.Columns.Add("date", "Envoyé le");
            _grid.Columns.Add("patient", "Patient");
            _grid.Columns.Add("lab", "Laboratoire");
            _grid.Columns.Add("work", "Travail");
            _grid.Columns.Add("teeth", "Dents");
            _grid.Columns.Add("due", "Livraison prévue");
            _grid.Columns.Add("status", "Statut");
            foreach (LabOrder o in Store.LabOrders())
            {
                Patient p = Store.GetPatient(o.PatientId);
                int r = _grid.Rows.Add(o.Number, o.SentAt,
                    p != null ? p.FullName() : "Patient effacé (RGPD)",
                    o.LabName, o.WorkType, o.Teeth, o.DueDate, StatusLabel(o.Status));
                _grid.Rows[r].Tag = o;
            }
        }

        public static string StatusLabel(string s)
        {
            switch (s)
            {
                case "recu": return "Reçu";
                case "a_refaire": return "À refaire";
                default: return "Envoyé";
            }
        }
    }

    // ------------------------------------------------------------------
    // Bon de commande de travail (creation / suivi / impression).
    // ------------------------------------------------------------------
    public class LabOrderForm : TvForm
    {
        private LabOrder _order;
        private bool _isNew;
        private ComboBox _patient, _lab;
        private TextBox _work, _teeth, _shade, _material, _impression, _instructions;
        private DateTimePicker _try, _due;
        private List<Patient> _patients = new List<Patient>();
        private ComboBox _status;

        public LabOrderForm(LabOrder existing)
        {
            _isNew = existing == null;
            _order = existing != null ? existing : new LabOrder();
            Text = _isNew ? "Nouveau bon de travail" : "Bon " + _order.Number;
            Size = new Size(720, 640);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            MinimumSize = new Size(640, 560);

            _patients = Store.Patients();

            Panel top = new Panel();
            top.Dock = DockStyle.Top;
            top.Height = 108;
            top.BackColor = Theme.Panel;
            top.Padding = new Padding(14, 8, 14, 0);
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.ColumnCount = 3;
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30f));
            t.RowCount = 1;

            _patient = Ui.Combo(); _patient.Dock = DockStyle.Fill;
            foreach (Patient p in _patients) _patient.Items.Add(p.FullName() + "  (n° " + p.NumeroDossier + ")");
            int idx = _patients.FindIndex(p => p.Id == _order.PatientId);
            _patient.SelectedIndex = idx >= 0 ? idx : (_patients.Count > 0 ? 0 : -1);
            _patient.Enabled = _isNew;

            _lab = Ui.Combo(); _lab.Dock = DockStyle.Fill;
            _lab.Items.Add("");
            foreach (Supplier sup in Store.Data.Suppliers.Where(s => s.Actif).ToList())
                _lab.Items.Add(sup.Nom);
            _lab.SelectedIndex = 0;
            if (!_isNew && _order.LabName.Length > 0)
            {
                int li = _lab.Items.IndexOf(_order.LabName);
                if (li > 0) _lab.SelectedIndex = li;
            }

            _work = Ui.Input(); _work.Dock = DockStyle.Fill; _work.Text = _order.WorkType;
            Label l1 = Ui.Caption("Patient", false, 8.5f); l1.ForeColor = Theme.Muted; l1.Dock = DockStyle.Bottom;
            Label l2 = Ui.Caption("Laboratoire (fournisseur ou libre)", false, 8.5f); l2.ForeColor = Theme.Muted; l2.Dock = DockStyle.Bottom;
            Label l3 = Ui.Caption("Type de travail", false, 8.5f); l3.ForeColor = Theme.Muted; l3.Dock = DockStyle.Bottom;
            t.Controls.Add(l1, 0, 0); t.Controls.Add(l2, 1, 0); t.Controls.Add(l3, 2, 0);
            t.Controls.Add(_patient, 0, 1); t.Controls.Add(_lab, 1, 1); t.Controls.Add(_work, 2, 1);
            top.Controls.Add(t);
            Controls.Add(top);

            Panel body = new Panel();
            body.Dock = DockStyle.Top;
            body.Height = 260;
            body.BackColor = Theme.Panel;
            body.Padding = new Padding(14, 4, 14, 0);
            TableLayoutPanel t2 = new TableLayoutPanel();
            t2.Dock = DockStyle.Fill;
            t2.ColumnCount = 3;
            t2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34f));
            t2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33f));
            t2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33f));
            t2.RowCount = 1;
            _teeth = Ui.Input(); _teeth.Text = _order.Teeth;
            _shade = Ui.Input(); _shade.Text = _order.Shade;
            _material = Ui.Input(); _material.Text = _order.Material;
            _impression = Ui.Input(); _impression.Text = _order.Impression;
            _try = Ui.DatePick();
            DateTime d;
            if (DateTime.TryParse(_order.TryDate, out d)) _try.Value = d;
            _due = Ui.DatePick();
            if (DateTime.TryParse(_order.DueDate, out d)) _due.Value = d;
            t2.Controls.Add(Ui.Field("Dents (FDI)", _teeth), 0, 0);
            t2.Controls.Add(Ui.Field("Teinte", _shade), 1, 0);
            t2.Controls.Add(Ui.Field("Matériau", _material), 2, 0);
            t2.Controls.Add(Ui.Field("Empreinte remise", _impression), 0, 1);
            t2.Controls.Add(Ui.Field("Essayage prévu", _try), 1, 1);
            t2.Controls.Add(Ui.Field("Livraison prévue", _due), 2, 1);
            body.Controls.Add(t2);
            Controls.Add(body);

            Panel instr = new Panel();
            instr.Dock = DockStyle.Top;
            instr.Height = 90;
            instr.BackColor = Theme.Panel;
            instr.Padding = new Padding(14, 4, 14, 0);
            _instructions = new TextBox();
            _instructions.Multiline = true;
            _instructions.Height = 56;
            _instructions.BorderStyle = BorderStyle.FixedSingle;
            _instructions.Text = _order.Instructions;
            Label li1 = Ui.Caption("Instructions au laboratoire", false, 8.5f); li1.ForeColor = Theme.Muted; li1.Dock = DockStyle.Top;
            instr.Controls.Add(_instructions);
            instr.Controls.Add(li1);
            Controls.Add(instr);

            if (!_isNew)
            {
                Panel status = new Panel();
                status.Dock = DockStyle.Top;
                status.Height = 70;
                status.BackColor = Theme.Panel;
                status.Padding = new Padding(14, 4, 14, 0);
                _status = Ui.Combo();
                _status.Items.Add("Envoyé");
                _status.Items.Add("Reçu");
                _status.Items.Add("À refaire");
                _status.SelectedIndex = _order.Status == "recu" ? 1 : _order.Status == "a_refaire" ? 2 : 0;
                Label sl = Ui.Caption("Suivi du retour (une tâche interne est créée à l'envoi et terminée à la réception)", false, 8.5f);
                sl.ForeColor = Theme.Muted; sl.Dock = DockStyle.Top;
                status.Controls.Add(_status);
                status.Controls.Add(sl);
                Controls.Add(status);
            }

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton closeBtn = FlatButton.SecondaryBtn("Fermer");
            closeBtn.Click += delegate { Close(); };
            row.Controls.Add(closeBtn);
            if (!_isNew)
            {
                FlatButton printBtn = FlatButton.SecondaryBtn("Imprimer");
                printBtn.Click += delegate { LabOrderPrinter.Print(this, _order); };
                row.Controls.Add(printBtn);
            }
            FlatButton ok = FlatButton.PrimaryBtn(_isNew ? "Enregistrer et imprimer" : "Enregistrer");
            ok.Click += delegate
            {
                try
                {
                    if (_patient.SelectedIndex < 0) { Ui.Error(this, "Sélectionnez un patient."); return; }
                    _order.PatientId = _patients[_patient.SelectedIndex].Id;
                    _order.LabName = _lab.SelectedIndex > 0 ? (string)_lab.SelectedItem : "";
                    _order.WorkType = _work.Text.Trim();
                    _order.Teeth = _teeth.Text.Trim();
                    _order.Shade = _shade.Text.Trim();
                    _order.Material = _material.Text.Trim();
                    _order.Impression = _impression.Text.Trim();
                    _order.TryDate = _try.Value.ToString("yyyy-MM-dd");
                    _order.DueDate = _due.Value.ToString("yyyy-MM-dd");
                    _order.Instructions = _instructions.Text;
                    Store.SaveLabOrder(_order);
                    if (!_isNew && _status != null)
                    {
                        string st = _status.SelectedIndex == 1 ? "recu" : _status.SelectedIndex == 2 ? "a_refaire" : "envoye";
                        if (st != _order.Status) Store.SetLabOrderStatus(_order, st);
                    }
                    Ui.Notify("Bon " + _order.Number + " enregistré.");
                    if (_isNew)
                    {
                        LabOrderPrinter.Print(this, _order);
                        Close();
                    }
                    DialogResult = DialogResult.OK;
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            };
            row.Controls.Add(ok);
        }
    }
}
