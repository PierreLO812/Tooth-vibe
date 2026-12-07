# ToothVibe — Cahier des charges v1

> **Addendum v1.1.0 (décembre 2025)** : le périmètre évolue. L'agenda, la
> facturation cabinet (factures, règlements, avoirs, relances, clôture
> mensuelle), les courriers, les ordonnances et le suivi laboratoire sont
> **désormais dans le périmètre** (décision éditeur) ; les mentions
> « ne pas ajouter d'agenda » / « comptabilité » de la section 3.2 et de
> l'instruction 6 du §13 sont **annulées** pour ces modules. Tout le reste du
> hors-périmètre (Sécu, DMP, diagnostic automatique, cloud, SMS de rappel
> automatique) reste en vigueur. Voir `PROMPT_v1.1.0_agenda_logos.md`,
> `docs/decisions.md` et `CHANGELOG.md`.

**Logiciel de cabinet dentaire, open source, local-first, multi-postes via NAS.**  
Ce document est le brief unique de l’agent de code (T3 Code / GLM). Il fait foi. En cas de doute, respecter le hors-périmètre, la sécurité et les critères d’acceptation. Ne pas inventer de fonctionnalité clinique, de connexion Sécu, ni de détection automatique de caries.

| Champ | Valeur |
|---|---|
| Nom | ToothVibe |
| Version cible | 1.0 (3 à 5 semaines de développement) |
| Licence | AGPL-3.0 — les améliorations restent ouvertes, y compris si le serveur tourne sur le réseau du cabinet ; PEOSS monétise le support, les binaires signés et les services, pas la licence du code |
| Éditeur | Micro-entreprise PEOSS (Pierre Leclerc d’Orléac) |
| Prix | Logiciel libre ; abonnement 15–50 €/mois pour support, mises à jour packagées et services optionnels |
| Support | Hotline 100 % IA + e-mail (pas de téléphone humain en v1) |
| Langue | Français d’abord (i18n prêt, chaînes FR complètes) |
| Plateformes | Linux, Windows, macOS (voir § 10) |
| Clé IA (dev) | Placeholder uniquement : `TOOTHVIBE_AI_API_KEY` — jamais de secret dans le dépôt |

---

## 1. Vision et positionnement

ToothVibe est un **logiciel de poste de soins**, pas un logiciel de facturation Sécu. Il donne au praticien : le dossier patient, un schéma dentaire interactif (référence d’usage : Julie), les radios et les scans 3D, le stock, les fournisseurs, les devis PDF, et un conseiller IA d’aide à la rédaction et à l’organisation.

Il se distingue des suites lourdes (Julie, Logosw, Veasy, Desmos) par : un coût bas, un code ouvert, une vraie rétrocompatibilité Linux / Windows / macOS, une installation en quelques minutes, et des **données de santé qui ne quittent jamais le réseau du cabinet**. Aucun hébergement cloud de données de santé : **pas de certification HDS requise**.

L’offre commerciale de PEOSS (abonnement, aide IA, e-mail) est séparée du logiciel. Le lien éventuel avec la marque d’hygiène orale AMELO 1927 est un argument de légitimité sectorielle, pas une brique du produit : ToothVibe ne contient aucune publicité, aucun lien d’achat obligatoire, aucun téléchargement de catalogue AMELO en v1.

**Décision d’architecture (à respecter) :** application bureau Tauri + petit serveur local (`tv-server`). En mode solo, le serveur est embarqué et n’écoute que sur `127.0.0.1`. En mode cabinet, le même serveur tourne sur le NAS (Docker) ou sur un poste principal, PostgreSQL porte les données structurées, le NAS porte les fichiers. **SQLite (même SQLCipher) sur un partage SMB/NFS est interdit** : les verrous de fichiers réseau ne sont pas fiables, la corruption est certaine dès qu’il y a deux rédacteurs.

---

## 2. Personas

| Persona | Besoin principal | Contrainte |
|---|---|---|
| **Praticien** | Ouvrir un patient, voir le schéma, la dernière radio, le scan, poser un acte, éditer un devis, demander une aide de formulation à l’IA | Peu de temps entre deux fauteuils ; l’UI doit tenir en 2 clics depuis la liste patients |
| **Assistante** | Créer / mettre à jour le dossier, importer des pièces, gérer le stock, relancer une commande, préparer un devis | Droits restreints : pas de suppression définitive, pas des paramètres serveur, pas du coffre fournisseurs en écriture (sauf droit délégué) |
| **Admin cabinet** (souvent le titulaire) | Installer, joindre le NAS, créer les comptes, sauvegardes, clé IA, rôles, restauration | N’est pas informaticien ; l’assistant de configuration doit parler français clair, avec tests de connexion et messages d’erreur actionnables |
| **Pierre / PEOSS** | Expédier des binaires signés, assurer le support IA + mail, itérer le dépôt public | Zéro secret dans git ; CI verte sur les 3 OS ; la spec reste la source de vérité |

Hors personas v1 : laboratoire de prothèse externe (un e-mail / PDF suffit), expert-comptable, patient final (pas de portail patient).

---

## 3. Périmètre

### 3.1 Dans le périmètre v1

- Dossiers patients (identité, coordonnées, notes cliniques, consentements, pièces jointes, import / export).
- Schéma dentaire interactif type « bouche dessinée » : numérotation FDI, dents permanentes et temporaires, faces, statuts, antécédents, accès direct aux radios et scans de la dent.
- Imagerie : DICOM et JPG/PNG ; panoramique et rétroalvéolaire ; visionneuse (zoom, contraste, annotations 2D simples).
- Moteur 3D : import STL / PLY / OBJ (exports typiques 3Shape, Medit, iTero) ; orbite, mesure, annotation, comparaison de deux scans.
- Conseiller IA : endpoint compatible OpenAI (donc Mistral), clé fournie par l’exploitant, stockée dans le trousseau OS ou le coffre serveur, jamais en dur.
- Stock consommables : seuils, alertes, lots, dates de péremption, mouvements.
- Annuaire fournisseurs, liens, recommande rapide, identifiants de portails dans un coffre chiffré.
- Devis (création, lignes, mentions légales, export PDF, statuts brouillon / envoyé / accepté / refusé / expiré).
- Mode solo et **mode cabinet multi-postes dès la v1**, fichiers et sauvegardes sur NAS (Synology, QNAP, partage SMB/NFS générique).
- Bases RGPD : consentement, droit d’accès / export, effacement, journal d’audit, rôles, verrouillage automatique.
- Packaging des 3 OS, CI GitHub Actions, documentation d’installation NAS.

### 3.2 Hors périmètre v1 (ne pas coder, même « pour plus tard » dans le même livrable)

- Tout ce qui touche à la **Sécurité sociale** : SESAM-Vitale, FSE, carte Vitale, télétransmission, DMP, codes CCAM de facturation Sécu, tiers payant, feuilles de soins, adresses de caisses.
- Détection automatique de caries ou de lésions sur radio ou scan (**dispositif médical MDR, classe IIa ou plus**). Le marquage des caries est **manuel**, par le praticien.
- Agenda / salle d’attente / SMS de rappel, comptabilité, paie, portail patient, téléconsultation, prescription électronique, interopérabilité native Julie / Logosw (l’import se limite au CSV et aux fichiers).
- Hébergement cloud des données de santé, compte « ToothVibe Cloud », synchronisation Internet des dossiers.
- Bluetooth / capteur intra-oral propriétaire, pilotage d’un imageur.
- Application mobile, version web publique exposée sur Internet.
- Facturation de l’abonnement à l’intérieur de l’app (l’abonnement PEOSS est géré hors logiciel en v1).

