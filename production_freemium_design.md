# Nomi production — comptes, forfaits freemium et quotas

Document de conception — version 0.2 (architecture révisée : serveur obligatoire).

## 1. Architecture décidée

- **Connexion internet obligatoire** pour utiliser l'application — malgré
  l'inférence locale, Nomi exige un compte connecté.
- **Serveur avec base de données** : comptes utilisateurs, forfait de chacun,
  consommation des quotas. Le serveur fait autorité — pas de contournement
  local possible pour les capacités mesurées.
- **Trois forfaits** : Gratuit / Pro / Ultra. Entreprise et éducation à la
  sortie stable.
- **Ultra = tout illimité. Pro = 10× le gratuit.** Le gratuit fixe donc
  l'unité de base de chaque quota.

## 2. Ce que mesurent les quotas — question centrale

L'inférence étant locale, les quotas ne tarifent pas notre coût de calcul :
ce sont des **frontières d'usage** décidées par forfait. Le serveur les applique
en recevant la consommation déclarée par l'app — et peut la vérifier pour ce qui
passe par lui. Proposition d'unités :

| Usage mesuré | Gratuit | Pro (10×) | Ultra |
|---|---|---|---|
| Requêtes de conversation IA / jour | 20 | 200 | illimité |
| Transcription / mois | 30 min | 300 min | illimité |
| Fiches de révision générées / mois | 5 | 50 | illimité |
| Documents analysés / mois | 3 | 30 | illimité |
| Routines actives | 3 | 30 | illimité |
| Modèles de réflexion (mode deep) | — | ✅ | ✅ |
| Focus / vision | — | ✅ | ✅ |
| Expérimentaux en avant-première | — | — | ✅ |

Les chiffres exacts du gratuit sont à valider — ils dimensionnent tout par
multiplication.

## 3. Architecture serveur proposée

- **Composant** : API HTTP + base de données — un service simple, pas une
  infrastructure. Pile proposée : **ASP.NET Core + PostgreSQL** (cohérent avec
  l'écosystème .NET existant, hébergement simple type conteneur) — à valider.
- **Authentification** : compte email + mot de passe, session par jeton signé
  (JWT court + jeton de rafraîchissement). Pas de mot de passe stocké en clair
  — hachage Argon2id. Magic link possible en v2.
- **Endpoints principaux** :
  - `POST /auth/register` / `POST /auth/login` / `POST /auth/refresh`
  - `GET /entitlements` — forfait et limites du compte, signé horodaté
  - `POST /usage` — consommation déclarée (compteurs incrémentés côté serveur)
  - `GET /usage` — état des compteurs pour l'affichage dans l'app
- **Application des limites côté client** : avant une action mesurée, l'app
  vérifie le compteur serveur ; le serveur refuse l'incrément au-delà du quota
  (409) et l'app bloque l'action avec l'écran d'upgrade. Le serveur fait
  autorité — l'app ne peut pas s'auto-accorder.
- **Panne du serveur / hors ligne** : l'app exige la connexion — comportement
  dégradé honnête : mode lecture seule des données locales, aucune action
  mesurée. Période de grâce à définir si la session est récente (ex. 24 h) —
  à valider.
- **Vie privée** : le serveur connaît compte, forfait et volumes d'usage —
  jamais le contenu (conversations, documents, transcriptions restent locaux).
  C'est la frontière à documenter noir sur blanc dans la politique de
  confidentialité : métadonnées d'usage serveur, contenu jamais.

## 4. Règles UX (inchangées, confirmées)

- Jamais de mur brutal : consommation visible avant la limite dans les réglages
  (« 14/20 requêtes aujourd'hui »).
- Une tâche commencée se termine — la limite s'applique à la suivante.
- Dépassement → proposition d'upgrade avec prix affiché, pas de dark pattern.
- Les données ne sont jamais prises en otage : rien n'est supprimé, tout
  réapparaît à l'upgrade.

## 5. Bêta privée

- Testeurs en licence Ultra gracieuse pendant la bêta (+ 3 mois de grâce après).
- Le serveur étant requis, il doit être déployé avant la première invitation.
- Distribution : Windows lien direct, iOS TestFlight (compte Developer requis).
- Pas de télémétrie de contenu ; la consommation d'usage est par construction
  connue du serveur (nécessaire aux quotas) — à assumer dans l'onboarding avec
  transparence.

## 6. Paiement — Stripe

- **Stripe gère les paiements** — abonnements Pro/Ultra en Checkout hébergé,
  le serveur reçoit les webhooks (`customer.subscription.created/updated/deleted`)
  et met à jour le forfait du compte en base. Stripe fait autorité sur l'état
  de l'abonnement ; le serveur le reflète dans les entitlements.
- Le portail client Stripe gère changement de carte, résiliation, factures —
  aucun écran de paiement à construire dans l'app, juste des liens profonds.
- Clés en mode test pendant la bêta, passage en live à la sortie stable.
- Prix à définir avant l'ouverture du paiement — non requis pour la bêta.

## 6bis. Ce que la phase ne couvre pas

- Forfaits entreprise/éducation — sortie stable.
- Magic link / SSO — v2.

## 7. Travaux d'implémentation (ordre proposé)

1. **Serveur** : schéma DB, auth, entitlements, usage — avec tests d'intégration.
2. **Client** : écran de connexion/compte (les deux plateformes), cache signé
   des entitlements, vérification avant actions mesurées.
3. **Compteurs et gating** : instrumentation des actions mesurées, écrans
   d'upgrade honnêtes, affichage de consommation dans les réglages.
4. **Déploiement** : serveur en production (choix d'hébergement à valider),
   TLS, sauvegardes DB.
5. **Durcissement production** : parité plateformes, corrections restantes,
   onboarding compte dans le premier lancement.

## 8. Questions ouvertes pour validation

1. Les unités et chiffres du tableau §2 — en particulier les 20 requêtes/jour
   du gratuit, qui dimensionnent tout le reste.
2. Pile serveur : ASP.NET Core + PostgreSQL proposée — ou préférence autre ?
   Hébergement : as-tu déjà un serveur/VPS/provider ?
3. Hors ligne / serveur injoignable : lecture seule immédiate, ou grâce de 24 h
   si la session est récente ?
4. Auth : email + mot de passe suffit pour la bêta ?
5. Compte Apple Developer pour TestFlight — toujours différé ?
