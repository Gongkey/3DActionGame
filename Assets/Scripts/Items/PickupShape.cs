using System.Collections.Generic;
using UnityEngine;
namespace NeonArcade
{
    public static class PickupShape
    {
        static Mesh sharedStar,sharedDiamond;
        public static Mesh Shared(bool star)
        {
            ref Mesh cached=ref (star?ref sharedStar:ref sharedDiamond);
            if(cached==null)
            {
                cached=Resources.Load<Mesh>(star?"PickupMeshes/Star":"PickupMeshes/Diamond");
                if(cached==null){cached=Build(star);cached.hideFlags=HideFlags.HideAndDontSave;}
            }
            return cached;
        }
        public static void SetShared(Mesh star,Mesh diamond)
        {
            if(sharedStar!=null && (sharedStar.hideFlags & HideFlags.DontSave)!=0)Object.DestroyImmediate(sharedStar);
            if(sharedDiamond!=null && (sharedDiamond.hideFlags & HideFlags.DontSave)!=0)Object.DestroyImmediate(sharedDiamond);
            sharedStar=star;sharedDiamond=diamond;
        }
        public static Mesh Build(bool star)
        {
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            int count=star?10:4;var ring=new Vector3[count];
            for(int i=0;i<count;i++)
            {
                float angle=Mathf.PI*.5f+i*2*Mathf.PI/count;
                float radius=star?(i%2==0?.5f:.23f):.42f;
                ring[i]=star?new Vector3(Mathf.Cos(angle)*radius,Mathf.Sin(angle)*radius,0):new Vector3(Mathf.Cos(angle)*radius,0,Mathf.Sin(angle)*radius);
            }
            Vector3 front=star?Vector3.forward*.22f:Vector3.up*.6f,back=star?Vector3.back*.22f:Vector3.down*.6f;
            for(int i=0;i<count;i++)
            {
                Add(front,ring[i],ring[(i+1)%count],vertices,uv,triangles);
                Add(back,ring[(i+1)%count],ring[i],vertices,uv,triangles);
            }
            var mesh=new Mesh();mesh.name=star?"Faceted 3D Star":"Faceted Diamond";
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            var bounds=mesh.bounds;var normalized=mesh.vertices;
            for(int i=0;i<normalized.Length;i++)normalized[i]=(normalized[i]-bounds.center)/bounds.size.y;
            mesh.vertices=normalized;mesh.RecalculateBounds();return mesh;
        }
        static void Add(Vector3 a,Vector3 b,Vector3 c,List<Vector3> vertices,List<Vector2> uv,List<int> indices)
        {
            // Correct each triangle to face away from the center.
            if(Vector3.Dot(Vector3.Cross(b-a,c-a),(a+b+c)/3)<0){var t=b;b=c;c=t;}
            int i=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);
            uv.Add(new Vector2(.5f,1));uv.Add(Vector2.zero);uv.Add(Vector2.right);indices.Add(i);indices.Add(i+1);indices.Add(i+2);
        }
    }
}
