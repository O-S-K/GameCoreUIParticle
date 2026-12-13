using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GameCore.UIParticles.Demo
{
    /// <summary>Reports taps on a UI area (screen position) so the Coin Lab can spawn coins where you tap.</summary>
    public sealed class CoinLabTapArea : MonoBehaviour, IPointerClickHandler
    {
        public event Action<Vector2> Tapped;

        public void OnPointerClick(PointerEventData eventData) => Tapped?.Invoke(eventData.position);
    }
}
