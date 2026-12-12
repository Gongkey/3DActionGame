using TMPro;
using UnityEngine;
namespace NeonArcade
{
    public sealed class GravityWarning : MonoBehaviour
    {
        Transform root;
        Transform[] arrows;
        TMP_Text[] words;
        PushRunning tunnel;
        internal void SetTunnel(PushRunning owner){tunnel=owner;}
        int Width=>PushRunning.Width;
        float TileSize=>2;
        TMP_FontAsset Font=>TMP_Settings.defaultFontAsset;
        Mesh mesh; Material material, textMaterial;
        Vector3 direction; bool shown;
        static Vector3 Abs(Vector3 v)=>new Vector3(Mathf.Abs(v.x),Mathf.Abs(v.y),Mathf.Abs(v.z));
        public void Display(bool visible,Vector3 next)
        {
            if(tunnel==null) return;
            if(root==null) Build();
            shown=visible;direction=next;root.gameObject.SetActive(visible);
            if(visible) Animate();
        }
        void Build()
        {
            root=new GameObject("Gravity Warning - Four Walls").transform;root.SetParent(transform,false);
            material=new Material(Shader.Find("NeonArcade/GravityArrow"));
            mesh=new Mesh();
            mesh.vertices=new[]{new Vector3(-.15f,0,-.75f),new Vector3(.15f,0,-.75f),new Vector3(.15f,0,.25f),new Vector3(.5f,0,.25f),new Vector3(0,0,.75f),new Vector3(-.5f,0,.25f),new Vector3(-.15f,0,.25f)};
            mesh.triangles=new[]{0,1,2,0,2,6,6,2,4,2,3,4,6,4,5};mesh.RecalculateBounds();
            textMaterial=new Material(Font.material);textMaterial.SetColor("_FaceColor",new Color(.2f,3,1.7f,1));
            textMaterial.EnableKeyword("UNDERLAY_ON");textMaterial.SetColor("_UnderlayColor",new Color(0,1,.6f,.7f));textMaterial.SetFloat("_UnderlaySoftness",.7f);
            int count=4*Width*(Width-1);arrows=new Transform[count];words=new TMP_Text[count*2];
            for(int i=0;i<count;i++)
            {
                var go=new GameObject("Mint Arrow "+i,typeof(MeshFilter),typeof(MeshRenderer));arrows[i]=go.transform;go.transform.SetParent(root,false);
                go.GetComponent<MeshFilter>().sharedMesh=mesh;go.GetComponent<MeshRenderer>().sharedMaterial=material;
                for(int j=0;j<2;j++)
                {
                    var label=new GameObject("gravity "+i+"-"+j).AddComponent<TextMeshPro>();label.transform.SetParent(root,false);
                    label.font=Font;label.text="Gravity";label.fontSize=1.6f;label.alignment=TextAlignmentOptions.Center;
                    label.rectTransform.sizeDelta=new Vector2(3,1);label.fontSharedMaterial=textMaterial;label.color=new Color(1,1,1,.65f);words[i*2+j]=label;
                }
            }
        }
        void LateUpdate(){if(shown){if(!tunnel.Playing){Display(false,direction);return;}Animate();}}
        void Animate()
        {
            Vector3 center=tunnel.WarningCenter;
            Vector3 e=tunnel.WarningExtents;
            Vector3 u=Mathf.Abs(direction.y)>.5f?Vector3.right:Vector3.up,v=Vector3.Cross(direction,u);
            Vector3[] sides={u,-u,v,-v};
            float distance=Vector3.Dot(e,Abs(direction));
            int columns=Width-1,perFace=Width*columns;
            float travel=Time.time*14.625f/3;
            for(int i=0;i<arrows.Length;i++)
            {
                int face=i/perFace,row=(i%perFace)/columns,col=i%columns;
                Vector3 n=sides[face],across=Vector3.Cross(n,direction);
                float breadth=Vector3.Dot(e,Abs(across));
                float along=Mathf.Repeat((row+.5f)*TileSize+travel,distance*2)-distance;
                float acrossOffset=(col+1)*2*breadth/Width-breadth;
                Vector3 anchor=center+n*(Vector3.Dot(e,Abs(n))-.18f)+direction*along+across*acrossOffset;
                bool inBounds=Mathf.Abs(along)<distance-TileSize*.45f && (tunnel==null || n.z<.5f);
                arrows[i].gameObject.SetActive(inBounds);
                arrows[i].SetPositionAndRotation(anchor,Quaternion.LookRotation(direction,-n));
                arrows[i].localScale=new Vector3(TileSize*.6f,1,TileSize*.5f);
                for(int j=0;j<2;j++)
                {
                    var label=words[i*2+j];label.gameObject.SetActive(inBounds);label.transform.position=anchor-n*.02f+across*((j==0?1:-1)*TileSize*.31f);
                    label.transform.rotation=Quaternion.LookRotation(n,across)*Quaternion.Euler(0,0,j*180);
                }
            }
        }
        void OnDestroy(){if(mesh!=null)Destroy(mesh);if(material!=null)Destroy(material);if(textMaterial!=null)Destroy(textMaterial);}
    }
}
