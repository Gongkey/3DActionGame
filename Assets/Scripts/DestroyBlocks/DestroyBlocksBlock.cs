using UnityEngine;

namespace NeonArcade
{
    [RequireComponent(typeof(Rigidbody), typeof(BoxCollider), typeof(MeshRenderer))]
    public sealed class DestroyBlocksBlock : MonoBehaviour, IDestroyBlocksBeamTarget
    {
        static readonly int[] Rewards = { 1, 3, 5, 10 };
        const float ContactSkin = .025f;
        public int ColorIndex { get; private set; }
        public int Tier { get; private set; }
        internal int SpawnTier {get;private set;}
        public int Remaining => number.Remaining;
        public bool Bounces => lateralSpeed != 0;
        public bool IsHoming { get; private set; }
        public bool IsOvercharged => number.IsOvercharged;
        internal bool Removed { get; private set; }
        internal float HalfSide { get; private set; }
        internal float Speed { get; private set; }
        float lateralSpeed;
        float resizeFrom, resizeTime = 1f;
        Vector3 center;
        Quaternion orientation;
        BoxCollider box;
        MeshRenderer mesh;
        DestroyBlocksBlockNumber number;
        Rigidbody body;
        DestroyBlocksSpawner owner;

        public static int TierFor(int value) => value < 10 ? 1 : value < 100 ? 2 : value < 1000 ? 3 : 4;
        public static int RewardForTier(int tier) => Rewards[Mathf.Clamp(tier, 1, 4) - 1];
        public static float SideForTier(int tier)
        {
            int level = Mathf.Clamp(tier, 1, 4) - 1;
            return 1.22f + .35f * level;
        }

        internal void Initialize(DestroyBlocksSpawner spawner, int colorIndex, int tier,
            int number, float speed, float lateral, Material material)
        {
            owner = spawner;
            ColorIndex = colorIndex;
            SpawnTier = Tier = tier;
            Speed = speed;
            lateralSpeed = lateral;
            HalfSide = transform.localScale.x * .5f;
            body = GetComponent<Rigidbody>();
            box = GetComponent<BoxCollider>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            center = body.position;
            orientation = body.rotation;

            mesh = GetComponent<MeshRenderer>();
            mesh.sharedMaterial = material;
            this.number = new DestroyBlocksBlockNumber(mesh, HalfSide * 2, number);
        }

        public void ApplyBeam(int beamColor, int power)
        {
            if (Removed || !owner.IsActive || power <= 0) return;
            bool matches = beamColor == ColorIndex || beamColor == nextColor;
            number.ApplyHit(matches, power, owner.Difficulty);
            if (Remaining == 0)
            {
                Remove();
                owner.Shatter(this, beamColor);
            }
            else
            {
                int tier = TierFor(Remaining);
                if (tier != Tier)
                {
                    Tier = tier;
                    resizeFrom = HalfSide * 2f;
                    resizeTime = 0f;
                }
                if (!matches) owner.ShowMismatch(this);
            }
        }

        int nextColor = -1;
        float nextColorChange;
        internal void ScheduleColorChange(float elapsed) => nextColorChange = elapsed + 3f;

        internal void TickColor(float elapsed, int unlocked)
        {
            float previewStart = nextColorChange - DestroyBlocksBoss.TransitionDuration;
            if (elapsed < previewStart) return;
            if (nextColor < 0)
                nextColor = DestroyBlocksGame.UnlockOrder[Random.Range(0, unlocked)];
            if (elapsed < nextColorChange)
            {
                if (nextColor != ColorIndex)
                    number.SetRimTransition(DestroyBlocksGame.BeamColor(nextColor),
                        Mathf.SmoothStep(0f, 1f, (elapsed - previewStart) / DestroyBlocksBoss.TransitionDuration));
                return;
            }
            ColorIndex = nextColor;
            nextColor = -1;
            number.SetRimTransition(Color.black, 0f);
            mesh.sharedMaterial = owner.MaterialForColor(ColorIndex);
            ScheduleColorChange(elapsed);
        }

        void Update() => number.Refresh();

        public bool ConsumeImpact()
        {
            if (Removed || !owner.IsActive) return false;
            Remove();
            return true;
        }

        internal void Remove()
        {
            Removed = true;
            box.enabled = false;
            mesh.enabled = false;
            Destroy(gameObject);
        }

        // Support of an oriented cube along a world axis. The same pose drives the mesh and collider.
        float Extent(Quaternion rotation, Vector3 worldAxis)
        {
            Vector3 axis = Quaternion.Inverse(rotation) * worldAxis;
            return HalfSide * (Mathf.Abs(axis.x) + Mathf.Abs(axis.y) + Mathf.Abs(axis.z));
        }

        internal bool CoversSpawn(Vector3 spawn, float spawnExtent)
        {
            return Mathf.Abs(center.x - spawn.x) < Extent(orientation, Vector3.right) + spawnExtent + ContactSkin
                && Mathf.Abs(center.z - spawn.z) < Extent(orientation, Vector3.forward) + spawnExtent + ContactSkin;
        }

        static float SmoothSupport(float component)
        {
            // Round off the vertical cusp at an edge change by at most 2% of a half side.
            const float width = .04f;
            float absolute = Mathf.Abs(component);
            return absolute >= width ? absolute : .5f * (width + absolute * absolute / width);
        }

        internal void Advance(float dt, float halfWidth, float playerLine, Transform player)
        {
            if (resizeTime < 1f)
            {
                resizeTime = Mathf.Min(1f,resizeTime + dt);
                float side = Mathf.SmoothStep(resizeFrom,SideForTier(Tier),resizeTime);
                HalfSide = side * .5f;
                transform.localScale = Vector3.one * side;
                number.SetSide(side);
            }
            center = body.position;
            orientation = body.rotation;
            Vector3 travel = new Vector3(lateralSpeed, 0, -Speed) * dt;
            if (player != null)
            {
                if (center.z - Extent(orientation, Vector3.forward) <= playerLine) IsHoming = true;
                if (IsHoming)
                {
                    Vector3 towardPlayer = player.position - center;
                    towardPlayer.y = 0;
                    travel = Vector3.ClampMagnitude(towardPlayer, 22f * dt);
                }
            }
            if (travel.sqrMagnitude > 0)
                orientation = Quaternion.AngleAxis(travel.magnitude * 45f / HalfSide,
                    Vector3.Cross(Vector3.up, travel)) * orientation;
            center += travel;
            float limit = halfWidth - Extent(orientation, Vector3.right);
            if (!IsHoming && ((center.x >= limit && lateralSpeed > 0) || (center.x <= -limit && lateralSpeed < 0)))
                lateralSpeed = -lateralSpeed;
            center.x = Mathf.Clamp(center.x, -limit, limit);
            var up = Quaternion.Inverse(orientation) * Vector3.up;
            center.y = HalfSide * (SmoothSupport(up.x) + SmoothSupport(up.y) + SmoothSupport(up.z));
            body.MovePosition(center);
            body.MoveRotation(orientation);
        }

        void OnDestroy() => number?.Dispose();
    }
}
