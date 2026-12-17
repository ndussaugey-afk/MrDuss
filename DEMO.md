# Démo : du modèle 3D au Full Spectrum dans le slicer

🌍 **[English](DEMO.en.md)** · **[中文](DEMO.zh.md)**

Exemple : un sapin de Noël imprimé sur une **Snapmaker U1** chargée de 4 bobines seulement : **noir, bleu, rouge et jaune**.
Aucune bobine n'est verte ni marron : ces couleurs viennent du **Full Spectrum**.

## 0. Ouvrir le modèle

Dans l'Explorateur Windows : **clic droit sur le fichier « Sapin de Noël » › « Mr Duss dégradé complet FDM intégré au slicer »** (Windows 11 : « Afficher plus d'options » si besoin). Mr Duss s'ouvre aussitôt avec le sapin.
Sur une image (JPEG, PNG…), le clic droit propose « Mr Duss dégradé complet FDM intégré au slicer : peinture 3D couleur / lithophanie ».

## 1. Mr Duss propose les couleurs

Le fichier s'appelle « Sapin de Noël » : Mr Duss reconnaît un sapin. Il repère par la forme le **tronc** (la partie étroite en bas), le **feuillage** et le **sommet**. Il propose alors « Sapin de Noël » : feuillage vert, tronc brun, sommet doré.

Il lit ensuite les bobines chargées dans la machine et calcule pour chaque couleur le mélange qui s'en approche le plus :

| Couleur voulue | Mélange Full Spectrum calculé par Mr Duss |
|---|---|
| Vert sapin | 60 % bleu + 40 % jaune |
| Brun tronc | 40 % noir + 40 % rouge + 20 % jaune |
| Or | 85 % jaune + 15 % rouge |

![Proposition de Mr Duss](demo/1-mr-duss-proposition.png)

## 2. Envoi à Snapmaker Orca

Un clic envoie un **projet prêt à trancher** :
- les 4 bobines de la machine ;
- les mélanges, dans la section « Color Mixing » ;
- le modèle peint avec ces mélanges ;
- un deuxième plateau, « Palette », avec un échantillon de chaque teinte.

![Projet ouvert dans Snapmaker Orca](demo/2-snapmaker-orca-preparer.png)

## 3. Le Full Spectrum apparaît au découpage

Dans l'aperçu, le slicer alterne les bobines d'une couche à l'autre. Le bleu et le jaune donnent le vert du sapin ; le jaune donne le bord doré. À distance, l'œil mélange les couches fines (0,1 mm).

Sur ce test : environ 14 h d'impression, 151 g de filament et 987 changements de filament.

![Aperçu découpé : couches alternées](demo/3-snapmaker-orca-apercu.png)

## En résumé

1. Ouvrir un STL ou un 3MF dans Mr Duss.
2. Choisir une proposition, ou peindre à la main.
3. « Envoyer au slicer » : la machine, ses bobines et les mélanges sont déjà réglés.
4. Découper, vérifier l'aperçu, imprimer.

Tout cela fonctionne hors ligne, sans IA.
