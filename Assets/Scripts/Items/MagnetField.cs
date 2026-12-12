using UnityEngine;
using System.Collections.Generic;
namespace NeonArcade
{
    internal static class MagnetField
    {
        internal static Mesh MakeHorseshoe()
        {
            var vertices=new List<Vector3>();
            var faces=new[]{new List<int>(),new List<int>()};
            for(int i=0;i<=34;i++)
            {
                float a=Mathf.PI*Mathf.Clamp01((i-1)/32f);
                Vector2 outward=new Vector2(-Mathf.Cos(a),-Mathf.Sin(a));
                Vector2 center=outward*.35f+Vector2.up*((i==0 || i==34)?.47f:-.10f);
                foreach(var corner in new[]{new Vector2(1,-1),new Vector2(-1,-1),new Vector2(-1,1),new Vector2(1,1)})
                {
                    Vector2 p=center+outward*corner.x*.105f;
                    vertices.Add(new Vector3(p.x,p.y,.11f*corner.y));
                }
                if(i==0)continue;
                int j=(i-1)*4;
                var tris=faces[i<=17?0:1];
                for(int k=0;k<4;k++)
                {
                    int l=(k+1)%4;
                    tris.AddRange(new[]{j+k,j+4+k,j+l,j+l,j+4+k,j+4+l});
                }
            }
            faces[0].AddRange(new[]{0,1,2,0,2,3});
            int n=vertices.Count-4;
            faces[1].AddRange(new[]{n,n+2,n+1,n,n+3,n+2});
            var mesh=new Mesh{name="U magnet",subMeshCount=2};mesh.SetVertices(vertices);
            for(int i=0;i<2;i++) mesh.SetTriangles(faces[i],i);
            mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }

    }
}
