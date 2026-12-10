# ProcWorlds : mondes procéduraux stylisés (Unity 6 + URP)

Ce module génère des arènes 3D jouables avec :
- du low-poly à facettes et un soft cel-shading ;
- des silhouettes fortes et une palette saturée avec des accents néon ;
- un fort brouillard et un étalonnage couleur marqué.

Il contient 5 thèmes : Plaines, Désert, Neige, Néant, Champignons.

Tout le code est original. Il reprend les *techniques* des références (fBm et domain warping,
automate cellulaire, extraction de surface iso, grottes spaghetti, cel-shading par rampe), pas leur code.
Si vous copiez du code depuis ces dépôts, vérifiez d'abord leur licence.

> Ce code n'a pas été compilé ici : il n'y a pas de Unity dans cet environnement.
> Si la Console affiche une erreur, envoyez la première ligne rouge.

---

## 0. Démarrage rapide

1. Unity Hub → *New project* → **Universal 3D** (URP), Unity 6.
2. Copiez le dossier `Assets/ProcWorlds` dans le dossier `Assets` du projet.
3. Menu **ProcWorlds → 2. Créer la scène de démo**, puis **Play**.
4. Contrôles :
   - **G** : nouvelle graine ;
   - **T** : thème suivant ;
   - **R** : regénérer ;
   - clic droit + souris : regarder ;
   - ZQSD / WASD : se déplacer ;
   - Espace / Ctrl : monter / descendre ;
   - Maj : aller vite.
5. Fortement recommandé, pour l'occlusion ambiante :
   1. Ouvrez `Assets/Settings/PC_Renderer` (ou le *Universal Renderer Data* utilisé).
   2. *Add Renderer Feature* → **Screen Space Ambient Occlusion**.
   3. Réglez Intensity ≈ 1.5, Radius ≈ 0.6 et activez *After Opaque* : les creux sombres font beaucoup pour le look.
6. Vérifiez dans l'asset URP que **HDR** est activé : sans HDR, le bloom des néons ne marche pas.

Les thèmes sont des assets dans `Assets/ProcWorlds/Themes`. Modifiez-les dans l'Inspector, puis appuyez sur **R** en jeu pour voir le résultat.

---

## 1. Architecture

```
StageGenerator (MonoBehaviour, orchestrateur)
│
├─ DensityField  float[nx*ny*nz], en mètres, > 0 = roche
│   │
│   ├─ 1. TerrainPass    heightmap 2D → densité 3D
│   │      fBm + ridged + domain warping + terrasses + murs d'enceinte
│   │      + surplombs (bruit 3D) + îles flottantes (bruit 3D en bande d'altitude)
│   ├─ 2. CavePass       spaghetti (|n1|,|n2| < w) + automate cellulaire 3D (26 voisins, seuil 13)
│   ├─ 3. StructurePass  SDF capsules : aiguilles/hoodoos, arches, ponts naturels
│   └─ 4. Smooth + CloseBorders
│
├─ 5. SurfaceMesher   Marching Cubes lisse par chunks 16³, en parallèle
│      → Mesh flat-shaded + couleurs par facette (AO, grottes, taches) + MeshCollider
│      → List<SurfaceSample> (position, normale, aire, grotte ?) = candidats pour les props
│
├─ 6. PropScatter + PropFactory
│      règles du thème → filtres (pente, altitude, grotte, bosquets, Poisson, emprise)
│      → 14 props procéduraux low-poly (ou vos prefabs), mis en cache, static batching
│
└─ 7. Atmosphere      soleil, ambiante tri-couleur, skybox dégradé, brouillards,
                       globaux du shader, Volume URP (tonemapping, couleurs, split toning, bloom, vignette)

BiomeTheme (ScriptableObject) = TerrainSettings + Palette + SkyFog + PostSettings + List<PropRule>
```

| Fichier | Rôle |
|---|---|
| `Runtime/Core/Noise.cs` | Bruit 3D Perlin à graine, fBm, ridged, hash, `Par.For` (désactivé en WebGL) |
| `Runtime/Core/DensityField.cs` | Grille de densité, échantillonnage trilinéaire, lissage, bords |
| `Runtime/Core/MeshBuilder.cs` | Primitives à facettes : prisme, cône, rocher icosaèdre, éclat de cristal |
| `Runtime/Generation/*.cs` | Les passes 1 à 5 |
| `Runtime/Props/*.cs` | Fabrique de silhouettes et placement |
| `Runtime/Themes/*.cs` | Données de thème et les 5 presets |
| `Runtime/Rendering/Atmosphere.cs` | Éclairage, brouillard, post-process |
| `Resources/PW_Toon.shader` | Soft cel-shading URP (terrain et props) |
| `Resources/PW_Sky.shader` | Ciel en dégradé avec soleil |
| `Editor/ProcWorldsMenu.cs` | Menus : thèmes, scène de démo, génération dans l'éditeur |