Si une demande de l’agent ou d’un commentaire pousse vers un item hors périmètre : l’ignorer, documenter le refus dans le README, continuer le plan.

---

## 4. Architecture

### 4.1 Principes

1. **Un seul backend** (`tv-server`, Rust, Axum, sqlx) : l’UI ne parle jamais à la base ni au disque directement, seulement à l’API HTTP(S).
2. **Deux modes, même binaire** :
   - **Solo** : Tauri démarre `tv-server` en sidecar, bind `127.0.0.1`, port éphémère, jeton d’amorçage trop court pour être deviné, base **SQLite + SQLCipher** dans le répertoire données utilisateur, fichiers en local ou sur un dossier NAS monté **uniquement par ce poste** (un seul rédacteur).
   - **Cabinet (LAN)** : `tv-server` tourne en service (Docker sur le NAS, ou poste principal Windows / macOS / Linux). Base **PostgreSQL 16**. Magasin de fichiers = volume monté sur le NAS. Les postes n’écrivent jamais les fichiers patients en SMB direct.
3. **Les clients ne montent pas le partage patients en écriture.** Tout upload / download passe par l’API. Cela élimine les verrous SMB et garde un journal d’audit cohérent.
4. **Chiffrement au repos** des données de santé, **TLS sur le LAN** en mode cabinet, **sauvegardes chiffrées** vers le NAS (et optionnellement un second support).
5. **Pas de compte distant, pas de télémétrie identifiant un patient.** Une télémétrie technique optionnelle, opt-in, sans donnée de santé, pourra exister plus tard ; en v1 : aucune.

### 4.2 Pourquoi pas SQLite sur le NAS

SQLite (SQLCipher compris) s’appuie sur le verrouillage de fichiers POSIX / Windows. Sur SMB et NFS, ce verrouillage est incomplet ou ignorable. Deux postes qui écrivent = base corrompue. Donc : SQLite uniquement en solo, fichier local (ou disque interne). Dès le second poste : PostgreSQL derrière `tv-server`.

### 4.3 Topologies cabinet (v1)

**Topologie A — recommandée si le NAS a Docker** (Synology Container Manager, QNAP Container Station, ou NAS Linux) :

```
Postes Tauri  --HTTPS LAN:8443-->  [Docker NAS : tv-server + PostgreSQL]
                                      |                |
                                      |                +-- volume chiffré Postgres
                                      +-- bind /ToothVibe-Data/files
                                      +-- bind /ToothVibe-Data/backups
```

Si le NAS est éteint, plus rien n’est disponible (comportement attendu, message clair).

**Topologie B — poste principal toujours allumé pendant l’ouverture**, NAS utilisé comme magasin et cible de sauvegarde :

```
Postes Tauri  --HTTPS-->  [Poste serveur : tv-server + PostgreSQL local]
                                      |
                                      +-- montage NAS : fichiers + sauvegardes
```

Si le NAS tombe : métadonnées, schéma, stock et devis restent disponibles ; radios et scans deviennent indisponibles (bandeau d’état). Si le poste serveur tombe : le cabinet est hors ligne (pas de bascule automatique en v1).

### 4.4 Comportement hors ligne (postes clients)

Quand l’API est injoignable :

- Bandeau persistant : « Serveur du cabinet injoignable ». Pas de fausse disponibilité.
- **Lecture seule** du cache chiffré local : dossiers récemment ouverts (LRU, plafond configurable, défaut 20 patients / 7 jours) et fichiers déjà téléchargés (radios, scans).
- **Aucune écriture clinique** (pas de file d’attente d’actes, pas de merge automatique — trop risqué en 5 semaines).
- Brouillons de devis purement locaux autorisés, clairement marqués « hors serveur » ; à la reconnexion, proposition d’import manuel, pas de fusion silencieuse.
- Au retour du serveur : invalidation / rafraîchissement du cache, aucune écrasement silencieux.

En mode solo, « hors ligne » ne s’applique pas (le serveur est local), sauf si le dossier fichiers est sur un NAS démonté : alors métadonnées OK, imagerie/scans indisponibles.

### 4.5 Pile technique retenue

| Couche | Choix | Motif |
|---|---|---|
| Bureau | Tauri 2, Rust + React 18 + TypeScript + Vite | Binaires légers, 3 OS, bon accès trousseau / FS, moins lourd qu’Electron |
| UI | React, Tailwind (ou CSS modules), composants dans `packages/ui` | Rapidité, i18n (`i18next`), FR complet |
| 3D | Three.js + `@react-three/fiber` + `drei` | Mature, STL/PLY/OBJ, mesures, deux scènes pour le comparatif |
| DICOM | Cornerstone3D et/ou `dcmjs` + `dicom-parser` | Panoramique et rétroalvéolaire 2D suffisent en v1 (pas de reconstruction CBCT volumique complète) |
| API | Rust, Axum, Tokio, `sqlx` (migrations) | Un langage avec le shell Tauri, typage fort, pas de runtime Node côté données de santé |
| Solo DB | SQLite 3 + SQLCipher (chiffrement de tout le fichier, clé dans le trousseau OS) | Zéro administration, un poste |
| Cabinet DB | PostgreSQL 16 | Multi-rédacteurs sûr, sauvegarde `pg_dump`, Docker bien documenté sur NAS |
| PDF | typst ou `printpdf` / `lopdf` côté Rust, ou React-PDF côté export uniquement si le rendu est déterministe | Devis propre, typographie FR, mentions légales |
| Coffre | Trousseau OS (solo / secrets du poste) + coffre serveur (clé maître du cabinet) ; chiffrement XChaCha20-Poly1305 ou équivalent `age` / `orion` / `chacha20poly1305` | Identifiants fournisseurs et clé API IA jamais en clair sur le disque |
| Sauvegarde | `pg_dump` ou dump SQLCipher + archive des fichiers, chiffrée avec `age` | Restauration testable, clé de récupération imprimée à l’installation |
| Auth locale | Argon2id, sessions, rôles, verrouillage par inactivité | Pas d’OAuth externe obligatoire |

**OS officiellement supportés :**

- Windows 10 22H2 et Windows 11 (x64). Windows 10 plus ancien / 8.1 : *best effort*, non bloquant CI.
- macOS 12 Monterey et plus (Intel et Apple Silicon). macOS 10.15–11 : *best effort*.
- Linux : Ubuntu 22.04+, Debian 12+, Fedora 39+, distribution AppImage, glibc 2.35+. Ubuntu 20.04 (glibc 2.31) : *best effort*.

Très vieux OS : on ne sacrifie pas la sécurité (TLS 1.2+, pas d’OpenSSL 1.0) pour les faire tourner. Le README le dit clairement.

### 4.6 Arborescence du dépôt

