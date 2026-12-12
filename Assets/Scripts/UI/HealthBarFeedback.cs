using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NeonArcade
{
    internal sealed class HealthBarFeedback
    {
        readonly PlayerHealth health;
        readonly Image fill;
        readonly TMP_Text label;
        readonly RectTransform track;
        readonly Vector2 restPosition;
        readonly List<(Image image, float until)> losses = new List<(Image, float)>();
        public int LossCount => losses.Count;
        public float Opacity { get; private set; }
        public float ShakeOffset { get; private set; }

        public HealthBarFeedback(PlayerHealth health, Image fill, TMP_Text label)
        {
            this.health = health;
            this.fill = fill;
            this.label = label;
            track = (RectTransform)fill.transform.parent;
            restPosition = track.anchoredPosition;
            health.LostHealth += ShowLoss;
        }

        public void Detach() => health.LostHealth -= ShowLoss;

        public void ShowLoss(int before, int after)
        {
            var lost = new GameObject("Lost Health", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            lost.transform.SetParent(track, false);
            lost.raycastTarget = false;
            lost.color = Color.white;
            lost.rectTransform.anchorMin = new Vector2((float)after / health.maxHealth, 0);
            lost.rectTransform.anchorMax = new Vector2((float)before / health.maxHealth, 1);
            lost.rectTransform.offsetMin = lost.rectTransform.offsetMax = Vector2.zero;
            lost.transform.SetSiblingIndex(fill.transform.GetSiblingIndex() + 1);
            losses.Add((lost, health.LastDamageTime + .5f));
        }

        public static float Shake(float age, float amplitude)
        {
            if (age < 0 || age >= .5f) return 0;
            return Mathf.Sin(age * Mathf.PI * 32) * amplitude * (1 - Mathf.SmoothStep(0, 1, age / .5f));
        }

        public void Refresh(float now, float shakeAmplitude)
        {
            for (int i = losses.Count - 1; i >= 0; i--)
            {
                if (now < losses[i].until) continue;
                Object.Destroy(losses[i].image.gameObject);
                losses.RemoveAt(i);
            }
            float age = now - health.LastDamageTime;
            ShakeOffset = Shake(age, shakeAmplitude);
            track.anchoredPosition = restPosition + Vector2.right * ShakeOffset;
            label.SetText("{0}/{1}", health.Current, health.maxHealth);
            fill.rectTransform.anchorMax = new Vector2((float)health.Current / health.maxHealth, 1);
            Opacity = .55f + (age >= 0 && age < 1 ? .4f * Mathf.Pow(Mathf.Sin(age * Mathf.PI * 2), 2) : 0);
            Color color = fill.color;
            color.a = Opacity;
            fill.color = color;
        }
    }
}
