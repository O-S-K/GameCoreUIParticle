# GameCore UI Particle

A particle system drawn as a uGUI `Graphic`. Particles live inside your Canvas like any `Image`:

- no extra camera, no extra Canvas, no RenderTexture;
- clipped by `Mask` / `RectMask2D`, sorted by hierarchy order, faded by `CanvasGroup` alpha;
- modules modelled on Unity's ParticleSystem (emission, bursts, shapes, velocity, noise, color / size / rotation over
  lifetime, texture sheets, trails, sub-emitters, events);
- an **attractor** that flies particles to any UI or world target, the classic "coins fly into the wallet" effect;
- Edit Mode preview, presets and Scene view handles.

Package `com.gamecore.uiparticle`, namespace `GameCore.UIParticles`, Unity 2022.3+ (tested on Unity 6000.3).
The runtime depends only on UnityEngine and uGUI: no DOTween, no UniTask.

## Install

Package Manager > **+** > **Add package from git URL** (once the repository is published):

```
https://github.com/O-S-K/GameCoreUIParticle.git
```

Or add it to `Packages/manifest.json`:

```json
"com.gamecore.uiparticle": "https://github.com/O-S-K/GameCoreUIParticle.git"
```

For local development, use **Add package from disk** and pick `package.json`.

## Quick start

### From the menu

**GameObject > UI (Canvas) > GameCore Particle > (preset)** (Unity 6; `GameObject > UI` on 2022.3) creates a `UIParticleEmitter` under the selected RectTransform (or the
first Canvas, or a new 1080x1920 Canvas with an EventSystem). **Coin Collect** also creates a "Coin Target" image at the
top-right and wires it as the attractor target.

Select the emitter: it previews in Edit Mode (toggle **Preview in Edit Mode** in the inspector). Any change restarts the
preview so you see it immediately. **Presets ▾** in the inspector swaps the whole setup (undoable).

### Presets

| Preset | Look |
|---|---|
| Default | Module defaults: a simple circle emitter. |
| CoinCollect | Burst of coins pops out, then arcs into the attractor target. |
| Confetti | Continuous rainbow confetti falling from a wide line at the top. |
| ConfettiBurst | One big upward burst that tumbles down with gravity. |
| Sparkle | Looping twinkles that fade and pulse in place. |
| Explosion | Fast outward burst, yellow to red, shrinking and fading. |
| Snow | Slow flakes drifting down from a full-width band. |
| MagicDust | Orbiting glowing dust with trails. |
| RingPulse | Evenly spaced ring pulsing outward every second. |
| Fireworks | Rockets shoot up. Add a child emitter with the Explosion preset (Looping and Play On Enable off) and assign it to **Sub-Emitters > On Death**. |
| Bubbles | Bubbles rise, wobble and grow. |

From code:

```csharp
using GameCore.UIParticles;

UIParticlePresets.Apply(emitter, UIParticlePresets.Preset.Confetti);
emitter.Play();
```

### Coins to a wallet: `FlyTo`

```csharp
using GameCore.UIParticles;
using UnityEngine;

public class Rewards : MonoBehaviour
{
    [SerializeField] UIParticleEmitter coins;   // CoinCollect preset
    [SerializeField] RectTransform walletIcon;
    int wallet;

    public void GiveCoins(int amount)
    {
        coins.FlyTo(walletIcon, amount,
            onComplete: () => Debug.Log("all coins arrived"),
            onEachArrive: arrivedSoFar => wallet++);
    }
}
```

`FlyTo` sets and enables the attractor, emits `count` particles from the shape now, calls `onEachArrive` on every arrival
and `onComplete` once every particle of that call has arrived or died. The target punch-scales on each hit
(`Attractor.TargetPunch`).

To fly from a 3D object into the UI, or from the UI to a 3D object: `emitter.SetAttractorTarget(worldTransform, camera)`
(`camera` defaults to `Camera.main`).

### Coin flight styles

`UIParticleCoinStyles` turns an emitter into one of 12 ready-made "reward flies to the counter" styles. Each style only
writes module fields, so apply one and tweak the rest in the inspector.

```csharp
UIParticleCoinStyles.Apply(coinEmitter, UIParticleCoinStyles.Style.Fountain);
coinEmitter.Sprite = UIParticleSprites.Coin;                  // or your own sprite
coinEmitter.FlyTo(walletIcon, 15,
    UIParticleCoinStyles.SpreadSeconds(UIParticleCoinStyles.Style.Fountain), // 0 = all at once
    onComplete: () => SaveWallet(),
    onEachArrive: n => walletLabel.text = (start + n).ToString());
```

| Style | Look |
|---|---|
| BurstArc | Pop outward, hang for a moment, then arc into the target (the classic). |
| Slingshot | Pull back away from the target like a slingshot, then shoot in fast. |
| Fountain | Shoot up like a fountain, fall a little, then get sucked in. |
| Orbit | Circle around the source, then peel off one by one to the target. |
| Stream | One after another, following each other (uses a spread time). |
| Magnet | Scattered on a wide ring, pulled in faster and faster. |
| Wave | Snake left and right on the way to the target. |
| Supernova | A big spinning explosion that fills the screen, then everything rushes in. |
| Shower | Rain down from above, then fly to the target. |
| SpinningCoins | Fake 3D spinning coins that wobble left and right. |
| Jackpot | Many coins with golden trails and a long, showy flight. |
| FloatUp | Float up and sway like bubbles, then drift to the target. |