```
toothvibe/
├── README.md
├── LICENSE                          # AGPL-3.0-only
├── TOOTHVIBE_SPEC.md                # ce fichier (ne pas le réécrire à chaque PR)
├── AGENTS.md                        # rappel court pour l’agent : jalons, interdits, tests
├── Cargo.toml                       # workspace Rust
├── package.json                     # workspaces JS (pnpm)
├── apps/
│   ├── desktop/                     # Tauri 2 + React (shell)
│   └── server/                      # binaire tv-server (Axum)
├── crates/
│   ├── tv-core/                     # domaine, commandes, erreurs métier
│   ├── tv-db/                       # sqlx, migrations SQLite et Postgres, traits
│   ├── tv-crypto/                   # coffre, SQLCipher key, age, hash mots de passe
│   ├── tv-files/                    # FileStore : local | volume NAS (chemin POSIX)
│   ├── tv-backup/                   # dump, archive, chiffrement, restauration
│   └── tv-ai/                       # client OpenAI-compatible, pseudonymisation
├── packages/
│   ├── ui/                          # composants React partagés
│   ├── odontogram/                  # schéma buccal SVG/Canvas + interactions
│   ├── viewer-3d/                   # react-three-fiber : orbite, mesure, compare
│   └── dicom-viewer/                # Cornerstone3D encapsulé
├── docker/
│   ├── docker-compose.yml           # tv-server + postgres + volumes
│   ├── Dockerfile.server
│   ├── synology/README.md           # clics Container Manager + dossier partagé
│   └── qnap/README.md
├── migrations/                      # SQL versionné (variantes sqlite/ et postgres/)
├── fixtures/                        # cabinet démo, patients fictifs, STL et DICOM de test
├── docs/
│   ├── installation.md
│   ├── nas.md
│   ├── sauvegarde.md
│   └── rgpd.md
└── .github/workflows/
    └── ci.yml                       # lint, tests, builds 3 OS
```

Les noms de patients des fixtures sont clairement fictifs (`PATIENT TEST A`, etc.). Aucun vrai dossier.

### 4.7 API — conventions

- REST JSON, préfixe `/api/v1`.
- Auth : session cookie HttpOnly `Secure` (cabinet en HTTPS) ou bearer local en solo.
- Toutes les mutations passent par le journal d’audit (qui, quoi, quand, id concerné, résumé).
- Fichiers : `POST /files` (upload streaming), `GET /files/{id}` ; stockage UUID, jamais le nom du patient dans le chemin.
- Découverte cabinet : mDNS (`_toothvibe._tcp`) + saisie manuelle de l’URL. Pas d’ouverture de port Internet, pas d’UPnP.

Magasin de fichiers, exemple :

```
/ToothVibe-Data/files/cabinet_<uuid>/patients/<patient_uuid>/imaging/<file_uuid>.dcm
/ToothVibe-Data/files/cabinet_<uuid>/patients/<patient_uuid>/scans/<file_uuid>.stl
/ToothVibe-Data/files/cabinet_<uuid>/patients/<patient_uuid>/docs/<file_uuid>.pdf
/ToothVibe-Data/backups/2026-12-05T221500Z.age
```

---

## 5. Modèle de données

Champs communs à presque toutes les tables : `id` (UUID v4), `created_at`, `updated_at`. Soft delete : `deleted_at` sur patients, devis, utilisateurs. Les horodatages sont en UTC, l’UI affiche le fuseau du poste.

Types indicatifs ; l’agent peut ajouter des index et des contraintes, pas de colonnes « magiques » hors modèle.

### 5.1 Tables

**cabinets** — `raison_sociale`, `adresse`, `siret`, `email`, `telephone`, `logo_file_id`, `tva_mode` (`franchise` | `tva`), `taux_tva`, `mentions_devis` (texte), `mode` (`solo` | `cabinet`), `settings` (JSON : inactivité, rétention cache, seuils).

**users** — `cabinet_id`, `email` (unique par cabinet), `display_name`, `role` (`praticien` | `assistante` | `admin`), `password_hash` (Argon2id), `active`, `last_login_at`, `totp` hors v1.

**sessions** — `user_id`, `token_hash`, `expires_at`, `ip`, `user_agent`, `created_at`.

**patients** — `cabinet_id`, `numero_dossier` (unique par cabinet, suggéré auto), `nom`, `prenom`, `date_naissance`, `sexe` (`F` | `M` | `autre` | `non_renseigne`), `telephone`, `email`, `adresse`, `medecin_traitant`, `notes`, `allergies`, `alertes` (texte court affiché en bandeau), `created_by`. En mode cabinet, les champs d’identité peuvent être chiffrés au niveau application (clé maître cabinet) en plus du chiffrement volume.

**consents** — `patient_id`, `type` (`soins` | `imagerie` | `ia` | `autre`), `granted`, `granted_at`, `revoked_at`, `texte_version`, `preuve` (qui a coché).

**patient_files** — `patient_id`, `kind` (`document` | `imaging` | `scan3d`), `original_name`, `mime`, `size_bytes`, `storage_key`, `sha256`, `tooth_fdi` (nullable), `captured_at`, `uploaded_by`, `notes`.

**odontogram_teeth** — `patient_id`, `fdi` (ex. `16`, `51`), `dentition` (`permanente` | `temporaire`), `presence` (`presente` | `absente` | `extraite` | `incluse` | `agenesie` | `implant` | `couronne` | `bridge_pilier` | `bridge_inter` | `prothese`), `notes`. Unique `(patient_id, fdi)`.

**odontogram_surfaces** — `tooth_id`, `surface` (`M` | `O` | `D` | `V` | `L` | `I` selon la dent), `caries` (bool, **saisie manuelle**), `restauration` (texte court : `composite`, `amalgame`, `inlay`, …), `statut` libre contrôlé par liste.

**actes** — `patient_id`, `tooth_fdi` (nullable), `surfaces` (texte), `date`, `libelle`, `description`, `praticien_id`, `devis_id` (nullable). Pas de code de télétransmission Sécu. Un libelle libre suffit ; une liste d’actes types du cabinet est éditable (table `acte_templates` : `libelle`, `prix_ht`, `tva`).

**imaging_studies** — `patient_id`, `file_id`, `modality` (`panoramique` | `retroalveolaire` | `photo` | `autre`), `tooth_fdi` (nullable, surtout rétroalvéolaire), `taken_at`, `annotations` (JSON : traits, flèches, texte — pas de score automatique).

**scans_3d** — `patient_id`, `file_id`, `source` (`3shape` | `medit` | `itero` | `autre` | `inconnu`), `arch` (`maxillaire` | `mandibulaire` | `bimax` | `autre`), `captured_at`, `paired_scan_id` (comparatif).

**scan_annotations** — `scan_id`, `kind` (`point` | `mesure` | `texte`), `payload` (JSON : points 3D, longueur mm, label), `author_id`, `created_at`.

**stock_items** — `cabinet_id`, `nom`, `sku`, `unite`, `categorie`, `seuil_alerte`, `fournisseur_id` (nullable), `actif`.

**stock_lots** — `item_id`, `lot_code`, `quantite`, `expires_at` (nullable), `received_at`.

**stock_movements** — `item_id`, `lot_id` (nullable), `delta` (entier signé), `reason` (`entree` | `sortie` | `ajustement` | `perime` | `commande`), `user_id`, `note`, `created_at`.

**suppliers** — `cabinet_id`, `nom`, `contact`, `email`, `telephone`, `site_url`, `notes`, `actif`.

**supplier_credentials** — `supplier_id`, `login_hint` (identifiant en clair court, pas le mot de passe), `secret_encrypted`, `url`, `updated_by`, `updated_at`. Le secret n’apparaît en clair que le temps d’un copier (presse-papiers vidé après 30 s si possible) ou d’une ouverture demandée, et seulement pour `admin` ou rôle délégué.

**quotes** — `cabinet_id`, `patient_id`, `number` (séquentiel par cabinet, ex. `DV-2026-00012`), `status`, `issued_at`, `valid_until`, `objet`, `notes_praticien`, `notes_patient`, `total_ht`, `total_tva`, `total_ttc`, `created_by`, `pdf_file_id`.

