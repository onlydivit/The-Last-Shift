# The Last Shift decision log

This file records the material decisions behind the game, why they were taken, and what they affect. Whenever the user suggests a project change, record it here and update [flow.md](flow.md) with its effect on the game or project flow. Mark each entry **Proposed**, **Planned**, or **Implemented** as appropriate, and revise its status and impact when the decision changes. Keep superseded decisions as history where they explain the current design.

Impact ratings describe the scope of a decision. **High** affects the core game, player identity, or delivery across platforms. **Medium** affects a subsystem or a recurring player experience. **Low** is mostly local to development or presentation. These ratings describe expected effects, with observed results noted separately.

## Game design

The user selected Signal Slip as the current launcher icon. The anonymous portrait on a hotel ID reflects the hidden-role premise. A single default icon asset lets a future artwork change apply across targets that inherit the Unity default.

| Decision | Status | Why it was taken | Impact |
| --- | --- | --- | --- |
| A serious hotel horror game with hidden staff conspirators | Implemented | The hotel gives workers a reason to move around, complete jobs, and investigate disappearances. The human conspirator and secret ritual give the prototype its own premise within social deduction. | **High.** Establishes the setting, roles, evidence, and tense, non-graphic presentation. |
| Support 4–8 players with one conspirator at 4–6 and two at 7–8 | Implemented | Small groups can play, while larger groups get a second conspirator. A single hostage slot keeps their capture pressure bounded. | **High.** Changes team composition, rescue pressure, and balance across lobby sizes. |
| Three three-minute work periods, two one-minute Night Audits, and a one-minute Dawn Verdict | Implemented | Fixed meetings give players predictable time to compare notes while preserving stretches of uninterrupted play. | **High.** Sets a 12-minute maximum round before results. Audit votes can restrict Maintenance access for the next work period. The ritual can end the round early, while the dawn vote records how many conspirators were identified if employees survive. |
| Text and quick chat for discussions | Implemented | They give the first prototype discussion tools with a manageable scope for desktop and touch interfaces. | **Medium.** Players can share evidence and coordinate during votes. |
| Shrink and pocket a captive, leaving a belonging at the capture site | Implemented | Magical capture gives the conspirator a secret delivery objective. The dropped item gives employees a lead they can investigate. | **High.** Creates linked capture, escape, and investigation paths. A captive breaks free after 45 seconds in the pocket. |
| Use a timed emergency to reach the concealed lair | Implemented | The distraction gives the carrier a short delivery opportunity and gives staff an immediate problem to handle. | **High.** The emergency lasts 25 seconds and initially admits only the carrier. Delivery must beat both the pocket and emergency timers. |
| Give captives distress, stalling, and rescue options | Implemented | A captured player can still influence the round, and the other employees have a reason to follow the evidence. | **High.** Rescue clears ritual progress. The ritual needs 75 seconds of active work-phase progress, and the captive can stall once for 15 seconds. |
| Expand to 12 playable rooms, two corridors, and the separate underground lair | Implemented | A larger hotel provides more routes, task locations, and opportunities for players to split up. Distinct furnishings help orient players. | **High.** Changes navigation, sighting opportunities, and the distance employees travel to investigate. |
| Rotate shared work orders and scale them from five to nine per shift | Implemented | Larger teams can clear more jobs. Rotating assignments gives teams a reason to visit different areas. | **Medium.** Four players get five routine jobs, with one more per additional player. The Work Orders panel shows assignments and progress. Emergency jobs are separate. |
| Play a faint shrink cue in neighboring rooms | Implemented | Nearby players gain a reason to investigate a disappearance they may have missed. | **Medium.** The game sends a brief sound and caption to eligible listeners in adjoining areas. The cue identifies neither the actor nor the direction. |
| Let each conspirator use Mask Badge once per shift | Implemented | A named keycard entry could make it too easy to identify the conspirator. An unreadable badge creates a clue that employees must compare with sightings, belongings, and work orders. | **Medium.** The next successful Maintenance entry records the time and an unreadable badge. The ability hides the name on that entry and leaves the usual access restrictions in effect. |

## Implementation and playtesting

