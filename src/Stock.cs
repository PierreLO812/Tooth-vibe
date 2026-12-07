using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using System.Windows.Forms;

namespace ToothVibe
{
    public class StockPage : Panel
    {
        private DataGridView _grid;
        private Panel _alerts;
        private Label _alertsTitle;

        public StockPage()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Bg;
            Padding = new Padding(16);

            Panel head = new Panel();
            head.Dock = DockStyle.Top;
            head.Height = 52;
            head.BackColor = Theme.Bg;
            Controls.Add(head);

            Label title = Ui.Caption("Stock et consommables", true, 16);
            title.Location = new Point(0, 4);
            head.Controls.Add(title);

            FlatButton reorder = FlatButton.PrimaryBtn("Liste a commander");
            reorder.Location = new Point(head.Width - 150, 8);
            reorder.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            reorder.Click += delegate { ShowReorder(FindForm()); };
            head.Controls.Add(reorder);

            FlatButton addBtn = FlatButton.SecondaryBtn("Nouvel article");
            addBtn.Location = new Point(head.Width - 300, 8);
            addBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            addBtn.Click += delegate
            {
                using (ItemDialog d = new ItemDialog(null)) d.ShowDialog(FindForm());
                RefreshAll();
            };
            head.Controls.Add(addBtn);
            head.Resize += delegate
            {
                reorder.Location = new Point(head.Width - 150, 8);
                addBtn.Location = new Point(head.Width - 300, 8);
            };

            _alerts = new Panel();
            _alerts.Dock = DockStyle.Top;
            _alerts.BackColor = Theme.Panel;
            _alerts.Height = 10;
            _alerts.Padding = new Padding(10, 8, 10, 8);
            Controls.Add(_alerts);
            _alerts.BringToFront();
            _alertsTitle = Ui.Caption("Alertes", true, 11);
            _alertsTitle.ForeColor = Theme.Warn;
            _alerts.Controls.Add(_alertsTitle);

            _grid = new DataGridView();
            _grid.Dock = DockStyle.Fill;
            _grid.BackgroundColor = Theme.Panel;
            _grid.BorderStyle = BorderStyle.None;
            _grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            _grid.ColumnHeadersHeight = 34;
            _grid.RowHeadersVisible = false;
            _grid.AllowUserToAddRows = false;
            _grid.AllowUserToDeleteRows = false;
            _grid.ReadOnly = true;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            _grid.DefaultCellStyle.Font = new Font("Segoe UI", 9.5f);
            _grid.DefaultCellStyle.ForeColor = Theme.Text;
            _grid.DefaultCellStyle.BackColor = Theme.Panel;
            _grid.DefaultCellStyle.SelectionBackColor = Theme.PrimaryLight;
            _grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
            _grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            _grid.GridColor = Theme.Border;
            _grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _grid.ColumnHeadersDefaultCellStyle.BackColor = Theme.Panel;
            _grid.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
            _grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Panel;
            _grid.EnableHeadersVisualStyles = false;
            _grid.CellDoubleClick += delegate
            {
                StockItem it = SelectedItem();
                if (it == null) return;
                using (ItemDialog d = new ItemDialog(it)) d.ShowDialog(FindForm());
                RefreshAll();
            };
            Controls.Add(_grid);
            _grid.BringToFront();

            RefreshAll();
        }

        private StockItem SelectedItem()
        {
            if (_grid.SelectedRows.Count == 0) return null;
            return _grid.SelectedRows[0].Tag as StockItem;
        }

