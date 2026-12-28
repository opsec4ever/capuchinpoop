# VR monkey game (Unity 6000.3.25f1, Quest)

## Build
1. Install Unity 6000.3.25f1 with Android Build Support (SDK, NDK, OpenJDK).
2. GorillaLocomotion (MIT, Another Axiom) is already included.
3. Open this folder in Unity Hub (internet needed the first time, for packages).
4. File > Build Profiles > Android > Switch Platform.
5. **Game > Build Test Scene**, then **Game > Build Quest APK**. Output: `Builds/VRPet.apk`.

## GitHub Actions (no local Unity needed)
Push this folder as the repository root, then add these repository secrets (Settings > Secrets and variables > Actions):

- `UNITY_EMAIL` — Unity account email
- `UNITY_PASSWORD` — Unity account password
- `UNITY_LICENSE` — contents of `C:\ProgramData\Unity\Unity_lic.ulf` (Personal license; activate once in Unity Hub)
- or `UNITY_SERIAL` — Unity Pro serial instead of `UNITY_LICENSE`
- `PHOTON_APP_ID` — Fusion App ID from photonengine.com (optional; without it the APK builds but multiplayer stays off)

Run Actions > Build Quest APK > Run workflow. Download the `VRPet-apk` artifact when it finishes.

## Multiplayer (Photon Fusion 2.0.13, included)
1. At photonengine.com create an app of type **Fusion** and copy its App ID.
2. In Unity open the Fusion Hub (Tools > Fusion > Fusion Hub), paste the App ID, then build the APK.
3. Everyone installs the same APK. All players join one room automatically (up to 8).

## Play
- Push off surfaces to move. Right stick turns. Hold left Y to return to the lobby.
- Touch buttons with your hands. The computer is front-left, game modes are through the right door.
- Sandbox is WIP. Multiplayer is not added.

## Credits
- Vote map: "Gilla - Mode Lobby" by stripes (sketchfab.com/stripesvr), CC BY 4.0.
- Eternal Hell monsters (CC BY 4.0): "Gorilla Purgatory Disco" by Cgh pixel; "MY PEPSI" and "THE ABSTRACTED - PURGATORY HORROR" by nullGTH (all on sketchfab.com).
- Grass in Eternal Hell: "Gorilla Tag Forest Texture Pack" by KPMisParrot, CC BY 4.0.
