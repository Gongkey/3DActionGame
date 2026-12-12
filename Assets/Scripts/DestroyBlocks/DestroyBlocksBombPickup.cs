using UnityEngine;
using UnityEngine.Rendering;

namespace NeonArcade
{
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public sealed class DestroyBlocksBombPickup : MonoBehaviour
    {
        DestroyBlocksBombs inventory;
        DestroyBlocksGame game;
        CapsuleCollider player;
        Rigidbody body;
        Transform model;
        float speed;
        bool collected;

        internal void Initialize(DestroyBlocksBombs bombs, DestroyBlocksGame owner, CapsuleCollider target,
                                 float diameter, Material shell, Material goldLight)
        {
            inventory = bombs;
            game = owner;
            player = target;
            body = GetComponent<Rigidbody>();
            body.useGravity = false;
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var trigger = GetComponent<SphereCollider>();
            trigger.radius = diameter * .5f;
            trigger.isTrigger = true;
            speed = Random.Range(5.4f, 6.4f);

            model = BuildModel(transform,diameter,shell,goldLight);
        }

        internal static Transform BuildModel(Transform parent,float diameter,Material shell,Material goldLight)
        {
            var model = new GameObject("Fused gold sphere").transform;
            model.SetParent(parent, false);
            model.localScale = Vector3.one * diameter;
            Piece(model,"Gold shell", PrimitiveType.Sphere, Vector3.zero, Vector3.one, shell);
            Piece(model,"Fuse socket", PrimitiveType.Cylinder, new Vector3(0, .48f, 0), new Vector3(.24f, .075f, .24f), shell);
            var band = Stroke(model,"Luminous equator", goldLight, .043f, 48);
            band.loop = true;
            for (int i = 0; i < band.positionCount; i++)
            {
                float angle = i * 2f * Mathf.PI / band.positionCount;
                band.SetPosition(i, new Vector3(Mathf.Cos(angle) * .5f, 0, Mathf.Sin(angle) * .5f));
            }
            var wick = Stroke(model,"Burning fuse", goldLight, .06f, 4);
            wick.SetPositions(new[] { new Vector3(0, .53f, 0), new Vector3(.025f, .62f, 0),
                new Vector3(.11f, .69f, 0), new Vector3(.2f, .7f, 0) });
            Piece(model,"Fuse ember", PrimitiveType.Sphere, new Vector3(.2f, .7f, 0), Vector3.one * .10f, shell);
            return model;
        }

        static void Piece(Transform model,string label, PrimitiveType shape, Vector3 position, Vector3 size, Material material)
        {
            var piece = GameObject.CreatePrimitive(shape);
            piece.name = label;
            piece.transform.SetParent(model, false);
            piece.transform.localPosition = position;
            piece.transform.localScale = size;
            var collider = piece.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            piece.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        static LineRenderer Stroke(Transform model,string label, Material material, float width, int points)
        {
            var stroke = new GameObject(label).AddComponent<LineRenderer>();
            stroke.transform.SetParent(model, false);
            stroke.sharedMaterial = material;
            stroke.useWorldSpace = false;
            stroke.startWidth = stroke.endWidth = width;
            stroke.positionCount = points;
            stroke.shadowCastingMode = ShadowCastingMode.Off;
            stroke.receiveShadows = false;
            return stroke;
        }

        void FixedUpdate()
        {
            if (collected || !game.IsRunning || body.position.z < player.transform.position.z - 1f)
            {
                Destroy(gameObject);
                return;
            }
            if (game.IsPaused) return;
            body.MovePosition(body.position + Vector3.back * (speed * Time.fixedDeltaTime));
        }

        void Update()
        {
            if (!game.IsRunning || game.IsPaused) return;
            model.localRotation = Quaternion.Euler(0f, 24f * Mathf.Sin(game.Elapsed * 1.7f), -18f);
        }

        void OnTriggerEnter(Collider other)
        {
            if (collected || other != player || !game.IsRunning || game.IsPaused) return;
            collected = true;
            GetComponent<SphereCollider>().enabled = false;
            inventory.Collect();
            Destroy(gameObject);
        }
    }
}
