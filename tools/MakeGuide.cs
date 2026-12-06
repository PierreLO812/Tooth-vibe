// Générateur du guide utilisateur ToothVibe (PDF français).
// Outil autonome : ne fait partie ni de l'application livrée ni des tests.
// Sortie : docs/Guide-ToothVibe.pdf
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

static class MakeGuide
{
    static List<string> _objects = new List<string>();

    class L
    {
        public string Text; public float Size; public bool Bold;
        public L(string t, float s, bool b) { Text = t; Size = s; Bold = b; }
    }

    static void Main(string[] args)
    {
        string outPath = args.Length > 0 ? args[0] : Path.Combine("docs", "Guide-ToothVibe.pdf");
        const float pageW = 595f, pageH = 842f, margin = 56f;   // A4
        List<L> lines = new List<L>();

        lines.Add(new L("Guide utilisateur ToothVibe", 20, true));
        lines.Add(new L("Logiciel de gestion de cabinet dentaire - version 1.0.2", 11, false));
        lines.Add(new L("", 10, false));
        lines.Add(new L("Ce guide décrit l'installation, le premier lancement et les gestes du quotidien.", 10, false));
        lines.Add(new L("", 12, false));

        lines.Add(new L("1. Installation", 14, true));
        lines.Add(new L("ToothVibe fonctionne sur Windows 10 et 11 sans aucune installation :", 10, false));
        lines.Add(new L("copiez ToothVibe.exe dans un dossier (par exemple C:\\ToothVibe) et double-cliquez.", 10, false));
        lines.Add(new L("Un dossier de données chiffrées est créé automatiquement. Rien d'autre à faire.", 10, false));
        lines.Add(new L("Avec l'installateur (ToothVibe-Setup.exe) : suivant, suivant, terminer. Les", 10, false));
        lines.Add(new L("raccourcis sont créés dans le menu Démarrer et sur le bureau.", 10, false));
        lines.Add(new L("Note SmartScreen : au premier lancement, Windows peut afficher « Windows a protégé", 10, false));
        lines.Add(new L("votre ordinateur ». Cliquez sur « Informations complémentaires » puis « Exécuter quand", 10, false));
        lines.Add(new L("même ». Un logiciel non signé par un certificat déclenche ce message ; l'éditeur peut", 10, false));
        lines.Add(new L("signer le programme avec un certificat pour l'éviter.", 10, false));
        lines.Add(new L("", 12, false));

        lines.Add(new L("2. Premier lancement : l'assistant", 14, true));
        lines.Add(new L("Au tout premier démarrage, un assistant vous guide en trois étapes :", 10, false));
        lines.Add(new L("- nom du cabinet et adresse (imprimés sur les devis) ;", 10, false));
        lines.Add(new L("- CODE DE RÉCUPÉRATION : un code de 24 caractères (120 bits d'aléa) est affiché", 10, false));
        lines.Add(new L("  UNE SEULE FOIS, avec bouton de copie. Recopiez-le sur papier et rangez-le sous clé.", 10, false));
        lines.Add(new L("  Il permet de rouvrir les données si le compte Windows change (nouvel ordinateur,", 10, false));
        lines.Add(new L("  réinstallation). Sans lui et sans le compte Windows d'origine, les données", 10, false));
        lines.Add(new L("  chiffrées sont indéchiffrables ;", 10, false));
        lines.Add(new L("- création du compte administrateur : votre nom et un mot de passe", 10, false));
        lines.Add(new L("  (12 caractères minimum, au moins un chiffre).", 10, false));
        lines.Add(new L("", 12, false));

        lines.Add(new L("3. Sécurité au quotidien", 14, true));
        lines.Add(new L("Toutes les données (dossiers patients, devis, stocks, journaux, images,", 10, false));
        lines.Add(new L("radios, paramètres) sont chiffrées sur le disque (AES-256).", 10, false));
        lines.Add(new L("- Verrouillage : bouton cadenas en haut à droite, ou touche F12, ou fermeture", 10, false));
        lines.Add(new L("  automatique après une période d'inactivité réglable. Le voile de verrouillage", 10, false));
        lines.Add(new L("  masque tout le contenu ; seul le mot de passe le lève. Fermer la fenêtre ou", 10, false));
        lines.Add(new L("  appuyer sur Échap ne déverrouille jamais ; la session se verrouille aussi si vous", 10, false));
        lines.Add(new L("  verrouillez votre session Windows ;", 10, false));
        lines.Add(new L("- après 5 mots de passe faux, un délai croissant s'applique (2 s, 4 s, 8 s...) ;", 10, false));
        lines.Add(new L("- rôles : praticien, assistante, administrateur. Chaque rôle a des droits", 10, false));
        lines.Add(new L("  distincts (par exemple, seul un praticien ou un administrateur peut effacer", 10, false));
        lines.Add(new L("  définitivement un dossier) ;", 10, false));
        lines.Add(new L("- journal d'audit : chaque action sensible est enregistrée et chaînée", 10, false));
        lines.Add(new L("  cryptographiquement. Son intégrité se vérifie dans Paramètres > RGPD.", 10, false));
        lines.Add(new L("", 12, false));

        lines.Add(new L("4. Sauvegardes", 14, true));
        lines.Add(new L("Une sauvegarde chiffrée se fait chaque jour au démarrage et à la fermeture", 10, false));
        lines.Add(new L("(si l'option est activée), plus une hebdomadaire le lundi et une mensuelle", 10, false));
        lines.Add(new L("le 1er du mois. Conservation automatique : 7 sauvegardes quotidiennes,", 10, false));
        lines.Add(new L("4 hebdomadaires, 12 mensuelles. Dossier réglable dans Paramètres > Données,", 10, false));
        lines.Add(new L("y compris un dossier réseau. Restauration d'un clic : Paramètres > Données >", 10, false));
        lines.Add(new L("Restaurer : choisissez une archive, l'intégrité est vérifiée avant tout", 10, false));
        lines.Add(new L("remplacement et un instantané de sécurité de l'état actuel est pris.", 10, false));
        lines.Add(new L("", 12, false));

        lines.Add(new L("5. Dossier sur un NAS (plusieurs postes)", 14, true));
        lines.Add(new L("Paramètres > Données > Dossier des données : indiquez un chemin réseau", 10, false));
        lines.Add(new L("(par exemple \\\\NAS\\ToothVibe). Un seul poste écrit à la fois ; les autres", 10, false));
        lines.Add(new L("postes ouvriront en lecture seule avec un message clair. En cas de coupure", 10, false));
        lines.Add(new L("réseau, l'application passe en lecture seule et réessaie : aucune donnée", 10, false));
        lines.Add(new L("n'est perdue. Verrouillez puis fermez l'application avant d'éteindre le poste", 10, false));
        lines.Add(new L("titulaire pour libérer le dossier.", 10, false));
        lines.Add(new L("", 12, false));

        lines.Add(new L("6. Licence et essai", 14, true));
        lines.Add(new L("ToothVibe démarre en période d'essai de 14 jours, sans carte bancaire.", 10, false));
        lines.Add(new L("Pour activer une licence : Paramètres > Licence > Installer un fichier de", 10, false));
        lines.Add(new L("licence, puis choisissez le fichier .tvlic fourni par l'éditeur. Après", 10, false));
        lines.Add(new L("l'expiration, un délai de courtoisie de 15 jours s'applique, puis le logiciel", 10, false));
        lines.Add(new L("passe en lecture seule : vos données restent consultables et exportables,", 10, false));
        lines.Add(new L("jamais bloquées.", 10, false));
        lines.Add(new L("", 12, false));

        lines.Add(new L("7. Vos données et le RGPD", 14, true));
        lines.Add(new L("- Export d'un dossier : bouton Exporter (fiche patient) : archive ZIP avec", 10, false));
        lines.Add(new L("  résumé PDF, données JSON et fichiers d'origine ;", 10, false));
        lines.Add(new L("- Effacement définitif : bouton Supprimer définitivement. Tout le dossier", 10, false));
        lines.Add(new L("  (identité, odontogramme, actes, devis, images, documents) est effacé de", 10, false));
        lines.Add(new L("  façon sécurisée ; il ne reste qu'une entrée anonymisée dans le journal ;", 10, false));
        lines.Add(new L("  les archives de sauvegarde créées avant l'effacement sont signalées :", 10, false));
        lines.Add(new L("  l'oubli n'est total qu'une fois supprimées ;", 10, false));
        lines.Add(new L("- consentements, durée de conservation et registre RGPD : onglet RGPD.", 10, false));
        lines.Add(new L("", 12, false));

        lines.Add(new L("8. Conseiller IA (optionnel)", 14, true));
        lines.Add(new L("Un conseiller rédactionnel peut aider à préparer courriers et comptes rendus.", 10, false));
        lines.Add(new L("Il faut fournir sa propre clé d'accès à un service compatible (par exemple", 10, false));
        lines.Add(new L("Mistral) dans Paramètres > IA. Avant chaque envoi, les données identifiantes", 10, false));
        lines.Add(new L("sont remplacées par des jetons (le prévisualiseur montre exactement ce qui", 10, false));
        lines.Add(new L("part). Le service est désactivé par défaut : rien ne part sans votre accord.", 10, false));
        lines.Add(new L("Le résultat n'est jamais un diagnostic ; la validation reste de la responsabilité", 10, false));
        lines.Add(new L("du praticien.", 10, false));
        lines.Add(new L("", 12, false));

        lines.Add(new L("9. En cas de problème", 14, true));
        lines.Add(new L("Un journal technique sans données patient est écrit à chaque plantage.", 10, false));
        lines.Add(new L("Aide > À propos > Envoyer au support ouvre un e-mail pré-rempli avec le", 10, false));
        lines.Add(new L("journal attaché. Merci d'utiliser ToothVibe.", 10, false));

        // ---- mise en page et écriture ----
        const float lineGap = 5f;
        List<List<L>> pages = new List<List<L>>();
        List<L> current = new List<L>();
        float y = margin;
        foreach (L l in lines)
        {
            float lh = l.Size + lineGap;
            if (y + lh > pageH - margin - 26)
            {
                pages.Add(current);
                current = new List<L>();
                y = margin;
            }
            current.Add(l);
            y += lh;
        }
        if (current.Count > 0) pages.Add(current);

        _objects.Add("<< /Type /Catalog /Pages 2 0 R >>");
        List<string> kidRefs = new List<string>();
        for (int i = 0; i < pages.Count; i++) kidRefs.Add((5 + i * 2) + " 0 R");
        _objects.Add("<< /Type /Pages /Kids [" + string.Join(" ", kidRefs.ToArray()) + "] /Count " + pages.Count + " >>");
        _objects.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
        _objects.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");

        System.Globalization.CultureInfo inv = System.Globalization.CultureInfo.InvariantCulture;
        for (int i = 0; i < pages.Count; i++)
        {
            int pageId = 5 + i * 2;
            int contentId = pageId + 1;
            StringBuilder content = new StringBuilder();
            string m = margin.ToString("0.##", inv);
            content.Append("BT /F1 8 Tf " + m + " " + (pageH - margin + 16).ToString("0.##", inv) + " Td (Guide utilisateur ToothVibe 1.0.2) Tj ET\r\n");
            content.Append("0.7 w " + m + " " + (pageH - margin + 12).ToString("0.##", inv) + " m " +
                (pageW - margin).ToString("0.##", inv) + " " + (pageH - margin + 12).ToString("0.##", inv) + " l S\r\n");
            float yCursor = pageH - margin;
            foreach (L l in pages[i])
            {
                yCursor -= l.Size + lineGap;
                content.Append("BT /F" + (l.Bold ? "2" : "1") + " " + l.Size.ToString("0.##", inv) +
                    " Tf " + m + " " + yCursor.ToString("0.##", inv) + " Td (" + Esc(l.Text) + ") Tj ET\r\n");
            }
            string footer = "ToothVibe - page " + (i + 1) + "/" + pages.Count;
            content.Append("BT /F1 7 Tf " + m + " " + (margin - 14).ToString("0.##", inv) + " Td (" + Esc(footer) + ") Tj ET");
            _objects.Add("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 " + pageW.ToString("0.##", inv) + " " + pageH.ToString("0.##", inv) +
                "] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents " + contentId + " 0 R >>");
            _objects.Add("<< /Length " + Encoding.GetEncoding(1252).GetByteCount(content.ToString()) + " >>\r\nstream\r\n" + content + "\r\nendstream");
        }

        byte[] pdf = Assemble();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outPath)));
        File.WriteAllBytes(outPath, pdf);
        Console.WriteLine("OK : " + outPath + " (" + pages.Count + " pages, " + pdf.Length + " octets)");
    }

    static string Esc(string s)
    {
        if (s == null) return "";
        StringBuilder sb = new StringBuilder();
        foreach (char c in s)
        {
            if (c == '\\' || c == '(' || c == ')') sb.Append('\\').Append(c);
            else if (c == '\r' || c == '\n') sb.Append(' ');
            else sb.Append(c);
        }
        return sb.ToString();
    }

    static byte[] Assemble()
    {
        MemoryStream ms = new MemoryStream();
        BinaryWriter w = new BinaryWriter(ms);
        w.Write(Encoding.GetEncoding(1252).GetBytes("%PDF-1.4\r\n"));
        List<long> offsets = new List<long>();
        for (int i = 0; i < _objects.Count; i++)
        {
            offsets.Add(ms.Position);
            byte[] obj = Encoding.GetEncoding(1252).GetBytes((i + 1) + " 0 obj\r\n" + _objects[i] + "\r\nendobj\r\n");
            w.Write(obj);
        }
        long xrefPos = ms.Position;
        StringBuilder xref = new StringBuilder();
        xref.Append("xref\r\n0 " + (_objects.Count + 1) + "\r\n");
        xref.Append("0000000000 65535 f\r\n");
        for (int i = 0; i < _objects.Count; i++)
            xref.Append(offsets[i].ToString("0000000000") + " 00000 n\r\n");
        xref.Append("trailer\r\n<< /Size " + (_objects.Count + 1) + " /Root 1 0 R >>\r\nstartxref\r\n" + xrefPos + "\r\n%%EOF");
        w.Write(Encoding.GetEncoding(1252).GetBytes(xref.ToString()));
        w.Flush();
        return ms.ToArray();
    }
}
