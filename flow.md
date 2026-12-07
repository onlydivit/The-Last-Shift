# The Last Shift project flow

This is the current guide to entering and playing a match, with planned changes marked separately. Whenever a project change is suggested, update this file and [the decision log](decsion.md) in the same pass. Put new ideas in the planned flow with their status. Move them into the current flow once they are implemented, and update the affected steps and verification notes.

## Current entry flow

Unity uses the Signal Slip badge as the default app icon. Its teal holder and glitched violet portrait identify the game on the launcher.

Launch shows the brass key-tag logo for two seconds, followed by a skippable 30-second hotel story featuring Rowan, Ellis, Mara and Jules. Home then offers Play, Customize, Settings and Tutorial. In Customize, browse the four opening characters or four additional cast members, preview their everyday outfits and press **Select character** to save the choice on this device. Settings saves joystick size, joystick side and master volume. The action buttons move to the opposite side of the joystick. Replay intro starts the opening again.

Play offers **Play online** (locked), **Create a room** and **Find room**. Create a room returns a private six-character invitation containing both letters and numbers. Find room accepts the host’s code. Tutorial covers movement, investigation, delivery and rescue and opens offline practice.

After the logo, Unity plays the [opening film with sound](Assets/StreamingAssets/LastShiftOpening.mp4) at the saved master volume. In a web player, select **Play intro** to start with sound. The film ends with a single desk bell and returns to Home. **Skip intro** returns to Home immediately. **Settings → Replay intro** restarts the sequence. If the film cannot play, the hotel scene presents the captioned version of the story.

- On Android, open **The Last Shift** in landscape. Choose **Tutorial → Try solo practice** for an offline shift, or **Play** for private rooms.
- **Solo Practice** starts offline with four practice characters. The player starts with their selected character and a role drawn at the start of the shift, and can switch characters with **Tab** or **Switch player** to try the employee and captive flows.
- **Private multiplayer** uses anonymous Unity Authentication and a room code. The host creates a room, friends enter the code and a guest name, and the host starts when 4–8 players have checked in. The roster shows guest names and character choices. Friends can choose the same character. Starting locks the room to late joins. All clients in a private room need the four-level protocol version to exchange match snapshots.
- Create and Join show connection progress and errors on the room form. Both use secure WebSockets to reach Relay through the linked **The Last Shift** Unity Cloud project.
- **Role assignment** is private. When the host starts the shift, the game randomly assigns one conspirator for 4–6 players and two for 7–8 players. The host runs the match rules and sends each client the state that player can see.

Customize shows the same 3D face and hair that coworkers see during a shift. Rowan has a flecked beard, Ellis has copper curls, Mara wears a side braid, and Jules wears round glasses. [View the wardrobe cast](Concepts/Wardrobe-Cast.png) or [see the four-level lobby in practice](Concepts/Four-Level-Hotel.png).

## Match timeline

Everyone spawns in the ground-floor Lobby as their selected character wearing their assigned hotel uniform. Each player privately sees their allegiance, job and first station for four seconds. Then movement, abilities and the first three-minute shift start together. Two one-minute Night Audits separate the three shifts. A one-minute Dawn Verdict follows the last shift.

### Hotel and work orders

Two public stairwells link the ground floor (Lobby, Maintenance, Security, Laundry), first floor (Guest Rooms 101 and 102, Housekeeping, Linen Store) and second floor (Suites 201 and 202, Communications, Roof Plant). The cutaway camera follows the occupied level. Use the context action at a landing to change floors. Every public room has a brass-framed grille in its outer corner. Walk to it during a shift and select **Enter basement vent** with **Use** or **E**. Passage takes two seconds and completes even with the joystick held. At the basement junction, cycle the destination with **Next action** and confirm with **Use**. A pocketed hostage requires an active emergency. Employees can inspect or clean grilles.

Open Work Orders to locate the next station for each shared order. Janitors clear grilles and obstructions, laundry attendants collect, wash and deliver linen, engineers fetch fuses and repair breakers, housekeepers service rooms and return carts, desk clerks verify requests and route calls, and security officers test alarms and inspect terminals. Each job has a standard uniform shared by everyone assigned to it, including conspirators working a cover job. Stride and arm swing follow actual travel distance, and characters accelerate when they start walking. The host deals distinct jobs first. Any coworker can take an available order. A specialist step takes two seconds and assistance takes four. Carry supplies to the next station to advance the order.