Where the flight starts:

- `FlyTo(target, count, spreadSeconds, ...)` — from the emitter's current position; `spreadSeconds > 0` sends them one after another.
- `FlyFromTo(fromRect, target, count, ...)` — from another UI element (e.g. the button that was pressed).
- `FlyFromWorld(worldPosition, camera, target, count, ...)` — from a point in the 3D world (an enemy, a chest).

`UIParticleSprites` has procedural `Coin`, `Diamond`, `Star`, `Heart`, `Glow`, `Disc` and `Square` sprites for prototypes.
The **Coin Lab** sample shows every style with coins, gems, stars and hearts.

### One-line flights: `UIParticleFx`

No emitter to place or pool: the service creates a nested Canvas inside the target's root canvas (sorted above popups,
and only that small canvas is rebuilt per frame), reuses idle emitters, and cleans up when disposed.

```csharp
IUIParticleFx fx = UIParticleFx.Default;            // or Core.Get<IUIParticleFx>() with GameCore
fx.Fly(UIParticleCoinStyles.Style.Fountain, buyButton, walletIcon, 15,
       onComplete: () => wallet.Save(),
       onEachArrive: n => walletLabel.text = (start + n).ToString());
fx.FlyFromWorld(UIParticleCoinStyles.Style.BurstArc, enemy.position, Camera.main, walletIcon, 8);
fx.Play(UIParticlePresets.Preset.ConfettiBurst, popupRect);
fx.Arrived += a => Haptics.Light();                 // every arrival of every flight
```

Defaults (sprite, color, sorting order, pool size, sounds) come from a `UIParticleFxSettings` asset
(**Create > GameCore > UI Particle > Fx Settings**); without one the built-in defaults are used.

### Rewards that land: counters, "+N", flashes

```csharp
// UIParticleCounter on the wallet: text + the icon coins fly to. 250 coins of value, 14 visible items:
fx.FlyToCounter(UIParticleCoinStyles.Style.Fountain, chestButton, walletCounter, 250);
```

- `UIParticleCounter` rolls the number up smoothly (unscaled time) and punches the text; each arriving item adds its share.
  Works with `Text` and, when TextMeshPro is present, `TMP_Text`.
- Every arrival bursts a few sparks on the target (`Settings.ArrivalFlash`), and `"+250"` rises from the counter at the end
  (`Settings.FloatingText`, font/color/size in the settings).

### Your own styles as assets

Tune an emitter, then **Save as Style…** in its inspector (or **Create > GameCore > UI Particle > Style**). The
`UIParticleStyleAsset` stores every module, sprite and tint (never scene references) and plays with
`fx.Fly(styleAsset, from, to, count)` or `styleAsset.ApplyTo(emitter)`. Its inspector applies it to selected emitters.

### Stretch by speed

**Main > Stretch By Speed** lays each particle along its velocity and lengthens it with speed (motion-blur look for sparks,
meteors, fast coins). `StretchAmount` = extra length per 1000 units/s, `MaxStretch` caps it.

### With GameCoreFramework

The package does not require GameCore. When `com.gamecore.framework` is installed, extra code compiles automatically
(define `GAMECORE_FRAMEWORK`):

- `UIParticleModuleInstaller` / the **UI Particle Installer** component register `IUIParticleFx` in the container:
  `Core.Get<IUIParticleFx>().Fly(...)`. Put the component next to GameCoreRoot / your AppBootstrapper (or as a child).
- Every arrival plays `ArriveSoundId` through `IAudioService` with a rising pitch, the end plays `CompleteSoundId`.
- `UIParticleArrivedEvent` and `UIParticleFlightCompletedEvent` are published on `Core.Events`.
- `UIParticleFxSettings` appears as a page in the GameCore Hub (**Packages > UI Particle**).

### Events

Every event exists as a UnityEvent in the inspector (**Events** module) and the important ones as C# events:

```csharp
emitter.ParticleArrived += arrivedSoFar => counter.text = arrivedSoFar.ToString();
emitter.Finished += e => e.gameObject.SetActive(false);
```

| UnityEvent | When |
|---|---|
| `OnPlay` | `Play()` starts the emitter. |
| `OnFinished` | Emission ended and the last particle is gone (same moment as `Finished`). |
| `OnParticleArrived(int)` | A particle reached the attractor target (same moment as `ParticleArrived`). |
| `OnFirstParticleArrived` | The first arrival of this play. |
| `OnLastParticleArrived` | Every particle emitted in this play has arrived or died. |

### Playback API

`Play(restart)`, `Pause()`, `Resume()`, `Stop(clear)`, `Clear()`, `Emit(count)`, `EmitAt(localPosition, count)`,
`Simulate(seconds)`, plus `IsPlaying`, `IsPaused`, `IsEmitting`, `IsAlive`, `ParticleCount`, `Time`, `ArrivedCount`.

