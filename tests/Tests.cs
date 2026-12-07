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
        CheckEq(Store.Data.Version, 2, "Migration : version passe a 2");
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
        try { Store.CreateUser("x@t", "X", "assistante", "MotDePasse123"); } catch (Exception ex) { denied = ex.Message.Contains("role"); }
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
        p.Téléphone = "06 98 76 54 32";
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
        Check(erased.Nom == "DOSSIER EFFACE (RGPD)" && erased.Prenom == "" && erased.Téléphone == "" && erased.Email == "" &&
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
        p.Téléphone = "06 12 34 56 78";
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
        try { Store.CreateUser("x@test.fr", "X", "assistante", "MotDePasse123"); }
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
        Store.Data.Settings.Téléphone = "01 23 45 67 89";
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
