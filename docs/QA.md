# QA — liste de contrôle de livraison ToothVibe 1.1.2

Chaque livraison exécute cette liste. Résultats ci-dessous : exécution réelle
du 07/12, v1.1.2 (machine de build, Windows, .NET Framework 4 in-box,
compilateur csc).

## 1. Compilation

| # | Point de contrôle | Résultat |
|---|---|---|
| 1.1 | `build.cmd` s'exécute en une commande, sans installation | PASS — 4/4 étapes, code retour 0 |
| 1.2 | Application : 0 erreur, **0 avertissement** (`/warn:4 /warnaserror+`) | PASS |
| 1.3 | Tests : 0 erreur, 0 avertissement | PASS |
| 1.4 | Sorties dans `dist\` : ToothVibe.exe, ToothVibe.Tests.exe | PASS |

## 2. Tests automatiques (définition du fait)

| # | Point de contrôle | Résultat |
|---|---|---|
| 2.1 | `dist\ToothVibe.Tests.exe` : code de sortie = 0 | PASS |
| 2.2 | Total : **461 PASS / 0 FAIL** (rapport `toothvibe_selftest.txt`) | PASS |
| 2.3 | Chiffrement : aller-retour, IV aléatoire, falsification (chiffre, MAC, troncature), mauvaise clé, 1 Mo | PASS |
| 2.4 | PBKDF2 : vecteurs RFC (c=1, 2, 4096) conformes à une implémentation de référence, format de stockage, re-hash des anciens hashs | PASS |
| 2.5 | Coffre : DPAPI + phrase de récupération, changement de phrase, secrets | PASS |
| 2.6 | Migration depuis `data.json` en clair : conteneur créé, original écrasé, fichier chiffré intact, chaîne d'audit habilitee ; **conteneur v1.0.2 ouvert sans perte** (listes v1.1.0 initialisées) | PASS |
| 2.7 | RBAC : refus au niveau données (assistante, praticien, lecture seule licence), export toujours permis | PASS |
| 2.8 | Effacement RGPD : fichiers effacés, **zéro orphelin sur disque**, toutes entités supprimées, identité anonymisée (NIR inclus), audit anonymisé, instantané `.bak` régénéré, archives antérieures détectées/purgeables, **pièces comptables conservées anonymisées, échéanciers et relances supprimés** | PASS |
| 2.9 | Chaîne d'audit : vérification, falsification et suppression détectées, reconstruction après anonymisation RGPD | PASS |
| 2.10 | Sauvegardes : rotation 7/4/12, planning lundi (hebdo) et 1er du mois (mensuelle), restauration exacte, archive falsifiée refusée | PASS |
| 2.11 | Verrou NAS : poste distant refusé, verrou orphelin repris, même poste, libération, coupure en cours de session = lecture seule | PASS |
| 2.12 | Licences : valide, courtoisie 15 j, périmée (lecture seule), falsifiée, essai 14 j, essai dépassé | PASS |
| 2.13 | Devis : totaux, TVA, franchise, arrondis, numérotation | PASS |
| 2.14 | Pseudonymisation : noms, dates, téléphone, e-mail, dossier, NIR littéral + motif générique, accents | PASS |
| 2.15 | ZIP/PDF : aller-retour, CRC falsifié détecté, PDF multipages | PASS |
| 2.16 | Verrouillage : throttle exponentiel, mauvais mots de passe jamais acceptés | PASS |
| 2.17 | Code de récupération : format base32 (6 groupes de 4), 120 bits d'entropie | PASS |
| 2.18 | Ouverture externe : http(s)/mailto et liste blanche d'extensions uniquement | PASS |
| 2.19 | RBAC : SetAiKey, SaveSettings, mots de passe et comptes réservés à l'admin | PASS |
| 2.20 | Agenda : rendez-vous, **conflits refusés**, périmètre praticien (assistante et autre praticien refusés au niveau Store), statuts, absences, fériés (Pâques, lundi de Pâques, Ascension, Pentecôte, 1er mai), fermetures, récurrence hebdo, annulation, tâches | PASS |
| 2.21 | Agenda RGPD : effacement d'un patient = rendez-vous, fiches d'appel et tâches liées supprimés, audit sans trace nominative, chaîne reconstruite | PASS |
| 2.22 | Performance : `Save()` avec 5 000 patients + 40 000 rendez-vous = **406 ms** (seuil 700 ms) | PASS |
| 2.23 | Facturation : RBAC, catalogue, **20 scénarios d'arrondi décimal HT/TVA/TTC exacts au centime**, numérotation FA/AV/RB `PRÉFIXE-année-séquence`, brouillon modifiable puis **facture émise immuable**, double émission refusée, avoir plafonné et refusé à l'assistante, règlements + acquittement, contre-passation avec motif, affectation automatique (somme exacte), échéancier (somme exacte, acompte 30 %), débiteurs et relance, remise en banque (3 règlements, total exact, rapprochement), journal refusé à l'assistante, clôture mensuelle (écriture refusée, appel répété sans effet), RGPD comptable | PASS |
| 2.24 | Courriers/ordonnances/laboratoires/plans de traitement : courrier (signataire praticien, archivage chiffré, effacement RGPD), ordonnance (RPPS figuré, date, refus assistante), laboratoire (LB-séquence, tâche de retour créée et terminée), plan de traitement (séance, statut réalisé, signature déterministe) | PASS |
| 2.25 | Téléphones : clé `Telephone` (1.0.x) stockée sans accent ; base « fenêtre 1.1.0 » (clé accentuée) relue sans perte | PASS |
| 2.26 | Rendez-vous : « Fermer » n'applique rien (copie de travail), « Enregistrer » applique + audit appt.move + historique, fermeture sans modification = aucune écriture | PASS |
| 2.27 | Série en conflit : occurrence sautée et signalée, aucun rendez-vous posé en double sur le créneau occupé | PASS |
| 2.28 | Jours fériés : relance sans duplication, une seule fermeture cabinet par date | PASS |
| 2.29 | Facturation : brouillon ≠ dette, relance impossible sans facture émise impayée, date future refusée (facture et règlement) | PASS |
| 2.30 | Verrou NAS : poste en veille dont le verrou est repris → lecture seule, conteneur intact | PASS |
| 2.31 | Comptes : RPPS enregistré à la création, modifiable par l'admin | PASS |
| 2.32 | **Restauration (v1.1.2)** : sauvegarde créée, patient ajouté puis archivé, `Restore` + `ReloadFromDisk` → le patient restauré est présent, le patient ajouté après l'archive est absent (l'ordre Paramètres réparé ne réécrit plus la base restaurée) | PASS |
| 2.33 | **Facturation (v1.1.2)** : brouillon sans numéro exclu du solde et des relances ; **antidatage refusé** (date antérieure à la dernière facture émise, message « antidatage ») ; numéro FA-année-séquence suivant la date de la pièce | PASS |
| 2.34 | **Garde-fou de version (v1.1.2)** : conteneur falsifié `Version:99` → `WritesBlocked` + alerte, `Save()` no-op même en forçant ; migration depuis 1.0.x → conteneur **version 3** | PASS |
| 2.35 | **Ordonnances/courriers (v1.1.2)** : signataire assistante refusé pour attestation/certificat/consentement (Store) ; praticien sans RPPS refusé à la création d'ordonnance ; statut absent/annulé/excusable/reporté sans motif refusé (objet inchangé), accepté avec motif ; migration : signataire du courrier de test relu comme praticien actif | PASS |

## 3. Test de fumée de l'exécutable réel (`tools\smoke-migration.ps1`, v1.1.2)

| # | Point de contrôle | Résultat |
|---|---|---|
| 3.1 | Lancement de `dist\ToothVibe.exe`, processus vivant, fenêtre affichée (« ToothVibe - licence ») | PASS |
| 3.2 | Migration réelle d'un dossier v1 : conteneur chiffré créé, `data.json` en clair détruit, `key.tvk` créé, verrou `writer.lock` présent | PASS |
| 3.3 | Fichier v1 en clair chiffré en place (magic TV1) | PASS |
| 3.4 | Nettoyage `%APPDATA%\ToothVibe` après test (première utilisation propre pour l'utilisateur) | PASS |

## 3b. Smoke test de l'assistant réel (`tools\smoke-wizard.ps1`, v1.1.2)

| # | Point de contrôle | Résultat |
|---|---|---|
| 3b.1 | Premier lancement : boîte d'essai affichée puis validée | PASS |
| 3b.2 | Assistant étape 1 : raison sociale saisie, étape suivante atteinte | PASS |
| 3b.3 | Assistant étape 2 : administrateur saisi (nom, e-mail, mot de passe masqué + confirmation) | PASS |
| 3b.4 | Assistant étape 3 : code de récupération confirmé, « Terminer » actif | PASS |
| 3b.5 | L'assistant se termine SANS « Aucune session ouverte. » : boîte de fin d'installation puis fenêtre de connexion | PASS |
| 3b.6 | Connexion avec le mot de passe créé → écran principal atteint | PASS |
| 3b.7 | Sur disque : conteneur chiffré, coffre, verrou mono-écrivain, sauvegardes créées | PASS |
| 3b.8 | Nettoyage `%APPDATA%` après test | PASS |

## 4. Paire de clés de licence (éditeur)

| # | Point de contrôle | Résultat |
|---|---|---|
| 4.1 | Outil éditeur local `private-tools\verify-license-pair.ps1` (**hors dépôt public : retiré de main en v1.1.1, de tout l'historique en v1.1.2**) : licence signée par la clé privée locale, vérifiée par la clé publique intégrée | PASS — LICENSE-VERIFY-OK |
| 4.2 | `toothvibe-license-private.xml` absent du dépôt (`.gitignore`) ; **aucun fichier de `private-tools/` suivi par git ni présent dans l'historique** (réécriture complète : tools/Keygen.cs 404 sur toutes les branches et tags via l'API GitHub) | PASS |

## 5. Vérifications non automatisables sans interaction

Les points suivants dépendent d'une session graphique interactive ; ils sont
couverts par le code et les tests unitaires, mais **non vérifiés au clic** lors
de cette livraison :

- **Parcours de saisie complet des nouveaux modules** (créer un rendez-vous à
  la souris, encaisser un règlement, émettre une facture, imprimer, courriers,
  ordonnances, commandes labo, statistiques) : le smoke test automatique va
  jusqu'à l'écran principal après l'assistant ; les écrans des nouveaux
  modules s'ouvrent sans erreur sur la machine de build, mais le parcours
  métier complet n'a pas été piloté clic par clic par un robot ;
- Impression réelle d'un devis/facture sur imprimante (le rendu A4 est généré
  et vérifié par les tests, pas la sortie papier) ;
- **Captures à 100 %, 125 % et 150 % de mise à l'échelle avec comparaison des
  rectangles de texte** : l'environnement de build n'expose pas de session
  multi-échelle pilotable ; cette vérification visuelle n'a PAS été exécutée.
  La mise en page DPI (AutoScaleMode.Dpi, manifeste PerMonitorV2) est en place
  depuis la v1.0.2 et testée structurellement ; un contrôle visuel sur un
  écran 4K 150 % reste conseillé avant remise client.

Recommandation : exécuter une fois ces parcours sur un poste de
démonstration avant la remise client.

## 6. Antivirus / SmartScreen

Historique : un antivirus de la machine de build a mis en quarantaine un binaire
console non manifesté pendant le développement. Les livrables actuels sont des
`winexe` avec manifeste et métadonnées de version complets ; le binaire final a
été lancé avec succès sur la machine de build (sections 3 et 3b). Le message
SmartScreen d'un programme non signé reste possible : il est documenté dans le
README et le guide (Informations complémentaires > Exécuter quand même).
