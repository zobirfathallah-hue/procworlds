# ProcWorlds

Générateur de mondes procéduraux pour Unity 6 (URP), direction artistique inspirée de Risk of Rain 2 :
cel-shading doux, silhouettes fortes, palette saturée avec accents néon, verticalité, brouillard et étalonnage.

**Version jouable dans le navigateur :** https://zobirfathallah-hue.github.io/procworlds/
(mise à jour automatiquement à chaque modification de la branche `main`).

## Ce que fait le jeu

- 5 biomes : prairies, désert, neige, vide, champignons.
- Terrain : bruit fBm + crêtes + domain warping + terrasses, puis **érosion hydraulique** (ravines, vallées),
  surplombs, îles flottantes, grottes « spaghetti » et automate cellulaire, aiguilles / arches / ponts.
- Surface lisse par **Marching Cubes** (normales issues du champ de densité, plus d'effet « cubes »).
- Shader toon URP : rampe douce, ombres teintées, rim light, détail procédural sur l'herbe et les falaises.
- Trois modes de vue :
  - **Orbite** : la caméra tourne autour du monde.
  - **Marche** : première personne (ZQSD ou WASD, souris, Espace pour sauter, Maj pour courir).
  - **Vol** : caméra libre.
- Sur téléphone : joystick à gauche, regard à droite, boutons Sauter, Monter et Descendre.

## Raccourcis clavier

| Touche | Action |
|---|---|
| 1 / 2 / 3 ou V | Orbite / Marche / Vol |
| Clic | Capturer la souris (Échap pour la libérer) |
| T | Biome suivant |
| G | Nouvelle graine |
| H | Masquer l'aide |

## Mise en ligne automatique (à faire une seule fois, depuis un ordinateur)

Le workflow `.github/workflows/build.yml` compile le projet en WebGL avec [GameCI](https://game.ci)
puis le publie sur GitHub Pages. Il a besoin de deux réglages :

1. **Activer Pages.** Dans le dépôt : *Settings → Pages → Build and deployment → Source* : choisir **GitHub Actions**.
2. **Ajouter 3 secrets.** Dans *Settings → Secrets and variables → Actions → New repository secret* :
   - `UNITY_EMAIL` : l'e-mail de ton compte Unity ;
   - `UNITY_PASSWORD` : son mot de passe ;
   - `UNITY_LICENSE` : le contenu complet du fichier de licence `Unity_lic.ulf`.
     - Pour l'obtenir, ouvre Unity Hub une fois avec ta licence Personal active.
     - Sous Windows, le fichier est dans `C:\ProgramData\Unity\Unity_lic.ulf`.
     - Sous macOS, il est dans `/Library/Application Support/Unity/Unity_lic.ulf`.

   Ces valeurs restent privées : ne les colle jamais dans un message ou dans un fichier du dépôt.
3. Dans l'onglet **Actions**, relance le workflow (*Run workflow*). Le premier build prend 20 à 40 minutes.
   Les suivants sont plus rapides grâce au cache.

## Ouvrir le projet dans Unity

1. Unity Hub → *Add project from disk* → ce dossier. Utilise Unity **6000.0.30f1** ou une version 6000.0 plus récente.
2. À la première ouverture, le projet se configure seul : création de l'asset URP, de la scène `Assets/Scenes/Main.unity` et des réglages WebGL.
   Sinon, utilise le menu **ProcWorlds → 0. Configurer le projet**.
3. Appuie sur Play.

Architecture détaillée : voir [ARCHITECTURE.md](ARCHITECTURE.md). Code tiers : voir [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
