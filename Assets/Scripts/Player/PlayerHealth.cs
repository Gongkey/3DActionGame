using UnityEngine;
namespace NeonArcade
{
    public sealed class PlayerHealth : MonoBehaviour
    {
        [Min(1)] public int maxHealth = 50;
        public int Current { get; private set; }
        public float LastDamageTime { get; private set; } = float.NegativeInfinity;
        public event System.Action<int, int> LostHealth;
        public void ResetHealth() => Current = maxHealth;
        internal void Recover(int amount) { if (Current > 0) Current = Mathf.Min(maxHealth, Current + amount); }
        internal void ApplyDamage(int amount, float now)
        {
            if (amount <= 0 || Current <= 0) return;
            int previous = Current;
            Current = Mathf.Max(0, Current - amount);
            LastDamageTime = now;
            LostHealth?.Invoke(previous, Current);
        }
    }
}