Each shift offers five to nine orders according to lobby size. Completing orders restores Power, Guest Safety and Communications. Each service needs one order per player above two, accumulated across shifts. At Lobby dispatch, the conspirators share one revision per shift. They can redirect the final destination of an unclaimed order. Security records the original destination, replacement and time. A witness can help connect the revision to a suspect.

### Capture and rescue

Inside the basement, the conspirator arrives on a bronze floor grille at the vent junction. Brass arrows along the tunnel point toward a violet seal in the ritual chamber. The junction carries the exit choices and the seal marks the hostage delivery point.

1. Shrink a nearby employee during work, before the final 45 seconds. One shared hostage slot prevents simultaneous captures. The victim drops a personal belonging. Inspecting it records their identity, floor, room and capture time.
2. A pocketed victim can use one move per capture. Loosen seam shortens the 45-second escape timer by five seconds. Kick clasp rings in the carrier’s room and adjoining rooms on the same floor.
3. Trigger the 25-second emergency, enter a grille, cross the basement tunnel and interact with the ritual station before either deadline. A pocketed captive who escapes underground reappears at the last upstairs entry grille.
4. Delivery binds the captive to an upstairs service object. A distress signal identifies its floor. Inspect the belonging and read Security records to learn the room. When the emergency ends, an employee can spend four uninterrupted seconds breaking the anchor. The captive returns beside it. A delivered captive can stall the ritual once.

### Audits and victory

Compare witness accounts, work revisions and belongings during audits. A majority restricts a suspect’s Maintenance access and its vent for the next shift. The emergency ends at audit and the ritual pauses. A completed ritual immediately wins for the conspirators. At dawn, employees win if all three services are online. Any offline service gives the conspirators the win. The verdict separately records how many conspirators the players identified. A mid-match disconnect ends a private round as a no-contest.

## Planned accounts and public multiplayer

The first private demo uses the current guest flow. Persistent accounts are planned before public matchmaking.

1. A player signs in with a managed provider. The provider handles credentials and account recovery. The game identifies the account by its verified permanent player ID.
2. A first-time player claims one public username of 3–16 letters, numbers, or underscores. The backend reserves the normalized name atomically. For example, `Night_Shift` and `night_shift` are the same reservation. If the name is taken, the player chooses another before entering a room.
3. A returning player signs in and loads their existing profile. The multiplayer host uses the username verified for that account in the lobby, chat, named evidence, and voting. The game database initially holds the player ID and claimed username.
4. Match roles remain private. Mask Badge can still produce an anonymous Maintenance entry, and Solo Practice remains account-free.

## Verification and next playtest

The wardrobe, opening fallback and match use the same eight Blender exports. The editable [cast scene](<Art/Characters/The Last Shift - Cast.blend>) includes the packed texture and reference sheets.

Unity Editor Play Mode rendered all eight revised wardrobe models and carried the saved selection into solo practice. Check the new faces and clothing from the hotel camera on a phone during the next device playtest.

The offline suite passes all 15 scenarios. Four-level checks exercise fresh draws at 4, 6, 7 and 8 players, all twelve upstairs grilles, private sight and sound, simultaneous claims, specialist and assistant timings, both pocket choices, underground escape, delivery, upstairs rescue, ritual pause at audit, and all three victory conditions.

Four independent Unity Editor clients created and joined a private Relay room, saw a four-player roster and entered the first shift with exactly one conspirator and four different jobs. A second four-client room exercised capture and Loosen seam through the normal client action channel. The host accelerated the clock through escape and dawn. All four clients received the same offline-service victory and conspirator reveal. Solo practice has also run in Editor Play Mode. Mixed-device and seven- or eight-client live rounds remain outstanding.
In the corner-vent regression test, a conspirator entered and returned through every room while movement input remained held. Unity Editor solo practice also exercised the Lobby grille through the on-screen Use action. Private multiplayer clients need the same uniform-capable protocol version.
