# ToothVibe — Conformite RGPD (documentation)

## Principes retenus

**Minimisation et localite.** Toutes les donnees (dossiers patients, fichiers,
parametres) restent sur l'ordinateur du cabinet, dans
`%APPDATA%\ToothVibe\` (fichier `data.json` + dossier `files\`).
Aucun envoi vers un serveur n'a lieu, sauf usage explicite du conseiller IA
(voir plus bas) et uniquement apres consentement du patient.

**Base legale.** Le traitement des donnees de sante dans le cadre du suivi des
patients releve de l'obligation legale du praticien (dossier patient) ; chaque
usage optionnel (IA) est gate par un consentement **specifique et revocable**
par patient (onglet Consentements du dossier).

## Mesures techniques integrees

1. **Comptes et roles** — trois roles : praticien, assistante, administrateur.
   Mots de passe jamais stockes en clair : PBKDF2 (100 000 iterations, sel
   aleatoire de 16 octets, SHA-256 via `Rfc2898DeriveBytes`). Comparaison en
   temps constant.
2. **Verrouillage automatique** — apres inactivite reglable (parametre cabinet),
   l'application se verrouille et exige le mot de passe. Journalise.
3. **Journal d'audit** — chaque evenement sensible (creation/suppression de
   dossier, export, effacement, connexion/deconnexion, verrouillage, envoi IA,
   mouvements de stock) est enregistre avec horodatage ISO et auteur.
4. **Droit d'acces / portabilite** — export d'un dossier patient complet en
   JSON (donnees + fichiers) depuis l'onglet correspondant.
5. **Droit a l'oubli (art. 17)** — effacement **definitif** du dossier,
   doublement confirme par la saisie exacte du nom du patient ; les fichiers
   attaches sont detruits, l'evenement (et son horodatage) reste seul dans le
   journal.
6. **Pseudonymisation IA** — avant tout envoi au conseiller IA, le contexte est
   passe dans `Pseudonymizer` : noms, prenoms, date de naissance, numero de
   dossier, telephone, email, adresse sont remplaces par des jetons
   (`[PATIENT_A]`, `[DN_A]`, `[TEL_A]`...). Le patient doit avoir consenti
   explicitement au partage avec un service d'IA (case dediee, enregistree
   dans l'onglet Consentements). L'utilisateur voit **exactement** la requete
   envoyee avant confirmation, et peut refuser.

## Conseiller IA — garde-fous

- Desactive par defaut ; URL et cle configurees par l'administrateur.
- Le prompt systeme interdit formellement au modele d'etablir un diagnostic,
  de detecter une pathologie sur une image, ou de prescrire.
- **Aucune image n'est jamais envoyee.** Seul du texte pseudonymise part.
- Chaque envoi est journalise (auteur, patient, horodatage) et le brouillon
  recu porte un avertissement permanent : "relire et modifier avant usage".

## Ce que cette edition ne couvre pas

- Le dossier `files\` et `data.json` ne sont **pas chiffres** : la
  confidentialite au repos depend du chiffrement du disque (BitLocker/
  chiffrement professionnel du poste), a activer au niveau du systeme.
- Pas de journalisation d'acces OS (anti-intrusion) : la Journalisation
  integre couvre les actions applicatives.
- Les sauvegardes sont de la responsabilite du cabinet (voir README) ;
  ToothVibe affiche le chemin des donnees mais ne fait pas de sauvegarde
  automatique dans cette edition.
