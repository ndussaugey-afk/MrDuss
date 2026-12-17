# Mr Duss — journal des versions

Chaque modification du programme reçoit un numéro de version ici. Une copie de chaque version (sources + programme) est rangée dans
`I:\Monsieur Duss développement programme 2026 décembre\6 - Versions\`.
Rien n'est publié (GitHub, forums, réseaux) sans l'accord de Nicolas Dussaugey.

## v2.34 — 18/12/2026

- **Correction importante : Mr Duss v2.33 ne s'ouvrait plus.** Il se fermait tout seul au démarrage, que ce soit par le menu Démarrer ou par le clic droit sur un fichier .stl, .3mf ou une photo. La cause : le bouton « Peinture 3D couleur » de la v2.33 était créé sans action, et ça faisait planter la fenêtre. Corrigé, et vérifié en ouvrant un .stl, un .3mf, une photo et Mr Duss sans fichier.
- Le fichier à télécharger (MrDuss-Windows.zip, page « Releases » de GitHub) est remplacé par la v2.34.
- **Pour que ça ne se reproduise pas** : Compiler.ps1 lance maintenant Mr Duss après chaque compilation (fenêtre complète sur un petit cube, avec une image en sortie). Si Mr Duss ne s'ouvre pas, la compilation échoue : rien ne peut être installé ni publié. Vérifié : avec le bug de la v2.33, la compilation s'arrête sur « Mr Duss se ferme au démarrage » ; sans le bug, elle passe.
- Un bouton créé sans action ne peut plus faire planter Mr Duss.

## v2.33 — 17/12/2026

- **« Peinture 3D couleur » propose de nouveau de peindre l'objet** : quand un objet 3D est ouvert, le bouton ouvre un petit menu. En premier, « Peindre l'objet 3D au pinceau, avec les couleurs Full Spectrum » : le pinceau s'ouvre tout de suite, avec les couleurs de tes bobines et leurs mélanges Full Spectrum, et l'autocollant à poignées façon Inkscape. En second, « Faire une plaque peinte à partir d'une photo… » (l'ancienne fenêtre de choix de photo). Sans objet ouvert, le bouton va directement à la photo. Traduit en anglais, espagnol et chinois.
- Démo filmée : la vue 3D est plus éloignée (on voit l'objet entier), et la fin n'est plus coupée.
- **Lien de téléchargement** : https://github.com/ndussaugey-afk/MrDuss/releases/latest — MrDuss-Windows.zip (0,6 Mo), installation par double-clic sur « 1 - Installer Mr Duss », sans droits administrateur ; empreinte SHA-256 publiée. Lien ajouté en haut de la notice FR / EN / 中文 et dans la description YouTube.
- Notice FR / EN / 中文 : la nouvelle vidéo de démo du logiciel, la case Mr Duss et les dégradés avec les bobines choisies.

## v2.32 — 17/12/2026

- **Dégradés Full Spectrum avec les bobines de ton choix** : le bouton ouvre une petite fenêtre où tu coches les bobines à mélanger (celles que tu as, hors service exclues) et le nombre de bobines par dégradé : 2, 3, 4 ou plus, ou « toutes les bobines cochées ensemble ». Exemple : noir → marron → or → blanc en un seul dégradé de 4 bobines. Chaque palier reste un mélange Full Spectrum (100 %, 85/15, 70/30…). Le choix est retenu par machine. Avec une seule bobine, pas de dégradé (couleur unie). Traduit en anglais, espagnol et chinois.

## v2.31 — 17/12/2026

- **Case « Mr Duss » à part**, en haut à droite, juste au-dessus du nom du fichier : le petit logo rond, « Mr Duss » et « Fabriquer un monde en couleur » écrits comme avec du filament (couleurs de bobines, lignes de couches, reflet du fil). La phrase est traduite (anglais, espagnol, chinois) et se réduit si la colonne est étroite.
- **Démonstration filmée automatique** (pour les vidéos) : `MrDuss.exe --capture x.png modèle.3mf --demo <dossier>` pilote Mr Duss tout seul hors de l'écran (couleurs d'origine, proposition, dégradés Full Spectrum, bobines, langues, envoi au slicer), avec un curseur et des cadres de clic, et filme en 1920×1080 avec ffmpeg (variable MRDUSS_FFMPEG).

## v2.30 — 17/12/2026

- **Case en haut à droite** : un en-tête toujours visible avec le petit logo rond de Mr Duss et le titre « Fabriquer la vie en couleur » en dégradé de couleurs (traduit en anglais, espagnol et chinois). Le logo est intégré dans le programme.

## v2.29 — 17/12/2026

- **Traduction de presque toute l'interface** (anglais, espagnol, chinois) : la colonne de droite (couleurs avant le slicer, bobines, propositions, boutons), les bulles d'aide, le panneau Mr Duss, la barre du bas, et la fenêtre peinture 3D couleur / plaque d'image (taille, couches, relief, découpe, plateau). Les listes déroulantes s'affichent traduites, sans changer leur valeur pour le programme.
- **Badge « ! IMPORTANT » retiré** à côté de « Envoyer au slicer avec toutes les couleurs Full Spectrum ».
- **Ce bouton envoie maintenant toujours l'objet avec ses couleurs** au slicer de la machine choisie : sans proposition choisie, il prend les couleurs d'origine du fichier (3MF peint, plaque faite depuis une image) et les envoie. Un STL sans couleurs demande d'abord une proposition.
- **Panneau Mr Duss** : sans proposition de couleurs affichée, il dit clairement que tout est compté sur la bobine 1 (d'où une seule bobine, la noire).

## v2.28 — 17/12/2026

- **Anycubic Kobra Max** ajoutée à la liste des plateaux (400 × 400 mm), dans la peinture 3D couleur et la découpe à la taille du plateau. Elle est différente de la Kobra 3 Max (420 × 420 mm), déjà présente.

## v2.27 — 17/12/2026

- **Autres machines : lancer xTool Studio** : en bas à gauche, deux boutons « ▶ xTool M2 » et « ▶ xTool O1 Omni » ouvrent xTool Studio ; dans la fenêtre « Autres machines », « ▶ Lancer le logiciel de la machine ». Pour les machines xTool, le logiciel est trouvé tout seul s'il est installé.

## v2.26 — 17/12/2026

- **Langue / Language / Idioma / 语言** : menu déroulant 🌐 en haut à droite, avec Français, English, Español et 中文. Il traduit les boutons, les titres des cadres, les cases du coût, le stock de bobines, les autres machines, et les textes calculés du coût et de l'option spéciale. Le choix est gardé au prochain lancement. Les textes encore en français seront traduits au fur et à mesure.
- **Barre du haut qu'on fait défiler** (molette ou barre) quand la fenêtre est étroite ; le menu de langue reste toujours visible.
- **« Durée et coût estimés du plateau » regroupé dans « ★ Option Mr Duss commerciale »** : la case de droite disparaît ; le coût affiche la durée et le coût de chaque imprimante calculés par son slicer, et le bouton « Prix… » (prix du kWh, du kilo, puissance de chaque imprimante) est dans l'en-tête du coût.
- **Changer d'imprimante garde l'image d'origine** : Mr Duss repasse sur « Vraies couleurs voulues » ; le badge dit ce que les bobines de la nouvelle machine permettent et lesquelles remplacer.
- **Gamme Full Spectrum** : jusqu'à 100 teintes affichées (deux rangées de plus).

## v2.25 — 17/12/2026

- **Coût de l'impression en couleurs** : en vert ce qui va bien, en rouge ce qu'on peut améliorer pour gagner plus : prix de la bobine (au-delà de 20 €/kg), électricité (au-dessus du tarif réglementé 0,2001 €/kWh TTC, option Base, depuis le 1er août 2026), taux horaire (bas sous 15 €/h, ou temps non payé), nombre de changements de filament, marge (vente à perte ou marge faible, avec un prix conseillé), gain par heure.
- **Tableau façon Excel** sous le coût : prix de vente HT, TVA, prix TTC payé par le client, cotisations, matière et électricité, fournitures, rentabilité et part de ton temps, dans deux colonnes « avec TVA » et « sans TVA » (la colonne cochée est mise en avant, rentabilité en vert ou en rouge).

## v2.24 — 17/12/2026

- **Autres machines (édition Mr Duss)** : en bas à gauche, un bouton « ⚡ ✂ 🖨 Autres machines › ». Tu y enregistres tes machines laser, d'impression couleur ou de découpe (déjà prêtes : xTool M2, laser 426 × 320 mm et impression couleur environ 300 × 294 mm ; xTool O1 Omni, zone à saisir), avec leur zone de travail et leur logiciel (bouton « Trouver xTool Studio »).
- **Export à la taille de la machine** : vue 3D actuelle ou une image, en SVG à la taille exacte en mm (image couleur, contour de découpe rouge, traits du dessin pour la gravure en option) ou en PNG 300 ppp ; « Exporter et ouvrir dans le logiciel › » ouvre le fichier dans xTool Studio.

## v2.23 — 17/12/2026

- **Stock de bobines (RFID)** : à gauche, sous le coût, une pastille « ((•)) RFID » et le bouton « Stock de bobines › ». La fenêtre montre les bobines chargées dans l'imprimante choisie et ton stock réel, toutes marques (marque, nom, type, couleur, reste et total en grammes, barre de reste). « Mettre en bobine ▾ » charge une bobine du stock dans un emplacement : couleur, type et reste sont repris par Mr Duss.
- **Lecture / écriture RFID** avec un lecteur NFC USB (PC/SC, ex. ACR122U) : étiquettes NTAG215 / NTAG216 au format ouvert OpenSpool. Les étiquettes chiffrées (Bambu Lab, Creality) donnent leur numéro : la bobine est retenue sous ce numéro et reconnue ensuite.
- **Téléphone** : import d'un fichier CSV / JSON, « Coller le texte d'une étiquette », export CSV.
- **Coût de l'impression** : titre « ★ Option Mr Duss commerciale » ; quand les cases ne sont pas remplies, l'information dit de cliquer sur « Remplir ▾ » pour remplir tous les coûts et voir la rentabilité.

## v2.22 — 17/12/2026

- **Tour de purge toujours sur le plateau** : la place de la tour prévue par le projet modèle n'est gardée que si elle tient entièrement sur le plateau de l'imprimante choisie ; sinon Mr Duss la met sur la zone libre la plus proche. Corrige « Un chemin du G-code va au-delà de la limite du plateau » (Flashforge Creator 5 Pro : plateau 256 × 256 mm, tour placée à x = 271 mm). La place réservée suit la largeur de la tour (carré de 60 mm pour une tour de 60 mm).

## v2.21 — 17/12/2026

- **Coût de l'impression : ton temps en heures, minutes et secondes**, et en dessous **ton temps en jours** (1 jour = 7 h de travail). Tout s'additionne ; le résultat affiche ton temps en « h min s » et en jours de 7 h.

## v2.20 — 17/12/2026

- **Taille du logo au millimètre** : case « Taille du logo » à taper en mm (Entrée), boutons 2 cm / 5 cm / 10 cm, toujours synchronisés avec le curseur « Largeur » ; taille de départ plus raisonnable (8 cm au plus) au lieu d'un logo grand comme l'image.
- **Logo vraiment plaqué sur une plaque** (peinture 3D couleur, lithophanie, objet plat) : le mode « À plat (projeté droit) » est choisi d'office, le logo ne suit plus les bosses du relief.

## v2.19 — 17/12/2026

- **Nouveau cadre « ★ Option spéciale Mr Duss »**, sous les dimensions : durée d'impression, nombre de changements de tête / filament (exact après « Envoyer au slicer »), mètres et grammes de filament, nombre de couleurs avec une barre de couleurs (la part de chaque bobine), et pour chaque bobine utilisée le filament à prévoir (estimation d'après la surface de chaque couleur, purge non comptée).
- **Reste des bobines** : une case « g restants » par bobine (gardée jusqu'au changement de bobine) ; Mr Duss dit « ✓ assez » ou « ⚠ à changer (il manque ≈ … g) », et en bas s'il faudra changer une bobine pendant l'impression.

## v2.18 — 17/12/2026

- **Coût de l'impression** : sous TVA et taxe / cotisations, la ligne **« Prix TTC »** ; deux cases selon ton statut : **« Rentabilité avec TVA (TVA à déclarer) »** ou **« Rentabilité sans TVA (pas de TVA à déclarer) »** (sans TVA : pas de TVA sur la facture, mais les fournitures coûtent TTC). Le résultat montre les deux rentabilités, la case cochée est retenue (gardée pour la prochaine fois).
- **Changer d'imprimante garde l'image d'origine** : sur une imprimante sans mélange de couleurs, l'objet garde ses couleurs d'origine à l'écran (« Vraies couleurs voulues ») au lieu de passer aux bobines les plus proches (plus d'image toute verte) ; « Rendu estimé avec mes bobines » montre ce que donneront les bobines, et la pastille dit lesquelles charger.
- **Peinture 3D en gris** : un vrai dégradé de gris (seulement des teintes neutres, jamais de jaune). **En noir et blanc** : un vrai noir et un vrai blanc bien contrastés (Mr Duss dit s'il faut charger du noir ou du blanc).
- **Cadre de gauche (dimensions et coût)** : une barre comme une fenêtre — glisser pour le déplacer, « — » pour le réduire, « ▢ » pour le remettre ou l'agrandir.

## v2.17 — 17/12/2026

- **Peinture 3D couleur plus précise** : résolution haute / moyenne / basse (au lieu de « finesse »), mélange fin des couleurs coché d'office (la photo reste reconnaissable, plus de « carrés de Minecraft »), aperçu du rendu final, case « Voir la photo d'origine » pour comparer, 24 et 32 couleurs en plus.
- Tailles en **mm, cm ou m** ; découpe en **1 (sans coupe), 2, 4, 6, 8 ou 9 morceaux**.
- **Traits du dessin** (aucun / noirs / blancs), nombre de traits réglable, et traits en relief en haut de la plaque si tu veux.
- **Retoucher l'image** : détourage à main levée (« Garder la partie détourée », le reste devient blanc) ; rendu couleur / noir et blanc / sépia / teinte au choix (fenêtre de couleurs : bobines, gamme Full Spectrum, teintes classiques) ; nombre de couleurs jusqu'à toutes les teintes de la gamme Full Spectrum (45 avec 5 bobines) ; mélange fin des couleurs.
- **Contours = traits façon dessin vectoriel (SVG)**, pas le cadre de l'image : réglage « Traits » (1 = les traits principaux et le contour du sujet, puis de plus en plus) et « Épaisseur trait » à part (fin à épais, ex. une ou deux couches pour un t-shirt).
- **Pastille des bobines** sur chaque proposition : vert = toutes en place, jaune = seulement certaines (la bulle dit lesquelles sont en place, lesquelles charger et à la place de quelle bobine), rouge = pas en place.
- **Affichage des couleurs** encadré avec pictogramme : « Rendu estimé avec mes bobines » ou « Vraies couleurs voulues ».

## v2.16 — 17/12/2026
- Case Coût : cases **TVA** (%) et **Taxe / cotisations** (% du prix HT), retenues ; lignes TVA, **prix de vente TTC**,
  taxe et **« Ce que tu gagnes réellement »** (prix HT − matière − électricité − fournitures − autres frais − taxe ;
  la TVA est reversée, ce n'est pas un gain), avec la part de ton temps et le gain par heure.
- Bouton « Bobines… » → gros bouton **« Synchronisation des bobines et choix »** (pictogramme bobine), à côté des pastilles.
- « HueForge » (nom d'un logiciel, donc une marque) devient **« Peinture 3D couleur »** : bouton, fenêtre « Plaque image »,
  clic droit des images (« … : peinture 3D couleur / lithophanie ») et doc FR / EN / 中文 ; le crédit « Inspiration : HueForge » reste.

## v2.15 — 17/12/2026
- « Couleur définie logiquement » remonte sous « Couleurs d'origine », entre « Couleurs d'origine » et « Couleur unique »,
  avec son pictogramme (ampoule) ; bouton raccourci en « Couleur logique » (le nom complet est dans l'info-bulle).
- **Nouveau bouton « Couleurs proches »** (pictogramme gamme) : chaque couleur du modèle (HueForge, lithophanie, 3MF peint)
  ou de l'image de référence → la plus proche avec les bobines, seules ou en Full Spectrum, avec l'écart
  (très proche / proche / éloignée) ; la bobine à changer pour ce modèle, et ce qui manque à toute la gamme ;
  « Appliquer ces couleurs au modèle » et « Gamme Full Spectrum… ».

## v2.14 — 17/12/2026
- **Précision de la peinture et des logos** : les grands triangles sont redécoupés là où il faut (MeshModel.RefinedTo :
  arêtes trop longues coupées en leur milieu, maillage fermé gardé, volume identique).
  - en peinture : une fois par modèle, arêtes ≤ Diag/250 (1,5 million de triangles au plus) ;
  - autocollant / logo : autour du point cliqué, ≈ 100 triangles sur la largeur (essai damier : 61 → 243, 0,8 s).
- **Nouvelle disposition** : dimensions (mm, cm, m) et « Coût de l'impression » en haut à gauche, par-dessus la vue ;
  à droite seulement le nom du fichier, le format et la taille : « Couleurs avant le slicer » remonte.
- Case Coût : bouton « Masquer ▴ / Remplir ▾ » pour cacher ou montrer les cases à remplir (retenu).

## v2.13 — 17/12/2026
- Case Coût : « Prix d'achat HT » devient « Prix divers fournitures HT ».
- **Bouton « Notes »** à côté du titre « Coût de l'impression » : plusieurs notes libres, enregistrées toutes seules
  dans Documents\Mr Duss - notes ; « Supprimer » range la note dans « Corbeille » (rien n'est effacé).
- Le bouton de peinture s'appelle « Peinture artistique : peignez vous-même » (pendant la peinture : « Peinture artistique (clique pour finir) »).

## v2.12 — 17/12/2026
- **Case « Coût de l'impression »** sous la case du fichier : temps, mètres et grammes pour la machine choisie (se met à jour quand on change de machine ;
  calculés par le slicer après l'envoi, sinon estimation rapide d'après le volume), autres machines déjà calculées pour comparer.
  Champs : prix et poids de la bobine, électricité, ton temps et taux horaire, prix d'achat HT, autres frais HT, prix de vente HT.
  Résultat : prix de revient (chargé) HT, marge, % du prix de revient, taux de marque, gain par heure, prix TTC si TVA. Réglages gardés.

## v2.11 — 17/12/2026
- **Couleur définie logiquement, plus logique** :
  - avec une clé API Claude (celle de la personne qui utilise Mr Duss), Claude regarde l'objet avec le nom donné
    et propose ses vraies couleurs zone par zone (peau ou fourrure, yeux, tenue, chaussures…), faites ensuite avec les bobines ;
  - sans clé : Mr Duss cherche une image (gardée, posée à côté du modèle en JPEG/PNG, sinon Wikipédia d'après le nom)
    et s'en sert pour les couleurs.

## v2.10.1 — 17/12/2026
- Clic droit renommé « Mr Duss dégradé complet FDM intégré au slicer » (sur les STL et 3MF) et « Mr Duss dégradé complet FDM intégré au slicer : peinture 3D couleur / lithophanie » (sur les images).
  Pas de « Full Spectrum » dans le nom. Doc mise à jour (FR, EN, 中文).

## v2.10 — 17/12/2026
- **Clic droit renommé « Mr Duss multicolore »**, avec le logo de Mr Duss devant : « Mr Duss multicolore : voir en 3D » sur les STL et 3MF,
  et nouveau sur les images (JPG, PNG, WebP, BMP) : « Mr Duss multicolore : peinture 3D couleur / lithophanie » (ouvre la plaque image).
  Le désinstalleur retire aussi l'entrée des images.
- Doc traduite en anglais et en chinois : README, DÉMO, textes forum/Reddit/YouTube, messages aux marques.

## v2.9 — 17/12/2026
- **Pinceau et crayon plus précis** : un trait reste continu même quand la souris va vite (avant : 8 touches au plus,
  d'où des pointillés) ; un point touché trop loin du précédent (bord de l'objet, pièce derrière, fond) est ignoré au lieu
  de faire une tache ailleurs ; le pinceau ne traverse plus une paroi fine ni ne passe derrière un bord.
- Doc : le clic droit « Voir en 3D (Mr Duss) » (README et DEMO).

## v2.8 — 17/12/2026
- **Dimensions en mm, cm ou m** au choix (sous les infos du fichier), retenu pour la prochaine fois ;
  l'autre unité est rappelée entre parenthèses (ex. « 189,89 × 204,68 × 200 mm (19 × 20,5 × 20 cm) »).

## v2.7 — 17/12/2026
- **Logo sur l'objet** : nouveau bouton (et « Logo… » dans Pinceau › Autocollant). On choisit une image ; elle se pose
  en couleurs (2 à 8 couleurs gardées, chacune devient une bobine ou un mélange Full Spectrum) ou d'une seule couleur.
  Fond blanc ou transparent ignoré ; ensuite cadre à poignées, pinceau et relief comme pour l'autocollant.
- Texte et logo : la couleur se choisit parmi les bobines **et toute la gamme Full Spectrum** (mélanges de ses bobines).

## v2.6 — 17/12/2026 (dans le zip v2.7)
- Art libre : 4 styles d'**art moderne** en plus : pop et néon (bandes horizontales vives, peu coûteuses), glitch,
  façon Mondrian (traits noirs, cases blanches / rouges / bleues / jaunes), pois et trame (pois plus gros vers le haut).

## v2.5 — 17/12/2026
- Fenêtre « Gamme Full Spectrum » : le bouton devient **« ★ Proposer ces couleurs pour ce modèle (et les mettre à droite) »**.
  Toutes les teintes de la gamme arrivent dans le panneau de droite de Mr Duss (cadre rouge « ★ Ta gamme Full Spectrum »)
  et dans le pinceau (groupe « ★ Gamme Full Spectrum ») : un clic sur une teinte, et on peint avec ce mélange.
  Les mises en couleur avec ces teintes sont toujours proposées.

## v2.4 — 17/12/2026
- Nouvelle case **« Couleur définie logiquement »** (icône ampoule) : on confirme ce qu'est l'objet, puis des propositions logiques
  d'après le nom (« mushroom » = champignon), la forme (là où l'objet s'élargit : chapeau, toit, feuillage / pied, tronc, murs),
  les petits détails (porte, fenêtres), le socle (herbe) et les couleurs de l'image de référence si elle est chargée.
  Champignons (amanite, cèpe, girolle, bleu féerique, violet magique), maison-champignon, arbre, arbre d'automne, tronc coupé.

## v2.3.1 — 17/12/2026
- Vidéo de démo **sous-titrée** : 4 pistes (anglais affiché d'office, français, espagnol, chinois) et les fichiers .srt
  dans « Sous-titres video » (noms prêts pour Facebook : .en_US, .fr_FR, .es_ES, .zh_CN).
- Textes traduits en anglais et en chinois : publication Facebook et fiche « Le plus important ».

## v2.3 — 17/12/2026
- **Relief (embosser)** : dans Pinceau › Autocollant, réglette « Relief » (0,4 à 3 mm) et bouton « Mettre en relief (embosser) ».
  Le texte ou l'image posé ressort vraiment de l'objet, dans ses couleurs ; un nouveau 3MF est créé dans
  Documents › Mr Duss - reliefs et s'ouvre (le fichier d'origine n'est pas modifié). Idéal sur une face plate.
- Documentation : IA utilisée citée — Claude (Anthropic), avec un peu de Gemini (Google).

## v2.2 — 17/12/2026
- Fenêtre « Plaque image » (HueForge, lithophanie) : le **plateau se règle tout seul** d'après l'imprimante choisie
  (taille lue dans son profil de slicer, sinon taille officielle du fabricant), avec une confirmation verte
  « ✓ Plateau réglé tout seul pour ta … : 270 × 270 mm ».

## v2.1 — 17/12/2026
- **Texte sur l'objet** : nouveau bouton (et « Texte… » dans Pinceau › Autocollant). On tape le texte (« I love you »…),
  on choisit la police (toutes celles de Windows), gras, italique et la couleur parmi ses bobines, avec un aperçu ;
  le texte se pose en couleur sur l'objet et s'ajuste avec le cadre à poignées.

## v2.0 — 17/12/2026
- **Autocollant (image ou logo sur l'objet) : cadre à poignées, façon Inkscape**, directement dans la vue 3D.
  Glisser le cadre (ou la pastille ✥) déplace l'image en la gardant collée à la surface ; les coins orange l'agrandissent ou la rétrécissent ;
  la poignée bleue ↻ la tourne (elle se cale toute seule à 0°, 90°, 180°…).

## v1.9.1 — 17/12/2026 (documentation)
- README : nouvelle section « ⭐ Le plus important : toute la gamme Full Spectrum dans le slicer »
  (bouton rouge, puis bouton vert ; pinceau du slicer avec toutes les couleurs ; placage d'images encore à améliorer).
- Sur I: : « LE PLUS IMPORTANT - la gamme Full Spectrum dans le slicer.txt ».

## v1.9 — 17/12/2026
- **Couleur unique** corrigée : tout l'objet d'une seule couleur, de la tête aux pieds (tout noir, tout rouge, tout bleu, tout jaune…,
  puis les teintes mélangées de la gamme Full Spectrum), sans trait noir à la base.

## v1.8 — 17/12/2026
- Les cases de la colonne de droite sont entourées d'un **filament FDM déroulé**, chacune sa couleur
  (cyan : le fichier ; bleu : machine et bobines ; orange : propositions ; rose : palette et liste), avec une petite icône d'où part le fil
  et une boucle libre en bas.
- La case **durée et coût par imprimante** (prix…) remonte juste sous la machine, dans un cadre **vert**.
- « Couleurs max par proposition » devient « Couleurs max » (la place manquait).

## v1.7 — 17/12/2026
- Fenêtre « Gamme Full Spectrum » : le premier bouton en bas à gauche (palette / objet peint + palette dans le slicer) est **en vert**,
  avec l'icône de la buse ; au passage de la souris : « Envoyer toutes les couleurs au slicer ».

## v1.6 — 17/12/2026
- Bouton **« Gamme Full Spectrum »** plus grand, sur toute la largeur, entouré de rouge, avec la ligne « couleurs à transférer au slicer »
  et une bulle d'aide simple : c'est la gamme de couleurs qu'on importe dans le slicer.
- Après « 30 dégradés », « Art libre » ou « Couleur unique » : la page descend toute seule jusqu'aux propositions, et un message le dit (▼).
- Nouveau bouton **« Tout remettre à zéro »** (à côté d'Annuler / Rétablir) : arrête les calculs, vide les propositions,
  remet les couleurs d'origine et rend tous les boutons utilisables.

## v1.5 — 17/12/2026
- Vidéo de démo refaite avec une voix naturelle (voix « Henri » de Microsoft) ; elle dit bien « Monsieur Duss ».

## v1.4 — 17/12/2026
- Gros bouton orange **« Envoyer au slicer avec toutes les couleurs Full Spectrum »** marqué « ! IMPORTANT », au-dessus des propositions :
  l'objet peint part dans le slicer avec les bobines, les mélanges et toute la palette Full Spectrum.
- Le bouton d'export de la fenêtre « Gamme Full Spectrum » reste en place, avec une étoile ★.

## v1.3 — 17/12/2026
- 4 façons de colorer, chacune avec son icône : **logique** (Proposer des couleurs), **30 dégradés** (artistique),
  **Art libre** (teintes mélangées dans tous les sens : bandes, vagues, damier, rayons, taches, spirale),
  **Couleur unique** (une bobine pure par zone, deux zones voisines de couleurs différentes).

## v1.2 — 17/12/2026
- Boutons **HueForge** et **Lithophanie** dans la fenêtre principale : on choisit la photo, la fenêtre « Plaque image » s'ouvre déjà réglée.
- Petites icônes « en filament » sur les boutons, dans la fenêtre « Plaque image » et dans la barre de titre de chaque fenêtre.

## v1.1 — 16-17/12/2026
- Anycubic Slicer Next : les couleurs Full Spectrum s'ajoutent de nouveau comme filaments supplémentaires
  (Mr Duss ne relit plus les mélanges comme si c'étaient des bobines).
- Remerciements à Radu « Ratdoux » (Full Spectrum) et aux pionniers ; vidéo, image Facebook et textes pour les forums.

## v1.0 — décembre 2026 (environ un mois et demi de travail)
- Visionneuse 3D (STL, 3MF, SVG), propositions de couleurs avec ou sans IA, mélanges Full Spectrum, 30 dégradés,
  pinceaux, calque photo, image sur l'objet (autocollant), plaques HueForge et lithophanie, découpe avec tenons,
  plateaux de chaque imprimante, envoi aux slicers (Snapmaker Orca, Anycubic Slicer Next, Flash Studio, OrcaSlicer…),
  reconnaissance des objets, annuler / rétablir.
