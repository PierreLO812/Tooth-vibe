using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ToothVibe
{
    // ------------------------------------------------------------------
    // Modèle de données (serialize en JSON localement, par le Store).
    // ------------------------------------------------------------------

    public class Settings
    {
        public string RaisonSociale = "";
        public string Adresse = "";
        public string Siret = "";
        public string Email = "";
        public string Telephone = "";
        public string TvaMode = "exonere";   // exonere | franchise | tva
        public string MentionTvaExoneree = "";  // vide = texte legal par defaut selon le mode
        public double TauxTva = 20;
        public string MentionsDevis = "";
        public int LockMinutes = 5;
        public int StockAlertDays = 30;
        public string SupportEmail = "";
        public string AiBaseUrl = "https://api.mistral.ai/v1";
        public string AiModel = "mistral-small-latest";
        public bool AiEnabled = false;
        public string AiKey = "";               // chiffre avec la cle maitresse (Vault)
        public bool DemoLoaded = false;
        public string BackupFolder = "";        // dossier de sauvegardes (local ou UNC), vide = dossier données/backups
        public bool BackupOnExit = true;
        public string LastDailyBackup = "";     // date ISO de la dernière sauvegarde quotidienne
        public string LastWeeklyBackup = "";    // date ISO de la dernière sauvegarde hebdomadaire (lundi)
        public string LastMonthlyBackup = "";    // date ISO de la dernière sauvegarde mensuelle (1er du mois)
        public string UpdateManifestUrl = "";   // manifeste JSON HTTPS facultatif ; vide = vérification désactivée
        public int RetentionYears = 10;         // durée de conservation conseillee des dossiers (RGPD)
        public string TrialStartedAt = "";      // date de debut d'essai (yyyy-MM-dd), chiffrée dans le conteneur
        // --- agenda (v1.1.0) ---
        public int AgendaStartHour = 8;         // premiere heure affichée
        public int AgendaEndHour = 19;          // derniere heure affichée
        public int AgendaSlotMin = 15;          // granularité de la grille
        public string AgendaDefaultView = "semaine";   // jour | semaine | mois
        public bool AgendaOpenOnStart = false;  // ouvrir l'agenda au démarrage (assistante)
        public bool AgendaHideNames = false;    // masquer les noms (écran montré au patient)
        public bool AgendaPraticienCrossEdit = false;   // un praticien peut modifier l'agenda d'un confrère
        public int AgendaNormalMaxPct = 0;      // taux max souhaité de RDV normaux (0 = pas de limite)
        public string LegalInvoiceMentions = ""; // mentions légales des factures, modifiables par l'utilisateur
    }

    public class User
    {
        public string Id = "";
        public string Email = "";
        public string DisplayName = "";
        public string Role = "assistante";   // praticien | assistante | admin
        public string PasswordHash = "";
        public bool Active = true;
        public string LastLoginAt = "";
        public List<string> AgendaScope = null;  // praticiens autorisés (assistante restreinte) ; null/vide = tous
        public int Couleur = 0x0E7490;          // couleur de liseré dans l'agenda
        public string Rpps = "";                // n° RPPS du praticien (ordonnances, attestations)
    }

    public class Patient
    {
        public string Id = "";
        public string NumeroDossier = "";
        public string Nom = "";
        public string Prenom = "";
        public string DateNaissance = "";   // yyyy-MM-dd ou ""
        public string Sexe = "non_renseigne";   // F | M | autre | non_renseigne
        public string Telephone = "";
        public string Email = "";
        public string Adresse = "";
        public string MedecinTraitant = "";
        public string NumeroSecu = "";        // NIR (13 ou 15 chiffres), facultatif
        public string Notes = "";
        public string Allergies = "";
        public string Alertes = "";
        public string CreatedAt = "";
        public string UpdatedAt = "";
        public string CreatedBy = "";
        public bool Deleted = false;
        public string FullName() { return (Prenom + " " + Nom).Trim(); }
    }

    public class Consent
    {
        public string Id = "";
        public string PatientId = "";
        public string Type = "";       // soins | imagerie | ia | autre
        public bool Granted = false;
        public string GrantedAt = "";
        public string RevokedAt = "";
        public string Proof = "";
    }

    public class ScanAnnotation
    {
        public string Kind = "mesure";   // mesure | texte | point
        public double[] A = null;
        public double[] B = null;
        public double Mm = 0;
        public string Label = "";
        public string CreatedAt = "";
        public string Author = "";
    }

    public class PFile
    {
        public string Id = "";
        public string PatientId = "";
        public string Kind = "document";   // document | imaging | scan3d
        public string OriginalName = "";
        public string Mime = "";
        public long SizeBytes = 0;
        public string StorageKey = "";      // nom du fichier dans le dossier files/
        public int ToothFdi = 0;            // 0 = aucune dent liee
        public string Modality = "";        // panoramique | retroalveolaire | photo | autre (imagerie)
        public string Arch = "";            // maxillaire | mandibulaire | bimax (scan3d)
        public string Source = "";         // 3shape | medit | itero | autre (scan3d)
        public string Notes = "";
        public string UploadedBy = "";
        public string CreatedAt = "";
        public string CapturedAt = "";
        public List<ScanAnnotation> Annotations = null;
        public List<ImageAnnotation> ImageAnnotations = null;
    }

    public class ImageAnnotation
    {
        public string Kind = "fleche";   // fleche | texte
        public double X1, Y1, X2, Y2;    // coordonnées image (pixels)
        public string Text = "";
        public string CreatedAt = "";
        public string Author = "";
    }

    public class ToothRec
    {
        public string Id = "";
        public string PatientId = "";
        public int Fdi = 0;
        public string Dentition = "permanente";   // permanente | temporaire
        public string Presence = "presente";
        public string Notes = "";
    }

    public class SurfaceRec
    {
        public string Id = "";
        public string ToothId = "";
        public string Surface = "";   // M | O | D | V | L | I
        public bool Caries = false;
        public string Restauration = "";
    }

    public class Acte
    {
        public string Id = "";
        public string PatientId = "";
        public int ToothFdi = 0;
        public string Surfaces = "";
        public string Date = "";      // yyyy-MM-dd
        public string Libelle = "";
        public string Description = "";
        public string Praticien = "";
        public string CreatedAt = "";
    }

    public class StockItem
    {
        public string Id = "";
        public string Nom = "";
        public string Sku = "";
        public string Unite = "unite";
        public string Categorie = "";
        public int SeuilAlerte = 5;
        public string FournisseurId = "";
        public bool Actif = true;
    }

    public class StockLot
    {
        public string Id = "";
        public string ItemId = "";
        public string LotCode = "";
        public int Quantite = 0;
        public string ExpiresAt = "";   // yyyy-MM-dd ou ""
        public string ReceivedAt = "";
    }

    public class StockMovement
    {
        public string Id = "";
        public string ItemId = "";
        public string LotId = "";
        public int Delta = 0;
        public string Reason = "";   // entree | sortie | ajustement | perime
        public string UserName = "";
        public string Note = "";
        public string CreatedAt = "";
    }

    public class Supplier
    {
        public string Id = "";
        public string Nom = "";
        public string Contact = "";
        public string Email = "";
        public string Telephone = "";
        public string SiteUrl = "";
        public string Notes = "";
        public string VaultBlob = "";    // identifiants d'accès chiffres (JSON -> Vault.EncryptString)
        public bool Actif = true;
    }

    public class Quote
    {
        public string Id = "";
        public string PatientId = "";
        public string Number = "";
        public string Status = "brouillon";   // brouillon | envoye | accepte | refuse | expire
        public string IssuedAt = "";
        public string ValidUntil = "";
        public string Objet = "";
        public string NotesPraticien = "";
        public string NotesPatient = "";
        public double TotalHt = 0;
        public double TotalTva = 0;
        public double TotalTtc = 0;
        public string Signatory = "";        // signataire (patient ou responsable legal)
        public string SignatureAt = "";       // date ISO de la signature
        public string SignatureHash = "";    // empreinte de la signature (A6, sans valeur legale particuliere)
        public string CreatedBy = "";
        public string CreatedAt = "";
        public string UpdatedAt = "";
    }

    public class QuoteLine
    {
        public string Id = "";
        public string QuoteId = "";
        public int Position = 0;
        public string Libelle = "";
        public int ToothFdi = 0;
        public double Qte = 1;
        public double PrixUnitaireHt = 0;
        public double TvaTaux = 0;
        public double TotalHt = 0;
        public int SessionNo = 0;             // seance du plan de traitement (A6, 0 = non planifie)
        public string Statut = "propose";      // propose | accepte | planifie | realise (A6)
    }

    public class AuditEntry
    {
        public string Id = "";
        public int Seq = 0;              // ordre d'insertion (chaine d'integrite)
        public string PrevHash = "";     // empreinte de l'entree précédente
        public string Hash = "";         // empreinte SHA-256 de cette entree
        public string UserId = "";
        public string UserName = "";
        public string Action = "";
        public string EntityType = "";
        public string EntityId = "";
        public string Summary = "";
        public string PatientId = "";
        public string CreatedAt = "";
    }

    public class AiRequestLog
    {
        public string Id = "";
        public string UserId = "";
        public string PatientId = "";
        public string PayloadRedacted = "";
        public string ResponseSummary = "";
        public string CreatedAt = "";
    }

    // ------------------------------------------------------------------
    // Numérotation FDI (reference du schema dentaire).
    // ------------------------------------------------------------------
    public static class Fdi
    {
        public static readonly int[] PermUp = new int[] { 18, 17, 16, 15, 14, 13, 12, 11, 21, 22, 23, 24, 25, 26, 27, 28 };
        public static readonly int[] PermDown = new int[] { 48, 47, 46, 45, 44, 43, 42, 41, 31, 32, 33, 34, 35, 36, 37, 38 };
        public static readonly int[] TempUp = new int[] { 55, 54, 53, 52, 51, 61, 62, 63, 64, 65 };
        public static readonly int[] TempDown = new int[] { 85, 84, 83, 82, 81, 71, 72, 73, 74, 75 };

        public static bool IsTemp(int fdi) { return fdi >= 51; }
        public static int Quadrant(int fdi) { return fdi / 10; }
        public static int ToothPos(int fdi) { return fdi % 10; }
        public static bool IsUpper(int fdi) { return Quadrant(fdi) <= 2; }

        public static bool Valid(int fdi)
        {
            return Array.IndexOf(PermUp, fdi) >= 0 || Array.IndexOf(PermDown, fdi) >= 0 ||
                   Array.IndexOf(TempUp, fdi) >= 0 || Array.IndexOf(TempDown, fdi) >= 0;
        }

        public static string Dentition(int fdi) { return IsTemp(fdi) ? "temporaire" : "permanente"; }

        public static string ToothName(int fdi)
        {
            int pos = ToothPos(fdi);
            if (IsTemp(fdi))
            {
                switch (pos)
                {
                    case 1: return "Incisive centrale temporaire";
                    case 2: return "Incisive latérale temporaire";
                    case 3: return "Canine temporaire";
                    case 4: return "1re molaire temporaire";
                    case 5: return "2e molaire temporaire";
                    default: return "Dent temporaire";
                }
            }
            switch (pos)
            {
                case 1: return "Incisive centrale";
                case 2: return "Incisive latérale";
                case 3: return "Canine";
                case 4: return "1re prémolaire";
                case 5: return "2e prémolaire";
                case 6: return "1re molaire";
                case 7: return "2e molaire";
                case 8: return "Dent de sagesse";
                default: return "Dent";
            }
        }

        // Faces selon la dent : incisives/canines -> I, premolaires/molaires -> O
        public static string[] Surfaces(int fdi)
        {
            int pos = ToothPos(fdi);
            string mid = (pos >= 1 && pos <= 3) ? "I" : "O";
            return new string[] { "M", mid, "D", "V", "L" };
        }
    }

    // ------------------------------------------------------------------
    // Calculs de devis : arrondis au centime, TVA par ligne.
    // ------------------------------------------------------------------
    public static class QuoteMath
    {
        public static double Round2(double v) { return Math.Round(v + 0.0, 2, MidpointRounding.AwayFromZero); }

        public static void Compute(List<QuoteLine> lines, bool withTva, double defaultRate,
                                   out double totalHt, out double totalTva, out double totalTtc)
        {
            // Arithmetique DECIMALE (meme regle que les factures) : les
            // demi-centimes binaires ne derivent plus d'un centime.
            decimal ht = 0m, tva = 0m;
            if (lines != null)
            {
                foreach (QuoteLine l in lines)
                {
                    decimal qte = l.Qte > 0 ? (decimal)l.Qte : 0m;
                    decimal pu = (decimal)l.PrixUnitaireHt;
                    decimal lineHt = decimal.Round(qte * pu, 2, MidpointRounding.AwayFromZero);
                    decimal taux = withTva ? (l.TvaTaux >= 0 ? (decimal)l.TvaTaux : (decimal)defaultRate) : 0m;
                    decimal lineTva = decimal.Round(lineHt * taux / 100m, 2, MidpointRounding.AwayFromZero);
                    l.TotalHt = (double)lineHt;
                    l.PrixUnitaireHt = (double)pu;
                    l.TvaTaux = (double)taux;
                    ht += lineHt;
                    tva += lineTva;
                }
            }
            totalHt = (double)decimal.Round(ht, 2, MidpointRounding.AwayFromZero);
            totalTva = (double)decimal.Round(tva, 2, MidpointRounding.AwayFromZero);
            totalTtc = (double)decimal.Round(ht + tva, 2, MidpointRounding.AwayFromZero);
        }
    }

    // ------------------------------------------------------------------
    // Pseudonymisation avant tout envoi au conseiller IA.
    // ------------------------------------------------------------------
    public static class Pseudonymizer
    {
        public static string Token(string kind) { return "[" + kind + "_A]"; }

        private static void ReplaceAll(ref string text, string literal, string token)
        {
            if (string.IsNullOrEmpty(literal)) return;
            string pat = Regex.Escape(literal);
            text = Regex.Replace(text, pat, token, RegexOptions.IgnoreCase);
            // variantes sans accent ni casse
            string stripped = StripAccents(literal);
            if (stripped != literal)
                text = Regex.Replace(text, Regex.Escape(stripped), token, RegexOptions.IgnoreCase);
        }

        public static string StripAccents(string s)
        {
            if (s == null) return "";
            string formD = s.Normalize(NormalizationForm.FormD);
            StringBuilder sb = new StringBuilder();
            foreach (char c in formD)
            {
                UnicodeCategory cat = Char.GetUnicodeCategory(c);
                if (cat != UnicodeCategory.NonSpacingMark) sb.Append(c);
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }

        public static string Pseudonymize(string text, Patient p)
        {
            if (p == null || string.IsNullOrEmpty(text)) return text;
            string nom = (p.Nom ?? "").Trim();
            string prenom = (p.Prenom ?? "").Trim();
            string nomT = Token("PATIENT");
            string dobT = Token("DN");
            string dosT = Token("DOSSIER");
            string telT = Token("TEL");
            string mailT = Token("EMAIL");
            string adrT = Token("ADRESSE");
            string nirT = Token("NIR");

            // ordre : les chaines les plus longues d'abord
            ReplaceAll(ref text, (prenom + " " + nom).Trim(), nomT);
            ReplaceAll(ref text, (nom + " " + prenom).Trim(), nomT);
            ReplaceAll(ref text, nom, nomT);
            ReplaceAll(ref text, prenom, nomT);

            if (!string.IsNullOrEmpty(p.DateNaissance))
            {
                ReplaceAll(ref text, p.DateNaissance, dobT);
                DateTime d;
                if (DateTime.TryParse(p.DateNaissance, out d))
                {
                    ReplaceAll(ref text, d.ToString("dd/MM/yyyy"), dobT);
                    ReplaceAll(ref text, d.ToString("dd/MM/yy"), dobT);
                    ReplaceAll(ref text, d.ToString("yyyy"), dobT);
                }
            }
            ReplaceAll(ref text, p.NumeroDossier, dosT);
            if (!string.IsNullOrEmpty(p.Telephone))
            {
                ReplaceAll(ref text, p.Telephone, telT);
                ReplaceAll(ref text, Regex.Replace(p.Telephone, @"[\s\.\-]", ""), telT);
            }
            ReplaceAll(ref text, p.Email, mailT);
            ReplaceAll(ref text, p.Adresse, adrT);

            // numéro de sécurité sociale (NIR) : litteral + motifs generaux
            string secu = (p.NumeroSecu ?? "").Replace(" ", "").Trim();
            if (secu.Length >= 13)
            {
                ReplaceAll(ref text, secu, nirT);
                ReplaceAll(ref text, (p.NumeroSecu ?? "").Trim(), nirT);
            }
            // motif NIR standard : 1|2 + aamm + dept(2) + commune(3) + ordre(3) [+ cle(2)]
            text = Regex.Replace(text, @"\b[12]\d{2}(0[1-9]|1[0-2])(0[1-9]|[1-8]\d|9[0-5])\d{6}(\d{2})?\b", nirT);
            return text;
        }
    }

    // ------------------------------------------------------------------
    // Libelles metier (FR).
    // ------------------------------------------------------------------
    public static class Labels
    {
        public static string Presence(string key)
        {
            switch (key)
            {
                case "presente": return "Présente";
                case "absente": return "Absente";
                case "extraite": return "Extraite";
                case "incluse": return "Incluse";
                case "agenesie": return "Agenesie";
                case "implant": return "Implant";
                case "couronne": return "Couronne";
                case "bridge_pilier": return "Pilier de bridge";
                case "bridge_inter": return "Intermediaire de bridge";
                case "prothese": return "Prothese";
                default: return key;
            }
        }

        public static string[] PresenceKeys = new string[] { "presente", "absente", "extraite", "incluse", "agenesie", "implant", "couronne", "bridge_pilier", "bridge_inter", "prothese" };

        public static string[] RestoLabels = new string[] { "", "composite", "amalgame", "inlay", "onlay", "couronne partielle", "autre" };

        public static string QuoteStatus(string s)
        {
            switch (s)
            {
                case "brouillon": return "Brouillon";
                case "envoye": return "Envoyé";
                case "accepte": return "Accepté";
                case "refuse": return "Refusé";
                case "expire": return "Expiré";
                default: return s;
            }
        }

        public static string Modality(string m)
        {
            switch (m)
            {
                case "panoramique": return "Panoramique";
                case "retroalveolaire": return "Rétroalvéolaire";
                case "photo": return "Photo";
                case "autre": return "Autre";
                default: return m;
            }
        }

        public static string Sexe(string s)
        {
            switch (s)
            {
                case "F": return "Féminin";
                case "M": return "Masculin";
                case "autre": return "Autre";
                default: return "Non renseigné";
            }
        }

        public static string[] ActeTemplates = new string[]
        {
            "Detartrage", "Composite 1 face", "Composite 2 faces", "Composite 3 faces et +",
            "Extraction simple", "Couronne céramo-métallique", "Endodontie monoradiculee", "Application de fluor"
        };

        public static string[] ConsentLabels = new string[]
        {
            "Soins et tenue du dossier",
            "Imagerie (radios, photos)",
            "Aide a la redaction IA (données pseudonymisees)",
            "Autre"
        };
    }
}
