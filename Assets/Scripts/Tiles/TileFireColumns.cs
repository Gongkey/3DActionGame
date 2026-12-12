using UnityEngine;
using System.Collections.Generic;
namespace NeonArcade
{
    internal static class TileFireColumns
    {
        internal static Mesh CreateFlameMesh()
        {
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            for(int i=0;i<12;i++)
            {
                float angle=i*Mathf.PI*2/12;Vector3 radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                Vector3 tangent=Vector3.Cross(Vector3.up,radial)*.20f,center=radial*.37f;int b=vertices.Count;
                vertices.Add(center-tangent);vertices.Add(center+tangent);vertices.Add(center+tangent+Vector3.up);vertices.Add(center-tangent+Vector3.up);
                uv.Add(new Vector2(i*2,0));uv.Add(new Vector2(i*2+.999f,0));uv.Add(new Vector2(i*2+.999f,1));uv.Add(new Vector2(i*2,1));
                triangles.AddRange(new[]{b,b+1,b+2,b,b+2,b+3});
            }
            var mesh=new Mesh { name="Tile flame ribbons" };
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();
            return mesh;
        }

        internal static MeshRenderer CreateFlame(Transform parent, string name, Mesh mesh, Material material)
        {
            var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(parent,false);
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            return renderer;
        }
    }
}