**quote_lines** — `quote_id`, `position`, `libelle`, `tooth_fdi` (nullable), `qte`, `prix_unitaire_ht`, `tva_taux`, `total_ht`.

**audit_log** — `cabinet_id`, `user_id`, `action`, `entity_type`, `entity_id`, `summary`, `ip`, `created_at`. Append-only, pas de delete UI. Rétention : ne pas purger en v1 (documenter).

**ai_settings** — `cabinet_id`, `base_url`, `model`, `enabled`, `key_ref` (référence trousseau / coffre, pas la clé).

**ai_requests** — `cabinet_id`, `user_id`, `patient_id` (nullable), `opt_in_at`, `payload_redacted` (copie de ce qui est parti, déjà pseudonymisé), `response_summary`, `created_at`. Utile à l’audit RGPD.

**local_cache_index** (côté poste, pas forcément Postgres) : patients récemment ouverts, chemins chiffrés, expirations.

### 5.2 Numérotation FDI obligatoire

Permanentes : 11–18, 21–28, 31–38, 41–48.  
Temporaires : 51–55, 61–65, 71–75, 81–85.  
Le schéma affiche les deux dentitions, y compris une dentition mixte (temporaire + permanente coexistantes). Pas de numérotation universelle US par défaut (option plus tard).

---

## 6. Modules, fonctions et critères d’acceptation

Chaque critère est testable. Un jalon n’est terminé que si ses critères passent (tests auto + parcours manuel minimal des fixtures).

### 6.1 Fondation, auth, assistant d’installation

**Fonctions.** Premier lancement : choix Solo / Cabinet. Solo : création admin, identité du cabinet, emplacement des données, mot de passe fort. Cabinet « J’installe le serveur » : génération certificat TLS local, mot de passe admin, chemins fichiers/sauvegardes, initialisation Postgres, feuille de récupération de la clé de sauvegarde (PDF / impression). Cabinet « Je rejoins un serveur » : URL ou découverte mDNS, compte déjà créé par l’admin. Connexion, déconnexion, verrouillage après N minutes d’inactivité (défaut 5), rôles. Changement de mot de passe.

**Critères.**

- AC-F1. Sur une machine neuve, un admin termine le wizard solo et arrive sur une liste patients vide, en moins de 10 minutes, sans ligne de commande.
- AC-F2. Trois rôles : l’assistante ne peut pas ouvrir les paramètres serveur ni détruire un cabinet ; le praticien soigne et facture (devis) ; l’admin fait tout cela plus l’installation.
- AC-F3. Après le délai d’inactivité, l’écran est verrouillé ; la session reprend après mot de passe, sans perdre le contexte (patient ouvert).
- AC-F4. Un mot de passe trop faible (liste courte : longueur < 10, pas de mélange) est refusé à la création.
- AC-F5. Aucun secret (clé SQLCipher, clé maître, mot de passe Postgres, clé IA) n’est écrit en clair dans le dépôt, les logs ou un fichier de config versionné.

### 6.2 Dossiers patients et pièces

**Fonctions.** CRUD patient, recherche (nom, prénom, date de naissance, numéro de dossier — typo tolérante basique), fiche identité + bandeau alertes, notes, consentements cochés avec date, ajout de documents (PDF, JPG, PNG, PDF scanné), glisser-déposer, import CSV (colonnes documentées : nom, prenom, date_naissance, telephone, email, adresse). Export d’un patient (ZIP : JSON + fichiers). Effacement RGPD (anonymisation / suppression logique + fichiers, journalisée).

**Critères.**

- AC-P1. On crée un patient fixture, on le retrouve par les 3 premières lettres du nom, on rouvre la fiche après redémarrage de l’app.
- AC-P2. Import CSV de 50 lignes : 50 dossiers créés ou rapport d’erreurs ligne à ligne, zéro échec silencieux.
- AC-P3. Export ZIP d’un patient contient identité, schéma, liste d’actes, devis métadonnées et fichiers joint ; réimportable au format ToothVibe (même cabinet ou documentation du schéma JSON).
- AC-P4. « Effacer / droit à l’oubli » demande une confirmation dactylographiée (nom du patient), écrit l’audit, rend le patient injoignable à la recherche, et supprime ou chiffrement-broyage les fichiers associés.
- AC-P5. Un consentement `ia` non accordé empêche tout envoi au conseiller IA pour ce patient.

### 6.3 Schéma dentaire (odontogramme)

**Fonctions.** Vue « bouche dessinée » (arcade supérieure / inférieure, face vestibulaire principale, bascule adulte / enfant / mixte). Chaque dent cliquable. Panneau latéral droit : identité de la dent (FDI), présence, surfaces avec caries et restaurations **saisies à la main**, historique d’actes, miniatures des radios et scans liés, bouton « ajouter un acte ». Codes couleur simples (légende visible) : sain, carié (marqué), restauré, absent, couronne, implant. Pas de texte du type « carie détectée » ou « l’IA a trouvé ».

**Critères.**

- AC-O1. Un clic sur la 16 ouvre le panneau 16, pas une autre dent ; le FDI est affiché en grand.
- AC-O2. On peut marquer une carie sur la face O de la 36, recharger la fiche, et retrouver exactement cette face cochée.
- AC-O3. Dentition mixte : une 55 encore présente et une 15 déjà notée cohabitent sans se remplacer automatiquement.
- AC-O4. Une radio rétroalvéolaire taguée `tooth_fdi = 21` apparaît dans le panneau de la 21 et dans la galerie générale.
- AC-O5. Aucune formulation UI ne prétend diagnostiquer. Libellés acceptés : « Carie (saisie praticien) », « Statut », « Restauration ». Libellés interdits : « détection », « diagnostic automatique », « carie confirmée par l’IA ».

### 6.4 Imagerie 2D (DICOM, JPG, PNG)

**Fonctions.** Import `.dcm` / `.dicom`, `.jpg`, `.png`. Identification panoramique vs rétroalvéolaire (saisie utilisateur, préremplissage si tags DICOM évidents, sans « IA diagnostic »). Visionneuse : zoom, pan, rotation 90°, inversion, réglage luminosité/contraste, annotations 2D (flèche, texte), lien vers une dent, plein écran. Pas de MPR / volume CBCT en v1 (un fichier DICOM 2D s’affiche ; un volume non supporté affiche un message net, sans crash).

**Critères.**

- AC-I1. Un panoramique DICOM de fixture s’affiche en moins de 3 s sur la machine de dev après cache disque.
- AC-I2. Un JPG rétroalvéolaire s’importe, se lie à la 11, et s’ouvre depuis le schéma.
- AC-I3. Un fichier DICOM cassé produit une erreur lisible, pas un panic.
- AC-I4. Les annotations 2D survivent à la fermeture de la visionneuse et sont auditées (création).

### 6.5 Moteur 3D

**Fonctions.** Import STL, PLY, OBJ (mesh triangulaire ; textures OBJ basiques si présentes, pas obligatoire). Contrôle orbite (rotate / pan / zoom, recentrer). Mesure de distance entre deux points, résultat en mm. Annotation texte ancrée sur le mesh. Comparaison de deux scans (split ou overlay + opacité). Métadonnée `source` (3Shape / Medit / iTero / autre) saisie ou devinée d’après le nom de fichier, sans garantie. Fichiers volumineux : progression, refus au-delà d’un plafond (défaut 200 Mo) avec message pour simplifier le mesh en amont.

