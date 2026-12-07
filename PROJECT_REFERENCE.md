# The Last Shift — Project Reference

This document is the handoff context for future ChatGPT sessions working on the project. It describes the current prototype as implemented in the Unity source tree. Read this file together with `flow.md` and `decsion.md` before changing gameplay or presentation.

## Project identity

- Title: **The Last Shift**
- Genre: isometric social-deduction horror prototype
- Engine: Unity `6000.6.3f1`
- Source workspace: `C:\Users\shett\OneDrive\Desktop\Godot games\new`
- Saved Unity project: `C:\Users\shett\Unity\The Last Shift`
- Main scene: `Assets/LastShift/LastShift.unity`
- Current network snapshot protocol: `6`
- Intended room size: `4–8` players
- Current targets: Unity Editor first, then private Relay rooms, Android and desktop WebGL

## Core premise

Hotel employees keep three services running while hidden conspirators work cover jobs, secretly shrink coworkers, carry them in a pocket, and deliver them to an underground ritual chamber. Employees investigate dropped belongings, work orders, keycard records, witness cues, forged dispatch orders, and ritual-anchor evidence before dawn.

The role is selected when the match starts. A player’s selected character does not determine their allegiance. Conspirators receive an ordinary hotel job as a cover identity.

## Current match rules

### Lobby and roles

- 4–6 players receive one conspirator.
- 7–8 players receive two conspirators.
- All players start in the ground-floor Lobby.
- Every player receives a private four-second role and job reveal.
- Movement and match timers begin when the reveal ends.
- Employees and conspirators receive a primary hotel job. The host deals distinct jobs before repeating one.
- Standard job uniforms are shown after the match begins. A conspirator wears the uniform belonging to their cover job.

### Match phases

The normal schedule is:

```text
Work Shift 1: 180 seconds
Night Audit: 60 seconds
Work Shift 2: 180 seconds
Night Audit: 60 seconds
Work Shift 3: 180 seconds
Dawn Verdict: 60 seconds
```

The maximum normal round is 12 minutes. A completed ritual ends the round immediately. A mid-match disconnect ends a private round as a no-contest.

### Employee objective

Employees restore three services:

- Power
- Guest Safety
- Communications

Each service needs a number of completed orders equal to player count minus two. Progress carries across shifts. Each shift posts five to nine ordinary orders depending on lobby size, with routes that cover every service still offline.

The job sequences are:

- Janitor: sweep a grille, then clear an obstruction.
- Laundry Attendant: collect linen, load the washer, then deliver clean linen.
- Engineer: fetch a fuse, then repair a breaker.
- Housekeeper: service a room, then return the cart.
- Desk Clerk: verify a request, then route the call.
- Security Officer: test an alarm, then inspect a terminal.

A specialist station step takes two seconds. A coworker assisting with a step takes four seconds. Carrying supplies still requires the route between stations.

### Conspirator objective

The conspirators can win immediately by completing the ritual. If the ritual is incomplete at dawn, conspirators win when any service remains offline. Employees win at dawn when all three services are online. The Dawn Verdict separately records how many conspirators the employees identified.

The conspirator team can redirect one unclaimed order per shift from Lobby dispatch. Security records the original destination, revised destination and revision time. This evidence must be connected to a witness or suspect during an audit.

## Capture, pocket and rescue

- A conspirator can shrink a nearby employee during a work phase.
- Captures are disabled during the final 45 seconds of a work phase.
- Both conspirators share one hostage slot.
- A capture starts a 45-second pocket escape timer.
- The victim leaves a personal belonging at the capture location.
- Employees first see the belonging without its identity. Inspecting it reveals the person, floor, room and capture time.
- **Loosen seam** shortens the pocket timer by five seconds.
- **Kick clasp** sends a chime to the carrier’s room and adjacent rooms on the same floor.
- The carrier must trigger one 25-second emergency before entering a vent with the hostage.
- The carrier must reach the ritual station before the pocket or emergency deadline.
- If the pocket expires underground, the victim escapes beside the last upstairs entry grille.
- Delivery moves the captive into the basement ritual state and selects an upstairs ritual anchor.
- The captive can send one distress clue and stall the ritual once for 15 seconds.
- After the emergency ends, an employee can spend four uninterrupted seconds breaking the upstairs anchor.
- Rescue returns the captive beside the anchor and resets ritual progress.
- The ritual needs 75 seconds of active work-phase progress.

