// Store (partie agenda) : rendez-vous, conflits, series, creneaux libres,
// liste d'attente, fiches d'appel, taches, multi-poste (rafraichissement +
// passation d'ecriture). Toute ecriture passe par EnsureCan("agenda.write").
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ToothVibe
{
    public class FreeSlot
    {
        public DateTime Date;
        public int StartMin;
        public string PraticienId = "";
        public string RoomId = "";
    }

    public static partial class Store
    {
        // ---------------- valeurs par defaut + migration v1.0.x ----------------

        // Idempotent : cree salles, types, horaires et jours feries si absents.
        // Appele a chaque chargement reussi ; ne sauvegarde que si necessaire.
        public static void EnsureAgendaDefaults()
        {
            bool changed = false;
            EnsureBillingLists();   // listes facturation (v1.1.0) : jamais null
            if (Data.Rooms == null) { Data.Rooms = new List<Room>(); changed = true; }
            if (Data.ApptTypes == null) { Data.ApptTypes = new List<ApptType>(); changed = true; }
            if (Data.WorkHours == null) { Data.WorkHours = new List<WorkHours>(); changed = true; }
            if (Data.Closures == null) { Data.Closures = new List<Closure>(); changed = true; }
            if (Data.Appointments == null) { Data.Appointments = new List<Appointment>(); changed = true; }
            if (Data.ApptChanges == null) { Data.ApptChanges = new List<ApptChange>(); changed = true; }
            if (Data.WaitingList == null) { Data.WaitingList = new List<WaitingEntry>(); changed = true; }
            if (Data.CallNotes == null) { Data.CallNotes = new List<CallNote>(); changed = true; }
            if (Data.Tasks == null) { Data.Tasks = new List<Task>(); changed = true; }

            if (Data.Rooms.Count == 0)
            {
                Room r = new Room();
                r.Id = NewId(); r.Nom = "Fauteuil 1"; r.Couleur = 0x0E7490;
                Data.Rooms.Add(r);
                changed = true;
            }
            if (Data.ApptTypes.Count == 0)
            {
                AddDefaultType("Consultation", 0x2563EB, 30, "normal", 1);
                AddDefaultType("Detartrage", 0x14B8A6, 45, "normal", 1);
                AddDefaultType("Urgence", 0xDC2626, 30, "important", 0);
                AddDefaultType("Controle", 0x64748B, 20, "normal", 1);
                AddDefaultType("Rendez-vous personnel", 0x9333EA, 30, "personnel", 0);
                changed = true;
            }
            if (Data.WorkHours.Count == 0)
            {
                foreach (int dow in new int[] { 1, 2, 3, 4, 5 })
                {
                    WorkHours am = new WorkHours();
                    am.Id = NewId(); am.PraticienId = ""; am.DayOfWeek = dow;
                    am.StartMin = 8 * 60 + 30; am.EndMin = 12 * 60 + 30;
                    Data.WorkHours.Add(am);
                    WorkHours pm = new WorkHours();
                    pm.Id = NewId(); pm.PraticienId = ""; pm.DayOfWeek = dow;
                    pm.StartMin = 14 * 60; pm.EndMin = 19 * 60;
                    Data.WorkHours.Add(pm);
                }
                changed = true;
            }
            // jours feries francais precharges (annee en cours + suivante).
            // Dedoublonnage sur la date + praticien vide + journee entiere :
            // un lancement ne doit JAMAIS dupliquer une fermeture existante.
            foreach (int year in new int[] { DateTime.Now.Year, DateTime.Now.Year + 1 })
            {
                foreach (KeyValuePair<DateTime, string> kv in Holidays.French(year))
                {
                    string date = kv.Key.ToString("yyyy-MM-dd");
                    if (!Data.Closures.Exists(c => c.Date == date && c.PraticienId == "" && c.AllDay))
                    {
                        Closure cl = new Closure();
                        cl.Id = NewId(); cl.PraticienId = ""; cl.Date = date;
                        cl.AllDay = true; cl.Libelle = kv.Value + " (jour ferie)";
                        Data.Closures.Add(cl);
                        changed = true;
                    }
                }
            }
            // Nettoyage des doublons crees par les versions <= 1.1.0 : au plus
            // une fermeture "journee entiere, tout le cabinet" par date. Les
            // fermetures saisies a la main (sans « (jour ferie) ») ne sont
            // JAMAIS supprimees : seul un doublon genere disparait.
            for (int i = Data.Closures.Count - 1; i >= 0; i--)
            {
                Closure c = Data.Closures[i];
                if (c.PraticienId != "" || !c.AllDay) continue;
                if ((c.Libelle ?? "").IndexOf("(jour ferie)", StringComparison.Ordinal) < 0) continue;
                if (Data.Closures.Exists(x => x != c && x.Date == c.Date && x.PraticienId == "" && x.AllDay))
                {
                    Data.Closures.RemoveAt(i);
                    changed = true;
                }
            }
            if (changed && !ReadOnlyMode) Save();
        }

        private static void AddDefaultType(string libelle, int couleur, int duree, string categorie, int rappelJours)
        {
            ApptType t = new ApptType();
            t.Id = NewId(); t.Libelle = libelle; t.Couleur = couleur;
            t.DureeDefautMin = duree; t.Categorie = categorie; t.RappelJours = rappelJours;
            t.RappelModele = "Bonjour {prenom}, rappel de votre rendez-vous le {date} a {heure} chez {cabinet}.";
            Data.ApptTypes.Add(t);
        }

        // ---------------- reperages ----------------

        public static List<Room> Rooms() { return Data.Rooms.Where(r => r.Actif).ToList(); }
        public static Room GetRoom(string id) { return Data.Rooms.FirstOrDefault(r => r.Id == id); }
        public static List<ApptType> ApptTypes() { return Data.ApptTypes.Where(t => t.Categorie != null).ToList(); }
        public static ApptType GetApptType(string id) { return Data.ApptTypes.FirstOrDefault(t => t.Id == id); }
        public static Appointment GetAppt(string id) { return Data.Appointments.FirstOrDefault(a => a.Id == id); }

        public static List<Appointment> ApptsForDay(DateTime day)
        {
            string d = day.ToString("yyyy-MM-dd");
            return Data.Appointments.Where(a => a.Start.StartsWith(d, StringComparison.Ordinal)).OrderBy(a => a.Start).ToList();
        }

        public static List<Appointment> ApptsForPatient(string patientId)
        {
            return Data.Appointments.Where(a => a.PatientId == patientId).OrderByDescending(a => a.Start).ToList();
        }

        public static List<Appointment> ApptsBetween(DateTime from, DateTime to)
        {
            string f = from.ToString("yyyy-MM-dd");
            string t = to.ToString("yyyy-MM-dd");
            return Data.Appointments.Where(a => string.CompareOrdinal(a.Start.Substring(0, 10), f) >= 0 &&
                                               string.CompareOrdinal(a.Start.Substring(0, 10), t) <= 0)
                                   .OrderBy(a => a.Start).ToList();
        }

        public static List<PraticienInfo> Praticiens()
        {
            List<PraticienInfo> list = new List<PraticienInfo>();
            foreach (User u in Data.Users)
            {
                if (!u.Active || (u.Role != "praticien" && u.Role != "admin")) continue;
                PraticienInfo pi = new PraticienInfo();
                pi.Id = u.Id; pi.DisplayName = u.DisplayName; pi.Role = u.Role; pi.Couleur = u.Couleur;
                list.Add(pi);
            }
            return list;
        }

        // ---------------- portee RBAC agenda ----------------

        // Une assistante peut etre restreinte a certains praticiens ; un
        // praticien ne modifie pas l'agenda d'un confrere sauf reglage admin.
        private static void EnsureAgendaScope(string praticienId)
        {
            if (CurrentUser == null) throw new Exception("Aucune session ouverte.");
            if (CurrentUser.Role == "assistante" && CurrentUser.AgendaScope != null && CurrentUser.AgendaScope.Count > 0)
            {
                if (!string.IsNullOrEmpty(praticienId) && !CurrentUser.AgendaScope.Contains(praticienId))
                    throw new Exception("Votre compte est restreint à certains praticiens : ce rendez-vous n'est pas dans votre périmètre.");
            }
            if (CurrentUser.Role == "praticien" && !string.IsNullOrEmpty(praticienId) && praticienId != CurrentUser.Id &&
                !Data.Settings.AgendaPraticienCrossEdit)
            {
                throw new Exception("Un praticien ne modifie pas l'agenda d'un autre praticien (reglage administrateur).");
            }
        }

        // ---------------- horaires / fermetures ----------------

        // Plages ouvertes ce jour-la pour un praticien ("" = cabinet).
        public static List<KeyValuePair<int, int>> OpenRanges(string praticienId, DateTime date)
        {
            List<KeyValuePair<int, int>> ranges = new List<KeyValuePair<int, int>>();
            foreach (WorkHours w in Data.WorkHours)
            {
                if (w.PraticienId != praticienId && w.PraticienId != "") continue;
                if (w.DayOfWeek != (int)date.DayOfWeek) continue;
                ranges.Add(new KeyValuePair<int, int>(w.StartMin, w.EndMin));
            }
            return ranges;
        }

        public static string ClosureNameAt(string praticienId, DateTime date, int startMin)
        {
            foreach (Closure c in Data.Closures)
            {
                if (c.Date != date.ToString("yyyy-MM-dd")) continue;
                if (c.PraticienId != praticienId && c.PraticienId != "") continue;
                if (c.AllDay || (startMin < c.EndMin)) return c.Libelle;
            }
            return "";
        }

        // ---------------- conflits ----------------

        // Renvoie la liste des conflits d'un rendez-vous (sans l'enregistrer).
        // Conflits detectes : praticien deja pris, salle deja prise, patient
        // deja en rendez-vous ce jour-la, hors horaires, fermeture ou ferie.
        public static List<string> CheckApptConflicts(Appointment a)
        {
            List<string> msgs = new List<string>();
            DateTime s = a.StartDt;
            if (s == DateTime.MinValue)
            {
                msgs.Add("Date ou heure invalide.");
                return msgs;
            }
            DateTime e = s.AddMinutes(a.DurationMin);
            string day = s.ToString("yyyy-MM-dd");

            foreach (Appointment o in Data.Appointments)
            {
                if (o.Id == a.Id || !o.Active) continue;
                if (!o.Start.StartsWith(day, StringComparison.Ordinal)) continue;
                DateTime os = o.StartDt;
                if (os == DateTime.MinValue) continue;
                DateTime oe = os.AddMinutes(o.DurationMin);
                bool overlap = s < oe && os < e;
                if (!overlap) continue;
                Patient po = GetPatient(o.PatientId);
                if (!string.IsNullOrEmpty(a.PraticienId) && o.PraticienId == a.PraticienId)
                    msgs.Add("Le praticien a déjà un rendez-vous de " + os.ToString("HH:mm") + " à " + oe.ToString("HH:mm") + " (" + o.DisplayContact(po) + ").");
                if (!string.IsNullOrEmpty(a.RoomId) && o.RoomId == a.RoomId)
                {
                    Room r = GetRoom(a.RoomId);
                    msgs.Add("La salle " + (r != null ? r.Nom : "?") + " est déjà prise de " + os.ToString("HH:mm") + " à " + oe.ToString("HH:mm") + ".");
                }
                if (!string.IsNullOrEmpty(a.PatientId) && a.PatientId != "" && o.PatientId == a.PatientId)
                    msgs.Add("Ce patient a déjà un rendez-vous ce jour-là à " + os.ToString("HH:mm") + ".");
            }

            // hors horaires habituels
            List<KeyValuePair<int, int>> ranges = OpenRanges(a.PraticienId, s);
            if (ranges.Count > 0)
            {
                int startMin = s.Hour * 60 + s.Minute;
                int endMin = startMin + a.DurationMin;
                bool inside = false;
                foreach (KeyValuePair<int, int> kv in ranges)
                    if (startMin >= kv.Key && endMin <= kv.Value) { inside = true; break; }
                if (!inside) msgs.Add("Le rendez-vous est hors des horaires d'ouverture habituels de ce jour.");
            }

            // fermetures et jours feries
            string hol = ClosureNameAt(a.PraticienId, s, s.Hour * 60 + s.Minute);
            if (hol.Length > 0) msgs.Add("Fermeture ce jour-la : " + hol + ".");
            return msgs;
        }

        // ---------------- ecriture des rendez-vous ----------------

        // Cree ou modifie un rendez-vous. En cas de conflit : refus, ou
        // derogation tracee (agenda.override, motif obligatoire).
        public static Appointment SaveAppointment(Appointment a, bool overrideConflicts, string overrideReason)
        {
            EnsureCan("agenda.write");
            EnsureAgendaScope(a.PraticienId);
            if (a.DurationMin < 5 || a.DurationMin > 12 * 60) throw new Exception("Duree invalide (5 minutes a 12 heures).");
            if (a.StartDt == DateTime.MinValue) throw new Exception("Date ou heure de rendez-vous invalide.");
            if (a.PatientId == "" && a.ContactName.Trim().Length == 0)
                throw new Exception("Indiquez un patient ou un nom de contact.");

            List<string> conflicts = CheckApptConflicts(a);
            if (conflicts.Count > 0)
            {
                if (!overrideConflicts)
                    throw new Exception(string.Join("\n", conflicts.ToArray()) +
                        "\n\nDeplacez le rendez-vous ou demandez une derogation.");
                EnsureCan("agenda.override");
                if (string.IsNullOrEmpty((overrideReason ?? "").Trim()))
                    throw new Exception("Une derogation exige un motif (tracé dans le journal).");
                Audit("appt.override", "appointment", a.Id,
                    "Derogation de conflit : " + overrideReason.Trim() + " | " + conflicts.Count + " conflit(s)",
                    a.PatientId);
            }

            bool isNew = string.IsNullOrEmpty(a.Id);
            if (isNew)
            {
                a.Id = NewId();
                a.CreatedAt = NowISO();
                a.CreatedBy = CurrentUser != null ? CurrentUser.DisplayName : "";
                Data.Appointments.Add(a);
                Audit("appt.create", "appointment", a.Id,
                    "Rendez-vous cree le " + a.Start.Replace("T", " a ") + " (" + ApptTypeLabel(a.TypeId) + ")", a.PatientId);
            }
            else
            {
                Appointment old = GetAppt(a.Id);
                if (old == null) throw new Exception("Rendez-vous introuvable.");
                // Le périmètre se vérifie sur l'ANCIEN praticien aussi : un
                // praticien ne peut pas se réattribuer le rendez-vous d'un
                // confrère (sauf autorisation d'écriture croisée).
                EnsureAgendaScope(old.PraticienId);
                if (old.Status == "termine" && a.Status != "termine") throw new Exception("Un rendez-vous termine n'est plus modifiable.");
                // motif obligatoire pour annuler/absenter depuis la fenetre :
                // verifie AVANT tout enregistrement de changement.
                if ((a.Status == "absent" || a.Status == "annule" || a.Status == "excuse" || a.Status == "reporte") &&
                    a.Status != old.Status && string.IsNullOrEmpty((a.CancelReason ?? "").Trim()))
                    throw new Exception("Un motif est obligatoire pour annuler ou marquer absent (saisi à l'ouverture de la fenêtre).");
                // Detection des changements PUIS application : l'appelant
                // transmet une copie de travail, l'objet stocke n'est modifie
                // qu'ici, sous audit et sous sauvegarde.
                bool moved = false;
                bool changed = false;
                string oldStart = old.Start;
                if (ApptChanged(old, "Start", old.Start, a.Start)) { changed = true; moved = true; }
                if (ApptChanged(old, "RoomId", old.RoomId, a.RoomId)) changed = true;
                if (ApptChanged(old, "PraticienId", old.PraticienId, a.PraticienId)) changed = true;
                if (ApptChanged(old, "DurationMin", old.DurationMin.ToString(), a.DurationMin.ToString())) changed = true;
                if (ApptChanged(old, "Status", old.Status, a.Status)) changed = true;
                if (old.PatientId != a.PatientId || old.TypeId != a.TypeId ||
                    old.Notes != a.Notes || old.ContactName != a.ContactName ||
                    old.ContactPhone != a.ContactPhone) changed = true;
                if (!changed)
                {
                    return old;   // fermeture sans changement : rien n'est ecrit
                }
                old.PatientId = a.PatientId; old.ContactName = a.ContactName; old.ContactPhone = a.ContactPhone;
                old.TypeId = a.TypeId; old.Notes = a.Notes;
                old.PraticienId = a.PraticienId; old.RoomId = a.RoomId;
                old.Start = a.Start; old.DurationMin = a.DurationMin; old.Status = a.Status;
                if (moved)
                    Audit("appt.move", "appointment", old.Id,
                        "Rendez-vous deplacé : " + oldStart.Replace("T", " a ") + " -> " + old.Start.Replace("T", " a "), old.PatientId);
                else
                    Audit("appt.update", "appointment", old.Id,
                        "Rendez-vous modifié (" + ApptTypeLabel(old.TypeId) + " le " + old.Start.Replace("T", " a ") + ")", old.PatientId);
                a = old;
            }
            a.UpdatedAt = NowISO();
            Save();
            return a;
        }

        public static string ApptTypeLabel(string typeId)
        {
            ApptType t = GetApptType(typeId);
            return t != null ? t.Libelle : "Rendez-vous";
        }

        // Libelle affichable d'un statut de rendez-vous.
        public static string ApptStatusLabel(string s)
        {
            switch (s)
            {
                case "prevu": return "prévu";
                case "confirme": return "confirmé";
                case "arrive": return "arrivé";
                case "en_salle": return "en salle";
                case "en_soins": return "en soins";
                case "termine": return "terminé";
                case "absent": return "absent";
                case "excuse": return "excusé";
                case "annule": return "annulé";
                case "reporte": return "reporté";
                default: return s;
            }
        }

        // Copie de travail complete (le dialogue et le glisser-deposer
        // modifient cette copie, JAMAIS l'objet stocke : « Fermer » ne doit
        // rien changer, et toute modification effective passe par
        // SaveAppointment, donc par l'audit).
        public static Appointment CloneAppt(Appointment a)
        {
            Appointment c = CopyAppt(a);
            c.Id = a.Id;
            c.SeriesId = a.SeriesId;
            c.CreatedAt = a.CreatedAt;
            c.CreatedBy = a.CreatedBy;
            c.UpdatedAt = a.UpdatedAt;
            c.CancelReason = a.CancelReason;
            c.ReminderSentAt = a.ReminderSentAt;
            return c;
        }

        private static void RecordApptChange(Appointment a, string field, string oldV, string newV)
        {
            if (oldV == newV) return;
            ApptChange c = new ApptChange();
            c.Id = NewId(); c.ApptId = a.Id; c.Field = field;
            c.OldValue = oldV; c.NewValue = newV;
            c.UserName = CurrentUser != null ? CurrentUser.DisplayName : "";
            c.At = NowISO();
            Data.ApptChanges.Add(c);
        }

        private static bool ApptChanged(Appointment a, string field, string oldV, string newV)
        {
            if (oldV == newV) return false;
            RecordApptChange(a, field, oldV, newV);
            return true;
        }

        // Changement de statut (arrive, en salle, en soins, termine...).
        public static void SetApptStatus(Appointment a, string status, string reason)
        {
            EnsureCan("agenda.write");
            EnsureAgendaScope(a.PraticienId);
            if (a.Status == status) return;
            if (a.Status == "termine") throw new Exception("Un rendez-vous termine n'est plus modifiable.");
            string[] allowed = new string[] { "prevu", "confirme", "arrive", "en_salle", "en_soins", "termine", "absent", "excuse", "annule", "reporte" };
            if (Array.IndexOf(allowed, status) < 0) throw new Exception("Statut inconnu : " + status);
            // TOUTES les verifications AVANT toute assignation : une
            // exception ne doit jamais laisser l'objet modifie en memoire.
            if (status == "absent" || status == "annule" || status == "excuse" || status == "reporte")
            {
                if (string.IsNullOrEmpty((reason ?? "").Trim()))
                    throw new Exception("Un motif est obligatoire pour annuler ou marquer absent.");
            }
            RecordApptChange(a, "Status", a.Status, status);
            string old = a.Status;
            a.Status = status;
            if (status == "absent" || status == "annule" || status == "excuse" || status == "reporte")
                a.CancelReason = reason.Trim();
            a.UpdatedAt = NowISO();
            Audit("appt.status", "appointment", a.Id,
                "Statut " + old + " -> " + status + (string.IsNullOrEmpty(a.CancelReason) ? "" : " (motif : " + a.CancelReason + ")"),
                a.PatientId);
            Save();
        }

        // ---------------- series / recurrence ----------------

        // Cree une serie a partir d'un premier rendez-vous (deja positionne) :
        // retourne les occurrences posees et les dates sautees (ferie, conge
        // OU CONFLIT : jamais de rendez-vous pose en double sans alerte).
        public static List<Appointment> CreateSeries(Appointment first, RecurrenceRule rule, out List<DateTime> skipped)
        {
            return CreateSeries(first, rule, out skipped, null);
        }

        public static List<Appointment> CreateSeries(Appointment first, RecurrenceRule rule, out List<DateTime> skipped, string firstOverrideReason)
        {
            skipped = new List<DateTime>();
            List<Appointment> created = new List<Appointment>();
            EnsureCan("agenda.write");
            EnsureAgendaScope(first.PraticienId);
            if (rule == null || rule.Interval < 1) throw new Exception("Regle de recurrence invalide.");
            string seriesId = NewId();
            first.SeriesId = seriesId;
            // la premiere occurrence suit la regle normale : un conflit non
            // confirme par l'utilisateur doit empecher la serie entiere.
            if (!string.IsNullOrEmpty((firstOverrideReason ?? "").Trim()))
                SaveAppointment(first, true, firstOverrideReason);
            else
                SaveAppointment(first, false, null);
            created.Add(first);

            DateTime cursor = first.StartDt;
            int made = 1;
            int limit = rule.Count > 0 ? rule.Count : int.MaxValue;
            DateTime endDate = DateTime.MinValue;
            if (rule.Count == 0)
            {
                if (!DateTime.TryParse(rule.EndDate, out endDate) || endDate <= cursor.Date)
                    throw new Exception("Indiquez un nombre d'occurrences ou une date de fin valide.");
            }
            while (made < limit)
            {
                cursor = NextOccurrence(cursor, rule);
                if (rule.Count == 0 && cursor.Date > endDate.Date) break;
                if (cursor.Date > first.StartDt.AddYears(5)) break;   // garde-fou
                if (ClosureNameAt(first.PraticienId, cursor, cursor.Hour * 60 + cursor.Minute).Length > 0 ||
                    Holidays.IsFrenchHoliday(cursor))
                {
                    skipped.Add(cursor);
                    continue;
                }
                Appointment occ = CopyAppt(first);
                occ.Id = "";
                occ.SeriesId = seriesId;
                occ.Start = cursor.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
                try
                {
                    // AUCUNE derogation automatique : une occurrence qui
                    // tombe sur un creneau deja pris est SAUTEE et signalee.
                    SaveAppointment(occ, false, null);
                    created.Add(occ);
                    made++;
                }
                catch
                {
                    skipped.Add(cursor);   // conflit : saute, jamais silencieusement posee
                }
            }
            Audit("appt.series", "appointment", seriesId,
                "Serie de " + created.Count + " rendez-vous creee (" + rule.Kind + (rule.Kind == "weekly" ? " " + rule.Interval + " x/semaine" : " tous les " + rule.Interval) + ")" +
                (skipped.Count > 0 ? ", " + skipped.Count + " occurrence(s) sautee(s) (ferie, conge ou conflit)" : ""),
                first.PatientId);
            Save();
            return created;
        }

        private static DateTime NextOccurrence(DateTime current, RecurrenceRule rule)
        {
            switch (rule.Kind)
            {
                case "daily":
                    return current.AddDays(rule.Interval);
                case "weekly":
                    // jours vises de la semaine, sinon toutes les N semaines
                    if (rule.WeekDays != null && rule.WeekDays.Count > 0)
                    {
                        for (int i = 1; i <= 8; i++)
                        {
                            DateTime c = current.AddDays(i);
                            if (rule.WeekDays.Contains((int)c.DayOfWeek) && c.DayOfWeek != current.DayOfWeek) return c;
                            if (rule.WeekDays.Contains((int)c.DayOfWeek) && c == current) return c;
                        }
                        return current.AddDays(7 * rule.Interval);
                    }
                    return current.AddDays(7 * rule.Interval);
                case "monthly":
                    return current.AddMonths(rule.Interval);
                case "everynmonths":
                    return current.AddMonths(rule.Interval);
                default:
                    return current.AddDays(7);
            }
        }

        private static Appointment CopyAppt(Appointment a)
        {
            Appointment c = new Appointment();
            c.PatientId = a.PatientId; c.ContactName = a.ContactName; c.ContactPhone = a.ContactPhone;
            c.PraticienId = a.PraticienId; c.RoomId = a.RoomId; c.TypeId = a.TypeId;
            c.Start = a.Start; c.DurationMin = a.DurationMin; c.Status = a.Status;
            c.Notes = a.Notes; c.SessionNo = a.SessionNo;
            return c;
        }

        public static List<Appointment> GetSeries(string seriesId)
        {
            return Data.Appointments.Where(a => a.SeriesId == seriesId).OrderBy(a => a.Start).ToList();
        }

        // Modification "toutes les occurrences a partir de" : decale les
        // rendez-vous de la serie a partir d'une date (meme decalage).
        public static int MoveSeriesFrom(string seriesId, DateTime fromDt, int shiftMinutes, string reason)
        {
            EnsureCan("agenda.write");
            int moved = 0;
            foreach (Appointment a in GetSeries(seriesId))
            {
                if (a.StartDt < fromDt || !a.Active) continue;
                EnsureAgendaScope(a.PraticienId);
                DateTime ns = a.StartDt.AddMinutes(shiftMinutes);
                RecordApptChange(a, "Start", a.Start, ns.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture));
                a.Start = ns.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
                a.UpdatedAt = NowISO();
                moved++;
            }
            if (moved > 0)
            {
                Audit("appt.series.move", "appointment", seriesId,
                    "Serie decalee (" + moved + " occurrence(s) a partir du " + fromDt.ToString("dd/MM/yyyy") + ")", "");
                Save();
            }
            return moved;
        }

        // Annule toutes les occurrences a partir d'une date.
        public static int CancelSeriesFrom(string seriesId, DateTime fromDt, string reason)
        {
            EnsureCan("agenda.write");
            if (string.IsNullOrEmpty((reason ?? "").Trim())) throw new Exception("Un motif d'annulation est obligatoire.");
            int n = 0;
            foreach (Appointment a in GetSeries(seriesId))
            {
                if (a.StartDt < fromDt || !a.Active) continue;
                EnsureAgendaScope(a.PraticienId);
                RecordApptChange(a, "Status", a.Status, "annule");
                a.Status = "annule";
                a.CancelReason = reason.Trim();
                a.UpdatedAt = NowISO();
                n++;
            }
            if (n > 0)
            {
                Audit("appt.series.cancel", "appointment", seriesId,
                    "Serie annulee a partir du " + fromDt.ToString("dd/MM/yyyy") + " (" + n + " occurrence(s), motif : " + reason.Trim() + ")", "");
                Save();
            }
            return n;
        }

        // ---------------- recherche de creneau libre ----------------

        public static List<FreeSlot> FindFreeSlots(int durationMin, List<string> praticienIds, DateTime from, DateTime to, int maxResults)
        {
            List<FreeSlot> res = new List<FreeSlot>();
            if (praticienIds == null || praticienIds.Count == 0) praticienIds = Praticiens().ConvertAll(p => p.Id);
            int slot = Data.Settings.AgendaSlotMin;
            if (slot < 5) slot = 5;
            for (DateTime day = from.Date; day.Date <= to.Date && res.Count < maxResults; day = day.AddDays(1))
            {
                if (day.DayOfWeek == DayOfWeek.Sunday) continue;
                if (ClosureNameAt("", day, 0).Length > 0 && Data.Closures.Exists(c => c.Date == day.ToString("yyyy-MM-dd") && c.PraticienId == "" && c.AllDay)) continue;
                foreach (string pid in praticienIds)
                {
                    List<KeyValuePair<int, int>> ranges = OpenRanges(pid, day);
                    foreach (KeyValuePair<int, int> range in ranges)
                    {
                        for (int m = range.Key; m + durationMin <= range.Value && res.Count < maxResults; m += slot)
                        {
                            FreeSlot s = new FreeSlot();
                            s.Date = day; s.StartMin = m; s.PraticienId = pid; s.RoomId = "";
                            if (SlotTaken(day, m, durationMin, pid, null)) continue;
                            res.Add(s);
                        }
                    }
                }
            }
            return res;
        }

        private static bool SlotTaken(DateTime day, int startMin, int durationMin, string praticienId, string excludeApptId)
        {
            DateTime s = day.AddMinutes(startMin);
            DateTime e = s.AddMinutes(durationMin);
            foreach (Appointment o in Data.Appointments)
            {
                if (o.Id == excludeApptId || !o.Active) continue;
                if (o.PraticienId != praticienId) continue;
                DateTime os = o.StartDt;
                if (os.Date != day.Date) continue;
                if (s < os.AddMinutes(o.DurationMin) && os < e) return true;
            }
            return false;
        }

        // ---------------- liste d'attente ----------------

        public static WaitingEntry SaveWaiting(WaitingEntry w)
        {
            EnsureCan("agenda.write");
            bool isNew = string.IsNullOrEmpty(w.Id);
            if (isNew) { w.Id = NewId(); w.CreatedAt = NowISO(); Data.WaitingList.Add(w); }
            Audit(isNew ? "waiting.create" : "waiting.update", "waiting", w.Id,
                (isNew ? "Entree en liste d'attente" : "Entree de liste d'attente modifiee") +
                (w.Urgent ? " (URGENT)" : "") + " - duree " + w.DurationMin + " min", w.PatientId);
            Save();
            return w;
        }

        public static void RemoveWaiting(WaitingEntry w)
        {
            EnsureCan("agenda.write");
            Data.WaitingList.Remove(w);
            Audit("waiting.remove", "waiting", w.Id, "Entree retiree de la liste d'attente", w.PatientId);
            Save();
        }

        // Un creneau se libere : proposer a une entree d'attente.
        public static Appointment ProposeWaiting(WaitingEntry w, FreeSlot slot)
        {
            EnsureCan("agenda.write");
            Appointment a = new Appointment();
            a.PatientId = w.PatientId;
            a.PraticienId = slot.PraticienId;
            a.RoomId = slot.RoomId;
            a.DurationMin = w.DurationMin;
            a.Status = "prevu";
            a.Start = slot.Date.AddMinutes(slot.StartMin).ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture);
            a = SaveAppointment(a, true, "Creation depuis la liste d'attente");
            w.Status = "conclu";
            Audit("waiting.propose", "waiting", w.Id, "Creneau propose et accepte depuis la liste d'attente", w.PatientId);
            Save();
            return a;
        }

        // ---------------- fiches d'appel ----------------

        public static CallNote SaveCallNote(CallNote n)
        {
            EnsureCan("agenda.write");
            bool isNew = string.IsNullOrEmpty(n.Id);
            if (isNew) { n.Id = NewId(); n.CreatedAt = NowISO(); Data.CallNotes.Add(n); }
            n.UserName = CurrentUser != null ? CurrentUser.DisplayName : "";
            Audit(isNew ? "call.create" : "call.update", "callnote", n.Id,
                "Fiche d'appel : " + (string.IsNullOrEmpty(n.Motif) ? "motif non precise" : n.Motif), n.PatientId);
            Save();
            return n;
        }

        public static List<CallNote> CallNotesFor(string patientId)
        {
            return Data.CallNotes.Where(n => n.PatientId == patientId).OrderByDescending(n => n.CreatedAt).ToList();
        }

        // ---------------- taches internes (B3, sert labo/relances/agenda) ----------------

        public static Task SaveTask(Task t)
        {
            EnsureCan("task.write");
            bool isNew = string.IsNullOrEmpty(t.Id);
            if (isNew)
            {
                t.Id = NewId();
                t.CreatedAt = NowISO();
                t.CreatedBy = CurrentUser != null ? CurrentUser.DisplayName : "";
                Data.Tasks.Add(t);
            }
            Audit(isNew ? "task.create" : "task.update", "task", t.Id, "Tache : " + t.Title, "");
            Save();
            return t;
        }

        public static void CompleteTask(Task t, bool done)
        {
            EnsureCan("task.write");
            t.Done = done;
            t.DoneAt = done ? NowISO() : "";
            Audit("task." + (done ? "done" : "reopen"), "task", t.Id, "Tache " + (done ? "terminee" : "reouverte") + " : " + t.Title, "");
            Save();
        }

        public static List<Task> OpenTasks()
        {
            return Data.Tasks.Where(t => !t.Done).OrderBy(t => t.DueDate).ToList();
        }

        // ---------------- multi-poste : rafraichissement + passation ----------------

        // Horodatage du conteneur : un poste en lecture seule surveille ce
        // fichier pour recharger l'agenda sans perdre sa selection.
        public static DateTime ContainerStampUtc()
        {
            try
            {
                if (File.Exists(ContainerPath)) return File.GetLastWriteTimeUtc(ContainerPath);
            }
            catch { }
            return DateTime.MinValue;
        }

        // Recharge le conteneur depuis le disque (poste lecteur). Renvoie
        // true si les donnees ont change. La session utilisateur est
        // preservee ; echoue silencieusement si le conteneur est illisible
        // (on garde les donnees en memoire, jamais de perte).
        public static bool ReloadFromDisk()
        {
            try
            {
                byte[] boxed = File.ReadAllBytes(ContainerPath);
                byte[] plain;
                if (!AesBox.TryDecrypt(Vault.MasterKey, boxed, out plain)) return false;
                System.Web.Script.Serialization.JavaScriptSerializer json =
                    new System.Web.Script.Serialization.JavaScriptSerializer();
                json.MaxJsonLength = int.MaxValue;
                AppData loaded = json.Deserialize<AppData>(FixLegacyJson(Encoding.UTF8.GetString(plain)));
                if (loaded == null) return false;
                User cur = CurrentUser;
                Data = loaded;
                CurrentUser = cur != null ? Data.Users.FirstOrDefault(u => u.Id == cur.Id) : null;
                if (Data.Version > ContainerVersion)
                {
                    WritesBlocked = true;
                    WritesBlockedReason = "conteneur écrit par une version plus récente de ToothVibe";
                    Alert("Ces données ont été écrites par une version plus récente de ToothVibe.\n\n" +
                        "Ce poste passe en LECTURE SEULE : mettez à jour l'application sur ce poste\n" +
                        "avant toute modification, puis fermez et rouvrez ToothVibe.");
                }
                else if (Data.Version < ContainerVersion)
                {
                    UpgradedFromOlder = Data.Version < 1 ? 1 : Data.Version;
                    Data.Version = ContainerVersion;
                }
                return true;
            }
            catch { return false; }
        }

        // Passation d'ecriture multi-poste : le poste lecteur depose une
        // demande (nom du poste uniquement, aucune donnee medicale) ; le
        // poste ecrivain la voit, sauvegarde et libere le verrou.
        public const string HandoverFileName = "handover.request";

        public static string HandoverPath { get { return Path.Combine(DataDir, HandoverFileName); } }

        public static void WriteHandoverRequest()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"machine\":\"").Append(Environment.MachineName.Replace("\\", "\\\\").Replace("\"", "\\\""))
              .Append("\",\"user\":\"").Append((CurrentUser != null ? CurrentUser.DisplayName : Environment.UserName).Replace("\\", "\\\\").Replace("\"", "\\\""))
              .Append("\",\"at\":\"").Append(DateTime.Now.ToString("o")).Append("\"}");
            File.WriteAllText(HandoverPath, sb.ToString(), Encoding.UTF8);
        }

        public static string ReadHandoverRequest()
        {
            try
            {
                if (!File.Exists(HandoverPath)) return null;
                string s = File.ReadAllText(HandoverPath, Encoding.UTF8);
                return s;
            }
            catch { return null; }
        }

        public static void ClearHandoverRequest()
        {
            try { if (File.Exists(HandoverPath)) File.Delete(HandoverPath); } catch { }
        }
    }

    // Praticien utilisable dans l'agenda (info non sensible).
    public class PraticienInfo
    {
        public string Id = "";
        public string DisplayName = "";
        public string Role = "";
        public int Couleur = 0x0E7490;
    }
}
