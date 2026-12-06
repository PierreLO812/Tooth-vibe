# ToothVibe — Decisions d'architecture et ecarts a la specification

## Contexte

`TOOTHVIBE_SPEC.md` decrit l'architecture **complete** visee a terme :
application recompilee multi-plateformes (Tauri), base Postgres, synchronisation
NAS, partage multi-postes, etc. La demande du cabinet etait une **edition
immEDIATEment utilisable, legere, sans installation**. Cette livraison est
l'edition **"local-first solo"** : tout ce qui est utilisable au quotidien par
un praticien seul, sur un seul poste, dans un unique `.exe`.

## Decisions retenues

| Sujet | Spec complete | Edition livree (raison) |
|---|---|---|
| UI | Tauri (Rust + web) | **WinForms/.NET 4** — compile par le compilateur deja present dans Windows, zero installation, un seul exe de ~240 Ko |
| Donnees | PostgreSQL | **JSON local unique** (`%APPDATA%\ToothVibe\data.json`) avec ecriture atomique (tmp + .bak + .corrupt) — pas de serveur a maintenir pour un solo |
| Multi-poste | API + synchronisation NAS | Mono-poste (le JSON n'est pas concu pour des acces concurrents) |
| Auth | JWT / serveur | Sessions locales : comptes + PBKDF2 + verrouillage auto |
| IA | Proxy serveur dedie | Appel direct configurable, **pseudonymisation client obligatoire** + consentement par patient |
| DICOM | Orthanc | Lecteur DICOM non compresse integre ; les fichiers compresses sont convertis en PNG a l'import |
| 3D | Module natif + GPU | Rendu logiciel (painter's algorithm, flat shading) : STL/OBJ/PLY, mesures mm, comparatif — suffisant pour des archives de scans |
| Impressions | Serveur de templates | `PrintDocument` natif (devis A4, listes) + PDF via l'apercu d'impression Windows |

## Dette acceptee

1. **C# 5** : le compilateur integre de Windows s'arrete a C# 5 (pas de
   string interpolation, etc.). Les fichiers prennent ce constraint en compte ;
   une migration vers `dotnet build` levera la limitation.
2. **JSON concurrentiel** : pas d'acces multi-process ; le mutex single-instance
   de l'application evite les ecritures croisees.
3. **Rendu 3D logiciel** : pas de GPU, limite a ~200 Mo/mesh (garde-fou code).
4. **Pas de signature de code** : les antivirus peuvent afficher une premiere
   alerte (faux positif usuel pour un binaire neuf non signe) ; le README
   documente la reponse a donner.

## Trajectoire (roadmap)

1. **v1.x (cette edition)** : fiabilite, retours terrain du cabinet.
2. **v2** : migration `dotnet`/self-contained single-file, chiffrement au repos
   (SQLCipher ou dossier chiffre), sauvegardes automatiques planifiees.
3. **v3** : edition multi-postes de la spec complete (serveur Postgres,
   synchronisation NAS, partages de roles) — reprise telle quelle de
   `TOOTHVIBE_SPEC.md`.

## Choix de tests

Le depot contient `tests/Tests.cs` : 38 assertions sur les calculs de devis
(arrondis fiscaux au centime, franchise), la numerotation FDI (validite,
libelles, faces par type de dent), la pseudonymisation IA (nom accente, tel
avec/sans espaces, jetons) et les regles de mot de passe. Le binaire compile
via `tests.rsp` ecrit son rapport dans `toothvibe_selftest.txt`.