## Hotel layout

The hotel is a vertically stacked cutaway. The camera follows the player’s floor and hides the other decks.

| Level | Rooms | Main activity |
| --- | --- | --- |
| Ground | Lobby, Maintenance, Security, Laundry | Dispatch, repairs, records, washing |
| First | Guest Room 101, Guest Room 102, Housekeeping, Linen Store | Room service, laundry collection, carts |
| Second | Suite 201, Suite 202, Communications, Roof Plant | Switchboard, supplies, power and ventilation |
| Basement | Vent junction, service tunnels, ritual chamber | Conspirator travel, hostage delivery, ritual |

Two public stairwells connect the three employee floors. Every public room has a brass-framed vent grille in its outer corner. Each grille is connected to the basement junction.

In the basement, the arrival grille sits flush with the floor. Brass arrows lead through the narrow service tunnel to the violet ritual seal. The chamber floors and tunnel follow the walkable footprint defined in `TowerMap`.

Vent behavior currently implemented:

- Employees cannot enter the passages.
- Conspirators can enter a corner grille during a work phase.
- Entering and emerging each take two visible seconds.
- The basement action list lets the conspirator select an upstairs exit.
- Holding movement input does not cancel a confirmed vent transition.
- Nearby witnesses can receive a vent-opening or grille-opening cue subject to floor and sight rules.
- Maintenance restrictions also restrict the Maintenance vent for the next shift.

## Sight, sound and information privacy

- The host owns roles, timers, movement, captures, delivery, vent transitions, order progress, emergencies, anchors, rescue, votes and disconnect handling.
- Clients receive filtered snapshots. Hidden players have their position removed and appear as missing.
- Sight is limited by distance and walls. Stacked floors do not leak player visibility.
- Shrink cues are sent only to eligible nearby listeners.
- A player’s conspirator state is private until the final verdict.
- The carrier and captive receive pocket timing. Other employees do not.
- Job uniform data is visible for characters that are visible in the current view.

## Controls and entry points

### Unity Editor

1. Open `C:\Users\shett\Unity\The Last Shift` in Unity Hub using Unity `6000.6.3f1`.
2. Open `Assets/LastShift/LastShift.unity`.
3. Press Play.
4. Choose `Tutorial → Try solo practice`.
5. Use `Tab` or `Switch player` to inspect the other practice seats.

### Desktop controls

- Movement: `WASD` or arrow keys.
- Interact: `E`.
- Shrink nearby employee: `Q`.
- Trigger carrier emergency: `G`.
- Mask the next Maintenance badge: `F`.
- Captive distress signal: `H`.
- Captive ritual stall: `J`.
- On-screen `Next action` cycles the nearby tower action. `Use` confirms it.

### Mobile controls

The game includes a large circular movement pad and on-screen action buttons. Android build and device testing are still pending for this current four-level pass.

### Private room flow

- The room menu uses anonymous Unity Authentication and Unity Relay.
- Relay is requested over secure WebSockets.
- The host creates a six-character mixed letter-and-number code.
- Guests enter the code and a display name.
- The host starts after 4–8 clients check in.
- Late joins are locked once the match starts.

## Project structure

### Runtime rules

- `Assets/LastShift/Rules/MatchRules.cs` — phase clock, movement, roles, host authority, snapshots and victory resolution.
- `Assets/LastShift/Rules/MatchActions.cs` — capture, pocket, emergency, rescue, ritual, votes, distress and badge masking.
- `Assets/LastShift/Rules/MatchContracts.cs` — actions, settings, snapshots and player-view DTOs.
- `Assets/LastShift/Rules/TowerShift.cs` — four-level map, rooms, corner vents, work orders, jobs, service progress, uniforms and floor-aware privacy.
- `Assets/LastShift/Rules/HotelLayout.cs` — legacy single-floor layout used by older rules and shared helpers.

