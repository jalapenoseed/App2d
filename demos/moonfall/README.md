# Moonfall

A five-wave spell arena built around App2d’s hero and enemies. Fight through the last wave to reach the Antler King, or choose **Practice** for fast cooldowns and no incoming damage.

Open [index.html](index.html) in a browser. On GitHub, use **Download raw file** first. All art, sounds and fonts are embedded. The arena runs offline and leaves campaign saves alone.

![Fossil Tide, Rose Tithe, Abyssal Haul, Hollow Star and a freeze into Bellfall](preview.gif)

## Try these first

- Press **8**, then **3** right away. Winterglass traps the target just before the bell falls. Look for **Shatter** on impact.
- Press **4**, then **2**. Rose Tithe roots the target for the falling moon and returns health with each successful bloom.
- Wait for a centaur to wind up, then press **9**. The golden ward can return an incoming bolt.
- Pull a group together with **=** and hit them with **1**. The fossil catches one foe and the landing hurts nearby enemies.

## Controls

| Action | Keyboard | Pointer or touch |
| --- | --- | --- |
| Move, jump, dash | A / D, Space, Shift | Use the on-screen arrows on a touch device |
| Choose an enemy | Tab | Select the enemy underneath its health bar |
| Fire repeatedly | Hold F | Hold Energy Blast or hold on open ground |
| Cast a spell | Use the shortcuts below | Select a spell in the tray |
| Pause or restart | Esc or P | Pause button |
| Sound | M | Speaker button |

The gold arrow marks the current target. Without a lock, the hero picks a nearby foe. You can queue a spell while the previous cast finishes.

## Spellbook

| Key | Spell | What to watch for |
| --- | --- | --- |
| 1 | Fossil Tide | A skeletal jaw erupts under a foe, flings them and deals landing damage. |
| 2 | Moon Thief | The moon falls, bounces and hits a second time. |
| 3 | Bellfall | Two tolls stagger enemies. The third throws them back. |
| 4 | Rose Tithe | Vines hold a foe and each successful drain restores health. |
| 5 | Crowstep | Dissolve into birds, reappear behind a foe and strike. |
| 6 | Abyssal Haul | Tentacles haul a target into close range. |
| 7 | Prism Choir | Two doubles join the cast. Enemies in the beam path take damage. |
| 8 | Winterglass | Trap a group in ice and hit them again to shatter it early. |
| 9 | Gilt Reversal | Block melee attacks and reflect hostile bolts. |
| 0 | Stolen Seconds | Retrace the target’s last steps without restoring its health. |
| − | Lantern Pact | Three lanterns fire in sequence and can acquire another target. |
| = | Hollow Star | Drag enemies inward before the star collapses and throws them out. |
| C | Energy Blast | Send a fast lightning orb at the target. |
| V | Sticky Blast | Stick an ember to an enemy for a delayed explosion. |
| R | Heal | Restore 20 health after a one-second cast. |

## Scope

This browser prototype uses animations rendered from the App2d rigs, scenery based on App2d terrain, and original Spellworks effects and synthesized sound. Its targeting, cooldowns, controls and balance are specific to this arena. The twelve numbered and symbol-key spells are proposals for the C# game. Energy Blast, Sticky Blast and Heal already exist there.

See the [source guide](source/README.md) to rebuild or change a spell. The two font licenses are in [source/fonts](source/fonts/) and embedded in the playable file.
