// ToothVibe - tests (non-UI) : QuoteMath, Pseudonymizer, Fdi, mots de passe.
// Compile en winexe : les resultats sont ecrits dans un fichier texte a cote de l'executable.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows.Forms;
using ToothVibe;

static class Tests
{
    static int _pass = 0, _fail = 0;
    static StringBuilder _out = new StringBuilder();

    static void Log(string s)
    {
        _out.AppendLine(s);
    }

    static void Check(bool ok, string name)
    {
        if (ok) { _pass++; Log("PASS  " + name); }
        else { _fail++; Log("FAIL  " + name); }
    }

    static void CheckEq(object got, object want, string name)
    {
        bool ok = (got == null && want == null) || (got != null && got.Equals(want));
        if (ok) { _pass++; Log("PASS  " + name); }
        else
        {
            _fail++;
            Log("FAIL  " + name + " : obtenu=[" + got + "] attendu=[" + want + "]");
        }
    }

    static void Main()
    {
        // ---- QuoteMath : franchise -> pas de TVA ----
        double ht, tva, ttc;
        List<QuoteLine> lines = new List<QuoteLine>();
        lines.Add(new QuoteLine { Libelle = "Couronne ceramo-metalique 26", Qte = 1, PrixUnitaireHt = 580, TvaTaux = -1 });
        QuoteMath.Compute(lines, false, 20.0, out ht, out tva, out ttc);
        CheckEq(ht, 580.0, "QuoteMath franchise HT=580");
        CheckEq(tva, 0.0, "QuoteMath franchise TVA=0");
        CheckEq(ttc, 580.0, "QuoteMath franchise TTC=580");

        // ---- QuoteMath : TVA 20, arrondi au centime (AwayFromZero) ----
        lines = new List<QuoteLine>();
        lines.Add(new QuoteLine { Libelle = "Detartrage", Qte = 2, PrixUnitaireHt = 57.35, TvaTaux = 20 });
        lines.Add(new QuoteLine { Libelle = "Composite", Qte = 1, PrixUnitaireHt = 76.90, TvaTaux = -1 });
        QuoteMath.Compute(lines, true, 20.0, out ht, out tva, out ttc);
        CheckEq(ht, 191.60, "QuoteMath TVA HT=191.60");
        CheckEq(tva, 38.32, "QuoteMath TVA montant=38.32");
        CheckEq(ttc, 229.92, "QuoteMath TVA TTC=229.92");

        // ---- QuoteMath : arrondi .005 AwayFromZero (2.675 -> 2.68 attendu) ----
        CheckEq(QuoteMath.Round2(2.675), 2.68, "QuoteMath Round2(2.675)=2.68");

        // ---- QuoteMath : quantite negative bornee a 0 ----
        lines = new List<QuoteLine>();
        lines.Add(new QuoteLine { Libelle = "X", Qte = -3, PrixUnitaireHt = 10, TvaTaux = 0 });
        QuoteMath.Compute(lines, true, 20.0, out ht, out tva, out ttc);
        CheckEq(ht, 0.0, "QuoteMath qte negative -> HT=0");

        // ---- Pseudonymizer ----
        Patient p = new Patient();
        p.Nom = "Lefevre";
        p.Prenom = "Amandine";
        p.DateNaissance = "12/04/1978";
        p.NumeroDossier = "D-2024-0001";
        p.Telephone = "06 12 34 56 78";
        p.Email = "amandine.lefevre@example.fr";
        p.Adresse = "3 rue des Lilas, Lyon";

        string t = "Patient Amandine Lefevre nee le 12/04/1978 (D-2024-0001), tel 06 12 34 56 78, mail amandine.lefevre@example.fr.";
        string r = Pseudonymizer.Pseudonymize(t, p);
        Check(r.IndexOf("Lefevre", StringComparison.OrdinalIgnoreCase) < 0, "Pseudo nom absent");
        Check(r.IndexOf("Amandine", StringComparison.OrdinalIgnoreCase) < 0, "Pseudo prenom absent");
        Check(r.IndexOf("12/04/1978") < 0, "Pseudo date naissance absente");
        Check(r.IndexOf("D-2024-0001") < 0, "Pseudo dossier absent");
        Check(r.IndexOf("06 12 34 56 78") < 0, "Pseudo tel espace absent");
        Check(r.IndexOf("amandine.lefevre@example.fr", StringComparison.OrdinalIgnoreCase) < 0, "Pseudo email absent");
        Check(r.Contains("[PATIENT_A]"), "Pseudo token PATIENT present");
        Check(r.Contains("[DN_A]"), "Pseudo token DN present");
        Check(r.Contains("[DOSSIER_A]"), "Pseudo token DOSSIER present");
        Check(r.Contains("[TEL_A]"), "Pseudo token TEL present");
        // NB : l'email est neutralise via les jetons de nom ([PATIENT_A].[PATIENT_A]@example.fr),
        // le jeton [EMAIL_A] n'apparait que si le nom n'est pas contenu dans l'adresse.

        // variante accentuee + tel colle
        p.Nom = "Lef\u00e8vre"; // LeFèvre
        t = "Mme LEFEVRE telephone 0612345678";
        r = Pseudonymizer.Pseudonymize(t, p);
        Check(r.IndexOf("LEFEVRE", StringComparison.OrdinalIgnoreCase) < 0, "Pseudo nom sans accent remplace");
        Check(r.IndexOf("0612345678") < 0, "Pseudo tel sans espace remplace");

        // texte sans correspondance -> intact
        t = "Carie sur 16 face occlusale";
        r = Pseudonymizer.Pseudonymize(t, p);
        CheckEq(r, t, "Pseudo texte neutre intact");

        // patient null -> texte intact
        CheckEq(Pseudonymizer.Pseudonymize("abc", null), "abc", "Pseudo patient null intact");

        // ---- FDI ----
        Check(Fdi.Valid(16) && Fdi.Valid(21) && Fdi.Valid(36) && Fdi.Valid(48), "FDI dents permanentes valides");
        Check(Fdi.Valid(54) && Fdi.Valid(75) && Fdi.Valid(61), "FDI dents temporaires valides");
        Check(!Fdi.Valid(99) && !Fdi.Valid(0) && !Fdi.Valid(29) && !Fdi.Valid(66), "FDI valeurs invalides rejetees");
        Check(Fdi.IsTemp(54) && !Fdi.IsTemp(46), "FDI temporaire vs permanente");
        Check(Fdi.IsUpper(21) && !Fdi.IsUpper(31), "FDI haut vs bas");
        CheckEq(Fdi.ToothName(16), "1re molaire", "FDI nom 16");
        CheckEq(Fdi.ToothName(54), "1re molaire temporaire", "FDI nom 54");
        CheckEq(Fdi.ToothName(23), "Canine", "FDI nom 23");
        string[] s11 = Fdi.Surfaces(11);
        string[] s16 = Fdi.Surfaces(16);
        CheckEq(s11[1], "I", "FDI surfaces 11 -> I");
        CheckEq(s16[1], "O", "FDI surfaces 16 -> O");
        Check(s16.Length == 5 && s16[0] == "M" && s16[2] == "D" && s16[3] == "V" && s16[4] == "L", "FDI surfaces 5 faces M-O-D-V-L");

        // ---- Mots de passe ----
        Check(Store.PasswordIssue("court1") != null, "MDP trop court rejete");
        Check(Store.PasswordIssue("sanschiffre") != null, "MDP sans chiffre rejete");
        Check(Store.PasswordIssue("1234567890") != null, "MDP sans lettre rejete");
        Check(Store.PasswordIssue(null) != null, "MDP null rejete");
        Check(Store.PasswordIssue("Radiologie2024") == null, "MDP valide accepte");

        Log("");
        Log("Resultat : " + _pass + " PASS, " + _fail + " FAIL");

        string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "toothvibe_selftest.txt");
        File.WriteAllText(path, _out.ToString(), Encoding.UTF8);
        MessageBox.Show(_pass + " PASS, " + _fail + " FAIL" + Environment.NewLine + path,
            "ToothVibe self-test", MessageBoxButtons.OK,
            _fail == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Error);
        Environment.Exit(_fail == 0 ? 0 : 1);
    }
}
