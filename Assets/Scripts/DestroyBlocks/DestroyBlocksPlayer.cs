using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace NeonArcade
{
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed class DestroyBlocksPlayer : MonoBehaviour
    {
        const float Radius = .35f;
        const float BeamRadius = .14f;
        const float TickSeconds = .05f;
        static readonly Vector3 Muzzle = new Vector3(0, .53f, .29f);
        DestroyBlocksGame game;
        Rigidbody body;
        Material aura, beamMaterial;
        LineRenderer beam;
        AudioSource beamSound;
        int ignoreMouseFrame = -1;
        bool waitForRelease;
        bool triggerHeld;
        float beamTime;
        float pulseEnds;
        float flashEnd;

        internal void Initialize(DestroyBlocksGame owner, Material visor)
        {
            game = owner;
            body = GetComponent<Rigidbody>();
            body.useGravity = false;
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
            var collider = GetComponent<CapsuleCollider>();
            collider.radius = Radius;
            collider.height = 1.8f;
            collider.center = Vector3.up * .9f;
            collider.isTrigger = true;
            aura = new Material(Resources.Load<Shader>("PlayerAura"));
            Visual("Capsule Visual", PrimitiveType.Capsule, Vector3.up * .9f, new Vector3(.7f, .9f, .7f), aura);
            Visual("Forward Visor", PrimitiveType.Cube, new Vector3(0, 1.35f, .29f), new Vector3(.46f, .16f, .16f), visor != null ? visor : aura);

            var emitter = new GameObject("Beam");
            emitter.transform.SetParent(transform, false);
            beamSound = emitter.AddComponent<AudioSource>();
            beamSound.playOnAwake = false;
            beamSound.loop = true;
            beamSound.pitch = 1.5f;
            SetBeamVolume(GameMenuOptions.EffectsVolume);
            beamSound.clip = Resources.Load<AudioClip>("Audio/BeamLoop");
            beam = emitter.AddComponent<LineRenderer>();
            beamMaterial = new Material(Resources.Load<Shader>("DestroyBlocksBeam"));
            beam.sharedMaterial = beamMaterial;
            beam.useWorldSpace = true;
            beam.positionCount = 2;
            beam.startWidth = beam.endWidth = BeamRadius * 3;
            beam.alignment = LineAlignment.View;
            beam.textureMode = LineTextureMode.Stretch;
            beam.shadowCastingMode = ShadowCastingMode.Off;
            beam.receiveShadows = false;
            beam.enabled = false;
            ChangeBeamColor(0);
        }

        void Visual(string label, PrimitiveType type, Vector3 center, Vector3 size, Material material)
        {
            var mesh = GameObject.CreatePrimitive(type);
            mesh.name = label;
            mesh.transform.SetParent(transform, false);
            mesh.transform.localPosition = center;
            mesh.transform.localScale = size;
            var collider = mesh.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            mesh.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        internal void ChangeBeamColor(int index) {
            var color = DestroyBlocksGame.BeamColor(index);
            beamMaterial.SetColor("_BeamColor", color);
            aura.SetColor("_BeamTint",color);
        }

        void Update()
        {
            if (flashEnd > 0 && Time.time >= flashEnd)
            {
                aura.SetFloat("_RedFlash", 0);
                flashEnd = 0;
            }
            if (game == null || !game.IsRunning || game.IsPaused) return;
            int selected=-1;
            for(int slot=0;slot<PlayBindings.BeamKeys.Length;slot++)
            {
                var code=PlayBindings.Value(PlayBindings.BeamKeys[slot]);
                int color=DestroyBlocksGame.UnlockOrder[slot];
                if(!game.IsColorUnlocked(color) || !PlayBindings.BeamPressed(code))continue;
                selected=color;
                if(code!="Shift" && code!="Ctrl")break;
            }
            if(selected>=0)game.SelectColor(selected);
            var mouse = Mouse.current;
            if (mouse != null && Time.frameCount != ignoreMouseFrame)
            {
                float unitsPerPixel = 2f * DestroyBlocksGame.HalfWidth / Mathf.Max(1, Screen.width);
                float limit = DestroyBlocksGame.HalfWidth - Radius;
                float deltaX = mouse.delta.x.ReadValue();
                if (deltaX != 0f)
                {
                    var position = body.position;
                    position.x = Mathf.Clamp(position.x + deltaX * unitsPerPixel * GameMenuOptions.MoveDistance, -limit, limit);
                    body.position = position;
                }
                if (!PlayBindings.Read(PlayAction.Fire)) waitForRelease = false;
                triggerHeld = PlayBindings.Read(PlayAction.Fire) && !waitForRelease;
                if(triggerHeld && PlayBindings.Value(PlayAction.Fire).StartsWith("Wheel"))
                {
                    AttackAlongBeam(body.position + Muzzle);
                    pulseEnds=Time.time+TickSeconds;
                    triggerHeld=false;
                }
            }
            else triggerHeld = false;
            if (!triggerHeld) beamTime = 0;
        }

        void FixedUpdate()
        {
            if (game == null || !game.IsRunning || game.IsPaused) return;
            Vector3 position = body.position;
            if (!triggerHeld) return;
            beamTime += Time.fixedDeltaTime;
            while (beamTime >= TickSeconds - .00001f)
            {
                beamTime = Mathf.Max(0, beamTime - TickSeconds);
                AttackAlongBeam(position + Muzzle);
            }
        }

        Collider[] flameHits = new Collider[8];
        void AttackAlongBeam(Vector3 origin)
        {
            bool blocked = TraceBeam(origin, out var hit);
            float length = blocked ? hit.distance : DestroyBlocksGame.FarWall;
            Vector3 end = origin + Vector3.forward * length;
            int count;
            while ((count = Physics.OverlapCapsuleNonAlloc(origin,end,BeamRadius,flameHits,
                Physics.IgnoreRaycastLayer,QueryTriggerInteraction.Collide)) == flameHits.Length)
                System.Array.Resize(ref flameHits,flameHits.Length * 2);

            int color = game.SelectedColor;
            int power = game.AttackPower(color);
            for (int i = 0; i < count; i++)
                if (flameHits[i].TryGetComponent<DestroyBlocksFire>(out var fire))
                    fire.ApplyBeam(color,power);
            if (blocked && hit.collider.TryGetComponent<IDestroyBlocksBeamTarget>(out var target))
                target.ApplyBeam(color,power);
        }

        static bool TraceBeam(Vector3 origin, out RaycastHit hit)
        {
            return Physics.SphereCast(origin, BeamRadius, Vector3.forward, out hit, DestroyBlocksGame.FarWall,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        void LateUpdate()
        {
            if (game == null || !game.IsRunning || game.IsPaused) return;
            SetBeamActive(triggerHeld || Time.time < pulseEnds);
            if (!beam.enabled) return;
            Vector3 start = transform.position + Muzzle;
            float endZ = TraceBeam(start, out var hit) ? hit.point.z : DestroyBlocksGame.FarWall;
            beam.SetPosition(0, start);
            beam.SetPosition(1, new Vector3(start.x, start.y, Mathf.Max(start.z, endZ)));
        }

        void OnTriggerEnter(Collider other)
        {
            if (game != null && game.IsRunning && other.TryGetComponent<DestroyBlocksBlock>(out var block))
                game.TakeImpact(block);
        }

        internal void FlashImpact()
        {
            flashEnd = Time.time + PlayerVisualEffects.RedFlashDuration;
            aura.SetFloat("_RedFlash", 1);
        }

        internal void ResetInput()
        {
            StopFiring();
            waitForRelease = PlayBindings.Read(PlayAction.Fire);
            ignoreMouseFrame = Time.frameCount;
        }

        internal void SetBeamVolume(float volume) => beamSound.volume = .03f * volume;

        void SetBeamActive(bool active)
        {
            if (beam.enabled == active) return;
            beam.enabled = active;
            if (active) beamSound.Play();
            else beamSound.Stop();
        }

        void OnDisable()
        {
            if (beam != null) StopFiring();
        }

        internal void StopFiring()
        {
            triggerHeld = false;
            beamTime = 0;
            SetBeamActive(false);
            pulseEnds=0;
        }

        void OnDestroy()
        {
            if (beamMaterial != null) Destroy(beamMaterial);
            if (aura != null) Destroy(aura);
        }
    }
}
