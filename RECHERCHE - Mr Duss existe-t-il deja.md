# Mr Duss existe-t-il déjà ? — Recherche sur le Web

*Rapport du 17 décembre 2026, pour Nicolas Dussaugey (Mr Duss).*
*Méthode : recherches sur le Web (GitHub, forums Bambu, Prusa et Snapmaker, Printables, MakerWorld, presse 3D comme All3DP, Hackaday, Tom's Hardware).
Rien n'a été téléchargé, installé ni publié. Les numéros de version des slicers viennent souvent de la presse : à revérifier avant de les citer en public.*

---

## En bref

- **La technique Full Spectrum n'est plus rare.** En 2026, elle est entrée dans presque tous les grands slicers :
  Snapmaker Orca, Bambu Studio, PrusaSlicer (ColorMix), Creality Print, et bientôt OrcaSlicer.
  Mr Duss n'invente pas le mélange par couches : c'est Ratdoux, et tout le monde le reconnaît.
- **Ce que je n'ai trouvé nulle part : proposer des couleurs *logiques* pour un modèle gris (un STL sans couleur),
  d'après son nom ou sa forme, sans Internet et sans IA.** Tous les outils trouvés partent d'un modèle **déjà texturé**
  (déjà en couleur), ou passent par une IA en ligne payante. C'est la vraie idée neuve de Mr Duss.
- **Le reste existe déjà, mais en morceaux** : HueForge, lithophanie, découpe, texte en relief, autocollants…
  Chaque fonction existe ailleurs, dans un autre logiciel. **Mr Duss les réunit, gratuitement, pour plusieurs marques**
  (Snapmaker, Anycubic, Flashforge, Creality). La plupart des outils tiers visent seulement Bambu Lab.
- **Verdict** : Mr Duss est utile, surtout pour **les débutants et les familles** qui ont une imprimante multicolore
  qui n'est pas une Bambu, et qui téléchargent des modèles gris sans savoir les colorier.
  Ce n'est pas une révolution technique. C'est **une passerelle pratique et une bonne idée de « coloriage automatique logique »**.

---

# Partie 1 — Est-ce que ça existe déjà ?

## Tableau résumé

| Fonction de Mr Duss | Ce qui existe | Verdict |
|---|---|---|
| Couleurs logiques pour un modèle gris, d'après son nom ou sa forme | Outils qui partent d'un modèle déjà en couleur ; IA en ligne payante (Meshy) | 🟢 **Nouveau** dans sa façon de faire (hors ligne, sans IA, par logique) |
| Mélanges Full Spectrum calculés avec les bobines chargées | Snapmaker Orca, Bambu Studio, PrusaSlicer, Creality Print, OrcaSlicer 2.5, FullSpectrum-Studio | 🔴 **Déjà fait** (le calcul) — 🟡 à moitié pour « toute la gamme envoyée d'un coup » |
| Envoi au slicer avec la peinture déjà faite | Bambu Studio 2.7, Meshy, Neural4D, modules Blender, convertisseurs | 🟡 **Déjà fait pour Bambu**, plus rare pour Anycubic / Flashforge |
| HueForge et lithophanie | HueForge, Chroma Canvas, Make My Lithophane, Kromacut, PixelSculpt… | 🔴 **Déjà fait** |
| Coupe à la taille du plateau | Outil « couper » des slicers (à la main), Bed Fit Splitter (Blender) | 🟡 **À moitié fait** (automatique : rare et payant) |
| Texte et relief sur l'objet | PrusaSlicer, Bambu Studio, OrcaSlicer (outil texte) | 🔴 **Déjà fait** |
| Autocollant (image en couleur posée sur la surface, cadre à poignées) | MatterHackers Filament Paint Match, PrintPal Filament Painter | 🟡 **À moitié fait** |
| 30 dégradés et art libre (bandes, vagues, damier…) | Dégradés dans Bambu Studio ; ombrage Prusa ; Voronoi sur Printables | 🟡 **À moitié fait** |

---

## 1. Proposer des couleurs pour un modèle gris, en le reconnaissant

**Ce que fait Mr Duss** : on ouvre un STL gris (« zebra.stl », un sapin, un buste…). Mr Duss reconnaît l'objet par son nom
ou sa forme, puis propose des couleurs logiques (rayures du zèbre, tronc et feuillage, peau, yeux, lèvres…),
avec les bobines chargées. Sans Internet. L'IA Claude est seulement une option.

**Ce qui existe :**

- **Meshy** (en ligne, payant par crédits) : on peut envoyer son propre modèle, lui faire peindre une texture par l'IA
  à partir d'une phrase (« un zèbre »), puis le transformer en 3MF multicolore (jusqu'à 16 couleurs).
  C'est le concurrent le plus proche, mais c'est dans le cloud et payant.
  [Guide AI Texturing](https://docs.meshy.ai/en/webapp/guides/3d-model/ai-texturing) ·
  [Tutoriel impression multicolore](https://www.meshy.ai/tutorials/multicolor-3d-printing-with-meshy)
- **Bambu Studio 2.7 « Texture-to-Color Painting »** : transforme un modèle **déjà texturé** (OBJ, glTF, GLB) en peinture
  de filaments. Il ne sait pas colorier un STL gris.
  [Fabbaloo](https://www.fabbaloo.com/news/new-bambustudio-feature-converts-textured-3d-models-into-automatically-painted-prints) ·
  [Notes de version 2.7.1](https://newreleases.io/project/github/bambulab/BambuStudio/release/v02.07.01.57)
- **Outils qui partent d'un modèle déjà en couleur** : Neural4D Multicolor, Hi3D, PrintPal AMS Converter, Mint,
  modules Blender « Texture to Filament » et « AMS Splitter ».
  [Neural4D](https://www.voxelmatters.com/neural4d-launches-multicolor-to-prepare-textured-ai-models-for-multicolor-3d-printing/) ·
  [Hi3D](https://www.tomshardware.com/uk/3d-printing/if-you-own-a-3d-printer-you-absolutely-need-to-try-hi3d) ·
  [PrintPal](https://printpal.io/tools/ams-converter) ·
  [Mint](https://www.tutkit.com/en/news/1381-mint-color-texture-filaments) ·
  [Texture to Filament](https://superhivemarket.com/products/texture-to-filament) ·
  [AMS Splitter](https://superhivemarket.com/products/ams-splitter)
- **SegviGen** (recherche de Bambu Lab, 2026, code libre MIT) : une IA découpe un modèle en parties et donne une couleur
  à chaque partie. Mais ces couleurs servent à repérer les parties, pas à faire « vrai ». Pas encore dans un logiciel.
  [All3DP (français)](https://all3dp.com/fr/4/les-chercheurs-de-bambu-lab-apprennent-a-lia-a-decouper-des-modeles-en-pieces-imprimables-en-3d/) ·
  [Article arXiv](https://arxiv.org/abs/2603.16869)
- **Hunyuan3D-Paint** (Tencent, libre) : une IA peint un modèle à partir d'une image de référence. Demande une grosse
  carte graphique. [GitHub](https://github.com/Tencent/Hunyuan3D-2)
- **Prusa ColorMix Shading** (gratuit, libre MIT) : ajoute un ombrage de lumière (clair en haut, sombre en bas)
  sur un STL gris, avec des mélanges de filaments. Il ne reconnaît pas l'objet, mais c'est une idée voisine.
  [Blog Prusa](https://blog.prusa3d.com/introducing-the-colormix-shading-app-make-your-models-pop-with-realistic-lighting_136716/)

**Est-ce que des gens le demandent ? Oui.**
- Sur le forum Bambu : « ajoutez une peinture automatique ».
  [Forum Bambu](https://forum.bambulab.com/t/add-feature-for-auto-paint/251695)
- Sur Fiverr, des dizaines de personnes **vendent** le coloriage de STL à la main pour Bambu : la demande existe,
  et les gens paient. [Exemple Fiverr](https://www.fiverr.com/markfischer3d/add-color-to-3d-model-convert-stl-to-3mf-split-part-multicolor-bambu-3d-printing)

**En quoi Mr Duss est différent** : il part d'un **modèle gris**, il marche **hors ligne et sans IA**, il applique
**une logique** (le tronc en bas, le feuillage là où ça s'élargit, les yeux au bon endroit), et il utilise
**les bobines vraiment chargées**. Je n'ai trouvé aucun outil qui fait exactement ça.

**Limites honnêtes** : une IA en ligne (Meshy) fera des couleurs plus riches sur un modèle inconnu.
Mr Duss sera bon sur les objets qu'il connaît (environ 80 objets, des animaux) et plus faible sur le reste.

**Verdict : 🟢 nouveau dans sa façon de faire.** C'est le point fort à mettre en avant.

---

## 2. Calculer les mélanges Full Spectrum et envoyer toute la gamme au slicer

**Ce qui existe (beaucoup, et depuis 2026) :**

- **Ratdoux — OrcaSlicer-FullSpectrum** (libre, AGPL) : l'origine. Des filaments « virtuels » faits de couches alternées.
  [GitHub](https://github.com/ratdoux/OrcaSlicer-FullSpectrum) ·
  [All3DP en français](https://all3dp.com/fr/4/allez-au-dela-des-4-couleurs-cette-version-dorca-slicer-permet-des-combinaisons-de-couleurs-quasi-illimitees/) ·
  [Hackaday](https://hackaday.com/2026/03/17/fullspectrum-is-like-hueforge-for-3d-models-but-bring-your-toolchanger)
- **Snapmaker Orca 2.3.3 et plus** : Full Spectrum officiel (bêta) pour la U1 ; Ratdoux embauché en mai 2026.
  [Wiki Snapmaker](https://wiki.snapmaker.com/en/snapmaker_orca/snapmaker_orca_full_spectrum) ·
  [Guide de démarrage](https://www.snapmaker.com/blog/getting-started-with-full-spectrum-slicing/) ·
  [3D Printing Industry](https://3dprintingindustry.com/news/snapmaker-brings-full-spectrum-developer-ratdoux-into-multicolor-3d-printing-software-push-251721/)
- **Bambu Studio (à partir de 2.5.3 environ)** : mélange de couleurs **et dégradés**, basé sur le travail de Ratdoux
  (Bambu le reconnaît). [All3DP](https://all3dp.com/4/never-mind-the-x2d-new-bambu-studio-update-adds-filament-color-mixing-feature/) ·
  [Tom's Hardware](https://www.tomshardware.com/3d-printing/bambu-updates-its-3d-printers-to-print-unique-hues-or-gradients-using-two-or-three-filaments-company-acknowledges-orcaslicer-fullspectrum-fork-as-the-basis-for-the-color-prediction-part-of-the-new-feature)
- **PrusaSlicer 2.9.6 « ColorMix »** (mai 2026, modèle de couleur libre MIT) : des teintes faites avec les filaments chargés ;
  Prusa vend même des bobines CMJ + blanc + noir pour ça. Un calculateur séparé, « Prusa FDM Mixer », estime les couleurs.
  [Blog Prusa](https://blog.prusa3d.com/our-new-open-source-colormix-model-in-prusaslicer-and-easyprint_136079/) ·
  [Aide Prusa](https://help.prusa3d.com/article/colormix_1210432) ·
  [All3DP en français](https://all3dp.com/fr/4/prusa-colormix-prusaslicer-2-9-6-beta/)
- **Creality Print 7.3** (SparkX i8) : « filament mélangé », en cyan, magenta, jaune et blanc.
  [Wiki Creality](https://wiki.creality.com/en/sparkx/i8/CMYK-layered-color) ·
  [Notes 7.3.0](https://wiki.creality.com/en/software/6-0/release-notes-7-3-0)
- **OrcaSlicer 2.5** (alpha, fin 2026) : le mélange de couleurs arrive dans l'Orca officiel.
  [All3DP](https://all3dp.com/4/orcaslicer-to-get-plug-ins-color-mixing-and-native-parametric-cad/) ·
  [Wiki Orca 2.5 alpha](https://www.orcaslicer.com/wiki/releases/release_2_5_0_alpha)
- **FullSpectrum-Studio** (Gr33k3D, libre) : **le plus proche de Mr Duss sur ce point**. Il prend un 3MF peint avec
  des centaines de couleurs, choisit 2 à 6 vraies bobines dans ton stock, calcule les mélanges, puis ouvre le résultat
  dans Bambu Studio ou OrcaSlicer. Surtout pensé pour la Bambu H2C.
  [Forum Bambu](https://forum.bambulab.com/t/fullspectrum-studio-automatic-palette-reduction-for-hundreds-of-colors/253789) ·
  [Demande d'origine](https://forum.bambulab.com/t/bambu-studio-requesst-for-automatic-palette-reduction-for-hundreds-of-colors/253904)
- Pour comprendre : [Hackaday — un regard sur le Full Spectrum](https://hackaday.com/2026/04/15/a-look-at-full-spectrum-3d-printing/) ·
  [Polymaker — un arc-en-ciel avec 4 filaments](https://polymaker.com/multicolor-3d-printing-how-to-print-a-full-spectrum-rainbow-with-just-4-filaments/)

**En quoi Mr Duss est différent** : il travaille **avant** le slicer. Il prépare **toute la gamme** des mélanges possibles
avec tes bobines, colorie l'objet avec, et envoie le tout d'un coup, **pour plusieurs slicers de marques différentes**
(Snapmaker Orca, Anycubic Slicer Next, Flash Studio, OrcaSlicer). Dans le slicer, le pinceau a alors toutes les teintes.

**Verdict : 🔴 déjà fait pour le calcul des mélanges ; 🟡 à moitié fait pour « toute la gamme + l'objet peint, d'un coup,
pour plusieurs marques ».** Attention : les slicers évoluent très vite. Ce qui manque aujourd'hui dans un slicer
peut y arriver dans trois mois. La valeur de Mr Duss ici, c'est la **simplicité** et le **pont entre marques**, pas l'invention.

---

## 3. L'export vers le slicer, avec la peinture déjà faite

**Ce qui existe :**
- Bambu Studio 2.7 (texture → peinture), Meshy, Neural4D, Hi3D : produisent des 3MF peints (voir partie 1).
- Module Blender **3MF** (gratuit) : garde les zones peintes pour Orca et Bambu.
  [Blender Extensions](https://extensions.blender.org/add-ons/threemf-io/)
- **bl2u1** : convertit un 3MF Bambu peint vers la Snapmaker U1 en gardant la peinture.
  [Forum Snapmaker](https://forum.snapmaker.com/t/tool-bambu-lab-to-snapmaker-u1-3mf-converter-keep-your-color-painting/41127)
- Le problème est connu : beaucoup de gens n'arrivent pas à importer un OBJ coloré dans Bambu Studio.
  [Forum Bambu 1](https://forum.bambulab.com/t/import-colored-obj-file/164083) ·
  [Forum Bambu 2](https://forum.bambulab.com/t/cant-import-colored-obj-in-bambu-studio/231257)

**En quoi Mr Duss est différent** : il écrit directement pour **Anycubic Slicer Next et Flash Studio**, que les outils tiers
oublient presque toujours. Il ajoute aussi une estimation de durée par imprimante.

**Verdict : 🟡 déjà fait pour Bambu et Orca ; plus rare pour Anycubic et Flashforge.**

---

## 4. HueForge, lithophanie, coupe à la taille du plateau

**HueForge et lithophanie — ce qui existe :**
- **HueForge** (payant, la référence). [Guide Tom's Hardware](https://www.tomshardware.com/uk/how-to/hugeforge-paint-with-3d-printer)
- **Bambu MakerLab** (gratuit, en ligne) : Chroma Canvas (concurrent de HueForge, en bêta), Make My Lithophane,
  Lightbox Maker, et un guide de lithophanie en couleur CMJ.
  [Chroma Canvas](https://all3dp.com/4/bambu-labs-chroma-canvas-software-now-beta-to-rival-hueforge/) ·
  [Make My Lithophane](https://forum.bambulab.com/t/join-the-make-my-lithophane-beta-and-bring-your-photos-to-life/90673) ·
  [Lightbox Maker](https://all3dp.com/4/bambu-lab-launches-lightbox-maker-tool-on-makerworld/) ·
  [Lithophanie CMJ](https://wiki.bambulab.com/en/knowledge-sharing/CMYK-color-lithophane-printing-instructions)
- **Logiciels libres** : Kromacut (MIT, dans le navigateur, mélange optique calculé), PixelSculpt, AutoForge,
  PIXEstL (lithophanie couleur), Lithomaker, ditherforge.
  [Kromacut](https://github.com/vycdev/Kromacut) · [PixelSculpt](https://fr33n0w.github.io/PixelSculpt/) ·
  [AutoForge](https://pypi.org/project/AutoForge/) · [PIXEstL](https://github.com/gaugo87/PIXEstL) ·
  [Lithomaker](https://github.com/muldjord/lithomaker) · [ditherforge](https://pkg.go.dev/github.com/rtwfroody/ditherforge)

**Coupe au plateau — ce qui existe :**
- Les slicers (Bambu, Orca, Prusa) ont un outil « couper » avec tenons, **mais à la main**, coupe par coupe.
  Bambu Studio 2.7 garde maintenant la peinture après une coupe.
- **Bed Fit Splitter** (module Blender, 19 $, code GPL) : coupe automatiquement en un minimum de morceaux qui tiennent
  sur le plateau, avec des trous pour chevilles. [BlenderNation](https://www.blendernation.com/2026/09/29/plan-your-3d-prints-with-bed-fit-splitter/) ·
  [Documentation](https://superhivemarket.com/products/bed-fit-splitter/docs)

**En quoi Mr Duss est différent** : tout est au même endroit, **le plateau se règle tout seul** d'après l'imprimante choisie,
et la coupe **garde les couleurs**.

**Verdict : 🔴 déjà fait pour HueForge et lithophanie ; 🟡 à moitié fait pour la coupe automatique** (seul un module
Blender payant le fait vraiment).

---

## 5. Autocollants, texte posé sur l'objet, relief

**Ce qui existe :**
- **PrusaSlicer** : texte et SVG en relief, qui peuvent épouser la surface (case « Use surface »).
  Point faible : un SVG en plusieurs couleurs arrive comme **un seul bloc**.
  [Aide Prusa SVG](https://help.prusa3d.com/article/svg-embossing-tool_686167) ·
  [All3DP texte PrusaSlicer](https://all3dp.com/2/prusaslicer-text-simply-explained/)
- **Bambu Studio et OrcaSlicer** ont aussi un outil texte en relief.
- **Demande non satisfaite** : « mettre un texte d'une autre couleur sur la surface, **sans** relief ni creux ».
  [Forum Prusa](https://forum.prusa3d.com/forum/original-prusa-i3-mmu3-how-do-i-print-this-printing-help/add-text-with-different-color-to-the-surface-of-an-object-without-embossing-or-debossing)
- **Poser une image en couleur sur l'objet** : MatterHackers Filament Paint Match (bêta), PrintPal Filament Painter.
  [MatterHackers](https://www.matterhackers.com/about/goop-filament-tool-beta) ·
  [PrintPal](https://www.printpal.io/tools/hueforge-painter)

**En quoi Mr Duss est différent** : l'image en couleur est **peinte** sur la surface (pas seulement en relief),
avec un **cadre à poignées façon Inkscape**, et on peut ensuite la mettre en relief **dans ses couleurs**.

**Verdict : 🔴 déjà fait pour le texte en relief ; 🟡 à moitié fait pour l'autocollant d'image en couleur.**

---

## 6. Ce que je n'ai pas pu vérifier

- **Reddit (r/3Dprinting)** : je n'ai pas trouvé de fil précis par la recherche. Les discussions sont surtout
  sur les forums Bambu, Prusa et Snapmaker, et chez Hackaday.
- **YouTube** : pas vérifié en détail (beaucoup de vidéos Full Spectrum existent sûrement depuis 2026).
- Les numéros de version (Bambu 2.5.3 / 2.7.1, Orca 2.5, Prusa 2.9.6, Creality 7.3) viennent de la presse.

---

## Verdict honnête

**Est-ce que Mr Duss invente quelque chose d'utile ? Oui, mais pas là où on pourrait le croire.**

1. **Ce qui n'est pas nouveau** : le mélange par couches (Ratdoux, puis Snapmaker, Bambu, Prusa, Creality, Orca),
   HueForge, la lithophanie, le texte en relief. Il faut le dire clairement et garder les remerciements, comme le README le fait déjà.
2. **Ce qui est vraiment neuf** : **le coloriage logique automatique d'un modèle gris**, hors ligne, sans IA,
   avec les bobines qu'on a vraiment. Personne ne le fait comme ça.
3. **Ce qui est rare et utile** : un **outil gratuit, en français, tout-en-un**, qui va **de l'objet gris jusqu'au slicer**,
   pour **des marques autres que Bambu** (Snapmaker, Anycubic, Flashforge, Creality). Presque tous les outils tiers
   ne visent que Bambu Studio.

**Pour quel public ?**
- ✅ **Débutants et familles** avec une imprimante multicolore (Snapmaker U1, Anycubic avec ACE, Flashforge Creator 5,
  Creality K2 avec CFS) qui téléchargent des modèles gris sur Printables ou Thingiverse et ne savent pas les peindre.
- ✅ **Les gens qui veulent un résultat joli vite**, sans passer une heure au pinceau dans le slicer.
- ⚠️ **Moins utile pour les experts Bambu** : Bambu Studio fait déjà le mélange, les dégradés et la peinture depuis une texture.
- ⚠️ **Pas fait pour la couleur exacte** (un logo d'entreprise, une teinte précise) : le mélange reste approximatif, pour tout le monde.

**Conseil** : présenter Mr Duss comme **« le coloriage automatique et logique, avec tes vraies bobines, pour toutes les marques »**,
plutôt que comme « le Full Spectrum ». Les slicers vont continuer d'avaler le Full Spectrum ; le coloriage logique
et l'art, eux, restent à Mr Duss.

---

# Partie 2 — Idées d'art plus moderne en FDM multicolore

## Les règles de base (buse de 0,4 mm)

Ce sont des ordres de grandeur, à tester sur tes machines.

- **Taille minimale d'un détail de couleur** : une ligne de buse fait environ 0,4 à 0,45 mm.
  - Détail visible mais fragile : **0,8 à 1 mm** (2 lignes).
  - Détail propre et net : **1,5 à 2 mm et plus**.
  - En hauteur, la limite est la hauteur de couche (0,08 à 0,2 mm) : les bandes horizontales peuvent donc être très fines.
- **Mélanges Full Spectrum** : les fabricants conseillent des couches fines (0,10 à 0,12 mm) → **deux fois plus de couches**
  qu'en 0,2 mm → impression plus longue.
- **Changements de filament** : le slicer imprime chaque couleur **une fois par couche**. Le nombre de changements dépend donc
  du **nombre de couleurs présentes dans la couche**, pas du nombre de points ou de taches.
  - Snapmaker U1 : environ **5 s** selon Snapmaker, **9 à 12 s** mesurées par les testeurs.
  - Système à une buse type AMS : environ **90 s** par changement, plus du filament purgé (jeté).
  [Test Tom's Hardware](https://www.tomshardware.com/uk/3d-printing/snapmaker-u1-review) ·
  [Test All3DP](https://all3dp.com/1/snapmaker-u1-reviewed-make-haste-not-waste/)
- **Le calcul simple** : temps ajouté ≈ changements par couche × nombre de couches × durée d'un changement.
  - Exemple : un vase de 100 mm en couches de 0,2 mm = 500 couches. Un **damier** de 4 couleurs tout autour
    = environ 4 changements par couche = 2 000 changements.
    Sur la U1 : environ **5 h 30 de plus**. Sur un AMS : environ **50 h** et beaucoup de déchets → irréaliste.
  - Le même vase en **10 bandes horizontales** = 10 changements en tout. Sur la U1 : moins de 2 minutes.
- **La grande leçon** : 👉 **les motifs qui changent de couleur en hauteur sont presque gratuits ;
  les motifs qui changent de couleur tout autour de l'objet coûtent cher.**
  Sur une **plaque** (tableau, HueForge), c'est l'inverse : on change de couleur seulement sur quelques couches → pas cher.

## S'inspirer sans copier

- **Un style n'appartient à personne** : pois, gros contours noirs, aplats de couleurs vives, coulures… tout le monde peut s'en servir.
- **Une œuvre précise, si** : en Europe, une œuvre est protégée jusqu'à 70 ans après la mort de l'artiste.
  On ne recopie pas un tableau de Warhol, de Haring, de Lichtenstein ou de Kusama, ni le tag d'un graffeur.
- **Libres en général (domaine public)** : Mondrian, Kandinsky, Robert Delaunay (les ronds de couleur), Klimt, Seurat (les petits points),
  Matisse (depuis 2025). *Ce n'est pas un avis juridique : en cas de doute, on crée son propre motif.*

## Les idées, de la plus facile à la plus difficile à ajouter dans Mr Duss

### ★ 1. Palettes « pop » prêtes à l'emploi
- **Idée** : des jeux de couleurs modernes pour les propositions et les dégradés : *néon / synthwave* (rose, violet, cyan),
  *Memphis années 80* (corail, turquoise, jaune, noir), *Risographie* (rose fluo + bleu), *pop art* (rouge, jaune, bleu, noir, blanc).
- **FDM** : rien de nouveau à imprimer, ce sont des choix de couleurs. Les mélanges Full Spectrum donnent les teintes intermédiaires.
- **Changements** : comme aujourd'hui. **Difficulté : très facile.**

### ★ 2. Bandes « color block » et effet « glitch »
- **Idée** : grosses bandes horizontales franches (pas de dégradé), ou bandes décalées façon écran qui bugge (glitch).
- **FDM** : parfait, les bandes peuvent faire 0,2 mm à plusieurs cm. Bandes de 3 mm et plus pour un bel effet.
- **Changements** : 1 par bande. **Presque gratuit en temps.** **Difficulté : très facile** (Mr Duss a déjà les bandes).

### ★★ 3. Grille façon Mondrian (De Stijl)
- **Idée** : lignes noires épaisses et cases de couleurs primaires. Mondrian est dans le domaine public.
- **FDM** : lignes noires **d'au moins 1,2 à 1,5 mm**. Superbe sur une plaque ou un cube.
- **Changements** : sur une plaque, quelques couches seulement → peu cher. Sur un objet haut, 3 à 4 changements par couche.
- **Difficulté : facile.**

### ★★ 4. Ronds et pois (trame pop art, pois, cercles concentriques)
- **Idée** : pois réguliers ; **trame** de points dont la taille change avec la lumière (comme dans les vieilles BD) ;
  cercles concentriques façon Robert Delaunay.
- **FDM** : pois de **2 mm de diamètre au moins**, avec au moins 1 mm d'écart. En dessous, les points se brouillent.
- **Changements** : 2 couleurs → 2 changements par couche. Sur une plaque : très peu cher. Sur un vase haut : quelques heures en plus sur U1.
- **Difficulté : facile** (Mr Duss a déjà damier et taches ; la trame est un petit calcul).

### ★★★ 5. Taches et éclaboussures (« splatter », coulures)
- **Idée** : grosses taches organiques, éclaboussures, **coulures qui descendent** (la gravité, ça fait vrai).
- **FDM** : taches de **1,5 mm et plus** ; supprimer les toutes petites gouttes (sinon fils et bavures).
- **Changements** : autant que de couleurs de taches (2 à 4 par couche).
- **Outil utile** : du « bruit » pour des formes naturelles, comme **FastNoiseLite** (libre MIT, existe en C#).
  [FastNoiseLite](https://github.com/Auburn/FastNoiseLite)
- **Difficulté : moyenne.**

### ★★★ 6. Traits et op art (lignes qui vibrent)
- **Idée** : rayures noires et blanches qui ondulent et donnent une illusion de mouvement (style op art), hachures, coups de pinceau.
- **FDM** : traits de **0,8 à 1 mm au moins**. Les **traits horizontaux** sont faciles et rapides ;
  les **traits verticaux** obligent à changer de couleur à chaque couche.
- **Changements** : 2 couleurs → 2 par couche. **Difficulté : moyenne.**

### ★★★ 7. Tags et lettrage graffiti
- **Idée** : Mr Duss a déjà le texte en couleur. Il manque les **effets graffiti** : double contour, ombre décalée en 3D,
  coulures sous les lettres, remplissage en dégradé Full Spectrum. On crée ses propres tags, on ne recopie pas ceux d'un graffeur.
- **Polices gratuites style tag** (vérifier la licence sur leur page) :
  [Sedgwick Ave Display](https://fonts.google.com/specimen/Sedgwick+Ave+Display) (créée pour un Doodle Google, licence OFL) ·
  [Permanent Marker](https://fonts.google.com/specimen/Permanent+Marker) ·
  [Rubik Spray Paint](https://fonts.google.com/specimen/Rubik+Spray+Paint) ·
  [Rubik Wet Paint](https://fonts.google.com/specimen/Rubik+Wet+Paint) (avec coulures) ·
  [Bungee](https://fonts.google.com/specimen/Bungee) (style enseigne urbaine)
- **Outil utile** : **Clipper2** (libre, existe en C#) pour faire les contours décalés proprement.
  [Clipper2](https://github.com/AngusJohnson/Clipper2)
- **FDM** : hauteur des lettres **10 mm au moins** ; contour **0,8 à 1 mm au moins**. Les polices « bombe » très fines
  (petits points de peinture) perdent leurs détails.
- **Changements** : 2 à 4 par couche. **Difficulté : moyenne.**

### ★★★★ 8. Motifs génératifs (Truchet, labyrinthe, Voronoi, confettis Memphis)
- **Idée** : des motifs calculés, jamais deux fois les mêmes :
  - **tuiles de Truchet** (quarts de cercle qui forment des chemins) ;
  - **labyrinthes** ;
  - **Voronoi** (cellules comme une girafe ou des bulles) ;
  - **confettis Memphis** (gribouillis, triangles, zigzags) ;
  - **« Wave Function Collapse »** : assemble de petites tuiles en grand motif cohérent.
- **Exemples existants** : [Voronoi sur un STL (Printables)](https://www.printables.com/article/voronoi-cell-tessellation-of-stl-files-15wJWmN) ·
  [Bols Truchet](https://thangs.com/m/911517) · [Cubes Truchet](https://www.myminifactory.com/object/3d-print-truchet-cube-collection-138459) ·
  [Sphères gribouillées](https://mzucker.github.io/2025/03/15/squiggle-orbs.html)
- **Bibliothèques libres** : [WaveFunctionCollapse (C#, MIT)](https://github.com/mxgmn/WaveFunctionCollapse) ·
  [Delaunator-sharp (C#, pour Voronoi)](https://github.com/nol1fe/delaunator-sharp) ·
  [NetTopologySuite (C#)](https://github.com/NetTopologySuite/NetTopologySuite) ·
  pour essayer vite des idées : [p5.js](https://p5js.org) et [Processing](https://processing.org).
- **FDM** : cellules et chemins de **2 mm et plus**. Plus le motif est fin, plus il y a de petits déplacements et de fils.
- **Changements** : 2 à 4 par couche. **Difficulté : difficile** (poser un motif 2D proprement sur une forme 3D est le plus dur).

### ★★★★ 9. Portrait pop art à partir d'une photo
- **Idée** : avec **ta propre photo** : la réduire à 3 à 5 couleurs vives (Mr Duss sait déjà regrouper les couleurs),
  ajouter de **gros contours noirs** et une **trame de points**, puis en faire une plaque ou 4 cases de couleurs différentes.
- **Outils libres pour transformer une image en zones de couleur** :
  [vtracer (MIT, image → dessin vectoriel en couleurs)](https://github.com/visioncortex/vtracer) ·
  [Potrace (GPL)](https://potrace.sourceforge.net/) · [Inkscape](https://inkscape.org/) (« vectoriser un bitmap ») ·
  [G'MIC](https://gmic.eu) (filtres trame et BD pour GIMP et Krita) · [colorplate](https://pypi.org/project/colorplate/) (image → plaque multicolore).
- **FDM** : sur plaque, très réaliste. Contours de **1 mm et plus** ; supprimer les zones de moins de 1 mm.
- **Changements** : peu (plaque). **Difficulté : moyenne à difficile.**

### ★★★★★ 10. Personnages style street art et ombrage « lumière de studio »
- **Personnages** : silhouettes simples à gros contours, traits de mouvement autour, couleurs plates. À dessiner soi-même :
  on garde le *style*, jamais les personnages d'un artiste connu. Difficile à générer automatiquement.
- **Ombrage lumière** : comme Prusa ColorMix Shading (clair en haut, sombre en bas), mais avec les mélanges de tes bobines.
  [Prusa ColorMix Shading](https://blog.prusa3d.com/introducing-the-colormix-shading-app-make-your-models-pop-with-realistic-lighting_136716/)
- **FDM** : l'ombrage marche bien avec des couches fines (plus long) ; les mélanges font des rayures sur les pentes douces.
- **Difficulté : très difficile.**

## Une note technique pour plus tard

Mr Duss se compile avec le compilateur C# fourni par Windows (.NET Framework 4.x). Ce compilateur comprend probablement
seulement un C# ancien (version 5). Les bibliothèques C# citées (FastNoiseLite, Clipper2, WaveFunctionCollapse…)
utilisent parfois une écriture plus récente : il faudra peut-être **adapter le code** ou s'en inspirer, plutôt que les copier telles quelles.
Vérifier aussi les licences : MIT et Boost sont compatibles avec Mr Duss (MIT) ; **GPL ne l'est pas** si on mélange le code (Potrace, Bed Fit Splitter).

Idée bonus : **[filamentcolors.xyz](https://filamentcolors.xyz)** est une grande base de couleurs de vraies bobines.
Elle pourrait aider Mr Duss à connaître la vraie couleur d'une bobine d'après sa marque et son nom.

---

## Toutes les sources (rappel)

**Full Spectrum et mélanges** :
[Ratdoux GitHub](https://github.com/ratdoux/OrcaSlicer-FullSpectrum) ·
[Wiki Snapmaker](https://wiki.snapmaker.com/en/snapmaker_orca/snapmaker_orca_full_spectrum) ·
[Snapmaker blog](https://www.snapmaker.com/blog/getting-started-with-full-spectrum-slicing/) ·
[3DPI Ratdoux chez Snapmaker](https://3dprintingindustry.com/news/snapmaker-brings-full-spectrum-developer-ratdoux-into-multicolor-3d-printing-software-push-251721/) ·
[Hackaday 1](https://hackaday.com/2026/03/17/fullspectrum-is-like-hueforge-for-3d-models-but-bring-your-toolchanger) ·
[Hackaday 2](https://hackaday.com/2026/04/15/a-look-at-full-spectrum-3d-printing/) ·
[Prusa ColorMix](https://blog.prusa3d.com/our-new-open-source-colormix-model-in-prusaslicer-and-easyprint_136079/) ·
[Tom's Hardware Prusa](https://www.tomshardware.com/3d-printing/prusa-research-goes-full-spectrum-in-anticipation-of-indx) ·
[Bambu mélange (All3DP)](https://all3dp.com/4/never-mind-the-x2d-new-bambu-studio-update-adds-filament-color-mixing-feature/) ·
[Creality](https://wiki.creality.com/en/sparkx/i8/CMYK-layered-color) ·
[OrcaSlicer 2.5](https://all3dp.com/4/orcaslicer-to-get-plug-ins-color-mixing-and-native-parametric-cad/) ·
[FullSpectrum-Studio](https://forum.bambulab.com/t/fullspectrum-studio-automatic-palette-reduction-for-hundreds-of-colors/253789)

**Coloriage automatique** :
[Meshy](https://www.meshy.ai/tutorials/multicolor-3d-printing-with-meshy) ·
[Bambu Studio 2.7](https://www.fabbaloo.com/news/new-bambustudio-feature-converts-textured-3d-models-into-automatically-painted-prints) ·
[SegviGen](https://arxiv.org/abs/2603.16869) ·
[Hunyuan3D-2](https://github.com/Tencent/Hunyuan3D-2) ·
[Demande « auto paint »](https://forum.bambulab.com/t/add-feature-for-auto-paint/251695)

**Images, plaques, découpe, texte** :
[Kromacut](https://github.com/vycdev/Kromacut) ·
[Chroma Canvas](https://all3dp.com/4/bambu-labs-chroma-canvas-software-now-beta-to-rival-hueforge/) ·
[Bed Fit Splitter](https://www.blendernation.com/2026/09/29/plan-your-3d-prints-with-bed-fit-splitter/) ·
[PrusaSlicer SVG](https://help.prusa3d.com/article/svg-embossing-tool_686167) ·
[MatterHackers Filament Paint Match](https://www.matterhackers.com/about/goop-filament-tool-beta)

**Art et outils** :
[vtracer](https://github.com/visioncortex/vtracer) · [FastNoiseLite](https://github.com/Auburn/FastNoiseLite) ·
[Clipper2](https://github.com/AngusJohnson/Clipper2) · [WaveFunctionCollapse](https://github.com/mxgmn/WaveFunctionCollapse) ·
[Google Fonts](https://fonts.google.com) · [U1 : temps de changement (Tom's Hardware)](https://www.tomshardware.com/uk/3d-printing/snapmaker-u1-review)
