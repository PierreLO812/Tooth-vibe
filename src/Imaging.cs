using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace ToothVibe
{
    // ------------------------------------------------------------------
    // Lecture DICOM minimaliste : panoramiques et retroalveolaires 2D non compresses.
    // ------------------------------------------------------------------
    public class DicomImage
    {
        public int Width;
        public int Height;
        public byte[] Gray;   // 8 bits par pixel, pret a afficher
        public byte[] Raw;    // données brutes (8 ou 16 bits) pour le fenetrage
        public int BitsAllocated = 16;
        public int Signed = 0;
        public double Slope = 1;
        public double Intercept = 0;
        public double WC;     // centre de fenêtre courant
        public double WW;     // largeur de fenêtre courante
        public bool Invert;

        // Recalcule les 8 bits affichables avec un nouveau fenetrage.
        public void ApplyWindow(double wc, double ww)
        {
            if (Raw == null) return;
            if (ww < 1) ww = 1;
            WC = wc; WW = ww;
            double lo = wc - ww / 2.0;
            int n = Width * Height;
            byte[] gray = Gray != null ? Gray : new byte[n];
            if (gray.Length != n) gray = new byte[n];
            for (int i = 0; i < n; i++)
            {
                double v = DicomFile.ReadSample(Raw, i, BitsAllocated, Signed) * Slope + Intercept;
                double norm = (v - lo) / ww;
                if (norm < 0) norm = 0;
                if (norm > 1) norm = 1;
                byte b8 = (byte)Math.Round(norm * 255.0);
                if (Invert) b8 = (byte)(255 - b8);
                gray[i] = b8;
            }
            Gray = gray;
        }
    }

    public static class DicomFile
    {
        public static DicomImage Parse(string path)
        {
            return ParseBytes(File.ReadAllBytes(path));
        }

        public static DicomImage ParseBytes(byte[] all)
        {
            if (all.Length < 136 || all[128] != (byte)'D' || all[129] != (byte)'I' || all[130] != (byte)'C' || all[131] != (byte)'M')
                throw new Exception("Ce fichier n'est pas un DICOM valide (en-tete manquant).");
            int pos = 132;
            string ts = "1.2.840.10008.1.2.1";
            // meta groupe 0002 : toujours explicit VR little endian
            while (pos + 8 <= all.Length)
            {
                ushort group = BitConverter.ToUInt16(all, pos);
                if (group != 0x0002) break;
                ushort element = BitConverter.ToUInt16(all, pos + 2);
                string vr = Encoding.ASCII.GetString(all, pos + 4, 2);
                int len;
                int valStart;
                if (vr == "OB" || vr == "OW" || vr == "OF" || vr == "SQ" || vr == "UT" || vr == "UN")
                {
                    len = BitConverter.ToInt32(all, pos + 8);
                    valStart = pos + 12;
                }
                else
                {
                    len = BitConverter.ToUInt16(all, pos + 6);
                    valStart = pos + 8;
                }
                if (group == 0x0002 && element == 0x0010)
                {
                    ts = Encoding.ASCII.GetString(all, valStart, len).TrimEnd('\0', ' ');
                }
                pos = valStart + len;
            }

            if (ts.StartsWith("1.2.840.10008.1.2.4") || ts.StartsWith("1.2.840.10008.1.2.5"))
                throw new Exception("DICOM compresse (JPEG/RLE) non supporte dans cette version.\nExportez l'image en JPG ou PNG depuis votre logiciel d'imagerie, ou enregistrez le DICOM sans compression.");
            if (ts == "1.2.840.10008.1.2.2")
                throw new Exception("DICOM big-endian non supporte.");
            bool implicitVr = (ts == "1.2.840.10008.1.2");

            int rows = 0, cols = 0, bitsAllocated = 16, pixelRepresentation = 0;
            double wc = double.NaN, ww = double.NaN, slope = 1, intercept = 0;
            bool invert = false;
            byte[] pixelData = null;

            while (pos + 8 <= all.Length)
            {
                ushort group = BitConverter.ToUInt16(all, pos);
                ushort element = BitConverter.ToUInt16(all, pos + 2);
                uint tag = (uint)(group << 16) | element;
                int len;
                int valStart;
                if (implicitVr)
                {
                    len = BitConverter.ToInt32(all, pos + 4);
                    valStart = pos + 8;
                }
                else
                {
                    string vr = Encoding.ASCII.GetString(all, pos + 4, 2);
                    if (vr == "OB" || vr == "OW" || vr == "OF" || vr == "SQ" || vr == "UT" || vr == "UN")
                    {
                        len = BitConverter.ToInt32(all, pos + 8);
                        valStart = pos + 12;
                    }
                    else
                    {
                        len = BitConverter.ToUInt16(all, pos + 6);
                        valStart = pos + 8;
                    }
                }
                if (len == -1)
                {
                    // longueur non definie : seulement accepte sur les sequences, qu'on ne lit pas
                    if (tag == 0x7FE00010)
                        throw new Exception("Données de pixels encapsulees non supportees (DICOM compresse).");
                    throw new Exception("Element DICOM de longueur non definie : fichier non supporte.");
                }
                if (valStart + len > all.Length) break;

                switch (tag)
                {
                    case 0x00280010: rows = BitConverter.ToUInt16(all, valStart); break;
                    case 0x00280011: cols = BitConverter.ToUInt16(all, valStart); break;
                    case 0x00280100: bitsAllocated = BitConverter.ToUInt16(all, valStart); break;
                    case 0x00280103: pixelRepresentation = BitConverter.ToUInt16(all, valStart); break;
                    case 0x00280104:
                        {
                            string ph = Encoding.ASCII.GetString(all, valStart, Math.Min(len, 16)).TrimEnd('\0', ' ');
                            invert = ph.StartsWith("MONOCHROME1");
                            break;
                        }
                    case 0x00281050:
                        {
                            string s = FirstDsValue(all, valStart, len);
                            double v;
                            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) wc = v;
                            break;
                        }
                    case 0x00281051:
                        {
                            string s = FirstDsValue(all, valStart, len);
                            double v;
                            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) ww = v;
                            break;
                        }
                    case 0x00281052:
                        {
                            string s = FirstDsValue(all, valStart, len);
                            double v;
                            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) intercept = v;
                            break;
                        }
                    case 0x00281053:
                        {
                            string s = FirstDsValue(all, valStart, len);
                            double v;
                            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) slope = v;
                            break;
                        }
                    case 0x7FE00010:
                        pixelData = new byte[len];
                        Array.Copy(all, valStart, pixelData, 0, len);
                        break;
                }
                if (pixelData != null) break;   // rien d'utile après les pixels
                pos = valStart + len;
            }

            if (rows <= 0 || cols <= 0 || pixelData == null)
                throw new Exception("Fichier DICOM incomplet (dimensions ou pixels absentes).");
            int expected = rows * cols * (bitsAllocated == 8 ? 1 : 2);
            if (pixelData.Length < expected)
                throw new Exception("Fichier DICOM tronque : les données de pixels sont incompletes.");

            // fenetrage automatique si absent
            if (double.IsNaN(wc) || double.IsNaN(ww) || ww <= 0)
            {
                double min = double.MaxValue, max = double.MinValue;
                int step = Math.Max(1, (rows * cols) / 20000);
                for (int i = 0; i < rows * cols; i += step)
                {
                    double v = ReadSample(pixelData, i, bitsAllocated, pixelRepresentation) * slope + intercept;
                    if (v < min) min = v;
                    if (v > max) max = v;
                }
                wc = (min + max) / 2.0;
                ww = Math.Max(1.0, max - min);
            }

            DicomImage img = new DicomImage();
            img.Width = cols;
            img.Height = rows;
            img.Raw = pixelData;
            img.BitsAllocated = bitsAllocated;
            img.Signed = pixelRepresentation;
            img.Slope = slope;
            img.Intercept = intercept;
            img.Invert = invert;
            img.WC = wc;
            img.WW = ww;
            img.Gray = new byte[rows * cols];
            double lo = wc - ww / 2.0;
            for (int i = 0; i < rows * cols; i++)
            {
                double v = ReadSample(pixelData, i, bitsAllocated, pixelRepresentation) * slope + intercept;
                double norm = (v - lo) / ww;
                if (norm < 0) norm = 0;
                if (norm > 1) norm = 1;
                byte b8 = (byte)Math.Round(norm * 255.0);
                if (invert) b8 = (byte)(255 - b8);
                img.Gray[i] = b8;
            }
            return img;
        }

        private static string FirstDsValue(byte[] all, int start, int len)
        {
            string s = Encoding.ASCII.GetString(all, start, Math.Min(len, 64)).TrimEnd('\0', ' ');
            int cut = s.IndexOf('\\');
            if (cut >= 0) s = s.Substring(0, cut);
            return s;
        }

        public static double ReadSample(byte[] data, int index, int bits, int signed)
        {
            if (bits == 8)
            {
                return signed == 1 ? (int)(sbyte)data[index] : (int)data[index];
            }
            int o = index * 2;
            if (signed == 1) return BitConverter.ToInt16(data, o);
            return BitConverter.ToUInt16(data, o);
        }

        public static Bitmap ToBitmap(DicomImage img)
        {
            Bitmap bmp = new Bitmap(img.Width, img.Height, PixelFormat.Format8bppIndexed);
            ColorPalette pal = bmp.Palette;
            for (int i = 0; i < 256; i++) pal.Entries[i] = Color.FromArgb(i, i, i);
            bmp.Palette = pal;
            Rectangle rect = new Rectangle(0, 0, img.Width, img.Height);
            BitmapData bd = bmp.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format8bppIndexed);
            try
            {
                for (int y = 0; y < img.Height; y++)
                {
                    IntPtr row = (IntPtr)((long)bd.Scan0 + y * bd.Stride);
                    System.Runtime.InteropServices.Marshal.Copy(img.Gray, y * img.Width, row, img.Width);
                }
            }
            finally { bmp.UnlockBits(bd); }
            return bmp;
        }

        // ------------------------------------------------------------------
        // Anonymisation DICOM : recopie le fichier en remplacant les
        // identifiants du patient (meme longueur d'octets, offsets
        // conserves). Ne touche ni aux pixels ni aux données cliniques.
        // Retourne le nombre de champs anonymises, -1 si le fichier
        // n'est pas un DICOM non compresse gerez par le lecteur.
        // ------------------------------------------------------------------
        public static int Anonymize(string srcPath, string destPath)
        {
            byte[] all = File.ReadAllBytes(srcPath);
            if (all.Length < 136 || all[128] != (byte)'D' || all[129] != (byte)'I' || all[130] != (byte)'C' || all[131] != (byte)'M')
                throw new Exception("Ce fichier n'est pas un DICOM valide.");
            int pos = 132;
            string ts = "1.2.840.10008.1.2.1";
            while (pos + 8 <= all.Length)
            {
                ushort group = BitConverter.ToUInt16(all, pos);
                if (group != 0x0002) break;
                ushort element = BitConverter.ToUInt16(all, pos + 2);
                string vr = Encoding.ASCII.GetString(all, pos + 4, 2);
                int len;
                int valStart;
                if (vr == "OB" || vr == "OW" || vr == "OF" || vr == "SQ" || vr == "UT" || vr == "UN")
                {
                    len = BitConverter.ToInt32(all, pos + 8);
                    valStart = pos + 12;
                }
                else
                {
                    len = BitConverter.ToUInt16(all, pos + 6);
                    valStart = pos + 8;
                }
                if (group == 0x0002 && element == 0x0010)
                    ts = Encoding.ASCII.GetString(all, valStart, len).TrimEnd('\0', ' ');
                pos = valStart + len;
            }
            if (ts.StartsWith("1.2.840.10008.1.2.4") || ts.StartsWith("1.2.840.10008.1.2.5"))
                throw new Exception("DICOM compresse : l'anonymisation n'est pas disponible pour ce fichier.\nUtilisez la visionneuse pour exporter une image anonymisee (PNG).");
            if (ts == "1.2.840.10008.1.2.2")
                throw new Exception("DICOM big-endian non supporte.");
            bool implicitVr = (ts == "1.2.840.10008.1.2");

            // champs a anonymiser : identité patient et references externes
            Dictionary<uint, string> targets = new Dictionary<uint, string>();
            targets[0x00100010] = "ANONYMIZED^PATIENT";          // PatientName
            targets[0x00100020] = "ANON";                        // PatientID
            targets[0x00100030] = "";                            // PatientBirthDate
            targets[0x00100040] = "";                            // PatientSex
            targets[0x00101000] = "";                           // OtherPatientIDs
            targets[0x00100021] = "";                            // OtherPatientNames
            targets[0x00080050] = "";                            // AccessionNumber
            targets[0x00080090] = "ANONYMIZED";                 // ReferringPhysicianName
            targets[0x00080080] = "ANONYMIZED";                 // InstitutionName

            int anonymized = 0;
            while (pos + 8 <= all.Length)
            {
                ushort group = BitConverter.ToUInt16(all, pos);
                ushort element = BitConverter.ToUInt16(all, pos + 2);
                uint tag = (uint)(group << 16) | element;
                int len;
                int valStart;
                if (implicitVr)
                {
                    len = BitConverter.ToInt32(all, pos + 4);
                    valStart = pos + 8;
                }
                else
                {
                    string vr = Encoding.ASCII.GetString(all, pos + 4, 2);
                    if (vr == "OB" || vr == "OW" || vr == "OF" || vr == "SQ" || vr == "UT" || vr == "UN")
                    {
                        len = BitConverter.ToInt32(all, pos + 8);
                        valStart = pos + 12;
                    }
                    else
                    {
                        len = BitConverter.ToUInt16(all, pos + 6);
                        valStart = pos + 8;
                    }
                }
                if (len == -1) break;
                if (valStart + len > all.Length) break;
                if (tag == 0x7FE00010) break;   // pixels : rien d'utile après
                string replace;
                if (len > 0 && targets.TryGetValue(tag, out replace))
                {
                    byte[] repl = Encoding.ASCII.GetBytes(replace);
                    for (int i = 0; i < len; i++)
                        all[valStart + i] = i < repl.Length ? repl[i] : (byte)' ';
                    anonymized++;
                }
                pos = valStart + len;
            }
            File.WriteAllBytes(destPath, all);
            return anonymized;
        }
    }

    // ------------------------------------------------------------------
    // Visionneuse 2D : zoom, deplacement, contraste, annotations.
    // ------------------------------------------------------------------
    public class ImagingViewerForm : TvForm
    {
        private PFile _file;
        private Bitmap _bmp;
        private DicomImage _dicom;
        private TrackBar _wcBar, _wwBar;
        private float _zoom = 1f;
        private Point _offset = Point.Empty;
        private int _rotation = 0;
        private bool _invert = false;
        private float _brightness = 0f;
        private float _contrast = 0f;
        private string _tool = "";   // "" | fleche | texte | suppr
        private Point? _dragStart = null;
        private Point _panStart;
        private bool _panning = false;
        private Panel _canvas;
        private TrackBar _brightBar, _contrastBar;
        private List<ImageAnnotation> _ann;

        public ImagingViewerForm(PFile file)
        {
            _file = file;
            _ann = file.ImageAnnotations != null ? file.ImageAnnotations : new List<ImageAnnotation>();
            byte[] bytes = Store.ReadFileBytes(file);
            if (bytes == null) throw new Exception("Fichier introuvable dans le coffre.");
            string ext = Path.GetExtension(file.OriginalName ?? "").ToLowerInvariant();
            bool looksDicom = ext == ".dcm" || ext == ".dicom" ||
                (bytes.Length > 131 && bytes[128] == (byte)'D' && bytes[129] == (byte)'I' && bytes[130] == (byte)'C' && bytes[131] == (byte)'M');
            if (looksDicom)
            {
                _dicom = DicomFile.ParseBytes(bytes);
                _bmp = DicomFile.ToBitmap(_dicom);
            }
            else
            {
                try
                {
                    using (MemoryStream ms = new MemoryStream(bytes))
                    using (Image raw = Image.FromStream(ms))
                    {
                        _bmp = new Bitmap(raw);
                    }
                }
                catch (Exception ex)
                {
                    throw new Exception("Impossible d'ouvrir cette image.\n" + ex.Message);
                }
            }

            Text = "ToothVibe - " + file.OriginalName + (file.ToothFdi > 0 ? " (dent " + file.ToothFdi + ")" : "");
            WindowState = FormWindowState.Maximized;
            BackColor = Color.FromArgb(10, 14, 22);
            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };

            Panel toolbar = new Panel();
            toolbar.Dock = DockStyle.Top;
            toolbar.Height = 48;
            toolbar.BackColor = Color.FromArgb(24, 32, 46);
            Controls.Add(toolbar);

            int x = 8;
            Action<string, string, EventHandler> addBtn = delegate(string icon, string tip, EventHandler h)
            {
                IconBox ib = new IconBox(icon, 22, Color.FromArgb(203, 213, 225));
                ib.Location = new Point(x, 13);
                ib.Cursor = Cursors.Hand;
                ib.Tag = tip;
                ib.MouseClick += delegate(object s, MouseEventArgs e) { h(null, null); };
                ToolTip tt = new ToolTip();
                tt.SetToolTip(ib, tip);
                toolbar.Controls.Add(ib);
                x += 34;
            };
            addBtn("search", "Zoom +", delegate { _zoom = Math.Min(12f, _zoom * 1.25f); FitZoomHint(); _canvas.Invalidate(); });
            addBtn("x", "Zoom -", delegate { _zoom = Math.Max(0.1f, _zoom / 1.25f); _canvas.Invalidate(); });
            addBtn("refresh", "Recentrer", delegate { ResetView(); });
            addBtn("ruler", "Pivoter 90 degres", delegate { _rotation = (_rotation + 90) % 360; _canvas.Invalidate(); });
            addBtn("eye", "Inverser les gris", delegate { _invert = !_invert; _canvas.Invalidate(); });

            Label bLab = new Label(); bLab.Text = "Luminosite"; bLab.ForeColor = Color.FromArgb(148, 163, 184); bLab.AutoSize = true; bLab.Location = new Point(x + 6, 17); toolbar.Controls.Add(bLab);
            _brightBar = new TrackBar();
            _brightBar.Minimum = -100; _brightBar.Maximum = 100; _brightBar.Width = 110; _brightBar.Height = 34;
            _brightBar.Location = new Point(x + 82, 8);
            _brightBar.ValueChanged += delegate { _brightness = _brightBar.Value / 100f; _canvas.Invalidate(); };
            toolbar.Controls.Add(_brightBar);
            x += 210;
            Label cLab = new Label(); cLab.Text = "Contraste"; cLab.ForeColor = Color.FromArgb(148, 163, 184); cLab.AutoSize = true; cLab.Location = new Point(x, 17); toolbar.Controls.Add(cLab);
            _contrastBar = new TrackBar();
            _contrastBar.Minimum = -100; _contrastBar.Maximum = 100; _contrastBar.Width = 110; _contrastBar.Height = 34;
            _contrastBar.Location = new Point(x + 76, 8);
            _contrastBar.ValueChanged += delegate { _contrast = _contrastBar.Value / 100f; _canvas.Invalidate(); };
            toolbar.Controls.Add(_contrastBar);
            x += 204;

            // fenetrage DICOM (centre / largeur)
            if (_dicom != null)
            {
                Label wcLab = new Label(); wcLab.Text = "Fenetrage"; wcLab.ForeColor = Color.FromArgb(148, 163, 184); wcLab.AutoSize = true; wcLab.Location = new Point(x + 6, 17); toolbar.Controls.Add(wcLab);
                _wcBar = new TrackBar();
                _wcBar.Minimum = -4000; _wcBar.Maximum = 8000; _wcBar.Width = 110; _wcBar.Height = 34;
                _wcBar.Location = new Point(x + 76, 8);
                int wcSafe = Math.Max(-4000, Math.Min(8000, (int)_dicom.WC));
                _wcBar.Value = wcSafe;
                _wcBar.ValueChanged += delegate { ApplyDicomWindow(); };
                toolbar.Controls.Add(_wcBar);
                x += 196;
                Label wwLab = new Label(); wwLab.Text = "Largeur"; wwLab.ForeColor = Color.FromArgb(148, 163, 184); wwLab.AutoSize = true; wwLab.Location = new Point(x + 6, 17); toolbar.Controls.Add(wwLab);
                _wwBar = new TrackBar();
                _wwBar.Minimum = 1; _wwBar.Maximum = 8000; _wwBar.Width = 110; _wwBar.Height = 34;
                _wwBar.Location = new Point(x + 66, 8);
                _wwBar.Value = Math.Max(1, Math.Min(8000, (int)_dicom.WW));
                _wwBar.ValueChanged += delegate { ApplyDicomWindow(); };
                toolbar.Controls.Add(_wwBar);
                x += 184;
            }

            // outils annotation
            FlatButton arrow = FlatButton.Styled("Fleche", Color.FromArgb(51, 65, 85), Color.White);
            arrow.Location = new Point(x, 10); arrow.Width = 84; arrow.Height = 30;
            arrow.Click += delegate { ToggleTool("fleche", arrow); };
            toolbar.Controls.Add(arrow);
            x += 92;
            FlatButton texte = FlatButton.Styled("Texte", Color.FromArgb(51, 65, 85), Color.White);
            texte.Location = new Point(x, 10); texte.Width = 76; texte.Height = 30;
            texte.Click += delegate { ToggleTool("texte", texte); };
            toolbar.Controls.Add(texte);
            x += 84;
            FlatButton suppr = FlatButton.Styled("Supprimer", Color.FromArgb(51, 65, 85), Color.White);
            suppr.Location = new Point(x, 10); suppr.Width = 110; suppr.Height = 30;
            suppr.Click += delegate { ToggleTool("suppr", suppr); };
            toolbar.Controls.Add(suppr);
            x += 118;
            FlatButton clear = FlatButton.Styled("Tout effacer", Color.FromArgb(153, 27, 27), Color.White);
            clear.Location = new Point(x, 10); clear.Width = 118; clear.Height = 30;
            clear.Click += delegate
            {
                if (_ann.Count == 0) return;
                if (Ui.Confirm(this, "Effacer toutes les annotations ?", "Les " + _ann.Count + " annotations de cette image seront supprimees.", true))
                {
                    _ann.Clear();
                    Persist();
                    _canvas.Invalidate();
                }
            };
            toolbar.Controls.Add(clear);

            if (_dicom != null)
            {
                x += 126;
                FlatButton anon = FlatButton.Styled("Export anonyme (DICOM)", Color.FromArgb(51, 65, 85), Color.White);
                anon.Location = new Point(x, 10); anon.Width = 190; anon.Height = 30;
                anon.Click += delegate { ExportAnonymized(); };
                toolbar.Controls.Add(anon);
                x += 198;
            }

            _canvas = new Panel();
            _canvas.Dock = DockStyle.Fill;
            _canvas.BackColor = Color.FromArgb(10, 14, 22);
            _canvas.Paint += DrawCanvas;
            Controls.Add(_canvas);
            _canvas.BringToFront();

            _canvas.MouseDown += CanvasDown;
            _canvas.MouseMove += CanvasMove;
            _canvas.MouseUp += CanvasUp;
            _canvas.MouseWheel += delegate(object s, MouseEventArgs e)
            {
                if (e.Delta > 0) _zoom = Math.Min(12f, _zoom * 1.15f);
                else _zoom = Math.Max(0.1f, _zoom / 1.15f);
                _canvas.Invalidate();
            };
            ( (Control)_canvas ).DoubleClick += delegate { ResetView(); };

            Load += delegate { ResetView(); };
            FormClosing += delegate
            {
                if (_bmp != null) _bmp.Dispose();
            };
        }

        // Fenetrage DICOM interactif (centre / largeur).
        private void ApplyDicomWindow()
        {
            if (_dicom == null || _wcBar == null || _wwBar == null) return;
            _dicom.ApplyWindow((double)_wcBar.Value, (double)_wwBar.Value);
            Bitmap fresh = DicomFile.ToBitmap(_dicom);
            Bitmap old = _bmp;
            _bmp = fresh;
            if (old != null) old.Dispose();
            _canvas.Invalidate();
        }

        // Copie DICOM anonymisee (identifiants patient effaces).
        private void ExportAnonymized()
        {
            using (SaveFileDialog d = new SaveFileDialog())
            {
                d.Filter = "Fichier DICOM|*.dcm";
                d.FileName = "anonymise-" + (_file.OriginalName ?? "image.dcm");
                if (d.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string tmp = Store.MaterializeFile(_file);
                    int n = DicomFile.Anonymize(tmp, d.FileName);
                    Store.Audit("file.anonymize", "file", _file.Id,
                        "Export d'une copie DICOM anonymisee de " + _file.OriginalName + " (" + n + " champs anonymises)", _file.PatientId);
                    Store.Save();
                    Ui.Notify("Copie anonymisee créée (" + n + " champs d'identité effaces).");
                }
                catch (Exception ex) { Ui.Error(this, ex.Message); }
            }
        }

        private void ToggleTool(string tool, FlatButton btn)
        {
            if (_tool == tool) _tool = "";
            else _tool = tool;
            foreach (Control c in btn.Parent.Controls)
            {
                FlatButton fb = c as FlatButton;
                if (fb != null) fb.BaseBackColor = Color.FromArgb(51, 65, 85);
            }
            if (_tool != "") btn.BaseBackColor = Theme.Primary;
            _canvas.Cursor = _tool == "" ? Cursors.Hand : Cursors.Cross;
            _canvas.Invalidate();
        }

        private void FitZoomHint() { }

        private void ResetView()
        {
            if (_bmp == null || _canvas.Width == 0) return;
            float zw = (_canvas.Width - 40f) / _bmp.Width;
            float zh = (_canvas.Height - 40f) / _bmp.Height;
            _zoom = Math.Min(zw, zh);
            _offset = new Point((_canvas.Width - (int)(_bmp.Width * _zoom)) / 2, (_canvas.Height - (int)(_bmp.Height * _zoom)) / 2);
            _canvas.Invalidate();
        }

        // transform image -> écran (sans rotation : rotation appliquee autour du centre)
        private Point ImgToScreen(double ix, double iy)
        {
            double cx = _bmp.Width / 2.0, cy = _bmp.Height / 2.0;
            double dx = ix - cx, dy = iy - cy;
            double a = _rotation * Math.PI / 180.0;
            double rx = dx * Math.Cos(a) - dy * Math.Sin(a);
            double ry = dx * Math.Sin(a) + dy * Math.Cos(a);
            return new Point((int)(cx * _zoom + _offset.X + rx * _zoom), (int)(cy * _zoom + _offset.Y + ry * _zoom));
        }

        private PointF ScreenToImg(Point s)
        {
            double cx = _bmp.Width / 2.0, cy = _bmp.Height / 2.0;
            double px = (s.X - _offset.X) / _zoom - cx;
            double py = (s.Y - _offset.Y) / _zoom - cy;
            double a = -_rotation * Math.PI / 180.0;
            double rx = px * Math.Cos(a) - py * Math.Sin(a);
            double ry = px * Math.Sin(a) + py * Math.Cos(a);
            return new PointF((float)(rx + cx), (float)(ry + cy));
        }

        private void DrawCanvas(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.InterpolationMode = InterpolationMode.Bilinear;
            if (_bmp == null) return;

            // centre du rendu : coin image a _offset, mise a l'échelle _zoom, rotation autour du centre
            g.TranslateTransform(_offset.X + _bmp.Width * _zoom / 2f, _offset.Y + _bmp.Height * _zoom / 2f);
            g.RotateTransform(_rotation);
            g.TranslateTransform(-_bmp.Width * _zoom / 2f, -_bmp.Height * _zoom / 2f);
            g.ScaleTransform(_zoom, _zoom);

            float s = 1 + _contrast;
            float t = 0.5f * (1 - s);
            float bright = _brightness;
            float scale = _invert ? -s : s;
            float offset = _invert ? (s + t + bright) : (t + bright);
            ColorMatrix cm = new ColorMatrix(new float[][]
            {
                new float[] { scale, 0, 0, 0, 0 },
                new float[] { 0, scale, 0, 0, 0 },
                new float[] { 0, 0, scale, 0, 0 },
                new float[] { 0, 0, 0, 1, 0 },
                new float[] { offset, offset, offset, 0, 1 }
            });
            using (ImageAttributes ia = new ImageAttributes())
            {
                ia.SetColorMatrix(cm);
                g.DrawImage(_bmp, new Rectangle(0, 0, _bmp.Width, _bmp.Height), 0, 0, _bmp.Width, _bmp.Height, GraphicsUnit.Pixel, ia);
            }
            g.ResetTransform();

            // annotations (coordonnées image)
            foreach (ImageAnnotation a in _ann)
            {
                if (a.Kind == "fleche")
                {
                    Point p1 = ImgToScreen(a.X1, a.Y1);
                    Point p2 = ImgToScreen(a.X2, a.Y2);
                    using (Pen pen = new Pen(Color.FromArgb(255, 200, 60), 2.2f))
                    {
                        pen.EndCap = LineCap.ArrowAnchor;
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.DrawLine(pen, p1, p2);
                    }
                }
                else if (a.Kind == "texte")
                {
                    Point p1 = ImgToScreen(a.X1, a.Y1);
                    using (Font f = new Font("Segoe UI", 10f, FontStyle.Bold))
                    {
                        Size sz = TextRenderer.MeasureText(g, a.Text, f);
                        using (SolidBrush bg = new SolidBrush(Color.FromArgb(15, 23, 42)))
                        {
                            g.FillRectangle(bg, p1.X - 3, p1.Y - sz.Height - 3, sz.Width + 8, sz.Height + 6);
                        }
                        TextRenderer.DrawText(g, a.Text, f, new Point(p1.X + 1, p1.Y - sz.Height), Color.FromArgb(255, 200, 60));
                    }
                }
            }
        }

        private void CanvasDown(object sender, MouseEventArgs e)
        {
            _canvas.Focus();
            if (_tool == "texte")
            {
                PointF ip = ScreenToImg(e.Location);
                string txt = AskText(this, "Annotation", "Texte a placer sur l'image :");
                if (!string.IsNullOrEmpty(txt))
                {
                    ImageAnnotation a = new ImageAnnotation();
                    a.Kind = "texte";
                    a.X1 = ip.X; a.Y1 = ip.Y; a.X2 = ip.X; a.Y2 = ip.Y;
                    a.Text = txt;
                    a.CreatedAt = Store.NowISO();
                    a.Author = Store.CurrentUser != null ? Store.CurrentUser.DisplayName : "";
                    _ann.Add(a);
                    Persist();
                    _canvas.Invalidate();
                }
                return;
            }
            if (_tool == "suppr")
            {
                PointF ip = ScreenToImg(e.Location);
                ImageAnnotation best = null;
                double bestD = 1e9;
                foreach (ImageAnnotation a in _ann)
                {
                    double d = DistToSeg(ip, a);
                    if (d < bestD) { bestD = d; best = a; }
                }
                if (best != null && bestD < 30 / _zoom)
                {
                    _ann.Remove(best);
                    Persist();
                    _canvas.Invalidate();
                }
                return;
            }
            if (_tool == "fleche")
            {
                _dragStart = e.Location;
                return;
            }
            _panning = true;
            _panStart = e.Location;
        }

        private double DistToSeg(PointF p, ImageAnnotation a)
        {
            double x1 = a.X1, y1 = a.Y1, x2 = a.X2, y2 = a.Y2;
            if (a.Kind == "texte") { x2 = x1; y2 = y1 + 1; }
            double vx = x2 - x1, vy = y2 - y1;
            double len2 = vx * vx + vy * vy;
            double t = len2 == 0 ? 0 : ((p.X - x1) * vx + (p.Y - y1) * vy) / len2;
            if (t < 0) t = 0; if (t > 1) t = 1;
            double cx = x1 + t * vx, cy = y1 + t * vy;
            return Math.Sqrt((p.X - cx) * (p.X - cx) + (p.Y - cy) * (p.Y - cy));
        }

        private void CanvasMove(object sender, MouseEventArgs e)
        {
            if (_panning)
            {
                _offset.X += e.X - _panStart.X;
                _offset.Y += e.Y - _panStart.Y;
                _panStart = e.Location;
                _canvas.Invalidate();
            }
        }

        private void CanvasUp(object sender, MouseEventArgs e)
        {
            if (_dragStart.HasValue)
            {
                Point start = _dragStart.Value;
                if (Math.Abs(start.X - e.X) + Math.Abs(start.Y - e.Y) > 8)
                {
                    PointF i1 = ScreenToImg(start);
                    PointF i2 = ScreenToImg(e.Location);
                    ImageAnnotation a = new ImageAnnotation();
                    a.Kind = "fleche";
                    a.X1 = i1.X; a.Y1 = i1.Y; a.X2 = i2.X; a.Y2 = i2.Y;
                    a.CreatedAt = Store.NowISO();
                    a.Author = Store.CurrentUser != null ? Store.CurrentUser.DisplayName : "";
                    _ann.Add(a);
                    Persist();
                    _canvas.Invalidate();
                }
                _dragStart = null;
            }
            _panning = false;
        }

        private void Persist()
        {
            _file.ImageAnnotations = _ann;
            Store.UpdateFile(_file, _file.PatientId);
        }

        public static string AskText(IWin32Window owner, string title, string label)
        {
            Form f = new TvForm();
            f.Text = title;
            f.FormBorderStyle = FormBorderStyle.FixedDialog;
            f.StartPosition = FormStartPosition.CenterParent;
            f.AutoScaleMode = AutoScaleMode.Dpi;
            f.ShowInTaskbar = false;
            f.ClientSize = new Size(380, 130);
            TextBox t = Ui.Input();
            t.Dock = DockStyle.Top;
            f.Controls.Add(t);
            Label l = Ui.Caption(label, false, 9.5f);
            l.Dock = DockStyle.Top;
            l.Padding = new Padding(10, 10, 10, 4);
            f.Controls.Add(l);
            FlowLayoutRow row = new FlowLayoutRow(f);
            FlatButton cancel = FlatButton.SecondaryBtn("Annuler");
            cancel.Click += delegate { f.DialogResult = DialogResult.Cancel; f.Close(); };
            FlatButton ok = FlatButton.PrimaryBtn("Valider");
            ok.Click += delegate { f.DialogResult = DialogResult.OK; f.Close(); };
            row.Controls.Add(cancel);
            row.Controls.Add(ok);
            f.AcceptButton = null;
            t.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { f.DialogResult = DialogResult.OK; f.Close(); } };
            if (f.ShowDialog(owner) == DialogResult.OK) return t.Text;
            return null;
        }
    }

    // ------------------------------------------------------------------
    // Galerie de fichiers d'un patient (imagerie, scans, documents).
    // ------------------------------------------------------------------
    public class FileGallery : Panel
    {
        public string Kind;   // imaging | scan3d | document
        public Patient Patient;
        public Action OnChanged;
        private FlowLayoutPanel _cards;

        public FileGallery(string kind)
        {
            Kind = kind;
            AutoScroll = true;
            BackColor = Theme.Panel;
            Padding = new Padding(12);
            AllowDrop = true;

            _cards = new FlowLayoutPanel();
            _cards.Dock = DockStyle.Fill;
            _cards.AutoScroll = true;
            _cards.BackColor = Theme.Panel;
            Controls.Add(_cards);

            DragEnter += delegate(object s, DragEventArgs e)
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            };
            DragDrop += delegate(object s, DragEventArgs e)
            {
                string[] paths = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (paths != null && paths.Length > 0 && Patient != null)
                {
                    TvApp.ImportFiles(FindForm(), Patient, Kind, paths);
                    RefreshGallery();
                    if (OnChanged != null) OnChanged();
                }
            };
        }

        public void SetPatient(Patient p)
        {
            Patient = p;
            RefreshGallery();
        }

        public void RefreshGallery()
        {
            if (Patient == null) return;
            _cards.SuspendLayout();
            _cards.Controls.Clear();
            List<PFile> files = Store.FilesFor(Patient.Id).Where(f => f.Kind == Kind).ToList();
            if (files.Count == 0)
            {
                Label empty = Ui.Muted(Kind == "imaging"
                    ? "Aucune image. Utilisez \"Importer\" ou glissez des fichiers (DICOM non compresse, JPG, PNG)."
                    : Kind == "scan3d"
                        ? "Aucun scan 3D. Importez des fichiers STL, PLY ou OBJ (exports 3Shape, Medit, iTero)."
                        : "Aucun document. Utilisez \"Importer\" ou glissez des fichiers (PDF, images...).");
                empty.Dock = DockStyle.Top;
                empty.Padding = new Padding(8, 20, 8, 20);
                empty.MaximumSize = new Size(600, 0);
                empty.AutoSize = true;
                _cards.Controls.Add(empty);
            }
            foreach (PFile f in files) _cards.Controls.Add(MakeCard(f));
            _cards.ResumeLayout();
        }

        private Panel MakeCard(PFile f)
        {
            Panel card = new Panel();
            card.Width = 178;
            card.Height = 196;
            card.Margin = new Padding(6);
            card.BackColor = Theme.Bg;
            card.BorderStyle = BorderStyle.None;
            card.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) OpenFile(f); };

            PictureBox pic = new PictureBox();
            pic.Location = new Point(6, 6);
            pic.Size = new Size(166, 104);
            pic.SizeMode = PictureBoxSizeMode.Zoom;
            pic.BackColor = Color.FromArgb(24, 32, 46);
            pic.Cursor = Cursors.Hand;
            pic.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) OpenFile(f); };
            try
            {
                if (f.Kind == "document" && (f.Mime != null && f.Mime.StartsWith("image")))
                {
                    using (Image img = Store.LoadImage(f)) if (img != null) pic.Image = img.GetThumbnailImage(166, 104, null, IntPtr.Zero);
                }
                else if (f.Kind != "scan3d")
                {
                    string ext = (Path.GetExtension(f.OriginalName ?? "") ?? "").ToLowerInvariant();
                    if (ext == ".dcm" || ext == ".dicom")
                    {
                        byte[] bytes = Store.ReadFileBytes(f);
                        DicomImage di = DicomFile.ParseBytes(bytes);
                        using (Bitmap bmp = DicomFile.ToBitmap(di))
                            pic.Image = bmp.GetThumbnailImage(166, 104, null, IntPtr.Zero);
                    }
                    else
                    {
                        using (Image img = Store.LoadImage(f)) if (img != null) pic.Image = img.GetThumbnailImage(166, 104, null, IntPtr.Zero);
                    }
                }
            }
            catch { }
            card.Controls.Add(pic);
            if (pic.Image == null)
            {
                IconBox ib = new IconBox(f.Kind == "scan3d" ? "cube" : "quote", 40, Theme.Accent);
                ib.Location = new Point(69, 38);
                card.Controls.Add(ib);
                ib.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) OpenFile(f); };
            }

            Label name = new Label();
            name.Text = f.OriginalName;
            name.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            name.ForeColor = Theme.Text;
            name.Location = new Point(8, 116);
            name.Size = new Size(162, 16);
            name.AutoEllipsis = true;
            card.Controls.Add(name);

            string sub = "";
            if (f.Kind == "imaging") sub = Labels.Modality(f.Modality);
            else if (f.Kind == "scan3d") sub = f.Arch != "" ? ("Arcade : " + f.Arch) : "Scan 3D";
            DateTime d;
            if (DateTime.TryParse(f.CreatedAt, out d)) sub += (sub == "" ? "" : " - ") + d.ToString("dd/MM/yyyy");
            Label meta = new Label();
            meta.Text = sub;
            meta.Font = new Font("Segoe UI", 8f);
            meta.ForeColor = Theme.Muted;
            meta.Location = new Point(8, 132);
            meta.Size = new Size(162, 14);
            meta.AutoEllipsis = true;
            card.Controls.Add(meta);

            Label tooth = new Label();
            tooth.Text = f.ToothFdi > 0 ? ("Dent " + f.ToothFdi) : "";
            tooth.Font = new Font("Segoe UI", 8f, FontStyle.Bold);
            tooth.ForeColor = Theme.Primary;
            tooth.Location = new Point(8, 148);
            tooth.Size = new Size(162, 14);
            card.Controls.Add(tooth);

            FlatButton open = FlatButton.Styled("Ouvrir", Theme.Primary, Color.White);
            open.Location = new Point(6, 164); open.Size = new Size(70, 26);
            open.Font = new Font("Segoe UI", 8f);
            open.Click += delegate { OpenFile(f); };
            card.Controls.Add(open);

            FlatButton link = FlatButton.Styled("Dent", Color.White, Theme.Text);
            link.Location = new Point(80, 164); link.Size = new Size(42, 26);
            link.Font = new Font("Segoe UI", 8f);
            link.Click += delegate
            {
                string raw = ImagingViewerForm.AskText(FindForm(), "Lier une dent", "Numéro FDI de la dent concernee (vide pour retirer le lien) :");
                if (raw == null) return;
                raw = raw.Trim();
                int fdi = 0;
                if (raw.Length > 0 && (!int.TryParse(raw, out fdi) || !Fdi.Valid(fdi)))
                {
                    Ui.Error(FindForm(), "Numéro FDI invalide. Exemples : 16, 21, 36, 51.");
                    return;
                }
                f.ToothFdi = fdi;
                Store.UpdateFile(f, f.PatientId);
                RefreshGallery();
                Ui.Notify(fdi > 0 ? "Fichier lie a la dent " + fdi + "." : "Lien de dent retire.");
                if (OnChanged != null) OnChanged();
            };
            card.Controls.Add(link);

            FlatButton del = FlatButton.Styled("X", Color.White, Theme.Danger);
            del.Location = new Point(126, 164); del.Size = new Size(46, 26);
            del.Font = new Font("Segoe UI", 8f);
            del.Click += delegate
            {
                if (Ui.Confirm(FindForm(), "Supprimer ce fichier ?", "Le fichier \"" + f.OriginalName + "\" sera definitivement supprimé du dossier. Cette action est journalisee.", true))
                {
                    Store.DeleteFile(f);
                    RefreshGallery();
                    Ui.Notify("Fichier supprimé.");
                    if (OnChanged != null) OnChanged();
                }
            };
            card.Controls.Add(del);
            return card;
        }

        private void OpenFile(PFile f)
        {
            if (f.Kind == "scan3d")
            {
                TvApp.OpenScanViewer(f);
            }
            else if (f.Kind == "imaging")
            {
                try
                {
                    using (ImagingViewerForm v = new ImagingViewerForm(f)) v.ShowDialog(FindForm());
                    RefreshGallery();
                }
                catch (Exception ex) { Ui.Error(FindForm(), ex.Message); }
            }
            else
            {
                try
                {
                    // copie dechiffree temporaire (supprimee a la fermeture de ToothVibe)
                    Shell.Open(Store.MaterializeFile(f));
                }
                catch (Exception ex) { Ui.Error(FindForm(), "Impossible d'ouvrir le fichier : " + ex.Message); }
            }
        }
    }
}