**Critères.**

- AC-3D1. Un STL fixture (maxillaire) s’ouvre, s’orbite, se recentre, sans figer l’UI plus de 2 s après chargement GPU.
- AC-3D2. Une mesure entre deux points affiche une longueur en mm (tolérance visuelle, précision de picking documentée), enregistrable et réaffichable.
- AC-3D3. Deux scans du même patient s’ouvrent en mode comparatif (split view).
- AC-3D4. Un OBJ ou PLY de fixture s’ouvre aussi ; un fichier non mesh (ex. PDF renommé) est rejeté proprement.
- AC-3D5. Mention UI : les exports 3Shape, Medit et iTero sont attendus en STL/PLY/OBJ ; les formats propriétaires natifs (`.dcm` 3D fermé, `.3ox`, etc.) sont hors v1.

### 6.6 Stock

**Fonctions.** Catalogue d’articles, quantité calculée par lots, seuil d’alerte, liste « à commander », lots avec péremption, alerte N jours avant péremption (défaut 30), mouvements d’entrée / sortie / ajustement, motif. Tableau de bord simple : articles sous seuil, lots bientôt périmés.

**Critères.**

- AC-S1. Un article au seuil 5, quantité 5 après sortie, apparaît dans les alertes ; une entrée à 10 le fait disparaître.
- AC-S2. Un lot qui expire dans 10 jours apparaît en alerte péremption ; un lot périmé ne peut pas être « sorti » sans confirmation explicite « lot périmé ».
- AC-S3. L’historique des mouvements d’un article est complet et attribué à un utilisateur.

### 6.7 Fournisseurs et coffre

**Fonctions.** Annuaire (nom, contact, site, notes). Lien « ouvrir le site » (navigateur OS). Recommande : depuis une alerte stock, créer une liste d’articles à commander (texte / PDF simple / press-papier), fournisseur pré-sélectionné si renseigné. Coffre : stocker identifiant + mot de passe (ou secret) d’un portail, chiffré, visible seulement après ré-auth récente. Pas de robot de connexion automatique au portail en v1 (trop fragile et risqué) : on copie et on ouvre le site.

**Critères.**

- AC-FO1. Créer un fournisseur, l’associer à un article, partir d’une alerte et obtenir une liste de recommande lisible.
- AC-FO2. Un secret coffre n’apparaît ni dans SQLite/Postgres en clair (dump vérifié en test), ni dans les logs, ni dans un écran assistante par défaut.
- AC-FO3. L’admin révèle un mot de passe, il est copiable, et n’est plus affiché après fermeture du dialogue.

### 6.8 Devis PDF

**Fonctions.** Créer un devis pour un patient, ajouter des lignes (libellé, dent optionnelle, qté, prix HT, TVA selon le mode cabinet). Numérotation monotone. Mentions : identité cabinet, SIRET, patient, validité, mentions libres (franchise en base TVA possible — cas typique micro-entreprise). Statuts. Duplication. Export PDF enregistré dans les pièces du patient et ouvrable hors app. Pas de télétransmission, pas de cerfa Sécu.

**Critères.**

- AC-D1. Un devis à 2 lignes calcule HT / TVA / TTC correctement (tests unitaires sur les arrondis, centimes, TVA 0 % en franchise).
- AC-D2. Le PDF contient raison sociale, SIRET, nom du patient, numéro de devis, lignes et totaux, et s’ouvre dans un lecteur PDF standard.
- AC-D3. Les numéros `DV-YYYY-xxxxx` ne se répètent pas dans un cabinet, y compris à deux postes simultanés (mode cabinet).
- AC-D4. Un devis accepté n’est plus éditable (duplication vers un nouveau numéro seulement).

### 6.9 NAS, multi-postes, sauvegardes

**Fonctions.** Voir § 4. Assistant « chemins NAS » : l’admin du **serveur** pointe vers un dossier déjà monté (le NAS est monté par l’OS ou bind-monté dans Docker), test d’écriture (fichier temporaire créé puis effacé), test d’espace libre. Documentation Synology / QNAP / SMB générique. Compose Docker officiel. Invitation d’un second poste. Sauvegarde planifiée (défaut : quotidienne, heure creuse configurable), rétention 7 quotidiennes + 4 hebdomadaires, destination NAS obligatoire en mode cabinet, second chemin optionnel (USB). Restauration guidée. Feuille de clé de récupération à l’install (la clé n’existe pas uniquement sur le NAS).

**Critères.**

- AC-N1. **Interdit vérifié** : aucun chemin de code ne ouvre une base SQLite située sur un URI SMB/NFS en mode multi-rédacteurs. Si un utilisateur choisit un fichier SQLite sur un partage, le wizard refuse avec une explication claire et propose le mode cabinet.
- AC-N2. Deux postes Windows ou un Linux + un macOS (en test, au moins 2 processus clients) créent chacun un patient en parallèle sur un serveur Postgres : les deux dossiers existent, pas de corruption, numéros de dossier cohérents.
- AC-N3. Un upload de radio depuis le poste 2 est visible depuis le poste 1 après rafraîchissement (≤ 2 s).
- AC-N4. `docker compose up` avec les volumes documentés démarre API + Postgres ; le client « Rejoindre » se connecte en HTTPS (certificat auto-signé : l’app propose d’épingler l’empreinte, pas un abandon TLS).
- AC-N5. Coupure du serveur : chaque client passe en lecture seule cache, bandeau visible, une tentative d’écriture clinique est rejetée avec message.
- AC-N6. En topologie B, démontage du NAS : les devis et le schéma restent accessibles ; l’ouverture d’une radio affiche « magasin de fichiers indisponible ».
- AC-N7. Une sauvegarde chiffrée est produite sur le dossier NAS ; sans la clé, l’archive n’est pas lisible ; avec la clé, la restauration sur un environnement vide recovered patients + fichiers de fixture.
- AC-N8. La documentation `docs/nas.md` décrit les clics Synology (dossier partagé, permissions, Container Manager, ports LAN seuls, chiffrement de volume recommandé) et QNAP, plus un cas SMB/NFS générique (monter le share sur l’hôte Docker, pas dans l’app cliente).

### 6.10 Conseiller IA

Voir aussi § 8. Aide à la rédaction (explication de plan de traitement en langage clair, brouillon de devis / courrier labo / mail fournisseur, synthèse du dossier **pour le praticien**, suggestions de réassort). Pas un diagnostic. Opt-in explicite, aperçu de la charge utile pseudonymisée, envoi manuel. Fournisseur configurable (URL de base, modèle, clé). Clé dans le trousseau / coffre. En dev : variable `TOOTHVIBE_AI_API_KEY` uniquement.

**Critères.**

- AC-AI1. Sans clé configurée, le bouton IA explique comment l’ajouter ; l’app reste pleinement utilisable.
- AC-AI2. Avec un endpoint compatible OpenAI (Mistral ou autre), une demande d’« expliquer ce devis au patient » renvoie un texte, et `ai_requests` stocke la version pseudonymisée, sans nom réel.
- AC-AI3. Un nom, une date de naissance et un numéro de dossier présents dans le contexte sont remplacés par des jetons (`[PATIENT_A]`, `[DN_A]`, `[DOSSIER_A]`) avant l’appel ; test unitaire obligatoire.
- AC-AI4. Pas de consentement `ia` → envoi bloqué.
- AC-AI5. Chaque écran IA affiche de façon permanente : « Aide à la décision. Ne constitue pas un diagnostic et ne remplace pas le jugement du praticien. »
- AC-AI6. Aucune fonction « détecter les caries sur cette radio ». Pas de bouton, pas d’endpoint, pas de prompt système qui l’encourage.