**Pourquoi un champ de densité 3D plutôt qu'une simple heightmap ?**
Une heightmap ne peut pas représenter les grottes, les arches, les surplombs ni les îles flottantes, alors que la verticalité de RoR2 en dépend.
On garde quand même une heightmap comme *base*, parce qu'elle donne un sol lisible et jouable. Le 3D ne fait que la sculpter.

---

## 2. Génération : heightmap, grottes, structures

### Heightmap (`TerrainPass.Height`)
1. **Domain warping** : on décale (x, z) par deux fBm basse fréquence de `warpMeters`.
   Les collines deviennent des vallées sinueuses, sans aspect « bruit de Perlin ».
2. **Mélange fBm / ridged** (`ridgedMix`) : les crêtes nettes font les arêtes et les canyons.
3. **Terrasses** (`terraceSteps`, `terraceAmount`) : la hauteur est quantifiée avec une transition raide.
   On obtient des mesas et des falaises verticales, très « Désert ».
4. **Murs d'enceinte** : la hauteur monte au bord de l'arène.
   Le niveau devient une cuvette fermée, avec un horizon de falaises dans le brouillard.

### Densité 3D
- `d = hauteur(x,z) − y` : la densité vaut 0 à la surface.
- On ajoute `fBm3D × overhangStrength` pour les surplombs et corniches.
- Les **îles flottantes** viennent d'un fBm 3D aplati verticalement (fréquence y × 2.4), seuillé, et limité à une bande d'altitude.

### Grottes (`CavePass`)
- **Spaghetti** : un tunnel apparaît là où deux bruits 3D indépendants valent tous deux ≈ 0, c'est-à-dire à l'intersection de deux nappes.
  Avec y étiré, les tunnels restent plutôt horizontaux. Ils percent naturellement la surface et forment les entrées.
- **Automate cellulaire 3D** : remplissage aléatoire (`caveFill`) dans la roche profonde, puis 5 itérations « solide si plus de 13 voisins sur 26 ».
  On obtient de grandes salles organiques.
  Le résultat booléen est flouté puis mélangé dans la densité, ce qui évite les parois en escalier.

### Structures (`StructurePass`)
Ce sont des unions de SDF de capsules bruitées (`d = max(d, r − distance)`) :
- **aiguilles** : empilement penché, avec parfois un chapeau ;
- **arches** : demi-cercle de capsules ;
- **ponts naturels** : entre deux points hauts.

Comme elles font partie de la densité, elles reçoivent le même shader, les mêmes strates, l'herbe sur le dessus et les mêmes colliders.

Pour ajouter une forme : écrivez sa SDF, puis faites `d = max(d, sdf)` pour ajouter, ou `d = min(d, −sdf)` pour creuser.

### Maillage (`SurfaceMesher`)
L'extraction utilise **Marching Cubes** (tables MIT de ProceduralStages / Scrawk, dans `ThirdParty/MarchingCubesTables.cs`).
- Les sommets sont partagés par arête de la grille : la surface est continue, sans trou entre les chunks.
- La normale de chaque sommet est −∇densité (différences centrées) : rendu **lisse**, sans effet « cubes ».
- Le relief anguleux vient du champ lui-même (terrasses, murs, aiguilles), pas des facettes.

Pour chaque sommet, la couleur combine :
  - AO : densité sondée le long de la normale ;
  - grotte : roche au-dessus ;
  - grandes taches de couleur : fBm basse fréquence ;
  - une légère variation aléatoire.

Le shader ajoute ensuite un détail procédural (marbrures sur le dessus, coulures et fissures sur les falaises).

### Érosion hydraulique (`ThirdParty/HydraulicErosion.cs`)
Avant la passe 3D, la heightmap est érodée par des milliers de gouttes (algorithme de Sebastian Lague, MIT) :
ravines, cônes de débris et vallées adoucies. Le nombre de gouttes se règle par biome (`TerrainSettings.erosion`).

Le grain **low ↔ mid poly** se règle avec `cellSize` :
- 3.5 m : très low-poly ;
- 2.5 m : par défaut ;
- 1.5 m : mid-poly, environ 4× plus de triangles.

