# More Responsive Level-Up Screen

The default WOTR Level Up screen does a ton of wasteful recalculation that doesn't usually bite in a vanilla game. But soon as you install mods that add classes, archetypes, feats, spells, etc. (**especially if you use the ToyBox Gestalt feature**), the whole thing becomes a laggy mess that stutters even on basic mouse movement. This mod makes the level up screen feel much smoother by removing some of that waste.

## Changes this mod makes

### Fewer updates to the details panel
- The biggest thing is that class, race, and feat details panes now update only when you click on a class, race, or feat, not when you hover. This also covers many class features like Medical Discovery, etc. (makes mousing over or scrolling these lists way smoother)
- Right-clicking a feat still shows that feat's own info and prerequisites.
- In the Feat selection stage, if you haven't yet selected a feat, it no longer shows the (IMO useless) "Feat" details listing every feat once again. This was one of the biggest sources of lag. (saves an entire second or more each time the default template has to be shown)
- Stops rebuilding the feat, race, or class details menu every time your mouse crosses over its border, which was a major cause of stutter / fps drops. Vanilla game had this because you could see details either on hover or on click, and it had to revert to the selected item on mouse exit. Now that Details always shows only the clicked class or feat, this isn't needed.

### More responsive clicks and selections in general
- Changing any pick rebuilds character preview only once instead of twice
- If you have TableTopTweaks-Base (TTT from here on out) installed (Spell Kenning), this mod removes wasteful rebuilds of its spell table. Makes it so the rebuild happens once per click instead of `[number of spells your character learned]` times per click. (saves ~130ms per click with my heavily modded setup)

### Way more efficient updates to the Class Progression Roadmap
- Only redraw the roadmap rows that changed (e.g. you picked a feat or picked a feature from one class). This is a big boost to speed for multi-dip or gestalt builds that have lots of class rows. Feat row and per-class rows are updated separately. (benefit scales with number of class rows)
- Going back and forth between pages that show and don't show the roadmap (e.g. Stats <-> Feats) no longer turns off and on the underlying GameObject (about 4x faster now)

### Fixes a vanilla memory leak
- Every level-up screen you opened stayed in memory for the rest of your gaming session (credit to the Performance Improve mod for finding it, though this mod's approach to fixing it is different)

### Note
The hover / click change for the details panels is mouse and keyboard only. With a gamepad, details still work as before. The performance fixes apply in both modes, but I don't use a gamepad and only tested mouse and keyboard.

## Requirments
Requires Unity Mod Manager. Works with or without TableTopTweaks-Base. If TTT is installed, this mod loads after it.

## Testing and Development Process

### Testing Setup
- Lots of content addition mods - TTT (+reworks), CO+, CS, EC, DragonChanges, Prestige Plus, Mystical Mayhem, etc.
- Character tested was a 5-way Gestalt (BFT / Vivi / Champion / Herald / Ecclesitheurge) to try and stress the system as much as possible. Took it from respec through to several levels.

### AI Assistance
I've written every line of code here by hand but used quite a bit of AI assistance for finding what the hell to profile or dig into. I don't know how the game's code works, so Claude was very handy in converting game-native IL code back to C# and pointing out where to target the fixes or profilers. 

So generally the process went like this:
- Play around with the level up menu and find things that are slow / laggy / hitchy
- Ask Claude to dig into the game code to see which functions control that specific action or interaction
- Add those functions to the list of profiler targets, measure it by playing around in game
- Ask Claude to sift through the thousands of log lines and point out what's worth looking into more. "oh this is weird, there's an unexplained 300ms hitch when doing xyz. Suspects are these functions." Go a layer deeper and repeat.
  - Side note, the profiler's debug logs themselves ended up adding 200ms or more to every single action. Had to move logs out to a separate file to stop that. Observer effect can bite.
- Based on what I find, design a fix and try it out.

## Building
Needs .NET SDK 9 or newer. Reads the game folder automatically from `Player.log`, so run the game once first. Building also installs the mod into the game.

  dotnet build MoreResponsiveLevelUp -c Release
