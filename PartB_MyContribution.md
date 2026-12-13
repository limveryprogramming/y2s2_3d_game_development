# Part B – Individual Contribution (Lim Zhen Xing)

Game: **Back to KeyKey** · Git account: `propromaxlim` (87 commits, 2026-11-04 → 2026-12-13)

> Evidence: every script below was committed by `propromaxlim`. Check with
> `git log --author=propromaxlim --name-only`.

---

## 1. Core Gameplay Logic & State Loops

**Night loop (win / lose / restart)**
- `GameManager/NightManager.cs` – the night clock (12 AM → 6 AM). Raises the events `HourChanged`, `NightCompleted` (win: survive to 6 AM) and `NightFailed` (lose: jumpscare). Holds a per-hour schedule that allows or blocks each animatronic, plus an **overtime** state after 6 AM.
- `GameManager/NightFailRestart.cs` – listens for `NightFailed`, fades out and restarts the night.
- `GameManager/NightClock.cs`, `NightClockText.cs`, `NightHour.cs` – live clock on the HUD.

**Mission state machine**
- `GameManager/Objective/NightObjective.cs` – a static state machine (`ObjectiveStage`: GoToStoreRoom → TurnOnPower → GetFood → Cook → Exit → Done, plus TurnOffPower in overtime). It is static, so it survives scene changes.
- Event-driven triggers that advance the stage: `ObjectiveOnSceneEnter`, `ObjectiveOnPowerOn`, `ObjectiveOnFoodPickup`, `ObjectiveOnCooked`, `ObjectiveOnBagFilled`; `ObjectiveText.cs` shows the current goal.

**Animatronic AI (enemy states)**
- `Animatronic/AnimatronicBase.cs` – abstract base for all animatronics: activation, contact jumpscare, player lock/unlock, reset, `Activated` / `Jumpscared` events.
- `Animatronic/AnimatronicPhaseLogic.cs` – phase state machine (`Waiting → Approaching → Attacking → Cooldown → Failed`) with teleport and walk attacks and an abstract `IsDefenseSuccessful()` check.
- `Animatronic/AnimatronicDice.cs` – difficulty system: each animatronic rolls a dice against its level (0–20), with a guarantee counter.
- Three characters built on the base: `Sheepy/SheepyAnimatronic.cs`, `Bearly/BearlyAnimatronic.cs`, `KeyKey/KeyKeyAnimatronic.cs` (KeyKey talks and places orders: `KeyKeyDialogue.cs`, `KeyKeyOrderUI.cs`).
- `Animatronic/NavMover.cs` – NavMeshAgent wrapper for movement and re-pathing.
- `GameManager/AnimatronicLevelManager.cs`, `NightLevelSettings.cs`, `CustomNightSettings.cs` – per-night difficulty, loaded from JSON / ScriptableObjects.

**Progress / save**
- `GameManager/GameProgress.cs`, `SaveSystem/SaveSystem.cs`, `SaveData.cs` – 3 save slots, new game / continue / next night / finish game.
- `GameManager/FreezerNightGate.cs` – night-specific gate for the freezer room.

## 2. Code Structure

- **Inheritance + abstraction:** `AnimatronicBase` → `AnimatronicPhaseLogic` → Sheepy / Bearly / KeyKey; subclasses only override `Tick()` and `IsDefenseSuccessful()`.
- **Events / delegates for decoupling:** `NightManager` (`HourChanged`, `NightCompleted`, `NightFailed`), `AnimatronicBase` (`Activated`, `Jumpscared`), `SceneDoor` (`LockStateChanged`, `LockedAttempt`, `Opened`), `PlayerController` (`OnSpeedChanged`), `SaveSystem.SlotsChanged`, `BreakerSparks.SparksBurst`, `RainController.IntensityChanged`. Sound, lights and UI subscribe to these instead of being called directly.
- **Interfaces:** `ISceneDoorRequirement`, `ISceneDoorOpenOverride` (e.g. `FullBagDoorRequirement`, `HeldBagDoorRequirement`) – doors accept new rules without changing `SceneDoor`.
- **Data-driven with ScriptableObjects:** `SheepySettings`, `BearlySettings`, `KeyKeySettings`, `JumpscareCameraSettings`, `PhaseAttackSettings`, `AnimatronicProfile`, `NightConfigSO`.
- **Encapsulation:** `[SerializeField] private` fields with read-only properties; enums (`AnimatronicId`, `ObjectiveStage`, `GameRoom`) instead of strings.
- **Editor tools** (`Assets/Editor/`) that build scenes and prefabs in a repeatable way: `AnimatronicSetup`, `GameLoopSetup`, `FreezerRoomSetup`, `KitchenDoorSetup`, `HallwayDoorSetup`, `RoomLightsSetup`, `AnimatronicDebugMenu`, `ObjectiveDebugMenu` and others.

## 3. Camera System and Player Control

