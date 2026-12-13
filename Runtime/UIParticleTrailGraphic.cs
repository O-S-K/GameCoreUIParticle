using System;
using GameCore.UIParticles.Internal;
using UnityEngine;
using UnityEngine.UI;

namespace GameCore.UIParticles
{
    /// <summary>
    /// Draws the trail ribbons of one <see cref="UIParticleEmitter"/>. Created and owned by the emitter (never saved):
    /// it lives as the emitter's previous sibling so it renders behind the particles, and copies the emitter's
    /// RectTransform so both share the same local space.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(CanvasRenderer))]
    [AddComponentMenu("")]
    public sealed class UIParticleTrailGraphic : MaskableGraphic
    {
        private const int MaxVertices = 64000;
        private const float MinSegmentLength = 0.01f;

        [SerializeField] private UIParticleEmitter _owner;
        [SerializeField] private bool _initialized;

        // Head point + up to 64 stored points.
        [NonSerialized] private readonly Vector2[] _scratchPositions = new Vector2[65];
        [NonSerialized] private readonly float[] _scratchT = new float[65];
        [NonSerialized] private Texture _lastTexture;
        [NonSerialized] private Material _lastMaterial;

        /// <summary>The emitter whose trails this graphic draws.</summary>
        public UIParticleEmitter Owner => _owner;

        public UIParticleTrailGraphic()
        {
            useLegacyMeshGeneration = false;
        }

        /// <summary>Trail.Texture, else white.</summary>
        public override Texture mainTexture
        {
            get
            {
                Texture t = _owner != null && _owner.Trail != null ? _owner.Trail.Texture : null;
                if (t != null) return t;
                return s_WhiteTexture != null ? s_WhiteTexture : Texture2D.whiteTexture;
            }
        }

        /// <summary>Trail.Material, else the material assigned to this graphic, else the default UI material.</summary>
        public override Material material
        {
            get
            {
                Material m = _owner != null && _owner.Trail != null ? _owner.Trail.Material : null;
                return m != null ? m : base.material;
            }
            set => base.material = value;
        }

        internal void Initialize(UIParticleEmitter owner)
        {
            _owner = owner;
            _initialized = true;
            raycastTarget = false;
            SyncWithOwner();
            SetAllDirty();
        }

        /// <summary>Called by the owner right before it destroys this object.</summary>
        internal void Detach()
        {
            _owner = null;
            SetVerticesDirty();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            // Orphan left behind (owner deleted while this object survived, e.g. across a domain reload).
            if (_initialized && _owner == null) UIParticleEmitter.DestroySafe(gameObject);
        }

        /// <summary>Keeps parent, sibling order, RectTransform and material in sync with the owner.</summary>
        internal void SyncWithOwner()
        {
            if (_owner == null) return;
            RectTransform own = _owner.rectTransform;
            RectTransform rt = rectTransform;

            Transform parent = own.parent;
            if (rt.parent != parent) rt.SetParent(parent, false);
            if (parent != null)
            {
                int ownerIndex = own.GetSiblingIndex();
                int index = rt.GetSiblingIndex();
                if (index != ownerIndex - 1) rt.SetSiblingIndex(index < ownerIndex ? ownerIndex - 1 : ownerIndex);
            }

            if (rt.anchorMin != own.anchorMin) rt.anchorMin = own.anchorMin;
            if (rt.anchorMax != own.anchorMax) rt.anchorMax = own.anchorMax;
            if (rt.pivot != own.pivot) rt.pivot = own.pivot;
            if (rt.sizeDelta != own.sizeDelta) rt.sizeDelta = own.sizeDelta;
            if (rt.anchoredPosition3D != own.anchoredPosition3D) rt.anchoredPosition3D = own.anchoredPosition3D;
            if (rt.localRotation != own.localRotation) rt.localRotation = own.localRotation;
            if (rt.localScale != own.localScale) rt.localScale = own.localScale;
            if (gameObject.layer != _owner.gameObject.layer) gameObject.layer = _owner.gameObject.layer;

            UIParticleTrailModule trail = _owner.Trail;
            if (trail != null && (trail.Texture != _lastTexture || trail.Material != _lastMaterial))
            {
                _lastTexture = trail.Texture;
                _lastMaterial = trail.Material;
                SetMaterialDirty();
            }
        }

