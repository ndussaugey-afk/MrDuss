# Mr Duss

3D viewer and colour proposer for multicolour 3D printing, on Windows.

Published by **Nicolas Dussaugey**. Contact: mrduss.virtuel@gmail.com

🌍 **[Français](README.md)** · **[中文](README.zh.md)**

⬇️ **[Download and install Mr Duss for Windows](https://github.com/ndussaugey-afk/MrDuss/releases/latest)** — free, 0.6 MB: extract the zip, then double-click “1 - Installer Mr Duss”. No administrator rights needed.

🎬 **[The software demo video](Mr%20Duss%20-%20demo%20du%20logiciel.mp4)** (subtitles: English, French, Spanish, Chinese) · 🎞️ **[The presentation video](Mr%20Duss%20-%20demo%20video.mp4)** ([on YouTube](https://youtu.be/ACCBCzna3cI)) · 📖 **[The comic](demo/Mr%20Duss%20-%20BD%20le%20secret%20du%20multicolore.png)** · ▶️ **[The animated demo](Mr%20Duss%20-%20demo%20(double-clic).html)** · 🌍 **[Summaries FR / EN / 中文](RESUMES.md)** · 🎨 **[One-page presentation](Mr%20Duss%20-%20presentation.html)** · 👉 **[See the demo: from the 3D model to Full Spectrum in the slicer](DEMO.en.md)**

## ⭐ Most important: the whole Full Spectrum range in the slicer

1. In Monsieur Duss, choose your machine and your spools, then a colour proposal for your object.
2. Press the big **red "Gamme Full Spectrum"** (Full Spectrum range) button: the colour range of your spools appears, with its swatches.
3. Bottom left, press the **green** button ("Send all the colours to the slicer").
   It imports **both the coloured object and the whole Full Spectrum range** into the slicer you chose
   (Snapmaker Orca, Anycubic Slicer Next, Flash Studio, OrcaSlicer…).
4. In the slicer, the range appears as extra filaments, and the colours are already applied to the 3D object.
   3MF is best for colour; STL works too, since Monsieur Duss does the colouring.
5. In the slicer, take the **brush**: you no longer have just 4 colours, but **every colour of the range**,
   to paint, draw and write. Very handy!
6. You can also do it **just before, in Monsieur Duss**: the brush section lets you paint, draw and write.

The same sending also exists in the main window: the orange button "Send to the slicer with all the Full Spectrum colours".

> 🚧 **Monsieur Duss is still in development.**
>
> What doesn't work as well as I'd like yet: placing images on objects.
> In the photo option of Monsieur Duss ("Trace a photo"), you can apply a photo to the object,
> but it isn't the photo itself that is applied: it's **the photo's colours** that are laid on the object.
> To place the image itself (a logo, a pattern), there is the **Sticker mode** (Brush › Sticker):
> the **image is placed directly on the 3D product**. A frame with handles, like in Inkscape, lets you move it
> (it stays stuck to the surface), enlarge it by the corners and rotate it.
> I'm making progress day by day.
>
> **Thank you, makers. I hope you'll like it. Let's make things together!** — Monsieur Duss
>
> *AI used: Claude (Anthropic), with a little Gemini (Google).*

## What Mr Duss does

- **View STL and 3MF models**: double-click, right-click "Mr Duss dégradé complet FDM intégré au slicer", thumbnails in File Explorer.
- **Logical colour proposals** depending on the object:
  - character or bust: skin, hair, eyes (white and iris), lips, clothes, base;
  - fir tree: trunk and foliage;
  - car: body, windows, tyres, rims;
  - building, animal, flower, relief plate…
- **Full Spectrum**: shades obtained by mixing the loaded spools, for each printer.
- **Closest colours**: each colour of the model (3D colour painting, lithophane, painted 3MF) or of the reference image, next to the closest one your spools can give, alone or mixed in Full Spectrum; Mr Duss also tells you which spool to change to get closer.
- **More precise 3D colour painting**: high / medium / low resolution, fine colour blending (the photo stays recognisable), final-result preview, original photo to compare, up to 32 colours, sizes in mm, cm or m, 1, 2, 4, 6, 8 or 9 pieces, and black or white drawing lines (raised if you like).
- **Retouch the image**: freehand cut-out, colour / black and white / sepia / tint of your choice, up to every shade of your Full Spectrum range, lines like a vector drawing (from a few lines to many) with a separate line thickness (e.g. for a t-shirt).
- **Spools in place** on each proposal: green = all loaded, yellow = only some (which to load, and in place of which spool), red = not loaded. Framed choice: estimated result with my spools, or the true wanted colours.
- **★ Mr Duss special option**: print time, head changes, number of colours with a colour bar, filament needed for each spool, what is left on it, and whether a spool will have to be changed during the print.
- **Logo at the right size**: type the logo width in mm or pick 2, 5 or 10 cm in one click; on a plate, the logo is projected flat, neatly applied.
- **Language**: 🌐 menu Français / English / Español / 中文 at the top right, kept for next launch.
- **Other machines**: one-click launch of xTool Studio (xTool M2, xTool O1 Omni); export to laser and colour printers (xTool M2, xTool O1 Omni…) at the exact machine size, as SVG (image, cut outline, engraving lines) or 300 dpi PNG; save your machines.
- **RFID spool stock**: real stock of every brand (grams left), tags read and written with a USB NFC reader (OpenSpool format), import from your phone (CSV / JSON), loaded into the printer in one click.
- **Cost with or without VAT** ("Mr Duss commercial option"): green for what is fine, red for what to improve (spool, electricity, hourly rate, margin); table with price excl. VAT / VAT / incl. VAT / contributions / profit; your time in hours, minutes, seconds and days; price including VAT, and profit with VAT (to declare) or without VAT (not declared), depending on your status. The "dimensions and cost" box can be moved, minimised and enlarged like a window.
- **Change printer without losing the image**: the prime tower is always placed on the chosen printer's bed; on a printer without colour mixing, the object keeps its original colours on screen; the badge says which spools to load. 3D painting in grey = a true grey gradient, in black and white = true black and white.
- **Precision**: when painting, large triangles are split automatically (same shape); a logo is placed with about 100 triangles across its width: clean edges, no more staircase.
- **Artistic painting (paint it yourself)**: brush, pencil, charcoal, blending and airbrush, in several sizes; Ctrl+Z to undo.
- **Images** (JPEG, PNG, SVG, RAW, HEIC, WebP…):
  - image retouching;
  - sticker placed on the object, flat or following the shape;
  - coloured relief plate ("Peinture 3D couleur", 3D colour painting), with adjustable layer height.
- **Cutting**: resize an STL, a 3MF or a plate and cut it into pieces (2 to 9, or to fit the print bed). The cuts are closed and the colours kept.
- **It recognises almost anything**, from the shape or the file name: animals (striped zebra with hooves, black panther, horse, dog, cat…), about 80 everyday objects. Otherwise it looks for an image (on the PC or on Wikipedia) or asks you "What is it?".
- **Mr Duss box**: top right, the small logo and “Making a world in colour”, written as if with filament.
- **30 Full Spectrum gradients, with the spools you choose**: tick your spools and the number of spools per gradient (2, 3, 4 or more, or all together); flat, waves, zigzag, spiral, diagonal, chevrons…
- **Free art and modern art**: bands, waves, checkerboard, rays, spots, spiral; pop and neon, glitch, Mondrian style, dots and halftone.
- **Logically defined colour**: from the name, the shape (cap, roof, foliage, trunk), the small details and the photo.
- **Text, logo and relief**: coloured text (any font, bold, italic), logo in colour or in a single colour, placed with a frame with handles; relief (embossing) from 0.4 to 3 mm. Colours can be picked from the whole Full Spectrum range.
- **Dimensions** in mm, cm or m.
- **Print cost**: time, metres and grams of filament for the chosen machine (computed by its slicer after sending, otherwise estimated from the volume); spool price, electricity, your time, miscellaneous supplies and selling price excl. VAT: cost price, margin, markup, profit per hour, VAT, tax / contributions, selling price incl. VAT and what you really earn. "Notes" button: your notes, saved automatically (Documents\Mr Duss - notes).
- **Image plate of your choice**: 3D colour painting in colour, grey or black and white; lithophane in black and white or in colour; or an image placed on the 3D object. Buttons for real print beds: Snapmaker U1 270 mm, Flashforge Creator 5 256 mm, Creality K2 Plus 350 mm, Kobra 3 Max 420 mm, Kobra 4 260 mm. The bed is set automatically from the chosen printer.
- **Sending to the slicer** (Snapmaker Orca, Anycubic Slicer Next, OrcaSlicer…), with a time estimate per printer. All colours (original, chosen, painted or drawn) are sent as Full Spectrum mixes of your spools.

## Offline, without AI

Everything works without the Internet and without artificial intelligence.

As an option, the "Reconnaissance de l'objet par Claude (IA)" (object recognition by Claude) box asks Claude for proposals.

**Everyone uses their own API key.** No key is supplied with Mr Duss, and none is written in the code.
- To use the AI, each person enters **their own** Anthropic key: Start menu › "Mr Duss - clé API Claude".
- Requests are billed to that person's account, not the author's.
- The key stays on their PC (`%APPDATA%\MrDuss\cle-api.txt`, or the `ANTHROPIC_API_KEY` variable). Never share it and never add it to the repository.
- Without a key, Mr Duss stays free and complete; only that box is inactive.

## Install

Windows 10 or 11. Nothing else to install: the C# compiler comes with Windows (.NET Framework 4.x).

```powershell
powershell -ExecutionPolicy Bypass -File .\Compiler.ps1
powershell -ExecutionPolicy Bypass -File .\Installer.ps1
```

### Opening a file with Mr Duss: the right-click

After installing, in Windows File Explorer: **right-click the file › "Mr Duss dégradé complet FDM intégré au slicer"** (meaning "full FDM gradient built into the slicer": view in 3D; the Mr Duss logo is in front).
On Windows 11, if the menu is short, first go through "Show more options". Mr Duss opens straight away with the object.

- On **STL and 3MF** 3D models: "Mr Duss dégradé complet FDM intégré au slicer".
- For an **image** (JPEG, PNG, WebP, BMP…) to turn into a **3D colour painting or lithophane**: right-click › "Mr Duss dégradé complet FDM intégré au slicer : peinture 3D couleur / lithophanie",
  or drag the image into the Mr Duss window. The "Plaque image" window opens.

To uninstall:

```powershell
powershell -ExecutionPolicy Bypass -File .\Desinstaller.ps1
```

## Contents

| File | Role |
|---|---|
| `src/` | C# source code (WPF) |
| `Compiler.ps1` | Builds `bin\MrDuss.exe` and the thumbnail module |
| `Installer.ps1` | Installs for the current user, without administrator rights |
| `Desinstaller.ps1` | Removes Mr Duss |
| `Tester-Miniature.ps1` | Regenerates a file's thumbnail, for checking |

## A word from Mr Duss

Makers: these are my ideas, helped by an AI, but truly mine, at every step, over whole nights. Two months ago, I had none of these machines. I don't know if a tool like this already exists, and there are still things to do, obviously. I'm giving it to you: I hope it will be useful.

**In full transparency**: Mr Duss was developed and tested only on my machines (2 Snapmaker U1, Anycubic Kobra 3 Max, Kobra 3 Max V2 and Kobra 4, Creality K2 Plus Combo, Flashforge Creator 5 Pro). Not on a Bambu Lab, nor on other brands. All these machines, xTool's Omni One included, I bought with my own money: no sponsor, no ads, and it's free.

Coming soon, hopefully: reviews, machine comparisons and tips from Mr Duss (my little virtual character) or from Nico. Next job: my own creations (paintings, engraving, multi-material printing), to pay back my machines. Passion is still passion.

Mr Duss wishes you happy holidays! 🎄 Contact: mrduss.virtuel@gmail.com

## Thanks to those who invented it all

Mr Duss would be nothing without **Full Spectrum**. A big thank-you to **Radu "Ratdoux"**, who created it. He first shared a modified version of Snapmaker Orca with everyone ([OrcaSlicer-FullSpectrum](https://github.com/ratdoux/OrcaSlicer-FullSpectrum)). Snapmaker then hired him, in May 2026, to integrate it into Snapmaker Orca.

Thanks also to those who made the discoveries before him:
- the community member who first showed an almost full-colour print on the U1, with three filaments, by alternating layers;
- the creators of HueForge, for images in colour layers;
- the OrcaSlicer, Bambu Studio, PrusaSlicer and Slic3r teams;
- and long before, the pointillist painters and four-colour printing, which showed that the eye mixes small dots of colour.

I'm only adding to it, to find practical things: for me, and for you if you're interested. — Nicolas Dussaugey, Mr Duss

## Ideas and acknowledgements

**The ideas behind Mr Duss are those of Nicolas Dussaugey (Mr Duss).** They came from a month of using several multicolour printers, several slicers and Full Spectrum.

AI used: **Claude** (Anthropic), via Claude Code, which wrote the code for Mr Duss — with a little **Gemini** (Google). The code relies on public formats and methods. Thanks to their authors:

- **File formats**:
  - the 3MF Consortium: the 3MF format and its colours (*basematerials*);
  - the STL format, by 3D Systems.
- **Slicers**: OrcaSlicer and its derivatives (Snapmaker Orca, Anycubic Slicer Next, Orca-Flashforge), descended from Bambu Studio, PrusaSlicer and Slic3r. Mr Duss reads and writes their project and profile formats.
- **Printers**: Snapmaker (Full Spectrum, U1), Anycubic, Creality and Flashforge, for their machines. Printer status is read only, through Klipper's Moonraker interface when the machine uses it.
- **Inspiration**: HueForge, for the idea of plates in colour layers.
- **Classic methods**:
  - colours: CIE L\*a\*b\* colour space and ΔE differences; k-means colour clustering;
  - geometry: Dijkstra shortest paths, Rodrigues rotation, ear-clipping triangulation;
  - face: classic drawing proportions.
- **Historical reference**: the Neues Museum in Berlin, for the colours of the bust of Nefertiti.
- **Microsoft**: Windows, WPF, .NET Framework, File Explorer thumbnails and image decoders (WIC, for RAW).

The brand names mentioned belong to their owners. Mr Duss is not affiliated with any of them.

## Licence

MIT: see [LICENSE](LICENSE).

---

🟦🟩🟨🟧🟥 **Mr Duss: seeing the world in colour, one layer at a time.** Come and discover the wonderful and fabulous world of Mr Duss. Pretentious? You decide whether it's wonderful… Anyway, it's a world of passion, patience, fun and creation. Barely a month and a half… and this is only the beginning.
