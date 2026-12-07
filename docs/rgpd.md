# ToothVibe — Conformité RGPD (documentation)

## Principes retenus

**Minimisation et localité.** Toutes les données (dossiers patients, agenda,
facturation, devis, courriers, ordonnances, commandes laboratoire, stock, images,
scans, journaux, paramètres) restent sur l'ordinateur du cabinet ou sur le dossier
réseau configuré (NAS), dans `%APPDATA%\ToothVibe\` par défaut. Aucun envoi vers un
serveur n'a lieu, sauf usage explicite du conseiller IA (voir plus bas),
uniquement après accord de l'utilisateur et pseudonymisation.

**Base légale.** Le traitement des données de santé dans le cadre du suivi des
patients relève de l'obligation légale du praticien (dossier patient) ; chaque
usage optionnel (IA) est conditionné par un consentement **spécifique et
révocable** par patient (onglet Consentements du dossier).

## Mesures techniques intégrées

1. **Chiffrement au repos intégral** — le conteneur `data.tvdb`, chaque fichier
   importé (`files\`, radios, scans, documents) et tous les secrets (clé IA,
   accès fournisseurs) sont chiffrés en **AES-256-CBC + HMAC-SHA256**
   (encrypt-then-MAC) : toute altération est détectée avant déchiffrement.
   La clé maîtresse aléatoire est protégée par **Windows DPAPI (CurrentUser)**
   et par un **code de récupération admin** à haute entropie (120 bits
   d'aléa, base32 sans caractères ambigus), affiché une seule fois à
   l'installation avec copie et confirmation obligatoires. PBKDF2-HMAC-SHA256,
   310 000 itérations, sel de 16 octets. Les écritures sont atomiques avec repli
   automatique sur le dernier instantané sain.
2. **Comptes et rôles** — praticien, assistante, administrateur. Les droits
   sont vérifiés **dans la couche d'accès aux données** (pas seulement des menus
   grisés). Mots de passe jamais stockés en clair : PBKDF2-HMAC-SHA256,
   310 000 itérations, sel aléatoire de 16 octets, comparaison en temps
   constant ; les anciens hashs sont mis à niveau silencieusement au login.
3. **Verrouillage plein écran** — bouton cadenas, F12, inactivité réglable et
   verrouillage de session Windows. Le voile masque tout contenu patient ;
   seul le mot de passe le lève (Fermer / Échap / Alt+F4 ne déverrouillent
   jamais). Après 5 échecs : délai croissant (2 s, 4 s, 8 s... plafond 5 min),
   consigné au journal.
4. **Journal d'audit chaîné** — chaque événement sensible (création,
   modification, suppression, export, effacement, connexion, verrouillage,
   envoi IA, mouvements de stock, installation de licence) est enregistré avec
   horodatage, auteur et **hachage de l'entrée précédente** : toute
   falsification ou suppression est détectable (vérification d'intégrité dans
   Paramètres > RGPD).
5. **Droit d'accès / portabilité (art. 15, 20)** — export d'un dossier complet
   depuis la fiche patient : archive ZIP contenant un **résumé PDF**, les
   **données JSON** (dont factures, règlements, avoirs, échéanciers, courriers,
   ordonnances, commandes laboratoire) et les **fichiers d'origine** non chiffrés.
6. **Droit à l'oubli (art. 17)** — effacement **définitif** du dossier, doublement
   confirmé par la saisie exacte du nom du patient. ToothVibe supprime alors :
   - identité, odontogramme, actes, devis, consentements, historique IA ;
   - l'agenda du patient, ses échéanciers de paiement et ses lettres de
     relance sont supprimés ;
   - **les pièces comptables (factures, avoirs, règlements, journal de
     caisse) sont conservées mais anonymisées** — le lien avec l'identité est
     détruit et remplacé par la mention « Patient effacé (RGPD) » : la
     comptabilité du cabinet reste juste et auditable (obligation légale de
     conservation), sans données personnelles identifiables ; les courriers
     et ordonnances archivés sont supprimés ;
   - les fichiers physiques de façon sécurisée (écrasement puis suppression,
     métadonnées incluses), avec un balayage de contrôle garantissant
     **zéro fichier orphelin** ;
   - **l'historique d'audit du dossier est anonymisé** : l'action, la date et
     l'auteur sont conservés, mais tout résumé nominatif, numéro de dossier
     et NIR disparaissent ; la chaîne d'empreintes est reconstruite et
     l'événement d'effacement est enregistré ;
   - **le dernier instantané de sécurité (`data.tvdb.bak`) est régénéré** à
     partir de l'état effacé : plus aucune trace du patient dans les données
     vivantes ou leur secours immédiat ;
   - **les archives de sauvegarde (`.tvbak`) créées avant l'effacement
     contiennent encore le dossier** : ToothVibe les détecte et affiche un
     avertissement obligatoire listant chaque archive, avec le choix de les
     supprimer de façon sécurisée ou de créer une sauvegarde propre
     post-effacement. **Tant qu'une archive antérieure existe, l'oubli n'est
     pas total** : l'application ne prétend jamais le contraire.
7. **Durée de conservation** — réglable (Paramètres > RGPD) ; le registre des
   traitements et l'écran de vérification d'intégrité sont dans le même onglet.
8. **Pseudonymisation IA** — avant tout envoi au conseiller IA, le contexte est
   passé dans `Pseudonymizer` : noms, prénoms, date de naissance, numéro de
   dossier, téléphone, e-mail, adresse et **numéro de sécurité sociale (NIR)**
   sont remplacés par des jetons (`[PATIENT_A]`, `[DN_A]`, `[TEL_A]`,
   `[NIR_A]`...). L'utilisateur voit **exactement** la requête envoyée avant
   confirmation et peut refuser.

## Rappels de rendez-vous — garde-fous

- ToothVibe **n'envoie jamais de SMS ni d'e-mail automatiquement** : aucun
  numéro ni adresse de contact ne quitte le cabinet sans action explicite.
- L'agenda fournit une **liste à rappeler** (rendez-vous à confirmer) et des
  relances imprimables ; l'envoi d'un e-mail, s'il est choisi, passe par le
  logiciel de messagerie du poste, **sous le contrôle de l'utilisateur**.

## Conseiller IA — garde-fous

- Désactivé par défaut ; endpoint, modèle et clé configurés par
  l'administrateur (compatible OpenAI / Mistral).
- Le prompt système interdit formellement au modèle d'établir un diagnostic,
  de détecter une pathologie sur une image, ou de prescrire. **Aucune image
  n'est jamais envoyée** ; seul du texte pseudonymisé part.
- Chaque envoi exige un accord explicite et est journalisé (auteur, dossier
  pseudonymisé, horodatage) ; le brouillon reçu porte un avertissement
  permanent : « relire et modifier avant usage ».

## Sauvegardes et pérennité

- Sauvegardes **chiffrées** automatiques : quotidienne + à la fermeture si
  activée, **hebdomadaire le lundi et mensuelle le 1er du mois** en plus de la
  quotidienne, rotation 7 quotidiennes / 4 hebdomadaires / 12 mensuelles,
  vers un dossier local ou réseau au choix du cabinet.
- Restauration d'un clic : l'intégrité de l'archive est vérifiée avant tout
  remplacement et un instantané de sécurité de l'état actuel est pris.
- Sur NAS, verrou mono-écrivain : un seul poste écrit, les autres consultent ;
  coupure réseau = **bascule en lecture seule avec message, y compris en cours
  de session** (jamais de perte ni de conflit d'écriture).

## Ce que ToothVibe ne couvre pas

- La sécurité physique du poste (verrouillage du bureau, BitLocker sur le
  disque système) et les accès au NAS restent sous la responsabilité du
  cabinet ; ToothVibe chiffre ses propres fichiers mais pas le disque entier.
- La Journalisation couvre les actions applicatives, pas les événements
  système d'exploitation.
- L'éditeur ne voit jamais vos données : aucune télémétrie n'est envoyée
  (la vérification de mise à jour facultative ne transmet que la version).