        /// <summary>One ribbon per trailed particle: head = particle position, then the history from newest to oldest.</summary>
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            UIParticleEmitter owner = _owner;
            if (owner == null || !owner.isActiveAndEnabled) return;
            UIParticleTrailModule trail = owner.Trail;
            UIParticleSimulation sim = owner.SimulationInternal;
            if (trail == null || !trail.Enabled || sim == null || sim.Count == 0) return;
            UIParticleTrails trails = sim.Trails;
            if (trails.Capacity == 0) return;

            Matrix4x4 localFromSim = owner.ComputeLocalFromSim(out bool identity);
            float now = owner.SimClock;
            float lifetime = Mathf.Max(0.001f, trail.Lifetime);
            Color tint = owner.color;
            Gradient gradient = trail.ColorOverTrail;
            AnimationCurve widthCurve = trail.WidthOverTrail;
            bool hasWidthCurve = widthCurve != null && widthCurve.length > 0;

            UIParticle[] particles = sim.Particles;
            for (int i = 0; i < sim.Count; i++)
            {
                ref UIParticle p = ref particles[i];
                if (p.TrailSlot < 0) continue;
                int points = CollectPoints(trails, p.TrailSlot, p.Position, now, lifetime, identity, localFromSim);
                if (points < 2) continue;
                if (vh.currentVertCount + points * 2 > MaxVertices) break;

                float baseWidth = (Mathf.Abs(p.Size.x) + Mathf.Abs(p.Size.y)) * 0.5f;
                Color baseColor = trail.InheritParticleColor ? p.Color * tint : tint;
                int start = vh.currentVertCount;

                for (int k = 0; k < points; k++)
                {
                    Vector2 previous = _scratchPositions[k > 0 ? k - 1 : 0];
                    Vector2 next = _scratchPositions[k < points - 1 ? k + 1 : points - 1];
                    Vector2 direction = next - previous;
                    float length = direction.magnitude;
                    direction = length > 1e-5f ? direction / length : Vector2.right;
                    var normal = new Vector2(-direction.y, direction.x);

                    float t = _scratchT[k];
                    float halfWidth = (hasWidthCurve ? widthCurve.Evaluate(t) : 1f) * baseWidth * 0.5f;
                    Color32 c = (gradient != null ? gradient.Evaluate(t) : Color.white) * baseColor;
                    Vector2 position = _scratchPositions[k];

                    vh.AddVert(position + normal * halfWidth, c, new Vector4(t, 1f, 0f, 0f));
                    vh.AddVert(position - normal * halfWidth, c, new Vector4(t, 0f, 0f, 0f));
                    if (k == 0) continue;
                    int a = start + (k - 1) * 2;
                    vh.AddTriangle(a, a + 1, a + 3);
                    vh.AddTriangle(a, a + 3, a + 2);
                }
            }
        }

        /// <summary>Fills the scratch buffers (local space) and returns the point count. Near-duplicate points are skipped.</summary>
        private int CollectPoints(UIParticleTrails trails, int slot, Vector2 head, float now, float lifetime, bool identity, Matrix4x4 localFromSim)
        {
            int stored = trails.CountOf(slot);
            if (stored == 0) return 0;

            int count = 0;
            _scratchPositions[count] = identity ? head : (Vector2)localFromSim.MultiplyPoint3x4(head);
            _scratchT[count] = 0f;
            count++;

            for (int j = stored - 1; j >= 0 && count < _scratchPositions.Length; j--)
            {
                Vector2 point = trails.PointAt(slot, j);
                if (!identity) point = localFromSim.MultiplyPoint3x4(point);
                if ((point - _scratchPositions[count - 1]).sqrMagnitude < MinSegmentLength * MinSegmentLength) continue;
                _scratchPositions[count] = point;
                _scratchT[count] = Mathf.Clamp01((now - trails.TimeAt(slot, j)) / lifetime);
                count++;
            }
            return count;
        }
    }
}
