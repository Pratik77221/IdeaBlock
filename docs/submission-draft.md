# Draft description for the submission

Everything below is in the code today. Add a feature here only once it is built. Test it in the emulator before you submit.

**What it does**

You type a plan, and Claude works out what it rests on. It writes 30 assumptions onto wooden blocks, three to a layer, and
the tower goes up in front of you while Claude is still writing. Then you pull it apart. Loose blocks slide out, and blocks
the plan depends on feel stuck. Pull one of those and its layer cracks, the tower comes down, and you see which assumption
failed. At the end you get the plan's weakest point, its strongest point and one cheap thing to check first.

**Why it belongs in a headset**

You feel out a plan with your hands. You walk round it, knock on blocks to hear how solid they are, and pull them out
yourself. The tower is real physics, not an animation.

**How it is built**

- Unity 6 and C#, with the PICO Unity SDK in OpenXR mode.
- Rules kept apart from Unity and covered by tests.
- Claude writes the tower through a small server that holds the key. The reply is read as it streams.
- The room, blocks, textures and sounds are generated in code.
- Controllers, pinching hands and the mouse all use the same pointing code.

**Still to add by hand:** the name, the video link, the APK link, a licence, and how you used AI tools to make it.
