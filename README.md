# ToothVibe

**Logiciel de gestion pour cabinet dentaire — simple, léger, chiffré, installé en un double-clic.**

ToothVibe est un logiciel Windows autonome pour praticiens dentistes : dossiers patients,
schéma dentaire interactif (numérotation FDI), imagerie 2D et DICOM, scans 3D, gestion du
stock, devis, conseiller IA optionnel — et **toutes les données chiffrées sur le disque**
(AES-256). Aucune dépendance externe : un seul exécutable d'environ 330 Ko.

---

## Installation

**Version portable (30 secondes)**

1. Récupérez `dist\ToothVibe.exe` (ou reconstruisez-le avec `build.cmd`).
2. Copiez-le où vous voulez (Bureau, `C:\ToothVibe`...).
3. Double-cliquez. C'est tout.

**Version installateur (recommandée en cabinet)**

Ouvrez `installer\ToothVibe.iss` dans [Inno Setup 6](https://jrsoftware.org/isinfo.php)
et cliquez sur Compiler : vous obtenez `ToothVibe-Setup.exe` (raccourcis menu Démarrer +
bureau, désinstallation qui **ne supprime jamais vos données**).

> **SmartScreen / antivirus** : au premier lancement, Windows peut afficher
> « Windows a protégé votre ordinateur » pour un programme neuf non signé.
> Cliquez sur **Informations complémentaires** puis **Exécuter quand même**.
> Un certificat de signature (option `TV_SIGN_CERT` dans `build.cmd`) supprime
> cette alerte.

## Premier lancement : l'assistant

Au tout premier démarrage, un assistant vous guide :

1. **Nom du cabinet**, adresse, téléphone (imprimés sur les devis) ;
2. **Code de récupération** : un code de 24 caractères (120 bits d'aléa,
   base32 sans caractères ambigus) affiché **une seule fois**, avec copie.
   Recopiez-le sur papier et rangez-le sous clé — il permet de rouvrir les
   données chiffrées sur un nouvel ordinateur ou une autre session Windows.
   Sans lui et sans le compte Windows d'origine, les données sont indéchiffrables ;
3. **Compte administrateur** : votre nom et un mot de passe (12 caractères
   minimum, au moins un chiffre).

Vous créez ensuite des comptes **praticien**, **assistante** et **administrateur**
dans Paramètres > Utilisateurs : chaque rôle a des droits distincts, vérifiés
au niveau des données (pas seulement des menus grisés).

## Où sont mes données ? (chiffrées)

```
%APPDATA%\ToothVibe\
    data.tvdb    <- toutes les données du cabinet, chiffrées (AES-256)
    files\       <- radios, scans, documents : chiffrés individuellement
    key.tvk      <- clé maîtresse protégée par Windows DPAPI + votre phrase
```

- **Chiffrement au repos** : AES-256-CBC + HMAC-SHA256 (encrypt-then-MAC).
  La clé maîtresse aléatoire est protégée par DPAPI (compte Windows) **et**
  par votre phrase de récupération (PBKDF2-SHA256, 310 000 itérations).
- **NAS multi-postes** : Paramètres > Données > Dossier des données accepte un
  chemin réseau (`\\NAS\ToothVibe`). Un seul poste écrit à la fois (verrou
  mono-écrivain avec battement de cœur) ; les autres postes ouvrent en lecture
  seule avec un message clair. En cas de coupure réseau : lecture seule + nouvel
  essai, jamais de perte de données.
- **Sauvegardes chiffrées automatiques** : quotidienne + à la fermeture,
  **hebdomadaire le lundi et mensuelle le 1er du mois**, rotation 7 quotidiennes /
  4 hebdomadaires / 12 mensuelles, dossier local ou réseau au choix.
  Restauration d'un clic avec vérification d'intégrité et instantané de
  sécurité préalable. En cas de coupure du dossier (NAS débranché) en cours
  de session : bascule automatique en lecture seule avec message, jamais de
  perte silencieuse.
- **Mots de passe** : PBKDF2-HMAC-SHA256 (310 000 itérations, sel aléatoire de
  16 octets), mise à niveau transparente des anciens hashs, comparaison en
  temps constant.

## Licence et essai

ToothVibe démarre en **essai de 14 jours** complet, sans carte bancaire. Activez
une licence dans Paramètres > Licence (fichier `.tvlic` signé RSA-2048 fourni par
l'éditeur). Après expiration : **15 jours de courtoisie**, puis mode **lecture
seule** — vos données restent toujours consultables et exportables, jamais bloquées.

L'outil de génération de licences (`tools\Keygen.exe`, construit par `build.cmd`)
reste chez l'éditeur : la clé privée de signature **n'est jamais livrée ni archivée
dans ce dépôt**.

## Fonctionnalités

| Module | Ce que vous pouvez faire |
|---|---|
| **Patients** | Fiches complètes (coordonnées, NIR facultatif, allergies, antécédents), recherche tolérante aux fautes de frappe, import CSV, export RGPD (ZIP : résumé PDF + JSON + fichiers d'origine), effacement définitif vérifié sans orphelins. |
| **Odontogramme** | FDI interactif (adulte / enfant / mixte) : statut par dent, caries et restaurations face par face (M-O-D-V-L), notes, historique des actes par dent. |
| **Imagerie 2D** | Panoramiques, rétro-alvéolaires, photos : zoom, rotation, négatif, luminosite/contraste, annotations sauvegardées. DICOM : le fichier d'origine est conservé, fenêtrage luminosité/contraste, export anonymisé. |
| **Scans 3D** | STL / OBJ / PLY : rotation, zoom, mesures en millimètres, comparatif côte à côte de deux scans. |
| **Stock** | Articles, lots, dates de péremption : alertes automatiques (seuil bas, expire bientôt, expiré), entrées/sorties, liste de réapprovisionnement. |
| **Fournisseurs** | Annuaire relié au stock + **coffre d'accès chiffré** (login/mot de passe/URL du portail) : révélation après saisie du mot de passe, masquage automatique, presse-papiers vidé. |
| **Devis** | Numérotation automatique (DV-2025-00001), HT/TVA/TTC, option franchise « TVA non applicable, art. 293 B du CGI », impression A4 avec bloc signature « Bon pour accord », verrouillage une fois accepté/refusé. |
| **Conseiller IA** (optionnel) | Aide à la rédaction (courriers, rappels d'hygiène). **Pseudonymisation systématique** avant envoi (noms, dates, téléphone, e-mail, adresse, NIR), prévisualisation exacte de ce qui part, accord explicite requis, réponse = brouillon à relire, jamais un diagnostic. Compatible OpenAI/Mistral. |
| **Sécurité** | Verrouillage plein écran (F12, inactivité, session Windows), blocage anti-force-brute (délai croissant), journal d'audit chaîné cryptographiquement avec vérification d'intégrité. |
| **RGPD** | Consentements par patient, durée de conservation réglable, registre des traitements, export et effacement intégral. |

### Données de démonstration

Paramètres > Démonstration > **Charger les données de démonstration** : patients
fictifs, stock avec alertes, devis, scans 3D. Utile pour découvrir le logiciel ;
entièrement optionnel et effaçable en un clic.

## Documentation

- `docs/Guide-ToothVibe.pdf` — guide utilisateur en français (regénéré par `build.cmd`).
- `docs/rgpd.md` — conformité RGPD du cabinet.
- `docs/QA.md` — liste de contrôle qualité exécutée à chaque livraison.
- `docs/decisions.md` — décisions d'architecture.
- Aide intégrée : page Aide dans l'application.

## Reconstruire depuis les sources

Aucune installation : Windows 10/11 contient déjà le compilateur C#.

```
build.cmd
```

Le script compile l'application (`app.rsp`, C# 5 / WinForms / .NET Framework 4,
**0 erreur, 0 avertissement, avertissements traités en erreurs**), la suite de
tests (`tests.rsp`), le guide PDF et l'outil éditeur de licences, puis signe
facultativement avec `signtool` si `TV_SIGN_CERT` est défini.

### Tests automatiques (271 assertions)

```
dist\ToothVibe.Tests.exe
```

Couvre : chiffrement (allers-retours, falsification, 1 Mo), coffre DPAPI + code
de récupération, migration des données en clair, PBKDF2 (vecteurs RFC),
verrouillage, RBAC, effacement RGPD (zéro orphelin sur disque, instantané
`.bak` régénéré, audit anonymisé, archives antérieures signalées et purgeables),
chaîne d'audit, sauvegarde/restauration (dont planning lundi/1er du mois et
bascule lecture seule sur coupure), verrou NAS (poste distant, orphelin, même
poste), licences (valide, courtoisie, périmée, falsifiée, essai), calculs de
devis et arrondis, pseudonymisation (incl. NIR), ZIP/PDF, magasin de fichiers
chiffrés et liste blanche d'ouverture externe. Le rapport est écrit
dans `toothvibe_selftest.txt`, le code de sortie vaut le nombre d'échecs.

## Licence du code

AGPL-3.0 (voir `LICENSE`). Code fourni en entier, sans fonctionnalité cachée.
Notices tierces : Aide > À propos dans l'application.

## Support

Un plantage écrit un journal technique **sans données patient**
(`%APPDATA%\ToothVibe\logs\`). Aide > À propos > **Envoyer au support** ouvre un
e-mail pré-rempli avec le journal attaché.
