# IdeaBlock

Type a plan. Claude turns it into a wooden tower of 30 blocks, and each block is one assumption the plan rests on.
Pull blocks out to find out what the plan can do without. When the tower falls, it tells you which assumption failed and
what to check first.

A tabletop game in a virtual room for PICO OS 6, made with Unity.

## How it works

- The tower has ten layers, and each layer is something the plan needs. Three blocks hold up each layer.
- Every block has a strength from 1 (a pure guess) to 5 (well supported).
- A layer holds if what is left is balanced (the middle block, or both sides) and adds up to at least 5.
- Pulled blocks go back on top. Blocks a layer can't spare feel stuck, and pulling one out brings the tower down.
- Knock on a block to hear it: weak assumptions sound dull and strong ones ring.

## Open it

1. Install Unity **6000.3.25f1** with Android Build Support (SDK, NDK and OpenJDK).
2. Install Git, because Unity downloads PICO's SDK from GitHub.
3. In Unity Hub choose **Add project from disk** and pick this folder. The first import takes a while.
4. Open `Assets/IdeaBlock/Scenes/Main.unity` and press Play.

No headset is needed in the editor. Point with the mouse, click a block to read it, hold and drag to pull it out, and
hold the right button to walk round the tower.

## Run it in the PICO emulator

1. Choose **IdeaBlock > Build APK for PICO**. The result is `Builds/ideablock.apk`.
2. With [pico-cli](https://www.npmjs.com/package/@picoxr/pico-cli) (Node 20 or later):

   ```
   npm install -g @picoxr/pico-cli
   pico-cli emulator doctor
   pico-cli emulator install --version 6.3 -y
   pico-cli emulator create --version 6.3 -y
   pico-cli emulator start --version 6.3
   pico-cli app install Builds/ideablock.apk
   pico-cli app launch com.ideablock.app
   ```

3. `pico-cli emulator input mode controller_right` points with a controller, and `eye_hand` with a pinching hand.

## Let Claude build towers

The three ready-made plans work offline. Typed plans need the small server in `server/`, which holds the Claude key so
that it is never inside the APK.

```
cd server
npm install
ant auth login   # or set ANTHROPIC_API_KEY, ant CLI: https://platform.claude.com/docs/en/cli-sdks-libraries/cli/quickstart
npm start
```

For the emulator, forward the port so that the app can reach your computer: `adb reverse tcp:8787 tcp:8787`.

So that judges can type plans too, host the server somewhere public over HTTPS and put its address in
`Assets/IdeaBlock/Resources/ideablock-settings.json` before building. `DAILY_TOWERS` caps how many towers it makes in a day
(200 by default). It also allows four a minute from one address, and behind a hosting proxy everyone may share one address.

## Where things are

| Feature | Code |
| --- | --- |
| Rules: when a layer holds, which block breaks | `Assets/IdeaBlock/Core/TowerRules.cs` |
| The state of a game, pulling and stacking | `Assets/IdeaBlock/Core/TowerState.cs` |
| Weakest and strongest points | `Assets/IdeaBlock/Core/Verdict.cs` |
| Why it fell, in words | `Assets/IdeaBlock/Core/Narrator.cs` |
| Reading Claude's reply while it streams | `Assets/IdeaBlock/Core/PlanReader.cs` |
| Asking Claude, ready-made plans, last tower | `Assets/IdeaBlock/Game/PlanArchitect.cs`, `server/` |
| Block physics, tight and loose pulls, collapse | `Assets/IdeaBlock/Game/TowerPhysics.cs` |
| Controllers, pinching hands, mouse | `Assets/IdeaBlock/Game/PointerRig.cs` |
| Typing in the room | `Assets/IdeaBlock/Game/PlanTyper.cs` |
| Knocks, creaks and crashes, made in code | `Assets/IdeaBlock/Game/SoundKit.cs` |
| Game flow and panels | `Assets/IdeaBlock/Game/GameDirector.cs`, `Panel.cs` |
| Tests (Window > General > Test Runner) | `Assets/IdeaBlock/Tests/CoreTests.cs` |

## Status

This is a first base version.

- Checked: the scripts compile against Unity 6000.3 libraries, and the rules pass their tests.
- **Not yet run:** the project has not been opened in the Unity editor, built into an APK or tried in the emulator.
- Hand input is wired up but unconfirmed in the emulator.
- Not built: passthrough, multiplayer, voice input.

Project and XR settings start from [PICO's OpenXR template](https://github.com/Pico-Developer/PICO-Unity-Project-Templates).

## Credits

Made by [Pratik77221](https://github.com/Pratik77221), with Claude as coding assistant.
