using UnityEngine;

namespace NeonArcade
{
    public sealed class DestroyBlocksEffects : MonoBehaviour
    {
        public const float MismatchDuration = .3f;
        const float FireRadius = .66f;
        const float FireHeight = 1.8f;
        DestroyBlocksGame game;
        CapsuleCollider player;
        Transform view;
        Mesh ribbons;
        Material redFire, amberFire;
        float nextFire;

        internal void Initialize(DestroyBlocksGame owner, DestroyBlocksPlayer defender)
        {
            game = owner;
            player = defender.GetComponent<CapsuleCollider>();
            view = Camera.main.transform;
            ribbons = TileFireColumns.CreateFlameMesh();
            var shader = Resources.Load<Shader>("TileFireColumn");
            redFire = FlameMaterial(shader, new Color(1f, .015f, .002f));
            amberFire = FlameMaterial(shader, new Color(1f, .7f, .015f));

        }

        internal void ScheduleFirstFire() => nextFire = Random.Range(3f,6f)*game.FireIntervalScale;

        static Material FlameMaterial(Shader shader, Color tint)
        {
            var material = new Material(shader);
            material.SetColor("_Tint", tint);
            material.SetFloat("_Intensity", 1.25f);
            return material;
        }

        void Update()
        {
            if (!game.IsRunning || game.IsPaused || game.Difficulty==DestroyBlocksDifficulty.Easy || game.Elapsed < nextFire) return;
            nextFire = game.Elapsed + Random.Range(4f, 8f)*game.FireIntervalScale;
            float widthScale = game.Difficulty == DestroyBlocksDifficulty.Hard ? 2f : 1f;
            float limit = DestroyBlocksGame.HalfWidth - FireRadius * widthScale;
            var position = new Vector3(Random.Range(-limit, limit), .015f, DestroyBlocksGame.BlockSpawnZ + 1f);
            var hazard = new GameObject("Incoming Fire");
            hazard.transform.SetParent(transform, false);
            hazard.transform.position = position;
            int color = DestroyBlocksGame.UnlockOrder[Random.Range(0,game.AvailableColors(game.Elapsed))];
            hazard.AddComponent<DestroyBlocksFire>().Initialize(game, player, FireRadius, FireHeight, Random.Range(4.3f, 5.4f),color,widthScale);
            TileFireColumns.CreateFlame(hazard.transform, "Outer flames", ribbons, redFire).transform.localScale =
                new Vector3(1.8f * widthScale, FireHeight, 1.8f);
            TileFireColumns.CreateFlame(hazard.transform, "Flame core", ribbons, amberFire).transform.localScale =
                new Vector3(.95f * widthScale, FireHeight * .72f, .95f);
            var tint = new MaterialPropertyBlock();
            tint.SetColor("_Tint",DestroyBlocksGame.BeamColor(color));
            foreach (var renderer in hazard.GetComponentsInChildren<MeshRenderer>()) renderer.SetPropertyBlock(tint);
        }

        internal const float BurnDuration = .9f;
        internal void IgnitePlayer() => StartCoroutine(BurnPlayer());

        System.Collections.IEnumerator BurnPlayer()
        {
            var outer = TileFireColumns.CreateFlame(player.transform,"Capsule fire",ribbons,redFire);
            var core = TileFireColumns.CreateFlame(outer.transform,"Hot core",ribbons,amberFire);
            core.transform.localRotation = Quaternion.Euler(0,15,0);
            core.transform.localScale = new Vector3(.82f,.74f,.82f);
            var properties = new MaterialPropertyBlock();
            for(float age=0; age<BurnDuration; age+=Time.deltaTime)
            {
                float rise = Mathf.SmoothStep(0,1,age/.32f);
                float fade = Mathf.SmoothStep(0,1,(age-.50f)/.40f);
                float width = 1.24f+.22f*rise;
                outer.transform.localPosition = Vector3.up*(.05f+.62f*fade);
                outer.transform.localScale = new Vector3(width,.32f+2.05f*rise-.7f*fade,width);
                properties.SetFloat("_Intensity",1.65f*(1-fade));
                outer.SetPropertyBlock(properties);
                core.SetPropertyBlock(properties);
                yield return null;
            }
            Destroy(outer.gameObject);
        }

        internal void ShowMismatch(Transform block, float relativeFlameHeight = .86f)
        {
            if (!block.TryGetComponent<DestroyBlocksBlockFlame>(out var flame))
            {
                flame = block.gameObject.AddComponent<DestroyBlocksBlockFlame>();
                var renderer = TileFireColumns.CreateFlame(block, "Mismatch flames", ribbons, redFire);
                flame.Initialize(renderer, relativeFlameHeight);
            }
            flame.Ignite();
        }

        internal void ShowReward(DestroyBlocksBlock block, int reward, int color)
        {
            var cube = block.transform;
            var position = cube.position + Vector3.up * (.87f * cube.lossyScale.y + .5f);
            TileEffectPopup.ShowReward(position, reward, DestroyBlocksGame.BeamColor(color), game.RewardTarget(color), view.GetComponent<Camera>());
        }

        void OnDestroy()
        {
            if (ribbons != null) Destroy(ribbons);
            if (redFire != null) Destroy(redFire);
            if (amberFire != null) Destroy(amberFire);
        }
    }
}
