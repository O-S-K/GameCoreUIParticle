# GameCore UI Particle - Demo

One script, no scene files, no art assets.

## Run it

1. Import the sample from **Package Manager > GameCore UI Particle > Samples > Demo**.
2. Create an empty scene (**File > New Scene > Empty**).
3. Create an empty GameObject and add the **UIParticleDemo** component (`Add Component > GameCore > UI Particle Demo`).
4. Press **Play**. Set the Game view to a portrait resolution (for example 1080x1920) for the intended layout.

The script builds a 1080x1920 canvas (Screen Space Overlay, CanvasScaler matching width), an EventSystem if the scene
has none, and procedural sprites at runtime.

## Coin Lab

Add the **CoinLabDemo** component (`Add Component > GameCore > UI Particle Coin Lab`) instead to try every
`UIParticleCoinStyles` style: pick a style, cycle the item (coins, gems, stars, hearts), change the count, then press
**Play** or tap anywhere in the play area to send them from that point. **Showcase** plays every style in turn.

## What it shows

| Button | Emitter | Demonstrates |
|---|---|---|
| Collect coins | `CoinCollect` preset | `FlyTo(walletIcon, count, onComplete)`; every arrival raises `ParticleArrived` and increments the wallet; the icon punches on each hit. |
| Confetti | `ConfettiBurst` preset | One-shot burst with gravity, drag, rotation and rainbow colors. |
| Explosion | `Explosion` preset | Burst, drag, size shrink, yellow-to-red color over lifetime. |
| Magic trail | `MagicDust` preset | Trails, orbital velocity; the emitter moves on a figure-eight in Canvas simulation space. |
| Masked sparkle | `Sparkle` preset inside a `RectMask2D` | Particles are clipped by UI masks like any other Graphic. |

Everything is created with `UIParticlePresets.Apply` and a few field tweaks: read `UIParticleDemo.cs` for the code.
