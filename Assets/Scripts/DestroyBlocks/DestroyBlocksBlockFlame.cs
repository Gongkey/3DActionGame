using UnityEngine;

namespace NeonArcade
{
    public sealed class DestroyBlocksBlockFlame : MonoBehaviour
    {
        MeshRenderer flame;
        float until;

        internal void Initialize(MeshRenderer renderer, float relativeHeight)
        {
            flame = renderer;
            flame.transform.localScale = new Vector3(1.12f, relativeHeight, 1.12f);
        }

        internal void Ignite()
        {
            until = Time.time + DestroyBlocksEffects.MismatchDuration;
            enabled = true;
            flame.enabled = true;
            FollowTop();
        }

        void LateUpdate()
        {
            if (Time.time < until) FollowTop();
            else
            {
                flame.enabled = false;
                enabled = false;
            }
        }

        void FollowTop()
        {
            // Intersect the vertical center line with the upper face even as the cube tips.
            float verticalAxis = Mathf.Max(Mathf.Abs(transform.right.y), Mathf.Abs(transform.up.y));
            verticalAxis = Mathf.Max(verticalAxis, Mathf.Abs(transform.forward.y));
            float top = .5f * transform.lossyScale.y / verticalAxis;
            flame.transform.SetPositionAndRotation(transform.position + Vector3.up * top, Quaternion.identity);
        }
    }
}
