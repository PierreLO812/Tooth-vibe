# QA — liste de contrôle de livraison ToothVibe 1.0.2

Chaque livraison exécute cette liste. Résultats ci-dessous : exécution réelle
du 06/12, v1.0.2 (machine de build, Windows, .NET Framework 4 in-box, compilateur csc).

## 1. Compilation

| # | Point de contrôle | Résultat |
|---|---|---|
| 1.1 | `build.cmd` s'exécute en une commande, sans installation | PASS — 5/5 étapes, code retour 0 |
| 1.2 | Application : 0 erreur, **0 avertissement** (`/warn:4 /warnaserror+`) | PASS |
| 1.3 | Tests : 0 erreur, 0 avertissement | PASS |
| 1.4 | Sorties dans `dist\` : ToothVibe.exe (331 Ko), ToothVibe.Tests.exe | PASS |
| 1.5 | Guide PDF régénéré (`docs\Guide-ToothVibe.pdf`, accents français vérifiés) | PASS — 2 pages |
| 1.6 | Outil éditeur Keygen.exe construit séparément de l'application | PASS |

## 2. Tests automatiques (définition du fait)

| # | Point de contrôle | Résultat |
|---|---|---|
| 2.1 | `dist\ToothVibe.Tests.exe` : code de sortie = 0 | PASS |
| 2.2 | Total : **271 PASS / 0 FAIL** (rapport `toothvibe_selftest.txt`) | PASS |
| 2.3 | Chiffrement : aller-retour, IV aléatoire, falsification (chiffre, MAC, troncature), mauvaise clé, 1 Mo | PASS |
| 2.4 | PBKDF2 : vecteurs RFC (c=1, 2, 4096) conformes à une implémentation de référence, format de stockage, re-hash des anciens hashs | PASS |
| 2.5 | Coffre : DPAPI + phrase de récupération, changement de phrase, secrets | PASS |
| 2.6 | Migration depuis `data.json` en clair : conteneur créé, original écrasé, fichier chiffré intact, chaîne d'audit habilitee | PASS |
| 2.7 | RBAC : refus au niveau données (assistante, praticien, lecture seule licence), export toujours permis | PASS |
| 2.8 | Effacement RGPD : 2 fichiers effacés, **zéro orphelin sur disque**, toutes entités supprimées, identité anonymisée (NIR inclus), audit anonymisé, **instantané `.bak` régénéré sans le dossier**, **archives antérieures détectées, purgeables, et sauvegarde post-effacement propre** | PASS |
| 2.9 | Chaîne d'audit : vérification, falsification et suppression détectées, reconstruction après anonymisation RGPD | PASS |
| 2.10 | Sauvegardes : rotation 7/4/12, **planning lundi (hebdo) et 1er du mois (mensuelle)**, restauration exacte, archive falsifiée refusée | PASS |
| 2.11 | Verrou NAS : poste distant refusé (nom affiché), verrou orphelin repris, reprise même poste, libération ; **coupure en cours de session = bascule lecture seule avec message** | PASS |
| 2.12 | Licences : valide, courtoisie 15 j, périmée (lecture seule), falsifiée, essai 14 j, essai dépassé | PASS |
| 2.13 | Devis : totaux, TVA, franchise, arrondis, numérotation | PASS |
| 2.14 | Pseudonymisation : noms, dates, téléphone, e-mail, dossier, NIR littéral + motif générique, accents | PASS |
| 2.15 | ZIP/PDF : aller-retour, CRC falsifié détecté, PDF multipages | PASS |
| 2.16 | Verrouillage : throttle exponentiel (0/0/2/4/16/300 s), mauvais mots de passe jamais acceptés | PASS |
| 2.17 | Code de récupération : format base32 (6 groupes de 4), 120 bits d'entropie, alphabet sans caractères ambigus | PASS |
| 2.18 | Ouverture externe : http(s)/mailto et liste blanche d'extensions uniquement (exe, bat, cmd, ps1, scr, lnk, `file://` refusés) | PASS |
| 2.19 | RBAC : SetAiKey, SaveSettings, mots de passe et comptes réservés à l'admin au niveau des données | PASS |

## 3. Test de fumée de l'exécutable réel (`tools\smoke-migration.ps1`)

| # | Point de contrôle | Résultat |
|---|---|---|
| 3.1 | Lancement de `dist\ToothVibe.exe`, processus vivant, fenêtre affichée (« ToothVibe - licence ») | PASS |
| 3.2 | Migration réelle d'un dossier v1 : conteneur chiffré créé, `data.json` en clair détruit, `key.tvk` créé, verrou `writer.lock` présent | PASS |
| 3.3 | Fichier v1 en clair chiffré en place (magic TV1) | PASS |
| 3.4 | Nettoyage `%APPDATA%\ToothVibe` après test (première utilisation propre pour l'utilisateur) | PASS |

## 3b. Smoke test de l'assistant réel (`tools/smoke-wizard.ps1`, v1.0.2)

| # | Point de contrôle | Résultat |
|---|---|---|
| 3b.1 | Premier lancement : boîte d'essai affichée puis validée | PASS |
| 3b.2 | Assistant étape 1 : raison sociale saisie, étape suivante atteinte | PASS |
| 3b.3 | Assistant étape 2 : administrateur saisi (nom, e-mail, mot de passe masqué + confirmation) | PASS |
| 3b.4 | Assistant étape 3 : code de récupération confirmé, « Terminer » actif | PASS |
| 3b.5 | **L'assistant se termine SANS « Aucune session ouverte. »** : boîte de fin d'installation puis fenêtre de connexion | PASS |
| 3b.6 | Connexion avec le mot de passe créé → écran principal atteint | PASS |
| 3b.7 | Sur disque : conteneur chiffré, coffre, verrou mono-écrivain, sauvegardes créées | PASS |
| 3b.8 | Nettoyage `%APPDATA%` après test | PASS |

## 4. Paire de clés de licence (éditeur)

| # | Point de contrôle | Résultat |
|---|---|---|
| 4.1 | `tools\verify-license-pair.ps1` : licence signée par la clé privée locale, vérifiée par la clé publique intégrée | PASS — LICENSE-VERIFY-OK |
| 4.2 | `toothvibe-license-private.xml` absent du dépôt (`.gitignore`) | PASS |

## 5. Vérifications non automatisables sans interaction

Les points suivants dépendent d'une session graphique interactive ; ils sont
couverts par le code et les tests unitaires, mais **non vérifiés au clic** lors
de cette livraison :

- ~~Parcours complet de l'assistant~~ : **automatisé depuis la v1.0.2**
  (`tools/smoke-wizard.ps1`, section 3b) ;
- Impression réelle d'un devis sur imprimante (le rendu A4 est généré et
  vérifié par les tests, pas la sortie papier) ;
- Dialogue de restauration et de déplacement NAS dans l'interface (la mécanique
  est testée en coulisses) ;
- Rendu visuel à 125-150 % de mise à l'échelle (la mise en page est corrigée
  et testée au niveau structurel ; un contrôle visuel sur un écran 4K 150 %
  reste conseillé).

Recommandation : exécuter une fois ces parcours sur un poste de
démonstration avant la remise client.

## 6. Antivirus / SmartScreen

Historique : un antivirus de la machine de build a mis en quarantaine un binaire
console non manifesté pendant le développement. Les livrables actuels sont des
`winexe` avec manifeste et métadonnées de version complets ; le binaire final a
été lancé avec succès sur la machine de build (section 3). Le message SmartScreen
d'un programme non signé reste possible : il est documenté dans le README et le
guide (Informations complémentaires > Exécuter quand même).