### 6.11 Aide logicielle (hotline produit)

Dans l’app : panneau « Aide ToothVibe » (FAQ locale + chat IA **logiciel**, sans envoyer de dossier patient par défaut) et bouton « Écrire au support » (`mailto:` configurable, défaut à renseigner par PEOSS). Le chat d’aide produit n’inclut pas le dossier ouvert, sauf si l’utilisateur coche une case déjà bloquée par défaut et confirmée. Ce canal est distinct du conseiller clinique.

**Critères.**

- AC-H1. L’aide s’ouvre hors ligne sur la FAQ locale.
- AC-H2. Le mailto ne joint aucun fichier patient automatiquement.

---

## 7. UI / UX

### 7.1 Principes

- Français, tutoiement **interdit dans l’UI cabinet** (vouvoiement ou impersonnel : « Ouvrir le dossier », « Enregistrer »).
- Densité clinique : beaucoup d’information, peu de décoration. Typographie lisible à 1 m (fauteuil).
- Thème clair par défaut, thème sombre disponible. Contraste AA sur les textes et la légende du schéma.
- Raccourcis : `Ctrl/Cmd+K` palette de recherche patient, `L` verrouiller, `Échap` fermer une visionneuse.
- États vides, erreurs et chargements rédigés en français actionnable.
- Identité visuelle sobre, clinique, pas de mascotte, pas d’accent marketing AMELO dans l’app.

### 7.2 Écrans principaux

1. **Assistant d’installation** (plein écran, une décision à la fois).
2. **Connexion / verrouillage**.
3. **Shell** : barre gauche compacte — Patients, Schéma (contexte patient), Imagerie, Scans 3D, Devis, Stock, Fournisseurs, Aide, Paramètres (selon rôle). Zone centrale + panneau droit contextuel.
4. **Liste patients** : recherche toujours visible, création, import CSV.
5. **Fiche patient** : en-tête (identité, âge calculé, alertes), onglets : Aperçu, Schéma, Imagerie, Scans, Documents, Devis, Consentements, Audit du dossier.
6. **Schéma** : voir ci-dessous.
7. **Visionneuses** imagerie et 3D (plein écran réversible).
8. **Éditeur de devis** + aperçu PDF.
9. **Stock** : articles, lots, alertes.
10. **Paramètres** : cabinet, utilisateurs, IA, NAS / chemins, sauvegardes, rétention cache, inactivité.
11. **Aide**.

### 7.3 Disposition du schéma dentaire

```
+------------------------------------------------------------------+
|  [Patient]  DUPONT Anaïs  ·  14/03/1987  ·  n° 2026-0142         |
|  Bandeau alertes  |  [Adulte] [Enfant] [Mixte]  [Légende]        |
+---------------------------------------------+--------------------+
|                                             |  Dent 16           |
|         arcade supérieure (11–18, 21–28)    |  Présence : …      |
|              (temporaires si mixte)         |  Faces : M O D V L |
|                                             |  ☐ Carie (praticien)|
|         arcade inférieure (41–48, 31–38)    |  Restauration : …  |
|                                             |  Actes             |
|   dent cliquée = contour fort + FDI         |  Radios / scans    |
|                                             |  [Ajouter un acte] |
+---------------------------------------------+--------------------+
```

Le dessin est un SVG (préféré, accessible, redimensionnable) ou un canvas si la performance l’exige. Chaque dent est un groupe cliquable avec `aria-label="Dent 16"`. La légende des couleurs est à côté, pas seulement au survol.

### 7.4 Accessibilité minimale v1

Navigation clavier sur la liste patients, la fiche et les formulaires. Focus visible. Les visionneuses 3D / DICOM peuvent dépendre de la souris, avec alternatives (boutons recentrer, zoom +/-).

---

## 8. Sécurité, RGPD, cadre juridique

### 8.1 Données de santé, HDS, MDR

- Les données restent sur le poste ou le réseau local du cabinet. **Pas d’hébergement chez PEOSS, donc pas de certification HDS à ce titre.** Le README et l’assistant le rappellent : si un cabinet voulait un jour un cloud, ce serait un autre produit, avec HDS, hors v1.
- ToothVibe v1 est un **outil de gestion et de visualisation**. Il ne pose pas de diagnostic automatique. La détection algorithmique de caries sur imagerie ferait basculer le logiciel vers le règlement MDR (classe IIa ou supérieure) : **hors v1, non négociable**.
- Mentions UI et documentation : aide, pas dispositif de diagnostic.

### 8.2 RGPD — mesures concrètes

- Base : intérêt légitime / obligation de tenue du dossier + consentements explicites pour usages non strictement nécessaires (IA).
- Minimisation : on n’envoie rien à un tiers par défaut.
- Droits : export, effacement (avec contrainte légale de conservation des dossiers médicaux : l’UI doit **avertir** que l’effacement est un droit RGPD qui peut entrer en conflit avec les durées de conservation des dossiers médicaux ; l’admin confirme). Texte d’avertissement à mettre dans `docs/rgpd.md` et dans la boîte de dialogue, pas un avis juridique long dans l’app.
- Journal d’audit consultable par l’admin (filtre par patient, utilisateur, date).
- Rôles et verrouillage automatique.
- Durée de session et cache local bornés.
- Politique de sauvegarde documentée, clé de restauration hors NAS.

### 8.3 Contrôles techniques

- Chiffrement au repos : SQLCipher (solo) ; volume NAS chiffré fortement recommandé + TLS +, si le calendrier le permet, chiffrement applicatif des champs d’identité en mode cabinet.
- TLS 1.2+ en cabinet, épinglage de certificat auto-signé dans le client.
- Argon2id, pas de JWT de longue durée non révocable.
- Secrets : trousseau OS (`keyring` / Coffre Windows / Keychain macOS / secret-service ou fichier de clé chiffré si l’environnement n’en a pas — documenté).
- Le serveur n’écoute pas sur `0.0.0.0` sans que l’admin l’ait choisi. Pare-feu : documenter le port LAN unique (8443).
- Dépendances : pas de télémétrie tierce dans la pile DICOM / 3D. Vérifier les licences (AGPL impose la compatibilité).
- Journaux applicatifs : pas de nom de patient, pas de secret, pas de jeton.

---

## 9. Conseiller IA — règles détaillées

**Rôle.** Copilote de rédaction et d’organisation pour le praticien et l’assistante. Il n’examine pas une radio pour en tirer un diagnostic.

**Fournisseur.** Champ `base_url` (ex. `https://api.mistral.ai/v1` ou tout endpoint compatible `POST /chat/completions`), `model`, clé. Pierre fournira une clé en fin de projet ; jusque-là : `TOOTHVIBE_AI_API_KEY` en variable d’environnement de dev, jamais commitée (`.env` dans `.gitignore`, exemple `.env.example` sans valeur).

**Stockage de la clé.** Trousseau OS du poste admin en solo ; coffre du serveur en cabinet (tous les postes utilisent le serveur, la clé n’est pas recopiée sur chaque poste). Jamais dans `localStorage`, jamais dans le dépôt, jamais dans un screenshot de doc avec une vraie clé.

**Flux d’envoi.**

