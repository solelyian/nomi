# Nomi

**Nomi est une plateforme de productivité pour Windows, avec une IA qui tourne
entièrement sur votre ordinateur.** Elle organise votre journée, suit vos tâches,
vous aide à vous concentrer et répond à vos questions, sans envoyer vos données
dans le cloud.

Nomi est développé par Nyne Technologies.

## Ce que fait Nomi

- **Aujourd'hui :** la prochaine tâche à faire, mise en avant. Le fil du jour
  montre la journée entière, avec vos réunions, vos pauses et un repère
  « maintenant » qui avance.
- **Tableau :** un Kanban local (À faire, En cours, À relire, Terminé). Nomi
  apprend l'écart entre vos estimations et le temps réel.
- **Nomi :** l'assistant. Il résume, explique, rédige, planifie et calcule. Les
  calculs sont refaits par un moteur exact, et un double trait signale un
  résultat vérifié deux fois.
- **Focus :** un appel en direct avec Nomi pendant que vous partagez une fenêtre.
  Il voit votre écran, vous entend et vous répond à voix haute.
- **Routines :** une phrase comme « Chaque lundi après le déjeuner, préparer le
  point équipe 20 min » devient une routine, proposée au bon moment.
- **Transcription :** l'enregistrement et la transcription de vos réunions sur
  l'ordinateur, puis un résumé et les tâches à faire.
- **Partout :** `Ctrl+K` ouvre la palette, et `Ctrl+Alt+Espace` capture une
  tâche depuis n'importe quelle application. Nomi reste dans la zone de
  notification pour les rappels.

Nomi propose, mais n'applique rien sans votre accord. Toute suggestion peut être
refusée, annulée ou oubliée.

## Une IA locale

| Rôle                  | Modèle                                                     | Licence    |
| --------------------- | ---------------------------------------------------------- | ---------- |
| Raisonnement et texte | Qwen3 8B (Q4_K_M, environ 5 Go)                            | Apache-2.0 |
| Vision et documents   | Gemma 4 E4B (Q4_K_M et projecteur de vision, environ 6 Go) | Apache-2.0 |
| Voix                  | Whisper small (environ 0,5 Go)                             | MIT        |

Les modèles sont téléchargés une seule fois, à votre demande, depuis Hugging
Face. Leur empreinte SHA-256 est vérifiée avant tout usage. Nomi fonctionne
ensuite hors ligne. Le moteur (llama.cpp via LLamaSharp) est intégré à
l'application : il n'y a ni serveur, ni compte, ni clé API à configurer.

## Confidentialité

- Vos tâches, conversations, routines, préférences et la copie de votre agenda
  restent sur votre ordinateur, chiffrées avec votre compte Windows (DPAPI).
- L'audio des réunions et les images partagées en Focus sont traités en mémoire,
  puis effacés. Une transcription n'est écrite sur le disque que si vous
  l'enregistrez vous-même.
- Nomi ne contient aucune télémétrie ni publicité.
- Nomi se connecte à Internet dans trois cas seulement :
  - le téléchargement des modèles, quand vous le demandez ;
  - la vérification d'une nouvelle version sur GitHub, une fois par jour au plus,
    désactivable ;
  - la lecture de votre agenda, si vous en connectez un.
- Les Réglages permettent d'exporter ou d'effacer toutes vos données. Un export
  n'est pas chiffré.

## Accessibilité et langues

- Toute l'interface utilise la police Atkinson Hyperlegible Next, conçue pour la
  lisibilité.
- Nomi prend en charge le contraste élevé, le mouvement réduit, la taille du texte
  de 90 à 130 %, la navigation entière au clavier et Narrator.
- Les heures et les durées peuvent s'afficher en mots, en proportions ou en
  chiffres.
- Nomi est disponible en 15 langues : français, anglais, allemand, espagnol
  (Espagne et Amérique latine), italien, portugais (Portugal et Brésil), finnois,
  norvégien, japonais, coréen, chinois simplifié et traditionnel, et arabe (de
  droite à gauche).

## Installer Nomi

**Configuration requise :**

- Windows 10 version 1903 ou ultérieure, ou Windows 11, en x64 ;
- 16 Go de mémoire conseillés, 8 Go au minimum ;
- environ 12 Go d'espace libre pour les modèles.

**Installation :**

1. Téléchargez `Nomi-Setup-<version>.exe` depuis les
   [Releases](https://github.com/solelyian/nomi/releases).
2. Lancez-le et acceptez le [contrat de licence](EULA.md).
3. Au premier lancement, l'accueil vous guide : langue, lisibilité, rythme de
   travail et téléchargement des modèles.

L'empreinte de chaque fichier est publiée dans `SHA256SUMS.txt`. Pour vérifier
l'installateur : `Get-FileHash Nomi-Setup-<version>.exe -Algorithm SHA256`.

## Compiler Nomi

Prérequis : SDK .NET 8, Windows SDK et Visual Studio avec la charge de travail
WinUI.

```powershell
dotnet build .\Nomi.WinUI\Nomi.WinUI.csproj -c Debug -p:Platform=x64
dotnet run --project .\Nomi.WinUI\Nomi.WinUI.csproj -c Debug -p:Platform=x64
```

La documentation technique (politique de réponse, publication, signature,
vérifications, dépannage) est dans [docs/technique.md](docs/technique.md).

## Organisation du dépôt

| Dossier                | Contenu                                                 |
| ---------------------- | ------------------------------------------------------- |
| `Nomi.WinUI/`          | L'application Windows (C#, WinUI 3, Windows App SDK)    |
| `content/`             | Textes des 15 langues, consignes et modèles épinglés    |
| `checks/`              | Tests JavaScript, C# et d'interface Windows             |
| `design/`, `design.md` | Clairière, le langage de conception de Nomi, et sa démo |
| `installer/`           | L'installateur Inno Setup                               |
| `ios/`                 | Le prototype iPhone et iPad                             |
| `server-api/`          | Le serveur de comptes et de forfaits, en préparation    |
| `preview/`, `server/`  | L'aperçu navigateur, pour le développement              |

## Licence

Nomi est un logiciel propriétaire de Nyne Technologies, distribué selon le
[contrat de licence utilisateur final](EULA.md) ([English](EULA.en.md)). Les
composants tiers et les modèles gardent leur propre licence, dans
[`licenses/`](licenses/).
