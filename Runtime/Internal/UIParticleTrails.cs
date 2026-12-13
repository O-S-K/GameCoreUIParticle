using System;
using UnityEngine;

namespace GameCore.UIParticles.Internal
{
    /// <summary>
    /// Trail history for one emitter: a pool of ring buffers (one per trailed particle), each holding up to
    /// <see cref="MaxPoints"/> (position, time) samples in simulation space. Buffers are allocated once per capacity change.
    /// </summary>
    internal sealed class UIParticleTrails
    {
        public int Capacity { get; private set; }
        public int MaxPoints { get; private set; }
        public int AllocatedCount { get; private set; }

        private Vector2[] _points = Array.Empty<Vector2>();
        private float[] _times = Array.Empty<float>();
        private int[] _head = Array.Empty<int>();
        private int[] _count = Array.Empty<int>();
        private int[] _free = Array.Empty<int>();
        private int _freeCount;

        /// <summary>Reallocates when the size changes. Returns true when every slot was invalidated.</summary>
        public bool EnsureCapacity(int capacity, int maxPoints)
        {
            capacity = Mathf.Max(0, capacity);
            maxPoints = Mathf.Clamp(maxPoints, 2, 64);
            if (capacity == Capacity && maxPoints == MaxPoints && _head.Length == capacity) return false;

            Capacity = capacity;
            MaxPoints = maxPoints;
            _points = new Vector2[capacity * maxPoints];
            _times = new float[capacity * maxPoints];
            _head = new int[capacity];
            _count = new int[capacity];
            _free = new int[capacity];
            ReleaseAll();
            return true;
        }

        /// <summary>Returns every slot to the pool and empties all histories.</summary>
        public void ReleaseAll()
        {
            _freeCount = Capacity;
            for (int i = 0; i < Capacity; i++)
            {
                _free[i] = Capacity - 1 - i;
                _head[i] = 0;
                _count[i] = 0;
            }
            AllocatedCount = 0;
        }

        /// <summary>Takes a free slot (empty history) or returns -1 when the pool is exhausted.</summary>
        public int Allocate()
        {
            if (_freeCount == 0) return -1;
            int slot = _free[--_freeCount];
            _head[slot] = 0;
            _count[slot] = 0;
            AllocatedCount++;
            return slot;
        }

        public void Release(int slot)
        {
            if (slot < 0 || slot >= Capacity || _freeCount >= Capacity) return;
            _count[slot] = 0;
            _free[_freeCount++] = slot;
            AllocatedCount--;
        }

        public void ClearPoints(int slot)
        {
            if (slot < 0 || slot >= Capacity) return;
            _head[slot] = 0;
            _count[slot] = 0;
        }

        /// <summary>Adds a sample when it is at least <paramref name="minDistance"/> from the newest one.</summary>
        public void Push(int slot, Vector2 position, float time, float minDistance)
        {
            int n = _count[slot];
            int baseIndex = slot * MaxPoints;
            if (n > 0)
            {
                Vector2 last = _points[baseIndex + (_head[slot] + n - 1) % MaxPoints];
                if ((position - last).sqrMagnitude < minDistance * minDistance) return;
            }
            if (n == MaxPoints)
            {
                _head[slot] = (_head[slot] + 1) % MaxPoints;
                n--;
            }
            int index = baseIndex + (_head[slot] + n) % MaxPoints;
            _points[index] = position;
            _times[index] = time;
            _count[slot] = n + 1;
        }

        /// <summary>Drops samples older than <paramref name="lifetime"/> seconds.</summary>
        public void Expire(int slot, float now, float lifetime)
        {
            int baseIndex = slot * MaxPoints;
            while (_count[slot] > 0 && now - _times[baseIndex + _head[slot]] > lifetime)
            {
                _head[slot] = (_head[slot] + 1) % MaxPoints;
                _count[slot]--;
            }
        }

        /// <summary>Applies <paramref name="m"/> to every stored point (used when the simulation space changes).</summary>
        public void Transform(int slot, Matrix4x4 m)
        {
            int baseIndex = slot * MaxPoints;
            for (int i = 0; i < MaxPoints; i++)
                _points[baseIndex + i] = m.MultiplyPoint3x4(_points[baseIndex + i]);
        }

        public int CountOf(int slot) => slot >= 0 && slot < Capacity ? _count[slot] : 0;

        /// <summary>Sample <paramref name="i"/> of the slot, 0 = oldest.</summary>
        public Vector2 PointAt(int slot, int i) => _points[slot * MaxPoints + (_head[slot] + i) % MaxPoints];

        /// <summary>Time of sample <paramref name="i"/> of the slot, 0 = oldest.</summary>
        public float TimeAt(int slot, int i) => _times[slot * MaxPoints + (_head[slot] + i) % MaxPoints];
    }
}
