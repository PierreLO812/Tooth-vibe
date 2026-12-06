using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace ToothVibe
{
    // Racine des donnees persistees (JSON local, enregistrement atomique).
    public class AppData
    {
        public int Version = 1;
        public Settings Settings = new Settings();
        public List<User> Users = new List<User>();
        public List<Patient> Patients = new List<Patient>();
        public List<Consent> Consents = new List<Consent>();
        public List<PFile> Files = new List<PFile>();
        public List<ToothRec> Teeth = new List<ToothRec>();
        public List<SurfaceRec> Surfaces = new List<SurfaceRec>();
        public List<Acte> Actes = new List<Acte>();
        public List<StockItem> StockItems = new List<StockItem>();
        public List<StockLot> StockLots = new List<StockLot>();
        public List<StockMovement> StockMovements = new List<StockMovement>();
        public List<Supplier> Suppliers = new List<Supplier>();
        public List<Quote> Quotes = new List<Quote>();
        public List<QuoteLine> QuoteLines = new List<QuoteLine>();
        public List<AuditEntry> Audit = new List<AuditEntry>();
        public List<AiRequestLog> AiRequests = new List<AiRequestLog>();
        public int PatientSeq = 0;
        public Dictionary<int, int> QuoteSeq = new Dictionary<int, int>();
    }

    public static class Store
    {
        public static AppData Data;
        public static User CurrentUser;
        public static string DataDir;

        private static JavaScriptSerializer _json;

        static Store()
        {
            _json = new JavaScriptSerializer();
            _json.MaxJsonLength = int.MaxValue;
            Data = new AppData();
            DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ToothVibe");
        }

        public static string FilesDir { get { return Path.Combine(DataDir, "files"); } }

        public static string NewId() { return Guid.NewGuid().ToString("D"); }
        public static string NowISO() { return DateTime.UtcNow.ToString("o"); }
        public static string Today() { return DateTime.Now.ToString("yyyy-MM-dd"); }

        // ---------------- chargement / sauvegarde ----------------

        public static void Load()
        {
            Directory.CreateDirectory(DataDir);
            Directory.CreateDirectory(FilesDir);
            string path = Path.Combine(DataDir, "data.json");
            if (!File.Exists(path)) { Data = new AppData(); Save(); return; }
            try
            {
                string text = File.ReadAllText(path, Encoding.UTF8);
                AppData loaded = _json.Deserialize<AppData>(text);
                if (loaded != null) Data = loaded;
            }
            catch (Exception ex)
            {
                // un fichier illisible ne doit jamais ecraser les donnees : on garde une copie
                string backup = path + ".corrupt-" + DateTime.Now.ToString("yyyyMMddHHmmss");
                try { File.Copy(path, backup, true); } catch { }
                System.Windows.Forms.MessageBox.Show(
                    "Le fichier de donnees n'a pas pu etre lu.\nUne copie de secours a ete conservee :\n" + backup +
                    "\n\nDetail : " + ex.Message, "ToothVibe - donnees", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Warning);
                Data = new AppData();
            }
        }

        public static void Save()
        {
            string path = Path.Combine(DataDir, "data.json");
            string tmp = path + ".tmp";
            string text = _json.Serialize(Data);
            File.WriteAllText(tmp, text, Encoding.UTF8);
            if (File.Exists(path))
            {
                try { File.Replace(tmp, path, path + ".bak"); }
                catch (IOException) { File.Copy(tmp, path, true); try { File.Delete(tmp); } catch { } }
            }
            else
            {
                File.Move(tmp, path);
            }
        }

        // ---------------- mots de passe (PBKDF2) ----------------

        public static string HashPassword(string password)
        {
            byte[] salt = new byte[16];
            using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(salt);
            return HashPassword(password, salt, 100000);
        }

        private static string HashPassword(string password, byte[] salt, int iterations)
        {
            using (var pbkdf2 = new Rfc2898DeriveBytes(password, salt, iterations))
            {
                byte[] hash = pbkdf2.GetBytes(32);
                return "pbkdf2$" + iterations + "$" + Hex(salt) + "$" + Hex(hash);
            }
        }

        private static string Hex(byte[] b)
        {
            StringBuilder sb = new StringBuilder(b.Length * 2);
            foreach (byte x in b) sb.Append(x.ToString("x2"));
            return sb.ToString();
        }

        public static bool CheckPassword(string password, string stored)
        {
            try
            {
                string[] parts = stored.Split('$');
                if (parts.Length != 4 || parts[0] != "pbkdf2") return false;
                int iterations = int.Parse(parts[1]);
                byte[] salt = new byte[parts[2].Length / 2];
                for (int i = 0; i < salt.Length; i++) salt[i] = Convert.ToByte(parts[2].Substring(i * 2, 2), 16);
                string candidate = HashPassword(password, salt, iterations);
                return SecureEquals(candidate, stored);
            }
            catch { return false; }
        }

        private static bool SecureEquals(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        public static string PasswordIssue(string pw)
        {
            if (string.IsNullOrEmpty(pw) || pw.Length < 10) return "10 caracteres minimum.";
            bool hasLetter = false, hasDigit = false;
            foreach (char c in pw)
            {
                if (char.IsLetter(c)) hasLetter = true;
                if (char.IsDigit(c)) hasDigit = true;
            }
            if (!hasLetter || !hasDigit) return "melanger des lettres et des chiffres.";
            return null;
        }

        // ---------------- utilisateurs ----------------

        public static List<User> Users() { return Data.Users.Where(u => u.Active).ToList(); }

        public static User FindUser(string email)
        {
            string e = (email ?? "").Trim().ToLowerInvariant();
            return Data.Users.FirstOrDefault(u => u.Active && u.Email == e);
        }

        public static User CreateUser(string email, string displayName, string role, string password)
        {
            if (FindUser(email) != null) throw new Exception("Cet e-mail est deja utilise.");
            User u = new User();
            u.Id = NewId();
            u.Email = (email ?? "").Trim().ToLowerInvariant();
            u.DisplayName = (displayName ?? "").Trim();
            u.Role = role;
            u.PasswordHash = HashPassword(password);
            u.Active = true;
            Data.Users.Add(u);
            Save();
            Audit("user.create", "user", u.Id, "Creation du compte " + u.DisplayName + " (" + u.Role + ")");
            return u;
        }

        public static bool IsAdmin() { return CurrentUser != null && CurrentUser.Role == "admin"; }
        public static bool CanErase() { return CurrentUser != null && (CurrentUser.Role == "admin" || CurrentUser.Role == "praticien"); }

        // ---------------- audit ----------------

        public static void Audit(string action, string entityType, string entityId, string summary, string patientId)
        {
            AuditEntry e = new AuditEntry();
            e.Id = NewId();
            e.UserId = CurrentUser != null ? CurrentUser.Id : "";
            e.UserName = CurrentUser != null ? CurrentUser.DisplayName : "Systeme";
            e.Action = action;
            e.EntityType = entityType;
            e.EntityId = entityId ?? "";
            e.Summary = summary ?? "";
            e.PatientId = patientId ?? "";
            e.CreatedAt = NowISO();
            Data.Audit.Add(e);
        }

        public static void Audit(string action, string entityType, string entityId, string summary)
        {
            Audit(action, entityType, entityId, summary, "");
        }

        public static List<AuditEntry> AuditForPatient(string patientId)
        {
            return Data.Audit.Where(a => a.PatientId == patientId).OrderByDescending(a => a.CreatedAt).ToList();
        }

        // ---------------- patients ----------------

        public static List<Patient> Patients() { return Data.Patients.Where(p => !p.Deleted).OrderBy(p => p.Nom, StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("fr-FR"), false)).ToList(); }

        public static Patient GetPatient(string id) { return Data.Patients.FirstOrDefault(p => p.Id == id && !p.Deleted); }

        public static string NextPatientNumber()
        {
            Data.PatientSeq++;
            return DateTime.Now.Year + "-" + Data.PatientSeq.ToString("0000");
        }

        public static Patient SavePatient(Patient p)
        {
            bool isNew = string.IsNullOrEmpty(p.Id);
            if (isNew)
            {
                p.Id = NewId();
                p.CreatedAt = NowISO();
                p.CreatedBy = CurrentUser != null ? CurrentUser.DisplayName : "";
                if (string.IsNullOrEmpty(p.NumeroDossier)) p.NumeroDossier = NextPatientNumber();
                Data.Patients.Add(p);
                Audit("patient.create", "patient", p.Id, "Creation du dossier " + p.NumeroDossier, p.Id);
            }
            else
            {
                Audit("patient.update", "patient", p.Id, "Modification du dossier " + p.NumeroDossier, p.Id);
            }
            if (string.IsNullOrEmpty(p.Nom)) throw new Exception("Le nom est obligatoire.");
            p.UpdatedAt = NowISO();
            Save();
            return p;
        }

        public static List<Patient> SearchPatients(string term)
        {
            string t = Pseudonymizer.StripAccents((term ?? "").Trim().ToLowerInvariant());
            List<Patient> all = Patients();
            if (t.Length == 0) return all;
            return all.Where(p =>
            {
                string hay = Pseudonymizer.StripAccents((p.Nom + " " + p.Prenom + " " + p.NumeroDossier + " " + p.Telephone + " " + p.DateNaissance).ToLowerInvariant());
                string tDigits = new string(t.Where(char.IsDigit).ToArray());
                string telDigits = new string(p.Telephone.Where(char.IsDigit).ToArray());
                bool telMatch = tDigits.Length >= 2 && telDigits.Contains(tDigits);
                return hay.Contains(t) || telMatch;
            }).ToList();
        }

        public static void ErasePatient(Patient p)
        {
            foreach (PFile f in Data.Files.Where(f => f.PatientId == p.Id).ToList())
            {
                try { string path = Path.Combine(FilesDir, f.StorageKey); if (File.Exists(path)) File.Delete(path); } catch { }
                Data.Files.Remove(f);
            }
            int filesDeleted = 0;
            p.Deleted = true;
            p.Nom = "DOSSIER EFFACE (RGPD)";
            p.Prenom = "";
            p.NumeroDossier = "EFFACE-" + p.Id.Substring(0, 8);
            p.Telephone = ""; p.Email = ""; p.Adresse = ""; p.Notes = ""; p.Allergies = ""; p.Alertes = "";
            p.UpdatedAt = NowISO();
            Audit("patient.erase", "patient", p.Id, "Effacement RGPD du dossier " + p.NumeroDossier + " (fichiers supprimes)", p.Id);
            Save();
        }

        public static int PatientAge(Patient p)
        {
            DateTime d;
            if (p == null || !DateTime.TryParse(p.DateNaissance, out d)) return -1;
            DateTime now = DateTime.Now;
            int age = now.Year - d.Year;
            if (now.Month < d.Month || (now.Month == d.Month && now.Day < d.Day)) age--;
            return age;
        }

        // ---------------- consentements ----------------

        public static Consent GetConsent(string patientId, string type)
        {
            return Data.Consents.FirstOrDefault(c => c.PatientId == patientId && c.Type == type);
        }

        public static void SetConsent(string patientId, string type, bool granted)
        {
            Consent c = GetConsent(patientId, type);
            if (c == null)
            {
                c = new Consent();
                c.Id = NewId();
                c.PatientId = patientId;
                c.Type = type;
                Data.Consents.Add(c);
            }
            if (granted && !c.Granted) { c.Granted = true; c.GrantedAt = NowISO(); c.RevokedAt = ""; }
            if (!granted && c.Granted) { c.Granted = false; c.RevokedAt = NowISO(); }
            c.Proof = CurrentUser != null ? CurrentUser.DisplayName : "";
            Audit(granted ? "consent.grant" : "consent.revoke", "consent", c.Id, "Consentement '" + type + "' " + (granted ? "accorde" : "retire"), patientId);
            Save();
        }

        // ---------------- dents / faces ----------------

        public static ToothRec GetOrCreateTooth(string patientId, int fdi)
        {
            ToothRec t = Data.Teeth.FirstOrDefault(x => x.PatientId == patientId && x.Fdi == fdi);
            if (t == null)
            {
                t = new ToothRec();
                t.Id = NewId();
                t.PatientId = patientId;
                t.Fdi = fdi;
                t.Dentition = Fdi.Dentition(fdi);
                Data.Teeth.Add(t);
            }
            return t;
        }

        public static List<ToothRec> TeethFor(string patientId) { return Data.Teeth.Where(t => t.PatientId == patientId).ToList(); }

        public static void SaveTooth(ToothRec t, string patientId)
        {
            Audit("tooth.update", "tooth", t.Id, "Dent " + t.Fdi + " : " + Labels.Presence(t.Presence), patientId);
            Save();
        }

        public static SurfaceRec GetOrCreateSurface(string toothId, string surface)
        {
            SurfaceRec s = Data.Surfaces.FirstOrDefault(x => x.ToothId == toothId && x.Surface == surface);
            if (s == null)
            {
                s = new SurfaceRec();
                s.Id = NewId();
                s.ToothId = toothId;
                s.Surface = surface;
                Data.Surfaces.Add(s);
            }
            return s;
        }

        public static List<SurfaceRec> SurfacesFor(string toothId) { return Data.Surfaces.Where(s => s.ToothId == toothId).ToList(); }

        public static void SaveSurface(SurfaceRec s, string patientId, int fdi)
        {
            string detail = s.Caries ? " : carie (saisie praticien)" : (string.IsNullOrEmpty(s.Restauration) ? " : saine" : " : restauration " + s.Restauration);
            Audit("surface.update", "surface", s.Id, "Dent " + fdi + " face " + s.Surface + detail, patientId);
            Save();
        }

        // ---------------- actes ----------------

        public static List<Acte> ActesFor(string patientId) { return Data.Actes.Where(a => a.PatientId == patientId).OrderByDescending(a => a.Date).ToList(); }
        public static List<Acte> ActesForTooth(string patientId, int fdi) { return Data.Actes.Where(a => a.PatientId == patientId && a.ToothFdi == fdi).OrderByDescending(a => a.Date).ToList(); }

        public static Acte SaveActe(Acte a)
        {
            bool isNew = string.IsNullOrEmpty(a.Id);
            if (string.IsNullOrEmpty(a.Libelle)) throw new Exception("Le libelle de l'acte est obligatoire.");
            if (isNew) { a.Id = NewId(); a.CreatedAt = NowISO(); Data.Actes.Add(a); }
            a.Praticien = CurrentUser != null ? CurrentUser.DisplayName : "";
            Audit(isNew ? "acte.create" : "acte.update", "acte", a.Id, "Acte : " + a.Libelle + (a.ToothFdi > 0 ? " (dent " + a.ToothFdi + ")" : ""), a.PatientId);
            Save();
            return a;
        }

        public static void DeleteActe(Acte a)
        {
            Data.Actes.Remove(a);
            Audit("acte.delete", "acte", a.Id, "Suppression de l'acte : " + a.Libelle, a.PatientId);
            Save();
        }

        // ---------------- fichiers ----------------

        public static string FilePath(PFile f) { return Path.Combine(FilesDir, f.StorageKey); }

        public static PFile SaveFile(string patientId, string kind, string originalName, string sourcePath, byte[] bytes)
        {
            PFile f = new PFile();
            f.Id = NewId();
            f.PatientId = patientId;
            f.Kind = kind;
            f.OriginalName = originalName;
            f.SizeBytes = sourcePath != null ? new FileInfo(sourcePath).Length : (bytes != null ? bytes.Length : 0);
            f.StorageKey = f.Id + (Path.HasExtension(originalName) ? Path.GetExtension(originalName).ToLowerInvariant() : "");
            f.UploadedBy = CurrentUser != null ? CurrentUser.DisplayName : "";
            f.CreatedAt = NowISO();
            f.CapturedAt = Today();
            if (bytes == null) bytes = File.ReadAllBytes(sourcePath);
            File.WriteAllBytes(Path.Combine(FilesDir, f.StorageKey), bytes);
            Data.Files.Add(f);
            Audit("file.upload", "file", f.Id, "Import : " + f.OriginalName + " (" + kind + ")", patientId);
            Save();
            return f;
        }

        public static PFile GetFile(string id) { return Data.Files.FirstOrDefault(x => x.Id == id); }
        public static List<PFile> FilesFor(string patientId) { return Data.Files.Where(f => f.PatientId == patientId).OrderByDescending(f => f.CreatedAt).ToList(); }

        public static void UpdateFile(PFile f, string patientId)
        {
            Audit("file.update", "file", f.Id, "Mise a jour de " + f.OriginalName, patientId);
            Save();
        }

        public static void DeleteFile(PFile f)
        {
            try { string p = FilePath(f); if (File.Exists(p)) File.Delete(p); } catch { }
            Data.Files.Remove(f);
            Audit("file.delete", "file", f.Id, "Suppression du fichier " + f.OriginalName, f.PatientId);
            Save();
        }

        // ---------------- stock ----------------

        public static List<StockItem> StockList() { return Data.StockItems.Where(i => i.Actif).OrderBy(i => i.Nom).ToList(); }
        public static StockItem GetStockItem(string id) { return Data.StockItems.FirstOrDefault(i => i.Id == id); }

        public static int StockQuantity(string itemId)
        {
            return Data.StockLots.Where(l => l.ItemId == itemId).Sum(l => l.Quantite);
        }

        public static List<StockLot> LotsFor(string itemId) { return Data.StockLots.Where(l => l.ItemId == itemId).OrderBy(l => string.IsNullOrEmpty(l.ExpiresAt) ? "9999" : l.ExpiresAt).ToList(); }
        public static List<StockMovement> MovementsFor(string itemId) { return Data.StockMovements.Where(m => m.ItemId == itemId).OrderByDescending(m => m.CreatedAt).ToList(); }

        public static void AddMovement(StockItem item, StockLot lot, int delta, string reason, string note)
        {
            StockMovement m = new StockMovement();
            m.Id = NewId(); m.ItemId = item.Id; m.LotId = lot != null ? lot.Id : "";
            m.Delta = delta; m.Reason = reason;
            m.UserName = CurrentUser != null ? CurrentUser.DisplayName : "";
            m.Note = note ?? ""; m.CreatedAt = NowISO();
            Data.StockMovements.Add(m);
            if (lot != null) lot.Quantite = Math.Max(0, lot.Quantite + delta);
            Audit("stock.movement", "stock_movement", m.Id, item.Nom + " : " + (delta > 0 ? "+" : "") + delta + " (" + reason + ")");
            Save();
        }

        // ---------------- fournisseurs ----------------

        public static List<Supplier> Suppliers() { return Data.Suppliers.Where(s => s.Actif).OrderBy(s => s.Nom).ToList(); }

        // ---------------- devis ----------------

        public static List<Quote> Quotes() { return Data.Quotes.OrderByDescending(q => q.CreatedAt).ToList(); }
        public static List<Quote> QuotesForPatient(string patientId) { return Data.Quotes.Where(q => q.PatientId == patientId).OrderByDescending(q => q.CreatedAt).ToList(); }
        public static Quote GetQuote(string id) { return Data.Quotes.FirstOrDefault(q => q.Id == id); }
        public static List<QuoteLine> LinesFor(string quoteId) { return Data.QuoteLines.Where(l => l.QuoteId == quoteId).OrderBy(l => l.Position).ToList(); }

        public static string NextQuoteNumber()
        {
            int year = DateTime.Now.Year;
            int n;
            if (!Data.QuoteSeq.TryGetValue(year, out n)) n = 0;
            n++;
            Data.QuoteSeq[year] = n;
            return "DV-" + year + "-" + n.ToString("00000");
        }

        public static Quote SaveQuote(Quote q, List<QuoteLine> lines)
        {
            bool isNew = string.IsNullOrEmpty(q.Id);
            if (!isNew)
            {
                Quote existing = GetQuote(q.Id);
                if (existing == null) throw new Exception("Devis introuvable.");
                if (existing.Status == "accepte" || existing.Status == "refuse")
                    throw new Exception("Un devis accepte ou refuse n'est plus editable. Dupliquez-le pour creer un nouveau devis.");
            }
            bool withTva = Data.Settings.TvaMode == "tva";
            double tht, ttva, tttc;
            QuoteMath.Compute(lines, withTva, Data.Settings.TauxTva, out tht, out ttva, out tttc);
            q.TotalHt = tht; q.TotalTva = ttva; q.TotalTtc = tttc;
            if (isNew)
            {
                q.Id = NewId();
                q.Number = NextQuoteNumber();
                q.Status = "brouillon";
                q.CreatedAt = NowISO();
                q.CreatedBy = CurrentUser != null ? CurrentUser.DisplayName : "";
                Data.Quotes.Add(q);
            }
            q.UpdatedAt = NowISO();
            // remplace les lignes
            foreach (QuoteLine old in Data.QuoteLines.Where(l => l.QuoteId == q.Id).ToList()) Data.QuoteLines.Remove(old);
            int pos = 0;
            if (lines != null)
            {
                foreach (QuoteLine l in lines)
                {
                    QuoteLine copy = new QuoteLine();
                    copy.Id = NewId(); copy.QuoteId = q.Id; copy.Position = pos++;
                    copy.Libelle = l.Libelle; copy.ToothFdi = l.ToothFdi;
                    copy.Qte = l.Qte; copy.PrixUnitaireHt = l.PrixUnitaireHt;
                    copy.TvaTaux = l.TvaTaux; copy.TotalHt = l.TotalHt;
                    Data.QuoteLines.Add(copy);
                }
            }
            Audit(isNew ? "quote.create" : "quote.update", "quote", q.Id, "Devis " + q.Number + " (" + q.TotalTtc.ToString("0.00") + " EUR)", q.PatientId);
            Save();
            return q;
        }

        public static void SetQuoteStatus(Quote q, string status)
        {
            q.Status = status;
            if (status == "envoye" || status == "accepte") { if (string.IsNullOrEmpty(q.IssuedAt)) q.IssuedAt = NowISO(); }
            q.UpdatedAt = NowISO();
            Audit("quote.status", "quote", q.Id, "Devis " + q.Number + " passe en statut " + Labels.QuoteStatus(status), q.PatientId);
            Save();
        }

        public static Quote DuplicateQuote(Quote q)
        {
            Quote copy = new Quote();
            copy.PatientId = q.PatientId;
            copy.Objet = q.Objet;
            copy.NotesPraticien = q.NotesPraticien;
            copy.NotesPatient = q.NotesPatient;
            copy.ValidUntil = q.ValidUntil;
            List<QuoteLine> lines = LinesFor(q.Id).Select(l =>
            {
                QuoteLine nl = new QuoteLine();
                nl.Libelle = l.Libelle; nl.ToothFdi = l.ToothFdi; nl.Qte = l.Qte;
                nl.PrixUnitaireHt = l.PrixUnitaireHt; nl.TvaTaux = l.TvaTaux;
                return nl;
            }).ToList();
            return SaveQuote(copy, lines);
        }

        // ---------------- export dossier ----------------

        public static string ExportPatient(Patient p, string targetDir)
        {
            string safe = (p.Nom + "_" + p.Prenom + "_" + p.NumeroDossier).Replace(" ", "_");
            foreach (char c in Path.GetInvalidFileNameChars()) safe = safe.Replace(c, '-');
            string folder = Path.Combine(targetDir, "ToothVibe_" + safe);
            Directory.CreateDirectory(folder);
            string filesFolder = Path.Combine(folder, "fichiers");
            Directory.CreateDirectory(filesFolder);

            Dictionary<string, object> bundle = new Dictionary<string, object>();
            bundle["format"] = "toothvibe.export";
            bundle["version"] = 1;
            bundle["exported_at"] = NowISO();
            bundle["patient"] = p;
            bundle["consents"] = Data.Consents.Where(c => c.PatientId == p.Id).ToList();
            bundle["teeth"] = Data.Teeth.Where(t => t.PatientId == p.Id).ToList();
            bundle["surfaces"] = Data.Surfaces.Where(s => Data.Teeth.Any(t => t.Id == s.ToothId && t.PatientId == p.Id)).ToList();
            bundle["actes"] = Data.Actes.Where(a => a.PatientId == p.Id).ToList();
            bundle["quotes"] = Data.Quotes.Where(q => q.PatientId == p.Id).ToList();
            bundle["quote_lines"] = Data.QuoteLines.Where(l => Data.Quotes.Any(q => q.Id == l.QuoteId && q.PatientId == p.Id)).ToList();
            List<Dictionary<string, object>> files = new List<Dictionary<string, object>>();
            foreach (PFile f in FilesFor(p.Id))
            {
                string dest = Path.Combine(filesFolder, f.StorageKey);
                if (File.Exists(FilePath(f))) File.Copy(FilePath(f), dest, true);
                Dictionary<string, object> fm = new Dictionary<string, object>();
                fm["meta"] = f;
                files.Add(fm);
            }
            bundle["files"] = files;
            string json = _json.Serialize(bundle);
            File.WriteAllText(Path.Combine(folder, "dossier.json"), json, Encoding.UTF8);
            Audit("patient.export", "patient", p.Id, "Export du dossier " + p.NumeroDossier, p.Id);
            Save();
            return folder;
        }
    }
}