## Modules

| Module | What it does |
|---|---|
| Main | Duration, looping, prewarm, start delay / lifetime / speed / size / rotation / color, gravity, simulation space (Local or Canvas), scaled/unscaled time, max particles, stop action, random seed. |
| Emission | Rate over time, rate over distance, bursts (time, count range, cycles, interval, probability). |
| Shape | Point, Circle (radius, thickness, arc, uniform), Rectangle, Line, RectTransform; direction Outward / Inward / Angle / Random with spread; offset. |
| Velocity over Lifetime | Linear X/Y, orbital, radial, drag, speed modifier. |
| Noise | Smooth turbulence with strength, frequency, scroll speed, octaves. |
| Color over Lifetime | Gradient (or random gradient) multiplied with the start color. |
| Size over Lifetime | Curve multiplier, optionally per axis. |
| Rotation over Lifetime | Angular velocity. |
| Texture Sheet Animation | Tiles X/Y, over lifetime / frames per second / random frame. |
| Attractor | Fly to a UI or world target after a delay: straight, arc or spiral path, ease curve, size over flight, target punch. |
| Trails | Ribbons behind particles: lifetime, width and color over trail, ratio, max points, own texture/material. |
| Sub-Emitters | Emit from other emitters on birth, death or arrival. |
| Events | UnityEvents listed above. |

Values marked with a **▾** button in the inspector can be a constant, a random range, a curve, or a random range between
two curves (colors: color, two colors, gradient, two gradients, random color from a gradient).

## Performance

- **One draw call per emitter**, plus one for its trails when trails are enabled (trails use their own texture/material).
  Emitters batch with the rest of the Canvas like any Graphic sharing the same material and texture.
- **Zero GC allocation per frame** in steady state: particles live in pre-allocated arrays sized by `Main.MaxParticles`
  (and `MaxParticles x Trail.MaxPoints` for trails). Keep `MaxParticles` close to what you really need.
- The emitter rebuilds its mesh every frame while alive, which also rebuilds its Canvas batch. Put frequently animated
  emitters under their own nested Canvas if the rest of the UI is large and static.
- Outside Play Mode an emitter never simulates by itself (only the inspector preview does), so scenes do not get dirty.

## Migrating from OSK-UIParticle

The old package spawned a prefab per coin and animated it with DOTween:

```csharp
// before
await UIParticle.Instance.Spawn(new ParticleSetup
{
    typeSpawn = UIParticle.ETypeSpawn.UIToUI,
    name = "Coin",
    prefab = icon,
    from = from,
    to = to,
    num = 20,
    onCompleted = () => Debug.Log("Complete")
});
```

Now: put one `UIParticleEmitter` with the **CoinCollect** preset where the coins come from (the old `from`), give it the
coin sprite, and call `FlyTo`:

```csharp
// after
coinEmitter.FlyTo(walletIcon, 20, onComplete: () => Debug.Log("Complete"));
```

| Old | New |
|---|---|
| `UIParticle.Instance` singleton + effect names | An emitter component per effect, referenced directly. |
| `prefab` (icon GameObject) | The emitter's **Sprite** (or Texture) and Color. |
| `from` | The emitter's position (move it, or use `EmitAt`). |
| `to` | `FlyTo(target, ...)`, `SetAttractorTarget(rectTransform)` or `Attractor.Target`. |
| `num` | `count` argument of `FlyTo` (or an Emission burst). |
| `onCompleted` | `onComplete` argument, `Finished` event or `Events.OnLastParticleArrived`. |
| `ETypeSpawn.WorldToUI` / `UIToWorld` | `SetAttractorTarget(worldTransform, camera)`; place the emitter over the world object. |
| `delayDrop`, `timeDrop`, `curveDrop` | Start speed + Velocity drag (the pop), then `Attractor.Delay`. |
| `timeMove`, `curveMove`, `height` / mid-point offsets | `Attractor.FlightTime`, `Attractor.Ease`, `Attractor.Path = Arc` and `Curvature`. |
| `DestroyEffect(name)` | `Stop(clear: true)` or disable the GameObject. |

No DOTween / UniTask dependency is needed any more; everything is callbacks and events.

## Limitations

- Particles are flat quads in the Canvas plane: no 3D meshes, no lighting, no collision.
- Trails are drawn as one extra batch per emitter, not interleaved per particle with the particle quads.
- `ETypeSpawn.WorldToWorld` / `WorldToWorld3D` from the old package have no equivalent: this package draws in the UI only.
- Sub-emitters are other emitters you assign; there is no automatic nested-system creation (see the Fireworks preset).
- World targets are projected every frame through one camera; for Screen Space Overlay canvases the projection uses the
  given camera (or `Camera.main`).
- Masks clip particles like any Graphic; soft masks from third-party packages depend on that package supporting
  `MaskableGraphic`.
- Edit Mode preview runs only for the selected emitter(s) and is never saved into the scene.
