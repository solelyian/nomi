# Nomi.Server — comptes, forfaits et quotas

Backend freemium de Nomi — `production_freemium_design.md` à la racine.
API ASP.NET Core + PostgreSQL. Le serveur fait autorité sur les quotas ;
le contenu utilisateur (conversations, documents, transcriptions) n'y transite
jamais — seulement compte, forfait et volumes d'usage.

## Endpoints

| Méthode | Rôle |
|---|---|
| `POST /auth/register` | Création de compte — email + mot de passe (10+ caractères), Argon2id |
| `POST /auth/login` | Connexion — JWT 15 min + jeton de rafraîchissement 30 j |
| `POST /auth/refresh` | Rotation stricte — l'ancien jeton est révoqué à l'usage |
| `GET /entitlements` | Forfait et limites du compte (horodaté serveur) |
| `GET /usage` | Compteurs de consommation courants |
| `POST /usage` | Incrément — `409 quota_exceeded` au-delà du forfait |
| `GET /healthz` `/readyz` | Santé pour l'orchestrateur |

## Forfaits

Gratuit : 20 requêtes IA/jour, 30 min transcription/mois, 5 fiches/mois,
3 documents/mois, 3 routines. Pro = 10× partout. Ultra = illimité.
Bêta : `betaInviteCode` à l'inscription → Ultra gracieux 6 mois.

## Sécurité appliquée

- Mots de passe Argon2id, jetons de rafraîchissement hachés en base
- Rate limiting : 20 req/min/IP sur l'auth, 240 req/min/compte sur l'usage
- En-têtes de sécurité, validation stricte, logs JSON structurés
- Secret JWT en variable d'environnement (`Auth:SigningKey`) — jamais en base ni dans le repo

## Développement

```sh
dotnet test ../server-api   # ou depuis Nomi.Server.Tests : dotnet test
```

## Déploiement (docker compose — reproduction de la production)

```sh
cp .env.example .env   # renseigner DB_PASSWORD et SIGNING_KEY
docker compose up --build -d
```

L'API écoute sur `:8080`, migrations appliquées automatiquement au démarrage.
En production : reverse proxy TLS devant (Cloudflare ou autre), sauvegardes
`pg_dump` quotidiennes du volume `pgdata`.

## CI

`.github/workflows/server.yml` : build + tests + script de migration SQL +
build de l'image Docker à chaque changement de `server-api/`.
