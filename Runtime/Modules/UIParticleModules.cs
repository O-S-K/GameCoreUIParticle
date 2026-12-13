using System;
using UnityEngine;
using UnityEngine.Events;

namespace GameCore.UIParticles
{
    // =====================================================================================================
    // Value types used by the modules. Field names are a stable contract: the editor and saved prefabs use them.
    // =====================================================================================================

    public enum UIParticleValueMode { Constant = 0, RandomBetweenTwoConstants = 1, Curve = 2, RandomBetweenTwoCurves = 3 }

    /// <summary>A float that is a constant, a random range, or a curve (evaluated over the emitter's duration or the particle's life).</summary>
    [Serializable]
    public struct UIParticleValue
    {
        public UIParticleValueMode Mode;
        public float Min;
        public float Max;
        public AnimationCurve CurveMin;
        public AnimationCurve CurveMax;
        /// <summary>Multiplies curve values.</summary>
        public float CurveScale;

        public static UIParticleValue Constant(float value) => new UIParticleValue { Mode = UIParticleValueMode.Constant, Min = value, Max = value, CurveScale = 1f };
        public static UIParticleValue Range(float min, float max) => new UIParticleValue { Mode = UIParticleValueMode.RandomBetweenTwoConstants, Min = min, Max = max, CurveScale = 1f };
        public static UIParticleValue FromCurve(AnimationCurve curve, float scale = 1f) => new UIParticleValue { Mode = UIParticleValueMode.Curve, CurveMin = curve, CurveMax = curve, Min = 0f, Max = 0f, CurveScale = scale };

        /// <summary>Value at normalized time <paramref name="t"/> (0..1) with the random factor <paramref name="random01"/>.</summary>
        public float Evaluate(float t, float random01)
        {
            switch (Mode)
            {
                case UIParticleValueMode.RandomBetweenTwoConstants:
                    return Mathf.Lerp(Min, Max, random01);
                case UIParticleValueMode.Curve:
                    return (CurveMin != null ? CurveMin.Evaluate(t) : 0f) * CurveScale;
                case UIParticleValueMode.RandomBetweenTwoCurves:
                    float a = CurveMin != null ? CurveMin.Evaluate(t) : 0f;
                    float b = CurveMax != null ? CurveMax.Evaluate(t) : a;
                    return Mathf.Lerp(a, b, random01) * CurveScale;
                default:
                    return Min;
            }
        }

        /// <summary>Largest value the setting can produce (used for warm-up and bounds).</summary>
        public float MaxValue
        {
            get
            {
                switch (Mode)
                {
                    case UIParticleValueMode.RandomBetweenTwoConstants: return Mathf.Max(Min, Max);
                    case UIParticleValueMode.Curve: return MaxKey(CurveMin) * CurveScale;
                    case UIParticleValueMode.RandomBetweenTwoCurves: return Mathf.Max(MaxKey(CurveMin), MaxKey(CurveMax)) * CurveScale;
                    default: return Min;
                }
            }
        }

        private static float MaxKey(AnimationCurve curve)
        {
            if (curve == null || curve.length == 0) return 0f;
            float max = float.MinValue;
            for (int i = 0; i < curve.length; i++) max = Mathf.Max(max, curve[i].value);
            return max;
        }
    }

    public enum UIParticleColorMode { Color = 0, RandomBetweenTwoColors = 1, Gradient = 2, RandomBetweenTwoGradients = 3, RandomColorFromGradient = 4 }

    /// <summary>A color that is fixed, random between two, or read from gradients.</summary>
    [Serializable]
    public struct UIParticleColor
    {
        public UIParticleColorMode Mode;
        public Color ColorMin;
        public Color ColorMax;
        public Gradient GradientMin;
        public Gradient GradientMax;

        public static UIParticleColor Solid(Color color) => new UIParticleColor { Mode = UIParticleColorMode.Color, ColorMin = color, ColorMax = color };

        public Color Evaluate(float t, float random01)
        {
            switch (Mode)
            {
                case UIParticleColorMode.RandomBetweenTwoColors: return Color.Lerp(ColorMin, ColorMax, random01);
                case UIParticleColorMode.Gradient: return GradientMin != null ? GradientMin.Evaluate(t) : Color.white;
                case UIParticleColorMode.RandomBetweenTwoGradients:
                    Color a = GradientMin != null ? GradientMin.Evaluate(t) : Color.white;
                    Color b = GradientMax != null ? GradientMax.Evaluate(t) : a;
                    return Color.Lerp(a, b, random01);
                case UIParticleColorMode.RandomColorFromGradient: return GradientMin != null ? GradientMin.Evaluate(random01) : Color.white;
                default: return ColorMin;
            }
        }
    }

