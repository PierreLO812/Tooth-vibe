// Modele de donnees de l'agenda : rendez-vous, types, salles, horaires,
// fermetures, liste d'attente, fiches d'appel, historique, taches internes.
// Tout vit dans le conteneur chiffre (voir StoreAgenda.cs).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ToothVibe
{
    // Salle / fauteuil.
    public class Room
    {
        public string Id = "";
        public string Nom = "";
        public int Couleur = 0x0E7490;      // ARGB
        public bool Actif = true;
    }

    // Type de rendez-vous (libelle, couleur, duree par defaut, categorie).
    public class ApptType
    {
        public string Id = "";
        public string Libelle = "";
        public int Couleur = 0x0E7490;
        public int DureeDefautMin = 30;
        public string Categorie = "normal";    // normal | important | personnel
        public string RoomIdPref = "";          // salle preferentielle (facultatif)
        public int RappelJours = 1;             // rappel N jours avant (0 = aucun)
        public string RappelModele = "";        // modele de message, champs de fusion
    }

    // Plage d'ouverture habituelle (par praticien, "" = cabinet entier).
    public class WorkHours
    {
        public string Id = "";
        public string PraticienId = "";
        public int DayOfWeek = 1;               // 0=dimanche ... 6=samedi
        public int StartMin = 510;              // minutes depuis minuit
        public int EndMin = 750;
    }

    // Fermeture / conge / jour ferie (par praticien, "" = cabinet entier).
    public class Closure
    {
        public string Id = "";
        public string PraticienId = "";
        public string Date = "";                // yyyy-MM-dd
        public bool AllDay = true;
        public int StartMin = 0;
        public int EndMin = 1440;
        public string Libelle = "";
    }

    // Rendez-vous. Start est l'heure LOCALE du cabinet (yyyy-MM-ddTHH:mm) :
    // pas d'UTC, pas de pieges d'heure d'ete pour un agenda de cabinet.
    public class Appointment
    {
        public string Id = "";
        public string PatientId = "";            // vide si contact hors patientele
        public string ContactName = "";
        public string ContactPhone = "";
        public string PraticienId = "";
        public string RoomId = "";
        public string TypeId = "";
        public string Start = "";                // yyyy-MM-ddTHH:mm (heure locale)
        public int DurationMin = 30;
        public string Status = "prevu";         // prevu | confirme | arrive | en_salle | en_soins | termine | absent | excuse | annule | reporte
        public string Notes = "";                // jamais de donnee de soin detaillee (affichee sur les rappels)
        public string SeriesId = "";
        public string CreatedBy = "";
        public string CreatedAt = "";
        public string UpdatedAt = "";
        public string CancelReason = "";
        public string ReminderSentAt = "";
        public int SessionNo = 0;                // seance d'un plan de traitement (A6)

        public DateTime StartDt
        {
            get
            {
                DateTime d;
                return DateTime.TryParseExact(Start, "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out d) ? d : DateTime.MinValue;
            }
        }

        public DateTime EndDt { get { return StartDt.AddMinutes(DurationMin); } }

        public bool Active
        {
            get { return Status != "annule"; }
        }

        public string DisplayContact(Patient p)
        {
            if (p != null) return p.FullName();
            return string.IsNullOrEmpty(ContactName) ? "(sans nom)" : ContactName;
        }
    }

    // Changement trace sur un rendez-vous (heure, salle, statut, qui, quand).
    public class ApptChange
    {
        public string Id = "";
        public string ApptId = "";
        public string Field = "";
        public string OldValue = "";
        public string NewValue = "";
        public string UserName = "";
        public string At = "";
    }

    // Entree de liste d'attente (creneau plus tot souhaite / urgence).
    public class WaitingEntry
    {
        public string Id = "";
        public string PatientId = "";
        public string PraticienId = "";
        public int DurationMin = 30;
        public bool Urgent = false;
        public string Note = "";
        public string CreatedAt = "";
        public string Status = "attente";       // attente | propose | conclu
    }

    // Fiche d'appel telephone.
    public class CallNote
    {
        public string Id = "";
        public string PatientId = "";
        public string ApptId = "";
        public string Motif = "";
        public bool Douleur = false;
        public string Suite = "";                // suite donnee
        public string RappelLe = "";             // yyyy-MM-dd (rappeler ce jour)
        public string UserName = "";
        public string CreatedAt = "";
    }

    // Tache interne ("a faire") : creee a la main ou automatiquement par le
    // laboratoire (retour attendu), les relances ou l'agenda.
    public class Task
    {
        public string Id = "";
        public string Title = "";
        public string PatientId = "";
        public string DueDate = "";             // yyyy-MM-dd
        public string AssigneeId = "";
        public bool Done = false;
        public string DoneAt = "";
        public string Source = "";              // manuel | labo | relance | agenda
        public string RefId = "";
        public string CreatedAt = "";
        public string CreatedBy = "";
    }

    // Regle de recurrence d'une serie de rendez-vous.
    public class RecurrenceRule
    {
        public string Kind = "weekly";           // daily | weekly | monthly | everynmonths
        public int Interval = 1;                 // toutes les N semaines/mois... (everynmonths : tous les N mois)
        public int Count = 0;                    // nombre d'occurrences (0 = jusqu'a EndDate)
        public string EndDate = "";              // yyyy-MM-dd (si Count = 0)
        public List<int> WeekDays = new List<int>();   // jours vises (hebdo), 1=lundi..5=vendredi
    }

    // ------------------------------------------------------------------
    // Jours feries francais (Paques inclus : Gauss / Meeus).
    // ------------------------------------------------------------------
    public static class Holidays
    {
        public static DateTime Easter(int year)
        {
            int a = year % 19;
            int b = year / 100;
            int c = year % 100;
            int d = b / 4;
            int e = b % 4;
            int f = (b + 8) / 25;
            int g = (b - f + 1) / 3;
            int h = (19 * a + b - d - g + 15) % 30;
            int i = c / 4;
            int k = c % 4;
            int l = (32 + 2 * e + 2 * i - h - k) % 7;
            int m = (a + 11 * h + 22 * l) / 451;
            int month = (h + l - 7 * m + 114) / 31;
            int day = ((h + l - 7 * m + 114) % 31) + 1;
            return new DateTime(year, month, day);
        }

        // Liste des jours feries francais d'une annee avec libelle.
        public static List<KeyValuePair<DateTime, string>> French(int year)
        {
            List<KeyValuePair<DateTime, string>> list = new List<KeyValuePair<DateTime, string>>();
            DateTime easter = Easter(year);
            list.Add(new KeyValuePair<DateTime, string>(new DateTime(year, 1, 1), "Jour de l'an"));
            list.Add(new KeyValuePair<DateTime, string>(easter, "Dimanche de Paques"));
            list.Add(new KeyValuePair<DateTime, string>(easter.AddDays(1), "Lundi de Paques"));
            list.Add(new KeyValuePair<DateTime, string>(new DateTime(year, 5, 1), "Fete du Travail"));
            list.Add(new KeyValuePair<DateTime, string>(new DateTime(year, 5, 8), "Victoire 1945"));
            list.Add(new KeyValuePair<DateTime, string>(easter.AddDays(39), "Ascension"));
            list.Add(new KeyValuePair<DateTime, string>(easter.AddDays(50), "Lundi de Pentecote"));
            list.Add(new KeyValuePair<DateTime, string>(new DateTime(year, 7, 14), "Fete nationale"));
            list.Add(new KeyValuePair<DateTime, string>(new DateTime(year, 8, 15), "Assomption"));
            list.Add(new KeyValuePair<DateTime, string>(new DateTime(year, 11, 1), "Toussaint"));
            list.Add(new KeyValuePair<DateTime, string>(new DateTime(year, 11, 11), "Armistice"));
            list.Add(new KeyValuePair<DateTime, string>(new DateTime(year, 12, 25), "Noel"));
            list.Sort(delegate(KeyValuePair<DateTime, string> x, KeyValuePair<DateTime, string> y) { return x.Key.CompareTo(y.Key); });
            return list;
        }

        public static bool IsFrenchHoliday(DateTime date)
        {
            foreach (KeyValuePair<DateTime, string> kv in French(date.Year))
                if (kv.Key.Date == date.Date) return true;
            return false;
        }

        public static string HolidayName(DateTime date)
        {
            foreach (KeyValuePair<DateTime, string> kv in French(date.Year))
                if (kv.Key.Date == date.Date) return kv.Value;
            return "";
        }
    }

    // ------------------------------------------------------------------
    // Export iCalendar (.ics) : fichier LOCAL volontairement minimal.
    // Aucun detail de soins : patient, date/heure, praticien, cabinet.
    // ------------------------------------------------------------------
    public static class AgendaIcs
    {
        public static string Build(List<Appointment> appts, string cabinet)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("BEGIN:VCALENDAR\r\n");
            sb.Append("VERSION:2.0\r\n");
            sb.Append("PRODID:-//ToothVibe//Agenda//FR\r\n");
            sb.Append("CALSCALE:GREGORIAN\r\n");
            foreach (Appointment a in appts)
            {
                Patient p = Store.GetPatient(a.PatientId);
                User pr = Store.Data.Users.Find(u => u.Id == a.PraticienId);
                DateTime s = a.StartDt;
                if (s == DateTime.MinValue) continue;
                sb.Append("BEGIN:VEVENT\r\n");
                sb.Append("UID:" + a.Id + "@toothvibe\r\n");
                sb.Append("DTSTAMP:" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssZ", CultureInfo.InvariantCulture) + "\r\n");
                sb.Append("DTSTART:" + s.ToString("yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture) + "\r\n");
                sb.Append("DTEND:" + s.AddMinutes(a.DurationMin).ToString("yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture) + "\r\n");
                sb.Append("SUMMARY:" + Esc(cabinet + " - " + a.DisplayContact(p)) + "\r\n");
                sb.Append("DESCRIPTION:" + Esc("Rendez-vous" + (pr != null ? " avec " + pr.DisplayName : "")) + "\r\n");
                sb.Append("END:VEVENT\r\n");
            }
            sb.Append("END:VCALENDAR\r\n");
            return sb.ToString();
        }

        private static string Esc(string s)
        {
            return (s ?? "").Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r", "").Replace("\n", "\\n");
        }
    }
}
