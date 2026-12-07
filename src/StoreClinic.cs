// Store (modules cliniques v1.1.0) : courriers (letter.write),
// ordonnances (rx.write, praticien/admin), bons de laboratoire
// (lab.write + tache automatique de retour). RGPD : tout est supprime
// avec le dossier patient.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ToothVibe
{
    public static partial class Store
    {
        public static void EnsureClinicLists()
        {
            bool changed = false;
            if (Data.Letters == null) { Data.Letters = new List<Letter>(); changed = true; }
            if (Data.Prescriptions == null) { Data.Prescriptions = new List<Prescription>(); changed = true; }
            if (Data.LabOrders == null) { Data.LabOrders = new List<LabOrder>(); changed = true; }
            if (changed && !ReadOnlyMode) Save();
        }

        // ---------------- A7 : courriers ----------------

        // Enregistre le courrier ET l'archive chiffree dans les Documents
        // du patient (onglet Documents, incluse dans l'export RGPD).
        public static Letter SaveLetter(Letter l)
        {
            EnsureCan("letter.write");
            EnsureClinicLists();
            // Attestations, certificats et consentements : le signataire doit
            // etre un praticien (ou administrateur) actif du cabinet — jamais
            // le compte connecte si c'est une assistante.
            if ((l.Kind == "attestation" || l.Kind == "certificat" || l.Kind == "consentement") &&
                !(Data.Users ?? new List<User>()).Exists(u => u.Active &&
                    (u.Role == "praticien" || u.Role == "admin") &&
                    u.DisplayName == (l.Signataire ?? "").Trim()))
            {
                throw new Exception("Le signataire d'une attestation ou d'un certificat doit être un praticien (ou l'administrateur) du cabinet : indiquez-le en haut de l'éditeur.");
            }
            bool isNew = string.IsNullOrEmpty(l.Id);
            if (isNew)
            {
                l.Id = NewId();
                l.CreatedAt = NowISO();
                l.CreatedBy = CurrentUser != null ? CurrentUser.DisplayName : "";
                Data.Letters.Add(l);
            }
            try
            {
                PFile f = SaveFile(l.PatientId, "courrier",
                    (l.Titre.Length > 0 ? l.Titre : "Courrier").Replace(" ", "_") + "-" +
                    DateTime.Now.ToString("yyyy-MM-dd") + ".txt", null, Encoding.UTF8.GetBytes(l.Body));
                l.PFileId = f.Id;
            }
            catch (Exception) { /* dossier efface : piece orpheline interdite */ }
            Audit(isNew ? "letter.create" : "letter.update", "letter", l.Id,
                (l.Kind.Length > 0 ? l.Kind : "Courrier") + " : " + l.Titre, l.PatientId);
            Save();
            return l;
        }

        public static List<Letter> LettersFor(string patientId)
        {
            EnsureClinicLists();
            return Data.Letters.Where(l => l.PatientId == patientId).OrderByDescending(l => l.CreatedAt).ToList();
        }

        // ---------------- A8 : ordonnances ----------------

        public static Prescription SavePrescription(Prescription rx)
        {
            EnsureCan("rx.write");
            EnsureClinicLists();
            bool isNew = string.IsNullOrEmpty(rx.Id);
            if (rx.Lines == null || rx.Lines.Count == 0) throw new Exception("Ajoutez au moins un médicament.");
            foreach (RxLine l in rx.Lines)
                if ((l.Medicament ?? "").Trim().Length == 0) throw new Exception("Chaque ligne doit nommer un médicament.");
            // RPPS obligatoire : une ordonnance sans prescripteur identifiable
            // n'a aucune valeur ; à saisir dans Paramètres > Utilisateurs.
            if (isNew && string.IsNullOrEmpty((CurrentUser != null ? (CurrentUser.Rpps ?? "") : "").Trim()))
                throw new Exception("Votre numéro RPPS est obligatoire sur une ordonnance.\n" +
                    "Renseignez-le dans Paramètres > Utilisateurs (bouton « N° RPPS »).");
            if (isNew)
            {
                rx.Id = NewId();
                if (rx.Date.Length == 0) rx.Date = Today();
                rx.CreatedAt = NowISO();
                rx.CreatedBy = CurrentUser != null ? CurrentUser.DisplayName : "";
                rx.PrescriberRpps = CurrentUser != null ? (CurrentUser.Rpps ?? "").Trim() : "";
                Data.Prescriptions.Add(rx);
            }
            Audit(isNew ? "rx.create" : "rx.update", "prescription", rx.Id,
                "Ordonnance (" + rx.Lines.Count + " ligne(s))", rx.PatientId);
            Save();
            return rx;
        }

        public static List<Prescription> PrescriptionsFor(string patientId)
        {
            EnsureClinicLists();
            return Data.Prescriptions.Where(r => r.PatientId == patientId).OrderByDescending(r => r.CreatedAt).ToList();
        }

        // ---------------- A9 : laboratoires ----------------

        public static LabOrder SaveLabOrder(LabOrder o)
        {
            EnsureCan("lab.write");
            EnsureClinicLists();
            bool isNew = string.IsNullOrEmpty(o.Id);
            if (isNew)
            {
                o.Id = NewId();
                int year = DateTime.Now.Year;
                string key = "LB" + year;
                int n;
                if (!Data.Seq.TryGetValue(key, out n)) n = 0;
                n++;
                Data.Seq[key] = n;
                o.Number = "LB-" + year + "-" + n.ToString("00000");
                if (o.SentAt.Length == 0) o.SentAt = Today();
                o.CreatedAt = NowISO();
                o.CreatedBy = CurrentUser != null ? CurrentUser.DisplayName : "";
                Data.LabOrders.Add(o);
                // tache automatique de suivi du retour (B3)
                Task t = new Task();
                t.Title = "Retour de laboratoire " + o.Number + (o.WorkType.Length > 0 ? " (" + o.WorkType + ")" : "");
                t.PatientId = o.PatientId;
                t.DueDate = o.DueDate.Length > 0 ? o.DueDate : "";
                t.Source = "labo";
                t.RefId = o.Id;
                try { SaveTask(t); }
                catch (Exception) { /* la tache est un soutien, jamais bloquante */ }
            }
            Audit(isNew ? "lab.create" : "lab.update", "laborder", o.Id,
                "Bon de laboratoire " + o.Number + " (" + o.WorkType + ")", o.PatientId);
            Save();
            return o;
        }

        public static void SetLabOrderStatus(LabOrder o, string status)
        {
            EnsureCan("lab.write");
            o.Status = status;
            if (status == "recu")
            {
                o.ReceivedAt = Today();
                // la tache de retour est terminee
                List<Task> open = (Data.Tasks ?? new List<Task>()).Where(t => t.RefId == o.Id && !t.Done).ToList();
                foreach (Task t in open) { try { CompleteTask(t, true); } catch (Exception) { } }
            }
            else o.ReceivedAt = "";
            Audit("lab.status", "laborder", o.Id,
                "Bon " + o.Number + " : " + (status == "recu" ? "reçu" : status == "a_refaire" ? "à refaire" : "envoyé"), o.PatientId);
            Save();
        }

        public static List<LabOrder> LabOrders()
        {
            EnsureClinicLists();
            return Data.LabOrders.OrderByDescending(o => o.CreatedAt).ToList();
        }

        public static List<LabOrder> LabOrdersFor(string patientId)
        {
            EnsureClinicLists();
            return Data.LabOrders.Where(o => o.PatientId == patientId).OrderByDescending(o => o.CreatedAt).ToList();
        }

        // ---------------- RGPD ----------------

        public static void EraseClinicFor(string patientId)
        {
            EnsureClinicLists();
            Data.Letters.RemoveAll(l => l.PatientId == patientId);
            Data.Prescriptions.RemoveAll(r => r.PatientId == patientId);
            Data.LabOrders.RemoveAll(o => o.PatientId == patientId);
        }
    }
}
