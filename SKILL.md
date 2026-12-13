---
name: gamecore-uiparticle
description: How to add UI particle effects with com.gamecore.uiparticle (UIParticleEmitter, a uGUI Graphic) — presets, modules, the attractor for "coins fly to wallet", events, and performance rules.
---

# GameCore UI Particle Skill

## What it is
`GameCore.UIParticles.UIParticleEmitter` is a `MaskableGraphic`: particles are drawn inside the Canvas like an `Image`
(no camera, no extra canvas), clipped by Mask / RectMask2D, sorted by hierarchy, faded by CanvasGroup. Units are canvas
units in the emitter's local space. Depends only on uGUI; GameCore integration compiles only when com.gamecore.framework is installed (GAMECORE_FRAMEWORK).

## Create one
- Editor: `GameObject > UI (Canvas) > GameCore Particle > <Preset>` (Unity 6; `GameObject > UI` on 2022.3), or add the
  component and use **Presets ▾** in its inspector. Selected emitters preview in Edit Mode.
- Code: `UIParticlePresets.Apply(emitter, UIParticlePresets.Preset.Confetti); emitter.Play();`

## Coin collection (replaces OSK-UIParticle's `UIParticle.Instance.Spawn(...)`)
```csharp
// emitter: CoinCollect preset, placed where the coins come from; walletIcon: the RectTransform they fly to.
coinEmitter.FlyTo(walletIcon, count: 12,
    onComplete: () => wallet.Refresh(),
    onEachArrive: arrived => coinLabel.text = (start + arrived).ToString());
// From a 3D object: coinEmitter.SetAttractorTarget(chestTransform, Camera.main);
```
`Events.OnParticleArrived(int)`, `OnFirstParticleArrived`, `OnLastParticleArrived`, `OnFinished` and the C# events
`ParticleArrived` / `Finished` fire after the particle loop, so handlers may call Play / Clear / FlyTo.

## Coin flight styles
`UIParticleCoinStyles.Apply(emitter, Style.X)` then `FlyTo(target, count, UIParticleCoinStyles.SpreadSeconds(Style.X), ...)`.
Styles: BurstArc, Slingshot, Fountain, Orbit, Stream, Magnet, Wave, Supernova, Shower, SpinningCoins, Jackpot,
FloatUp. Start points: `FlyTo` (emitter position), `FlyFromTo(fromRect, ...)`, `FlyFromWorld(worldPos, camera, ...)`.
Restyle only an emitter with nothing in flight (ParticleCount == 0 and !HasPendingFlights), or keep a small pool.

## Prefer the service for reward flights
`UIParticleFx.Default.Fly(style, from, to, count, onComplete, onEachArrive)` (or `Core.Get<IUIParticleFx>()` with GameCore)
instead of placing emitters by hand: it draws on a nested sorted Canvas (above popups, cheap rebuilds) and pools emitters.
With GameCoreFramework: add the **UI Particle Installer** component (or `container.Install(new UIParticleModuleInstaller(settings))`);
arrivals then play `UIParticleFxSettings.ArriveSoundId` via IAudioService and publish `UIParticleArrivedEvent` /
`UIParticleFlightCompletedEvent`. GameCore code lives under `#if GAMECORE_FRAMEWORK`; the package must keep compiling without it.

## Landing juice and custom styles
`fx.FlyToCounter(style, from, counter, amount)` with a `UIParticleCounter` (rolling number, punch) adds each item's share and
shows "+amount"; arrivals flash on the target. Designers save tuned emitters as `UIParticleStyleAsset`
(inspector "Save as Style…") and code plays them with `fx.Fly(styleAsset, from, to, count)`.
`Main.StretchBySpeed` stretches particles along their velocity.

## Rules
- One emitter = one draw call (+1 when Trails are on). Keep `Main.MaxParticles` as low as the effect needs; trails cost
  `MaxParticles x Trail.MaxPoints` points.
- Steady-state ticking allocates nothing; do not add per-frame callbacks that allocate.
- Use `Main.TimeMode = Unscaled` for UI that must animate while the game is paused (default).
- `Main.RandomSeed != 0` makes an effect identical every play (useful for tests and trailers).
- Fireworks-style effects: a child emitter (Looping and Play On Enable off) assigned to `SubEmitters.OnDeath`.
- Do not copy code from third-party particle assets into this package.

## Tests
`Tests/EditMode/UIParticleEmitterTests.cs` drives the emitter with `Simulate(seconds)` (fixed 1/60 steps, seeded), so
counts, attractor arrivals, sub-emitters and the zero-allocation tick are deterministic.
