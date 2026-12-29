[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE.md)

# Hull Shaper

A [From The Depths](https://store.steampowered.com/app/268650/From_The_Depths/) mod for laying out large structures.

![Mod header - showing a shaped body turning into beams](src/HullShaper.Mod/mod/header.jpg)

Draw a shape by pushing and pulling it in build mode, and then fill it with structural blocks to get a rough shape to build off of.

End result is the general shape of the hull (or whatever else you're making) ready for internal components, smoothing, and detailing.

---

## Features

- **Shape bodies directly in build mode** - move, extrude, scale and rotate corners, edges and faces.
- **Draw on faces** - add points, lines and rectangles, then pull them out, push them in, or cut through the body.
- **Build mirror support** - edits follow the normal build mirror.
- **Fill with beams** - choose the material to place as a solid fill or a shell of 1-6 blocks thick, and the placement direction for the beams. Shows a preview of the result before you place it.
- **Import 3D models** - fill an `.obj`, `.stl`, `.gltf` or `.glb` model with beams.
- **Undo and redo** - edits and placed beams use the normal build mode undo list so undo/redo works as expected.
- **Save progress** - saved blueprints keep in-progress bodies so you can continue working on them later.

---

## Installation

Subscribe to [Hull Shaper](https://steamcommunity.com/sharedfiles/filedetails/?id=3866094209) on the Steam Workshop, install it through the game's mod UI (**Content** > **Mods/Download**), and reload the game.

To install the mod from source, see [Building From Source](#building-from-source).

When successfully installed and loaded, the main menu's **Alerts** window will show that Hull Shaper is active.

---

## Usage

Enter build mode on a vehicle and show the mouse cursor (middle click by default). The Hull Shaper toolbar will appear at the top of the screen:

![The toolbar, with the name of each button](readme-images/toolbar.png)

Until the vehicle has a body, only **New body** and **Import model** are shown.

### 1. Start with a new body

Click <img src="readme-images/buttons/new-body.png" alt="New body button" height="24"> **New body**. A cube appears around the build marker with the scale tool selected to allow resizing the starting shape right away.

![A new body, with the New body button marked](readme-images/new-body.jpg)

### 2. Pull it into shape

Click a corner, edge or face to select it, or drag a box around several edges, faces, and/or points to select multiple. Double click selects a whole body. Drag an arrow or a combined plane selector to move the selection using the <img src="readme-images/buttons/deform.png" alt="Deform button" height="24"> **Deform** tool (on by default). Here, the cube was lengthened and the top edge of its bow is being pulled forward:

![The top edge of the bow being pulled forward by 4 m, with the Deform button marked](readme-images/deform.jpg)

The amount is shown beside the pointer. Use the number entry box to set it exactly. **Tab** goes to the next number and **Enter** applies it.

### 3. Draw on a face

Choose <img src="readme-images/buttons/point.png" alt="Point button" height="24"> **Point**, <img src="readme-images/buttons/line.png" alt="Line button" height="24"> **Line** or <img src="readme-images/buttons/rectangle.png" alt="Rectangle button" height="24"> **Rectangle** and click on a flat face. A closed shape becomes a new face that you can move or extrude:

![A rectangle being drawn on the deck, with the Rectangle button marked](readme-images/draw.jpg)

Points and lines give a flat face new corners and edges to pull on. Click what you drew to select it, then drag it out of the face:

| Tool | Drawn on the bow | Pulled forward |
| --- | --- | --- |
| <img src="readme-images/buttons/point.png" alt="Point button" height="24"><br>**Point** makes a peak, such as a pointed nose. | ![A point in the middle of a flat bow](readme-images/point-before.jpg) | ![The point pulled forward by 3 m, making a pointed nose](readme-images/point-after.jpg) |
| <img src="readme-images/buttons/line.png" alt="Line button" height="24"><br>**Line** makes a ridge, such as a V-shaped bow. | ![A line from the top to the bottom of a flat bow](readme-images/line-before.jpg) | ![The line pulled forward by 3 m, making a V-shaped bow](readme-images/line-after.jpg) |

### 4. Extrude, scale and rotate

Select a face, choose a tool and drag its handles:

| Tool | Before | After |
| --- | --- | --- |
| <img src="readme-images/buttons/extrude.png" alt="Extrude button" height="24"><br>**Extrude** pulls a face out into a new section. Push it all the way through the body to cut a hole. | ![The rectangle selected on the deck](readme-images/extrude-before.jpg) | ![The rectangle pulled up by 3 m into a block](readme-images/extrude-after.jpg) |
| <img src="readme-images/buttons/extrude.png" alt="Extrude button" height="24"><br>**Extrude at an angle** by dragging a square between two arrows instead, which moves along both of them at once. | ![The rectangle selected, with the square between the up and forward arrows marked](readme-images/angled-before.jpg) | ![The rectangle pulled up and back by 3 m into a leaning block](readme-images/angled-after.jpg) |
| <img src="readme-images/buttons/scale.png" alt="Scale button" height="24"><br>**Scale** changes the size of the selection. | ![The top of the block selected](readme-images/scale-before.jpg) | ![The top made smaller, so that the block tapers](readme-images/scale-after.jpg) |
| <img src="readme-images/buttons/rotate.png" alt="Rotate button" height="24"><br>**Rotate** turns the selection. | ![The top of the tapered block selected](readme-images/rotate-before.jpg) | ![The top tilted by 15 degrees](readme-images/rotate-after.jpg) |

### 5. Fill with beams

Once you have your shape, such as this battleship:

1. Click <img src="readme-images/buttons/beams.png" alt="Fill with beams button" height="24"> **Fill with beams** to preview the beams. Set the material, the required volume, the thickness and the direction in the bar below the toolbar.
2. Click **Place** to build them on the vehicle, or **Prefab** to put them on the build tool so that you can place them anywhere or save them.

| Preview | Placed |
| --- | --- |
| ![The beams that would fill the ship, with the Fill with beams and Place buttons marked 1 and 2](readme-images/beams.jpg) | ![The same ship after placing 7,885 metal beams](readme-images/placed.jpg) |

Blocks that are already on the vehicle are left alone. Once all the beams are placed, the body is removed. If you wanted to keep the body, pressing the undo keybind once afterwards will bring it back.

### Import a model

You can also fill a 3D model with beams instead of shaping a body:

1. Click <img src="readme-images/buttons/import.png" alt="Import model button" height="24"> **Import model**, then the folder button in the bar that opens. Put your model file in that folder.
2. Choose the file and click **Import**.
3. Set which way is forward and up, and the length. Then place the beams.

This is the BC-304 from _Stargate_, imported at 230 m long.

| Preview | Placed |
| --- | --- |
| ![The beams that would fill the BC-304, with the import and beam options above](readme-images/import-preview.jpg) | ![The BC-304 built from beams](readme-images/import.jpg) |

<sub>Built from [Stargate BC - 304](https://sketchfab.com/3d-models/stargate-bc-304-2b9a79284ea24a4485d5cbff48159524) by [Stephen Gebrial](https://sketchfab.com/Ace_Fighter), licensed under [CC BY-NC 4.0](https://creativecommons.org/licenses/by-nc/4.0/) and converted to blocks. Model is not included in the mod.</sub>

Compressed glTF files (Draco or meshopt) aren't supported. Imported models can be turned and resized but not edited.

### Keys

You can change these in the game's options menu, under **Hull Shaper keys**.

| Key          | Action                                        |
| ------------ | --------------------------------------------- |
| M            | Deform (move the selection)                   |
| E            | Extrude                                       |
| K            | Scale                                         |
| O            | Rotate                                        |
| P / L / R    | Draw a point, line or rectangle               |
| H            | Show or hide the body                         |
| Ctrl + click | Add to the selection, or take away from it    |
| Hold Shift   | Snap to finer steps while dragging or drawing |
| Hold Ctrl    | Drag or draw without snapping                 |
| Right click  | Cancel                                        |

Normal undo, redo and delete work on bodies too.

---

## Building From Source

You need the .NET 11 SDK and From The Depths, which the mod is compiled against.

```bash
dotnet build src/HullShaper.Mod -c Release -t:Deploy
```

This builds the mod and copies it to the game's `Mods` folder. Restart the game to load it. If the game isn't in Steam's default folder, add `-p:FtdDir="<the game's install folder>"`.

Run the tests, which don't need the game to be running:

```bash
dotnet run --project tests/HullShaper.Core.Tests
```

## Contributing

Contributions are welcome. Please open an issue with as much detail as you can, or a pull request against the main branch with clearly described changes (in your own words).

## Acknowledgements

- Imported models are turned into blocks with the projected edge tests from _Fast Parallel Surface and Solid Voxelization on GPUs_ by Michael Schwarz and Hans-Peter Seidel (2010).

## License

This project is licensed under the [MIT License](LICENSE.md). It doesn't cover the game's art, which appears in the pictures. See the [third-party notices](THIRD-PARTY-NOTICES.md).
