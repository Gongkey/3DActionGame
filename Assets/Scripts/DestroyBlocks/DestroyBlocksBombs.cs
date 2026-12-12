using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace NeonArcade
{
    public sealed class DestroyBlocksBombs : MonoBehaviour
    {
        public const float BlastRadius = 3.5f;
        public int Count { get; private set; }
        public bool HasCollected { get; private set; }
        public bool IsAiming => reticle != null && reticle.gameObject.activeSelf;
        public Vector3 Target { get; private set; }
        public event Action InventoryChanged;

        DestroyBlocksGame game;
        CapsuleCollider player;
        DestroyBlocksSpawner spawner;
        Material shell, goldLight, floorLight;
        MeshRenderer reticle;
        float nextDrop;
        bool waitForRelease;

        internal void Initialize(DestroyBlocksGame owner, DestroyBlocksPlayer defender, DestroyBlocksSpawner waves)
        {
            game = owner;
            spawner = waves;
            player = defender.GetComponent<CapsuleCollider>();
            shell = new Material(Shader.Find("NeonArcade/GoldPickup"));
            shell.SetColor("_BaseColor", new Color(1f, .51f, .025f));
            shell.SetColor("_EmissionColor", new Color(.65f, .24f, .006f));
            goldLight = new Material(Resources.Load<Shader>("DestroyBlocksBeam"));
            goldLight.SetColor("_BeamColor", new Color(1f, .53f, .035f));
            floorLight = new Material(Resources.Load<Shader>("DestroyBlocksBombMarker"));
            floorLight.SetVector("_FloorBounds", new Vector4(-DestroyBlocksGame.HalfWidth,
                DestroyBlocksGame.HalfWidth, DestroyBlocksGame.RearWall, DestroyBlocksGame.FarWall));
            reticle = CreateMarker("Bomb targeting reticle");
            reticle.gameObject.SetActive(false);

        }

        internal void ScheduleFirstDrop() => nextDrop = Random.Range(8f,13f)/game.BombFrequency;

        void Update()
        {
            if (!game.IsRunning || game.IsPaused) return;
            if (game.Elapsed >= nextDrop)
            {
                nextDrop = game.Elapsed + Random.Range(12f, 20f)/game.BombFrequency;
                var bounds = game.Boss.GetComponent<BoxCollider>().bounds;
                float side = DestroyBlocksBlock.SideForTier(1);
                float x = Random.Range(bounds.min.x + side * .5f, bounds.max.x - side * .5f);
                var drop = new GameObject("Gold bomb pickup");
                drop.transform.SetParent(transform, false);
                drop.transform.position = new Vector3(x, side * .6f, bounds.min.z);
                drop.AddComponent<DestroyBlocksBombPickup>().Initialize(this, game, player, side, shell, goldLight);
            }

            var mouse = Mouse.current;
            if (mouse == null)
            {
                CancelAim();
                return;
            }
            if (waitForRelease)
            {
                waitForRelease = PlayBindings.Read(PlayAction.Bomb);
                return;
            }
            if (Count > 0 && !IsAiming && (PlayBindings.Read(PlayAction.Bomb) || PlayBindings.Read(PlayAction.Bomb,press:true)))
            {
                Target = new Vector3(player.transform.position.x, .035f,
                    Mathf.Lerp(player.transform.position.z, DestroyBlocksGame.BlockSpawnZ, 1f / 3f));
                reticle.gameObject.SetActive(true);
            }
            if (!IsAiming) return;
            var delta = mouse.delta.ReadValue();
            float xRange = DestroyBlocksGame.HalfWidth * 2;
            float zRange = DestroyBlocksGame.BossFrontZ - player.transform.position.z;
            Target = new Vector3(
                Mathf.Clamp(Target.x + delta.x * xRange / Mathf.Max(1, Screen.width), -xRange * .5f, xRange * .5f),
                Target.y,
                Mathf.Clamp(Target.z + delta.y * zRange / Mathf.Max(1, Screen.height),
                            player.transform.position.z, DestroyBlocksGame.BossFrontZ));
            reticle.transform.position = Target;
            if (PlayBindings.Read(PlayAction.Bomb,release:true))
            {
                reticle.gameObject.SetActive(false);
                Count--;
                InventoryChanged?.Invoke();
                game.PlaySound(DestroyBlocksGame.Sound.BombThrow);
                StartCoroutine(ThrowBomb(Target));
            }
        }

        internal void Collect()
        {
            game.PlaySound(DestroyBlocksGame.Sound.BombPickup);
            HasCollected = true;
            if (Count < int.MaxValue) Count++;
            InventoryChanged?.Invoke();
        }

        internal void CancelAim()
        {
            if (reticle != null) reticle.gameObject.SetActive(false);
            waitForRelease = PlayBindings.Read(PlayAction.Bomb);
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) CancelAim();
        }

        MeshRenderer CreateMarker(string label)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = label;
            quad.transform.SetParent(transform, false);
            quad.transform.localScale = Vector3.one * (BlastRadius * 2f);
            quad.transform.localRotation = Quaternion.Euler(90, 0, 0);
            var collider = quad.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = floorLight;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        IEnumerator ThrowBomb(Vector3 target)
        {
            var area = CreateMarker("Bomb landing area");
            area.transform.position = target;
            var model = DestroyBlocksBombPickup.BuildModel(transform,.8f,shell,goldLight);
            var origin = player.transform.position + Vector3.up;
            Vector2 displacement = new Vector2(target.x - origin.x, target.z - origin.z);
            float distanceToBoss = DestroyBlocksGame.BossFrontZ - origin.z;
            float duration = .5f * Mathf.Clamp01(displacement.magnitude / distanceToBoss);
            float age = 0;
            while (age < duration && game.IsRunning)
            {
                float t = age / duration;
                model.position = Vector3.Lerp(origin,target,t) + Vector3.up * (12f*t*(1-t));
                model.rotation = Quaternion.Euler(t*300,0,-18);
                yield return null;
                if (!game.IsPaused) age += Time.deltaTime;
            }
            Destroy(model.gameObject);
            if (!game.IsRunning) { Destroy(area.gameObject); yield break; }
            game.PlaySound(DestroyBlocksGame.Sound.BombBlast);
            spawner.DetonateBomb(target,BlastRadius);
            yield return ShowBlast(area);
        }

        IEnumerator ShowBlast(MeshRenderer wave)
        {
            wave.name = "Bomb shockwave";
            var properties = new MaterialPropertyBlock();
            for (float age = 0f; age < .5f; age += Time.deltaTime)
            {
                properties.SetFloat("_Wave", age / .5f);
                wave.SetPropertyBlock(properties);
                yield return null;
            }
            Destroy(wave.gameObject);
        }

        void OnDestroy()
        {
            if (shell != null) Destroy(shell);
            if (goldLight != null) Destroy(goldLight);
            if (floorLight != null) Destroy(floorLight);
        }
    }
}