---

## 3. Système de thèmes

Un `BiomeTheme` contient tout ce qui définit un biome. Il n'y a aucune logique de biome dans le code.

| Bloc | Contenu |
|---|---|
| `terrain` | Paramètres de toutes les passes : relief, warp, terrasses, surplombs, îles, grottes, structures |
| `palette` | Couleurs top / side / strate, taches, grottes, props (main, accent, **glow**), teinte des ombres, rim |
| `sky` | Dégradé du ciel, soleil, ambiante tri-couleur, brouillard de distance, **brouillard de hauteur** |
| `post` | Exposition, contraste, saturation, filtre, température, split toning, bloom, vignette |
| `props` | Liste de `PropRule` |

Pour créer un biome : *Assets → Create → ProcWorlds → Biome Theme*, ou dupliquez un preset.
Les presets sont aussi lisibles dans `ThemePresets.cs`, avec une API fluide : `.Fixed(6).Slope(25).Foot(4)`.

Pour **mélanger des biomes dans un même niveau** : échantillonnez un bruit très basse fréquence et interpolez les `Palette` / `TerrainSettings`.
- Pour le terrain, il suffit d'interpoler les paramètres de `TerrainPass.Height` par position.
- Pour le shader, passez un second jeu de couleurs et un masque dans le vertex color.

---

## 4. Props modulaires à forte silhouette

### Placement (`PropScatter`)
1. Les candidats sont **les triangles du terrain**, tirés au sort proportionnellement à leur aire.
   Les props se posent donc aussi sur les murs, les plafonds de grottes et les îles flottantes, sans raycast.
2. Filtres de chaque règle :
   - `surface` : Ground / Wall / Ceiling / Air ;
   - `maxSlope`, `heightRange` ;
   - `cave` : Anywhere / Outside / InCaves ;
   - `clusterScale` et `clusterThreshold` : masque de bruit qui crée des bosquets et des clairières, d'où un rythme visuel ;
   - `minSpacing` : disque de Poisson par hash spatial ;
   - `footprint` : les gros **landmarks** sont placés d'abord et réservent leur emprise.
3. Orientation :
   - `alignToNormal` : 0 = vertical (arbres), 1 = collé à la pente (rochers, stalactites) ;
   - rotation Y aléatoire ;
   - `sink` enfonce le prop pour éviter qu'il flotte.
4. Les props `Air` (rochers flottants) sont placés dans le vide, avec un test de dégagement sur la densité.

### Fabrique (`PropFactory`)
Il y a 14 types : Rock, Spire, Arch, Mushroom, Crystal, Pine, BlobTree, DeadTree, Monolith, RuinRing, Grass, Stalactite, FloatingRock, Coral.

Règles de silhouette appliquées :
- **lisible à 100 m** : chaque prop a une forme dominante (aiguille, chapeau, anneau, arche), pas de détail fin ;
- **5 à 9 côtés** par cylindre, des facettes visibles, un léger jitter des sommets ;
- **2 ou 3 couleurs par prop** : main, accent, et **un seul accent néon**, rendu émissif par le vertex alpha = 0 ;
- **3 échelles** dans chaque thème : landmarks (5 à 15, emprise réservée), props moyens en bosquets, et détails (herbe, sans ombre ni collider).

Chaque (type, variante, teinte) est construit une fois puis partagé. Tous les props utilisent un seul matériau, ce qui donne du SRP Batcher et du static batching.

**Vos propres modèles** : mettez un prefab dans `PropRule.prefab`. Pour garder le style :
- modélisez en low-poly dans Blender ;
- utilisez un *flat shading*, sans texture ;
- utilisez des vertex colors, avec un alpha à 0 sur les parties lumineuses ;
- appliquez le shader `ProcWorlds/Toon`.

---

## 5. Obtenir le look RoR2

### Shader (`PW_Toon.shader`)
| Élément | Effet |
|---|---|
| Rampe douce `smoothstep(0, rampSoftness, N·L)` × ombre portée | Transition lumière/ombre nette mais pas crénelée : c'est le *soft* cel |
| Ombres = ambiante × `shadowTint` (bleu/violet) | Ombres colorées et lumineuses, jamais noires |
| Ambiante tri-couleur (ciel / horizon / sol) | Le dessus des formes prend la couleur du ciel et le dessous rebondit chaud |
| **Mode terrain** : top selon `normal.y`, sinon strates horizontales | Herbe ou neige sur les plats, falaises striées : la signature des niveaux RoR2 |
| Rim light | Détache les silhouettes du brouillard |
| Vertex alpha → émission HDR | Néons, cristaux et runes, captés par le bloom |
| Brouillard de hauteur + brouillard linéaire URP | Profondeur, creux noyés, plans successifs |
| Passes ShadowCaster, DepthOnly et DepthNormals | Ombres et SSAO compatibles |

