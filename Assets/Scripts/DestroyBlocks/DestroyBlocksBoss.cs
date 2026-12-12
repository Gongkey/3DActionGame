using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace NeonArcade
{
    [RequireComponent(typeof(BoxCollider), typeof(MeshRenderer))]
    public sealed class DestroyBlocksBoss : MonoBehaviour, IDestroyBlocksBeamTarget
    {
        public const int StartingValue = 10000;
        public const float ColorInterval = 6f;
        public const float TransitionDuration = 1f;
        public int Remaining => number.Remaining;
        public int ColorIndex { get; private set; }
        public int NextColorIndex { get; private set; } = -1;
        public bool IsOvercharged => number.IsOvercharged;

        DestroyBlocksGame game;
        DestroyBlocksSpawner spawner;
        DestroyBlocksEffects effects;
        Action onDestroyed;
        DestroyBlocksBlockNumber number;
        Material surface;
        int colorPeriod;

        public static DestroyBlocksBoss Create(DestroyBlocksGame game, DestroyBlocksSpawner spawner,
                                                   Vector3 center, Vector3 size, Action onDestroyed)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "Giant destroyBlocks block";
            cube.transform.SetParent(game.transform, false);
            cube.transform.localScale = size;
            cube.transform.position = center;
            var boss = cube.AddComponent<DestroyBlocksBoss>();
            boss.game = game;
            boss.spawner = spawner;
            boss.onDestroyed = onDestroyed;
            boss.effects = game.GetComponent<DestroyBlocksEffects>();
            int count = game.AvailableColors(game.Elapsed);
            boss.ColorIndex = DestroyBlocksGame.UnlockOrder[Random.Range(0, count)];
            var mesh = cube.GetComponent<MeshRenderer>();
            boss.surface = new Material(spawner.MaterialForColor(boss.ColorIndex));
            mesh.sharedMaterial = boss.surface;
            boss.colorPeriod = Mathf.FloorToInt(game.Elapsed / ColorInterval);
            boss.number = new DestroyBlocksBlockNumber(mesh, size.x, StartingValue);
            return boss;
        }

        public void Tick(float elapsed)
        {
            if (!game.IsRunning || game.IsPaused || Remaining == 0) return;
            number.Refresh();
            int period = Mathf.FloorToInt(elapsed / ColorInterval);
            float periodStart = period * ColorInterval;
            if (period > colorPeriod)
            {
                ColorIndex = NextColorIndex >= 0 ? NextColorIndex : ChooseNextColor(periodStart - TransitionDuration);
                NextColorIndex = -1;
                colorPeriod = period;
                DestroyBlocksSpawner.SetNeonTint(surface, DestroyBlocksGame.BeamColor(ColorIndex));
            }

            float fadeStart = periodStart + ColorInterval - TransitionDuration;
            if (elapsed < fadeStart) return;
            if (NextColorIndex < 0) NextColorIndex = ChooseNextColor(fadeStart);
            float blend = Mathf.SmoothStep(0f, 1f, (elapsed - fadeStart) / TransitionDuration);
            Color tint = Color.Lerp(DestroyBlocksGame.BeamColor(ColorIndex), DestroyBlocksGame.BeamColor(NextColorIndex), blend);
            DestroyBlocksSpawner.SetNeonTint(surface, tint);
        }

        int ChooseNextColor(float fadeStart)
        {
            int count = game.AvailableColors(fadeStart);
            int oldSlot = Array.IndexOf(DestroyBlocksGame.UnlockOrder, ColorIndex);
            int nextSlot = Random.Range(0, count - 1);
            if (nextSlot >= oldSlot) nextSlot++;
            return DestroyBlocksGame.UnlockOrder[nextSlot];
        }

        public void ApplyBeam(int beamColor, int power)
        {
            if (!game.IsRunning || game.IsPaused || Remaining == 0 || power <= 0) return;
            bool matches = beamColor == ColorIndex || (NextColorIndex >= 0 && beamColor == NextColorIndex);
            number.ApplyHit(matches, power, game.Difficulty);
            if (!matches) effects.ShowMismatch(transform, relativeFlameHeight: .45f);
            if (Remaining > 0) return;

            spawner.EmitFragments(transform, beamColor, 5);
            gameObject.SetActive(false);
            onDestroyed();
        }

        void OnDestroy()
        {
            number?.Dispose();
            if (surface != null) Destroy(surface);
        }
    }
}
