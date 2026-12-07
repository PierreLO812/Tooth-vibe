// Modules cliniques (v1.1.0) : courriers et documents types (A7),
// ordonnances (A8), bons de laboratoire (A9). Tout vit dans le conteneur
// chiffre ; les courriers archives le sont aussi comme fichiers chiffres
// du dossier patient.
using System;
using System.Collections.Generic;

namespace ToothVibe
{
    // A7 : courrier / document type produit pour un patient.
    public class Letter
    {
        public string Id = "";
        public string PatientId = "";
        public string Titre = "";              // titre du modele
        public string Kind = "courrier";      // courrier | attestation | certificat | convocation | relance | consentement
        public string Body = "";               // texte final (fusion faite)
        public string Signataire = "";         // praticien signataire (jamais l'assistante)
        public string CreatedBy = "";
        public string CreatedAt = "";
        public string PFileId = "";            // copie archivee chiffree dans Documents
    }

    // A8 : ligne d'ordonnance (redaction libre, aucune base de medicaments).
    public class RxLine
    {
        public string Medicament = "";
        public string Posologie = "";
        public string Duree = "";
    }

    // A8 : ordonnance. Aucun controle d'interaction, aucune certification :
    // redaction libre sous la responsabilite du praticien.
    public class Prescription
    {
        public string Id = "";
        public string PatientId = "";
        public string Date = "";               // yyyy-MM-dd
        public List<RxLine> Lines = new List<RxLine>();
        public string Notes = "";
        public string PrescriberRpps = "";     // RPPS du prescripteur, fige a la creation
        public string CreatedBy = "";
        public string CreatedAt = "";
    }

    // A9 : bon de commande de travail pour un laboratoire de prothese.
    public class LabOrder
    {
        public string Id = "";
        public string Number = "";             // LB-<annee>-<seq>
        public string PatientId = "";
        public string LabName = "";            // laboratoire (fiche fournisseur ou texte libre)
        public string WorkType = "";           // type de travail (couronne, bridge, prothese...)
        public string Teeth = "";              // dents (FDI, texte libre)
        public string Shade = "";              // teinte
        public string Material = "";           // materiau
        public string Impression = "";         // empreinte remise (texte)
        public string Instructions = "";
        public string SentAt = "";             // yyyy-MM-dd
        public string TryDate = "";            // date d'essayage prevue
        public string DueDate = "";            // date de livraison prevue
        public string Status = "envoye";       // envoye | recu | a_refaire
        public string ReceivedAt = "";
        public string CreatedBy = "";
        public string CreatedAt = "";
    }
}
