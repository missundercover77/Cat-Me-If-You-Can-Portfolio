# Cat Me If You Can!

**Jeu 3D d’infiltration et de collecte | C# · Godot · Multijoueur coopératif**

Projet académique collaboratif — Techniques de l’informatique, Cégep de Saint-Jean-sur-Richelieu.

![Aperçu de l’environnement 3D](AssetsBlender/Cuisine_Multijoueur/Apercu_Cuisine.png)

*Aperçu du modèle de cuisine réalisé avec Blender.*

## Présentation

Cat Me If You Can! place le joueur dans la peau d’une souris qui doit récupérer des morceaux de fromage dans une cuisine et les rapporter à sa tanière avant la fin du temps imparti, tout en échappant à un chat. Le jeu propose une expérience en solo ou en coopération, avec un adversaire autonome capable d’adapter son comportement à la situation.

## Contexte et objectifs

Réalisé en équipe, ce projet met en pratique la programmation orientée objet, le développement 3D, la communication réseau, l’intégration de ressources multimédias et la gestion de versions avec Git. L’expérimentation de l’intelligence artificielle générative comme outil d’assistance au développement fait également partie des objectifs pédagogiques.

## Fonctionnalités principales

- Déplacements en 3D, saut, caméra contrôlée à la souris et interactions avec les objets.
- Collecte, transport et dépôt de fromages, avec suivi de l’objectif collectif.
- Comportement du chat fondé sur une machine à états : patrouille, alerte, poursuite, pistage et gestion des cachettes.
- Parties chronométrées, gestion des captures, victoire et défaite.
- Mode solo et multijoueur coopératif avec hébergement et connexion par adresse IP.
- Salon d’attente, synchronisation des joueurs et gestion des déconnexions.
- Gestion centralisée des musiques et effets sonores, mini-carte et cinématique de victoire.

## Technologies

| Technologie | Utilisation |
|---|---|
| C# / .NET 8 | Logique applicative et composants du jeu |
| Godot 4.7.2 (.NET) | Scènes, physique, interface, navigation et audio |
| ENet / RPC Godot | Communication réseau et synchronisation |
| Blender | Modélisation et ressources 3D |
| Git / GitHub | Gestion de versions et collaboration |
| Rider / VS Code | Développement et débogage |

## Architecture technique

| Composant | Responsabilité |
|---|---|
| [`Souris.cs`](catmeifyoucan/scripts/Souris.cs) | Contrôle du personnage, caméra et interactions |
| [`AgentController.cs`](catmeifyoucan/scripts/AgentController.cs) | Navigation et machine à états du chat |
| [`MancheLocale.cs`](catmeifyoucan/scripts/MancheLocale.cs) | Déroulement de la manche, chronomètre et conditions de fin |
| [`NetworkManager.cs`](catmeifyoucan/scripts/Reseau/NetworkManager.cs) | Connexions ENet, salon et transitions de scènes |
| [`PartieReseau.cs`](catmeifyoucan/scripts/Reseau/PartieReseau.cs) | Apparition et gestion des joueurs réseau |
| [`AudioManager.cs`](catmeifyoucan/scripts/Audio/AudioManager.cs) | Gestion centralisée des musiques et effets sonores |
| [`AudioCue.cs`](catmeifyoucan/scripts/Audio/AudioCue.cs) | Ressources audio configurables |
| [`AudioPlayerPool.cs`](catmeifyoucan/scripts/Audio/AudioPlayerPool.cs) | Réutilisation des lecteurs d’effets sonores |
| [`VictoryCinematic.cs`](catmeifyoucan/scripts/victory/VictoryCinematic.cs) | Gestion de la cinématique de victoire |

En multijoueur, le serveur arbitre le chronomètre, les captures et les conditions de victoire. Les clients contrôlent leur propre personnage et les informations de partie sont communiquées par RPC et synchronisation réseau.

## Contributions personnelles — Michelle Atashi

Mes contributions se concentrent principalement sur l’intégration audio et la cinématique de victoire, avec l’assistance de l’IA et l’adaptation de composants issus des notes de cours.

### Système audio

- Adaptation d’un gestionnaire audio global et intégration de ressources `AudioCue` configurables dans l’inspecteur Godot.
- Intégration d’un pool de huit lecteurs d’effets sonores, avec réutilisation circulaire lorsque tous les lecteurs sont occupés.
- Séparation des musiques et des effets sonores au moyen des bus `Music` et `SFX`.
- Intégration des sons de déplacement, de saut, de capture et de collecte, ainsi que des miaulements synchronisés par RPC et des sons associés au déroulement de la manche.

### Cinématique et intégration

- Adaptation et intégration d’une scène de victoire comprenant des animations, des mouvements de caméra et de l’éclairage.
- Raccordement de la cinématique à la logique de fin de partie.
- Analyse des erreurs de compilation et d’exécution et ajustement des scripts et ressources Godot.
- Exploration d’une logique de statistiques du joueur ; cette partie demeure expérimentale dans le dépôt.

Le projet étant collaboratif, les autres systèmes présentés dans ce README relèvent du travail collectif. L’historique des commits du dépôt permet de consulter les contributions de chaque membre.

## Installation et lancement

### Prérequis

- Godot 4.7.2, édition **.NET** (compatible C#).
- SDK .NET 8.
- Git (facultatif si le dépôt est téléchargé en ZIP).

### Exécution

1. Cloner le dépôt ou télécharger son archive ZIP et l’extraire.
2. Ouvrir Godot .NET et importer le fichier `catmeifyoucan/project.godot`.
3. Attendre l’importation des ressources et compiler le projet C#.
4. Lancer le jeu avec `F5`.

Pour une partie en réseau local, héberger une partie depuis le menu principal, puis communiquer l’adresse IP affichée aux autres joueurs. Ceux-ci peuvent rejoindre le salon depuis leur propre instance du jeu. Le port réseau configuré est `7000` (UDP/ENet) ; le pare-feu de l’hôte doit autoriser la connexion.

## Commandes

| Commande | Action |
|---|---|
| W / A / S / D | Déplacement |
| Souris | Orientation de la caméra |
| Espace | Saut |
| E | Interaction |
| Échap | Menu de pause |

## Utilisation de l’intelligence artificielle

Dans le cadre de la démarche pédagogique, ChatGPT (OpenAI) a été utilisé pour la révision du document de conception, l’explication d’erreurs, l’exploration de solutions techniques, la génération et la correction de portions de code ainsi que la configuration de composants Godot. Les propositions ont fait l’objet d’adaptations et de corrections pendant le développement. ElevenLabs a également servi à générer certains effets sonores.

La documentation détaillée distingue l’assistance rédactionnelle de l’assistance au développement et précise les composants concernés : [Utilisation de l’IA](docs/AI_USAGE.md).

## Documentation et crédits

- [Document de conception du jeu (GDD)](docs/GDD_TP2_JEU3D.pdf)
- [Déclaration détaillée de l’utilisation de l’IA](docs/AI_USAGE.md)
- [Crédits et ressources audio](docs/AUDIO_CREDITS.md)

Les ressources externes restent soumises aux licences et conditions de leurs auteurs et plateformes respectifs. La disponibilité du dépôt ne constitue pas une autorisation générale de réutilisation ou de redistribution de ces ressources.