### Palette : règles utilisées dans les presets
1. **Sol clair et saturé, falaises sombres et désaturées**, tirées vers le bleu ou le violet. La lecture du relief vient du contraste de valeur.
2. **Lumière chaude, ombres froides** : soleil crème ou orangé, `shadowTint` et split toning vers le bleu.
3. **Un seul néon par biome**, complémentaire de la dominante :
   - désert orange → néon ambre ;
   - néant violet → néon magenta, avec des cristaux cyan en contrepoint.
4. **Brouillard = horizon du ciel** : le lointain se fond dans le ciel. Les plans successifs deviennent de plus en plus pâles et teintés.
5. Grandes taches de couleur basse fréquence au sol : on évite l'aplat uniforme.

### Post-process (Volume URP créé par `Atmosphere`)
- **Tonemapping Neutral** : garde la saturation. ACES délave et assombrit ce style.
- **Color Adjustments** :
  - contraste +15 à +25 ;
  - saturation +10 à +30 ;
  - filtre légèrement chaud.
- **White Balance** : température par biome (chaud dans le désert, froid sur la neige).
- **Split Toning** : ombres bleues ou violettes, hautes lumières pêche. C'est la moitié du « grading » RoR2.
- **Bloom** : seuil 0.8 à 0.95, scatter 0.7. Seuls les néons et le soleil débordent.
- **Vignette** : 0.25 à 0.35.
- **SSAO** : à ajouter comme Renderer Feature (voir le démarrage rapide).

### Pour aller plus loin
- **Contours légers** : ajoutez une *Full Screen Pass Renderer Feature* qui détecte les discontinuités de profondeur et de normales.
  Gardez des contours fins et teintés (pas noirs), seulement sur les silhouettes.
- **Texture de détail** : bruit triplanaire très doux multiplié à l'albedo, pour donner du grain aux grandes surfaces vues de près.
- **Vent** : déplacement des sommets de l'herbe et des feuilles dans un shader dérivé, avec un masque par vertex color.
- **Particules** : poussière ou spores dans l'air, en additif, avec la couleur glow du thème.

---

## 6. Performance et production

| Sujet | Recommandation |
|---|---|
| Temps de génération | Grille 96×48×96 ≈ 440 k cellules : de l'ordre d'une seconde, multithread. Ensuite : **Burst + Jobs** (`NativeArray<float>` et `IJobParallelFor` pour chaque passe), gain de 5 à 20× |
| GPU | Marching Cubes en **compute shader** pour la génération temps réel ou les grands mondes |
| Triangles | `cellSize` plus grand, ou soudure des sommets puis flat shading par `ddx/ddy` dans le shader |
| Colliders | Un MeshCollider par chunk. Pour le gameplay, utilisez un `cellSize` de collision plus grossier |
| IA | Package *AI Navigation* : `NavMeshSurface.BuildNavMesh()` après la génération (Collect Objects = Children) |
| Gameplay | Points de spawn et objectifs : réutilisez `Samples` (sol, pente < 25°, hors grotte), en maximisant la distance entre eux |
| Déterminisme | Toute la génération dépend de `seed`. `System.Random` est local à chaque passe, et le bruit est sans état |
| WebGL | `Par.For` passe automatiquement en séquentiel. Réduisez la grille, par exemple 80×40×80 |

---

## 7. Réglages rapides

| Je veux… | Paramètre |
|---|---|
| Plus de verticalité | `heightScale`, `wallHeight`, `ridgedMix`, `spires`, `islandAmount` |
| Des mesas et des canyons | `terraceSteps` de 4 à 8, `terraceAmount` de 0.7 à 1 |
| Plus de grottes | `spaghettiWidth` de 0.08 à 0.12, `caveFill` de 0.45 à 0.55 |
| Plus low-poly | `cellSize` 3.5, `smoothing` 0.2 |
| Moins de végétation | Baissez `density`, montez `clusterThreshold` |
| Un look plus « néon » | `palette.emission`, `post.bloomIntensity`, sky `skyGlow`, des props Crystal ou Coral en plus |
| Plus de brouillard d'ambiance | `heightFogMax`, `heightFogBase`, et un `fogEnd` plus bas |