        public void RefreshAll()
        {
            // alertes
            _alerts.Controls.Clear();
            _alerts.Controls.Add(_alertsTitle);
            int y = _alertsTitle.Bottom + 4;
            var alerts = ComputeAlerts();
            if (alerts.Count == 0)
            {
                Label ok = Ui.Muted("Aucune alerte : stock suffisant, aucune peremption proche.");
                ok.Location = new Point(10, y);
                _alerts.Controls.Add(ok);
                y += 26;
            }
            else
            {
                foreach (AlertLine a in alerts)
                {
                    Panel row = new Panel();
                    row.Location = new Point(10, y);
                    row.Width = _alerts.Width - 30;
                    row.Height = 26;
                    Label l = new Label();
                    l.Text = a.Text;
                    l.AutoSize = true;
                    l.ForeColor = a.Level == "red" ? Theme.Danger : Theme.Warn;
                    l.Font = new Font("Segoe UI", 9.5f, a.Level == "red" ? FontStyle.Bold : FontStyle.Regular);
                    l.Location = new Point(24, 3);
                    row.Controls.Add(l);
                    IconBox ib = new IconBox(a.Level == "red" ? "alert" : "alert", 16, a.Level == "red" ? Theme.Danger : Theme.Warn);
                    ib.Location = new Point(0, 3);
                    row.Controls.Add(ib);
                    _alerts.Controls.Add(row);
                    y += 27;
                }
            }
            _alerts.Height = y + 8;

            // grille
            _grid.Rows.Clear();
            if (_grid.Columns.Count == 0)
            {
                _grid.Columns.Add("nom", "Article");
                _grid.Columns.Add("sku", "Reference");
                _grid.Columns.Add("cat", "Categorie");
                _grid.Columns.Add("qte", "Quantite");
                _grid.Columns.Add("seuil", "Seuil d'alerte");
                _grid.Columns.Add("fourn", "Fournisseur");
            }
            foreach (StockItem it in Store.StockList())
            {
                Supplier sup = Store.Data.Suppliers.FirstOrDefault(s => s.Id == it.FournisseurId);
                int q = Store.StockQuantity(it.Id);
                int idx = _grid.Rows.Add(it.Nom, it.Sku, it.Categorie, q + " " + it.Unite, it.SeuilAlerte, sup != null ? sup.Nom : "-");
                _grid.Rows[idx].Tag = it;
                if (q <= it.SeuilAlerte)
                {
                    _grid.Rows[idx].DefaultCellStyle.ForeColor = Theme.Warn;
                    _grid.Rows[idx].DefaultCellStyle.SelectionForeColor = Theme.Warn;
                }
            }
        }

        public class AlertLine
        {
            public string Text;
            public string Level;
        }

        public static List<AlertLine> ComputeAlerts()
        {
            List<AlertLine> list = new List<AlertLine>();
            foreach (StockItem it in Store.StockList())
            {
                int q = Store.StockQuantity(it.Id);
                if (q <= it.SeuilAlerte)
                    list.Add(new AlertLine { Text = "A commander : " + it.Nom + " - quantite " + q + " (seuil " + it.SeuilAlerte + ")", Level = "amber" });
            }
            foreach (StockLot lot in Store.Data.StockLots.Where(l => l.Quantite > 0 && !string.IsNullOrEmpty(l.ExpiresAt)))
            {
                DateTime exp;
                if (!DateTime.TryParse(lot.ExpiresAt, out exp)) continue;
                StockItem it = Store.GetStockItem(lot.ItemId);
                if (it == null) continue;
                int days = (int)(exp.Date - DateTime.Now.Date).TotalDays;
                if (days < 0)
                    list.Add(new AlertLine { Text = "Lot PERIME : " + it.Nom + " (lot " + lot.LotCode + ", perime le " + exp.ToString("dd/MM/yyyy") + ", " + lot.Quantite + " unites)", Level = "red" });
                else if (days <= Store.Data.Settings.StockAlertDays)
                    list.Add(new AlertLine { Text = "Peremption proche : " + it.Nom + " (lot " + lot.LotCode + ", expire dans " + days + " jours)", Level = "amber" });
            }
            return list;
        }

        public static string BuildReorderText()
        {
            string txt = "A commander (" + DateTime.Now.ToString("dd/MM/yyyy") + ") :\r\n";
            bool any = false;
            foreach (StockItem it in Store.StockList())
            {
                int q = Store.StockQuantity(it.Id);
                if (q <= it.SeuilAlerte)
                {
                    Supplier sup = Store.Data.Suppliers.FirstOrDefault(s => s.Id == it.FournisseurId);
                    txt += "- " + it.Nom + (string.IsNullOrEmpty(it.Sku) ? "" : " (ref. " + it.Sku + ")") +
                        " : " + q + " restant" + (q > 1 ? "s" : "") + ", seuil " + it.SeuilAlerte +
                        (sup != null ? " - fournisseur : " + sup.Nom + (string.IsNullOrEmpty(sup.Email) ? "" : " (" + sup.Email + ")") : "") + "\r\n";
                    any = true;
                }
            }
            if (!any) txt += "- Rien a commander, tout est au-dessus des seuils.\r\n";
            return txt;
        }

