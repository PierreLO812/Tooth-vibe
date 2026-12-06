using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace ToothVibe
{
    public class SuppliersPage : Panel
    {
        private DataGridView _grid;

        public SuppliersPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;
            Padding = new Padding(16);

            Panel head = new Panel();
            head.Dock = DockStyle.Top;
            head.Height = 52;
            Controls.Add(head);

            Label title = Ui.Caption("Fournisseurs", true, 16);
            title.Location = new Point(0, 4);
            head.Controls.Add(title);

            FlatButton open = FlatButton.PrimaryBtn("Ouvrir le site web");
            open.Location = new Point(0, 0); open.Visible = false;
            FlatButton edit = FlatButton.SecondaryBtn("Modifier");
            FlatButton del = FlatButton.DangerBtn("Desactiver");
            FlatButton add = FlatButton.PrimaryBtn("Nouveau fournisseur");

            head.Resize += delegate
            {
                add.Location = new Point(head.Width - 170, 8);
                del.Location = new Point(head.Width - 320, 8);
                edit.Location = new Point(head.Width - 440, 8);
                open.Location = new Point(head.Width - 600, 8);
            };
            add.Anchor = del.Anchor = edit.Anchor = open.Anchor = AnchorStyles.Top | AnchorStyles.Right;

            add.Click += delegate
            {
                using (SupplierDialog d = new SupplierDialog(null)) d.ShowDialog(FindForm());
                RefreshGrid();
            };
            edit.Click += delegate
            {
                Supplier s = Selected();
                if (s == null) return;
                using (SupplierDialog d = new SupplierDialog(s)) d.ShowDialog(FindForm());
                RefreshGrid();
            };
            del.Click += delegate
            {
                Supplier s = Selected();
                if (s == null) return;
                if (Ui.Confirm(FindForm(), "Desactiver ce fournisseur ?", s.Nom + " sera retire de l'annuaire (l'historique reste conserve).", true))
                {
                    s.Actif = false;
                    Store.Audit("supplier.deactivate", "supplier", s.Id, "Fournisseur desactive : " + s.Nom);
                    Store.Save();
                    RefreshGrid();
                }
            };
            open.Click += delegate
            {
                Supplier s = Selected();
                if (s == null || string.IsNullOrEmpty(s.SiteUrl)) return;
                try { System.Diagnostics.Process.Start(s.SiteUrl); }
                catch (Exception ex) { Ui.Error(FindForm(), "Impossible d'ouvrir le site : " + ex.Message); }
            };

            head.Controls.Add(open);
            head.Controls.Add(edit);
            head.Controls.Add(del);
            head.Controls.Add(add);

            Label hint = Ui.Muted("Double-cliquez sur un fournisseur pour le modifier. Astuce : depuis le Stock, le bouton \u00ab Liste a commander \u00bb prepare une commande pre-remplie.");
            hint.Dock = DockStyle.Top;
            hint.Padding = new Padding(0, 4, 0, 4);
            Controls.Add(hint);
            hint.BringToFront();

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
                Supplier s = Selected();
                if (s == null) return;
                using (SupplierDialog d = new SupplierDialog(s)) d.ShowDialog(FindForm());
                RefreshGrid();
            };
            Controls.Add(_grid);
            _grid.BringToFront();

            RefreshGrid();
        }

        private Supplier Selected()
        {
            if (_grid.SelectedRows.Count == 0) { Ui.Notify("Selectionnez d'abord un fournisseur dans la liste."); return null; }
            return _grid.SelectedRows[0].Tag as Supplier;
        }

        public void RefreshGrid()
        {
            _grid.Columns.Clear();
            _grid.Columns.Add("nom", "Nom");
            _grid.Columns.Add("contact", "Contact");
            _grid.Columns.Add("email", "E-mail");
            _grid.Columns.Add("tel", "Telephone");
            _grid.Columns.Add("site", "Site web");
            _grid.Columns.Add("notes", "Notes");
            _grid.Rows.Clear();
            foreach (Supplier s in Store.Suppliers())
            {
                int idx = _grid.Rows.Add(s.Nom, s.Contact, s.Email, s.Telephone, s.SiteUrl, s.Notes);
                _grid.Rows[idx].Tag = s;
            }
        }
    }

    public class SupplierDialog : Form
    {
        private Supplier _s;
        public SupplierDialog(Supplier s)
        {
            _s = s != null ? s : new Supplier();
            Text = s != null ? "Fournisseur : " + s.Nom : "Nouveau fournisseur";
            Size = new Size(520, 400);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MaximizeBox = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;

            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.ColumnCount = 2;
            t.Padding = new Padding(16, 14, 16, 6);
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32f));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68f));

            TextBox nom = Ui.Input(), contact = Ui.Input(), mail = Ui.Input(), tel = Ui.Input(), site = Ui.Input(), notes = new TextBox();
            notes.Multiline = true; notes.Height = 60; notes.BorderStyle = BorderStyle.FixedSingle; notes.Font = new Font("Segoe UI", 9.5f);
            nom.Text = _s.Nom; contact.Text = _s.Contact; mail.Text = _s.Email; tel.Text = _s.Telephone; site.Text = _s.SiteUrl; notes.Text = _s.Notes;

            string[] labels = new string[] { "Nom *", "Contact", "E-mail", "Telephone", "Site web (https://...)", "Notes" };
            Control[] inputs = new Control[] { nom, contact, mail, tel, site, notes };
            for (int i = 0; i < labels.Length; i++)
            {
                Label l = new Label();
                l.Text = labels[i];
                l.ForeColor = Theme.Muted;
                l.Dock = DockStyle.Fill;
                l.TextAlign = ContentAlignment.MiddleLeft;
                t.Controls.Add(l, 0, i);
                inputs[i].Dock = DockStyle.Fill;
                inputs[i].Margin = new Padding(0, 6, 0, 6);
                t.Controls.Add(inputs[i], 1, i);
                t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            }
            Controls.Add(t);

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Enregistrer");
            ok.Click += delegate
            {
                if (string.IsNullOrEmpty(nom.Text.Trim())) { Ui.Error(this, "Le nom du fournisseur est obligatoire."); return; }
                _s.Nom = nom.Text.Trim();
                _s.Contact = contact.Text.Trim();
                _s.Email = mail.Text.Trim();
                _s.Telephone = tel.Text.Trim();
                _s.SiteUrl = site.Text.Trim();
                _s.Notes = notes.Text.Trim();
                if (string.IsNullOrEmpty(_s.Id))
                {
                    _s.Id = Store.NewId();
                    _s.Actif = true;
                    Store.Data.Suppliers.Add(_s);
                    Store.Audit("supplier.create", "supplier", _s.Id, "Fournisseur cree : " + _s.Nom);
                }
                else
                {
                    Store.Audit("supplier.update", "supplier", _s.Id, "Fournisseur modifie : " + _s.Nom);
                }
                Store.Save();
                Ui.Notify("Fournisseur enregistre.");
                Close();
            };
            row.Controls.Add(cancel);
            row.Controls.Add(ok);
        }
    }
}
