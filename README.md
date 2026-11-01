# Notification Muter

A mod for [Captain of Industry](https://www.captain-of-industry.com/) that lets you mute annoying notifications – for
one building, for all buildings of a type, or everywhere.

<img src="thumbnail.png" width="256" alt="Notification Muter">

## Features

- Open it from the toolbar or with **Shift+F9**.
- See every notification that appeared recently, with its building, how often and when.
- Mute it for **this building**, for **all buildings of this type**, or **everywhere**.
- Muted notifications are removed before they show up: no toast, no sound.
- Alerts you set up yourself (storage full/empty, train idle) are **never** muted.
- Click a notification to fly to its building.
- Undo any rule in the **Muted** tab.
- English and German.

Rules are stored in the save. Can be added to or removed from a save at any time. No network connections.

## Install

Install it from the **CoI Hub** in the game, or download the ZIP from the [Releases](../../releases), extract the
`NotificationMuter` folder into `%APPDATA%\Captain of Industry\Mods` and enable the mod when loading a save.

## Build

Requires the .NET SDK and an installed copy of the game. The project references the game's DLLs from
`C:\Program Files (x86)\Steam\steamapps\common\Captain of Industry\Captain of Industry_Data\Managed`;
pass `-p:GameManaged=<path>` if yours is elsewhere.

```bash
dotnet build NotificationMuter.csproj -c Release
```

The build copies the DLL, manifest and thumbnail into `%APPDATA%\Captain of Industry\Mods\NotificationMuter`.
Restart the game completely after replacing the DLL.

## How it works

`NotificationFilter` subscribes to `INotificationsManager.NotificationAdded` (simulation thread) and removes matching
notifications right away. Since adding and removing happen within the same tick, the UI never shows them – no toast,
no sound. After loading and after every new rule, notifications that are already active and match a rule are removed
as well. The rules (`MuteStore`) are saved with the game.

A continuous notification (e.g. "no recipe selected") that is muted and later unmuted only reappears once its
condition changes.

## Deutsch

Schaltet nervige Meldungen stumm – für ein Gebäude, alle Gebäude eines Typs oder überall. Öffnen mit **Shift+F9**
oder über die Toolbar. Stummgeschaltete Meldungen erscheinen nicht mehr (kein Hinweis, kein Ton); selbst eingestellte
Alarme wie „Lager voll/leer“ bleiben immer aktiv. Regeln werden im Spielstand gespeichert und lassen sich im Tab
„Stummgeschaltet“ wieder aufheben.

## Support

The mod is free and stays free. If it saves you time and you want to say thanks, you can buy me a coffee:
**[paypal.me/JoergHilbert](https://paypal.me/JoergHilbert)** – completely voluntary, every feature works without it.

Gefällt dir die Mod? Über eine freiwillige Spende freue ich mich: [paypal.me/JoergHilbert](https://paypal.me/JoergHilbert)

## License

MIT – see [LICENSE](LICENSE). Captain of Industry is a trademark of MaFi Games; this mod is unofficial and not
affiliated with MaFi Games. It contains no game code or game assets.