### Unity presentation

- `Assets/LastShift/Presentation/ShiftGame.cs` — input, solo practice, online host/client flow and protocol `6`.
- `Assets/LastShift/Presentation/ShiftHud.cs` — title flow, role reveal, work board, controls, evidence, chat, audits and results.
- `Assets/LastShift/Presentation/HotelView.cs` — camera, sight mask, player visibility, movement animation, clues and floor rendering.
- `Assets/LastShift/Presentation/TowerHotel.cs` — editable four-deck shell, public stairs, corner grille frames and lair presentation.
- `Assets/LastShift/Presentation/HotelWardrobe.cs` — eight character looks and six job-uniform variants.
- `Assets/LastShift/Presentation/FrontDesk.cs` — intro/tutorial story and menu presentation.
- `Assets/LastShift/Online/RoomTransport.cs` — Unity Authentication, Relay room creation/joining and reliable command/snapshot transport.

### Editable hotel and art assets

- `Assets/LastShift/AppIcon.png` — approved Signal Slip launcher artwork, referenced by the default icon in Unity Player Settings. Replace this PNG while retaining its `.meta` file to revise the artwork later.

- `Assets/LastShift/Resources/FourLevelHotel.json` — editable room shell and prop layout.
- `Assets/LastShift/Resources/HotelColor.shader` — hotel lighting and sight-mask shader.
- `Assets/LastShift/Resources/Cast/` — eight cast FBX models and shared atlas.
- `Assets/LastShift/Resources/ShrinkThroughWall.wav` — shrink cue.
- `Assets/StreamingAssets/LastShiftOpening.mp4` — opening cinematic when present in the project.
- `Concepts/Four-Level-Hotel.png` — Unity Play Mode reference capture.
- `Concepts/Wardrobe-Cast.png` — cast and wardrobe reference.
- `Concepts/Hotel-Gameplay.png` — earlier gameplay reference.
- `Concepts/Lobby-Noir.png` — art-direction reference.

### Documentation

- `flow.md` — player-facing flow and current match timeline.
- `decsion.md` — design decisions, rationale, impact and history. The filename is intentionally kept as the existing project filename.
- `README.md` — basic Unity launch, controls, Relay and build notes.
- `PROJECT_REFERENCE.md` — this ChatGPT handoff document.

## Verification already completed

- The offline .NET rules harness passed the full current suite, including the four-level tests.
- The current suite covers role draws at 4, 6, 7 and 8 players.
- It covers private sight, stacked-floor privacy, all 12 corner grilles, specialist and assisting work steps, simultaneous order claims, forged orders, both captive choices, underground escape, delivery, anchor rescue, audit ritual pause, service victory and no-contest handling.
- Unity Editor Play Mode reached Shift 1 with the perspective hotel camera and supported hotel shader.
- Unity solo practice used the on-screen action path to enter the Lobby corner vent and reach the basement.
- Four independent Unity Editor clients created and joined a Relay room with a four-player roster, private role assignment and private jobs.
- A second four-client room exercised capture, captive resistance, accelerated pocket escape and the Dawn Verdict.

## Current gaps and known limits

- No APK or WebGL package has been produced in this pass.
- Mixed Android/browser play has not been completed.
- Seven- and eight-client live rooms still need playtesting.
- Travel times, task counts and the 45/25/75/15-second values are starting playtest values.
- Persistent accounts, globally unique usernames and a player database remain planned. The current private demo uses anonymous Authentication and guest names.
- The game is a prototype. Visual polish, mobile readability, accessibility, server-scale matchmaking and production content remain future work.

## Guidance for the next ChatGPT session

1. Read this file, `flow.md`, and `decsion.md` before editing.
2. Preserve the host-authoritative rules and filtered snapshots.
3. Keep `FourLevels=true` in the normal practice and online match entry points.
4. Keep the source and saved Unity project synchronized after implementation work.
5. Add or update a rules test when changing timers, capture, vents, service progress, privacy or victory conditions.
6. Update both `flow.md` and `decsion.md` when a game rule or player-facing flow changes.
7. Do not generate an APK or WebGL build unless explicitly requested.
