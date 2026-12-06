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
| Tests | Suite autonome `ToothVibe.Tests.exe` : **175 assertions** couvrant chiffrement, coffre, migration, RBAC, RGPD, audit, sauvegardes, NAS, licences, devis, pseudonymisation, ZIP/PDF, fichiers |

## Pièges d'implémentation notables (utile au mainteneur)

1. **C# 5 uniquement** : pas d'interpolation de chaînes ni de `nameof` ; les
   fichiers .rsp exigent des chemins en **barres obliques inverses** (csc
   interprète une barre oblique de début comme une option).
2. **Encodage des sources** : csc lit sans BOM en cp1252 — les chaînes
   applicatives restent en ASCII ; le guide PDF seul utilise des accents
   (source convertie en cp1252, sortie WinAnsi).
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
