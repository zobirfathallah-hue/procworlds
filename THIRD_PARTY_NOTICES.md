# Code tiers

Ce projet contient du code adapté de projets sous licence MIT. Aucune texture, aucun modèle ni aucun shader du jeu Risk of Rain 2 n'est inclus.

| Fichier | Origine | Licence |
|---|---|---|
| `Assets/ProcWorlds/Runtime/ThirdParty/MarchingCubesTables.cs` | [Lawlzee/UnityMapGenerator (ProceduralStages)](https://github.com/Lawlzee/UnityMapGenerator), tables issues à l'origine de [Scrawk/Marching-Cubes](https://github.com/Scrawk/Marching-Cubes) | MIT |
| `Assets/ProcWorlds/Runtime/ThirdParty/HydraulicErosion.cs` | [SebLague/Hydraulic-Erosion](https://github.com/SebLague/Hydraulic-Erosion) | MIT |

Inspirations sans copie de code : SebLague/Procedural-Landmass-Generation (MIT), daniel-ilett/shaders-botw-cel-shading (MIT), s-ilent/SCSS (MIT).

## ProceduralStages — Lawlzee

```
MIT License

Copyright (c) 2023 Lawlzee

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Hydraulic-Erosion — Sebastian Lague

```
MIT License

Copyright (c) 2019 Sebastian Lague

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Textures CC0

`Assets/ProcWorlds/Resources/PW_Detail.png` est dérivée (niveaux de gris, filtre « peinture », assemblage en canaux) de textures [Poly Haven](https://polyhaven.com) sous licence [CC0](https://creativecommons.org/publicdomain/zero/1.0/) :
- R : [Cliff Side](https://polyhaven.com/a/cliff_side)
- G : [Aerial Grass Rock](https://polyhaven.com/a/aerial_grass_rock)
- B : [Lichen Rock](https://polyhaven.com/a/lichen_rock)

## Modèles CC0

`Assets/ProcWorlds/Resources/Nature/` contient une sélection du pack **Ultimate Stylized Nature** de [Quaternius](https://quaternius.com), sous licence [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) : arbres (normal, pin, bouleau, érable, palmier, mort), buissons, fleurs, plantes et rochers. Les textures ont été réduites à 512 px ; les textures d'écorce ne sont pas incluses (les troncs sont teintés dans le shader).

`Assets/ProcWorlds/Resources/Ruins/` (et `Resources/Nature/Leaf_Texture.png`) provient du pack **Ultimate Modular Ruins** de [Quaternius](https://quaternius.com), sous licence [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/) : arches, murs envahis de lierre, colonnes, escaliers, statues (cerf, renard), jarres.