1. L’utilisateur clique « Demander au conseiller ».
2. L’app assemble un contexte (devis, actes, schéma résumé, stock, etc.).
3. Module `tv-ai` **pseudonymise** (noms, prénoms, dates de naissance, téléphones, e-mails, adresses, n° de dossier, identifiants internes).
4. Un écran montre **exactement** le JSON / texte qui part (URL du fournisseur visible).
5. Case à cocher : « J’autorise l’envoi de ces données pseudonymisées à [fournisseur / URL]. Ce n’est pas un diagnostic. »
6. Envoi après consentement patient `ia` + cette case.
7. La réponse s’affiche comme brouillon éditable, jamais comme conclusion clinique figée.
8. Trace dans `ai_requests`.

**Prompt système (imposer dans le code).** L’IA doit refuser de diagnostiquer, de détecter des caries, de recommander un traitement comme s’il était prescrit. Elle peut reformuler ce que le praticien a déjà saisi, aider à expliquer, aider à rédiger, signaler un stock bas. Température basse. Pas d’images de radios envoyées en v1 (trop sensible, risque MDR). Les scans et DICOM ne sont pas attachés à l’appel.

---

## 10. Packaging, CI, signatures

- **CI GitHub Actions** : lint Rust (`fmt`, `clippy -D warnings` raisonnable), lint TS, tests unitaires et d’intégration (Postgres de service + SQLite), build `tv-server`, build Tauri **Windows, macOS, Linux** (matrix). Artifacts non signés sur les PRs.
- Installateurs : MSI ou NSIS (Windows), `.dmg` / `.app` (macOS), AppImage + `.deb` si le temps le permet (Linux).
- **Signature.** La CI prépare les hooks (`APPLE_IDENTITY`, `WINDOWS_PFX`, secrets GitHub) mais **ne contient aucune clé**. Documenter dans `docs/installation.md` : sans signature, Windows SmartScreen et Gatekeeper macOS avertissent — acceptable en interne, pas pour une distribution large. Pierre ajoutera les certificats plus tard.
- Versions semver, changelog, tag `v1.0.0`.
- Docker : images `tv-server` + `postgres:16`, pas de `:latest` non épinglé dans le compose de prod documenté (épingler un digest ou une mineure).
- Mises à jour : en v1, notification « une version existe » si l’admin active un flux (fichier `latest.json` sur un site sans donnée de santé), pas d’auto-update forcé. L’abonnement 15–50 € couvre le support et les binaires packagés, le code reste clonable.

---

## 11. Plan en 5 semaines

Travailler **dans l’ordre des jalons**. Ne pas commencer le jalon n+1 si les critères du jalon n ne passent pas, sauf dettes explicitement listées (max 3, chacune avec issue). Tâches dimensionnées pour un agent : une PR logique par tâche.

### Semaine 1 — Fondations (M1)

1. Initialiser le monorepo (Cargo workspace, pnpm, Tauri 2, Vite, i18n FR, AGPL, `.gitignore`, `.env.example` avec `TOOTHVIBE_AI_API_KEY=`).
2. Crates `tv-core`, `tv-crypto`, `tv-db` : migrations SQLite/SQLCipher et Postgres (schéma § 5, tables cabinet/users/sessions/audit au minimum).
3. Binaire `tv-server` : santé `/health`, auth, rôles ; sidecar solo 127.0.0.1.
4. Shell Tauri : login, verrouillage, navigation vide, thème.
5. Assistant d’installation **solo** (admin + cabinet + chemin données local).
6. Squelette CI (lint + tests + un build Linux pour commencer, matrix 3 OS en fin de semaine ou au plus tard M2).
7. `AGENTS.md` court + README d’amorçage.
8. Concevoir (interfaces Rust, pas forcément Docker final) `tv-files` et le mode cabinet pour ne pas peindre le solo dans un coin.

**Livrable M1.** On installe en solo, on se connecte, on verrouille, la CI verte compile le serveur et le desktop sur au moins un OS.

### Semaine 2 — Patients et schéma (M2)

1. CRUD patients, recherche, bandeau alertes, fixtures.
2. Consentements + export ZIP + effacement avec avertissement de conservation.
3. Pièces jointes via `tv-files` (stockage local d’abord, même API que le NAS).
4. Import CSV + rapport d’erreurs.
5. Package `odontogram` : SVG bouches adulte / enfant / mixte, FDI, clic, légende.
6. Tables dents / surfaces / actes, panneau latéral, saisie manuelle des caries.
7. Journal d’audit branché sur ces mutations.
8. Tests d’intégration patient + schéma.

**Livrable M2.** Parcours « créer un patient, cocher une carie sur une face, ajouter un acte, relancer l’app, tout est là ».

### Semaine 3 — Radios et 3D (M3)

1. Package `dicom-viewer` : import DICOM / JPG / PNG, panoramique et rétroalvéolaire, outils de base, annotations 2D.
2. Liaison `tooth_fdi` ↔ schéma.
3. Package `viewer-3d` : import STL / PLY / OBJ, orbite, recentrage, plafond de taille.
4. Mesures mm + annotations persistées.
5. Mode comparatif deux scans.
6. Fixtures (petit STL, petit DICOM, un JPG) et tests de non-régression « n’envoie jamais une image à l’IA ».
7. Performance basique (loader, pas de freeze UI).

**Livrable M3.** Sur une fiche patient fixture : ouvrir une radio, ouvrir un STL, mesurer, comparer deux meshes.

### Semaine 4 — Stock, devis, NAS multi-postes (M4)

1. Stock : articles, lots, mouvements, alertes seuil et péremption.
2. Fournisseurs, recommande, coffre chiffré (AC-FO2 vérifié par un test qui échoue si le secret est en clair).
3. Devis + calculs + PDF + numérotation concurrence-safe + statuts.
4. Docker Compose + `docs/nas.md` Synology / QNAP / SMB.
5. Mode cabinet : Postgres, TLS, épinglage certificat, mDNS ou URL, wizard « installer le serveur » / « rejoindre ».
6. `tv-files` sur volume NAS (bind mount), interdiction SQLite réseau (AC-N1).
7. Cache client chiffré + mode hors ligne lecture seule (AC-N5, AC-N6).
8. `tv-backup` : job planifié, `age`, rétention, wizard de restauration, feuille de clé.
9. Test à deux clients concurrents (AC-N2, AC-N3, AC-D3).

**Livrable M4.** Un compose de démo + deux clients : dossiers partagés, radio visible de l’autre poste, sauvegarde restaurable, coupure serveur = lecture seule.

### Semaine 5 — IA, aide, durcissement, paquets (M5)

1. `tv-ai` : client compatible OpenAI, pseudonymisation (tests), aperçu, opt-in, disclaimers, pas d’image, pas de détection de carie.
2. Paramètres IA, clé via trousseau / coffre, fallback `TOOTHVIBE_AI_API_KEY` en dev seulement.
3. Aide FAQ + mailto, sans fuite de dossier.
4. i18n relue, mentions RGPD, `docs/rgpd.md`, `docs/sauvegarde.md`, README de release.
5. Installateurs 3 OS, notes de signature, matrix CI complète.
6. Passe sécurité : logs propres, secrets, droits rôles, verrouillage, tests listés au § 12.
7. Jeu de fixtures démo et script « reset démo ».
8. Tag pré-1.0, changelog, liste des 3 dettes max éventuellement reportées.

**Livrable M5.** Binaires des 3 OS + compose NAS + ce cahier respecté + suite de tests verte. La vraie clé API est ajoutée par Pierre **en dehors du dépôt**.

