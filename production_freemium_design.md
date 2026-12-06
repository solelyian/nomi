# Nomi production — système de forfaits freemium et quotas

Document de conception — version 0.1 (soumis à validation avant implémentation).

## 1. Le problème spécifique de Nomi

Nomi est **local-first** : l'inférence est sur l'appareil, aucun serveur n'est
requis pour fonctionner. Conséquences directes sur le freemium :

1. **Les quotas ne peuvent pas mesurer du coût de calcul** — le coût marginal
   d'une inférence locale est nul pour nous. Les quotas ne sont donc pas une
   tarification de ressource mais une **frontière de capacités** entre forfaits.
2. **Aucune application locale ne peut être incontournable** — un utilisateur
   motivé peut toujours patcher un binaire. Le modèle honnête est celui de
   l'**utilisateur honnête** : la licence empêche l'usage non payé par
   négligence ou partage casual, pas la piraterie déterminée. C'est le modèle
   de tout le logiciel desktop (JetBrains, Sketch, etc.) — il faut l'assumer
   dans la conception plutôt que prétendre le contraire.
3. **La vérification de licence doit être hors ligne** — exiger une connexion
   trahirait la promesse local-first. Solution classique : **licence signée**
   vérifiée par clé publique embarquée.

## 2. Mécanisme de licence proposé

- **Licence = fichier JSON signé** (Ed25519) : `{email, tier, issued_at, expires_at?, license_id}`.
  La clé privée de signature ne quitte jamais nos mains ; la clé publique est
  embarquée dans l'app. Vérification 100 % locale, hors ligne, déterministe.
- **Gratuit = absence de licence** — entitlements par défaut, rien à activer.
- **Pro/Ultra = activation** — l'utilisateur colle une clé de licence
  (format compact base32 groupé, ex. `NOMI-XXXX-XXXX-XXXX`) ou importe le
  fichier signé. La clé courte est un identifiant ; le fichier signé peut être
  délivré par email ou téléchargé — pour la bêta privée, distribution directe.
- **Pas de serveur de validation en v1** — la révocation est différée : une
  liste de révocation signée pourra être distribuée plus tard (post-bêta),
  jamais requise pour fonctionner.
- **Anti-contournement raisonnable** : vérification de la signature à chaque
  démarrage et à chaque accès à une fonctionnalité payante ; entitlements jamais
  stockés en clair modifiable — la licence signée est la seule source de vérité,
  copiée telle quelle dans le stockage chiffré (DPAPI / Keychain).