    [Serializable]
    public struct UIParticleBurst
    {
        /// <summary>Seconds after the emitter starts (within one duration loop).</summary>
        public float Time;
        public int CountMin;
        public int CountMax;
        /// <summary>How many times the burst fires (0 = every Interval forever while playing).</summary>
        public int Cycles;
        public float Interval;
        [Range(0f, 1f)] public float Probability;
    }

    public enum UIParticleSimulationSpace
    {
        /// <summary>Particles move with the emitter.</summary>
        Local = 0,
        /// <summary>Particles stay where they were born when the emitter moves (relative to the root canvas).</summary>
        Canvas = 1
    }

    public enum UIParticleTimeMode { Scaled = 0, Unscaled = 1 }

    public enum UIParticleStopAction { None = 0, Disable = 1, Destroy = 2 }

    public enum UIParticleShapeType { Point = 0, Circle = 1, Rectangle = 2, Line = 3, RectTransform = 4 }

    public enum UIParticleEmitFrom { Volume = 0, Edge = 1 }

    public enum UIParticleDirectionMode
    {
        /// <summary>Away from the shape center.</summary>
        Outward = 0,
        /// <summary>Along Angle (degrees, 0 = right, 90 = up) +/- Spread/2.</summary>
        Angle = 1,
        /// <summary>Any direction.</summary>
        Random = 2,
        /// <summary>Toward the shape center.</summary>
        Inward = 3
    }

    public enum UIParticleSheetMode { OverLifetime = 0, FramesPerSecond = 1, RandomFrame = 2 }

    public enum UIParticleAttractorPath
    {
        Straight = 0,
        /// <summary>Curved: bends sideways by Curvature x distance (random side per particle).</summary>
        Arc = 1,
        /// <summary>Corkscrew around the flight line (SpiralTurns turns, radius Curvature x distance).</summary>
        Spiral = 2,
        /// <summary>Snakes left and right across the flight line (SpiralTurns waves, amplitude Curvature x distance).</summary>
        Wave = 3
    }

    public enum UIParticleAttractorStart
    {
        /// <summary>Start flying after Delay seconds of the particle's life.</summary>
        AfterDelay = 0,
        /// <summary>Start flying at DelayNormalized (0..1) of the particle's life.</summary>
        AtLifetimeFraction = 1
    }

    // =====================================================================================================
    // Modules
    // =====================================================================================================

    [Serializable]
    public sealed class UIParticleMainModule
    {
        public float Duration = 2f;
        public bool Looping = true;
        public bool Prewarm;
        public UIParticleValue StartDelay = UIParticleValue.Constant(0f);
        public UIParticleValue StartLifetime = UIParticleValue.Range(1f, 1.5f);
        /// <summary>Canvas units (UI pixels) per second.</summary>
        public UIParticleValue StartSpeed = UIParticleValue.Range(150f, 250f);
        /// <summary>Canvas units.</summary>
        public UIParticleValue StartSize = UIParticleValue.Range(24f, 36f);
        public bool SeparateAxesSize;
        /// <summary>Height when SeparateAxesSize is on (StartSize is then the width).</summary>
        public UIParticleValue StartSizeY = UIParticleValue.Range(24f, 36f);
        /// <summary>Degrees.</summary>
        public UIParticleValue StartRotation = UIParticleValue.Constant(0f);
        public UIParticleColor StartColor = UIParticleColor.Solid(Color.white);
        /// <summary>Constant acceleration in canvas units per second squared (e.g. (0, -900) = falling).</summary>
        public Vector2 Gravity = Vector2.zero;
        public UIParticleSimulationSpace SimulationSpace = UIParticleSimulationSpace.Local;
        public UIParticleTimeMode TimeMode = UIParticleTimeMode.Unscaled;
        public float SimulationSpeed = 1f;
        public int MaxParticles = 200;
        public bool PlayOnEnable = true;
        /// <summary>Rotate each particle to face its velocity.</summary>
        public bool AlignToDirection;
        /// <summary>Stretch each particle along its velocity (motion blur look for sparks, coins, meteors).</summary>
        public bool StretchBySpeed;
        /// <summary>Extra length per 1000 canvas units/s of speed (1 = twice as long at 1000 units/s).</summary>
        public float StretchAmount = 1f;
        /// <summary>Longest stretch as a multiple of the particle's width.</summary>
        public float MaxStretch = 3f;
        public UIParticleStopAction StopAction = UIParticleStopAction.None;
        /// <summary>0 = random seed every play; otherwise the same particles every play.</summary>
        public uint RandomSeed;
    }

