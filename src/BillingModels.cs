// Modele de facturation : catalogue d'actes local (A1), reglements (A2),
// factures et notes d'honoraires (A3), dossiers debiteurs (A4), remises en
// banque (A5), avoirs et echeanciers. Tout vit dans le conteneur chiffre.
using System;
using System.Collections.Generic;

namespace ToothVibe
{
    // A1 : acte du catalogue local (tarifs saisis par l'utilisateur).
    public class CatalogActe
    {
        public string Id = "";
        public string Code = "";                 // code interne (facultatif)
        public string Libelle = "";
        public bool Dents = false;               // dents concernees oui/non
        public double PrixHt = 0;               // prix par defaut HT
        public double PrixTtc = 0;               // prix par defaut TTC (0 = calcule)
        public int DureeMin = 30;               // duree par defaut (agenda)
        public string ApptTypeId = "";           // type de rendez-vous associe
        public string Categorie = "";
        public string DevisModele = "";          // modele de devis associe
        public bool Actif = true;
    }

    // A2 : reglement / encaissement.
    public class Payment
    {
        public string Id = "";
        public string PatientId = "";
        public string PatientName = "";          // anonymisable (RGPD : conserve)
        public string Date = "";                 // yyyy-MM-dd
        public double Montant = 0;
        public string Mode = "especes";          // especes | cheque | carte | virement | prelevement | autre
        public string ChequeBanque = "";
        public string ChequeNumero = "";
        public string ChequeEcheance = "";       // yyyy-MM-dd (encaissement differe)
        public bool Acompte = false;             // acompte / avance
        public string InvoiceId = "";            // affectation principale (facultatif)
        public List<PayAlloc> Allocations = new List<PayAlloc>();
        public bool Voided = false;              // annule par contre-passation
        public string VoidReason = "";
        public string VoidedAt = "";
        public string DepositId = "";             // remise en banque (A5)
        public string Notes = "";
        public string CreatedBy = "";
        public string CreatedAt = "";
    }

    // affectation d'un reglement a une facture/une ligne d'acte
    public class PayAlloc
    {
        public string InvoiceId = "";
        public double Montant = 0;
    }

    // A3 : facture / note d'honoraires. IMMUABLE apres emission :
    // toute correction se fait par avoir (CreditNote).
    public class Invoice
    {
        public string Id = "";
        public string PatientId = "";
        public string PatientName = "";          // anonymisable, conserve pour la comptabilite
        public string Number = "";               // FA-2024-00001, sequentiel sans trou par annee
        public string Date = "";                 // yyyy-MM-dd
        public string Status = "emise";          // emise | acquittee
        public string PaidAt = "";               // date d'acquittement total
        public double TotalHt = 0;
        public double TotalTva = 0;
        public double TotalTtc = 0;
        public string Notes = "";
        public string QuoteId = "";              // devis d'origine (facultatif)
        public string CreatedBy = "";
        public string CreatedAt = "";
        public bool Voided = false;              // jamais : voir avoir
    }

    public class InvoiceLine
    {
        public string Id = "";
        public string InvoiceId = "";
        public int Position = 0;
        public string Libelle = "";
        public int ToothFdi = 0;
        public string ActeId = "";               // ligne du catalogue (facultatif)
        public string QuoteLineId = "";          // ligne de devis realisee
        public double Qte = 1;
        public double PrixUnitaireHt = 0;
        public double TvaTaux = 0;
        public double TotalHt = 0;
    }

    // A3 : avoir (correction d'une facture emise).
    public class CreditNote
    {
        public string Id = "";
        public string PatientId = "";
        public string PatientName = "";
        public string Number = "";                // AV-2024-00001
        public string InvoiceId = "";
        public string Date = "";
        public double MontantTtc = 0;
        public string Motif = "";
        public string CreatedBy = "";
        public string CreatedAt = "";
    }

    // A2 : echeancier de reglements genere depuis un devis accepte.
    public class PayPlanEntry
    {
        public string Id = "";
        public string PatientId = "";
        public string QuoteId = "";
        public string DueDate = "";              // yyyy-MM-dd
        public double Montant = 0;
        public bool Regle = false;
        public string PaidAt = "";
        public string PaymentId = "";
    }

    // A4 : relance d'un debiteur (historisee).
    public class ReminderLetter
    {
        public string Id = "";
        public string PatientId = "";
        public int Niveau = 1;                    // 1, 2, 3
        public string Date = "";
        public string Body = "";                 // texte envoye
        public string CreatedBy = "";
        public string CreatedAt = "";
    }

    // A5 : remise en banque (cheques / especes).
    public class BankDeposit
    {
        public string Id = "";
        public string Number = "";               // RB-2024-00001
        public string Date = "";
        public string Mode = "cheque";           // cheque | especes
        public double Total = 0;
        public List<string> PaymentIds = new List<string>();
        public bool Deposee = false;
        public string ReconciledAt = "";         // rapprochement manuel
        public double ReconciledAmount = 0;
        public string CreatedBy = "";
        public string CreatedAt = "";
    }

    // B7 : comptabilite legere recettes/depenses.
    public class LedgerEntry
    {
        public string Id = "";
        public string Kind = "depense";          // recette | depense
        public string Date = "";
        public string Categorie = "";
        public string Libelle = "";
        public double Montant = 0;
        public string CreatedBy = "";
        public string CreatedAt = "";
    }
}
