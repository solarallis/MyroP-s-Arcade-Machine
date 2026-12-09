# MyroP's Arcade Machine

A fully working arcade machine you can add in your VRChat world.
It currently features two games :

- My implementation of the Melon game

![Showcase](https://github.com/MyroG/MyroP-s-Arcade-Machine/blob/master/Doc/fruit.gif)

- HeliCave : Survive as long as possible for a certain amount of time, the hight score is then calculated based on the number of deaths and the amount of time you survived.

![Showcase](https://github.com/MyroG/MyroP-s-Arcade-Machine/blob/master/Doc/heli.gif)

Both games are synced for remote players.

The machine can be scaled up and down for smaller and bigger avatars.

The latest version of the arcade machine can be tested here : https://vrchat.com/home/world/wrld_22e9b1a3-1d2e-4800-b46d-ce3501b07001

# Installation

This fork targets Unity **2022.3.22f1** and VRChat Worlds SDK **3.10.6**. Create or update a Worlds project in VRChat Creator Companion. The Worlds SDK supplies UdonSharp and brings in TextMesh Pro.

1. Import or check out this repository under your Unity project's `Assets/MyroP/Arcade` folder. Keep the included Unity `.meta` files with their assets.
2. Add `ArcadeHeliCave` or `ArcadeMelonGame` to the scene. Keep the world spawn outside the cabinet's proximity trigger.
3. For shared scores, place one `SharedScoreboard` prefab in the scene per game. Assign the scene instance to **Shared Scoreboard Prefab** on each cabinet for that game. An unassigned cabinet uses its built-in scoreboard.
4. Run **Tools â†’ MyroP Arcade â†’ Validate Open Scenes**. Open the VRChat SDK panel and use **Build & Test** to check the placement, screen, and controls in your world.

## Cabinet settings

Duplicate a configured cabinet in the Hierarchy to add another. Each copy uses an independent render texture by default, even when the copies reference the same template asset.

- **Render Texture To Use** supplies the format and default resolution. The supplied templates are 640 Ã— 480.
- **Render Texture Resolution** sets a per-cabinet override. Leave both axes at zero to use the template size.
- **Use Assigned Render Texture Directly** preserves direct rendering into a particular asset for external displays or integrations. Give each direct-writing cabinet a distinct target.
- **Screen Shader Emission Property Name** is the custom material's emission texture field. The default is `_EmissionMap`. Leave it empty if the material uses only its main texture.
- **Music** is optional. Assign your own audio clip.
- **Game Duration** applies to HeliCave and uses seconds. Set it to zero for an untimed game.

## Persistent personal bests

Shared and built-in scoreboards default to instance scores. On a scene scoreboard, set **Persistent Personal Bests** to **Melon** or **HeliCave** to switch its display to saved personal bests. Assign every cabinet that should contribute to that scoreboard to the same scene instance.

VRChat PlayerData stores one personal best per game under `myrop.arcade.v1.melon.best` and `myrop.arcade.v1.helicave.best`. A persistent board shows the records available for players currently in the instance after their data restores. It may change when players arrive or leave. Personal bests follow each player on later visits to the same world.

[VRChat PlayerData documentation](https://creators.vrchat.com/worlds/udon/persistence/player-data/)

## Updating an existing installation

1. Update the Arcade assets in place and retain the existing asset GUIDs. Keep your scene prefab overrides, render textures, cabinet meshes, and materials.
2. Leave existing render texture assignments in place as templates. Enable **Use Assigned Render Texture Directly** on cabinets whose output is read directly from an asset by another system.
3. Keep a separate shared scoreboard for each game. Existing instance scores are temporary. Persistent personal bests start collecting when you enable the option.
4. Recompile UdonSharp programs and validate the scene. Check a duplicated cabinet and verify both screens render independently.

See [the changelog](CHANGELOG.md) and [the modernization audit](Doc/ModernizationAudit.md) for implementation details, validation results, and the multiplayer test procedure.

# License

MIT unless explicitly marked otherwise (see `LICENSE` files), this prefab uses a few other external assets :
- This prefab includes two fonts VT323 and DOngle, those fonts are licenced under OFL (Open font license), a copy of the license can be found in the font folder
- The hologram shader by andydbc is licenced under the MIT license

# Customisation

Fell free to customize the textures
- In the folder `Melon\Materials` or `HeliCave\Materials` you can customize the textures with your own.
- The screen of the arcade machine can be customized with a custom material, you could for instance use a CRT screen shader if you want, the Mochie shader has one : https://github.com/MochiesCode/Mochies-Unity-Shaders
- The arcade machine is located in the `Common/Assets` folder, the arcade machine can be customized, but make sure to keep the `Joystick` script attached to the joystick/controller, and make sure to not remove the scripts `Trigger` and `GameSettingsApplier`
- The arcade machine prefab includes :
    - The arcade machine mesh, the mesh can be replaced with something else, like a TV screen, 
    - The game, which is hidden from tha player's view, so if you decide to replace the arcade machine with something else, make sure to hide the actual game from the player's view.

# Credits and attribution

No need to credit me, but if you want to add me to the credits you can :
- Mention my VRChat name (MyroP, which is different from the name on GitHub)
- And if you want you can also add a link to this GitHub page.

# Socials & Support

Feature requests and bugs reports can be submitted on this page or on one of my socials :
- My Twitter account : https://twitter.com/MyroDev
- My Discord group : https://discord.com/invite/kBQWu2jzcb

I also have a Patreon if you're interested in donating https://www.patreon.com/myrop