    [Serializable]
    public sealed class UIParticleEmissionModule
    {
        public bool Enabled = true;
        /// <summary>Particles per second, evaluated over the duration.</summary>
        public UIParticleValue RateOverTime = UIParticleValue.Constant(10f);
        /// <summary>Particles per canvas unit the emitter moves.</summary>
        public float RateOverDistance;
        public UIParticleBurst[] Bursts = Array.Empty<UIParticleBurst>();
    }

    [Serializable]
    public sealed class UIParticleShapeModule
    {
        public bool Enabled = true;
        public UIParticleShapeType Shape = UIParticleShapeType.Circle;
        public float Radius = 40f;
        /// <summary>0 = emit on the edge only, 1 = anywhere inside.</summary>
        [Range(0f, 1f)] public float RadiusThickness = 1f;
        /// <summary>Degrees of the circle used, starting at ArcStart.</summary>
        [Range(0f, 360f)] public float Arc = 360f;
        public float ArcStart;
        /// <summary>Rectangle size, or Line length in X.</summary>
        public Vector2 Size = new Vector2(200f, 100f);
        public UIParticleEmitFrom EmitFrom = UIParticleEmitFrom.Volume;
        /// <summary>Spread particles evenly along the arc / line instead of randomly (good for rings and rows).</summary>
        public bool Uniform;
        public UIParticleDirectionMode Direction = UIParticleDirectionMode.Outward;
        /// <summary>Degrees, for Direction = Angle (0 = right, 90 = up).</summary>
        public float Angle = 90f;
        /// <summary>Degrees of random spread around the direction.</summary>
        [Range(0f, 360f)] public float Spread;
        public Vector2 Offset;
    }

    [Serializable]
    public sealed class UIParticleVelocityModule
    {
        public bool Enabled;
        /// <summary>Added velocity over the particle's life (canvas units per second).</summary>
        public UIParticleValue LinearX = UIParticleValue.Constant(0f);
        public UIParticleValue LinearY = UIParticleValue.Constant(0f);
        /// <summary>Degrees per second around the emitter center.</summary>
        public UIParticleValue Orbital = UIParticleValue.Constant(0f);
        /// <summary>Canvas units per second away from (positive) or toward (negative) the emitter center.</summary>
        public UIParticleValue Radial = UIParticleValue.Constant(0f);
        /// <summary>0 = no drag; higher slows particles down over their life.</summary>
        public UIParticleValue Drag = UIParticleValue.Constant(0f);
        /// <summary>Multiplies the particle's own speed over its life (curve 1 = unchanged).</summary>
        public UIParticleValue SpeedModifier = UIParticleValue.Constant(1f);
    }

    [Serializable]
    public sealed class UIParticleNoiseModule
    {
        public bool Enabled;
        /// <summary>Canvas units per second of push.</summary>
        public float Strength = 120f;
        public float Frequency = 0.5f;
        public float ScrollSpeed = 0.5f;
        [Range(1, 3)] public int Octaves = 1;
        /// <summary>Scales the strength over the particle's life.</summary>
        public UIParticleValue StrengthOverLifetime = UIParticleValue.Constant(1f);
    }

    [Serializable]
    public sealed class UIParticleColorOverLifetimeModule
    {
        public bool Enabled;
        public UIParticleColor Color = new UIParticleColor { Mode = UIParticleColorMode.Gradient };
    }

    [Serializable]
    public sealed class UIParticleSizeOverLifetimeModule
    {
        public bool Enabled;
        public UIParticleValue Size = UIParticleValue.FromCurve(AnimationCurve.Linear(0f, 1f, 1f, 0f));
        public bool SeparateAxes;
        public UIParticleValue SizeY = UIParticleValue.FromCurve(AnimationCurve.Linear(0f, 1f, 1f, 0f));
    }

    [Serializable]
    public sealed class UIParticleRotationModule
    {
        public bool Enabled;
        /// <summary>Degrees per second.</summary>
        public UIParticleValue AngularVelocity = UIParticleValue.Range(-180f, 180f);
    }

