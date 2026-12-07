// Agenda : page + grille GDI+ (jour / semaine / mois), glisser-deposer,
// redimensionnement, conflits, statuts, annuler/refaire, impression, .ics.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace ToothVibe
{
    // ------------------------------------------------------------------
    // Grille d'agenda (rendu GDI+ double tampon, aucune limite de volume :
    // seuls les rendez-vous de la periode affichee sont dessines).
    // ------------------------------------------------------------------
    public class AgendaGrid : Control
    {
        // propriete (pas un champ) : un champ public d'un controle provoque
        // l'avertissement CS1690 a chaque appel de membre sur sa valeur.
        private DateTime _anchorDate = DateTime.Today;
        public DateTime AnchorDate
        {
            get { return _anchorDate; }
            set { _anchorDate = value; }
        }
        public string View = "semaine";          // jour | semaine | mois
        public string GroupBy = "praticien";    // praticien | salle (vue jour)
        public int WeekDays = 5;                // 5 | 6 | 7 (vue semaine)
        public bool HideNames = false;
        public string PraticienFilter = "";     // "" = tous
        public float Zoom = 1.0f;               // pixels par minute de base
        public bool LunchBreak = true;

        private string _selectedId = "";
        private string _clipboardId = "";
        private Dictionary<string, Rectangle> _hitRects = new Dictionary<string, Rectangle>();
        private List<AgendaUndo> _undo = new List<AgendaUndo>();
        private List<AgendaUndo> _redo = new List<AgendaUndo>();

        private Appointment _dragAppt;
        private bool _dragging = false;
        private bool _resizing = false;
        private Point _dragStart;
        private DateTime _dragOldStart;
        private int _dragOldDur;
        private Rectangle _ghost;

        private int _timeGutter = 64;
        private int _headH = 30;
        private int _monthHead = 26;

        public event Action<DateTime, string> RequestNew;    // (creneau, ressourceId)
        public event Action<Appointment> RequestOpen;

        public AgendaGrid()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Panel;
            Cursor = Cursors.Default;
            _headH = Math.Max(26, Font.Height + 12);
        }

        // ---------------- geographie ----------------

        private int StartHour { get { return Math.Max(0, Store.Data.Settings.AgendaStartHour); } }
        private int EndHour { get { return Math.Min(23, Math.Max(StartHour + 1, Store.Data.Settings.AgendaEndHour)); } }
        private int Slot { get { int s = Store.Data.Settings.AgendaSlotMin; return s < 5 ? 5 : s; } }
        private float PxPerMin { get { return 1.1f * Zoom; } }

        private List<DateTime> WeekDates()
        {
            List<DateTime> days = new List<DateTime>();
            DateTime monday = AnchorDate.Date.AddDays(-(int)AnchorDate.DayOfWeek + 1);
            for (int i = 0; i < WeekDays; i++) days.Add(monday.AddDays(i));
            return days;
        }

        private List<PraticienInfo> VisiblePraticiens()
        {
            List<PraticienInfo> all = Store.Praticiens();
            if (PraticienFilter.Length > 0) return all.FindAll(p => p.Id == PraticienFilter);
            return all;
        }

        // ---------------- rendu ----------------

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            _hitRects.Clear();
            if (View == "mois") { PaintMonth(g); return; }
            PaintTimeGrid(g);
        }

        private void PaintMonth(Graphics g)
        {
            DateTime first = new DateTime(AnchorDate.Year, AnchorDate.Month, 1);
            int days = DateTime.DaysInMonth(AnchorDate.Year, AnchorDate.Month);
            int lead = (int)first.DayOfWeek - 1;
            if (lead < 0) lead = 6;
            int rows = (lead + days + 6) / 7;
            float colW = (float)Width / 7f;
            float rowH = (float)(Height - _monthHead) / rows;
            string[] names = new string[] { "Lun", "Mar", "Mer", "Jeu", "Ven", "Sam", "Dim" };
            using (Font hf = new Font("Segoe UI", 9f, FontStyle.Bold))
            using (SolidBrush mut = new SolidBrush(Theme.Muted))
            {
                for (int i = 0; i < 7; i++)
                    g.DrawString(names[i], hf, mut, i * colW + 6, 4);
            }
            for (int cell = 0; cell < rows * 7; cell++)
            {
                int d = cell - lead + 1;
                int cx = cell % 7, cy = cell / 7;
                RectangleF r = new RectangleF(cx * colW, _monthHead + cy * rowH, colW - 1, rowH - 1);
                bool inMonth = d >= 1 && d <= days;
                DateTime date = inMonth ? new DateTime(AnchorDate.Year, AnchorDate.Month, d) : DateTime.MinValue;
                bool closed = inMonth && Store.ClosureNameAt("", date, 0).Length > 0 &&
                              Store.Data.Closures.Exists(c => c.Date == date.ToString("yyyy-MM-dd") && c.PraticienId == "" && c.AllDay);
                using (SolidBrush b = new SolidBrush(!inMonth ? Theme.Bg : (closed ? Color.FromArgb(241, 245, 249) : Color.White)))
                    g.FillRectangle(b, r);
                g.DrawRectangle(Pens.White, r.X, r.Y, r.Width, r.Height);
                if (!inMonth) continue;
                if (date.Date == DateTime.Today)
                    using (Pen p = new Pen(Theme.Primary, 2)) g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height);
                using (Font df = new Font("Segoe UI", 9f, date.Date == DateTime.Today ? FontStyle.Bold : FontStyle.Regular))
                using (SolidBrush dayB = new SolidBrush(date.Date == DateTime.Today ? Theme.Primary : Theme.Text))
                    g.DrawString(d.ToString(), df, dayB, r.X + 6, r.Y + 4);
                if (closed)
                    using (SolidBrush mut = new SolidBrush(Theme.Muted))
                    using (Font sf = new Font("Segoe UI", 7.5f))
                        g.DrawString("Fermé", sf, mut, r.X + 26, r.Y + 5);
                // puces de rendez-vous (3 max + compteur)
                List<Appointment> day = Store.ApptsForDay(date);
                int shown = 0;
                float yy = r.Y + 22;
                using (Font sf = new Font("Segoe UI", 8f))
                {
                    foreach (Appointment a in day)
                    {
                        if (shown >= 3)
                        {
                            using (SolidBrush mut = new SolidBrush(Theme.Muted))
                                g.DrawString("+" + (day.Count - 3) + " autres", sf, mut, r.X + 8, yy);
                            break;
                        }
                        ApptType t = Store.GetApptType(a.TypeId);
                        Color c = t != null ? Color.FromArgb(t.Couleur) : Theme.Primary;
                        Patient p = Store.GetPatient(a.PatientId);
                        string label = a.StartDt.ToString("HH:mm") + " " + (HideNames ? "Rendez-vous" : a.DisplayContact(p));
                        using (SolidBrush dot = new SolidBrush(c))
                            g.FillEllipse(dot, r.X + 7, yy + 3, 6, 6);
                        using (SolidBrush tx = new SolidBrush(a.Active ? Theme.Text : Theme.Muted))
                            g.DrawString(label, sf, tx, r.X + 17, yy);
                        yy += 15;
                        shown++;
                    }
                }
            }
        }

        private void PaintTimeGrid(Graphics g)
        {
            bool dayView = View == "jour";
            List<DateTime> days = dayView ? new List<DateTime> { AnchorDate.Date } : WeekDates();
            int nCols = days.Count;
            List<string> resIds = new List<string>();
            List<string> resNames = new List<string>();
            List<Color> resColors = new List<Color>();
            if (dayView)
            {
                if (GroupBy == "salle")
                {
                    foreach (Room r in Store.Rooms())
                    {
                        resIds.Add(r.Id); resNames.Add(r.Nom); resColors.Add(Color.FromArgb(r.Couleur));
                    }
                }
                else
                {
                    foreach (PraticienInfo p in VisiblePraticiens())
                    {
                        resIds.Add(p.Id); resNames.Add(p.DisplayName); resColors.Add(Color.FromArgb(p.Couleur));
                    }
                }
                nCols = Math.Max(1, resIds.Count);
            }

            float colW = (float)(Width - _timeGutter) / nCols;
            float gridTop = _headH;
            float gridH = Height - _headH - 2;
            int fromMin = StartHour * 60;
            int toMin = EndHour * 60;
            float pxMin = PxPerMin;

            // fond
            g.FillRectangle(Brushes.White, _timeGutter, gridTop, Width - _timeGutter, gridH);

            // en-tetes colonnes
            using (Font hf = new Font("Segoe UI", 9f, FontStyle.Bold))
            using (SolidBrush mut = new SolidBrush(Theme.Muted))
            using (SolidBrush txt = new SolidBrush(Theme.Text))
            {
                for (int c = 0; c < nCols; c++)
                {
                    RectangleF hr = new RectangleF(_timeGutter + c * colW, 0, colW, _headH);
                    g.FillRectangle(new SolidBrush(Theme.Bg), hr);
                    string title;
                    if (dayView) title = resNames.Count > c ? resNames[c] : "-";
                    else
                    {
                        DateTime d = days[c];
                        bool closed = Store.ClosureNameAt("", d, 0).Length > 0 &&
                                      Store.Data.Closures.Exists(cl => cl.Date == d.ToString("yyyy-MM-dd") && cl.PraticienId == "" && cl.AllDay);
                        title = d.ToString("ddd dd/MM", CultureInfo.CurrentCulture) + (closed ? "  (fermé)" : "");
                    }
                    SizeF ts = g.MeasureString(title, hf);
                    g.DrawString(title, hf, txt, hr.X + (colW - ts.Width) / 2, (_headH - ts.Height) / 2);
                }
            }

            // heures + lignes
            using (Font tf = new Font("Segoe UI", 8.5f))
            using (SolidBrush mut = new SolidBrush(Theme.Muted))
            using (Pen minor = new Pen(Color.FromArgb(241, 245, 249)))
            using (Pen major = new Pen(Color.FromArgb(203, 213, 225)))
            {
                for (int m = fromMin; m <= toMin; m += Slot)
                {
                    float y = gridTop + (m - fromMin) * pxMin;
                    g.DrawLine(m % 60 == 0 ? major : minor, _timeGutter, y, Width, y);
                    if (m % 60 == 0)
                        g.DrawString((m / 60).ToString("00") + ":00", tf, mut, 4, y - 8);
                }
            }

            // plages fermees (hors horaires / conges / feries) en gris
            using (SolidBrush closedBg = new SolidBrush(Color.FromArgb(241, 245, 249)))
            using (Font sf = new Font("Segoe UI", 8f))
            using (SolidBrush mut = new SolidBrush(Theme.Muted))
            {
                for (int c = 0; c < nCols; c++)
                {
                    DateTime date = days[c];
                    string pid = dayView && resIds.Count > c ? resIds[c] : "";
                    float x = _timeGutter + c * colW;
                    bool allClosed = Store.ClosureNameAt(pid, date, 0).Length > 0 &&
                                     Store.Data.Closures.Exists(cl => cl.Date == date.ToString("yyyy-MM-dd") &&
                                         (cl.PraticienId == pid || cl.PraticienId == "") && cl.AllDay);
                    if (allClosed)
                    {
                        g.FillRectangle(closedBg, x, gridTop, colW - 1, gridH);
                        string lbl = "Fermé : " + Store.ClosureNameAt(pid, date, 0);
                        g.DrawString(lbl, sf, mut, x + 8, gridTop + 6);
                        continue;
                    }
                    List<KeyValuePair<int, int>> ranges = Store.OpenRanges(pid, date);
                    if (ranges.Count == 0) continue;
                    // griser hors plages ouvertes
                    int cursor = fromMin;
                    foreach (KeyValuePair<int, int> kv in ranges.OrderBy(k => k.Key))
                    {
                        if (kv.Key > cursor)
                        {
                            float y1 = gridTop + (cursor - fromMin) * pxMin;
                            float y2 = gridTop + (Math.Min(kv.Key, toMin) - fromMin) * pxMin;
                            if (y2 > y1) g.FillRectangle(closedBg, x, y1, colW - 1, y2 - y1);
                        }
                        cursor = Math.Max(cursor, kv.Value);
                        // pause dejeuner repliable : grisee en plus clair
                        if (LunchBreak && kv.Value < 14 * 60)
                        {
                            float ly1 = gridTop + (kv.Value - fromMin) * pxMin;
                            float ly2 = gridTop + (Math.Min(14 * 60, toMin) - fromMin) * pxMin;
                            if (ly2 > ly1)
                                using (SolidBrush lb = new SolidBrush(Color.FromArgb(248, 250, 252)))
                                    g.FillRectangle(lb, x, ly1, colW - 1, ly2 - ly1);
                        }
                    }
                    if (toMin > cursor)
                    {
                        float y1 = gridTop + (cursor - fromMin) * pxMin;
                        g.FillRectangle(closedBg, x, y1, colW - 1, gridTop + (toMin - fromMin) * pxMin - y1);
                    }
                }
            }

            // ligne de l'heure courante
            if (days.Exists(d => d.Date == DateTime.Today))
            {
                int nowMin = DateTime.Now.Hour * 60 + DateTime.Now.Minute;
                if (nowMin >= fromMin && nowMin <= toMin)
                {
                    int col = days.FindIndex(d => d.Date == DateTime.Today);
                    float x = dayView ? _timeGutter : (_timeGutter + col * colW);
                    float x2 = dayView ? _timeGutter + nCols * colW : x + colW;
                    float y = gridTop + (nowMin - fromMin) * pxMin;
                    using (Pen red = new Pen(Theme.Danger, 1.6f))
                        g.DrawLine(red, x, y, x2, y);
                }
            }

            // rendez-vous de la periode
            foreach (DateTime day in days)
            {
                foreach (Appointment a in Store.ApptsForDay(day))
                {
                    if (dayView)
                    {
                        string key = GroupBy == "salle" ? a.RoomId : a.PraticienId;
                        int c = resIds.IndexOf(key);
                        if (c < 0) continue;
                        if (GroupBy != "salle" && PraticienFilter.Length > 0 && a.PraticienId != PraticienFilter) continue;
                        DrawAppt(g, a, _timeGutter + c * colW, colW, gridTop, fromMin, pxMin);
                    }
                    else
                    {
                        int c = days.FindIndex(d => d.Date == a.StartDt.Date);
                        if (c < 0) continue;
                        DrawAppt(g, a, _timeGutter + c * colW, colW, gridTop, fromMin, pxMin);
                    }
                }
            }

            // fantome de deplacement
            if (_dragging && _ghost.Width > 0)
            {
                using (Pen p = new Pen(Theme.Primary, 1.5f))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(40, Theme.Primary)))
                {
                    g.FillRectangle(b, _ghost);
                    g.DrawRectangle(p, _ghost);
                }
            }
        }

        private void DrawAppt(Graphics g, Appointment a, float x, float colW, float gridTop, int fromMin, float pxMin)
        {
            DateTime s = a.StartDt;
            if (s == DateTime.MinValue) return;
            int startMin = s.Hour * 60 + s.Minute;
            float y = gridTop + (startMin - fromMin) * pxMin;
            float h = Math.Max(14f, a.DurationMin * pxMin - 2);
            RectangleF r = new RectangleF(x + 2, y, colW - 5, h);
            ApptType t = Store.GetApptType(a.TypeId);
            Color typeC = t != null ? Color.FromArgb(t.Couleur) : Theme.Primary;
            User pr = Store.Data.Users.Find(u => u.Id == a.PraticienId);
            Color pracC = pr != null ? Color.FromArgb(pr.Couleur) : Theme.Muted;

            bool inactive = !a.Active;
            Color back = ControlPaint.Light(typeC, 0.72f);
            if (inactive) back = Color.FromArgb(226, 232, 240);
            if (a.Status == "arrive" || a.Status == "en_salle" || a.Status == "en_soins") back = ControlPaint.Light(typeC, 0.45f);
            using (SolidBrush b = new SolidBrush(back)) g.FillRectangle(b, r);
            using (SolidBrush lb = new SolidBrush(pracC)) g.FillRectangle(lb, r.X, r.Y, 3, r.Height);
            if (_selectedId == a.Id)
                using (Pen selPen = new Pen(Theme.Primary, 2f)) g.DrawRectangle(selPen, r.X, r.Y, r.Width, r.Height);
            else
                g.DrawRectangle(Pens.White, r.X, r.Y, r.Width, r.Height);

            Patient p = Store.GetPatient(a.PatientId);
            string l1 = s.ToString("HH:mm", CultureInfo.CurrentCulture) + "-" + s.AddMinutes(a.DurationMin).ToString("HH:mm") + " " +
                       (HideNames ? "Rendez-vous" : a.DisplayContact(p));
            string l2 = (t != null ? t.Libelle : "") + (inactive && a.CancelReason.Length > 0 ? " (" + a.CancelReason + ")" : "");
            using (Font f1 = new Font("Segoe UI", 8.25f, inactive ? FontStyle.Strikeout : FontStyle.Bold))
            using (Font f2 = new Font("Segoe UI", 8f))
            using (SolidBrush tx = new SolidBrush(inactive ? Theme.Muted : Theme.Text))
            using (SolidBrush tx2 = new SolidBrush(Color.FromArgb(71, 85, 105)))
            using (StringFormat fmt = new StringFormat())
            {
                fmt.FormatFlags = StringFormatFlags.NoWrap;
                fmt.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString(l1, f1, tx, new RectangleF(r.X + 6, r.Y + 2, r.Width - 8, 13), fmt);
                if (h > 30) g.DrawString(l2, f2, tx2, new RectangleF(r.X + 6, r.Y + 15, r.Width - 8, 12), fmt);
                if (h > 44 && a.Notes.Length > 0)
                    g.DrawString(a.Notes, f2, tx2, new RectangleF(r.X + 6, r.Y + 28, r.Width - 8, h - 30), fmt);
            }
            _hitRects[a.Id] = new Rectangle((int)r.X, (int)r.Y, (int)r.Width, (int)r.Height);
        }

        // ---------------- interactions ----------------

        private Appointment ApptAt(Point p)
        {
            foreach (KeyValuePair<string, Rectangle> kv in _hitRects)
                if (kv.Value.Contains(p))
                    return Store.GetAppt(kv.Key);
            return null;
        }

        private Point SlotAt(Point p)
        {
            // colonne (date/ressource) + minutes visees
            return p;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Appointment a = ApptAt(e.Location);
            if (a != null)
            {
                _selectedId = a.Id;
                Rectangle r = _hitRects[a.Id];
                _resizing = e.Y >= r.Bottom - 6;
                _dragging = true;
                _dragAppt = a;
                _dragStart = e.Location;
                _dragOldStart = a.StartDt;
                _dragOldDur = a.DurationMin;
                _ghost = r;
                Invalidate();
            }
            else
            {
                if (_selectedId.Length > 0) { _selectedId = ""; Invalidate(); }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_dragging || _dragAppt == null)
            {
                Appointment h = ApptAt(e.Location);
                Cursor = h != null && _hitRects[h.Id].Bottom - 6 <= e.Y && e.Y <= _hitRects[h.Id].Bottom
                    ? Cursors.SizeNS : (h != null ? Cursors.Hand : Cursors.Default);
                return;
            }
            int dy = e.Y - _dragStart.Y;
            float pxMin = PxPerMin;
            if (_resizing)
            {
                int newDur = Math.Max(Slot, Snap(_dragOldDur + (int)(dy / pxMin)));
                _ghost.Height = Math.Max(14, (int)(newDur * pxMin) - 2);
            }
            else
            {
                _ghost.Y = Math.Max(_headH, _dragStart.Y - (_hitRects[_dragAppt.Id].Y - _hitRects[_dragAppt.Id].Y) + dy - 0);
                Rectangle orig = _hitRects.ContainsKey(_dragAppt.Id) ? _hitRects[_dragAppt.Id] : _ghost;
                _ghost = new Rectangle(orig.X, Math.Max(_headH, orig.Y + dy), orig.Width, orig.Height);
            }
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!_dragging || _dragAppt == null) { _dragging = false; return; }
            _dragging = false;
            bool moved = false;
            try
            {
                if (_resizing)
                {
                    int newDur = Math.Max(Slot, Snap(_dragOldDur + (int)((e.Y - _dragStart.Y) / PxPerMin)));
                    if (newDur != _dragOldDur)
                    {
                        PushUndo(_dragAppt.Id, _dragOldStart, _dragOldDur, _dragOldStart, newDur);
                        Appointment copy = Store.CloneAppt(_dragAppt);
                        copy.DurationMin = newDur;
                        CommitMove(copy, _dragOldStart, _dragOldDur);
                        moved = true;
                    }
                }
                else
                {
                    int deltaMin = Snap((int)((e.Y - _dragStart.Y) / PxPerMin));
                    DateTime ns = _dragOldStart.AddMinutes(deltaMin);
                    // deplacement horizontal : uniquement en vue jour (changement de colonne)
                    int dcol = ColumnDelta(e.X, _dragStart.X);
                    string newRes = null;
                    if (View == "jour" && dcol != 0)
                    {
                        List<string> resIds = GroupBy == "salle"
                            ? Store.Rooms().ConvertAll(r => r.Id)
                            : VisiblePraticiens().ConvertAll(p => p.Id);
                        int cur = GroupBy == "salle" ? resIds.IndexOf(_dragAppt.RoomId) : resIds.IndexOf(_dragAppt.PraticienId);
                        int nxt = cur + dcol;
                        if (nxt >= 0 && nxt < resIds.Count) newRes = resIds[nxt];
                    }
                    if (deltaMin != 0 || newRes != null)
                    {
                        PushUndo(_dragAppt.Id, _dragOldStart, _dragOldDur, ns, _dragAppt.DurationMin);
                        Appointment copy = Store.CloneAppt(_dragAppt);
                        copy.Start = ns.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
                        if (newRes != null)
                        {
                            if (GroupBy == "salle") copy.RoomId = newRes; else copy.PraticienId = newRes;
                        }
                        CommitMove(copy, _dragOldStart, _dragOldDur);
                        moved = true;
                    }
                }
            }
            finally
            {
                _resizing = false;
                _ghost = Rectangle.Empty;
                if (moved) OnDataChanged();
                Invalidate();
            }
        }

        private int ColumnDelta(int xNow, int xThen)
        {
            if (View != "jour") return 0;
            float colW = (float)(Width - _timeGutter) / Math.Max(1, CurrentColumnCount());
            int c1 = (int)((xNow - _timeGutter) / colW);
            int c2 = (int)((xThen - _timeGutter) / colW);
            return c1 - c2;
        }

        private int CurrentColumnCount()
        {
            if (GroupBy == "salle") return Math.Max(1, Store.Rooms().Count);
            return Math.Max(1, VisiblePraticiens().Count);
        }

        private void CommitMove(Appointment a, DateTime oldStart, int oldDur)
        {
            try
            {
                Store.SaveAppointment(a, false, null);
                Ui.Notify("Rendez-vous deplacé.");
            }
            catch (Exception conflictEx)
            {
                // conflit : proposer la derogation (role autorise) ou annuler
                bool canOverride = Store.Can("agenda.override");
                OverrideForm f = new OverrideForm(conflictEx.Message, canOverride);
                if (f.ShowDialog(FindForm()) == DialogResult.OK && Store.Can("agenda.override"))
                {
                    try
                    {
                        Store.SaveAppointment(a, true, f.Reason);
                        Ui.Notify("Rendez-vous deplacé avec derogation tracee.");
                    }
                    catch (Exception ex2)
                    {
                        Restore(a, oldStart, oldDur);
                        Ui.Error(FindForm(), ex2.Message);
                    }
                }
                else
                {
                    Restore(a, oldStart, oldDur);
                }
            }
        }

        private void Restore(Appointment a, DateTime oldStart, int oldDur)
        {
            a.Start = oldStart.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
            a.DurationMin = oldDur;
            Invalidate();
        }

        private int Snap(int minutes)
        {
            int s = Slot;
            return ((int)Math.Round((double)minutes / s)) * s;
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            Appointment a = ApptAt(e.Location);
            if (a != null)
            {
                if (RequestOpen != null) RequestOpen(a);
                return;
            }
            if (View == "mois")
            {
                int lead = (int)new DateTime(AnchorDate.Year, AnchorDate.Month, 1).DayOfWeek - 1;
                if (lead < 0) lead = 6;
                float colW = (float)Width / 7f;
                int rows = (lead + DateTime.DaysInMonth(AnchorDate.Year, AnchorDate.Month) + 6) / 7;
                float rowH = (float)(Height - _monthHead) / rows;
                int cx = (int)(e.X / colW), cy = (int)((e.Y - _monthHead) / rowH);
                int d = cy * 7 + cx - lead + 1;
                if (d >= 1 && d <= DateTime.DaysInMonth(AnchorDate.Year, AnchorDate.Month))
                {
                    AnchorDate = new DateTime(AnchorDate.Year, AnchorDate.Month, d);
                    View = "jour";
                    Invalidate();
                }
                return;
            }
            // nouveau rendez-vous sur le creneau clique
            bool dayView = View == "jour";
            float cellW = (float)(Width - _timeGutter) / (dayView ? Math.Max(1, CurrentColumnCount()) : WeekDays);
            int col = (int)((e.X - _timeGutter) / cellW);
            int minutes = (int)((e.Y - _headH) / PxPerMin) + StartHour * 60;
            minutes = Snap(minutes);
            DateTime slot = dayView ? AnchorDate.Date : WeekDates()[Math.Max(0, Math.Min(WeekDays - 1, col))].Date;
            slot = slot.AddMinutes(minutes);
            string resId = "";
            if (dayView)
            {
                List<string> resIds = GroupBy == "salle"
                    ? Store.Rooms().ConvertAll(r => r.Id)
                    : VisiblePraticiens().ConvertAll(p => p.Id);
                if (col >= 0 && col < resIds.Count) resId = resIds[col];
            }
            if (RequestNew != null) RequestNew(slot, resId);
        }

        // ---------------- clavier : annuler / refaire / copier-coller ----------------

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.Z) || keyData == (Keys.Control | Keys.Y) ||
                keyData == (Keys.Control | Keys.C) || keyData == (Keys.Control | Keys.V)) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Control && e.KeyCode == Keys.Z) { e.Handled = true; ApplyUndo(); }
            else if (e.Control && e.KeyCode == Keys.Y) { e.Handled = true; ApplyRedo(); }
            else if (e.Control && e.KeyCode == Keys.C) { e.Handled = true; _clipboardId = _selectedId; if (_selectedId.Length > 0) Ui.Notify("Rendez-vous copie."); }
            else if (e.Control && e.KeyCode == Keys.V) { e.Handled = true; PasteAt(AnchorDate); }
            else if (e.KeyCode == Keys.Delete && _selectedId.Length > 0)
            {
                e.Handled = true;
                Appointment a = Store.GetAppt(_selectedId);
                if (a != null) AgendaPage.AskCancel(FindForm(), a, OnDataChanged);
            }
            else if (e.KeyCode == Keys.Enter && _selectedId.Length > 0)
            {
                e.Handled = true;
                Appointment a = Store.GetAppt(_selectedId);
                if (a != null && RequestOpen != null) RequestOpen(a);
            }
        }

        private void PasteAt(DateTime date)
        {
            Appointment src = Store.GetAppt(_clipboardId);
            if (src == null) { Ui.Notify("Copiez d'abord un rendez-vous (Ctrl+C)."); return; }
            Appointment copy = new Appointment();
            copy.PatientId = src.PatientId; copy.ContactName = src.ContactName; copy.ContactPhone = src.ContactPhone;
            copy.PraticienId = src.PraticienId; copy.RoomId = src.RoomId; copy.TypeId = src.TypeId;
            copy.DurationMin = src.DurationMin; copy.Notes = src.Notes;
            copy.Start = date.Date.AddHours(src.StartDt.Hour).AddMinutes(src.StartDt.Minute).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
            try
            {
                Store.SaveAppointment(copy, false, null);
                Ui.Notify("Rendez-vous dupliqué.");
                OnDataChanged();
            }
            catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
        }

        // pile de 50 annulations
        private void PushUndo(string apptId, DateTime oldStart, int oldDur, DateTime newStart, int newDur)
        {
            AgendaUndo u = new AgendaUndo();
            u.ApptId = apptId; u.OldStart = oldStart; u.OldDur = oldDur;
            u.NewStart = newStart; u.NewDur = newDur;
            _undo.Add(u);
            if (_undo.Count > 50) _undo.RemoveAt(0);
            _redo.Clear();
        }

        private void ApplyUndo()
        {
            if (_undo.Count == 0) { Ui.Notify("Rien a annuler."); return; }
            AgendaUndo u = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            Appointment a = Store.GetAppt(u.ApptId);
            if (a == null) { Ui.Notify("Rendez-vous introuvable (annulation impossible)."); return; }
            Appointment copy = Store.CloneAppt(a);
            copy.Start = u.OldStart.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
            copy.DurationMin = u.OldDur;
            try { Store.SaveAppointment(copy, true, "Annulation Ctrl+Z"); }
            catch (Exception ex) { Ui.Error(FindForm(), ex.Message); return; }
            _redo.Add(u);
            Ui.Notify("Deplacement annule.");
            OnDataChanged();
        }

        private void ApplyRedo()
        {
            if (_redo.Count == 0) { Ui.Notify("Rien a refaire."); return; }
            AgendaUndo u = _redo[_redo.Count - 1];
            _redo.RemoveAt(_redo.Count - 1);
            Appointment a = Store.GetAppt(u.ApptId);
            if (a == null) return;
            Appointment copy = Store.CloneAppt(a);
            copy.Start = u.NewStart.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
            copy.DurationMin = u.NewDur;
            try { Store.SaveAppointment(copy, true, "Rétablissement Ctrl+Y"); }
            catch (Exception ex) { Ui.Error(FindForm(), ex.Message); return; }
            _undo.Add(u);
            Ui.Notify("Deplacement retabli.");
            OnDataChanged();
        }

        public event Action DataChanged;
        private void OnDataChanged()
        {
            Invalidate();
            if (DataChanged != null) DataChanged();
        }

        public void ClearHistory()
        {
            _undo.Clear();
            _redo.Clear();
        }
    }

    public class AgendaUndo
    {
        public string ApptId = "";
        public DateTime OldStart;
        public int OldDur;
        public DateTime NewStart;
        public int NewDur;
    }

    // Dialogue de derogation : conflits affiches, motif obligatoire.
    public class OverrideForm : TvForm
    {
        public string Reason = "";
        private TextBox _reason;

        public OverrideForm(string conflicts, bool canOverride)
        {
            Text = "Conflit de rendez-vous";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false; MinimizeBox = false;
            ShowInTaskbar = false;
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Bg;
            ClientSize = new Size(520, 320);

            Label l = Ui.Caption("Ce placement entre en conflit :", true, 10);
            l.ForeColor = Theme.Danger;
            l.Dock = DockStyle.Top;
            l.Padding = new Padding(14, 12, 14, 4);
            Controls.Add(l);

            TextBox tx = new TextBox();
            tx.Multiline = true; tx.ReadOnly = true; tx.ScrollBars = ScrollBars.Vertical;
            tx.Dock = DockStyle.Top; tx.Height = 110;
            tx.BorderStyle = BorderStyle.FixedSingle;
            tx.Text = conflicts;
            Controls.Add(tx);

            Label l2 = Ui.Muted(canOverride
                ? "Vous pouvez deroger (role autorise). Le motif est obligatoire et sera tracé dans le journal."
                : "Votre role ne permet pas de derogation. Deplacez le rendez-vous ou contactez un role autorise.");
            l2.Dock = DockStyle.Top;
            l2.Padding = new Padding(14, 8, 14, 4);
            Controls.Add(l2);

            _reason = Ui.Input();
            _reason.Dock = DockStyle.Top;
            _reason.Enabled = canOverride;
            Controls.Add(_reason);
            Label l3 = Ui.Muted("Motif de la derogation");
            l3.Dock = DockStyle.Top;
            l3.Padding = new Padding(14, 8, 14, 2);
            Controls.Add(l3);

            FlowLayoutRow row = new FlowLayoutRow(this);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler le déplacement");
            cancel.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            row.Controls.Add(cancel);
            FlatButton ok = FlatButton.DangerBtn("Deroger et enregistrer");
            ok.Enabled = false;
            ok.Click += delegate
            {
                Reason = _reason.Text.Trim();
                if (Reason.Length == 0) { Ui.Error(this, "Le motif est obligatoire."); return; }
                DialogResult = DialogResult.OK;
                Close();
            };
            if (canOverride) _reason.TextChanged += delegate { ok.Enabled = _reason.Text.Trim().Length > 0; };
            row.Controls.Add(ok);
        }
    }
}
