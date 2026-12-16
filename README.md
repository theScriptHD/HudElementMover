# HUD Element Mover

A [Pulsar](https://github.com/SpaceGT/Pulsar) client plugin for Space Engineers that lets you move or hide vanilla HUD elements with an in-game drag and drop editor.

## Usage

Press **Ctrl+Shift+F9** while playing to open the editor. Every supported element is shown as a labelled box.

| Input | Action |
|---|---|
| Drag with left mouse | Move the element |
| Right click | Hide / show the element |
| Arrow keys | Move by 1 px (hold Shift for 10 px) |
| R | Reset the element under the mouse |
| Shift+R | Reset all elements |
| Esc or Ctrl+Shift+F9 | Save and close |

## Supported elements

- Block info panel (block name, description and components)
- Notifications
- Chat
- Hints / quest log
- "Blocks left" label
- HUD stat groups (each group from the HUD definition; offsets are saved per HUD definition, so HUD mods keep their own layout)

The toolbar and world markers (GPS, ore, targets) are not supported. Elements can be moved and hidden, not scaled.

## Settings file

The layout is saved to `%AppData%\SpaceEngineers\Storage\HudElementMover.xml`. Delete the file to go back to the vanilla layout.

## Installation

Enable **HUD Element Mover** in the Pulsar plugin list and restart the game.

## Building

Pulsar compiles the sources in `ClientPlugin` by itself. To build locally, install the .NET SDK and run:

```
dotnet build ClientPlugin -p:Bin64="C:\Program Files (x86)\Steam\steamapps\common\SpaceEngineers\Bin64"
```

## Notes

- Client side only, it changes nothing on the server and works in single player and multiplayer.
- Uses [Harmony](https://github.com/pardeike/Harmony) postfixes on the vanilla HUD screen.

## License

[MIT](LICENSE)
