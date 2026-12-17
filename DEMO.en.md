# Demo: from the 3D model to Full Spectrum in the slicer

🌍 **[Français](DEMO.md)** · **[中文](DEMO.zh.md)**

Example: a Christmas tree printed on a **Snapmaker U1** loaded with only 4 spools: **black, blue, red and yellow**.
No spool is green or brown: those colours come from **Full Spectrum**.

## 0. Open the model

In Windows File Explorer: **right-click the "Sapin de Noël" (Christmas tree) file › "Mr Duss dégradé complet FDM intégré au slicer"** (Windows 11: "Show more options" if needed). Mr Duss opens straight away with the tree.
On an image (JPEG, PNG…), the right-click offers "Mr Duss dégradé complet FDM intégré au slicer : peinture 3D couleur / lithophanie".

## 1. Mr Duss proposes the colours

The file is called "Sapin de Noël": Mr Duss recognises a fir tree. From the shape, it finds the **trunk** (the narrow part at the bottom), the **foliage** and the **top**. It then proposes "Sapin de Noël": green foliage, brown trunk, golden top.

It then reads the spools loaded in the machine and works out, for each colour, the mix that comes closest:

| Wanted colour | Full Spectrum mix worked out by Mr Duss |
|---|---|
| Fir green | 60 % blue + 40 % yellow |
| Trunk brown | 40 % black + 40 % red + 20 % yellow |
| Gold | 85 % yellow + 15 % red |

![Mr Duss's proposal](demo/1-mr-duss-proposition.png)

## 2. Sending to Snapmaker Orca

One click sends a **project ready to slice**:
- the machine's 4 spools;
- the mixes, in the "Color Mixing" section;
- the model painted with these mixes;
- a second plate, "Palette", with a sample of each shade.

![Project opened in Snapmaker Orca](demo/2-snapmaker-orca-preparer.png)

## 3. Full Spectrum appears when slicing

In the preview, the slicer alternates the spools from one layer to the next. Blue and yellow give the green of the tree; yellow gives the golden edge. From a distance, the eye mixes the thin layers (0.1 mm).

On this test: about 14 h of printing, 151 g of filament and 987 filament changes.

![Sliced preview: alternating layers](demo/3-snapmaker-orca-apercu.png)

## In short

1. Open an STL or a 3MF in Mr Duss.
2. Choose a proposal, or paint by hand.
3. "Send to the slicer": the machine, its spools and the mixes are already set.
4. Slice, check the preview, print.

All of this works offline, without AI.
