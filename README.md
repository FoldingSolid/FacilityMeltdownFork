# Facility Meltdown Fork

Pull the apparatus and the reactor starts its countdown. This fork updates loaforc’s Facility Meltdown for Lethal Company v81 and DawnLib, with a new explosion, LethalResonance audio, and more control over the escape. For the Geiger Counter, terminal commands, and escape tips, jump to the [original mod README below](#facility-meltdown).

## What changed in the fork

- **Countdown.** The host can set 60–120 seconds (default 120). The optional HUD timer, reactor scans, warnings, and detonation follow the same clock for everyone. With early-departure shortening enabled, taking off skips to the final five seconds and fades the audio into the ending.
- **Explosion.** A new fireball and recurring shockwaves mark the meltdown. In the last three seconds the sky fades toward 11 PM and stays dark through takeoff. The clock keeps running, and moons already at or past 11 PM keep their lighting. With camera shake enabled, the impact hits immediately and repeats once a second for five seconds.
- **Blast damage.** Enemies inside the facility are hit at detonation. Outdoors, the expanding blast reaches players and enemies according to distance. Enemies that resist both death and removal survive. Players aboard the departing ship keep their gameplay camera.
- **Sound.** LethalResonance supplies the default countdown, warnings, and blast audio. The mix changes between the facility, outdoors, and the ship. The explosion adds an impact sound, a distant boom five seconds later, and randomized Geiger clicks that play for ten seconds and fade over the next ten.
- **Apparatus value.** The host can set a minimum and maximum scrap value, or set both equal for a fixed payout. Everyone gets the same roll for the moon. WeatherRegistry can optionally apply its weather multiplier.
- **Settings and integrations.** Settings share one file, `me.loaforc.facilitymeltdown.cfg`, which imports older client settings. Use LethalConfig for in-game editing or enable `VerboseLogging` for troubleshooting. SoundAPI supports replacement sounds and meltdown conditions. Diomedes adds meltdown bingo challenges.
- **Fixes.** Fixed meltdown startup in v81, including failures involving Mirage enemies or a missing WeatherRegistry. Corrected explosion placement, repeat detonations, interior particles, warning volume, radiation detection, and English translation fallback.

For manual installs, keep both bundles, `facilitymeltdown` and `facilitymeltdownfork`, beside `FacilityMeltdown.dll`. The build copies both bundles alongside the DLL. The original effects and sounds serve as a fallback if the companion bundle cannot load.

---

# Facility Meltdown

The apparatus was a vital part of the upkeep of the facility's nuclear reactor - and you just took it out.

With the facility meltdown mod the appartus has a lot more risk (and reward) attached to it. When you take it out the entire facility spirals into a self destruction sequence! You'll have 2 minutes to escape and take off before you get vaporized.

FacilityMeltdown will work with most custom moons and all interiors.

### HELP! When meltdown happenes this modded moon turns red!

This is known and comes from modded moon creators not setting up in the exact way that vanilla moons are setup (which is fine). They will need to add explict support as it's not something I can really fix on my end. If you're a moon creator and this issue is happening to you, ask in my thread on the modded lethal company discord how to add support!

If you are strugling with playing the mod have a look at the bottom of this readme to find some useful tips and tricks. Or you can modify certain things in the config.

## Credits

Music and voice lines come from portal 2. I love portal 2.

## What this mod adds

- A 2 minute meltdown sequence where everything begins to go wrong inside the facility. After the 2 minutes is up the nuclear reactor blows up into a fireball that will engulf you if you aren't fast enough.
- A new piece of Equipment - the Geiger Counter! For just 90 credits you can be surverying the area for radiation in no time! Use it to find the appartus or other places of radioactive significance.
- A new terminal command - "reactor health"! When the facility's reactor is melting down you need information! The reactor health command is here to provide you with vital information on how much time left you have until the facility goes catastrophic. It also includes what the company thinks you should do at this moment.

## Custom Music

### with PizzaTowerEscapeMusic

FacilityMeltdown itself doesn't support custom music. However, this tutorial made by "platinumbin" on Discord shows you how to use the [PizzaTowerEscapeMusic](https://thunderstore.io/c/lethal-company/p/BGN/PizzaTowerEscapeMusic/) mod to add custom music.
Link to tutorial: https://www.youtube.com/watch?v=D5hKkSLlEhk

### with loaforcsSoundAPI

[loaforcsSoundAPI](https://thunderstore.io/c/lethal-company/p/loaforc/loaforcsSoundAPI/) is a mod I built specfically for the LR team. There is a template avaliable [here](https://github.com/LoafOrc/loaforcsSoundAPI-examples), otherwise read the [getting started wiki](https://github.com/LoafOrc/loaforcsSoundAPI/wiki/Making-a-simple-Sound%E2%80%90Pack).
**This tool is still in development and I recommened using PizzaTowerEscapeMusic for now**
However this comes with the added bonus of being able to use Meltdown's dynamic system of speeding up the warning voice sounds as the meltdown occurs.

## Config

All game balance options are synced (only the host needs to edit them, but it wont hurt to have everyone using the same config). Visual and Audio settings are independent of what is synced.

### OPTIONAL ingame config editors

[lethalconfig](https://thunderstore.io/c/lethal-company/p/AinaVT/LethalConfig/) or [lethalsettings](https://thunderstore.io/c/lethal-company/p/willis81808/LethalSettings/) will let you edit the settings in-game.

### Tips and Tricks

- Make sure you plan your route before you take it. It's most likely you have time to double check you know where to go.
- Having someone at the ship and running the "reactor health" command can give vital information on how much time you have left.
- Pay attention to the inside of the facility! As the reactor inside of the facility begins to fail you'll notice more and more explosions happening. You'll also get another radiation warning at exactly halfway.
- Your ship is safe from the explosion! The ship will automatically take off as the explosion occurs. As long as you are inside the ship before it takes off you will be 100% safe.
- Lastly is to stay calm! It can be hard with all the enemies, noises and explosions but panicking is the easiest way to lose focus and forget where to go.
