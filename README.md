# The Last Shift

A 4–8 player isometric horror prototype set in a twelve-room hotel with an underground lair. Employees keep the hotel running and compare evidence during Night Audits. Conspirators shrink coworkers with magic and have a short window to deliver them to the underground lair.

## Gameplay screenshots

![Four coworkers gathered in the ground-floor Lobby at the start of a practice shift](Concepts/Four-Level-Hotel.png)

*Every shift starts in the Lobby. The two public stairwells connect staff to workstations on three floors.*

| The basement junction | The ritual chamber |
| --- | --- |
| ![A conspirator standing on the bronze arrival grille beside brass arrows](Concepts/Basement-junction.png) | ![The conspirator standing inside the violet ritual seal at the far end of the tunnel](Concepts/Basement-ritual.png) |
| A corner vent opens onto this grate. The junction also lets the conspirator choose a return vent. | Brass arrows lead to the seal where the carrier can deliver a pocketed coworker. |

## Play in Unity

1. Add this folder as a project in Unity Hub and open it with Unity **6000.6.3f1**. Wait for Package Manager to finish resolving the packages.
2. Open **Assets → LastShift → LastShift**, then press Play. Choose a character in **Home → Customize**, then choose **Tutorial → Try solo practice** to run a match on one device. The game draws roles when the match starts. **Tab** or **Switch player** lets you try each side of the same match.
3. Move with **WASD** or the arrow keys. **E** interacts, **Q** shrinks an employee in range, and **G** starts the emergency while carrying someone. In the lair, the captive can press **H** to send a distress signal or **J** to stall the ritual. Android has equivalent on-screen controls.

## Try both sides

- **Work orders:** Open the panel to see job locations and progress. The staff share five routine jobs per shift at four players, with one additional job per extra player. The emergency posts separate urgent jobs.
- **Nearby sound:** A shrink makes a faint sound for players in a neighboring room. A short caption accompanies it.
- **Masked badge:** As a conspirator, choose **Mask badge** or press **F** once per shift. Your next entry into Maintenance gets a timestamped unreadable-badge entry in Evidence. Employees can compare its timing with belongings, work orders, and sightings.
- **Conspirator.** Shrink a coworker, trigger the 25-second emergency and enter a corner vent. Reach the violet seal and deliver the captive before either the emergency or the 45-second pocket timer expires.
- **Employee.** Inspect the dropped belonging and check the records in Security to locate the upstairs ritual anchor. Once the emergency ends, spend four uninterrupted seconds breaking the anchor to free your coworker.
- **Captive:** The prototype ritual takes 75 seconds of active progress. A captive can stall it once for 15 seconds. Rescue clears all progress.
- **Night Audit:** Compare clues by text or quick chat. A majority vote restricts one employee’s keycard for the next work period. At dawn, the verdict records how many conspirators the staff identified.

## Host a private playtest

Link the project to your Unity Cloud project through **Edit → Project Settings → Services**, then enable anonymous Authentication and Relay for that project. All players need builds linked to the same project. One player selects **Host private room**, shares the displayed code, and starts when 4–8 players have checked in. See the [Unity Relay setup guide](https://docs.unity.com/en-us/mps-sdk/tutorials/relay-and-ngo).

- Install Web Build Support in Unity Hub and choose **Last Shift → Build → Desktop Web**. Serve the output under `Builds/Web` over HTTPS for remote players. If your host cannot set the required compression headers, enable **Decompression Fallback** in the Web Player publishing settings before building.
- Install Android Build Support with the bundled SDK, NDK, and OpenJDK. Choose **Last Shift → Build → Android APK** and install the APK from `Builds/Android` on each test device.
- Test a mixed room first with 4–6 players, then again with 7–8. Start at least one room from each platform. Play through an escape, a delivery, a rescue, and an audit. Disconnect a client mid-match and confirm that the remaining clients see a no-contest.

## Rules checks

With the .NET 10 SDK, run `dotnet run --project Tests/Rules`. The offline harness exercises the same host-side rules used by the game.
