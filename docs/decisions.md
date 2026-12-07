# ToothVibe — Décisions d'architecture

## Contexte

`TOOTHVIBE_SPEC.md` décrit une architecture cible multi-plateformes (Tauri,
Postgres, synchronisation multi-postes). La demande du cabinet était une
application **immédiatement utilisable, légère, sans installation complexe**.
La v1.0 livre cette édition locale — mais **complète sur le plan sécurité** :
chiffrement au repos intégral, NAS multi-postes, sauvegardes chiffrées
automatiques, licences hors ligne.

## Décisions retenues

| Sujet | Approche v1.0 (raison) |
|---|---|
| UI | **WinForms / .NET Framework 4, compilé par le csc intégré à Windows** — zéro installation, un exe portable de ~330 Ko, haute résolution via manifeste `dpiAware` |
| Données | **Conteneur chiffré unique** (`data.tvdb`, AES-256-CBC + HMAC-SHA256 encrypt-then-MAC), écriture atomique (tmp + `.bak`), repli sur le dernier instantané sain |
| Clé maîtresse | Aléatoire 256 bits, protégée par **DPAPI CurrentUser ET phrase de récupération** (PBKDF2-HMAC-SHA256 310 000 itérations) — le coffre suit le dossier de données, donc fonctionne sur NAS depuis un autre poste |
| Mots de passe | PBKDF2-HMAC-SHA256 manuel (le `Rfc2898DeriveBytes` du Framework 4 est limité à SHA-1), format `pbkdf2s$310000$salt$hash`, mise à niveau transparente des anciens hashs |
| Multi-postes / NAS | **Verrou mono-écrivain par fichier** `writer.lock` (battement de cœur 30 s, reprise des verrous orphelins > 2 min, détection de poste par nom + horodatage UTC round-trip) ; lecture seule sinon, jamais de perte |
| Sauvegardes | Archives **doublement chiffrées** (TVARCH1, AES-CBC+HMAC), rotation 7/4/12, restauration vérifiée avec instantané de sécurité préalable |
| RBAC | Matrice de rôles (praticien / assistante / admin) **vérifiée dans chaque méthode du Store**, pas seulement dans l'UI ; la lecture seule de licence est aussi appliquée au niveau données |
| Audit | Journal **chaîné par hachage** (chaque entrée hache la précédente), vérification d'intégrité dans l'écran RGPD |
| Licence | Fichier `.tvlic` **signé RSA-2048/SHA-256** (payload JSON + signature, clé publique intégrée, clé privée chez l'éditeur uniquement) ; essai 14 j gravé dans le conteneur + tampon DPAPI local anti-retour-arrière ; courtoisie 15 j puis lecture seule — jamais de blocage des données |
| IA | Appel direct à un endpoint OpenAI-compatible (Mistral inclus), **pseudonymisation client obligatoire** (NIR y compris), prévisualisation exacte, opt-in par envoi |
| DICOM | Lecteur non compressé intégré ; le fichier d'origine est **toujours conservé** ; les syntaxes compressées donnent un message clair (pas de dépendance native) |
| 3D | Rendu logiciel (painter's algorithm, flat shading) : STL/OBJ/PLY, mesures mm, comparatif — suffisant pour des archives de scans, garde-fou ~200 Mo |
| Impressions | `PrintDocument` natif (devis A4, listes) ; PDF minimal maison (WinAnsi, multipage) pour les résumés et le guide — aucune dépendance |
| Tests | Suite autonome `ToothVibe.Tests.exe` couvrant chiffrement, coffre, migration, RBAC, RGPD, audit, sauvegardes, NAS, licences, devis, pseudonymisation, ZIP/PDF, fichiers, agenda, facturation et modules cliniques |

## Décisions ajoutées en v1.1.0

| Sujet | Approche v1.1.0 (raison) |
|---|---|
| Agenda | **Agenda intégré au conteneur chiffré** (pas de base séparée) : rendez-vous, absences, congés, tâches dans `data.tvdb` ; conflits détectés au niveau du Store ; **périmètre par praticien** — chaque praticien ne voit que ses rendez-vous, l'admin voit tout (vérifié dans les méthodes du Store, pas seulement l'UI) |
| Jours fériés | **Calculés**, pas de table figée : Pâques (algorithme de Meeus), lundi de Pâques férié, mardi de Pâques ouvré ; jours fixes légaux français ; **vacances scolaires volontairement non préchargées** (varient par zone, à saisir comme absences si besoin) |
| Facturation | **Pièces immuables une fois émises** (brouillon modifiable, émission = verrouillage), avoirs plafonnés au payé, contre-passation plutôt que suppression ; **tous les montants en `decimal`** (20 scénarios testés contre le double pour garantir les centimes) ; clôture mensuelle pour verrouiller une période |
| RGPD vs comptabilité | À l'effacement d'un patient : **les pièces comptables sont conservées mais anonymisées** (« Patient effacé (RGPD) ») — obligation de conservation comptable — tandis qu'échéanciers et relances sont supprimés ; comportement documenté dans `docs/rgpd.md` |
| Rappels de rendez-vous | **Pas d'envoi automatique de SMS/e-mail** : l'agenda produit une **liste à rappeler** et les relances/lettres s'impriment ou s'ouvrent dans le logiciel de messagerie du poste (mailto) ; aucun serveur tiers, aucune donnée envoyée — cohérent avec l'architecture locale |
| Ordonnances | **Bizone praticien/patient imprimée** avec bandeau allergies, mais **avertissement affiché : ce n'est pas une ordonnance sécurisée** au sens réglementaire (pas de traçabilité cryptographique exigée par les textes) ; l'appelation « ordonnance » est évitée dans l'interface au profit de « prescription » |
| Handover praticien | **Pas de reprise automatique de l'historique** d'un praticien partant : l'administrateur peut réaffecter ou clôturer manuellement ; le handover automatique est renvoyé à la v1.2 (B2) pour ne pas bâtir une fonction sur des hypothèses métier non validées |
| Tableau de bord | Le CA n'est **pas ventilé par praticien** dans les statistiques (les règlements du cabinet ne sont pas attribués individuellement dans le modèle) ; cette limitation est affichée et documentée plutôt que masquée |
| Encodage des sources | **UTF-8 avec BOM + `/codepage:65001`** depuis la v1.1.0 : l'agenda et la facturation utilisent des chaînes accentuées ; csc lit sans BOM en cp1252 sinon. Toutes les sources doivent être enregistrées en UTF-8 (BOM) |
| Fenêtres | Classe de base `TvForm` commune (échelle DPI, croix, `FormBorderStyle`, police) ; `Store` est une classe `partial` répartie en `Store*.cs` par module (StoreAgenda, StoreBilling, StoreClinic) |
| Plans de traitement | `PlanSessionsForm` écrit `l.SessionNo` directement (ligne de devis en mémoire) puis appelle `Store.Save()` : c'est la seule écriture `Data.*` hors du Store, assumée — les lignes de devis ne passent pas par une méthode dédiée du Store |
| Performance conteneur | `Save()` utilise **FastJsonWriter** (accesseurs de champs/propriétés compilés par arbres d'expressions, une fois par type) et **AES CryptoAPI** (`AesCryptoServiceProvider`) au lieu d'`AesManaged` (managé, ~30 Mo/s) : 5 000 patients + 40 000 rendez-vous = ~460 ms (seuil testé 700 ms). La lecture reste en `JavaScriptSerializer` ; le format écrit est compatible (champs + propriétés publics, dates `\/Date()\/`) |
| Imputation des règlements | Un règlement sans facture rattachée (et non marqué acompte) est **imputé automatiquement aux factures ouvertes**, de la plus ancienne à la plus récente ; le reliquat reste un acompte sur le solde du patient. Règle d'imputation classique, testée ; l'affectation manuelle reste possible |
| Arrondis de facture | Calculs en **décimal** (`decimal.Round(..., AwayFromZero)`) puis rendus en `double` : les demi-centimes binaires (45,505 × 2) ne dérivent plus. Les devis gardent leur logique historique (tests v1.0 inchangés) |
| Pièces comptables | Une facture émise est immuable ; l'avoir est la seule correction possible ; l'annulation d'un règlement se fait par **contre-passation** (écriture inverse) : rien ne disparaît de l'historique comptable |
| Numérotation des pièces | `FA-année-00001`, `AV-année-00001`, `RB-année-00001` (séquence par préfixe et par année, sans trou) |

## Pièges d'implémentation notables (utile au mainteneur)

1. **C# 5 uniquement** : pas d'interpolation de chaînes ni de `nameof` ; les
   fichiers .rsp exigent des chemins en **barres obliques inverses** (csc
   interprète une barre oblique de début comme une option).
2. **Encodage des sources** : depuis la v1.1.0, toutes les sources sont en
   **UTF-8 avec BOM** et compilées avec `/codepage:65001` (chaînes accentuées
   dans l'UI agenda/facturation). Un fichier enregistré sans BOM sera mal lu
   par csc (cp1252).
3. **Docking WinForms** : les contrôles s'amarrent en ordre inverse d'ajout ;
   le contrôle `Fill` doit être en index 0 (`SetChildIndex`).
4. **Antivirus** : les binaires console non manifestés ont été mis en
   quarantaine une fois pendant le développement ; tout livrable est un
   `winexe` avec manifeste et métadonnées de version.

## Trajectoire (roadmap)

1. **v1.x** : retours terrain, petites corrections.
2. **v2** : migration `dotnet` self-contained (lève la contrainte C# 5),
   signature de code systématique, module serveur optionnel pour la
   synchronisation temps réel.
3. **v3** : édition multi-cabinets de `TOOTHVIBE_SPEC.md` (Postgres,
   ordonnanceur, partages de rôles) — la sécurité et le format chiffré actuels
   restent la base.
