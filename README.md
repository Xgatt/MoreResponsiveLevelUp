# More Responsive Level Up Screen

The default WOTR Level Up screen does a ton of wasteful recalculation that doesn't usually bite in a vanilla game. But soon as you install mods that add classes, archetypes, feats, spells, etc. (**especially if you use the ToyBox Gestalt feature**), the whole thing becomes a laggy mess that stutters even on basic mouse movement. This mod removes makes the level up screen feel much smoother by removing some of that waste.

Changes this mod makes:

- The biggest thing is that class and feat details panes now update only when you click on a class or feat, not when you hover. 
- Right-clicking a feat still shows that feat's own info and prerequisites.
- In the Feat selection stage, if you haven't yet selected a feat, it no longer shows the (IMO useless) "Feat" details listing every feat once again. This was one of the biggest sources of lag.
- Stops rebuilding the feat or class details menu every time your mouse crosses over its border, which was a major cause of stutter / fps drops. Vanilla game had this because you could see details either on hover or on click, and it had to revert to the selected item on mouse exit. Now that Details always shows only the clicked class or feat, this isn't needed.

Mouse and keyboard UI only; gamepad mode is unchanged.

## Building
Requires the .NET SDK. Set your game folder if it differs from the default:

    dotnet build -c Release -p:WrathPath="C:\path\to\Pathfinder Second Adventure"
