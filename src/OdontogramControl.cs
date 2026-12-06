using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace ToothVibe
{
    // ------------------------------------------------------------------
    // Odontogramme interactif FDI (charte GDI+, clic, selection).
    // ------------------------------------------------------------------
    public class ToothHit
    {
        public int Fdi;
        public RectangleF Rect;
    }

    public class OdontogramControl : Control
    {
        public string Mode = "adulte";   // adulte | enfant | mixte
        public int SelectedFdi = 0;
        public event Action SelectionChanged;
        public event Action DataChanged;

        private Patient _patient;
        private List<ToothHit> _hits = new List<ToothHit>();
        private int _hoverFdi = 0;
        private Font _fdiFont;
        private Font _cellFont;
        private Font _fdiBoldFont;

        public OdontogramControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Panel;
            _fdiFont = new Font("Segoe UI", 9f);
            _fdiBoldFont = new Font("Segoe UI", 9f, FontStyle.Bold);
            _cellFont = new Font("Segoe UI", 6.5f);
            Cursor = Cursors.Hand;
        }

        public void SetPatient(Patient p)
        {
            _patient = p;
            SelectedFdi = 0;
            Invalidate();
            if (SelectionChanged != null) SelectionChanged();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int fdi = HitTest(e.Location);
            if (fdi != _hoverFdi)
            {
                _hoverFdi = fdi;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverFdi = 0;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            int fdi = HitTest(e.Location);
            if (fdi > 0)
            {
                SelectedFdi = fdi;
                Invalidate();
                if (SelectionChanged != null) SelectionChanged();
            }
            base.OnMouseClick(e);
        }

        private int HitTest(Point p)
        {
            foreach (ToothHit h in _hits)
            {
                if (h.Rect.Contains(p)) return h.Fdi;
            }
            return 0;
        }

        public void NotifyDataChanged()
        {
            Invalidate();
            if (DataChanged != null) DataChanged();
        }

        // ---------------- geometrie ----------------

        private class CellGeom
        {
            public RectangleF Rect;
            public int Fdi;
            public bool IsUpper;
            public bool Small;
        }

        private List<CellGeom> BuildLayout()
        {
            List<CellGeom> list = new List<CellGeom>();
            if (Mode == "adulte" || Mode == "mixte")
            {
                AddRow(list, Fdi.PermUp, false, 0);
                AddRow(list, Fdi.PermDown, false, 0);
            }
            if (Mode == "enfant")
            {
                AddRow(list, Fdi.TempUp, false, -46);
                AddRow(list, Fdi.TempDown, false, 52);
            }
            else if (Mode == "mixte")
            {
                AddRow(list, Fdi.TempUp, true, -56);
                AddRow(list, Fdi.TempDown, true, 56);
            }
            return list;
        }

        private void AddRow(List<CellGeom> list, int[] fdisArray, bool small, float offsetY)
        {
            int count = fdisArray.Length;
            float slotW = 56;
            float totalW = slotW * count;
            float x0 = (ClientSize.Width - totalW) / 2f;
            float mid = (count - 1) / 2f;
            bool mainRow = !small || Mode == "enfant";
            float w = mainRow ? 48 : 34;
            float h = mainRow ? 58 : 40;
            for (int i = 0; i < count; i++)
            {
                int fdi = fdisArray[i];
                bool isUpper = Fdi.IsUpper(fdi);
                float curve = 0.5f * (i - mid) * (i - mid);
                float x = x0 + i * slotW + (slotW - w) / 2f;
                float y;
                if (isUpper) y = 96f + curve + offsetY;
                else y = 404f - curve + offsetY;
                CellGeom c = new CellGeom();
                c.Fdi = fdi;
                c.IsUpper = isUpper;
                c.Small = !mainRow;
                c.Rect = new RectangleF(x, y, w, h);
                list.Add(c);
            }
        }

        // ---------------- rendu ----------------

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            _hits.Clear();
            if (_patient == null) return;

            // ligne mediane
            using (Pen mid = new Pen(Theme.Border) { DashStyle = DashStyle.Dash })
            {
                g.DrawLine(mid, ClientSize.Width / 2f, 24, ClientSize.Width / 2f, 540);
            }
            TextRenderer.DrawText(g, "Droite (cote patient)", new Font("Segoe UI", 7.5f), new Rectangle(4, 78, 100, 30), Theme.Muted, TextFormatFlags.Left | TextFormatFlags.WordBreak);
            TextRenderer.DrawText(g, "Gauche (cote patient)", new Font("Segoe UI", 7.5f), new Rectangle(ClientSize.Width - 104, 78, 100, 30), Theme.Muted, TextFormatFlags.Right | TextFormatFlags.WordBreak);

            foreach (CellGeom c in BuildLayout())
            {
                DrawTooth(g, c);
                ToothHit hit = new ToothHit();
                hit.Fdi = c.Fdi;
                hit.Rect = new RectangleF(c.Rect.X - 3, c.Rect.Y - 3, c.Rect.Width + 6, c.Rect.Height + 6);
                _hits.Add(hit);
            }

            TextRenderer.DrawText(g, "Vue du praticien - numerotation FDI", new Font("Segoe UI", 8f),
                new Rectangle(0, ClientSize.Height - 24, ClientSize.Width, 20), Theme.Muted, TextFormatFlags.HorizontalCenter);
        }

        private void DrawTooth(Graphics g, CellGeom c)
        {
            ToothRec t = Store.Data.Teeth.FirstOrDefault(x => x.PatientId == _patient.Id && x.Fdi == c.Fdi);
            string presence = t != null ? t.Presence : "presente";
            RectangleF r = c.Rect;

            Color fill = Theme.ToothSain;
            switch (presence)
            {
                case "couronne": fill = Theme.ToothCouronne; break;
                case "implant": fill = Theme.ToothImplant; break;
                case "bridge_pilier": case "bridge_inter": case "prothese": fill = Theme.ToothProthese; break;
                case "absente": case "extraite": fill = Theme.ToothAbsent; break;
                case "incluse": case "agenesie": fill = Theme.ToothIncluse; break;
            }

            bool hasCells = presence == "presente" || presence == "couronne" || presence == "bridge_pilier" || presence == "prothese" || presence == "implant";

            using (GraphicsPath body = Ui.RoundPath(new Rectangle((int)r.X, (int)r.Y, (int)r.Width, (int)r.Height), 9))
            {
                using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, body);
                if (presence == "incluse" || presence == "agenesie")
                {
                    using (Pen p = new Pen(Theme.Muted) { DashStyle = DashStyle.Dash, Width = 1.6f }) g.DrawPath(p, body);
                }
                // contours
                if (c.Fdi == SelectedFdi)
                {
                    using (Pen p = new Pen(Theme.Primary, 2.4f)) g.DrawPath(p, body);
                }
                else if (c.Fdi == _hoverFdi)
                {
                    using (Pen p = new Pen(Theme.Accent, 1.8f)) g.DrawPath(p, body);
                }
                else
                {
                    using (Pen p = new Pen(Theme.Border, 1.2f)) g.DrawPath(p, body);
                }
            }

            if (!hasCells)
            {
                float pad = 7f;
                using (Pen p = new Pen(Color.FromArgb(120, 30, 41, 59), 1.8f))
                {
                    g.DrawLine(p, r.X + pad, r.Y + pad, r.Right - pad, r.Bottom - pad);
                    g.DrawLine(p, r.Right - pad, r.Y + pad, r.X + pad, r.Bottom - pad);
                }
            }
            else if (!c.Small)
            {
                DrawFaces(g, c, t);
            }
            else
            {
                // dents temporaires (rangee mixte) : pastille si carie/restauration
                List<SurfaceRec> surfaces = t != null ? Store.SurfacesFor(t.Id) : new List<SurfaceRec>();
                if (surfaces.Any(s => s.Caries))
                {
                    using (SolidBrush b = new SolidBrush(Theme.ToothCarie)) g.FillEllipse(b, r.X + r.Width / 2 - 6, r.Y + r.Height / 2 - 6, 12, 12);
                }
                else if (surfaces.Any(s => !string.IsNullOrEmpty(s.Restauration)))
                {
                    using (SolidBrush b = new SolidBrush(Theme.ToothResto)) g.FillEllipse(b, r.X + r.Width / 2 - 6, r.Y + r.Height / 2 - 6, 12, 12);
                }
            }

            // numero FDI
            float labelY = c.IsUpper ? r.Y - 8 : r.Bottom + (c.Small ? 14 : 10);
            Font fnt = (c.Fdi == SelectedFdi) ? _fdiBoldFont : _fdiFont;
            Color lc = (c.Fdi == SelectedFdi) ? Theme.Primary : Theme.Muted;
            TextRenderer.DrawText(g, c.Fdi.ToString(), fnt,
                new Rectangle((int)(r.X - 10), (int)(labelY - 9), (int)(r.Width + 20), 18), lc,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        private void DrawFaces(Graphics g, CellGeom c, ToothRec t)
        {
            string[] faces = Fdi.Surfaces(c.Fdi);
            List<SurfaceRec> surfaces = t != null ? Store.SurfacesFor(t.Id) : new List<SurfaceRec>();
            RectangleF r = c.Rect;
            bool leftHalf = Fdi.Quadrant(c.Fdi) == 1 || Fdi.Quadrant(c.Fdi) == 4;
            float cw = 17f, ch = 17f;
            float colMid = r.X + r.Width / 2 - cw / 2;
            float colLeft = r.X + 4;
            float colRight = r.Right - cw - 4;
            float rowTop = r.Y + 4;
            float rowMid = r.Y + r.Height / 2 - ch / 2;
            float rowBot = r.Bottom - ch - 4;

            Dictionary<string, PointF> pos = new Dictionary<string, PointF>();
            if (c.IsUpper)
            {
                pos["V"] = new PointF(colMid, rowTop);
                pos["L"] = new PointF(colMid, rowBot);
            }
            else
            {
                pos["V"] = new PointF(colMid, rowBot);
                pos["L"] = new PointF(colMid, rowTop);
            }
            pos["M"] = leftHalf ? new PointF(colRight, rowMid) : new PointF(colLeft, rowMid);
            pos["D"] = leftHalf ? new PointF(colLeft, rowMid) : new PointF(colRight, rowMid);
            pos[faces[1]] = new PointF(colMid, rowMid);

            foreach (string face in faces)
            {
                if (!pos.ContainsKey(face)) continue;
                PointF p = pos[face];
                SurfaceRec s = surfaces.FirstOrDefault(x => x.Surface == face);
                RectangleF cell = new RectangleF(p.X, p.Y, cw, ch);
                Color cellFill = Color.FromArgb(245, 250, 252);
                Color letter = Theme.Muted;
                if (s != null && s.Caries) { cellFill = Theme.ToothCarie; letter = Color.White; }
                else if (s != null && !string.IsNullOrEmpty(s.Restauration)) { cellFill = Theme.ToothResto; letter = Color.White; }
                using (GraphicsPath gp = Ui.RoundPath(new Rectangle((int)cell.X, (int)cell.Y, (int)cell.Width, (int)cell.Height), 3))
                {
                    using (SolidBrush b = new SolidBrush(cellFill)) g.FillPath(b, gp);
                }
                TextRenderer.DrawText(g, face, _cellFont,
                    new Rectangle((int)cell.X, (int)cell.Y + 1, (int)cell.Width, (int)cell.Height), letter,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }

    // ------------------------------------------------------------------
    // Panneau lateral : detail d'une dent (faces, caries, actes, imagerie).
    // ------------------------------------------------------------------
    public class OdontoPanel : Panel
    {
        public Action<Patient, int> OnAddActe;
        public Action<Patient> OnDataChanged;
        public Action<PFile> OnOpenFile;

        private Patient _patient;
        private int _fdi = 0;
        private Label _title;
        private Label _sub;
        private ComboBox _presence;
        private TableLayoutPanel _faces;
        private TextBox _notes;
        private Panel _actesList;
        private Panel _filesList;
        private FlatButton _addActe;

        public OdontoPanel()
        {
            BackColor = Theme.Bg;
            AutoScroll = true;
            Padding = new Padding(14, 14, 14, 14);

            _title = new Label();
            _title.Font = new Font("Segoe UI", 26f, FontStyle.Bold);
            _title.ForeColor = Theme.Primary;
            _title.AutoSize = true;
            _title.Dock = DockStyle.Top;
            _sub = Ui.Muted("");
            _sub.Dock = DockStyle.Top;
            _sub.Padding = new Padding(0, 0, 0, 10);

            Label pres = Ui.Caption("Statut de la dent", false, 9); pres.ForeColor = Theme.Muted; pres.Dock = DockStyle.Top;
            _presence = Ui.Combo(); _presence.Dock = DockStyle.Top;
            foreach (string k in Labels.PresenceKeys) _presence.Items.Add(Labels.Presence(k));
            _presence.SelectedIndexChanged += PresenceChanged;

            Label faceTitle = Ui.Caption("Faces (saisie praticien)", true, 10);
            faceTitle.Dock = DockStyle.Top;
            faceTitle.Padding = new Padding(0, 14, 0, 4);

            _faces = new TableLayoutPanel();
            _faces.Dock = DockStyle.Top;
            _faces.AutoSize = true;
            _faces.ColumnCount = 3;
            _faces.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12f));
            _faces.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46f));
            _faces.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42f));

            Label notesTitle = Ui.Caption("Note sur la dent", false, 9); notesTitle.ForeColor = Theme.Muted; notesTitle.Dock = DockStyle.Top;
            _notes = new TextBox();
            _notes.Multiline = true; _notes.Height = 46; _notes.Dock = DockStyle.Top;
            _notes.BorderStyle = BorderStyle.FixedSingle;
            _notes.Font = new Font("Segoe UI", 9.5f);
            _notes.Leave += NotesChanged;

            _addActe = FlatButton.PrimaryBtn("Ajouter un acte sur cette dent");
            _addActe.Dock = DockStyle.Top;
            _addActe.Click += delegate { if (OnAddActe != null && _fdi > 0) OnAddActe(_patient, _fdi); };

            Label actesTitle = Ui.Caption("Actes de la dent", true, 10);
            actesTitle.Dock = DockStyle.Top;
            actesTitle.Padding = new Padding(0, 14, 0, 4);
            _actesList = new Panel();
            _actesList.Dock = DockStyle.Top;
            _actesList.AutoScroll = false;
            _actesList.Height = 10;

            Label filesTitle = Ui.Caption("Imagerie et scans lies", true, 10);
            filesTitle.Dock = DockStyle.Top;
            filesTitle.Padding = new Padding(0, 14, 0, 4);
            _filesList = new Panel();
            _filesList.Dock = DockStyle.Top;
            _filesList.Height = 10;

            // ordre d'empilement inverse de l'ordre visuel (dernier ajoute = en haut)
            Controls.Add(_filesList);
            Controls.Add(filesTitle);
            Controls.Add(_actesList);
            Controls.Add(actesTitle);
            Controls.Add(_addActe);
            Controls.Add(_notes);
            Controls.Add(notesTitle);
            Controls.Add(_faces);
            Controls.Add(faceTitle);
            Controls.Add(_presence);
            Controls.Add(pres);
            Controls.Add(_sub);
            Controls.Add(_title);
        }

        public void ShowTooth(Patient p, int fdi)
        {
            _patient = p;
            _fdi = fdi;
            if (fdi <= 0)
            {
                _title.Text = "—";
                _sub.Text = "Cliquez sur une dent du schema pour afficher son detail.";
                _presence.Visible = false;
                _faces.Visible = false;
                _notes.Visible = false;
                _addActe.Visible = false;
                HideList(_actesList);
                HideList(_filesList);
                return;
            }
            _presence.Visible = true;
            _faces.Visible = true;
            _notes.Visible = true;
            _addActe.Visible = true;

            ToothRec t = Store.GetOrCreateTooth(p.Id, fdi);
            _title.Text = fdi.ToString();
            _sub.Text = Fdi.ToothName(fdi) + " - dentition " + Fdi.Dentition(fdi) + " - quadrant " + Fdi.Quadrant(fdi);
            _presence.SelectedIndex = Array.IndexOf(Labels.PresenceKeys, t.Presence);
            if (_presence.SelectedIndex < 0) _presence.SelectedIndex = 0;
            _notes.Text = t.Notes ?? "";

            // faces
            _faces.Controls.Clear();
            _faces.RowCount = 0;
            foreach (string face in Fdi.Surfaces(fdi))
            {
                SurfaceRec s = Store.GetOrCreateSurface(t.Id, face);
                int row = _faces.RowCount;
                _faces.RowCount = row + 1;
                _faces.RowStyles.Add(new RowStyle(SizeType.AutoSize));

                Label fl = new Label();
                fl.Text = face;
                fl.Dock = DockStyle.Fill;
                fl.TextAlign = ContentAlignment.MiddleCenter;
                fl.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
                fl.ForeColor = Theme.Primary;
                _faces.Controls.Add(fl, 0, row);

                CheckBox carie = new CheckBox();
                carie.Text = "Carie (saisie praticien)";
                carie.Dock = DockStyle.Fill;
                carie.Checked = s.Caries;
                carie.Font = new Font("Segoe UI", 9f);
                carie.CheckedChanged += delegate
                {
                    SurfaceRec rec = Store.GetOrCreateSurface(t.Id, face);
                    rec.Caries = carie.Checked;
                    Store.SaveSurface(rec, p.Id, fdi);
                    if (OnDataChanged != null) OnDataChanged(p);
                };
                _faces.Controls.Add(carie, 1, row);

                ComboBox resto = Ui.Combo();
                resto.Dock = DockStyle.Fill;
                foreach (string lbl in Labels.RestoLabels)
                {
                    resto.Items.Add(lbl == "" ? "Aucune restauration" : lbl);
                }
                resto.SelectedIndex = Math.Max(0, Array.IndexOf(Labels.RestoLabels, s.Restauration ?? ""));
                resto.SelectedIndexChanged += delegate
                {
                    SurfaceRec rec = Store.GetOrCreateSurface(t.Id, face);
                    rec.Restauration = Labels.RestoLabels[resto.SelectedIndex];
                    Store.SaveSurface(rec, p.Id, fdi);
                    if (OnDataChanged != null) OnDataChanged(p);
                };
                _faces.Controls.Add(resto, 2, row);
            }

            // actes
            FillList(_actesList, Store.ActesForTooth(p.Id, fdi).Select(a => new MiniItem(a.Libelle, FmtDate(a.Date) + (string.IsNullOrEmpty(a.Surfaces) ? "" : " - faces " + a.Surfaces), true, delegate
            {
                if (Ui.Confirm(FindForm(), "Supprimer cet acte ?", "L'acte \"" + a.Libelle + "\" sera supprime du dossier. Cette action est journalisee.", true))
                {
                    Store.DeleteActe(a);
                    if (OnDataChanged != null) OnDataChanged(p);
                }
            })).ToList(), "Aucun acte enregistre sur cette dent.");

            // fichiers lies
            List<PFile> files = Store.FilesFor(p.Id).Where(f => f.ToothFdi == fdi).ToList();
            List<MiniItem> items = new List<MiniItem>();
            foreach (PFile f in files)
            {
                PFile captured = f;
                items.Add(new MiniItem(captured.OriginalName,
                    (captured.Kind == "imaging" ? Labels.Modality(captured.Modality) : (captured.Kind == "scan3d" ? "Scan 3D" : "Document")), true, delegate
                {
                    if (OnOpenFile != null) OnOpenFile(captured);
                }));
            }
            FillList(_filesList, items, "Aucune radio ni scan lie a cette dent.\nDepuis l'onglet Imagerie, liez un fichier a la dent " + fdi + ".");
        }

        private void HideList(Panel p)
        {
            p.Controls.Clear();
            p.Height = 0;
        }

        private string FmtDate(string d)
        {
            DateTime dt;
            if (DateTime.TryParse(d, out dt)) return dt.ToString("dd/MM/yyyy");
            return d ?? "";
        }

        private void FillList(Panel host, List<MiniItem> items, string emptyText)
        {
            host.Controls.Clear();
            host.SuspendLayout();
            if (items.Count == 0)
            {
                Label l = Ui.Muted(emptyText);
                l.Dock = DockStyle.Top;
                l.MaximumSize = new Size(300, 0);
                l.AutoSize = true;
                host.Controls.Add(l);
                host.Height = l.PreferredHeight + 4;
            }
            else
            {
                int y = 0;
                foreach (MiniItem it in items)
                {
                    Panel row = new Panel();
                    row.BackColor = Theme.Panel;
                    row.Width = host.Width;
                    row.Height = it.HasAction ? 52 : 46;
                    row.Dock = DockStyle.Top;
                    if (it.HasAction)
                    {
                        row.Cursor = Cursors.Hand;
                        row.MouseClick += delegate(object s, MouseEventArgs e) { if (it.Action != null) it.Action(); };
                    }
                    Label t1 = Ui.Caption(it.Title, true, 9.5f);
                    t1.Location = new Point(10, 6);
                    t1.MaximumSize = new Size(row.Width - 60, 0);
                    t1.AutoSize = true;
                    row.Controls.Add(t1);
                    Label t2 = Ui.Muted(it.Sub);
                    t2.Location = new Point(10, 24);
                    t2.MaximumSize = new Size(row.Width - 60, 0);
                    t2.AutoSize = true;
                    row.Controls.Add(t2);
                    if (it.IsDelete)
                    {
                        IconBox del = new IconBox("trash", 16, Theme.Muted);
                        del.Location = new Point(row.Width - 26, 14);
                        del.Cursor = Cursors.Hand;
                        del.MouseClick += delegate(object s, MouseEventArgs e) { if (it.Action != null) it.Action(); };
                        row.Controls.Add(del);
                    }
                    else if (it.HasAction)
                    {
                        IconBox eye = new IconBox("eye", 16, Theme.Primary);
                        eye.Location = new Point(row.Width - 26, 14);
                        row.Controls.Add(eye);
                    }
                    host.Controls.Add(row);
                    y += row.Height;
                    row.BringToFront();
                }
                host.Height = y;
            }
            host.ResumeLayout();
        }

        private void PresenceChanged(object sender, EventArgs e)
        {
            if (_fdi <= 0 || _patient == null) return;
            ToothRec t = Store.GetOrCreateTooth(_patient.Id, _fdi);
            t.Presence = Labels.PresenceKeys[Math.Max(0, _presence.SelectedIndex)];
            Store.SaveTooth(t, _patient.Id);
            if (OnDataChanged != null) OnDataChanged(_patient);
        }

        private void NotesChanged(object sender, EventArgs e)
        {
            if (_fdi <= 0 || _patient == null) return;
            ToothRec t = Store.GetOrCreateTooth(_patient.Id, _fdi);
            t.Notes = _notes.Text;
            Store.SaveTooth(t, _patient.Id);
        }
    }

    public class MiniItem
    {
        public string Title;
        public string Sub;
        public bool IsDelete;
        public bool HasAction;
        public Action Action;

        public MiniItem(string title, string sub, bool hasAction, Action action)
        {
            Title = title; Sub = sub; HasAction = hasAction; Action = action;
        }
    }
}
