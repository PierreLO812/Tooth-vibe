# Changelog

## 1.1.0 — Agenda, facturation et modules cliniques

### Agenda (nouveau module)
- Agenda multi-praticiens : vues jour / semaine / mois, **périmètre par
  praticien** (chaque praticien ne voit et ne modifie que ses rendez-vous ;
  l'administrateur voit tout), rendez-vous tout(status : prévu, honoré,
  absent, annulé), raison, notes.
- **Recherche de créneaux libres** avec filtres praticien / type de
  rendez-vous, **rappel des créneaux de la semaine** dans la page d'accueil.
- Gestion des **absences et congés** par praticien (plages horaires).
- **Tâches de cabinet** avec échéances (dont création automatique « Retour de
  laboratoire » à l'envoi d'une commande laboratoire).
- Jours fériés français calculés (y compris lundi de Pâques, jours du
  1er/8 mai, 14 juillet, 11 novembre, Noël, etc.) — le lundi de Pâques est
  bien férié, le mardi suivant ne l'est pas (testé).

### Facturation (nouveau module)
- **Catalogue d'actes** (nom, tarif, tarif urgence, durée par défaut),
  **facturation française** : numérotation FA-année-séquentiel, mentions
  TVA ou **franchise « TVA non applicable, art. 293 B du CGI »**, facture
  acquittée le cas échéant.
- **Brouillon modifiable, facture émise immuable** ; avoirs numérotés AV,
  plafonnés au total payé (une assistante ne peut pas émettre d'avoir) ;
  contre-passation des règlements avec motif obligatoire.
- **Règlements multi-modes** (chèque, virement, CB, espèces, autre),
  affectation manuelle ou automatique aux factures, **bordereau de remise
  de chèques**, lettrage/rapprochement.
- **Échéanciers de paiement** (paiement en plusieurs fois, somme exacte
  garantie), **liste des débiteurs** avec lettres de relance (3 niveaux),
  **journal de caisse**, **clôture mensuelle** (période close =
  écriture refusée).
- Arrondis en décimal (20 scénarios testés contre le calcul double) :
  les totaux ne dérivent jamais d'un centime.

### Modules cliniques (dossier patient)
- **Courriers** : éditeur avec 6 modèles préremplis, fusion automatique
  (cabinet, patient, praticien, date), archivage chiffré dans le dossier,
  impression et envoi par e-mail via le logiciel de messagerie du poste.
- **Ordonnances** : bandeau allergies, **bizone** praticien haut /
  patient bas (impression) ou simple, avec avertissement honnête : ce
  document n'est pas une ordonnance sécurisée au sens réglementaire.
- **Commandes laboratoire** : numérotation LB-année-séquentiel, suivi
  envoyé / reçu / à refaire, tâche de retour automatique, fiche de
  traçabilité imprimable.
- **Plans de traitement** : numérotation des séances par ligne de devis,
  planification en un clic (crée les rendez-vous, évite les conflits,
  rappelle les conflits résiduels), statut de ligne (proposé, accepté,
  planifié, réalisé), **empreinte de signature** sur le devis,
  transformation en facture des lignes réalisées.

### Tableau de bord
- **Statistiques** : CA facturé / encaissé / reste à encaisser, panier
  moyen, nombre de factures, nouveaux patients, conversion des devis,
  taux d'absence, échéances à 30 jours ; graphique (CA, rendez-vous par
  praticien, actes facturés top 10), export CSV. Le CA n'est pas ventilé
  par praticien (limitation documentée).

### RGPD et comptabilité
- L'effacement d'un patient **anonymise les pièces comptables** (factures,
  avoirs, règlements conservés mais détachés de l'identité — obligation de
  conservation comptable) et **supprime** échéanciers et relances.
- L'export patient inclut factures, règlements, avoirs, échéanciers,
  courriers, ordonnances et commandes laboratoire.

### Corrections
- Correction d'affichage sur les grilles et les messages d'agenda
  (accents, périmètre).
- **Performances** : sauvegarde du conteneur réécrite — sérialiseur à
  accesseurs compilés et chiffrement AES natif (CryptoAPI) au lieu du
  chiffrement managé : `Save()` avec 5 000 patients et 40 000 rendez-vous
  passe de plusieurs secondes à **~460 ms** (seuil garanti 700 ms, testé).
- **Arrondis comptables** : les totaux de facture sont calculés en
  arithmétique décimale (plus aucune dérive d'un centime sur les
  demi-centimes, 20 scénarios testés) ; les règlements non rattachés à une
  facture sont imputés automatiquement aux factures ouvertes (de la plus
  ancienne à la plus récente, le reliquat reste un acompte) ; l'annulation
  d'un règlement met à jour le statut « acquittée » des factures concernées.
