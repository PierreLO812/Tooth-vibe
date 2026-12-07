#if TV_DEMO
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace ToothVibe
{
    // Données de demonstration : 100 % fictives, clairement nommees "PATIENT TEST".
    public static class Demo
    {
        public static void Seed()
        {
            if (Store.Data.Settings.DemoLoaded)
            {
                Ui.Notify("Les données de demonstration sont déjà chargees.");
                return;
            }

            // ---------------- patients ----------------
            Patient claire = NewPatient("PATIENT TEST", "Claire", "1978-05-12", "F", "01 23 45 67 89", "claire.test@exemple.fr",
                "12 rue des Lilas, 45000 Orleans", "Penicilline (declaree)", "Terrain allergique - vérifier avant antibiotherapie");
            Patient anais = NewPatient("PATIENT TEST", "Anais", "1990-11-03", "F", "02 34 56 78 90", "anais.test@exemple.fr",
                "8 avenue de la Gare, 45000 Orleans", "", "");
            Patient leo = NewPatient("PATIENT TEST", "Leo", "2017-06-25", "M", "", "famille.test@exemple.fr",
                "3 impasse du Parc, 45100 Fleury-les-Aubrais", "", "Dentition mixte en cours");

            // consentements
            foreach (Patient p in new Patient[] { claire, anais, leo })
            {
                Store.SetConsent(p.Id, "soins", true);
                Store.SetConsent(p.Id, "imagerie", true);
            }
            Store.SetConsent(claire.Id, "ia", true);

            // ---------------- odontogramme ----------------
            SetTooth(claire, 36, "extraite");
            SetTooth(claire, 46, "implant");
            SetTooth(claire, 21, "couronne");
            Carie(anais, 16, "O");
            Resto(anais, 16, "M", "composite");
            Carie(anais, 36, "O");
            Resto(anais, 26, "D", "composite");
            Carie(leo, 54, "O");
            Carie(leo, 74, "O");

            // ---------------- actes ----------------
            Acte(claire, 0, "Detartrage complet", "2025-11-12", "");
            Acte(claire, 46, "Pose d'implant", "2025-09-18", "Implant 46, osteointegration vérifiée");
            Acte(anais, 36, "Composite 2 faces", "2025-10-03", "faces O et M");
            Acte(anais, 0, "Detartrage complet", "2025-06-15", "");
            Acte(leo, 54, "Application de fluor", "2025-11-02", "Prevention caries - rendez-vous dans 6 mois");

            // ---------------- fournisseur ----------------
            Supplier sup = new Supplier();
            sup.Id = Store.NewId();
            sup.Nom = "DentalPro Distribution (DEMO)";
            sup.Contact = "Service client";
            sup.Email = "commande@dentalpro.exemple";
            sup.Téléphone = "01 23 45 67 00";
            sup.SiteUrl = "https://exemple.fr";
            sup.Notes = "Fournisseur fictif fourni avec les données de demonstration.";
            Store.Data.Suppliers.Add(sup);

            // ---------------- stock ----------------
            StockItem gants = NewStockItem("Gants nitrile taille M (boite de 100)", "GNT-M", "Consommables", 10, sup.Id, "boite");
            AddLot(gants, "LOT-GNT-2025-401", 3, "");
            StockItem composite = NewStockItem("Composite universel A2 (seringue)", "COMP-A2", "Materiaux", 5, sup.Id, "seringue");
            AddLot(composite, "LOT-COMP-2025-118", 25, DateTime.Now.AddDays(12).ToString("yyyy-MM-dd"));
            StockItem anesth = NewStockItem("Anesthetique articaine 4% (boite)", "ANES-ART", "Pharmacie", 6, sup.Id, "boite");
            AddLot(anesth, "LOT-ANES-2024-77", 12, DateTime.Now.AddDays(-5).ToString("yyyy-MM-dd"));
            StockItem blouses = NewStockItem("Blouses patient jetables", "BLS-01", "Consommables", 10, "", "unite");
            AddLot(blouses, "LOT-BLS-001", 40, "");
            StockItem fluor = NewStockItem("Gel fluor application", "FLR-02", "Prevention", 4, "", "tube");
            AddLot(fluor, "LOT-FLR-003", 15, "");

            // ---------------- devis accepte ----------------
            Quote q = new Quote();
            q.PatientId = claire.Id;
            q.Objet = "Couronne céramo-métallique sur implant 46";
            q.ValidUntil = DateTime.Now.AddMonths(2).ToString("yyyy-MM-dd");
            List<QuoteLine> qlines = new List<QuoteLine>();
            qlines.Add(NewLine("Couronne céramo-métallique sur implant", 46, 1, 550));
            qlines.Add(NewLine("Frais de mise en oeuvre et rendez-vous de controle", 46, 1, 80));
            Store.SaveQuote(q, qlines);
            Store.SetQuoteStatus(q, "envoye");
            Store.SetQuoteStatus(q, "accepte");

            // ---------------- imagerie de demonstration ----------------
            string tmpPano = Path.Combine(Path.GetTempPath(), "tv_demo_pano.png");
            using (Bitmap b = GeneratePanoramic()) b.Save(tmpPano, ImageFormat.Png);
            PFile pano = Store.SaveFile(claire.Id, "imaging", "radio_panoramique_DEMO.png", tmpPano, null);
            pano.Modality = "panoramique";
            Store.UpdateFile(pano, claire.Id);
            try { File.Delete(tmpPano); } catch { }

            string tmpRetro = Path.Combine(Path.GetTempPath(), "tv_demo_retro.png");
            using (Bitmap b = GenerateRetro()) b.Save(tmpRetro, ImageFormat.Png);
            PFile retro = Store.SaveFile(anais.Id, "imaging", "retroalveolaire_21_DEMO.png", tmpRetro, null);
            retro.Modality = "retroalveolaire";
            retro.ToothFdi = 21;
            Store.UpdateFile(retro, anais.Id);
            try { File.Delete(tmpRetro); } catch { }

            // ---------------- scans 3D de demonstration ----------------
            string tmpScan1 = Path.Combine(Path.GetTempPath(), "tv_demo_maxillaire.stl");
            WriteArchStl(tmpScan1, 1.0f, 55f, 40f);
            PFile scan1 = Store.SaveFile(leo.Id, "scan3d", "scan_maxillaire_DEMO.stl", tmpScan1, null);
            scan1.Arch = "maxillaire";
            scan1.Source = "autre";
            Store.UpdateFile(scan1, leo.Id);
            try { File.Delete(tmpScan1); } catch { }

            string tmpScan2 = Path.Combine(Path.GetTempPath(), "tv_demo_mandibulaire.stl");
            WriteArchStl(tmpScan2, 0.92f, 52f, 36f);
            PFile scan2 = Store.SaveFile(leo.Id, "scan3d", "scan_mandibulaire_DEMO.stl", tmpScan2, null);
            scan2.Arch = "mandibulaire";
            scan2.Source = "autre";
            Store.UpdateFile(scan2, leo.Id);
            try { File.Delete(tmpScan2); } catch { }

            Store.Data.Settings.DemoLoaded = true;
            Store.Audit("demo.load", "cabinet", "", "Données de demonstration chargees");
            Store.Save();
            Ui.Notify("Demonstration chargee : 3 patients TEST, stock, devis, radio et scans.");
        }

        // ---------------- aides ----------------

        private static Patient NewPatient(string nom, string prenom, string dob, string sexe, string tel, string mail, string adresse, string allergies, string alertes)
        {
            Patient p = new Patient();
            p.Nom = nom;
            p.Prenom = prenom;
            p.DateNaissance = dob;
            p.Sexe = sexe;
            p.Téléphone = tel;
            p.Email = mail;
            p.Adresse = adresse;
            p.Allergies = allergies;
            p.Alertes = alertes;
            p.Notes = "Dossier de demonstration - données fictives.";
            Store.SavePatient(p);
            return p;
        }

        private static void SetTooth(Patient p, int fdi, string presence)
        {
            ToothRec t = Store.GetOrCreateTooth(p.Id, fdi);
            t.Presence = presence;
            Store.SaveTooth(t, p.Id);
        }

        private static void Carie(Patient p, int fdi, string face)
        {
            ToothRec t = Store.GetOrCreateTooth(p.Id, fdi);
            SurfaceRec s = Store.GetOrCreateSurface(t.Id, face);
            s.Caries = true;
            Store.SaveSurface(s, p.Id, fdi);
        }

        private static void Resto(Patient p, int fdi, string face, string kind)
        {
            ToothRec t = Store.GetOrCreateTooth(p.Id, fdi);
            SurfaceRec s = Store.GetOrCreateSurface(t.Id, face);
            s.Restauration = kind;
            Store.SaveSurface(s, p.Id, fdi);
        }

        private static void Acte(Patient p, int fdi, string libellé, string date, string desc)
        {
            Acte a = new Acte();
            a.PatientId = p.Id;
            a.ToothFdi = fdi;
            a.Libelle = libellé;
            a.Date = date;
            a.Description = desc;
            Store.SaveActe(a);
        }

        private static StockItem NewStockItem(string nom, string sku, string cat, int seuil, string supId, string unite)
        {
            StockItem it = new StockItem();
            it.Id = Store.NewId();
            it.Nom = nom;
            it.Sku = sku;
            it.Categorie = cat;
            it.SeuilAlerte = seuil;
            it.FournisseurId = supId;
            it.Unite = unite;
            it.Actif = true;
            Store.Data.StockItems.Add(it);
            Store.Audit("stock.item.create", "stock_item", it.Id, "Article créé : " + nom);
            return it;
        }

        private static void AddLot(StockItem item, string code, int qty, string expires)
        {
            StockLot lot = new StockLot();
            lot.Id = Store.NewId();
            lot.ItemId = item.Id;
            lot.LotCode = code;
            lot.Quantite = 0;
            lot.ExpiresAt = expires;
            lot.ReceivedAt = Store.NowISO();
            Store.Data.StockLots.Add(lot);
            Store.AddMovement(item, lot, qty, "entree", "Lot initial (demonstration)");
        }

        private static QuoteLine NewLine(string libellé, int fdi, double qte, double pu)
        {
            QuoteLine l = new QuoteLine();
            l.Libelle = libellé;
            l.ToothFdi = fdi;
            l.Qte = qte;
            l.PrixUnitaireHt = pu;
            return l;
        }

        // ---------------- image panoramique procedurale ----------------

        private static Bitmap GeneratePanoramic()
        {
            int W = 1200, H = 560;
            Bitmap b = new Bitmap(W, H);
            using (Graphics g = Graphics.FromImage(b))
            {
                Rectangle r = new Rectangle(0, 0, W, H);
                using (LinearGradientBrush bg = new LinearGradientBrush(r, Color.FromArgb(12, 14, 22), Color.FromArgb(30, 34, 46), LinearGradientMode.Vertical))
                {
                    g.FillRectangle(bg, r);
                }
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Random rnd = new Random(42);
                // arcs osseux
                using (SolidBrush bone = new SolidBrush(Color.FromArgb(44, 48, 62)))
                {
                    g.FillEllipse(bone, 140, 90, 920, 320);
                    g.FillEllipse(bone, 180, 220, 840, 300);
                }
                // dents superieures et inferieures le long d'arcs
                DrawArch(g, rnd, W / 2, 250, 430, 200, true);
                DrawArch(g, rnd, W / 2, 330, 410, 190, false);
                // rachis / sinus
                using (SolidBrush s = new SolidBrush(Color.FromArgb(58, 62, 78)))
                {
                    g.FillEllipse(s, 560, 20, 80, 70);
                }
                // label
                using (Font f = new Font("Segoe UI", 13f, FontStyle.Bold))
                {
                    TextRenderer.DrawText(g, "IMAGE DE DEMONSTRATION - ToothVibe", f, new Point(0, 0), Color.FromArgb(255, 200, 60),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    SizeF sz = g.MeasureString("IMAGE DE DEMONSTRATION - ToothVibe", f);
                    g.DrawString("IMAGE DE DEMONSTRATION - ToothVibe", f, Brushes.Gold, new PointF((W - sz.Width) / 2, 16));
                }
            }
            return b;
        }

        private static void DrawArch(Graphics g, Random rnd, int cx, int cy, int rx, int ry, bool upper)
        {
            for (int i = 0; i < 16; i++)
            {
                double t = Math.PI * (0.08 + 0.84 * (i / 15.0));
                double x = upper ? cx - Math.Cos(t) * rx : cx - Math.Cos(t) * rx;
                double y = upper ? cy - Math.Sin(t) * ry : cy + Math.Sin(t) * ry;
                int w = i % 2 == 0 ? 22 : 18;
                int h = 34 + rnd.Next(0, 10);
                int bright = 150 + rnd.Next(0, 70);
                using (SolidBrush tb = new SolidBrush(Color.FromArgb(bright, bright, bright + 8)))
                {
                    g.FillRectangle(tb, (float)(x - w / 2), (float)(y - h / 2), w, h);
                }
                if (rnd.Next(0, 4) == 0)
                {
                    using (Pen p = new Pen(Color.FromArgb(70, 74, 90), 3f))
                    {
                        g.DrawRectangle(p, (float)(x - w / 2), (float)(y - h / 2), w, h);
                    }
                }
            }
        }

        private static Bitmap GenerateRetro()
        {
            int W = 420, H = 520;
            Bitmap b = new Bitmap(W, H);
            using (Graphics g = Graphics.FromImage(b))
            {
                Rectangle r = new Rectangle(0, 0, W, H);
                g.FillRectangle(new SolidBrush(Color.FromArgb(16, 18, 26)), r);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                // couronne
                using (SolidBrush tb = new SolidBrush(Color.FromArgb(205, 208, 216)))
                {
                    g.FillRectangle(tb, 150, 120, 120, 150);
                }
                // racines
                using (SolidBrush root = new SolidBrush(Color.FromArgb(165, 168, 180)))
                {
                    g.FillPolygon(root, new PointF[] { new PointF(150, 270), new PointF(170, 430), new PointF(196, 270) });
                    g.FillPolygon(root, new PointF[] { new PointF(224, 270), new PointF(248, 430), new PointF(270, 270) });
                }
                // alveole
                using (Pen p = new Pen(Color.FromArgb(60, 64, 80), 2.5f))
                {
                    g.DrawRectangle(p, 140, 110, 140, 160);
                }
                using (Font f = new Font("Segoe UI", 11f, FontStyle.Bold))
                {
                    g.DrawString("IMAGE DE DEMONSTRATION", f, Brushes.Gold, new PointF(40, 8));
                }
            }
            return b;
        }

        // ---------------- maillage STL procedurale (arcade) ----------------

        private static void WriteArchStl(string path, float scale, float a, float bb)
        {
            int N = 70, M = 12;   // segments
            List<float[]> verts = new List<float[]>();
            for (int i = 0; i <= N; i++)
            {
                double theta = (-75.0 + 150.0 * i / N) * Math.PI / 180.0;
                for (int j = 0; j <= M; j++)
                {
                    double w = 0.72 + 0.5 * j / (double)M;
                    float x = (float)(Math.Cos(theta) * a * w * scale);
                    float z = (float)(Math.Sin(theta) * bb * w * scale);
                    float y = (float)(-3.0 + 6.0 * Math.Sin(Math.PI * j / (double)M)) * scale;
                    verts.Add(new float[] { x, y, z });
                }
            }
            List<int> tris = new List<int>();
            for (int i = 0; i < N; i++)
            {
                for (int j = 0; j < M; j++)
                {
                    int v00 = i * (M + 1) + j;
                    int v01 = v00 + 1;
                    int v10 = (i + 1) * (M + 1) + j;
                    int v11 = v10 + 1;
                    tris.Add(v00); tris.Add(v10); tris.Add(v11);
                    tris.Add(v00); tris.Add(v11); tris.Add(v01);
                }
            }
            // ecriture STL binaire (unites : millimetres)
            using (FileStream fs = File.Create(path))
            using (BinaryWriter w = new BinaryWriter(fs))
            {
                byte[] header = new byte[80];
                string label = "ToothVibe demo arch";
                for (int i = 0; i < label.Length && i < 79; i++) header[i] = (byte)label[i];
                w.Write(header);
                w.Write((uint)(tris.Count / 3));
                for (int t = 0; t < tris.Count; t += 3)
                {
                    float[] v1 = verts[tris[t]], v2 = verts[tris[t + 1]], v3 = verts[tris[t + 2]];
                    float e1x = v2[0] - v1[0], e1y = v2[1] - v1[1], e1z = v2[2] - v1[2];
                    float e2x = v3[0] - v1[0], e2y = v3[1] - v1[1], e2z = v3[2] - v1[2];
                    float nx = e1y * e2z - e1z * e2y, ny = e1z * e2x - e1x * e2z, nz = e1x * e2y - e1y * e2x;
                    float len = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
                    if (len < 1e-9f) len = 1;
                    w.Write(nx / len); w.Write(ny / len); w.Write(nz / len);
                    w.Write(v1[0]); w.Write(v1[1]); w.Write(v1[2]);
                    w.Write(v2[0]); w.Write(v2[1]); w.Write(v2[2]);
                    w.Write(v3[0]); w.Write(v3[1]); w.Write(v3[2]);
                    w.Write((ushort)0);
                }
            }
        }
    }
}
#endif
