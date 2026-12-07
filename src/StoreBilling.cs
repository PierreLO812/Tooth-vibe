// Store (partie facturation) : catalogue d'actes, reglements, factures,
// avoirs, echeanciers, debiteurs, remises en banque, journal recettes/
// depenses. RBAC pay.write / pay.void / invoice.issue / invoice.credit /
// catalog.write / compta.write. Les pieces comptables sont conservees
// anonymisees apres un effacement RGPD (obligation de conservation).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace ToothVibe
{
    public static partial class Store
    {
        // ---------------- listes (migration douce depuis v1.0.x) ----------------

        public static void EnsureBillingLists()
        {
            bool changed = false;
            if (Data.Catalog == null) { Data.Catalog = new List<CatalogActe>(); changed = true; }
            if (Data.Payments == null) { Data.Payments = new List<Payment>(); changed = true; }
            if (Data.Invoices == null) { Data.Invoices = new List<Invoice>(); changed = true; }
            if (Data.InvoiceLines == null) { Data.InvoiceLines = new List<InvoiceLine>(); changed = true; }
            if (Data.CreditNotes == null) { Data.CreditNotes = new List<CreditNote>(); changed = true; }
            if (Data.PayPlan == null) { Data.PayPlan = new List<PayPlanEntry>(); changed = true; }
            if (Data.Reminders == null) { Data.Reminders = new List<ReminderLetter>(); changed = true; }
            if (Data.Deposits == null) { Data.Deposits = new List<BankDeposit>(); changed = true; }
            if (Data.Ledger == null) { Data.Ledger = new List<LedgerEntry>(); changed = true; }
            if (Data.Seq == null) { Data.Seq = new Dictionary<string, int>(); changed = true; }
            if (Data.ClosedMonths == null) { Data.ClosedMonths = new List<string>(); changed = true; }
            if (changed && !ReadOnlyMode) Save();
        }

        // ---------------- clôture mensuelle ----------------

        public static bool MonthClosed(string dateYm)
        {
            return Data.ClosedMonths != null && Data.ClosedMonths.Contains(dateYm);
        }

        public static void CloseMonth(string dateYm)
        {
            EnsureBillingLists();
            EnsureCan("compta.write");
            if (Data.ClosedMonths == null) Data.ClosedMonths = new List<string>();
            if (!Data.ClosedMonths.Contains(dateYm))
            {
                Data.ClosedMonths.Add(dateYm);
                Audit("compta.close", "cabinet", "", "Clôture mensuelle de la période " + dateYm + " (verrouillée)");
                Save();
            }
        }

        private static void EnsurePeriodOpen(string dateYm, string perm)
        {
            EnsureCan(perm);
            if (MonthClosed(dateYm))
                throw new Exception("La période " + dateYm + " est clôturée : aucune écriture possible (Paramètres > Facturation).");
        }

        // ---------------- A1 : catalogue d'actes local ----------------

        public static List<CatalogActe> Catalog()
        {
            EnsureBillingLists();
            return Data.Catalog.FindAll(c => c.Actif).OrderBy(c => c.Libelle).ToList();
        }

        public static CatalogActe GetCatalogActe(string id)
        {
            return Data.Catalog != null ? Data.Catalog.FirstOrDefault(c => c.Id == id) : null;
        }

        // Recherche par libelle exact (plan de traitement : duree par defaut).
        public static CatalogActe GetCatalogActeByName(string libelle)
        {
            if (string.IsNullOrEmpty(libelle) || Data.Catalog == null) return null;
            return Data.Catalog.FirstOrDefault(c => c.Actif && c.Libelle == libelle);
        }

        public static CatalogActe SaveCatalogActe(CatalogActe c, bool isNew)
        {
            EnsureBillingLists();
            EnsureCan("catalog.write");
            if (string.IsNullOrEmpty((c.Libelle ?? "").Trim())) throw new Exception("Le libellé de l'acte est obligatoire.");
            if (isNew)
            {
                c.Id = NewId();
                c.Actif = true;
                Data.Catalog.Add(c);
                Audit("catalog.create", "catalogacte", c.Id, "Acte du catalogue créé : " + c.Libelle);
            }
            else
            {
                Audit("catalog.update", "catalogacte", c.Id, "Acte du catalogue modifié : " + c.Libelle);
            }
            Save();
            return c;
        }

        public static void DeactivateCatalogActe(CatalogActe c)
        {
            EnsureCan("catalog.write");
            c.Actif = false;
            Audit("catalog.deactivate", "catalogacte", c.Id, "Acte du catalogue retiré : " + c.Libelle);
            Save();
        }

        // ---------------- A2 : reglements ----------------

        public static Payment SavePayment(Payment p)
        {
            EnsureBillingLists();
            EnsurePeriodOpen((p.Date ?? NowISO()).Substring(0, 7), "pay.write");
            if (string.IsNullOrEmpty(p.Date)) p.Date = Today();
            if (string.Compare(p.Date, Today(), StringComparison.Ordinal) > 0)
                throw new Exception("La date du règlement ne peut pas être dans le futur.");
            if (p.Montant <= 0) throw new Exception("Le montant du règlement doit être positif.");
            if (p.PatientId.Length == 0) throw new Exception("Indiquez le patient concerné.");
            bool isNew = string.IsNullOrEmpty(p.Id);
            if (isNew)
            {
                p.Id = NewId();
                p.CreatedAt = NowISO();
                p.CreatedBy = CurrentUser != null ? CurrentUser.DisplayName : "";
                Patient pat = GetPatient(p.PatientId);
                p.PatientName = pat != null ? pat.FullName() : p.PatientName;
                Data.Payments.Add(p);
            }
            Audit(isNew ? "pay.create" : "pay.update", "payment", p.Id,
                "Règlement de " + QuoteMath.Round2(p.Montant).ToString("0.00") + " EUR (" + p.Mode + ")" +
                (p.Acompte ? " acompte" : ""), p.PatientId);
            Save();
            // Imputation automatique : un reglement non rattache a une facture
            // (et non marque acompte) couvre les factures ouvertes du patient,
            // de la plus ancienne a la plus recente. Le reliquat eventuel reste
            // un avoir/acompte sur le solde du patient. Regle d'imputation
            // classique : jamais d'argent "oublie" sur une facture ouverte.
            if (isNew && p.InvoiceId.Length == 0 && !p.Acompte)
            {
                try { AutoAllocate(p); }
                catch (Exception) { }   // aucune facture ouverte : reste un acompte
            }
            UpdateInvoicePaidStatus(GetInvoice(p.InvoiceId));
            Save();
            return p;
        }

        // Annulation par contre-passation : le reglement reste en base, une
        // ecriture inverse non supprimable le compense. Rien ne disparait.
        public static Payment VoidPayment(Payment p, string reason)
        {
            EnsureBillingLists();
            EnsureCan("pay.void");
            if (p.Voided) throw new Exception("Ce règlement est déjà annulé.");
            if (string.IsNullOrEmpty((reason ?? "").Trim())) throw new Exception("Un motif d'annulation est obligatoire.");
            p.Voided = true;
            p.VoidReason = reason.Trim();
            p.VoidedAt = NowISO();
            // Les statuts des factures concernees repassent a "emise" (le
            // reglement annule ne compte plus dans le solde).
            List<string> touched = new List<string>();
            if (p.InvoiceId.Length > 0) touched.Add(p.InvoiceId);
            if (p.Allocations != null)
                foreach (PayAlloc a in p.Allocations)
                    if (a.InvoiceId.Length > 0) touched.Add(a.InvoiceId);
            Payment counter = new Payment();
            counter.PatientId = p.PatientId;
            counter.PatientName = p.PatientName;
            counter.Date = Today();
            counter.Montant = p.Montant;
            counter.Mode = p.Mode;
            counter.Notes = "Contre-passation du règlement " + p.Id + " (" + reason.Trim() + ")";
            counter.CreatedBy = CurrentUser != null ? CurrentUser.DisplayName : "";
            counter.CreatedAt = NowISO();
            counter.Id = NewId();
            counter.Allocations = new List<PayAlloc>();
            Data.Payments.Add(counter);
            counter.Voided = true;      // l'ecriture inverse ne compte pas non plus
            counter.VoidReason = "contre-passation";
            Audit("pay.void", "payment", p.Id,
                "Règlement annulé par contre-passation (" + reason.Trim() + ")", p.PatientId);
            foreach (string invoiceId in touched)
                UpdateInvoicePaidStatus(GetInvoice(invoiceId));
            Save();
            return counter;
        }

        // Affectations d'un reglement a plusieurs factures.
        public static void AllocatePayment(Payment p, List<PayAlloc> allocs)
        {
            EnsureCan("pay.write");
            double sum = 0;
            foreach (PayAlloc a in allocs) sum += a.Montant;
            if (QuoteMath.Round2(sum) > QuoteMath.Round2(p.Montant))
                throw new Exception("La somme des affectations dépasse le montant du règlement.");
            p.Allocations = allocs;
            Audit("pay.alloc", "payment", p.Id, "Règlement affecté sur " + allocs.Count + " facture(s)", p.PatientId);
            Save();
            foreach (PayAlloc a in allocs) UpdateInvoicePaidStatus(GetInvoice(a.InvoiceId));
            Save();
        }

        // Repartition automatique : impute un reglement non affecte sur les
        // factures ouvertes du patient, de la plus ancienne a la plus recente.
        // Deja appelee par SavePayment pour un reglement sans facture rattachee :
        // rappeler la methode renvoie l'affectation existante (idempotent).
        public static List<PayAlloc> AutoAllocate(Payment p)
        {
            EnsureCan("pay.write");
            if (p.Allocations != null && p.Allocations.Count > 0) return p.Allocations;
            if (p.Voided) throw new Exception("Un règlement annulé ne peut pas être affecté.");
            if (p.Montant <= 0) throw new Exception("Règlement invalide.");
            List<Invoice> open = Data.Invoices
                .Where(i => i.PatientId == p.PatientId && i.Number.Length > 0)
                .OrderBy(i => i.Date)
                .ToList();
            List<PayAlloc> allocs = new List<PayAlloc>();
            double remaining = p.Montant;
            foreach (Invoice i in open)
            {
                if (remaining <= 0.004) break;
                double due = InvoiceDue(i);
                if (due <= 0.004) continue;
                double take = Math.Min(due, remaining);
                PayAlloc a = new PayAlloc();
                a.InvoiceId = i.Id;
                a.Montant = QuoteMath.Round2(take);
                allocs.Add(a);
                remaining = QuoteMath.Round2(remaining - take);
            }
            if (allocs.Count == 0)
                throw new Exception("Aucune facture ouverte pour ce patient : le règlement reste un acompte.");
            AllocatePayment(p, allocs);
            return allocs;
        }

        private static Invoice GetInvoice(string id)
        {
            if (string.IsNullOrEmpty(id) || Data.Invoices == null) return null;
            return Data.Invoices.FirstOrDefault(i => i.Id == id);
        }

        private static void UpdateInvoicePaidStatus(Invoice inv)
        {
            if (inv == null) return;
            double due = InvoiceDue(inv);
            if (due <= 0.004 && inv.Status != "acquittee")
            {
                inv.Status = "acquittee";
                inv.PaidAt = Today();
            }
            else if (due > 0.004 && inv.Status == "acquittee")
            {
                inv.Status = "emise";
                inv.PaidAt = "";
            }
        }

        // ---------------- A3 : factures ----------------

        // Numero sequentiel : FA-<annee de la piece>-00001. L'annee est celle
        // de la date de la piece (facture) ou du jour (avoir, remise).
        public static string NextInvoiceNumber(string prefix, int year)
        {
            EnsureBillingLists();
            string key = prefix + year;
            int n;
            if (!Data.Seq.TryGetValue(key, out n)) n = 0;
            n++;
            Data.Seq[key] = n;
            return prefix + "-" + year + "-" + n.ToString("00000");
        }

        // Brouillon de facture : modifiable tant qu'aucun numero n'est emis.
        public static Invoice SaveInvoiceDraft(Invoice inv, List<InvoiceLine> lines)
        {
            EnsureBillingLists();
            EnsureCan("invoice.issue");
            if (!string.IsNullOrEmpty(inv.Number))
                throw new Exception("Une facture émise est immuable : créez un avoir pour toute correction.");
            bool withTva = Data.Settings.TvaMode == "tva";
            double tht, ttva, tttc;
            InvoiceMath.Compute(lines, withTva, Data.Settings.TauxTva, out tht, out ttva, out tttc);
            inv.TotalHt = tht; inv.TotalTva = ttva; inv.TotalTtc = tttc;
            bool isNew = string.IsNullOrEmpty(inv.Id);
            if (isNew)
            {
                inv.Id = NewId();
                inv.CreatedAt = NowISO();
                inv.CreatedBy = CurrentUser != null ? CurrentUser.DisplayName : "";
                Patient pat = GetPatient(inv.PatientId);
                inv.PatientName = pat != null ? pat.FullName() : inv.PatientName;
                Data.Invoices.Add(inv);
            }
            foreach (InvoiceLine old in Data.InvoiceLines.FindAll(l => l.InvoiceId == inv.Id)) Data.InvoiceLines.Remove(old);
            int pos = 0;
            foreach (InvoiceLine l in lines)
            {
                InvoiceLine copy = new InvoiceLine();
                copy.Id = NewId(); copy.InvoiceId = inv.Id; copy.Position = pos++;
                copy.Libelle = l.Libelle; copy.ToothFdi = l.ToothFdi; copy.ActeId = l.ActeId;
                copy.QuoteLineId = l.QuoteLineId;
                copy.Qte = l.Qte; copy.PrixUnitaireHt = l.PrixUnitaireHt;
                copy.TvaTaux = l.TvaTaux; copy.TotalHt = l.TotalHt;
                Data.InvoiceLines.Add(copy);
            }
            Audit(isNew ? "invoice.draft" : "invoice.draft.update", "invoice", inv.Id,
                "Brouillon de facture (" + inv.TotalTtc.ToString("0.00") + " EUR)", inv.PatientId);
            Save();
            return inv;
        }

        // Emission : attribution du numero sequentiel, immuabilite.
        public static Invoice IssueInvoice(Invoice inv)
        {
            EnsureBillingLists();
            EnsurePeriodOpen((inv.Date ?? Today()).Substring(0, 7), "invoice.issue");
            EnsureCan("invoice.issue");
            if (!string.IsNullOrEmpty(inv.Number))
                throw new Exception("Cette facture est déjà émise (numéro " + inv.Number + ") : elle est immuable.");
            if (inv.Date.Length == 0) inv.Date = Today();
            // pas d'antidatage ni de postdatage : la date d'une facture emise
            // est le jour de l'emission, jamais avant la derniere facture
            // emise (les mois clôturés restent bloqués).
            if (string.Compare(inv.Date, Today(), StringComparison.Ordinal) > 0)
                throw new Exception("La date de la facture ne peut pas être dans le futur.");
            string latestIssued = "";
            foreach (Invoice i in Data.Invoices)
                if (i.Number.Length > 0 && string.Compare(i.Date, latestIssued, StringComparison.Ordinal) > 0)
                    latestIssued = i.Date;
            if (latestIssued.Length > 0 && string.Compare(inv.Date, latestIssued, StringComparison.Ordinal) < 0)
                throw new Exception("La date de la facture ne peut pas précéder la dernière facture émise (" +
                    latestIssued + ") : pas d'antidatage.");
            DateTime invDate;
            int invYear = DateTime.TryParseExact(inv.Date, "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out invDate) ? invDate.Year : DateTime.Now.Year;
            inv.Number = NextInvoiceNumber("FA", invYear);
            inv.Status = "emise";
            Patient pat = GetPatient(inv.PatientId);
            if (pat != null) inv.PatientName = pat.FullName();
            Audit("invoice.issue", "invoice", inv.Id,
                "Facture " + inv.Number + " émise (" + inv.TotalTtc.ToString("0.00") + " EUR)", inv.PatientId);
            Save();
            return inv;
        }

        // Avoir : seule facon de corriger une facture emise.
        public static CreditNote IssueCreditNote(Invoice inv, double montantTtc, string motif)
        {
            EnsureBillingLists();
            EnsureCan("invoice.credit");
            if (string.IsNullOrEmpty(inv.Number)) throw new Exception("Un avoir ne concerne qu'une facture émise.");
            if (montantTtc <= 0) throw new Exception("Le montant de l'avoir doit être positif.");
            if (string.IsNullOrEmpty((motif ?? "").Trim())) throw new Exception("Le motif de l'avoir est obligatoire.");
            if (QuoteMath.Round2(montantTtc) > QuoteMath.Round2(InvoiceDue(inv) + PaidTotal(inv.Id)))
                throw new Exception("Le montant de l'avoir dépasse le total de la facture.");
            CreditNote note = new CreditNote();
            note.Id = NewId();
            note.PatientId = inv.PatientId;
            note.PatientName = inv.PatientName;
            note.Number = NextInvoiceNumber("AV", DateTime.Now.Year);
            note.InvoiceId = inv.Id;
            note.Date = Today();
            note.MontantTtc = QuoteMath.Round2(montantTtc);
            note.Motif = motif.Trim();
            note.CreatedBy = CurrentUser != null ? CurrentUser.DisplayName : "";
            note.CreatedAt = NowISO();
            Data.CreditNotes.Add(note);
            Audit("invoice.credit", "creditnote", note.Id,
                "Avoir " + note.Number + " sur facture " + inv.Number + " (" + note.MontantTtc.ToString("0.00") + " EUR) : " + note.Motif,
                inv.PatientId);
            Save();
            return note;
        }

        public static List<Invoice> InvoicesForPatient(string patientId)
        {
            return Data.Invoices.Where(i => i.PatientId == patientId).OrderByDescending(i => i.CreatedAt).ToList();
        }

        public static double PaidTotal(string invoiceId)
        {
            double sum = 0;
            foreach (Payment p in Data.Payments)
            {
                if (p.Voided) continue;
                if (p.InvoiceId == invoiceId) sum += p.Montant;
                if (p.Allocations != null)
                    foreach (PayAlloc a in p.Allocations)
                        if (a.InvoiceId == invoiceId) sum += a.Montant;
            }
            return sum;
        }

        public static double CreditTotal(string invoiceId)
        {
            double sum = 0;
            foreach (CreditNote c in Data.CreditNotes) if (c.InvoiceId == invoiceId) sum += c.MontantTtc;
            return sum;
        }

        // Solde restant du d'une facture.
        public static double InvoiceDue(Invoice inv)
        {
            if (inv == null) return 0;
            return QuoteMath.Round2(inv.TotalTtc - PaidTotal(inv.Id) - CreditTotal(inv.Id));
        }

        // Solde global du patient : factures EMISES - reglements (toutes
        // affectations confondues, acomptes inclus) - avoirs. Juste au
        // centime. Les brouillons (non emis) ne sont pas des dettes.
        public static double PatientBalance(string patientId)
        {
            EnsureBillingLists();
            double sum = 0;
            foreach (Invoice i in Data.Invoices)
                if (i.PatientId == patientId && i.Number.Length > 0) sum += i.TotalTtc;
            foreach (Payment p in Data.Payments)
                if (!p.Voided && p.PatientId == patientId) sum -= p.Montant;
            foreach (CreditNote c in Data.CreditNotes)
                if (c.PatientId == patientId) sum -= c.MontantTtc;
            return QuoteMath.Round2(sum);
        }

        // ---------------- echeancier depuis un devis accepte ----------------

        public static List<PayPlanEntry> GeneratePayPlan(Quote q, int count, int gapMonths, double firstPct)
        {
            EnsureBillingLists();
            EnsureCan("pay.write");
            if (q == null) throw new Exception("Devis introuvable.");
            if (q.Status != "accepte") throw new Exception("Seul un devis accepté peut générer un échéancier.");
            if (count < 1 || count > 24) throw new Exception("Nombre d'échéances invalide (1 à 24).");
            if (firstPct < 0 || firstPct > 100) throw new Exception("Pourcentage d'acompte invalide.");
            double total = q.TotalTtc;
            List<PayPlanEntry> plan = new List<PayPlanEntry>();
            double first = QuoteMath.Round2(total * firstPct / 100.0);
            double rest = QuoteMath.Round2(total - first);
            // echeance 1 : acompte eventuel, due immediatement
            if (first > 0)
            {
                PayPlanEntry e = new PayPlanEntry();
                e.Id = NewId(); e.PatientId = q.PatientId; e.QuoteId = q.Id;
                e.DueDate = DateTime.Today.ToString("yyyy-MM-dd");
                e.Montant = first;
                plan.Add(e);
            }
            // echeances suivantes : echeances egales, la derniere absorbe
            // l'arrondi pour que la somme soit exactement le total du devis
            int installments = first > 0 ? count - 1 : count;
            if (installments > 0)
            {
                double each = QuoteMath.Round2(rest / installments);
                double remaining = rest;
                for (int i = 0; i < installments; i++)
                {
                    double amount = i == installments - 1 ? remaining : each;
                    PayPlanEntry e = new PayPlanEntry();
                    e.Id = NewId(); e.PatientId = q.PatientId; e.QuoteId = q.Id;
                    e.DueDate = DateTime.Today.AddMonths(gapMonths * (i + 1)).ToString("yyyy-MM-dd");
                    e.Montant = amount;
                    remaining = QuoteMath.Round2(remaining - amount);
                    plan.Add(e);
                }
            }
            foreach (PayPlanEntry e in plan) Data.PayPlan.Add(e);
            Audit("pay.plan", "quote", q.Id, "Échéancier de " + plan.Count + " échéance(s) généré (devis " + q.Number + ")", q.PatientId);
            Save();
            return plan;
        }

        public static void MarkPlanEntryPaid(PayPlanEntry e, Payment p)
        {
            EnsureCan("pay.write");
            e.Regle = true;
            e.PaidAt = Today();
            e.PaymentId = p != null ? p.Id : "";
            Audit("pay.plan.paid", "payplan", e.Id, "Échéance réglée (" + e.Montant.ToString("0.00") + " EUR)", e.PatientId);
            Save();
        }

        // ---------------- A4 : debiteurs et relances ----------------

        public class DebtorInfo
        {
            public string PatientId = "";
            public string Name = "";
            public double Due = 0;
            public DateTime OldestInvoice = DateTime.MinValue;
            public int LastReminderLevel = 0;
            public DateTime LastReminderAt = DateTime.MinValue;
            public string Phone = "";
            public string Email = "";
            public string Address = "";
        }

        public static List<DebtorInfo> Debtors()
        {
            EnsureBillingLists();
            List<DebtorInfo> list = new List<DebtorInfo>();
            Dictionary<string, DebtorInfo> map = new Dictionary<string, DebtorInfo>();
            foreach (Invoice i in Data.Invoices)
            {
                // un brouillon n'est pas une piece emise : jamais une dette,
                // jamais une relance. Seules les factures numerotees comptent.
                if (i.Number.Length == 0) continue;
                double due = InvoiceDue(i);
                if (due <= 0.004) continue;
                DebtorInfo d;
                if (!map.TryGetValue(i.PatientId, out d))
                {
                    Patient p = GetPatient(i.PatientId);
                    if (p == null) continue;   // dossier efface : piece comptable anonymisee, pas de relance
                    d = new DebtorInfo();
                    d.PatientId = i.PatientId;
                    d.Name = p.FullName();
                    d.Phone = p.Telephone; d.Email = p.Email; d.Address = p.Adresse;
                    map[i.PatientId] = d;
                    list.Add(d);
                }
                d.Due = QuoteMath.Round2(d.Due + due);
                DateTime di;
                if (DateTime.TryParse(i.Date, out di) && (d.OldestInvoice == DateTime.MinValue || di < d.OldestInvoice))
                    d.OldestInvoice = di;
            }
            foreach (DebtorInfo d in list)
            {
                foreach (ReminderLetter r in Data.Reminders)
                {
                    if (r.PatientId != d.PatientId) continue;
                    DateTime dr;
                    if (DateTime.TryParse(r.Date, out dr) && dr > d.LastReminderAt)
                    {
                        d.LastReminderAt = dr;
                        d.LastReminderLevel = r.Niveau;
                    }
                }
            }
            list.RemoveAll(d => d.Due <= 0.004);
            return list.OrderByDescending(d => d.Due).ToList();
        }

        public static void SaveReminderLetter(ReminderLetter r)
        {
            EnsureBillingLists();
            EnsureCan("pay.write");
            if (!Debtors().Exists(d => d.PatientId == r.PatientId))
                throw new Exception("Aucune facture émise impayée pour ce patient : une relance ne concerne qu'une dette réelle.");
            r.Id = NewId();
            r.Date = Today();
            r.CreatedBy = CurrentUser != null ? CurrentUser.DisplayName : "";
            r.CreatedAt = NowISO();
            Data.Reminders.Add(r);
            Audit("pay.reminder", "reminder", r.Id, "Relance niveau " + r.Niveau + " envoyée", r.PatientId);
            Save();
        }

        // ---------------- A5 : remises en banque ----------------

        public static List<Payment> UndepositedPayments(string mode)
        {
            return Data.Payments.FindAll(p => !p.Voided && p.DepositId.Length == 0 && p.Mode == mode && p.Montant > 0);
        }

        public static BankDeposit CreateDeposit(string mode, List<Payment> payments)
        {
            EnsureBillingLists();
            EnsureCan("pay.write");
            BankDeposit d = new BankDeposit();
            d.Id = NewId();
            // validation AVANT le numero : un refus ne doit pas consommer
            // la sequence RB.
            if (payments == null || payments.Count == 0) throw new Exception("Sélectionnez au moins un règlement.");
            List<Payment> depositable = new List<Payment>();
            foreach (Payment p in payments)
            {
                if (p.Voided || p.DepositId.Length > 0) continue;
                depositable.Add(p);
            }
            if (depositable.Count == 0) throw new Exception("Aucun règlement remisable dans la sélection.");
            d.Number = NextInvoiceNumber("RB", DateTime.Now.Year);
            d.Date = Today();
            d.Mode = mode;
            d.CreatedBy = CurrentUser != null ? CurrentUser.DisplayName : "";
            d.CreatedAt = NowISO();
            double total = 0;
            foreach (Payment p in depositable)
            {
                p.DepositId = d.Id;
                d.PaymentIds.Add(p.Id);
                total += p.Montant;
            }
            d.Total = QuoteMath.Round2(total);
            Data.Deposits.Add(d);
            Audit("deposit.create", "deposit", d.Id,
                "Remise en banque " + d.Number + " (" + d.Mode + ") : " + d.Total.ToString("0.00") + " EUR sur " + d.PaymentIds.Count + " règlement(s)");
            Save();
            return d;
        }

        public static void ReconcileDeposit(BankDeposit d, double amount, string date)
        {
            EnsureCan("pay.write");
            d.ReconciledAmount = QuoteMath.Round2(amount);
            d.ReconciledAt = string.IsNullOrEmpty(date) ? Today() : date;
            Audit("deposit.reconcile", "deposit", d.Id,
                "Remise " + d.Number + " rapprochée : " + d.ReconciledAmount.ToString("0.00") + " EUR (relevé du " + d.ReconciledAt + ")");
            Save();
        }

        // ---------------- B7 : journal recettes/depenses ----------------

        public static LedgerEntry SaveLedgerEntry(LedgerEntry e)
        {
            EnsureBillingLists();
            EnsureCan("compta.write");
            if (e.Montant <= 0) throw new Exception("Le montant doit être positif.");
            e.Id = NewId();
            e.CreatedAt = NowISO();
            e.CreatedBy = CurrentUser != null ? CurrentUser.DisplayName : "";
            if (e.Date.Length == 0) e.Date = Today();
            Data.Ledger.Add(e);
            Audit("compta.entry", "ledger", e.Id,
                (e.Kind == "recette" ? "Recette" : "Dépense") + " : " + e.Montant.ToString("0.00") + " EUR (" + e.Categorie + ")");
            Save();
            return e;
        }

        // ---------------- RGPD : anonymisation comptable ----------------

        // Les pieces comptables (factures, reglements, avoirs) sont CONSERVEES
        // mais anonymisees apres un effacement RGPD : obligation legale de
        // conservation comptable. Les montants et dates restent exacts.
        public static void AnonymizeBillingFor(string patientId)
        {
            foreach (Invoice i in (Data.Invoices ?? new List<Invoice>()))
                if (i.PatientId == patientId) i.PatientName = "Patient effacé (RGPD)";
            foreach (Payment p in (Data.Payments ?? new List<Payment>()))
                if (p.PatientId == patientId) p.PatientName = "Patient effacé (RGPD)";
            foreach (CreditNote c in (Data.CreditNotes ?? new List<CreditNote>()))
                if (c.PatientId == patientId) c.PatientName = "Patient effacé (RGPD)";
            if (Data.PayPlan != null) Data.PayPlan.RemoveAll(e => e.PatientId == patientId);
            if (Data.Reminders != null) Data.Reminders.RemoveAll(r => r.PatientId == patientId);
        }
    }

    // Calculs de facture : ARITHMETIQUE DECIMALE. Les doubles binaires
    // derivent au centime sur les demi-centimes (45,505 x 2 = 91,00 en
    // binaire alors que la regle commerciale donne 91,01). On calcule chaque
    // ligne en decimal (arrondi AwayFromZero) puis on rend des doubles.
    public static class InvoiceMath
    {
        public static void Compute(List<InvoiceLine> lines, bool withTva, double defaultRate,
                                   out double totalHt, out double totalTva, out double totalTtc)
        {
            decimal ht = 0m, tva = 0m;
            if (lines != null)
            {
                foreach (InvoiceLine l in lines)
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
}