- Jours fériés : le dimanche de Pâques apparaît dans le calendrier en plus
  du lundi.

## 1.0.2 — Correction du bug bloquant de l'assistant

### Premier lancement
- **Correction critique** : à la fin de l'assistant de première utilisation, la
  création du premier compte administrateur échouait avec « Aucune session
  ouverte. » — impossible de terminer l'installation. Nouvelle méthode
  `CreateInitialAdmin` : autorisée uniquement quand aucun utilisateur n'existe
  (actif ou non), elle crée l'administrateur, ouvre la session et journalise
  l'événement. `CreateUser` garde partout ailleurs l'habilitation
  `user.manage`.
- Vérifié de bout en bout : le smoke test automatique pilote l'exécutable réel
  (boîte d'essai, les trois étapes de l'assistant, boîte de fin, connexion)
  jusqu'à l'écran principal.

### Mise à l'échelle Windows 125-150 %
- `AutoScaleMode.Dpi` sur l'assistant et toutes les fenêtres principales
  (connexion, récupération, fenêtre principale, paramètres, visionneuses,
  dialogues) : plus de textes coupés.
- Manifeste `PerMonitorV2` : la mise en page suit la résolution réelle du
  moniteur.
- Assistant : largeurs calculées sur la fenêtre réelle (plus de rectangles
  fixes), tableaux en `AutoSize`, boutons longs (« Copier le code »,
  « Enregistrer dans un fichier... ») en `AutoSize`, textes longs retournés à
  la ligne, taille de fenêtre minimale garantie.

### Tests
- Suite étendue à **271 assertions** : logique exacte de `Finish()` sans
  session (admin créé, audit, sauvegarde planifiée), refus de
  `CreateInitialAdmin` dès qu'un compte existe (y compris désactivé) et mot de
  passe faible, non-régression de l'assistant complet (du dossier vierge à la
  première fiche patient, en passant par la relance et la connexion).
- Le test RGPD des archives est rendu déterministe (marge horaire corrigée,
  aussi dans l'avertissement de l'application).

## 1.0.1 — Corrections sécurité, RGPD et sauvegardes

### Effacement RGPD complété
- L'instantané de sécurité `data.tvdb.bak` est **régénéré** après un effacement :
  le dossier effacé n'y figure plus.
- **Tout l'historique d'audit du dossier est anonymisé** (action, date et auteur
  conservés ; résumés nominatifs, numéro de dossier et NIR supprimés), la chaîne
  d'empreintes est reconstruite.
- Les **archives de sauvegarde créées avant l'effacement sont détectées** : un
  avertissement obligatoire les liste et propose leur suppression sécurisée ou
  la création d'une sauvegarde propre post-effacement. L'application n'affirme
  jamais un oubli total tant qu'une archive antérieure existe.

### Verrouillage
- Le verrouillage **ferme toutes les fenêtres secondaires** (visionneuses,
  devis, IA, dialogues) : rien ne reste visible.
- Le voile couvre **tout le ClientRectangle** de la fenêtre principale,
  barre latérale comprise (plus de `Dock.Fill` neutralisé par `Dock.Left`).
- Blocage croix / Alt+F4 / Échap et verrouillage de session Windows conservés.

### Durcissement
- `SetAiKey` et **toute sauvegarde de paramètres** exigent le rôle
  administrateur (`settings.write`), vérifié au niveau des données ;
  réinitialisation et désactivation de comptes également protégées.
- Nouveau mot de passe saisi **masqué avec confirmation** (plus de champ clair).
- Les fichiers déchiffrés pour visualisation externe passent par un
  **répertoire privé** (pas le dossier temporaire système), effacé au démarrage,
  à la fermeture **et en cas de plantage**.
- Ouverture externe restreinte : **http(s), mailto du support et liste blanche
  d'extensions** uniquement (aucun exécutable, script ou raccourci).

### Sauvegardes
- **Hebdomadaire le lundi et mensuelle le 1er du mois**, en plus de la
  quotidienne.
- Une **coupure du dossier de données (NAS) en cours de session** bascule
  l'application en lecture seule avec un message clair, comme au démarrage.

### Récupération du coffre
- Le code de récupération généré à l'installation passe de 4 mots + 2 chiffres
  (≈ 23 bits) à **24 caractères / 120 bits d'entropie** (base32 sans caractères
  ambigus), toujours affiché une seule fois avec copie et confirmation.