| Decision | Status | Why it was taken | Impact |
| --- | --- | --- | --- |
| Build the prototype in Unity with a procedural isometric view | Implemented | The project began without an engine dependency. Unity supported the agreed WebGL and Android targets and offered Relay for the first private test. The isometric view helps keep rooms and players readable while the hotel layout is still changing. | **High.** Sets the engine, camera, art approach, and input design. |
| Target desktop browsers through WebGL and phones through native Android | Planned | This covers the requested browser and mobile audiences with two defined targets for early testing. | **High.** Requires cross-platform connection and input testing. Build commands exist and mixed-platform playtests are pending. |
| Use private room codes and a host-authoritative Unity Relay match | Implemented | Invited groups can try the game with a shared code. A single host can resolve timers, actions, and votes consistently. | **High.** The host controls rules and gives each client its own view of secret information. A mid-match disconnect ends the round as a no-contest. Live multiplayer still needs a playtest. |
| Provide Solo Practice with four seats and a switch-player control | Implemented | One person can check the different roles, work orders, and evidence before assembling a group. | **Medium.** Unity Play Mode can exercise the game offline. The saved project has been checked in Play Mode, and the latest rules suite passed 12 scenarios. |
| Test one complete four-player private match before mixing platforms | Planned | A small group can find confusing objectives, unclear evidence, and balance problems before adding browser and Android variables. | **Medium.** Orders the playtests from Solo Practice to a private Windows match, then mixed-platform and larger lobbies. |
| Update the multiplayer packages for Unity 6000.6.3f1 | Implemented | The original package versions hit compiler errors against this editor. | **Medium.** Netcode for GameObjects 2.13.3 and Multiplayer Services 2.4.1 restored a working Unity compile. |
| Include the default Unity UI shader in player builds | Implemented | The game creates its menus and controls at runtime. The Android build omitted the shader they use, and the start menu appeared as a solid pink rectangle on a Samsung phone. | **High.** Packages the shader used by menu text, buttons, and in-game controls. The Android smoke test checks that tapping **Solo practice** starts the first shift. |

## Hotel playtest revisions

**Playable art direction.** Following the [painted lobby study](Concepts/Lobby-Noir.png), the player requested a cartoon-like 3D hotel with the atmosphere of the supplied reference. A closer, fixed-angle perspective camera shows faces and outfit details. Cutaway walls preserve navigation, and the lighting uses the same wall-limited sight mask as the previous view. The corridor doors, security pinboard and captive chamber give the rooms recognizable landmarks. Phone readability still needs a device playtest.

The opening uses the four named practice characters so the disappearance and rescue have a recognizable cast. The 30-second sequence can be skipped or replayed. Home separates private play, saved control and audio preferences, and tutorial practice. Public matchmaking stays visibly locked until available. Private rooms show only mixed six-character service-issued codes so a shared invitation can be used directly by another device. These changes affect every new launch and room invitation.

| Decision | Why | Impact |
| --- | --- | --- |
| Limit sight to 7.5 units and let solid walls block it | A witness should have to stand where the incident is visible. | High. The host hides unseen coworkers’ coordinates and local clues. The distant floor plan stays dim for navigation. |
| Use a 206-unit circular movement pad | The small square control was awkward to locate with a thumb. | Medium. The larger circular hit area supports dragging in any direction. |
| Use rounded figures and individual uniforms in the first art pass (superseded) | Players needed to recognize hotel staff at phone scale. | Medium. The current wardrobe retains the rounded silhouettes and replaces occupational uniforms with everyday clothes. |
| Let players choose a character at Home | Players wanted to play as the opening cast and meet similar characters. A preview of the actual game model lets them recognize the same face during a shift. | High. Four film-inspired figures and four additions wear distinct casual outfits. The device remembers the choice, and the host shares it with the room. |
| Reshape the playable cast around the opening film | The first casual models looked blocky next to the actors in the film. The porter’s beard and heavier jaw, the cook’s curls, the housekeeper’s braid and the clerk’s glasses carry their likeness across the change of clothes. | High. Continuous clothing and face contours, softer lighting and moving limbs carry through from the wardrobe to all eight playable figures. |
| Draw roles only when the match starts, including solo practice | Players should be able to choose any character without revealing a role or deciding which side they play. | High. The role draw depends on the match seed and player count. Friends can share a look and still receive different roles. |
| Label the concealed stair and prioritize entry and delivery interactions | The playtest did not make the Maintenance route or the conditions for entry clear. | High. An eligible carrier sees an explicit action at each station. |
| Explore an app icon and a separate in-game wordmark | The home screen needs a simple symbol, while the title screen has room for lettering. | Proposed. Canva can be used to draft both from shared original artwork. |
| Give the opening film a cooler grade and original hotel sound effects | The faint shrink chime and falling badge teach the audience what a nearby witness could notice. A receding alarm helps establish the distance between the lobby and the lair. | Medium. The 30-second cut adds atmosphere while preserving the timing of the clues and the anonymity of the carrier. |
| Package the current film with the game and use it for launch and replay | A bundled MP4 lets the private demo show the same opening offline. A play button on the web lets the user start the soundtrack, and the existing staged story covers playback failures. | High. The film becomes the first story players see and adds about 21 MB of media to the project. Replacing it later leaves the menu flow intact. |