        public static void ShowReorder(IWin32Window owner)
        {
            Form f = new TvForm();
            f.Text = "Liste a commander";
            f.Size = new Size(640, 480);
            f.StartPosition = FormStartPosition.CenterParent;
            f.AutoScaleMode = AutoScaleMode.Dpi;
            f.Font = new Font("Segoe UI", 9.5f);
            TextBox t = new TextBox();
            t.Multiline = true;
            t.Dock = DockStyle.Fill;
            t.ScrollBars = ScrollBars.Vertical;
            t.ReadOnly = true;
            t.Font = new Font("Consolas", 10f);
            t.Text = BuildReorderText();
            f.Controls.Add(t);
            FlowLayoutRow row = new FlowLayoutRow(f);
            FlatButton copy = FlatButton.SecondaryBtn("Copier");
            copy.Click += delegate { Clipboard.SetText(t.Text); Ui.Notify("Liste copiee dans le presse-papiers."); };
            FlatButton print = FlatButton.PrimaryBtn("Imprimer");
            print.Click += delegate
            {
                string txt = t.Text;
                PrintDocument pd = new PrintDocument();
                pd.PrintPage += delegate(object s, PrintPageEventArgs e)
                {
                    e.Graphics.DrawString(txt, new Font("Consolas", 11f), Brushes.Black, new RectangleF(60, 60, e.PageBounds.Width - 120, e.PageBounds.Height - 120));
                };
                PrintDialog dlg = new PrintDialog();
                dlg.Document = pd;
                if (dlg.ShowDialog(f) == DialogResult.OK) pd.Print();
            };
            FlatButton close = FlatButton.SecondaryBtn("Fermer");
            close.Click += delegate { f.Close(); };
            row.Controls.Add(close);
            row.Controls.Add(copy);
            row.Controls.Add(print);
            f.ShowDialog(owner);
        }
    }

    // ------------------------------------------------------------------
    // Fiche article : informations, lots, mouvements.
    // ------------------------------------------------------------------
    public class ItemDialog : TvForm
    {
        private StockItem _item;
        private TextBox _nom, _sku, _cat, _seuil, _unite;
        private ComboBox _fourn;
        private DataGridView _lots, _movs;
        private bool _isNew;

        public ItemDialog(StockItem item)
        {
            _isNew = item == null;
            _item = item != null ? item : new StockItem();
            Text = _isNew ? "Nouvel article" : "Article : " + item.Nom;
            Size = new Size(780, 600);
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            ShowInTaskbar = false;
            MaximizeBox = false;

            Panel top = new Panel();
            top.Dock = DockStyle.Top;
            top.Height = 150;
            top.BackColor = Theme.Bg;
            Controls.Add(top);

            TableLayoutPanel t1 = new TableLayoutPanel();
            t1.Dock = DockStyle.Fill;
            t1.ColumnCount = 4;
            t1.Padding = new Padding(14, 12, 14, 6);
            t1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30f));
            t1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
            t1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30f));
            t1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));
            _nom = Ui.Input(); _sku = Ui.Input(); _cat = Ui.Input(); _unite = Ui.Input(); _seuil = Ui.Input();
            _fourn = Ui.Combo();
            _nom.Text = _item.Nom; _sku.Text = _item.Sku; _cat.Text = _item.Categorie;
            _unite.Text = _item.Unite; _seuil.Text = _item.SeuilAlerte.ToString();
            _fourn.Items.Add("-");
            foreach (Supplier s in Store.Suppliers()) _fourn.Items.Add(s.Nom);
            Supplier cur = Store.Data.Suppliers.FirstOrDefault(s => s.Id == _item.FournisseurId);
            _fourn.SelectedIndex = cur != null ? _fourn.Items.IndexOf(cur.Nom) : 0;
            AddPair(t1, 0, "Nom de l'article *", _nom);
            AddPair(t1, 1, "Reference (SKU)", _sku);
            AddPair(t1, 2, "Categorie", _cat);
            AddPair(t1, 3, "Unite (unite, boite...)", _unite);
            AddPair(t1, 4, "Seuil d'alerte", _seuil);
            AddPair(t1, 5, "Fournisseur habituel", _fourn);
            top.Controls.Add(t1);

            Label lotsTitle = Ui.Caption("Lots (quantite totale = somme des lots)", true, 10);
            lotsTitle.Dock = DockStyle.Top;
            lotsTitle.Padding = new Padding(14, 4, 14, 4);

            _lots = new DataGridView();
            _lots.Dock = DockStyle.Top;
            _lots.Height = 120;
            StyleGrid(_lots);
            _lots.Columns.Add("code", "Lot");
            _lots.Columns.Add("qte", "Quantite");
            _lots.Columns.Add("exp", "Peremption");
            _lots.CellDoubleClick += delegate
            {
                if (_lots.SelectedRows.Count == 0) return;
                StockLot lot = _lots.SelectedRows[0].Tag as StockLot;
                if (lot == null) return;
                using (LotDialog ld = new LotDialog(lot, !_isNew)) { if (ld.ShowDialog(this) == DialogResult.OK) RefreshLots(); }
            };

            Panel lotButtons = new Panel();
            lotButtons.Dock = DockStyle.Top;
            lotButtons.Height = 40;
            lotButtons.BackColor = Theme.Bg;
            FlatButton entree = FlatButton.PrimaryBtn("Entree de stock (nouveau lot)");
            entree.Location = new Point(14, 6); entree.Width = 210;
            entree.Click += delegate { Movement("entree"); };
            lotButtons.Controls.Add(entree);
            FlatButton sortie = FlatButton.SecondaryBtn("Sortie");
            sortie.Location = new Point(234, 6); sortie.Width = 90;
            sortie.Click += delegate { Movement("sortie"); };
            lotButtons.Controls.Add(sortie);
            FlatButton ajust = FlatButton.SecondaryBtn("Ajustement");
            ajust.Location = new Point(334, 6); ajust.Width = 110;
            ajust.Click += delegate { Movement("ajustement"); };
            lotButtons.Controls.Add(ajust);
            FlatButton dellot = FlatButton.DangerBtn("Supprimer le lot");
            dellot.Location = new Point(454, 6); dellot.Width = 150;
            dellot.Click += delegate
            {
                if (_lots.SelectedRows.Count == 0) { Ui.Info(this, "Sélectionnez d'abord un lot dans la liste."); return; }
                StockLot lot = _lots.SelectedRows[0].Tag as StockLot;
                if (lot == null) return;
                if (Ui.Confirm(this, "Supprimer ce lot ?", "Lot " + lot.LotCode + " (" + lot.Quantite + ") sera supprimé. Cette action est journalisee.", true))
                {
                    Store.Data.StockLots.Remove(lot);
                    Store.Audit("stock.lot.delete", "stock_lot", lot.Id, "Lot " + lot.LotCode + " supprimé");
                    Store.Save();
                    RefreshLots();
                }
            };
            lotButtons.Controls.Add(dellot);

            Label movTitle = Ui.Caption("Historique des mouvements", true, 10);
            movTitle.Dock = DockStyle.Top;
            movTitle.Padding = new Padding(14, 4, 14, 4);
            _movs = new DataGridView();
            _movs.Dock = DockStyle.Fill;
            StyleGrid(_movs);
            _movs.Columns.Add("date", "Date");
            _movs.Columns.Add("type", "Type");
            _movs.Columns.Add("delta", "Variation");
            _movs.Columns.Add("user", "Utilisateur");
            _movs.Columns.Add("note", "Note");

            // ordre d'ajout inverse de l'ordre visuel (dernier ajoute = en haut)
            Controls.Add(_movs);
            Controls.Add(movTitle);
            Controls.Add(lotButtons);
            Controls.Add(_lots);
            Controls.Add(lotsTitle);
            Controls.Add(top);

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton cancel = FlatButton.SecondaryBtn("Fermer");
            cancel.Click += delegate { Close(); };
            FlatButton save = FlatButton.PrimaryBtn("Enregistrer");
            save.Click += Save;
            row.Controls.Add(cancel);
            row.Controls.Add(save);

            if (!_isNew) RefreshLots();
        }

        private void StyleGrid(DataGridView g)
        {
            g.BackgroundColor = Theme.Panel;
            g.BorderStyle = BorderStyle.None;
            g.RowHeadersVisible = false;
            g.AllowUserToAddRows = false;
            g.ReadOnly = true;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            g.DefaultCellStyle.Font = new Font("Segoe UI", 9f);
            g.DefaultCellStyle.SelectionBackColor = Theme.PrimaryLight;
            g.DefaultCellStyle.SelectionForeColor = Theme.Text;
            g.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 250, 252);
            g.GridColor = Theme.Border;
            g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            g.ColumnHeadersDefaultCellStyle.BackColor = Theme.Panel;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Panel;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersHeight = 30;
        }

        private void AddPair(TableLayoutPanel t, int row, string label, Control input)
        {
            Label l = new Label();
            l.Text = label;
            l.ForeColor = Theme.Muted;
            l.Dock = DockStyle.Fill;
            l.TextAlign = ContentAlignment.MiddleLeft;
            t.Controls.Add(l, 0, row);
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            input.Dock = DockStyle.Fill;
            t.Controls.Add(input, 1, row);
            t.SetColumnSpan(input, 3);
        }

        private void RefreshLots()
        {
            _lots.Rows.Clear();
            foreach (StockLot lot in Store.LotsFor(_item.Id))
            {
                DateTime exp;
                string expStr = string.IsNullOrEmpty(lot.ExpiresAt) ? "-" :
                    (DateTime.TryParse(lot.ExpiresAt, out exp) ? exp.ToString("dd/MM/yyyy") : lot.ExpiresAt);
                int idx = _lots.Rows.Add(lot.LotCode, lot.Quantite, expStr);
                _lots.Rows[idx].Tag = lot;
                if (!string.IsNullOrEmpty(lot.ExpiresAt) && DateTime.TryParse(lot.ExpiresAt, out exp) && exp < DateTime.Now.Date && lot.Quantite > 0)
                {
                    _lots.Rows[idx].DefaultCellStyle.ForeColor = Theme.Danger;
                }
            }
            _movs.Rows.Clear();
            foreach (StockMovement m in Store.MovementsFor(_item.Id))
            {
                DateTime d;
                DateTime.TryParse(m.CreatedAt, out d);
                _movs.Rows.Add(d.ToString("dd/MM/yyyy HH:mm"), m.Reason, (m.Delta > 0 ? "+" : "") + m.Delta, m.UserName, m.Note);
            }
        }

        private void Movement(string reason)
        {
            if (_isNew) { Ui.Error(this, "Enregistrez d'abord l'article (bouton Enregistrer)."); return; }
            List<StockLot> lots = Store.LotsFor(_item.Id).Where(l => l.Quantite > 0).ToList();
            if ((reason == "sortie" || reason == "ajustement") && lots.Count == 0)
            {
                Ui.Error(this, "Aucun lot disponible. Créez d'abord une entree de stock.");
                return;
            }
            Form f = new TvForm();
            f.Text = reason == "entree" ? "Entree de stock" : reason == "sortie" ? "Sortie de stock" : "Ajustement";
            f.Size = new Size(420, 300);
            f.StartPosition = FormStartPosition.CenterParent;
            f.AutoScaleMode = AutoScaleMode.Dpi;
            f.ShowInTaskbar = false;
            f.Font = new Font("Segoe UI", 9.5f);
            f.BackColor = Theme.Bg;

            // création des champs (l'ordre d'ajout sera inverse du visuel)
            Label qLab = Ui.Caption(reason == "entree" ? "Quantite recue" : "Quantite " + reason, false, 9);
            qLab.ForeColor = Theme.Muted; qLab.Dock = DockStyle.Top; qLab.Padding = new Padding(12, 12, 12, 2);
            TextBox qte = Ui.Input(); qte.Dock = DockStyle.Top; qte.Text = "1";

            if (reason == "entree")
            {
                Label cLab = Ui.Caption("Code du lot (facultatif)", false, 9);
                cLab.ForeColor = Theme.Muted; cLab.Dock = DockStyle.Top; cLab.Padding = new Padding(12, 8, 12, 2);
                TextBox code = Ui.Input(); code.Dock = DockStyle.Top;
                Label eLab = Ui.Caption("Peremption (facultatif)", false, 9);
                eLab.ForeColor = Theme.Muted; eLab.Dock = DockStyle.Top; eLab.Padding = new Padding(12, 8, 12, 2);
                DateTimePicker dp = Ui.DatePick(); dp.Dock = DockStyle.Top; dp.Checked = false;

                FlowLayoutRow row = new FlowLayoutRow(f);
                FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
                cancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
                FlatButton ok = FlatButton.PrimaryBtn("Valider");
                ok.Click += delegate
                {
                    int q;
                    if (!int.TryParse(qte.Text, out q) || q <= 0) { Ui.Error(f, "Quantite invalide."); return; }
                    StockLot lot = new StockLot();
                    lot.Id = Store.NewId();
                    lot.ItemId = _item.Id;
                    lot.LotCode = string.IsNullOrEmpty(code.Text.Trim()) ? "LOT-" + DateTime.Now.ToString("yyMMdd") : code.Text.Trim();
                    lot.Quantite = 0;
                    lot.ExpiresAt = dp.Checked ? dp.Value.ToString("yyyy-MM-dd") : "";
                    lot.ReceivedAt = Store.NowISO();
                    Store.Data.StockLots.Add(lot);
                    Store.AddMovement(_item, lot, q, "entree", "Entree lot " + lot.LotCode);
                    f.DialogResult = DialogResult.OK;
                    f.Close();
                };
                row.Controls.Add(cancel);
                row.Controls.Add(ok);

                f.Controls.Add(dp);
                f.Controls.Add(eLab);
                f.Controls.Add(code);
                f.Controls.Add(cLab);
                f.Controls.Add(qte);
                f.Controls.Add(qLab);
            }
            else
            {
                Label lLab = Ui.Caption("Lot concerne", false, 9);
                lLab.ForeColor = Theme.Muted; lLab.Dock = DockStyle.Top; lLab.Padding = new Padding(12, 8, 12, 2);
                ComboBox lotCombo = Ui.Combo(); lotCombo.Dock = DockStyle.Top;
                foreach (StockLot l in lots) lotCombo.Items.Add(l.LotCode + " (" + l.Quantite + " restants)");
                lotCombo.SelectedIndex = 0;
                Label nLab = Ui.Caption("Note (facultatif)", false, 9);
                nLab.ForeColor = Theme.Muted; nLab.Dock = DockStyle.Top; nLab.Padding = new Padding(12, 8, 12, 2);
                TextBox note = Ui.Input(); note.Dock = DockStyle.Top;

                FlowLayoutRow row = new FlowLayoutRow(f);
                FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
                cancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
                FlatButton ok = FlatButton.PrimaryBtn("Valider");
                ok.Click += delegate
                {
                    int q;
                    if (!int.TryParse(qte.Text, out q) || q == 0) { Ui.Error(f, "Quantite invalide."); return; }
                    StockLot lot = lots[lotCombo.SelectedIndex];
                    if (reason == "sortie" && q > lot.Quantite) { Ui.Error(f, "Quantite superieure au contenu du lot (" + lot.Quantite + ")."); return; }
                    bool expired = false;
                    DateTime exp = DateTime.MinValue;
                    if (!string.IsNullOrEmpty(lot.ExpiresAt) && DateTime.TryParse(lot.ExpiresAt, out exp) && exp < DateTime.Now.Date)
                        expired = true;
                    if (reason == "sortie" && expired)
                    {
                        if (!Ui.Confirm(f, "Lot PERIME", "Ce lot est perime depuis le " + exp.ToString("dd/MM/yyyy") + ".\nConfirmez malgre tout la sortie de ce lot perime ?", false))
                            return;
                    }
                    int delta = reason == "sortie" ? -q : q;
                    Store.AddMovement(_item, lot, delta, reason == "sortie" ? "sortie" : "ajustement",
                        note.Text + (expired && reason == "sortie" ? " [lot perime confirme]" : ""));
                    f.DialogResult = DialogResult.OK;
                    f.Close();
                };
                row.Controls.Add(cancel);
                row.Controls.Add(ok);

                f.Controls.Add(note);
                f.Controls.Add(nLab);
                f.Controls.Add(lotCombo);
                f.Controls.Add(lLab);
                f.Controls.Add(qte);
                f.Controls.Add(qLab);
            }
            if (f.ShowDialog(this) == DialogResult.OK)
            {
                RefreshLots();
            }
        }

        private void Save(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(_nom.Text.Trim())) { Ui.Error(this, "Le nom de l'article est obligatoire."); return; }
            int seuil;
            if (!int.TryParse(_seuil.Text, out seuil)) seuil = 5;
            _item.Nom = _nom.Text.Trim();
            _item.Sku = _sku.Text.Trim();
            _item.Categorie = _cat.Text.Trim();
            _item.Unite = _unite.Text.Trim();
            if (string.IsNullOrEmpty(_item.Unite)) _item.Unite = "unite";
            _item.SeuilAlerte = seuil;
            if (_fourn.SelectedIndex <= 0) _item.FournisseurId = "";
            else
            {
                Supplier s = Store.Suppliers().FirstOrDefault(x => x.Nom == (string)_fourn.Items[_fourn.SelectedIndex]);
                _item.FournisseurId = s != null ? s.Id : "";
            }
            if (_isNew)
            {
                _item.Id = Store.NewId();
                _item.Actif = true;
                Store.Data.StockItems.Add(_item);
                Store.Audit("stock.item.create", "stock_item", _item.Id, "Article créé : " + _item.Nom);
                _isNew = false;
            }
            else
            {
                Store.Audit("stock.item.update", "stock_item", _item.Id, "Article modifie : " + _item.Nom);
            }
            Store.Save();
            Ui.Notify("Article enregistré.");
            Close();
        }
    }

    public class LotDialog : TvForm
    {
        public LotDialog(StockLot lot, bool allowEdit)
        {
            Text = "Lot " + lot.LotCode;
            Size = new Size(380, 210);
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.Dpi;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            // ordre inverse du visuel
            DateTimePicker dp = Ui.DatePick(); dp.Dock = DockStyle.Top;
            DateTime exp;
            if (DateTime.TryParse(lot.ExpiresAt, out exp)) { dp.Value = exp; dp.Checked = true; } else dp.Checked = false;
            Controls.Add(dp);
            Label l2 = Ui.Caption("Peremption", false, 9); l2.ForeColor = Theme.Muted; l2.Dock = DockStyle.Top; l2.Padding = new Padding(12, 8, 12, 2);
            Controls.Add(l2);
            TextBox code = Ui.Input(); code.Dock = DockStyle.Top; code.Text = lot.LotCode;
            Controls.Add(code);
            Label l1 = Ui.Caption("Code du lot", false, 9); l1.ForeColor = Theme.Muted; l1.Dock = DockStyle.Top; l1.Padding = new Padding(12, 10, 12, 2);
            Controls.Add(l1);
            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Enregistrer");
            ok.Click += delegate
            {
                lot.LotCode = code.Text.Trim();
                lot.ExpiresAt = dp.Checked ? dp.Value.ToString("yyyy-MM-dd") : "";
                Store.Audit("stock.lot.update", "stock_lot", lot.Id, "Lot " + lot.LotCode + " mis a jour");
                Store.Save();
                Close();
            };
            row.Controls.Add(cancel);
            row.Controls.Add(ok);
        }
    }
}