- `Player/PlayerController.cs` – first-person movement and mouse look (CharacterController + new Input System), `Teleport()`, speed changes, look sensitivity setting.
- `Player/PlayerInputActions` – input map; left click = `Player/Interact` for every interaction.
- `Player/PlayerCameraPointerScript.cs` (shared with Zetton) – raycast interaction, pickup / drop, paper bag held in front of the camera.
- `Animatronic/JumpscareCameraRig.cs` + `JumpscareCameraSettings` – **gameplay-driven camera switching**: on a jumpscare the view switches from the player camera to a Cinemachine jumpscare camera, hides the player body, locks control, then restores everything. Two modes:
  - *Animated camera*: plays the animatronic's own camera clip with its own FOV (`animatedFieldOfView`).
  - *Procedural*: the camera stands in front of the face bone, **FOV zoom** from 60 → 42 for tension, and **Perlin-noise camera shake** (`shakeAmount`, `shakeFrequency`).
  - All values are tuned per animatronic in a ScriptableObject.
- `Map/Door/SceneTravel.cs`, `PlayerSpawnPoint.cs` – places the player and camera correctly after each scene change.
- `UI/ScreenFader.cs`, `MainMenu/NightTransition.cs`, `Room3D/MenuIntroCinematic.cs` – fades and the intro cinematic camera.
- `GameManager/CursorManager.cs`, `Player/Crosshair.cs`, `Player/AudioListenerGuard.cs`.

## 4. Game Level Architecture and Environmental Setup

- **Scenes built:** MainMenu (3D parking lot), Tutorial, Hallway, StoreRoom, FreezerRoom, Kitchen.
- **Doors and room flow:** `SceneDoor.cs` (hold left click to open, lock by objective, hold ring + hint text), `AnimatronicDoor.cs`, `KitchenDoor.cs`, `ClockOutDoor.cs`, `DoorSfx.cs` (door sounds and animation).
- **Room mechanics:** `StoreRoom/StoreRoomManager.cs` + `ElectricDevice.cs` (power lever 0 → 100 %), `FreezerRoom/FoodRack.cs`, `Kitchen/KitchenManager.cs`, `KitchenPaperBag.cs`.
- **Lighting:** `Lighting/PowerLights.cs` (lights flicker while charging, full when powered, black-out after the night), `FlickerLights.cs`, `RoomBlackout.cs`, `JumpscareLights.cs`, `JumpscareFlicker.cs`, `LightFixture.cs`, `BlobShadow.cs`; skybox set up.
- **Animatronic level layout:** `AnimatronicPoints.cs` (waypoints / stops), `AnimatronicActivationZone.cs` (trigger areas), NavMesh baked per room.
- Props: freezer racks and models, kitchen props, car and parking lot.

## 5. Particle Systems

| System | Where | Modules used | Trigger |
|---|---|---|---|
| **Breaker sparks** (`BreakerSparks.cs`, `BreakerSparksSetup.cs`) | StoreRoom power lever | Sub-Emitters, Collision, Color over Lifetime, Size over Lifetime | Script: bursts while the lever is pulled and on power on / off (`SparksBurst` event) |
| **Freezer cold mist / vapor / frost motes** (`FreezerMistSetup.cs`, materials `ColdMist`, `ColdVapor`, `FrostMote`) | FreezerRoom | Color over Lifetime, Size over Lifetime, Noise | Scene ambience |
| **Rain** (`Weather/RainController.cs`, `TutorialRainSetup.cs`, `RainDrop` / `RainSplash` / `RainRipple` materials) | Tutorial / outside | Sub-Emitters (splash on hit), Collision, Color over Lifetime, Size over Lifetime | Script: `SetIntensity()`, random gusts, follows the player |
| Main menu atmosphere (`MainMenuAtmosphereSetup.cs`, shared with Jian Xun) | MainMenu | Color over Lifetime, Noise | Scene ambience |

## 6. Music and Sound

- `Map/Door/DoorSfx.cs` – door open / locked rattle sounds, played from `SceneDoor` events.
- KeyKey voice: `Audio/BabbleVoice.cs` (generates a "babble" voice clip from text at runtime), `KeyKeyVoiceSet.cs`, voice settings with a **random pitch range** in `KeyKeySettings`.
- `GameManager/SheepyHourAnnouncer.cs` + `SheepyHourLines` – Sheepy voice lines each hour, triggered by the `HourChanged` event.
- Animatronic sounds (footsteps / jumpscare) in Sheepy, KeyKey and `AnimatronicDoor`, routed through the AudioManager's SFX mixer group.
- Rain loop sound linked to rain intensity in `RainController.cs`.
- `MainMenu/AudioManager.cs` – set up early (simple menu / fix main menu); the AudioMixer with exposed BGM / SFX volume was mostly done in Zetton's "Big update".
- `UI/Subtitles.cs` – subtitles for the voice lines.

---

### Notes before submission
- **Contract:** the signed allocation gave me *Level Architecture* + *Camera & Player Control*; Core Gameplay was Sia's and Particles / Audio were Jian Xun's. If the split changed, get the tutor's written approval.
- **Camera:** FOV zoom, camera shake and camera switching are covered by the jumpscare camera. Walking itself has no head bob or sprint FOV; this is optional, not required by the rubric.
- `FreezerNightGate.cs`, `RainController.cs` and `TutorialRainSetup.cs` are not committed yet, so they are not in the git evidence until you commit them.
