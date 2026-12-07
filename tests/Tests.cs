// ToothVibe - suite de tests automatisee (chiffrement, coffre, stockage,
// migration, RBAC, RGPD, audit, sauvegardes, verrou NAS, licences, devis,
// pseudonymisation, archives/PDF). Sortie : toothvibe_selftest.txt.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using ToothVibe;

static class Tests
{
    static int _pass = 0, _fail = 0;
    static StringBuilder _out = new StringBuilder();
    static string _root;

    static void Log(string s) { _out.AppendLine(s); }

    static void Check(bool ok, string name)
    {
        if (ok) { _pass++; Log("PASS  " + name); }
        else { _fail++; Log("FAIL  " + name); }
    }

    static void CheckEq(object got, object want, string name)
    {
        bool ok = (got == null && want == null) || (got != null && got.Equals(want));
        if (ok) { _pass++; Log("PASS  " + name); }
        else { _fail++; Log("FAIL  " + name + " : obtenu=[" + got + "] attendu=[" + want + "]"); }
    }

    static string Dir(string name)
    {
        string d = Path.Combine(_root, name);
        Directory.CreateDirectory(d);
        return d;
    }

    // Contexte de test : dossier isole + coffre deverrouille.
    static string SetupDir(string name)
    {
        string dir = Dir(name);
        Store.DataDir = dir;
        Store.Data = new AppData();
        Store.CurrentUser = null;
        Store.WritesBlocked = false;
        Store.WritesBlockedReason = "";
        Store.UiAlerts = new List<string>();
        Vault.MasterKey = null;
        Vault.Unlocked = false;
        return dir;
    }

    static User Admin()
    {
        User u = new User();
        u.Id = "admin-test"; u.Email = "admin@test"; u.DisplayName = "Admin Test"; u.Role = "admin";
        u.Active = true; u.PasswordHash = Store.HashPassword("Admin2024fiable");
        return u;
    }

