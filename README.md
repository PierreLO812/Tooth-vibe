# ToothVibe

**Logiciel de gestion pour cabinet dentaire — simple, leger, installe en un double-clic.**

ToothVibe est un logiciel Windows autonome pour praticiens dentistes : dossiers patients,
schema dentaire interactif (numeration FDI), imagerie 2D, scans 3D, gestion du stock,
devis, et un conseiller IA integre pour vous aider a rediger (jamais pour diagnostiquer).

---

## Installation (30 secondes)

1. Recuperer le fichier **`ToothVibe.exe`** (dans ce depot, ou reconstruit avec `build.bat`).
2. Le copier ou vous voulez (Bureau, `C:\ToothVibe`...).
3. **Double-cliquer dessus.** C'est tout.

Aucune installation, aucun compte en ligne, aucun serveur : ToothVibe fonctionne
entierement sur votre ordinateur et vos donnees restent chez vous.

> **Si votre antivirus affiche une alerte** au premier lancement : ToothVibe est un
> logiciel neuf non encore "signe" (la signature numerique coute cher et n'est pas
> obligatoire). Cliquez sur **Autoriser / Restaurer**. Le fichier present dans ce depot
> est compile a partir du code source visible ici meme — vous pouvez tout verifier.

Au premier lancement, l'assistant vous demande :
- le **nom du cabinet**, l'adresse, le telephone (imprimes sur les devis) ;
- la creation du **compte administrateur** (mot de passe de 10 caracteres minimum) ;
- le **temps d'inactivite** avant verrouillage automatique de l'ecran.

Vous pouvez ensuite creer des comptes **praticien**, **assistante** et **administrateur**
dans Parametres > Utilisateurs.

## Ou sont mes donnees ? (important)

Tout est stocke dans un seul dossier, en clair sur votre machine :

```
C:\Users\<votre-nom>\AppData\Roaming\ToothVibe\
    data.json    <- toutes les donnees du cabinet
    files\       <- les fichiers importes (radios, scans, documents)
```

**Sauvegarde** : copiez ce dossier sur une cle USB ou un disque externe une fois par
semaine (Parametres > Outils de donnees affiche le chemin exact, et permet d'effacer ou
d'exporter un dossier patient). Une sauvegarde sur un **second disque** est vivement
recommandee — un disque dur qui meurt sans sauvegarde, ce sont des dossiers perdus.

## Fonctionnalites

| Module | Ce que vous pouvez faire |
|---|---|
| **Patients** | Fiches completes (coordonnees, allergies, antecedents), recherche rapide et tolerant aux fautes de frappe, import CSV depuis votre ancien logiciel, export et effacement RGPD. |
| **Schema dentaire** | Odontogramme FDI interactif (adulte / enfant / mixte) : statut par dent (presente, extraite, implant, couronne, prothese...), caries et restaurations face par face (M-O-D-V-L), notes, historique des actes par dent. |
| **Imagerie 2D** | Panoramiques, retro-alveolaires, photos : zoom, rotation, negatif, luminosite/contraste, annotations (fleches + textes) sauvegardees sur l'image. Lecture des fichiers DICOM non compresses. |
| **Scans 3D** | Visualisation STL / OBJ / PLY sans plugin : rotation, zoom, mesure de distances en millimetres, et **comparatif cote a cote** de deux scans avec vues synchronisees. |
| **Stock** | Articles, lots, dates de peremption : alertes automatiques (seuil bas, expire bientot, deja expire), entrees/sorties, liste de reapprovisionnement a copier ou imprimer. |
| **Fournisseurs** | Annuaire simple relie au stock. |
| **Devis** | Numerotation automatique (DV-2024-00001), calculs HT/TVA/TTC (TVA non applicable si franchise), impression A4 avec en-tete du cabinet, verrouillage une fois accepte/refuse, duplication. |
| **Conseiller IA** (optionnel) | Vous aide a rediger des courriers, rappels d'hygiene, explications pour patients : le texte envoye est **pseudonymise** (noms, dates, telephones remplaces par des jetons), la reponse est un **brouillon a relire** — jamais un diagnostic. Desactive par defaut, requiert votre cle OpenAI (ou compatible) dans Parametres. |
| **Journal d'audit** | Chaque action sensible (suppression, export, connexion...) est enregistree avec la date et l'utilisateur. |

### Donnees de demonstration

Parametres > Outils de donnees > **Charger les donnees de demonstration** : cree 3
patients fictifs "TEST" (dont un enfant en dentition mixte), du stock avec des
alertes, un devis accepte, une radio et deux scans 3D. Utile pour decouvrir le
logiciel sans toucher a de vrais patients.

## Rebuild depuis les sources (pour developpeurs)

Pas besoin d'installer quoi que ce soit : Windows 10/11 contient deja le compilateur.

```
build.bat
```

ou a la main :

```
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe @app.rsp
```

Le code est du C# 5 classique (WinForms), sans dependance externe : tout tient dans
un unique `ToothVibe.exe` d'environ 240 Ko. Les tests automatiques (38 assertions)
se compilent avec `@tests.rsp` et ecrivent leur rapport dans `toothvibe_selftest.txt`.

## Licence

AGPL-3.0 (voir `LICENSE`). Le code est fourni en entier, sans fonctionnalite cachee.

## Limitations connues (edition "local-first")

Cette version est volontairement **mono-poste** : les donnees ne se partagent pas
entre plusieurs ordinateurs (pas de reseau), et le "verrouillage" ne protege que
l'ecran, pas un disque chiffre. Pour un cabinet multi-praticiens avec NAS et
synchronisation, voir `docs/decisions.md` qui decrit la trajectoire prevue par la
specification (`TOOTHVIBE_SPEC.md`) et ce que cette edition couvre.

Support : voir la page Aide dans l'application.
