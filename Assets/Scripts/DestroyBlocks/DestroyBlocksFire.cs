using UnityEngine;

namespace NeonArcade
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class DestroyBlocksFire : MonoBehaviour, IDestroyBlocksBeamTarget
    {
        DestroyBlocksGame game;
        CapsuleCollider player;
        Rigidbody body;
        float playerLine, speed;
        bool reachedLine;
        public int ColorIndex {get;private set;}
        int hits;
        public void ApplyBeam(int beamColor,int power)
        {
            if (!game.IsRunning || game.IsPaused || beamColor != ColorIndex || hits >= 10) return;
            hits++;
            transform.localScale = Vector3.one * Mathf.Lerp(1f,.40f,hits/10f);
            if (hits == 10) { gameObject.SetActive(false); Destroy(gameObject); }
        }

        internal void Initialize(DestroyBlocksGame owner, CapsuleCollider target, float radius, float height, float travelSpeed,int color,float widthScale)
        {
            gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
            ColorIndex = color;
            game = owner;
            player = target;
            playerLine = target.transform.position.z;
            speed = travelSpeed;
            body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            if (widthScale > 1f)
            {
                var wide = gameObject.AddComponent<BoxCollider>();
                wide.size = new Vector3(radius * 2f * widthScale, height, radius * 2f);
                wide.center = Vector3.up * (height * .5f);
                return;
            }
            var hitbox = gameObject.AddComponent<CapsuleCollider>();
            hitbox.isTrigger = false;
            hitbox.radius = radius;
            hitbox.height = height;
            hitbox.center = Vector3.up * (height * .5f);
        }

        void FixedUpdate()
        {
            // The physics step at the final position still delivers capsule contact.
            if (!game.IsRunning || reachedLine)
            {
                Destroy(gameObject);
                return;
            }
            if (game.IsPaused) return;
            var position = body.position;
            position.z = Mathf.Max(playerLine, position.z - speed * Time.fixedDeltaTime);
            body.MovePosition(position);
            reachedLine = position.z <= playerLine;
        }

        void OnTriggerEnter(Collider other)
        {
            if (other == player && game.IsRunning && !game.IsPaused) game.HitFire();
        }
    }
}
