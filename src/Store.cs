// Persistance chiffrée : conteneur AES-256 (data.tvdb), coffre de cle,
// fichiers chiffres (files/), audit chainé par empreinte, RBAC au niveau
// données, verrou mono-poste pour dossier réseau (NAS).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace ToothVibe
{
    // Racine des données persistees (serialisees en JSON puis chiffrées).
    // Version du conteneur : 3 depuis la v1.1.2 (garde-fou de versions
    // melangees sur un NAS : un conteneur plus recent que le logiciel
    // interdit toute ecriture).
    public class AppData
    {
        public int Version = Store.ContainerVersion;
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
        public Dictionary<string, int> QuoteSeq = new Dictionary<string, int>();
        // --- agenda (v1.1.0) : absents d'un conteneur v1.0.x => initialises ---
        public List<Room> Rooms;
        public List<ApptType> ApptTypes;
        public List<WorkHours> WorkHours;
        public List<Closure> Closures;
        public List<Appointment> Appointments;
        public List<ApptChange> ApptChanges;
        public List<WaitingEntry> WaitingList;
        public List<CallNote> CallNotes;
        public List<Task> Tasks;
        // --- facturation (v1.1.0) : absents d'un conteneur v1.0.x => initialises ---
        public List<CatalogActe> Catalog;
        public List<Payment> Payments;
        public List<Invoice> Invoices;
        public List<InvoiceLine> InvoiceLines;
        public List<CreditNote> CreditNotes;
        public List<PayPlanEntry> PayPlan;
        public List<ReminderLetter> Reminders;
        public List<BankDeposit> Deposits;
        public List<LedgerEntry> Ledger;
        public Dictionary<string, int> Seq;         // numeros FA/AV/RB/LB sequentiels
        public List<string> ClosedMonths;           // periodes comptables cloturees
        // --- modules cliniques (v1.1.0) : absents d'un conteneur 1.0 => initialises ---
        public List<Letter> Letters;
        public List<Prescription> Prescriptions;
        public List<LabOrder> LabOrders;
    }

    // Configuration de démarrage (non sensible, non chiffrée) : emplacement
    // du dossier de données (local ou NAS \\NAS\ToothVibe).
    public static class Boot
    {
        public static string RootDir;      // %APPDATA%\ToothVibe
        public static string DataFolder;   // dossier reel des données chiffrées

        public static string CfgPath { get { return Path.Combine(RootDir, "boot.cfg"); } }

        public static void Load()
        {
            RootDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ToothVibe");
            try { Directory.CreateDirectory(RootDir); } catch { }
            DataFolder = RootDir;
            if (!File.Exists(CfgPath)) { Save(); return; }
            try
            {
                foreach (string line in File.ReadAllLines(CfgPath))
                {
                    string l = line.Trim();
                    if (l.Length == 0 || l.StartsWith("#") || l.StartsWith("'")) continue;
                    int eq = l.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = l.Substring(0, eq).Trim().ToLowerInvariant();
                    string val = l.Substring(eq + 1).Trim();
                    if (key == "datafolder") DataFolder = val;
                }
            }
            catch { }
        }

        public static void Save()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# ToothVibe - configuration de démarrage (emplacement des données chiffrées).");
            sb.AppendLine("# Ce fichier ne contient aucune donnee patient.");
            sb.AppendLine("datafolder=" + DataFolder);
            string tmp = CfgPath + ".tmp";
            File.WriteAllText(tmp, sb.ToString(), Encoding.UTF8);
            File.Delete(CfgPath);
            try { File.Move(tmp, CfgPath); }
            catch { try { File.Copy(tmp, CfgPath, true); File.Delete(tmp); } catch { } }
        }
    }

    // Le Store est 'partial' : chaque grand module (agenda, facturation,
    // clinique) ajoute ses methodes dans son propre fichier, tout en
    // restant une seule classe verifiee par les tests.
    public static partial class Store
    {
        // Version du format du conteneur chiffre. Un conteneur plus recent
        // que le logiciel = lecture seule stricte (NAS, versions melangees).
        public const int ContainerVersion = 3;

        public static AppData Data;
        public static User CurrentUser;
        public static string DataDir;

        // Strictement positif apres ouverture d'un conteneur plus ancien
        // (valeur = version rencontree) : l'interface peut prevenir
        // l'utilisateur (ex. verifier le regime TVA apres mise a jour).
        public static int UpgradedFromOlder = 0;

        // Vrai lorsque data.tvdb ET data.tvdb.bak sont illisibles alors que
        // des archives de sauvegarde existent : l'application ne doit PAS
        // demarrer sur une base vide (l'assistant creerait un admin factice) ;
        // l'écran de recuperation propose restauration ou changement de dossier.
        public static bool UnreadableContainer;

        // Verrou mono-ecrivain (dossier réseau) : si un autre poste ecrit,
        // cette instance passe en lecture seule, jamais de perte de données.
        public static bool WritesBlocked;
        public static string WritesBlockedReason = "";
        public static bool ReadOnlyMode { get { return WritesBlocked || LicenseState.ReadOnly; } }

        private static JavaScriptSerializer _json;
        private static List<string> _tempFiles = new List<string>();
        private static bool _warnedBlocked;

        public const string ContainerName = "data.tvdb";
        public const string LegacyName = "data.json";

        static Store()
        {
            _json = new JavaScriptSerializer();
            _json.MaxJsonLength = int.MaxValue;
            Data = new AppData();
        }

        public static string ContainerPath { get { return Path.Combine(DataDir, ContainerName); } }
        public static string FilesDir { get { return Path.Combine(DataDir, "files"); } }
        public static string BackupDir { get { return Path.Combine(DataDir, "backups"); } }

        public static string NewId() { return Guid.NewGuid().ToString("D"); }
        public static string NowISO() { return DateTime.UtcNow.ToString("o"); }
        public static string Today() { return DateTime.Now.ToString("yyyy-MM-dd"); }

        // ---------------- RBAC : enforcement au niveau données ----------------

        // Matrice des habilitations par role.
        public static bool RoleCan(string role, string perm)
        {
            switch (perm)
            {
                case "patient.write":
                case "file.write":
                case "acte.write":
                case "stock.write":
                case "supplier.write":
                case "quote.write":
                case "consent.write":
                case "export":
                case "agenda.read":
                case "agenda.write":
                case "reminder.send":
                case "task.write":
                case "pay.write":
                case "invoice.issue":
                case "letter.write":
                case "lab.write":
                case "correspondant.write":
                case "steril.write":
                    return role == "admin" || role == "praticien" || role == "assistante";
                case "patient.erase":
                case "file.delete":
                case "acte.delete":
                case "data.wipe":
                case "agenda.override":
                case "agenda.config":
                case "pay.void":
                case "invoice.credit":
                case "catalog.write":
                case "rx.write":
                case "compta.write":
                case "stats.read":
                case "forms.write":
                    return role == "admin" || role == "praticien";
                case "user.manage":
                case "settings.write":
                case "reminder.config":
                case "import.run":
                    return role == "admin";
                default:
                    return false;
            }
        }

        public static bool Can(string perm)
        {
            if (CurrentUser == null) return false;
            return RoleCan(CurrentUser.Role, perm);
        }

        public static void EnsureCan(string perm)
        {
            if (CurrentUser == null) throw new Exception("Aucune session ouverte.");
            if (!RoleCan(CurrentUser.Role, perm))
                throw new Exception("Votre role (" + RoleLabel(CurrentUser.Role) + ") ne permet pas cette action (" + perm + ").");
            EnsureWritable(perm);
        }

        public static string RoleLabel(string role)
        {
            if (role == "admin") return "administrateur";
            if (role == "praticien") return "praticien";
            if (role == "assistante") return "assistante";
            return role;
        }

        public static void EnsureWritable(string action)
        {
            if (LicenseState.ReadOnly)
                throw new Exception("Licence expiree : ToothVibe est en mode lecture seule. " +
                    "Vos données restent accessibles et exportables ; renouvelez votre licence pour ecrire " +
                    "(Paramètres > Licence).");
            if (WritesBlocked)
                throw new Exception("Dossier de données verrouille par un autre poste (" + WritesBlockedReason + "). " +
                    "ToothVibe est en lecture seule sur ce poste. Reprenez la main quand l'autre poste ferme ToothVibe.");
        }

        // ---------------- chargement / sauvegarde chiffres ----------------

        // Prepare les dossiers + charge le conteneur. Appelle avant : Vault deverrouille.
        public static void Load()
        {
            if (!Vault.Unlocked) throw new InvalidOperationException("Le coffre de cle n'est pas ouvert.");
            UnreadableContainer = false;
            Directory.CreateDirectory(DataDir);
            Directory.CreateDirectory(FilesDir);

            if (File.Exists(ContainerPath))
            {
                if (LoadContainer(ContainerPath)) { EnsureAgendaDefaults(); return; }
                if (File.Exists(ContainerPath + ".bak"))
                {
                    if (LoadContainer(ContainerPath + ".bak"))
                    {
                        Audit("data.recovered", "cabinet", "", "Fichier de données endommage : dernière sauvegarde saine restauree automatiquement.");
                        Save();
                        EnsureAgendaDefaults();
                        return;
                    }
                }
                // aucun conteneur lisible : on preserve tout (copie .corrupt)
                string broken = ContainerPath + ".corrupt-" + DateTime.Now.ToString("yyyyMMddHHmmss");
                try { File.Copy(ContainerPath, broken, true); } catch { }
                // des archives de sauvegarde existent : ne pas ecraser, ne pas
                // demarrer sur une base vide -- écran de recuperation obligatoire
                // (l'assistant ne doit jamais créer un admin sur un dossier abime).
                List<BackupInfo> archives = null;
                try { archives = BackupEngine.ListBackups(BackupDir); } catch { }
                if (archives != null && archives.Count > 0)
                {
                    UnreadableContainer = true;
                    Alert("Le fichier de données chiffre n'a pas pu etre lu (fichier endommage ou cle invalide).\n" +
                        "Une copie de secours a ete conservée :\n" + broken +
                        "\n\nDes archives de sauvegarde chiffrées existent : ToothVibe va vous proposer de restaurer la dernière sauvegarde.\n" +
                        "Aucune donnee existante n'a ete ecrasee.");
                    Data = new AppData();
                    return;
                }
                Alert("Le fichier de données chiffre n'a pas pu etre lu (fichier endommage ou cle invalide).\n" +
                    "Une copie de secours a ete conservée :\n" + broken +
                    "\n\nL'application démarre avec un dossier vide. Utilisez Paramètres > Sauvegardes pour restaurer la dernière sauvegarde.");
                Data = new AppData();
                return;
            }

            // migration depuis l'ancien format clair (v1)
            string legacy = Path.Combine(DataDir, LegacyName);
            if (File.Exists(legacy))
            {
                MigrateFromPlaintext(legacy);
                return;
            }

            Data = new AppData();
            Save();
            EnsureAgendaDefaults();
        }

        // Bases sauvegardees pendant la fenetre v1.1.0 (champ « Téléphone »
        // accentue) : la cle est renommee a la volee vers « Telephone »,
        // le nom utilise depuis la v1.0. Aucun numero n'est perdu.
        private static string FixLegacyJson(string json)
        {
            if (json == null) return json;
            if (json.IndexOf("\"Téléphone\":", StringComparison.Ordinal) >= 0)
                json = json.Replace("\"Téléphone\":", "\"Telephone\":");
            return json;
        }

        private static bool LoadContainer(string path)
        {
            try
            {
                byte[] boxed = File.ReadAllBytes(path);
                byte[] plain;
                if (!AesBox.TryDecrypt(Vault.MasterKey, boxed, out plain)) return false;
                AppData loaded = _json.Deserialize<AppData>(FixLegacyJson(Encoding.UTF8.GetString(plain)));
                if (loaded == null) return false;
                Data = loaded;
                if (Data.Version > ContainerVersion)
                {
                    WritesBlocked = true;
                    WritesBlockedReason = "conteneur écrit par une version plus récente de ToothVibe";
                    Alert("Ces données ont été écrites par une version plus récente de ToothVibe.\n\n" +
                        "Ce poste passe en LECTURE SEULE : mettez à jour l'application sur ce poste\n" +
                        "avant toute modification, puis fermez et rouvrez ToothVibe.");
                    return true;
                }
                if (Data.Version < ContainerVersion)
                {
                    UpgradedFromOlder = Data.Version < 1 ? 1 : Data.Version;
                    Data.Version = ContainerVersion;
                }
                return true;
            }
            catch { return false; }
        }

        // Migration v1 -> v2 : sauvegarde, vérification, puis effacement
        // sécurisé de la copie claire (ecrasement a zero + suppression).
        public static void MigrateFromPlaintext(string legacyPath)
        {
            try
            {
                string text = File.ReadAllText(legacyPath, Encoding.UTF8);
                AppData loaded = _json.Deserialize<AppData>(FixLegacyJson(text));
                if (loaded == null) throw new Exception("JSON illisible.");
                Data = loaded;
                Data.Version = ContainerVersion;
                UpgradedFromOlder = 2;   // data.json v1 : l'utilisateur est venu d'une 1.0.x
                ChainAudit(null);   // habilite la chaine sur l'historique existant
                EncryptLegacyFiles();
                EnsureAgendaDefaults();   // un dossier v1.0.x obtient les listes agenda
                Save();

                // vérification : relire le conteneur depuis le disque
                if (!LoadContainer(ContainerPath))
                    throw new Exception("La vérification après migration a échoué.");

                // effacement sécurisé du JSON clair
                SecureDelete(legacyPath);
                Audit("data.migrated", "cabinet", "",
                    "Migration des données vers le stockage chiffre (AES-256) terminée et vérifiée. L'ancien fichier en clair a ete ecrase.");
                Save();
            }
            catch (Exception ex)
            {
                Alert("La migration des données existantes a échoué :\n" + ex.Message +
                    "\n\nL'ancien fichier n'a pas ete touche. Contactez le support avant de reessayer.");
                Data = new AppData();
            }
        }

        // Ecrase un fichier avec des zeros puis le supprimé (effacement sécurisé best-effort).
        public static void SecureDelete(string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                long len = new FileInfo(path).Length;
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None))
                {
                    byte[] zeros = new byte[4096];
                    long written = 0;
                    while (written < len)
                    {
                        int n = (int)Math.Min(zeros.Length, len - written);
                        fs.Write(zeros, 0, n);
                        written += n;
                    }
                    fs.Flush(true);
                }
            }
            catch { }
            finally
            {
                try { File.Delete(path); } catch { }
            }
        }

        // Chiffre en place les fichiers restes en clair (migration v1).
        private static void EncryptLegacyFiles()
        {
            if (!Directory.Exists(FilesDir)) return;
            foreach (string path in Directory.GetFiles(FilesDir))
            {
                try
                {
                    byte[] head = new byte[3];
                    using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read))
                    {
                        if (fs.Read(head, 0, 3) == 3 && head[0] == 'T' && head[1] == 'V' && head[2] == '1') continue; // déjà chiffre
                    }
                    byte[] plain = File.ReadAllBytes(path);
                    byte[] boxed = AesBox.Encrypt(Vault.MasterKey, plain);
                    string tmp = path + ".tmp";
                    File.WriteAllBytes(tmp, boxed);
                    SecureDelete(path);
                    File.Move(tmp, path);
                }
                catch { }
            }
        }

        public static void Save()
        {
            // conteneur illisible avec archives disponibles : rien ne doit
            // pouvoir ecraser le dossier abime avant la restauration.
            if (UnreadableContainer) return;
            if (WritesBlocked)
            {
                if (!_warnedBlocked)
                {
                    _warnedBlocked = true;
                    Alert("Le dossier de données est verrouille par un autre poste.\n" +
                        "Vos dernieres modifications restent en memoire mais ne seront pas enregistrees.\n" +
                        "Ce message ne s'affichera qu'une fois par session.");
                }
                return;
            }
            // Verrou NAS : un poste sorti de veille dont le verrou a ete repris
            // ne doit jamais ecraser le travail de l'autre poste.
            if (!NasLock.EnsureStillWriter())
            {
                if (!_warnedBlocked)
                {
                    _warnedBlocked = true;
                    Alert("Ce poste a perdu le verrou d'écriture (mise en veille pendant qu'un autre\n" +
                        "poste travaillait). ToothVibe passe en LECTURE SEULE : vos dernières\n" +
                        "modifications restent en mémoire mais ne peuvent pas être enregistrées.\n" +
                        "Fermez puis rouvrez l'application pour reprendre la main.");
                }
                return;
            }
            if (LicenseState.ReadOnly) return;
            if (!Vault.Unlocked) return;
            // Garde-fou versions melangees : jamais d'ecriture sur un
            // conteneur plus recent que ce logiciel.
            if (Data != null && Data.Version > ContainerVersion) return;
            // FastJsonWriter (accesseurs compiles) : JavaScriptSerializer demande
            // ~2 s sur un cabinet charge (40 000 rendez-vous) pour le meme JSON.
            string json = FastJsonWriter.Serialize(Data);
            byte[] boxed = AesBox.Encrypt(Vault.MasterKey, Encoding.UTF8.GetBytes(json));
            try
            {
                AtomicWrite(ContainerPath, boxed);
            }
            catch (System.IO.IOException ex) { OnWriteFailure(ex); }
            catch (UnauthorizedAccessException ex) { OnWriteFailure(ex); }
        }

        // Le dossier de données (local ou NAS) n'est plus accessible en
        // ecriture en cours de session : bascule en lecture seule, comme
        // au démarrage, avec un message clair. Jamais de perte silencieuse.
        private static void OnWriteFailure(Exception ex)
        {
            if (!WritesBlocked)
            {
                WritesBlocked = true;
                WritesBlockedReason = "ecriture impossible sur le dossier de données";
                Alert("Le dossier de données n'est plus accessible en ecriture (disque ou NAS debranche ?).\n\n" +
                      "ToothVibe passe en LECTURE SEULE pour le reste de la session : vos dernieres\n" +
                      "modifications restent en memoire mais ne peuvent pas etre enregistrees.\n" +
                      "Rebranchez le support puis utilisez Paramètres > Données pour reprendre la main.\n" +
                      "(" + ex.Message + ")");
            }
        }

        // Ecriture atomique : temporaire, vidage sur disque, remplacement
        // en conservant l'ancienne version comme dernier instantane sain.
        public static void AtomicWrite(string path, byte[] bytes)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            using (FileStream fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 65536, FileOptions.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);   // vidage physique sur disque avant remplacement
            }
            if (File.Exists(path))
            {
                try
                {
                    string bak = path + ".bak";
                    if (File.Exists(bak)) File.Delete(bak);
                    File.Replace(tmp, path, bak);
                }
                catch (IOException)
                {
                    File.Copy(tmp, path, true);
                    try { File.Delete(tmp); } catch { }
                }
            }
            else
            {
                File.Move(tmp, path);
            }
        }

        public static void AtomicWriteText(string path, string text)
        {
            AtomicWrite(path, Encoding.UTF8.GetBytes(text));
        }

        // Deplacement du dossier de données (disque local ou NAS \\NAS\ToothVibe).
        // Copie le coffre, le conteneur, les fichiers chiffres et la licence,
        // puis reecrit boot.cfg. L'application doit etre relancee ensuite.
        public static void MoveDataFolder(string newFolder)
        {
            EnsureCan("settings.write");
            if (string.IsNullOrEmpty(newFolder)) throw new Exception("Dossier cible invalide.");
            if (!newFolder.StartsWith("\\\\") && !Path.IsPathRooted(newFolder))
                throw new Exception("Indiquez un chemin complet (ex : C:\\ToothVibe ou \\\\NAS\\ToothVibe).");
            Directory.CreateDirectory(newFolder);
            string targetFiles = Path.Combine(newFolder, "files");
            Directory.CreateDirectory(targetFiles);

            // copie du coffre et du conteneur
            foreach (string name in new string[] { Vault.KeyFileName, ContainerName, ContainerName + ".bak", LicenseState.LicenseFileName })
            {
                string src = Path.Combine(DataDir, name);
                if (File.Exists(src)) File.Copy(src, Path.Combine(newFolder, name), true);
            }
            if (Directory.Exists(FilesDir))
            {
                foreach (string f in Directory.GetFiles(FilesDir))
                    File.Copy(f, Path.Combine(targetFiles, Path.GetFileName(f)), true);
            }
            // vérification : le conteneur copie doit s'ouvrir
            byte[] boxed = File.ReadAllBytes(Path.Combine(newFolder, ContainerName));
            byte[] plain;
            if (!AesBox.TryDecrypt(Vault.MasterKey, boxed, out plain))
                throw new Exception("La vérification de la copie a échoué : le dossier cible est-il fiable ?");
            Boot.DataFolder = newFolder;
            Boot.Save();
        }

        // Cle API du conseiller IA : chiffrée avec la cle maitresse dans le
        // conteneur. Les anciennes valeurs en clair sont migrees a la volee.
        public static string GetAiKey()
        {
            string k = Data.Settings.AiKey;
            if (string.IsNullOrEmpty(k)) return "";
            string plain = Vault.DecryptString(k);
            if (string.IsNullOrEmpty(plain)) return k;   // legacy : ancien format clair
            return plain;
        }

        public static void SetAiKey(string key)
        {
            EnsureCan("settings.write");
            Data.Settings.AiKey = string.IsNullOrEmpty(key) ? "" : Vault.EncryptString(key);
        }

        // Toute sauvegarde de paramètres passe par ici : role admin requis,
        // vérifié au niveau des données (pas seulement dans l'interface).
        public static void SaveSettings()
        {
            EnsureCan("settings.write");
            Save();
        }

        // Reinitialisation du mot de passe d'un compte (admin uniquement).
        public static void SaveUserPassword(User u, string password)
        {
            EnsureCan("user.manage");
            if (u == null) throw new Exception("Aucun utilisateur sélectionné.");
            string issue = PasswordIssue(password);
            if (issue != null) throw new Exception("Mot de passe trop faible : " + issue);
            u.PasswordHash = HashPassword(password);
            Audit("user.password", "user", u.Id, "Mot de passe reinitialise pour " + u.DisplayName);
            Save();
        }

        // Désactivation d'un compte (admin uniquement).
        public static void DeactivateUser(User u)
        {
            EnsureCan("user.manage");
            if (u == null) throw new Exception("Aucun utilisateur sélectionné.");
            if (u.Id == CurrentUser.Id) throw new Exception("Impossible de désactiver votre propre compte.");
            u.Active = false;
            Audit("user.deactivate", "user", u.Id, "Compte désactivé : " + u.DisplayName);
            Save();
        }

        // Remise a zero integrale (admin, double confirmation dans l'UI) :
        // supprimé physiquement fichiers et conteneur puis repart a vide.
        public static void WipeAllData()
        {
            EnsureCan("data.wipe");
            foreach (PFile f in Data.Files.ToList())
            {
                string p = FilePath(f);
                if (File.Exists(p)) SecureDelete(p);
            }
            Data = new AppData();
            CurrentUser = null;   // remise a zero : reconfiguration au prochain démarrage
            Save();
        }

        // ---------------- fichiers chiffres (files/) ----------------

        public static string FilePath(PFile f) { return Path.Combine(FilesDir, f.StorageKey); }

        // Contenu dechiffre en memoire.
        public static byte[] ReadFileBytes(PFile f)
        {
            string path = FilePath(f);
            if (!File.Exists(path)) return null;
            byte[] boxed = File.ReadAllBytes(path);
            if (boxed.Length > 3 && boxed[0] == 'T' && boxed[1] == 'V' && boxed[2] == '1')
            {
                return AesBox.Decrypt(Vault.MasterKey, boxed);
            }
            return boxed; // fichier clair isole (converti au prochain accès en ecriture)
        }

        // Image dechiffree pour affichage (l'appelant dispose l'Image).
        public static Image LoadImage(PFile f)
        {
            try
            {
                byte[] bytes = ReadFileBytes(f);
                if (bytes == null || bytes.Length == 0) return null;
                using (MemoryStream ms = new MemoryStream(bytes))
                {
                    return Image.FromStream(ms);
                }
            }
            catch { return null; }
        }

        // Copie dechiffree temporaire (visionneuse externe, parseurs).
        // Les fichiers temporaires sont supprimes a la fermeture de l'application.
        // Repertoire prive de decompression temporaire (jamais le dossier
        // temporaire partage du systeme).
        public static string TempDir
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ToothVibe", "tmp");
            }
        }

        public static string MaterializeFile(PFile f)
        {
            byte[] bytes = ReadFileBytes(f);
            if (bytes == null) return null;
            string ext = Path.HasExtension(f.StorageKey) ? Path.GetExtension(f.StorageKey) : "";
            Directory.CreateDirectory(TempDir);
            string tmp = Path.Combine(TempDir, "tv_" + f.Id + ext);
            File.WriteAllBytes(tmp, bytes);
            _tempFiles.Add(tmp);
            return tmp;
        }

        public static void CleanupTempFiles()
        {
            foreach (string t in _tempFiles)
            {
                try { if (File.Exists(t)) SecureDelete(t); } catch { }
            }
            _tempFiles.Clear();
        }

        // Efface TOUT le contenu du repertoire temporaire prive : appele au
        // démarrage (restes d'un plantage précédent) et lors d'un crash.
        public static void SweepTempDir()
        {
            try
            {
                if (!Directory.Exists(TempDir)) return;
                foreach (string p in Directory.GetFiles(TempDir))
                {
                    try { SecureDelete(p); } catch { }
                }
            }
            catch { }
        }

        // Message utilisateur : boite de dialogue en application, liste
        // silencieuse en mode test (UiAlerts != null).
        public static List<string> UiAlerts;

        public static void Alert(string message)
        {
            if (UiAlerts != null) { UiAlerts.Add(message); return; }
            System.Windows.Forms.MessageBox.Show(message, "ToothVibe - données",
                System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Warning);
        }

        // ---------------- mots de passe ----------------

        public static string HashPassword(string password)
        {
            return Pbkdf2.HashPassword(password);
        }

        public static bool CheckPassword(string password, string stored)
        {
            string upgraded;
            return Pbkdf2.CheckPassword(password, stored, out upgraded);
        }

        // Vérifié et, si le format est ancien, retourne le hash mis a jour.
        public static bool CheckPasswordUpgrade(string password, string stored, out string upgraded)
        {
            return Pbkdf2.CheckPassword(password, stored, out upgraded);
        }

        public static string PasswordIssue(string pw)
        {
            if (string.IsNullOrEmpty(pw) || pw.Length < 10) return "10 caractères minimum.";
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

        public static User CreateUser(string email, string displayName, string role, string password, string rpps)
        {
            EnsureCan("user.manage");
            if (FindUser(email) != null) throw new Exception("Cet e-mail est déjà utilise.");
            User u = new User();
            u.Id = NewId();
            u.Email = (email ?? "").Trim().ToLowerInvariant();
            u.DisplayName = (displayName ?? "").Trim();
            u.Role = role;
            u.PasswordHash = HashPassword(password);
            u.Rpps = (rpps ?? "").Trim();
            u.Active = true;
            Data.Users.Add(u);
            Save();
            Audit("user.create", "user", u.Id, "Création du compte " + u.DisplayName + " (" + u.Role + ")");
            return u;
        }

        // RPPS du praticien : imprime sur les ordonnances, modifiable par
        // l'administrateur uniquement.
        public static void SaveUserRpps(User u, string rpps)
        {
            EnsureCan("user.manage");
            if (u == null) throw new Exception("Aucun utilisateur sélectionné.");
            u.Rpps = (rpps ?? "").Trim();
            Audit("user.rpps", "user", u.Id, "Numéro RPPS de " + u.DisplayName + " renseigné/modifié");
            Save();
        }

        public static bool IsAdmin() { return CurrentUser != null && CurrentUser.Role == "admin"; }
        public static bool CanErase() { return Can("patient.erase"); }

        // Création du PREMIER compte administrateur, uniquement pendant la
        // première installation : refuse des qu'un utilisateur existe
        // (actif ou non). Ouvre la session et journalise l'evenement.
        // Partout ailleurs, CreateUser exige le role administrateur.
        public static User CreateInitialAdmin(string email, string displayName, string password)
        {
            if (Data.Users == null) Data.Users = new List<User>();
            if (Data.Users.Count > 0)
                throw new Exception("La création du premier administrateur n'est possible que si aucun compte n'existe.");
            string issue = PasswordIssue(password);
            if (issue != null) throw new Exception("Mot de passe trop faible : " + issue);
            if (string.IsNullOrEmpty((displayName ?? "").Trim())) throw new Exception("Le nom affiche est obligatoire.");
            if (string.IsNullOrEmpty((email ?? "").Trim())) throw new Exception("L'e-mail est obligatoire.");
            User u = new User();
            u.Id = NewId();
            u.Email = (email ?? "").Trim().ToLowerInvariant();
            u.DisplayName = (displayName ?? "").Trim();
            u.Role = "admin";
            u.PasswordHash = HashPassword(password);
            u.Active = true;
            Data.Users.Add(u);
            Save();
            CurrentUser = u;   // ouvre la session
            Audit("user.create", "user", u.Id,
                "Création du compte administrateur initial " + u.DisplayName + " (première installation)");
            Save();
            return u;
        }

        // ---------------- audit (chaine de empreintes) ----------------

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
            AppendChained(e);
        }

        public static void Audit(string action, string entityType, string entityId, string summary)
        {
            Audit(action, entityType, entityId, summary, "");
        }

        private static void AppendChained(AuditEntry e)
        {
            AuditEntry last = Data.Audit.Count > 0 ? Data.Audit[Data.Audit.Count - 1] : null;
            e.Seq = (last != null ? last.Seq : 0) + 1;
            e.PrevHash = last != null ? last.Hash : "";
            e.Hash = AuditHash(e);
            Data.Audit.Add(e);
        }

        public static string AuditHash(AuditEntry e)
        {
            string canonical = e.Seq + "|" + e.PrevHash + "|" + e.Id + "|" + e.UserId + "|" +
                e.Action + "|" + e.EntityType + "|" + e.EntityId + "|" + e.Summary + "|" +
                e.PatientId + "|" + e.CreatedAt;
            using (SHA256 sha = SHA256.Create())
            {
                return Pbkdf2.Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(canonical)));
            }
        }

        // Empreinte d'une signature simple sur ecran (A6) : lie le numero,
        // le signataire, la date et le total. Aucune valeur legale
        // particuliere n'est revendiquee (traconabilite interne seulement).
        public static string SignatureHash(string number, string signatory, string date, double total)
        {
            string canonical = (number ?? "") + "|" + (signatory ?? "") + "|" + (date ?? "") + "|" +
                total.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            using (SHA256 sha = SHA256.Create())
            {
                return Pbkdf2.Hex(sha.ComputeHash(Encoding.UTF8.GetBytes(canonical)));
            }
        }

        // A6 : statut d'une ligne d'un devis accepte (propose -> accepte ->
        // planifie -> realise). Seule la progression en avant est permise.
        public static void SetQuoteLineStatut(QuoteLine l, string statut)
        {
            EnsureCan("quote.write");
            List<string> order = new List<string> { "propose", "accepte", "planifie", "realise" };
            int cur = order.IndexOf(l.Statut);
            int next = order.IndexOf(statut);
            if (next < 0) throw new Exception("Statut de ligne inconnu : " + statut);
            if (next < cur) throw new Exception("Une ligne déjà « " + l.Statut + " » ne peut pas revenir en arrière.");
            l.Statut = statut;
            Audit("quote.line.status", "quoteline", l.Id,
                "Ligne de devis « " + l.Libelle + " » : " + l.Statut, "");
            Save();
        }

        // Habilite la chaine sur un historique importe sans empreintes.
        public static void ChainAudit(List<AuditEntry> entries)
        {
            List<AuditEntry> list = entries != null ? entries : Data.Audit;
            string prev = "";
            int seq = 0;
            foreach (AuditEntry e in list)
            {
                seq++;
                e.Seq = seq;
                e.PrevHash = prev;
                e.Hash = AuditHash(e);
                prev = e.Hash;
            }
        }

        // Vérifié l'integralite de la chaine d'audit. Renvoie true si intacte.
        public static bool VerifyAuditChain(out int brokenAt)
        {
            brokenAt = -1;
            string prev = "";
            foreach (AuditEntry e in Data.Audit)
            {
                if (!string.IsNullOrEmpty(e.Hash))
                {
                    if (e.PrevHash != prev) { brokenAt = e.Seq; return false; }
                    if (AuditHash(e) != e.Hash) { brokenAt = e.Seq; return false; }
                    prev = e.Hash;
                }
            }
            return true;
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
            EnsureCan("patient.write");
            bool isNew = string.IsNullOrEmpty(p.Id);
            if (isNew)
            {
                p.Id = NewId();
                p.CreatedAt = NowISO();
                p.CreatedBy = CurrentUser != null ? CurrentUser.DisplayName : "";
                if (string.IsNullOrEmpty(p.NumeroDossier)) p.NumeroDossier = NextPatientNumber();
                Data.Patients.Add(p);
                Audit("patient.create", "patient", p.Id, "Création du dossier " + p.NumeroDossier, p.Id);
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

        // Effacement RGPD intégral : identites, odontogramme, actes, devis,
        // fichiers (physiquement, sécurisé), historique IA. L'historique
        // d'audit du dossier est anonymise (action/date/auteur conserves,
        // resumes nominatifs supprimes), la chaine est reconstruite, et le
        // dernier instantane sain (.bak) est regenere sans le dossier :
        // plus aucune trace du patient dans les données vivantes.
        public static int ErasePatient(Patient p)
        {
            EnsureCan("patient.erase");
            string patientId = p.Id;
            string nomOriginal = p.Nom;
            string numeroOriginal = p.NumeroDossier;
            string secuOriginal = p.NumeroSecu;
            int filesDeleted = 0;

            // fichiers physiques + metadonnees
            foreach (PFile f in Data.Files.Where(f => f.PatientId == patientId).ToList())
            {
                string path = FilePath(f);
                if (File.Exists(path)) { SecureDelete(path); filesDeleted++; }
                Data.Files.Remove(f);
            }

            // entities liees
            List<string> toothIds = Data.Teeth.Where(t => t.PatientId == patientId).Select(t => t.Id).ToList();
            foreach (ToothRec t in Data.Teeth.Where(t => t.PatientId == patientId).ToList()) Data.Teeth.Remove(t);
            foreach (SurfaceRec s in Data.Surfaces.Where(s => toothIds.Contains(s.ToothId)).ToList()) Data.Surfaces.Remove(s);
            foreach (Acte a in Data.Actes.Where(a => a.PatientId == patientId).ToList()) Data.Actes.Remove(a);
            foreach (Consent c in Data.Consents.Where(c => c.PatientId == patientId).ToList()) Data.Consents.Remove(c);
            List<string> quoteIds = Data.Quotes.Where(q => q.PatientId == patientId).Select(q => q.Id).ToList();
            foreach (QuoteLine l in Data.QuoteLines.Where(l => quoteIds.Contains(l.QuoteId)).ToList()) Data.QuoteLines.Remove(l);
            foreach (Quote q in Data.Quotes.Where(q => q.PatientId == patientId).ToList()) Data.Quotes.Remove(q);
            foreach (AiRequestLog r in Data.AiRequests.Where(r => r.PatientId == patientId).ToList()) Data.AiRequests.Remove(r);

            // agenda (v1.1.0) : rendez-vous, historique, attente, appels, taches
            List<Appointment> appts = Data.Appointments ?? new List<Appointment>();
            List<string> apptIds = appts.Where(a => a.PatientId == patientId).Select(a => a.Id).ToList();
            foreach (ApptChange c in (Data.ApptChanges ?? new List<ApptChange>()).Where(c => apptIds.Contains(c.ApptId)).ToList()) Data.ApptChanges.Remove(c);
            foreach (Appointment a in appts.Where(a => a.PatientId == patientId).ToList()) Data.Appointments.Remove(a);
            foreach (WaitingEntry w in (Data.WaitingList ?? new List<WaitingEntry>()).Where(w => w.PatientId == patientId).ToList()) Data.WaitingList.Remove(w);
            foreach (CallNote n in (Data.CallNotes ?? new List<CallNote>()).Where(n => n.PatientId == patientId).ToList()) Data.CallNotes.Remove(n);
            foreach (Task t in (Data.Tasks ?? new List<Task>()).Where(t => t.PatientId == patientId).ToList()) Data.Tasks.Remove(t);

            // facturation (v1.1.0) : les pieces comptables (factures,
            // reglements, avoirs) sont CONSERVEES anonymisees - obligation
            // legale de conservation - ; echeanciers et relances nominatives
            // sont supprimes.
            AnonymizeBillingFor(patientId);

            // modules cliniques (v1.1.0) : courriers, ordonnances, bons labo
            // (les copies chiffrees des courriers ont deja ete supprimees
            // avec les fichiers du dossier ci-dessus).
            EraseClinicFor(patientId);

            // identité : le dossier devient une coquille anonyme (traconabilite du numéro efface)
            p.Deleted = true;
            p.Nom = "DOSSIER EFFACE (RGPD)";            p.Prenom = "";
            p.NumeroDossier = "EFFACE-" + patientId.Substring(0, 8);
            p.DateNaissance = "";
            p.Sexe = "non_renseigne";
            p.NumeroSecu = "";
            p.Telephone = ""; p.Email = ""; p.Adresse = ""; p.Notes = ""; p.Allergies = ""; p.Alertes = "";
            p.MedecinTraitant = "";
            p.UpdatedAt = NowISO();

            // (RGPD) anonymisation de TOUT l'historique d'audit du dossier :
            // l'action, la date et l'auteur sont conserves ; tout résumé
            // nominatif, numéro de dossier et NIR disparaissent.
            foreach (AuditEntry e in Data.Audit)
            {
                bool linked = e.PatientId == patientId || e.EntityId == patientId;
                if (!linked && nomOriginal.Length >= 2)
                    linked = e.Summary.IndexOf(nomOriginal, StringComparison.OrdinalIgnoreCase) >= 0;
                if (!linked && numeroOriginal.Length >= 2)
                    linked = e.Summary.IndexOf(numeroOriginal, StringComparison.OrdinalIgnoreCase) >= 0;
                if (!linked && secuOriginal.Length >= 8)
                    linked = e.Summary.IndexOf(secuOriginal, StringComparison.OrdinalIgnoreCase) >= 0;
                if (!linked) continue;
                e.Summary = "(contenu anonymise - effacement RGPD du dossier)";
                e.PatientId = "";
                e.EntityId = "";
            }

            // l'evenement d'effacement est lui-meme anonymise : aucun lien
            // direct vers l'identifiant du dossier, seulement la reference
            // anonyme EFFACE-xxxxxxxx (tracable, non nominative).
            Audit("patient.erase", "patient", p.NumeroDossier,
                "Effacement RGPD intégral du dossier " + p.NumeroDossier + " : identité, odontogramme, actes, devis, " +
                filesDeleted + " fichier(s) supprimé(s) de facon sécurisée. Historique d'audit anonymise.", "");

            // la chaine d'empreintes est reconstruite (l'anonymisation
            // reecrit des entrees existantes ; l'evenement d'effacement
            // et la nouvelle chaine en gardent la preuve).
            ChainAudit(null);
            Save();
            // le dernier instantane sain ne doit plus contenir le dossier
            RefreshSnapshot();
            return filesDeleted;
        }

        // Regénere l'instantane de secours (data.tvdb.bak) a partir de
        // l'etat actuel : après un effacement RGPD, l'instantane ne doit
        // plus contenir le dossier efface.
        public static void RefreshSnapshot()
        {
            try
            {
                if (File.Exists(ContainerPath))
                    File.Copy(ContainerPath, ContainerPath + ".bak", true);
            }
            catch { }
        }

        // Garantie zero orphelin : aucun fichier sur disque qui ne soit pas reference.
        // Renvoie la liste des orphelins supprimes.
        public static List<string> SweepOrphanFiles()
        {
            List<string> removed = new List<string>();
            if (!Directory.Exists(FilesDir)) return removed;
            HashSet<string> known = new HashSet<string>(Data.Files.Select(f => f.StorageKey), StringComparer.OrdinalIgnoreCase);
            foreach (string path in Directory.GetFiles(FilesDir))
            {
                string name = Path.GetFileName(path);
                if (name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) { try { File.Delete(path); removed.Add(name); } catch { } continue; }
                if (!known.Contains(name))
                {
                    SecureDelete(path);
                    removed.Add(name);
                }
            }
            return removed;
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
            EnsureCan("consent.write");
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
            EnsureCan("acte.write");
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
            EnsureCan("acte.write");
            string détail = s.Caries ? " : carie (saisie praticien)" : (string.IsNullOrEmpty(s.Restauration) ? " : saine" : " : restauration " + s.Restauration);
            Audit("surface.update", "surface", s.Id, "Dent " + fdi + " face " + s.Surface + détail, patientId);
            Save();
        }

        // ---------------- actes ----------------

        public static List<Acte> ActesFor(string patientId) { return Data.Actes.Where(a => a.PatientId == patientId).OrderByDescending(a => a.Date).ToList(); }
        public static List<Acte> ActesForTooth(string patientId, int fdi) { return Data.Actes.Where(a => a.PatientId == patientId && a.ToothFdi == fdi).OrderByDescending(a => a.Date).ToList(); }

        public static Acte SaveActe(Acte a)
        {
            EnsureCan("acte.write");
            bool isNew = string.IsNullOrEmpty(a.Id);
            if (string.IsNullOrEmpty(a.Libelle)) throw new Exception("Le libellé de l'acte est obligatoire.");
            if (isNew) { a.Id = NewId(); a.CreatedAt = NowISO(); Data.Actes.Add(a); }
            a.Praticien = CurrentUser != null ? CurrentUser.DisplayName : "";
            Audit(isNew ? "acte.create" : "acte.update", "acte", a.Id, "Acte : " + a.Libelle + (a.ToothFdi > 0 ? " (dent " + a.ToothFdi + ")" : ""), a.PatientId);
            Save();
            return a;
        }

        public static void DeleteActe(Acte a)
        {
            EnsureCan("acte.delete");
            Data.Actes.Remove(a);
            Audit("acte.delete", "acte", a.Id, "Suppression de l'acte : " + a.Libelle, a.PatientId);
            Save();
        }

        // ---------------- fichiers ----------------

        public static PFile SaveFile(string patientId, string kind, string originalName, string sourcePath, byte[] bytes)
        {
            EnsureCan("file.write");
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
            byte[] boxed = AesBox.Encrypt(Vault.MasterKey, bytes);
            AtomicWrite(Path.Combine(FilesDir, f.StorageKey), boxed);
            Data.Files.Add(f);
            Audit("file.upload", "file", f.Id, "Import : " + f.OriginalName + " (" + kind + ")", patientId);
            Save();
            return f;
        }

        public static PFile GetFile(string id) { return Data.Files.FirstOrDefault(x => x.Id == id); }
        public static List<PFile> FilesFor(string patientId) { return Data.Files.Where(f => f.PatientId == patientId).OrderByDescending(f => f.CreatedAt).ToList(); }

        public static void UpdateFile(PFile f, string patientId)
        {
            EnsureCan("file.write");
            Audit("file.update", "file", f.Id, "Mise a jour de " + f.OriginalName, patientId);
            Save();
        }

        public static void DeleteFile(PFile f)
        {
            EnsureCan("file.delete");
            string p = FilePath(f);
            if (File.Exists(p)) SecureDelete(p);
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
            EnsureCan("stock.write");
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

        public static void SaveSupplier(Supplier s, bool isNew)
        {
            EnsureCan("supplier.write");
            if (isNew)
            {
                if (string.IsNullOrEmpty(s.Id)) s.Id = NewId();
                s.Actif = true;
                Data.Suppliers.Add(s);
                Audit("supplier.create", "supplier", s.Id, "Fournisseur créé : " + s.Nom);
            }
            else
            {
                Audit("supplier.update", "supplier", s.Id, "Fournisseur modifie : " + s.Nom);
            }
            Save();
        }

        // Accès fournisseur (identifiants web chiffres dans le conteneur) :
        // demande le mot de passe de la session avant affichage.
        public static SupplierVaultData GetSupplierVault(Supplier s)
        {
            if (string.IsNullOrEmpty(s.VaultBlob)) return null;
            string json = Vault.DecryptString(s.VaultBlob);
            if (string.IsNullOrEmpty(json)) return null;
            try { return _json.Deserialize<SupplierVaultData>(json); }
            catch { return null; }
        }

        public static void SetSupplierVault(Supplier s, SupplierVaultData v)
        {
            EnsureCan("supplier.write");
            s.VaultBlob = v == null ? "" : Vault.EncryptString(_json.Serialize(v));
        }

        // ---------------- devis ----------------

        public static List<Quote> Quotes() { return Data.Quotes.OrderByDescending(q => q.CreatedAt).ToList(); }
        public static List<Quote> QuotesForPatient(string patientId) { return Data.Quotes.Where(q => q.PatientId == patientId).OrderByDescending(q => q.CreatedAt).ToList(); }
        public static Quote GetQuote(string id) { return Data.Quotes.FirstOrDefault(q => q.Id == id); }
        public static List<QuoteLine> LinesFor(string quoteId) { return Data.QuoteLines.Where(l => l.QuoteId == quoteId).OrderBy(l => l.Position).ToList(); }

        public static string NextQuoteNumber()
        {
            int year = DateTime.Now.Year;
            int n;
            if (!Data.QuoteSeq.TryGetValue(year.ToString(), out n)) n = 0;
            n++;
            Data.QuoteSeq[year.ToString()] = n;
            return "DV-" + year + "-" + n.ToString("00000");
        }

        public static Quote SaveQuote(Quote q, List<QuoteLine> lines)
        {
            EnsureCan("quote.write");
            bool isNew = string.IsNullOrEmpty(q.Id);
            if (!isNew)
            {
                Quote existing = GetQuote(q.Id);
                if (existing == null) throw new Exception("Devis introuvable.");
                if (existing.Status == "accepte" || existing.Status == "refuse")
                    throw new Exception("Un devis accepte ou refuse n'est plus editable. Dupliquez-le pour créer un nouveau devis.");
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
                    copy.SessionNo = l.SessionNo; copy.Statut = l.Statut;
                    Data.QuoteLines.Add(copy);
                }
            }
            // signature simple sur ecran (A6) : nom + date + empreinte.
            // Aucune valeur legale particuliere n'est revendiquee.
            if (!string.IsNullOrEmpty(q.Signatory))
                q.SignatureHash = SignatureHash(q.Number, q.Signatory, q.SignatureAt, q.TotalTtc);
            else q.SignatureHash = "";            Audit(isNew ? "quote.create" : "quote.update", "quote", q.Id, "Devis " + q.Number + " (" + q.TotalTtc.ToString("0.00") + " EUR)", q.PatientId);
            Save();
            return q;
        }

        public static void SetQuoteStatus(Quote q, string status)
        {
            EnsureCan("quote.write");
            q.Status = status;
            if (status == "envoye" || status == "accepte") { if (string.IsNullOrEmpty(q.IssuedAt)) q.IssuedAt = NowISO(); }
            q.UpdatedAt = NowISO();
            Audit("quote.status", "quote", q.Id, "Devis " + q.Number + " passe en statut " + Labels.QuoteStatus(status), q.PatientId);
            Save();
        }

        public static Quote DuplicateQuote(Quote q)
        {
            EnsureCan("quote.write");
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

        // ---------------- export RGPD (JSON + résumé PDF + fichiers dans un zip) ----------------

        public static string ExportPatientZip(Patient p, string zipPath)
        {
            EnsureCan("export");
            ZipWriter zip = new ZipWriter(zipPath);
            try
            {
                Dictionary<string, object> bundle = new Dictionary<string, object>();
                bundle["format"] = "toothvibe.export";
                bundle["version"] = 2;
                bundle["exported_at"] = NowISO();
                bundle["patient"] = p;
                bundle["consents"] = Data.Consents.Where(c => c.PatientId == p.Id).ToList();
                bundle["teeth"] = Data.Teeth.Where(t => t.PatientId == p.Id).ToList();
                List<string> toothIds = Data.Teeth.Where(t => t.PatientId == p.Id).Select(t => t.Id).ToList();
                bundle["surfaces"] = Data.Surfaces.Where(s => toothIds.Contains(s.ToothId)).ToList();
                bundle["actes"] = Data.Actes.Where(a => a.PatientId == p.Id).ToList();
                bundle["quotes"] = Data.Quotes.Where(q => q.PatientId == p.Id).ToList();
                bundle["quote_lines"] = Data.QuoteLines.Where(l => Data.Quotes.Any(q => q.Id == l.QuoteId && q.PatientId == p.Id)).ToList();
                bundle["ai_history"] = Data.AiRequests.Where(r => r.PatientId == p.Id).ToList();
                bundle["appointments"] = (Data.Appointments ?? new List<Appointment>()).Where(a => a.PatientId == p.Id).ToList();
                bundle["call_notes"] = (Data.CallNotes ?? new List<CallNote>()).Where(n => n.PatientId == p.Id).ToList();
                bundle["waiting_list"] = (Data.WaitingList ?? new List<WaitingEntry>()).Where(w => w.PatientId == p.Id).ToList();
                bundle["invoices"] = (Data.Invoices ?? new List<Invoice>()).Where(i => i.PatientId == p.Id).ToList();
                bundle["invoice_lines"] = (Data.InvoiceLines ?? new List<InvoiceLine>()).Where(l => (Data.Invoices ?? new List<Invoice>()).Any(i => i.Id == l.InvoiceId && i.PatientId == p.Id)).ToList();
                bundle["payments"] = (Data.Payments ?? new List<Payment>()).Where(pay => pay.PatientId == p.Id).ToList();
                bundle["credit_notes"] = (Data.CreditNotes ?? new List<CreditNote>()).Where(c => c.PatientId == p.Id).ToList();
                bundle["pay_plan"] = (Data.PayPlan ?? new List<PayPlanEntry>()).Where(e => e.PatientId == p.Id).ToList();
                bundle["reminders"] = (Data.Reminders ?? new List<ReminderLetter>()).Where(r => r.PatientId == p.Id).ToList();
                bundle["letters"] = (Data.Letters ?? new List<Letter>()).Where(l => l.PatientId == p.Id).ToList();
                bundle["prescriptions"] = (Data.Prescriptions ?? new List<Prescription>()).Where(r => r.PatientId == p.Id).ToList();
                bundle["lab_orders"] = (Data.LabOrders ?? new List<LabOrder>()).Where(o => o.PatientId == p.Id).ToList();
                List<Dictionary<string, object>> files = new List<Dictionary<string, object>>();
                foreach (PFile f in FilesFor(p.Id))
                {
                    byte[] plain = ReadFileBytes(f);
                    if (plain != null) zip.Add("fichiers/" + f.StorageKey, plain);
                    Dictionary<string, object> fm = new Dictionary<string, object>();
                    fm["meta"] = f;
                    files.Add(fm);
                }
                bundle["files"] = files;
                zip.Add("dossier.json", Encoding.UTF8.GetBytes(_json.Serialize(bundle)));
                zip.Add("resume.pdf", PatientPdf.Summarize(p));
            }
            finally { zip.Close(); }
            Audit("patient.export", "patient", p.Id, "Export RGPD du dossier " + p.NumeroDossier + " (archive zip avec données dechiffrees)", p.Id);
            Save();
            return zipPath;
        }

        // ---------------- export dossier (compatibilite) ----------------

        public static string ExportPatient(Patient p, string targetDir)
        {
            EnsureCan("export");
            string safe = (p.Nom + "_" + p.Prenom + "_" + p.NumeroDossier).Replace(" ", "_");
            foreach (char c in Path.GetInvalidFileNameChars()) safe = safe.Replace(c, '-');
            string folder = Path.Combine(targetDir, "ToothVibe_" + safe);
            Directory.CreateDirectory(folder);
            string filesFolder = Path.Combine(folder, "fichiers");
            Directory.CreateDirectory(filesFolder);

            Dictionary<string, object> bundle = new Dictionary<string, object>();
            bundle["format"] = "toothvibe.export";
            bundle["version"] = 2;
            bundle["exported_at"] = NowISO();
            bundle["patient"] = p;
            bundle["consents"] = Data.Consents.Where(c => c.PatientId == p.Id).ToList();
            bundle["teeth"] = Data.Teeth.Where(t => t.PatientId == p.Id).ToList();
            List<string> toothIds = Data.Teeth.Where(t => t.PatientId == p.Id).Select(t => t.Id).ToList();
            bundle["surfaces"] = Data.Surfaces.Where(s => toothIds.Contains(s.ToothId)).ToList();
            bundle["actes"] = Data.Actes.Where(a => a.PatientId == p.Id).ToList();
            bundle["quotes"] = Data.Quotes.Where(q => q.PatientId == p.Id).ToList();
            bundle["quote_lines"] = Data.QuoteLines.Where(l => Data.Quotes.Any(q => q.Id == l.QuoteId && q.PatientId == p.Id)).ToList();
            List<Dictionary<string, object>> files = new List<Dictionary<string, object>>();
            foreach (PFile f in FilesFor(p.Id))
            {
                byte[] plain = ReadFileBytes(f);
                if (plain != null) File.WriteAllBytes(Path.Combine(filesFolder, f.StorageKey), plain);
                Dictionary<string, object> fm = new Dictionary<string, object>();
                fm["meta"] = f;
                files.Add(fm);
            }
            bundle["files"] = files;
            string json = _json.Serialize(bundle);
            File.WriteAllText(Path.Combine(folder, "dossier.json"), json, Encoding.UTF8);
            File.WriteAllBytes(Path.Combine(folder, "resume.pdf"), PatientPdf.Summarize(p));
            Audit("patient.export", "patient", p.Id, "Export du dossier " + p.NumeroDossier, p.Id);
            Save();
            return folder;
        }
    }

    // Identifiants d'accès d'un fournisseur (stockes chiffres dans le conteneur).
    public class SupplierVaultData
    {
        public string Login = "";
        public string Password = "";
        public string PortalUrl = "";
        public string Notes = "";
    }
}