### Tests
- Suite étendue à **247 assertions** (instantané `.bak` sans le dossier,
  archives antérieures détectées et purgeables, audit anonymisé, planning
  hebdo/mensuel, bascule lecture seule, liste blanche d'ouverture, code de
  récupération). Compilation 0 erreur / 0 avertissement.

## 1.0.0 — Première version commerciale

### Sécurité des données (nouveauté majeure)
- **Chiffrement au repos intégral** : conteneur de données, fichiers importés
  (radios, scans, documents), clé IA et coffre d'accès fournisseurs sont chiffrés
  en AES-256-CBC + HMAC-SHA256 (encrypt-then-MAC).
- **Coffre de clé** : clé maîtresse aléatoire protégée par Windows DPAPI
  (CurrentUser) **et** par une phrase de récupération admin générée à
  l'installation (affichée une seule fois, à conserver sur papier).
- **Migration automatique** des données v1 en clair (`data.json`) vers le
  conteneur chiffré : sauvegarde, vérification, effacement sécurisé de l'original.
- **Écritures atomiques** (fichier temporaire + renommage) et repli automatique
  sur le dernier instantane sain en cas de corruption.
- **Mots de passe** : PBKDF2-HMAC-SHA256, 310 000 itérations, sel de 16 octets,
  comparaison en temps constant, mise à niveau transparente des anciens hashs.
- **Verrouillage plein écran** : seul le mot de passe le lève ; Fermer / Échap /
  Alt+F4 ne déverrouillent jamais ; verrouillage automatique sur inactivité et
  sur verrouillage de session Windows ; délai croissant anti-force-brute
  (2 s, 4 s, 8 s... plafond 5 min) consigné au journal.
- **RBAC au niveau des données** : praticien / assistante / administrateur,
  vérifié dans chaque méthode d'accès, pas seulement dans l'interface.
- **Journal d'audit chaîné** : chaque entrée hache la précédente ; vérification
  d'intégrité dans Paramètres > RGPD.

### RGPD
- Effacement définitif d'un dossier : identité, odontogramme, actes, devis,
  images, documents, historique IA — zéro fichier orphelin (balayage de
  contrôle), entrée d'audit anonymisée.
- Export patient : archive ZIP (résumé PDF + données JSON + fichiers d'origine).
- Consentements par patient, durée de conservation, registre des traitements.

### Stockage, sauvegardes, NAS
- Dossier de données configurable, y compris chemin réseau (`\\NAS\ToothVibe`).
- Verrou mono-écrivain avec battement de cœur : un seul poste écrit, les autres
  ouvrent en lecture seule ; verrous orphelins repris automatiquement ;
  coupure réseau = lecture seule, jamais de perte.
- Sauvegardes chiffrées automatiques : quotidienne + à la fermeture, rotation
  7 / 4 / 12, restauration d'un clic vérifiée avec instantané de sécurité.

### Fonctionnalités
- DICOM : conservation du fichier d'origine, fenêtrage luminosité/contraste,
  export anonymisé, message clair pour les syntaxes compressées.
- Devis : option « TVA non applicable, art. 293 B du CGI », numérotation
  automatique, impression A4 avec bloc signature.
- Fournisseurs : coffre d'accès chiffré (révélé après saisie du mot de passe,
  masqué et presse-papiers vidé après 30 s).
- Conseiller IA : endpoint OpenAI-compatible (Mistral inclus), pseudonymisation
  avant chaque appel (noms, dates, téléphone, e-mail, adresse, NIR), prévisualisation
  exacte, accord explicite, jamais un diagnostic.
- Assistant de premier lancement, interface française, raccourcis clavier,
  prise en charge haute résolution.

### Commercialisation
- Licence hors ligne signée RSA-2048 (cabinet, plan, expiration), essai 14 jours,
  courtoisie 15 jours puis lecture seule (jamais de blocage des données).
- Licences : fichiers signés fournis par l'éditeur ; clé privée de signature jamais
  archivée ni livrée.
- Écran À propos (version, licence, AGPL-3.0, notices tierces), vérification
  facultative de mise à jour (manifeste HTTPS), journal de plantage sans
  données patient + envoi au support.
- `build.cmd` unique vers `dist\`, signature de code facultative par
  variable d'environnement, installateur Inno Setup facultatif.
- README, documentation RGPD et QA.
- Suite de tests étendue : **175 assertions**, compilation en 0 erreur /
  0 avertissement.

## 0.9 — Pilote mono-poste

Première version pilote : dossiers patients, odontogramme FDI, imagerie 2D,
scans 3D, stock, devis, conseiller IA, stockage JSON en clair.
