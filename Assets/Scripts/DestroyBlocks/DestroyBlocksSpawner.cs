using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace NeonArcade
{
    public sealed class DestroyBlocksSpawner : MonoBehaviour
    {
        const float Warmup = 15;
        const float RampDuration = 225;
        readonly List<DestroyBlocksBlock> blocks = new List<DestroyBlocksBlock>();
        readonly Material[] palette = new Material[5];
        readonly ParticleSystem[] fragments = new ParticleSystem[5];
        internal DestroyBlocksDifficulty Difficulty {get;private set;}
        float halfWidth;
        float spawnZ;
        float playerLineZ;
        float nextSpawn;
        int spawnedCount;
        readonly bool[] spawnedColors = new bool[5];
        int unlockedAtLastSpawn;
        bool firstOfPairBounces;
        Transform playerTarget;
        DestroyBlocksEffects effects;
        Action<int, int> onDestroyed;

        public bool IsActive { get; private set; }

        public void Initialize(float halfWidth, float spawnZ, float playerLineZ,
            Action<int, int> onDestroyed, Transform playerTarget, DestroyBlocksDifficulty difficulty = DestroyBlocksDifficulty.Hard)
        {
            Difficulty=difficulty;
            this.halfWidth = halfWidth;
            this.spawnZ = spawnZ;
            this.playerLineZ = playerLineZ;
            this.onDestroyed = onDestroyed;
            this.playerTarget = playerTarget;
            effects = GetComponent<DestroyBlocksEffects>();
            foreach (var block in blocks)
                if (block != null && !block.Removed) block.Remove();
            blocks.Clear();
            nextSpawn = 0;
            spawnedCount = 0;
            Array.Clear(spawnedColors,0,spawnedColors.Length);
            unlockedAtLastSpawn = 0;
            IsActive = true;
            if (palette[0] != null) return;
            Shader shader = Shader.Find("NeonArcade/NeonTile");
            for (int i = 0; i < palette.Length; i++)
            {
                var material = new Material(shader) { name = "DestroyBlocks neon glass " + i };
                SetNeonTint(material, DestroyBlocksGame.BeamColor(i));
                material.SetFloat("_EdgeWidth", .017f);
                material.SetFloat("_Glow", 8.5f);
                material.SetFloat("_RimCore", 1.6f);
                material.SetFloat("_LabelOpacity", 0);
                palette[i] = material;
            }
        }

        public void Stop() => IsActive = false;

        public void Tick(float elapsed)
        {
            if (!IsActive) return;
            int unlocked = DestroyBlocksGame.UnlockedColorCount(elapsed,Difficulty);
            if (Difficulty == DestroyBlocksDifficulty.Hard)
                foreach (var block in blocks)
                    if (block != null && !block.Removed) block.TickColor(elapsed, unlocked);
            if (elapsed < nextSpawn && unlocked <= unlockedAtLastSpawn) return;
            float progress = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Warmup, Warmup + RampDuration, elapsed));
            if (spawnedCount == 0) TrySpawn(progress, 0, true, elapsed);
            // Launch with red and blue. Later unlocks announce themselves with a block of that color.
            int colorSlot = unlocked > unlockedAtLastSpawn ? unlocked - 1 : Random.Range(0, unlocked);
            int color = DestroyBlocksGame.UnlockOrder[colorSlot];
            bool placed = TrySpawn(progress, color, false, elapsed);
            if (placed) unlockedAtLastSpawn = unlocked;
            float interval = Mathf.Lerp(2.35f, .58f, progress);
            // After the number and size ranges peak, keep increasing arrivals while leaving room to roll.
            float overtime = Mathf.Max(0f, elapsed - (Warmup + RampDuration));
            interval = Mathf.Lerp(interval, .35f, overtime / (180f + overtime));
            nextSpawn = elapsed + (placed ? interval : .15f);
        }

        bool TrySpawn(float progress, int color, bool centered, float elapsed)
        {
            int minValue = Mathf.RoundToInt(Mathf.Lerp(1, 100, progress));
            int maxValue = Mathf.RoundToInt(Mathf.Lerp(15, 1000, progress));
            int number = spawnedColors[color] ? Random.Range(minValue, maxValue + 1) : Random.Range(1,31);
            int tier = DestroyBlocksBlock.TierFor(number);
            float side = DestroyBlocksBlock.SideForTier(tier);
            float radius = side * .5f;
            float yaw = Random.Range(0, 3) switch
            {
                0 => 0f,
                1 => Random.Range(12f, 29f),
                _ => Random.Range(36f, 54f)
            };
            Quaternion initialPose = Quaternion.Euler(0, Random.value < .5f ? yaw : -yaw, 0);
            float initialExtent = radius * (Mathf.Abs(Mathf.Cos(yaw * Mathf.Deg2Rad)) + Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)));
            float lateralBound = halfWidth - initialExtent - .04f;
            int columns = Mathf.Max(2, Mathf.CeilToInt(2 * lateralBound / .65f));
            int startColumn = centered ? columns / 2 : Random.Range(0, columns);
            for (int attempt = 0; attempt < columns; attempt++)
            {
                int column = (startColumn + attempt) % columns;
                float x = Mathf.Lerp(-lateralBound, lateralBound, column / (float)(columns - 1));
                var position = new Vector3(x, radius, spawnZ);
                if (!HasSpace(position, initialExtent)) continue;
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.name = "Rolling destroyBlocks block";
                cube.transform.SetParent(transform, false);
                cube.transform.localScale = Vector3.one * side;
                cube.transform.SetPositionAndRotation(position, initialPose);
                var block = cube.AddComponent<DestroyBlocksBlock>();
                float speed = Mathf.Lerp(3.45f, 4.2f, progress);
                if (Random.value < Mathf.Lerp(.10f, .75f, progress))
                    speed *= Random.Range(1.12f, 1.20f);
                bool first = spawnedCount % 2 == 0;
                if (first) firstOfPairBounces = Random.value < .5f;
                bool bounces = first ? firstOfPairBounces : !firstOfPairBounces;
                float lateral = bounces ? speed * Random.Range(.48f, .78f) * (Random.value < .5f ? -1 : 1) : 0f;
                if (Difficulty == DestroyBlocksDifficulty.Hard) lateral *= 1.4f;
                block.Initialize(this, color, tier, number, speed, lateral, palette[color]);
                block.ScheduleColorChange(elapsed);
                blocks.Add(block);
                spawnedColors[color] = true;
                spawnedCount++;
                return true;
            }
            return false;
        }

        bool HasSpace(Vector3 position, float extent)
        {
            foreach (var block in blocks)
            {
                if (block == null || block.Removed) continue;
                if (block.CoversSpawn(position, extent)) return false;
            }
            return true;
        }

        void FixedUpdate()
        {
            if (!IsActive) return;
            blocks.RemoveAll(b => b == null || b.Removed);
            foreach (var block in blocks)
                block.Advance(Time.fixedDeltaTime, halfWidth, playerLineZ, playerTarget);
        }

        internal int DetonateBomb(Vector3 groundCenter, float radius)
        {
            if (!IsActive || radius <= 0f) return 0;
            float height = DestroyBlocksBlock.SideForTier(4) * Mathf.Sqrt(3f);
            var hits = Physics.OverlapCapsule(groundCenter, groundCenter + Vector3.up * height, radius,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            int broken = 0;
            foreach (var hit in hits)
            {
                if (hit.transform.parent != transform || !hit.TryGetComponent<DestroyBlocksBlock>(out var block) || block.Removed) continue;
                block.ApplyBeam(block.ColorIndex, block.Remaining);
                broken++;
            }
            return broken;
        }

        internal Material MaterialForColor(int color) => palette[color];

        internal static void SetNeonTint(Material material, Color tint)
        {
            material.SetColor("_BaseColor", tint);
            material.SetVector("_GlassTint", tint * .013f);
        }

        internal void ShowMismatch(DestroyBlocksBlock block) => effects?.ShowMismatch(block.transform);

        internal void Shatter(DestroyBlocksBlock block, int color)
        {
            int reward = DestroyBlocksBlock.RewardForTier(block.SpawnTier);
            effects?.ShowReward(block, reward, color);
            EmitFragments(block.transform, color, block.Tier < 3 ? 2 : 3);
            onDestroyed?.Invoke(color, reward);
        }

        internal void EmitFragments(Transform cube, int color, int pieces)
        {
            if (fragments[color] == null)
                fragments[color] = MakeEmitter(palette[color], cube.GetComponent<MeshFilter>().sharedMesh);
            var emitter = fragments[color];
            float width = cube.lossyScale.x / pieces;
            Quaternion rotation = cube.rotation;
            for (int x = 0; x < pieces; x++)
            for (int y = 0; y < pieces; y++)
            for (int z = 0; z < pieces; z++)
            {
                var cell = new Vector3(x, y, z) - Vector3.one * ((pieces - 1) * .5f);
                Vector3 offset = rotation * cell * width;
                var piece = new ParticleSystem.EmitParams
                {
                    position = cube.position + offset,
                    rotation3D = rotation.eulerAngles,
                    startSize = width * Random.Range(.74f, .91f),
                    startLifetime = Random.Range(.38f, .70f),
                    velocity = offset.normalized * Random.Range(1.8f, 4.2f) * Mathf.Max(1, width) + Vector3.up * 2f + Vector3.back * .65f
                };
                emitter.Emit(piece, 1);
            }
        }

        ParticleSystem MakeEmitter(Material material, Mesh mesh)
        {
            var effect = new GameObject("Neon cube fragments");
            effect.transform.SetParent(transform, false);
            var system = effect.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.gravityModifier = .7f;
            main.maxParticles = 512;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var shrink = system.sizeOverLifetime;
            shrink.enabled = true;
            shrink.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1, 1, 0));
            var spin = system.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(-5, 5);
            spin.y = new ParticleSystem.MinMaxCurve(-5, 5);
            spin.z = new ParticleSystem.MinMaxCurve(-5, 5);
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = mesh;
            renderer.sharedMaterial = material;
            system.Play();
            return system;
        }

        void OnDestroy()
        {
            foreach (var material in palette)
                if (material != null) Destroy(material);
        }
    }
}