The cast moved to editable Blender models because the earlier procedural figures lost facial likeness and costume detail at wardrobe distance. A shared painted texture covers the front and back of all eight figures. Separate shoulder and hip pivots let Unity use the existing walk cycle. This changes every playable appearance while keeping each character’s saved selection ID.

## Player accounts

Both ends of a private room explicitly request Relay over secure WebSockets so a native host and browser guest use compatible transport settings. Connection errors appear on the active room form so staff can correct a mistyped code or identify a service setup problem before retrying.

The saved game uses its own **The Last Shift** cloud project in the **shettydivit18** organization. This keeps its rooms separate from other games and gives every client the same multiplayer backend. Two independent editor clients verified room creation, code-based joining, and roster synchronization through that project.

| Decision | Status | Why it was taken | Impact |
| --- | --- | --- | --- |
| Keep the private demo on guest names and add permanent accounts before public matchmaking | Planned | Friends can enter the first demo quickly. Public play needs a stable identity so players can tell accounts apart across matches and devices. | **High.** Solo Practice stays account-free. The current prototype has anonymous Unity sign-in and client-supplied lobby names. Permanent account sign-in is a future flow. |
| Use managed sign-in and store a minimal game profile | Planned | A managed provider can handle credentials and recovery. The game only needs a durable player ID and username for the first account version. | **High.** The backend verifies ownership of the player identity and supplies the username used in multiplayer. The game profile database holds no passwords. |
| Give each account one globally unique public username | Planned | Duplicate names are hard to distinguish in chat, evidence, and votes. A consistent name lets players recognize the same account across rooms. | **High.** The backend reserves a case-insensitive name of 3–16 letters, numbers, or underscores. `Night_Shift` and `night_shift` are the same claim. Lobby, chat, votes, and named evidence use the verified username. The conspirator role remains private and Mask Badge still anonymizes an entry. |

## Four-level hotel prototype

| Decision | Why | Gameplay impact |
| --- | --- | --- |
| Stack three public floors above a private basement and provide two public stairs | Staff need route choices and witnesses need a clear sense of place. | Floor-aware sight, sound and clues distinguish vertically overlapping rooms. Each of the twelve grilles connects to one junction. |
| Deal private allegiance and cover jobs at match start, with a four-second reveal | A chosen outfit or a visible work assignment should preserve uncertainty. | Staff and conspirators can perform identical tasks. Everyone gets their first objective before the clock starts. |
| Scale orders and service targets with the roster, and allow slower assistance | Small lobbies cannot field every specialty. | Every route is playable. Travel and specialist speed still reward coordination. Unfinished services can cost the team the match. |
| Allow one traceable dispatch forgery per team per shift | A conspirator needs a way to divert a coworker without making an order impossible. | A revised destination still gives credit. Security and witness testimony can expose tampering. |
| Give captives a choice between time and sound | A captured player needs agency during transport. | They can shorten the escape window or alert nearby staff. Underground escapes return to an upstairs grille. |
| Link a delivered captive to an upstairs anchor | Employees need a rescue route while the basement remains exclusive to conspirators. | A distress floor, belonging and Security trace guide the search. Rescue takes four uninterrupted seconds after the emergency. |
| Resolve service restoration separately from the Dawn Verdict | An accurate accusation and a functioning hotel measure different team successes. | Either a completed ritual or an offline service can give conspirators victory. The verdict records identification separately. |

## Corner vents, staff uniforms and walking

The basement arrival and delivery landmarks sit at floor level so characters remain visible when interacting. A bronze grate identifies the junction, arrows indicate the route through the service tunnel, and the violet seal identifies the delivery point. The cutaway walls trace the walkable boundary so players can see where the tunnel narrows.

| Decision | Reason | Impact |
| --- | --- | --- |
| Put a framed grille in the outer corner of every public room | Players had trouble finding entrances beside workstations. | The rendered opening, interaction point, emergence and emergency escape use the same coordinates. A confirmed two-second passage completes while the joystick is held. |
| Dress each character for their assigned job after check-in | Players need to recognize the specialist who can help with an order. | All six jobs have standard staff clothing. Conspirators wear the uniform of their cover job and character faces remain recognizable. |
| Tie gait to distance travelled | A fixed walk cycle continued at the same tempo regardless of joystick pressure or actual progress. | Starting from rest takes a short acceleration ramp. Stride, body lift and arm swing respond to travel speed. |
