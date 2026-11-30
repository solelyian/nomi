# Nomi — langage de conception « Clairière »

Document de travail de la refonte graphique. Il est rempli au fur et à mesure de la
recherche, puis sert de référence pour la maquette et pour le code WinUI 3.

État : recherche et direction proposée, à valider avant la maquette.

## 1. Ce que le jury Red Dot évalue

Nomi relève du Red Dot Award: Brands & Communication Design, catégorie
**Interface & User Experience Design** (sous-catégorie « User Interfaces »), ou du
Red Dot Award: Design Concept, catégorie « Interaction, UI and User Experience ».

- **Trois critères officiels** (Guide to Success BCD 2025) :
  - **Idée** : originalité et créativité ;
  - **Forme** : qualité de conception et innovation ;
  - **Impact** : compréhension immédiate et portée émotionnelle.
- **Pas de présélection** : 24 jurés internationaux examinent chaque projet
  individuellement, sur pièces numériques (captures, vidéo, texte de 500 à 1 200
  caractères en anglais).
- **Conséquence pour Nomi** : il faut une idée lisible en une image, une exécution
  irréprochable dans le détail, et une émotion qui tienne en une vidéo de 60 s.

Source : [Guide to Success BCD 2025](https://www.red-dot.org/fileadmin/downloads/Downloadmaterial_BCD_2025/Guide_to_Success_BCD_2025_EN.pdf).

## 2. État de l'art (2025-2026)

### Apple — Liquid Glass (WWDC25)

- **Un méta-matériau, pas une imitation** : le verre courbe et concentre la lumière
  (« lensing ») au lieu de la diffuser comme un flou classique. C'est ce qui sépare les
  commandes du contenu.
- **Deux couches strictes** : le verre est réservé à la couche fonctionnelle (barres,
  navigation, commandes qui flottent). Il n'est jamais utilisé dans le contenu, sauf
  brièvement sur une commande en cours de manipulation (curseur, interrupteur).
- **Vivant au toucher** : la commande « s'énergise » de lumière et fléchit comme un gel
  pendant l'interaction, puis redevient calme au repos.
- **Apparition par la lumière** : les objets se matérialisent en modulant la réfraction,
  pas par un simple fondu.
- **Concentricité** : les rayons des commandes s'emboîtent dans ceux de la fenêtre.
- **Adaptativité** : teinte et plage dynamique changent selon le contenu dessous pour
  garder la lisibilité ; effets de bord de défilement qui atténuent le contenu sous les
  barres.
- **Avec parcimonie** : Apple insiste sur un usage rare du verre dans les commandes
  personnalisées.

Sources : [Meet Liquid Glass](https://developer.apple.com/videos/play/wwdc2025/219/),
[HIG Materials](https://developer.apple.com/design/human-interface-guidelines/materials).

### Google — Material 3 Expressive

- **La mise à jour la plus étudiée de Material** : 46 études, plus de 18 000
  participants.
- **Mesuré** : les éléments clés sont repérés jusqu'à 4 fois plus vite ; les personnes
  âgées les repèrent aussi vite que les jeunes ; préférence jusqu'à 87 % chez les
  18-24 ans.
- **Cinq leviers** : couleur, forme, taille, mouvement, contenance (containment).
- **Physique du mouvement** : ressorts « spatiaux » pour la position et la taille,
  ressorts « d'effet » pour la couleur et l'opacité, avec deux régimes (standard et
  expressif).
- **Bibliothèque de 35 formes** et morphing de forme intégré (ex. indicateur de
  chargement qui change de forme).
- **Limite assumée** : l'expressivité n'est pas universelle, elle se dose selon le
  contexte.

Sources : [Building with M3 Expressive](https://m3.material.io/blog/building-with-m3-expressive),
[Expressive Design: Google's UX Research](https://design.google/library/expressive-material-design-google-research).

### Microsoft — Fluent 2 (plateforme cible de Nomi)

- **Principes** : naturel sur chaque plateforme, conçu pour la concentration (« Built for
  focus »), un pour tous, reconnaissable.
- **Quatre matériaux** :
  - **Mica** : fond de fenêtre, teinté par le fond d'écran, neutre quand la fenêtre
    est inactive ;
  - **Acrylic** : verre dépoli pour les surfaces passagères (menus, popups) ;
  - **Smoke** : voile sombre derrière une boîte de dialogue ;
  - **Solid** : surfaces opaques.
- **Mouvement** :
  - fonctionnel, naturel (inertie, poids), cohérent, attrayant ;
  - les grands éléments bougent plus longtemps ;
  - les changements de page sont un fondu rapide, pas un glissement ;
  - les entrées en cascade (stagger) se font avec de petits décalages.
- **Hiérarchie animée** : l'élément important bouge en premier et plus franchement.
- **Accessibilité du mouvement** : les troubles vestibulaires, la basse vision et les
  lecteurs d'écran sont pris en compte explicitement.

Sources : [Fluent 2 principles](https://fluent2.microsoft.design/design-principles/),
[Material](https://fluent2.microsoft.design/material/),
[Motion](https://fluent2.microsoft.design/motion/).

### Linear — calme et densité (refonte de mars 2026)

- **« Ne pas réclamer une attention qu'on n'a pas méritée »** : la navigation est
  atténuée de quelques crans, le contenu où l'on travaille prend la priorité.
- **Moins d'icônes, plus petites** ; onglets compacts aux coins arrondis.
- **Couleurs générées en LCH** (perceptuellement uniforme) au lieu de HSL, pour des
  thèmes personnalisés cohérents.
- **Propre version de Liquid Glass sur mobile** : un verre dépoli maison, pour garder
  le contrôle de la navigation.

Sources : [A calmer interface](https://linear.app/now/behind-the-latest-design-refresh),
[A Linear spin on Liquid Glass](https://linear.app/now/linear-liquid-glass),
[How we redesigned the Linear UI](https://linear.app/now/how-we-redesigned-the-linear-ui).

### Things 3 — deux Apple Design Awards

- Le contenu de l'utilisateur à la place la plus visible, structure claire, aucun
  décor inutile.
- Les animations sont prototypées dans After Effects avant d'être codées. Règle de tri :
  une animation dont on se lasse vite en l'utilisant tous les jours est supprimée.

Source : [entretien avec Werner Jainek (sspai)](https://sspai.com/post/39724).

### Prix récents dans des produits proches

- **Documents (Readdle)**, Red Dot 2025, « Interaction, UI and User Experience ». Plus de
  30 outils réunis, rendus simples par un cadre de conception maison et des dizaines
  d'itérations par détail.
- **Opera Air**, iF Design Award 2025. Le premier navigateur « de pleine conscience » :
  pauses guidées, interface minimale en verre dépoli. Le bien-être y est l'idée centrale,
  pas un ajout.

Sources : [Red Dot — Documents](https://www.red-dot.org/project/documents-83185),
[iF — Opera Air](https://ifdesign.com/en/winner-ranking/project/opera-air/757979).

### Technologie calme (Amber Case, d'après Weiser et Brown)

- Demander le minimum d'attention ; informer et créer du calme.
- Utiliser la périphérie : l'information passe du bord au centre de l'attention, puis
  y retourne.
- Communiquer sans parler (état, lumière, son discret).
- Fonctionner même en cas d'échec.
- La bonne quantité de technologie est le minimum nécessaire.

Source : [calmtech.com](https://calmtech.com/).

### Typographie et couleur accessibles

- **Atkinson Hyperlegible Next** (Braille Institute, février 2025) :
  - 7 graisses de Light à ExtraBold, en romain et en italique ;
  - une version variable ;
  - plus de 150 langues, contre 27 pour l'Atkinson actuelle de Nomi ;
  - une version **Mono**, utile pour les chiffres alignés des calculs.
- **OKLCH** : clarté perceptuelle fiable ; une palette entière se génère à partir de
  quelques couleurs, avec des contrastes prévisibles. C'est l'approche de Linear (LCH)
  et des outils de jetons récents.
- **APCA** (méthode candidate de WCAG 3) :
  - contraste Lc 75 au minimum et Lc 90 de préférence pour le texte courant ;
  - Lc 60 pour un texte de 16 px et plus ;
  - Lc 45 au-delà de 32 px.

  À utiliser en plus de WCAG 2.2 AA, qui reste la norme en vigueur.

Sources : [Braille Institute](https://www.brailleinstitute.org/freefont/),
[OKLCH (Evil Martians)](https://evilmartians.com/chronicles/OKLCH-in-css-why-quit-rgb-hsl),
[APCA — readtech.org](https://www.readtech.org/ARC/tests/visual-readability-contrast/).

### Ce que WinUI 3 permet réellement

- **Matériaux** : `MicaBackdrop` (dont Mica Alt) et `DesktopAcrylicBackdrop`, ainsi que
  `CompositionBackdropBrush` pour un verre maison.
- **Effets Composition (Win2D)** :
  - flou, saturation, exposition et contraste ;
  - 21 modes de fusion ;
  - masques alpha ;
  - effets animables en temps réel.
- **Éclairage Composition** :
  - `PointLight`, `SpotLight`, `DistantLight` et `AmbientLight` ;
  - une lumière peut suivre le pointeur, comme le Reveal de Fluent ;
  - matériaux éclairés via `SceneLightingEffect`.
- **Mouvement** : `SpringVector3NaturalMotionAnimation` (vrais ressorts), animations
  d'images clés, `ImplicitAnimations`, `ExpressionAnimation` liée au défilement.
- **Limite** : pas de réfraction physique comme Liquid Glass. On l'approche avec un flou
  de fond, une lumière spéculaire qui suit le pointeur et un liseré lumineux.

Sources : [Composition effects](https://learn.microsoft.com/en-us/windows/apps/develop/composition/composition-effects),
[Composition lighting](https://learn.microsoft.com/en-us/windows/apps/develop/composition/composition-lighting).

### Ce que récompensent les lauréats récents

- **« Faussement simple »** : une surface simple qui cache un système complexe. C'est la
  marque des projets primés selon Rupal Parekh (Work & Co, Accenture Song, agence Red
  Dot de l'année 2025).
- **Le test du résultat** : le produit est livré, il change un comportement réel, et les
  gens aiment s'en servir.
- **La question de l'IA de confiance** : intégrer l'IA sans perdre l'humain, et concevoir
  des expériences d'agent auxquelles on fait confiance. Selon Parekh, « il n'existe pas
  de mode d'emploi ».

Source : [Red Dot — entretien avec Rupal Parekh](https://www.red-dot.org/magazine/rupal-parekh-on-what-makes-impactful-work-stand-out-in-todays-rapidly-shifting-design-landscape).

### Valeurs de mouvement de référence

| Système               | Usage                                     | Valeur                                            |
| --------------------- | ----------------------------------------- | ------------------------------------------------- |
| Material 3 Expressive | Petit élément qui bouge (pastille, icône) | ressort, amortissement 0,6, raideur 800           |
| Material 3 Expressive | Taille, position, morphing courants       | amortissement 0,8, raideur 380                    |
| Material 3 Expressive | Grand conteneur                           | amortissement 0,8, raideur 200                    |
| Material 3            | Couleur et opacité                        | amortissement 1 (jamais de rebond), raideur 1 600 |
| Fluent 2              | Survol, focus                             | 150 ms                                            |
| Fluent 2              | Pression, soulèvement                     | 200 ms                                            |
| Fluent 2              | Panneau, dialogue                         | 300 ms                                            |
| Fluent 2              | Changement de page                        | 500 ms au plus, fondu seul                        |
| Fluent 2              | Entrée d'un grand élément                 | `cubic-bezier(0.1, 0.9, 0.2, 1)`                  |

Règle commune : **la position rebondit, la couleur jamais**.

Sources : [M3 motion specs](https://m3.material.io/styles/motion/overview/specs),
[Fluent UI tokens](https://raw.githubusercontent.com/microsoft/fluentui/master/packages/tokens/src/global/curves.ts).

## 3. Leçons pour Nomi

1. **Une seule idée forte, visible en une image**, comme Opera Air avec la pleine
   conscience. Pour Nomi : l'IA locale qui travaille en silence à côté de vous, et
   jamais à votre place.
2. **Deux couches, comme Liquid Glass** : le contenu est mat et calme ; seules les
   commandes et Nomi lui-même sont en verre lumineux.
3. **La périphérie avant les notifications** : l'état de la journée et de l'IA se lit
   dans la lumière et la couleur du bord de la fenêtre, sans bandeau.
4. **Expressif où ça compte, calme partout ailleurs** : la taille, la couleur et la
   forme servent l'action principale de chaque écran, qui doit être repérable 4 fois
   plus vite.
5. **Des couleurs calculées, pas choisies une à une** : palette OKLCH générée et
   contrastes vérifiés par WCAG 2.2 et APCA dans les checks.
6. **Un mouvement qui a du poids** : de vrais ressorts, une hiérarchie d'animation, et
   aucune animation dont on se lasse.
7. **Accessibilité comme signature** : Atkinson Hyperlegible Next, Narrator, mouvement
   réduit et contraste élevé sont des arguments du dossier, pas des contraintes cachées.
8. **Rams, « moins mais mieux »** : honnête (Nomi ne prétend jamais avoir fait ce qu'il
   n'a pas fait), discret, durable plutôt qu'à la mode, soigné jusqu'au dernier détail.

Source : [Dieter Rams, 10 principes](https://rams-foundation.org/foundation/design-comprehension/theses/).

## 4. Audit de l'interface actuelle

Captures en 1280×800, en clair et en sombre (Aujourd'hui, Tableau, Nomi, Focus écran,
Routines), prises sur la build Release de `main`.

| Constat                                                                                                                                   | Écart avec l'état de l'art                                               |
| ----------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------ |
| Aujourd'hui aligne 4 tuiles de même poids, puis 2 cartes, puis le plan : rien ne domine.                                                  | M3 Expressive : l'élément clé doit être repéré d'abord.                  |
| Les états vides occupent l'écran (« Rien à ajuster », « Aucune », plan presque vide).                                                     | Calm tech : ce qui n'a rien à dire se tait.                              |
| La barre latérale est aussi claire et contrastée que le contenu.                                                                          | Linear : la navigation doit s'effacer une fois arrivé.                   |
| L'orange d'accent sert à la fois d'alerte (« Le plan dépasse »), de bouton principal, de bordure de la barre de commande et d'état actif. | Une couleur, un sens.                                                    |
| Petites capitales grises au-dessus de chaque carte : beaucoup de libellés, peu de hiérarchie.                                             | Things : le contenu de l'utilisateur au premier plan.                    |
| Le verre est utilisé partout (cartes, colonnes, barre latérale) : il n'aide plus à séparer les couches.                                   | Liquid Glass : verre seulement pour la couche de commandes.              |
| En sombre, fond brun-noir uniforme et halo orange en haut à gauche, sans lien avec l'état de la journée.                                  | Mica, périphérie : la lumière doit informer.                             |
| La présence de Nomi se réduit à une sphère orange statique sur la page Nomi.                                                              | Une IA « qui tourne à côté » doit se voir partout, discrètement.         |
| L'alerte « Téléchargez d'abord le modèle vision » est une petite étiquette rouge en haut à droite.                                        | Fluent : l'action suivante doit être évidente.                           |
| Le bas de l'écran Aujourd'hui reste vide sur 1280×800.                                                                                    | Densité mal répartie.                                                    |
| Atkinson Hyperlegible v1 : 2 graisses et 27 langues. Les langues chinoise, japonaise, coréenne et arabe passent sur d'autres polices.     | La Next apporte 7 graisses, une version variable et plus de 150 langues. |

Point hors design : le titre « VÃ©rifier… » vient du script qui remplit les données de
test (encodage), pas de l'app.

## 5. Direction proposée : « Clairière »

Une clairière est l'endroit de la forêt où la lumière arrive jusqu'au sol. C'est l'image
de Nomi : un espace calme, dégagé, où ce qui compte maintenant est dans la lumière, et
tout le reste à l'ombre douce autour.

**L'idée en une phrase (pour le jury)** : _une IA locale qui ne parle pas pour attirer
l'attention, mais qui éclaire ce qui compte, en périphérie, et ne fait jamais rien à
votre place._

### Quatre principes

1. **La lumière désigne, l'ombre repose.** Un seul point lumineux par écran : la
   prochaine action. Tout le reste est mat, plus sombre et plus petit.
2. **Nomi est une lumière, pas un personnage.** Pas d'avatar ni de bulle de chat
   partout : une lueur au bord de la fenêtre, qui respire quand Nomi travaille et se
   pose sur ce qu'il propose.
3. **Le temps se voit.** La lumière de la fenêtre suit la journée réelle et vos
   repères : aube au début, pleine lumière au milieu, lumière rasante en fin de
   journée. Elle répond d'un coup d'œil à « où en suis-je ? ».
4. **Rien ne bouge sans raison.** Chaque animation dit quelque chose (une tâche part,
   une proposition arrive, un calcul est vérifié) et respecte le mouvement réduit.

### Signatures (ce qui rend Nomi reconnaissable)

| Signature          | Ce que c'est                                                                                                                                                             | Comment en WinUI 3                                                                    |
| ------------------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | ------------------------------------------------------------------------------------- |
| **La lisière**     | Liseré de lumière de 2 px tout autour de la fenêtre. Sa couleur et son intensité disent l'état de Nomi : au repos, il réfléchit, il propose, calcul vérifié.             | `SpriteVisual` + dégradé animé, `PointLight` sur le bord, ressort d'effet sans rebond |
| **Le fil du jour** | La frise du temps devient l'épine dorsale d'Aujourd'hui : un ruban horizontal où les tâches, réunions et pauses sont posées, avec un « maintenant » lumineux qui avance. | `Canvas` + `ExpressionAnimation` sur l'heure, tooltips Narrator par segment           |
| **Le faisceau**    | En Focus, tout ce qui n'est pas la tâche en cours s'assombrit progressivement, comme une clairière vue de la lisière.                                                    | Voile `Smoke` animé + masque radial Composition                                       |
| **Le galet**       | Les propositions de Nomi arrivent comme un petit objet de verre qui se pose (ressort, ombre de contact), et repartent si vous les ignorez.                               | `SpringVector3NaturalMotionAnimation`, `DropShadow` animée                            |
| **La preuve**      | Un calcul vérifié deux fois laisse un trait double, discret, sous le chiffre. On peut le toucher pour voir le calcul posé.                                               | Soulignement dessiné, `AutomationProperties.HelpText`                                 |

### Matières

- **Fond** : Mica Alt, tinté par la lumière du jour (voir principe 3).
- **Contenu** : surfaces mates et opaques. Pas de verre dans le contenu.
- **Commandes et Nomi** : un seul verre, réservé à la barre de commande, au panneau de
  Nomi, aux menus et aux propositions. Il est éclairé par une lumière qui suit le
  pointeur, à l'image des « lensing » et « Reveal ».
- **Voile** : Smoke pour les dialogues et le Focus.

## 6. Système

### Couleur (OKLCH, générée)

- **Trois couleurs de départ seulement** :
  - **Terre**, le neutre chaud, pour le fond et le texte ;
  - **Braise**, l'accent pour la seule action principale de chaque écran ;
  - **Lumière**, pour la présence de Nomi.

  Les rampes de 11 pas (50 à 950) sont calculées en OKLCH à clarté constante, en clair
  et en sombre.

- **Une couleur, un sens** :
  - Braise : l'action principale ;
  - Lumière : Nomi ;
  - Ambre : une alerte douce (« le plan dépasse ») ;
  - Mousse : terminé ou vérifié.

  Les sections ne portent plus de couleur propre : l'icône active suffit.

- **Contraste vérifié par les checks** : WCAG 2.2 AA (4,5:1 pour le texte, 3:1 pour les
  éléments) et APCA (Lc 75 au moins pour le texte courant, Lc 60 pour les libellés de
  16 px), en clair, en sombre et en contraste élevé Windows.
- `design/tokens/tokens.json` devient généré par `build.py` à partir des trois couleurs de
  départ, au lieu d'une liste de couleurs à la main.

### Typographie

- **Atkinson Hyperlegible Next**, police variable, avec **Mono** pour les chiffres des
  calculs et des durées.
- **Échelle** : 5 tailles seulement, pour une hiérarchie nette. La graisse fait le
  reste.

| Rôle                 | Grand écran | 13 pouces | Graisse  |
| -------------------- | ----------- | --------- | -------- |
| Titre d'écran        | 32          | 26        | 700      |
| Titre de bloc        | 20          | 18        | 600      |
| Texte                | 15          | 14        | 400      |
| Libellé              | 13          | 12        | 500      |
| Chiffre mis en avant | 40          | 32        | Mono 600 |

- Les petites capitales grises disparaissent : un titre de bloc suffit, quand il en
  faut un.
- Pour le chinois, le japonais et le coréen, les polices système restent. Pour l'arabe,
  il faut vérifier la couverture de la Next ; à défaut, Segoe UI reste.

### Forme et espace

- **Grille de 4 px**, espacements 4, 8, 12, 16, 24, 32, 48.
- **Rayons concentriques** :
  - fenêtre : 8 (Windows 11) ;
  - panneaux : 20 ;
  - cartes : 14 ;
  - commandes : 10 ;
  - pastilles : en capsule.

  Un élément intérieur a toujours le rayon du parent moins sa marge.

- **Densité** : plus d'air autour de l'action principale, plus de densité dans les
  listes.

### Mouvement

| Jeton            | Usage                     | Valeur                          |
| ---------------- | ------------------------- | ------------------------------- |
| `spring.small`   | pastille, coche, icône    | amortissement 0,6, raideur 800  |
| `spring.default` | carte, panneau, morphing  | amortissement 0,8, raideur 380  |
| `spring.large`   | changement de disposition | amortissement 0,85, raideur 200 |
| `effect.fast`    | survol, focus             | 150 ms, sans rebond             |
| `effect.default` | couleur, opacité          | 200 ms, sans rebond             |
| `page`           | changement de vue         | fondu 250 ms, pas de glissement |
| `stagger`        | entrée d'une liste        | 30 ms par élément, 6 au maximum |

En mouvement réduit, les ressorts deviennent des fondus de 100 ms. La lisière et le fil
du jour restent visibles mais immobiles.

### Iconographie

- Fluent System Icons, au trait 1,5, en 20 et 16 px.
- Moins d'icônes, comme Linear : uniquement là où elles aident à reconnaître.

### Son (optionnel, désactivé par défaut)

- Trois sons très courts, joués seulement si vous les activez : proposition de Nomi,
  tâche terminée, fin de Focus.

## 7. Écrans clés, dans la direction « Clairière »

- **Aujourd'hui** :
  - en haut, la salutation et une phrase d'état (« 3 h de travail possible, 2 tâches
    prévues ») ;
  - au centre, une seule carte éclairée, la prochaine tâche, avec son bouton Braise ;
  - en dessous, le fil du jour sur toute la largeur ;
  - les 4 tuiles deviennent une ligne de chiffres discrets, et un chiffre ne s'affiche
    que s'il a quelque chose à dire.
- **Tableau** :
  - colonnes mates sans verre, en-têtes atténués ;
  - la carte saisie se soulève (ressort, ombre de contact) ;
  - la colonne survolée s'éclaire légèrement.
- **Nomi** :
  - la conversation est au centre, en verre ;
  - la lisière respire pendant la réflexion ;
  - les étapes du raisonnement apparaissent comme des galets alignés ;
  - un calcul vérifié porte le trait double de la preuve.
- **Focus écran** :
  - le faisceau assombrit tout sauf l'aperçu de la fenêtre partagée et l'appel ;
  - une seule action Braise, « Commencer l'appel » ;
  - si le modèle manque, cette action devient « Télécharger le modèle », au même
    endroit.
- **Barre latérale** :
  - plus sombre d'un cran que le contenu, en Mica Alt ;
  - l'élément actif est éclairé par la lumière, pas par une carte blanche.

## 8. Dossier Red Dot

- **Catégorie** : Interface & User Experience Design, sous-catégorie User Interfaces.
- **Images de 3 secondes** :
  - Aujourd'hui en lumière du matin puis du soir ;
  - le Focus en faisceau ;
  - la lisière qui respire.
- **Vidéo de 60 s** : une journée en accéléré. Le fil du jour avance, Nomi propose deux
  fois, l'utilisateur accepte une proposition et en ignore une, et le Focus se ferme sur
  le résumé.
- **Texte de 1 200 caractères** :
  - IA locale et privée ;
  - lumière plutôt que notifications ;
  - accessibilité en 15 langues, arabe de droite à gauche compris ;
  - jamais d'action sans accord.
- **Preuves de résultat** : temps pour trouver l'action principale (objectif : 2 fois
  plus rapide qu'aujourd'hui), score SUS, tests avec Narrator et en basse vision.

## 9. Plan de réalisation proposé

Démo interactive de la direction : `design/clairiere-demo.html` (Aujourd'hui, Tableau,
Nomi, Focus, Routines, Transcription, Réglages et accueil ; clair, sombre et contraste élevé ;
trois tailles ; français et arabe de droite à gauche ; états vides et erreurs ; heure
réglable ; mouvement réduit).

1. **Maquette interactive « Clairière »**, validée par vous avant tout code :
   Aujourd'hui, Tableau, Nomi et Focus, en clair et en sombre, aux trois tailles.
   Effets limités à ce que WinUI 3 sait rendre.
2. **PR 1 — Fondations** : couleurs générées en OKLCH, police Atkinson Hyperlegible Next
   et Mono, échelle typographique, rayons concentriques, jetons de mouvement, checks de
   contraste WCAG et APCA.
3. **PR 2 — Matières et lisière** : Mica Alt, un seul verre pour les commandes,
   lumière qui suit le pointeur, lisière d'état de Nomi.
4. **PR 3 — Aujourd'hui et le fil du jour.**
5. **PR 4 — Tableau, Nomi et Focus** (faisceau, galets, preuve).
6. **PR 5 — Comparaison au pixel près** avec la maquette, tests Narrator, mouvement
   réduit et contraste élevé, puis captures et vidéo pour le dossier.
