# SB-31 Wraith

A love letter to the XB-70 and SR-71, this is a two-seat stealth and reconnaissance aircraft for [Nuclear Option](https://store.steampowered.com/app/2168680/Nuclear_Option/). It flies high and fast behind the front, finds radars and missile sites without giving itself away, and destroys them.

[![Watch the SB-31 Wraith trailer on YouTube](images/trailer.jpg)](https://youtu.be/I2_S0dfwB7w)

![The three skins: Night Shadow, Grey Ghost and Red Wraith](images/skins.png)

It is an original design, built by PALA. Both factions can buy it at rank 5 for $250 million, and it needs a medium or large hangar.

## Screenshots

![The loadout screen with a Night Shadow Wraith on the runway](images/shot-loadout.jpg)

*Picking a loadout: two weapon bays, plus one slot in the nose and one in the belly.*

![Two cockpit views side by side: looking ahead, and looking down through the floor at an airfield](images/shot-see-through.jpg)

*Look ahead and it is a normal cockpit. Look down and the floor and walls disappear, showing the airfield below in infrared.*

| ![A nuclear fireball on the ground below a Wraith](images/shot-blast.jpg) | ![Red Wraith parked on the runway, seen from behind](images/shot-red-wraith.jpg) |
|:---:|:---:|
| *Drop it from high up and keep going. You want to be far away by now.* | *Red Wraith getting ready to go.* |
| ![The underside of a Wraith with afterburners on](images/shot-underside.jpg) | ![A Wraith with blue flames above the clouds](images/shot-ramjets.jpg) |
| *Four engines in one box. The jagged panels are the weapon bays and wheel doors.* | *The ramjets taking over. The flames turn from orange to blue.* |

## Brochure

[![Three pages from the brochure](images/brochure.jpg)](docs/SB-31-Wraith-brochure.pdf)

[Read the full brochure (17 pages, PDF)](docs/SB-31-Wraith-brochure.pdf). It is written as the maker's pitch to PALA, and covers how the Wraith hides, how the engines work, what it carries and why it looks the way it does.

## Install

**With the mod manager (NOMM):** search for *SB-31 Wraith* and install it. Blueprinter comes with it, and updates show up there too.

**By hand:**

1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) and [Blueprinter 2.2.2](https://github.com/nikkorap/NOBlueprinter-Releases/releases) or newer.
2. Download `SB31_Wraith.dll` from the [latest release](https://github.com/JoshHoover2021/SB-31-Wraith/releases/latest).
3. Put it in `Nuclear Option\BepInEx\plugins`.

**Updating from 1.0.0 by hand:** delete the old files first. The mod was two files then, `SB-31 Wraith_1.0.0.nobp` and `SB31_Wraith_Helper.dll`, and the old `.nobp` clashes with the new version. The mod manager does this for you if you installed the Wraith from its list.

Made for game version 0.35.4.

## Flying it

| | |
|---|---|
| Cruise | Mach 2 at 10,000 to 15,000 m |
| Stealth run | Mach 2.5 to 3 at 22,500 m, wingtips flat |
| Top speed | Mach 4.8 at about 25,000 m |
| Top altitude | 28,000 m. Above that the engines go out, and they relight on the way down |
| Turning limit | 5 g |
| Radar cross-section | 0.001, or 0.005 with the wingtips folded |

- **Engines:** four turbofans that become ramjets. The ramjets light at Mach 2 and have fully taken over by Mach 3, when the flames turn blue.
- **Getting up to speed:** climb to about 13,000 m at full throttle and keep it there. The engines push hardest through the change-over above 12,000 m, and Mach 2 to Mach 3 takes under a minute. Below about 10,000 m the air is too thick to reach Mach 3.
- **Wingtips:** they fold down 40° by themselves close to Mach 3. That adds lift and cuts drag, but makes the Wraith easier to see on radar. You can also fold them by hand with the game's *Custom Axis 1* control.
- **Heat:** speed heats the skin. Up to Mach 3 you stay cool enough to hide. Faster than that, an FS-12, FS-20 or KR-67 pointed roughly your way can spot you from 11 km at Mach 3.5 and up to 26 km at Mach 4.8.
- **No radar and no gun.** It finds enemy radars by listening, and hot engines with a heat sensor in the nose.
- **See-through cockpit:** look down or behind and the aircraft fades away, leaving a white-hot infrared view of what is below. If a sensor is shot off, its part of the view goes dark.

## Weapons

Everything is carried inside: two weapon bays, a jammer in the nose, and one belly slot for either a 30 km camera or a laser weapon.

Each bay holds one of these: 4 ARAD-116, 2 Tusko-B, 2 AShM-300, 4 AGM-68, 4 AAM-36 Scimitar, 4 AAM-29 Scythe, 6 PAB-250, 6 PAB-250LR, 3 GPO-500, 3 GBM-500LR, 2 Auger, or 1 to 2 GPO-N.

It also brings two new nuclear bombs:

- **GPO-2N**, 500 kt, one in either bay
- **GPO-4N**, 1 Mt, one in the rear bay only

## In normal missions

You don't need a special mission. In the game's own missions, a side gets a Wraith whenever one of its factories finishes an Alkyon, or a Darkreach if it builds no Alkyons. The bomber is still built too. If a side starts with some of those bombers, it starts with as many Wraiths.

That covers Escalation, Domination, Terminal Control, Cold Front, Supremacy and Breakout (PALA only). Missions that already have Wraiths in them are left alone. AI pilots can fly them as well.

In the settings you can choose which side gets them, or turn it off. In multiplayer, the host's setting counts.

## Flying with a friend

The Wraith has two seats. With [NOMultiCrewTogether](https://github.com/pirate0r/NOMultiCrewTogether) by pirate0r, a friend can take the back seat. It is optional, and everyone in the game needs it, including the host.

Playing the two mods together has had little testing. The Wraith doesn't depend on it, so if something is off in the back seat, turn that mod off and the Wraith flies as usual.

## Skins

- **Night Shadow:** near-black, with smoked canopy glass
- **Grey Ghost:** light grey with darker patches, and gold glass
- **Red Wraith:** black with red edge lines and a red star on each wing, and smoked glass

### Make your own

[![The skin template's part map, with every piece of the aircraft named](images/skin-template.jpg)](https://github.com/JoshHoover2021/SB-31-Wraith/raw/main/skin-template/SB-31-Wraith_Skin_Template.zip)

[Download the skin template](https://github.com/JoshHoover2021/SB-31-Wraith/raw/main/skin-template/SB-31-Wraith_Skin_Template.zip). It has a layered 4096 x 4096 picture, a map of every part, a plain skin to start from, a Blender file for painting straight onto the aircraft, and a step-by-step guide.

You build the skin with [the game's own skin tool](https://github.com/Shockfront-Studios/Nuclear-Option-Mods), and can share it on the Steam Workshop from inside the game. It needs Wraith 1.0.1 or newer.

## Settings

Press F1 in the game if you have [Configuration Manager](https://github.com/BepInEx/BepInEx.ConfigurationManager), or edit `BepInEx\config\sb31.wraith.helper.cfg`. You can change the see-through view, the flames, the heat rules, fuel use, drag, who gets Wraiths in normal missions, and more.

In multiplayer, settings that change how the aircraft flies, senses or burns fuel only work for the host. Everyone else flies with the standard values.

## Known limits

- Multiplayer has had little testing. Everyone in the game needs the mod.
- The host should have 1.0.1 or newer. With 1.0.0, the game takes a guest flying a Wraith above about Mach 3 for a cheater and kicks them.
- AI pilots can fly the Wraith, but this has had little testing too.

If something breaks, open an [issue](https://github.com/JoshHoover2021/SB-31-Wraith/issues) and attach `BepInEx\LogOutput.log`.

## Source code

The code for `SB31_Wraith.dll` is in [`source`](source), along with the two shaders that are inside the aircraft file (`.nobp`). To build it you need the .NET 8 SDK and your own copy of the game with BepInEx installed:

```
cd source
dotnet build -c Release -p:GameDir="C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option"
```

The release DLL also has the aircraft file packed inside it, where Blueprinter finds it. To pack one in yourself, put the `.nobp` in the `source` folder before you build.

## Credits

- SB-31 Wraith by Kenobi ([JoshHoover2021](https://github.com/JoshHoover2021))
- [Blueprinter](https://github.com/nikkorap/NOBlueprinter-Releases) by nikkorap, which loads the aircraft into the game
- [A-55B Evictor](https://github.com/MangoHabanero99/A55B-Evictor) by MangoHabanero99, for the idea of building modded aircraft alongside the game's own bombers
- [NOMultiCrewTogether](https://github.com/pirate0r/NOMultiCrewTogether) by pirate0r, which lets a friend fly in the second seat
- [BepInEx](https://github.com/BepInEx/BepInEx) and [Harmony](https://github.com/pardeike/Harmony)
- Nuclear Option by Shockfront Studios

The model, textures and sound are original. No files from the game are included. This is an unofficial fan project and is not connected to Shockfront Studios. The aircraft and its maker are fictional.

## License

Anyone can use the code in `source`, under the [MIT License](LICENSE). The aircraft model, textures, skins, pictures and sound are not: please ask before you reuse them or upload them somewhere else.

The exception is the skin template: you're free to use it to make and share skins for the Wraith.
