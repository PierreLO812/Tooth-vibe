# Changelog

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
- Outil éditeur de licences séparé (`tools/Keygen.exe`), clé privée jamais
  archivée ni livrée.
- Écran À propos (version, licence, AGPL-3.0, notices tierces), vérification
  facultative de mise à jour (manifeste HTTPS), journal de plantage sans
  données patient + envoi au support.
- `build.cmd` unique vers `dist\`, signature de code facultative par
  variable d'environnement, installateur Inno Setup facultatif.
- Guide utilisateur PDF, README, documentation RGPD et QA.
- Suite de tests étendue : **175 assertions**, compilation en 0 erreur /
  0 avertissement.

## 0.9 — Pilote mono-poste

Première version pilote : dossiers patients, odontogramme FDI, imagerie 2D,
scans 3D, stock, devis, conseiller IA, stockage JSON en clair.
