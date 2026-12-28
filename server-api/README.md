# Nomi.Server — comptes, forfaits et quotas

Backend freemium de Nomi — `production_freemium_design.md` à la racine.
API ASP.NET Core + PostgreSQL. Le serveur fait autorité sur les quotas ;
le contenu utilisateur (tâches, conversations, documents, transcriptions)
n'y transite jamais — seulement le compte, le forfait et les volumes d'usage.

## API `/v1`

Contrat OpenAPI : `GET /openapi/v1.json`. Toute erreur est un
`application/problem+json` (RFC 9457) avec un `code` stable, par exemple
`invalid_credentials`, `email_taken`, `quota_exceeded`, `refresh_token_reused`.

| Méthode | Rôle |
|---|---|
| `POST /v1/auth/register` | Compte — email + mot de passe (10 à 256 caractères), Argon2id, code de vérification envoyé |
| `POST /v1/auth/login` | Connexion — JWT 15 min + jeton de rafraîchissement 30 j, une session par appareil |
| `POST /v1/auth/refresh` | Rotation stricte ; un jeton déjà tourné ferme toute la session |
| `POST /v1/auth/logout` | Ferme la session courante |
| `POST /v1/auth/email/verify` · `/email/resend` | Vérification de l'adresse par code à 10 caractères |
| `POST /v1/auth/password/forgot` · `/password/reset` | Toujours `202` ; la réinitialisation ferme toutes les sessions |
| `GET` · `PATCH /v1/account` | Compte et langue |
| `POST /v1/account/password` | Changement de mot de passe ; ferme les autres sessions |
| `GET /v1/account/sessions` · `DELETE /v1/account/sessions/{id}` | Appareils connectés |
| `GET /v1/account/export` | Export RGPD des données détenues par le serveur |
| `POST /v1/account/deletion` | Suppression définitive (mot de passe requis) |
| `GET /v1/entitlements` · `GET /v1/usage` | Forfait, limites et compteurs |
| `POST /v1/usage` | Incrément atomique ; en-tête `Idempotency-Key` obligatoire, `409 quota_exceeded` au-delà du forfait |
| `GET /healthz` · `/readyz` | Vivacité du processus · disponibilité de la base |

Un jeton d'accès cesse d'être accepté dès que sa session est fermée
(déconnexion, réutilisation détectée, mot de passe changé, compte supprimé).

Codes à usage unique : 30 minutes, 5 essais, un seul actif par usage,
stockés hachés. L'adresse d'un compte n'est jamais révélée.

## Forfaits

Gratuit : 20 requêtes IA/jour, 30 min transcription/mois, 5 fiches/mois,
3 documents/mois, 3 routines. Pro = 10× partout. Ultra = illimité.
Bêta : `betaInviteCode` à l'inscription → Ultra gracieux 6 mois.

## Exploitation

```sh
dotnet Nomi.Server.dll migrate                     # applique les migrations (job de déploiement)
dotnet Nomi.Server.dll invite --uses 50 --days 30  # code d'invitation bêta, affiché une seule fois
```

Les instances n'appliquent pas les migrations au démarrage en production
(`Database:MigrateOnStartup`, vrai seulement en développement). Une tâche
horaire purge les sessions, codes et clés d'idempotence expirés ; elle peut
tourner sur plusieurs instances à la fois.

| Configuration | Rôle |
|---|---|
| `ConnectionStrings:NomiDb` | PostgreSQL |
| `Auth:SigningKey` | Clé HMAC des JWT, 32+ caractères — jamais en base ni dans le repo |
| `Email:From`, `Email:Smtp:Host` · `Port` · `Username` · `Password` | Relais SMTP STARTTLS ; sans hôte, les emails sont journalisés en développement |
| `RateLimits:authPerMinute` · `userPerMinute` | 20/min/IP sur l'auth, 240/min/compte ailleurs |

## Sécurité appliquée

- Argon2id ; jetons de rafraîchissement et codes hachés en base
- Familles de sessions avec détection de réutilisation
- Rate limiting, en-têtes de sécurité, `Cache-Control: no-store`, logs JSON
- Image Docker sans root

## Développement

Les tests tournent contre un vrai PostgreSQL, une base neuve par classe de tests.

```sh
docker run -d --name nomi-pg -e POSTGRES_USER=nomi -e POSTGRES_PASSWORD=devpass -p 5432:5432 postgres:17-alpine
dotnet test Nomi.Server.Tests      # NOMI_TEST_DB remplace la connexion par défaut
dotnet ef migrations add <Nom> --project Nomi.Server
```

## Déploiement local (docker compose)

```sh
cp .env.example .env   # renseigner DB_PASSWORD, SIGNING_KEY et le SMTP
docker compose up --build -d
```

`migrate` s'exécute une fois, puis l'API écoute sur `:8080`.

## CI

`.github/workflows/server.yml` : build sans avertissement, tests sur
PostgreSQL 17, migrations à jour avec le modèle, script SQL idempotent,
dépendances vulnérables, image Docker.
