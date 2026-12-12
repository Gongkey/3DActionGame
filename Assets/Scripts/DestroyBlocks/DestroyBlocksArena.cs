using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NeonArcade
{
    public sealed class DestroyBlocksArena : MonoBehaviour
    {
        Material deck, side, end, barrier;
        Camera view;
        float lastAspect;

        public void Build(VolumeProfile profile)
        {
            RenderSettings.fog = false;
            var arena = new GameObject("DestroyBlocks Corridor").transform;
            arena.SetParent(transform, false);
            deck = Surface(new Color(.009f, .019f, .039f), new Color(.05f, .25f, .39f));
            side = Surface(new Color(.018f, .026f, .067f), new Color(.03f, .62f, 1f));
            end = Surface(new Color(.033f, .016f, .065f), new Color(.43f, .13f, .96f));
            barrier = Surface(new Color(.02f, .044f, .069f), new Color(.03f, .92f, .89f));
            float width = DestroyBlocksGame.HalfWidth * 2;
            float length = DestroyBlocksGame.FarWall - DestroyBlocksGame.RearWall;
            float center = DestroyBlocksGame.RearWall + length * .5f;
            Piece(arena, "Deck", new Vector3(0, -.18f, center), new Vector3(width, .36f, length), deck);
            Piece(arena, "Left Wall", new Vector3(-width / 2 - .2f, .55f, center), new Vector3(.4f, 1.1f, length), side);
            Piece(arena, "Right Wall", new Vector3(width / 2 + .2f, .55f, center), new Vector3(.4f, 1.1f, length), side);
            Piece(arena, "Spawn Wall", new Vector3(0, 1.5f, DestroyBlocksGame.FarWall + .2f), new Vector3(width + .8f, 3, .4f), end);
            Piece(arena, "DestroyBlocks Barrier", new Vector3(0, .4f, DestroyBlocksGame.RearWall - .2f), new Vector3(width + .8f, .8f, .4f), barrier);

            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(transform, false);
            cameraObject.transform.position = new Vector3(0, 6.6f, -11f);
            cameraObject.transform.LookAt(new Vector3(0, .45f, 12f));
            view = cameraObject.GetComponent<Camera>();
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(.006f, .009f, .028f);
            view.nearClipPlane = .1f;
            view.farClipPlane = 75f;
            view.allowHDR = true;
            var cameraData = view.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            cameraData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            FrameCorridor();
            if (profile != null)
            {
                var volume = arena.gameObject.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 10;
                volume.sharedProfile = profile;
            }
        }

        void LateUpdate()
        {
            if (view != null && !Mathf.Approximately(lastAspect, view.aspect)) FrameCorridor();
        }

        void FrameCorridor()
        {
            lastAspect = view.aspect;
            view.fieldOfView = Mathf.Max(48f, Camera.HorizontalToVerticalFieldOfView(76f, lastAspect));
        }

        static Material Surface(Color panel, Color trim)
        {
            var material = new Material(Resources.Load<Shader>("DestroyBlocksCorridor"));
            material.SetColor("_Panel", panel);
            material.SetColor("_Trim", trim);
            return material;
        }

        static void Piece(Transform parent, string label, Vector3 center, Vector3 size, Material material)
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = label;
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = center;
            piece.transform.localScale = size;
            var renderer = piece.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        void OnDestroy()
        {
            if (deck != null) Destroy(deck);
            if (side != null) Destroy(side);
            if (end != null) Destroy(end);
            if (barrier != null) Destroy(barrier);
        }
    }
}
