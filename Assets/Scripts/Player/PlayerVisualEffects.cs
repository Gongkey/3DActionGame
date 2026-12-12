using UnityEngine;
namespace NeonArcade
{
    public sealed class PlayerVisualEffects : MonoBehaviour
    {
        internal const float RedFlashDuration=.5f;
        internal static void PulseAt(Vector3 position,Vector3 up)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Quad);go.name="Jump Landing Neon Ring";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetPositionAndRotation(position,Quaternion.LookRotation(up));
            go.transform.localScale=Vector3.one*1.5f;
            var material=new Material(Shader.Find("NeonArcade/JumpRing"));
            go.GetComponent<MeshRenderer>().sharedMaterial=material;
            go.AddComponent<JumpRingLifetime>().material=material;
        }
    }
    public sealed class JumpRingLifetime : MonoBehaviour
    {
        public Material material;float age;
        void Update(){age+=Time.deltaTime;material.SetFloat("_Fade",1-Mathf.SmoothStep(0,1,age/.8f));transform.localScale=Vector3.one*(1.5f+age*.8f);if(age>=.8f)Destroy(gameObject);}
        void OnDestroy(){if(material!=null)Destroy(material);}
    }
}
