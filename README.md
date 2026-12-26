# Kingmaker-StandaloneFlanking
A lightweight, zero-dependency mod that brings Pathfinder 1e tabletop flanking rules to Kingmaker. Inspired by Proper Flanking 2, it requires opposite positioning, fixes Teamwork Feats, and adds configurable Player/AI angles, ranged flanking toggle, pet adjacent flanking, and real-time tactical debug cones.

Description
A lightweight, zero-dependency mod that brings Pathfinder 1st Edition tabletop flanking rules to Pathfinder: Kingmaker.

In vanilla Kingmaker, an enemy is considered flanked as soon as two melee characters engage it — regardless of where they are standing. This mod enforces true opposite positioning while remaining completely standalone, making it ideal for vanilla or lightly modded playthroughs without requiring Call of the Wild or other major overhauls.

Inspired by Pathfinder 1e tabletop rules and Proper Flanking 2, built from scratch as a standalone alternative.

If you use Call of the Wild, I highly encourage you to use Proper Flanking 2, because the last one is made to work specifically with it. I just wanted to have a standalone mod without having everything that comes with those two mods (Feats, some of the fixes, the classes, etc.)  I want and expect nothing for this mod. If you can drop a comment saying : damn that's cool! I'd be over the moon. I've only built upon the shoulders of giants.

Please endorse both of Holic92's mods!!!!

Requirements
- Pathfinder: Kingmaker* (tested on v2.1.7 from GOG. I assume it works for the version on Steam too)
- Unity Mod Manager. (I used the last version of Unity Mod Manager, e.g. 0.34.2. but this mod should work on older versions!)
- No other mod dependencies. I want this mod to stand by itself.

Installation instructions
1. Download and install Unity Mod Manager for Pathfinder: Kingmaker.
2. Download the ` StandaloneFlanking First Release ` archive from the Files tab.
3. Open Unity Mod Manager, go to the Mods tab, and drag-and-drop the `.zip` file into the window. Alternatively, go to the Mods tab, click Install Mod and select the archive you've just downloaded.
4. Launch the game and press `Ctrl + F10` to open the mod menu and customize your settings! (There's not a lot lol)

Main features
- True Opposite Positioning: Melee attackers must stand on opposite sides of a target to flank it. Flanking is evaluated per attacker, meaning a poorly positioned third ally will no longer receive free flanking bonuses just because two other allies are flanking the same enemy.
- Separate Player & AI Angle Thresholds: Configure the minimum required flanking angle independently for your party (default: 145°, strict) and for enemies (default: 110°, lenient) so the AI remains tactically effective despite its pathfinding limitations. The AI is... let's call it ''limited'' and I was afraid it would be nerfed too much if it had to follow the same, strict rules as the player. Nothing is stopping you from making the rules as lenient for as it is for the AI and vice versa. This mod doesn't affect the AI's behavior. 
- Teamwork Feats Fix (Outflank & Precise Strike): Fixes vanilla behavior where Outflank and Precise Strike triggered as long as any engaged ally had the feat. Now, the feat only triggers if your actual opposite flanking partner shares the feat (properly respects Solo Tactics for Inquisitors).
- (OPT-IN) Ranged Flanking Toggle: Optionally prevents ranged attacks (bows, rays, etc.) from benefiting from flanking for Sneak Attacks, matching tabletop rules.
- (OPT-OUT) Animal Companion Exception: Optional toggle allowing a master and their Animal Companion (e.g., Mad Dog) to flank while standing adjacent to each other.
- Unconscious/Incapacitated Check: Dead or incapacitated units can no longer provide flanking.
- (OPT-IN) Tactical / Debug Flanking Cones: Optional real-time ground overlay showing valid flanking zones in combat (it should scale automatically with creature size. I couldn't test with literally every size):
  Green: Party members directly controlled by the player
  Yellow: Summoned creatures and allied NPCs (e.g., the allies you do not control in a fight) 
  Red: Enemies

Shout outs
Holic75 / Proper Flanking 2 for the original inspiration!!!!!
Unity Mod Manager & Harmony teams.
Owlcat Games for this fantastic game!
Anyone who gave this mod a few minutes of their times.