    static void Main()
    {
        _root = Path.Combine(Path.GetTempPath(), "tvtests_" + DateTime.Now.ToString("yyyyMMddHHmmss"));
        Directory.CreateDirectory(_root);

        try
        {
            TestPbkdf2();
            TestAesBox();
            TestVault();
            TestContainer();
            TestMigration();
            TestRbac();
            TestGdprErase();
            TestAuditChain();
            TestBackupRestore();
            TestNasLock();
            TestLicense();
            TestQuoteMath();
            TestPseudonymizer();
            TestFdi();
            TestZipPdf();
            TestThrottle();
            TestFilesStore();
            TestBackupSchedule();
            TestWriteFailure();
            TestShellWhitelist();
            TestInitialAdmin();
            TestWizardRegression();
            TestUnreadableContainer();
            TestFrenchAccents();
            TestAgenda();
            TestAgendaRbacAndSeries();
            TestAgendaGdprAndMigration();
            TestAgendaPerf();
            TestBilling();
            TestClinic();
        }
        catch (Exception ex)
        {
            _fail++;
            Log("FAIL  EXCEPTION NON ATTENDUE : " + ex);
        }

        Log("");
        Log("Resultat : " + _pass + " PASS, " + _fail + " FAIL");

        string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "toothvibe_selftest.txt");
        File.WriteAllText(path, _out.ToString(), Encoding.UTF8);
        bool silent = Array.IndexOf(Environment.GetCommandLineArgs(), "-silent") >= 0;
        if (!silent)
            MessageBox.Show(_pass + " PASS, " + _fail + " FAIL" + Environment.NewLine + path,
                "ToothVibe self-test", MessageBoxButtons.OK,
                _fail == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Error);
        Environment.Exit(_fail == 0 ? 0 : 1);
    }

    // ------------------------------------------------------------------

    static void TestPbkdf2()
    {
        // vecteurs RFC de reference PBKDF2-HMAC-SHA256
        byte[] salt = Encoding.UTF8.GetBytes("salt");
        byte[] v1 = Pbkdf2.Derive("password", salt, 1, 32);
        CheckEq(Pbkdf2.Hex(v1), "120fb6cffcf8b32c43e7225256c4f837a86548c92ccc35480805987cb70be17b", "PBKDF2 vecteur c=1");
        byte[] v2 = Pbkdf2.Derive("password", salt, 2, 32);
        CheckEq(Pbkdf2.Hex(v2), "ae4d0c95af6b46d32d0adff928f06dd02a303f8ef3c251dfd6e2d85a95474c43", "PBKDF2 vecteur c=2");
        byte[] v3 = Pbkdf2.Derive("password", salt, 4096, 32);
        CheckEq(Pbkdf2.Hex(v3), "c5e478d59288c841aa530db6845c4c8d962893a001ce4e11a4963873aa98134a", "PBKDF2 vecteur c=4096");

        string hash = Store.HashPassword("Radiologie2024");
        Check(hash.StartsWith("pbkdf2s$310000$"), "HashPassword format pbkdf2s$310000");
        string[] parts = hash.Split('$');
        CheckEq(parts[2].Length, 32, "HashPassword sel 16 octets (hex 32)");
        CheckEq(parts[3].Length, 64, "HashPassword empreinte 32 octets (hex 64)");
        Check(Store.CheckPassword("Radiologie2024", hash), "CheckPassword mot de passe correct");
        Check(!Store.CheckPassword("Radiologie2025", hash), "CheckPassword mot de passe faux");
        Check(!Store.CheckPassword("Radiologie2024", hash.Substring(0, hash.Length - 2) + "zz"), "CheckPassword hash modifie refuse");

        // ancien format SHA-1 : vérification + mise a niveau
        string legacy;
        using (var rfc = new Rfc2898DeriveBytes("Radiologie2024", new byte[16], 100000))
        {
            byte[] h = rfc.GetBytes(32);
            legacy = "pbkdf2$100000$" + Pbkdf2.Hex(new byte[16]) + "$" + Pbkdf2.Hex(h);
        }
        string upgraded;
        bool okLegacy = Store.CheckPasswordUpgrade("Radiologie2024", legacy, out upgraded);
        Check(okLegacy, "Ancien format SHA-1 vérifié");
        Check(upgraded != null && upgraded.StartsWith("pbkdf2s$310000$"), "Ancien format mis a niveau vers SHA-256");
        string none;
        Check(!Store.CheckPasswordUpgrade("faux", upgraded, out none) && none == null, "Nouveau format correct sans re-hachage superflu");

        Check(Store.PasswordIssue("court1") != null, "MDP trop court rejete");
        Check(Store.PasswordIssue("sanschiffre") != null, "MDP sans chiffre rejete");
        Check(Store.PasswordIssue(null) != null, "MDP null rejete");
        Check(Store.PasswordIssue("Radiologie2024") == null, "MDP valide accepte");
    }

    static void TestAesBox()
    {
        byte[] key = new byte[32];
        using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(key);
        byte[] plain = Encoding.UTF8.GetBytes("Dossier patient : carie 16-O, composite pose le 2024-05-02.");
        byte[] boxed = AesBox.Encrypt(key, plain);
        byte[] back;
        Check(AesBox.TryDecrypt(key, boxed, out back), "AesBox aller-retour");
        CheckEq(Encoding.UTF8.GetString(back), Encoding.UTF8.GetString(plain), "AesBox contenu identique");

        // deux chiffrements du meme texte different (IV aléatoire)
        byte[] boxed2 = AesBox.Encrypt(key, plain);
        Check(!EqualsBytes(boxed, boxed2), "AesBox IV aléatoire par chiffrement");

        // alterer le chiffre => detecte (MAC)
        byte[] tampered = (byte[])boxed.Clone();
        tampered[30] ^= 0x01;
        Check(!AesBox.TryDecrypt(key, tampered, out back), "AesBox alteration du chiffre detectee");

        // alterer le MAC => detecte
        byte[] tampered2 = (byte[])boxed.Clone();
        tampered2[tampered2.Length - 1] ^= 0x01;
        Check(!AesBox.TryDecrypt(key, tampered2, out back), "AesBox alteration du MAC detectee");

        // mauvaise cle
        byte[] key2 = new byte[32];
        using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(key2);
        Check(!AesBox.TryDecrypt(key2, boxed, out back), "AesBox mauvaise cle refusee");

        // tronque
        Check(!AesBox.TryDecrypt(key, Sub(boxed, 0, boxed.Length - 3), out back), "AesBox archive tronquee refusee");

        // grand contenu
        byte[] big = new byte[1024 * 1024];
        using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(big);
        byte[] bigBoxed = AesBox.Encrypt(key, big);
        byte[] bigBack;
        Check(AesBox.TryDecrypt(key, bigBoxed, out bigBack) && EqualsBytes(big, bigBack), "AesBox contenu 1 Mo");
    }

    static void TestVault()
    {
        string dir = SetupDir("vault");
        string phrase = Vault.CreateNew(dir);
        System.Text.RegularExpressions.Regex codeRe = new System.Text.RegularExpressions.Regex(
            "^[0-9A-HJKMNP-TV-Z]{4}(-[0-9A-HJKMNP-TV-Z]{4}){5}$");
        Check(codeRe.IsMatch(phrase), "Coffre : code de recuperation au format attendu (6 groupes de 4)");
        CheckEq(phrase.Replace("-", "").Length, 24, "Coffre : 24 caractères = 120 bits d'entropie (>= 80)");
        Check(phrase.IndexOf('I') < 0 && phrase.IndexOf('L') < 0 && phrase.IndexOf('O') < 0 && phrase.IndexOf('U') < 0,
            "Coffre : alphabet base32 sans caractères ambigus");
        Check(phrase.Length >= 12, "Coffre : code de recuperation générée (" + phrase.Length + " caractères)");
        Check(File.Exists(Vault.KeyPathFor(dir)), "Coffre : fichier de cle créé");
        Check(Vault.Unlocked && Vault.MasterKey != null && Vault.MasterKey.Length == 32, "Coffre deverrouille après création");

        byte[] master = (byte[])Vault.MasterKey.Clone();

        // DPAPI : déverrouillage par le compte Windows courant
        Vault.MasterKey = null; Vault.Unlocked = false;
        Check(Vault.UnlockWithDpapi(dir), "Coffre : déverrouillage DPAPI");
        Check(EqualsBytes(master, Vault.MasterKey), "Coffre : meme cle maitresse via DPAPI");

        // phrase de recuperation
        Vault.MasterKey = null; Vault.Unlocked = false;
        Check(Vault.UnlockWithPassphrase(dir, phrase), "Coffre : déverrouillage par phrase");
        Check(EqualsBytes(master, Vault.MasterKey), "Coffre : meme cle maitresse via phrase");
        Check(!Vault.UnlockWithPassphrase(dir, "mauvaise-phrase-de-secours"), "Coffre : phrase erronee refusee");

        // secrets applicatifs chiffres
        string blob = Vault.EncryptString("sk-mistral-cle-secrete-1234567890");
        Check(blob != "sk-mistral-cle-secrete-1234567890", "Secret : chiffre different du clair");
        CheckEq(Vault.DecryptString(blob), "sk-mistral-cle-secrete-1234567890", "Secret : dechiffre correct");
        CheckEq(Vault.DecryptString(""), "", "Secret : vide reste vide");

        // changement de phrase
        Vault.ChangeRecoveryPassphrase(dir, "nouvelle-phrase-très-longue");
        Vault.MasterKey = null; Vault.Unlocked = false;
        Check(Vault.UnlockWithPassphrase(dir, "nouvelle-phrase-très-longue"), "Coffre : nouvelle phrase acceptee");
        Check(EqualsBytes(master, Vault.MasterKey), "Coffre : données intactes après changement de phrase");
        Check(!Vault.UnlockWithPassphrase(dir, phrase), "Coffre : ancienne phrase refusee");
    }

    static void TestContainer()
    {
        string dir = SetupDir("container");
        Vault.CreateNew(dir);
        Store.DataDir = dir;
        Store.Data = new AppData();
        Store.CurrentUser = Admin();
        Store.Data.Settings.RaisonSociale = "Cabinet du Test";
        Store.Data.Settings.AiKey = "cle-claire-a-chiffrer";
        Store.SetAiKey("sk-cle-ia-987654321");
        Patient p = new Patient();
        p.Nom = "Diallo"; p.Prenom = "Fatou";
        Store.SavePatient(p);
        Store.Save();

        Check(File.Exists(Path.Combine(dir, Store.ContainerName)), "Conteneur : fichier chiffre créé");
        byte[] raw = File.ReadAllBytes(Path.Combine(dir, Store.ContainerName));
        Check(raw[0] == 'T' && raw[1] == 'V' && raw[2] == '1', "Conteneur : chiffre (magic TV1)");
        Check(raw.Length < 4000, "Conteneur : taille raisonnable");

        // relecture
        Store.Data = new AppData();
        Store.Load();
        Check(Store.Data.Patients.Count == 1 && Store.Data.Patients[0].Nom == "Diallo", "Conteneur : données relues après dechargement");
        CheckEq(Store.GetAiKey(), "sk-cle-ia-987654321", "Conteneur : cle IA chiffrée relue");

        // cle IA jamais en clair dans le fichier chiffre... elle l'est dans
        // le JSON interne (déjà chiffre au repos) : le conteneur entier est chiffre.
        string containerText = Encoding.UTF8.GetString(raw);
        Check(!containerText.Contains("sk-cle-ia-987654321"), "Conteneur : aucune cle en clair dans le fichier chiffre");

        // fallback vers l'instantane .bak après dommage
        Store.Save();
        Store.Save();   // deux sauvegardes => data.tvdb + data.tvdb.bak
        File.WriteAllBytes(Path.Combine(dir, Store.ContainerName), new byte[] { 1, 2, 3 });
        Store.Data = new AppData();
        Store.Load();
        Check(Store.Data.Patients.Count == 1 && Store.Data.Patients[0].Nom == "Diallo", "Conteneur : retour au dernier instantane sain après dommage");
        Check(Store.UiAlerts.Count == 0, "Conteneur : aucun message d'alerte (restauration silencieuse)");
    }

    static void TestMigration()
    {
        string dir = SetupDir("migration");
        Vault.CreateNew(dir);
        Store.DataDir = dir;

        // dossier v1 : data.json en clair + fichier en clair
        string filesDir = Path.Combine(dir, "files");
        Directory.CreateDirectory(filesDir);
        AppData legacyData = new AppData();
        legacyData.Version = 1;
        legacyData.Settings.RaisonSociale = "Cabinet Migration";
        Patient lp = new Patient();
        lp.Id = "legacy-p1"; lp.Nom = "Bernard"; lp.Prenom = "Lucas"; lp.NumeroDossier = "2023-0001";
        legacyData.Patients.Add(lp);
        PFile lf = new PFile();
        lf.Id = "legacy-f1"; lf.PatientId = "legacy-p1"; lf.Kind = "document";
        lf.OriginalName = "note.txt"; lf.StorageKey = "legacy-f1.txt";
        legacyData.Files.Add(lf);
        System.Web.Script.Serialization.JavaScriptSerializer json = new System.Web.Script.Serialization.JavaScriptSerializer();
        File.WriteAllText(Path.Combine(dir, "data.json"), json.Serialize(legacyData), Encoding.UTF8);
        byte[] fileContent = Encoding.UTF8.GetBytes("ordonnance 2023 - contenu clair");
        File.WriteAllBytes(Path.Combine(filesDir, "legacy-f1.txt"), fileContent);

        Store.MigrateFromPlaintext(Path.Combine(dir, "data.json"));

        Check(!File.Exists(Path.Combine(dir, "data.json")), "Migration : fichier clair supprimé");
        Check(File.Exists(Path.Combine(dir, Store.ContainerName)), "Migration : conteneur chiffre créé");
        Check(Store.Data.Patients.Count == 1 && Store.Data.Patients[0].Nom == "Bernard", "Migration : données conservees");
        CheckEq(Store.Data.Version, 3, "Migration : version du conteneur passee a 3");
        Check(Store.UiAlerts.Count == 0, "Migration : aucune erreur");

        byte[] stored = File.ReadAllBytes(Path.Combine(filesDir, "legacy-f1.txt"));
        Check(stored.Length > 3 && stored[0] == 'T' && stored[1] == 'V' && stored[2] == '1', "Migration : fichier chiffre en place");
        byte[] plainBack;
        Check(AesBox.TryDecrypt(Vault.MasterKey, stored, out plainBack) && EqualsBytes(plainBack, fileContent), "Migration : contenu fichier intact après chiffrement");
        Check(Store.Data.Audit.Count > 0, "Migration : audit migre");
        int broken;
        Check(Store.VerifyAuditChain(out broken), "Migration : chaine d'audit habilitee sur l'historique migre");
    }

    static void TestRbac()
    {
        string dir = SetupDir("rbac");
        Vault.CreateNew(dir);
        Store.DataDir = dir;
        Store.Data = new AppData();
        Store.Save();

        // matrice de roles
        Check(Store.RoleCan("admin", "patient.erase") && Store.RoleCan("praticien", "patient.erase"), "RBAC : admin+praticien peuvent effacer");
        Check(!Store.RoleCan("assistante", "patient.erase"), "RBAC : assistante ne peut pas effacer");
        Check(!Store.RoleCan("praticien", "settings.write") && !Store.RoleCan("assistante", "settings.write"), "RBAC : paramètrès reserves a l'admin");
        Check(Store.RoleCan("assistante", "quote.write") && Store.RoleCan("assistante", "stock.write"), "RBAC : assistante ecrit devis et stock");
        Check(!Store.RoleCan("assistante", "data.wipe") && !Store.RoleCan("praticien", "user.manage"), "RBAC : remise a zero et utilisateurs admin seulement");
        Check(!Store.RoleCan("inconnu", "patient.write"), "RBAC : role inconnu refuse");

        User assist = new User();
        assist.Id = "assist-1"; assist.Email = "a@t"; assist.DisplayName = "Assistante T"; assist.Role = "assistante"; assist.Active = true;
        User pratt = new User();
        pratt.Id = "pratt-1"; pratt.Email = "p@t"; pratt.DisplayName = "Praticien T"; pratt.Role = "praticien"; pratt.Active = true;
        User admin = Admin();

        Patient p = new Patient();
        p.Nom = "Martin"; p.Prenom = "Claire";

        Store.CurrentUser = assist;
        bool assistCanWrite = true;
        try { Store.SavePatient(p); } catch { assistCanWrite = false; }
        Check(assistCanWrite, "RBAC : assistante créé un dossier");

        bool denied = false;
        try { Store.ErasePatient(p); } catch (Exception ex) { denied = ex.Message.Contains("role"); }
        Check(denied, "RBAC : effacement refuse pour assistante (couche données)");

        denied = false;
        try { Store.CreateUser("x@t", "X", "assistante", "MotDePasse123", ""); } catch (Exception ex) { denied = ex.Message.Contains("role"); }
        Check(denied, "RBAC : création d'utilisateur refusee pour assistante");

        Store.CurrentUser = pratt;
        denied = false;
        try { Store.SetAiKey("cle"); } catch { denied = true; }
        // SetAiKey n'applique pas de garde : vérifié via settings.write
        denied = false;
        try { Store.EnsureCan("settings.write"); } catch (Exception ex) { denied = ex.Message.Contains("role"); }
        Check(denied, "RBAC : paramètrès refus pour praticien");
        denied = false;
        try { Store.SetAiKey("cle-ia"); } catch (Exception ex) { denied = ex.Message.Contains("role"); }
        Check(denied, "RBAC : SetAiKey refuse pour praticien (settings.write)");
        denied = false;
        try { Store.SaveSettings(); } catch (Exception ex) { denied = ex.Message.Contains("role"); }
        Check(denied, "RBAC : SaveSettings refuse pour praticien");
        denied = false;
        try { Store.SaveUserPassword(assist, "MotDePasse123"); } catch (Exception ex) { denied = ex.Message.Contains("role"); }
        Check(denied, "RBAC : reinitialisation de mot de passe reservee a l'admin");
        denied = false;
        try { Store.DeactivateUser(assist); } catch (Exception ex) { denied = ex.Message.Contains("role"); }
        Check(denied, "RBAC : désactivation de compte reservee a l'admin");
        bool prattCanActe = true;
        try { Acte a = new Acte(); a.PatientId = p.Id; a.Libelle = "Detartrage"; a.Date = "2024-01-10"; Store.SaveActe(a); } catch { prattCanActe = false; }
        Check(prattCanActe, "RBAC : praticien enregistré un acte");

        // licence expiree : ecriture refusee pour tous, lecture et export permis
        Store.CurrentUser = admin;
        LicenseState.ReadOnly = true;
        denied = false;
        try { Patient p2 = new Patient(); p2.Nom = "Test"; Store.SavePatient(p2); } catch (Exception ex) { denied = ex.Message.Contains("lecture seule"); }
        Check(denied, "RBAC : licence expiree bloque l'ecriture (couche données)");
        bool canExport = Store.Can("export");
        Check(canExport, "RBAC : export reste autorise en lecture seule");
        LicenseState.ReadOnly = false;
        Store.CurrentUser = admin;

        // gestion des comptes par l'admin (couche données)
        bool selfRefused = false;
        try { Store.DeactivateUser(admin); } catch (Exception ex) { selfRefused = ex.Message.Contains("propre compte"); }
        Check(selfRefused, "RBAC : impossible de désactiver son propre compte");
        bool pwOk = true;
        try { Store.SaveUserPassword(assist, "NouveauMot2Passe"); } catch { pwOk = false; }
        Check(pwOk && Store.CheckPassword("NouveauMot2Passe", assist.PasswordHash),
            "RBAC : admin reinitialise un mot de passe (vérifié)");
    }

    static void TestGdprErase()
    {
        string dir = SetupDir("gdpr");
        Vault.CreateNew(dir);
        Store.DataDir = dir;
        Store.Data = new AppData();
        Store.CurrentUser = Admin();
        Store.Save();

        Patient p = new Patient();
        p.Nom = "Meyer"; p.Prenom = "Alice"; p.DateNaissance = "1990-03-14";
        p.NumeroSecu = "2900314123457";
        p.Telephone = "06 98 76 54 32";
        p.Adresse = "12 rue des Tests, Lyon";
        p.Email = "alice.meyer@example.fr";
        Store.SavePatient(p);

        // actes, dents, devis, consentements, fichiers, journal IA
        Acte a = new Acte(); a.PatientId = p.Id; a.Libelle = "Composite"; a.Date = "2024-02-01"; Store.SaveActe(a);
        ToothRec t = Store.GetOrCreateTooth(p.Id, 16);
        t.Presence = "presente";
        Store.SaveTooth(t, p.Id);
        SurfaceRec s = Store.GetOrCreateSurface(t.Id, "O");
        s.Caries = true;
        Store.SaveSurface(s, p.Id, 16);
        Store.SetConsent(p.Id, "ia", true);
        Quote q = new Quote(); q.PatientId = p.Id; q.Objet = "Traitement";
        List<QuoteLine> ql = new List<QuoteLine>();
        ql.Add(new QuoteLine { Libelle = "Composite", Qte = 1, PrixUnitaireHt = 90, TvaTaux = 0 });
        Store.SaveQuote(q, ql);
        AiRequestLog ai = new AiRequestLog(); ai.Id = "ai-1"; ai.PatientId = p.Id; ai.PayloadRedacted = "[PATIENT_A] courrier"; ai.CreatedAt = Store.NowISO();
        Store.Data.AiRequests.Add(ai);
        PFile f = Store.SaveFile(p.Id, "document", "ordonnance.txt", null, Encoding.UTF8.GetBytes("ordonnance de test"));
        PFile f2 = Store.SaveFile(p.Id, "imaging", "photo.jpg", null, new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3 });

        string pathF = Store.FilePath(f);
        Check(File.Exists(pathF), "RGPD : fichier present avant effacement");

        // etat pre-effacement : instantane .bak + archives de sauvegarde
        // qui contiennent encore le dossier
        Store.Save();
        Store.Save();   // data.tvdb + data.tvdb.bak (avec le patient)
        string bdir = Path.Combine(dir, "backups");
        BackupEngine.CreateBackup(bdir, "daily");
        System.Threading.Thread.Sleep(1100);
        BackupEngine.CreateBackup(bdir, "daily");
        DateTime eraseUtc = DateTime.UtcNow;

        int before = Store.Data.Audit.Count;
        int deleted = Store.ErasePatient(p);
        CheckEq(deleted, 2, "RGPD : 2 fichiers supprimes de facon sécurisée");
        Check(!File.Exists(pathF), "RGPD : fichier physique detruit");
        List<string> orphans = Store.SweepOrphanFiles();
        CheckEq(orphans.Count, 0, "RGPD : zero fichier orphelin sur disque");

        // plus aucune trace dans les données
        string pid = p.Id;
        Check(Store.Data.Actes.Count == 0, "RGPD : actes effaces");
        Check(Store.Data.Teeth.Count == 0 && Store.Data.Surfaces.Count == 0, "RGPD : odontogramme efface");
        Check(Store.Data.Consents.Count == 0, "RGPD : consentements effaces");
        Check(Store.Data.Quotes.Count == 0 && Store.Data.QuoteLines.Count == 0, "RGPD : devis effaces");
        Check(Store.Data.AiRequests.Count == 0, "RGPD : historique IA efface");
        Check(Store.Data.Files.Count == 0, "RGPD : metadonnees de fichiers effacees");
        Check(Store.Data.Patients.Count == 1 && Store.Data.Patients[0].Deleted, "RGPD : dossier marque efface");
        Patient erased = Store.Data.Patients[0];
        Check(erased.Nom == "DOSSIER EFFACE (RGPD)" && erased.Prenom == "" && erased.Telephone == "" && erased.Email == "" &&
              erased.DateNaissance == "" && erased.NumeroSecu == "" && erased.Adresse == "",
              "RGPD : identité anonymisee");
        // seule trace : l'entree d'audit anonymisee
        Check(Store.Data.Audit.Count == before + 1, "RGPD : une entree d'audit ajoutee");
        AuditEntry last = Store.Data.Audit[Store.Data.Audit.Count - 1];
        Check(last.Action == "patient.erase" && !last.Summary.Contains("Meyer") && !last.Summary.Contains("Alice"), "RGPD : entree d'audit sans identité");

        int brokenAt;
        Check(Store.VerifyAuditChain(out brokenAt), "RGPD : chaine d'audit intacte après effacement");

        // --- (1a) l'instantane data.tvdb.bak ne contient plus le dossier ---
        string bakPath = Path.Combine(dir, Store.ContainerName) + ".bak";
        Check(File.Exists(bakPath), "RGPD : instantane .bak regenere après effacement");
        byte[] bakCipher = File.ReadAllBytes(bakPath);
        byte[] bakPlain;
        Check(AesBox.TryDecrypt(Vault.MasterKey, bakCipher, out bakPlain), "RGPD : instantane .bak dechiffrable");
        System.Web.Script.Serialization.JavaScriptSerializer bakJson = new System.Web.Script.Serialization.JavaScriptSerializer();
        AppData bakData = bakJson.Deserialize<AppData>(Encoding.UTF8.GetString(bakPlain));
        bool bakHasPatient = false;
        if (bakData != null && bakData.Patients != null)
        {
            foreach (Patient bp in bakData.Patients)
                if (bp.Nom == "Meyer" || bp.Prenom == "Alice" || bp.NumeroSecu == "2900314123457") bakHasPatient = true;
        }
        Check(!bakHasPatient, "RGPD : aucun patient Meyer dans data.tvdb.bak");
        bool bakAuditClean = true;
        if (bakData != null && bakData.Audit != null)
        {
            foreach (AuditEntry be in bakData.Audit)
                if (be.Summary.Contains("Meyer") || be.Summary.Contains("2900314123457")) bakAuditClean = false;
        }
        Check(bakAuditClean, "RGPD : audit de l'instantane .bak anonymise");

        // --- (1b) TOUT l'historique d'audit est anonymise ---
        bool liveAuditClean = true;
        foreach (AuditEntry e2 in Store.Data.Audit)
        {
            if (e2.Action == "patient.erase") continue;   // l'evenement d'effacement reste
            if (e2.Summary.Contains("Meyer") || e2.Summary.Contains("2900314123457") ||
                e2.PatientId == pid || (e2.EntityType == "patient" && e2.EntityId == pid))
                liveAuditClean = false;
        }
        Check(liveAuditClean, "RGPD : plus aucune trace nominative dans l'audit vivant");

        // --- (1c) archives anterieures a l'effacement detectees ---
        // marge +2 s : toute archive existant a l'instant de l'effacement
        // est listee, quoi qu'il en soit de la troncature a la seconde
        DateTime staleLimit = eraseUtc.AddSeconds(2);
        List<BackupInfo> stale = BackupEngine.BackupsBefore(bdir, staleLimit);
        CheckEq(stale.Count, 2, "RGPD : 2 archives anterieures a l'effacement detectees");
        foreach (BackupInfo b in stale) Check(File.Exists(b.Path), "RGPD : archive anterieure listee existante");
        // preuve du risque : une archive anterieure contient bien le dossier
        byte[] staleCipher = File.ReadAllBytes(stale[0].Path);
        byte[] stalePlain;
        Check(AesBox.TryDecrypt(Vault.MasterKey, staleCipher, out stalePlain), "RGPD : archive anterieure dechiffrable");
        Dictionary<string, byte[]> staleEntries = BackupEngine.ReadArchive(stalePlain);
        byte[] staleContainer;
        Check(AesBox.TryDecrypt(Vault.MasterKey, staleEntries["data"], out staleContainer), "RGPD : conteneur de l'archive anterieure dechiffrable");
        Check(Encoding.UTF8.GetString(staleContainer).Contains("Meyer"), "RGPD : l'archive anterieure contient bien le dossier efface");
        // suppression sécurisée des archives anterieures
        foreach (BackupInfo b in stale) BackupEngine.SecureDeleteBackup(b.Path);
        CheckEq(BackupEngine.BackupsBefore(bdir, staleLimit).Count, 0, "RGPD : plus aucune archive anterieure après purge");
        // sauvegarde propre post-effacement : elle ne doit pas etre comptee
        // (attente d'une seconde pleine : son horodatage est posterieur a l'effacement)
        System.Threading.Thread.Sleep(1200);
        string postPath = BackupEngine.CreatePostEraseBackup(bdir);
        Check(File.Exists(postPath), "RGPD : sauvegarde post-effacement créée");
        CheckEq(BackupEngine.BackupsBefore(bdir, eraseUtc).Count, 0, "RGPD : la sauvegarde post-effacement n'est pas anterieure");
        // et elle ne contient pas le dossier : decodage de l'archive interne
        byte[] postCipher = File.ReadAllBytes(postPath);
        byte[] postPlain;
        Check(AesBox.TryDecrypt(Vault.MasterKey, postCipher, out postPlain), "RGPD : archive post-effacement dechiffrable");
        Dictionary<string, byte[]> postEntries = BackupEngine.ReadArchive(postPlain);
        Check(postEntries.ContainsKey("data"), "RGPD : archive post-effacement complete");
        byte[] postContainer;
        Check(AesBox.TryDecrypt(Vault.MasterKey, postEntries["data"], out postContainer), "RGPD : conteneur de l'archive post-effacement dechiffrable");
        string postJson = Encoding.UTF8.GetString(postContainer);
        Check(!postJson.Contains("Meyer") && !postJson.Contains("2900314123457"), "RGPD : archive post-effacement sans le dossier");
        // purge finale pour ne pas laisser d'archives contenant le dossier
        BackupEngine.SecureDeleteBackup(postPath);
    }

    static void TestAuditChain()
    {
        string dir = SetupDir("audit");
        Vault.CreateNew(dir);
        Store.DataDir = dir;
        Store.Data = new AppData();
        Store.CurrentUser = Admin();
        Store.Save();

        for (int i = 0; i < 5; i++) Store.Audit("test.evt" + i, "cabinet", "e" + i, "Evenement " + i);
        Store.Save();

        int broken;
        Check(Store.VerifyAuditChain(out broken), "Audit : chaine vérifiée");
        Check(Store.Data.Audit.Count >= 5, "Audit : entrees presentent");
        AuditEntry e1 = Store.Data.Audit[1];
        Check(e1.PrevHash == Store.Data.Audit[0].Hash, "Audit : chaque entree refere la précédente");

        // falsification detectee
        Store.Data.Audit[2].Summary = "FALSIFIE";
        bool intact = Store.VerifyAuditChain(out broken);
        Check(!intact && broken == Store.Data.Audit[2].Seq, "Audit : falsification detectee a la bonne entree");
        Store.Data.Audit[2].Summary = "Evenement 2";

        // suppression d'une entree du milieu detectee
        AuditEntry removed = Store.Data.Audit[1];
        Store.Data.Audit.RemoveAt(1);
        intact = Store.VerifyAuditChain(out broken);
        Check(!intact, "Audit : suppression d'une entree detectee");
        Store.Data.Audit.Insert(1, removed);
        Check(Store.VerifyAuditChain(out broken), "Audit : chaine reverifiee après restauration");
    }

    static void TestBackupRestore()
    {
        string dir = SetupDir("backup");
        Vault.CreateNew(dir);
        Store.DataDir = dir;
        Store.Data = new AppData();
        Store.CurrentUser = Admin();
        Store.Data.Settings.RaisonSociale = "Cabinet Sauvegarde";
        Patient p = new Patient();
        p.Nom = "Petit"; p.Prenom = "Jacques";
        Store.SavePatient(p);
        Store.SaveFile(p.Id, "document", "a.txt", null, Encoding.UTF8.GetBytes("contenu sauvegarde"));
        Store.Save();

        string bdir = Path.Combine(dir, "backups");
        for (int i = 0; i < 10; i++) BackupEngine.CreateBackup(bdir, "daily");
        BackupEngine.Rotate(bdir);
        List<BackupInfo> backups = BackupEngine.ListBackups(bdir);
        CheckEq(backups.FindAll(b => b.Kind == "daily").Count, 7, "Sauvegarde : rotation limite a 7 quotidiennes");
        string path = backups[0].Path;   // la plus recente
        Check(File.Exists(path), "Sauvegarde : archive chiffrée créée");
        byte[] raw = File.ReadAllBytes(path);
        Check(raw[0] == 'T' && raw[1] == 'V' && raw[2] == '1', "Sauvegarde : chiffrée avec la cle du coffre");

        // modification puis restauration
        Patient p2 = new Patient();
        p2.Nom = "Nouveau"; p2.Prenom = "Après";
        Store.SavePatient(p2);
        Store.Data.Patients[0].Nom = "MODIFIE";
        Store.Save();
        CheckEq(Store.Data.Patients.Count, 2, "Sauvegarde : 2 dossiers avant restauration");

        BackupEngine.Restore(path);

        // relecture du conteneur restaure
        Store.Data = new AppData();
        Store.Load();
        CheckEq(Store.Data.Patients.Count, 1, "Restauration : conteneur restaure exactement");
        Check(Store.Data.Patients[0].Nom == "Petit", "Restauration : nom restaure");
        byte[] fileBack = Store.ReadFileBytes(Store.Data.Files[0]);
        Check(fileBack != null && Encoding.UTF8.GetString(fileBack) == "contenu sauvegarde", "Restauration : fichier chiffre restaure et lisible");

        // archive alteree refusee
        byte[] tampered = (byte[])File.ReadAllBytes(path).Clone();
        tampered[40] ^= 0xFF;
        File.WriteAllBytes(path + ".bad", tampered);
        bool refused = false;
        try { BackupEngine.Restore(path + ".bad"); } catch (Exception ex) { refused = ex.Message.Length > 0; }
        Check(refused, "Restauration : archive alteree refusee");
    }

    static void TestNasLock()
    {
        string dir = SetupDir("nas");
        Directory.CreateDirectory(dir);

        // verrou d'un autre poste, battement de coeur recent => lecture seule
        LockInfo other = new LockInfo();
        other.Machine = "AUTRE-POSTE";
        other.User = "Dr Autre";
        other.Pid = 1234;
        other.HeartbeatUtc = DateTime.UtcNow.AddSeconds(-10);
        File.WriteAllText(Path.Combine(dir, "writer.lock"), other.ToJson(), Encoding.UTF8);
        NasLock.IsWriter = false;
        string reason;
        bool acquired = NasLock.Acquire(out reason);
        Check(!acquired, "NAS : poste distant titulaire => acquisition refusee");
        Check(reason.Contains("AUTRE-POSTE"), "NAS : message indique le poste titulaire");

        // verrou orphelin (battement vieux de 10 minutes) => repris
        other.HeartbeatUtc = DateTime.UtcNow.AddMinutes(-10);
        File.WriteAllText(Path.Combine(dir, "writer.lock"), other.ToJson(), Encoding.UTF8);
        acquired = NasLock.Acquire(out reason);
        Check(acquired, "NAS : verrou orphelin repris");
        NasLock.Release();
        Check(!File.Exists(Path.Combine(dir, "writer.lock")), "NAS : verrou libere a la fermeture");

        // meme poste : reprise immédiate
        other.Machine = Environment.MachineName;
        other.HeartbeatUtc = DateTime.UtcNow;
        File.WriteAllText(Path.Combine(dir, "writer.lock"), other.ToJson(), Encoding.UTF8);
        acquired = NasLock.Acquire(out reason);
        Check(acquired, "NAS : reprise par le meme poste");
        NasLock.Release();
    }

    static void TestLicense()
    {
        string dir = SetupDir("license");
        Vault.CreateNew(dir);
        Store.DataDir = dir;
        Store.Data = new AppData();
        Store.Save();
        Boot.RootDir = Path.Combine(dir, "bootroot");
        Directory.CreateDirectory(Boot.RootDir);

        // paire de cles de test (jamais la vraie cle privee)
        string pubXml, privXml;
        using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider(2048))
        {
            privXml = rsa.ToXmlString(true);
            pubXml = rsa.ToXmlString(false);
        }

        // la cle publique integree au logiciel est un RSA valide
        using (RSACryptoServiceProvider check = new RSACryptoServiceProvider())
        {
            bool ok = true;
            try { check.FromXmlString(LicenseCrypto.PublicKeyXml); } catch { ok = false; }
            Check(ok, "Licence : cle publique integree analysable");
        }

        string licensePath = Path.Combine(dir, LicenseState.LicenseFileName);
        string future = DateTime.Now.AddDays(90).ToString("yyyy-MM-dd");

        // valide
        File.WriteAllText(licensePath, SignLicense(privXml, "Cabinet Valide", future));
        LicenseState.Evaluate(pubXml);
        CheckEq(LicenseState.Mode, "licensed", "Licence valide acceptee");
        Check(!LicenseState.ReadOnly, "Licence valide : ecriture permise");
        CheckEq(LicenseState.Current.Cabinet, "Cabinet Valide", "Licence valide : cabinet lu");

        // expiree depuis 5 jours => delai de courtoisie
        File.WriteAllText(licensePath, SignLicense(privXml, "Cabinet Expiré", DateTime.Now.AddDays(-5).ToString("yyyy-MM-dd")));
        LicenseState.Evaluate(pubXml);
        CheckEq(LicenseState.Mode, "grace", "Licence expiree : delai de courtoisie");
        Check(!LicenseState.ReadOnly, "Licence expiree : ecriture permise pendant le delai");
        Check(LicenseState.DaysLeft >= 9 && LicenseState.DaysLeft <= 11, "Licence expiree : ~10 jours de courtoisie restants");

        // expiree depuis 40 jours => lecture seule, jamais de verrouillage
        File.WriteAllText(licensePath, SignLicense(privXml, "Cabinet Perime", DateTime.Now.AddDays(-40).ToString("yyyy-MM-dd")));
        LicenseState.Evaluate(pubXml);
        CheckEq(LicenseState.Mode, "readonly", "Licence perimee : mode lecture seule");
        Check(LicenseState.ReadOnly, "Licence perimee : ecriture bloquee");

        // falsifiee => ignoree (retour au mode essai)
        File.Delete(licensePath);
        Store.Data.Settings.TrialStartedAt = DateTime.Now.AddDays(-3).ToString("yyyy-MM-dd");
        LicenseState.Evaluate(pubXml);
        CheckEq(LicenseState.Mode, "trial", "Sans licence : essai en cours");
        Check(LicenseState.DaysLeft >= 10 && LicenseState.DaysLeft <= 12, "Essai : jours restants coherents");

        string tampered = SignLicense(privXml, "Cabinet Falsifie", future);
        tampered = tampered.Substring(0, tampered.Length - 4) + "AAAA";
        File.WriteAllText(licensePath, tampered);
        LicenseState.Evaluate(pubXml);
        Check(LicenseState.Mode != "licensed" && LicenseState.Mode != "grace", "Licence falsifiee refusee");

        // essai depasse => lecture seule (mais données et export accessibles)
        File.Delete(licensePath);
        Store.Data.Settings.TrialStartedAt = DateTime.Now.AddDays(-20).ToString("yyyy-MM-dd");
        LicenseState.Evaluate(pubXml);
        CheckEq(LicenseState.Mode, "readonly", "Essai depasse : lecture seule, jamais de blocage");

        // contenu dechiffre par le biais du verificateur a cle explicite
        LicenseInfo info = LicenseCrypto.ParseAndVerify(SignLicense(privXml, "Cle explicite", future), pubXml);
        Check(info != null && info.Cabinet == "Cle explicite", "Licence : vérification avec cle explicite");
        Check(LicenseCrypto.ParseAndVerify("n'importe quoi", pubXml) == null, "Licence : contenu refuse");

        LicenseState.ReadOnly = false;
        Store.Data.Settings.TrialStartedAt = "";
    }

    static string SignLicense(string privXml, string cabinet, string expiry)
    {
        string payloadJson = "{\"LicenseId\":\"test\",\"Cabinet\":\"" + cabinet + "\",\"Plan\":\"standard\",\"Expiry\":\"" + expiry + "\",\"IssuedAt\":\"2024-01-01T00:00:00Z\"}";
        byte[] payload = Encoding.UTF8.GetBytes(payloadJson);
        byte[] sig;
        using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider())
        {
            rsa.FromXmlString(privXml);
            sig = rsa.SignData(payload, new SHA256CryptoServiceProvider());
        }
        return "TOOTHVIBE-LICENSE-1" + "\n" + Convert.ToBase64String(payload) + "\n" + Convert.ToBase64String(sig);
    }

    static void TestQuoteMath()
    {
        double ht, tva, ttc;
        List<QuoteLine> lines = new List<QuoteLine>();
        lines.Add(new QuoteLine { Libelle = "Couronne céramo-métallique 26", Qte = 1, PrixUnitaireHt = 580, TvaTaux = -1 });
        QuoteMath.Compute(lines, false, 20.0, out ht, out tva, out ttc);
        CheckEq(ht, 580.0, "QuoteMath franchise HT=580");
        CheckEq(tva, 0.0, "QuoteMath franchise TVA=0");
        CheckEq(ttc, 580.0, "QuoteMath franchise TTC=580");

        lines = new List<QuoteLine>();
        lines.Add(new QuoteLine { Libelle = "Detartrage", Qte = 2, PrixUnitaireHt = 57.35, TvaTaux = 20 });
        lines.Add(new QuoteLine { Libelle = "Composite", Qte = 1, PrixUnitaireHt = 76.90, TvaTaux = -1 });
        QuoteMath.Compute(lines, true, 20.0, out ht, out tva, out ttc);
        CheckEq(ht, 191.60, "QuoteMath TVA HT=191.60");
        CheckEq(tva, 38.32, "QuoteMath TVA montant=38.32");
        CheckEq(ttc, 229.92, "QuoteMath TVA TTC=229.92");
        CheckEq(QuoteMath.Round2(2.675), 2.68, "QuoteMath Round2(2.675)=2.68 (AwayFromZero)");

        lines = new List<QuoteLine>();
        lines.Add(new QuoteLine { Libelle = "X", Qte = -3, PrixUnitaireHt = 10, TvaTaux = 0 });
        QuoteMath.Compute(lines, true, 20.0, out ht, out tva, out ttc);
        CheckEq(ht, 0.0, "QuoteMath qte negative -> HT=0");

        // numéro de devis
        string dir = SetupDir("quotes");
        Vault.CreateNew(dir);
        Store.DataDir = dir;
        Store.Data = new AppData();
        Store.CurrentUser = Admin();
        Store.Save();
        string n1 = Store.NextQuoteNumber();
        string n2 = Store.NextQuoteNumber();
        Check(n1.StartsWith("DV-" + DateTime.Now.Year + "-00001"), "Devis : premier numéro " + n1);
        Check(n2.EndsWith("00002"), "Devis : numérotation incrementee");
    }

    static void TestPseudonymizer()
    {
        Patient p = new Patient();
        p.Nom = "Lefevre";
        p.Prenom = "Amandine";
        p.DateNaissance = "12/04/1978";
        p.NumeroDossier = "D-2024-0001";
        p.Telephone = "06 12 34 56 78";
        p.Email = "amandine.lefevre@example.fr";
        p.Adresse = "3 rue des Lilas, Lyon";
        p.NumeroSecu = "2780412138461";

        string t = "Patient Amandine Lefevre nee le 12/04/1978 (D-2024-0001), tel 06 12 34 56 78, mail amandine.lefevre@example.fr, NIR 2780412138461.";
        string r = Pseudonymizer.Pseudonymize(t, p);
        Check(r.IndexOf("Lefevre", StringComparison.OrdinalIgnoreCase) < 0, "Pseudo nom absent");
        Check(r.IndexOf("Amandine", StringComparison.OrdinalIgnoreCase) < 0, "Pseudo prenom absent");
        Check(r.IndexOf("12/04/1978") < 0, "Pseudo date naissance absente");
        Check(r.IndexOf("D-2024-0001") < 0, "Pseudo dossier absent");
        Check(r.IndexOf("06 12 34 56 78") < 0, "Pseudo tel avec espaces absent");
        Check(r.IndexOf("amandine.lefevre@example.fr", StringComparison.OrdinalIgnoreCase) < 0, "Pseudo email absent");
        Check(r.IndexOf("2780412138461") < 0, "Pseudo NIR litteral absent");
        Check(r.Contains("[PATIENT_A]") && r.Contains("[DN_A]") && r.Contains("[DOSSIER_A]") && r.Contains("[TEL_A]"), "Pseudo jetons presents");

        // NIR generic sans litteral stocke
        string t2 = "Sécurité sociale : 1510267134567 ( autre patient )";
        string r2 = Pseudonymizer.Pseudonymize(t2, p);
        Check(r2.Contains("[NIR_A]"), "Pseudo NIR motif générique remplace");

        // accent
        p.Nom = "Lef\u00e8vre";
        string r3 = Pseudonymizer.Pseudonymize("Mme LEFEVRE téléphone 0612345678", p);
        Check(r3.IndexOf("LEFEVRE", StringComparison.OrdinalIgnoreCase) < 0, "Pseudo nom accentue remplace");
        Check(r3.IndexOf("0612345678") < 0, "Pseudo tel sans espaces remplace");

        string neutral = "Carie sur 16 face occlusale";
        CheckEq(Pseudonymizer.Pseudonymize(neutral, p), neutral, "Pseudo texte neutre intact");
        CheckEq(Pseudonymizer.Pseudonymize("abc", null), "abc", "Pseudo patient null intact");
    }

    static void TestFdi()
    {
        Check(Fdi.Valid(16) && Fdi.Valid(21) && Fdi.Valid(36) && Fdi.Valid(48), "FDI dents permanentes valides");
        Check(Fdi.Valid(54) && Fdi.Valid(75) && Fdi.Valid(61), "FDI dents temporaires valides");
        Check(!Fdi.Valid(99) && !Fdi.Valid(0) && !Fdi.Valid(29) && !Fdi.Valid(66), "FDI valeurs invalides rejetees");
        Check(Fdi.IsTemp(54) && !Fdi.IsTemp(46), "FDI temporaire vs permanente");
        Check(Fdi.IsUpper(21) && !Fdi.IsUpper(31), "FDI haut vs bas");
        CheckEq(Fdi.ToothName(16), "1re molaire", "FDI nom 16");
        CheckEq(Fdi.ToothName(54), "1re molaire temporaire", "FDI nom 54");
        CheckEq(Fdi.Surfaces(11)[1], "I", "FDI surfaces 11 -> I");
        CheckEq(Fdi.Surfaces(16)[1], "O", "FDI surfaces 16 -> O");
    }

    static void TestZipPdf()
    {
        string zipPath = Path.Combine(_root, "export.zip");
        using (ZipWriter zip = new ZipWriter(zipPath))
        {
            zip.Add("dossier.json", Encoding.UTF8.GetBytes("{\"ok\":true}"));
            zip.Add("resume.pdf", new byte[] { 0x25, 0x50, 0x46, 0x42 });
            zip.Add("fichiers/scan.stl", new byte[] { 9, 8, 7, 6, 5 });
        }
        Check(File.Exists(zipPath) && new FileInfo(zipPath).Length > 200, "ZIP : archive créée");
        Dictionary<string, byte[]> entries = ZipReader.ReadAll(zipPath);
        CheckEq(entries.Count, 3, "ZIP : 3 entrees relues");
        CheckEq(Encoding.UTF8.GetString(entries["dossier.json"]), "{\"ok\":true}", "ZIP : contenu dossier.json");
        CheckEq(entries["fichiers/scan.stl"].Length, 5, "ZIP : fichier binaire intact");

        // CRC invalide detecte (octet altere dans la zone de données de la 1re entree)
        byte[] zipBytes = File.ReadAllBytes(zipPath);
        zipBytes[45] ^= 0xFF;
        File.WriteAllBytes(zipPath + ".bad", zipBytes);
        bool crcCaught = false;
        try { ZipReader.ReadAll(zipPath + ".bad"); } catch (Exception ex) { crcCaught = ex.Message.Contains("CRC"); }
        Check(crcCaught, "ZIP : CRC invalide detecte");

        // PDF de résumé de dossier
        string dir = SetupDir("pdf");
        Vault.CreateNew(dir);
        Store.DataDir = dir;
        Store.Data = new AppData();
        Store.CurrentUser = Admin();
        Store.Data.Settings.RaisonSociale = "Cabinet PDF";
        Patient p = new Patient();
        p.Id = "pdf-p"; p.Nom = "Durand"; p.Prenom = "Yves"; p.NumeroDossier = "2024-0042";
        p.DateNaissance = "1985-06-15"; p.Allergies = "Penicilline";
        Store.Data.Patients.Add(p);
        Acte a = new Acte(); a.PatientId = p.Id; a.Libelle = "Detartrage"; a.Date = "2024-03-01"; a.Praticien = "Dr T";
        Store.Data.Actes.Add(a);
        for (int i = 0; i < 120; i++)
        {
            Acte filler = new Acte();
            filler.PatientId = p.Id; filler.Libelle = "Acte " + i; filler.Date = "2024-03-02"; filler.Praticien = "Dr T";
            Store.Data.Actes.Add(filler);
        }
        byte[] pdf = PatientPdf.Summarize(p);
        string pdfText = Encoding.GetEncoding(1252).GetString(pdf);
        Check(pdfText.StartsWith("%PDF-1.4"), "PDF : en-tete valide");
        Check(pdfText.Contains("%%EOF"), "PDF : fin de document presente");
        Check(pdfText.Contains("Durand"), "PDF : patient present");
        Check(pdfText.Trim().Length > 3000, "PDF : multi-pages généré (" + pdf.Length + " octets)");
    }

    static void TestThrottle()
    {
        CheckEq(Auth.ThrottleSeconds(0), 0, "Throttle : 0 échec -> pas de delai");
        CheckEq(Auth.ThrottleSeconds(4), 0, "Throttle : 4 échecs -> pas de delai");
        CheckEq(Auth.ThrottleSeconds(5), 2, "Throttle : 5e échec -> 2 s");
        CheckEq(Auth.ThrottleSeconds(6), 4, "Throttle : 6e échec -> 4 s");
        CheckEq(Auth.ThrottleSeconds(8), 16, "Throttle : 8e échec -> 16 s");
        CheckEq(Auth.ThrottleSeconds(30), 300, "Throttle : plafond 300 s");

        // mot de passe : mauvaises tentatives ne deverrouillent jamais
        string hash = Store.HashPassword("Ouverture2024");
        string upgraded;
        Check(!Store.CheckPasswordUpgrade("", hash, out upgraded) && upgraded == null, "Verrou : mot de passe vide refuse");
        Check(!Store.CheckPasswordUpgrade("Ouverture202", hash, out upgraded) && upgraded == null, "Verrou : mot de passe tronque refuse");
        Check(!Store.CheckPasswordUpgrade("OUVERTURE2024", hash, out upgraded), "Verrou : casse differente refusee (comparaison binaire)");
    }

    static void TestFilesStore()
    {
        string dir = SetupDir("files");
        Vault.CreateNew(dir);
        Store.DataDir = dir;
        Store.Data = new AppData();
        Store.CurrentUser = Admin();
        Store.Save();

        byte[] content = Encoding.UTF8.GetBytes("radiographie bidon - données binaires 0123456789");
        PFile f = Store.SaveFile("pat-1", "imaging", "radio.dcm", null, content);
        string path = Store.FilePath(f);
        byte[] onDisk = File.ReadAllBytes(path);
        Check(onDisk.Length > 3 && onDisk[0] == 'T' && onDisk[1] == 'V' && onDisk[2] == '1', "Fichiers : chiffres au repos (magic TV1)");
        string diskText = Encoding.UTF8.GetString(onDisk);
        Check(!diskText.Contains("radiographie"), "Fichiers : contenu illisible sans la cle");

        byte[] read = Store.ReadFileBytes(f);
        Check(read != null && EqualsBytes(read, content), "Fichiers : lecture dechiffree identique");
        CheckEq(f.SizeBytes, (long)content.Length, "Fichiers : taille d'origine conservée");

        string tmp = Store.MaterializeFile(f);
        Check(File.Exists(tmp) && EqualsBytes(File.ReadAllBytes(tmp), content), "Fichiers : copie temporaire dechiffree");
        Check(tmp.StartsWith(Store.TempDir, StringComparison.OrdinalIgnoreCase), "Fichiers : temporaire dans le repertoire prive (pas le dossier temp systeme)");
        Store.CleanupTempFiles();
        Check(!File.Exists(tmp), "Fichiers : temporaires supprimes au menage");

        // restes d'un plantage : le balayage du repertoire prive les efface
        string tmp2 = Store.MaterializeFile(f);
        Check(File.Exists(tmp2), "Fichiers : nouveau temporaire materialise");
        Store.SweepTempDir();
        Check(!File.Exists(tmp2), "Fichiers : balayage du repertoire prive (restes de plantage effaces)");

        Store.DeleteFile(f);
        Check(!File.Exists(path) && Store.Data.Files.Count == 0, "Fichiers : suppression sécurisée (disque + metadonnees)");
        CheckEq(Store.SweepOrphanFiles().Count, 0, "Fichiers : aucun orphelin après suppression");
    }

    // ------------------------------------------------------------------
    // Sauvegardes planifiees : quotidienne + hebdomadaire le lundi +
    // mensuelle le 1er du mois (2024-01-01 = lundi ET 1er du mois).
    // ------------------------------------------------------------------
    static void TestBackupSchedule()
    {
        string dir = SetupDir("schedule");
        Vault.CreateNew(dir);
        Store.DataDir = dir;
        Store.Data = new AppData();
        Store.CurrentUser = Admin();
        Store.Save();

        DateTime monday1st = new DateTime(2024, 1, 1);
        DateTime tuesday = new DateTime(2024, 1, 2);

        Check(BackupEngine.ShouldRun("daily", tuesday, ""), "Planning : quotidienne due chaque jour");
        Check(!BackupEngine.ShouldRun("daily", tuesday, tuesday.ToString("yyyy-MM-dd")), "Planning : quotidienne déjà faite ce jour");
        Check(BackupEngine.ShouldRun("weekly", monday1st, ""), "Planning : hebdomadaire due le lundi");
        Check(!BackupEngine.ShouldRun("weekly", tuesday, ""), "Planning : hebdomadaire refusee un mardi");
        Check(!BackupEngine.ShouldRun("weekly", monday1st, monday1st.ToString("yyyy-MM-dd")), "Planning : hebdomadaire déjà faite cette semaine");
        Check(BackupEngine.ShouldRun("monthly", monday1st, ""), "Planning : mensuelle due le 1er du mois");
        DateTime day2 = new DateTime(2024, 1, 2);
        Check(!BackupEngine.ShouldRun("monthly", day2, ""), "Planning : mensuelle refusee le 2 du mois");

        // un lundi 1er : les trois archives sont creees d'un coup
        Store.Data.Settings.BackupFolder = "";
        BackupEngine.MaybeScheduled(monday1st);
        List<BackupInfo> after = BackupEngine.ListBackups(BackupEngine.TargetFolder());
        CheckEq(after.FindAll(b => b.Kind == "daily").Count, 1, "Planning : quotidienne créée");
        CheckEq(after.FindAll(b => b.Kind == "weekly").Count, 1, "Planning : hebdomadaire créée le lundi");
        CheckEq(after.FindAll(b => b.Kind == "monthly").Count, 1, "Planning : mensuelle créée le 1er");
        CheckEq(Store.Data.Settings.LastDailyBackup, "2024-01-01", "Planning : date quotidienne gravee");
        CheckEq(Store.Data.Settings.LastWeeklyBackup, "2024-01-01", "Planning : date hebdo gravee");
        CheckEq(Store.Data.Settings.LastMonthlyBackup, "2024-01-01", "Planning : date mensuelle gravee");

        // rappel le meme jour : rien de nouveau
        BackupEngine.MaybeScheduled(monday1st);
        CheckEq(BackupEngine.ListBackups(BackupEngine.TargetFolder()).Count, after.Count, "Planning : pas de doublon le meme jour");

        // un mardi suivant : quotidienne nouvelle, pas d'hebdo ni de mensuelle
        BackupEngine.MaybeScheduled(tuesday);
        List<BackupInfo> next = BackupEngine.ListBackups(BackupEngine.TargetFolder());
        CheckEq(next.FindAll(b => b.Kind == "daily").Count, 2, "Planning : nouvelle quotidienne le lendemain");
        CheckEq(next.FindAll(b => b.Kind == "weekly").Count, 1, "Planning : pas de nouvelle hebdo un mardi");
        CheckEq(next.FindAll(b => b.Kind == "monthly").Count, 1, "Planning : pas de nouvelle mensuelle le 2");
    }

    // ------------------------------------------------------------------
    // Coupure NAS/disque en cours de session : bascule en lecture seule
    // avec message, jamais de perte silencieuse.
    // ------------------------------------------------------------------
    static void TestWriteFailure()
    {
        string dir = SetupDir("writefail");
        Vault.CreateNew(dir);
        Store.DataDir = dir;
        Store.Data = new AppData();
        Store.CurrentUser = Admin();
        Store.Save();
        Check(!Store.WritesBlocked, "Coupure : ecriture normale au depart");

        // le dossier de données devient inaccessbile (lecteur inexistant)
        string ghostDir = "Q:\\\\ToothVibe-manquant";
        Store.DataDir = ghostDir;
        Store.Save();
        Check(Store.WritesBlocked, "Coupure : bascule en lecture seule après échec d'ecriture");
        Check(Store.WritesBlockedReason.Length > 0, "Coupure : raison renseignée");
        Check(Store.UiAlerts.Count > 0, "Coupure : message affiche a l'utilisateur");
        bool denied = false;
        try { Patient p = new Patient(); p.Nom = "X"; Store.SavePatient(p); }
        catch (Exception ex) { denied = ex.Message.Contains("verrouille") || ex.Message.Contains("lecture seule"); }
        Check(denied, "Coupure : toute ecriture ulterieure refusee");

        // retour a la normale (le dossier redevient accessible)
        Store.DataDir = dir;
        Store.WritesBlocked = false;
        Store.WritesBlockedReason = "";
        Patient ok = new Patient(); ok.Nom = "Retour";
        Store.SavePatient(ok);
        CheckEq(Store.Data.Patients.Find(x => x.Nom == "Retour").Nom, "Retour", "Coupure : ecriture restauree après retour du dossier");
    }

    // ------------------------------------------------------------------
    // Ouverture externe : seulement http(s), mailto (support) et
    // extensions en liste blanche. Aucun executable ni script.
    // ------------------------------------------------------------------
    static void TestShellWhitelist()
    {
        Check(Shell.IsAllowed("https://example.fr/manifest.json"), "Shell : https autorise");
        Check(Shell.IsAllowed("http://example.fr"), "Shell : http autorise");
        Check(Shell.IsAllowed("mailto:support@example.fr?subject=aide"), "Shell : mailto autorise");
        Check(Shell.IsAllowed("C:\\ToothVibe\\resume.pdf"), "Shell : pdf autorise");
        Check(Shell.IsAllowed("C:\\ToothVibe\\radio.jpg"), "Shell : jpg autorise");
        Check(Shell.IsAllowed("C:\\ToothVibe\\scan.stl"), "Shell : stl autorise");
        Check(Shell.IsAllowed("C:\\ToothVibe\\image.dcm"), "Shell : dcm autorise");
        Check(Shell.IsAllowed("C:\\ToothVibe\\note.txt"), "Shell : txt autorise");
        Check(!Shell.IsAllowed("C:\\malware.exe"), "Shell : exe refuse");
        Check(!Shell.IsAllowed("C:\\malware.bat"), "Shell : bat refuse");
        Check(!Shell.IsAllowed("C:\\malware.cmd"), "Shell : cmd refuse");
        Check(!Shell.IsAllowed("C:\\malware.ps1"), "Shell : ps1 refuse");
        Check(!Shell.IsAllowed("C:\\malware.scr"), "Shell : scr refuse");
        Check(!Shell.IsAllowed("C:\\raccourci.lnk"), "Shell : lnk refuse");
        Check(!Shell.IsAllowed("C:\\sansextension"), "Shell : fichier sans extension refuse");
        Check(!Shell.IsAllowed("file://C:/x.pdf"), "Shell : schema file refuse");
        Check(!Shell.IsAllowed(""), "Shell : cible vide refuse");
        Check(!Shell.IsAllowed(null), "Shell : cible nulle refuse");
        bool refused = false;
        try { Shell.Open("C:\\malware.exe"); } catch (Exception ex) { refused = ex.Message.Contains("refusee"); }
        Check(refused, "Shell : Open refuse un executable avec message clair");
    }

    // ------------------------------------------------------------------
    // Premier administrateur : la logique exacte de WizardForm.Finish(),
    // sans aucune session ouverte (le bug v1.0.1 etait « Aucune session
    // ouverte. » ici). CreateInitialAdmin doit reussir, ouvrir la session
    // et ecrire l'audit ; refuse des qu'un compte existe.
    // ------------------------------------------------------------------
    static void TestInitialAdmin()
    {
        string dir = SetupDir("firstadmin");
        Vault.CreateNew(dir);
        Store.DataDir = dir;
        Store.Data = new AppData();
        Store.CurrentUser = null;   // aucune session, comme dans l'assistant

        // --- sequence exacte de Finish() ---
        Store.Data.Settings.RaisonSociale = "Cabinet Première Fois";
        Store.CreateInitialAdmin("dr@test.fr", "Dr Première", "MotDePasse123");
        Store.Audit("install.wizard", "cabinet", "", "Installation terminée - cabinet " + Store.Data.Settings.RaisonSociale);
        Store.Save();
        BackupEngine.MaybeScheduled(DateTime.Now);

        CheckEq(Store.Data.Users.Count, 1, "Premier admin : un compte créé");
        User admin = Store.Data.Users[0];
        CheckEq(admin.Role, "admin", "Premier admin : role administrateur");
        CheckEq(admin.Email, "dr@test.fr", "Premier admin : e-mail normalise");
        Check(Store.CurrentUser == admin, "Premier admin : session ouverte");
        Check(Store.CheckPassword("MotDePasse123", admin.PasswordHash), "Premier admin : mot de passe vérifié");
        Check(Store.Data.Audit.Exists(e => e.Action == "install.wizard"), "Premier admin : audit d'installation ecrit");
        int broken;
        Check(Store.VerifyAuditChain(out broken), "Premier admin : chaine d'audit intacte");
        Check(BackupEngine.ListBackups(BackupEngine.TargetFolder()).Count > 0, "Premier admin : sauvegarde planifiee créée");

        // relecture disque : tout est persiste
        Store.Data = new AppData();
        Store.Load();
        CheckEq(Store.Data.Users.Count, 1, "Premier admin : compte persiste sur disque");
        CheckEq(Store.Data.Settings.RaisonSociale, "Cabinet Première Fois", "Premier admin : cabinet persiste");

        // refuse des qu'un utilisateur existe (actif...)
        bool refused = false;
        try { Store.CreateInitialAdmin("autre@test.fr", "Autre", "MotDePasse456"); }
        catch (Exception ex) { refused = ex.Message.Contains("premier administrateur"); }
        Check(refused, "Premier admin : refuse des qu'un compte existe");
        // ... ou désactivé
        Store.Data.Users[0].Active = false;
        refused = false;
        try { Store.CreateInitialAdmin("autre@test.fr", "Autre", "MotDePasse456"); }
        catch (Exception ex) { refused = ex.Message.Contains("premier administrateur"); }
        Check(refused, "Premier admin : refuse meme si le compte existant est désactivé");
        Store.Data.Users[0].Active = true;

        // mot de passe faible refuse
        Store.Data.Users.Clear();
        Store.Save();
        bool weak = false;
        try { Store.CreateInitialAdmin("a@test.fr", "Dr A", "court1"); }
        catch (Exception ex) { weak = ex.Message.Contains("faible"); }
        Check(weak, "Premier admin : mot de passe faible refuse");
        CheckEq(Store.Data.Users.Count, 0, "Premier admin : aucun compte laisse a moitie créé");

        // CreateUser reste protege : sans session, refus (RBAC intact)
        Store.CurrentUser = null;   // l'admin initial ne compte pas ici
        bool gated = false;
        try { Store.CreateUser("x@test.fr", "X", "assistante", "MotDePasse123", ""); }
        catch (Exception ex) { gated = ex.Message.Contains("session"); }
        Check(gated, "Premier admin : CreateUser exige toujours une session");
    }

    // ------------------------------------------------------------------
    // Non-regression : l'assistant complet de bout en bout, du dossier
    // vierge jusqu'a un cabinet utilisable (cabinet, admin, sauvegarde,
    // relance, connexion, première ecriture).
    // ------------------------------------------------------------------
    static void TestWizardRegression()
    {
        // dossier vierge, comme au tout premier lancement du programme
        string dir = SetupDir("wizard");
        string passphrase = Vault.CreateNew(dir);   // Main() créé le coffre
        Store.DataDir = dir;
        Store.Data = new AppData();
        Store.CurrentUser = null;

        // étape 1 : identité du cabinet (ecritures directes, sans session)
        Store.Data.Settings.RaisonSociale = "Cabinet Sourire";
        Store.Data.Settings.Siret = "12345678901234";
        Store.Data.Settings.Email = "contact@cabinet.fr";
        Store.Data.Settings.Telephone = "01 23 45 67 89";
        Store.Data.Settings.TvaMode = "franchise";

        // étape 2 : compte administrateur (memes validations que l'assistant)
        string name = "Dr Martin", email = "dr@cabinet.fr", pw = "Radiologie2024";
        Check(Store.PasswordIssue(pw) == null, "Assistant : mot de passe accepte par les regles");

        // étape 3 : code de recuperation affiche puis Finish()
        Check(passphrase != null && passphrase.Length >= 24, "Assistant : code de recuperation généré");
        Store.CreateInitialAdmin(email, name, pw);
        Store.Audit("install.wizard", "cabinet", "", "Installation terminée - cabinet " + Store.Data.Settings.RaisonSociale);
        Store.Save();
        BackupEngine.MaybeScheduled(DateTime.Now);

        // fin de l'assistant : la session admin est ouverte, MainForm se lance
        Check(Store.CurrentUser != null && Store.CurrentUser.Role == "admin", "Assistant : session admin ouverte a la fin");

        // fermeture puis relance : rechargement depuis le disque chiffre
        Store.CurrentUser = null;
        Store.Data = new AppData();
        Store.Load();
        CheckEq(Store.Data.Users.Count, 1, "Assistant : après relance, un compte persiste");
        User u = Store.Data.Users[0];
        CheckEq(u.DisplayName, "Dr Martin", "Assistant : compte relu");

        // LoginForm : mot de passe accepte, faux mot de passe refuse
        string upgraded;
        Check(!Store.CheckPasswordUpgrade("fauxmotdepasse", u.PasswordHash, out upgraded), "Assistant : faux mot de passe refuse");
        Check(Store.CheckPasswordUpgrade(pw, u.PasswordHash, out upgraded) && upgraded == null, "Assistant : connexion reussie après relance");
        Store.CurrentUser = u;

        // le cabinet est utilisable : première ecriture patient
        Patient p = new Patient();
        p.Nom = "Premier"; p.Prenom = "Patient";
        Store.SavePatient(p);
        CheckEq(Store.Data.Patients.Count, 1, "Assistant : première fiche patient créée après l'installation");
        Check(Store.Data.Audit.Exists(e => e.Action == "patient.create"), "Assistant : evenements d'audit posterieurs enregistres");
    }

    // ------------------------------------------------------------------
    // Conteneur illisible alors que des archives existent : jamais de base
    // vide ni d'assistant ; le fichier abime est preserve, Save() refuse.
    // ------------------------------------------------------------------
    static void TestUnreadableContainer()
    {
        string dir = SetupDir("unreadable");
        Vault.CreateNew(dir);
        Store.DataDir = dir;
        Store.Data = new AppData();
        Store.CurrentUser = Admin();
        Store.Data.Settings.RaisonSociale = "Cabinet Recup";
        Patient p = new Patient();
        p.Nom = "Leroy"; p.Prenom = "Camille";
        Store.SavePatient(p);
        Store.Save();
        Store.Save();   // data.tvdb + .bak
        string bdir = Path.Combine(dir, "backups");
        BackupEngine.CreateBackup(bdir, "daily");

        // les deux fichiers deviennent illisibles
        File.WriteAllBytes(Path.Combine(dir, Store.ContainerName), new byte[] { 1, 2, 3, 4 });
        File.WriteAllBytes(Path.Combine(dir, Store.ContainerName) + ".bak", new byte[] { 5, 6, 7, 8 });
        byte[] abime = File.ReadAllBytes(Path.Combine(dir, Store.ContainerName));

        Store.Data = new AppData();
        Store.Load();
        Check(Store.UnreadableContainer, "Illisible : drapeau UnreadableContainer pose");
        Check(Store.Data.Patients.Count == 0, "Illisible : base vide en memoire (pas d'assistant possible sur des donnees fausses)");
        Check(Store.UiAlerts.Count > 0, "Illisible : message affiche");
        // le conteneur abime est preserve et JAMAIS ecrase
        byte[] stillAbime = File.ReadAllBytes(Path.Combine(dir, Store.ContainerName));
        Check(EqualsBytes(abime, stillAbime), "Illisible : conteneur abime intouché");
        string[] corrupt = Directory.GetFiles(dir, "*.corrupt-*");
        Check(corrupt.Length > 0, "Illisible : copie .corrupt-<date> conservee");
        Store.Save();
        Check(EqualsBytes(abime, File.ReadAllBytes(Path.Combine(dir, Store.ContainerName))), "Illisible : Save() refuse d'ecraser le conteneur abime");

        // restauration depuis l'archive : retour a un etat sain
        BackupEngine.Restore(BackupEngine.ListBackups(bdir)[0].Path);
        Store.Data = new AppData();
        Store.Load();
        Check(!Store.UnreadableContainer, "Restauration : drapeau retire apres restauration");
        Check(Store.Data.Patients.Exists(x => x.Nom == "Leroy"), "Restauration : donnees relues apres restauration");
    }

    // ------------------------------------------------------------------
    // Accents francais : les sources UTF-8 BOM survivent a la compilation,
    // a la serialisation JSON et au chiffrement.
    // ------------------------------------------------------------------
    static void TestFrenchAccents()
    {
        CheckEq(Labels.Sexe("F"), "Féminin", "Accents : libellé Féminin");
        CheckEq(Labels.QuoteStatus("envoye"), "Envoyé", "Accents : libellé Envoyé");
        CheckEq(Labels.Modality("retroalveolaire"), "Rétroalvéolaire", "Accents : libellé Rétroalvéolaire");
        Check(Store.ApptStatusLabel("arrive") == "arrivé" && Store.ApptStatusLabel("termine") == "terminé",
            "Accents : libellés de statut agenda accentués");

        string dir = SetupDir("accents");
        Vault.CreateNew(dir);
        Store.DataDir = dir;
        Store.Data = new AppData();
        Store.CurrentUser = Admin();
        Store.Data.Settings.RaisonSociale = "Cabinet du Docteur Éloïse Chénier";
        Store.Data.Settings.MentionsDevis = "Établi à Orléans, pièce n°3";
        Store.Save();
        Store.Data = new AppData();
        Store.Load();
        CheckEq(Store.Data.Settings.RaisonSociale, "Cabinet du Docteur Éloïse Chénier", "Accents : texte accentué relu du conteneur chiffre");
        CheckEq(Store.Data.Settings.MentionsDevis, "Établi à Orléans, pièce n°3", "Accents : mentions accentuées relues");
        byte[] raw = File.ReadAllBytes(Path.Combine(dir, Store.ContainerName));
        string rawText = Encoding.UTF8.GetString(raw);
        Check(!rawText.Contains("Éloïse"), "Accents : rien en clair dans le conteneur");

        // phrase de recuperation : 24 caracteres minimum desormais
        bool refused = false;
        try { Vault.ChangeRecoveryPassphrase(dir, "phrase-trop-courte"); }
        catch (Exception ex) { refused = ex.Message.Contains("24"); }
        Check(refused, "Accents/récup : phrase trop courte (< 24) refusée");
        Vault.ChangeRecoveryPassphrase(dir, "nouvelle-phrase-tres-longue-24");
        Vault.MasterKey = null; Vault.Unlocked = false;
        Check(Vault.UnlockWithPassphrase(dir, "nouvelle-phrase-tres-longue-24"), "Récup : phrase de 24+ acceptée");
    }

    // ------------------------------------------------------------------
    // Agenda : creation, conflits, derogation, statuts, attente, appels,
    // creneaux libres, handover, ICS, rechargement.
    // ------------------------------------------------------------------
    static User PraticienUser(string id, string name)
    {
        User u = new User();
        u.Id = id; u.Email = name.ToLowerInvariant() + "@test"; u.DisplayName = name;
        u.Role = "praticien"; u.Active = true; u.Couleur = 0x2563EB;
        u.PasswordHash = Store.HashPassword("MotDePasse123");
        return u;
    }

    static void TestAgenda()
    {
        string dir = SetupDir("agenda");
        Vault.CreateNew(dir);
        Store.DataDir = dir;
        Store.Data = new AppData();
        Store.CurrentUser = Admin();
        Store.Data.Users.Add(Store.CurrentUser);   // le compte doit exister dans le conteneur pour survivre a un rechargement
        Store.Data.Users.Add(PraticienUser("prat1", "Dr Martin"));
        Store.Data.Users.Add(PraticienUser("prat2", "Dr Noblet"));
        Store.EnsureAgendaDefaults();
        Store.Save();

        Check(Store.Data.Rooms.Count > 0, "Agenda : salles par défaut créées");
        Check(Store.Data.ApptTypes.Count >= 5, "Agenda : types de rendez-vous par défaut");
        Check(Store.Data.WorkHours.Count >= 10, "Agenda : horaires d'ouverture par défaut");
        Check(Store.Data.Closures.Exists(c => c.Libelle.Contains("jour ferie") || c.Libelle.Contains("férié")), "Agenda : jours fériés préchargés");
        DateTime paques = Holidays.Easter(DateTime.Now.Year);
        Check(Holidays.IsFrenchHoliday(paques) && Holidays.IsFrenchHoliday(paques.AddDays(1)) && !Holidays.IsFrenchHoliday(paques.AddDays(2)),
            "Agenda : Pâques et lundi de Pâques fériés, mardi non");
        Check(Holidays.IsFrenchHoliday(new DateTime(DateTime.Now.Year, 5, 1)), "Agenda : 1er mai férié");
        DateTime ascension = paques.AddDays(39);
        Check(Holidays.IsFrenchHoliday(ascension), "Agenda : Ascension (Pâques+39) fériée");
        DateTime pentecote = paques.AddDays(50);
        Check(Holidays.IsFrenchHoliday(pentecote), "Agenda : Lundi de Pentecôte férié");

        Patient p = new Patient();
        p.Nom = "Roussel"; p.Prenom = "Béatrice";
        Store.SavePatient(p);

        // rendez-vous simple
        Appointment a1 = new Appointment();
        a1.PatientId = p.Id;
        a1.PraticienId = "prat1";
        a1.RoomId = Store.Data.Rooms[0].Id;
        a1.TypeId = Store.Data.ApptTypes[0].Id;
        a1.Start = DateTime.Now.AddDays(2).ToString("yyyy-MM-dd") + "T09:00";
        a1.DurationMin = 30;
        Store.SaveAppointment(a1, false, null);
        Check(Store.Data.Appointments.Count == 1, "Agenda : rendez-vous créé");
        Check(Store.Data.Audit.Exists(e => e.Action == "appt.create"), "Agenda : audit appt.create");

        // conflit praticien : meme praticien, creneau chevauchant
        Appointment a2 = new Appointment();
        a2.PatientId = p.Id;
        a2.PraticienId = "prat1";
        a2.RoomId = Store.Data.Rooms[0].Id;
        a2.TypeId = Store.Data.ApptTypes[0].Id;
        a2.Start = DateTime.Now.AddDays(2).ToString("yyyy-MM-dd") + "T09:15";
        a2.DurationMin = 30;
        List<string> conflicts = Store.CheckApptConflicts(a2);
        Check(conflicts.Exists(c => c.Contains("praticien")), "Agenda : conflit de praticien détecté");
        bool refused = false;
        try { Store.SaveAppointment(a2, false, null); }
        catch (Exception ex) { refused = ex.Message.Contains("conflit") || ex.Message.Contains("Deplacez") || ex.Message.Contains("derogation"); }
        Check(refused, "Agenda : conflit refusé sans dérogation");
        // meme salle, autre praticien : conflit de salle
        Appointment a3 = new Appointment();
        a3.PatientId = p.Id;
        a3.PraticienId = "prat2";
        a3.RoomId = Store.Data.Rooms[0].Id;
        a3.TypeId = Store.Data.ApptTypes[0].Id;
        a3.Start = DateTime.Now.AddDays(2).ToString("yyyy-MM-dd") + "T09:15";
        a3.DurationMin = 30;
        conflicts = Store.CheckApptConflicts(a3);
        Check(conflicts.Exists(c => c.Contains("salle")), "Agenda : conflit de salle détecté");
        Check(conflicts.Exists(c => c.Contains("déjà un rendez-vous ce jour")), "Agenda : patient déjà pris ce jour-là détecté");

        // derogation : motif obligatoire, tracée
        bool noReason = false;
        try { Store.SaveAppointment(a2, true, "  "); }
        catch (Exception ex) { noReason = ex.Message.Contains("motif"); }
        Check(noReason, "Agenda : dérogation sans motif refusée");
        Store.SaveAppointment(a2, true, "patient pressé, accord verbal");
        Check(Store.Data.Appointments.Count == 2, "Agenda : dérogation crée le rendez-vous");
        Check(Store.Data.Audit.Exists(e => e.Action == "appt.override"), "Agenda : dérogation tracée");

        // hors horaires (pause déjeuner 12:30-14:00)
        Appointment lunch = new Appointment();
        lunch.PatientId = p.Id;
        lunch.PraticienId = "prat1";
        lunch.RoomId = Store.Data.Rooms[0].Id;
        lunch.TypeId = Store.Data.ApptTypes[0].Id;
        lunch.Start = DateTime.Now.AddDays(3).ToString("yyyy-MM-dd") + "T13:00";
        lunch.DurationMin = 30;
        conflicts = Store.CheckApptConflicts(lunch);
        Check(conflicts.Exists(c => c.Contains("hors des horaires")), "Agenda : hors horaires détecté");

        // jour ferie : fermeture prechargee
        Appointment holiday = new Appointment();
        holiday.PatientId = p.Id;
        holiday.PraticienId = "prat1";
        holiday.RoomId = Store.Data.Rooms[0].Id;
        holiday.TypeId = Store.Data.ApptTypes[0].Id;
        holiday.Start = new DateTime(DateTime.Now.Year, 1, 1).AddHours(10).ToString("yyyy-MM-ddTHH:mm");
        holiday.DurationMin = 30;
        conflicts = Store.CheckApptConflicts(holiday);
        Check(conflicts.Exists(c => c.Contains("Fermeture")), "Agenda : jour férié détecté comme fermeture");

        // statuts : motif obligatoire pour absent/annulé, RDV conservé
        Store.SetApptStatus(a1, "arrive", "");
        CheckEq(a1.Status, "arrive", "Agenda : statut arrivé appliqué");
        bool needReason = false;
        try { Store.SetApptStatus(a1, "absent", ""); }
        catch (Exception ex) { needReason = ex.Message.Contains("motif"); }
        Check(needReason, "Agenda : absence sans motif refusée");
        Store.SetApptStatus(a1, "absent", "ne s'est pas présenté");
        CheckEq(a1.Status, "absent", "Agenda : statut absent appliqué");
        Check(Store.Data.Appointments.Count == 2, "Agenda : les absents/annulés restent en base");
        Check(Store.Data.ApptChanges.Exists(c => c.ApptId == a1.Id && c.Field == "Status"), "Agenda : historique du changement tracé");

        // liste d'attente : proposition de creneau
        WaitingEntry w = new WaitingEntry();
        w.PatientId = p.Id;
        w.PraticienId = "prat2";
        w.DurationMin = 30;
        w.Urgent = true;
        Store.SaveWaiting(w);
        Check(Store.Data.WaitingList.Count == 1, "Agenda : entrée en liste d'attente créée");
        List<FreeSlot> slots = Store.FindFreeSlots(30, new List<string>(new string[] { "prat2" }), DateTime.Today, DateTime.Today.AddDays(7), 5);
        Check(slots.Count > 0, "Agenda : créneaux libres trouvés");
        Appointment proposed = Store.ProposeWaiting(w, slots[0]);
        CheckEq(w.Status, "conclu", "Agenda : entrée d'attente conclue");
        Check(Store.Data.Appointments.Exists(x => x.Id == proposed.Id), "Agenda : rendez-vous créé depuis l'attente");

        // fiche d'appel + tache de rappel
        CallNote n = new CallNote();
        n.PatientId = p.Id; n.ApptId = a1.Id; n.Motif = "douleur 36"; n.Douleur = true;
        n.RappelLe = DateTime.Today.AddDays(1).ToString("yyyy-MM-dd");
        Store.SaveCallNote(n);
        Store.SaveTask(new Task { Title = "Rappeler Mme Roussel", PatientId = p.Id, DueDate = n.RappelLe, Source = "agenda" });
        Check(Store.Data.CallNotes.Count == 1, "Agenda : fiche d'appel enregistrée");
        Check(Store.OpenTasks().Count == 1, "Agenda : tâche interne ouverte");

        // ICS : ni notes, ni detail de soin, mais patient et heure
        string ics = AgendaIcs.Build(Store.Data.Appointments, "Cabinet Test");
        Check(ics.StartsWith("BEGIN:VCALENDAR"), "ICS : en-tête VCALENDAR");
        Check(ics.Contains("SUMMARY:Cabinet Test"), "ICS : titre de cabinet");
        Check(ics.Contains("Roussel"), "ICS : patient présent (fichier local de l'utilisateur)");
        Check(ics.Contains("DTSTART:"), "ICS : date de début");

        // multi-poste : passation (nom du poste uniquement, rien de medical)
        Store.WriteHandoverRequest();
        Check(File.Exists(Store.HandoverPath), "Handover : demande déposée");
        string req = Store.ReadHandoverRequest();
        Check(req.Contains("machine") && req.Contains(Environment.MachineName), "Handover : nom du poste dans la demande");
        Check(!req.Contains("Roussel"), "Handover : aucune donnée patient dans la demande");
        Store.ClearHandoverRequest();
        Check(!File.Exists(Store.HandoverPath), "Handover : demande effacée");

        // rechargement : les changements distants remplacent la memoire
        DateTime stampBefore = Store.ContainerStampUtc();
        Check(stampBefore > DateTime.MinValue, "Multi-poste : horodatage du conteneur lisible");
        Store.Data.Patients[0].Nom = "MODIFIE_LOCAL";
        Check(Store.ReloadFromDisk(), "Multi-poste : rechargement réussi");
        Check(Store.Data.Patients[0].Nom == "Roussel", "Multi-poste : modifications locales écrasées par le disque");
        Check(Store.CurrentUser != null, "Multi-poste : session conservée au rechargement");
        int broken;
        Check(Store.VerifyAuditChain(out broken), "Agenda : chaîne d'audit intacte après tous ces événements");
    }

    static void TestAgendaRbacAndSeries()
    {
        string dir = SetupDir("agendarbac");
        Vault.CreateNew(dir);
        Store.DataDir = dir;
        Store.Data = new AppData();
        Store.CurrentUser = Admin();
        Store.Data.Users.Add(PraticienUser("prat1", "Dr Martin"));
        Store.Data.Users.Add(PraticienUser("prat2", "Dr Noblet"));
        User assist = new User();
        assist.Id = "assist1"; assist.Email = "a@t"; assist.DisplayName = "Léa Assistante"; assist.Role = "assistante"; assist.Active = true;
        Store.Data.Users.Add(assist);
        Store.EnsureAgendaDefaults();
        Store.Save();

        Patient p = new Patient();
        p.Nom = "Vidal"; p.Prenom = "Hugo";
        Store.SavePatient(p);

        // matrice RBAC agenda
        Check(Store.RoleCan("assistante", "agenda.write") && Store.RoleCan("praticien", "agenda.write") && Store.RoleCan("admin", "agenda.write"), "RBAC agenda : agenda.write pour les trois rôles");
        Check(Store.RoleCan("praticien", "agenda.override") && !Store.RoleCan("assistante", "agenda.override"), "RBAC agenda : dérogation admin/praticien seulement");
        Check(Store.RoleCan("praticien", "agenda.config") && !Store.RoleCan("assistante", "agenda.config"), "RBAC agenda : config admin/praticien seulement");
        Check(!Store.RoleCan("assistante", "stats.read"), "RBAC agenda : stats.read refusé à l'assistante");

        // assistante restreinte : hors perimetre refuse
        Store.CurrentUser = assist;
        assist.AgendaScope = new List<string>(new string[] { "prat1" });
        Appointment mine = new Appointment();
        mine.PatientId = p.Id; mine.PraticienId = "prat1"; mine.RoomId = Store.Data.Rooms[0].Id;
        mine.TypeId = Store.Data.ApptTypes[0].Id;
        mine.Start = DateTime.Now.AddDays(1).ToString("yyyy-MM-dd") + "T10:00";
        mine.DurationMin = 30;
        bool okMine = true;
        try { Store.SaveAppointment(mine, false, null); } catch { okMine = false; }
        Check(okMine, "RBAC agenda : assistante écrit dans son périmètre");
        Appointment other = new Appointment();
        other.PatientId = p.Id; other.PraticienId = "prat2"; other.RoomId = Store.Data.Rooms[0].Id;
        other.TypeId = Store.Data.ApptTypes[0].Id;
        other.Start = DateTime.Now.AddDays(1).ToString("yyyy-MM-dd") + "T11:00";
        other.DurationMin = 30;
        bool scopeRefused = false;
        try { Store.SaveAppointment(other, false, null); }
        catch (Exception ex) { scopeRefused = ex.Message.Contains("périmètre"); }
        Check(scopeRefused, "RBAC agenda : assistante hors périmètre refusée (couche données)");

        // praticien : ne modifie pas l'agenda d'un confrere (reglage admin defaut)
        Store.CurrentUser = Store.Data.Users.Find(u => u.Id == "prat1");
        bool crossRefused = false;
        try { Store.SaveAppointment(mine, false, null); }   // RDV de prat1 modifié par prat1 : OK
        catch { }
        Appointment prat2Appt = new Appointment();
        prat2Appt.PatientId = p.Id; prat2Appt.PraticienId = "prat2"; prat2Appt.RoomId = Store.Data.Rooms[0].Id;
        prat2Appt.TypeId = Store.Data.ApptTypes[0].Id;
        prat2Appt.Start = DateTime.Now.AddDays(1).ToString("yyyy-MM-dd") + "T15:00";
        prat2Appt.DurationMin = 30;
        Store.CurrentUser = Store.Data.Users.Find(u => u.Id == "prat1");
        try { Store.SaveAppointment(prat2Appt, false, null); }
        catch (Exception ex) { crossRefused = ex.Message.Contains("confrère") || ex.Message.Contains("autre praticien"); }
        Check(crossRefused, "RBAC agenda : praticien ne modifie pas l'agenda d'un confrère");
        Store.Data.Settings.AgendaPraticienCrossEdit = true;
        bool crossNow = true;
        try { Store.SaveAppointment(prat2Appt, true, "reglage autorisé par l'admin"); }
        catch { crossNow = false; }
        Check(crossNow, "RBAC agenda : réglage admin autorise l'écriture croisée");

        // lecture seule de licence : aucune écriture agenda
        Store.CurrentUser = Admin();
        LicenseState.ReadOnly = true;
        bool roRefused = false;
        Appointment roAppt = new Appointment();
        roAppt.PatientId = p.Id; roAppt.PraticienId = "prat1"; roAppt.RoomId = Store.Data.Rooms[0].Id;
        roAppt.TypeId = Store.Data.ApptTypes[0].Id;
        roAppt.Start = DateTime.Now.AddDays(2).ToString("yyyy-MM-dd") + "T08:00";
        roAppt.DurationMin = 30;
        try { Store.SaveAppointment(roAppt, false, null); }
        catch (Exception ex) { roRefused = ex.Message.Contains("lecture seule"); }
        Check(roRefused, "RBAC agenda : licence expirée = aucune écriture agenda (couche données)");
        LicenseState.ReadOnly = false;

        // serie : tous les 6 mois x 4, modifiee "toutes les suivantes"
        Store.CurrentUser = Admin();
        Appointment first = new Appointment();
        first.PatientId = p.Id; first.PraticienId = "prat1"; first.RoomId = Store.Data.Rooms[0].Id;
        first.TypeId = Store.Data.ApptTypes[0].Id;
        first.Start = new DateTime(DateTime.Now.Year + 1, 3, 1).AddHours(9).ToString("yyyy-MM-ddTHH:mm");
        first.DurationMin = 30;
        RecurrenceRule rule = new RecurrenceRule();
        rule.Kind = "everynmonths"; rule.Interval = 6; rule.Count = 4;
        List<DateTime> skipped;
        List<Appointment> created = Store.CreateSeries(first, rule, out skipped);
        CheckEq(created.Count, 4, "Série : 4 occurrences créées (tous les 6 mois)");
        CheckEq(created[1].StartDt.Month, 9, "Série : deuxième occurrence 6 mois plus tard");
        CheckEq(created[3].StartDt.Year, DateTime.Now.Year + 2, "Série : dernière occurrence l'année suivante+1");
        Check(created.TrueForAll(x => x.SeriesId == first.SeriesId), "Série : même identifiant de série");

        // modification "toutes les suivantes" : decalage des occurrences a partir de la 2e
        int moved = Store.MoveSeriesFrom(first.SeriesId, created[1].StartDt, 60, "");
        CheckEq(moved, 3, "Série : 3 occurrences suivantes décalées");
        CheckEq(created[1].StartDt.Hour, 10, "Série : occurrence décalée d'une heure");
        CheckEq(created[0].StartDt.Hour, 9, "Série : première occurrence intacte");
        int cancelled = Store.CancelSeriesFrom(first.SeriesId, created[2].StartDt, "depart en retraite");
        CheckEq(cancelled, 2, "Série : 2 occurrences suivantes annulées");
        Check(Store.Data.Appointments.Exists(x => x.Id == created[3].Id && x.Status == "annule"), "Série : occurrences annulées conservées en base");
    }

    // ------------------------------------------------------------------
    // Effacement RGPD d'un patient avec agenda + migration v1.0.x.
    // ------------------------------------------------------------------
    static void TestAgendaGdprAndMigration()
    {
        // migration : un conteneur v1.0.x (sans listes agenda) s'ouvre sans perte
        string dir = SetupDir("agendamig");
        Vault.CreateNew(dir);
        Store.DataDir = dir;
        Store.Data = new AppData();
        Store.CurrentUser = Admin();
        Store.Data.Version = 2;
        Store.Data.Settings.RaisonSociale = "Cabinet v102";
        Patient old = new Patient();
        old.Nom = "Tanguy"; old.Prenom = "Paule";
        Store.Data.Patients.Add(old);
        // simulation exacte d'un conteneur v1.0.2 : aucune liste agenda
        // (les cles n'existaient pas a l'epoque = champs null au chargement)
        Store.Data.Rooms = null;
        Store.Data.ApptTypes = null;
        Store.Data.WorkHours = null;
        Store.Data.Closures = null;
        Store.Data.Appointments = null;
        Store.Data.ApptChanges = null;
        Store.Data.WaitingList = null;
        Store.Data.CallNotes = null;
        Store.Data.Tasks = null;
        Store.Save();
        Store.Data = new AppData();
        Store.Load();
        CheckEq(Store.Data.Patients.Count, 1, "Migration agenda : patient v1.0.2 conservé");
        Check(Store.Data.Rooms != null && Store.Data.Rooms.Count > 0, "Migration agenda : listes agenda initialisées");
        Check(Store.Data.Appointments != null && Store.Data.WaitingList != null && Store.Data.Tasks != null, "Migration agenda : toutes les listes présentes");

        // effacement RGPD avec donnees d'agenda
        Store.CurrentUser = Admin();
        Patient p = new Patient();
        p.Nom = "Kessler"; p.Prenom = "Diane";
        Store.SavePatient(p);
        Store.Data.Users.Add(PraticienUser("prat1", "Dr Martin"));
        Appointment a = new Appointment();
        a.PatientId = p.Id; a.PraticienId = "prat1"; a.RoomId = Store.Data.Rooms[0].Id;
        a.TypeId = Store.Data.ApptTypes[0].Id;
        a.Start = DateTime.Now.AddDays(5).ToString("yyyy-MM-dd") + "T09:00";
        a.DurationMin = 30;
        a.Notes = "apprehensive";
        Store.SaveAppointment(a, false, null);
        WaitingEntry w = new WaitingEntry();
        w.PatientId = p.Id; w.DurationMin = 30;
        Store.SaveWaiting(w);
        CallNote cn = new CallNote();
        cn.PatientId = p.Id; cn.Motif = "question tarif";
        Store.SaveCallNote(cn);
        Task tk = new Task();
        tk.Title = "Rappeler Kessler"; tk.PatientId = p.Id;
        Store.SaveTask(tk);
        Store.Save();

        string pid = p.Id;
        string apptId = a.Id;
        Store.ErasePatient(p);
        Check(!Store.Data.Appointments.Exists(x => x.PatientId == pid), "RGPD agenda : rendez-vous effacés");
        Check(!Store.Data.ApptChanges.Exists(x => x.ApptId == apptId), "RGPD agenda : historique de rendez-vous effacé");
        Check(!Store.Data.WaitingList.Exists(x => x.PatientId == pid), "RGPD agenda : liste d'attente effacée");
        Check(!Store.Data.CallNotes.Exists(x => x.PatientId == pid), "RGPD agenda : fiches d'appel effacées");
        Check(!Store.Data.Tasks.Exists(x => x.PatientId == pid), "RGPD agenda : tâches liées effacées");
        bool auditClean = true;
        foreach (AuditEntry e in Store.Data.Audit)
            if (e.PatientId == pid || e.Summary.Contains("Kessler") || e.Summary.Contains("apprehensive")) auditClean = false;
        Check(auditClean, "RGPD agenda : audit sans trace nominative");
        int broken;
        Check(Store.VerifyAuditChain(out broken), "RGPD agenda : chaîne d'audit reconstruite et intacte");
    }

    // ------------------------------------------------------------------
    // Performance : Save() avec 5 000 patients et 40 000 rendez-vous.
    // ------------------------------------------------------------------
    static void TestAgendaPerf()
    {
        string dir = SetupDir("agendaperf");
        Vault.CreateNew(dir);
        Store.DataDir = dir;
        Store.Data = new AppData();
        Store.Data.Appointments = new List<Appointment>();
        Store.CurrentUser = Admin();
        for (int i = 0; i < 5000; i++)
        {
            Patient p = new Patient();
            p.Nom = "Nom" + i; p.Prenom = "Prenom" + i;
            p.NumeroDossier = (DateTime.Now.Year) + "-" + i.ToString("0000");
            Store.Data.Patients.Add(p);
        }
        for (int i = 0; i < 40000; i++)
        {
            Appointment a = new Appointment();
            a.Id = "perf-" + i;
            a.PatientId = Store.Data.Patients[i % 5000].Id;
            a.PraticienId = "prat1";
            a.Start = "2026-06-" + (1 + i % 28).ToString("00") + "T" + (8 + i % 10).ToString("00") + ":00";
            a.DurationMin = 30;
            a.TypeId = "t";
            Store.Data.Appointments.Add(a);
        }
        System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
        Store.Save();
        sw.Stop();
        double ms = sw.Elapsed.TotalMilliseconds;
        Log("     Perf : Save() avec 5 000 patients + 40 000 rendez-vous = " + ms.ToString("0") + " ms");
        Check(ms < 700, "Perf : Save() < 700 ms (" + ms.ToString("0") + " ms)");
    }


    // ------------------------------------------------------------------
    // Facturation v1.1.0 : catalogue, factures (immuabilité, numérotation),
    // arrondis, règlements, contre-passation, avoirs, affectations,
    // échéanciers, débiteurs, remises en banque, journal, clôture,
    // RGPD comptable.
    // ------------------------------------------------------------------
    static void TestBilling()
    {
        string dir = SetupDir("billing");
        Store.CurrentUser = Admin();
        Store.EnsureBillingLists();
        Store.Save();

        string year = DateTime.Now.Year.ToString();

        // ---- RBAC facturation ----
        Check(Store.RoleCan("assistante", "pay.write") && Store.RoleCan("praticien", "pay.write") && Store.RoleCan("admin", "pay.write"),
            "RBAC facturation : pay.write pour les trois rôles");
        Check(Store.RoleCan("assistante", "invoice.issue") && Store.RoleCan("praticien", "invoice.issue"),
            "RBAC facturation : émission de facture pour tous les rôles");
        Check(!Store.RoleCan("assistante", "pay.void") && !Store.RoleCan("assistante", "invoice.credit") &&
              !Store.RoleCan("assistante", "catalog.write") && !Store.RoleCan("assistante", "compta.write"),
            "RBAC facturation : annulation, avoir, catalogue et clôture refusés à l'assistante");

        User assist = new User();
        assist.Id = "assist-1"; assist.Role = "assistante"; assist.Active = true; assist.DisplayName = "Aide Test";

        Patient pat = new Patient();
        pat.Nom = "Durand"; pat.Prenom = "Paul";
        Store.SavePatient(pat);

        // ---- catalogue d'actes ----
        CatalogActe ca = new CatalogActe();
        ca.Libelle = "Détartrage"; ca.PrixHt = 55; ca.DureeMin = 30; ca.Categorie = "Prévention";
        Store.SaveCatalogActe(ca, true);
        CheckEq(Store.Catalog().Count, 1, "Catalogue : acte créé et visible");
        Store.DeactivateCatalogActe(ca);
        CheckEq(Store.Catalog().Count, 0, "Catalogue : acte retiré (les factures restent inchangées)");

        Store.CurrentUser = assist;
        bool denied = false;
        try
        {
            CatalogActe c2 = new CatalogActe();
            c2.Libelle = "Interdit";
            Store.SaveCatalogActe(c2, true);
        }
        catch (Exception) { denied = true; }
        Check(denied, "RBAC facturation : catalogue refusé à l'assistante (couche données)");
        Store.CurrentUser = Admin();

        // ---- arrondis : 20 scénarios vérifiés contre un calcul décimal ----
        decimal[][] rnd = new decimal[][]
        {
            new decimal[] { 2, 45.505m }, new decimal[] { 3, 33.34m }, new decimal[] { 1, 0.125m },
            new decimal[] { 7, 19.99m }, new decimal[] { 1, 250.00m }, new decimal[] { 4, 12.345m },
            new decimal[] { 2, 0.075m }, new decimal[] { 5, 66.666m }, new decimal[] { 1, 999.995m },
            new decimal[] { 3, 0.05m }, new decimal[] { 6, 21.215m }, new decimal[] { 1, 80.00m },
            new decimal[] { 2, 149.995m }, new decimal[] { 10, 9.99m }, new decimal[] { 1, 0.005m },
            new decimal[] { 8, 55.55m }, new decimal[] { 2, 123.456m }, new decimal[] { 1, 47.50m },
            new decimal[] { 3, 3.335m }, new decimal[] { 4, 0.105m }
        };
        Store.Data.Settings.TvaMode = "tva";
        Store.Data.Settings.TauxTva = 20;
        int okRnd = 0;
        for (int i = 0; i < rnd.Length; i++)
        {
            InvoiceLine l = new InvoiceLine();
            l.Qte = (double)rnd[i][0];
            l.PrixUnitaireHt = (double)rnd[i][1];
            l.TvaTaux = -1;
            List<InvoiceLine> one = new List<InvoiceLine>();
            one.Add(l);
            double tht, ttva, tttc;
            InvoiceMath.Compute(one, true, 20, out tht, out ttva, out tttc);
            decimal expLine = decimal.Round(rnd[i][0] * rnd[i][1], 2, MidpointRounding.AwayFromZero);
            decimal expTva = decimal.Round(expLine * 20m / 100m, 2, MidpointRounding.AwayFromZero);
            decimal expTtc = expLine + expTva;
            if ((decimal)tht == expLine && (decimal)ttva == expTva && (decimal)tttc == expTtc) okRnd++;
            else Log("     Arrondi " + (i + 1) + " : obtenu " + tht + "/" + ttva + "/" + tttc + " attendu " + expLine + "/" + expTva + "/" + expTtc);
        }
        CheckEq(okRnd, 20, "Facturation : 20 scénarios d'arrondi HT/TVA/TTC exacts au centime");

        // ---- facture : brouillon, émission, immuabilité ----
        Invoice inv1 = new Invoice();
        inv1.PatientId = pat.Id;
        inv1.Date = DateTime.Now.AddDays(-6).ToString("yyyy-MM-dd");
        List<InvoiceLine> lines1 = new List<InvoiceLine>();
        lines1.Add(new InvoiceLine { Libelle = "Composite", ToothFdi = 16, Qte = 2, PrixUnitaireHt = 45.505, TvaTaux = -1 });
        lines1.Add(new InvoiceLine { Libelle = "Détartrage", Qte = 1, PrixUnitaireHt = 55, TvaTaux = -1 });
        Store.SaveInvoiceDraft(inv1, lines1);
        Check(inv1.Number.Length == 0 && inv1.TotalTtc > 0, "Facture : brouillon sans numéro, total calculé");
        Invoice issued = Store.IssueInvoice(inv1);
        CheckEq(issued.Number, "FA-" + year + "-00001", "Facture : numéro séquentiel FA-" + year + "-00001");

        bool immutable = false;
        try { Store.SaveInvoiceDraft(issued, lines1); }
        catch (Exception ex) { immutable = ex.Message.Contains("immuable"); }
        Check(immutable, "Facture émise : immuable (brouillon refusé)");

        bool twice = false;
        try { Store.IssueInvoice(issued); }
        catch (Exception ex) { twice = ex.Message.Contains("déjà"); }
        Check(twice, "Facture émise : double émission refusée");

        Invoice inv2 = new Invoice();
        inv2.PatientId = pat.Id;
        inv2.Date = DateTime.Now.AddDays(-5).ToString("yyyy-MM-dd");
        List<InvoiceLine> lines2 = new List<InvoiceLine>();
        lines2.Add(new InvoiceLine { Libelle = "Extraction", Qte = 1, PrixUnitaireHt = 80, TvaTaux = -1 });
        Store.SaveInvoiceDraft(inv2, lines2);
        Store.IssueInvoice(inv2);
        CheckEq(inv2.Number, "FA-" + year + "-00002", "Facture : numérotation séquentielle sans trou");

        double ttc1 = inv1.TotalTtc;

        // ---- avoir ----
        CreditNote note = Store.IssueCreditNote(inv1, 50, "Erreur de saisie");
        CheckEq(note.Number, "AV-" + year + "-00001", "Avoir : numéro AV séquentiel");
        CheckEq(Store.InvoiceDue(inv1), QuoteMath.Round2(ttc1 - 50), "Avoir : reste dû réduit du montant de l'avoir");

        bool overCredit = false;
        try { Store.IssueCreditNote(inv1, ttc1 + 500, "trop"); }
        catch (Exception ex) { overCredit = ex.Message.Contains("dépasse"); }
        Check(overCredit, "Avoir : montant supérieur à la facture refusé");

        Store.CurrentUser = assist;
        bool creditDenied = false;
        try { Store.IssueCreditNote(inv1, 10, "interdit"); }
        catch (Exception) { creditDenied = true; }
        Check(creditDenied, "RBAC facturation : avoir refusé à l'assistante (couche données)");
        Store.CurrentUser = Admin();

        // ---- règlements et acquittement ----
        double dueBefore = Store.InvoiceDue(inv1);
        Payment pay1 = new Payment();
        pay1.PatientId = pat.Id; pay1.Date = DateTime.Now.AddDays(-4).ToString("yyyy-MM-dd");
        pay1.Montant = 60; pay1.Mode = "especes"; pay1.InvoiceId = inv1.Id;
        Store.SavePayment(pay1);
        CheckEq(Store.PaidTotal(inv1.Id), 60.0, "Règlement : encaissement compté sur la facture");
        CheckEq(Store.InvoiceDue(inv1), QuoteMath.Round2(dueBefore - 60), "Règlement : reste dû mis à jour");
        Check(inv1.Status == "emise", "Facture : émise tant qu'il reste un solde");

        Payment pay2 = new Payment();
        pay2.PatientId = pat.Id; pay2.Date = DateTime.Now.AddDays(-3).ToString("yyyy-MM-dd");
        pay2.Montant = dueBefore - 60; pay2.Mode = "cheque";
        pay2.ChequeBanque = "Crédit du Test"; pay2.ChequeNumero = "1234567";
        Store.SavePayment(pay2);
        Check(inv1.Status == "acquittee" && inv1.PaidAt.Length > 0, "Facture : acquittée après règlement complet");
        double balanceAfterFull = Store.PatientBalance(pat.Id);

        // ---- annulation par contre-passation ----
        Store.VoidPayment(pay2, "chèque sans provision");
        Check(pay2.Voided && pay2.VoidReason == "chèque sans provision", "Annulation : règlement marqué annulé avec motif");
        // pay1 + pay2 + l'écriture de contre-passation = 3 ; l'avoir est une
        // pièce à part (CreditNote), pas un règlement.
        Check(Store.Data.Payments.Count == 3, "Annulation : contre-passation créée (l'historique reste complet)");
        CheckEq(Store.PatientBalance(pat.Id), QuoteMath.Round2(balanceAfterFull + pay2.Montant),
            "Annulation : le solde du patient reflète la contre-passation");
        Check(inv1.Status == "emise", "Annulation : la facture redevient non acquittée");

        // ---- affectation automatique sur factures ouvertes ----
        Payment pay3 = new Payment();
        pay3.PatientId = pat.Id; pay3.Date = DateTime.Now.AddDays(-3).ToString("yyyy-MM-dd");
        pay3.Montant = 100; pay3.Mode = "carte";
        Store.SavePayment(pay3);
        List<PayAlloc> allocs = Store.AutoAllocate(pay3);
        CheckEq(allocs.Count, 2, "Affectation : répartie sur les deux factures ouvertes");
        double sumAlloc = 0;
        foreach (PayAlloc a in allocs) sumAlloc += a.Montant;
        CheckEq(QuoteMath.Round2(sumAlloc), 100.0, "Affectation : la somme imputée vaut exactement le règlement");

        // ---- échéancier depuis un devis accepté ----
        Quote q = new Quote();
        q.PatientId = pat.Id; q.Objet = "Prothèse";
        List<QuoteLine> ql = new List<QuoteLine>();
        ql.Add(new QuoteLine { Libelle = "Couronne", Qte = 1, PrixUnitaireHt = 1000, TvaTaux = 0 });
        Store.SaveQuote(q, ql);
        Store.SetQuoteStatus(q, "accepte");
        List<PayPlanEntry> plan = Store.GeneratePayPlan(q, 3, 1, 30);
        double planSum = 0;
        foreach (PayPlanEntry e in plan) planSum += e.Montant;
        CheckEq(plan.Count, 3, "Échéancier : 3 échéances (acompte + 2 mensualités)");
        CheckEq(QuoteMath.Round2(planSum), 1000.0, "Échéancier : la somme des échéances vaut exactement le devis");
        CheckEq(QuoteMath.Round2(plan[0].Montant), 300.0, "Échéancier : acompte de 30 %");
        Store.MarkPlanEntryPaid(plan[0], null);
        Check(plan[0].Regle && plan[0].PaidAt.Length > 0, "Échéancier : échéance marquée réglée");

        // ---- débiteurs et relances ----
        List<Store.DebtorInfo> debtors = Store.Debtors();
        Check(debtors.Count == 1 && debtors[0].PatientId == pat.Id, "Débiteurs : patient avec reste dû détecté");
        ReminderLetter rem = new ReminderLetter();
        rem.PatientId = pat.Id; rem.Niveau = 1;
        Store.SaveReminderLetter(rem);
        List<Store.DebtorInfo> debtors2 = Store.Debtors();
        Check(debtors2.Count == 1 && debtors2[0].LastReminderLevel == 1, "Relance : niveau 1 historisé sur le débiteur");

        // ---- remise en banque ----
        Payment cash1 = new Payment();
        cash1.PatientId = pat.Id; cash1.Date = DateTime.Now.AddDays(-2).ToString("yyyy-MM-dd");
        cash1.Montant = 60; cash1.Mode = "especes";
        Store.SavePayment(cash1);
        Payment cash2 = new Payment();
        cash2.PatientId = pat.Id; cash2.Date = DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd");
        cash2.Montant = 40; cash2.Mode = "especes";
        Store.SavePayment(cash2);
        List<Payment> toDeposit = Store.UndepositedPayments("especes");
        // pay1 (60 EUR) n'a jamais été remis : 3 règlements en espèces en
        // attente, 160 EUR au total.
        CheckEq(toDeposit.Count, 3, "Remise : 3 règlements en espèces à remettre");
        BankDeposit dep = Store.CreateDeposit("especes", toDeposit);
        CheckEq(dep.Number, "RB-" + year + "-00001", "Remise : numéro RB séquentiel");
        CheckEq(dep.Total, 160.0, "Remise : total exact des règlements remis");
        CheckEq(Store.UndepositedPayments("especes").Count, 0, "Remise : plus aucun règlement en attente");
        Store.ReconcileDeposit(dep, 160, DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd"));
        CheckEq(dep.ReconciledAmount, 160.0, "Remise : rapprochement bancaire enregistré");

        // ---- journal recettes/dépenses ----
        LedgerEntry le = new LedgerEntry();
        le.Kind = "depense"; le.Categorie = "Fournitures"; le.Libelle = "Gants"; le.Montant = 25;
        Store.SaveLedgerEntry(le);
        CheckEq(Store.Data.Ledger.Count, 1, "Journal : dépense enregistrée");
        Store.CurrentUser = assist;
        bool ledgerDenied = false;
        try
        {
            LedgerEntry le2 = new LedgerEntry();
            le2.Kind = "depense"; le2.Libelle = "Interdit"; le2.Montant = 1;
            Store.SaveLedgerEntry(le2);
        }
        catch (Exception) { ledgerDenied = true; }
        Check(ledgerDenied, "RBAC facturation : journal refusé à l'assistante (couche données)");
        Store.CurrentUser = Admin();

        // ---- clôture mensuelle ----
        string closedYm = DateTime.Now.ToString("yyyy-MM");
        Store.CloseMonth(closedYm);
        Check(Store.MonthClosed(closedYm), "Clôture : période verrouillée");
        bool closedDenied = false;
        try
        {
            Payment late = new Payment();
            late.PatientId = pat.Id; late.Date = DateTime.Now.ToString("yyyy-MM-dd");
            late.Montant = 10; late.Mode = "especes";
            Store.SavePayment(late);
        }
        catch (Exception ex) { closedDenied = ex.Message.Contains("clôturée"); }
        Check(closedDenied, "Clôture : plus aucun règlement possible sur la période close");
        Store.CloseMonth(closedYm);
        CheckEq(Store.Data.ClosedMonths.Count, 1, "Clôture : appel répété sans effet (déjà close)");
        // retour au mois courant ouvert pour la suite des tests
        Store.Data.ClosedMonths.Remove(closedYm);

        // ---- RGPD comptable : pièces conservées anonymisées ----
        Patient pat2 = new Patient();
        pat2.Nom = "Blanc"; pat2.Prenom = "Marie";
        Store.SavePatient(pat2);
        // facture en franchise de TVA (couvre aussi ce mode de calcul)
        Store.Data.Settings.TvaMode = "franchise";
        Invoice inv3 = new Invoice();
        inv3.PatientId = pat2.Id;
        inv3.Date = DateTime.Now.AddDays(-2).ToString("yyyy-MM-dd");
        List<InvoiceLine> lines3 = new List<InvoiceLine>();
        lines3.Add(new InvoiceLine { Libelle = "Consultation", Qte = 1, PrixUnitaireHt = 30, TvaTaux = -1 });
        Store.SaveInvoiceDraft(inv3, lines3);
        Store.IssueInvoice(inv3);
        Payment pay4 = new Payment();
        pay4.PatientId = pat2.Id; pay4.Date = DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd");
        pay4.Montant = 10; pay4.Mode = "especes";
        Store.SavePayment(pay4);
        ReminderLetter rem2 = new ReminderLetter();
        rem2.PatientId = pat2.Id; rem2.Niveau = 2;
        Store.SaveReminderLetter(rem2);
        string pat2Id = pat2.Id;
        Store.ErasePatient(pat2);
        Invoice anonInv = Store.Data.Invoices.Find(i => i.Id == inv3.Id);
        Payment anonPay = Store.Data.Payments.Find(x => x.Id == pay4.Id);
        Check(anonInv != null && anonInv.PatientName == "Patient effacé (RGPD)",
            "RGPD comptable : facture conservée anonymisée (obligation légale)");
        Check(anonPay != null && anonPay.PatientName == "Patient effacé (RGPD)",
            "RGPD comptable : règlement conservé anonymisé");
        CheckEq(anonInv.TotalTtc, 30.0, "RGPD comptable : montant de la facture intact");
        Check(Store.Data.PayPlan.FindAll(e => e.PatientId == pat2Id).Count == 0 &&
              Store.Data.Reminders.FindAll(r => r.PatientId == pat2Id).Count == 0,
            "RGPD comptable : échéanciers et relances nominatives supprimés");
        bool noName = true;
        foreach (AuditEntry e2 in Store.Data.Audit)
            if (e2.Summary != null && e2.Summary.IndexOf("Blanc", StringComparison.OrdinalIgnoreCase) >= 0) noName = false;
        Check(noName, "RGPD comptable : aucun nom du patient dans le journal d'audit après effacement");
    }
    // ------------------------------------------------------------------
    // Modules cliniques (courriers, ordonnances, laboratoires, plans de
    // traitement) et correctifs v1.1.1 : telephones herites de la 1.0.x,
    // copie de travail du rendez-vous, feries dedoubles, series en conflit,
    // brouillons non comptes comme dettes, antidatage, verrou NAS en veille.
    // ------------------------------------------------------------------
    static void TestClinic()
    {
        string dir = SetupDir("clinic");
        Vault.CreateNew(dir);
        Store.DataDir = dir;
        Store.CurrentUser = Admin();
        Store.Data.Users.Add(Store.CurrentUser);
        Store.EnsureClinicLists();
        Store.EnsureAgendaDefaults();   // listes agenda (dont Tasks) + feries
        Store.Save();

        // ---- telephone : la cle 1.0.x est conservee, la cle accentuee de la
        //      fenetre 1.1.0 est relue sans perte ----
        Patient p1 = new Patient();
        p1.Nom = "Vasseur"; p1.Prenom = "Julie"; p1.Telephone = "06 11 22 33 44";
        Store.SavePatient(p1);
        Store.Save();
        byte[] boxed = File.ReadAllBytes(Store.ContainerPath);
        byte[] plain;
        Check(AesBox.TryDecrypt(Vault.MasterKey, boxed, out plain), "Clinique : conteneur déchiffré pour le test");
        string jSaved = Encoding.UTF8.GetString(plain);
        Check(jSaved.Contains("\"Telephone\":"), "Téléphone : clé « Telephone » (1.0.x) stockée, pas d'accent");
        string jAccented = jSaved.Replace("\"Telephone\":", "\"Téléphone\":");
        File.WriteAllBytes(Store.ContainerPath,
            AesBox.Encrypt(Vault.MasterKey, Encoding.UTF8.GetBytes(jAccented)));
        Store.Data = new AppData();
        Check(Store.ReloadFromDisk(), "Téléphone : relecture du conteneur (base « fenêtre 1.1.0 »)");
        Patient back1 = Store.GetPatient(p1.Id);
        Check(back1 != null && back1.Telephone == "06 11 22 33 44",
            "Téléphone : numéro conservé (clé accentuée migrée à la lecture)");
        Store.CurrentUser = Admin();

        Patient p = new Patient();
        p.Nom = "Marchand"; p.Prenom = "Léa"; p.DateNaissance = "1990-04-12";
        Store.SavePatient(p);

        // ---- courriers : signataire praticien, archivage chiffre ----
        Letter l = new Letter();
        l.PatientId = p.Id; l.Titre = "Attestation de soins"; l.Kind = "attestation";
        l.Body = "Je soussigné(e) Dr Test atteste que Léa Marchand a bénéficié de soins dentaires.";
        l.Signataire = "Admin Test";   // admin du cabinet : signataire valide
        Store.SaveLetter(l);
        List<Letter> letters = Store.LettersFor(p.Id);
        Check(letters.Count == 1 && letters[0].Signataire == "Admin Test",
            "Courrier : signataire praticien (ou admin) contrôlé puis enregistré tel quel");
        Check(letters[0].PFileId.Length > 0, "Courrier : copie archivée chiffrée dans les Documents du patient");

        // ---- ordonnances : RPPS du prescripteur figé, assistante refusee ----
        User prat = PraticienUser("prat-c", "Dr Rivière");
        prat.Rpps = "1010203040";
        Store.Data.Users.Add(prat);
        Store.CurrentUser = prat;
        Prescription rx = new Prescription();
        rx.PatientId = p.Id;
        rx.Lines.Add(new RxLine { Medicament = "Amoxicilline 1 g", Posologie = "1 matin et soir", Duree = "6 jours" });
        Store.SavePrescription(rx);
        Check(Store.PrescriptionsFor(p.Id).Count == 1, "Ordonnance : enregistrée dans le dossier patient");
        CheckEq(rx.PrescriberRpps, "1010203040", "Ordonnance : RPPS du prescripteur figuré à la création");
        CheckEq(rx.Date, DateTime.Now.ToString("yyyy-MM-dd"), "Ordonnance : date d'émission renseignée");
        User assist = new User();
        assist.Id = "assist-c"; assist.Email = "a2@t"; assist.DisplayName = "Aide Soignante";
        assist.Role = "assistante"; assist.Active = true;
        Store.Data.Users.Add(assist);
        Store.CurrentUser = assist;
        bool rxDenied = false;
        try
        {
            Prescription rx2 = new Prescription();
            rx2.PatientId = p.Id;
            rx2.Lines.Add(new RxLine { Medicament = "Interdit" });
            Store.SavePrescription(rx2);
        }
        catch (Exception) { rxDenied = true; }
        Check(rxDenied, "Ordonnance : refusée à l'assistante (couche données)");
        Store.CurrentUser = Admin();

        // ---- laboratoires : numerotation, tache de retour auto ----
        LabOrder lo = new LabOrder();
        lo.PatientId = p.Id; lo.LabName = "Labo Dentaire"; lo.WorkType = "Couronne";
        Store.SaveLabOrder(lo);
        string lbYear = DateTime.Now.Year.ToString();
        CheckEq(lo.Number, "LB-" + lbYear + "-00001", "Laboratoire : numéro LB-année-séquence");
        Task labTask = Store.Data.Tasks.Find(t => t.RefId == lo.Id);
        Check(labTask != null && !labTask.Done, "Laboratoire : tâche de retour créée automatiquement");
        Store.SetLabOrderStatus(lo, "recu");
        Task after = Store.Data.Tasks.Find(t => t.RefId == lo.Id);
        Check(lo.Status == "recu" && lo.ReceivedAt.Length > 0 && after != null && after.Done,
            "Laboratoire : retour réceptionné, tâche de retour terminée");

        // ---- plans de traitement : seance, statut de ligne, signature ----
        Quote q2 = new Quote();
        q2.PatientId = p.Id; q2.Objet = "Prothèse";
        List<QuoteLine> ql2 = new List<QuoteLine>();
        ql2.Add(new QuoteLine { Libelle = "Couronne", Qte = 1, PrixUnitaireHt = 1000, TvaTaux = 0, SessionNo = 2 });
        Store.SaveQuote(q2, ql2);
        q2.Signatory = "Dr Test";
        q2.SignatureAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        Store.SaveQuote(q2, ql2);          // encore brouillon : signature gravee
        Store.SetQuoteStatus(q2, "accepte");
        QuoteLine storedLine = Store.Data.QuoteLines.Find(x => x.QuoteId == q2.Id && x.Libelle == "Couronne");
        Check(storedLine != null && storedLine.SessionNo == 2, "Plan de traitement : numéro de séance persisté");
        Store.SetQuoteLineStatut(storedLine, "realise");
        Check(Store.Data.QuoteLines.Find(x => x.Id == storedLine.Id).Statut == "realise",
            "Plan de traitement : statut de ligne (réalisé) persisté");
        Check(q2.SignatureHash.Length > 0, "Plan de traitement : empreinte de signature calculée");
        CheckEq(q2.SignatureHash,
            Store.SignatureHash(q2.Number, q2.Signatory, q2.SignatureAt, q2.TotalTtc),
            "Plan de traitement : empreinte de signature déterministe");

        // ---- effacement RGPD des modules cliniques ----
        string pid = p.Id;
        Store.EraseClinicFor(pid);
        Check(Store.LettersFor(pid).Count == 0 && Store.PrescriptionsFor(pid).Count == 0 &&
              Store.LabOrdersFor(pid).Count == 0,
            "RGPD clinique : courriers, ordonnances et bons de laboratoire effacés");

        // ---- rendez-vous : copie de travail (« Fermer » n'applique rien) ----
        Store.EnsureAgendaDefaults();
        Appointment ap = new Appointment();
        ap.PatientId = pid;
        ap.PraticienId = "prat-c";
        ap.RoomId = Store.Data.Rooms[0].Id;
        ap.TypeId = Store.Data.ApptTypes[0].Id;
        ap.Start = DateTime.Now.AddDays(3).ToString("yyyy-MM-dd") + "T09:00";
        ap.DurationMin = 30;
        Store.SaveAppointment(ap, false, null);
        Appointment work = Store.CloneAppt(ap);
        work.Start = DateTime.Now.AddDays(3).ToString("yyyy-MM-dd") + "T11:00";
        work.Notes = "modifié puis fermé sans enregistrer";
        // « Fermer » : la copie est jetee, l'objet stocke ne doit pas avoir bouge
        Appointment stored = Store.GetAppt(ap.Id);
        Check(stored.Start == ap.Start && stored.Notes.Length == 0,
            "Rendez-vous : « Fermer » n'applique rien (copie de travail)");
        int auditBefore = Store.Data.Audit.Count;
        int changesBefore = Store.Data.ApptChanges.Count;
        Store.SaveAppointment(work, false, null);
        stored = Store.GetAppt(ap.Id);
        Check(stored.Start == work.Start && stored.Notes == work.Notes,
            "Rendez-vous : « Enregistrer » applique la copie");
        bool hasMove = false;
        for (int i = auditBefore; i < Store.Data.Audit.Count; i++)
            if (Store.Data.Audit[i].Action == "appt.move") hasMove = true;
        Check(hasMove, "Rendez-vous : déplacement historisé dans l'audit (appt.move)");
        Check(Store.Data.ApptChanges.Count > changesBefore,
            "Rendez-vous : changement tracé dans l'historique (qui, quand, quoi)");
        // fermeture sans changement : aucune ecriture ni audit
        int auditNoop = Store.Data.Audit.Count;
        Appointment work2 = Store.CloneAppt(stored);
        Store.SaveAppointment(work2, false, null);
        CheckEq(Store.Data.Audit.Count, auditNoop, "Rendez-vous : fermeture sans modification = aucun audit");

        // ---- séries : une occurrence en conflit est SAUTÉE, jamais posée ----
        Patient p2 = new Patient();
        p2.Nom = "Ory"; p2.Prenom = "Zoé";
        Store.SavePatient(p2);
        Appointment blocker = new Appointment();
        blocker.PatientId = p2.Id;
        blocker.PraticienId = "prat-c"; blocker.RoomId = ap.RoomId; blocker.TypeId = ap.TypeId;
        blocker.Start = DateTime.Now.AddDays(10).ToString("yyyy-MM-dd") + "T14:00";
        blocker.DurationMin = 60;
        Store.SaveAppointment(blocker, false, null);
        Appointment first = new Appointment();
        first.PatientId = p2.Id; first.PraticienId = "prat-c"; first.RoomId = ap.RoomId; first.TypeId = ap.TypeId;
        first.Start = DateTime.Now.AddDays(3).ToString("yyyy-MM-dd") + "T14:00";
        first.DurationMin = 30;
        RecurrenceRule rule = new RecurrenceRule();
        rule.Kind = "weekly"; rule.Interval = 1; rule.Count = 4;
        List<DateTime> skipped;
        List<Appointment> created = Store.CreateSeries(first, rule, out skipped);
        CheckEq(created.Count, 4, "Série : 4 occurrences posées (le conflit est sauté, pas posé en silence)");
        CheckEq(skipped.Count, 1, "Série : le conflit est signalé à l'utilisateur (1 occurrence sautée)");
        int atConflict = 0;
        foreach (Appointment x in Store.Data.Appointments)
            if (x.Active && x.Start == blocker.Start && x.PraticienId == blocker.PraticienId) atConflict++;
        CheckEq(atConflict, 1, "Série : aucun rendez-vous posé en double sur le créneau occupé");

        // ---- jours fériés : lancement répété sans duplication ----
        int closuresBefore = Store.Data.Closures.Count;
        Store.EnsureAgendaDefaults();
        Store.EnsureAgendaDefaults();
        CheckEq(Store.Data.Closures.Count, closuresBefore, "Jours fériés : relance sans duplication");
        bool dup = false;
        for (int i = 0; i < Store.Data.Closures.Count; i++)
            for (int j2 = i + 1; j2 < Store.Data.Closures.Count; j2++)
                if (Store.Data.Closures[i].PraticienId == "" && Store.Data.Closures[i].AllDay &&
                    Store.Data.Closures[j2].Date == Store.Data.Closures[i].Date &&
                    Store.Data.Closures[j2].PraticienId == "" && Store.Data.Closures[j2].AllDay) dup = true;
        Check(!dup, "Jours fériés : une seule fermeture cabinet par date");

        // ---- facturation : brouillon != dette, relance impossible, antidatage ----
        Patient p3 = new Patient();
        p3.Nom = "Ory"; p3.Prenom = "Zoé";
        Store.SavePatient(p3);
        Invoice draft = new Invoice();
        draft.PatientId = p3.Id;
        List<InvoiceLine> dl = new List<InvoiceLine>();
        dl.Add(new InvoiceLine { Libelle = "Composite", Qte = 1, PrixUnitaireHt = 90, TvaTaux = -1 });
        Store.SaveInvoiceDraft(draft, dl);
        bool debtorHasDraft = false;
        foreach (Store.DebtorInfo d in Store.Debtors())
            if (d.PatientId == p3.Id) debtorHasDraft = true;
        Check(!debtorHasDraft, "Facturation : un brouillon n'est pas une dette");
        bool reminderDenied = false;
        try { Store.SaveReminderLetter(new ReminderLetter { PatientId = p3.Id, Niveau = 1 }); }
        catch (Exception) { reminderDenied = true; }
        Check(reminderDenied, "Facturation : relance impossible sans facture émise impayée");
        Invoice future = new Invoice();
        future.PatientId = p3.Id;
        future.Date = DateTime.Now.AddDays(5).ToString("yyyy-MM-dd");
        List<InvoiceLine> fl = new List<InvoiceLine>();
        fl.Add(new InvoiceLine { Libelle = "Soins", Qte = 1, PrixUnitaireHt = 50, TvaTaux = -1 });
        Store.SaveInvoiceDraft(future, fl);
        bool futureDenied = false;
        try { Store.IssueInvoice(future); }
        catch (Exception ex) { futureDenied = ex.Message.Contains("futur"); }
        Check(futureDenied && future.Number.Length == 0, "Facturation : date future refusée à l'émission");
        Payment postdated = new Payment();
        postdated.PatientId = p3.Id; postdated.Date = DateTime.Now.AddDays(3).ToString("yyyy-MM-dd");
        postdated.Montant = 10; postdated.Mode = "especes";
        bool payFutureDenied = false;
        try { Store.SavePayment(postdated); }
        catch (Exception ex) { payFutureDenied = ex.Message.Contains("futur"); }
        Check(payFutureDenied, "Facturation : règlement postdaté refusé");

        // ---- devis : arithmétique décimale (2 x 45,505 = 91,01) ----
        List<QuoteLine> qdl = new List<QuoteLine>();
        qdl.Add(new QuoteLine { Libelle = "Test", Qte = 2, PrixUnitaireHt = 45.505, TvaTaux = 20 });
        double qh, qtv, qttc;
        QuoteMath.Compute(qdl, true, 20, out qh, out qtv, out qttc);
        CheckEq(qh, 91.01, "Devis : arrondi décimal (2 x 45,505 = 91,01)");
        CheckEq(qtv, 18.20, "Devis : TVA dérivée exacte au centime");

        // ---- comptes : RPPS ----
        User nu = Store.CreateUser("n@t.test", "Dr Nouveau", "praticien", "MotDePasse123", "5566778899");
        CheckEq(nu.Rpps, "5566778899", "Comptes : RPPS enregistré à la création");
        Store.SaveUserRpps(nu, "1122334455");
        CheckEq(nu.Rpps, "1122334455", "Comptes : RPPS modifiable (admin uniquement)");

        // ---- verrou NAS : mise en veille, reprise par l'autre poste ----
        string nasDir = Dir("nas-wake");
        Store.DataDir = nasDir;
        string lockReason;
        Check(NasLock.Acquire(out lockReason), "Verrou NAS : verrou acquis par ce poste");
        Store.Save();
        long size1 = new FileInfo(Store.ContainerPath).Length;
        LockInfo other = new LockInfo();
        other.Machine = "AUTRE-POSTE"; other.User = "Autre"; other.Pid = 4242;
        other.Token = "pas-notre-jeton"; other.HeartbeatUtc = DateTime.UtcNow;
        File.WriteAllText(NasLock.LockPath, other.ToJson(), Encoding.UTF8);
        Store.Save();   // le poste reveille ne doit PAS ecraser
        Check(!NasLock.IsWriter, "Verrou NAS : poste réveillé perd le statut d'écrivain");
        Check(Store.WritesBlocked, "Verrou NAS : bascule en lecture seule après reprise du verrou");
        long size2 = new FileInfo(Store.ContainerPath).Length;
        CheckEq(size2, size1, "Verrou NAS : le conteneur n'est PAS écrasé par le poste réveillé");
        NasLock.Release();
        Store.WritesBlocked = false;
        Store.WritesBlockedReason = "";

        // ---- v1.1.2 : signataire d'attestation contrôlé par le Store ----
        Letter att = new Letter();
        att.PatientId = pid; att.Titre = "Attestation refusée"; att.Kind = "attestation";
        att.Body = "Je soussigné(e) Aide Soignante atteste...";
        att.Signataire = "Aide Soignante";
        bool attRefused = false;
        try { Store.SaveLetter(att); } catch (Exception) { attRefused = true; }
        Check(attRefused, "Attestation : signataire non praticien refusé (couche données)");

        // ---- v1.1.2 : ordonnance sans RPPS refusée ----
        User pratNoRpps = PraticienUser("prat-norpps", "Dr Sansrpps");
        Store.Data.Users.Add(pratNoRpps);
        Store.CurrentUser = pratNoRpps;
        bool rxNoRpps = false;
        try
        {
            Prescription rx3 = new Prescription();
            rx3.PatientId = pid;
            rx3.Lines.Add(new RxLine { Medicament = "X" });
            Store.SavePrescription(rx3);
        }
        catch (Exception ex) { rxNoRpps = ex.Message.Contains("RPPS"); }
        Check(rxNoRpps, "Ordonnance : RPPS du prescripteur obligatoire");
        Store.CurrentUser = Admin();

        // ---- v1.1.2 : motif obligatoire pour absent/annulé ----
        Appointment live = Store.GetAppt(ap.Id);
        Appointment absentTry = Store.CloneAppt(live);
        absentTry.Status = "absent";
        absentTry.CancelReason = "";
        bool absentRefused = false;
        try { Store.SaveAppointment(absentTry, false, null); }
        catch (Exception ex) { absentRefused = ex.Message.ToLowerInvariant().Contains("motif"); }
        Check(absentRefused, "Rendez-vous : statut « absent » sans motif refusé (fenêtre d'édition)");
        absentTry.CancelReason = "non présenté";
        Store.SaveAppointment(absentTry, false, null);
        CheckEq(Store.GetAppt(ap.Id).Status, "absent", "Rendez-vous : motif fourni, statut appliqué");
        Appointment st = Store.GetAppt(ap.Id);
        bool setStatusRefused = false;
        try { Store.SetApptStatus(st, "annule", ""); }
        catch (Exception) { setStatusRefused = true; }
        Check(setStatusRefused && st.Status == "absent",
            "Statut : refus sans motif, objet inchangé en mémoire (vérification avant assignation)");

        // ---- v1.1.2 : restauration depuis Paramètres (rechargement) ----
        int countBefore = Store.Data.Patients.Count;
        string bkp = BackupEngine.CreateBackup(BackupEngine.TargetFolder(), "test-restore");
        Patient extra = new Patient();
        extra.Nom = "Restore"; extra.Prenom = "Test";
        Store.SavePatient(extra);
        BackupEngine.Restore(bkp);
        Check(Store.ReloadFromDisk(), "Restauration : conteneur restauré puis rechargé");
        CheckEq(Store.Data.Patients.Count, countBefore,
            "Restauration : l'état restauré est bien en place (plus écrasé par l'audit)");

        // ---- v1.1.2 : antidatage refusé, année du numéro = année de la pièce ----
        Invoice invNow = new Invoice();
        invNow.PatientId = p3.Id; invNow.Date = DateTime.Now.ToString("yyyy-MM-dd");
        List<InvoiceLine> ln = new List<InvoiceLine>();
        ln.Add(new InvoiceLine { Libelle = "Soin", Qte = 1, PrixUnitaireHt = 60, TvaTaux = -1 });
        Store.SaveInvoiceDraft(invNow, ln);
        Store.IssueInvoice(invNow);
        string yearNow = DateTime.Now.Year.ToString();
        CheckEq(invNow.Number, "FA-" + yearNow + "-00001", "Facturation : numéro FA-année de la date de la pièce");
        Invoice backdated = new Invoice();
        backdated.PatientId = p3.Id; backdated.Date = DateTime.Now.AddDays(-10).ToString("yyyy-MM-dd");
        List<InvoiceLine> bl = new List<InvoiceLine>();
        bl.Add(new InvoiceLine { Libelle = "Soin ancien", Qte = 1, PrixUnitaireHt = 30, TvaTaux = -1 });
        Store.SaveInvoiceDraft(backdated, bl);
        bool backdateRefused = false;
        try { Store.IssueInvoice(backdated); }
        catch (Exception ex) { backdateRefused = ex.Message.Contains("antidatage"); }
        Check(backdateRefused && backdated.Number.Length == 0, "Facturation : antidatage refusé");
        CheckEq(Store.PatientBalance(p3.Id), QuoteMath.Round2(invNow.TotalTtc),
            "Facturation : le solde patient ignore les brouillons non émis");

        // ---- v1.1.2 : garde-fou de version (conteneur plus récent) ----
        Store.Save();
        byte[] boxed2 = File.ReadAllBytes(Store.ContainerPath);
        byte[] plain2;
        Check(AesBox.TryDecrypt(Vault.MasterKey, boxed2, out plain2), "Version : conteneur déchiffré pour le test");
        string jNew = Encoding.UTF8.GetString(plain2).Replace("\"Version\":3", "\"Version\":99");
        File.WriteAllBytes(Store.ContainerPath, AesBox.Encrypt(Vault.MasterKey, Encoding.UTF8.GetBytes(jNew)));
        Store.Data = new AppData();
        Store.WritesBlocked = false;
        Store.WritesBlockedReason = "";
        Store.CurrentUser = Admin();
        Check(Store.ReloadFromDisk(), "Version : conteneur plus récent chargé (lecture)");
        Check(Store.WritesBlocked, "Version : conteneur plus récent = écriture interdite");
        long sizeV1 = new FileInfo(Store.ContainerPath).Length;
        Store.WritesBlocked = false;   // contourner la bascule : le Store doit quand même refuser
        Store.Save();
        CheckEq(new FileInfo(Store.ContainerPath).Length, sizeV1,
            "Version : un conteneur plus récent n'est jamais réécrit par une version antérieure");
        Store.WritesBlocked = false;
        Store.WritesBlockedReason = "";
    }

    static bool EqualsBytes(byte[] a, byte[] b)
    {
        if (a == null || b == null || a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }

    static byte[] Sub(byte[] src, int start, int len)
    {
        byte[] r = new byte[len];
        Buffer.BlockCopy(src, start, r, 0, len);
        return r;
    }
}