### Ce qui peut glisser (dettes acceptables, pas le NAS)

Si le calendrier explose, on peut reporter, dans cet ordre seulement : thème sombre, mDNS (garder l’URL manuelle), `.deb` en plus de l’AppImage, chiffrement colonne par colonne Postgres (le volume chiffré + TLS restent). **On ne reporte ni le mode cabinet, ni le refus SQLite-réseau, ni les sauvegardes chiffrées, ni le hors-ligne lecture seule, ni les interdits Sécu / MDR / secrets.**

---

## 12. Plan de tests

### 12.1 Automatisés (CI)

- Unitaires `tv-core` : calculs devis (franchise TVA, TVA 20 %, arrondis), FDI (listes valides), pseudonymisation (cas nominaux et pièges : nom dans une note, téléphone à espaces), seuils de stock, rétention de sauvegarde.
- Unitaires `tv-crypto` : un secret coffre ne se déchiffre pas avec une mauvaise clé ; un dump de fixture ne contient pas le mot de passe fournisseur en clair.
- Intégration `tv-db` + `tv-server` : matrix SQLite et Postgres ; concurrence de deux créations de devis ; wizard refuse un chemin SQLite sur typologie réseau (chemins `//serveur/partage` et `/mnt/smb/...` simulés).
- Intégration fichiers : upload / download / delete, chemins UUID uniquement.
- Intégration backup : dump → archive `.age` → restore dans un répertoire vide → counts identiques.
- Frontend : tests composants du schéma (clic 16, face O), et d’un formulaire devis, via Vitest + Testing Library.
- Lint / typage : `tsc --noEmit`, clippy, fmt.
- Un test de contrat : l’arbre des routes n’expose aucun chemin `vitale`, `sesam`, `fse`, `dmp`, `detectCarie`, `autoDiagnos`.

### 12.2 Manuels minimaux (checklist release)

- Wizard solo sur Linux, Windows, macOS (au moins 2 OS réellement exercés).
- Wizard cabinet + Docker, second poste « Rejoindre », épinglage du certificat.
- Parcours clinique fixture : patient → schéma → radio → STL → mesure → devis PDF → alerte stock → recommande.
- Coupure API et démontage du volume fichiers : messages et lecture seule.
- Restauration de sauvegarde sur machine vide.
- IA avec clé de dev : aperçu pseudonymisé, refus sans consentement, disclaimer visible.
- Compte assistante : pas d’accès coffre ni destruction.

### 12.3 Fixtures obligatoires

Au moins : 3 patients fictifs (dont un enfant en dentition mixte), 1 panoramique DICOM de petite taille, 1 rétroalvéolaire JPG, 2 meshes STL légers, 5 articles de stock dont 1 sous seuil et 1 lot proche péremption, 1 fournisseur, 1 devis accepté. Licence des fichiers de fixtures : libre (à documenter). Pas de données réelles de cabinet.

---

## 13. Instructions pour l’agent de code

1. **Ce fichier est la spécification.** Ne pas la réécrire en entier. Si une décision fine manque, choisir l’option la plus simple qui respecte sécurité, hors-périmètre et critères, et la noter en 5 lignes dans `docs/decisions.md`.
2. **Avancer jalon par jalon** (M1 → M5). Une tâche = une PR cohérente, compilable, avec tests. Après chaque tâche : lancer les tests concernés et ne pas commiter un dépôt rouge.
3. **Interdits définitifs :** SESAM-Vitale, FSE, carte Vitale, télétransmission, DMP, détection automatique de caries ou diagnostic sur image, SQLite sur partage réseau multi-rédacteurs, secrets dans le repo, hébergement cloud de données de santé, envoi de radios/scans à l’IA.
4. **Secrets.** `.gitignore` sur `.env`, certificats, dumps. Exemple seulement dans `.env.example`. Placeholder de clé : `TOOTHVIBE_AI_API_KEY`. La vraie clé est fournie par Pierre à la fin, en local, via l’UI ou le trousseau, jamais par commit.
5. **Français** dans l’UI, les messages d’erreur et la doc utilisateur. Code et commentaires de code en anglais acceptables, noms de modules stables.
6. **Ne pas ajouter** d’agenda, de portail patient, de facturation d’abonnement, de publicité AMELO, de dépendance tracking.
7. **Priorité en cas de conflit :** sécurité et non-corruption des données > critère d’acceptation NAS > typographie du PDF. Un crash vaut mieux qu’une base corrompue.
8. **Commits** clairs, en anglais ou français, un sujet par commit. Pas de `git force` sur `main` déjà poussé.
9. **Quand un OS très ancien casse** un build : le laisser en *best effort*, documenter, ne pas abaisser la sécurité globale.
10. **Fin de chaque semaine :** mettre à jour le README (état du jalon, comment lancer en solo, comment lancer le compose, comment lancer les tests).

Commandes cibles à faire exister dès M1 :

```bash
pnpm i
cargo test --workspace
pnpm test
pnpm dev          # desktop solo + sidecar
docker compose -f docker/docker-compose.yml up   # dès M4, squelette possible plus tôt
```

---

## 14. Installation NAS — étapes que le produit et la doc doivent couvrir

Ces étapes font partie du livrable (doc + wizard), pas d’un guide oral.

**Préalable cabinet.** NAS (Synology, QNAP ou Linux) sur le LAN, volume de préférence chiffré, dossier partagé `ToothVibe-Data` avec sous-dossiers `files` et `backups`, compte de service dédié (pas le compte admin personnel du dirigeant), pas d’exposition de ces dossiers à Internet (pas de QuickConnect / relais cloud pour ce share).

**Topologie A (Docker sur le NAS).**

1. Créer le dossier partagé et les droits (lecture/écriture pour le compte de service uniquement).
2. Activer Container Manager / Container Station.
3. Charger le `docker-compose` ToothVibe, lier les volumes, épingler les versions d’image.
4. Générer (wizard ou script) le certificat TLS et le mot de passe Postgres / admin : afficher la feuille de récupération, demander une confirmation « j’ai enregistré la clé hors du NAS ».
5. Démarrer la pile, vérifier `/health`, ouvrir le port **LAN uniquement** (8443).
6. Sur chaque poste : installer ToothVibe, « Rejoindre un cabinet », coller `https://nas-cabinet.lan:8443` (ou mDNS), épingler l’empreinte, se connecter avec le compte créé par l’admin.
7. Activer la sauvegarde quotidienne vers `/ToothVibe-Data/backups`, lancer une sauvegarde test, puis une restauration test sur un environnement de démo avant la mise en prod réelle.

**Topologie B (poste serveur + NAS fichiers).**

1. Monter le share sur le poste serveur (SMB ou NFS) de façon persistante (redémarrage).
2. Installer ToothVibe en mode « J’installe le serveur » sur ce poste, pointer fichiers et sauvegardes vers le montage.
3. Laisser le poste allumé aux heures d’ouverture, empêcher la mise en veille.
4. Rejoindre depuis les autres postes comme ci-dessus.
5. Même rituel de sauvegarde / restauration test.

**Utilisateur non informaticien.** Chaque échec courant a un message : mauvais mot de passe du share, quota plein, NAS endormi, certificat changé, Postgres down, horloge désynchronisée. La doc contient une page « pannes fréquentes » de 10 lignes chacune, pas un roman.

---

*Fin du cahier des charges ToothVibe v1. Toute fonction nouvelle se discute après M5, pas pendant.*