- La même implémentation de vérification des deux côtés (Windows C#, iOS Swift),
  avec corpus de licences de test partagé — même méthode que le calcul
  déterministe : un fichier `license-spec/vectors.json` validé par les deux
  plateformes en CI.

## 3. Répartition des fonctionnalités (proposition à valider)

| Fonctionnalité | Gratuit | Pro | Ultra |
|---|---|---|---|
| Conversation + calcul déterministe vérifié | ✅ illimité | ✅ | ✅ |
| Modèle rapide (petit, type Gemma instruct) | ✅ | ✅ | ✅ |
| Modèles de réflexion (gros modèles, mode deep) | — | ✅ | ✅ |
| Historique de conversation | 30 jours | illimité | illimité |
| Routines actives simultanées | 3 | illimité | illimité |
| Transcription de cours/réunions | 30 min/mois | illimité | illimité |
| Fiches de révision générées | 5/mois | illimité | illimité |
| Analyse de documents | 3 documents/mois | illimité | illimité |
| Focus / vision (analyse d'écran locale) | — | ✅ | ✅ |
| Fonctionnalités expérimentales en avant-première | — | — | ✅ |
| Personnalisation avancée (thèmes, profils multiples) | — | — | ✅ |
| Support | communauté | prioritaire | prioritaire + direct |

Principes de la répartition :
- **Le cœur gratuit est réellement utile** — conversation et calcul vérifié
  illimités : c'est la promesse du produit, pas un appât.
- **Pro lève les limites** — c'est le forfait « utilisateur quotidien ».
- **Ultra = anticipation** — accès aux chantiers expérimentaux ; ne retire rien
  de Pro. Ultra n'a de sens que si les expérimentaux existent vraiment, sinon
  il est malhonnête de le vendre — à discuter.
- Les quotas mensuels (transcription, fiches, documents) sont des **compteurs
  locaux** réinitialisés chaque mois, jamais bloquants en cours de tâche : une
  transcription commencée se termine, la limite s'applique à la suivante.

## 4. Application des quotas — règles UX

- **Jamais de mur brutal** : l'utilisateur voit sa consommation avant la limite
  (« 22/30 min de transcription ce mois-ci ») dans les réglages.
- **Le dépassement propose l'upgrade** avec le prix affiché — pas de dark pattern
  (pas de compte à rebours artificiel, pas de feature retirée après essai
  surprise).
- **Les données ne sont jamais prises en otage** : l'historique au-delà de 30
  jours en gratuit n'est pas supprimé, juste non affiché — il réapparaît en
  passant Pro. Principe essentiel d'honnêteté.
- Tout ce qui est gratuit reste gratuit pour toujours pour les fonctionnalités
  existantes — engagement à écrire dans la page de pricing.

## 5. Bêta privée

- Tous les bêta-testeurs reçoivent une **licence Ultra gratuite** à durée
  limitée (ex. fin de la bêta + 3 mois de grâce) — récompense du test.
- Distribution : Windows par lien direct signé + iOS par TestFlight (exige le
  compte Developer — décision en suspens côté utilisateur).
- Canal de retour : formulaire simple + consignation locale optionnelle des
  diagnostics (jamais d'envoi automatique — cohérent avec local-first).
- La bêta exige un minimum de télémétrie **opt-in** — ou rien du tout : à décider.
  Position proposée : aucune télémétrie, retours manuels uniquement, cohérent
  avec la promesse.

## 6. Ce que cette phase ne couvre PAS

- **Paiement** — Stripe/Lemon Squeezy/etc. : post-bêta, lors de la sortie stable.
  Pour la bêta, les licences sont générées manuellement par nos soins (outil de
  signature CLI livré dans le repo, clé privée hors repo).
- **Forfaits entreprise et éducation** — différés à la sortie stable (décision
  utilisateur).
- **Serveur de licences / révocation en ligne** — v2.

## 7. Travaux d'implémentation proposés (ordre)

1. `license-spec/` : format, corpus de licences valides/invalides/expirées,
   oracle de référence — même méthode que calc-spec.
2. Vérificateur Ed25519 + entitlements sur les deux plateformes, zéro dépendance
   externe dans le noyau de vérification (Ed25519 : BCL côté Windows n'a pas
   Ed25519 natif avant .NET récent — évaluer libsodium ou implémentation
   managée éprouvée ; iOS a CryptoKit en natif).
3. Application des limites : compteurs locaux (transcription, fiches, documents),
   gating des fonctionnalités (modèles deep, routines, focus) avec UX
   d'upgrade honnête.
4. Écran « licence » dans les réglages : forfait actuel, consommation des
   quotas, activation d'une clé.
5. Outil CLI de signature des licences (hors repo pour la clé).
6. Durcissement production : correction des bugs restants connus, parité des
   deux plateformes, notes de version.

## 8. Questions ouvertes pour validation

1. La répartition du tableau §3 convient-elle ? En particulier : Focus/vision
   Pro d'entrée, ou Ultra ? Les expérimentaux Ultra existent-ils assez pour
   justifier le forfait dès la bêta ?
2. Prix envisagés ? (influence la page d'upgrade même si le paiement est post-bêta)
3. Télémétrie bêta : rien du tout, ou opt-in minimal (version, crashes) ?
4. Les limites mensuelles proposées (30 min transcription, 5 fiches, 3 documents)
   sont-elles les bonnes ?
5. Compte Apple Developer pour TestFlight — décision maintenue « plus tard » ?