    [Serializable]
    public sealed class UIParticleTextureSheetModule
    {
        public bool Enabled;
        public int TilesX = 1;
        public int TilesY = 1;
        public UIParticleSheetMode Mode = UIParticleSheetMode.OverLifetime;
        public float FramesPerSecond = 12f;
        /// <summary>How many times the animation plays over the particle's life (OverLifetime).</summary>
        public int Cycles = 1;
        public bool RandomStartFrame;
        /// <summary>Use only the first N frames (0 = all).</summary>
        public int FrameCount;
    }

    [Serializable]
    public sealed class UIParticleAttractorModule
    {
        public bool Enabled;
        /// <summary>UI target. Takes priority over WorldTarget.</summary>
        public RectTransform Target;
        /// <summary>Transform in the 3D world; projected through WorldCamera (Camera.main when empty).</summary>
        public Transform WorldTarget;
        public Camera WorldCamera;
        public UIParticleAttractorStart StartMode = UIParticleAttractorStart.AfterDelay;
        /// <summary>Seconds (AfterDelay), randomized per particle between the two values.</summary>
        public UIParticleValue Delay = UIParticleValue.Range(0.35f, 0.6f);
        [Range(0f, 1f)] public float DelayNormalized = 0.4f;
        /// <summary>Seconds the flight takes, randomized per particle.</summary>
        public UIParticleValue FlightTime = UIParticleValue.Range(0.45f, 0.7f);
        /// <summary>Progress over the flight (x = time 0..1, y = progress 0..1). Ease-in makes particles accelerate into the target.</summary>
        public AnimationCurve Ease = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        public UIParticleAttractorPath Path = UIParticleAttractorPath.Arc;
        /// <summary>Arc bend as a fraction of the distance; randomized +/- per particle.</summary>
        public float Curvature = 0.35f;
        /// <summary>Turns around the flight line for Path = Spiral, or number of waves for Path = Wave.</summary>
        public float SpiralTurns = 1f;
        /// <summary>Size multiplier over the flight (x = flight time 0..1).</summary>
        public AnimationCurve SizeOverFlight = AnimationCurve.Linear(0f, 1f, 1f, 0.6f);
        /// <summary>Remove the particle when it reaches the target.</summary>
        public bool KillOnArrive = true;
        /// <summary>Punch-scale the target RectTransform on every arrival (0 = off).</summary>
        public float TargetPunch = 0.12f;
    }

    [Serializable]
    public sealed class UIParticleTrailModule
    {
        public bool Enabled;
        /// <summary>Seconds of history each trail keeps.</summary>
        public float Lifetime = 0.25f;
        /// <summary>Canvas units a particle must move before a new trail point is added.</summary>
        public float MinVertexDistance = 6f;
        /// <summary>Width multiplier along the trail (x = 0 head .. 1 tail), times the particle size.</summary>
        public AnimationCurve WidthOverTrail = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        public Gradient ColorOverTrail;
        public bool InheritParticleColor = true;
        /// <summary>Fraction of particles that get a trail.</summary>
        [Range(0f, 1f)] public float Ratio = 1f;
        /// <summary>Points kept per trail (memory = MaxParticles x MaxPoints).</summary>
        [Range(2, 64)] public int MaxPoints = 16;
        /// <summary>Optional texture for the trail ribbon (white when empty).</summary>
        public Texture Texture;
        public Material Material;
    }

    [Serializable]
    public sealed class UIParticleSubEmitterModule
    {
        public bool Enabled;
        /// <summary>Emits OnBirthCount particles here when a particle is born.</summary>
        public UIParticleEmitter OnBirth;
        public int OnBirthCount = 1;
        /// <summary>Emits OnDeathCount particles here when a particle dies (not when it arrives at an attractor).</summary>
        public UIParticleEmitter OnDeath;
        public int OnDeathCount = 5;
        /// <summary>Emits OnArriveCount particles here when a particle reaches the attractor target.</summary>
        public UIParticleEmitter OnArrive;
        public int OnArriveCount = 5;
    }

    [Serializable]
    public sealed class UIParticleIntEvent : UnityEvent<int> { }

    [Serializable]
    public sealed class UIParticleEventsModule
    {
        public UnityEvent OnPlay = new UnityEvent();
        /// <summary>Emission ended and the last particle is gone.</summary>
        public UnityEvent OnFinished = new UnityEvent();
        /// <summary>A particle reached the attractor target; argument = arrivals so far in this play.</summary>
        public UIParticleIntEvent OnParticleArrived = new UIParticleIntEvent();
        public UnityEvent OnFirstParticleArrived = new UnityEvent();
        /// <summary>Every particle emitted in this play has arrived or died.</summary>
        public UnityEvent OnLastParticleArrived = new UnityEvent();
    }
}
